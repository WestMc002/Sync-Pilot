// Sync Pilot – Fortschrittsleiste oben im Fenster, solange ein Abgleich läuft
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SyncPilot
{
    /// <summary>
    /// Leiste im Stil der Update-Hinweisleiste: Status in fetter Schrift, darunter „Aufgabe 2 von 5“, unten ein
    /// schmaler Fortschrittsbalken (ohne bekannten Anteil ein wandernder Abschnitt). Rechts „Anzeigen“ und „Abbrechen“.
    /// Nach dem Lauf zeigt sie das Ergebnis im Aussehen der Info-/Statuszeile (<see cref="InfoLine"/>: runde Ecken 4,
    /// Fläche und Rand in der Statusfarbe, Symbol links): „OK“ verschwindet nach 5 Sekunden von selbst, Fehler, Konflikte
    /// und Abbruch bleiben stehen; ein Klick auf die Leiste oder auf ✕ blendet das Ergebnis sofort aus (<see cref="Dismissed"/>).
    /// </summary>
    public class RunBar : Control
    {
        public readonly FlatButton Show_ = new FlatButton(L.T("Anzeigen"), null, BtnKind.Subtle);
        public readonly FlatButton Cancel = new FlatButton(L.T("Abbrechen"), Theme.GCancel, BtnKind.Secondary);
        /// <summary>✕ zum Ausblenden des Ergebnisses (nur nach dem Lauf sichtbar).</summary>
        public readonly FlatButton Close = new FlatButton("", Theme.GCancel, BtnKind.Subtle);
        /// <summary>Das Ergebnis wurde ausgeblendet (Klick, ✕ oder nach 5 Sekunden bei „OK“): Leiste verstecken.</summary>
        public event EventHandler Dismissed;
        const int OkSeconds = InfoLine.OkSeconds;
        readonly Timer hideTimer = new Timer();
        static readonly ModernToolTip Tip = new ModernToolTip();
        readonly Font iconFont = Theme.IconFont(14f);
        string line1 = "", line2 = "";
        double fraction = -1;
        int phase;
        // Ergebnis nach dem Lauf (Seite „Aufgaben“): ohne Balken, Haken bzw. Warnzeichen statt Sync-Pfeilen
        bool result, resultOk;

        public RunBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Theme.P(56);
            Controls.Add(Show_);
            Controls.Add(Cancel);
            Close.Visible = false;
            Close.AccessibleName = L.T("Schließen");
            Tip.SetToolTip(Close, L.T("Schließen"));
            Close.Click += delegate { Dismiss(); };
            Controls.Add(Close);
            hideTimer.Interval = OkSeconds * 1000;
            hideTimer.Tick += delegate { Dismiss(); };
        }

        /// <summary>Ergebnis ausblenden und <see cref="Dismissed"/> melden.</summary>
        public void Dismiss()
        {
            hideTimer.Stop();
            if (!result) return;
            if (Dismissed != null) Dismissed(this, EventArgs.Empty);
        }

        static Color RunTint { get { return Theme.Blend(Theme.Bg, Theme.Accent, 0.10f); } }
        // Ergebnis: Farben der Info-/Statuszeile (Erfolg grün, sonst Warnung orange)
        Color ResultColor { get { return InfoLine.ColorOf(resultOk ? InfoKind.Ok : InfoKind.Warn); } }
        Color Tint { get { return result ? Theme.Blend(Theme.Bg, ResultColor, 0.08f) : RunTint; } }
        public override Color BackColor { get { return Tint; } set { } }

        /// <summary>Anzeige setzen; fraction &lt; 0 = Anteil unbekannt (wandernder Abschnitt).</summary>
        public void SetState(string status, string detail, double frac)
        {
            status = status ?? "";
            detail = detail ?? "";
            if (result)
            {
                result = false;
                hideTimer.Stop();
                Tip.SetToolTip(this, null);
                Close.Visible = false;
                Cursor = Cursors.Default;
                PerformLayout();
                Invalidate(true);
            }
            if (status == line1 && detail == line2 && Math.Abs(frac - fraction) < 0.001 && frac >= 0) return;
            line1 = status;
            line2 = detail;
            fraction = frac;
            AccessibleName = status;
            Invalidate();
        }

        /// <summary>Ergebnis eines Laufs anzeigen (kein Balken).</summary>
        public void SetResult(string text, bool ok)
        {
            result = true;
            resultOk = ok;
            line1 = text ?? "";
            line2 = "";
            fraction = 1;
            AccessibleName = line1;
            Tip.SetToolTip(this, line1.Length > 0 ? line1 : null); // ganzer Text, falls die Zeile ihn kürzt
            Close.Visible = true;
            Cursor = Cursors.Hand;
            // „OK“ verschwindet von selbst, Fehler, Konflikte und Abbruch bleiben stehen, bis man sie wegklickt
            hideTimer.Stop();
            if (ok) hideTimer.Start();
            PerformLayout();
            Invalidate(true);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (result) Dismiss();
        }

        // Solange die Maus auf der Leiste ist, nicht ausblenden (danach wieder die vollen 10 Sekunden)
        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (result) hideTimer.Stop();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (result && resultOk && !ClientRectangle.Contains(PointToClient(Control.MousePosition))) { hideTimer.Stop(); hideTimer.Start(); }
        }

        /// <summary>Für den wandernden Abschnitt etwa alle 50 ms aufrufen (bei längeren Abständen mehrere Schritte).</summary>
        public void Step(int steps = 1)
        {
            if (fraction >= 0 || result) return;
            phase = (phase + 2 * steps) % 200;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int x = Width - Theme.P(10);
            foreach (FlatButton b in new FlatButton[] { Close, Cancel, Show_ })
            {
                if (!b.Visible) continue;
                x -= b.Width;
                b.Location = new Point(x, (Height - Theme.P(4) - b.Height) / 2);
                x -= Theme.P(8);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = result ? Theme.Round(r, Theme.P(4)) : Shapes.Rounded(r, Theme.P(8)))
            using (SolidBrush brush = new SolidBrush(Tint))
            using (Pen pen = new Pen(result ? Theme.Blend(Theme.Bg, ResultColor, 0.28f) : Theme.Blend(Theme.Bg, Theme.Accent, 0.40f)))
            {
                g.FillPath(brush, path);
                // Fortschrittsbalken unten im Rahmen (nicht beim Ergebnis)
                Region old = g.Clip;
                if (!result)
                using (Region clip = new Region(path))
                {
                    g.SetClip(clip, CombineMode.Intersect);
                    int bh = Theme.P(4), by = Height - bh;
                    using (SolidBrush track = new SolidBrush(Theme.Blend(Tint, Theme.Accent, 0.18f)))
                        g.FillRectangle(track, 0, by, Width, bh);
                    using (SolidBrush fill = new SolidBrush(Theme.Accent))
                    {
                        if (fraction >= 0)
                            g.FillRectangle(fill, 0, by, (int)(Width * Math.Min(1, fraction)), bh);
                        else
                        {
                            int seg = Math.Max(Theme.P(60), Width / 4);
                            int pos = (int)((Width + seg) * (phase / 200.0)) - seg;
                            g.FillRectangle(fill, pos, by, seg, bh);
                        }
                    }
                    g.Clip = old;
                }
                g.DrawPath(pen, path);
            }

            int x = Theme.P(16);
            int textH = Height - Theme.P(4);
            if (result)
            {
                // Ergebnis wie die Info-/Statuszeile: Symbol aus Segoe Fluent Icons, eine Zeile in der Oberflächenschrift
                int right0 = Show_.Visible ? Show_.Left : Cancel.Visible ? Cancel.Left : Close.Visible ? Close.Left : Width - Theme.P(10);
                Theme.DrawGlyph(g, resultOk ? "\uE930" : "\uE7BA", 11f, new Rectangle(Theme.P(12), 0, Theme.P(16), Height), ResultColor, TextFormatFlags.HorizontalCenter);
                int tx = Theme.P(12) + Theme.P(16) + Theme.P(10);
                TextRenderer.DrawText(g, line1, InfoLine.TextFont, new Rectangle(tx, 0, Math.Max(10, right0 - Theme.P(12) - tx), Height), Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                return;
            }
            TextRenderer.DrawText(g, Theme.GSync, iconFont,
                new Rectangle(x, 0, Theme.P(20), textH), Theme.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            x += Theme.P(34);
            int right = Show_.Visible ? Show_.Left : Cancel.Visible ? Cancel.Left : Close.Visible ? Close.Left : Width - Theme.P(10);
            int room = Math.Max(10, right - Theme.P(12) - x);
            const TextFormatFlags one = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            if (line2.Length == 0)
            {
                TextRenderer.DrawText(g, line1, Theme.Bold, new Rectangle(x, 0, room, textH), Theme.Text, one | TextFormatFlags.VerticalCenter);
                return;
            }
            int h1 = TextRenderer.MeasureText(g, "Ag", Theme.Bold, new Size(int.MaxValue, Height), one).Height;
            int h2 = TextRenderer.MeasureText(g, "Ag", Theme.Small, new Size(int.MaxValue, Height), one).Height;
            int y = (textH - h1 - h2) / 2;
            TextRenderer.DrawText(g, line1, Theme.Bold, new Rectangle(x, y, room, h1), Theme.Text, one);
            TextRenderer.DrawText(g, line2, Theme.Small, new Rectangle(x, y + h1, room, h2), Theme.TextDim, one);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { hideTimer.Dispose(); iconFont.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
