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
                default: return Ui.Get(TextId.ConnLocal);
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
                case ConnKind.Smb: return Ui.Get(TextId.ConnDescSmb);
                case ConnKind.Ftps: return Ui.Get(TextId.ConnDescFtps);
                case ConnKind.Sftp: return Ui.Get(TextId.ConnDescSftp);
                case ConnKind.Ftp: return Ui.Get(TextId.ConnDescFtp);
                default: return Ui.Get(TextId.ConnDescLocal);
            }
        }

        /// <summary>Zeile für den Tooltip, z. B. „Verbindung – PC: lokal · Server: SFTP über SSH (verschlüsselt)“.</summary>
        public static string Tip(SyncJob job)
        {
            return Ui.Get(TextId.ConnTip, job.ShortSide(true), Describe(Of(job.FolderA)), job.ShortSide(false), Describe(Of(job.FolderB)));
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
            if (k != ConnKind.Lokal && k != ConnKind.Smb) w += Theme.P(11); // Schloss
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
        /// Badge links in der Spalte, senkrecht mittig: grauer Umriss, graue Schrift; verschlüsselt mit Schloss davor,
        /// unverschlüsseltes FTP mit offenem Schloss in Warnfarbe dahinter (einzige Farbe, damit es ruhig bleibt).
        /// </summary>
        public static void Draw(Graphics g, ConnKind k, Rectangle slot, bool disabled)
        {
            int h = Theme.P(15);
            // alle Badges gleich breit, Inhalt mittig: dicht am Ordner und trotzdem bündig
            int w = Math.Min(CommonWidth(g), Math.Max(Theme.P(20), slot.Width - Theme.P(6)));
            Rectangle r = new Rectangle(slot.X, slot.Y + (slot.Height - h) / 2, w, h);
            Color fg = disabled ? Theme.DisabledText : Theme.TextDim;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Shapes.Rounded(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), Theme.P(4)))
            using (Pen pen = new Pen(Theme.Blend(Theme.Surface, fg, 0.45f)))
                g.DrawPath(pen, path);
            g.SmoothingMode = old;
            int gw = Theme.P(11);
            int x = r.X + Math.Max(Theme.P(3), (r.Width - BadgeWidth(g, k)) / 2 + Theme.P(5));
            if (Encrypted(k))
            {
                Theme.DrawGlyph(g, GLock, GlyphPt, new Rectangle(x, r.Y, gw - Theme.P(2), r.Height), fg, TextFormatFlags.Left);
                x += gw;
            }
            const TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                                       TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            string text = Label(k);
            int tw = TextRenderer.MeasureText(g, text, BadgeFont, new Size(int.MaxValue, 100), tf).Width;
            TextRenderer.DrawText(g, text, BadgeFont, new Rectangle(x, r.Y, Math.Min(tw, r.Right - x - Theme.P(3)), r.Height), fg, tf);
            if (k == ConnKind.Ftp)
                Theme.DrawGlyph(g, GUnlock, GlyphPt, new Rectangle(x + tw + Theme.P(2), r.Y, gw, r.Height),
                    disabled ? fg : Theme.Warn, TextFormatFlags.Left);
        }
    }
}
