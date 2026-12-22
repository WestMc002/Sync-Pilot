// Sync Pilot – eigene XML-Dateien (Einstellungen, Aufgaben, Verlauf) geprüft laden und speichern
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Xml;
using System.Xml.Serialization;

namespace SyncPilot
{
    /// <summary>Eine eigene Datendatei ist nicht lesbar oder passt nicht zu dieser Programmversion; Message ist anzeigbar.</summary>
    public class DataFileException : IOException
    {
        public DataFileException(string message) : base(message) { }
    }

    /// <summary>
    /// Regel „Eigene XML-Dateien laden“ (22.12.2026): Beim Laden Größe, Wurzelelement und Version prüfen. Passt etwas nicht,
    /// wird die Datei bis zum Neustart nicht geschrieben (auch nicht nebenbei) und der Grund gemeldet, statt mit leeren oder
    /// Standardwerten weiterzuspeichern. Neu beginnen nur nach Bestätigung; die alte Datei bleibt als Kopie.
    /// </summary>
    public static class DataFile
    {
        /// <summary>
        /// Bekannte Version aller drei Dateien. Nur erhöhen, wenn ältere Programmversionen die Datei nicht mehr richtig lesen
        /// können. Fehlt die Angabe (bis 1.167), gilt die Datei als ältere Datei und wird normal gelesen.
        /// </summary>
        public const int Version = 1;

        /// <summary>Gleiche Grenze beim Lesen und Schreiben, damit nie eine Datei entsteht, die danach nicht mehr lesbar ist.</summary>
        public const int MaxSettings = 4 * 1024 * 1024, MaxJobs = 16 * 1024 * 1024, MaxHistory = 32 * 1024 * 1024;

        static readonly Dictionary<string, string> Problems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Grund, warum die Datei gerade nicht geschrieben wird; null = alles in Ordnung.</summary>
        public static string Problem(string path)
        {
            lock (Problems)
            {
                string p;
                return Problems.TryGetValue(path, out p) ? p : null;
            }
        }

        /// <summary>Datei bis zum Neustart (bzw. bis StartOver) sperren und den Grund ins Fehlerprotokoll schreiben.</summary>
        public static void Block(string path, string reason)
        {
            lock (Problems)
            {
                if (Problems.ContainsKey(path)) return;
                Problems[path] = reason;
            }
            Log(path + ": " + reason);
        }

        /// <summary>
        /// Laden. Fehlt die Datei: neues, leeres Objekt. Falscher Inhalt sperrt die Datei; ein reiner Zugriffsfehler (z. B.
        /// gerade von einem anderen Programm geöffnet) wird kurz wiederholt und danach gemeldet, ohne zu sperren.
        /// </summary>
        public static T Read<T>(string path, string root, int max) where T : new()
        {
            string blocked = Problem(path);
            if (blocked != null) throw new DataFileException(blocked);
            byte[] data;
            try { data = ReadRetry(path, max); }
            catch (FileNotFoundException) { return new T(); }
            catch (DirectoryNotFoundException) { return new T(); }
            catch (Exception ex) { throw new DataFileException(L.F("Die Datei kann nicht gelesen werden: {0}", ex.Message)); }
            try
            {
                if (data == null) throw new DataFileException(L.T("Die Datei ist zu groß."));
                Check(data, root);
                using (MemoryStream ms = new MemoryStream(data)) return (T)new XmlSerializer(typeof(T)).Deserialize(ms);
            }
            catch (Exception ex)
            {
                string reason = ex is DataFileException ? ex.Message
                    : L.F("Die Datei ist beschädigt: {0}", (ex.InnerException ?? ex).Message);
                Block(path, reason);
                throw new DataFileException(reason);
            }
        }

        static byte[] ReadRetry(string path, int max)
        {
            for (int i = 0; ; i++)
            {
                try
                {
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (MemoryStream ms = new MemoryStream())
                    {
                        byte[] buf = new byte[65536];
                        int n;
                        while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (ms.Length + n > max) return null;
                            ms.Write(buf, 0, n);
                        }
                        return ms.ToArray();
                    }
                }
                catch (FileNotFoundException) { throw; }
                catch (DirectoryNotFoundException) { throw; }
                catch (Exception ex)
                {
                    if (i >= 9 || !(ex is IOException || ex is UnauthorizedAccessException)) throw;
                }
                Thread.Sleep(100);
            }
        }

