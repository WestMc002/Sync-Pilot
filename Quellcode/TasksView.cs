// Sync Pilot – Aufgabenübersicht
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace SyncPilot
{
    public class StatTile : Card
    {
        public string Glyph, Label;
        public int Value;
        public Color Fg, CircleBg;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = Theme.P(36), x = Theme.P(16), y = (Height - d) / 2;
            using (SolidBrush b = new SolidBrush(CircleBg)) g.FillEllipse(b, x, y, d, d);
            Theme.DrawGlyph(g, Glyph, 12f, new Rectangle(x, y, d, d), Fg, TextFormatFlags.HorizontalCenter);
            int tx = x + d + Theme.P(14);
            Theme.DrawText(g, Value.ToString("N0"), Theme.Big, new Rectangle(tx, y - Theme.P(4), Width - tx - Theme.P(8), Theme.P(28)), Theme.Text, TextFormatFlags.Left);
            Theme.DrawText(g, Label, Theme.Small, new Rectangle(tx, y + Theme.P(22), Width - tx - Theme.P(8), Theme.P(20)), Theme.TextDim, TextFormatFlags.Left);
        }
    }

    public class TaskCard : Card
    {
        public readonly SyncJob Job;
        public HistoryEntry Last { get { return owner.LastOf(Job); } }
        readonly FlatButton btnAnalyze, btnSync;
        static readonly ModernToolTip Tip = new ModernToolTip();
        readonly TasksView owner;

        public TaskCard(TasksView owner, SyncJob job)
        {
            this.owner = owner;
            Job = job;
            btnAnalyze = new FlatButton(L.T("Analysieren"), Theme.GPlay, BtnKind.Secondary);
            btnSync = new FlatButton(L.T("Synchronisieren"), Theme.GSync, BtnKind.Soft);
            FlatButton.Row(btnAnalyze, btnSync); // Kartenzeile: 32 hoch, mindestens 96 breit (Regel vom 21.12.2026)
            Controls.Add(btnAnalyze);
            Controls.Add(btnSync);
            Height = Theme.P(62); // niedrig, damit viele Aufgaben ohne Blättern passen
            btnAnalyze.Click += delegate { owner.Main_.ShowAnalysis(Job, false); };
            btnSync.Click += delegate { owner.Main_.ShowAnalysis(Job, true); };
            btnSync.Enabled = !job.Disabled; // deaktiviert: nur noch Analysieren
            DoubleClick += delegate { owner.Main_.ShowEdit(Job); };
            string tipText = Connections.Tip(job) + "\n\n" + L.T("Doppelklick: bearbeiten · Rechtsklick: weitere Aktionen · Ziehen auf eine Gruppe: verschieben");
            Tip.SetToolTip(this, tipText);
            // Gesperrt von einem anderen PC: wer, seit wann und ab wann die Sperre als verwaist gilt, oben im Tooltip
            MouseEnter += delegate
            {
                string locked = owner.LockedByNow(Job);
                Tip.SetToolTip(this, locked != null ? locked + "\n\n" + tipText : tipText);
            };
            // Ziehen auf einen Gruppenkopf bzw. eine Kachel einer anderen Gruppe verschiebt die Aufgabe
            Point downAt = Point.Empty;
            bool down = false;
            MouseDown += delegate (object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; downAt = e.Location; } };
            MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (!down || e.Button != MouseButtons.Left || !TaskDrag.Moved(downAt, e.Location)) return;
                down = false;
                TaskDrag.Begin(this, owner, Job);
            };
            MouseUp += delegate { down = false; };
            TaskDrag.Target(this, owner);
            // Menü der Aufgabe: Rechtsklick auf die Karte (an der Mausposition)
            MouseUp += delegate (object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) owner.ShowJobMenu(Job, owner.LastOf(Job), this, e.Location);
            };
        }

        // Kontextmenü-Taste bzw. Umschalt+F10 auf der Karte
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Apps || keyData == (Keys.Shift | Keys.F10))
            {
                owner.ShowJobMenu(Job, owner.LastOf(Job), this, new Point(btnSync.Left, btnSync.Bottom));
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (btnSync == null) return;
            int y = (Height - btnSync.Height) / 2;
            int x = Width - Theme.P(16) - btnSync.Width;
            btnSync.Location = new Point(x, y);
            x -= Theme.P(10) + btnAnalyze.Width;
            btnAnalyze.Location = new Point(x, y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            string stText; Color stFg, stBg;
            TasksView.Status(Last, out stText, out stFg, out stBg);
            if (Job.Disabled) { stText = L.T("Deaktiviert"); stFg = Theme.Neutral; stBg = Theme.NeutralBg; }
            if (owner.IsRunningNow(Job)) { stText = L.T("Läuft …"); stFg = Theme.AccentSoftText; stBg = Theme.AccentSoft; }
            else if (owner.RunningElsewhereHere(Job)) { stText = L.T("Läuft …"); stFg = Theme.AccentSoftText; stBg = Theme.AccentSoft; }
            else if (owner.LockedByNow(Job) != null) { stText = L.T("Gesperrt"); stFg = Theme.Warn; stBg = Theme.WarnBg; }

            int d = Theme.P(36), ix = Theme.P(14), iy = (Height - d) / 2;
            bool ok = TasksView.StatusKind(Last) <= 1;
            Theme.FillRound(g, new Rectangle(ix, iy, d, d), Theme.P(8), ok ? Theme.AccentSoft : stBg);
            Theme.DrawGlyph(g, Devices.Glyph(Job.DeviceA, Job.FolderA).ToString(), 13f, new Rectangle(ix, iy, d, d), ok ? Theme.AccentSoftText : stFg, TextFormatFlags.HorizontalCenter);

            int x0 = ix + d + Theme.P(16);
            int right = btnAnalyze.Left - Theme.P(16);
            int infoW = Theme.P(230);
            bool showInfo = right - infoW - Theme.P(10) > x0 + Theme.P(280);
            int textRight = showInfo ? right - infoW - Theme.P(10) : right;

            int nameW = Math.Min(TextRenderer.MeasureText(g, Job.Name, Theme.Bold).Width, Math.Max(Theme.P(40), textRight - x0 - Theme.P(150)));
            Theme.DrawText(g, Job.Name, Theme.Bold, new Rectangle(x0, Theme.P(8), nameW, Theme.P(22)), Theme.Text, TextFormatFlags.Left | TextFormatFlags.NoPadding);
            Theme.Chip(g, stText, Theme.Small, x0 + nameW + Theme.P(10), Theme.P(19), stFg, stBg);

            int py = Theme.P(32), ph = Theme.P(22);
            int gw = Theme.P(26);
            int bw = Theme.P(20); // Geraete-Icon vor Ordner B
            // Verbindung (Lokal, SMB, FTP …) vorne in fester Breite, damit die Ordner in allen Kacheln bündig beginnen
            int slot = Connections.SlotWidth(g);
            Connections.Draw(g, Connections.Of(Job), new Rectangle(x0, py, slot, ph), Job.Disabled, Theme.MonoSmall, new Rectangle(x0 + slot, py, 1, ph));
            int px = x0 + slot;
            int pw = Math.Max(Theme.P(40), (textRight - px - gw - bw) / 2);
            TextFormatFlags pf = TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.PathEllipsis;
            int aw = Math.Min(pw, TextRenderer.MeasureText(g, Job.FolderA, Theme.MonoSmall).Width);
            TextRenderer.DrawText(g, Job.FolderA, Theme.MonoSmall, new Rectangle(px, py, aw, ph), Theme.TextDim,
                pf | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            Theme.DrawGlyph(g, Job.Mode == SyncMode.Abgleichen ? Theme.GSwitch : Theme.GForward, 9f, new Rectangle(px + aw, py, gw, ph), Theme.Text, TextFormatFlags.HorizontalCenter);
            Theme.DrawGlyph(g, Devices.Glyph(Job.DeviceB, Job.FolderB).ToString(), 9f, new Rectangle(px + aw + gw, py, bw, ph), Theme.TextDim, TextFormatFlags.Left);
            TextRenderer.DrawText(g, Job.FolderB, Theme.MonoSmall, new Rectangle(px + aw + gw + bw, py, pw, ph), Theme.TextDim,
                pf | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            if (showInfo)
            {
                int ix2 = right - infoW;
                string when = Last == null ? L.T("Noch nie") : Fmt.When(Last.Start);
                Theme.DrawText(g, when, Theme.Small, new Rectangle(ix2, Theme.P(8), infoW, Theme.P(22)), Theme.Text, TextFormatFlags.Left);
                Theme.DrawText(g, Job.ModeText + " · " + Job.ScheduleText, Theme.Small,
                    new Rectangle(ix2, Theme.P(32), infoW, Theme.P(22)), Theme.TextDim, TextFormatFlags.Left);
            }
        }
    }

    public class TasksView : BaseView
    {
        readonly Label title, subtitle, empty;
        readonly FlatButton btnAll, btnNew, btnCancel;
        readonly StatTile tOk, tWarn, tErr;
        readonly Panel list;
        // Stand des Laufs: dieselbe Leiste wie oben im Fenster (Phase, Einträge, Bytes, Restzeit, Balken), ohne „Anzeigen“
        readonly RunBar strip;
        readonly List<Control> items = new List<Control>();   // Gruppenköpfe, Karten bzw. Zeilen in Anzeigereihenfolge
        readonly Dictionary<string, HistoryEntry> lasts = new Dictionary<string, HistoryEntry>();
        readonly HashSet<string> selected = new HashSet<string>();
        readonly Pill pAll, pSched, pErr, pOld;
        readonly FlatButton btnTiles, btnList, btnGroup, btnSel, btnHidden;
        readonly Label selInfo;
        readonly TaskListHeader listHead;
        string chip = "all";
        TaskRow anchorRow;
        /// <summary>
        /// -1 = eigene Reihenfolge (per Ziehen bzw. „Nach Name sortieren“ festgelegt, gespeichert); sonst eine
        /// vorübergehende Ansicht nach Ordner, Status oder Zuletzt (erneut klicken: umgekehrt, ein drittes Mal: zurück).
        /// </summary>
        public int SortColumn = -1;
        readonly Panel dropLine;
        int dropIndex = -1;
        public bool SortDesc;
        /// <summary>Eigene Reihenfolge entspricht dem Namen: 1 = A–Z, -1 = Z–A, 0 = nein (Sortierpfeil am Namen).</summary>
        public int NameOrder { get; private set; }
        static readonly ModernToolTip BarTip = new ModernToolTip();
        readonly System.Windows.Forms.Timer timer;
        List<HistoryEntry> history;
        DateTime historyStamp;
        // Abgleiche ohne Vorschau laufen in BatchRun, unabhängig von dieser Seite (Seitenwechsel erlaubt)
        static bool busy { get { return BatchRun.Active; } }
        string filter = "";
        int ticks;

        public MainForm Main_ { get { return Main; } }
        public override string NavKey { get { return "tasks"; } }

        public TasksView(MainForm main) : base(main)
        {
            title = Ui.Label(L.T("Aufgaben"), Theme.H1, Theme.Text, Theme.Bg);
            subtitle = Ui.Label(L.T("Ordnerpaare abgleichen, sichern und spiegeln"), Theme.Body, Theme.TextDim, Theme.Bg);
            btnAll = new FlatButton(L.T("Alle synchronisieren"), Theme.GSync, BtnKind.Secondary);
            btnNew = new FlatButton(L.T("Neue Aufgabe"), Theme.GAdd, BtnKind.Primary);
            FlatButton.Bar(btnAll, btnNew); // Knopfleiste im Seitenkopf: 36 hoch, mindestens 120 breit, 10 Abstand (Regel vom 21.12.2026)
            btnAll.Click += delegate { RunAll(); };
            btnNew.Click += delegate { Main.ShowEdit(null); };

            tOk = Tile(Theme.GCheck, L.T("Aktuell"), Theme.Ok, Theme.OkBg);
            tWarn = Tile(Theme.GWarn, L.T("Mit offenen Konflikten"), Theme.Warn, Theme.WarnBg);
            tErr = Tile(Theme.GError, L.T("Fehler beim letzten Lauf"), Theme.Err, Theme.ErrBg);

            strip = new RunBar();
            strip.Show_.Visible = false;
            strip.Visible = BatchRun.Active;
            btnCancel = strip.Cancel;
            btnCancel.Visible = BatchRun.Active;
            btnCancel.Click += delegate { BatchRun.RequestCancel(); btnCancel.Enabled = false; };
            strip.Dismissed += delegate { strip.Visible = false; PerformLayout(); Invalidate(true); };

            list = new Panel();
            list.AutoScroll = true;
            list.BackColor = Theme.Bg;
            list.HandleCreated += delegate { Theme.DarkScroll(list); };
            list.Resize += delegate { LayoutCards(); };
            // Reihenfolge per Ziehen: Linie an der Einfügestelle; auch die freie Fläche der Liste nimmt Abgelegtes an
            dropLine = new Panel();
            dropLine.BackColor = Theme.Accent;
            dropLine.Visible = false;
            list.Controls.Add(dropLine);
            TaskDrag.Target(list, this);
            TaskDrag.Target(dropLine, this);
            // Luft über der ersten bzw. unter der letzten Zeile ist getönt, wenn dort eine Gruppenzeile steht –
            // das hängt von der Bildlaufposition ab, deshalb beim Scrollen neu zeichnen
            list.Scroll += delegate { InvalidateGaps(); };
            list.MouseWheel += delegate { BeginInvoke((MethodInvoker)InvalidateGaps); };

            empty = Ui.WrapLabel(L.T("Noch keine Aufgaben vorhanden.\nLege mit „Neue Aufgabe“ das erste Ordnerpaar an."),
                Theme.Body, Theme.TextDim, Theme.Bg);
            empty.TextAlign = ContentAlignment.TopCenter;

            // Werkzeugleiste: Filter, Ansicht, Gruppen, Auswahl
            pAll = new Pill(L.T("Alle"));
            pSched = new Pill(L.T("Mit Zeitplan"));
            pErr = new Pill(L.T("Fehler / Konflikte"));
            pOld = new Pill(L.T("Länger nicht gelaufen"));
            pAll.Checked = true;
            BarTip.SetToolTip(pSched, L.T("Mit Zeitplan oder Start bei Ereignissen"));
            BarTip.SetToolTip(pOld, L.T("Aktive Aufgaben, die seit mehr als 7 Tagen nicht gelaufen sind"));
            foreach (Pill p in new Pill[] { pAll, pSched, pErr, pOld })
            {
                Pill pp = p;
                pp.CheckedChanged += delegate
                {
                    if (!pp.Checked) return;
                    chip = pp == pSched ? "sched" : pp == pErr ? "err" : pp == pOld ? "old" : "all";
                    Rebuild();
                };
            }
            btnTiles = new FlatButton("", "\uECA5", BtnKind.Secondary);
            btnList = new FlatButton("", "\uE8FD", BtnKind.Secondary);
            btnTiles.AccessibleName = L.T("Als Kacheln zeigen");
            btnList.AccessibleName = L.T("Als Liste zeigen");
            BarTip.SetToolTip(btnTiles, L.T("Kacheln"));
            BarTip.SetToolTip(btnList, L.T("Liste"));
            btnTiles.Click += delegate { SetListMode(false); };
            btnList.Click += delegate { SetListMode(true); };
            btnGroup = new FlatButton(L.T("Gruppiert"), "\uE8B7", BtnKind.Secondary);
            BarTip.SetToolTip(btnGroup, L.T("Aufgaben nach Gruppe ordnen (Gruppe in „Aufgabe bearbeiten“ festlegen)"));
            btnGroup.Click += delegate
            {
                if (!Main.Jobs.Any(x => !string.IsNullOrWhiteSpace(x.Group))) { MakeGroups(); return; }
                AppSettings.Current.TaskGrouped = !AppSettings.Current.TaskGrouped;
                AppSettings.Current.Save();
                Rebuild();
            };
            // Deaktivierte Aufgaben aus- und einblenden (nur sichtbar, wenn es welche gibt)
            btnHidden = new FlatButton("", "\uE7B3", BtnKind.Secondary);
            btnHidden.Click += delegate
            {
                AppSettings.Current.HideDisabled = !AppSettings.Current.HideDisabled;
                AppSettings.Current.Save();
                Rebuild();
            };
            selInfo = Ui.Label("", Theme.Small, Theme.TextDim, Theme.Bg);
            btnSel = new FlatButton(L.T("Ausgewählte synchronisieren"), Theme.GSync, BtnKind.Secondary);
            FlatButton.Row(btnSel);
            btnSel.Click += delegate
            {
                List<SyncJob> sel = Main.Jobs.Where(x => selected.Contains(x.Id) && !x.Disabled).ToList();
                if (sel.Count > 0) RunJobs(sel, sel.Count == 1 ? L.T("Die ausgewählte Aufgabe jetzt synchronisieren?") : L.F("Die {0} ausgewählten Aufgaben jetzt synchronisieren?", sel.Count));
            };
            foreach (FlatButton b in new FlatButton[] { btnTiles, btnList, btnGroup, btnHidden })
            {
                // Symbolknöpfe 32 × 32 mit Symbol 12 pt, „Gruppiert“ wie ein Knopf in einer Kartenzeile (Regel vom 21.12.2026)
                if (b == btnGroup) FlatButton.Row(b); else FlatButton.Icon(b, Theme.P(32));
            }
            listHead = new TaskListHeader(this);

            Controls.AddRange(new Control[] { title, subtitle, btnAll, btnNew, tOk, tWarn, tErr, strip,
                pAll, pSched, pErr, pOld, btnTiles, btnList, btnGroup, btnHidden, selInfo, btnSel, listHead, list, empty });

            LoadHistory();
            Rebuild();

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 150;
            timer.Tick += OnTick;
            timer.Start();
        }

        StatTile Tile(string glyph, string label, Color fg, Color bg)
        {
            StatTile t = new StatTile();
            t.Glyph = glyph;
            t.Label = label;
            t.Fg = fg;
            t.CircleBg = bg;
            t.Height = Theme.P(64);
            return t;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Stop(); timer.Dispose();
                // Bildlaufposition merken: nach "Bearbeiten" bzw. "Analysieren" geht es an derselben Stelle weiter
                try { savedScroll = -list.AutoScrollPosition.Y; } catch { }
            }
            base.Dispose(disposing);
        }

        /// <summary>Bildlaufposition der Liste über das Wechseln der Ansicht hinweg (solange das Programm läuft).</summary>
        static int savedScroll;
        bool scrollRestored;

        void RestoreScroll()
        {
            if (scrollRestored || !list.IsHandleCreated || list.Height <= 0) return;
            scrollRestored = true;
            if (savedScroll <= 0) return;
            int y = savedScroll;
            BeginInvoke((MethodInvoker)delegate
            {
                try { list.AutoScrollPosition = new Point(0, y); } catch { }
            });
        }

        void OnTick(object sender, EventArgs e)
        {
            if (busy)
            {
                ShowLive();
                if (BatchRun.Cancelling) btnCancel.Enabled = false;
                if (!strip.Visible || !btnCancel.Visible)
                {
                    strip.Visible = true;
                    btnCancel.Visible = true;
                    strip.PerformLayout();
                    PerformLayout();
                }
            }
            // Läufe im Hintergrund (Ereignis, Zeitplan, Handy, Play-Knopf): etwa jede Sekunde nachsehen und "Läuft …"
            // anzeigen – auch schon während der Analyse (LiveProgress), nicht erst beim Kopieren
            if (ticks % 7 == 0)
            {
                string sig = string.Join(",", Main.Jobs.Where(j => Runner.IsRunning(j.Id) || LiveProgress.For(j.Id) != null).Select(j => j.Id).ToArray());
                if (sig != runSig)
                {
                    bool ended = runSig.Length > 0;
                    runSig = sig;
                    if (ended && !busy) LoadHistory(); // ein Lauf ist fertig: Status gleich aktualisieren
                    Invalidate(true);
                }
            }
            // Sperrdateien (Abgleich auf einem anderen PC oder in einem anderen Programm): etwa alle 15 Sekunden im
            // Hintergrund nachsehen, weil sie oft im Netzwerk liegen
            if (ticks % 105 == 0) ScanLocks();
            if (++ticks % 60 == 0 && !busy)
            {
                DateTime s = Store.HistoryStamp();
                if (s != historyStamp) LoadHistory();
            }
        }

        void LoadHistory()
        {
            historyStamp = Store.HistoryStamp();
            history = Store.LoadHistory();
            lasts.Clear();
            int ok = 0, warn = 0, err = 0;
            foreach (SyncJob j in Main.Jobs)
            {
                HistoryEntry h = Store.LastRunOrState(history, j);
                lasts[j.Id] = h;
                int k = StatusKind(h);
                if (k == 1) ok++;
                else if (k == 2) warn++;
                else if (k == 3) err++;
            }
            tOk.Value = ok; tWarn.Value = warn; tErr.Value = err;
            tOk.Invalidate(); tWarn.Invalidate(); tErr.Invalidate();
            if (pAll != null)
            {
                pAll.Count = Main.Jobs.Count(Shown);
                pSched.Count = Main.Jobs.Count(j => Shown(j) && Matches(j, "sched"));
                pErr.Count = Main.Jobs.Count(j => Shown(j) && Matches(j, "err"));
                pErr.Alert = Main.Jobs.Any(j => StatusKind(LastOf(j)) == 3) ? 2 : pErr.Count > 0 ? 1 : 0;
                pOld.Count = Main.Jobs.Count(j => Shown(j) && Matches(j, "old"));
                foreach (TaskGroupHeader gh in items.OfType<TaskGroupHeader>()) gh.Info = GroupInfo(gh.Group);
                // Filter "Fehler" bzw. "länger nicht gelaufen" hängen vom Verlauf ab
                if (chip == "err" || chip == "old") Rebuild();
                else foreach (Control c in items) c.Invalidate();
                PerformLayout();
            }
        }

        public HistoryEntry LastOf(SyncJob job)
        {
            HistoryEntry h;
            return job != null && lasts.TryGetValue(job.Id, out h) ? h : null;
        }

        string runSig = "";
        Dictionary<string, string> lockedBy = new Dictionary<string, string>();
        HashSet<string> lockedHere = new HashSet<string>();

        /// <summary>
        /// Läuft gerade in einem anderen Sync Pilot auf diesem PC (Sperrdatei dieses PCs, Prozess läuft noch), z. B. aus
        /// der Aufgabenplanung ohne Anmeldung? Wird als „Läuft“ angezeigt statt als „Gesperrt“.
        /// </summary>
        public bool RunningElsewhereHere(SyncJob job)
        {
            return lockedHere.Contains(job.Id);
        }
        int lockScan;

        /// <summary>Gesperrt von einem anderen PC bzw. Programm (Text für den Tooltip: wer, seit wann, ab wann verwaist), sonst null.</summary>
        public string LockedByNow(SyncJob job)
        {
            string who;
            return lockedBy.TryGetValue(job.Id, out who) ? who : null;
        }

        void ScanLocks()
        {
            List<SyncJob> jobs = Main.Jobs.Where(j => !string.IsNullOrEmpty(j.LockFile) && !j.Disabled).ToList();
            if (jobs.Count == 0) { if (lockedBy.Count > 0) { lockedBy = new Dictionary<string, string>(); Invalidate(true); } return; }
            if (Interlocked.Exchange(ref lockScan, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Dictionary<string, string> found = new Dictionary<string, string>();
                HashSet<string> foundHere = new HashSet<string>();
                try
                {
                    foreach (SyncJob j in jobs)
                    {
                        string who = null;
                        bool here = false;
                        try { who = LockFiles.TipOf(j, out here); } catch { }
                        if (who != null) found[j.Id] = who;
                        if (who != null && here) foundHere.Add(j.Id);
                    }
                }
                finally { Interlocked.Exchange(ref lockScan, 0); }
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke((Action)delegate
                    {
                        string before = string.Join("|", lockedBy.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value).ToArray());
                        string after = string.Join("|", found.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value).ToArray());
                        lockedBy = found;
                        lockedHere = foundHere;
                        if (before != after) Invalidate(true);
                    });
                }
                catch { }
            });
        }

        public bool IsRunningNow(SyncJob job)
        {
            return runSig.Length > 0 && runSig.Contains(job.Id);
        }

        /// <summary>Filter-Plakette: alle, mit Zeitplan/Ereignis, Fehler/Konflikte, länger als 7 Tage nicht gelaufen.</summary>
        bool Matches(SyncJob j, string f)
        {
            switch (f)
            {
                case "sched": return j.Schedule != ScheduleKind.Manuell || j.HasEvents;
                case "err": return StatusKind(LastOf(j)) >= 2;
                case "old":
                    HistoryEntry h = LastOf(j);
                    return !j.Disabled && (h == null || h.Start < DateTime.Now.AddDays(-7));
                default: return true;
            }
        }

        /// <summary>Nicht ausgeblendet (deaktivierte Aufgaben nur, wenn „Deaktivierte einblenden“).</summary>
        static bool Shown(SyncJob j)
        {
            return !(j.Disabled && AppSettings.Current.HideDisabled);
        }

        bool MatchesSearch(SyncJob j)
        {
            return filter.Length == 0 ||
                j.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (j.Group ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (j.NameA ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (j.NameB ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                j.ShortSide(true).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                j.ShortSide(false).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                j.FolderA.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                j.FolderB.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string NoGroup { get { return L.T("Ohne Gruppe"); } }

        public static string GroupOf(SyncJob j)
        {
            return string.IsNullOrWhiteSpace(j.Group) ? NoGroup : j.Group.Trim();
        }

        bool Grouped
        {
            get { return AppSettings.Current.TaskGrouped && Main.Jobs.Any(j => !string.IsNullOrWhiteSpace(j.Group)); }
        }

        bool ListMode { get { return AppSettings.Current.TaskList; } }

        string GroupInfo(string group)
        {
            List<SyncJob> js = Main.Jobs.Where(j => GroupOf(j) == group && Shown(j)).ToList();
            int err = js.Count(j => StatusKind(LastOf(j)) == 3), warn = js.Count(j => StatusKind(LastOf(j)) == 2),
                never = js.Count(j => LastOf(j) == null && !j.Disabled);
            List<string> parts = new List<string>();
            if (err > 0) parts.Add(L.F("{0} mit Fehler", err));
            if (warn > 0) parts.Add(L.F("{0} mit Konflikten", warn));
            if (never > 0) parts.Add(L.F("{0} noch nie gelaufen", never));
            return L.F(js.Count == 1 ? "{0} Aufgabe" : "{0} Aufgaben", js.Count) + " · " + (parts.Count == 0 ? L.T("alle aktuell") : string.Join(", ", parts));
        }

        IEnumerable<SyncJob> Sorted(IEnumerable<SyncJob> jobs)
        {
            // eigene Reihenfolge: wie in der Aufgabendatei (jobs kommt schon in dieser Reihenfolge)
            if (SortColumn < 0) return jobs.ToList();
            IOrderedEnumerable<SyncJob> o;
            switch (SortColumn)
            {
                case TaskColumns.Folders: o = jobs.OrderBy(j => j.ShortSide(true) + " " + j.ShortSide(false), StringComparer.CurrentCultureIgnoreCase); break;
                case TaskColumns.Status: o = jobs.OrderByDescending(j => j.Disabled ? -1 : StatusKind(LastOf(j))); break;
                case TaskColumns.Last: o = jobs.OrderByDescending(j => LastOf(j) == null ? DateTime.MinValue : LastOf(j).Start); break;
                default: o = jobs.OrderBy(j => j.Name, StringComparer.CurrentCultureIgnoreCase); break;
            }
            List<SyncJob> list = o.ThenBy(j => j.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (SortDesc) list.Reverse();
            return list;
        }

        /// <summary>Gruppenköpfe und Karten bzw. Zeilen neu anlegen (Filter, Suche, Ansicht, Sortierung, Gruppen).</summary>
        void Rebuild()
        {
            if (list == null) return;
            bool lm = ListMode, grouped = Grouped;
            list.SuspendLayout();
            foreach (Control c in items) { list.Controls.Remove(c); c.Dispose(); }
            items.Clear();
            anchorRow = null;
            List<SyncJob> shown = Main.Jobs.Where(j => Shown(j) && Matches(j, chip) && MatchesSearch(j)).ToList();
            selected.IntersectWith(shown.Select(j => j.Id));
            if (grouped)
            {
                // Gruppen in der eigenen Reihenfolge (Ziehen bzw. „Nach Name sortieren“)
                List<string> groups = TaskOrder.Ordered(shown.Select(TaskOrder.KeyOf)).Select(TaskOrder.Display).ToList();
                foreach (string g in groups)
                {
                    List<SyncJob> js = shown.Where(j => string.Equals(GroupOf(j), g, StringComparison.OrdinalIgnoreCase)).ToList();
                    TaskGroupHeader h = new TaskGroupHeader(this, g, lm);
                    h.Collapsed = AppSettings.Current.CollapsedGroups.Contains(g, StringComparer.OrdinalIgnoreCase) && filter.Length == 0;
                    h.Info = GroupInfo(g);
                    h.CanRun = Main.Jobs.Any(j => GroupOf(j) == g && !j.Disabled);
                    items.Add(h);
                    if (!h.Collapsed) foreach (SyncJob j in Sorted(js)) items.Add(MakeItem(j, lm));
                }
            }
            else foreach (SyncJob j in Sorted(shown)) items.Add(MakeItem(j, lm));
            NameOrder = TaskOrder.IsNameSorted(Main.Jobs, true) ? 1 : TaskOrder.IsNameSorted(Main.Jobs, false) ? -1 : 0;
            if (listHead != null) listHead.Invalidate();
            foreach (Control c in items) list.Controls.Add(c);
            list.BackColor = lm ? Theme.Surface : Theme.Bg;
            list.ResumeLayout();
            UpdateBar();
            PerformLayout();
        }

        Control MakeItem(SyncJob j, bool lm)
        {
            if (!lm) return new TaskCard(this, j);
            TaskRow r = new TaskRow(this, j);
            r.Selected = selected.Contains(j.Id);
            return r;
        }

        void SetListMode(bool on)
        {
            if (AppSettings.Current.TaskList == on) return;
            AppSettings.Current.TaskList = on;
            AppSettings.Current.Save();
            selected.Clear();
            Rebuild();
        }

        void UpdateBar()
        {
            bool lm = ListMode;
            btnTiles.Kind = lm ? BtnKind.Secondary : BtnKind.Soft;
            btnList.Kind = lm ? BtnKind.Soft : BtnKind.Secondary;
            bool anyGroup = Main.Jobs.Any(j => !string.IsNullOrWhiteSpace(j.Group));
            btnGroup.Visible = Main.Jobs.Count > 0;
            btnGroup.Kind = anyGroup && AppSettings.Current.TaskGrouped ? BtnKind.Soft : BtnKind.Secondary;
            BarTip.SetToolTip(btnGroup, anyGroup ? L.T("Aufgaben nach Gruppe ordnen bzw. alle untereinander zeigen") : L.T("Noch keine Gruppen – Klick bildet Gruppen aus den Namen (z. B. „Sync PC <-> NAS (Dokumente)“)"));
            int nDis = Main.Jobs.Count(j => j.Disabled);
            bool hide = AppSettings.Current.HideDisabled;
            btnHidden.Visible = nDis > 0;
            btnHidden.Glyph = hide ? "\uED1A" : "\uE7B3";
            btnHidden.Kind = hide ? BtnKind.Soft : BtnKind.Secondary;
            btnHidden.AccessibleName = hide ? L.T("Deaktivierte Aufgaben einblenden") : L.T("Deaktivierte Aufgaben ausblenden");
            BarTip.SetToolTip(btnHidden, hide ? L.F(nDis == 1 ? "{0} deaktivierte Aufgabe ist ausgeblendet – Klick blendet sie ein" : "{0} deaktivierte Aufgaben sind ausgeblendet – Klick blendet sie ein", nDis)
                : L.F("Deaktivierte Aufgaben ausblenden ({0})", nDis));
            btnTiles.Invalidate(); btnList.Invalidate(); btnGroup.Invalidate(); btnHidden.Invalidate();
            int n = selected.Count;
            selInfo.Text = n > 0 ? L.F("{0} ausgewählt", n) : "";
            selInfo.Visible = lm && n > 0;
            btnSel.Visible = lm && n > 0;
            listHead.Visible = lm;
            tOk.Visible = tWarn.Visible = tErr.Visible = !lm;
            listHead.Invalidate();
        }

        /// <summary>
        /// Noch keine Gruppen: aus Namen wie "Sync PC <-> NAS (Dokumente)" Gruppe "NAS" und Name "Dokumente" bilden.
        /// Sonst erklären, wo man die Gruppe festlegt.
        /// </summary>
        void MakeGroups()
        {
            string how = L.T("Die Gruppe legst du je Aufgabe in „Aufgabe bearbeiten“ fest (Feld „Gruppe“ neben dem Namen, z. B. „NAS“).");
            List<SyncJob> cand = new List<SyncJob>();
            foreach (SyncJob j in Main.Jobs)
            {
                string g, n;
                if (string.IsNullOrWhiteSpace(j.Group) && Easy2SyncImport.SuggestGroup(j.Name, out g, out n)) cand.Add(j);
            }
            if (cand.Count == 0)
            {
                MessageBox.Show(L.T("Es gibt noch keine Gruppen.") + "\n\n" + how, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string sg, sn;
            Easy2SyncImport.SuggestGroup(cand[0].Name, out sg, out sn);
            List<string> gs = new List<string>();
            foreach (SyncJob j in cand)
            {
                string g, n;
                Easy2SyncImport.SuggestGroup(j.Name, out g, out n);
                if (!gs.Contains(g, StringComparer.OrdinalIgnoreCase)) gs.Add(g);
            }
            DialogResult r = MessageBox.Show(L.F("{0} von {1} Aufgaben lassen sich aus ihrem Namen in Gruppen ordnen ({2}), z. B.:\n\n{3}\n→ Gruppe {4}, Name {5}\n\nJa = Gruppe und kurzen Namen übernehmen\nNein = nur die Gruppe, Namen bleiben", cand.Count, Main.Jobs.Count, string.Join(", ", gs.Take(6)) + (gs.Count > 6 ? ", …" : ""),
                L.Quote(cand[0].Name), L.Quote(sg), L.Quote(sn)) + "\n\n" + how,
                "Sync Pilot", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return;
            foreach (SyncJob j in cand)
            {
                string g, n;
                Easy2SyncImport.SuggestGroup(j.Name, out g, out n);
                j.Group = g;
                // kurzer Name nur, wenn es ihn in dieser Gruppe noch nicht gibt
                if (r == DialogResult.Yes && !Main.Jobs.Any(o => o != j && string.Equals(o.Name, n, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals((o.Group ?? "").Trim(), g, StringComparison.OrdinalIgnoreCase)))
                    j.Name = n;
            }
            AppSettings.Current.TaskGrouped = true;
            AppSettings.Current.Save();
            Main.SaveJobs();
            Rebuild();
        }

        /// <summary>Untermenü "In Gruppe verschieben": vorhandene Gruppen, ohne Gruppe, neue Gruppe (gilt für alle ausgewählten).</summary>
        ToolStripMenuItem GroupMenu(ModernMenuBuilder mb, SyncJob job)
        {
            string[] ids = DragIds(job);
            string cur = GroupOf(job);
            ToolStripMenuItem sub = mb.Item(ids.Length > 1 ? L.T("In Gruppe verschieben") + " (" + ids.Length + ")" : L.T("In Gruppe verschieben"), '\uE8DE', null);
            List<string> groups = Main.Jobs.Where(j => !string.IsNullOrWhiteSpace(j.Group)).Select(j => j.Group.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(g => g, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach (string g in groups)
            {
                string gg = g;
                GlyphMenuItem it = mb.Item(gg, '\uE8B7', delegate { MoveToGroup(ids, gg); });
                it.Enabled = WouldMove(ids, gg);
                sub.DropDownItems.Add(it);
            }
            if (groups.Count > 0) sub.DropDownItems.Add(new ToolStripSeparator());
            GlyphMenuItem none = mb.Item(NoGroup, '\0', delegate { MoveToGroup(ids, NoGroup); });
            none.Enabled = WouldMove(ids, NoGroup);
            sub.DropDownItems.Add(none);
            GlyphMenuItem neu = mb.Item(L.T("Neue Gruppe") + " …", Theme.GAdd[0], delegate
            {
                using (GroupDialog d = new GroupDialog(L.T("In neue Gruppe verschieben"),
                    ids.Length > 1 ? L.F("{0} ausgewählte Aufgaben werden verschoben.", ids.Length) : L.F("{0} wird verschoben. Eine vorhandene Gruppe kannst du auch eintippen.", L.Quote(job.Name)),
                    groups.ToArray()))
                {
                    if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                    // gleiche Schreibweise wie eine vorhandene Gruppe verwenden
                    string target = groups.FirstOrDefault(g => string.Equals(g, d.Group, StringComparison.OrdinalIgnoreCase)) ?? d.Group;
                    if (string.Equals(target, NoGroup, StringComparison.OrdinalIgnoreCase)) target = NoGroup;
                    MoveToGroup(ids, target);
                }
            });
            sub.DropDownItems.Add(neu);
            mb.StyleDropDown(sub);
            return sub;
        }

        /// <summary>Quelle und Ziel einer Aufgabe tauschen; der gespeicherte Stand wird mitgedreht.</summary>
        void SwapSides(SyncJob job)
        {
            string a = job.SideTitle(true), b = job.SideTitle(false);
            string q = L.F("Quelle und Ziel von {0} tauschen?", L.Quote(job.Name)) + "\n\n" +
                L.T("Vorher") + ":  " + a + "  →  " + b + "\n" + L.T("Nachher") + ":  " + b + "  →  " + a + "\n\n" +
                L.T("Getauscht werden auch Gerät, Bezeichnung, Anmeldung, Überwachung, „niemals löschen“ und die Konfliktregel.");
            if (job.Mode != SyncMode.Abgleichen)
                q += "\n\n" + L.T(job.Mode == SyncMode.Spiegeln ? "Achtung: „Spiegeln“ kopiert danach in die andere Richtung und löscht im neuen Ziel, was es in der neuen Quelle nicht gibt. Bitte vor dem ersten Lauf „Analysieren“." : "Achtung: „Sichern“ kopiert danach in die andere Richtung. Bitte vor dem ersten Lauf „Analysieren“.");
            if (MessageBox.Show(q, "Sync Pilot", MessageBoxButtons.YesNo,
                    job.Mode == SyncMode.Spiegeln ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
                    job.Mode == SyncMode.Spiegeln ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;
            job.SwapSides();
            try { StateStore.Swap(job.Id); }
            catch { StateStore.Reset(job.Id); } // im Zweifel neu anfangen (erster Lauf löscht nichts)
            string err = Scheduler.Apply(job, true); // vom Benutzer bestätigt: Prüfwert mitschreiben
            Main.SaveJobs();
            if (err == null) err = JobSeal.Ensure(job);
            if (err != null)
                MessageBox.Show(L.T("Getauscht, aber der Zeitplan bzw. die Bestätigung für Administratorrechte konnte nicht aktualisiert werden:") + "\n\n" + err, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Main.ShowNotice(L.F("Quelle und Ziel von {0} getauscht", L.Quote(job.Name)), true);
            BeginInvoke((MethodInvoker)delegate { Rebuild(); });
        }

        // ---------- Ziehen in andere Gruppen ----------

        public string DropGroup { get; private set; }

        /// <summary>Gezogen werden alle ausgewählten Aufgaben, wenn die gezogene dazugehört, sonst nur sie.</summary>
        public string[] DragIds(SyncJob job)
        {
            if (ListMode && selected.Contains(job.Id) && selected.Count > 1) return selected.ToArray();
            return new[] { job.Id };
        }

        public bool WouldMove(string[] ids, string group)
        {
            return Main.Jobs.Any(j => ids.Contains(j.Id) && !string.Equals(GroupOf(j), group, StringComparison.OrdinalIgnoreCase));
        }

        public void SetDropGroup(string g)
        {
            if (string.Equals(DropGroup, g, StringComparison.OrdinalIgnoreCase)) return;
            DropGroup = g;
            foreach (TaskGroupHeader h in items.OfType<TaskGroupHeader>()) h.Invalidate();
        }

        /// <summary>Beim Ziehen nahe am oberen bzw. unteren Rand der Liste blättern.</summary>
        public void DragScroll(Point screen)
        {
            Point p = list.PointToClient(screen);
            int edge = Theme.P(28), step = Theme.P(24);
            int dy = p.Y < edge ? -step : p.Y > list.ClientSize.Height - edge ? step : 0;
            if (dy == 0) return;
            int y = Math.Max(0, -list.AutoScrollPosition.Y + dy);
            list.AutoScrollPosition = new Point(0, y);
        }

        // ---------- Reihenfolge per Ziehen ----------

        static SyncJob JobOf(Control c)
        {
            TaskRow r = c as TaskRow;
            if (r != null) return r.Job;
            TaskCard k = c as TaskCard;
            return k != null ? k.Job : null;
        }

        /// <summary>Ziehen beendet (abgelegt oder abgebrochen): Markierungen weg.</summary>
        public void EndDrag()
        {
            dropIndex = -1;
            dropLine.Visible = false;
            SetDropGroup(null);
        }

        /// <summary>Maus hat ein Steuerelement der Liste verlassen (gleich danach meldet sich meist das nächste).</summary>
        public void DragLeft()
        {
            Point p = list.PointToClient(Control.MousePosition);
            if (!list.ClientRectangle.Contains(p)) EndDrag();
        }

        void ShowDropLine(int y)
        {
            int h = Math.Max(2, Theme.P(2));
            dropLine.SetBounds(Theme.P(8), Math.Max(0, Math.Min(list.ClientSize.Height - h, y - h / 2)), Math.Max(10, list.ClientSize.Width - Theme.P(16)), h);
            dropLine.Visible = true;
            dropLine.BringToFront();
        }

        /// <summary>
        /// Während des Ziehens: Einfügestelle bestimmen und zeigen. Aufgaben: zwischen zwei Einträgen (Linie) oder
        /// auf einem Gruppenkopf (in diese Gruppe, abgerundete Fläche). Gruppen: vor bzw. nach einer anderen Gruppe.
        /// </summary>
        public bool DragOverAt(Point screen, string[] ids, string group)
        {
            if (items.Count == 0 || (ids == null && group == null)) { EndDrag(); return false; }
            Point p = list.PointToClient(screen);
            if (ids != null)
            {
                foreach (Control c in items)
                {
                    TaskGroupHeader h = c as TaskGroupHeader;
                    if (h != null && p.Y >= h.Top && p.Y < h.Bottom)
                    {
                        dropIndex = -1;
                        dropLine.Visible = false;
                        SetDropGroup(h.Group);
                        return true;
                    }
                }
                SetDropGroup(null);
                int k = items.Count;
                for (int i = 0; i < items.Count; i++)
                    if (p.Y < items[i].Top + items[i].Height / 2) { k = i; break; }
                dropIndex = k;
                ShowDropLine(k < items.Count ? items[k].Top : items[items.Count - 1].Bottom);
                return true;
            }
            // ganze Gruppe: Blöcke aus Gruppenkopf und seinen Einträgen
            SetDropGroup(null);
            List<int> heads = new List<int>();
            for (int i = 0; i < items.Count; i++) if (items[i] is TaskGroupHeader) heads.Add(i);
            if (heads.Count == 0) { EndDrag(); return false; }
            for (int n = 0; n < heads.Count; n++)
            {
                int start = heads[n], end = n + 1 < heads.Count ? heads[n + 1] : items.Count;
                int top = items[start].Top, bottom = items[end - 1].Bottom;
                if (p.Y < bottom || n == heads.Count - 1)
                {
                    bool before = p.Y < (top + bottom) / 2;
                    dropIndex = before ? start : end;
                    ShowDropLine(before ? top : bottom);
                    return true;
                }
            }
            EndDrag();
            return false;
        }

        /// <summary>Abgelegt: an der zuletzt gezeigten Stelle einfügen und sofort speichern.</summary>
        public void DropAt(string[] ids, string group)
        {
            string into = DropGroup;
            int k = dropIndex;
            EndDrag();
            if (ids != null)
            {
                if (into != null) MoveToGroup(ids, into);
                else if (k >= 0) MoveJobs(ids, k);
            }
            else if (group != null && k >= 0) MoveGroupTo(group, k);
        }

        /// <summary>
        /// Aufgaben an die Stelle k der Anzeige verschieben (ggf. in eine andere Gruppe). Was gerade zu sehen ist,
        /// wird die neue eigene Reihenfolge (auch wenn die Ansicht vorher nach einer anderen Spalte sortiert war);
        /// ausgeblendete bzw. zugeklappte Aufgaben behalten ihren Platz.
        /// </summary>
        void MoveJobs(string[] ids, int k)
        {
            bool grouped = Grouped;
            HashSet<string> idset = new HashSet<string>(ids);
            List<SyncJob> disp = items.Select(JobOf).Where(j => j != null).ToList();
            List<SyncJob> moving = disp.Where(j => idset.Contains(j.Id)).ToList();
            if (moving.Count == 0) return;
            // Zielgruppe: Gruppe des Eintrags direkt über der Einfügestelle (Gruppenkopf oder nicht gezogene Aufgabe)
            string targetGroup = null;
            if (grouped)
            {
                for (int i = Math.Min(k, items.Count) - 1; i >= 0 && targetGroup == null; i--)
                {
                    TaskGroupHeader h = items[i] as TaskGroupHeader;
                    if (h != null) { targetGroup = h.Group; break; }
                    SyncJob j = JobOf(items[i]);
                    if (j != null && !idset.Contains(j.Id)) targetGroup = GroupOf(j);
                }
                for (int i = k; i < items.Count && targetGroup == null; i++)
                {
                    TaskGroupHeader h = items[i] as TaskGroupHeader;
                    if (h != null) { targetGroup = h.Group; break; }
                    SyncJob j = JobOf(items[i]);
                    if (j != null && !idset.Contains(j.Id)) targetGroup = GroupOf(j);
                }
            }
            // gleicher Name in der Zielgruppe ist nicht erlaubt: diese bleiben, wo sie sind
            List<string> skipped = new List<string>();
            if (targetGroup != null)
            {
                string key = TaskOrder.KeyOfDisplay(targetGroup);
                foreach (SyncJob j in moving.ToList())
                {
                    if (string.Equals(GroupOf(j), targetGroup, StringComparison.OrdinalIgnoreCase)) continue;
                    if (Main.Jobs.Any(o => o != j && !moving.Contains(o) && string.Equals(o.Name, j.Name, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(TaskOrder.KeyOf(o), key, StringComparison.OrdinalIgnoreCase)))
                    { skipped.Add(j.Name); moving.Remove(j); }
                }
            }
            if (moving.Count > 0)
            {
                // Anker: erste nicht gezogene Aufgabe ab der Einfügestelle (in derselben Gruppe)
                SyncJob before = null;
                for (int i = k; i < items.Count; i++)
                {
                    if (grouped && items[i] is TaskGroupHeader) break;
                    SyncJob j = JobOf(items[i]);
                    if (j != null && !moving.Contains(j)) { before = j; break; }
                }
                List<SyncJob> rest = disp.Where(j => !moving.Contains(j)).ToList();
                int pos;
                if (before != null) pos = rest.IndexOf(before);
                else if (targetGroup != null)
                {
                    int last = rest.FindLastIndex(j => string.Equals(GroupOf(j), targetGroup, StringComparison.OrdinalIgnoreCase));
                    pos = last >= 0 ? last + 1 : rest.Count;
                }
                else pos = rest.Count;
                rest.InsertRange(pos, moving);
                int changed = 0;
                if (targetGroup != null)
                {
                    string key = TaskOrder.KeyOfDisplay(targetGroup);
                    foreach (SyncJob j in moving)
                        if (!string.Equals(GroupOf(j), targetGroup, StringComparison.OrdinalIgnoreCase))
                        { j.Group = key.Length == 0 ? null : key; changed++; }
                }
                // in die Plätze der angezeigten Aufgaben zurückschreiben
                HashSet<SyncJob> set = new HashSet<SyncJob>(rest);
                int n = 0;
                for (int i = 0; i < Main.Jobs.Count && n < rest.Count; i++)
                    if (set.Contains(Main.Jobs[i])) Main.Jobs[i] = rest[n++];
                SortColumn = -1;
                SortDesc = false;
                if (!Demo.Active) Main.SaveJobs();
                if (changed > 0)
                {
                    AppSettings.Current.CollapsedGroups.RemoveAll(x => string.Equals(x, targetGroup, StringComparison.OrdinalIgnoreCase));
                    AppSettings.Current.Save();
                    Main.ShowNotice(changed == 1 ? L.F("In Gruppe {0} verschoben", L.Quote(targetGroup)) : L.F("{0} Aufgaben in Gruppe {1} verschoben", changed, L.Quote(targetGroup)), true);
                }
            }
            if (skipped.Count > 0)
                MessageBox.Show(L.F("In der Gruppe {0} gibt es schon eine Aufgabe mit diesem Namen:", L.Quote(targetGroup)) + "\n\n" +
                    string.Join("\n", skipped.Select(x => "• " + x)) + "\n\n" + L.T("Bitte vorher umbenennen."), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
            // erst nach dem Ziehen neu aufbauen (Quelle und Ziel werden dabei ersetzt)
            BeginInvoke((MethodInvoker)delegate { Rebuild(); });
        }

        /// <summary>Ganze Gruppe vor den Gruppenkopf an Stelle k (bzw. ans Ende) verschieben.</summary>
        void MoveGroupTo(string group, int k)
        {
            string key = TaskOrder.KeyOfDisplay(group), beforeKey = null;
            for (int i = k; i < items.Count; i++)
            {
                TaskGroupHeader h = items[i] as TaskGroupHeader;
                if (h != null) { beforeKey = TaskOrder.KeyOfDisplay(h.Group); break; }
            }
            if (string.Equals(beforeKey, key, StringComparison.OrdinalIgnoreCase)) return;
            TaskOrder.MoveGroup(Main.Jobs, key, beforeKey);
            AppSettings.Current.Save();
            BeginInvoke((MethodInvoker)delegate { Rebuild(); });
        }

        public void MoveToGroup(string[] ids, string group)
        {
            string target = string.Equals(group, NoGroup, StringComparison.OrdinalIgnoreCase) ? null : group;
            List<string> skipped = new List<string>();
            int moved = 0;
            foreach (SyncJob j in Main.Jobs.Where(x => ids.Contains(x.Id)).ToList())
            {
                if (string.Equals(GroupOf(j), group, StringComparison.OrdinalIgnoreCase)) continue;
                // gleicher Name in der Zielgruppe ist nicht erlaubt
                if (Main.Jobs.Any(o => o != j && string.Equals(o.Name, j.Name, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals((o.Group ?? "").Trim(), target ?? "", StringComparison.OrdinalIgnoreCase)))
                { skipped.Add(j.Name); continue; }
                j.Group = target;
                moved++;
            }
            if (moved > 0)
            {
                // die verschobenen Aufgaben alphabetisch in die Zielgruppe einordnen (vor die erste Aufgabe der
                // Gruppe mit größerem Namen, sonst ans Ende der Gruppe); die übrige Reihenfolge bleibt
                StringComparer byName = StringComparer.CurrentCultureIgnoreCase;
                List<SyncJob> movedJobs = Main.Jobs.Where(x => ids.Contains(x.Id) && string.Equals(GroupOf(x), group, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(x => x.Name, byName).ToList();
                Main.Jobs.RemoveAll(movedJobs.Contains);
                foreach (SyncJob mj in movedJobs)
                {
                    int at = Main.Jobs.FindIndex(x => string.Equals(GroupOf(x), group, StringComparison.OrdinalIgnoreCase) && byName.Compare(x.Name, mj.Name) > 0);
                    if (at < 0)
                    {
                        int last = Main.Jobs.FindLastIndex(x => string.Equals(GroupOf(x), group, StringComparison.OrdinalIgnoreCase));
                        at = last >= 0 ? last + 1 : Main.Jobs.Count;
                    }
                    Main.Jobs.Insert(at, mj);
                }
                if (!Demo.Active) Main.SaveJobs();
                // aufgeklappt lassen, damit man sieht, wo die Aufgabe gelandet ist
                AppSettings.Current.CollapsedGroups.RemoveAll(x => string.Equals(x, group, StringComparison.OrdinalIgnoreCase));
                AppSettings.Current.TaskGrouped = true;
                AppSettings.Current.Save();
                Main.ShowNotice(moved == 1 ? L.F("In Gruppe {0} verschoben", L.Quote(group)) : L.F("{0} Aufgaben in Gruppe {1} verschoben", moved, L.Quote(group)), true);
            }
            if (skipped.Count > 0)
                MessageBox.Show(L.F("In der Gruppe {0} gibt es schon eine Aufgabe mit diesem Namen:", L.Quote(group)) + "\n\n" +
                    string.Join("\n", skipped.Select(n => "• " + n)) + "\n\n" + L.T("Bitte vorher umbenennen."), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
            // erst nach dem Ziehen neu aufbauen (Quelle und Ziel werden dabei ersetzt)
            BeginInvoke((MethodInvoker)delegate { LoadHistory(); Rebuild(); });
        }

        /// <summary>
        /// Klick auf einen Spaltenkopf. „Name“ stellt die eigene Reihenfolge dauerhaft um (A–Z, erneut Z–A; danach
        /// lässt sie sich weiter per Ziehen ändern). Ordner, Status und Zuletzt sortieren nur die Ansicht: erneut
        /// klicken dreht die Richtung, ein drittes Mal zeigt wieder die eigene Reihenfolge.
        /// </summary>
        public void SortBy(int col)
        {
            if (col == TaskColumns.Name) { SortByName(); return; }
            if (SortColumn == col)
            {
                if (!SortDesc) SortDesc = true;
                else { SortColumn = -1; SortDesc = false; }
            }
            else { SortColumn = col; SortDesc = false; }
            BeginInvoke((MethodInvoker)delegate { Rebuild(); });
        }

        /// <summary>Eigene Reihenfolge dauerhaft nach Name (A–Z; ist sie schon A–Z, dann Z–A), Gruppen ebenso.</summary>
        public void SortByName()
        {
            bool asc = !TaskOrder.IsNameSorted(Main.Jobs, true);
            TaskOrder.SortByName(Main.Jobs, asc);
            if (!Demo.Active) Main.SaveJobs();
            AppSettings.Current.Save();
            SortColumn = -1;
            SortDesc = false;
            Main.ShowNotice(L.T(asc ? "Liste sortiert: Name (A–Z)." : "Liste sortiert: Name (Z–A)."), true);
            BeginInvoke((MethodInvoker)delegate { Rebuild(); });
        }

        public void ToggleGroup(string g)
        {
            List<string> c = AppSettings.Current.CollapsedGroups;
            int i = c.FindIndex(x => string.Equals(x, g, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) c.RemoveAt(i); else c.Add(g);
            AppSettings.Current.Save();
            int keep = -list.AutoScrollPosition.Y;
            BeginInvoke((MethodInvoker)delegate
            {
                Rebuild();
                list.AutoScrollPosition = new Point(0, keep);
            });
        }

        public void RunGroup(string g)
        {
            List<SyncJob> js = Main.Jobs.Where(j => GroupOf(j) == g && !j.Disabled).ToList();
            if (js.Count == 0) return;
            RunJobs(js, L.F("Alle {0} aktiven Aufgaben der Gruppe {1} jetzt synchronisieren?", js.Count, L.Quote(g)));
        }

        /// <summary>Klick auf eine Zeile: auswählen; Strg = hinzufügen/entfernen, Umschalt = Bereich.</summary>
        public void RowClick(TaskRow row, Keys mods)
        {
            List<TaskRow> rows = items.OfType<TaskRow>().ToList();
            if ((mods & Keys.Shift) == Keys.Shift && anchorRow != null && rows.Contains(anchorRow))
            {
                int a = rows.IndexOf(anchorRow), b = rows.IndexOf(row);
                if ((mods & Keys.Control) != Keys.Control) selected.Clear();
                for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++) selected.Add(rows[i].Job.Id);
            }
            else if ((mods & Keys.Control) == Keys.Control)
            {
                if (!selected.Remove(row.Job.Id)) selected.Add(row.Job.Id);
                anchorRow = row;
            }
            else
            {
                selected.Clear();
                selected.Add(row.Job.Id);
                anchorRow = row;
            }
            foreach (TaskRow r in rows)
            {
                bool s = selected.Contains(r.Job.Id);
                if (r.Selected != s) { r.Selected = s; r.Invalidate(); }
            }
            UpdateBar();
            PerformLayout();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (ListMode)
            {
                if (keyData == (Keys.Control | Keys.A) && !(ActiveControl is TextBoxBase))
                {
                    foreach (TaskRow r in items.OfType<TaskRow>()) { selected.Add(r.Job.Id); r.Selected = true; r.Invalidate(); }
                    UpdateBar(); PerformLayout();
                    return true;
                }
                if (keyData == Keys.Escape && selected.Count > 0)
                {
                    selected.Clear();
                    foreach (TaskRow r in items.OfType<TaskRow>()) { r.Selected = false; r.Invalidate(); }
                    UpdateBar(); PerformLayout();
                    return true;
                }
                if (keyData == Keys.Down || keyData == Keys.Up)
                {
                    List<TaskRow> rows = items.OfType<TaskRow>().ToList();
                    if (rows.Count > 0)
                    {
                        TaskRow cur = rows.FirstOrDefault(r => r.Focused);
                        int i = cur == null ? 0 : rows.IndexOf(cur) + (keyData == Keys.Down ? 1 : -1);
                        i = Math.Max(0, Math.Min(rows.Count - 1, i));
                        rows[i].Focus();
                        list.ScrollControlIntoView(rows[i]);
                        RowClick(rows[i], Keys.None);
                        return true;
                    }
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public static int StatusKind(HistoryEntry h)
        {
            if (h == null || h.FromState) return 0;
            if (h.Errors > 0 || h.Cancelled) return 3;
            if (h.Conflicts > 0) return 2;
            return 1;
        }

        public static void Status(HistoryEntry h, out string text, out Color fg, out Color bg)
        {
            switch (StatusKind(h))
            {
                case 1: text = L.T("Aktuell"); fg = Theme.Ok; bg = Theme.OkBg; break;
                case 2: text = L.F(h.Conflicts == 1 ? "{0} Konflikt offen" : "{0} Konflikte offen", h.Conflicts); fg = Theme.Warn; bg = Theme.WarnBg; break;
                case 3: text = h.Cancelled ? L.T("Abgebrochen") : L.T("Fehler"); fg = Theme.Err; bg = Theme.ErrBg; break;
                default:
                    // ohne Verlaufseintrag, aber mit gespeichertem Stand: lief schon, Ergebnis unbekannt
                    text = h != null && h.FromState ? L.T("Kein Verlauf") : L.T("Noch nie ausgeführt");
                    fg = Theme.Neutral; bg = Theme.NeutralBg; break;
            }
        }

        public override void ApplySearch(string text)
        {
            filter = (text ?? "").Trim();
            Rebuild(); // bei einer Suche sind auch zugeklappte Gruppen offen
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (title == null || list == null) return;
            int pad = Theme.P(28), W = ClientSize.Width, H = ClientSize.Height;
            title.Location = new Point(pad - Theme.P(3), Theme.P(22));
            subtitle.Location = new Point(pad, title.Bottom + Theme.P(2));
            btnNew.Location = new Point(W - pad - btnNew.Width, Theme.P(30));
            btnAll.Location = new Point(btnNew.Left - Theme.P(10) - btnAll.Width, Theme.P(30));

            int gap = Theme.P(12), ty = subtitle.Bottom + Theme.P(20);
            int y = ty;
            if (tOk.Visible)
            {
                int tw = (W - 2 * pad - 2 * gap) / 3;
                tOk.SetBounds(pad, ty, tw, tOk.Height);
                tWarn.SetBounds(pad + tw + gap, ty, tw, tWarn.Height);
                tErr.SetBounds(pad + 2 * (tw + gap), ty, W - 2 * pad - 2 * (tw + gap), tErr.Height);
                y = tOk.Bottom + Theme.P(16);
            }

            // Werkzeugleiste: links Filter, rechts Auswahl, Gruppiert, Kacheln/Liste
            int x = pad;
            foreach (Pill p in new Pill[] { pAll, pSched, pErr, pOld })
            {
                p.Location = new Point(x, y);
                x += p.Width + Theme.P(6);
            }
            int rx = W - pad;
            btnList.Location = new Point(rx - btnList.Width, y);
            btnTiles.Location = new Point(btnList.Left - Theme.P(4) - btnTiles.Width, y);
            rx = btnTiles.Left - Theme.P(10);
            if (btnHidden.Visible) { btnHidden.Location = new Point(rx - btnHidden.Width, y); rx = btnHidden.Left - Theme.P(10); }
            if (btnGroup.Visible) { btnGroup.Location = new Point(rx - btnGroup.Width, y); rx = btnGroup.Left - Theme.P(10); }
            if (btnSel.Visible)
            {
                btnSel.Location = new Point(rx - btnSel.Width, y);
                selInfo.Location = new Point(btnSel.Left - Theme.P(8) - selInfo.Width, y + (btnSel.Height - selInfo.Height) / 2);
            }
            y += pAll.Height + Theme.P(12);

            if (strip.Visible)
            {
                strip.SetBounds(pad, y, W - 2 * pad, strip.Height);
                y = strip.Bottom + Theme.P(12);
            }
            int listBottom = Math.Max(y + 10, H - Theme.P(16));
            if (listHead.Visible)
            {
                // Listenansicht: Kopf und Liste als eine Karte mit Rahmen und runden Ecken (der Rahmen gehört zur
                // Seite, Kopf und Liste liegen 1 Pixel innen und sind an den Ecken passend abgerundet)
                frame = new Rectangle(pad - 1, y, W - 2 * pad + 2, listBottom - y);
                listHead.SetBounds(frame.X + 1, frame.Y + 1, frame.Width - 2, listHead.Height);
                // unten Luft bis zum Rahmen (4 × Skalierung wie in Verlauf, Protokoll und Analyse; die Karte ist dort
                // weiß wie die Zeilen, unter der letzten Zeile steht keine Trennlinie)
                // oben ebenso 4 × Skalierung Luft zwischen Kopf und erster Zeile (Regel „Listen in Karten“)
                int top = listHead.Bottom + Theme.P(4);
                list.SetBounds(frame.X + 1, top, frame.Width - 2, Math.Max(10, frame.Bottom - 1 - Theme.P(4) - top));
                SetRegion(listHead, false);
                // Der Abstand unten ist kleiner als die Rundung: Umriss der Liste = Innenfläche der Karte (unten
                // abgerundet), in die Koordinaten der Liste verschoben
                {
                    Region old = list.Region;
                    using (GraphicsPath rp = Theme.Round(new Rectangle(0, frame.Y + 1 - list.Top, frame.Width - 2, frame.Height - 2), Math.Max(1, Radius - 1)))
                        list.Region = new Region(rp);
                    if (old != null) old.Dispose();
                }
                Invalidate(new Rectangle(frame.X - 1, frame.Y - 1, frame.Width + 2, frame.Height + 2));
            }
            else
            {
                if (!frame.IsEmpty) { frame = Rectangle.Empty; Invalidate(); }
                list.SetBounds(pad - 1, y, W - 2 * pad + 2, Math.Max(10, listBottom - y));
                if (list.Region != null) { Region old = list.Region; list.Region = null; old.Dispose(); }
            }
            empty.SetBounds(pad, y + Theme.P(40), W - 2 * pad, Theme.P(60));
            empty.Visible = items.Count == 0;
            empty.Text = Main.Jobs.Count == 0 ? L.T("Noch keine Aufgaben vorhanden.\nLege mit „Neue Aufgabe“ das erste Ordnerpaar an.") : L.T("Keine Aufgabe passt zu Filter bzw. Suche.");
            if (empty.Visible) empty.BringToFront();
            LayoutCards();
        }

        /// <summary>Rahmen der Karte aus Spaltenkopf und Liste (nur in der Listenansicht).</summary>
        Rectangle frame;
        int Radius { get { return Theme.P(8); } }

        /// <summary>Luft über und unter der Liste neu zeichnen (Farbe hängt von der ersten bzw. letzten sichtbaren Zeile ab).</summary>
        void InvalidateGaps()
        {
            if (frame.IsEmpty) return;
            Invalidate(new Rectangle(frame.X, listHead.Bottom, frame.Width, list.Top - listHead.Bottom));
            Invalidate(new Rectangle(frame.X, list.Bottom, frame.Width, frame.Bottom - list.Bottom + 1));
        }

        /// <summary>
        /// Farbe der Luft über (top) bzw. unter der Liste: die der Gruppenzeile, wenn sie dort direkt angrenzt
        /// (ganz nach oben bzw. unten gescrollt), sonst die Kartenfarbe.
        /// </summary>
        Color GapColor(bool top)
        {
            if (items.Count == 0 || !ListMode) return Theme.Surface;
            TaskGroupHeader gh = (top ? items[0] : items[items.Count - 1]) as TaskGroupHeader;
            if (gh == null) return Theme.Surface;
            bool touches = top ? gh.Top == 0 : gh.Bottom == list.ClientSize.Height;
            return touches ? gh.BackColor : Theme.Surface;
        }

        /// <summary>Region mit abgerundeten Ecken oben (Kopf) bzw. unten (Liste), passend innerhalb des Rahmens.</summary>
        void SetRegion(Control c, bool bottom)
        {
            int r = Math.Max(1, Radius - 1), d = 2 * r, w = c.Width, h = c.Height;
            if (w < d || h < d) return;
            using (GraphicsPath p = new GraphicsPath())
            {
                if (bottom)
                {
                    p.AddLine(0, 0, w, 0);
                    p.AddArc(w - d, h - d, d, d, 0, 90);
                    p.AddArc(0, h - d, d, d, 90, 90);
                }
                else
                {
                    p.AddArc(0, 0, d, d, 180, 90);
                    p.AddArc(w - d, 0, d, d, 270, 90);
                    p.AddLine(w, h, 0, h);
                }
                p.CloseFigure();
                Region old = c.Region;
                c.Region = new Region(p);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (frame.IsEmpty || !listHead.Visible) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Innenfläche: oben in der Farbe des Kopfs, sonst wie die Liste – an den Ecken, wo Kopf und Liste
            // abgeschnitten sind, sieht man diese Fläche, also dieselbe Farbe
            using (GraphicsPath p = Theme.Round(new Rectangle(frame.X, frame.Y, frame.Width - 1, frame.Height - 1), Radius))
            {
                using (SolidBrush b = new SolidBrush(Theme.Surface)) g.FillPath(b, p);
                Region clip = g.Clip;
                g.SetClip(new Rectangle(frame.X, frame.Y, frame.Width, listHead.Bottom - frame.Y));
                using (SolidBrush b = new SolidBrush(TaskListHeader.HeadBg)) g.FillPath(b, p);
                g.Clip = clip;
                // Luft unter dem Kopf und unter der letzten Zeile: getönt, wenn dort eine Gruppenzeile angrenzt
                int sb = list.VerticalScroll.Visible ? list.Width - list.ClientSize.Width : 0;
                int above = list.Top - listHead.Bottom;
                int below = frame.Bottom - 1 - list.Bottom;
                using (Region rg = new Region(p))
                {
                    g.Clip = rg;
                    Color ca = GapColor(true), cb = GapColor(false);
                    if (above > 0 && ca != Theme.Surface)
                        using (SolidBrush b = new SolidBrush(ca)) g.FillRectangle(b, list.Left, listHead.Bottom, list.Width - sb, above);
                    if (below > 0 && cb != Theme.Surface)
                        using (SolidBrush b = new SolidBrush(cb)) g.FillRectangle(b, list.Left, list.Bottom, list.Width - sb, below);
                    g.Clip = clip;
                }
                // über der senkrechten Bildlaufleiste beginnt deren Spur schon unter dem Kopf
                if (sb > 0 && above > 0)
                    Card.PaintTrack(g, new Rectangle(list.Right - sb, listHead.Bottom, sb, above), list.Handle);
                // unter der senkrechten Bildlaufleiste die Spur bis zum Rahmen fortsetzen (sonst endet sie über dem
                // Abstand unten), an der runden Ecke abgeschnitten
                if (sb > 0 && below > 0)
                {
                    // erst in ein Bild (der Windows-Stil zeichnet über ein HDC und kennt die runde Ecke nicht), dann mit
                    // Ausschnitt auf die Seite
                    using (Bitmap bmp = new Bitmap(sb, below))
                    using (Region rg = new Region(p))
                    {
                        using (Graphics bg = Graphics.FromImage(bmp)) Card.PaintTrack(bg, new Rectangle(0, 0, sb, below), list.Handle);
                        g.Clip = rg;
                        g.DrawImageUnscaled(bmp, list.Right - sb, list.Bottom);
                    }
                }
                g.Clip = clip;
                using (Pen pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
        }

        void LayoutCards()
        {
            if (list == null) return;
            // Karten sind nie breiter als die Liste: eine beim Verkleinern hängen gebliebene
            // waagrechte Bildlaufleiste entfernen, die senkrechte Position bleibt erhalten
            int keepY = -1;
            if (list.HorizontalScroll.Visible)
            {
                keepY = -list.AutoScrollPosition.Y;
                list.AutoScrollPosition = new Point(0, 0);
                list.AutoScroll = false;
                list.HorizontalScroll.Maximum = 0;
                list.HorizontalScroll.Visible = false;
                list.AutoScroll = true;
            }
            bool lm = ListMode;
            int total = 0;
            foreach (Control c in items) total += c.Height + Gap(c, lm);
            int w = list.ClientSize.Width;
            if (total > list.Height) w = list.Width - SystemInformation.VerticalScrollBarWidth - Theme.P(2);
            int y = list.AutoScrollPosition.Y;
            // Spaltenkopf mit derselben Breite rechnen wie die Zeilen (mit Bildlaufleiste schmaler)
            if (lm && listHead.ColumnWidth != Math.Max(Theme.P(200), w)) { listHead.ColumnWidth = Math.Max(Theme.P(200), w); listHead.Invalidate(); }
            list.SuspendLayout();
            Control lastItem = items.Count > 0 ? items[items.Count - 1] : null;
            foreach (Control c in items)
            {
                // In der Listenansicht keine Trennlinie unter dem letzten Eintrag
                bool last = lm && c == lastItem;
                TaskRow row = c as TaskRow;
                TaskGroupHeader gh = c as TaskGroupHeader;
                if (row != null && row.LastInList != last) { row.LastInList = last; row.Invalidate(); }
                if (gh != null && gh.LastInList != last) { gh.LastInList = last; gh.Invalidate(); }
                c.SetBounds(lm ? 0 : 1, y, Math.Max(Theme.P(200), lm ? w : w - 2), c.Height);
                y += c.Height + Gap(c, lm);
            }
            list.AutoScrollMinSize = new Size(0, total);
            list.ResumeLayout();
            InvalidateGaps();
            if (keepY > 0) list.AutoScrollPosition = new Point(0, keepY);
            RestoreScroll();
        }

        /// <summary>Abstand nach einem Eintrag: Kacheln mit Luft, Listenzeilen direkt untereinander.</summary>
        static int Gap(Control c, bool lm)
        {
            if (lm) return 0;
            return c is TaskGroupHeader ? Theme.P(4) : Theme.P(6);
        }

        // ---------- Menue einer Aufgabe ----------

        // at: Position im Koordinatensystem von anchor (Rechtsklick: an der Maus)
        public void ShowJobMenu(SyncJob job, HistoryEntry last, Control anchor, Point at)
        {
            ModernMenuBuilder mb = new ModernMenuBuilder(this);
            ContextMenuStrip m = mb.CreateMenu();
            m.Items.Add(mb.Item(L.T("Bearbeiten"), '\uE70F', delegate { Main.ShowEdit(job); }));
            m.Items.Add(GroupMenu(mb, job));
            GlyphMenuItem swap = mb.Item(L.T("Quelle und Ziel tauschen") + " …", '\uE8AB', delegate { SwapSides(job); });
            swap.Enabled = !BatchRun.Contains(job.Id) && !Runner.IsRunning(job.Id);
            m.Items.Add(swap);
            m.Items.Add(mb.Item(L.T("Duplizieren"), '\uE8C8', delegate
            {
                SyncJob copy = job.Clone();
                copy.Id = Guid.NewGuid().ToString("N");
                copy.Name = job.Name + " (" + L.De("Kopie") + ")"; // gespeicherte Daten bleiben deutsch
                copy.Schedule = ScheduleKind.Manuell;
                copy.ScheduledTask = null;
                Main.Jobs.Add(copy);
                Main.SaveJobs();
                Main.ShowTasks();
            }));
            m.Items.Add(mb.Item(job.Disabled ? L.T("Aktivieren") : L.T("Deaktivieren"), job.Disabled ? '\uE768' : '\uE769', delegate
            {
                job.Disabled = !job.Disabled;
                string err = Scheduler.Apply(job); // Zeitplan ruht, solange die Aufgabe deaktiviert ist
                Main.SaveJobs();
                if (err != null)
                    MessageBox.Show(L.T("Zeitplan konnte nicht angepasst werden:") + "\n" + err, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Main.ShowTasks();
            }));
            ToolStripMenuItem link = mb.Item(L.T("Verknüpfung anlegen"), '\uE71B', null);
            link.DropDownItems.Add(mb.Item(L.T("Auf dem Desktop"), '\uE7F4', delegate { Shortcuts.Create(this, job, null); }));
            link.DropDownItems.Add(mb.Item(L.T("In einem anderen Ordner") + " …", MenuHelper.Folder, delegate
            {
                string dir = FolderPicker.Pick(this, L.F("Ordner für die Verknüpfung zu {0}", L.Quote(job.Name)), null);
                if (dir != null) Shortcuts.Create(this, job, dir);
            }));
            mb.StyleDropDown(link);
            m.Items.Add(link);
            m.Items.Add(mb.Item(L.T("Befehlszeile kopieren"), '\uE756', delegate
            {
                try { Clipboard.SetText(Scheduler.Command(job)); } catch { }
            }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(mb.Item(L.F("{0} öffnen", job.SideTitle(true)), MenuHelper.Folder, delegate { Ui.Explore(Paths.TryResolve(job.FolderA), false); }));
            m.Items.Add(mb.Item(L.F("{0} öffnen", job.SideTitle(false)), MenuHelper.Folder, delegate { Ui.Explore(Paths.TryResolve(job.FolderB), false); }));
            GlyphMenuItem log = mb.Item(L.T("Letztes Protokoll öffnen"), MenuHelper.Document, delegate
            {
                if (last != null) Main.ShowLog(last, false);
            });
            log.Enabled = last != null && !string.IsNullOrEmpty(last.LogFile) && File.Exists(last.LogFile);
            m.Items.Add(log);
            m.Items.Add(mb.Item(L.T("Gespeicherten Stand zurücksetzen") + " …", '\uE72C', delegate
            {
                DialogResult r = MessageBox.Show(L.F("Gespeicherten Stand von {0} zurücksetzen?\n\nSync Pilot vergisst, welche Dateien beim letzten Lauf auf beiden Seiten waren. Der nächste Lauf ist dann wie ein erster Abgleich: Nur auf einer Seite vorhandene Dateien werden kopiert, nichts wird gelöscht. Dateien selbst bleiben unverändert.", L.Quote(job.Name)),
                    "Sync Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
                if (Runner.IsRunning(job.Id))
                {
                    MessageBox.Show(L.T("Die Aufgabe läuft gerade. Bitte warten, bis sie fertig ist."), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                StateStore.Reset(job.Id);
                Main.ShowNotice(L.F("Gespeicherter Stand von {0} zurückgesetzt", L.Quote(job.Name)), true);
            }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(mb.Item(L.T("Löschen") + " …", '\uE74D', delegate
            {
                if (Runner.IsRunning(job.Id))
                {
                    MessageBox.Show(L.T("Die Aufgabe läuft gerade. Bitte warten, bis sie fertig ist."), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                DialogResult r = MessageBox.Show(L.F("Aufgabe {0} löschen?\n\nDie Ordner und Dateien selbst bleiben unverändert.", L.Quote(job.Name)),
                    "Sync Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
                Main.DeleteJob(job);
                Main.ShowTasks();
            }));
            m.Show(anchor, at);
        }

        // ---------- Alle synchronisieren ----------

        void Ui_(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); }
            catch (InvalidOperationException) { }
        }

        public void RunAll()
        {
            List<SyncJob> all = Main.Jobs.Where(x => !x.Disabled).ToList(); // deaktivierte nicht
            if (all.Count == 0) return;
            RunJobs(all, L.F("Alle {0} aktiven Aufgaben jetzt synchronisieren?", all.Count), true);
        }

        /// <summary>Mehrere Aufgaben nacheinander synchronisieren (alle, eine Gruppe oder die ausgewählten).</summary>
        void RunJobs(List<SyncJob> jobs, string question)
        {
            RunJobs(jobs, question, false);
        }

        /// <summary>Play-Knopf in der Liste: gleich synchronisieren, ohne Vorschau und ohne Rückfrage (wie geplante Läufe).</summary>
        public void QuickRun(SyncJob job)
        {
            if (job == null || job.Disabled) return;
            RunJobs(new List<SyncJob> { job }, null, false);
        }

        void RunJobs(List<SyncJob> jobs, string question, bool isAll)
        {
            if (jobs.Count == 0) return;
            if (question != null)
            {
                DialogResult r = MessageBox.Show(question + "\n\n" + L.T("Konflikte werden dabei übersprungen. Bei auffällig vielen Löschungen wird eine Aufgabe zur Sicherheit nicht ausgeführt."),
                    "Sync Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
            }
            bool running = BatchRun.Active;
            if (running)
            {
                // ein Neustart als Administrator würde den laufenden Abgleich beenden
                if (!Elevation.IsAdmin && !Demo.Active && jobs.Any(j => j.RunAsAdmin))
                {
                    MessageBox.Show(L.T("Es läuft gerade ein Abgleich. Aufgaben mit Administratorrechten bitte danach starten – ein Neustart als Administrator würde den laufenden Abgleich beenden."), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }
            // Aufgaben mit Administratorrechten: ggf. als Administrator neu starten
            else if (!Main.EnsureAdmin(jobs, jobs.Count == 1 ? jobs[0].Id : null)) return;

            int added = BatchRun.Start(Main, jobs, isAll);
            if (running)
            {
                // läuft schon etwas: anhängen statt warten
                Main.ShowNotice(added > 0 ? L.F(added == 1 ? "{0} Aufgabe angehängt – sie läuft nach den anderen" : "{0} Aufgaben angehängt – sie laufen nach den anderen", added) : L.T("Die Aufgaben laufen schon oder warten bereits"), added > 0 ? InfoKind.Ok : InfoKind.Info);
                return;
            }
            if (added == 0) return;
            strip.Visible = true;
            btnCancel.Enabled = true;
            btnCancel.Visible = true;
            ShowLive();
            strip.PerformLayout();
            Invalidate(true);
            UpdateBar();
            PerformLayout();
        }

        /// <summary>Ende des Laufs (von MainForm, wenn diese Seite angezeigt wird): Ergebnis im Streifen, Status neu.</summary>
        public void BatchEnded(string text)
        {
            btnCancel.Visible = false;
            LoadHistory();
            Rebuild();
            strip.SetResult(text, BatchRun.LastOk);
            strip.Visible = true;
            strip.PerformLayout();
            PerformLayout();
        }

        /// <summary>Stand des laufenden Abgleichs im Streifen: Phase, Einträge, Bytes, Tempo, Restzeit, Balken.</summary>
        void ShowLive()
        {
            int d, t;
            BatchRun.Progress(out d, out t);
            string prefix = t > 1 ? L.F("Aufgabe {0} von {1}", Math.Min(d + 1, t), t) : null;
            string l1 = BatchRun.Cancelling ? L.T("Wird abgebrochen …") : BatchRun.Status, l2 = prefix ?? "";
            double frac = t > 1 ? (double)d / t : -1;
            LiveProgress lp = BatchRun.Cancelling ? null : LiveProgress.For(BatchRun.CurrentId);
            if (lp != null) MainForm.DescribeLive(lp, prefix, ref l1, ref l2, ref frac);
            strip.SetState(l1, l2, frac);
            strip.Step(3); // Zeitgeber dieser Seite: 150 ms
        }
    }
}