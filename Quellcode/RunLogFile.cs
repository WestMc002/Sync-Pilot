// Sync Pilot – Laufprotokolle sicher anlegen (bleiben während des ganzen Laufs offen) und begrenzt lesen
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace SyncPilot
{
    /// <summary>
    /// Laufprotokolle: anlegen über die gemeinsame SafeFile.cs (im geprüften Ordner, geschrieben wird nur über den Handle vom
    /// Anlegen, nie noch einmal über den Pfad geöffnet) und begrenzt lesen.
    /// </summary>
    internal static class RunLogFile
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetFinalPathNameByHandleW")]
        static extern uint GetFinalPathNameByHandle(SafeFileHandle h, StringBuilder path, uint size, uint flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetLongPathNameW")]
        static extern uint GetLongPathName(string path, StringBuilder longPath, uint size);

        [StructLayout(LayoutKind.Sequential)]
        struct FileInfoByHandle
        {
            public uint Attributes, CreateLow, CreateHigh, AccessLow, AccessHigh, WriteLow, WriteHigh, Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle h, out FileInfoByHandle info);

        internal static StreamWriter Create(string path)
        {
            return new StreamWriter(SafeFile.CreateNewFile(path), new UTF8Encoding(true));
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateFileW")]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disposition, uint flags, IntPtr template);

        /// <summary>
        /// Pfad des Protokolls zu einem Eintrag im Verlauf: aus dem gespeicherten Pfad zählt nur der Dateiname, gesucht wird immer
        /// im eigenen Protokollordner und nur nach .log. Ein veränderter Verlauf kann so auf keine andere Datei, kein Programm
        /// und keinen Server zeigen. null = kein Protokoll.
        /// </summary>
        internal static string PathOf(string stored)
        {
            if (string.IsNullOrEmpty(stored)) return null;
            string name = stored.Substring(stored.LastIndexOfAny(new[] { '\\', '/' }) + 1);
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOf(':') >= 0 ||
                !name.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) return null;
            return Path.Combine(Store.LogDir, name);
        }

        /// <summary>
        /// Protokoll mit dem Standardprogramm für .log öffnen. Vorher am Handle geprüft; er bleibt noch kurz offen, damit
        /// die Datei nicht gegen eine andere getauscht werden kann, bis der Editor sie gelesen hat.
        /// </summary>
        internal static void OpenAsText(string path)
        {
            FileStream fs = path == null ? null : OpenChecked(path, FileShare.ReadWrite);
            if (fs == null)
            {
                MessageBox.Show(L.T("Protokoll nicht gefunden."), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Ui.Open(path);
            Timer hold = new Timer { Interval = 10000 };
            hold.Tick += delegate { hold.Dispose(); fs.Dispose(); };
            hold.Start();
        }

        /// <summary>
        /// Protokoll zum Lesen öffnen: nur eine Datei direkt im Protokollordner. Entschieden wird am geöffneten
        /// Handle, gelesen wird nur daraus. Eine Verknüpfung (auch auf ein anderes Protokoll) oder ein zweiter Name (Hardlink)
        /// wird abgelehnt, als Administrator auch ein umgeleiteter Protokollordner. null = nicht öffnen.
        /// </summary>
        internal static FileStream OpenChecked(string path, FileShare share = FileShare.ReadWrite | FileShare.Delete)
        {
            string full = Path.GetFullPath(path), dir = Path.GetFullPath(Store.LogDir);
            if (!string.Equals(Path.GetDirectoryName(full), dir, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetExtension(full), ".log", StringComparison.OrdinalIgnoreCase)) return null;
            FileStream fs = null;
            bool ok = false;
            try
            {
                // 0x80 = nur Attribute, 7 = alles freigeben, 3 = vorhanden, 0x02000000 = Ordner öffnen
                using (SafeFileHandle folder = CreateFile(dir, 0x80, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero))
                {
                    if (folder.IsInvalid) return null;
                    fs = new FileStream(full, FileMode.Open, FileAccess.Read, share);
                    ok = IsPlainFileIn(folder, fs.SafeFileHandle, full) && (!Elevation.IsAdmin || IsFile(fs.SafeFileHandle, full));
                }
                return ok ? fs : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            finally { if (!ok && fs != null) fs.Dispose(); }
        }

        /// <summary>Liegt die geöffnete Datei wirklich unter diesem Namen im geöffneten Ordner (der selbst umgeleitet sein darf)?</summary>
        static bool IsPlainFileIn(SafeFileHandle folder, SafeFileHandle file, string full)
        {
            FileInfoByHandle info;
            // manche Netzwerkserver melden 0 Namen
            if (!GetFileInformationByHandle(file, out info) || info.Links > 1) return false;
            string f = FinalPath(file), d = FinalPath(folder);
            StringBuilder name = new StringBuilder(2048);
            uint n = GetLongPathName(full, name, (uint)name.Capacity);
            if (f == null || d == null || n == 0 || n >= name.Capacity) return false;
            return string.Equals(f, d.TrimEnd('\\') + "\\" + Path.GetFileName(name.ToString()), StringComparison.OrdinalIgnoreCase);
        }

        static string FinalPath(SafeFileHandle h)
        {
            StringBuilder sb = new StringBuilder(2048);
            uint n = GetFinalPathNameByHandle(h, sb, (uint)sb.Capacity, 0);
            return n == 0 || n >= sb.Capacity ? null : sb.ToString();
        }

        /// <summary>Höchstens so viel eines Protokolls auf einmal: Handy-Seite bzw. Ansicht im Fenster.</summary>
        internal const int MaxWeb = 4 * 1024 * 1024, MaxView = 64 * 1024 * 1024;

        /// <summary>
        /// Protokoll aus einem einzigen Lesevorgang: ganz, wenn es höchstens max Bytes hat, sonst nur Anfang (Kopf mit Ordnern
        /// und Modus) und Ende (letzte Einträge und Ergebnis); tail ist dann nicht null. Es darf währenddessen wachsen.
        /// </summary>
        internal static void Read(Stream s, int max, out string head, out string tail)
        {
            const int HeadSize = 64 * 1024;
            long length = s.Length;
            tail = null;
            if (length <= max)
            {
                head = Text(Bytes(s, (int)length));
                return;
            }
            byte[] a = Bytes(s, HeadSize);
            int end = Array.LastIndexOf(a, (byte)10) + 1; // nur ganze Zeilen
            head = Text(a, 0, end);
            s.Seek(length - (max - HeadSize), SeekOrigin.Begin);
            byte[] b = Bytes(s, max - HeadSize);
            int start = Array.IndexOf(b, (byte)10) + 1;
            tail = Text(b, start, b.Length - start);
        }

        static byte[] Bytes(Stream s, int count)
        {
            byte[] b = new byte[count];
            int n = 0, k;
            while (n < count && (k = s.Read(b, n, count - n)) > 0) n += k;
            if (n < count) Array.Resize(ref b, n);
            return b;
        }

        static string Text(byte[] b) { return Text(b, 0, b.Length); }

        static string Text(byte[] b, int from, int count)
        {
            if (from == 0 && count >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { from = 3; count -= 3; }
            return Encoding.UTF8.GetString(b, from, count);
        }

        internal static IEnumerable<string> Lines(string text)
        {
            using (StringReader r = new StringReader(text))
            {
                string line;
                while ((line = r.ReadLine()) != null) yield return line;
            }
        }

        /// <summary>Zeigt der Handle genau diese Datei (keine Umleitung im Pfad, kein zweiter Name)? Im Zweifel nein.</summary>
        static bool IsFile(SafeFileHandle h, string full)
        {
            FileInfoByHandle info;
            if (!GetFileInformationByHandle(h, out info) || info.Links != 1) return false;
            StringBuilder final = new StringBuilder(2048), name = new StringBuilder(2048);
            uint n = GetFinalPathNameByHandle(h, final, (uint)final.Capacity, 0);
            if (n == 0 || n >= final.Capacity) return false;
            n = GetLongPathName(full, name, (uint)name.Capacity); // kurze Namen (VORNAM~1) ausschreiben, Umleitungen bleiben erkennbar
            if (n == 0 || n >= name.Capacity) return false;
            string s = final.ToString();
            if (s.StartsWith(@"\\?\", StringComparison.Ordinal)) s = s.Substring(4);
            return string.Equals(s, name.ToString(), StringComparison.OrdinalIgnoreCase);
        }
    }
}
