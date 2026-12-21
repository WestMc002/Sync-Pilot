// Sync Pilot – Art der Verbindung je Aufgabe (Lokal, SMB, FTP, FTPS, SFTP) und das Badge in der Übersicht
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace SyncPilot
{
    /// <summary>Reihenfolge = Gewicht: zeigt eine Aufgabe zwei Netzseiten, gilt die auffälligere (FTP vor SFTP vor SMB).</summary>
    public enum ConnKind { Lokal, Smb, Ftps, Sftp, Ftp }

    public static class Connections
    {
        static readonly object sync = new object();
        // Netzlaufwerke (Z: usw.) einmal je Minute nachsehen – die Übersicht malt oft
        static readonly Dictionary<string, KeyValuePair<ConnKind, DateTime>> cache =
            new Dictionary<string, KeyValuePair<ConnKind, DateTime>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Verbindungsart eines Ordners: ftp:// usw. nach der Adresse, \\Server\Freigabe und Netzlaufwerke als SMB.</summary>
        public static ConnKind Of(string path)
        {
            string p = (path ?? "").Trim().Trim('"');
            string low = p.ToLowerInvariant();
            if (low.StartsWith("sftp://")) return ConnKind.Sftp;
            if (low.StartsWith("ftps://") || low.StartsWith("ftpsim://")) return ConnKind.Ftps;
            if (low.StartsWith("ftp://")) return ConnKind.Ftp;
            lock (sync)
            {
                KeyValuePair<ConnKind, DateTime> c;
                if (cache.TryGetValue(p, out c) && c.Value > DateTime.UtcNow) return c.Key;
            }
            ConnKind k = ConnKind.Lokal;
            try
            {
                string r = Paths.TryResolve(p);
                if (r.StartsWith(@"\\")) k = ConnKind.Smb; // auch \\?\UNC\…
                else if (r.Length >= 2 && r[1] == ':' && char.IsLetter(r[0]) &&
                         new DriveInfo(r.Substring(0, 1)).DriveType == DriveType.Network)
                    k = ConnKind.Smb;
            }
            catch { }
            lock (sync) cache[p] = new KeyValuePair<ConnKind, DateTime>(k, DateTime.UtcNow.AddMinutes(1));
            return k;
        }

        /// <summary>Badge einer Aufgabe: die Netzseite; liegen beide im Netz, die auffälligere.</summary>
        public static ConnKind Of(SyncJob job)
        {
            ConnKind a = Of(job.FolderA), b = Of(job.FolderB);
            return (int)a > (int)b ? a : b;
        }

        public static bool Encrypted(ConnKind k) { return k == ConnKind.Ftps || k == ConnKind.Sftp; }

        /// <summary>Text im Badge (nur „Lokal“ wird übersetzt).</summary>
        public static string Label(ConnKind k)
        {
            switch (k)
            {
                case ConnKind.Smb: return "SMB";
                case ConnKind.Ftps: return "FTPS";
                case ConnKind.Sftp: return "SFTP";
                case ConnKind.Ftp: return "FTP";
                default: return L.T("Lokal");
            }
        }

        /// <summary>Kennwort für die Handy-Seite.</summary>
        public static string Key(ConnKind k)
        {
            switch (k)
            {
                case ConnKind.Smb: return "smb";
                case ConnKind.Ftps: return "ftps";
                case ConnKind.Sftp: return "sftp";
                case ConnKind.Ftp: return "ftp";
                default: return "lokal";
            }
        }

        static string Describe(ConnKind k)
        {
            switch (k)
            {
                case ConnKind.Smb: return L.T("Netzwerkfreigabe (SMB)");
                case ConnKind.Ftps: return L.T("FTPS (verschlüsselt)");
                case ConnKind.Sftp: return L.T("SFTP über SSH (verschlüsselt)");
                case ConnKind.Ftp: return L.T("FTP unverschlüsselt – Kennwort und Daten gehen im Klartext übers Netz");
                default: return L.T("lokal bzw. USB");
            }
        }

        /// <summary>Zeile für den Tooltip, z. B. „Verbindung – PC: lokal · Server: SFTP über SSH (verschlüsselt)“.</summary>
        public static string Tip(SyncJob job)
        {
            return L.F("Verbindung – {0}: {1} · {2}: {3}", job.ShortSide(true), Describe(Of(job.FolderA)), job.ShortSide(false), Describe(Of(job.FolderB)));
        }

        // ---------- Zeichnen ----------

        const string GLock = "\uE72E", GUnlock = "\uE785";
        const float GlyphPt = 6.75f;
        // etwas kleiner als Theme.Small, damit das Badge neben dem Pfad zurückhaltend bleibt
        static Font badgeFont;
        static Font BadgeFont
        {
            get
            {
                if (badgeFont == null || badgeFont.FontFamily.Name != Theme.Small.FontFamily.Name)
                    badgeFont = new Font(Theme.Small.FontFamily, 7.75f);
                return badgeFont;
            }
        }

        static int BadgeWidth(Graphics g, ConnKind k)
        {
            const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int w = TextRenderer.MeasureText(g, Label(k), BadgeFont, new Size(int.MaxValue, 100), f).Width + 2 * Theme.P(5);
            if (k != ConnKind.Lokal && k != ConnKind.Smb) w += Theme.P(3) + GlyphPx(); // Schloss dahinter
            return w;
        }

        /// <summary>Gemeinsame Breite aller Badges (das breiteste), damit links und rechts alles bündig ist.</summary>
        static int CommonWidth(Graphics g)
        {
            int w = 0;
            foreach (ConnKind k in new[] { ConnKind.Lokal, ConnKind.Smb, ConnKind.Ftps, ConnKind.Sftp, ConnKind.Ftp })
                w = Math.Max(w, BadgeWidth(g, k));
            return w;
        }

        /// <summary>Breite der Badge-Spalte: Badge plus kleiner Abstand zum Ordner.</summary>
        public static int SlotWidth(Graphics g)
        {
            return CommonWidth(g) + Theme.P(6);
        }

        /// <summary>
        /// Badge links in der Spalte: grauer Umriss, graue Schrift, das Schloss immer hinter dem Namen (verschlüsselt grau,
        /// unverschlüsseltes FTP offen in Warnfarbe – einzige Farbe, damit es ruhig bleibt). Senkrecht sitzt das Badge auf der
        /// optischen Mitte der Großbuchstaben des Ordnertexts daneben (refFont, senkrecht mittig in refRect gezeichnet).
        /// </summary>
        public static void Draw(Graphics g, ConnKind k, Rectangle slot, bool disabled, Font refFont, Rectangle refRect)
        {
            int h = Theme.P(15);
            // alle Badges gleich breit, Inhalt mittig: dicht am Ordner und trotzdem bündig
            int w = Math.Min(CommonWidth(g), Math.Max(Theme.P(20), slot.Width - Theme.P(6)));
            int mid = CapMiddle(g, refFont, refRect.Y, refRect.Height);
            Rectangle r = new Rectangle(slot.X, mid - h / 2, w, h);
            Color fg = disabled ? Theme.DisabledText : Theme.TextDim;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Shapes.Rounded(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), Theme.P(4)))
            using (Pen pen = new Pen(Theme.Blend(Theme.Surface, fg, 0.45f)))
                g.DrawPath(pen, path);
            g.SmoothingMode = old;

            const TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding |
                                       TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            string text = Label(k);
            Size ts = TextRenderer.MeasureText(g, text, BadgeFont, new Size(int.MaxValue, 100), tf);
            int gpx = GlyphPx();
            int gap = Theme.P(3);
            bool lockIcon = Encrypted(k) || k == ConnKind.Ftp;
            int content = ts.Width + (lockIcon ? gap + gpx : 0);
            int x = r.X + Math.Max(Theme.P(3), (r.Width - content) / 2);
            // Schrift so setzen, dass die Mitte der Großbuchstaben genau auf der Mitte des Badges liegt
            int ty = r.Y + r.Height / 2 - (CapMiddle(g, BadgeFont, 0, 0) - TopOf(g, BadgeFont, 0, 0));
            TextRenderer.DrawText(g, text, BadgeFont, new Rectangle(x, ty, ts.Width, ts.Height), fg, tf);
            if (lockIcon)
            {
                Color lc = Encrypted(k) || disabled ? fg : Theme.Warn;
                Theme.DrawGlyph(g, Encrypted(k) ? GLock : GUnlock, GlyphPt, new Rectangle(x + ts.Width + gap, r.Y, gpx, r.Height), lc, TextFormatFlags.Left);
            }
        }

        /// <summary>Bisheriger Aufruf: Badge senkrecht mittig in der Spalte (ohne Bezugstext).</summary>
        public static void Draw(Graphics g, ConnKind k, Rectangle slot, bool disabled)
        {
            Draw(g, k, slot, disabled, BadgeFont, slot);
        }

        static int GlyphPx()
        {
            return Math.Max(8, (int)Math.Round(GlyphPt * 96f / 72f * Theme.Scale));
        }

        /// <summary>Oberkante einer Textzeile, die TextRenderer mit VerticalCenter in (top, height) setzt.</summary>
        static int TopOf(Graphics g, Font f, int top, int height)
        {
            int lineH = TextRenderer.MeasureText(g, "Ag", f, new Size(int.MaxValue, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Height;
            return top + (height - lineH) / 2;
        }

        /// <summary>Senkrechte Mitte der Großbuchstaben einer mit VerticalCenter gezeichneten Zeile (Grundlinie minus halbe Versalhöhe).</summary>
        static int CapMiddle(Graphics g, Font f, int top, int height)
        {
            FontFamily ff = f.FontFamily;
            float em = f.SizeInPoints * g.DpiY / 72f;
            float ascent = em * ff.GetCellAscent(f.Style) / ff.GetEmHeight(f.Style);
            const float CapHeight = 0.7f; // Segoe UI und Cascadia/Consolas liegen bei etwa 0,7 em
            return (int)Math.Round(TopOf(g, f, top, height) + ascent - em * CapHeight / 2f);
        }
    }
}
