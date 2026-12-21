// Sync Pilot – kompakte Aufgabenliste: Spaltenkopf, Gruppenköpfe und Zeilen
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SyncPilot
{
    /// <summary>Spaltenaufteilung der Liste (Kopf und Zeilen benutzen dieselbe Rechnung).</summary>
    public static class TaskColumns
    {
        public const int Name = 0, Folders = 1, Status = 2, Last = 3;

        /// <summary>
        /// x-Position und Breite der Spalten: Symbol, Name, Ordner, Status, Zuletzt, Aktionen. Der Name hat eine
        /// Mindestbreite (Regel „Listen in Karten“ › Mindestbreite für den Namen): bei Platzmangel zuerst die Spalte
        /// „Ordner“ schmaler (zuletzt ganz ausgeblendet, Breite 0), dann Status und Zuletzt; der Spaltenkopf rechnet
        /// mit derselben Aufteilung und wandert mit.
        /// </summary>
        public static void Compute(int width, out Rectangle icon, out Rectangle name, out Rectangle folders,
                                   out Rectangle status, out Rectangle last, out Rectangle actions, int height)
        {
            int pad = Theme.P(12), gap = Theme.P(12);
            int iw = Theme.P(28), sw = Theme.P(150), lw = Theme.P(150), aw = Theme.P(76);
            int nameMin = Theme.P(160), folderMin = Theme.P(90), swMin = Theme.P(100), lwMin = Theme.P(112);
            int avail = width - 2 * pad - iw - aw - 5 * gap;
            int flex = avail - sw - lw;
            int nw, fw;
            if (flex >= nameMin + folderMin)
            {
                nw = Math.Max(nameMin, flex * 55 / 100);
                if (flex - nw < folderMin) nw = flex - folderMin;
                fw = flex - nw;
            }
            else
            {
                // 1. Ordner bis zur Mindestbreite, 2. Status und Zuletzt schmaler, 3. Ordner ausblenden
                int need = nameMin + folderMin - flex;
                int cut = Math.Min(need, (sw - swMin) + (lw - lwMin));
                int cs = Math.Min(sw - swMin, cut / 2);
                int cl = Math.Min(lw - lwMin, cut - cs);
                cs = Math.Min(sw - swMin, cut - cl);
                sw -= cs; lw -= cl;
                flex = avail - sw - lw;
                if (flex >= nameMin + folderMin) { nw = flex - folderMin; fw = folderMin; }
                else if (flex - nameMin >= Theme.P(48)) { nw = nameMin; fw = flex - nameMin; }
                else { nw = Math.Max(Theme.P(40), flex + gap); fw = 0; }
            }
            int x = pad;
            icon = new Rectangle(x, 0, iw, height); x += iw + gap;
            name = new Rectangle(x, 0, nw, height); x += nw + gap;
            if (fw > 0) { folders = new Rectangle(x, 0, fw, height); x += fw + gap; }
            else folders = new Rectangle(x, 0, 0, height);
            status = new Rectangle(x, 0, sw, height); x += sw + gap;
            last = new Rectangle(x, 0, lw, height); x += lw + gap;
            actions = new Rectangle(x, 0, aw, height);
        }
    }

    /// <summary>Spaltenköpfe; ein Klick sortiert (erneuter Klick dreht die Richtung).</summary>
    public class TaskListHeader : Control
    {
        readonly TasksView owner;
        static string[] Titles { get { return new string[] { L.T("Name"), L.T("Ordner", "Mehrzahl"), L.T("Status"), L.T("Zuletzt") }; } }

        public TaskListHeader(TasksView owner)
        {
            this.owner = owner;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Theme.P(34);
            Cursor = Cursors.Hand;
            BackColor = HeadBg;
        }

        /// <summary>Hintergrund des Kopfs: zwischen Liste und Fensterhintergrund, damit er sich von den Zeilen absetzt.</summary>
        public static Color HeadBg { get { return Theme.Blend(Theme.Surface, Theme.Bg, 0.5f); } }

        /// <summary>Spalte unter der Maus (-1 = keine): leicht hinterlegt, damit klar ist, dass ein Klick sortiert.</summary>
        int hover = -1;

        int ColumnAt(int x)
        {
            Rectangle[] c = Cols();
            for (int i = 0; i < c.Length; i++)
                if (c[i].Width > 0 && x >= c[i].Left - Theme.P(6) && x < c[i].Right + Theme.P(6)) return i;
            return -1;
        }

        static readonly ModernToolTip Tip = new ModernToolTip();

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = ColumnAt(e.X);
            if (h != hover)
            {
                hover = h;
                Invalidate();
                // Hinweis: „Name“ stellt die Reihenfolge dauerhaft um, die anderen Spalten sortieren nur die Ansicht
                Tip.SetToolTip(this, h < 0 ? null : h == TaskColumns.Name ? L.T("Nach Name sortieren (erneut klicken: umgekehrt). Die Reihenfolge lässt sich danach weiter per Ziehen ändern.") : L.F("Ansicht nach {0} sortieren (erneut klicken: umgekehrt, ein drittes Mal: eigene Reihenfolge)", L.Quote(Titles[h])));
            }
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1) { hover = -1; Invalidate(); }
        }

        /// <summary>Breite, mit der die Zeilen ihre Spalten rechnen (0 = eigene Breite).</summary>
        public int ColumnWidth;

        Rectangle[] Cols()
        {
            Rectangle ic, n, f, s, l, a;
            TaskColumns.Compute(ColumnWidth > 0 ? ColumnWidth : Width, out ic, out n, out f, out s, out l, out a, Height);
            return new Rectangle[] { n, f, s, l };
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int i = ColumnAt(e.X);
            if (i >= 0) owner.SortBy(i);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(HeadBg)) g.FillRectangle(b, ClientRectangle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle[] c = Cols();
            // Jeder Titel beginnt genau dort, wo der Inhalt der Spalte in den Zeilen beginnt (Regel „Listen in
            // Karten“): beim Namen der Text (mit dem Innenabstand, den TextRenderer dort links lässt), bei Ordner,
            // Status und Zuletzt der linke Rand von Verbindungs-Plakette, Status-Plakette bzw. Uhr
            TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            TextFormatFlags np = tf | TextFormatFlags.NoPadding;
            int namePad = Math.Max(0, (TextRenderer.MeasureText(g, "A", Theme.Body, Size.Empty, tf).Width -
                TextRenderer.MeasureText(g, "A", Theme.Body, Size.Empty, np).Width) / 2);
            int gap = Theme.P(5), gw = Theme.P(12), ph = Theme.P(24);
            for (int i = 0; i < c.Length; i++)
            {
                if (c[i].Width <= 0) continue; // ausgeblendete Spalte (zu schmales Fenster)
                // Name: Pfeil, solange die eigene Reihenfolge der Sortierung nach Name entspricht (nach dem Ziehen weg)
                bool byName = i == TaskColumns.Name && owner.SortColumn < 0 && owner.NameOrder != 0;
                bool active = owner.SortColumn == i || byName;
                int tw = TextRenderer.MeasureText(g, Titles[i], Theme.Small, Size.Empty, np).Width;
                int tx = c[i].X + (i == TaskColumns.Name ? namePad : 0);
                // Darüberfahren: Name samt Sortierpfeil leicht hinterlegt
                if (hover == i)
                    Theme.FillRound(g, new Rectangle(tx - Theme.P(6), (Height - ph) / 2, tw + gap + gw + Theme.P(12), ph), Theme.P(4), Theme.Hover);
                Theme.DrawText(g, Titles[i], Theme.Small, new Rectangle(tx, 0, Math.Max(0, c[i].Right - tx), Height), active ? Theme.Text : Theme.TextDim, np);
                // Sortierpfeil aus der Fluent-Schrift: aktive Spalte dunkel, beim Darüberfahren grau als Hinweis
                if (active || hover == i)
                {
                    bool desc = byName ? owner.NameOrder < 0 : owner.SortDesc;
                    string glyph = active ? (desc ? "\uE70D" : "\uE70E") : "\uE70E";
                    Theme.DrawGlyph(g, glyph, 7f, new Rectangle(tx + tw + gap, 0, gw, Height), active ? Theme.Text : Theme.TextDim, TextFormatFlags.Left);
                }
            }
            using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }
    }

    /// <summary>Kopf einer Gruppe: Klick klappt auf/zu, rechts „Gruppe synchronisieren“.</summary>
    /// <summary>
    /// Ziehen in der Aufgabenliste (Regel „Listen in Karten“ › Reihenfolge per Drag and Drop): Aufgaben an eine
    /// andere Stelle, auch in eine andere Gruppe (auf einen Gruppenkopf: dort alphabetisch eingeordnet), und ganze Gruppen.
    /// </summary>
    public static class TaskDrag
    {
        public const string Format = "SyncPilot.JobIds", GroupFormat = "SyncPilot.Group";

        /// <summary>Ziehen beginnen, sobald die Maus bei gedrückter Taste weit genug bewegt wurde.</summary>
        public static bool Moved(Point down, Point now)
        {
            Size d = SystemInformation.DragSize;
            return Math.Abs(now.X - down.X) > d.Width / 2 + 2 || Math.Abs(now.Y - down.Y) > d.Height / 2 + 2;
        }

        public static void Begin(Control src, TasksView owner, SyncJob job)
        {
            string[] ids = owner.DragIds(job);
            DataObject d = new DataObject();
            d.SetData(Format, string.Join("|", ids));
            d.SetData(DataFormats.UnicodeText, ids.Length == 1 ? job.Name : L.F("{0} Aufgaben", ids.Length));
            try { src.DoDragDrop(d, DragDropEffects.Move); }
            finally { owner.EndDrag(); }
        }

        /// <summary>Eine ganze Gruppe ziehen (am Gruppenkopf).</summary>
        public static void BeginGroup(Control src, TasksView owner, string group)
        {
            DataObject d = new DataObject();
            d.SetData(GroupFormat, group);
            d.SetData(DataFormats.UnicodeText, group);
            try { src.DoDragDrop(d, DragDropEffects.Move); }
            finally { owner.EndDrag(); }
        }

        /// <summary>Steuerelement der Liste als Ziel: die Einfügestelle ergibt sich aus der Mausposition.</summary>
        public static void Target(Control target, TasksView owner)
        {
            target.AllowDrop = true;
            DragEventHandler over = delegate (object s, DragEventArgs e)
            {
                Point at = new Point(e.X, e.Y);
                e.Effect = owner.DragOverAt(at, Ids(e.Data), GroupOf(e.Data)) ? DragDropEffects.Move : DragDropEffects.None;
                owner.DragScroll(at);
            };
            target.DragEnter += over;
            target.DragOver += over;
            target.DragLeave += delegate { owner.DragLeft(); };
            target.DragDrop += delegate (object s, DragEventArgs e)
            {
                owner.DropAt(Ids(e.Data), GroupOf(e.Data));
            };
        }

        static string[] Ids(IDataObject d)
        {
            if (d == null || !d.GetDataPresent(Format)) return null;
            string v = d.GetData(Format) as string;
            return string.IsNullOrEmpty(v) ? null : v.Split('|');
        }

        static string GroupOf(IDataObject d)
        {
            if (d == null || !d.GetDataPresent(GroupFormat)) return null;
            return d.GetData(GroupFormat) as string;
        }
    }

    /// <summary>
    /// Eigene Reihenfolge der Aufgaben und Gruppen. Aufgaben: Reihenfolge in der Aufgabendatei. Gruppen:
    /// AppSettings.GroupOrder (Schlüssel "" = „Ohne Gruppe“); fehlende Gruppen folgen alphabetisch, „Ohne Gruppe“ zuletzt.
    /// </summary>
    public static class TaskOrder
    {
        static readonly StringComparer Cmp = StringComparer.CurrentCultureIgnoreCase;

        public static string KeyOf(SyncJob j) { return string.IsNullOrWhiteSpace(j.Group) ? "" : j.Group.Trim(); }

        /// <summary>Anzeigename einer Gruppe („Ohne Gruppe“ für den leeren Schlüssel).</summary>
        public static string Display(string key) { return string.IsNullOrEmpty(key) ? L.T("Ohne Gruppe") : key; }

        /// <summary>Schlüssel zu einem Anzeigenamen (Gegenstück zu Display).</summary>
        public static string KeyOfDisplay(string display)
        {
            return string.Equals(display, L.T("Ohne Gruppe"), StringComparison.OrdinalIgnoreCase) ? "" : (display ?? "").Trim();
        }

        static int IndexIn(List<string> order, string key)
        {
            int i = order.FindIndex(x => string.Equals(x ?? "", key, StringComparison.OrdinalIgnoreCase));
            return i < 0 ? int.MaxValue : i;
        }

        /// <summary>Gruppenschlüssel in der eigenen Reihenfolge.</summary>
        public static List<string> Ordered(IEnumerable<string> keys)
        {
            List<string> order = AppSettings.Current.GroupOrder ?? new List<string>();
            return keys.Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(k => IndexIn(order, k)).ThenBy(k => k.Length == 0 ? 1 : 0).ThenBy(k => k, Cmp).ToList();
        }

        /// <summary>Entspricht die eigene Reihenfolge dem Namen (Aufgaben und benannte Gruppen)?</summary>
        public static bool IsNameSorted(List<SyncJob> jobs, bool asc)
        {
            for (int i = 1; i < jobs.Count; i++)
            {
                int c = Cmp.Compare(jobs[i - 1].Name, jobs[i].Name);
                if (asc ? c > 0 : c < 0) return false;
            }
            List<string> g = Ordered(jobs.Select(KeyOf)).Where(k => k.Length > 0).ToList();
            for (int i = 1; i < g.Count; i++)
            {
                int c = Cmp.Compare(g[i - 1], g[i]);
                if (asc ? c > 0 : c < 0) return false;
            }
            return jobs.Count > 1 || g.Count > 1;
        }

        /// <summary>Aufgaben und Gruppen dauerhaft nach Name ordnen („Ohne Gruppe“ bleibt zuletzt).</summary>
        public static void SortByName(List<SyncJob> jobs, bool asc)
        {
            List<SyncJob> sorted = (asc ? jobs.OrderBy(j => j.Name, Cmp) : jobs.OrderByDescending(j => j.Name, Cmp)).ToList();
            jobs.Clear();
            jobs.AddRange(sorted);
            List<string> named = jobs.Select(KeyOf).Where(k => k.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            named = (asc ? named.OrderBy(k => k, Cmp) : named.OrderByDescending(k => k, Cmp)).ToList();
            named.Add("");
            AppSettings.Current.GroupOrder = named;
        }

        /// <summary>Gruppe verschieben: vor die Gruppe beforeKey (null = ans Ende).</summary>
        public static void MoveGroup(List<SyncJob> jobs, string key, string beforeKey)
        {
            List<string> all = Ordered(jobs.Select(KeyOf).Concat(new[] { key }));
            all.RemoveAll(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            int at = beforeKey == null ? -1 : all.FindIndex(k => string.Equals(k, beforeKey, StringComparison.OrdinalIgnoreCase));
            if (at < 0) all.Add(key); else all.Insert(at, key);
            AppSettings.Current.GroupOrder = all;
        }

        /// <summary>
        /// Beim ersten Start mit eigener Reihenfolge: Aufgaben und Gruppen einmal alphabetisch ordnen (so wie die
        /// Liste vorher aussah). Rückgabe: true, wenn die Aufgabendatei neu gespeichert werden muss.
        /// </summary>
        public static bool Init(List<SyncJob> jobs)
        {
            AppSettings s = AppSettings.Current;
            if (s.TaskOrderVersion >= 1 || jobs == null) return false;
            SortByName(jobs, true);
            s.TaskOrderVersion = 1;
            s.Save();
            return true;
        }
    }

    /// <summary>Name für eine neue Gruppe abfragen (mit Vorschlägen aus den vorhandenen Gruppen).</summary>
    public class GroupDialog : FixedDialog
    {
        readonly InputBox box;
        public string Group { get; private set; }

        public GroupDialog(string title, string hint, string[] existing) : base(title)
        {
            int W = Theme.P(420), pad = Theme.P(24), y = Theme.P(20), g = Theme.P(8);
            Label l = Ui.Label(L.T("Name der Gruppe"), Theme.Bold, Theme.Text, Theme.Bg);
            l.Location = new Point(pad, y);
            y += Theme.P(26);
            box = new InputBox(false, false);
            box.BackColor = Theme.Bg;
            box.Box.AccessibleName = L.T("Name der Gruppe");
            box.Cue = L.T("z. B. NAS");
            AutoCompleteStringCollection ac = new AutoCompleteStringCollection();
            ac.AddRange(existing);
            box.Box.AutoCompleteCustomSource = ac;
            box.Box.AutoCompleteSource = AutoCompleteSource.CustomSource;
            box.Box.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            box.SetBounds(pad, y, W - 2 * pad, box.Height);
            y += box.Height + Theme.P(8);
            Label h = Ui.WrapLabel(hint, Theme.Small, Theme.TextDim, Theme.Bg);
            int hh = TextRenderer.MeasureText(hint, Theme.Small, new Size(W - 2 * pad, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Theme.P(4);
            h.SetBounds(pad, y, W - 2 * pad, hh);
            y += hh + Theme.P(20);
            FlatButton ok = new FlatButton(L.T("Verschieben"), Theme.GMove, BtnKind.Primary);
            FlatButton cancel = new FlatButton(L.T("Abbrechen"), null, BtnKind.Secondary);
            FlatButton.Footer(cancel, ok);
            // L.T("Abbrechen") links, Primärknopf ganz rechts (Globale Richtlinien), 10 Abstand
            ok.Location = new Point(W - pad - ok.Width, y);
            cancel.Location = new Point(ok.Left - Theme.P(10) - cancel.Width, y);
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += delegate
            {
                string v = box.Text.Trim();
                if (v.Length == 0) { box.Box.Focus(); return; }
                Group = v;
                DialogResult = DialogResult.OK;
            };
            AcceptButton = ok;
            CancelButton = cancel;
            y += ok.Height + Theme.P(20);
            Controls.AddRange(new Control[] { l, box, h, cancel, ok });
            ClientSize = new Size(W, y);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            box.Box.Focus();
        }
    }

    public class TaskGroupHeader : Control
    {
        public readonly string Group;
        public bool Collapsed;
        public string Info = "";
        public bool CanRun = true;
        /// <summary>Letzter Eintrag der Liste: keine Trennlinie darunter (Regel „Listen in Karten“).</summary>
        public bool LastInList;
        readonly TasksView owner;
        bool hoverLink;
        Rectangle link;
        // ganze Gruppe ziehen (Reihenfolge der Gruppen); nach dem Ziehen kein Auf-/Zuklappen
        Point downAt;
        bool down, dragged;

        public TaskGroupHeader(TasksView owner, string group, bool listMode)
        {
            this.owner = owner;
            Group = group;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            // Listenansicht: so hoch wie die Zeilen (Einstellung „Zeilenhöhe“, Standard 44)
            Height = Theme.P(listMode ? AppSettings.Current.ListRowHeight : 40);
            Cursor = Cursors.Hand;
            BackColor = listMode ? Theme.Surface2 : Theme.Bg;
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = group;
            TaskDrag.Target(this, owner);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { down = true; dragged = false; downAt = e.Location; }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            down = false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (down && e.Button == MouseButtons.Left && TaskDrag.Moved(downAt, e.Location))
            {
                down = false;
                dragged = true;
                TaskDrag.BeginGroup(this, owner, Group);
                return;
            }
            bool h = CanRun && link.Contains(e.Location);
            if (h != hoverLink) { hoverLink = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverLink) { hoverLink = false; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            if (dragged) { dragged = false; return; }
            if (CanRun && link.Contains(e.Location)) owner.RunGroup(Group);
            else owner.ToggleGroup(Group);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            int x = Theme.P(10);
            Theme.DrawGlyph(g, Collapsed ? "\uE76C" : "\uE70D", 8f, new Rectangle(x, 0, Theme.P(20), Height), Theme.TextDim, TextFormatFlags.HorizontalCenter);
            x += Theme.P(26);
            int nw = TextRenderer.MeasureText(g, Group, Theme.Bold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            Theme.DrawText(g, Group, Theme.Bold, new Rectangle(x, 0, Math.Min(nw + 4, Width / 2), Height), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            x += Math.Min(nw + 4, Width / 2) + Theme.P(10);

            string run = L.T("Gruppe synchronisieren");
            int rw = TextRenderer.MeasureText(g, run, Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width + Theme.P(24);
            link = new Rectangle(Width - Theme.P(14) - rw, (Height - Theme.P(26)) / 2, rw, Theme.P(26));
            if (CanRun)
            {
                if (hoverLink) Theme.FillRound(g, link, Theme.P(4), Theme.Hover);
                Color lc = hoverLink ? Theme.AccentHover : Theme.AccentSoftText;
                Theme.DrawGlyph(g, Theme.GSync, 9f, new Rectangle(link.X + Theme.P(4), link.Y, Theme.P(18), link.Height), lc, TextFormatFlags.HorizontalCenter);
                Theme.DrawText(g, run, Theme.Small, new Rectangle(link.X + Theme.P(22), link.Y, link.Width - Theme.P(22), link.Height), lc,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            Theme.DrawText(g, Info, Theme.Small, new Rectangle(x, 0, Math.Max(10, link.Left - x - Theme.P(8)), Height), Theme.TextDim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (!LastInList)
                using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
            // Ziel beim Ziehen: Rahmen in Akzentfarbe und Hinweis
            if (string.Equals(owner.DropGroup, Group, StringComparison.OrdinalIgnoreCase))
            {
                Theme.DrawRound(g, new Rectangle(1, 1, Width - 3, Height - 3), Theme.P(4), Theme.Accent, 2f);
                if (CanRun) Theme.FillRound(g, link, Theme.P(4), BackColor);
                Theme.DrawText(g, L.T("Hierher verschieben"), Theme.Small, link, Theme.AccentSoftText,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>Eine Aufgabe als Zeile: Klick wählt aus (Strg/Umschalt für mehrere), Doppelklick bearbeitet, Rechtsklick Menü.</summary>
    public class TaskRow : Control
    {
        public readonly SyncJob Job;
        public bool Selected;
        /// <summary>Letzte Zeile der Liste: keine Trennlinie darunter (Regel „Listen in Karten“).</summary>
        public bool LastInList;
        readonly TasksView owner;
        bool hover;
        int hotAction = -1; // 0 = Analysieren, 1 = Synchronisieren
        Rectangle actAnalyze, actSync;
        static readonly ModernToolTip Tip = new ModernToolTip();
        Point downAt;
        bool down, pendingSelect;
        readonly string tipText;

        public TaskRow(TasksView owner, SyncJob job)
        {
            this.owner = owner;
            Job = job;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            // Zeilenhöhe nach der Einstellung (Kompakt 40, Normal 44, Groß 48)
            Height = Theme.P(AppSettings.Current.ListRowHeight);
            BackColor = Theme.Surface;
            AccessibleRole = AccessibleRole.ListItem;
            AccessibleName = job.Name;
            tipText = job.FolderA + "\n" + (job.Mode == SyncMode.Abgleichen ? "⇄ " : "→ ") + job.FolderB +
                "\n" + Connections.Tip(job) + "\n\n" + L.T("Doppelklick: bearbeiten · Rechtsklick: weitere Aktionen · Ziehen auf eine Gruppe: verschieben");
            Tip.SetToolTip(this, tipText);
            TaskDrag.Target(this, owner);
        }

        int HitAction(Point p)
        {
            if (!hover && !Selected) return -1;
            if (actAnalyze.Contains(p)) return 0;
            if (!Job.Disabled && actSync.Contains(p)) return 1;
            return -1;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hover = true;
            Tip.SetToolTip(this, RowTip());
            Invalidate();
        }

        /// <summary>Tooltip der Zeile; bei „Gesperrt“ oben, wer sperrt, seit wann und ab wann die Sperre verwaist gilt.</summary>
        string RowTip()
        {
            string locked = owner.IsRunningNow(Job) ? null : owner.LockedByNow(Job);
            return locked != null ? locked + "\n\n" + tipText : tipText;
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; hotAction = -1; Invalidate(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (down && e.Button == MouseButtons.Left && TaskDrag.Moved(downAt, e.Location))
            {
                down = false;
                pendingSelect = false;
                if (!Selected) owner.RowClick(this, Keys.None);
                TaskDrag.Begin(this, owner, Job);
                return;
            }
            int h = HitAction(e.Location);
            if (h != hotAction)
            {
                hotAction = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                Tip.SetToolTip(this, h == 0 ? L.T("Analysieren – Vorschau mit allen Änderungen")
                    : h == 1 ? L.T("Jetzt synchronisieren – ohne Vorschau, Konflikte werden übersprungen") : RowTip());
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button == MouseButtons.Left)
            {
                int a = HitAction(e.Location);
                if (a == 0) { owner.Main_.ShowAnalysis(Job, false); return; }
                if (a == 1) { owner.QuickRun(Job); return; } // ohne Vorschau, im Hintergrund
                down = true;
                downAt = e.Location;
                // Klick auf eine schon ausgewählte Zeile: Auswahl erst beim Loslassen ändern,
                // damit mehrere ausgewählte Aufgaben zusammen gezogen werden können
                if (Selected && ModifierKeys == Keys.None) pendingSelect = true;
                else owner.RowClick(this, ModifierKeys);
            }
            else if (e.Button == MouseButtons.Right && !Selected) owner.RowClick(this, Keys.None);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && pendingSelect) owner.RowClick(this, Keys.None);
            down = pendingSelect = false;
            if (e.Button == MouseButtons.Right) owner.ShowJobMenu(Job, owner.LastOf(Job), this, e.Location);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && HitAction(e.Location) < 0) owner.Main_.ShowEdit(Job);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Apps || keyData == (Keys.Shift | Keys.F10)) { owner.ShowJobMenu(Job, owner.LastOf(Job), this, new Point(Theme.P(40), Height)); return true; }
            if (keyData == Keys.Enter) { owner.Main_.ShowAnalysis(Job, false); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = Selected ? Theme.SelBg : hover ? Theme.Hover : Theme.Surface;
            using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, ClientRectangle);
            if (Selected)
                using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, Theme.P(8), Theme.P(3), Height - Theme.P(16));

            Rectangle ic, nm, fo, st, la, ac;
            TaskColumns.Compute(Width, out ic, out nm, out fo, out st, out la, out ac, Height);
            HistoryEntry last = owner.LastOf(Job);
            Color dim = Job.Disabled ? Theme.DisabledText : Theme.TextDim;

            // Richtung im farbigen Kreis wie bei den Kacheln (bei Fehler bzw. Konflikten in deren Farbe)
            string stText; Color stFg, stBg;
            TasksView.Status(last, out stText, out stFg, out stBg);
            int kind = TasksView.StatusKind(last);
            Color cBg = Job.Disabled ? Theme.NeutralBg : kind >= 2 ? stBg : Theme.AccentSoft;
            Color cFg = Job.Disabled ? Theme.DisabledText : kind >= 2 ? stFg : Theme.AccentSoftText;
            int d = Theme.P(26);
            Rectangle circle = new Rectangle(ic.X + (ic.Width - d) / 2, (Height - d) / 2, d, d);
            using (SolidBrush b = new SolidBrush(cBg)) g.FillEllipse(b, circle);
            Theme.DrawGlyph(g, Job.Mode == SyncMode.Abgleichen ? Theme.GSwitch : Theme.GForward, 9f, circle, cFg, TextFormatFlags.HorizontalCenter);
            // Name
            Theme.DrawText(g, Job.Name, Theme.Body, nm, Job.Disabled ? Theme.DisabledText : Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            // Ordner: eigene Bezeichnungen, sonst kurze Namen aus dem Pfad ("PC (F:) → NAS");
            // die vollen Pfade stehen im Tooltip
            string arrow = Job.Mode == SyncMode.Abgleichen ? "  ⇄  " : "  →  ";
            TextFormatFlags pf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            // vorne die Verbindung (Lokal, SMB, FTP …) in fester Breite, damit die Ordner bündig beginnen
            // bei sehr schmalem Fenster ist die Spalte ausgeblendet (TaskColumns.Compute); ist sie schmaler als die
            // Verbindungs-Plakette, nur die Ordner zeigen
            int slot = Connections.SlotWidth(g);
            if (fo.Width > 0 && fo.Width < slot + Theme.P(40)) slot = 0;
            Rectangle foText = new Rectangle(fo.X + slot, fo.Y, Math.Max(0, fo.Width - slot), fo.Height);
            if (slot > 0) Connections.Draw(g, Connections.Of(Job), new Rectangle(fo.X, fo.Y, slot, fo.Height), Job.Disabled, Theme.Small, foText);
            if (fo.Width > 0)
                TextRenderer.DrawText(g, Job.ShortSide(true) + arrow + Job.ShortSide(false), Theme.Small, foText, dim, pf | TextFormatFlags.EndEllipsis);
            // Status
            if (Job.Disabled) { stText = L.T("Deaktiviert"); stFg = Theme.Neutral; stBg = Theme.NeutralBg; }
            if (owner.IsRunningNow(Job)) { stText = L.T("Läuft …"); stFg = Theme.AccentSoftText; stBg = Theme.AccentSoft; }
            else if (owner.RunningElsewhereHere(Job)) { stText = L.T("Läuft …"); stFg = Theme.AccentSoftText; stBg = Theme.AccentSoft; }
            else if (owner.LockedByNow(Job) != null) { stText = L.T("Gesperrt"); stFg = Theme.Warn; stBg = Theme.WarnBg; }
            int maxChip = st.Width;
            string chip = stText;
            while (chip.Length > 3 && Theme.ChipWidth(g, chip, Theme.Small) > maxChip) chip = chip.Substring(0, chip.Length - 2) + "…";
            Theme.Chip(g, chip, Theme.Small, st.X, Height / 2, stFg, stBg);
            // Zuletzt (Uhr = Zeitplan oder Ereignis)
            int lx = la.X;
            if (Job.Schedule != ScheduleKind.Manuell || Job.HasEvents)
            {
                Theme.DrawGlyph(g, "\uE823", 9f, new Rectangle(lx, 0, Theme.P(18), Height), Job.Disabled ? Theme.DisabledText : Theme.AccentSoftText, TextFormatFlags.Left);
                lx += Theme.P(20);
            }
            Theme.DrawText(g, last == null ? L.T("Noch nie") : Fmt.When(last.Start), Theme.Small, new Rectangle(lx, 0, la.Right - lx, Height), dim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            // Aktionen nur bei Maus darüber bzw. ausgewählt
            int bs = Theme.P(30);
            actSync = new Rectangle(ac.Right - bs, (Height - bs) / 2, bs, bs);
            actAnalyze = new Rectangle(actSync.Left - Theme.P(6) - bs, actSync.Y, bs, bs);
            if (hover || Selected)
            {
                DrawAction(g, actAnalyze, "\uE721", hotAction == 0, true);
                DrawAction(g, actSync, Theme.GPlay, hotAction == 1, !Job.Disabled);
            }
            if (Focused)
                using (Pen p = new Pen(Theme.Accent)) { p.DashStyle = DashStyle.Dot; g.DrawRectangle(p, 1, 1, Width - 3, Height - 3); }
            if (!LastInList)
                using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, Theme.P(12), Height - 1, Width - Theme.P(12), Height - 1);
        }

        void DrawAction(Graphics g, Rectangle r, string glyph, bool hot, bool enabled)
        {
            if (hot) Theme.FillRound(g, r, Theme.P(4), Theme.ControlHover);
            Theme.DrawGlyph(g, glyph, 10f, r, enabled ? (hot ? Theme.AccentHover : Theme.Text) : Theme.DisabledText, TextFormatFlags.HorizontalCenter);
        }
    }
}
