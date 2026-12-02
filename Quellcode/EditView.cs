// Sync Pilot – Aufgabe anlegen und bearbeiten
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SyncPilot
{
    public class EditView : BaseView
    {
        readonly SyncJob original;
        readonly bool isNew;
        public override string PageTitle { get { return isNew ? Ui.Get(TextId.NewJob) : Ui.Get(TextId.EditJob); } }
        protected override string ExtraState()
        {
            return string.Join(";", times.Select(t => t.Days + "@" + t.At).ToArray()) + "|" + customInterval + "|" +
                   userA + "|" + passA + "|" + userB + "|" + passB + "|" + certA + "|" + certB;
        }

        readonly Panel scroll, footer;
        readonly Panel content; // alle Karten; der Bildlaufbereich richtet sich nach seiner Größe (wie in den Einstellungen)
        bool laying;
        readonly Label title;
        readonly Card cFolders, cMode, cExcl, cOpts, cSched, cEvt, cPro;
        readonly InputBox name, folderA, folderB, exFiles, exDirs, inFiles, inDirs, nameA, nameB, groupBox;
        // Für Profis
        readonly ChoiceBox cbConflict;
        readonly ToggleSwitch tNoDelA, tNoDelB, tScriptsChanged, tScriptAbort;
        readonly InputBox lockFile, scriptBefore, scriptAfter;
        readonly Label lNoDelA, lNoDelB, lWatchA, lWatchB;
        static readonly ConflictRule[] Rules = { ConflictRule.Fragen, ConflictRule.Neuer, ConflictRule.AGewinnt, ConflictRule.BGewinnt };
        readonly FlatButton btnSwap, browseA, browseB, btnCancel, btnSaveAnalyze, btnSave, credA, credB, groupPick;
        readonly DeviceCombo devA, devB;
        string userA, passA, userB, passB, certA, certB;
        readonly ModeCard mSync, mBackup, mMirror;
        readonly ToggleSwitch tDeletes, tRecycle, tHidden, tContent, tContentConflict, tActive, tDst, tRights, tVersions, tSubdirs;
        readonly InputBox firstMax;
        readonly InputBox minSize, maxSize;
        readonly Label lDeletesDesc;
        readonly ChoiceBox cbSchedule, cbInterval, cbEvtGap;
        readonly ToggleSwitch tEvtChanges;
        static readonly int[] EvtGaps = { 0, 15, 30, 60, 120, 240, 480, 720, 1440 };
        readonly Label lWhen, lTimes, lInterval, lSchedInfo;
        readonly Panel timesFrame;
        readonly ListBox lbTimes;
        readonly FlatButton btnTimeAdd, btnTimeEdit, btnTimeDel;
        readonly List<TimeSlot> times;
        readonly ToggleSwitch tCatchUp, tOffline, tAdmin;
        readonly Label lCatchUp, lCatchUpDesc, lOffline, lOfflineDesc;
        static readonly ScheduleKind[] SchedKinds = { ScheduleKind.Manuell, ScheduleKind.Uhrzeiten, ScheduleKind.Intervall, ScheduleKind.BeiAnmeldung };
        static readonly int[] Intervals = { 5, 10, 15, 30, 60, 120, 180, 240, 360, 480, 720 };
        // Ereignisse
        readonly ToggleSwitch tWatchA, tWatchB;
        readonly InputBox watchDelay, trigFile, availFolder, availHost, availDrive, availInterval, availDelay;
        int customInterval; // Intervall aus einer älteren bzw. von Hand geänderten Aufgabe, das nicht in der Liste steht

        public static readonly string[] DefaultExcludes = { "Thumbs.db", "desktop.ini", "~$*", "*.tmp" };

        public EditView(MainForm main, SyncJob job) : this(main, job, job == null) { }

        /// <summary>asNew: job ist nur eine Vorlage (z. B. aus dem Explorer) und wird als neue Aufgabe gespeichert.</summary>
        public EditView(MainForm main, SyncJob job, bool asNew) : base(main)
        {
            TrackChanges();
            isNew = asNew;
            original = asNew ? null : job;
            SyncJob j = job != null ? job : new SyncJob();
            if (job == null) j.ExcludeFiles.AddRange(DefaultExcludes);
            j.Upgrade();

            scroll = new ScrollPanel();
            scroll.Dock = DockStyle.Fill;
            scroll.AutoScroll = true;
            scroll.BackColor = Theme.Bg;
            scroll.HandleCreated += delegate { Theme.DarkScroll(scroll); };
            scroll.Resize += delegate { LayoutSections(); };
            scroll.HandleCreated += delegate { BeginInvoke(new Action(LayoutSections)); };
            content = new Panel();
            content.BackColor = Theme.Bg;
            content.Location = Point.Empty;
            scroll.Controls.Add(content);

            footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = Theme.P(68);
            footer.BackColor = Theme.Surface2;
            footer.Paint += delegate (object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
            };
            btnCancel = new FlatButton(Ui.Get(TextId.Cancel), null, BtnKind.Secondary);
            btnSaveAnalyze = new FlatButton(Ui.Get(TextId.SaveAnalyze), null, BtnKind.Secondary);
            btnSave = new FlatButton(Ui.Get(TextId.Save), Theme.GCheck, BtnKind.Primary);
            btnCancel.Click += delegate { DropChanges(); Main.ShowTasks(); }; // Abbrechen verwirft ohne Rückfrage
            btnSaveAnalyze.Click += delegate { SyncJob saved = Save(); if (saved != null) { RememberState(); Main.ShowAnalysis(saved, false); } };
            btnSave.Click += delegate { if (Save() != null) { RememberState(); Main.ShowTasks(); } };
            footer.Controls.AddRange(new Control[] { btnCancel, btnSaveAnalyze, btnSave });
            footer.Resize += delegate
            {
                // Globale Richtlinien: Ui.Get(TextId.Cancel) links, Ui.Get(TextId.Save) (primär) ganz rechts, 10 Abstand
                int y = (footer.Height - btnSave.Height) / 2, x = footer.Width - Theme.P(28) - btnSave.Width;
                btnSave.Location = new Point(x, y);
                x -= Theme.P(10) + btnSaveAnalyze.Width;
                btnSaveAnalyze.Location = new Point(x, y);
                x -= Theme.P(10) + btnCancel.Width;
                btnCancel.Location = new Point(x, y);
            };

            title = Ui.Label(isNew ? Ui.Get(TextId.NewJob) : Ui.Get(TextId.EditJob), Theme.H1, Theme.Text, Theme.Bg);
            content.Controls.Add(title);

            // --- Ordner ---
            cFolders = Section(Ui.Get(TextId.SecFolders));
            name = new InputBox(false, false);
            name.Text = j.Name;
            folderA = new InputBox(true, false);
            folderA.Text = j.FolderA;
            folderB = new InputBox(true, false);
            folderB.Text = j.FolderB;
            browseA = new FlatButton(Ui.Get(TextId.BrowseDots), Theme.GFolder, BtnKind.Secondary);
            browseB = new FlatButton(Ui.Get(TextId.BrowseDots), Theme.GFolder, BtnKind.Secondary);
            browseA.Click += delegate { Browse(folderA, Ui.Get(TextId.SelectX, SideTitle(true))); };
            browseB.Click += delegate { Browse(folderB, Ui.Get(TextId.SelectX, SideTitle(false))); };
            userA = j.UserA; passA = j.PassA; userB = j.UserB; passB = j.PassB; certA = j.CertA; certB = j.CertB;
            credA = new FlatButton(Ui.Get(TextId.SignIn), "\uE72E", BtnKind.Secondary);
            credB = new FlatButton(Ui.Get(TextId.SignIn), "\uE72E", BtnKind.Secondary);
            credA.Click += delegate { EditCredentials(true); };
            credB.Click += delegate { EditCredentials(false); };
            devA = new DeviceCombo();
            devB = new DeviceCombo();
            devA.Key = j.DeviceA;
            devB.Key = j.DeviceB;
            devA.AccessibleName = Ui.Get(TextId.DeviceFolderA);
            devB.AccessibleName = Ui.Get(TextId.DeviceFolderB);
            devA.PathForAuto = delegate { return folderA.Text; };
            devB.PathForAuto = delegate { return folderB.Text; };
            folderA.Box.TextChanged += delegate { devA.Invalidate(); };
            folderB.Box.TextChanged += delegate { devB.Invalidate(); };
            UpdateCredButtons();
            Label lName = FieldLabel(Ui.Get(TextId.JobName), name);
            // Gruppe: ordnet die Aufgabenliste (z. B. nach Rechner oder NAS); Vorschläge aus vorhandenen Gruppen
            groupBox = new InputBox(false, false);
            groupBox.Text = j.Group ?? "";
            groupBox.Cue = Ui.Get(TextId.CueNas);
            AutoCompleteStringCollection groups = new AutoCompleteStringCollection();
            groups.AddRange(Main.Jobs.Where(x => !string.IsNullOrWhiteSpace(x.Group)).Select(x => x.Group.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToArray());
            groupBox.Box.AutoCompleteCustomSource = groups;
            groupBox.Box.AutoCompleteSource = AutoCompleteSource.CustomSource;
            groupBox.Box.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            Label lGroup = FieldLabel(Ui.Get(TextId.GroupOptional), groupBox);
            // Pfeil rechts neben dem Feld: vorhandene Gruppen zum Auswählen (Eintippen bleibt möglich)
            groupPick = new FlatButton("", "\uE70D", BtnKind.Secondary);
            groupPick.AccessibleName = Ui.Get(TextId.PickExistingGroup);
            groupPick.Click += delegate { PickGroup(); };
            Label lA = FieldLabel(Ui.Get(TextId.FolderASource), folderA);
            Label lB = FieldLabel(Ui.Get(TextId.FolderBTarget), folderB);
            nameA = new InputBox(false, false);
            nameB = new InputBox(false, false);
            nameA.Text = j.NameA ?? "";
            nameB.Text = j.NameB ?? "";
            nameA.Cue = "z. B. PC";
            nameB.Cue = Ui.Get(TextId.CueNas);
            Label lNA = FieldLabel(Ui.Get(TextId.LabelForA), nameA);
            Label lNB = FieldLabel(Ui.Get(TextId.LabelForB), nameB);
            Label lNamesHint = Ui.WrapLabel(Ui.Get(TextId.NamesHint),
                Theme.Small, Theme.TextDim, Theme.Surface);
            nameA.Box.TextChanged += delegate { lA.Text = Ui.Get(TextId.FolderASource) + (nameA.Text.Trim().Length > 0 ? " · " + nameA.Text.Trim() : ""); };
            nameB.Box.TextChanged += delegate { lB.Text = Ui.Get(TextId.FolderBTarget) + (nameB.Text.Trim().Length > 0 ? " · " + nameB.Text.Trim() : ""); };
            if (nameA.Text.Trim().Length > 0) lA.Text += " · " + nameA.Text.Trim();
            if (nameB.Text.Trim().Length > 0) lB.Text += " · " + nameB.Text.Trim();
            Label pathHint = Ui.WrapLabel(Ui.Get(TextId.PathHint),
                Theme.Small, Theme.TextDim, Theme.Surface);
            // Quelle und Ziel tauschen (mit allem, was zu einer Seite gehört)
            btnSwap = new FlatButton(Ui.Get(TextId.SwapAB), "\uE8AB", BtnKind.Subtle);
            btnSwap.Height = Theme.P(26);
            btnSwap.FitWidth();
            btnSwap.Click += delegate { SwapForm(); };
            cFolders.Controls.Add(btnSwap);
            cFolders.Controls.AddRange(new Control[] { lName, name, lGroup, groupBox, groupPick, lA, devA, folderA, browseA, credA, lB, devB, folderB, browseB, credB, pathHint,
                lNA, nameA, lNB, nameB, lNamesHint });
            cFolders.Height = Theme.P(340);
            cFolders.Resize += delegate
            {
                int p = Theme.P(20), w = cFolders.Width - 2 * p, y = Theme.P(56), g = Theme.P(8);
                int gw = Math.Max(Theme.P(140), (w - Theme.P(16)) * 35 / 100), nw = w - gw - Theme.P(16);
                lName.Location = new Point(p, y);
                name.SetBounds(p, y + Theme.P(22), nw, name.Height);
                lGroup.Location = new Point(p + nw + Theme.P(16), y);
                int pw = groupBox.Height;
                groupBox.SetBounds(p + nw + Theme.P(16), y + Theme.P(22), gw - pw - Theme.P(6), groupBox.Height);
                groupPick.SetBounds(groupBox.Right + Theme.P(6), groupBox.Top, pw, groupBox.Height);
                y += Theme.P(74);
                RowLayout(lA, devA, folderA, browseA, credA, p, w, y, g);
                y += Theme.P(74);
                RowLayout(lB, devB, folderB, browseB, credB, p, w, y, g);
                btnSwap.Location = new Point(p + w - btnSwap.Width, y - Theme.P(6)); // endet über den Feldern darunter
                y += Theme.P(66);
                // Hinweis so hoch wie nötig (bei schmalem Fenster drei Zeilen), Karte wächst mit
                int hh = TextRenderer.MeasureText(pathHint.Text, pathHint.Font, new Size(Math.Max(10, w), 0),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Theme.P(4);
                pathHint.SetBounds(p, y, w, hh);
                y += hh + Theme.P(16);
                int half = (w - Theme.P(16)) / 2;
                lNA.Location = new Point(p, y);
                lNB.Location = new Point(p + half + Theme.P(16), y);
                nameA.SetBounds(p, y + Theme.P(22), half, nameA.Height);
                nameB.SetBounds(p + half + Theme.P(16), y + Theme.P(22), half, nameB.Height);
                y += Theme.P(22) + nameA.Height + Theme.P(6);
                int nh = TextRenderer.MeasureText(lNamesHint.Text, lNamesHint.Font, new Size(Math.Max(10, w), 0),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Theme.P(4);
                lNamesHint.SetBounds(p, y, w, nh);
                int need = y + nh + Theme.P(20);
                if (cFolders.Height != need) cFolders.Height = need;
            };

            // --- Richtung ---
            cMode = Section(Ui.Get(TextId.SecDirection));
            mSync = new ModeCard(Theme.GSwitch, Ui.Get(TextId.ModeSync), Ui.Get(TextId.ModeSyncDesc));
            mBackup = new ModeCard(Theme.GForward, Ui.Get(TextId.ModeBackup), Ui.Get(TextId.ModeBackupDesc));
            mMirror = new ModeCard(Theme.GForward, Ui.Get(TextId.ModeMirror), Ui.Get(TextId.ModeMirrorDesc));
            mSync.Checked = j.Mode == SyncMode.Abgleichen;
            mBackup.Checked = j.Mode == SyncMode.Sichern;
            mMirror.Checked = j.Mode == SyncMode.Spiegeln;
            foreach (ModeCard m in new ModeCard[] { mSync, mBackup, mMirror })
            {
                m.CheckedChanged += delegate { UpdateModeDependent(); };
                cMode.Controls.Add(m);
            }
            cMode.Height = Theme.P(200);
            cMode.Resize += delegate { LayoutModeCards(); };

            // --- Filter (Negativ- und Positivliste wie bei Easy2Sync) ---
            cExcl = Section(Ui.Get(TextId.SecFilter));
            Label hint = Ui.WrapLabel(Ui.Get(TextId.FilterHint), Theme.Small, Theme.TextDim, Theme.Surface);
            Label hEx = Ui.Label(Ui.Get(TextId.ExcludeList), Theme.Bold, Theme.Text, Theme.Surface);
            Label hIn = Ui.Label(Ui.Get(TextId.IncludeList), Theme.Bold, Theme.Text, Theme.Surface);
            Label hInHint = Ui.WrapLabel(Ui.Get(TextId.IncludeHint),
                Theme.Small, Theme.TextDim, Theme.Surface);
            Label lExF = Ui.Label(Ui.Get(TextId.FilesNamed), Theme.Small, Theme.TextDim, Theme.Surface);
            Label lExD = Ui.Label(Ui.Get(TextId.FoldersNamed), Theme.Small, Theme.TextDim, Theme.Surface);
            Label lInF = Ui.Label(Ui.Get(TextId.FilesNamed), Theme.Small, Theme.TextDim, Theme.Surface);
            Label lInD = Ui.Label(Ui.Get(TextId.FoldersNamed), Theme.Small, Theme.TextDim, Theme.Surface);
            exFiles = ListBox_(j.ExcludeFiles, Ui.Get(TextId.ExFiles));
            exDirs = ListBox_(j.ExcludeDirs, Ui.Get(TextId.ExDirs));
            inFiles = ListBox_(j.IncludeFiles, Ui.Get(TextId.InFiles));
            inDirs = ListBox_(j.IncludeDirs, Ui.Get(TextId.InDirs));
            FlatButton[] picks =
            {
                PickButton(exFiles, false, Ui.Get(TextId.ExFiles)), PickButton(exDirs, true, Ui.Get(TextId.ExDirs)),
                PickButton(inFiles, false, Ui.Get(TextId.InFiles)), PickButton(inDirs, true, Ui.Get(TextId.InDirs))
            };
            Label hSize = Ui.Label(Ui.Get(TextId.FileSize), Theme.Bold, Theme.Text, Theme.Surface);
            Label lMin = Ui.Label(Ui.Get(TextId.SkipSmaller), Theme.Small, Theme.TextDim, Theme.Surface);
            Label lMax = Ui.Label(Ui.Get(TextId.OrLarger), Theme.Small, Theme.TextDim, Theme.Surface);
            minSize = new InputBox(false, false);
            maxSize = new InputBox(false, false);
            minSize.Box.AccessibleName = Ui.Get(TextId.SkipSmaller);
            maxSize.Box.AccessibleName = Ui.Get(TextId.SkipLarger);
            minSize.Text = j.MinSize > 0 ? Fmt.SizeInput(j.MinSize) : "";
            maxSize.Text = j.MaxSize > 0 ? Fmt.SizeInput(j.MaxSize) : "";
            Label lSizeHint = Ui.Label(Ui.Get(TextId.SizeHint), Theme.Small, Theme.TextDim, Theme.Surface);
            cExcl.Controls.AddRange(new Control[] { hint, hEx, lExF, lExD, exFiles, exDirs, hIn, hInHint, lInF, lInD, inFiles, inDirs,
                hSize, lMin, lMax, minSize, maxSize, lSizeHint });
            cExcl.Controls.AddRange(picks);
            cExcl.Height = Theme.P(52 + 40 + 2 * (28 + 22 + 110 + 12) + 28 + 16 + 26 + 22 + 36 + 26 + 8);
            cExcl.Resize += delegate
            {
                int p = Theme.P(20), w = cExcl.Width - 2 * p, g = Theme.P(12), half = (w - g) / 2;
                int y = Theme.P(52);
                hint.SetBounds(p, y, w, Theme.P(36));
                y += Theme.P(40);
                hEx.Location = new Point(p, y);
                y += Theme.P(28);
                lExF.Location = new Point(p, y);
                lExD.Location = new Point(p + half + g, y);
                y += Theme.P(22);
                exFiles.SetBounds(p, y, half, exFiles.Height);
                exDirs.SetBounds(p + half + g, y, w - half - g, exDirs.Height);
                y += exFiles.Height + Theme.P(16);
                hIn.Location = new Point(p, y);
                y += Theme.P(26);
                hInHint.SetBounds(p, y, w, Theme.P(20));
                y += Theme.P(26);
                lInF.Location = new Point(p, y);
                lInD.Location = new Point(p + half + g, y);
                y += Theme.P(22);
                inFiles.SetBounds(p, y, half, inFiles.Height);
                inDirs.SetBounds(p + half + g, y, w - half - g, inDirs.Height);
                y += inFiles.Height + Theme.P(16);
                // Knopf "…" rechts über jeder Liste (wie bei Easy2Sync): Namen oder Pfade aus Ordner A/B auswählen
                InputBox[] boxes = { exFiles, exDirs, inFiles, inDirs };
                for (int i = 0; i < 4; i++)
                    picks[i].Location = new Point(boxes[i].Right - picks[i].Width, boxes[i].Top - picks[i].Height - Theme.P(2));
                hSize.Location = new Point(p, y);
                y += Theme.P(28);
                lMin.Location = new Point(p, y);
                lMax.Location = new Point(p + half + g, y);
                y += Theme.P(22);
                minSize.SetBounds(p, y, Math.Min(half, Theme.P(200)), minSize.Height);
                maxSize.SetBounds(p + half + g, y, Math.Min(w - half - g, Theme.P(200)), maxSize.Height);
                y += minSize.Height + Theme.P(6);
                lSizeHint.Location = new Point(p, y);
            };

            // --- Optionen ---
            cOpts = Section(Ui.Get(TextId.SecOptions));
            tDeletes = new ToggleSwitch();
            tRecycle = new ToggleSwitch();
            tHidden = new ToggleSwitch();
            tContent = new ToggleSwitch();
            tActive = new ToggleSwitch();
            tActive.Checked = !j.Disabled;
            tDeletes.Checked = j.PropagateDeletes;
            tRecycle.Checked = j.UseRecycleBin;
            tHidden.Checked = j.IncludeHidden;
            tContent.Checked = j.CompareContent;
            tContentConflict = new ToggleSwitch();
            tContentConflict.Checked = j.CompareOnConflict;
            tDst = new ToggleSwitch();
            tRights = new ToggleSwitch();
            tVersions = new ToggleSwitch();
            tDst.Checked = j.IgnoreDstOffset;
            tRights.Checked = j.CopyRights;
            tVersions.Checked = j.KeepVersions;
            tSubdirs = new ToggleSwitch();
            tSubdirs.Checked = j.IncludeSubdirs;
            lDeletesDesc = null;
            // Grenze für den Inhaltsvergleich beim ersten Lauf: Eingabefeld mit „MB“ statt Schalter
            firstMax = NumberBox(j.FirstCompareMaxMb, Ui.Get(TextId.OptFirstCompareMax));
            firstMax.Width = Theme.P(80);
            Label lMb = Ui.Label("MB", Theme.Body, Theme.TextDim, Theme.Surface);
            Panel firstMaxRow = new Panel();
            firstMaxRow.BackColor = Theme.Surface;
            firstMaxRow.Controls.Add(firstMax);
            firstMaxRow.Controls.Add(lMb);
            firstMax.Location = new Point(0, 0);
            Size mb = lMb.PreferredSize;
            lMb.Location = new Point(firstMax.Right + Theme.P(8), Math.Max(0, (firstMax.Height - mb.Height) / 2));
            firstMaxRow.Size = new Size(lMb.Left + mb.Width, Math.Max(firstMax.Height, mb.Height));
            const int Rows = 11, RowH = 74;
            Label[] rowsTitle = new Label[Rows];
            Label[] rowsDesc = new Label[Rows];
            Control[] toggles = { tActive, tSubdirs, tDeletes, tRecycle, tVersions, tHidden, tContent, tContentConflict, firstMaxRow, tDst, tRights };
            string[] titles = { Ui.Get(TextId.OptActive), Ui.Get(TextId.OptSubdirs), Ui.Get(TextId.OptDeletes), Ui.Get(TextId.OptRecycle), Ui.Get(TextId.OptVersions), Ui.Get(TextId.OptHidden),
                Ui.Get(TextId.OptContent), Ui.Get(TextId.OptContentConflict), Ui.Get(TextId.OptFirstCompareMax), Ui.Get(TextId.OptDst), Ui.Get(TextId.OptRights) };
            string[] descs =
            {
                Ui.Get(TextId.DescActive),
                Ui.Get(TextId.DescSubdirs),
                Ui.Get(TextId.DescDeletes),
                Ui.Get(TextId.DescRecycle),
                Ui.Get(TextId.DescVersions, Engine.VersionsDir),
                Ui.Get(TextId.DescHidden),
                Ui.Get(TextId.DescContent),
                Ui.Get(TextId.DescContentConflict),
                Ui.Get(TextId.DescFirstCompareMax),
                Ui.Get(TextId.DescDst),
                Ui.Get(TextId.DescRights)
            };
            for (int i = 0; i < Rows; i++)
            {
                rowsTitle[i] = Ui.Label(titles[i], Theme.Body, Theme.Text, Theme.Surface);
                rowsDesc[i] = Ui.WrapLabel(descs[i], Theme.Small, Theme.TextDim, Theme.Surface);
                if (toggles[i] is ToggleSwitch) toggles[i].AccessibleName = titles[i];
                cOpts.Controls.Add(rowsTitle[i]);
                cOpts.Controls.Add(rowsDesc[i]);
                cOpts.Controls.Add(toggles[i]);
                Label lt = rowsTitle[i];
                ToggleSwitch tg = toggles[i] as ToggleSwitch;
                if (tg != null) lt.Click += delegate { if (tg.Enabled) tg.Checked = !tg.Checked; };
                else lt.Click += delegate { firstMax.Box.Focus(); };
            }
            lDeletesDesc = rowsDesc[2];
            // „immer vergleichen“ deckt Konflikte schon mit ab
            tContentConflict.Enabled = !tContent.Checked;
            tContent.CheckedChanged += delegate { tContentConflict.Enabled = !tContent.Checked; };
            cOpts.Height = Theme.P(56 + Rows * RowH + 8);
            cOpts.Paint += delegate (object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Border))
                    for (int i = 1; i < Rows; i++)
                    {
                        int y = Theme.P(52) + i * Theme.P(RowH);
                        e.Graphics.DrawLine(p, Theme.P(20), y, cOpts.Width - Theme.P(20), y);
                    }
            };
            cOpts.Resize += delegate
            {
                int p = Theme.P(20);
                for (int i = 0; i < Rows; i++)
                {
                    int y = Theme.P(52) + i * Theme.P(RowH);
                    toggles[i].Location = new Point(cOpts.Width - p - toggles[i].Width, y + (Theme.P(RowH) - toggles[i].Height) / 2);
                    int tw = toggles[i].Left - p - Theme.P(12);
                    // Beschreibung hat Platz für zwei Zeilen (vorher wurde die zweite Zeile abgeschnitten)
                    rowsTitle[i].Location = new Point(p, y + Theme.P(8));
                    rowsDesc[i].SetBounds(p, y + Theme.P(28), Math.Max(10, tw), Theme.Small.Height * 2 + Theme.P(2));
                }
                cOpts.Invalidate();
            };

            // --- Zeitplan (Windows-Aufgabenplanung bzw. Autostart, läuft auch ohne geöffnetes Programm) ---
            cSched = Section(Ui.Get(TextId.SecSchedule));
            lWhen = Ui.Label(Ui.Get(TextId.RunAutomatically), Theme.Body, Theme.Text, Theme.Surface);
            cbSchedule = Ui.Combo();
            cbSchedule.Items.AddRange(new object[] { Ui.Get(TextId.SchedManual), Ui.Get(TextId.SchedTimes), Ui.Get(TextId.SchedInterval), Ui.Get(TextId.SchedLogon) });
            cbSchedule.SelectedIndex = Math.Max(0, Array.IndexOf(SchedKinds, j.Schedule));
            cbSchedule.AccessibleName = Ui.Get(TextId.RunAutomatically);
            cbSchedule.SelectedIndexChanged += delegate
            {
                // erste Uhrzeit gleich vorschlagen
                if (SelectedKind == ScheduleKind.Uhrzeiten && times.Count == 0) { times.Add(new TimeSlot(127, "22:00")); FillTimes(0); }
                UpdateModeDependent();
            };

            times = (j.Times ?? new List<TimeSlot>()).Select(t => new TimeSlot(t.Days, t.At)).ToList();
            lTimes = Ui.Label(Ui.Get(TextId.Times), Theme.Body, Theme.Text, Theme.Surface);
            timesFrame = new Panel();
            timesFrame.BackColor = Theme.Surface;
            timesFrame.Paint += delegate (object o, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, timesFrame.Width - 1, timesFrame.Height - 1);
                Theme.FillRound(e.Graphics, r, Theme.P(5), Theme.Input);
                Theme.DrawRound(e.Graphics, r, Theme.P(5), Theme.ControlBorder, 1f);
            };
            lbTimes = new ListBox();
            lbTimes.BorderStyle = BorderStyle.None;
            lbTimes.BackColor = Theme.Input;
            lbTimes.ForeColor = Theme.Text;
            lbTimes.Font = Theme.Body;
            lbTimes.IntegralHeight = false;
            lbTimes.DrawMode = DrawMode.OwnerDrawFixed;
            lbTimes.ItemHeight = Theme.P(24);
            lbTimes.AccessibleName = Ui.Get(TextId.Times);
            lbTimes.DrawItem += delegate (object o, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool sel = (e.State & DrawItemState.Selected) != 0;
                using (SolidBrush b = new SolidBrush(sel ? Theme.AccentSoft : Theme.Input)) e.Graphics.FillRectangle(b, e.Bounds);
                Theme.DrawText(e.Graphics, lbTimes.Items[e.Index].ToString(), Theme.Body,
                    new Rectangle(e.Bounds.X + Theme.P(6), e.Bounds.Y, e.Bounds.Width - Theme.P(6), e.Bounds.Height),
                    sel ? Theme.AccentSoftText : Theme.Text, TextFormatFlags.Left);
            };
            lbTimes.HandleCreated += delegate { Theme.DarkScroll(lbTimes); };
            lbTimes.SelectedIndexChanged += delegate { UpdateTimeButtons(); };
            lbTimes.DoubleClick += delegate { EditTime(); };
            lbTimes.KeyDown += delegate (object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Delete) { DeleteTime(); e.Handled = true; }
                else if (e.KeyCode == Keys.Enter) { EditTime(); e.Handled = true; }
            };
            timesFrame.Controls.Add(lbTimes);
            timesFrame.Resize += delegate { lbTimes.SetBounds(Theme.P(4), Theme.P(4), timesFrame.Width - Theme.P(8), timesFrame.Height - Theme.P(8)); };
            btnTimeAdd = new FlatButton(Ui.Get(TextId.AddDots), null, BtnKind.Secondary);
            btnTimeEdit = new FlatButton(Ui.Get(TextId.EditDots), null, BtnKind.Secondary);
            btnTimeDel = new FlatButton(Ui.Get(TextId.Delete), null, BtnKind.Secondary);
            btnTimeAdd.Click += delegate { AddTime(); };
            btnTimeEdit.Click += delegate { EditTime(); };
            btnTimeDel.Click += delegate { DeleteTime(); };
            FillTimes(-1);

            lInterval = Ui.Label(Ui.Get(TextId.Interval), Theme.Body, Theme.Text, Theme.Surface);
            cbInterval = Ui.Combo();
            cbInterval.AccessibleName = Ui.Get(TextId.Interval);
            foreach (int m in Intervals) cbInterval.Items.Add(SyncJob.IntervalText(m));
            int iv = Array.IndexOf(Intervals, j.IntervalMinutes);
            if (iv < 0) { cbInterval.Items.Add(SyncJob.IntervalText(j.IntervalMinutes)); iv = cbInterval.Items.Count - 1; }
            cbInterval.SelectedIndex = iv;
            customInterval = Array.IndexOf(Intervals, j.IntervalMinutes) < 0 ? j.IntervalMinutes : 0;

            tCatchUp = new ToggleSwitch();
            tCatchUp.Checked = j.CatchUp;
            tCatchUp.AccessibleName = Ui.Get(TextId.CatchUp);
            lCatchUp = Ui.Label(Ui.Get(TextId.CatchUp), Theme.Body, Theme.Text, Theme.Surface);
            lCatchUpDesc = Ui.WrapLabel(Ui.Get(TextId.CatchUpDesc), Theme.Small, Theme.TextDim, Theme.Surface);
            tOffline = new ToggleSwitch();
            tOffline.Checked = j.SkipOffline;
            tOffline.AccessibleName = Ui.Get(TextId.OfflineSkip);
            lOffline = Ui.Label(Ui.Get(TextId.OfflineSkip), Theme.Body, Theme.Text, Theme.Surface);
            lOfflineDesc = Ui.WrapLabel(Ui.Get(TextId.OfflineSkipDesc), Theme.Small, Theme.TextDim, Theme.Surface);
            lCatchUp.Click += delegate { tCatchUp.Checked = !tCatchUp.Checked; };
            lOffline.Click += delegate { tOffline.Checked = !tOffline.Checked; };
            lSchedInfo = Ui.WrapLabel(Ui.Get(TextId.SchedInfo), Theme.Small, Theme.TextDim, Theme.Surface);
            cSched.Controls.AddRange(new Control[] { lWhen, cbSchedule, lTimes, timesFrame, btnTimeAdd, btnTimeEdit, btnTimeDel,
                lInterval, cbInterval, tCatchUp, lCatchUp, lCatchUpDesc, tOffline, lOffline, lOfflineDesc, lSchedInfo });
            cSched.Resize += delegate { LayoutSched(); };

            // --- Bei Ereignissen starten (nur solange Sync Pilot läuft, auch im Infobereich) ---
            cEvt = Section(Ui.Get(TextId.SecEvents));
            Label lEvtHint = Ui.WrapLabel(Ui.Get(TextId.EventsHint), Theme.Small, Theme.TextDim, Theme.Surface);
            Label lGap = Ui.Label(Ui.Get(TextId.AtMostEvery), Theme.Body, Theme.Text, Theme.Surface);
            cbEvtGap = Ui.Combo();
            cbEvtGap.AccessibleName = Ui.Get(TextId.EventsAtMostEvery);
            foreach (int m in EvtGaps) cbEvtGap.Items.Add(SyncJob.GapText(m));
            int gi = Array.IndexOf(EvtGaps, j.EventMinGap);
            if (gi < 0) { cbEvtGap.Items.Add(SyncJob.GapText(j.EventMinGap)); gi = cbEvtGap.Items.Count - 1; }
            cbEvtGap.SelectedIndex = gi;
            Label lGapHint = Ui.WrapLabel(Ui.Get(TextId.GapHint),
                Theme.Small, Theme.TextDim, Theme.Surface);
            tEvtChanges = new ToggleSwitch();
            tEvtChanges.Checked = j.EventOnlyChanges;
            tEvtChanges.AccessibleName = Ui.Get(TextId.OnlyIfChanged);
            Label lEvtChanges = Ui.Label(Ui.Get(TextId.OnlyIfChanged), Theme.Body, Theme.Text, Theme.Surface);
            lEvtChanges.Click += delegate { tEvtChanges.Checked = !tEvtChanges.Checked; };
            Label lEvtChangesDesc = Ui.WrapLabel(Ui.Get(TextId.OnlyIfChangedDesc),
                Theme.Small, Theme.TextDim, Theme.Surface);
            Label hWatch = Ui.Label(Ui.Get(TextId.ChangesInFolder), Theme.Bold, Theme.Text, Theme.Surface);
            tWatchA = new ToggleSwitch();
            tWatchB = new ToggleSwitch();
            tWatchA.Checked = j.WatchA;
            tWatchB.Checked = j.WatchB;
            tWatchA.AccessibleName = Ui.Get(TextId.WatchFolderA);
            tWatchB.AccessibleName = Ui.Get(TextId.WatchFolderB);
            lWatchA = Ui.Label(Ui.Get(TextId.WatchFolderA), Theme.Body, Theme.Text, Theme.Surface);
            lWatchB = Ui.Label(Ui.Get(TextId.WatchFolderB), Theme.Body, Theme.Text, Theme.Surface);
            lWatchA.Click += delegate { if (tWatchA.Enabled) tWatchA.Checked = !tWatchA.Checked; };
            lWatchB.Click += delegate { if (tWatchB.Enabled) tWatchB.Checked = !tWatchB.Checked; };
            Label lDelay = Ui.Label(Ui.Get(TextId.StartAfter), Theme.Body, Theme.Text, Theme.Surface);
            watchDelay = NumberBox(j.WatchDelay, Ui.Get(TextId.StartAfterSeconds));
            Label lDelayUnit = Ui.Label(Ui.Get(TextId.SecondsNoChange), Theme.Small, Theme.TextDim, Theme.Surface);
            Label lWatchHint = Ui.WrapLabel(Ui.Get(TextId.WatchHint),
                Theme.Small, Theme.TextDim, Theme.Surface);

            Label hFile = Ui.Label(Ui.Get(TextId.TriggerFile), Theme.Bold, Theme.Text, Theme.Surface);
            Label lFileHint = Ui.WrapLabel(Ui.Get(TextId.TriggerFileHint),
                Theme.Small, Theme.TextDim, Theme.Surface);
            trigFile = new InputBox(true, false);
            trigFile.Text = j.TriggerFile ?? "";
            trigFile.Box.AccessibleName = Ui.Get(TextId.TriggerFile);
            trigFile.Cue = Ui.Get(TextId.CueTriggerFile);
            FlatButton btnFile = SmallBrowse(Ui.Get(TextId.PickTriggerFile));
            btnFile.Click += delegate
            {
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.Title = Ui.Get(TextId.TriggerFileTitle);
                    d.OverwritePrompt = false;
                    d.CheckFileExists = false;
                    d.CheckPathExists = true;
                    d.Filter = Ui.Get(TextId.AllFilesFilter);
                    d.FileName = trigFile.Text.Trim().Length > 0 ? Path.GetFileName(trigFile.Text.Trim()) : "sync-starten.txt";
                    try { string dir = Path.GetDirectoryName(Paths.TryResolve(trigFile.Text.Trim())); if (Directory.Exists(dir)) d.InitialDirectory = dir; } catch { }
                    if (d.ShowDialog(this) == DialogResult.OK) trigFile.Text = d.FileName;
                }
            };

            Label hAvail = Ui.Label(Ui.Get(TextId.WhenAvailable), Theme.Bold, Theme.Text, Theme.Surface);
            Label lAvailHint = Ui.WrapLabel(Ui.Get(TextId.AvailHint),
                Theme.Small, Theme.TextDim, Theme.Surface);
            Label lAvF = Ui.Label(Ui.Get(TextId.FolderWord), Theme.Body, Theme.Text, Theme.Surface);
            Label lAvH = Ui.Label(Ui.Get(TextId.ComputerIp), Theme.Body, Theme.Text, Theme.Surface);
            Label lAvD = Ui.Label(Ui.Get(TextId.DriveName), Theme.Body, Theme.Text, Theme.Surface);
            availFolder = new InputBox(true, false);
            availFolder.Text = j.AvailFolder ?? "";
            availFolder.Box.AccessibleName = Ui.Get(TextId.AvailFolder);
            availFolder.Cue = Ui.Get(TextId.CueAvailFolder);
            availHost = new InputBox(false, false);
            availHost.Text = j.AvailHost ?? "";
            availHost.Box.AccessibleName = Ui.Get(TextId.AvailHost);
            availHost.Cue = Ui.Get(TextId.CueAvailHost);
            availDrive = new InputBox(false, false);
            availDrive.Text = j.AvailDrive ?? "";
            availDrive.Box.AccessibleName = Ui.Get(TextId.AvailDrive);
            availDrive.Cue = Ui.Get(TextId.CueAvailDrive);
            FlatButton btnAvF = SmallBrowse(Ui.Get(TextId.PickFolder));
            btnAvF.Click += delegate
            {
                string avStart = Paths.TryResolve(availFolder.Text.Trim());
                string avPicked = FolderPicker.Pick(this, Ui.Get(TextId.AvailFolderPick), Directory.Exists(avStart) ? avStart : null);
                if (avPicked != null) availFolder.Text = avPicked;
            };
            FlatButton btnAvD = SmallBrowse(Ui.Get(TextId.PickDrive));
            btnAvD.Click += delegate { PickDrive(btnAvD); };
            Label lCheck = Ui.Label(Ui.Get(TextId.CheckEvery), Theme.Body, Theme.Text, Theme.Surface);
            availInterval = NumberBox(j.AvailInterval, Ui.Get(TextId.CheckEverySeconds));
            Label lCheckUnit = Ui.Label(Ui.Get(TextId.Seconds), Theme.Small, Theme.TextDim, Theme.Surface);
            Label lWait = Ui.Label(Ui.Get(TextId.ThenWait), Theme.Body, Theme.Text, Theme.Surface);
            availDelay = NumberBox(j.AvailDelay, Ui.Get(TextId.WaitSeconds));
            Label lWaitUnit = Ui.Label(Ui.Get(TextId.SecondsToStart), Theme.Small, Theme.TextDim, Theme.Surface);

            cEvt.Controls.AddRange(new Control[] { lEvtHint, lGap, cbEvtGap, lGapHint, tEvtChanges, lEvtChanges, lEvtChangesDesc, hWatch, tWatchA, lWatchA, tWatchB, lWatchB, lDelay, watchDelay, lDelayUnit, lWatchHint,
                hFile, lFileHint, trigFile, btnFile, hAvail, lAvailHint, lAvF, availFolder, btnAvF, lAvH, availHost, lAvD, availDrive, btnAvD,
                lCheck, availInterval, lCheckUnit, lWait, availDelay, lWaitUnit });
            cEvt.Height = Theme.P(700);
            cEvt.Resize += delegate
            {
                int p = Theme.P(20), w = cEvt.Width - 2 * p, lw = Theme.P(120), g = Theme.P(8);
                int y = Theme.P(52);
                lEvtHint.SetBounds(p, y, w, Theme.P(22));
                y += Theme.P(30);
                lGap.Location = new Point(p, y + Theme.P(8));
                cbEvtGap.SetBounds(p + lw, y, Math.Min(Theme.P(200), w - lw), cbEvtGap.Height);
                y += Math.Max(Theme.P(36), cbEvtGap.Height) + Theme.P(4);
                lGapHint.SetBounds(p, y, w, Theme.P(36));
                y += Theme.P(40);
                tEvtChanges.Location = new Point(p + w - tEvtChanges.Width, y + (Theme.P(36) - tEvtChanges.Height) / 2);
                lEvtChanges.Location = new Point(p, y + Theme.P(8));
                y += Theme.P(36);
                lEvtChangesDesc.SetBounds(p, y, w - tEvtChanges.Width - g, Theme.P(36));
                y += Theme.P(40 + 12);
                hWatch.Location = new Point(p, y);
                y += Theme.P(30);
                foreach (object[] row in new object[][] { new object[] { lWatchA, tWatchA }, new object[] { lWatchB, tWatchB } })
                {
                    ToggleSwitch tg = (ToggleSwitch)row[1];
                    tg.Location = new Point(p + w - tg.Width, y + (Theme.P(36) - tg.Height) / 2);
                    ((Label)row[0]).Location = new Point(p, y + Theme.P(8));
                    y += Theme.P(36);
                }
                lDelay.Location = new Point(p, y + Theme.P(8));
                watchDelay.SetBounds(p + lw, y, Theme.P(90), watchDelay.Height);
                lDelayUnit.Location = new Point(watchDelay.Right + g, y + Theme.P(10));
                y += Theme.P(44);
                lWatchHint.SetBounds(p, y, w, Theme.P(36));
                y += Theme.P(40 + 16);
                hFile.Location = new Point(p, y);
                y += Theme.P(30);
                lFileHint.SetBounds(p, y, w, Theme.P(36));
                y += Theme.P(40);
                btnFile.Location = new Point(p + w - btnFile.Width, y + (trigFile.Height - btnFile.Height) / 2);
                trigFile.SetBounds(p, y, btnFile.Left - g - p, trigFile.Height);
                y += Theme.P(44 + 16);
                hAvail.Location = new Point(p, y);
                y += Theme.P(30);
                lAvailHint.SetBounds(p, y, w, Theme.P(36));
                y += Theme.P(40);
                foreach (object[] row in new object[][] { new object[] { lAvF, availFolder, btnAvF }, new object[] { lAvH, availHost, null },
                    new object[] { lAvD, availDrive, btnAvD } })
                {
                    InputBox box = (InputBox)row[1];
                    FlatButton b = row[2] as FlatButton;
                    ((Label)row[0]).Location = new Point(p, y + Theme.P(8));
                    int right = p + w;
                    if (b != null) { b.Location = new Point(right - b.Width, y + (box.Height - b.Height) / 2); right = b.Left - g; }
                    else right -= Theme.P(36) + g;
                    box.SetBounds(p + lw, y, Math.Max(Theme.P(60), right - p - lw), box.Height);
                    y += Theme.P(44);
                }
                // je eine Zeile: "Prüfen alle [10] Sekunden", "Dann warten [10] Sekunden bis zum Start"
                lCheck.Location = new Point(p, y + Theme.P(8));
                availInterval.SetBounds(p + lw, y, Theme.P(90), availInterval.Height);
                lCheckUnit.Location = new Point(availInterval.Right + g, y + Theme.P(10));
                y += Theme.P(44);
                lWait.Location = new Point(p, y + Theme.P(8));
                availDelay.SetBounds(p + lw, y, Theme.P(90), availDelay.Height);
                lWaitUnit.Location = new Point(availDelay.Right + g, y + Theme.P(10));
                y += Theme.P(44 + 8);
                if (cEvt.Height != y) { cEvt.Height = y; LayoutSections(); }
            };
            folderA.Box.TextChanged += delegate { UpdateWatchEnabled(); };
            folderB.Box.TextChanged += delegate { UpdateWatchEnabled(); };
            UpdateWatchEnabled();

            // --- Für Profis: Konflikte, nie löschen, Sperrdatei, Skripte ---
            cPro = Section(Ui.Get(TextId.SecPro));
            Label hConf = Ui.Label(Ui.Get(TextId.ChangedBothSides), Theme.Bold, Theme.Text, Theme.Surface);
            Label lConfHint = Ui.WrapLabel(Ui.Get(TextId.ConflictRuleHint),
                Theme.Small, Theme.TextDim, Theme.Surface);
            cbConflict = Ui.Combo();
            cbConflict.Items.AddRange(new object[] { Ui.Get(TextId.ConflictAsk), Ui.Get(TextId.NewerWins), Ui.Get(TextId.XWins, "A"), Ui.Get(TextId.XWins, "B") });
            cbConflict.SelectedIndex = Math.Max(0, Array.IndexOf(Rules, j.Conflicts));
            cbConflict.AccessibleName = Ui.Get(TextId.ChangedBothSides);

            Label hNoDel = Ui.Label(Ui.Get(TextId.NeverDelete), Theme.Bold, Theme.Text, Theme.Surface);
            tNoDelA = new ToggleSwitch();
            tNoDelB = new ToggleSwitch();
            tNoDelA.Checked = j.NeverDeleteA;
            tNoDelB.Checked = j.NeverDeleteB;
            lNoDelA = Ui.Label(Ui.Get(TextId.NeverDeleteIn, "A"), Theme.Body, Theme.Text, Theme.Surface);
            lNoDelB = Ui.Label(Ui.Get(TextId.NeverDeleteIn, "B"), Theme.Body, Theme.Text, Theme.Surface);
            tNoDelA.AccessibleName = lNoDelA.Text;
            tNoDelB.AccessibleName = lNoDelB.Text;
            lNoDelA.Click += delegate { tNoDelA.Checked = !tNoDelA.Checked; };
            lNoDelB.Click += delegate { tNoDelB.Checked = !tNoDelB.Checked; };

            Label hLock = Ui.Label(Ui.Get(TextId.LockFile), Theme.Bold, Theme.Text, Theme.Surface);
            Label lLockHint = Ui.WrapLabel(Ui.Get(TextId.LockHint, LockFiles.StaleHours),
                Theme.Small, Theme.TextDim, Theme.Surface);
            lockFile = new InputBox(true, false);
            lockFile.Text = j.LockFile ?? "";
            lockFile.Box.AccessibleName = Ui.Get(TextId.LockFile);
            lockFile.Cue = Ui.Get(TextId.CueLockFile);
            FlatButton btnLock = SmallBrowse(Ui.Get(TextId.PickLockFile));
            btnLock.Click += delegate { PickFile(lockFile, Ui.Get(TextId.LockFileTitle), "Sync " + name.Text.Trim() + ".ini", false); };

            Label hScript = Ui.Label(Ui.Get(TextId.ScriptsTitle), Theme.Bold, Theme.Text, Theme.Surface);
            Label lScriptHint = Ui.WrapLabel(Ui.Get(TextId.ScriptHint),
                Theme.Small, Theme.TextDim, Theme.Surface);
            Label lBefore = Ui.Label(Ui.Get(TextId.Before), Theme.Body, Theme.Text, Theme.Surface);
            Label lAfter = Ui.Label(Ui.Get(TextId.After), Theme.Body, Theme.Text, Theme.Surface);
            scriptBefore = new InputBox(true, false);
            scriptAfter = new InputBox(true, false);
            scriptBefore.Text = j.ScriptBefore ?? "";
            scriptAfter.Text = j.ScriptAfter ?? "";
            scriptBefore.Box.AccessibleName = Ui.Get(TextId.ScriptBefore);
            scriptAfter.Box.AccessibleName = Ui.Get(TextId.ScriptAfter);
            scriptBefore.Cue = Ui.Get(TextId.CueScriptBefore);
            scriptAfter.Cue = Ui.Get(TextId.CueScriptAfter);
            FlatButton btnBefore = SmallBrowse(Ui.Get(TextId.PickScriptBefore));
            FlatButton btnAfter = SmallBrowse(Ui.Get(TextId.PickScriptAfter));
            btnBefore.Click += delegate { PickFile(scriptBefore, Ui.Get(TextId.ScriptBeforeTitle), null, true); };
            btnAfter.Click += delegate { PickFile(scriptAfter, Ui.Get(TextId.ScriptAfterTitle), null, true); };
            tScriptsChanged = new ToggleSwitch();
            tScriptAbort = new ToggleSwitch();
            tAdmin = new ToggleSwitch();
            tAdmin.Checked = j.RunAsAdmin;
            Label lAdmin = Ui.Label(Ui.Get(TextId.RunAsAdmin), Theme.Body, Theme.Text, Theme.Surface);
            tAdmin.AccessibleName = lAdmin.Text;
            lAdmin.Click += delegate { tAdmin.Checked = !tAdmin.Checked; };
            tScriptsChanged.Checked = j.ScriptsOnlyWithChanges;
            tScriptAbort.Checked = j.ScriptAbortOnError;
            Label lScriptsChanged = Ui.Label(Ui.Get(TextId.ScriptsOnlyChanges), Theme.Body, Theme.Text, Theme.Surface);
            Label lScriptAbort = Ui.Label(Ui.Get(TextId.ScriptAbort), Theme.Body, Theme.Text, Theme.Surface);
            tScriptsChanged.AccessibleName = lScriptsChanged.Text;
            tScriptAbort.AccessibleName = lScriptAbort.Text;
            lScriptsChanged.Click += delegate { tScriptsChanged.Checked = !tScriptsChanged.Checked; };
            lScriptAbort.Click += delegate { tScriptAbort.Checked = !tScriptAbort.Checked; };
            Label lAfterHint = Ui.WrapLabel(Ui.Get(TextId.AfterHint),
                Theme.Small, Theme.TextDim, Theme.Surface);

            // Aufruf über die Kommandozeile (z. B. aus einem eigenen Skript): mit ID, eindeutig und unabhängig vom Namen
            Label hCmd = Ui.Label(Ui.Get(TextId.CmdLine), Theme.Bold, Theme.Text, Theme.Surface);
            Label lCmdHint = Ui.WrapLabel(original != null
                ? Ui.Get(TextId.CmdHint, original.Id)
                : Ui.Get(TextId.CmdHintNew),
                Theme.Small, Theme.TextDim, Theme.Surface);
            InputBox cmdBox = new InputBox(true, false);
            cmdBox.Box.ReadOnly = true;
            cmdBox.Box.BackColor = Theme.Input;
            cmdBox.Text = original != null ? Scheduler.Command(original) : "";
            cmdBox.Box.AccessibleName = Ui.Get(TextId.CmdLine);
            FlatButton btnCmd = new FlatButton("", "\uE8C8", BtnKind.Secondary);
            btnCmd.Width = Theme.P(36);
            btnCmd.AccessibleName = Ui.Get(TextId.CopyCall);
            btnCmd.Enabled = original != null;
            btnCmd.Click += delegate { try { Clipboard.SetText(cmdBox.Text); } catch { } };
            ModernToolTip cmdTip = new ModernToolTip();
            cmdTip.SetToolTip(btnCmd, Ui.Get(TextId.CopyCallTip));

            nameA.Box.TextChanged += delegate { UpdateSideLabels(); };
            nameB.Box.TextChanged += delegate { UpdateSideLabels(); };
            UpdateSideLabels();

            cPro.Controls.AddRange(new Control[] { hConf, lConfHint, cbConflict, hNoDel, tNoDelA, lNoDelA, tNoDelB, lNoDelB,
                hLock, lLockHint, lockFile, btnLock, hScript, lScriptHint, lBefore, scriptBefore, btnBefore, lAfter, scriptAfter, btnAfter,
                tScriptsChanged, lScriptsChanged, tScriptAbort, lScriptAbort, tAdmin, lAdmin, lAfterHint, hCmd, cmdBox, btnCmd, lCmdHint });
            cPro.Height = Theme.P(800);
            cPro.Resize += delegate
            {
                int p = Theme.P(20), w = cPro.Width - 2 * p, g = Theme.P(8), lw = Theme.P(80);
                int y = Theme.P(56);
                Func<Label, int, int> wrap = delegate (Label wl, int wy)
                {
                    int wh = TextRenderer.MeasureText(wl.Text, wl.Font, new Size(Math.Max(10, w), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Theme.P(4);
                    wl.SetBounds(p, wy, w, wh);
                    return wy + wh;
                };
                hConf.Location = new Point(p, y);
                y += Theme.P(28);
                cbConflict.SetBounds(p, y, w, cbConflict.Height);
                y += cbConflict.Height + Theme.P(6);
                y = wrap(lConfHint, y) + Theme.P(16);

                hNoDel.Location = new Point(p, y);
                y += Theme.P(30);
                foreach (object[] row in new object[][] { new object[] { lNoDelA, tNoDelA }, new object[] { lNoDelB, tNoDelB } })
                {
                    ToggleSwitch tg = (ToggleSwitch)row[1];
                    tg.Location = new Point(p + w - tg.Width, y + (Theme.P(36) - tg.Height) / 2);
                    ((Label)row[0]).Location = new Point(p, y + Theme.P(8));
                    y += Theme.P(36);
                }
                y += Theme.P(16);

                hLock.Location = new Point(p, y);
                y += Theme.P(28);
                btnLock.Location = new Point(p + w - btnLock.Width, y + (lockFile.Height - btnLock.Height) / 2);
                lockFile.SetBounds(p, y, btnLock.Left - g - p, lockFile.Height);
                y += lockFile.Height + Theme.P(6);
                y = wrap(lLockHint, y) + Theme.P(16);

                hScript.Location = new Point(p, y);
                y += Theme.P(28);
                foreach (object[] row in new object[][] { new object[] { lBefore, scriptBefore, btnBefore }, new object[] { lAfter, scriptAfter, btnAfter } })
                {
                    InputBox box = (InputBox)row[1];
                    FlatButton b = (FlatButton)row[2];
                    ((Label)row[0]).Location = new Point(p, y + Theme.P(8));
                    b.Location = new Point(p + w - b.Width, y + (box.Height - b.Height) / 2);
                    box.SetBounds(p + lw, y, Math.Max(Theme.P(60), b.Left - g - p - lw), box.Height);
                    y += box.Height + Theme.P(8);
                }
                y = wrap(lScriptHint, y) + Theme.P(8);
                foreach (object[] row in new object[][] { new object[] { lScriptsChanged, tScriptsChanged }, new object[] { lScriptAbort, tScriptAbort }, new object[] { lAdmin, tAdmin } })
                {
                    ToggleSwitch tg = (ToggleSwitch)row[1];
                    tg.Location = new Point(p + w - tg.Width, y + (Theme.P(36) - tg.Height) / 2);
                    Label lab = (Label)row[0];
                    lab.AutoSize = false;
                    lab.SetBounds(p, y + Theme.P(8), Math.Max(10, tg.Left - p - g), Theme.P(22));
                    y += Theme.P(36);
                }
                y = wrap(lAfterHint, y + Theme.P(4)) + Theme.P(16);

                hCmd.Location = new Point(p, y);
                y += Theme.P(28);
                btnCmd.Height = cmdBox.Height;
                btnCmd.Location = new Point(p + w - btnCmd.Width, y);
                cmdBox.SetBounds(p, y, btnCmd.Left - g - p, cmdBox.Height);
                y += cmdBox.Height + Theme.P(6);
                y = wrap(lCmdHint, y) + Theme.P(20);
                if (cPro.Height != y) { cPro.Height = y; LayoutSections(); }
            };

            Controls.Add(scroll);
            Controls.Add(footer);
            scroll.BringToFront();
            UpdateModeDependent();
        }

        Card Section(string heading)
        {
            Card c = new Card();
            Label h = Ui.Label(heading, Theme.H2, Theme.Text, Theme.Surface);
            h.Location = new Point(Theme.P(20), Theme.P(16));
            c.Controls.Add(h);
            content.Controls.Add(c);
            return c;
        }

        static Label FieldLabel(string text, InputBox box)
        {
            Label l = Ui.Label(text, Theme.Body, Theme.Text, Theme.Surface);
            box.Box.AccessibleName = text;
            return l;
        }

        /// <summary>Richtungs-Karten so hoch wie die längste Beschreibung (mit langen Bezeichnungen drei Zeilen).</summary>
        void LayoutModeCards()
        {
            if (cMode == null || mMirror == null) return;
            int p = Theme.P(20), gap = Theme.P(10), w = (cMode.Width - 2 * p - 2 * gap) / 3, y = Theme.P(56);
            int textW = Math.Max(10, w - 2 * Theme.P(14)), descH = 0;
            foreach (ModeCard m in new ModeCard[] { mSync, mBackup, mMirror })
                descH = Math.Max(descH, TextRenderer.MeasureText(m.Desc ?? "", Theme.Small, new Size(textW, 0),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height);
            int h = Math.Max(Theme.P(124), Theme.P(72) + descH + Theme.P(14));
            mSync.SetBounds(p, y, w, h);
            mBackup.SetBounds(p + w + gap, y, w, h);
            mMirror.SetBounds(p + 2 * (w + gap), y, cMode.Width - 2 * p - 2 * (w + gap), h);
            int need = y + h + Theme.P(20);
            if (cMode.Height != need) { cMode.Height = need; LayoutSections(); }
        }

        void LayoutSections()
        {
            if (cSched == null || cEvt == null || cPro == null || title == null || laying) return;
            // wie in den Einstellungen: nicht anordnen, solange die Seite noch nicht an ihrem Platz bzw. minimiert ist
            if (!scroll.IsHandleCreated || scroll.Width < Theme.P(400) || scroll.Height < Theme.P(100)) return;
            laying = true;
            try
            {
                // Karten liegen in „content“ (immer ab 0, unabhängig von der Bildlaufposition); dessen Höhe bestimmt den
                // Bildlaufbereich. Vorher wurde der Bereich über AutoScrollMinSize gesetzt und passte nach dem Blättern
                // bzw. Größerwerden einer Karte nicht immer – unten ließ sich nicht weiter blättern.
                int pad = Theme.P(28), gap = Theme.P(16);
                // feste Breite ohne Bildlaufleiste: sonst springt beim Ein-/Ausblenden der Leiste auch eine waagrechte Leiste ein
                int cw = Math.Max(Theme.P(300) + 2 * pad, scroll.Width - SystemInformation.VerticalScrollBarWidth);
                int W = Math.Min(cw - 2 * pad, Theme.P(1180));
                title.Location = new Point(pad - Theme.P(3), Theme.P(20));
                int top = Theme.P(84), bottom;
                if (W >= Theme.P(860))
                {
                    int lw = (int)((W - gap) * 0.6), rw = W - gap - lw, x2 = pad + lw + gap;
                    int y = top;
                    foreach (Card c in new Card[] { cFolders, cMode, cExcl, cPro }) { c.SetBounds(pad, y, lw, c.Height); y += c.Height + gap; }
                    int y2 = top;
                    foreach (Card c in new Card[] { cOpts, cSched, cEvt }) { c.SetBounds(x2, y2, rw, c.Height); y2 += c.Height + gap; }
                    bottom = Math.Max(y, y2);
                }
                else
                {
                    int y = top;
                    foreach (Card c in new Card[] { cFolders, cMode, cOpts, cExcl, cSched, cEvt, cPro }) { c.SetBounds(pad, y, Math.Max(Theme.P(300), W), c.Height); y += c.Height + gap; }
                    bottom = y;
                }
                content.Size = new Size(cw, bottom + Theme.P(8));
                scroll.PerformLayout(); // Bildlaufbereich gleich an die neue Höhe anpassen (auch kleiner)
            }
            finally { laying = false; }
        }

        void UpdateModeDependent()
        {
            bool mirror = mMirror.Checked;
            tDeletes.Enabled = !mirror;
            if (mirror) tDeletes.Checked = true;
            if (lDeletesDesc != null)
                lDeletesDesc.Text = mirror ? Sd(Ui.Get(TextId.DescMirrorDeletes))
                    : mBackup.Checked ? Sd(Ui.Get(TextId.DescBackupDeletes))
                    : Ui.Get(TextId.DescDeletes);
            LayoutSched();
        }

        ScheduleKind SelectedKind
        {
            get { return SchedKinds[Math.Max(0, Math.Min(SchedKinds.Length - 1, cbSchedule.SelectedIndex))]; }
        }

        // Zeitplan-Karte: je nach Art nur die passenden Felder zeigen, Höhe anpassen
        void LayoutSched()
        {
            if (cSched == null || lSchedInfo == null) return;
            ScheduleKind k = SelectedKind;
            bool fixedTimes = k == ScheduleKind.Uhrzeiten, interval = k == ScheduleKind.Intervall;
            foreach (Control c in new Control[] { lTimes, timesFrame, btnTimeAdd, btnTimeEdit, btnTimeDel }) c.Visible = fixedTimes;
            lInterval.Visible = cbInterval.Visible = interval;
            tCatchUp.Visible = lCatchUp.Visible = lCatchUpDesc.Visible = fixedTimes || interval;
            int p = Theme.P(20), w = cSched.Width - 2 * p, g = Theme.P(8);
            int y = Theme.P(56);
            lWhen.Location = new Point(p, y);
            cbSchedule.SetBounds(p, y + Theme.P(22), w, cbSchedule.Height);
            y += Theme.P(22) + cbSchedule.Height + Theme.P(14);
            if (fixedTimes)
            {
                lTimes.Location = new Point(p, y);
                y += Theme.P(22);
                int bw = Math.Max(btnTimeAdd.Width, Math.Max(btnTimeEdit.Width, btnTimeDel.Width));
                int bx = p + w - bw;
                btnTimeAdd.SetBounds(bx, y, bw, btnTimeAdd.Height);
                btnTimeEdit.SetBounds(bx, y + btnTimeAdd.Height + Theme.P(6), bw, btnTimeEdit.Height);
                btnTimeDel.SetBounds(bx, btnTimeEdit.Bottom + Theme.P(6), bw, btnTimeDel.Height);
                int fh = btnTimeDel.Bottom - y;
                timesFrame.SetBounds(p, y, Math.Max(Theme.P(80), bx - g - p), fh);
                y += fh + Theme.P(14);
            }
            if (interval)
            {
                lInterval.Location = new Point(p, y);
                cbInterval.SetBounds(p, y + Theme.P(22), Math.Min(w, Theme.P(220)), cbInterval.Height);
                y += Theme.P(22) + cbInterval.Height + Theme.P(14);
            }
            foreach (object[] row in new object[][] { new object[] { tCatchUp, lCatchUp, lCatchUpDesc }, new object[] { tOffline, lOffline, lOfflineDesc } })
            {
                ToggleSwitch tg = (ToggleSwitch)row[0];
                if (tg == tCatchUp && !(fixedTimes || interval)) continue; // (Visible gilt erst, wenn die Seite angezeigt wird)
                tg.Location = new Point(p + w - tg.Width, y + (Theme.P(74) - tg.Height) / 2);
                int tw = tg.Left - p - Theme.P(12);
                ((Label)row[1]).Location = new Point(p, y + Theme.P(6));
                ((Label)row[2]).SetBounds(p, y + Theme.P(28), Math.Max(10, tw), Theme.Small.Height * 2 + Theme.P(2));
                y += Theme.P(74);
            }
            lSchedInfo.SetBounds(p, y + Theme.P(4), w, Theme.P(52));
            y += Theme.P(4 + 52 + 12);
            if (cSched.Height != y) { cSched.Height = y; LayoutSections(); }
        }

        void FillTimes(int select)
        {
            lbTimes.BeginUpdate();
            lbTimes.Items.Clear();
            foreach (TimeSlot t in times) lbTimes.Items.Add(t.ToString());
            lbTimes.EndUpdate();
            if (select >= 0 && select < lbTimes.Items.Count) lbTimes.SelectedIndex = select;
            UpdateTimeButtons();
        }

        void UpdateTimeButtons()
        {
            btnTimeEdit.Enabled = btnTimeDel.Enabled = lbTimes.SelectedIndex >= 0;
        }

        void AddTime()
        {
            using (TimeSlotDialog d = new TimeSlotDialog(Ui.Get(TextId.AddTime), new TimeSlot(127, "22:00")))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                times.Add(d.Slot);
                times.Sort((a, b) => string.CompareOrdinal(a.At, b.At));
                FillTimes(times.IndexOf(d.Slot));
            }
        }

        void EditTime()
        {
            int i = lbTimes.SelectedIndex;
            if (i < 0) return;
            using (TimeSlotDialog d = new TimeSlotDialog(Ui.Get(TextId.EditTime), times[i]))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                times[i] = d.Slot;
                times.Sort((a, b) => string.CompareOrdinal(a.At, b.At));
                FillTimes(times.IndexOf(d.Slot));
            }
        }

        void DeleteTime()
        {
            int i = lbTimes.SelectedIndex;
            if (i < 0) return;
            times.RemoveAt(i);
            FillTimes(Math.Min(i, times.Count - 1));
        }

        /// <summary>Bezeichnungen der Ordner in den Beschriftungen und der Konfliktauswahl übernehmen.</summary>
        void UpdateSideLabels()
        {
            if (cbConflict == null) return;
            string na = nameA.Text.Trim().Length > 0 ? nameA.Text.Trim() : "A", nb = nameB.Text.Trim().Length > 0 ? nameB.Text.Trim() : "B";
            lNoDelA.Text = Ui.Get(TextId.NeverDeleteIn, na);
            lNoDelB.Text = Ui.Get(TextId.NeverDeleteIn, nb);
            int sel = cbConflict.SelectedIndex;
            cbConflict.Items[2] = Ui.Get(TextId.XWins, na);
            cbConflict.Items[3] = Ui.Get(TextId.XWins, nb);
            cbConflict.SelectedIndex = sel;
            cbConflict.Invalidate();
            // Überwachung, Richtungen und Löschen ebenfalls mit den Bezeichnungen
            lWatchA.Text = Ui.Get(TextId.WatchX, SideTitle(true));
            lWatchB.Text = Ui.Get(TextId.WatchX, SideTitle(false));
            tWatchA.AccessibleName = lWatchA.Text;
            tWatchB.AccessibleName = lWatchB.Text;
            mBackup.Desc = Sd(Ui.Get(TextId.ModeBackupDesc));
            mMirror.Desc = Sd(Ui.Get(TextId.ModeMirrorDesc));
            mBackup.Invalidate(); mMirror.Invalidate();
            LayoutModeCards();
            UpdateModeDependent();
            if (cEvt != null) cEvt.PerformLayout();
        }

        /// <summary>Eigene Bezeichnung der Seite, sonst Ui.Get(TextId.FolderA) bzw. Ui.Get(TextId.FolderB).</summary>
        string SideTitle(bool a)
        {
            string n = (a ? nameA : nameB).Text.Trim();
            return n.Length > 0 ? n : (a ? Ui.Get(TextId.FolderA) : Ui.Get(TextId.FolderB));
        }

        /// <summary>A und B im Text durch die eingetragenen Bezeichnungen ersetzen (wie in Analyse und Protokoll).</summary>
        string Sd(string text)
        {
            SyncJob t = new SyncJob();
            t.NameA = nameA.Text.Trim().Length > 0 ? nameA.Text.Trim() : null;
            t.NameB = nameB.Text.Trim().Length > 0 ? nameB.Text.Trim() : null;
            return t.Sides(text);
        }

        /// <summary>Datei auswählen (Skript bzw. Sperrdatei) und ins Feld übernehmen; Skripte mit Leerzeichen in Anführungszeichen.</summary>
        void PickFile(InputBox box, string title, string suggest, bool script)
        {
            using (FileDialog d = script ? (FileDialog)new OpenFileDialog() : new SaveFileDialog())
            {
                d.Title = title;
                d.CheckPathExists = true;
                if (script)
                {
                    d.Filter = Ui.Get(TextId.ScriptFilter);
                    d.CheckFileExists = true;
                }
                else
                {
                    d.Filter = Ui.Get(TextId.AllFilesFilter);
                    d.CheckFileExists = false;
                    ((SaveFileDialog)d).OverwritePrompt = false;
                    d.FileName = Fmt.SafeFileName(suggest ?? "Sync.ini");
                }
                string cur = box.Text.Trim().Trim('"');
                try { string dir = Path.GetDirectoryName(Paths.TryResolve(cur)); if (Directory.Exists(dir)) d.InitialDirectory = dir; } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                string f = d.FileName;
                if (script && f.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
                    box.Text = "powershell -NoProfile -ExecutionPolicy Bypass -File \"" + f + "\"";
                else box.Text = script && f.Contains(" ") ? "\"" + f + "\"" : f;
            }
        }

        static InputBox NumberBox(int value, string accessibleName)
        {
            InputBox b = new InputBox(false, false);
            b.Text = value.ToString();
            b.Box.AccessibleName = accessibleName;
            return b;
        }

        static FlatButton SmallBrowse(string accessibleName)
        {
            FlatButton b = new FlatButton("\u2026", null, BtnKind.Secondary);
            b.Width = Theme.P(36);
            b.AccessibleName = accessibleName;
            return b;
        }

        // Laufwerksnamen der gerade angeschlossenen Laufwerke zur Auswahl
        /// <summary>Menü mit allen vorhandenen Gruppen; die aktuelle ist markiert, „Keine Gruppe“ leert das Feld.</summary>
        void PickGroup()
        {
            ModernMenuBuilder mb = new ModernMenuBuilder(this);
            ContextMenuStrip m = mb.CreateMenu();
            string cur = groupBox.Text.Trim();
            List<string> all = Main.Jobs.Where(x => !string.IsNullOrWhiteSpace(x.Group)).Select(x => x.Group.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach (string grp in all)
            {
                string gname = grp;
                bool on = string.Equals(gname, cur, StringComparison.OrdinalIgnoreCase);
                m.Items.Add(mb.Item(gname, on ? '\uE73E' : MenuHelper.Folder, delegate { groupBox.Text = gname; groupBox.Box.Focus(); }));
            }
            if (all.Count == 0) m.Items.Add(mb.Info(Ui.Get(TextId.NoGroupsTypeName)));
            else
            {
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(mb.Item(Ui.Get(TextId.NoGroupItem), '\uE711', delegate { groupBox.Text = ""; groupBox.Box.Focus(); }));
            }
            m.Show(groupPick, new Point(groupPick.Width - m.PreferredSize.Width, groupPick.Height));
        }

        void PickDrive(Control anchor)
        {
            ModernMenuBuilder mb = new ModernMenuBuilder(this);
            ContextMenuStrip m = mb.CreateMenu();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                string label;
                try { if (!d.IsReady || string.IsNullOrEmpty(d.VolumeLabel)) continue; label = d.VolumeLabel; }
                catch { continue; }
                string l = label;
                m.Items.Add(mb.Item(label + "  (" + d.Name.TrimEnd('\\') + ")", d.DriveType == DriveType.Removable ? '\uE88E' : '\uEDA2',
                    delegate { availDrive.Text = l; }));
            }
            if (m.Items.Count == 0) m.Items.Add(mb.Info(Ui.Get(TextId.NoNamedDrive)));
            m.Show(anchor, new Point(0, anchor.Height));
        }

        // Überwachen geht nur bei Windows-Ordnern (lokal oder Freigabe), nicht bei FTP/SFTP
        void UpdateWatchEnabled()
        {
            bool ra = FtpUrl.IsRemote(folderA.Text.Trim()), rb = FtpUrl.IsRemote(folderB.Text.Trim());
            tWatchA.Enabled = !ra;
            tWatchB.Enabled = !rb;
            if (ra) tWatchA.Checked = false;
            if (rb) tWatchB.Checked = false;
        }

        void Browse(InputBox box, string desc)
        {
            if (FtpUrl.IsRemote(box.Text))
            {
                MessageBox.Show(Ui.Get(TextId.FtpBrowseHint), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (FolderPicker d = new FolderPicker())
            {
                d.Description = desc;
                d.ShowNewFolderButton = true;
                if (Directory.Exists(box.Text)) d.SelectedPath = box.Text;
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    box.Text = d.SelectedPath;
                    if (name.Text.Trim().Length == 0 && box == folderA)
                        name.Text = Path.GetFileName(d.SelectedPath.TrimEnd('\\'));
                }
            }
        }

        // Enter = Speichern, Esc = Abbrechen (Globale Richtlinien). Enter bleibt in mehrzeiligen Feldern, Listen,
        // Knöpfen und Feldern mit Vorschlagsliste (Gruppe) beim jeweiligen Steuerelement.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { DropChanges(); Main.ShowTasks(); return true; }
            if (keyData == Keys.Enter)
            {
                Control c = this;
                while (c is ContainerControl && ((ContainerControl)c).ActiveControl != null) c = ((ContainerControl)c).ActiveControl;
                while (c != null && !c.Focused && c.Controls.Count > 0)
                {
                    Control f = null;
                    foreach (Control ch in c.Controls) if (ch.ContainsFocus) { f = ch; break; }
                    if (f == null) break;
                    c = f;
                }
                TextBox tb = c as TextBox;
                bool own = c is ButtonBase || c is FlatButton || c is ListView || c is ListBox || c is ComboBox ||
                           (tb != null && (tb.Multiline || tb.AutoCompleteMode != AutoCompleteMode.None));
                if (!own) { btnSave.PerformClick(); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Im Formular A und B tauschen; beim Speichern wird der gespeicherte Stand mitgedreht.</summary>
        void SwapForm()
        {
            string t = folderA.Text; folderA.Text = folderB.Text; folderB.Text = t;
            t = devA.Key; devA.Key = devB.Key; devB.Key = t;
            t = nameA.Text; nameA.Text = nameB.Text; nameB.Text = t;
            t = userA; userA = userB; userB = t;
            t = passA; passA = passB; passB = t;
            t = certA; certA = certB; certB = t;
            bool b = tNoDelA.Checked; tNoDelA.Checked = tNoDelB.Checked; tNoDelB.Checked = b;
            b = tWatchA.Checked; tWatchA.Checked = tWatchB.Checked; tWatchB.Checked = b;
            int ci = cbConflict.SelectedIndex;
            if (ci == 2) cbConflict.SelectedIndex = 3;
            else if (ci == 3) cbConflict.SelectedIndex = 2;
            devA.Invalidate(); devB.Invalidate();
            UpdateCredButtons();
            Main.ShowNotice(Ui.Get(TextId.SwappedAB), true);
        }

        static void RowLayout(Label l, DeviceCombo dev, InputBox box, FlatButton browse, FlatButton cred, int p, int w, int y, int g)
        {
            int top = y + Theme.P(22);
            l.Location = new Point(p, y);
            int dw = Theme.P(60);
            dev.SetBounds(p, top + (box.Height - dev.Height) / 2, dw, dev.Height);
            int right = p + w;
            cred.Location = new Point(right - cred.Width, top);
            browse.Location = new Point(cred.Left - g - browse.Width, top);
            box.SetBounds(p + dw + g, top, Math.Max(Theme.P(80), browse.Left - g - (p + dw + g)), box.Height);
        }

        void UpdateCredButtons()
        {
            credA.Kind = string.IsNullOrEmpty(userA) && string.IsNullOrEmpty(passA) ? BtnKind.Secondary : BtnKind.Soft;
            credB.Kind = string.IsNullOrEmpty(userB) && string.IsNullOrEmpty(passB) ? BtnKind.Secondary : BtnKind.Soft;
            credA.Invalidate();
            credB.Invalidate();
        }

        void EditCredentials(bool sideA)
        {
            InputBox box = sideA ? folderA : folderB;
            using (CredentialDialog d = new CredentialDialog(Ui.Get(TextId.SignInFor, SideTitle(sideA)),
                sideA ? userA : userB, sideA ? passA : passB, sideA ? certA : certB, delegate { return box.Text; }))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                bool none = string.IsNullOrEmpty(d.User) && !FtpUrl.IsRemote(box.Text);
                if (sideA) { userA = d.User; passA = none ? "" : d.ProtectedPassword; certA = d.Cert; }
                else { userB = d.User; passB = none ? "" : d.ProtectedPassword; certB = d.Cert; }
            }
            UpdateCredButtons();
        }

        static string Normalize(string p)
        {
            p = (p ?? "").Trim().Trim('"');
            if (p.Length == 0) return p;
            if (FtpUrl.IsRemote(p)) return p.TrimEnd('/');
            if (Paths.HasPlaceholders(p)) return p.Length > 3 ? p.TrimEnd('\\') : p;
            p = Path.GetFullPath(p);
            if (p.Length > 3) p = p.TrimEnd('\\');
            return p;
        }

        static bool Reachable(string path, string user, string pass, string cert)
        {
            try
            {
                if (FtpUrl.IsRemote(path))
                {
                    SyncJob t = new SyncJob();
                    t.FolderA = path; t.UserA = user; t.PassA = pass; t.CertA = cert;
                    using (IFileSide s = Sides.Open(t, true)) s.CheckRoot();
                    return true;
                }
                string r = Paths.Resolve(path);
                NetShare.Connect(r, user, pass);
                return Directory.Exists(r);
            }
            catch { return false; }
        }

        /// <summary>
        /// Lokaler Ordner oder Freigabe, die selbst fehlt, deren Oberordner (Laufwerk, Freigabe) aber erreichbar ist:
        /// der tiefste vorhandene Oberordner; sonst null (Rechner aus, Freigabe fehlt, Laufwerk nicht angeschlossen, FTP).
        /// </summary>
        static string ExistingParent(string path)
        {
            try
            {
                if (FtpUrl.IsRemote(path)) return null;
                string p = Paths.Resolve(path).TrimEnd('\\');
                if (Directory.Exists(p)) return null;
                while (true)
                {
                    string parent = Path.GetDirectoryName(p);
                    if (string.IsNullOrEmpty(parent)) return null;
                    if (Directory.Exists(parent)) return parent;
                    p = parent.TrimEnd('\\');
                }
            }
            catch { return null; }
        }

        /// <summary>Knopf "…" über einer Filterliste: Namen oder Pfade per Auswahl aus Ordner A bzw. B übernehmen.</summary>
        FlatButton PickButton(InputBox box, bool dirs, string what)
        {
            FlatButton b = new FlatButton("\u2026", null, BtnKind.Secondary);
            b.Height = Theme.P(24);
            b.FitWidth();
            b.AccessibleName = what + " – " + Ui.Get(TextId.PickFromAorB);
            b.Click += delegate
            {
                ModernMenuBuilder mb = new ModernMenuBuilder(this);
                ContextMenuStrip m = mb.CreateMenu();
                foreach (bool withPath in new bool[] { false, true })
                {
                    GlyphMenuItem head = mb.Item(Ui.Get(withPath ? (dirs ? TextId.AddFolderNamePath : TextId.AddFileNamePath) : (dirs ? TextId.AddFolderNameOnly : TextId.AddFileNameOnly)), '\0', null);
                    foreach (bool sideA in new bool[] { true, false })
                    {
                        bool wp = withPath, sa = sideA;
                        string folder = (sideA ? folderA : folderB).Text.Trim();
                        ToolStripMenuItem it = mb.Item(Ui.Get(TextId.SearchInX, SideTitle(sideA)) + " …", MenuHelper.Folder,
                            delegate { PickInto(box, dirs, wp, sa); });
                        // Auswählen geht nur in Windows-Ordnern, nicht auf FTP/SFTP-Servern
                        it.Enabled = folder.Length > 0 && !FtpUrl.IsRemote(folder);
                        head.DropDownItems.Add(it);
                    }
                    mb.StyleDropDown(head);
                    m.Items.Add(head);
                }
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(mb.Item(Ui.Get(TextId.WhatsTheDifference), '\uE897', delegate
                {
                    MessageBox.Show(Ui.Get(dirs ? TextId.FilterDiffDirs : TextId.FilterDiffFiles),
                        "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }));
                m.Show(b, new Point(0, b.Height));
            };
            return b;
        }

        void PickInto(InputBox box, bool dirs, bool withPath, bool sideA)
        {
            string root;
            try { root = Paths.Resolve((sideA ? folderA : folderB).Text.Trim()).TrimEnd('\\'); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!Directory.Exists(root))
            {
                MessageBox.Show(Ui.Get(TextId.XNotReachable, SideTitle(sideA)) + "\n" + root, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            List<string> picked = new List<string>();
            if (dirs)
            {
                string dir = FolderPicker.Pick(this, Ui.Get(TextId.PickFolderIn, root), root);
                if (dir == null) return;
                picked.Add(dir);
            }
            else
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Title = Ui.Get(TextId.PickFilesIn, root);
                    d.InitialDirectory = root;
                    d.Multiselect = true;
                    d.Filter = Ui.Get(TextId.AllFilesFilter);
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    picked.AddRange(d.FileNames);
                }
            }
            List<string> lines = Lines(box);
            foreach (string full in picked)
            {
                string f = full.TrimEnd('\\');
                bool inside = f.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase);
                if (withPath && !inside)
                {
                    MessageBox.Show(Ui.Get(TextId.NotInFolderX, sideA ? "A" : "B") + "\n" + f, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    continue;
                }
                string entry = withPath ? f.Substring(root.Length) : Path.GetFileName(f);
                if (entry.Length == 0) continue;
                if (!lines.Exists(x => string.Equals(x, entry, StringComparison.OrdinalIgnoreCase))) lines.Add(entry);
            }
            box.Text = string.Join(Environment.NewLine, lines);
        }

        static InputBox ListBox_(List<string> values, string accessibleName)
        {
            InputBox b = new InputBox(true, true);
            b.Height = Theme.P(110);
            b.Box.AccessibleName = accessibleName;
            b.Text = string.Join(Environment.NewLine, values ?? new List<string>());
            return b;
        }

        /// <summary>
        /// Zeilen einer Liste. Leerzeilen bleiben zur Gliederung erhalten (mehrere hintereinander werden zu einer,
        /// am Anfang und Ende entfallen sie); beim Abgleich zählen sie nicht – ebenso Zeilen mit # als Kommentar.
        /// </summary>
        static List<string> Lines(InputBox b)
        {
            List<string> r = new List<string>();
            foreach (string raw in b.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string x = raw.Trim();
                if (x.Length == 0 && (r.Count == 0 || r[r.Count - 1].Length == 0)) continue;
                r.Add(x);
            }
            while (r.Count > 0 && r[r.Count - 1].Length == 0) r.RemoveAt(r.Count - 1);
            return r;
        }

        static string SftpKeyHint(string side)
        {
            return Ui.Get(TextId.SftpKeyHint, side);
        }

        static bool Inside(string inner, string outer)
        {
            string a = inner.TrimEnd('\\') + "\\", b = outer.TrimEnd('\\') + "\\";
            return a.StartsWith(b, StringComparison.OrdinalIgnoreCase);
        }

        void Fail(string msg, Control focus)
        {
            MessageBox.Show(msg, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (focus != null) focus.Focus();
        }

        SyncJob Save()
        {
            string n = name.Text.Trim();
            if (n.Length == 0) { Fail(Ui.Get(TextId.EnterJobName), name.Box); return null; }
            foreach (SyncJob other in Main.Jobs)
                if (other != original && string.Equals(other.Name, n, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals((other.Group ?? "").Trim(), groupBox.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                { Fail(groupBox.Text.Trim().Length > 0 ? Ui.Get(TextId.NameExistsInGroup)
                       : Ui.Get(TextId.NameExists), name.Box); return null; }

            string a, b;
            try
            {
                a = Normalize(folderA.Text);
                b = Normalize(folderB.Text);
            }
            catch (Exception ex) { Fail(Ui.Get(TextId.InvalidPath) + " " + ex.Message, folderA.Box); return null; }
            if (a.Length == 0 || b.Length == 0) { Fail(Ui.Get(TextId.EnterBothFolders), a.Length == 0 ? folderA.Box : folderB.Box); return null; }
            string ra = Paths.TryResolve(a), rb = Paths.TryResolve(b);
            if (string.Equals(ra, rb, StringComparison.OrdinalIgnoreCase)) { Fail(Ui.Get(TextId.FoldersSame), folderB.Box); return null; }
            if (FtpUrl.IsRemote(a)) { try { FtpUrl.Parse(a); } catch (Exception ex) { Fail(ex.Message, folderA.Box); return null; } }
            if (FtpUrl.IsRemote(b)) { try { FtpUrl.Parse(b); } catch (Exception ex) { Fail(ex.Message, folderB.Box); return null; } }
            if (!FtpUrl.IsRemote(a) && !FtpUrl.IsRemote(b) && (Inside(ra, rb) || Inside(rb, ra))) { Fail(Ui.Get(TextId.FolderInsideOther), folderB.Box); return null; }
            if (FtpUrl.IsSftp(a) && string.IsNullOrEmpty(certA)) { Fail(SftpKeyHint("A"), credA); return null; }
            if (FtpUrl.IsSftp(b) && string.IsNullOrEmpty(certB)) { Fail(SftpKeyHint("B"), credB); return null; }
            long minS, maxS;
            if (!Fmt.TryParseSize(minSize.Text, out minS)) { Fail(Ui.Get(TextId.MinSizeInvalid), minSize.Box); return null; }
            if (!Fmt.TryParseSize(maxSize.Text, out maxS)) { Fail(Ui.Get(TextId.MaxSizeInvalid), maxSize.Box); return null; }
            if (maxS > 0 && minS > maxS) { Fail(Ui.Get(TextId.SizeOrder), minSize.Box); return null; }
            ScheduleKind kind = SelectedKind;
            if (kind == ScheduleKind.Uhrzeiten && times.Count == 0) { Fail(Ui.Get(TextId.AddOneTime), btnTimeAdd); return null; }
            int wDelay, aInterval, aDelay;
            int fMax;
            if (!int.TryParse(firstMax.Text.Trim(), out fMax) || fMax < 0 || fMax > 100000)
            { Fail(Ui.Get(TextId.FirstCompareMaxInvalid), firstMax.Box); return null; }
            if (!int.TryParse(watchDelay.Text.Trim(), out wDelay) || wDelay < 0 || wDelay > 86400)
            { Fail(Ui.Get(TextId.WatchDelayInvalid), watchDelay.Box); return null; }
            if (!int.TryParse(availInterval.Text.Trim(), out aInterval) || aInterval < 1 || aInterval > 3600)
            { Fail(Ui.Get(TextId.AvailIntervalInvalid), availInterval.Box); return null; }
            if (!int.TryParse(availDelay.Text.Trim(), out aDelay) || aDelay < 0 || aDelay > 3600)
            { Fail(Ui.Get(TextId.AvailDelayInvalid), availDelay.Box); return null; }
            string drv = availDrive.Text.Trim().TrimEnd(':', '\\');
            if (drv.Length == 1 && char.IsLetter(drv[0]))
            { Fail(Ui.Get(TextId.DriveLetterNotName), availDrive.Box); return null; }

            List<string> missing = new List<string>();
            // Ziel erreichbar, nur der Ordner selbst fehlt noch: anbieten, ihn anzulegen
            List<string> create = new List<string>(), createText = new List<string>();
            Cursor = Cursors.WaitCursor;
            try
            {
                foreach (bool sideA in new bool[] { true, false })
                {
                    string path = sideA ? a : b, rp = sideA ? ra : rb;
                    if (Reachable(path, sideA ? userA : userB, sideA ? passA : passB, sideA ? certA : certB)) continue;
                    string parent = ExistingParent(path);
                    if (parent != null)
                    {
                        create.Add(Paths.Resolve(path));
                        createText.Add(SideTitle(sideA) + ": " + rp);
                    }
                    else missing.Add(SideTitle(sideA) + ": " + rp);
                }
            }
            finally { Cursor = Cursors.Default; }
            if (create.Count > 0)
            {
                bool one = create.Count == 1;
                DialogResult r = MessageBox.Show(Ui.Get(one ? TextId.FolderMissingOne : TextId.FolderMissingMany) + "\n" +
                    string.Join("\n", createText) + "\n\n" + Ui.Get(TextId.CreateNowAsk),
                    "Sync Pilot", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return null;
                if (r == DialogResult.Yes)
                {
                    foreach (string dir in create)
                    {
                        try { Directory.CreateDirectory(dir); }
                        catch (Exception ex)
                        {
                            MessageBox.Show(Ui.Get(TextId.FolderNotCreated) + "\n" + dir + "\n\n" + ex.Message, "Sync Pilot",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return null;
                        }
                    }
                }
            }
            if (missing.Count > 0)
            {
                DialogResult r = MessageBox.Show(Ui.Get(TextId.FoldersUnreachable) + "\n" + string.Join("\n", missing) +
                    "\n\n" + Ui.Get(TextId.SaveAnywayAsk),
                    "Sync Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return null;
            }

            SyncJob j = isNew ? new SyncJob() : original;
            bool foldersChanged = !isNew && (!string.Equals(j.FolderA, a, StringComparison.OrdinalIgnoreCase) ||
                                             !string.Equals(j.FolderB, b, StringComparison.OrdinalIgnoreCase));
            bool swapped = foldersChanged && !string.Equals(a, b, StringComparison.OrdinalIgnoreCase) &&
                           string.Equals(j.FolderA, b, StringComparison.OrdinalIgnoreCase) &&
                           string.Equals(j.FolderB, a, StringComparison.OrdinalIgnoreCase);
            j.Name = n;
            j.FolderA = a;
            j.FolderB = b;
            j.DeviceA = devA.Key;
            j.DeviceB = devB.Key;
            j.UserA = string.IsNullOrEmpty(userA) ? null : userA;
            j.PassA = string.IsNullOrEmpty(userA) ? null : passA;
            j.UserB = string.IsNullOrEmpty(userB) ? null : userB;
            j.PassB = string.IsNullOrEmpty(userB) ? null : passB;
            // FTP: auch ohne Benutzername (anonym) ein Kennwort zulassen
            if (FtpUrl.IsRemote(a) && string.IsNullOrEmpty(userA)) j.PassA = string.IsNullOrEmpty(passA) ? null : passA;
            if (FtpUrl.IsRemote(b) && string.IsNullOrEmpty(userB)) j.PassB = string.IsNullOrEmpty(passB) ? null : passB;
            // FTPS: bestätigtes Zertifikat, SFTP: bestätigter Server-Schlüssel
            j.CertA = FtpUrl.IsRemote(a) ? certA : null;
            j.CertB = FtpUrl.IsRemote(b) ? certB : null;
            j.Mode = mMirror.Checked ? SyncMode.Spiegeln : mBackup.Checked ? SyncMode.Sichern : SyncMode.Abgleichen;
            j.PropagateDeletes = tDeletes.Checked;
            j.UseRecycleBin = tRecycle.Checked;
            j.IncludeHidden = tHidden.Checked;
            j.CompareContent = tContent.Checked;
            j.CompareOnConflict = tContentConflict.Checked;
            j.FirstCompareMaxMb = fMax;
            j.IgnoreDstOffset = tDst.Checked;
            j.IncludeSubdirs = tSubdirs.Checked;
            j.CopyRights = tRights.Checked;
            j.KeepVersions = tVersions.Checked;
            j.NameA = nameA.Text.Trim().Length > 0 ? nameA.Text.Trim() : null;
            j.Group = groupBox.Text.Trim().Length > 0 ? groupBox.Text.Trim() : null;
            j.NameB = nameB.Text.Trim().Length > 0 ? nameB.Text.Trim() : null;
            j.Conflicts = Rules[Math.Max(0, Math.Min(Rules.Length - 1, cbConflict.SelectedIndex))];
            j.NeverDeleteA = tNoDelA.Checked;
            j.NeverDeleteB = tNoDelB.Checked;
            j.LockFile = lockFile.Text.Trim().Length > 0 ? lockFile.Text.Trim().Trim('"') : null;
            j.ScriptBefore = scriptBefore.Text.Trim().Length > 0 ? scriptBefore.Text.Trim() : null;
            j.ScriptAfter = scriptAfter.Text.Trim().Length > 0 ? scriptAfter.Text.Trim() : null;
            j.ScriptsOnlyWithChanges = tScriptsChanged.Checked;
            j.ScriptAbortOnError = tScriptAbort.Checked;
            j.RunAsAdmin = tAdmin.Checked;
            j.Excludes = new List<string>();
            j.ExcludeFiles = Lines(exFiles);
            j.ExcludeDirs = Lines(exDirs);
            j.IncludeFiles = Lines(inFiles);
            j.IncludeDirs = Lines(inDirs);
            j.MinSize = minS;
            j.MaxSize = maxS;
            j.Disabled = !tActive.Checked;
            j.Schedule = kind;
            j.Times = times.Select(t => new TimeSlot(t.Days, t.At)).ToList();
            int ix = cbInterval.SelectedIndex;
            j.IntervalMinutes = ix >= 0 && ix < Intervals.Length ? Intervals[ix] : (customInterval > 0 ? customInterval : 60);
            j.CatchUp = tCatchUp.Checked;
            j.SkipOffline = tOffline.Checked;
            j.WatchA = tWatchA.Checked;
            j.WatchB = tWatchB.Checked;
            j.WatchDelay = wDelay;
            j.TriggerFile = trigFile.Text.Trim().Length > 0 ? trigFile.Text.Trim().Trim('"') : null;
            j.AvailFolder = availFolder.Text.Trim().Length > 0 ? availFolder.Text.Trim().Trim('"') : null;
            j.AvailHost = availHost.Text.Trim().Length > 0 ? availHost.Text.Trim() : null;
            j.AvailDrive = drv.Length > 0 ? drv : null;
            j.AvailInterval = aInterval;
            j.AvailDelay = aDelay;
            {
                int gsel = cbEvtGap.SelectedIndex;
                j.EventOnlyChanges = tEvtChanges.Checked;
                j.EventMinGap = gsel >= 0 && gsel < EvtGaps.Length ? EvtGaps[gsel] : (original != null ? original.EventMinGap : 0);
            }

            if (swapped)
            {
                // nur getauscht: Stand mitdrehen statt neu anfangen
                try { StateStore.Swap(j.Id); }
                catch { StateStore.Reset(j.Id); }
            }
            else if (foldersChanged) StateStore.Reset(j.Id); // neues Ordnerpaar: neu anfangen, nicht nach verlorenem Stand fragen
            if (isNew) Main.Jobs.Add(j);

            // Gespeichert vom Benutzer: Prüfwert für Läufe mit Administratorrechten gleich mitschreiben (JobSeal)
            string err = Scheduler.Apply(j, true);
            Main.SaveJobs();
            if (err != null)
                MessageBox.Show(Ui.Get(TextId.SavedScheduleFailed) + "\n\n" + err,
                    "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else
            {
                // Hinweis schon beim Speichern: Mit Administratorrechten laufen nur Skripte aus geschützten Ordnern
                string unprotectedFile = null;
                try { unprotectedFile = JobSeal.Needed(j) ? JobSeal.UnprotectedScript(j) : null; } catch (System.Text.RegularExpressions.RegexMatchTimeoutException) { }
                if (unprotectedFile != null)
                    MessageBox.Show(JobSeal.UnprotectedMessage(unprotectedFile) + "\n\n" + Ui.Get(TextId.UntilThenAborts),
                        "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                // ebenso die Skriptprüfung: weitere Shell-Aufrufe nur mit -NoProfile bzw. /d, Mehrdeutiges nicht mit Adminrechten
                string scriptProblem = JobSeal.Needed(j) ? JobSeal.ScriptProblem(j) : null;
                if (unprotectedFile == null && scriptProblem != null)
                    MessageBox.Show(Ui.Get(TextId.NotRunAsAdmin) + "\n\n" + scriptProblem + ".",
                        "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                string sealErr = JobSeal.Ensure(j);
                if (sealErr != null)
                    MessageBox.Show(Ui.Get(TextId.SavedNotSealed) + "\n\n" + sealErr + "\n\n" + Ui.Get(TextId.SealLater),
                        "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            // Ereignisse brauchen das laufende Programm: anbieten, im Infobereich weiterzulaufen und mit Windows zu starten
            AppSettings st = AppSettings.Current;
            if (j.HasEvents && !j.Disabled && !Demo.Active && !st.NoAskBackground && (!st.Background || !st.Autostart))
            {
                DialogResult r;
                using (MsgDialog d = new MsgDialog(Ui.Get(TextId.EventsNeedRunning),
                    "Sync Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1, Ui.Get(TextId.DontAskAgain)))
                {
                    r = d.Map(d.ShowDialog(FindForm()));
                    if (d.Checked) { st.NoAskBackground = true; st.Save(); }
                }
                if (r == DialogResult.Yes)
                {
                    st.Background = true;
                    st.Autostart = true;
                    st.Save();
                    st.ApplyAutostart();
                    Main.UpdateTray();
                }
            }
            return j;
        }
    }
}