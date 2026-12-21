// Sync Pilot – NTFS-Rechte, Sperrdatei und Skripte vor/nach dem Kopieren
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SyncPilot
{
    /// <summary>NTFS-Zugriffsrechte übertragen (nur zwischen lokalen Laufwerken und Windows-Freigaben).</summary>
    public static class Rights
    {
        /// <summary>
        /// Übernimmt die ausdrücklich gesetzten Rechte und den Vererbungsschutz der Quelle. Vererbte Rechte kommen auf der
        /// Zielseite vom eigenen Oberordner. Fehler (z. B. fehlende Berechtigung, FAT-Laufwerk, NAS ohne NTFS-Rechte)
        /// stehen nur als Warnung im Protokoll – die Datei selbst ist ja kopiert.
        /// </summary>
        public static void Copy(IFileSide from, IFileSide to, string rel, bool isDir, Logger log)
        {
            LocalSide src = from as LocalSide, dst = to as LocalSide;
            if (src == null || dst == null) return;
            try
            {
                string s = src.Full(rel), d = dst.Full(rel);
                if (isDir)
                {
                    DirectorySecurity ss = Directory.GetAccessControl(s, AccessControlSections.Access);
                    DirectorySecurity ns = new DirectorySecurity();
                    ns.SetAccessRuleProtection(ss.AreAccessRulesProtected, false);
                    foreach (FileSystemAccessRule r in ss.GetAccessRules(true, false, typeof(SecurityIdentifier))) ns.AddAccessRule(r);
                    Directory.SetAccessControl(d, ns);
                }
                else
                {
                    FileSecurity ss = File.GetAccessControl(s, AccessControlSections.Access);
                    FileSecurity ns = new FileSecurity();
                    ns.SetAccessRuleProtection(ss.AreAccessRulesProtected, false);
                    foreach (FileSystemAccessRule r in ss.GetAccessRules(true, false, typeof(SecurityIdentifier))) ns.AddAccessRule(r);
                    File.SetAccessControl(d, ns);
                }
            }
            catch (Exception ex)
            {
                log.Line("Warnung: " + L.De("Rechte nicht übernommen ({0}): {1}", rel, ex.Message));
            }
        }
    }

    /// <summary>
    /// Sperrdatei gegen gleichzeitigen Abgleich derselben Ordner (wie Easy2Sync: solange die Datei
    /// existiert, gilt die Aufgabe als belegt). Die Datei wird atomar angelegt (CreateNew) und bleibt während des
    /// ganzen Laufs geöffnet: Schreiben und Löschen sind für andere dann gesperrt, nur Lesen ist erlaubt. Eine
    /// vorhandene Sperre wird nur übernommen, wenn niemand sie mehr geöffnet hat (sonst schlägt das exklusive
    /// Öffnen fehl) und sie nach dem Öffnen noch als verwaist gilt: älter als StaleHours oder von diesem PC,
    /// dessen Sync-Pilot-Prozess nicht mehr läuft (Prozess-ID plus Startzeit in der Datei; ältere Sperrdateien
    /// ohne diese Angaben: gleiches Konto und kein anderer Sync-Pilot-Prozess auf diesem PC). Freigeben kann nur
    /// der Lauf, der die Sperre geholt hat: Er löscht sie über seinen eigenen Dateihandle.
    /// </summary>
    public sealed class LockFiles : IDisposable
    {
        public const int StaleHours = 6;

        /// <summary>Eine von diesem Programm gehaltene Sperre: geöffnete Datei, Lauf (Thread) und Verschachtelung.</summary>
        sealed class Holder
        {
            public FileStream Stream;
            public int ThreadId;
            public int Count;
            public DateTime Since;
        }

        static readonly Dictionary<string, Holder> held = new Dictionary<string, Holder>(StringComparer.OrdinalIgnoreCase);
        readonly string path;
        readonly Holder holder;
        bool released;

        LockFiles(string path, Holder holder) { this.path = path; this.holder = holder; }

        static string PathOf(SyncJob job)
        {
            if (job == null || string.IsNullOrEmpty(job.LockFile)) return null;
            try { return Paths.Resolve(job.LockFile.Trim().Trim('"')); }
            catch { return job.LockFile.Trim().Trim('"'); }
        }

        static bool HeldHere(string p)
        {
            lock (held) return held.ContainsKey(p);
        }

        /// <summary>
        /// Sperrdatei lesen, ohne den Lauf zu stören, der sie geöffnet hält (Freigabe Lesen, Schreiben, Löschen),
        /// höchstens 4 KB. null, wenn sie fehlt, nicht lesbar oder zu groß ist.
        /// </summary>
        static string[] ReadShared(string p)
        {
            try
            {
                using (FileStream fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    return ReadLines(fs);
            }
            catch { return null; }
        }

        static string[] ReadLines(FileStream fs)
        {
            byte[] buf = new byte[4097];
            int total = 0, n;
            fs.Position = 0;
            while (total < buf.Length && (n = fs.Read(buf, total, buf.Length - total)) > 0) total += n;
            if (total > 4096) return null;
            string text;
            using (StreamReader r = new StreamReader(new MemoryStream(buf, 0, total), Encoding.UTF8, true)) text = r.ReadToEnd();
            return text.Replace("\r", "").Split('\n');
        }

        /// <summary>Kennzeichen einer freigegebenen Sperre, falls sie beim Freigeben nicht gelöscht werden konnte.</summary>
        const string ReleasedMark = "Freigegeben=1";

        /// <summary>Kopfzeile und Schlüssel, die Sync Pilot in eine Sperrdatei schreibt (seit der ersten Version gleich).</summary>
        const string LockHeader = "[Sync Pilot]";
        static readonly string[] LockKeys = { "Rechner=", "Benutzer=", "Aufgabe=", "Start=", "Prozess=", "Prozessstart=" };
        static readonly string[] RequiredKeys = { "Rechner=", "Benutzer=", "Aufgabe=", "Start=" };

        /// <summary>
        /// Hat die Datei das Format einer Sync-Pilot-Sperre? Erste Zeile „[Sync Pilot]“, danach nur bekannte Schlüssel,
        /// jeder höchstens einmal, und entweder das Kennzeichen „Freigegeben=1“ oder vollständige Sperrdaten (Rechner,
        /// Benutzer, Aufgabe, Start – so schreibt es Sync Pilot seit der ersten Version; Prozess und Prozessstart erst
        /// später, deshalb freiwillig). Leere Dateien, eine bloße Kopfzeile, unvollständige, unlesbare, zu große oder
        /// fremde Dateien sind keine Sperre von Sync Pilot und werden nie überschrieben oder gelöscht
        /// (Sicherheitsbefunde „Mittel“ und „Niedrig“ vom 22.12.2026: ein falsch eingestellter Pfad auf eine
        /// vorhandene, ältere Datei hätte sie sonst geleert und beim Freigeben gelöscht).
        /// </summary>
        static bool IsLockFormat(string[] lines)
        {
            if (lines == null) return false;
            bool first = true, released = false;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (first)
                {
                    if (!line.Equals(LockHeader, StringComparison.OrdinalIgnoreCase)) return false;
                    first = false;
                    continue;
                }
                if (line.Equals(ReleasedMark, StringComparison.OrdinalIgnoreCase))
                {
                    if (released) return false;
                    released = true;
                    continue;
                }
                string key = null;
                foreach (string k in LockKeys) if (line.StartsWith(k, StringComparison.OrdinalIgnoreCase)) { key = k; break; }
                if (key == null || !seen.Add(key)) return false;
                if (!ValidValue(key, line.Substring(key.Length).Trim())) return false;
            }
            if (first) return false; // leer
            if (released) return true;
            foreach (string k in RequiredKeys) if (!seen.Contains(k)) return false;
            return true;
        }

        /// <summary>
        /// Wert eines Schlüssels so prüfen, wie Sync Pilot ihn schreibt: Rechner, Benutzer und Aufgabe nicht leer,
        /// Start genau „yyyy-MM-dd HH:mm:ss“, Prozess und Prozessstart positive Zahlen (Sicherheitsbefund „Niedrig“ vom
        /// 22.12.2026: bloßes Vorhandensein der Schlüssel reichte nicht).
        /// </summary>
        static bool ValidValue(string key, string value)
        {
            if (value.Length == 0 || value.Length > 1024) return false;
            foreach (char c in value) if (char.IsControl(c)) return false;
            DateTime dt;
            int pid;
            long ticks;
            switch (key)
            {
                case "Start=":
                    return DateTime.TryParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt);
                case "Prozess=":
                    return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out pid) && pid > 0;
                case "Prozessstart=":
                    return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out ticks) && ticks > 0 &&
                           ticks <= DateTime.MaxValue.Ticks;
                default:
                    return true; // Rechner, Benutzer, Aufgabe: nicht leer (oben geprüft)
            }
        }

        static string ForeignText(string p)
        {
            return L.F("Die Sperrdatei {0} ist keine vollständige Sperrdatei von Sync Pilot (leer, unvollständig, unlesbar oder anderer Inhalt). Sie wird nicht überschrieben – bitte in der Aufgabe einen anderen Pfad wählen oder die Datei prüfen und von Hand löschen.", p);
        }

        /// <summary>
        /// Beim Speichern einer Aufgabe: Zeigt der Pfad auf eine vorhandene Datei, die keine Sync-Pilot-Sperre ist?
        /// Liefert dann die Meldung, sonst null (auch wenn die Datei fehlt oder gerade nicht erreichbar ist –
        /// beim Lauf wird ohnehin noch einmal unter dem geöffneten Handle geprüft).
        /// </summary>
        public static string ForeignFileProblem(string configured)
        {
            if (string.IsNullOrEmpty(configured) || configured.Trim().Length == 0) return null;
            string p;
            try { p = Paths.Resolve(configured.Trim().Trim('"')); }
            catch { return null; }
            try
            {
                if (Directory.Exists(p)) return L.F("Der Pfad der Sperrdatei ist ein Ordner: {0}", p);
                if (!File.Exists(p)) return null;
                string[] lines = ReadShared(p);
                if (lines == null)
                {
                    // zu groß ist sicher keine Sperre; nur gerade nicht lesbar entscheidet erst der Lauf
                    try { if (new FileInfo(p).Length > 4096) return ForeignText(p); } catch { }
                    return null;
                }
                return IsLockFormat(lines) ? null : ForeignText(p);
            }
            catch { return null; }
        }

        static void Parse(string[] lines, out string who, out string user, out string pid, out string start, out string task, out bool free)
        {
            who = null; user = null; pid = null; start = null; task = null; free = false;
            foreach (string line in lines ?? new string[0])
            {
                if (line.Trim().Equals(ReleasedMark, StringComparison.OrdinalIgnoreCase)) free = true;
                else if (line.StartsWith("Rechner=", StringComparison.OrdinalIgnoreCase)) who = line.Substring(8).Trim();
                else if (line.StartsWith("Benutzer=", StringComparison.OrdinalIgnoreCase)) user = line.Substring(9).Trim();
                else if (line.StartsWith("Prozess=", StringComparison.OrdinalIgnoreCase)) pid = line.Substring(8).Trim();
                else if (line.StartsWith("Prozessstart=", StringComparison.OrdinalIgnoreCase)) start = line.Substring(13).Trim();
                else if (line.StartsWith("Aufgabe=", StringComparison.OrdinalIgnoreCase)) task = line.Substring(8).Trim();
            }
        }

        /// <summary>
        /// Hält ein laufender Abgleich die Datei geöffnet? Das Öffnen ohne Schreibfreigabe scheitert dann. Im Zweifel
        /// (z. B. keine Leserechte) false – dann entscheiden Alter und Prozess wie bisher.
        /// </summary>
        static bool InUse(string p)
        {
            try
            {
                using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) return false;
            }
            catch (IOException) { return File.Exists(p); }
            catch { return false; }
        }

        /// <summary>Wer sperrt gerade (null = frei, verwaist oder von diesem Programm selbst gesperrt)?</summary>
        static string Owner(string p)
        {
            string who, user, pid, task;
            DateTime written;
            if (!Locked(p, out who, out user, out pid, out task, out written)) return null;
            return L.F("{0} (seit {1})", string.IsNullOrEmpty(who) ? L.T("ein anderes Programm oder ein anderer PC") : who, written.ToString("dd.MM.yyyy HH:mm"));
        }

        /// <summary>Ausführlicher Text für den Tooltip von „Gesperrt“: wer, seit wann, ab wann verwaist, welche Datei.</summary>
        static string Tip(string p, out bool here)
        {
            here = false;
            string who, user, pid, task;
            DateTime written;
            if (!Locked(p, out who, out user, out pid, out task, out written)) return null;
            // welche Aufgabe die Sperre hält (mehrere Aufgaben können dieselbe Sperrdatei nutzen und laufen dann nacheinander)
            string taskLine = string.IsNullOrEmpty(task) ? "" : "\n" + L.F("Aufgabe, die gerade läuft: {0}", L.Quote(task));
            Func<DateTime, string> when = delegate (DateTime t)
            {
                return t.Date == DateTime.Today ? t.ToString("HH:mm") : t.ToString("dd.MM.yyyy HH:mm");
            };
            // Sperre von diesem PC mit laufendem Sync Pilot: ein Lauf im Hintergrund, z. B. aus der Aufgabenplanung
            // (auch ohne Anmeldung, also in einer anderen Sitzung) oder ein Skript mit "/run"
            if (!string.IsNullOrEmpty(who) && who.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase))
            {
                here = true;
                return L.F("Läuft gerade auf diesem PC im Hintergrund, in einem anderen Sync Pilot (z. B. aus der Aufgabenplanung oder einem Skript mit /run), seit {0}.\nDas Ergebnis erscheint danach im Verlauf.\nProzess {1} · Sperrdatei: {2}", when(written), string.IsNullOrEmpty(pid) ? "?" : pid, p) + taskLine;
            }
            string name = string.IsNullOrEmpty(who) ? L.T("ein anderes Programm oder ein anderer PC") : who;
            if (!string.IsNullOrEmpty(user)) name += " (" + user + ")";
            DateTime stale = written.AddHours(StaleHours);
            return L.F("Gesperrt von {0} seit {1} – diese Ordner werden dort gerade abgeglichen.\nWird frühestens ab {2} als verwaist übernommen, und nur, wenn der Lauf dort nicht mehr aktiv ist.\nSperrdatei: {3}", name, when(written), when(stale), p) + taskLine;
        }

        /// <summary>Gesperrt von einem anderen PC bzw. Programm? Liefert Rechner, Benutzer und Zeitpunkt der Sperre.</summary>
        static bool Locked(string p, out string whoOut, out string userOut, out string pidOut, out string taskOut, out DateTime written)
        {
            whoOut = null; userOut = null; pidOut = null; taskOut = null; written = DateTime.MinValue;
            if (HeldHere(p)) return false;
            try
            {
                FileInfo fi = new FileInfo(p);
                if (!fi.Exists) return false;
                written = fi.LastWriteTime;
                string who, user, pid, start, task;
                bool free;
                // fremde Datei (auch im Netzwerk): einmal öffnen, höchstens 4 KB
                Parse(ReadShared(p), out who, out user, out pid, out start, out task, out free);
                // alt oder vom beendeten Prozess: verwaist – außer ein Lauf hält die Datei noch geöffnet
                // (ein Abgleich, der länger als StaleHours dauert, behält seine Sperre)
                bool orphaned = free || DateTime.UtcNow - fi.LastWriteTimeUtc > TimeSpan.FromHours(StaleHours) || OrphanedHere(who, user, pid, start);
                if (orphaned && !InUse(p)) return false;
                // Angaben aus einer fremden Datei: ohne Steuerzeichen und gekürzt anzeigen
                Func<string, string> clean = delegate (string v)
                {
                    if (v == null) return null;
                    StringBuilder sb = new StringBuilder();
                    foreach (char c in v) if (!char.IsControl(c)) sb.Append(c);
                    v = sb.ToString().Trim();
                    return v.Length > 64 ? v.Substring(0, 64) + "…" : v;
                };
                whoOut = clean(who);
                userOut = clean(user);
                pidOut = clean(pid);
                taskOut = clean(task);
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// Sperre von diesem PC, deren Sync-Pilot-Prozess nicht mehr läuft (z. B. beim Update oder Absturz mitten im
        /// Abgleich beendet)? Im Zweifel nein – dann gilt weiter die Frist von StaleHours.
        /// </summary>
        static bool OrphanedHere(string machine, string user, string pid, string start)
        {
            if (string.IsNullOrEmpty(machine) || !machine.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                using (Process self = Process.GetCurrentProcess())
                    return OrphanedHere(self, user, pid, start);
            }
            catch { return false; } // z. B. Startzeit eines fremden Prozesses nicht lesbar: als belegt werten
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(int access, bool inherit, int id);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetProcessTimes(IntPtr h, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);

        /// <summary>
        /// Startzeit eines Prozesses (UTC-Ticks), 0 = nicht lesbar. Über PROCESS_QUERY_LIMITED_INFORMATION: geht anders
        /// als Process.StartTime auch bei Prozessen mit Administratorrechten (Process.StartTime verlangt vollen Zugriff).
        /// </summary>
        static long StartTicks(int id)
        {
            IntPtr h = OpenProcess(0x1000, false, id);
            if (h == IntPtr.Zero) return 0;
            try
            {
                long c, e, k, u;
                if (!GetProcessTimes(h, out c, out e, out k, out u) || c == 0) return 0;
                return DateTime.FromFileTimeUtc(c).Ticks;
            }
            catch { return 0; }
            finally { CloseHandle(h); }
        }

        static bool OrphanedHere(Process self, string user, string pid, string start)
        {
            int id;
            long ticks;
            if (int.TryParse(pid, NumberStyles.None, CultureInfo.InvariantCulture, out id) &&
                long.TryParse(start, NumberStyles.None, CultureInfo.InvariantCulture, out ticks))
            {
                // dieses Programm, aber nicht (mehr) gehalten (HeldHere wurde vorher geprüft): verwaist
                if (id == self.Id && self.StartTime.ToUniversalTime().Ticks == ticks) return true;
                Process other;
                try { other = Process.GetProcessById(id); }
                catch (ArgumentException) { return true; } // Prozess läuft nicht mehr
                using (other)
                {
                    // Die Prozess-ID gehört inzwischen einem anderen Programm (Windows vergibt IDs schnell neu):
                    // verwaist. Der Name kommt aus der Prozessliste und ist auch ohne Zugriffsrechte lesbar.
                    string own = Path.GetFileNameWithoutExtension(self.MainModule.FileName);
                    string name = null;
                    try { name = other.ProcessName; } catch { }
                    if (name != null && !name.Equals(own, StringComparison.OrdinalIgnoreCase)) return true;
                    // ein Sync-Pilot-Prozess (bzw. Name unbekannt): über die Startzeit unterscheiden, ob es noch der
                    // Prozess ist, der die Sperre angelegt hat (wiederverwendete Prozess-ID = andere Startzeit)
                    long t = StartTicks(id);
                    if (t != 0) return t != ticks;
                    return false; // nicht prüfbar: im Zweifel belegt (dann gilt die Frist von StaleHours)
                }
            }
            // ältere Sperrdatei ohne Prozessangaben: nur bei gleichem Konto und ohne anderen Sync-Pilot-Prozess
            if (string.IsNullOrEmpty(user) || !user.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase)) return false;
            // ein weiterer Sync-Pilot-Prozess (z. B. Abgleich nach Zeitplan): nicht anfassen
            bool others = false;
            foreach (Process q in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(self.MainModule.FileName)))
            {
                if (q.Id != self.Id) others = true;
                q.Dispose();
            }
            return !others;
        }

        /// <summary>
        /// Wer sperrt diese Aufgabe gerade (z. B. „PC2 (seit 07.12.2026 23:10)“), null = frei, verwaist, keine
        /// Sperrdatei oder von diesem Programm selbst. Für die Statusanzeige; liest im Netzwerk, also nicht im UI-Thread.
        /// </summary>
        public static string OwnerOf(SyncJob job)
        {
            string p = PathOf(job);
            return p == null ? null : Owner(p);
        }

        /// <summary>Wie <see cref="OwnerOf"/>, aber als ausführlicher Text für den Tooltip von „Gesperrt“.</summary>
        public static string TipOf(SyncJob job, out bool here)
        {
            here = false;
            string p = PathOf(job);
            return p == null ? null : Tip(p, out here);
        }

        /// <summary>Vor der Analyse: wirft SyncException, wenn gerade ein anderer PC diese Aufgabe abgleicht.</summary>
        public static void CheckFree(SyncJob job)
        {
            string p = PathOf(job);
            if (p == null) return;
            string who = Owner(p);
            if (who != null)
                throw new SyncException(L.F("Gesperrt: Diese Ordner werden gerade von {0} abgeglichen (Sperrdatei {1}).", who, p) + " " + L.T("Bitte später erneut versuchen."));
        }

        /// <summary>
        /// Sperre holen. wait: bei belegter Sperre bis zu waitMinutes warten (automatische Läufe), sonst sofort SyncException.
        /// Liefert null, wenn die Aufgabe keine Sperrdatei hat. Im selben Lauf (Thread) erneut geholt = nur gezählt; ein
        /// anderer Lauf in diesem Programm mit derselben Sperrdatei gilt als belegt und wartet wie ein anderer PC.
        /// </summary>
        public static LockFiles Acquire(SyncJob job, bool wait, int waitMinutes, Func<bool> cancel, Action<string> status, Logger log)
        {
            string p = PathOf(job);
            if (p == null) return null;
            int me = Thread.CurrentThread.ManagedThreadId;
            DateTime until = DateTime.UtcNow.AddMinutes(waitMinutes);
            bool waited = false;
            while (true)
            {
                string who = null;
                lock (held)
                {
                    Holder h;
                    if (held.TryGetValue(p, out h))
                    {
                        if (h.ThreadId == me) { h.Count++; return new LockFiles(p, h); }
                        who = L.F("{0} (seit {1})", Environment.MachineName, h.Since.ToString("dd.MM.yyyy HH:mm"));
                    }
                }
                if (who == null) who = Owner(p);
                if (who == null)
                {
                    bool replaced;
                    FileStream fs;
                    try { fs = Take(p, job, out replaced); }
                    catch (UnauthorizedAccessException ex)
                    {
                        throw new SyncException(L.F("Sperrdatei kann nicht angelegt werden ({0}):", p) + " " + ex.Message);
                    }
                    if (fs != null)
                    {
                        Holder h = new Holder { Stream = fs, ThreadId = me, Count = 1, Since = DateTime.Now };
                        lock (held) held[p] = h;
                        if (log != null)
                        {
                            if (replaced) log.Line(L.De("Verwaiste Sperrdatei ersetzt: {0}", p));
                            log.Line(L.De("Sperrdatei angelegt: {0}", p));
                        }
                        return new LockFiles(p, h);
                    }
                    // gleichzeitig von einem anderen PC oder Lauf angelegt bzw. noch geöffnet: wie belegt behandeln
                    who = Owner(p) ?? L.T("einem anderen PC");
                }
                if (!wait || DateTime.UtcNow > until)
                    throw new SyncException(L.F("Gesperrt: Diese Ordner werden gerade von {0} abgeglichen (Sperrdatei {1}).", who, p) + (waited ? " " + L.T("Wartezeit abgelaufen.") : ""));
                if (!waited && log != null) log.Line(L.De("Sperrdatei belegt von {0} – warte …", who));
                waited = true;
                if (status != null) status(L.F("Warte auf Sperrdatei ({0}) …", who));
                for (int i = 0; i < 15; i++)
                {
                    if (cancel != null && cancel()) throw new OperationCanceledException();
                    Thread.Sleep(1000);
                }
            }
        }

        /// <summary>
        /// Sperrdatei atomar anlegen oder eine verwaiste übernehmen und geöffnet zurückgeben; null = belegt.
        /// Nach dem Öffnen kann niemand mehr schreiben oder löschen, deshalb wird erst dann geprüft, ob die
        /// vorhandene Sperre wirklich verwaist ist, und sie über denselben Handle überschrieben (kein Löschen).
        /// </summary>
        static FileStream Take(string p, SyncJob job, out bool replaced)
        {
            replaced = false;
            string dir = Path.GetDirectoryName(p);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (attempt > 0) Thread.Sleep(300); // kurz belegt, z. B. während ein anderer PC den Status liest
                FileStream fs = null;
                try { fs = Open(p, FileMode.CreateNew); }
                catch (IOException)
                {
                    if (!File.Exists(p)) throw;
                }
                if (fs == null)
                {
                    try { fs = Open(p, FileMode.Open); }
                    catch (FileNotFoundException) { continue; } // inzwischen freigegeben: neu anlegen
                    catch (IOException) { if (!File.Exists(p)) continue; if (attempt < 2) continue; return null; } // geöffnet: ein Lauf hält sie
                    string[] lines;
                    try { lines = ReadLines(fs); }
                    catch { fs.Dispose(); throw; }
                    // erst unter dem geöffneten Handle das Format prüfen: fremde Dateien bleiben unverändert
                    if (!IsLockFormat(lines))
                    {
                        fs.Dispose();
                        throw new SyncException(ForeignText(p));
                    }
                    try
                    {
                        string who, user, pid, start, task;
                        bool free;
                        Parse(lines, out who, out user, out pid, out start, out task, out free);
                        bool stale = DateTime.UtcNow - File.GetLastWriteTimeUtc(p) > TimeSpan.FromHours(StaleHours);
                        // ordentlich freigegeben (nur gekennzeichnet, nicht gelöscht), alt oder vom beendeten Prozess
                        if (!free && !stale && !OrphanedHere(who, user, pid, start)) { fs.Dispose(); return null; }
                        fs.SetLength(0);
                        replaced = true;
                    }
                    catch { fs.Dispose(); throw; }
                }
                try
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("[Sync Pilot]\r\n");
                    sb.Append("Rechner=" + Environment.MachineName + "\r\n");
                    sb.Append("Benutzer=" + Environment.UserName + "\r\n");
                    sb.Append("Aufgabe=" + job.Name + "\r\n");
                    sb.Append("Start=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\r\n");
                    // damit eine liegen gebliebene Sperre von diesem PC sofort als verwaist erkannt wird
                    using (Process self = Process.GetCurrentProcess())
                    {
                        sb.Append("Prozess=" + self.Id.ToString(CultureInfo.InvariantCulture) + "\r\n");
                        sb.Append("Prozessstart=" + self.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture) + "\r\n");
                    }
                    byte[] data = new UTF8Encoding(false).GetBytes(sb.ToString());
                    fs.Position = 0;
                    fs.Write(data, 0, data.Length);
                    fs.Flush(true);
                    return fs;
                }
                catch
                {
                    // nicht beschreibbar: nichts halb Angelegtes liegen lassen
                    try { Delete(fs); } catch { }
                    throw;
                }
            }
            return null;
        }

        /// <summary>
        /// Öffnen zum Lesen und Schreiben; andere dürfen nur lesen (nicht schreiben, nicht löschen). Mit Löschrecht,
        /// damit der Lauf die Datei beim Freigeben über seinen eigenen Handle löschen kann; ohne dieses Recht
        /// (z. B. fremde Datei auf einer Freigabe) nur Lesen und Schreiben.
        /// </summary>
        static FileStream Open(string p, FileMode mode)
        {
            try
            {
                return new FileStream(p, mode, FileSystemRights.ReadData | FileSystemRights.WriteData | FileSystemRights.ReadAttributes |
                    FileSystemRights.WriteAttributes | FileSystemRights.Delete | FileSystemRights.Synchronize, FileShare.Read, 4096, FileOptions.None);
            }
            catch (UnauthorizedAccessException)
            {
                return new FileStream(p, mode, FileAccess.ReadWrite, FileShare.Read);
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle h, int infoClass, ref byte info, int size);

        /// <summary>
        /// Datei über den eigenen Handle zum Löschen markieren und schließen (FileDispositionInfo): Es gibt keinen
        /// Moment, in dem sie geschlossen, aber noch nicht gelöscht ist. Geht das nicht (z. B. ohne Löschrecht
        /// geöffnet), wird nie über den Pfad gelöscht – dabei könnte eine inzwischen übernommene Sperre eines anderen
        /// Laufs getroffen werden. Stattdessen wird die Sperre noch unter dem gehaltenen Handle als freigegeben
        /// gekennzeichnet; der nächste Lauf übernimmt sie dann sofort (siehe Take und Locked).
        /// </summary>
        static void Delete(FileStream fs)
        {
            try
            {
                bool marked = false;
                try
                {
                    byte yes = 1;
                    marked = SetFileInformationByHandle(fs.SafeFileHandle, 4, ref yes, 1);
                }
                catch { }
                if (!marked)
                {
                    byte[] data = new UTF8Encoding(false).GetBytes("[Sync Pilot]\r\n" + ReleasedMark + "\r\n");
                    fs.SetLength(0);
                    fs.Position = 0;
                    fs.Write(data, 0, data.Length);
                    fs.Flush(true);
                }
            }
            finally { fs.Dispose(); }
        }

        /// <summary>
        /// Die Sperre an den aktuellen Thread weitergeben: Analyse und Abgleich laufen in verschiedenen Threads, die
        /// Sperre gilt aber für den ganzen Lauf (im Abgleich erneut geholt = nur gezählt).
        /// </summary>
        public void Adopt()
        {
            if (released || holder == null) return;
            lock (held) holder.ThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public void Dispose()
        {
            // nur einmal je geholter Sperre und nur die Sperre, die dieser Lauf selbst geholt hat
            if (released || holder == null) return;
            released = true;
            lock (held)
            {
                Holder h;
                if (!held.TryGetValue(path, out h) || h != holder) return;
                if (--h.Count > 0) return;
                held.Remove(path);
            }
            try { Delete(holder.Stream); } catch { }
        }
    }

    /// <summary>Befehl bzw. Skript vor oder nach dem Kopieren (cmd.exe, Ausgabe ins Protokoll).</summary>
    public static class Scripts
    {
        /// <summary>Führt den Befehl aus und liefert den Rückgabewert (-1, wenn er nicht gestartet werden konnte).</summary>
        public static int Run(string command, SyncJob job, string when, string result, Func<bool> cancel, Logger log)
        {
            return Run(command, job, when, result, cancel, log, null);
        }

        /// <summary>onLine: jede Ausgabezeile (für die Fortschrittsanzeige).</summary>
        public static int Run(string command, SyncJob job, string when, string result, Func<bool> cancel, Logger log, Action<string> onLine)
        {
            string cmd = (command ?? "").Trim();
            if (cmd.Length == 0) return 0;
            log.Line(L.De("Skript {0}: {1}", when, cmd));
            if (job != null && job.RunAsAdmin && !Elevation.IsAdmin)
                log.Line("Hinweis: " + L.De("Die Aufgabe soll mit Administratorrechten laufen, Sync Pilot läuft aber ohne."));
            cmd = QuotePaths(cmd);
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"" + cmd + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                Encoding oem;
                try { oem = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); } catch { oem = Encoding.Default; }
                psi.StandardOutputEncoding = oem;
                psi.StandardErrorEncoding = oem;
                psi.WorkingDirectory = WorkDir(cmd, job);
                // Mit Administratorrechten Texte ohne Sonderzeichen der Shell übergeben: Ein Skript, das %SYNCPILOT_AUFGABE%
                // ungequotet verwendet, würde sonst z. B. „&“ im Aufgabennamen als zweiten Befehl ausführen
                psi.EnvironmentVariables["SYNCPILOT_AUFGABE"] = Elevation.IsAdmin ? ShellSafe(job.Name) : job.Name ?? "";
                psi.EnvironmentVariables["SYNCPILOT_A"] = Paths.TryResolve(job.FolderA);
                psi.EnvironmentVariables["SYNCPILOT_B"] = Paths.TryResolve(job.FolderB);
                psi.EnvironmentVariables["SYNCPILOT_ERGEBNIS"] = Elevation.IsAdmin ? ShellSafe(result) : result ?? "";
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    DataReceivedEventHandler line = delegate (object s, DataReceivedEventArgs e)
                    {
                        if (e.Data == null) return;
                        log.Line("Skript:   " + e.Data);
                        if (onLine != null && e.Data.Trim().Length > 0) { try { onLine(e.Data.Trim()); } catch { } }
                    };
                    p.OutputDataReceived += line;
                    p.ErrorDataReceived += line;
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    while (!p.WaitForExit(500))
                    {
                        if (cancel != null && cancel())
                        {
                            KillTree(p.Id);
                            try { p.Kill(); } catch { }
                            log.Line(L.De("Skript abgebrochen."));
                            return -1;
                        }
                    }
                    p.WaitForExit(); // restliche Ausgabe abholen
                    log.Line(L.De("Skript beendet, Rückgabewert {0}", p.ExitCode));
                    return p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                log.Line(L.De("Skript konnte nicht gestartet werden: {0}", ex.Message));
                return -1;
            }
        }

        /// <summary>Abbrechen: auch die vom Skript gestarteten Programme beenden (z. B. powershell, robocopy).</summary>
        static void KillTree(int pid)
        {
            try
            {
                ProcessStartInfo k = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/PID " + pid + " /T /F");
                k.UseShellExecute = false;
                k.CreateNoWindow = true;
                using (Process t = Process.Start(k)) t.WaitForExit(5000);
            }
            catch { }
        }

        /// <summary>
        /// Programm- bzw. Skriptpfade mit Leerzeichen ohne Anführungszeichen (z. B. C:\Skripte\Backup umbenennen.bat)
        /// in Anführungszeichen setzen – je Befehl bei mehreren mit "&amp;". Gesucht wird der längste Anfang, der eine
        /// vorhandene Datei ist; der Rest bleibt als Parameter stehen.
        /// </summary>
        public static string QuotePaths(string cmd)
        {
            List<string> parts = new List<string>();
            StringBuilder cur = new StringBuilder();
            bool q = false;
            foreach (char c in cmd)
            {
                if (c == '"') q = !q;
                if (c == '&' && !q) { parts.Add(cur.ToString()); cur.Clear(); continue; }
                cur.Append(c);
            }
            parts.Add(cur.ToString());
            for (int i = 0; i < parts.Count; i++)
            {
                string p = parts[i];
                string t = p.Trim();
                if (t.Length == 0 || t.StartsWith("\"") || t.IndexOf(' ') < 0) continue;
                int best = -1;
                for (int k = t.Length; k > 0; k--)
                {
                    if (k < t.Length && t[k] != ' ') continue;
                    string cand = t.Substring(0, k).TrimEnd();
                    if (cand.IndexOf(' ') < 0) break; // ohne Leerzeichen braucht es keine Anführungszeichen
                    try
                    {
                        string f = Environment.ExpandEnvironmentVariables(cand);
                        if (Path.IsPathRooted(f) && File.Exists(f)) { best = cand.Length; break; }
                    }
                    catch { }
                }
                if (best < 0) continue;
                string lead = p.Substring(0, p.Length - p.TrimStart().Length), trail = p.Substring(p.TrimEnd().Length);
                parts[i] = lead + "\"" + t.Substring(0, best) + "\"" + t.Substring(best) + trail;
            }
            return string.Join("&", parts);
        }

        /// <summary>Arbeitsordner: Ordner des Skripts, sonst Ordner A (falls lokal), sonst der Programmordner.</summary>
        /// <summary>Sonderzeichen der Shell (&amp; | &lt; &gt; ^ % ! " ( )) durch „_“ ersetzen.</summary>
        static string ShellSafe(string text)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in text ?? "") b.Append("&|<>^%!\"()".IndexOf(c) >= 0 || c < ' ' ? '_' : c);
            return b.ToString();
        }

        public static string WorkDir(string cmd, SyncJob job)
        {
            try
            {
                string file = cmd.StartsWith("\"") ? cmd.Substring(1, Math.Max(0, cmd.IndexOf('"', 1) - 1)) : cmd.Split(' ')[0];
                file = Environment.ExpandEnvironmentVariables(file);
                if (file.Length > 2 && Path.IsPathRooted(file) && File.Exists(file)) return Path.GetDirectoryName(file);
            }
            catch { }
            try
            {
                string a = Paths.TryResolve(job.FolderA);
                if (!FtpUrl.IsRemote(job.FolderA) && Directory.Exists(a) && !a.StartsWith("\\\\")) return a;
            }
            catch { }
            return AppDomain.CurrentDomain.BaseDirectory;
        }
    }

    /// <summary>Nach „Alle synchronisieren“: herunterfahren bzw. schlafen legen, vorher 60 Sekunden Countdown.</summary>
    public static class PowerAfter
    {
        public static void Offer(System.Windows.Forms.IWin32Window owner, string action)
        {
            if (string.IsNullOrEmpty(action) || action == "Nichts") return;
            string what = L.T(action == "Herunterfahren" ? "Der PC wird heruntergefahren" : action == "Ruhezustand" ? "Der PC geht in den Ruhezustand" : "Der PC geht in den Energiesparmodus");
            using (CountdownForm f = new CountdownForm(what, 60))
            {
                if (f.ShowDialog(owner) != System.Windows.Forms.DialogResult.OK) return;
            }
            try
            {
                if (action == "Herunterfahren")
                {
                    ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/s /t 0");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    Process.Start(psi);
                }
                else
                    System.Windows.Forms.Application.SetSuspendState(action == "Ruhezustand" ? System.Windows.Forms.PowerState.Hibernate
                        : System.Windows.Forms.PowerState.Suspend, false, false);
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, L.F("{0} hat nicht geklappt:", L.T(action == "Herunterfahren" ? "Herunterfahren" : action == "Ruhezustand" ? "Ruhezustand" : "Energiesparmodus")) + "\n" + ex.Message, "Sync Pilot",
                    System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
            }
        }
    }

    /// <summary>Kleines Fenster „… in 60 Sekunden“ mit „Jetzt“ und „Abbrechen“ (OK = ausführen).</summary>
    public sealed class CountdownForm : FixedDialog
    {
        int left;
        readonly System.Windows.Forms.Label text;
        readonly System.Windows.Forms.Timer timer;
        readonly string what;

        // gleicher Fensterrahmen und Hintergrund wie alle Dialoge (FixedDialog: normaler Rahmen, feste Größe)
        public CountdownForm(string what, int seconds) : base("Sync Pilot")
        {
            this.what = what;
            left = seconds;
            ShowInTaskbar = true;
            TopMost = true;
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            int p = Theme.P(24);
            ClientSize = new System.Drawing.Size(Theme.P(440), Theme.P(150));
            text = Ui.WrapLabel("", Theme.Body, Theme.Text, Theme.Bg);
            text.SetBounds(p, p, ClientSize.Width - 2 * p, Theme.P(48));
            FlatButton now = new FlatButton(L.T("Jetzt"), null, BtnKind.Secondary);
            FlatButton stop = new FlatButton(L.T("Abbrechen"), null, BtnKind.Primary);
            FlatButton.Footer(now, stop);
            stop.Location = new System.Drawing.Point(ClientSize.Width - p - stop.Width, ClientSize.Height - p - stop.Height);
            now.Location = new System.Drawing.Point(stop.Left - Theme.P(10) - now.Width, stop.Top);
            now.Click += delegate { DialogResult = System.Windows.Forms.DialogResult.OK; };
            stop.Click += delegate { DialogResult = System.Windows.Forms.DialogResult.Cancel; };
            Controls.AddRange(new System.Windows.Forms.Control[] { text, now, stop });
            CancelButton = null;
            timer = new System.Windows.Forms.Timer();
            timer.Interval = 1000;
            timer.Tick += delegate
            {
                left--;
                if (left <= 0) { timer.Stop(); DialogResult = System.Windows.Forms.DialogResult.OK; return; }
                Show_();
            };
            Show_();
            timer.Start();
            KeyPreview = true;
            KeyDown += delegate (object s, System.Windows.Forms.KeyEventArgs e)
            {
                if (e.KeyCode == System.Windows.Forms.Keys.Escape) DialogResult = System.Windows.Forms.DialogResult.Cancel;
            };
        }

        void Show_()
        {
            text.Text = L.F(left == 1 ? "Alle Aufgaben sind fertig. {0} in {1} Sekunde." : "Alle Aufgaben sind fertig. {0} in {1} Sekunden.", what, left);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}