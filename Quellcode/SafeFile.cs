// Sync Pilot – eigene Dateien so schreiben, dass genau die geschriebene Datei übernommen wird
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace SyncPilot
{
    /// <summary>
    /// Dateien im eigenen Datenordner schreiben. Der Ordner gehört dem Benutzer, also kann ihn jedes seiner Programme ändern,
    /// auch während Sync Pilot als Administrator läuft. Deshalb: Hilfsdatei mit zufälligem Namen, nur neu angelegt (nie eine
    /// vorhandene Datei oder Verknüpfung geöffnet), bis zum Schluss exklusiv offen und über denselben Handle umbenannt.
    /// So gibt es keinen Moment, in dem jemand die Hilfsdatei leeren, ändern oder austauschen könnte.
    /// </summary>
    internal static class SafeFile
    {
        const uint GenericRead = 0x80000000, GenericWrite = 0x40000000, DeleteAccess = 0x00010000;
        const uint CreateNew = 1, OpenAlways = 4;
        const uint WriteThrough = 0x80000000, OpenReparsePoint = 0x00200000, Normal = 0x80;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateFileW")]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle h, int infoClass, byte[] info, int size);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetFinalPathNameByHandleW")]
        static extern uint GetFinalPathNameByHandle(SafeFileHandle h, StringBuilder path, uint size, uint flags);

        [StructLayout(LayoutKind.Sequential)]
        struct FileInfoByHandle
        {
            public uint Attributes, CreateLow, CreateHigh, AccessLow, AccessHigh, WriteLow, WriteHigh, Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle h, out FileInfoByHandle info);

        static IOException Error(int code)
        {
            return new IOException(new Win32Exception(code).Message, unchecked((int)0x80070000) | code);
        }

        /// <summary>Datei vollständig schreiben und in einem Schritt austauschen; bei Fehlern bleibt die bisherige Datei.</summary>
        internal static void Write(string path, Action<Stream> fill)
        {
            string full = Path.GetFullPath(path);
            string tmp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
            SafeFileHandle h = CreateFile(tmp, GenericRead | GenericWrite | DeleteAccess, 0, IntPtr.Zero, CreateNew,
                Normal | WriteThrough | OpenReparsePoint, IntPtr.Zero);
            if (h.IsInvalid) throw Error(Marshal.GetLastWin32Error());
            using (FileStream fs = new FileStream(h, FileAccess.ReadWrite, 65536))
            {
                bool done = false;
                try
                {
                    fill(fs);
                    fs.Flush(true);
                    Rename(h, full);
                    done = true;
                }
                finally
                {
                    // Hilfsdatei nur über den eigenen Handle löschen (FileDispositionInfo), nie über den Pfad
                    if (!done) SetFileInformationByHandle(h, 4, new byte[] { 1 }, 1);
                }
            }
        }

        /// <summary>FileRenameInfo mit Ersetzen: benennt genau die geöffnete Datei um. Ist das Ziel gerade offen, kurz wiederholen.</summary>
        static void Rename(SafeFileHandle h, string target)
        {
            byte[] name = Encoding.Unicode.GetBytes(target);
            int lengthAt = IntPtr.Size * 2, nameAt = lengthAt + 4; // BOOL (aufgefüllt), HANDLE RootDirectory, DWORD Länge, Name
            byte[] info = new byte[nameAt + name.Length + 8];
            info[0] = 1;
            Buffer.BlockCopy(BitConverter.GetBytes(name.Length), 0, info, lengthAt, 4);
            Buffer.BlockCopy(name, 0, info, nameAt, name.Length);
            for (int i = 0; ; i++)
            {
                if (SetFileInformationByHandle(h, 3, info, info.Length)) return;
                int code = Marshal.GetLastWin32Error();
                // 5 Zugriff verweigert, 32/33 von einem anderen Programm geöffnet
                if (i >= 19 || (code != 5 && code != 32 && code != 33)) throw Error(code);
                Thread.Sleep(50);
            }
        }

        internal static void WriteBytes(string path, byte[] data)
        {
            Write(path, delegate(Stream s) { s.Write(data, 0, data.Length); });
        }

        /// <summary>Text schreiben; wie File.WriteAllText mit Kennung (BOM), wenn die Kodierung eine hat.</summary>
        internal static void WriteText(string path, string text, Encoding enc)
        {
            byte[] bom = enc.GetPreamble(), body = enc.GetBytes(text ?? "");
            Write(path, delegate(Stream s)
            {
                s.Write(bom, 0, bom.Length);
                s.Write(body, 0, body.Length);
            });
        }

        /// <summary>
        /// Zeile an ein Fehlerprotokoll mit festem Namen anhängen (UTF-8). Geschrieben wird nur, wenn der Handle wirklich
        /// diese Datei zeigt: keine Verknüpfung, kein zweiter Name (Hardlink), als Administrator auch kein umgeleiteter Ordner.
        /// </summary>
        internal static void Append(string path, string text)
        {
            string full = Path.GetFullPath(path);
            SafeFileHandle h = CreateFile(full, GenericRead | GenericWrite, 1, IntPtr.Zero, OpenAlways, Normal | OpenReparsePoint, IntPtr.Zero);
            if (h.IsInvalid) throw Error(Marshal.GetLastWin32Error());
            using (FileStream fs = new FileStream(h, FileAccess.ReadWrite, 4096))
            {
                FileInfoByHandle fi;
                if (!GetFileInformationByHandle(h, out fi)) throw Error(Marshal.GetLastWin32Error());
                if ((fi.Attributes & (uint)FileAttributes.ReparsePoint) != 0 || fi.Links != 1) throw new IOException(full);
                if (Elevation.IsAdmin && !string.Equals(FinalPath(h), full, StringComparison.OrdinalIgnoreCase)) throw new IOException(full);
                if (fs.Length == 0) fs.Write(new byte[] { 0xEF, 0xBB, 0xBF }, 0, 3);
                else fs.Seek(0, SeekOrigin.End);
                byte[] b = new UTF8Encoding(false).GetBytes(text);
                fs.Write(b, 0, b.Length);
            }
        }

        static string FinalPath(SafeFileHandle h)
        {
            StringBuilder sb = new StringBuilder(2048);
            uint n = GetFinalPathNameByHandle(h, sb, (uint)sb.Capacity, 0);
            if (n == 0 || n >= sb.Capacity) return "";
            string s = sb.ToString();
            if (s.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + s.Substring(8);
            return s.StartsWith(@"\\?\", StringComparison.Ordinal) ? s.Substring(4) : s;
        }
    }
}
