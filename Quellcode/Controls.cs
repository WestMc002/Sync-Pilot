// Sync Pilot – eigene Steuerelemente im Windows-11-Stil
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SyncPilot
{
    public enum BtnKind { Primary, Secondary, Soft, Subtle, Nav }

    /// <summary>Knopfart nach „Design › Einstellungsseiten › Knopfgröße und Aussehen“ (Regel vom 21.12.2026).</summary>
    public enum BtnSize { Default, Footer, Row, Bar, Icon }

    public class FlatButton : Button
    {
        public BtnKind Kind;
        /// <summary>Nur bei <see cref="BtnKind.Subtle"/>: Text und Symbol grau, bis man darüberfährt (für selten gebrauchte Knöpfe).</summary>
        public bool Dim;
        public string Glyph;
        /// <summary>Symbolgröße in Punkt (0 = Standard: Navigation 14, sonst 10).</summary>
        public float GlyphSize;
        /// <summary>Knopfart (Größe, Schrift, Innenabstand); gesetzt über <see cref="Footer"/>, <see cref="Row"/>,
        /// <see cref="Bar"/> bzw. <see cref="Icon"/>.</summary>
        public BtnSize SizeKind;
        bool selected, hover, down;

        /// <summary>Schrift der Fußknöpfe und Knopfleisten: Segoe UI Variable Text 10,5 pt halbfett.</summary>
        public static readonly Font FooterFont = MakeFont(10.5f, true);
        /// <summary>Schrift der Knöpfe in Kartenzeilen: Segoe UI Variable Text 10 pt.</summary>
        public static readonly Font RowFont = MakeFont(10f, false);

        static Font MakeFont(float size, bool semibold)
        {
            string[] names = semibold
                ? new[] { "Segoe UI Variable Text Semibold", "Segoe UI Semibold", "Segoe UI" }
                : new[] { "Segoe UI Variable Text", "Segoe UI" };
            foreach (string n in names)
            {
                try
                {
                    using (FontFamily f = new FontFamily(n)) { }
                    return new Font(n, size);
                }
                catch (ArgumentException) { }
            }
            return new Font(FontFamily.GenericSansSerif, size);
        }

        /// <summary>
        /// Fußknöpfe („Abbrechen“/„Speichern“ unter Karten und in Dialogen, Rückfragen): 36 × Skalierung hoch, mindestens
        /// 120 breit, 16 Rand je Seite, alle Knöpfe des Paars gleich breit (nach dem längsten Text).
        /// </summary>
        public static void Footer(params FlatButton[] buttons)
        {
            int w = Theme.P(120);
            foreach (FlatButton b in buttons)
            {
                b.SizeKind = BtnSize.Footer;
                b.Font = FooterFont;
                b.Height = Theme.P(36);
                b.FitWidth();
                w = Math.Max(w, b.Width);
            }
            foreach (FlatButton b in buttons) b.Width = w;
        }

        /// <summary>Knöpfe in einer Kartenzeile („Durchsuchen …“, „Prüfen“): 32 hoch, mindestens 96 breit, 12 Rand, 10 pt.</summary>
        public static void Row(params FlatButton[] buttons)
        {
            foreach (FlatButton b in buttons)
            {
                b.SizeKind = BtnSize.Row;
                b.Font = RowFont;
                b.Height = Theme.P(32);
                b.FitWidth();
            }
        }

        /// <summary>Knopfleiste unter einer Liste: 36 hoch, mindestens 120 breit, 16 Rand, Symbol links vom Text.</summary>
        public static void Bar(params FlatButton[] buttons)
        {
            foreach (FlatButton b in buttons)
            {
                b.SizeKind = BtnSize.Bar;
                b.Font = FooterFont;
                b.Height = Theme.P(36);
                b.FitWidth();
            }
        }

        /// <summary>Symbolknopf (nur Symbol, 12 pt, quadratisch): in Listenzeilen 32, neben einem Feld so hoch wie das Feld.</summary>
        public static void Icon(FlatButton b, int size)
        {
            b.SizeKind = BtnSize.Icon;
            b.GlyphSize = 12f;
            b.Size = new Size(size, size);
        }

        public bool Selected
        {
            get { return selected; }
            set { selected = value; Invalidate(); }
        }

        public FlatButton(string text, string glyph, BtnKind kind)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Text = text;
            Glyph = glyph;
            Kind = kind;
            Font = kind == BtnKind.Primary ? Theme.Bold : Theme.Body;
            Cursor = Cursors.Hand;
            Height = Theme.P(kind == BtnKind.Nav ? 40 : 36);
            FitWidth();
            if (string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(glyph)) AccessibleName = L.T("Schaltfläche");
        }

        /// <summary>
        /// Textbreite ohne Innenabstand. Ohne Graphics beachtet MeasureText NoPadding nicht und liefert zu viel (Regel vom 22.12.2026).
        /// </summary>
        internal static int TextWidth(string text, Font font)
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                return TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
        }

        public void FitWidth()
        {
            if (Kind == BtnKind.Nav || SizeKind == BtnSize.Icon) return;
            if (string.IsNullOrEmpty(Text)) { Width = Height; return; }
            if (SizeKind == BtnSize.Default)
            {
                int w0 = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix).Width + Theme.P(28);
                if (!string.IsNullOrEmpty(Glyph)) w0 += Theme.P(24);
                Width = w0;
                return;
            }
            // Fuß, Kartenzeile, Knopfleiste: Text (ohne Innenabstand gemessen) + Symbol + Rand je Seite, mit Mindestbreite
            int pad = Theme.P(SizeKind == BtnSize.Row ? 12 : 16);
            int min = Theme.P(SizeKind == BtnSize.Row ? 96 : 120);
            int w = TextWidth(Text, Font) + 2 * pad;
            if (!string.IsNullOrEmpty(Glyph)) w += Theme.P(16) + Theme.P(8);
            Width = Math.Max(min, w);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            g.Clear(parentBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = Theme.P(Kind == BtnKind.Nav ? 5 : 4); // Knöpfe: Ecken 4 × Skalierung (Regel vom 21.12.2026)
            Color bg = parentBg, fg = Theme.Text, border = Color.Empty;

            switch (Kind)
            {
                case BtnKind.Primary:
                    bg = down ? Theme.Blend(Theme.Accent, parentBg, 0.2f) : hover ? Theme.AccentHover : Theme.Accent;
                    fg = Theme.AccentText;
                    break;
                case BtnKind.Secondary:
                    bg = down ? Theme.Pressed : hover ? Theme.ControlHover : Theme.ControlBg;
                    border = Theme.ControlBorder;
                    break;
                case BtnKind.Soft:
                    bg = down ? Theme.Blend(Theme.AccentSoft, Theme.Accent, 0.15f) : hover ? Theme.Blend(Theme.AccentSoft, Theme.Accent, 0.08f) : Theme.AccentSoft;
                    fg = Theme.AccentSoftText;
                    border = Theme.Blend(Theme.AccentSoft, Theme.Accent, 0.25f);
                    break;
                case BtnKind.Subtle:
                    bg = down ? Theme.Pressed : hover ? Theme.Hover : parentBg;
                    if (Dim && !hover && !down) fg = Theme.TextDim; // dezent grau, beim Darüberfahren normale Textfarbe
                    break;
                case BtnKind.Nav:
                    bg = selected ? Theme.NavSel : down ? Theme.Pressed : hover ? Theme.Hover : parentBg;
                    break;
            }
            if (!Enabled)
            {
                fg = Theme.DisabledText;
                if (Kind == BtnKind.Primary || Kind == BtnKind.Soft) bg = Theme.Disabled;
                if (border != Color.Empty) border = Theme.Border;
            }

            if (bg != parentBg) Theme.FillRound(g, r, rad, bg);
            if (border != Color.Empty) Theme.DrawRound(g, r, rad, border, 1f);

            if (Kind == BtnKind.Nav)
            {
                if (selected)
                    Theme.FillRound(g, new Rectangle(0, Height / 2 - Theme.P(8), Theme.P(3), Theme.P(16)), Theme.P(2), Theme.Accent);
                int x = Theme.P(14);
                if (!string.IsNullOrEmpty(Glyph))
                {
                    // etwas größer, damit die eingeklappte Navigation gut lesbar bleibt
                    Theme.DrawGlyph(g, Glyph, GlyphSize > 0 ? GlyphSize : 14f, new Rectangle(x - Theme.P(2), 0, Theme.P(24), Height), fg, TextFormatFlags.HorizontalCenter);
                    x += Theme.P(32);
                }
                if (Width - x - Theme.P(8) > Theme.P(20)) // eingeklappt: nur das Symbol
                    Theme.DrawText(g, Text, selected ? Theme.Bold : Font, new Rectangle(x, 0, Width - x - Theme.P(8), Height), fg, TextFormatFlags.Left);
            }
            else
            {
                bool hasText = !string.IsNullOrEmpty(Text);
                bool hasGlyph = !string.IsNullOrEmpty(Glyph);
                int tw = hasText ? TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width : 0;
                // Symbol in allen Knöpfen 16 × 16 × Skalierung (Segoe Fluent Icons 12 pt), senkrecht genau auf der Knopfmitte,
                // 8 Abstand zum Text, Symbol und Text zusammen mittig (Regel „Knopfgröße und Aussehen“, 21.12.2026)
                int gw = hasGlyph ? Theme.P(16) : 0;
                int gap = hasText && hasGlyph ? Theme.P(8) : 0;
                int x = (Width - (tw + gw + gap)) / 2;
                if (hasGlyph)
                {
                    Theme.DrawGlyph(g, Glyph, GlyphSize > 0 ? GlyphSize : 12f, new Rectangle(x, 0, gw, Height), fg, TextFormatFlags.HorizontalCenter);
                }
                if (hasText)
                    Theme.DrawText(g, Text, Font, new Rectangle(x + gw + gap, 0, tw + Theme.P(4), Height), fg, TextFormatFlags.Left | TextFormatFlags.NoPadding);
            }

            if (Focused && ShowFocusCues)
                Theme.DrawRound(g, new Rectangle(1, 1, Width - 3, Height - 3), rad, Theme.Text, 1.5f);
        }
    }

    public class ToggleSwitch : CheckBox
    {
        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            Size = new Size(Theme.P(44), Theme.P(24));
            Cursor = Cursors.Hand;
            Text = "";
        }

        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            int rad = r.Height / 2;
            Color on = Enabled ? Theme.Accent : Theme.DisabledText;
            Color off = Enabled ? Theme.TextDim : Theme.DisabledText;
            int d = Theme.P(12);
            int y = r.Top + (r.Height - d) / 2;
            if (Checked)
            {
                Theme.FillRound(g, r, rad, on);
                using (SolidBrush b = new SolidBrush(Theme.Dark ? Theme.AccentText : Color.White))
                    g.FillEllipse(b, r.Right - Theme.P(5) - d, y, d, d);
            }
            else
            {
                Theme.DrawRound(g, r, rad, off, 1f);
                using (SolidBrush b = new SolidBrush(off))
                    g.FillEllipse(b, r.Left + Theme.P(5), y, d, d);
            }
            if (Focused && ShowFocusCues)
                Theme.DrawRound(g, new Rectangle(0, 0, Width - 1, Height - 1), rad + 1, Theme.Text, 1f);
        }
    }

    /// <summary>
    /// Bildlauf-Bereich, der beim Anklicken eines Felds nicht springt: WinForms scrollt sonst beim ersten Fokus
    /// das ganze Steuerelement (bzw. seine Karte) in den Sichtbereich und malt dabei doppelt. Mit der Tastatur
    /// (Tab) wird weiterhin dorthin geblättert.
    /// </summary>
    public class ScrollPanel : Panel
    {
        /// <summary>true: gar nicht blättern (z. B. während „Speichern“, damit die Seite stehen bleibt).</summary>
        public bool Hold;

        public ScrollPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }

        protected override Point ScrollToControl(Control activeControl)
        {
            // Ist das Feld (auch nur teilweise) zu sehen – also z. B. gerade angeklickt –, nicht blättern.
            // Nur wenn es ganz außerhalb liegt (Tab-Taste), wie gewohnt dorthin blättern.
            // Mausklick: nie blättern. Beim ersten Klick in die Ansicht gibt Windows den Fokus zunächst dem
            // ersten Feld der Seite (ganz oben) – das ließ die Seite nach oben springen.
            if (Hold || Control.MouseButtons != MouseButtons.None) return DisplayRectangle.Location;
            try
            {
                if (activeControl != null && activeControl.IsHandleCreated)
                {
                    Rectangle r = RectangleToClient(activeControl.RectangleToScreen(activeControl.ClientRectangle));
                    if (r.IntersectsWith(ClientRectangle)) return DisplayRectangle.Location;
                }
            }
            catch { }
            return base.ScrollToControl(activeControl);
        }
    }

    public class ModeCard : RadioButton
    {
        public string Glyph, Title, Desc;
        bool hover;

        public ModeCard(string glyph, string title, string desc)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Glyph = glyph;
            Title = title;
            Desc = desc;
            Text = title;
            AutoSize = false;
            Height = Theme.P(124);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            int rad = Theme.P(8);
            Color bg = Checked ? Theme.AccentSoft : hover ? Theme.Hover : Theme.Surface;
            Theme.FillRound(g, r, rad, bg);
            Theme.DrawRound(g, r, rad, Checked ? Theme.Accent : Theme.Border, Checked ? 2f : 1f);
            int pad = Theme.P(14);
            Theme.DrawGlyph(g, Glyph, 15f, new Rectangle(pad, pad, Theme.P(28), Theme.P(28)), Checked ? Theme.Accent : Theme.TextDim, TextFormatFlags.Left);
            Theme.DrawText(g, Title, Theme.Bold, new Rectangle(pad, Theme.P(48), Width - 2 * pad, Theme.P(22)), Theme.Text, TextFormatFlags.Left);
            TextRenderer.DrawText(g, Desc, Theme.Small, new Rectangle(pad, Theme.P(72), Width - 2 * pad, Height - Theme.P(78)),
                Theme.TextDim, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left);
            if (Focused && ShowFocusCues)
                Theme.DrawRound(g, new Rectangle(4, 4, Width - 9, Height - 9), rad - 2, Theme.Text, 1f);
        }
    }

    public class Pill : RadioButton
    {
        int count;
        bool hover;
        readonly bool showCount;

        public int Count
        {
            get { return count; }
            set { count = value; FitWidth(); Invalidate(); }
        }

        int alert;
        /// <summary>Zähler einfärben, solange er nicht 0 ist: 0 = normal, 1 = orange (Konflikte), 2 = rot (Fehler).</summary>
        public int Alert
        {
            get { return alert; }
            set { if (alert != value) { alert = value; Invalidate(); } }
        }

        public Pill(string text) : this(text, true) { }

        /// <summary>showCount = false: reine Auswahl ohne Zähler (z. B. in den Einstellungen).</summary>
        public Pill(string text, bool showCount)
        {
            this.showCount = showCount;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = text;
            AutoSize = false;
            Height = Theme.P(32);
            Cursor = Cursors.Hand;
            Font = Theme.Body;
            FitWidth();
        }

        // Innenabstand links und rechts gleich (Text vorne, Zähler hinten), damit die Pille mittig wirkt
        static int Pad { get { return Theme.P(12); } }
        static int Gap { get { return Theme.P(8); } }

        /// <summary>Breite des Zählers (Zahl ohne Innenabstand plus 6 links und rechts).</summary>
        static int CountWidth(string c)
        {
            return FlatButton.TextWidth(c, Theme.Small) + Theme.P(12);
        }

        void FitWidth()
        {
            // genau so breit wie gemalt: Abstand + Text + (Lücke + Zähler) + derselbe Abstand
            int tw = FlatButton.TextWidth(Text, Font);
            Width = Pad + tw + (showCount ? Gap + CountWidth(count.ToString("N0")) : 0) + Pad;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = r.Height / 2;
            Color fg;
            if (Checked)
            {
                Theme.FillRound(g, r, rad, Theme.Accent);
                fg = Theme.AccentText;
            }
            else
            {
                Theme.FillRound(g, r, rad, hover ? Theme.ControlHover : Theme.ControlBg);
                Theme.DrawRound(g, r, rad, Theme.ControlBorder, 1f);
                fg = Theme.Text;
            }
            int tw = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            int x = Pad;
            Theme.DrawText(g, Text, Font, new Rectangle(x, 0, tw + 2, Height), fg, TextFormatFlags.NoPadding);
            if (!showCount)
            {
                if (Focused && ShowFocusCues)
                    Theme.DrawRound(g, new Rectangle(2, 2, Width - 5, Height - 5), rad - 2, Checked ? Theme.AccentText : Theme.Text, 1f);
                return;
            }
            string c = count.ToString("N0");
            int cw = CountWidth(c);
            // Zähler rechtsbündig mit demselben Abstand wie der Text links
            Rectangle br = new Rectangle(Width - Pad - cw, Height / 2 - Theme.P(9), cw, Theme.P(18));
            Color bbg = Checked ? Theme.Blend(Theme.Accent, Theme.AccentText, 0.25f) : Theme.NeutralBg;
            Color bfg = Checked ? Theme.AccentText : Theme.Text;
            if (count > 0 && alert > 0)
            {
                // Fehler rot, Konflikte orange – auch bei ausgewähltem Filter gut zu sehen
                bbg = alert >= 2 ? Theme.Err : Theme.Warn;
                bfg = Theme.Bg; // hell: weiß auf Orange/Rot, dunkel: dunkel auf hellem Gelb/Rot – beides gut lesbar
            }
            Theme.FillRound(g, br, Theme.P(9), bbg);
            Theme.DrawCentered(g, c, Theme.Small, br, bfg);
            if (Focused && ShowFocusCues)
                Theme.DrawRound(g, new Rectangle(2, 2, Width - 5, Height - 5), rad - 2, Checked ? Theme.AccentText : Theme.Text, 1f);
        }
    }

    public class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, r, Theme.P(8), Theme.Surface);
            // Karte mit Liste: oben in der Farbe des Spaltenkopfs (an den abgerundeten Ecken sieht man die Karte)
            if (hosted != null && hosted.Visible)
            {
                int hh = hosted.HeaderHeight;
                if (hh > 0)
                    using (GraphicsPath p = Theme.Round(r, Theme.P(8)))
                    {
                        Region clip = g.Clip;
                        g.SetClip(new Rectangle(0, 0, Width, 1 + Math.Max(1, hh - ThemedListView.HeaderGap)));
                        using (SolidBrush b = new SolidBrush(ThemedListView.HeadBg)) g.FillPath(b, p);
                        g.Clip = clip;
                    }
            }
            Theme.DrawRound(g, r, Theme.P(8), Theme.Border, 1f);
        }

        ThemedListView hosted;
        Panel corner, cornerBottom;

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr OpenThemeData(IntPtr hwnd, string classList);
        [System.Runtime.InteropServices.DllImport("uxtheme.dll")]
        static extern int CloseThemeData(IntPtr theme);
        [System.Runtime.InteropServices.DllImport("uxtheme.dll")]
        static extern int DrawThemeBackground(IntPtr theme, IntPtr hdc, int part, int state, ref RECT r, IntPtr clip);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        /// <summary>
        /// Spur der senkrechten Bildlaufleiste im Stil von Windows zeichnen (hell bzw. dunkel wie die Liste), damit die
        /// Leiste optisch bis zum unteren Rahmen der Karte reicht.
        /// </summary>
        void PaintTrack(Graphics g, Rectangle r) { PaintTrack(g, r, hosted.Handle); }

        public static void PaintTrack(Graphics g, Rectangle r, IntPtr owner)
        {
            if (Theme.Dark)
            {
                // Das dunkle Design liefert hier nichts, der Ersatz wäre hell (heller Strich über und unter der Leiste):
                // Farbe der dunklen Spur von Windows direkt
                using (SolidBrush b = new SolidBrush(Color.FromArgb(23, 23, 23))) g.FillRectangle(b, r);
                return;
            }
            bool done = false;
            IntPtr theme = IntPtr.Zero;
            IntPtr hdc = IntPtr.Zero;
            try
            {
                theme = OpenThemeData(owner, "ScrollBar");
                if (theme != IntPtr.Zero)
                {
                    // nach unten verlängert, damit kein Ende der Spur (Pfeilbereich) gezeichnet wird
                    RECT rc = new RECT { Left = r.Left, Top = r.Top - r.Height, Right = r.Right, Bottom = r.Bottom + r.Height };
                    hdc = g.GetHdc();
                    done = DrawThemeBackground(theme, hdc, 7, 1, ref rc, IntPtr.Zero) == 0; // SBP_LOWERTRACKVERT, SCRS_NORMAL
                }
            }
            catch { done = false; }
            finally
            {
                if (hdc != IntPtr.Zero) g.ReleaseHdc(hdc);
                if (theme != IntPtr.Zero) CloseThemeData(theme);
            }
            if (!done) using (SolidBrush b = new SolidBrush(SystemColors.ScrollBar)) g.FillRectangle(b, r);
        }

        /// <summary>
        /// Liste füllt die Karte bis auf den Rahmen (wie Spaltenkopf und Liste auf der Seite „Aufgaben“): ohne Rand
        /// oben und unten, Ecken passend abgerundet. Über der senkrechten Bildlaufleiste setzt ein kleines Feld den
        /// Spaltenkopf bis zum Rand fort (die Leiste reicht sonst bis ganz nach oben und unterbricht den Kopf).
        /// </summary>
        public void HostList(ThemedListView list)
        {
            hosted = list;
            corner = new Panel();
            corner.BackColor = ThemedListView.HeadBg;
            corner.Visible = false;
            corner.Paint += delegate (object s, PaintEventArgs e)
            {
                // Kopf bis zur Linie, darunter der weiße Streifen bzw. über der Bildlaufleiste schon deren Spur
                int lineY = Math.Max(0, corner.Height - ThemedListView.HeaderGap - 1);
                using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, lineY, corner.Width, lineY);
                int below = corner.Height - lineY - 1;
                if (below > 0 && hosted != null)
                {
                    int sb = hosted.Width - hosted.ClientSize.Width;
                    using (SolidBrush b = new SolidBrush(Theme.Surface)) e.Graphics.FillRectangle(b, 0, lineY + 1, corner.Width, below);
                    if (sb > 0) PaintTrack(e.Graphics, new Rectangle(corner.Width - sb, lineY + 1, sb, below));
                }
            };
            Controls.Add(corner);
            corner.BringToFront();
            cornerBottom = new Panel();
            cornerBottom.Visible = false;
            cornerBottom.Paint += delegate (object s, PaintEventArgs e) { PaintTrack(e.Graphics, cornerBottom.ClientRectangle); };
            Controls.Add(cornerBottom);
            cornerBottom.BringToFront();
            Resize += delegate { LayoutHosted(); };
            list.ScrollBarChanged += delegate { LayoutHosted(); };
            list.HandleCreated += delegate { LayoutHosted(); };
        }

        void LayoutHosted()
        {
            if (hosted == null) return;
            // Unten etwas Luft bis zum Rahmen (die Karte ist dort weiß wie die Zeilen), oben bündig am Rahmen. Die Liste
            // ist genau so hoch wie der Kopf plus ganze Zeilen: So ist unten nie eine Zeile angeschnitten; die letzte
            // Zeile hat keine Trennlinie, darunter nur 4 × Skalierung – die Karte wird dafür passend kürzer.
            int gap = Theme.P(4);
            int r = Math.Max(1, Theme.P(8) - 1), w = Width - 2, h = Height - 2 - gap;
            int rh = hosted.RowHeight, hh0 = hosted.HeaderHeight;
            if (rh > 0 && hh0 > 0 && h > hh0 + rh)
            {
                h = hh0 + (h - hh0) / rh * rh;
                // Der Rest unter der letzten ganzen Zeile käme sonst als (fast) leere Zeile in die Karte: die Karte
                // selbst wird so viel kürzer, darunter ist der Fensterhintergrund. Der Abstand bleibt immer gleich.
                int want = h + 2 + gap;
                if (Height > want) { Height = want; return; } // Resize ruft LayoutHosted erneut auf
            }
            if (w < 2 * r || h < 2 * r) return;
            hosted.SetBounds(1, 1, w, h);
            // Umriss = Innenfläche der Karte (oben und, da der Abstand unten kleiner als die Rundung ist, auch unten
            // abgerundet), in die Koordinaten der Liste verschoben
            SetRegion(hosted, Theme.Round(new Rectangle(0, 0, w, Height - 2), r));
            // tatsächliche Breite der Leiste (SystemInformation kennt nur die Breite bei Programmstart bzw. 100 %)
            int sb = hosted.VScrollVisible ? Math.Max(0, w - hosted.ClientSize.Width) : 0, hh = hosted.HeaderHeight;
            if (sb > 0 && hh > 0)
            {
                // ein paar Pixel nach links über das Ende der Spaltenköpfe: dort zeichnet Windows sonst einen weißen Rest
                int ov = Theme.P(4), cw = sb + ov;
                corner.SetBounds(1 + w - cw, 1, cw, hh);
                using (GraphicsPath p = new GraphicsPath())
                {
                    int d = 2 * r;
                    p.AddLine(0, 0, cw - r, 0);
                    p.AddArc(cw - d, 0, d, d, 270, 90);
                    p.AddLine(cw, hh, 0, hh);
                    p.CloseFigure();
                    SetRegion(corner, (GraphicsPath)p.Clone());
                }
                corner.Visible = true;
                corner.BringToFront();
                corner.Invalidate();
            }
            else corner.Visible = false;
            // unter der Bildlaufleiste die Spur bis zum Rahmen fortsetzen (unten rechts passend abgerundet)
            int below = Height - 2 - h;
            if (sb > 0 && below > 0)
            {
                cornerBottom.SetBounds(1 + w - sb, 1 + h, sb, below);
                SetRegion(cornerBottom, Theme.Round(new Rectangle(-(w - sb), -h, w, Height - 2), r));
                cornerBottom.Visible = true;
                cornerBottom.BringToFront();
                cornerBottom.Invalidate();
            }
            else cornerBottom.Visible = false;
            Invalidate();
        }

        static void SetRegion(Control c, GraphicsPath p)
        {
            Region old = c.Region;
            c.Region = new Region(p);
            p.Dispose();
            if (old != null) old.Dispose();
        }
    }

    public class InputBox : Panel
    {
        public readonly TextBox Box;

        public InputBox(bool mono, bool multiline)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Input;
            Box = new TextBox();
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = Theme.Input;
            Box.ForeColor = Theme.Text;
            Box.Font = mono ? Theme.Mono : Theme.Body;
            Box.Multiline = multiline;
            // Cascadia Mono: Unterlängen (g, y, p) ragen über die automatische Zeilenhöhe des Textfelds hinaus und wurden
            // abgeschnitten – Höhe selbst setzen (Schrifthöhe + etwas Luft)
            if (mono && !multiline)
            {
                Box.AutoSize = false;
                Box.Height = TextRenderer.MeasureText("Agjpqy|", Box.Font).Height + Theme.P(3);
            }
            if (multiline)
            {
                Box.ScrollBars = ScrollBars.Vertical;
                Box.AcceptsReturn = true;
                Box.WordWrap = false;
            }
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Controls.Add(Box);
            Height = Theme.P(36);
            Cursor = Cursors.IBeam;
            Click += delegate { Box.Focus(); };
            Box.HandleCreated += delegate { Theme.DarkScroll(Box); };
        }

        public override string Text
        {
            get { return Box.Text; }
            set { Box.Text = value; }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        // grauer Hinweistext im leeren Feld (z. B. „Aufgaben suchen“)
        string cue;
        public string Cue
        {
            get { return cue; }
            set
            {
                cue = value;
                if (Box.IsHandleCreated) SendMessage(Box.Handle, 0x1501, (IntPtr)1, cue ?? "");
                else Box.HandleCreated += delegate { SendMessage(Box.Handle, 0x1501, (IntPtr)1, cue ?? ""); };
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int pad = Theme.P(10);
            if (Box.Multiline)
                Box.SetBounds(pad, Theme.P(8), Math.Max(10, Width - 2 * pad), Math.Max(10, Height - Theme.P(16)));
            else
                Box.SetBounds(pad, (Height - Box.Height) / 2, Math.Max(10, Width - 2 * pad), Box.Height);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = Theme.P(5);
            Theme.FillRound(g, r, rad, Theme.Input);
            bool focus = Box.Focused;
            Theme.DrawRound(g, r, rad, Theme.ControlBorder, 1f);
            if (focus)
            {
                g.SmoothingMode = SmoothingMode.None;
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                    g.FillRectangle(b, rad, Height - Theme.P(2), Width - 2 * rad, Theme.P(2));
            }
        }
    }

    public class ThemedListView : ListView
    {
        public Func<DrawListViewSubItemEventArgs, Color, bool> CustomDraw;
        public bool StretchLast = true;
        /// <summary>Spalte, die die restliche Breite bekommt (-1 = letzte Spalte). Mit gesetzter Spalte passt die Liste
        /// ohne waagrechte Bildlaufleiste in das Fenster, solange die Spalte ihre Mindestbreite behält.</summary>
        public int FillColumn = -1;
        public int FillMin = 120;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref LVITEM lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr hWnd, int index);

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if ((m.Msg == 0x000F || m.Msg == 0x0005) && IsHandleCreated) // WM_PAINT, WM_SIZE
            {
                bool v = VScrollVisible;
                // Zeilen dazugekommen bzw. gescrollt: Windows verschiebt beim Scrollen das alte Bild, die Zeile, die
                // bisher unten stand (ohne Trennlinie), braucht jetzt ihre Linie – dann alles neu zeichnen
                int count = VirtualMode ? VirtualListSize : Items.Count;
                int topIndex = m.Msg == 0x000F && View == View.Details ? (int)SendMessage(Handle, 0x1027, IntPtr.Zero, IntPtr.Zero) : lastTopIndex; // LVM_GETTOPINDEX
                if (count != lastCount || topIndex != lastTopIndex)
                {
                    bool redraw = lastCount > 0 || lastTopIndex != topIndex;
                    lastCount = count;
                    lastTopIndex = topIndex;
                    if (redraw) Invalidate();
                }
                int rh = RowHeight, hh = HeaderHeight;
                if (v != lastVScroll || rh != lastRowHeight || hh != lastHeaderHeight)
                {
                    lastVScroll = v;
                    lastRowHeight = rh;
                    lastHeaderHeight = hh;
                    if (ScrollBarChanged != null) BeginInvoke((Action)delegate { if (ScrollBarChanged != null) ScrollBarChanged(this, EventArgs.Empty); });
                }
            }
            // Der dunkle Windows-Stil zeichnet unter der letzten Zeile senkrechte Spaltenlinien – die freie
            // Fläche danach einfarbig übermalen (hell und dunkel gleich)
            if (m.Msg == 0x000F && View == View.Details && IsHandleCreated)
            {
                try
                {
                    int rows = VirtualMode ? VirtualListSize : Items.Count;
                    int top = 0;
                    if (rows > 0) top = GetItemRect(rows - 1).Bottom;
                    else
                    {
                        IntPtr header = SendMessage(Handle, 0x101F, IntPtr.Zero, IntPtr.Zero);
                        RECT hr;
                        if (header != IntPtr.Zero && GetWindowRect(header, out hr)) top = hr.Bottom - hr.Top;
                    }
                    if (top < ClientSize.Height)
                    {
                        top = Math.Max(0, top);
                        using (Graphics g = CreateGraphics())
                        using (SolidBrush b = new SolidBrush(BackColor))
                            g.FillRectangle(b, 0, top, ClientSize.Width, ClientSize.Height - top);
                    }
                }
                catch { }
            }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        /// <summary>Hintergrund der Spaltenköpfe, wie auf der Seite „Aufgaben“.</summary>
        public static Color HeadBg { get { return TaskListHeader.HeadBg; } }

        /// <summary>Weiße Luft unter dem Spaltenkopf (gleich viel wie unter der letzten Zeile der Karte).</summary>
        public static int HeaderGap { get { return Theme.P(4); } }

        /// <summary>Höhe der Spaltenköpfe in Pixeln (0 = unbekannt).</summary>
        public int HeaderHeight
        {
            get
            {
                if (!IsHandleCreated || View != View.Details) return 0;
                try
                {
                    IntPtr header = SendMessage(Handle, 0x101F, IntPtr.Zero, IntPtr.Zero); // LVM_GETHEADER
                    RECT hr;
                    if (header != IntPtr.Zero && GetWindowRect(header, out hr)) return hr.Bottom - hr.Top;
                }
                catch { }
                return 0;
            }
        }

        /// <summary>Senkrechte Bildlaufleiste sichtbar?</summary>
        public bool VScrollVisible { get { return IsHandleCreated && (GetWindowLong(Handle, -16) & 0x00200000) != 0; } }

        /// <summary>Die senkrechte Bildlaufleiste ist erschienen oder verschwunden bzw. die Zeilenhöhe ist bekannt geworden.</summary>
        public event EventHandler ScrollBarChanged;
        bool lastVScroll;
        int lastRowHeight, lastHeaderHeight, lastCount, lastTopIndex;

        /// <summary>Zeilenhöhe in Pixeln (0 = noch keine Zeile da).</summary>
        public int RowHeight
        {
            get
            {
                try
                {
                    int rows = VirtualMode ? VirtualListSize : Items.Count;
                    if (!IsHandleCreated || View != View.Details || rows == 0) return 0;
                    return GetItemRect(0).Height;
                }
                catch { return 0; }
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessage")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct LVITEM
        {
            public int mask, iItem, iSubItem, state, stateMask;
            public IntPtr pszText;
            public int cchTextMax, iImage;
            public IntPtr lParam;
            public int iIndent, iGroupId, cColumns;
            public IntPtr puColumns, piColFmt;
            public int iGroup;
        }

        /// <summary>Alle Zeilen markieren (auch im virtuellen Modus schnell).</summary>
        public void SelectAllItems()
        {
            if (!MultiSelect || !IsHandleCreated) return;
            LVITEM it = new LVITEM();
            it.mask = 0x8;       // LVIF_STATE
            it.state = 0x2;      // LVIS_SELECTED
            it.stateMask = 0x2;
            SendMessage(Handle, 0x102B, (IntPtr)(-1), ref it); // LVM_SETITEMSTATE, alle Einträge
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.A && e.Control && !e.Alt && !e.Shift)
            {
                SelectAllItems();
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }

        public ThemedListView()
        {
            OwnerDraw = true;
            View = View.Details;
            FullRowSelect = true;
            HideSelection = false;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            DoubleBuffered = true;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;
            ImageList il = new ImageList();
            il.ImageSize = new Size(1, Theme.P(34));
            SmallImageList = il;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkScroll(this);
            Theme.DarkHeader(this);
            try
            {
                IntPtr h = SendMessage(Handle, 0x101F, IntPtr.Zero, IntPtr.Zero); // LVM_GETHEADER
                if (h != IntPtr.Zero)
                {
                    headerHook = new HeaderHook(this);
                    headerHook.AssignHandle(h);
                }
            }
            catch { headerHook = null; }
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (headerHook != null) { headerHook.ReleaseHandle(); headerHook = null; }
            base.OnHandleDestroyed(e);
        }

        // ---------- Abgeschnittenen Text beim Darüberfahren zeigen (Zellen und Spaltenköpfe) ----------

        /// <summary>Optional: eigener Text für den Hinweis einer Zelle (Zeile, Spalte); null = Text der Zelle.</summary>
        public Func<int, int, string> TipText;
        ModernToolTip tip;
        System.Windows.Forms.Timer tipTimer;
        string tipKey, tipPending;
        HeaderHook headerHook;

        void SetTip(string key, string text)
        {
            if (key == tipKey) return;
            tipKey = key;
            tipPending = text;
            if (tip == null)
            {
                tip = new ModernToolTip();
                tipTimer = new System.Windows.Forms.Timer();
                tipTimer.Interval = 450;
                tipTimer.Tick += delegate
                {
                    tipTimer.Stop();
                    if (tipPending == null || IsDisposed) return;
                    Point p = PointToClient(Cursor.Position);
                    tip.ShowText(tipPending, this, p.X + Theme.P(12), p.Y + Theme.P(22), 15000);
                };
            }
            tipTimer.Stop();
            tip.Hide(this);
            if (text != null) tipTimer.Start();
        }

        bool Cut(string text, Font f, int width)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return TextRenderer.MeasureText(text, f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width
                   > width - Theme.P(20);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string key = null, text = null;
            try
            {
                ListViewHitTestInfo hi = HitTest(e.Location);
                if (hi.Item != null && hi.SubItem != null)
                {
                    int col = hi.Item.SubItems.IndexOf(hi.SubItem);
                    if (col >= 0 && col < Columns.Count)
                    {
                        key = hi.Item.Index + ":" + col;
                        string t = TipText != null ? TipText(hi.Item.Index, col) : null;
                        if (t == null) t = Cut(hi.SubItem.Text, Font, Columns[col].Width) ? hi.SubItem.Text : null;
                        text = t;
                    }
                }
            }
            catch { }
            SetTip(key, text);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetTip(null, null);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessage")]
        static extern IntPtr SendMessageRect(IntPtr hWnd, int msg, IntPtr wParam, ref RECT lParam);

        void HeaderHover(IntPtr header, int x)
        {
            if (x < 0) { SetTip(null, null); return; }
            for (int i = 0; i < Columns.Count; i++)
            {
                RECT r = new RECT();
                SendMessageRect(header, 0x1207, (IntPtr)i, ref r); // HDM_GETITEMRECT
                if (x >= r.Left && x < r.Right)
                {
                    string t = Columns[i].Text;
                    SetTip("h" + i, Cut(t, Theme.Small, r.Right - r.Left) ? t : null);
                    return;
                }
            }
            SetTip(null, null);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (tipTimer != null) { tipTimer.Stop(); tipTimer.Dispose(); }
                if (tip != null) tip.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>Mausbewegung über den Spaltenköpfen (eigenes Fenster) an die Liste melden.</summary>
        class HeaderHook : NativeWindow
        {
            readonly ThemedListView owner;
            bool tracking;

            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
            struct TRACKMOUSEEVENT { public int cbSize, dwFlags; public IntPtr hwndTrack; public int dwHoverTime; }

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT t);

            public HeaderHook(ThemedListView owner) { this.owner = owner; }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x0200) // WM_MOUSEMOVE
                {
                    if (!tracking)
                    {
                        TRACKMOUSEEVENT t = new TRACKMOUSEEVENT();
                        t.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(TRACKMOUSEEVENT));
                        t.dwFlags = 0x2; // TME_LEAVE
                        t.hwndTrack = m.HWnd;
                        tracking = TrackMouseEvent(ref t);
                    }
                    int x = (short)(m.LParam.ToInt64() & 0xFFFF);
                    try { owner.HeaderHover(m.HWnd, x); } catch { }
                }
                else if (m.Msg == 0x02A3) // WM_MOUSELEAVE
                {
                    tracking = false;
                    try { owner.HeaderHover(m.HWnd, -1); } catch { }
                }
                base.WndProc(ref m);
                // HDM_LAYOUT: Spaltenköpfe so hoch wie auf der Seite „Aufgaben“ (34 × Skalierung) statt der Höhe aus der
                // Schrift. HDLAYOUT = { RECT* prc; WINDOWPOS* pwpos }; cy im WINDOWPOS setzen und den restlichen Bereich
                // für die Zeilen (prc->top) entsprechend verschieben.
                if (m.Msg == 0x1205 && m.LParam != IntPtr.Zero)
                {
                    try
                    {
                        IntPtr prc = System.Runtime.InteropServices.Marshal.ReadIntPtr(m.LParam);
                        IntPtr pwpos = System.Runtime.InteropServices.Marshal.ReadIntPtr(m.LParam, IntPtr.Size);
                        if (prc != IntPtr.Zero && pwpos != IntPtr.Zero)
                        {
                            int offY = 2 * IntPtr.Size + 4, offCy = 2 * IntPtr.Size + 12;
                            int y = System.Runtime.InteropServices.Marshal.ReadInt32(pwpos, offY);
                            int cy = System.Runtime.InteropServices.Marshal.ReadInt32(pwpos, offCy);
                            int want = Theme.P(34) + HeaderGap;
                            if (cy > 0 && cy < want)
                            {
                                System.Runtime.InteropServices.Marshal.WriteInt32(pwpos, offCy, want);
                                System.Runtime.InteropServices.Marshal.WriteInt32(prc, 4, y + want); // RECT.top
                            }
                        }
                    }
                    catch { }
                }
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Stretch();
        }

        public void Stretch()
        {
            if (!StretchLast || Columns.Count == 0) return;
            if (FillColumn >= 0 && FillColumn < Columns.Count)
            {
                int others = 0;
                for (int i = 0; i < Columns.Count; i++) if (i != FillColumn) others += Columns[i].Width;
                // Kommt gleich eine senkrechte Bildlaufleiste dazu (mehr Zeilen als Platz), deren Breite schon
                // abziehen – sonst entsteht eine waagrechte Leiste. Nach dem Laden der Einträge erneut aufrufen.
                // Gerechnet wird mit der Gesamtbreite (ohne Rahmen = Inhalt + Bildlaufleisten), nicht mit ClientSize:
                // ClientSize ist zum Zeitpunkt des Aufrufs mal mit, mal ohne senkrechte Leiste.
                int avail = Width - 2;
                int rows = VirtualMode ? VirtualListSize : Items.Count;
                if (rows * Theme.P(34) + Theme.P(36) > Height) avail -= SystemInformation.VerticalScrollBarWidth;
                int fw = Math.Max(Theme.P(FillMin), avail - others);
                if (Columns[FillColumn].Width != fw) Columns[FillColumn].Width = fw;
                return;
            }
            int used = 0;
            for (int i = 0; i < Columns.Count - 1; i++) used += Columns[i].Width;
            int w = ClientSize.Width - used - 1;
            if (w > Theme.P(80)) Columns[Columns.Count - 1].Width = w;
        }

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
        {
            // wie der Spaltenkopf auf der Seite „Aufgaben“: leicht grau, Namen grau in kleiner Schrift
            // unter der Linie ein schmaler weißer Streifen: gleiche Luft über der ersten Zeile wie unter der letzten
            int gap = HeaderGap;
            Rectangle head = new Rectangle(e.Bounds.X, e.Bounds.Y, e.Bounds.Width, Math.Max(1, e.Bounds.Height - gap));
            using (SolidBrush b = new SolidBrush(HeadBg)) e.Graphics.FillRectangle(b, head);
            using (SolidBrush b = new SolidBrush(Theme.Surface)) e.Graphics.FillRectangle(b, e.Bounds.X, head.Bottom, e.Bounds.Width, e.Bounds.Bottom - head.Bottom);
            using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, head.Left, head.Bottom - 1, head.Right, head.Bottom - 1);
            Rectangle r = new Rectangle(head.X + Theme.P(12), head.Y, head.Width - Theme.P(20), head.Height);
            TextFormatFlags al = e.Header.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
            Theme.DrawText(e.Graphics, e.Header.Text, Theme.Small, r, Theme.TextDim, al);
        }

        protected override void OnDrawItem(DrawListViewItemEventArgs e)
        {
        }

        protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
        {
            bool sel = e.Item.Selected;
            Color bg = sel ? Theme.SelBg : Theme.Surface;
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);
            // Trennlinie nur zwischen den Zeilen: nicht unter der letzten Zeile und nicht unter der untersten sichtbaren
            // (die Liste ist genau Kopf plus ganze Zeilen hoch, darunter folgt gleich der Rahmen der Karte)
            if (e.ItemIndex < (VirtualMode ? VirtualListSize : Items.Count) - 1 && e.Bounds.Bottom < ClientSize.Height)
                using (Pen p = new Pen(Theme.Blend(Theme.Surface, Theme.Border, 0.6f)))
                    e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            if (sel && e.ColumnIndex == 0)
                using (SolidBrush ab = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(ab, e.Bounds.X, e.Bounds.Y + Theme.P(8), Theme.P(3), Math.Max(2, e.Bounds.Height - Theme.P(16)));
            if (CustomDraw != null && CustomDraw(e, bg)) return;
            Rectangle r = new Rectangle(e.Bounds.X + Theme.P(12), e.Bounds.Y, e.Bounds.Width - Theme.P(20), e.Bounds.Height);
            TextFormatFlags al = Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
            Color fg = e.ColumnIndex == 0 ? Theme.Text : Theme.TextDim;
            Theme.DrawText(e.Graphics, e.SubItem.Text, Font, r, fg, al);
        }
    }

    public static partial class Ui
    {
        public static Label Label(string text, Font f, Color fg, Color bg)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = f;
            l.ForeColor = fg;
            l.BackColor = bg;
            l.AutoSize = true;
            l.UseMnemonic = false;
            return l;
        }

        public static Label WrapLabel(string text, Font f, Color fg, Color bg)
        {
            Label l = Label(text, f, fg, bg);
            l.AutoSize = false;
            return l;
        }

        /// <summary>Auswahlfeld im Windows-11-Stil (Knopf mit Pfeil, Auswahl über ein Menü).</summary>
        public static ChoiceBox Combo()
        {
            return new ChoiceBox();
        }

        public static void Explore(string path, bool select)
        {
            try
            {
                if (Elevation.IsAdmin && !select)
                {
                    // immer mit \ am Ende: sonst könnte Windows eine gleichnamige EXE daneben starten
                    ShellOpen.AsNormalUser(FtpUrl.IsRemote(path) ? path : path.TrimEnd('\\') + "\\", "", path);
                    return;
                }
                // Explorer nur über den festen Pfad, nie über den Suchpfad
                string explorer = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                if (Elevation.IsAdmin) ShellOpen.AsNormalUser(explorer, "/select,\"" + path + "\"", path);
                else if (select) System.Diagnostics.Process.Start(explorer, "/select,\"" + path + "\"");
                else System.Diagnostics.Process.Start(explorer, "\"" + path + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// Datei oder Adresse mit dem Standardprogramm öffnen, Ordner über Explore. Läuft Sync Pilot als Administrator, übernimmt
        /// das die Windows-Oberfläche (ShellOpen): Das geöffnete Programm bekommt so nur deren normale Rechte. Ob das Ziel ein
        /// Ordner ist, wird hier nicht abgefragt (Regel vom 26.12.2026).
        /// </summary>
        public static void Open(string file)
        {
            if (Elevation.IsAdmin)
            {
                ShellOpen.AsNormalUser(file, "", file);
                return;
            }
            try { System.Diagnostics.Process.Start(file); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }

    /// <summary>
    /// Auswahlfeld im Windows-11-Stil: Knopf mit Text links und Pfeil (Chevron) rechts, Auswahl über ein Menü
    /// mit Auswahlpunkt (Vorlage: Wake on LAN, "Status prüfen über"). Ersetzt die klassische Auswahlliste.
    /// </summary>
    public class ChoiceBox : Control
    {
        public readonly List<object> Items = new List<object>();
        public event EventHandler SelectedIndexChanged;
        /// <summary>Optional: Symbol je Eintrag (Menü und Knopf).</summary>
        public Func<int, char> GlyphFor;
        /// <summary>Optional: angezeigter Text je Eintrag (sonst ToString).</summary>
        public Func<int, string> TextFor;
        /// <summary>Geschlossen nur das Symbol zeigen (z. B. Geräteauswahl neben einem Pfad).</summary>
        public bool IconOnly;
        int selected = -1;
        bool hover, down;

        public ChoiceBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            TabStop = true;
            Font = Theme.Body;
            Height = Theme.P(36);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            AccessibleRole = AccessibleRole.ComboBox;
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = value < -1 || value >= Items.Count ? -1 : value;
                if (v == selected) return;
                selected = v;
                AccessibleDescription = ItemText(v);
                Invalidate();
                EventHandler h = SelectedIndexChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public object SelectedItem { get { return selected >= 0 && selected < Items.Count ? Items[selected] : null; } }

        string ItemText(int i)
        {
            if (i < 0 || i >= Items.Count) return "";
            return TextFor != null ? TextFor(i) : Convert.ToString(Items[i]);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { down = true; Focus(); Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool wasDown = down;
            down = false;
            Invalidate();
            base.OnMouseUp(e);
            if (wasDown && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) ShowMenu();
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Up || k == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            // wie eine Auswahlliste: Pfeile wechseln den Eintrag, Leertaste/Enter/F4/Alt+Pfeil öffnen das Menü
            if (e.KeyCode == Keys.F4 || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.Alt && e.KeyCode == Keys.Down))
            { ShowMenu(); e.Handled = e.SuppressKeyPress = true; return; }
            if (e.KeyCode == Keys.Down && selected < Items.Count - 1) { SelectedIndex = selected + 1; e.Handled = true; return; }
            if (e.KeyCode == Keys.Up && selected > 0) { SelectedIndex = selected - 1; e.Handled = true; return; }
            base.OnKeyDown(e);
        }

        public void ShowMenu()
        {
            if (!Enabled || Items.Count == 0) return;
            ModernMenuBuilder mb = new ModernMenuBuilder(this);
            ContextMenuStrip m = mb.CreateMenu();
            for (int i = 0; i < Items.Count; i++)
            {
                int idx = i;
                char glyph = GlyphFor != null ? GlyphFor(i) : '\0';
                GlyphMenuItem item = mb.Item(ItemText(i), glyph, delegate { SelectedIndex = idx; });
                if (glyph == '\0')
                {
                    item.Checked = i == selected;
                    item.Radio = true;
                }
                else if (i == selected) item.Font = new Font(item.Font, FontStyle.Bold); // mit Symbol: Auswahl fett
                m.Items.Add(item);
            }
            m.MinimumSize = new Size(Width, 0);
            m.Closed += delegate { BeginInvoke(new Action(m.Dispose)); };
            m.Show(this, new Point(0, Height));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = !Enabled ? Theme.ControlBg : down ? Theme.ControlHover : hover ? Theme.ControlHover : Theme.Input;
            Color border = Focused ? Theme.Accent : Theme.ControlBorder;
            Theme.FillRound(g, r, Theme.P(5), fill);
            Theme.DrawRound(g, r, Theme.P(5), border, 1f);
            Color fg = Enabled ? Theme.Text : Theme.DisabledText;
            int pad = Theme.P(12), chev = Theme.P(14);
            Rectangle chevR = new Rectangle(Width - pad - chev, 0, chev, Height);
            Theme.DrawGlyph(g, "\uE70D", 8f, chevR, Enabled ? Theme.TextDim : Theme.DisabledText, TextFormatFlags.HorizontalCenter);
            char glyph = GlyphFor != null && selected >= 0 ? GlyphFor(selected) : '\0';
            int x = pad;
            if (glyph != '\0')
            {
                int gw = Theme.P(20);
                int gx = IconOnly ? Math.Max(Theme.P(6), (chevR.Left - gw) / 2) : x;
                Theme.DrawGlyph(g, glyph.ToString(), 12f, new Rectangle(gx, 0, gw, Height), fg, TextFormatFlags.HorizontalCenter);
                x = gx + gw + Theme.P(8);
            }
            if (!IconOnly)
                Theme.DrawText(g, ItemText(selected), Font, new Rectangle(x, 0, Math.Max(10, chevR.Left - Theme.P(6) - x), Height), fg,
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>
    /// Tooltip im Programmdesign (Globale Richtlinien, „Weitere Fenster“): Kartenfarbe, 1 px Rand, Textfarbe,
    /// Segoe UI 9 pt, Innenabstand 8 × 5 an allen Seiten, Umbruch bei 400 (je × Skalierung), 15 s sichtbar. Statt new ToolTip() überall verwenden.
    /// </summary>
    public sealed class ModernToolTip : ToolTip
    {
        static readonly Font TipFont = new Font("Segoe UI", 9f);
        const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.Top;
        string shownText;

        public ModernToolTip()
        {
            OwnerDraw = true;
            InitialDelay = 450;
            ReshowDelay = 100;
            AutoPopDelay = 15000;
            Popup += delegate (object s, PopupEventArgs e)
            {
                string text = shownText ?? (e.AssociatedControl != null ? GetToolTip(e.AssociatedControl) : null) ?? "";
                // mit Graphics messen: sonst rechnet Windows trotz NoPadding einen Zuschlag ein (Rand rechts größer als links)
                Size size;
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    size = TextRenderer.MeasureText(g, text, TipFont, new Size(Theme.P(400), 0), Flags);
                    // Umbrochener Text: Windows zählt das Leerzeichen am Zeilenende mit, der Rand rechts wird zu groß.
                    // Deshalb die kleinste Breite suchen, die dieselbe Höhe (Zeilenzahl) ergibt.
                    int line = TextRenderer.MeasureText(g, "Ag", TipFont, Size.Empty, Flags).Height;
                    if (size.Height > line)
                    {
                        // Untergrenze: das breiteste Wort bzw. die breiteste Zeile ohne Leerzeichen (z. B. ein Pfad).
                        // Windows trennt Wörter nicht – schmaler würde nur abschneiden, die Höhe bliebe gleich.
                        int lo = 1, hi = size.Width;
                        foreach (string word in text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                            lo = Math.Max(lo, TextRenderer.MeasureText(g, word, TipFont, Size.Empty, Flags & ~TextFormatFlags.WordBreak).Width);
                        lo = Math.Min(lo, hi);
                        while (lo < hi)
                        {
                            int mid = (lo + hi) / 2;
                            if (TextRenderer.MeasureText(g, text, TipFont, new Size(mid, 0), Flags).Height <= size.Height) hi = mid;
                            else lo = mid + 1;
                        }
                        size.Width = lo;
                    }
                }
                e.ToolTipSize = new Size(size.Width + 2 * Theme.P(8) + 1, size.Height + 2 * Theme.P(5)); // 1 px Reserve
            };
            Draw += delegate (object s, DrawToolTipEventArgs e)
            {
                using (SolidBrush back = new SolidBrush(Theme.Surface)) e.Graphics.FillRectangle(back, e.Bounds);
                using (Pen pen = new Pen(Theme.Border)) e.Graphics.DrawRectangle(pen, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                Rectangle r = new Rectangle(Theme.P(8), Theme.P(5), e.Bounds.Width - 2 * Theme.P(8), e.Bounds.Height - 2 * Theme.P(5));
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, TipFont, r, Theme.Text, Flags);
            };
        }

        /// <summary>Text frei anzeigen (z. B. abgeschnittene Zelle); die Größe richtet sich nach diesem Text.</summary>
        public void ShowText(string text, IWin32Window window, int x, int y, int duration)
        {
            shownText = text;
            Show(text, window, x, y, duration);
        }

        /// <summary>Wie SetToolTip; danach gilt wieder der Text des jeweiligen Steuerelements.</summary>
        public new void SetToolTip(Control control, string caption)
        {
            shownText = null;
            base.SetToolTip(control, caption);
        }
    }
}
