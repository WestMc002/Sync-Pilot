// Sync Pilot – Webseite für Handy und Tablet (eigener kleiner HTTP-Server, Anmeldung, JSON-Schnittstelle)
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace SyncPilot
{
    public class WebRequest_
    {
        public string Method = "";
        public string Path = "";
        public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public byte[] Body = new byte[0];
        public string Remote = "";

        public string Cookie(string name)
        {
            string c;
            if (!Headers.TryGetValue("Cookie", out c)) return null;
            foreach (string part in c.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq > 0 && part.Substring(0, eq).Trim() == name) return part.Substring(eq + 1).Trim();
            }
            return null;
        }

        public string BodyText { get { return Encoding.UTF8.GetString(Body); } }
    }

    public class WebResponse_
    {
        public int Status = 200;
        public string ContentType = "application/json; charset=utf-8";
        public byte[] Body = new byte[0];
        public List<string> ExtraHeaders = new List<string>();

        public static WebResponse_ Json(object o)
        {
            WebResponse_ r = new WebResponse_();
            r.Body = Encoding.UTF8.GetBytes(WebServer.Json.Serialize(o));
            return r;
        }

        public static WebResponse_ Error(int status, string message)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["error"] = message;
            WebResponse_ r = Json(d);
            r.Status = status;
            return r;
        }

        public static WebResponse_ Bytes(string type, byte[] data)
        {
            WebResponse_ r = new WebResponse_();
            r.ContentType = type;
            r.Body = data ?? new byte[0];
            return r;
        }
    }

    /// <summary>
    /// Kleiner HTTP-Server auf eigenem Port (Heimnetz bzw. VPN; mit eigenem Zertifikat auch HTTPS). Braucht keine Administratorrechte;
    /// Windows fragt beim ersten Start einmal nach der Firewall-Freigabe.
    /// </summary>
    public static class WebServer
    {
        public static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
        static TcpListener listener;
        static volatile bool running;
        static bool runningHttps;
        public static string LastError;
        public static int Port;

        public static bool Running { get { return running; } }
        public static bool Https { get { return running && runningHttps; } }

        /// <summary>
        /// Kam die gerade bearbeitete Anfrage über TLS? Je Anfrage gesetzt (Verbindungs-Thread); Sitzungen und Cookies richten
        /// sich nach dem tatsächlichen Transport der Anfrage, nicht nur nach der Einstellung (Sicherheitsbefund vom 22.12.2026).
        /// </summary>
        [ThreadStatic] public static bool RequestTls;

        /// <summary>Nach Änderungen an den Einstellungen aufrufen: startet, stoppt oder wechselt den Port.</summary>
        public static void Apply()
        {
            AppSettings s = AppSettings.Current;
            if (Demo.Active) return;
            if (!s.WebEnabled || !s.HasWebPassword)
            {
                Stop();
                LastError = null;
                return;
            }
            // ohne HTTPS nur, wenn unverschlüsseltes HTTP im Heimnetz ausdrücklich erlaubt ist (Regel vom 22.12.2026)
            if (!s.WebHttps && !s.WebAllowHttp)
            {
                Stop();
                LastError = L.T("HTTPS ist aus und unverschlüsseltes HTTP nicht erlaubt.");
                return;
            }
            if (s.WebHttps)
            {
                try { CertProvider.Get(); }
                catch (Exception ex)
                {
                    Stop();
                    LastError = "HTTPS: " + ex.Message;
                    return;
                }
            }
            if (running && Port == s.WebPort && runningHttps == s.WebHttps) return;
            Stop();
            try
            {
                listener = Listen(s.WebPort);
                Port = s.WebPort;
                runningHttps = s.WebHttps;
                running = true;
                // beim Wechsel auf HTTPS: über HTTP vergebene (im Klartext übertragene) Anmeldungen widerrufen
                if (runningHttps) WebAuth.DropHttpSessions();
                LastError = null;
                // Art der Verbindung fest an diesen Start binden: Fällt HTTPS aus (Stop), darf eine schon angenommene Verbindung
                // nie als unverschlüsseltes HTTP weiterlaufen (Regel „HTTPS eingeschaltet, aber ausgefallen“)
                TcpListener own = listener;
                bool https = runningHttps;
                Thread t = new Thread(delegate () { Loop(own, https); });
                t.IsBackground = true;
                t.Name = "Sync Pilot Webserver";
                t.Start();
            }
            catch (SocketException ex)
            {
                running = false;
                LastError = ex.SocketErrorCode == SocketError.AddressAlreadyInUse || ex.SocketErrorCode == SocketError.AccessDenied
                    ? L.F("Port {0} ist schon belegt (anderes Programm oder Dienst). Bitte einen anderen Port wählen.", s.WebPort)
                    : L.F("Port {0} kann nicht geöffnet werden:", s.WebPort) + " " + ex.Message;
            }
        }

        /// <summary>
        /// Port für IPv4 und IPv6 zugleich öffnen (sonst nur IPv4). Exklusiv: Nutzt ein anderes Programm den Port schon
        /// (auch nur auf einer bestimmten Adresse), schlägt der Start fehl, statt dass das andere Programm antwortet.
        /// </summary>
        static TcpListener Listen(int port)
        {
            try
            {
                TcpListener l6 = new TcpListener(IPAddress.IPv6Any, port);
                l6.ExclusiveAddressUse = true;
                l6.Server.DualMode = true;
                l6.Start(50);
                return l6;
            }
            catch (SocketException ex)
            {
                if (ex.SocketErrorCode == SocketError.AddressAlreadyInUse || ex.SocketErrorCode == SocketError.AccessDenied) throw;
            }
            TcpListener l4 = new TcpListener(IPAddress.Any, port);
            l4.ExclusiveAddressUse = true;
            l4.Start(50);
            return l4;
        }

        public static void Stop()
        {
            running = false;
            runningHttps = false;
            try { if (listener != null) listener.Stop(); } catch { }
            listener = null;
        }

        /// <summary>Adressen, unter denen die Seite im Netz erreichbar ist.</summary>
        public static List<string> Addresses()
        {
            List<string> list = new List<string>();
            if (runningHttps)
            {
                list.Add("https://" + HttpsHost() + ":" + Port);
                return list;
            }
            try
            {
                list.Add("http://" + Dns.GetHostName().ToLowerInvariant() + ":" + Port);
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation a in ni.GetIPProperties().UnicastAddresses)
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork)
                            list.Add("http://" + a.Address + ":" + Port);
                }
            }
            catch { }
            return list;
        }

        /// <summary>Name für HTTPS-Adressen: eingetragener Name, sonst der erste Name im Zertifikat.</summary>
        public static string HttpsHost()
        {
            AppSettings s = AppSettings.Current;
            if (!string.IsNullOrEmpty(s.WebHost)) return s.WebHost.Trim();
            if (s.CertMode != "Datei" && !string.IsNullOrEmpty(s.CertName) && !s.CertName.Trim().StartsWith("*")) return s.CertName.Trim();
            try { return CertProvider.FirstDnsName(CertProvider.Get()).Replace("*.", "sync."); }
            catch { return Dns.GetHostName().ToLowerInvariant(); }
        }

        /// <summary>Adresse für Link und QR-Code: eingetragene Adresse, bei HTTPS sonst der Zertifikatsname, sonst die IP im Heimnetz.</summary>
        public static string PhoneUrl()
        {
            AppSettings s = AppSettings.Current;
            int port = running ? Port : s.WebPort;
            bool https = running ? runningHttps : s.WebHttps;
            string host = (s.WebHost ?? "").Trim();
            if (host.Length > 0 || https)
            {
                if (host.Length == 0) host = HttpsHost();
                if (host.Contains(":") && !host.StartsWith("[")) host = "[" + host + "]"; // IPv6
                return (https ? "https://" : "http://") + host + ((https && port == 443) || (!https && port == 80) ? "" : ":" + port);
            }
            string best = null;
            foreach (string a in Addresses())
            {
                string h = a.Substring(7, a.LastIndexOf(':') - 7);
                string u = "http://" + h + ":" + port;
                if (h.StartsWith("192.168.") || h.StartsWith("10.") || h.StartsWith("172.")) return u;
                if (best == null) best = u;
            }
            return best ?? "http://" + Dns.GetHostName().ToLowerInvariant() + ":" + port;
        }

        static void Loop(TcpListener l, bool https)
        {
            while (running && l != null && l == listener)
            {
                TcpClient c;
                try { c = l.AcceptTcpClient(); }
                catch
                {
                    if (!running || l != listener) return;
                    Thread.Sleep(200);
                    continue;
                }
                // Verbindungen vor der Anmeldung begrenzen (gesamt und je Absender), damit langsame oder viele
                // Verbindungen nicht alle Threads binden: überzählige sofort schließen
                IPAddress peer;
                try
                {
                    peer = ((IPEndPoint)c.Client.RemoteEndPoint).Address;
                    if (peer.IsIPv4MappedToIPv6) peer = peer.MapToIPv4();
                }
                catch { try { c.Close(); } catch { } continue; }
                string key = peer.ToString();
                bool external = !WebAuth.IsLocal(peer);
                if (!Enter(key, external)) { try { c.Close(); } catch { } continue; }
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try { Serve(c, https); }
                    finally { Leave(key, external); }
                });
            }
        }

        /// <summary>Höchstens so viele Verbindungen gleichzeitig; aus dem Internet zusammen nur die Hälfte (Regel „Schutz vor fremden Daten“).</summary>
        const int MaxConnections = 64, MaxExternal = MaxConnections / 2, MaxPerAddress = 16;
        static int activeTotal, activeExternal;
        static readonly Dictionary<string, int> activePer = new Dictionary<string, int>();

        static bool Enter(string addr, bool external)
        {
            lock (activePer)
            {
                int n;
                activePer.TryGetValue(addr, out n);
                if (activeTotal >= MaxConnections || n >= MaxPerAddress || (external && activeExternal >= MaxExternal)) return false;
                activePer[addr] = n + 1;
                activeTotal++;
                if (external) activeExternal++;
                return true;
            }
        }

        static void Leave(string addr, bool external)
        {
            lock (activePer)
            {
                int n;
                if (activePer.TryGetValue(addr, out n))
                {
                    if (n <= 1) activePer.Remove(addr); else activePer[addr] = n - 1;
                }
                activeTotal--;
                if (external) activeExternal--;
            }
        }

        static void Serve(TcpClient c, bool https)
        {
            // Feste Frist für Handshake, Kopfzeilen und Inhalt zusammen: ReceiveTimeout gilt nur je Lesevorgang,
            // ein Absender, der alle paar Sekunden ein Byte schickt, würde die Verbindung sonst beliebig lange halten
            System.Threading.Timer deadline = new System.Threading.Timer(delegate { try { c.Close(); } catch { } }, null, 30000, Timeout.Infinite);
            try
            {
                using (c)
                {
                    c.ReceiveTimeout = 15000;
                    c.SendTimeout = 30000;
                    IPAddress remote = ((IPEndPoint)c.Client.RemoteEndPoint).Address;
                    if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
                    if (!(AppSettings.Current.WebInternet && https) && !WebAuth.IsLocal(remote))
                        return; // ohne Internet-Option (und ohne HTTPS) nur Heimnetz und VPN: Verbindung sofort schließen
                    Stream ns = c.GetStream();
                    if (https)
                    {
                        // erstes Byte 0x16 = TLS-Handshake; sonst normale HTTP-Anfrage -> auf https umleiten
                        int first = ns.ReadByte();
                        if (first < 0) return;
                        ns = new PrefixStream(ns, (byte)first);
                        if (first != 0x16)
                        {
                            WebRequest_ plain = ReadRequest(ns);
                            if (plain == null) return;
                            string host;
                            plain.Headers.TryGetValue("Host", out host);
                            host = SafeHost(host);
                            WebResponse_ redirect = WebResponse_.Bytes("text/plain; charset=utf-8", new byte[0]);
                            redirect.Status = 301;
                            redirect.ExtraHeaders.Add("Location: https://" + (host.Length > 0 ? host : HttpsHost() + ":" + Port) + "/");
                            Write(ns, redirect);
                            return;
                        }
                        X509Certificate2 cert;
                        try { cert = CertProvider.Get(); }
                        catch (Exception ex)
                        {
                            LastError = "HTTPS: " + ex.Message; // z. B. Zertifikat abgelaufen oder entfernt
                            return;
                        }
                        SslStream ssl = new SslStream(ns, false);
                        ssl.AuthenticateAsServer(cert, false, (SslProtocols)3072, false); // nur TLS 1.2 (1.0/1.1 gelten als unsicher)
                        ns = ssl;
                    }
                    WebRequest_ rq = ReadRequest(ns);
                    if (rq == null) return;
                    deadline.Change(Timeout.Infinite, Timeout.Infinite); // Anfrage vollständig da; fürs Senden gilt unten eine eigene Frist
                    rq.Remote = remote.ToString();
                    RequestTls = ns is SslStream;
                    WebResponse_ rs;
                    try { rs = WebApi.Handle(rq); }
                    catch (Exception ex) { rs = WebResponse_.Error(500, ex.Message); }
                    deadline.Change(120000, Timeout.Infinite); // auch ein absichtlich langsamer Empfänger hält die Verbindung nicht beliebig lange
                    Write(ns, rs);
                    ns.Close();
                }
            }
            catch { }
            finally { deadline.Dispose(); }
        }

        static string SafeHost(string host)
        {
            if (string.IsNullOrEmpty(host)) return "";
            foreach (char ch in host)
                if (!(char.IsLetterOrDigit(ch) || ch == '.' || ch == '-' || ch == ':' || ch == '[' || ch == ']')) return "";
            return host;
        }

        static WebRequest_ ReadRequest(Stream s)
        {
            // Kopfzeilen bis zur Leerzeile lesen (höchstens 32 KB)
            MemoryStream head = new MemoryStream();
            int state = 0;
            while (state < 4)
            {
                int b = s.ReadByte();
                if (b < 0) return null;
                head.WriteByte((byte)b);
                if (head.Length > 32768) return null;
                if ((state == 0 || state == 2) && b == '\r') state++;
                else if ((state == 1 || state == 3) && b == '\n') state++;
                else state = b == '\r' ? 1 : 0;
            }
            string[] lines = Encoding.ASCII.GetString(head.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] first = lines[0].Split(' ');
            if (first.Length < 2) return null;
            WebRequest_ rq = new WebRequest_();
            rq.Method = first[0].ToUpperInvariant();
            rq.Path = first[1];
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0) rq.Headers[lines[i].Substring(0, colon).Trim()] = lines[i].Substring(colon + 1).Trim();
            }
            string cl;
            int len;
            if (rq.Headers.TryGetValue("Content-Length", out cl) && int.TryParse(cl, out len) && len > 0)
            {
                if (len > 1024 * 1024) return null;
                byte[] body = new byte[len];
                int got = 0;
                while (got < len)
                {
                    int n = s.Read(body, got, len - got);
                    if (n <= 0) return null;
                    got += n;
                }
                rq.Body = body;
            }
            return rq;
        }

        static readonly Dictionary<int, string> Reasons = new Dictionary<int, string>
        {
            { 200, "OK" }, { 301, "Moved Permanently" }, { 400, "Bad Request" }, { 401, "Unauthorized" }, { 403, "Forbidden" }, { 404, "Not Found" },
            { 409, "Conflict" }, { 429, "Too Many Requests" }, { 500, "Internal Server Error" }
        };

        static void Write(Stream s, WebResponse_ rs)
        {
            string reason;
            if (!Reasons.TryGetValue(rs.Status, out reason)) reason = "OK";
            StringBuilder h = new StringBuilder();
            h.Append("HTTP/1.1 ").Append(rs.Status).Append(' ').Append(reason).Append("\r\n");
            h.Append("Content-Type: ").Append(rs.ContentType).Append("\r\n");
            h.Append("Content-Length: ").Append(rs.Body.Length).Append("\r\n");
            h.Append("Connection: close\r\n");
            h.Append("Cache-Control: no-store\r\n");
            h.Append("X-Content-Type-Options: nosniff\r\n");
            h.Append("X-Frame-Options: DENY\r\n");
            h.Append("Referrer-Policy: no-referrer\r\n");
            h.Append("Content-Security-Policy: default-src 'self'; img-src 'self' data:; style-src 'self'; script-src 'self'; frame-ancestors 'none'\r\n");
            foreach (string x in rs.ExtraHeaders) h.Append(x).Append("\r\n");
            h.Append("\r\n");
            byte[] hb = Encoding.UTF8.GetBytes(h.ToString());
            s.Write(hb, 0, hb.Length);
            s.Write(rs.Body, 0, rs.Body.Length);
            s.Flush();
        }

        // ---------- eingebettete Dateien ----------

        static readonly Dictionary<string, byte[]> Cache = new Dictionary<string, byte[]>();

        public static byte[] Resource(string name)
        {
            lock (Cache)
            {
                byte[] b;
                if (Cache.TryGetValue(name, out b)) return b;
                using (Stream rs = typeof(WebServer).Assembly.GetManifestResourceStream(name))
                {
                    if (rs == null) return null;
                    MemoryStream ms = new MemoryStream();
                    rs.CopyTo(ms);
                    b = ms.ToArray();
                }
                Cache[name] = b;
                return b;
            }
        }

        static byte[] _icon;

        public static byte[] AppIconPng()
        {
            if (_icon != null) return _icon;
            Image img = AppImages.AppIcon(256);
            if (img == null) return null;
            using (img)
            using (Bitmap b = new Bitmap(img, 192, 192))
            using (MemoryStream ms = new MemoryStream())
            {
                b.Save(ms, ImageFormat.Png);
                _icon = ms.ToArray();
            }
            return _icon;
        }
    }

    /// <summary>Anmeldung der Webseite: Kennwort, Sitzungen (30 Tage), Schutz gegen Durchprobieren.</summary>
    public static class WebAuth
    {
        const int SessionDays = 30;
        /// <summary>Über HTTP gilt eine Anmeldung höchstens so lange (Sitzungs-Cookie, Regel vom 22.12.2026).</summary>
        const int HttpSessionHours = 12;

        /// <summary>
        /// Eintrag „SHA256(Token)|Ablauf-Ticks|h“ (über HTTP vergeben) bzw. „…|s“ (über HTTPS) lesen. Jeder Eintrag trägt
        /// den Transport ausdrücklich; Einträge im alten Format ohne Kennzeichen (bis 1.162, HTTP und HTTPS nicht
        /// unterscheidbar) gelten als unlesbar und damit als widerrufen (Sicherheitsbefund „Mittel“ vom 22.12.2026) –
        /// alle Handys melden sich nach dem Update einmal neu an.
        /// </summary>
        static bool ParseSession(string e, out string hash, out long ticks, out bool http)
        {
            hash = null; ticks = 0; http = false;
            if (string.IsNullOrEmpty(e)) return false;
            string[] parts = e.Split('|');
            if (parts.Length != 3 || parts[0].Length == 0) return false;
            if (parts[2] == "h") http = true;
            else if (parts[2] != "s") return false;
            if (!long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks)) return false;
            hash = parts[0];
            return true;
        }
        static readonly Dictionary<string, int> Fails = new Dictionary<string, int>();
        static readonly Dictionary<string, DateTime> LockedUntil = new Dictionary<string, DateTime>();
        static readonly object LoginGate = new object();

        static string Hash(string token)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(token))).Replace("-", "");
        }

        static bool SlowEquals(string a, string b)
        {
            byte[] x = Encoding.UTF8.GetBytes(a ?? ""), y = Encoding.UTF8.GetBytes(b ?? "");
            int diff = x.Length ^ y.Length;
            for (int i = 0; i < x.Length && i < y.Length; i++) diff |= x[i] ^ y[i];
            return diff == 0;
        }

        // ---------- Schutz gegen Durchprobieren ----------
        //   5 Fehlversuche von einer Adresse      -> diese Adresse 10 Minuten gesperrt
        //   15 Fehlversuche von außen in 1 Stunde -> Anmeldung von außen 1 Stunde gesperrt (Heimnetz geht weiter)

        const int FailsPerAddress = 5, AddressLockMinutes = 10, ExternalFailsPerHour = 15, ExternalLockMinutes = 60;
        static readonly List<DateTime> externalFails = new List<DateTime>();
        static DateTime externalLockedUntil;

        /// <summary>Bis wann die Anmeldung von außen gesperrt ist (UTC; in der Vergangenheit = nicht gesperrt).</summary>
        public static DateTime ExternalLockedUntil { get { lock (Fails) return externalLockedUntil; } }

        /// <summary>Heimnetz, VPN oder dieser PC: private IPv4-Bereiche, CGNAT/Tailscale, Link-Local, IPv6 ULA.</summary>
        public static bool IsLocal(IPAddress a)
        {
            if (a == null) return false;
            if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
            if (IPAddress.IsLoopback(a)) return true;
            byte[] b = a.GetAddressBytes();
            if (a.AddressFamily == AddressFamily.InterNetwork)
                return b[0] == 10 || (b[0] == 172 && (b[1] & 0xF0) == 16) || (b[0] == 192 && b[1] == 168) ||
                       (b[0] == 169 && b[1] == 254) || (b[0] == 100 && (b[1] & 0xC0) == 64);
            if (a.AddressFamily == AddressFamily.InterNetworkV6)
                return (b[0] & 0xFE) == 0xFC || (b[0] == 0xFE && (b[1] & 0xC0) == 0x80);
            return false;
        }

        static bool IsLocal(string remote)
        {
            IPAddress a;
            return IPAddress.TryParse(remote, out a) && IsLocal(a);
        }

        /// <summary>Gesperrt? Dann Wartezeit in Sekunden, sonst 0. Aufruf innerhalb von lock (Fails).</summary>
        static int LockSeconds(string remote)
        {
            DateTime now = DateTime.UtcNow, until;
            DateTime end = DateTime.MinValue;
            if (LockedUntil.TryGetValue(remote, out until) && until > now) end = until;
            if (!IsLocal(remote) && externalLockedUntil > now && externalLockedUntil > end) end = externalLockedUntil;
            return end > now ? (int)Math.Ceiling((end - now).TotalSeconds) : 0;
        }

        /// <summary>Fehlversuch zählen. Liefert die Wartezeit, falls jetzt gesperrt wird. Aufruf innerhalb von lock (Fails).</summary>
        static int RegisterFail(string remote)
        {
            DateTime now = DateTime.UtcNow;
            int wait = 0;
            int n;
            Fails.TryGetValue(remote, out n);
            if (++n >= FailsPerAddress)
            {
                LockedUntil[remote] = now.AddMinutes(AddressLockMinutes);
                Fails.Remove(remote);
                wait = AddressLockMinutes * 60;
            }
            else Fails[remote] = n;
            if (!IsLocal(remote))
            {
                externalFails.RemoveAll(t => t < now.AddHours(-1));
                externalFails.Add(now);
                if (externalFails.Count >= ExternalFailsPerHour)
                {
                    externalLockedUntil = now.AddMinutes(ExternalLockMinutes);
                    externalFails.Clear();
                    wait = ExternalLockMinutes * 60;
                }
            }
            // abgelaufene Einträge aufräumen, damit viele verschiedene Adressen den Speicher nicht füllen
            if (LockedUntil.Count + Fails.Count > 2000)
            {
                foreach (string k in new List<string>(LockedUntil.Keys)) if (LockedUntil[k] < now) LockedUntil.Remove(k);
                if (Fails.Count > 1000) Fails.Clear();
            }
            return wait;
        }

        static void RegisterSuccess(string remote)
        {
            Fails.Remove(remote);
            LockedUntil.Remove(remote);
        }

        /// <summary>Liefert einen neuen Sitzungsschlüssel oder null. waitSeconds &gt; 0 bei Sperre.</summary>
        public static string Login(string remote, string password, out int waitSeconds)
        {
            // Anmeldungen nacheinander prüfen, damit parallele Versuche die Sperre nicht umgehen
            lock (LoginGate) return LoginLocked(remote, password, out waitSeconds);
        }

        static string LoginLocked(string remote, string password, out int waitSeconds)
        {
            lock (Fails)
            {
                waitSeconds = LockSeconds(remote);
                if (waitSeconds > 0) return null;
            }
            AppSettings s = AppSettings.Current;
            string stored = Secret.Unprotect(s.WebPass);
            if (stored.Length == 0 || !SlowEquals(stored, password))
            {
                Thread.Sleep(800);
                lock (Fails) waitSeconds = RegisterFail(remote);
                return null;
            }
            lock (Fails) RegisterSuccess(remote);
            return NewSession();
        }

        public static bool Valid(string token)
        {
            if (string.IsNullOrEmpty(token)) return false;
            AppSettings s = AppSettings.Current;
            string h = Hash(token);
            // über HTTP gelten nur Anmeldungen, die über HTTP mit kurzer Laufzeit vergeben wurden; ältere, länger gültige
            // Anmeldungen (auch über HTTPS vergebene) müssen sich dort einmal neu anmelden
            bool overHttp = !WebServer.RequestTls;
            long now = DateTime.UtcNow.Ticks, maxHttp = TimeSpan.FromHours(HttpSessionHours).Ticks;
            lock (s.WebSessions)
            {
                foreach (string e in s.WebSessions)
                {
                    string eh;
                    long ticks;
                    bool http;
                    if (!ParseSession(e, out eh, out ticks, out http)) continue;
                    if (ticks <= now || !SlowEquals(eh, h)) continue;
                    if (overHttp && (!http || ticks - now > maxHttp)) continue;
                    if (!overHttp && http) continue; // über HTTP vergeben: über HTTPS nie gültig
                    return true;
                }
            }
            return false;
        }

        public static void Logout(string token)
        {
            if (string.IsNullOrEmpty(token)) return;
            AppSettings s = AppSettings.Current;
            string h = Hash(token);
            lock (s.WebSessions) s.WebSessions.RemoveAll(e => e.StartsWith(h + "|"));
            s.Save();
        }

        /// <summary>Alle Geräte abmelden (z. B. nach Kennwortänderung).</summary>
        public static void LogoutAll()
        {
            AppSettings s = AppSettings.Current;
            lock (s.WebSessions) s.WebSessions.Clear();
            s.Save();
        }

        static void Cleanup(AppSettings s)
        {
            long now = DateTime.UtcNow.Ticks;
            s.WebSessions.RemoveAll(delegate (string e)
            {
                string eh;
                long ticks;
                bool http;
                return !ParseSession(e, out eh, out ticks, out http) || ticks < now;
            });
            while (s.WebSessions.Count > 20) s.WebSessions.RemoveAt(0);
        }

        /// <summary>
        /// Getrennte Namen je Transport (Regel vom 22.12.2026): Browser ersetzen ein vorhandenes Secure-Cookie über HTTP nicht
        /// durch eines mit gleichem Namen, nach dem Wechsel von HTTPS auf HTTP schlüge die Anmeldung sonst fehl. „__Host-“:
        /// nur über HTTPS setzbar und nur für genau diesen Host.
        /// </summary>
        public static string CookieName { get { return WebServer.RequestTls ? "__Host-sp" : "sp-http"; } }

        /// <summary>Beim An- und Abmelden: die Cookies des anderen Wegs und bis 1.168 („sp“) entfernen.</summary>
        static string[] OldCookies { get { return WebServer.RequestTls ? new[] { "sp-http", "sp" } : new[] { "__Host-sp", "sp" }; } }

        public static void AddCookies(List<string> headers, string token)
        {
            headers.Add(CookieHeader(token ?? "", token == null));
            foreach (string name in OldCookies)
                headers.Add("Set-Cookie: " + name + "=; Path=/; HttpOnly; SameSite=Strict; Max-Age=0" + (WebServer.RequestTls ? "; Secure" : ""));
        }

        static string CookieHeader(string token, bool clear)
        {
            // über HTTP ein Sitzungs-Cookie ohne Max-Age (gilt bis zum Schließen des Browsers, Regel vom 22.12.2026)
            bool tls = WebServer.RequestTls;
            string age = clear ? "; Max-Age=0" : tls ? "; Max-Age=" + (SessionDays * 86400).ToString(CultureInfo.InvariantCulture) : "";
            return "Set-Cookie: " + CookieName + "=" + (clear ? "" : token) + "; Path=/; HttpOnly; SameSite=Strict" + age +
                   (tls ? "; Secure" : "");
        }

        // ---------- Koppeln per QR-Code ----------

        static string pairHash;
        static DateTime pairUntil;

        /// <summary>Neuer Einmal-Code für den QR-Code (10 Minuten gültig, ersetzt einen älteren Code).</summary>
        public static string NewPairCode()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            byte[] raw = new byte[20];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(raw);
            StringBuilder sb = new StringBuilder();
            foreach (byte b in raw) sb.Append(chars[b % chars.Length]);
            string code = sb.ToString();
            lock (Fails)
            {
                pairHash = Hash(code);
                pairUntil = DateTime.UtcNow.AddMinutes(10);
            }
            return code;
        }

        /// <summary>Angezeigten Einmal-Code ungültig machen (z. B. wenn die Einstellungen geschlossen werden).</summary>
        public static void CancelPairCode()
        {
            lock (Fails) pairHash = null;
        }

        /// <summary>Löst einen Einmal-Code gegen eine Sitzung ein (null bei falschem oder abgelaufenem Code).</summary>
        public static string Pair(string remote, string code, out int waitSeconds)
        {
            lock (LoginGate)
            {
                lock (Fails)
                {
                    waitSeconds = LockSeconds(remote);
                    if (waitSeconds > 0) return null;
                    bool ok = pairHash != null && DateTime.UtcNow < pairUntil && SlowEquals(pairHash, Hash((code ?? "").Trim().ToUpperInvariant()));
                    if (ok)
                    {
                        pairHash = null; // nur einmal gültig
                        RegisterSuccess(remote);
                        return NewSession();
                    }
                    waitSeconds = RegisterFail(remote);
                }
                Thread.Sleep(800); // außerhalb der Sperre warten, damit die Oberfläche nicht hängt
                return null;
            }
        }

        /// <summary>Alle über HTTP vergebenen und alle nicht gekennzeichneten Anmeldungen widerrufen (beim Wechsel auf HTTPS).</summary>
        public static void DropHttpSessions()
        {
            AppSettings s = AppSettings.Current;
            int removed;
            lock (s.WebSessions)
            {
                removed = s.WebSessions.RemoveAll(delegate (string e)
                {
                    string eh;
                    long ticks;
                    bool http;
                    return !ParseSession(e, out eh, out ticks, out http) || http;
                });
            }
            if (removed > 0) s.Save();
        }

        static string NewSession()
        {
            AppSettings s = AppSettings.Current;
            byte[] raw = new byte[32];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(raw);
            string token = BitConverter.ToString(raw).Replace("-", "").ToLowerInvariant();
            lock (s.WebSessions)
            {
                Cleanup(s);
                bool http = !WebServer.RequestTls;
                DateTime until = http ? DateTime.UtcNow.AddHours(HttpSessionHours) : DateTime.UtcNow.AddDays(SessionDays);
                s.WebSessions.Add(Hash(token) + "|" + until.Ticks.ToString(CultureInfo.InvariantCulture) + (http ? "|h" : "|s"));
            }
            s.Save();
            return token;
        }
    }

    /// <summary>Analyse und Abgleich, die über die Webseite gestartet wurden (je Aufgabe ein Zustand).</summary>
    /// <summary>
    /// "Gruppe synchronisieren" vom Handy: die aktiven Aufgaben einer Gruppe nacheinander, wie "Alle synchronisieren"
    /// am PC (Konflikte werden übersprungen, bei auffällig vielen Löschungen wird eine Aufgabe nicht ausgeführt).
    /// </summary>
    public static class GroupRun
    {
        static readonly object Gate = new object();
        static string group, status = "", result;
        static bool busy, resultBad;
        public static volatile bool Cancel;

        public static Dictionary<string, object> Info()
        {
            lock (Gate)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["busy"] = busy;
                d["group"] = group ?? "";
                d["status"] = busy ? status : (result ?? "");
                d["bad"] = resultBad;
                return d;
            }
        }

        public static string Start(string g)
        {
            g = (g ?? "").Trim();
            List<SyncJob> jobs = Store.LoadJobs().Where(j => !j.Disabled &&
                string.Equals((j.Group ?? "").Trim(), g, StringComparison.OrdinalIgnoreCase)).ToList();
            if (jobs.Count == 0) return L.T("In dieser Gruppe gibt es keine aktive Aufgabe.");
            lock (Gate)
            {
                if (busy) return L.F("Es läuft schon eine Gruppe ({0}).", group);
                busy = true;
                group = g.Length == 0 ? L.T("Ohne Gruppe") : g;
                status = L.T("Starte …");
                result = null;
                Cancel = false;
            }
            L.Language lang = L.ThreadLanguage; // Sprache der Anfrage auch im Hintergrundlauf
            Thread t = new Thread(delegate ()
            {
                L.SetThreadLanguage(lang);
                int ok = 0, bad = 0, n = 0;
                foreach (SyncJob j in jobs)
                {
                    if (Cancel) break;
                    n++;
                    string prefix = "(" + n + "/" + jobs.Count + ") " + j.Name + ": ";
                    lock (Gate) status = prefix + "…";
                    HistoryEntry h;
                    try
                    {
                        h = Runner.Run(j, false, delegate { return Cancel; },
                            delegate (string s) { lock (Gate) status = prefix + s; });
                    }
                    catch (Exception ex) { h = Runner.Crash(j, false, ex); }
                    if (h != null && h.IsOk) ok++; else bad++;
                }
                lock (Gate)
                {
                    busy = false;
                    resultBad = bad > 0;
                    result = (Cancel ? L.T("Abgebrochen") : L.T("Fertig")) + ". " + L.F("{0} ohne Fehler, {1} mit Fehlern oder Hinweisen.", ok, bad);
                }
            });
            t.IsBackground = true;
            t.Start();
            return null;
        }
    }

    public class RemoteRun
    {
        public string JobId;
        /// <summary>leer, analyse, bereit, sync, fertig, fehler</summary>
        public string Phase = "leer";
        public string Status = "";
        public volatile int ProgI, ProgN;
        public volatile bool Cancel;
        public Analysis An;
        public string Error;
        public string Result;
        public bool ResultBad;
        public int Version;
        public DateTime AnalyzedAt;
        /// <summary>Prüfwert der Aufgabeneinstellungen, mit denen die Analyse lief (JobSeal.SettingsHash).</summary>
        public string JobKey;

        /// <summary>
        /// Passt die Analyse noch zur gespeicherten Aufgabe? Wurde die Aufgabe danach am PC geändert (andere Ordner,
        /// Modus, Filter …), gehört der Plan zu einem alten Stand und darf nicht mehr laufen.
        /// </summary>
        public bool Matches(SyncJob current)
        {
            return An != null && JobKey != null && current != null && JobKey == JobSeal.SettingsHash(current);
        }

        static readonly Dictionary<string, RemoteRun> Runs = new Dictionary<string, RemoteRun>();

        public static RemoteRun Get(string jobId, bool create)
        {
            lock (Runs)
            {
                RemoteRun r;
                if (!Runs.TryGetValue(jobId, out r) && create)
                {
                    r = new RemoteRun();
                    r.JobId = jobId;
                    Runs[jobId] = r;
                }
                return r;
            }
        }

        public bool Busy { get { return Phase == "analyse" || Phase == "sync"; } }

        public static bool SomeBusy
        {
            get
            {
                lock (Runs) return Runs.Values.Any(r => r.Busy);
            }
        }

        public void StartAnalysis(SyncJob job, bool thenSync)
        {
            StartAnalysis(job, thenSync, false);
        }

        public void StartAnalysis(SyncJob job, bool thenSync, bool keepResult)
        {
            lock (this)
            {
                if (Busy) return;
                if (!keepResult) { Result = null; ResultBad = false; }
                AnalyzedAt = DateTime.UtcNow;
                JobKey = JobSeal.SettingsHash(job);
                Phase = "analyse";
                Status = L.T("Analysiere …");
                Error = null;
                Cancel = false;
                ProgI = ProgN = 0;
                Version++;
            }
            L.Language lang = L.ThreadLanguage;
            Thread t = new Thread(delegate ()
            {
                L.SetThreadLanguage(lang);
                Analysis an = null;
                try
                {
                    an = Engine.Analyze(job, delegate { return Cancel; }, delegate (string s) { Status = s; });
                    Runner.RecordUpToDate(an);
                }
                catch (Exception ex)
                {
                    lock (this)
                    {
                        An = null;
                        Phase = "fehler";
                        Error = ex is OperationCanceledException ? L.T("Analyse abgebrochen") : ex.Message;
                        Status = "";
                        Version++;
                    }
                    return;
                }
                // gespeicherten Stand der Aufgabe vorher lesen (Dateizugriff nicht unter der Sperre); wurde sie während
                // der Analyse am PC geändert, nicht automatisch abgleichen
                SyncJob saved = null;
                if (thenSync) { try { saved = Store.LoadJobs().FirstOrDefault(x => x.Id == job.Id); } catch { } }
                // Plan veröffentlichen, prüfen und automatisch starten ohne Unterbrechung unter derselben Sperre: Sonst
                // könnte eine andere Anfrage (z. B. „choose“) dazwischen die Auswahl ändern, und es liefe ein Plan, der
                // so nicht geprüft wurde. StartSync wechselt noch unter dieser Sperre auf „sync“ (Monitor ist
                // wiedereintrittsfähig), danach nimmt „choose“ keine Änderungen mehr an.
                lock (this)
                {
                    An = an;
                    Phase = "bereit";
                    Status = L.T("Analyse abgeschlossen") + " · " + Fmt.Duration(an.Seconds);
                    Version++;
                    bool sync = thenSync && (an.CountActive > 0 || (job.ScriptsAlways && an.CountUnknown == 0)) &&
                                an.CountConflicts == 0 && Engine.SafetyCheck(an) == null;
                    if (thenSync && !sync && an.CountActive > 0)
                        Status = an.CountConflicts > 0 ? L.T("Es gibt Konflikte – bitte prüfen und dann synchronisieren.") : L.T("Ungewöhnlich viele Löschungen – bitte prüfen.");
                    if (sync && saved != null && saved.Disabled)
                    {
                        // während der Analyse am PC deaktiviert: nur das Ergebnis zeigen, nicht abgleichen
                        sync = false;
                        Status = L.T("Die Aufgabe ist deaktiviert.");
                    }
                    else if (sync && !Matches(saved))
                    {
                        sync = false;
                        Status = L.T("Die Aufgabe wurde seit der Analyse geändert – bitte neu analysieren.");
                    }
                    if (sync) StartSync(job, an);
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        public void StartSync(SyncJob job)
        {
            StartSync(job, null);
        }

        /// <summary>Startet den Abgleich mit dem aktuellen Plan; mit <paramref name="expected"/> nur, wenn genau dieser Plan noch gilt.</summary>
        public void StartSync(SyncJob job, Analysis expected)
        {
            Analysis current;
            lock (this)
            {
                if (Phase == "analyse" || Phase == "sync" || An == null) return;
                if (expected != null && !ReferenceEquals(An, expected)) return;
                current = An;
                Phase = "sync";
                Status = L.T("Synchronisiere …");
                Cancel = false;
                ProgI = 0;
                ProgN = current.CountActive;
                Version++;
            }
            L.Language lang = L.ThreadLanguage;
            Thread t = new Thread(delegate ()
            {
                L.SetThreadLanguage(lang);
                HistoryEntry h;
                try
                {
                    h = Runner.ExecuteAnalysis(current, false, delegate { return Cancel; },
                        delegate (int i, int n, string text) { ProgI = i; ProgN = n; Status = L.T("Synchronisiere …") + " " + text; });
                }
                catch (Exception ex) { h = Runner.Crash(job, false, ex); }
                string msg;
                if (h.Cancelled) msg = L.F("Abgebrochen nach {0} Kopien und {1} Löschungen", h.Copied, h.Deleted);
                else if (h.Errors > 0 && h.Copied == 0 && h.Deleted == 0 && !string.IsNullOrEmpty(h.Result) && h.Result.StartsWith("Fehler"))
                    msg = LogText.T(h.Result);
                else msg = L.F("Synchronisiert: {0} kopiert, {1}{2} gelöscht, {3} ({4})", h.Copied, "", h.Deleted, (h.Errors == 1 ? L.FC("{0} Fehler", "Einzahl", h.Errors) : L.F("{0} Fehler", h.Errors)), Fmt.Size(h.Bytes));
                lock (this)
                {
                    Result = msg;
                    ResultBad = !h.IsOk;
                    Phase = "fertig";
                    Version++;
                }
                // danach neu analysieren, damit der aktuelle Stand (Konflikte, Übersprungenes) sichtbar ist
                lock (this) Phase = "leer";
                // mit dem gespeicherten Stand der Aufgabe (sie kann inzwischen am PC geändert worden sein)
                SyncJob fresh = null;
                try { fresh = Store.LoadJobs().FirstOrDefault(x => x.Id == job.Id); } catch { }
                StartAnalysis(fresh ?? job, false, true);
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    /// <summary>Seiten und JSON-Schnittstelle der Webseite.</summary>
    public static class WebApi
    {
        /// <summary>Antwort in der Sprache der Seite (Kopfzeile X-Sprache); ohne Kopfzeile nach Einstellung bzw. Browser.</summary>
        public static WebResponse_ Handle(WebRequest_ rq)
        {
            L.SetThreadLanguage(RequestLanguage(rq));
            try { return HandleCore(rq); }
            finally { L.SetThreadLanguage(null); }
        }

        static L.Language RequestLanguage(WebRequest_ rq)
        {
            string h, al;
            rq.Headers.TryGetValue("X-Sprache", out h);
            rq.Headers.TryGetValue("Accept-Language", out al);
            return L.RequestLanguage(h, al);
        }

        /// <summary>app.js mit vorangestellter Spracheinstellung (Code der Sprache oder Auto = Browser).</summary>
        static WebResponse_ AppJs()
        {
            WebResponse_ r = Static("web.app.js", "text/javascript; charset=utf-8");
            if (r.Status != 200) return r;
            byte[] pre = Encoding.UTF8.GetBytes("var SP_LANG_SETTING = \"" + L.ParseSetting(AppSettings.Current.Language) + "\";\n");
            byte[] js = r.Body;
            int skip = js.Length >= 3 && js[0] == 0xEF && js[1] == 0xBB && js[2] == 0xBF ? 3 : 0;
            byte[] all = new byte[pre.Length + js.Length - skip];
            Buffer.BlockCopy(pre, 0, all, 0, pre.Length);
            Buffer.BlockCopy(js, skip, all, pre.Length, js.Length - skip);
            r.Body = all;
            return r;
        }

        static WebResponse_ HandleCore(WebRequest_ rq)
        {
            string path = rq.Path;
            int q = path.IndexOf('?');
            if (q >= 0) path = path.Substring(0, q);

            // Öffentlich: Seite, Skript, Gestaltung, Bilder, Anmeldung
            if (rq.Method == "GET")
            {
                switch (path)
                {
                    case "/": case "/index.html": return Static("web.index.html", "text/html; charset=utf-8");
                    case "/app.js": return AppJs();
                    case "/app.css": return Static("web.app.css", "text/css; charset=utf-8");
                    case "/theme.css": return WebResponse_.Bytes("text/css; charset=utf-8", Encoding.UTF8.GetBytes(ThemeCss()));
                    case "/logo.png": return Png(WebServer.Resource("GS-Logo.png"));
                    case "/icon.png": return Png(WebServer.AppIconPng());
                    case "/manifest.json": return WebResponse_.Bytes("application/manifest+json; charset=utf-8", Encoding.UTF8.GetBytes(Manifest()));
                }
            }
            if (rq.Method == "POST" && !rq.Headers.ContainsKey("X-Sync-Pilot"))
                return WebResponse_.Error(403, L.T("Ungültige Anfrage."));
            if (rq.Method == "POST" && path == "/api/login") return Login(rq);
            if (rq.Method == "POST" && path == "/api/pair") return Pair(rq);

            string token = rq.Cookie(WebAuth.CookieName);
            if (!WebAuth.Valid(token)) return WebResponse_.Error(401, L.T("Bitte anmelden."));

            if (rq.Method == "POST" && path == "/api/logout")
            {
                WebAuth.Logout(token);
                WebResponse_ r = WebResponse_.Json(new Dictionary<string, object>());
                WebAuth.AddCookies(r.ExtraHeaders, null);
                return r;
            }
            if (rq.Method == "GET" && path == "/api/state") return State();
            if (rq.Method == "GET" && path == "/api/history") return History();
            if (rq.Method == "GET" && path.StartsWith("/api/log/")) return Log(Uri.UnescapeDataString(path.Substring(9)));

            if (rq.Method == "POST" && path == "/api/group/sync")
            {
                object g;
                ParseBody(rq).TryGetValue("group", out g);
                string err = GroupRun.Start(g as string ?? "");
                if (err != null) return WebResponse_.Error(409, err);
                return WebResponse_.Json(GroupRun.Info());
            }
            if (rq.Method == "POST" && path == "/api/group/cancel")
            {
                GroupRun.Cancel = true;
                return WebResponse_.Json(GroupRun.Info());
            }

            if (path.StartsWith("/api/jobs/"))
            {
                string[] parts = path.Substring(10).Split('/');
                if (parts.Length != 2) return WebResponse_.Error(404, L.T("Unbekannt."));
                SyncJob job = Store.LoadJobs().FirstOrDefault(j => j.Id == parts[0]);
                if (job == null) return WebResponse_.Error(404, L.T("Aufgabe nicht gefunden."));
                RemoteRun run = RemoteRun.Get(job.Id, true);
                Dictionary<string, object> body = ParseBody(rq);
                switch (rq.Method + " " + parts[1])
                {
                    case "GET analysis": return AnalysisJson(job, run);
                    case "POST analyze":
                        run.StartAnalysis(job, Flag(body, "sync") && !job.Disabled); // deaktiviert: nur analysieren
                        return AnalysisJson(job, run);
                    case "POST sync":
                        // Prüfen und Starten unter derselben Sperre: dazwischen darf keine andere Anfrage die Auswahl ändern
                        // (sonst liefe ein Plan, der so nicht freigegeben wurde). Mit „rev“ nur den Stand, den das Handy zeigt.
                        lock (run)
                        {
                            if (job.Disabled) return WebResponse_.Error(409, L.T("Die Aufgabe ist deaktiviert."));
                            if (run.An == null) return WebResponse_.Error(409, L.T("Bitte zuerst analysieren."));
                            // die Analyse gehört zu genau diesem Stand der Aufgabe (z. B. Ordner); geändert = neu analysieren
                            if (!run.Matches(job)) return WebResponse_.Error(409, L.T("Die Aufgabe wurde seit der Analyse geändert – bitte neu analysieren."));
                            object rev;
                            bool hasRev = body.TryGetValue("rev", out rev) && rev is int && (int)rev >= 0;
                            if (hasRev && (int)rev != run.Version)
                                return WebResponse_.Error(409, L.T("Die Liste hat sich geändert – bitte noch einmal prüfen."));
                            if ((DateTime.UtcNow - run.AnalyzedAt).TotalMinutes > 15)
                                return WebResponse_.Error(409, L.T("Die Analyse ist älter als 15 Minuten – bitte neu analysieren."));
                            string warn = Engine.SafetyCheck(run.An);
                            // „Trotzdem“ gilt nur für genau den Stand, zu dem die Warnung kam (rev aus der Warnung), sonst neu fragen
                            if (warn != null && (!Flag(body, "force") || !hasRev))
                            {
                                Dictionary<string, object> d = new Dictionary<string, object>();
                                d["confirm"] = L.T("Achtung") + ": " + warn + ". " + L.T("Trotzdem synchronisieren?");
                                d["rev"] = run.Version;
                                WebResponse_ r = WebResponse_.Json(d);
                                r.Status = 409;
                                return r;
                            }
                            run.StartSync(job); // gleiche Sperre (Monitor ist wiedereintrittsfähig), Wechsel auf „sync“ sofort
                        }
                        return AnalysisJson(job, run);
                    case "POST cancel":
                        run.Cancel = true;
                        return AnalysisJson(job, run);
                    case "POST choose":
                        return Choose(job, run, body);
                }
            }
            return WebResponse_.Error(404, L.T("Unbekannt."));
        }

        static WebResponse_ Static(string name, string type)
        {
            byte[] b = WebServer.Resource(name);
            return b == null ? WebResponse_.Error(404, "Fehlt: " + name) : WebResponse_.Bytes(type, b);
        }

        static WebResponse_ Png(byte[] b)
        {
            return b == null ? WebResponse_.Error(404, L.T("Bild fehlt.")) : WebResponse_.Bytes("image/png", b);
        }

        static Dictionary<string, object> ParseBody(WebRequest_ rq)
        {
            if (rq.Body.Length == 0) return new Dictionary<string, object>();
            try { return WebServer.Json.Deserialize<Dictionary<string, object>>(rq.BodyText) ?? new Dictionary<string, object>(); }
            catch { return new Dictionary<string, object>(); }
        }

        static bool Flag(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v is bool && (bool)v;
        }

        static WebResponse_ Login(WebRequest_ rq)
        {
            Dictionary<string, object> body = ParseBody(rq);
            object pw;
            body.TryGetValue("password", out pw);
            int wait;
            string token = WebAuth.Login(rq.Remote, pw as string ?? "", out wait);
            if (token == null)
            {
                WebResponse_ e = WebResponse_.Error(wait > 0 ? 429 : 401,
                    wait > 0 ? L.F("Zu viele Fehlversuche. Bitte in {0} Minute(n) erneut versuchen.", Math.Max(1, (wait + 59) / 60)) : L.T("Kennwort falsch."));
                return e;
            }
            WebResponse_ r = WebResponse_.Json(new Dictionary<string, object>());
            WebAuth.AddCookies(r.ExtraHeaders, token);
            return r;
        }

        static WebResponse_ Pair(WebRequest_ rq)
        {
            Dictionary<string, object> body = ParseBody(rq);
            object code;
            body.TryGetValue("code", out code);
            int wait;
            string token = WebAuth.Pair(rq.Remote, code as string ?? "", out wait);
            if (token == null)
                return WebResponse_.Error(wait > 0 ? 429 : 401, wait > 0 ? L.T("Zu viele Fehlversuche. Bitte später erneut versuchen.") : L.T("Der QR-Code ist abgelaufen oder wurde schon benutzt. Bitte in Sync Pilot einen neuen anzeigen."));
            WebResponse_ r = WebResponse_.Json(new Dictionary<string, object>());
            WebAuth.AddCookies(r.ExtraHeaders, token);
            return r;
        }

        // ---------- Daten ----------

        static string Kind(HistoryEntry h)
        {
            switch (TasksView.StatusKind(h))
            {
                case 1: return "ok";
                case 2: return "warn";
                case 3: return "err";
                default: return "none";
            }
        }

        static string Device(string key, string path)
        {
            string k = key == null || key == "Auto" ? Devices.Detect(path) : key;
            return k.ToLowerInvariant();
        }

        static WebResponse_ State()
        {
            List<SyncJob> jobs = Store.LoadJobs();
            List<HistoryEntry> history = Store.LoadHistory();
            List<object> list = new List<object>();
            foreach (SyncJob j in jobs)
            {
                HistoryEntry h = Store.LastRunOrState(history, j);
                string text;
                Color fg, bg;
                TasksView.Status(h, out text, out fg, out bg);
                RemoteRun run = RemoteRun.Get(j.Id, false);
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["id"] = j.Id;
                d["name"] = j.Name;
                d["a"] = j.FolderA;
                d["b"] = j.FolderB;
                d["devA"] = Device(j.DeviceA, j.FolderA);
                d["devB"] = Device(j.DeviceB, j.FolderB);
                d["mode"] = j.Mode.ToString();
                d["modeText"] = j.ModeText;
                d["schedule"] = j.ScheduleText;
                d["conn"] = Connections.Key(Connections.Of(j));
                d["status"] = text;
                d["kind"] = Kind(h);
                d["last"] = h == null ? L.T("Noch nie") : Fmt.When(h.Start);
                d["busy"] = run != null && run.Busy;
                d["phase"] = run == null ? "leer" : run.Phase;
                d["running"] = Runner.IsRunning(j.Id); // z. B. Zeitplan, PC oder Gruppe
                d["group"] = string.IsNullOrWhiteSpace(j.Group) ? "" : j.Group.Trim();
                d["sched"] = j.Schedule != ScheduleKind.Manuell || j.HasEvents;
                d["disabled"] = j.Disabled;
                d["lastTs"] = h == null ? 0 : (long)(h.Start.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                d["nameA"] = j.ShortSide(true);   // eigene Bezeichnung oder kurzer Name aus dem Pfad
                d["nameB"] = j.ShortSide(false);
                d["named"] = true;
                list.Add(d);
            }
            Dictionary<string, object> r = new Dictionary<string, object>();
            r["version"] = Ui.DisplayVersion; // Anzeige nur Haupt.Neben
            r["pc"] = Environment.MachineName; // Info: "Verbunden mit"
            r["year"] = DateTime.Now.Year;
            r["jobs"] = list; // in der eigenen Reihenfolge (wie im Fenster)
            r["groups"] = TaskOrder.Ordered(jobs.Select(TaskOrder.KeyOf)); // Reihenfolge der Gruppen ("" = ohne Gruppe)
            r["groupRun"] = GroupRun.Info();
            return WebResponse_.Json(r);
        }

        static string Time(FileEntry e)
        {
            if (e == null) return "—";
            if (e.IsDir) return "";
            return e.Mtime.ToLocalTime().ToString(L.English ? "d MMM yy HH:mm" : "dd.MM.yy HH:mm", L.Culture);
        }

        static WebResponse_ AnalysisJson(SyncJob job, RemoteRun run)
        {
            Dictionary<string, object> r = new Dictionary<string, object>();
            lock (run)
            {
                r["phase"] = run.Phase;
                r["status"] = run.Status;
                r["progI"] = run.ProgI;
                r["progN"] = run.ProgN;
                r["error"] = run.Error;
                r["result"] = run.Result;
                r["resultBad"] = run.ResultBad;
                r["version"] = run.Version;
                Analysis an = run.An;
                bool plan = an != null && run.Phase != "analyse";
                // Solange ein Plan angezeigt wird, stammen Ordner und Modus aus genau diesem Plan, nicht aus der
                // inzwischen vielleicht geänderten Aufgabe
                SyncJob shown = plan && an.Job != null ? an.Job : job;
                r["name"] = job.Name;
                r["a"] = shown.FolderA;
                r["b"] = shown.FolderB;
                r["modeText"] = shown.ModeText;
                r["nameA"] = shown.SideName(true);
                r["nameB"] = shown.SideName(false);
                bool stale = plan && !run.Busy && !run.Matches(job);
                r["stale"] = stale;
                if (stale) r["status"] = L.T("Die Aufgabe wurde seit der Analyse geändert – bitte neu analysieren.");
                if (plan)
                {
                    r["filesA"] = an.FilesA;
                    r["filesB"] = an.FilesB;
                    r["sizeA"] = Fmt.Size(an.BytesA);
                    r["sizeB"] = Fmt.Size(an.BytesB);
                    r["active"] = an.CountActive;
                    r["transfer"] = Fmt.Size(an.TransferBytes);
                    r["conflicts"] = an.CountConflicts;
                    r["deletes"] = an.CountDeletes;
                    r["warn"] = Engine.SafetyCheck(an);
                    List<object> items = new List<object>();
                    int max = Math.Min(an.Actions.Count, 5000);
                    for (int i = 0; i < max; i++)
                    {
                        PlanItem it = an.Actions[i];
                        Dictionary<string, object> d = new Dictionary<string, object>();
                        d["i"] = i;
                        d["rel"] = it.IsDir ? it.Rel + "\\" : it.Rel;
                        d["dir"] = it.IsDir;
                        d["chosen"] = it.Chosen.ToString();
                        d["proposed"] = it.Proposed.ToString();
                        d["label"] = an.Job.Sides(Engine.ActionText(it.Chosen, it.IsDir));
                        d["reason"] = an.Job.Sides(it.Reason);
                        d["size"] = it.IsDir ? "Ordner" : Fmt.Size((it.A ?? it.B).Size);
                        d["ta"] = Time(it.A);
                        d["tb"] = Time(it.B);
                        d["hasA"] = it.A != null;
                        d["hasB"] = it.B != null;
                        d["noDelA"] = it.NoDeleteA;
                        d["noDelB"] = it.NoDeleteB;
                        items.Add(d);
                    }
                    r["items"] = items;
                    r["more"] = an.Actions.Count - max;
                }
            }
            return WebResponse_.Json(r);
        }

        static WebResponse_ Choose(SyncJob job, RemoteRun run, Dictionary<string, object> body)
        {
            lock (run)
            {
                if (run.An == null || run.Busy) return WebResponse_.Error(409, L.T("Gerade nicht möglich."));
                object action, items, rels;
                body.TryGetValue("action", out action);
                body.TryGetValue("items", out items);
                body.TryGetValue("rels", out rels);
                string a = action as string ?? "";
                System.Collections.IList idx = items as System.Collections.IList;
                System.Collections.IList names = rels as System.Collections.IList;
                if (idx == null || names == null || names.Count != idx.Count) return WebResponse_.Error(400, L.T("Keine Einträge gewählt."));
                // Erst alles prüfen (Stand und jeder Eintrag), dann alles auf einmal übernehmen: Eine abgelehnte Anfrage
                // ändert nichts – sonst gälte eine frühere Bestätigung für einen halb geänderten Plan
                object rev;
                if (body.TryGetValue("rev", out rev) && rev is int && (int)rev >= 0 && (int)rev != run.Version)
                    return WebResponse_.Error(409, L.T("Die Liste hat sich geändert – bitte erneut auswählen."));
                List<PlanItem> chosen = new List<PlanItem>();
                for (int n = 0; n < idx.Count; n++)
                {
                    object o = idx[n];
                    if (!(o is int)) continue;
                    int i = (int)o;
                    if (i < 0 || i >= run.An.Actions.Count) continue;
                    PlanItem it = run.An.Actions[i];
                    string rel = it.IsDir ? it.Rel + "\\" : it.Rel;
                    if (rel != names[n] as string) return WebResponse_.Error(409, L.T("Die Liste hat sich geändert – bitte erneut auswählen."));
                    chosen.Add(it);
                }
                ActionKind kind = ActionKind.Keine;
                bool proposal = a == "Vorschlag";
                if (!proposal && !Enum.TryParse(a, out kind)) return WebResponse_.Error(400, L.T("Unbekannte Aktion."));
                foreach (PlanItem it in chosen)
                {
                    if (proposal) it.Choose(it.Proposed);
                    else if (it.CanChoose(kind)) it.Choose(kind);
                }
                run.Version++;
            }
            return AnalysisJson(job, run);
        }

        static string Key(HistoryEntry h)
        {
            return h.Start.Ticks.ToString(CultureInfo.InvariantCulture) + "_" + (h.JobId ?? "");
        }

        static WebResponse_ History()
        {
            List<HistoryEntry> history = Store.LoadHistory();
            List<SyncJob> jobs = Store.LoadJobs();
            List<object> list = new List<object>();
            for (int i = history.Count - 1; i >= 0 && list.Count < 200; i--)
            {
                HistoryEntry h = history[i];
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["key"] = Key(h);
                d["when"] = Fmt.When(h.Start);
                d["job"] = h.JobName;
                // Ordner wie in der Aufgabenliste ("PC → NAS"), damit gleichnamige Aufgaben unterscheidbar sind
                SyncJob sj = jobs.FirstOrDefault(x => x.Id == h.JobId);
                d["sides"] = sj == null ? "" : sj.ShortSide(true) + (sj.Mode == SyncMode.Abgleichen ? " \u21C4 " : " \u2192 ") + sj.ShortSide(false);
                d["result"] = Fmt.Result(h);
                d["kind"] = Kind(h);
                d["copied"] = h.Copied;
                d["deleted"] = h.Deleted;
                d["conflicts"] = h.Conflicts;
                d["errors"] = h.Errors;
                d["duration"] = Fmt.Duration(h.Seconds);
                d["scheduled"] = h.Scheduled;
                d["hasLog"] = !string.IsNullOrEmpty(h.LogFile) && File.Exists(h.LogFile);
                list.Add(d);
            }
            Dictionary<string, object> r = new Dictionary<string, object>();
            r["runs"] = list;
            return WebResponse_.Json(r);
        }

        static WebResponse_ Log(string key)
        {
            HistoryEntry h = Store.LoadHistory().FirstOrDefault(x => Key(x) == key);
            if (h == null || string.IsNullOrEmpty(h.LogFile)) return WebResponse_.Error(404, L.T("Protokoll nicht gefunden."));
            // Nur Dateien aus dem Protokollordner ausliefern (am Handle geprüft); Textansicht und zerlegte Einträge kommen aus
            // demselben, begrenzten Lesevorgang.
            string head, tail;
            using (FileStream fs = RunLogFile.OpenForWeb(h.LogFile))
            {
                if (fs == null) return WebResponse_.Error(404, L.T("Protokoll nicht gefunden."));
                RunLogFile.Read(fs, RunLogFile.MaxWeb, out head, out tail);
            }
            const int MaxText = 300 * 1024;
            string text = tail ?? head;
            if (tail != null || text.Length > MaxText)
            {
                if (text.Length > MaxText)
                {
                    text = text.Substring(text.Length - MaxText);
                    text = text.Substring(text.IndexOf('\n') + 1); // mit einer ganzen Zeile beginnen
                }
                text = "… (" + L.T("gekürzt, nur das Ende") + ")\n" + text;
            }
            Dictionary<string, object> r = new Dictionary<string, object>();
            r["job"] = h.JobName;
            r["when"] = Fmt.When(h.Start);
            r["text"] = text;
            r["duration"] = Fmt.Duration(h.Seconds);
            r["scheduled"] = h.Scheduled;
            r["result"] = Fmt.Result(h);
            r["kind"] = Kind(h);
            // zerlegt wie in der Desktop-Ansicht (LogView): Kopf, Kacheln, Einträge
            try
            {
                LogParser lp = LogParser.FromParts(head, tail);
                r["sideA"] = lp.SideA;
                r["sideB"] = lp.SideB;
                r["mode"] = lp.Mode ?? "";
                bool fromLog = lp.Copied >= 0;
                r["copied"] = fromLog ? lp.Copied : h.Copied;
                r["moved"] = fromLog ? lp.Moved : h.Moved;
                r["deleted"] = fromLog ? lp.Deleted : h.Deleted;
                r["conflicts"] = fromLog ? lp.Conflicts : h.Conflicts;
                r["skipped"] = fromLog ? lp.Skipped : h.Skipped;
                r["errors"] = fromLog ? lp.Errors : h.Errors;
                r["size"] = h.Bytes > 0 ? Fmt.Size(h.Bytes) : "";
                // kompakt: [Zeit, Art, Plakette, Text, Details, Ordner(1/0)]
                List<object> items = new List<object>();
                foreach (LogEntry e in lp.Entries)
                    items.Add(new object[] { e.Time, e.Kind.ToString(), e.Chip, e.Rel != null && e.IsDir ? e.Text + "\\" : e.Text, e.Detail, e.Rel != null ? 1 : 0 });
                r["entries"] = items;
            }
            catch { }
            return WebResponse_.Json(r);
        }

        // ---------- Gestaltung ----------

        static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        /// <summary>Windows-Akzentfarbe für die Webseite (hell: Dunkel1, dunkel: Hell2 – wie im Programm).</summary>
        static string ThemeCss()
        {
            Color[] p = AccentColors.Palette;
            Color light = p != null ? p[4] : Color.FromArgb(0, 103, 192);
            Color lightHover = p != null ? p[5] : Color.FromArgb(25, 117, 197);
            Color dark = p != null ? p[1] : Color.FromArgb(76, 194, 255);
            Color darkHover = p != null ? p[2] : Color.FromArgb(71, 177, 232);
            string onLight = AccentColors.Luminance(light) > 0.5 ? "#141414" : "#FFFFFF";
            string onDark = AccentColors.Luminance(dark) > 0.5 ? "#141414" : "#FFFFFF";
            return ":root{--accent:" + Hex(light) + ";--accent-hover:" + Hex(lightHover) + ";--on-accent:" + onLight + ";" +
                   "--accent-soft:" + Hex(AccentColors.Mix(light, Color.FromArgb(243, 243, 243), 0.10)) + ";--accent-text:" + Hex(lightHover) + ";}" +
                   "@media (prefers-color-scheme: dark){:root{--accent:" + Hex(dark) + ";--accent-hover:" + Hex(darkHover) +
                   ";--on-accent:" + onDark + ";--accent-soft:" + Hex(AccentColors.Mix(p != null ? p[3] : dark, Color.FromArgb(32, 32, 32), 0.20)) +
                   ";--accent-text:" + Hex(dark) + ";}}";
        }

        static string Manifest()
        {
            return "{\"name\":\"Sync Pilot\",\"short_name\":\"Sync Pilot\",\"start_url\":\"/\",\"display\":\"standalone\"," +
                   "\"background_color\":\"#F3F3F3\",\"theme_color\":\"#F3F3F3\",\"icons\":[{\"src\":\"/icon.png\",\"sizes\":\"192x192\",\"type\":\"image/png\"}]}";
        }
    }

    /// <summary>
    /// Zertifikat für HTTPS: aus dem Windows-Zertifikatspeicher (passend zur Domain, das neueste gültige – so werden
    /// Verlängerungen von Let's Encrypt automatisch übernommen) oder aus einer PFX-Datei. Wird alle 30 Minuten neu geladen.
    /// </summary>
    public static class CertProvider
    {
        static readonly object Sync = new object();
        static X509Certificate2 cached;
        static string cachedKey;
        static DateTime loadedAt;

        /// <summary>Zertifikat beim nächsten Zugriff neu laden (nach Änderungen).</summary>
        public static void Reset()
        {
            lock (Sync) cached = null;
        }

        static DateTime certStamp, keyStamp, lastCheck;

        static DateTime Stamp(string file)
        {
            try { return string.IsNullOrEmpty(file) ? DateTime.MinValue : File.GetLastWriteTimeUtc(file); }
            catch { return DateTime.MinValue; }
        }

        /// <summary>
        /// Aktuelles Zertifikat. Dateien werden neu geladen, sobald sie sich ändern (höchstens alle 30 Sekunden geprüft),
        /// der Zertifikatspeicher alle 30 Minuten (Verlängerungen, z. B. durch win-acme).
        /// </summary>
        public static X509Certificate2 Get()
        {
            AppSettings s = AppSettings.Current;
            bool file = s.CertMode == "Datei";
            string key = s.CertMode + "|" + s.CertName + "|" + s.CertFile + "|" + s.CertKeyFile + "|" + s.CertPass;
            lock (Sync)
            {
                if (cached != null && key == cachedKey && cached.NotAfter > DateTime.Now)
                {
                    if (!file && (DateTime.UtcNow - loadedAt).TotalMinutes < 30) return cached;
                    if (file)
                    {
                        if ((DateTime.UtcNow - lastCheck).TotalSeconds < 30) return cached;
                        lastCheck = DateTime.UtcNow;
                        if (Stamp(s.CertFile) == certStamp && Stamp(s.CertKeyFile) == keyStamp) return cached;
                    }
                }
                X509Certificate2 c;
                try { c = Load(s.CertMode, s.CertName, s.CertFile, s.CertKeyFile, s.CertPass, null); }
                catch
                {
                    // Neu laden fehlgeschlagen (z. B. Datei gerade in Arbeit): gültiges bisheriges Zertifikat weiter verwenden
                    if (cached != null && key == cachedKey && cached.NotAfter > DateTime.Now)
                    {
                        loadedAt = lastCheck = DateTime.UtcNow;
                        return cached;
                    }
                    throw;
                }
                cached = c;
                cachedKey = key;
                loadedAt = lastCheck = DateTime.UtcNow;
                certStamp = Stamp(s.CertFile);
                keyStamp = Stamp(s.CertKeyFile);
                return c;
            }
        }

        /// <summary>
        /// Zertifikat laden: "Datei" = .crt/.pem/.cer mit privatem Schlüssel (.key/.pem) oder .pfx/.p12 mit Kennwort,
        /// sonst aus dem Windows-Zertifikatspeicher nach Domain. testKey: eigener Schlüsselname zum Prüfen (null = Server).
        /// </summary>
        public static X509Certificate2 Load(string mode, string name, string file, string keyFile, string protectedPass, string testKey)
        {
            X509Certificate2 c;
            if (mode == "Datei")
            {
                try
                {
                    c = testKey != null
                        ? CertLoader.Load(file, keyFile, Secret.Unprotect(protectedPass), testKey)
                        : CertLoader.Load(file, keyFile, Secret.Unprotect(protectedPass));
                }
                catch (InvalidOperationException ex) { throw new SyncException(ex.Message); }
                catch (FileNotFoundException ex) { throw new SyncException(ex.Message); }
                catch (CryptographicException ex) { throw new SyncException(L.T("Zertifikat nicht lesbar:") + " " + ex.Message); }
                if (c.NotAfter < DateTime.Now) throw new SyncException(L.F("Das Zertifikat ist am {0} abgelaufen.", L.Date(c.NotAfter)));
            }
            else
            {
                if (string.IsNullOrEmpty(name)) throw new SyncException(L.T("Bitte die Domain des Zertifikats angeben."));
                c = null;
                // Benutzer und Computer; "WebHosting" des Computers, weil win-acme Zertifikate oft dort ablegt
                X509Store[] stores =
                {
                    new X509Store(StoreName.My, StoreLocation.CurrentUser),
                    new X509Store(StoreName.My, StoreLocation.LocalMachine),
                    new X509Store("WebHosting", StoreLocation.LocalMachine)
                };
                foreach (X509Store store in stores)
                {
                    try
                    {
                        store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                        foreach (X509Certificate2 x in store.Certificates)
                        {
                            if (!x.HasPrivateKey || x.NotBefore > DateTime.Now || x.NotAfter < DateTime.Now) continue;
                            if (!Matches(x, name.Trim())) continue;
                            if (c == null || x.NotAfter > c.NotAfter) c = x;
                        }
                    }
                    catch (CryptographicException) { }
                    finally { store.Close(); }
                }
                if (c == null)
                    throw new SyncException(L.F("Kein gültiges Zertifikat mit privatem Schlüssel für {0} im Zertifikatspeicher gefunden.", L.Quote(name)));
            }
            try
            {
                // Zugriff auf den Schlüssel prüfen (RSA oder ECDSA, auch CNG-Schlüssel)
                using (RSA rsa = c.GetRSAPrivateKey())
                    if (rsa == null)
                        using (ECDsa ec = c.GetECDsaPrivateKey())
                            if (ec == null) throw new SyncException(L.T("Der Schlüsseltyp des Zertifikats wird nicht unterstützt."));
            }
            catch (CryptographicException)
            {
                throw new SyncException(L.T("Kein Zugriff auf den privaten Schlüssel. Liegt das Zertifikat beim Computer (z. B. von win-acme), in certlm.msc beim Zertifikat „Alle Aufgaben › Private Schlüssel verwalten …“ dem eigenen Benutzer Lesen erlauben – oder das Zertifikat als Datei angeben."));
            }
            catch (NotSupportedException) { }
            return c;
        }

        /// <summary>Alle DNS-Namen des Zertifikats (Antragsteller und alternative Namen).</summary>
        public static List<string> DnsNames(X509Certificate2 c)
        {
            List<string> names = new List<string>();
            string cn = c.GetNameInfo(X509NameType.DnsName, false);
            if (!string.IsNullOrEmpty(cn)) names.Add(cn);
            foreach (X509Extension ext in c.Extensions)
            {
                if (ext.Oid == null || ext.Oid.Value != "2.5.29.17") continue;
                // Format ist sprachabhängig ("DNS Name=…" bzw. "DNS-Name=…"), daher nur den Teil nach "=" nehmen
                foreach (string part in ext.Format(true).Split(new[] { '\r', '\n', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = part.IndexOf('=');
                    if (eq < 0) continue;
                    string label = part.Substring(0, eq).Trim().ToUpperInvariant();
                    if (!label.StartsWith("DNS")) continue;
                    string v = part.Substring(eq + 1).Trim();
                    if (v.Length > 0 && !names.Contains(v, StringComparer.OrdinalIgnoreCase)) names.Add(v);
                }
            }
            return names;
        }

        public static string FirstDnsName(X509Certificate2 c)
        {
            List<string> n = DnsNames(c);
            return n.Count > 0 ? n[0] : "";
        }

        static bool Matches(X509Certificate2 c, string host)
        {
            foreach (string n in DnsNames(c))
            {
                if (string.Equals(n, host, StringComparison.OrdinalIgnoreCase)) return true;
                if (n.StartsWith("*.") && host.IndexOf('.') > 0 && host.EndsWith(n.Substring(1), StringComparison.OrdinalIgnoreCase) &&
                    host.IndexOf('.') == host.Length - n.Length + 1) return true;
            }
            return false;
        }
    }

    /// <summary>Stream, der ein bereits gelesenes erstes Byte wieder voranstellt (Erkennung HTTP/HTTPS).</summary>
    internal sealed class PrefixStream : Stream
    {
        private readonly Stream _inner;
        private int _prefix;

        public PrefixStream(Stream inner, byte first)
        {
            _inner = inner;
            _prefix = first;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0) return 0;
            if (_prefix >= 0)
            {
                buffer[offset] = (byte)_prefix;
                _prefix = -1;
                return 1;
            }
            return _inner.Read(buffer, offset, count);
        }

        public override void Write(byte[] buffer, int offset, int count) { _inner.Write(buffer, offset, count); }
        public override void Flush() { _inner.Flush(); }
        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
        public override void SetLength(long value) { throw new NotSupportedException(); }
        public override int ReadTimeout { get { return _inner.ReadTimeout; } set { _inner.ReadTimeout = value; } }
        public override int WriteTimeout { get { return _inner.WriteTimeout; } set { _inner.WriteTimeout = value; } }
        public override bool CanTimeout { get { return _inner.CanTimeout; } }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