        /// <summary>Wurzelelement und Version prüfen (ohne DTD, es wird nur der Anfang der Datei gelesen).</summary>
        public static void Check(byte[] data, string root)
        {
            XmlReaderSettings xs = new XmlReaderSettings();
            xs.DtdProcessing = DtdProcessing.Prohibit;
            xs.XmlResolver = null;
            using (MemoryStream ms = new MemoryStream(data))
            using (XmlReader r = XmlReader.Create(ms, xs))
            {
                r.MoveToContent();
                if (r.NodeType != XmlNodeType.Element || r.LocalName != root)
                    throw new DataFileException(L.F("Die Datei hat einen anderen Inhalt als erwartet („{0}“ statt „{1}“).", r.LocalName, root));
                string v = r.GetAttribute("Version");
                if (v == null) return; // ältere Datei
                int n;
                if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out n) || n < 1)
                    throw new DataFileException(L.T("Die Versionsangabe der Datei ist ungültig."));
                if (n > Version)
                    throw new DataFileException(L.T("Die Datei stammt von einer neueren Version von Sync Pilot. Bitte Sync Pilot aktualisieren."));
            }
        }

        /// <summary>
        /// Speichern: gesperrte Datei nie schreiben, Größe vorher prüfen, vollständig in eine Hilfsdatei schreiben und dann in
        /// einem Schritt austauschen (siehe SafeFile). Fehler gehen an den Aufrufer.
        /// </summary>
        public static void Write<T>(string path, T data, int max)
        {
            string blocked = Problem(path);
            if (blocked != null)
                throw new DataFileException(L.F("„{0}“ wird bis zum Neustart nicht geschrieben. {1}", Path.GetFileName(path), blocked));
            byte[] bytes;
            using (MemoryStream ms = new MemoryStream())
            {
                using (StreamWriter sw = new StreamWriter(ms, new UTF8Encoding(false))) new XmlSerializer(typeof(T)).Serialize(sw, data);
                bytes = ms.ToArray();
            }
            if (bytes.Length > max) throw new DataFileException(L.F("„{0}“ wäre zu groß und wurde nicht gespeichert.", Path.GetFileName(path)));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            SafeFile.WriteBytes(path, bytes);
        }

        /// <summary>
        /// Neu beginnen (nur nach ausdrücklicher Bestätigung): Die alte Datei wird umbenannt und bleibt als Kopie im selben
        /// Ordner, danach darf wieder geschrieben werden. Liefert den Namen der Kopie (null, wenn es keine Datei gab).
        /// </summary>
        public static string StartOver(string path)
        {
            string copy = null;
            if (File.Exists(path))
            {
                string stem = Path.Combine(Path.GetDirectoryName(path),
                    Path.GetFileNameWithoutExtension(path) + "-alt-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture));
                copy = stem + ".xml";
                for (int i = 2; File.Exists(copy); i++) copy = stem + "-" + i.ToString(CultureInfo.InvariantCulture) + ".xml";
                File.Move(path, copy);
                Log(path + ": neu begonnen, alte Datei: " + copy);
            }
            lock (Problems) Problems.Remove(path);
            return copy == null ? null : Path.GetFileName(copy);
        }

        /// <summary>Fehler für später festhalten (Protokolle\Daten-Fehler.txt, auch bei Läufen ohne Fenster); ab 256 KB neue Datei.</summary>
        public static void Log(string text)
        {
            if (Demo.Active) return;
            try
            {
                Directory.CreateDirectory(Store.LogDir);
                string file = Path.Combine(Store.LogDir, "Daten-Fehler.txt");
                FileInfo fi = new FileInfo(file);
                if (fi.Exists && fi.Length > 256 * 1024)
                {
                    string old = Path.Combine(Store.LogDir, "Daten-Fehler.alt.txt");
                    if (File.Exists(old)) File.Delete(old);
                    fi.MoveTo(old);
                }
                StringBuilder clean = new StringBuilder();
                foreach (char c in text ?? "") clean.Append(char.IsControl(c) ? ' ' : c);
                SafeFile.Append(file, DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss") + "  " + clean + "\r\n");
            }
            catch { }
        }
    }
}
