using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SyncPilot
{
    /// <summary>Inhalt zweier Dateien vergleichen (Rechtsklick in der Analyse › „Inhalt vergleichen …“).</summary>
    public static class FileCompare
    {
        const int TextLimit = 5 * 1024 * 1024;

        /// <summary>Ergebnis als lesbarer Text; same = Inhalt identisch, text = als Text verglichen.</summary>
        public static string Describe(string pa, string pb, string na, string nb, out bool same, out bool text)
        {
            same = false;
            text = false;
            FileInfo fa = new FileInfo(pa), fb = new FileInfo(pb);
            if (!fa.Exists) return L.F("Die Datei gibt es in {0} nicht mehr.", na);
            if (!fb.Exists) return L.F("Die Datei gibt es in {0} nicht mehr.", nb);

            StringBuilder sb = new StringBuilder();
            long diffAt = FirstDifference(pa, pb);
            same = diffAt < 0;
            string times = na + ": " + Fmt.Size(fa.Length) + ", " + L.F("geändert {0}", L.Date(fa.LastWriteTime) + " " + fa.LastWriteTime.ToString("HH:mm:ss")) + "\n" +
                           nb + ": " + Fmt.Size(fb.Length) + ", " + L.F("geändert {0}", L.Date(fb.LastWriteTime) + " " + fb.LastWriteTime.ToString("HH:mm:ss"));
            if (same)
            {
                sb.Append(L.T("Der Inhalt ist identisch (Byte für Byte)."));
                if (fa.LastWriteTimeUtc != fb.LastWriteTimeUtc) sb.Append(" ").Append(L.T("Nur das Änderungsdatum unterscheidet sich."));
                sb.Append("\n\n").Append(times);
                return sb.ToString();
            }

            sb.Append(L.T("Der Inhalt ist unterschiedlich.")).Append("\n\n").Append(times);
            if (fa.Length != fb.Length) sb.Append("\n\n").Append(L.F("Unterschied in der Größe: {0} Bytes", (fb.Length - fa.Length).ToString("+#,0;-#,0", L.Culture)));
            sb.Append("\n").Append(L.F("Erster Unterschied bei Byte {0}", diffAt.ToString("N0")));

            // Die Grenze gilt beim Lesen selbst (SafeIo): Wächst eine Datei nach der Größenprüfung, bleibt es beim Bytevergleich
            byte[] da = null, db = null;
            if (fa.Length <= TextLimit && fb.Length <= TextLimit && LooksLikeText(pa) && LooksLikeText(pb))
            {
                da = SafeIo.ReadBytes(pa, TextLimit);
                if (da != null) db = SafeIo.ReadBytes(pb, TextLimit);
            }
            if (da != null && db != null)
            {
                text = true;
                string[] la = ToLines(da), lb = ToLines(db);
                int pre = 0;
                while (pre < la.Length && pre < lb.Length && la[pre] == lb[pre]) pre++;
                int suf = 0;
                while (suf < la.Length - pre && suf < lb.Length - pre && la[la.Length - 1 - suf] == lb[lb.Length - 1 - suf]) suf++;
                int endA = la.Length - suf, endB = lb.Length - suf;
                sb.Append("\n\n").Append(L.F("Textvergleich ({0} bzw. {1} Zeilen):", la.Length.ToString("N0"), lb.Length.ToString("N0"))).Append("\n");
                if (endA - pre == 0 && endB - pre == 0)
                    sb.Append(L.T("Nur Zeilenenden oder Kodierung unterscheiden sich."));
                else
                {
                    sb.Append(L.F("Abweichung ab Zeile {0} ({1} Zeilen betroffen)", pre + 1, Math.Max(endA, endB) - pre)).Append("\n");
                    AppendLines(sb, na, la, pre, endA);
                    AppendLines(sb, nb, lb, pre, endB);
                }
            }
            return sb.ToString().TrimEnd();
        }

        static void AppendLines(StringBuilder sb, string name, string[] lines, int from, int to)
        {
            sb.Append("\n").Append(name).Append(":");
            if (to <= from) { sb.Append(" (").Append(L.T("keine Zeilen")).Append(")"); return; }
            int shown = 0;
            for (int i = from; i < to && shown < 3; i++, shown++)
            {
                string l = lines[i].Replace("\t", "  ");
                if (l.Length > 110) l = l.Substring(0, 110) + " …";
                sb.Append("\n  ").Append(i + 1).Append(": ").Append(l.Length == 0 ? "(" + L.T("leer") + ")" : l);
            }
            if (to - from > shown) sb.Append("\n  … ").Append(L.F("und {0} weitere", to - from - shown));
        }

        /// <summary>Position des ersten abweichenden Bytes, -1 wenn identisch.</summary>
        static long FirstDifference(string pa, string pb)
        {
            const int N = 1 << 20;
            byte[] ba = new byte[N], bb = new byte[N];
            using (FileStream a = new FileStream(pa, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, N))
            using (FileStream b = new FileStream(pb, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, N))
            {
                long pos = 0;
                while (true)
                {
                    int ra = Fill(a, ba), rb = Fill(b, bb);
                    int n = Math.Min(ra, rb);
                    for (int i = 0; i < n; i++)
                        if (ba[i] != bb[i]) return pos + i;
                    if (ra != rb) return pos + n;
                    if (ra == 0) return -1;
                    pos += n;
                }
            }
        }

        static int Fill(Stream s, byte[] buf)
        {
            int total = 0;
            while (total < buf.Length)
            {
                int r = s.Read(buf, total, buf.Length - total);
                if (r <= 0) break;
                total += r;
            }
            return total;
        }

        static bool LooksLikeText(string p)
        {
            byte[] buf = new byte[8192];
            int n;
            using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) n = Fill(f, buf);
            // UTF-16 mit BOM gilt als Text, sonst: kein Nullbyte
            if (n >= 2 && ((buf[0] == 0xFF && buf[1] == 0xFE) || (buf[0] == 0xFE && buf[1] == 0xFF))) return true;
            for (int i = 0; i < n; i++) if (buf[i] == 0) return false;
            return true;
        }

        static string[] ToLines(byte[] all)
        {
            // UTF-8 erkennen, sonst Windows-Standardkodierung (ANSI)
            string s;
            try { s = new UTF8Encoding(false, true).GetString(all); if (s.Length > 0 && s[0] == '\uFEFF') s = s.Substring(1); }
            catch (DecoderFallbackException)
            {
                using (StreamReader r = new StreamReader(new MemoryStream(all), Encoding.Default, true)) s = r.ReadToEnd();
            }
            return s.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        /// <summary>
        /// Vergleich im Hintergrund, Ergebnis als Meldung; bei Unterschieden und installiertem WinMerge dort weitervergleichen.
        /// (Analyse und Protokoll, Rechtsklick › „Inhalt vergleichen …“)
        /// </summary>
        public static void Show(Control owner, string pa, string pb, string na, string nb, string fileName)
        {
            owner.Cursor = Cursors.WaitCursor;
            Thread t = new Thread(delegate ()
            {
                string result;
                bool same = false, text = false;
                try { result = Describe(pa, pb, na, nb, out same, out text); }
                catch (Exception ex) { result = L.T("Vergleich nicht möglich:") + " " + ex.Message; }
                try
                {
                    owner.BeginInvoke((MethodInvoker)delegate
                    {
                        owner.Cursor = Cursors.Default;
                        string merge = WinMerge();
                        string head = fileName + "\n\n";
                        if (!same && merge != null)
                        {
                            if (MessageBox.Show(head + result + "\n\n" + L.T("In WinMerge vergleichen?"), L.T("Inhalt vergleichen"),
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                            {
                                try
                                {
                                    string args = "/e /u /dl \"" + na + "\" /dr \"" + nb + "\" \"" + pa + "\" \"" + pb + "\"";
                                    // Als Administrator nur über die Windows-Oberfläche mit normalen Rechten: Den Pfad in HKCU kann
                                    // jedes Programm des Benutzers ändern. Geht das nicht, startet nichts (Meldung aus ShellOpen).
                                    if (Elevation.IsAdmin) ShellOpen.AsNormalUser(merge, args, merge);
                                    else System.Diagnostics.Process.Start(merge, args);
                                }
                                catch (Exception ex) { MessageBox.Show(L.T("WinMerge ließ sich nicht starten:") + " " + ex.Message, L.T("Inhalt vergleichen"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                            }
                        }
                        else
                            MessageBox.Show(head + result, L.T("Inhalt vergleichen"), MessageBoxButtons.OK,
                                same ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        /// <summary>
        /// Pfad zu WinMerge, falls installiert. Als Administrator wird nur im geschützten Ordner „Programme“ nachgesehen; ein Pfad
        /// aus HKCU gilt dann ungeprüft (schon File.Exists könnte einen Netzwerkzugriff mit Administratorrechten auslösen) und
        /// darf nur mit normalen Rechten gestartet werden (ShellOpen).
        /// </summary>
        public static string WinMerge()
        {
            List<string> c = new List<string>();
            string own = null;
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Thingamahoochie\WinMerge"))
                    if (k != null) own = k.GetValue("Executable") as string;
            }
            catch { }
            if (Elevation.IsAdmin)
            {
                foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
                {
                    string dir = Environment.GetFolderPath(f);
                    if (string.IsNullOrEmpty(dir)) continue;
                    string exe = Path.Combine(dir, @"WinMerge\WinMergeU.exe");
                    if (File.Exists(exe)) return exe;
                }
                return IsLocalExe(own) ? own : null;
            }
            c.Add(own);
            foreach (string pf in new[] { Environment.GetEnvironmentVariable("ProgramFiles"), Environment.GetEnvironmentVariable("ProgramFiles(x86)"),
                                          Environment.GetEnvironmentVariable("ProgramW6432") })
                if (!string.IsNullOrEmpty(pf)) c.Add(Path.Combine(pf, @"WinMerge\WinMergeU.exe"));
            c.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\WinMerge\WinMergeU.exe"));
            foreach (string p in c) if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;
            return null;
        }

        /// <summary>Vollständiger Pfad „X:\…\WinMerge….exe“? Prüft nur den Text, greift nicht auf die Datei zu.</summary>
        internal static bool IsLocalExe(string p)
        {
            return p != null && System.Text.RegularExpressions.Regex.IsMatch(p,
                @"\A[A-Za-z]:\\(?:[^\\/:*?""<>|\x00-\x1F]+\\)*WinMerge[^\\/:*?""<>|\x00-\x1F]*\.exe\z", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
    }
}
