// Sync Pilot – einheitliche Info- und Statuszeile
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SyncPilot
{
    /// <summary>Art einer Meldung in der Info- bzw. Statuszeile.</summary>
    public enum InfoKind { Ok, Info, Warn, Error }

    /// <summary>
    /// Info- und Statuszeile nach der Regel „Info- und Statuszeilen“ (Globale Richtlinien 21.12.2026, Referenz RDP Pilot
    /// 1.79): eine Zeile mit runden Ecken (4 × Skalierung), Fläche 8 % und Rand 28 % der Statusfarbe auf der
    /// Fensterfarbe, links das Symbol aus Segoe Fluent Icons (Erfolg Haken grün, Hinweis Info in Akzentfarbe, Warnung
    /// orange, Fehler rot), Text senkrecht mittig. Erfolgsmeldungen verschwinden nach 5 Sekunden; danach zeigt die Zeile
    /// wieder die Meldung davor (Hinweis, Warnung oder Fehler), sonst ist sie leer (<see cref="Emptied"/>). Hinweise,
    /// Warnungen und Fehler bleiben stehen. Wird der Text gekürzt, steht er ganz im Tooltip.
    /// Mit <see cref="TwoLines"/> bricht der Text auf zwei Zeilen um: nur für Eingabehinweise in kleinen Dialogen
    /// (Ausnahme „Eingabehinweise“ der Regel, 21.12.2026); die Höhe dafür legt der Dialog fest (<see cref="TwoLineHeight"/>).
    /// </summary>
    public class InfoLine : Control
    {
        public const int OkSeconds = 5;
        /// <summary>Die Zeile ist leer geworden (Erfolg abgelaufen ohne Meldung davor, oder <see cref="Clear"/>).</summary>
        public event EventHandler Emptied;
        /// <summary>Ein Klick blendet die Zeile ganz aus (z. B. die Meldung oben im Hauptfenster).</summary>
        public bool ClickToClear;
        /// <summary>Text darf auf zwei Zeilen umbrechen (Eingabehinweise in kleinen Dialogen), danach „…“.</summary>
        public bool TwoLines;

        /// <summary>Höhe einer zweizeiligen Zeile (Platz im Dialog vorsehen, damit er nicht wächst).</summary>
        public static int TwoLineHeight
        {
            get { return Theme.P(12) + 2 * TextRenderer.MeasureText("Ag", TextFont, Size.Empty, TextFormatFlags.NoPadding).Height; }
        }

        /// <summary>Oberflächenschrift der Zeile: Segoe UI Variable Text 10,5 pt (sonst Segoe UI).</summary>
        public static readonly Font TextFont = new Font(HasFont("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI", 10.5f);
        static readonly ModernToolTip Tip = new ModernToolTip();
        readonly Timer okTimer = new Timer();
        string text = "";
        InfoKind kind = InfoKind.Info;
        // stehende Meldung (Hinweis, Warnung, Fehler), die nach einer Erfolgsmeldung wieder erscheint
        string baseText;
        InfoKind baseKind;
        bool truncated;

        public InfoLine()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Height = Theme.P(36);
            okTimer.Interval = OkSeconds * 1000;
            okTimer.Tick += delegate { okTimer.Stop(); RestoreBase(); };
        }

        /// <summary>Gibt es gerade eine Meldung?</summary>
        public bool HasText { get { return text.Length > 0; } }
        public InfoKind Kind { get { return kind; } }
        /// <summary>Angezeigter Text (leer = keine Meldung).</summary>
        public string Message { get { return text; } }

        /// <summary>Meldung zeigen. Erfolg: nach 5 Sekunden wieder die Meldung davor; sonst bleibt sie stehen.</summary>
        public void Show(string message, InfoKind k)
        {
            message = message ?? "";
            okTimer.Stop();
            if (message.Length == 0) { Clear(); return; }
            text = message;
            kind = k;
            if (k == InfoKind.Ok) okTimer.Start();
            else { baseText = message; baseKind = k; }
            AccessibleName = message;
            UpdateTip();
            Invalidate();
        }

        /// <summary>Alles leeren, auch die stehende Meldung.</summary>
        public void Clear()
        {
            okTimer.Stop();
            baseText = null;
            bool had = text.Length > 0;
            text = "";
            AccessibleName = "";
            UpdateTip();
            Invalidate();
            if (had && Emptied != null) Emptied(this, EventArgs.Empty);
        }

        /// <summary>Stehende Meldung vergessen (eine laufende Erfolgsmeldung läuft aus, danach ist die Zeile leer).</summary>
        public void ForgetStanding() { baseText = null; }

        void RestoreBase()
        {
            if (!string.IsNullOrEmpty(baseText)) { text = baseText; kind = baseKind; AccessibleName = text; UpdateTip(); Invalidate(); return; }
            Clear();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (ClickToClear && text.Length > 0) Clear();
        }

        /// <summary>Statusfarbe: Erfolg grün, Hinweis Akzentfarbe, Warnung orange, Fehler rot.</summary>
        public static Color ColorOf(InfoKind k)
        {
            switch (k)
            {
                case InfoKind.Ok: return Theme.Ok;
                case InfoKind.Warn: return Theme.Dark ? Color.FromArgb(240, 170, 80) : Color.FromArgb(200, 110, 0);
                case InfoKind.Error: return Theme.Err;
                default: return Theme.Accent;
            }
        }

        static string GlyphOf(InfoKind k)
        {
            switch (k)
            {
                case InfoKind.Ok: return "\uE930";    // Haken im Kreis
                case InfoKind.Warn: return "\uE7BA";  // Warndreieck
                case InfoKind.Error: return "\uEA39"; // Fehler (Kreis mit X)
                default: return "\uE946";             // Info
            }
        }

        Rectangle TextRect()
        {
            int x = Theme.P(12) + Theme.P(16) + Theme.P(10);
            return new Rectangle(x, 0, Math.Max(0, Width - x - Theme.P(12)), Height);
        }

        void UpdateTip()
        {
            truncated = false;
            if (text.Length > 0 && IsHandleCreated)
            {
                Rectangle tr = TextRect();
                if (TwoLines)
                {
                    int line = TextRenderer.MeasureText("Ag", TextFont, Size.Empty, TextFormatFlags.NoPadding).Height;
                    Size need = TextRenderer.MeasureText(text, TextFont, new Size(Math.Max(1, tr.Width), 0),
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    truncated = need.Height > 2 * line || need.Height > tr.Height;
                }
                else
                {
                    Size need = TextRenderer.MeasureText(text, TextFont, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    truncated = need.Width > tr.Width;
                }
            }
            Tip.SetToolTip(this, truncated ? text : null);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateTip();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateTip();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color bg = Parent != null ? Parent.BackColor : Theme.Bg;
            g.Clear(bg);
            if (text.Length == 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = ColorOf(kind);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, Theme.P(4)))
            using (SolidBrush fill = new SolidBrush(Theme.Blend(bg, c, 0.08f)))
            using (Pen pen = new Pen(Theme.Blend(bg, c, 0.28f)))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            Theme.DrawGlyph(g, GlyphOf(kind), 11f, new Rectangle(Theme.P(12), 0, Theme.P(16), Height), c, TextFormatFlags.HorizontalCenter);
            if (TwoLines)
            {
                // höchstens zwei Zeilen, senkrecht mittig; was nicht passt, endet mit „…“ (ganzer Text im Tooltip)
                Rectangle tr = TextRect();
                const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                int line = TextRenderer.MeasureText(g, "Ag", TextFont, Size.Empty, TextFormatFlags.NoPadding).Height;
                int h = Math.Min(2 * line, TextRenderer.MeasureText(g, text, TextFont, new Size(Math.Max(1, tr.Width), 0), wrap).Height);
                Rectangle box = new Rectangle(tr.X, (Height - h) / 2, tr.Width, h);
                TextRenderer.DrawText(g, text, TextFont, box, Theme.Text,
                    wrap | TextFormatFlags.Left | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis);
            }
            else
                TextRenderer.DrawText(g, text, TextFont, TextRect(), Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        static bool HasFont(string family)
        {
            foreach (FontFamily f in FontFamily.Families)
                if (string.Equals(f.Name, family, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) okTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
