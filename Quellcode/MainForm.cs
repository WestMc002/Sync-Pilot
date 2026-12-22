// Sync Pilot – Hauptfenster mit Navigation, Footer und Info-Fenster
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SyncPilot
{
    public class BaseView : UserControl
    {
        protected readonly MainForm Main;

        public BaseView(MainForm main)
        {
            Main = main;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            DoubleBuffered = true;
        }

        public virtual bool Busy { get { return false; } }
        public virtual void RequestCancel() { }
        /// <summary>Beschäftigt, aber verlassen erlaubt (z. B. nur eine Analyse, die nichts ändert): abbrechen und true.</summary>
        public virtual bool CancelForLeave() { return false; }
        public virtual void ApplySearch(string text) { }
        public virtual string NavKey { get { return ""; } }
        /// <summary>Welcher Eintrag links hervorgehoben wird (z. B. Protokoll: "history" oder "tasks").</summary>
        public virtual string NavHighlight { get { return NavKey; } }

        // ----- Ungespeicherte Änderungen (Einstellungsseiten): Zustand beim Öffnen merken, vor dem Verlassen vergleichen -----
        string cleanState;

        /// <summary>Name der Seite für die Rückfrage „Änderungen verwerfen?“.</summary>
        public virtual string PageTitle { get { return ""; } }

        /// <summary>Zusätzlicher Zustand, der nicht in Eingabefeldern steht (z. B. neues Kennwort, Uhrzeitenliste).</summary>
        protected virtual string ExtraState() { return ""; }

        /// <summary>Jetziger Stand gilt als gespeichert (nach dem Öffnen und nach dem Speichern).</summary>
        protected void RememberState() { cleanState = UiState.Of(this) + "\u0001" + ExtraState(); }

        /// <summary>Änderungen bewusst verwerfen (Abbrechen) – danach keine Rückfrage mehr.</summary>
        public void DropChanges() { cleanState = null; }

        public bool HasChanges
        {
            get { return cleanState != null && !IsDisposed && cleanState != UiState.Of(this) + "\u0001" + ExtraState(); }
        }

        /// <summary>Für Einstellungsseiten: Stand nach dem Aufbau merken (alle Werte sind dann gesetzt).</summary>
        protected void TrackChanges()
        {
            Load += delegate { BeginInvoke(new Action(RememberState)); };
        }
    }

    /// <summary>Werte aller Eingaben einer Seite als Text (Schalter, Auswahl, Textfelder) – zum Vergleichen.</summary>
    static class UiState
    {
        public static string Of(Control root)
        {
            StringBuilder sb = new StringBuilder();
            Add(root, sb);
            return sb.ToString();
        }

        static void Add(Control c, StringBuilder sb)
        {
            foreach (Control k in c.Controls)
            {
                if (k is CheckBox) sb.Append(((CheckBox)k).Checked ? '1' : '0');
                else if (k is RadioButton) sb.Append(((RadioButton)k).Checked ? '1' : '0');
                else if (k is ChoiceBox) sb.Append(((ChoiceBox)k).SelectedIndex).Append('|');
                else if (k is ComboBox) sb.Append(((ComboBox)k).Text).Append('\u0002');
                else if (k is TextBoxBase && !((TextBoxBase)k).ReadOnly) sb.Append(((TextBoxBase)k).Text).Append('\u0002');
                Add(k, sb);
            }
        }
    }

    public class MainForm : Form
    {
        public List<SyncJob> Jobs;
        readonly Panel header, nav, navSpacer, host;
        readonly FlatButton navMenu, navPin;
        readonly System.Windows.Forms.Timer navTimer, navHoverTimer;
        bool navOpen;
        readonly SignatureFooter footer;
        readonly FlatButton navTasks, navHistory, navSettings, navQuit;
        NotifyIcon tray;
        bool startHidden, exitRequested, trayHintShown;
        readonly Image appIcon;
        Rectangle pill;
        bool pillHover;
        // Update-Hinweis oben im Inhalt (nur sichtbar, wenn auf GitHub eine neuere Version liegt)
        Panel updateHost;
        UpdateBar updateBar;
        ReleaseInfo available;
        bool updating;
        /// <summary>Gesetzt beim Neustart nach einem Update (--nach-update).</summary>
        public static bool AfterUpdate;
        /// <summary>Versuchskennung aus --nach-update (ab 1.99), sonst null.</summary>
        public static string AfterUpdateAttempt;
        readonly InputBox search;
        BaseView current;
        bool closeAfterCancel;
        // Fortschrittsleiste oben, solange Aufgaben im Hintergrund laufen (BatchRun, Zeitplan, Ereignis, Handy)
        Panel runHost;
        RunBar runBar;
        System.Windows.Forms.Timer runTimer;
        int runTicks;
        string runBackground;

        public MainForm() : this(false) { }

        /// <summary>startHidden: nur im Infobereich starten (Autostart mit /tray).</summary>
        public MainForm(bool startHidden)
        {
            this.startHidden = startHidden;
            Text = "Sync Pilot";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Font = Theme.Body;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            MinimumSize = new Size(Theme.P(880), Theme.P(580));
            // Größe und Bildschirm wie beim letzten Schließen, immer mittig (Globale Richtlinien, Fenstergröße und -position)
            PlaceWindow();
            KeyPreview = true;

            try { Jobs = Store.LoadJobs(); }
            catch (Exception ex)
            {
                bool known = DataFile.Problem(Store.JobsFile) != null; // schon beim Start gemeldet (Program.CheckData)
                DataFile.Block(Store.JobsFile, ex.Message);
                if (!known)
                MessageBox.Show(L.T("Die Aufgaben konnten nicht geladen werden:") + "\n" + ex.Message, "Sync Pilot",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                Jobs = new List<SyncJob>();
            }
            // eigene Reihenfolge der Aufgaben: beim ersten Start einmal alphabetisch (wie die Liste vorher aussah);
            // nicht, wenn die Aufgaben nicht geladen wurden (die leere Liste darf die Datei nie ersetzen)
            bool jobsLoaded = Demo.Active || DataFile.Problem(Store.JobsFile) == null;
            if (jobsLoaded && TaskOrder.Init(Jobs) && !Demo.Active) SaveJobs();
            // Programm verschoben? Zeitpläne auf den neuen Ort umstellen
            if (Scheduler.RepairAfterMove(Jobs)) SaveJobs();
            // ältere Zeitpläne (Täglich, Stündlich) auf die neue Aufgabenplanung umstellen
            if (!Demo.Active && Jobs.Exists(j => j.NeedsReapply))
            {
                foreach (SyncJob j in Jobs) if (j.NeedsReapply) Scheduler.Apply(j);
                SaveJobs();
            }

            // Kopfzeile
            header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = Theme.P(108); // wie in den anderen Programmen (Vorlage: Wake on LAN, HeaderPanel)
            header.BackColor = Theme.Surface2;
            header.Paint += PaintHeader;
            appIcon = AppImages.AppIcon(64);
            header.MouseMove += delegate (object s, MouseEventArgs e)
            {
                bool h = pill.Contains(e.Location);
                if (h != pillHover) { pillHover = h; header.Cursor = h ? Cursors.Hand : Cursors.Default; header.Invalidate(); }
            };
            header.MouseLeave += delegate
            {
                if (pillHover) { pillHover = false; header.Cursor = Cursors.Default; header.Invalidate(); }
            };
            header.MouseClick += delegate (object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && pill.Contains(e.Location)) ShowInfo();
            };
            search = new InputBox(false, false);
            search.BackColor = Theme.Surface2;
            search.Width = Theme.P(300);
            search.Box.AccessibleName = L.T("Aufgaben suchen");
            search.Cue = L.T("Aufgaben suchen") + " …";
            search.Box.TextChanged += delegate { if (current != null) current.ApplySearch(search.Text); };
            header.Controls.Add(search);
            header.Resize += delegate
            {
                int w = Math.Min(Theme.P(300), Math.Max(Theme.P(160), header.Width / 3));
                search.SetBounds(header.Width - w - Theme.P(28), Theme.P(32), w, search.Height);
            };

            // Navigation
            // Navigation ein- und ausklappbar: angepinnt = immer offen und schiebt den Inhalt; sonst nur Symbole,
            // ☰ klappt sie über dem Inhalt aus, sie klappt nach der Auswahl bzw. beim Verlassen wieder ein
            navSpacer = new Panel();
            navSpacer.Dock = DockStyle.Left;
            navSpacer.BackColor = Theme.Bg;
            nav = new Panel();
            nav.Width = Theme.P(230);
            nav.BackColor = Theme.Bg;
            nav.Paint += delegate (object s, PaintEventArgs e)
            {
                if (navOpen && !AppSettings.Current.NavPinned)
                    using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, nav.Width - 1, 0, nav.Width - 1, nav.Height);
            };
            navMenu = NavButton("", "\uE700");
            navMenu.AccessibleName = L.T("Navigation aus- bzw. einklappen");
            navMenu.Click += delegate
            {
                if (AppSettings.Current.NavPinned) SetNavPinned(false);
                else { navOpen = !navOpen; ApplyNav(); }
            };
            navPin = new FlatButton("", "\uE718", BtnKind.Subtle);
            navPin.GlyphSize = 12f;
            navPin.Click += delegate { SetNavPinned(!AppSettings.Current.NavPinned); };
            nav.Controls.Add(navPin);
            navTimer = new System.Windows.Forms.Timer();
            navTimer.Interval = 400;
            navTimer.Tick += delegate
            {
                // ausgeklappt, nicht angepinnt: wieder einklappen, sobald die Maus die Navigation verlässt
                if (!navOpen || AppSettings.Current.NavPinned || nav.Capture) return;
                if (!nav.RectangleToScreen(nav.ClientRectangle).Contains(Cursor.Position)) { navOpen = false; ApplyNav(); }
            };
            navTimer.Start();
            // nicht angepinnt: verweilt die Maus ca. 400 ms auf der eingeklappten Navigation, klappt sie aus
            // (kurzes Überfahren auf dem Weg zum Inhalt löst nichts aus; einklappen übernimmt navTimer)
            navHoverTimer = new System.Windows.Forms.Timer();
            navHoverTimer.Interval = 400;
            navHoverTimer.Tick += delegate
            {
                navHoverTimer.Stop();
                if (AppSettings.Current.NavPinned || navOpen) return;
                if (!nav.RectangleToScreen(nav.ClientRectangle).Contains(Cursor.Position)) return;
                navOpen = true;
                ApplyNav();
            };
            nav.ControlAdded += delegate (object s, ControlEventArgs e) { HookNavHover(e.Control); };
            HookNavHover(nav);
            foreach (Control c in nav.Controls) HookNavHover(c); // ☰ und Stecknadel sind schon drin
            navTasks = NavButton(L.T("Aufgaben"), Theme.GSwitch);
            navHistory = NavButton(L.T("Verlauf"), Theme.GHistory);
            navSettings = NavButton(L.T("Einstellungen"), Theme.GSettings);
            navSettings.Click += delegate { Navigate(new SettingsView(this)); };
            // Komplett beenden (sonst schließt das X nur das Fenster und Sync Pilot läuft im Infobereich weiter)
            navQuit = NavButton(L.T("Beenden"), "\uE7E8");
            navQuit.AccessibleName = L.T("Sync Pilot beenden (Strg+Q)");
            navQuit.Click += delegate { ExitApp(); };
            navTasks.Click += delegate { ShowTasks(); };
            navHistory.Click += delegate { Navigate(new HistoryView(this)); };
            nav.Resize += delegate { LayoutNav(); };
            foreach (FlatButton b in new FlatButton[] { navTasks, navHistory, navSettings, navQuit })
                b.Click += delegate { if (!AppSettings.Current.NavPinned && navOpen) { navOpen = false; ApplyNav(); } };

            host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Theme.Bg;

            // Update-Hinweis: oben im Inhalt, bis eine neuere Version gefunden wird ausgeblendet
            updateBar = new UpdateBar();
            updateBar.Dock = DockStyle.Fill;
            updateBar.Install.Click += async delegate { await InstallUpdate(); };
            updateBar.Page.Click += delegate { OpenReleasePage(); };
            updateBar.Later.Click += delegate { ShowUpdateBar(false); };
            updateHost = new Panel();
            updateHost.Dock = DockStyle.Top;
            updateHost.BackColor = Theme.Bg;
            // Abstand auch unten: beim Bildlauf verschwindet der Inhalt mit Luft unter der Leiste, nicht direkt an ihrer Kante
            updateHost.Padding = new Padding(Theme.P(28), Theme.P(16), Theme.P(28), Theme.P(12));
            updateHost.Height = Theme.P(16 + 12) + updateBar.Height;
            updateHost.Visible = false;
            updateHost.Controls.Add(updateBar);
            host.Controls.Add(updateHost);

            // Fortschrittsleiste: auf allen Seiten außer „Aufgaben“ (dort zeigt der Streifen den Stand)
            runBar = new RunBar();
            runBar.Dock = DockStyle.Fill;
            runBar.Show_.Click += delegate { ShowTasks(); };
            runBar.Cancel.Click += delegate { BatchRun.RequestCancel(); UpdateRunBar(); };
            runBar.Click += delegate { ShowTasks(); };
            runHost = new Panel();
            runHost.Dock = DockStyle.Top;
            runHost.BackColor = Theme.Bg;
            runHost.Padding = new Padding(Theme.P(28), Theme.P(16), Theme.P(28), Theme.P(12));
            runHost.Height = Theme.P(16 + 12) + runBar.Height;
            runHost.Visible = false;
            runHost.Controls.Add(runBar);
            host.Controls.Add(runHost);
            runTimer = new System.Windows.Forms.Timer();
            runTimer.Interval = 50;
            runTimer.Tick += delegate { UpdateRunBar(); };
            runTimer.Start();
            BatchRun.Finished += BatchFinished;

            // kurze Meldung oben im Inhalt (z. B. nach dem Speichern der Einstellungen), verschwindet nach einigen Sekunden
            noticeHost = new Panel();
            noticeHost.Dock = DockStyle.Top;
            noticeHost.BackColor = Theme.Bg;
            noticeHost.Padding = new Padding(Theme.P(28), Theme.P(12), Theme.P(28), Theme.P(12));
            noticeHost.Height = Theme.P(12 + 40 + 12);
            noticeHost.Visible = false;
            // einheitliche Info-/Statuszeile (Regel vom 21.12.2026): Erfolg nach 5 s weg, Hinweise, Warnungen und Fehler
            // bleiben, bis man sie anklickt oder eine neue Meldung kommt
            notice = new InfoLine();
            notice.Dock = DockStyle.Fill;
            notice.ClickToClear = true;
            notice.Cursor = Cursors.Hand;
            notice.Emptied += delegate { noticeHost.Visible = false; };
            noticeHost.Controls.Add(notice);
            host.Controls.Add(noticeHost);

            footer = new SignatureFooter();

            // Andockreihenfolge: Kopf und Footer ueber die volle Breite, dann Navigation, dann Inhalt
            Controls.Add(host);
            Controls.Add(navSpacer);
            Controls.Add(footer);
            Controls.Add(header);
            host.BringToFront();
            Controls.Add(nav); // nicht angedockt: liegt ausgeklappt über dem Inhalt
            nav.BringToFront();
            Resize += delegate { ApplyNav(); };
            footer.LocationChanged += delegate { ApplyNav(); };
            header.SizeChanged += delegate { ApplyNav(); };
            ApplyNav();

            ShowTasks();
            if (!Demo.Active)
            {
                SetupTray();
                Triggers.Finished += TriggerFinished;
                Triggers.Apply(Jobs);
                // Update-Prüfung still kurz nach jedem Start (abschaltbar im Info-Fenster), auch wenn Sync Pilot nur im
                // Infobereich startet – beim Start ohne die 20-Stunden-Sperre
                System.Windows.Forms.Timer updTimer = new System.Windows.Forms.Timer();
                updTimer.Interval = 15000;
                updTimer.Tick += async delegate { updTimer.Stop(); updTimer.Dispose(); await CheckForUpdates(false, true); };
                updTimer.Start();
                // läuft oft tagelang im Infobereich: alle 6 Stunden nachsehen, ob die Prüfung fällig ist (höchstens alle 20 Stunden)
                System.Windows.Forms.Timer updRepeat = new System.Windows.Forms.Timer();
                updRepeat.Interval = 6 * 60 * 60 * 1000;
                updRepeat.Tick += async delegate { await CheckForUpdates(false); };
                updRepeat.Start();

            }
        }

        // ---------- Infobereich (Hintergrundbetrieb) ----------

        void SetupTray()
        {
            tray = new NotifyIcon();
            tray.Icon = Icon;
            tray.Text = "Sync Pilot";
            ContextMenuStrip m = BuildTrayMenu();
            tray.ContextMenuStrip = m;
            // Linksklick (auch Doppelklick) auf das Symbol = "Öffnen", Rechtsklick = Menü
            tray.MouseClick += delegate (object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowFromTray(); };
            // Klick auf den Update-Hinweis startet das Update (Globale Richtlinien, Updates)
            tray.BalloonTipClicked += async delegate
            {
                if (!balloonIsUpdate || available == null) return;
                ShowFromTray();
                await InstallUpdate();
            };
            UpdateTray();

            // Ein zweiter Start von Sync Pilot holt dieses Fenster nach vorn bzw. übergibt Ordner aus dem Explorer
            if (!IsHandleCreated) CreateHandle();
            Listen("Local\\SyncPilot_Show", delegate { ShowFromTray(); CheckExplorer(); });
            Listen(ExplorerMenu.EventName, CheckExplorer);
            Listen(Shortcuts.EventName, delegate { ShowFromTray(); CheckPendingSync(); });
        }

        void Listen(string eventName, Action action)
        {
            Thread t = new Thread(delegate ()
            {
                try
                {
                    using (EventWaitHandle ev = Ipc.Event(eventName))
                        while (true)
                        {
                            ev.WaitOne();
                            if (IsDisposed) return;
                            try { BeginInvoke(action); } catch { return; }
                        }
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        bool explorerOpen;

        /// <summary>Im Explorer gewähltes Ordnerpaar übernehmen: Richtung wählen, Aufgabe anlegen, analysieren.</summary>
        public void CheckExplorer()
        {
            if (explorerOpen || Demo.Active) return;
            string a, b;
            if (!ExplorerMenu.TakePair(out a, out b)) return;
            explorerOpen = true;
            try
            {
                ShowFromTray();
                if (current != null && current.Busy)
                {
                    MessageBox.Show(this, L.T("Es läuft gerade noch ein Vorgang. Bitte die beiden Ordner danach erneut im Explorer wählen."),
                        "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                foreach (SyncJob j in Jobs)
                {
                    string ja = Paths.TryResolve(j.FolderA), jb = Paths.TryResolve(j.FolderB);
                    if (!(ExplorerMenu.Same(ja, a) && ExplorerMenu.Same(jb, b)) && !(ExplorerMenu.Same(ja, b) && ExplorerMenu.Same(jb, a))) continue;
                    DialogResult r = MessageBox.Show(this, L.F("Für diese beiden Ordner gibt es schon die Aufgabe {0}.\n\nJa = diese Aufgabe jetzt analysieren\nNein = trotzdem eine neue Aufgabe anlegen", L.Quote(j.Name)),
                        "Sync Pilot", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (r == DialogResult.Yes) { ShowAnalysis(j, false); return; }
                    if (r != DialogResult.No) return;
                    break;
                }
                using (PairDialog d = new PairDialog(a, b))
                {
                    DialogResult r = d.ShowDialog(this);
                    if (r != DialogResult.Yes && r != DialogResult.No) return;
                    SyncJob job = d.CreateJob(Jobs);
                    if (r == DialogResult.No) { Navigate(new EditView(this, job, true)); return; }
                    Jobs.Add(job);
                    SaveJobs();
                    ShowAnalysis(job, false);
                }
            }
            finally { explorerOpen = false; }
        }

        /// <summary>Verknüpfung "/sync": Aufgabe analysieren und gleich synchronisieren.</summary>
        public void CheckPendingSync()
        {
            if (Demo.Active) return;
            string id = Shortcuts.TakePending();
            if (id == null) return;
            // "A:" + ID: nach dem Neustart als Administrator nur analysieren (nicht gleich synchronisieren)
            bool analyzeOnly = id.StartsWith("A:");
            if (analyzeOnly) id = id.Substring(2);
            SyncJob job = Jobs.Find(j => j.Id == id) ?? Jobs.Find(j => string.Equals(j.Name, id, StringComparison.OrdinalIgnoreCase));
            if (job == null)
            {
                MessageBox.Show(this, L.T("Die Aufgabe dieser Verknüpfung gibt es nicht mehr."), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (job.Disabled)
            {
                MessageBox.Show(this, L.F("Die Aufgabe {0} ist deaktiviert.", L.Quote(job.Name)), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ShowAnalysis(job, !analyzeOnly);
        }

        /// <summary>Symbol im Infobereich zeigen, solange Hintergrundbetrieb an ist oder das Fenster versteckt ist.</summary>
        public void UpdateTray()
        {
            // "Beenden" steht immer unten direkt unter "Einstellungen", auch wenn das X das Programm schon beendet
            if (tray == null) return;
            tray.Visible = AppSettings.Current.Background || !Visible;
        }

        public void ShowFromTray()
        {
            startHidden = false;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            UpdateTray();
        }

        void ExitApp()
        {
            if (RemoteRun.SomeBusy &&
                MessageBox.Show(L.T("Am Handy wurde ein Abgleich gestartet, der noch läuft. Trotzdem beenden?"), "Sync Pilot",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            string[] busyNames = Triggers.BusyNames;
            if (busyNames.Length > 0 &&
                MessageBox.Show((busyNames.Length == 1
                        ? L.F("Der automatisch gestartete Abgleich {0} läuft noch.", L.Quote(busyNames[0]))
                        : L.F("Diese automatisch gestarteten Abgleiche laufen noch: {0}.", string.Join(", ", Array.ConvertAll(busyNames, n => L.Quote(n))))) +
                    "\n\n" + L.T("Abbrechen und beenden?"), "Sync Pilot",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            exitRequested = true;
            if (!Visible) Show();
            Close();
            if (!IsDisposed && Visible && !closeAfterCancel) exitRequested = false; // Beenden wurde abgebrochen
        }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
            }
            base.OnFormClosed(e);
        }

        void HookNavHover(Control c)
        {
            c.MouseEnter += delegate
            {
                if (!AppSettings.Current.NavPinned && !navOpen && !navHoverTimer.Enabled) navHoverTimer.Start();
            };
            c.MouseLeave += delegate
            {
                if (!nav.RectangleToScreen(nav.ClientRectangle).Contains(Cursor.Position)) navHoverTimer.Stop();
            };
        }

        FlatButton NavButton(string text, string glyph)
        {
            FlatButton b = new FlatButton(text, glyph, BtnKind.Nav);
            if (text.Length > 0) b.AccessibleName = text;
            nav.Controls.Add(b);
            return b;
        }

        /// <summary>
        /// Sprache wurde in den Einstellungen geändert: feste Texte des Hauptfensters (Navigation, Suche, Kopf, Infobereich,
        /// Hinweisleiste) neu setzen. Die Seiten selbst werden beim nächsten Aufruf neu aufgebaut.
        /// </summary>
        public void RefreshLanguage()
        {
            navTasks.Text = L.T("Aufgaben");
            navTasks.AccessibleName = navTasks.Text;
            navHistory.Text = L.T("Verlauf");
            navHistory.AccessibleName = navHistory.Text;
            navSettings.Text = L.T("Einstellungen");
            navSettings.AccessibleName = navSettings.Text;
            navQuit.Text = L.T("Beenden");
            navQuit.AccessibleName = L.T("Sync Pilot beenden (Strg+Q)");
            navMenu.AccessibleName = L.T("Navigation aus- bzw. einklappen");
            search.Box.AccessibleName = L.T("Aufgaben suchen");
            search.Cue = L.T("Aufgaben suchen") + " …";
            if (tray != null)
            {
                // Tray-Menü in der neuen Sprache neu aufbauen
                ContextMenuStrip old = trayMenu;
                tray.ContextMenuStrip = BuildTrayMenu();
                if (old != null) old.Dispose();
            }
            updateBar.Install.Text = L.T("Jetzt aktualisieren");
            updateBar.Page.Text = L.T("Release-Seite");
            updateBar.Later.Text = L.T("Später");
            if (available != null && updateHost.Visible) ShowUpdateBar(true);
            ApplyNav();
            header.Invalidate();
        }

        void SetNavPinned(bool pinned)
        {
            AppSettings.Current.NavPinned = pinned;
            AppSettings.Current.Save();
            navOpen = pinned;
            ApplyNav();
        }

        void ApplyNav()
        {
            if (navPin == null || header == null || footer == null) return;
            bool pinned = AppSettings.Current.NavPinned;
            bool open = pinned || navOpen;
            int full = Theme.P(230), compact = Theme.P(68);
            navSpacer.Width = pinned ? full : compact;
            int top = header.Bottom, h = Math.Max(0, footer.Top - header.Bottom);
            nav.SetBounds(0, top, open ? full : compact, h);
            nav.BringToFront();
            navPin.Visible = open;
            navPin.Glyph = pinned ? "\uE77A" : "\uE718";
            navPin.AccessibleName = pinned ? L.T("Navigation lösen (einklappbar)") : L.T("Navigation anpinnen");
            nav.Invalidate();
            LayoutNav();
        }

        void LayoutNav()
        {
            int x = Theme.P(10), w = nav.Width - Theme.P(20), h = navTasks.Height;
            int y = Theme.P(14);
            if (navMenu != null)
            {
                navMenu.SetBounds(x, y, Theme.P(48), h);
                navPin.SetBounds(nav.Width - Theme.P(10) - Theme.P(36), y + (h - Theme.P(36)) / 2, Theme.P(36), Theme.P(36));
                y += h + Theme.P(10);
            }
            navTasks.SetBounds(x, y, w, h);
            navHistory.SetBounds(x, y + h + Theme.P(4), w, h);
            int bottom = nav.Height - Theme.P(14);
            if (navQuit != null) // immer, direkt unter "Einstellungen" (Ein/Aus-Symbol)
            {
                navQuit.SetBounds(x, bottom - h, w, h);
                bottom -= h + Theme.P(4);
            }
            navSettings.SetBounds(x, bottom - h, w, h);
        }

        // Kopf: Programm-Icon, Name, Versions-Plakette (Klick oeffnet das Info-Fenster)
        /// <summary>Kurze Erklärung unter dem Programmnamen (wie in den anderen Programmen).</summary>
        public static string Subtitle { get { return L.T("Ordner abgleichen, sichern und spiegeln"); } }

        // Einheitlicher Kopf (Globale Richtlinien, Vorlage Wake on LAN): Icon links, daneben Name und Erklärung als Block
        // mittig zum Icon; Versions-Pille 12 × Skalierung rechts neben dem Namen (wie Wake on LAN), senkrecht mittig zum Namen
        void PaintHeader(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = Theme.Scale;
            int x = (int)(28 * k), iconTop = (int)(28 * k), icon = (int)(52 * k);
            if (appIcon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(appIcon, x, iconTop, icon, icon);
            }
            int tx = x + icon + (int)(18 * k);
            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            using (Font fTitle = new Font("Segoe UI Semibold", 17f))
            using (Font fSub = new Font("Segoe UI", 10f))
            using (Font fPill = new Font("Segoe UI", 10.5f * k, GraphicsUnit.Pixel))
            {
                Size ts = TextRenderer.MeasureText(g, "Sync Pilot", fTitle, Size.Empty, flags);
                Size ss = TextRenderer.MeasureText(g, Subtitle, fSub, Size.Empty, flags);
                int gap = (int)(4 * k);
                int top = iconTop + (icon - ts.Height - gap - ss.Height) / 2;
                TextRenderer.DrawText(g, "Sync Pilot", fTitle, new Point(tx, top), Theme.Text, flags);
                TextRenderer.DrawText(g, Subtitle, fSub, new Point(tx + (int)(1 * k), top + ts.Height + gap), Theme.TextDim, flags);

                // Versions-Plakette nach globaler Vorgabe (Referenz Wake on LAN ab 1.42, HeaderPanel): 12 neben dem Namen
                // (Textende, NoPadding), Höhe 21, Schrift 10,5 px, Innenabstand je 8, senkrecht mittig zum Namen;
                // Farben wie die Referenz (14 % bzw. 38 % Akzentfarbe); Klick öffnet das Info-Fenster
                string v = L.F("Version {0}", Ui.DisplayVersion);
                Size vs = TextRenderer.MeasureText(g, v, fPill, Size.Empty, flags);
                int ph = (int)Math.Round(21 * k), pw = vs.Width + (int)Math.Round(16 * k);
                Rectangle r = new Rectangle(tx + ts.Width + (int)Math.Round(12 * k), top + (ts.Height - ph) / 2, pw, ph);
                pill = r;
                Color fill = AccentColors.Mix(Theme.Accent, Theme.Bg, 0.14), border = AccentColors.Mix(Theme.Accent, Theme.Bg, 0.38);
                using (GraphicsPath p = Shapes.Rounded(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), (r.Height - 1) / 2f))
                {
                    using (SolidBrush b = new SolidBrush(pillHover ? border : fill)) g.FillPath(b, p);
                    using (Pen pen = new Pen(border)) g.DrawPath(pen, p);
                }
                TextRenderer.DrawText(g, v, fPill, r, Theme.AccentSoftText, flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this);
        }

        /// <summary>
        /// Beim Start: Aufgaben, die mit Administratorrechten laufen können, aber keinen passenden Prüfwert haben (noch nie
        /// bestätigt, z. B. nach dem Update, oder außerhalb von Sync Pilot geändert). Sie laufen mit Administratorrechten erst
        /// nach der Bestätigung. Einmal je Start fragen; bei Änderungen von außen warnen, Vorauswahl „Nein“.
        /// </summary>
        void CheckSeals()
        {
            if (Demo.Active || Jobs == null) return;
            List<SyncJob> fresh = new List<SyncJob>(), changed = new List<SyncJob>();
            foreach (SyncJob j in Jobs)
            {
                if (!JobSeal.Needed(j) || JobSeal.Valid(j)) continue;
                if (JobSeal.Stored(j.Id) == null) fresh.Add(j); else changed.Add(j);
            }
            if (fresh.Count == 0 && changed.Count == 0) return;
            // Alle Aufgaben, die bestätigt würden, müssen auch zu sehen sein: lange Listen in Teilen zu je 12 fragen
            // (sonst würde das Fenster höher als der Bildschirm). Geänderte zuerst.
            const int PageSize = 12;
            List<SyncJob> all = new List<SyncJob>(changed);
            all.AddRange(fresh);
            int pages = (all.Count + PageSize - 1) / PageSize;
            for (int p = 0; p < pages; p++)
            {
                List<SyncJob> page = all.Skip(p * PageSize).Take(PageSize).ToList();
                while (true)
                {
                    // Momentaufnahme VOR der Rückfrage: bestätigt wird genau dieser Stand
                    JobSeal.Snapshot snap;
                    try { snap = JobSeal.Capture(page); }
                    catch (JobSeal.SealFileException ex)
                    {
                        MessageBox.Show(this, L.T("Die Bestätigung konnte nicht gespeichert werden:") + "\n\n" + ex.Message + ".", "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    List<SyncJob> pageChanged = page.Where(x => changed.Contains(x)).ToList();
                    List<SyncJob> pageFresh = page.Where(x => fresh.Contains(x)).ToList();
                    StringBuilder t = new StringBuilder();
                    if (pages > 1) t.Append(L.F("Teil {0} von {1}", p + 1, pages) + "\n\n");
                    if (pageChanged.Count > 0)
                    {
                        t.Append(L.T("Diese Aufgaben oder ihre Skriptdateien wurden seit der letzten Bestätigung geändert:") + "\n");
                        foreach (SyncJob j in pageChanged)
                        {
                            // was sich geändert hat (nur bei Bestätigungen ab 1.151 bekannt), aus derselben
                            // Momentaufnahme, die bei „Ja“ gespeichert wird
                            string what = JobSeal.ChangedParts(j, snap);
                            t.Append("  \u2022 " + j.Name + (what != null ? " – " + L.F("Geändert: {0}.", what) : "") + "\n");
                        }
                        t.Append("\n" + L.T("Hast du das nicht selbst getan, kann es ein anderes Programm gewesen sein. Mit Administratorrechten laufen sie erst wieder, wenn du sie bestätigst. Bitte vorher öffnen und Ordner und Skripte prüfen.") + "\n\n");
                    }
                    if (pageFresh.Count > 0)
                    {
                        t.Append(Elevation.IsAdmin && fresh.Count > 1
                            ? L.T("Sync Pilot läuft als Administrator. Damit Aufgaben so laufen dürfen, müssen sie einmal bestätigt werden – noch nicht bestätigt sind:") + "\n"
                            : L.T("Diese Aufgaben können mit Administratorrechten laufen und sind dafür noch nicht bestätigt:") + "\n");
                        foreach (SyncJob j in pageFresh) t.Append("  \u2022 " + j.Name + "\n");
                        t.Append("\n");
                    }
                    t.Append(L.T("Jetzt bestätigen?"));
                    bool warn = pageChanged.Count > 0;
                    if (MessageBox.Show(this, t.ToString(), "Sync Pilot", MessageBoxButtons.YesNo,
                            warn ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
                            warn ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;
                    // während die Rückfrage offen war, geändert (z. B. Skriptdatei)? Dann nicht bestätigen, neu fragen
                    if (!JobSeal.Unchanged(snap, page))
                    {
                        MessageBox.Show(this, L.T("Seit der Anzeige wurde eine dieser Aufgaben oder eine ihrer Skriptdateien geändert. Es wurde nichts bestätigt – bitte die Angaben noch einmal prüfen."), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        continue;
                    }
                    string err = JobSeal.Save(snap);
                    if (err != null)
                    {
                        MessageBox.Show(this, L.T("Die Bestätigung konnte nicht gespeichert werden:") + "\n\n" + err, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    break;
                }
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            shownOnce = true;
            BeginInvoke(new Action(CheckExplorer));
            BeginInvoke(new Action(CheckPendingSync));
            BeginInvoke(new Action(ShowUpdateResult));
            BeginInvoke(new Action(CheckSeals));
            LayoutNav();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                search.Box.Focus();
                return true;
            }
            if (keyData == (Keys.Control | Keys.Q))
            {
                ExitApp();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---------- Navigation ----------

        public bool Navigate(BaseView v)
        {
            // eine laufende Analyse (liest nur) wird beim Verlassen still abgebrochen; nur ein laufender Abgleich hält die Seite
            if (current != null && current.Busy && !current.CancelForLeave())
            {
                MessageBox.Show(L.T("Es läuft gerade noch ein Vorgang. Bitte warten oder zuerst abbrechen."),
                    "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                v.Dispose();
                return false;
            }
            if (!ConfirmLeave())
            {
                v.Dispose();
                return false;
            }
            // stehende Hinweise, Warnungen und Fehler oben gehören zur bisherigen Seite; eine Erfolgsmeldung läuft aus
            if (notice != null && notice.HasText)
            {
                if (notice.Kind != InfoKind.Ok) ClearNotice();
                else notice.ForgetStanding();
            }
            host.SuspendLayout();
            BaseView old = current;
            current = v;
            v.Dock = DockStyle.Fill;
            host.Controls.Add(v);
            if (noticeHost != null) noticeHost.SendToBack();
            runHost.SendToBack();
            updateHost.SendToBack(); // Update-Hinweis zuerst andocken (oben), die Seite füllt den Rest
            UpdateRunBar();
            if (old != null)
            {
                host.Controls.Remove(old);
                old.Dispose();
            }
            host.ResumeLayout();
            navTasks.Selected = v.NavHighlight == "tasks";
            navHistory.Selected = v.NavHighlight == "history";
            navSettings.Selected = v.NavHighlight == "settings";
            search.Visible = v.NavKey == "tasks";
            if (search.Visible && search.Text.Length > 0) v.ApplySearch(search.Text);
            v.Focus();
            return true;
        }

        public void ShowTasks() { Navigate(new TasksView(this)); }

        /// <summary>
        /// Seite mit ungespeicherten Änderungen verlassen (Navigation, Fenster schließen)? Ohne Änderungen keine Rückfrage.
        /// Vorauswahl „Nein“ = auf der Seite bleiben.
        /// </summary>
        public bool ConfirmLeave()
        {
            if (current == null || !current.HasChanges) return true;
            if (!Visible) Show();
            string page = current.PageTitle.Length > 0 ? " " + L.Quote(current.PageTitle) : "";
            if (MessageBox.Show(this, L.F("Die Änderungen auf der Seite{0} sind noch nicht gespeichert.\n\nÄnderungen verwerfen?", page),
                    "Sync Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return false;
            current.DropChanges();
            return true;
        }
        public void ShowAnalysis(SyncJob job, bool autoSync)
        {
            if (job != null && !EnsureAdmin(new List<SyncJob> { job }, (autoSync ? "" : "A:") + job.Id)) return;
            Navigate(new AnalysisView(this, job, autoSync));
        }

        /// <summary>
        /// Aufgaben "mit Administratorrechten", Sync Pilot läuft ohne: als Administrator neu starten?
        /// true = weitermachen (schon Administrator oder bewusst ohne), false = abgebrochen bzw. Neustart läuft.
        /// pending: danach in der neuen Oberfläche starten (ID; "A:" + ID nur analysieren), null = nur neu starten.
        /// </summary>
        public bool EnsureAdmin(List<SyncJob> jobs, string pending)
        {
            if (Demo.Active || Elevation.IsAdmin) return true;
            List<string> names = new List<string>();
            foreach (SyncJob j in jobs) if (j.RunAsAdmin) names.Add(L.Quote(j.Name));
            if (names.Count == 0) return true;
            DialogResult r = MessageBox.Show(this,
                (names.Count == 1 ? L.F("Die Aufgabe {0} soll mit Administratorrechten laufen, Sync Pilot läuft aber ohne.", names[0]) : L.F("Die Aufgaben {0} sollen mit Administratorrechten laufen, Sync Pilot läuft aber ohne.", string.Join(", ", names.ToArray()))) + "\n\n" +
                L.T("Sync Pilot jetzt als Administrator neu starten?") + (pending == null ? " " + L.T("Danach bitte erneut starten.") : "") + "\n\n" +
                L.T("„Nein“ führt sie ohne Administratorrechte aus – Befehle wie net stop schlagen dann fehl."),
                "Sync Pilot", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.No) return true;
            if (r != DialogResult.Yes) return false;
            RestartAsAdmin(pending);
            return false;
        }

        /// <summary>Oberfläche mit Administratorrechten neu starten (Windows fragt nach); danach ggf. eine Aufgabe starten.</summary>
        public void RestartAsAdmin(string pending)
        {
            if (pending != null) Shortcuts.SetPending(pending);
            if (!Elevation.Restart(""))
            {
                if (pending != null) Shortcuts.TakePending();
                MessageBox.Show(this, L.T("Sync Pilot wurde nicht als Administrator gestartet – Windows hat nicht bestätigt."),
                    "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // die neue Oberfläche wartet, bis diese beendet ist
            exitRequested = true;
            if (!Visible) Show();
            Close();
        }
        public void ShowEdit(SyncJob job) { Navigate(new EditView(this, job)); }
        /// <summary>Protokoll eines Laufs grafisch; fromHistory: "Zurück" führt in den Verlauf, sonst zu den Aufgaben.</summary>
        public void ShowLog(HistoryEntry h, bool fromHistory) { if (h != null) Navigate(new LogView(this, h, fromHistory)); }

        // ---------- Updates (GitHub-Releases) ----------

        public void ShowInfo()
        {
            UpdateHooks hooks = new UpdateHooks();
            hooks.Status = UpdateState;
            hooks.Auto = delegate { return AppSettings.Current.UpdateCheck; };
            hooks.CheckNow = delegate { return CheckForUpdates(true); };
            hooks.CanInstall = delegate { return available != null && !string.IsNullOrEmpty(available.ZipUrl) && Updater.InstallBlocker() == null; };
            hooks.Install = async delegate { await InstallUpdate(); };
            hooks.OpenPage = OpenReleasePage;
            AboutDialog.ShowFor(this, hooks);
        }

        /// <summary>Screenshots: Info-Fenster zeigt einen geprüften Stand, keine Hinweisleiste.</summary>
        public static UpdateStatus DemoUpdateStatus
        {
            get { return new UpdateStatus(UpdateKind.Current, L.T("Aktuell"), L.F("Zuletzt geprüft {0}", L.Date(DateTime.Now))); }
        }

        string updateError, updateErrorMore; // Kurzmeldung bzw. technischer Originaltext (für „Details“)

        UpdateStatus UpdateState()
        {
            if (Demo.Active) return DemoUpdateStatus;
            DateTime lastCheck = AppSettings.Current.LastUpdateCheck;
            string last = lastCheck == DateTime.MinValue ? "" : L.F("Zuletzt geprüft {0}", L.Date(lastCheck.ToLocalTime()));
            if (available != null)
            {
                if (available.Problem != null)
                {
                    // neue Version da, aber nicht (gültig) signiert bzw. ohne passendes ZIP: wird nicht installiert
                    UpdateStatus unsigned = new UpdateStatus(UpdateKind.Available, L.F("Version {0} verfügbar", Ui.ShortVersion(available.Version)), available.Problem);
                    unsigned.More = available.ProblemDetail;
                    return unsigned;
                }
                return new UpdateStatus(UpdateKind.Available, L.F("Version {0} verfügbar", Ui.ShortVersion(available.Version)), last);
            }
            if (updateError == Updater.NoRelease) return new UpdateStatus(UpdateKind.Unknown, L.T("Nur Vorabversionen"), L.T("Noch keine fertige Version."));
            if (updateError != null)
            {
                UpdateStatus failed = new UpdateStatus(UpdateKind.Failed, L.T("Prüfung nicht möglich"), updateError);
                failed.More = updateErrorMore;
                return failed;
            }
            if (lastCheck == DateTime.MinValue) return new UpdateStatus(UpdateKind.Unknown, L.T("Noch nicht geprüft"), "");
            return new UpdateStatus(UpdateKind.Current, L.T("Aktuell"), last);
        }

        // Neueste Version auf GitHub abfragen. Beim Start (manual = false) höchstens alle 20 Stunden und still.
        bool updateRunning;

        // Ergebnis einer Prüfung von Hand nur im Info-Fenster; im Hauptfenster erscheint nur bei neuer Version etwas
        /// <summary>
        /// Fehler der Update-Prüfung aufteilen: feste Kurzmeldung (zweite Zeile im Info-Fenster) und technischer
        /// Originaltext (hinter „Details“). Unbekannte Fehler: nur „Details“.
        /// </summary>
        public static void UpdateCheckError(Exception ex, out string brief, out string more)
        {
            more = ex.Data["Detail"] as string;
            string msg = ex.Message ?? "";
            if (msg == Updater.NoRelease || msg == L.T("Antwort unlesbar.") || more != null) { brief = msg; return; }
            brief = ""; // unbekannt: kein doppeltes „Prüfung fehlgeschlagen.“, der Text steht unter „Details“
            more = msg.Length > 0 ? msg : ex.GetType().Name;
        }

        Task<UpdateStatus> CheckForUpdates(bool manual) { return CheckForUpdates(manual, false); }

        async Task<UpdateStatus> CheckForUpdates(bool manual, bool atStart)
        {
            if (Demo.Active || updateRunning) return UpdateState(); // Screenshots: keine Prüfung
            AppSettings st = AppSettings.Current;
            if (!manual && (!st.UpdateCheck || (!atStart && (DateTime.UtcNow - st.LastUpdateCheck.ToUniversalTime()).TotalHours < 20))) return UpdateState();
            updateRunning = true;
            try
            {
                ReleaseInfo release = await Task.Run(() => Updater.GetLatest());
                updateError = null;
                updateErrorMore = null;
                st.LastUpdateCheck = DateTime.UtcNow;
                st.Save();
                if (Updater.IsNewer(release.Version))
                {
                    available = release;
                    ShowUpdateBar(true);
                    // „Automatisch aktualisieren“: gleich installieren (bzw. sobald nichts mehr läuft), ohne Hinweis vorher
                    if (st.AutoUpdate && !manual && Updater.InstallBlocker() == null && !string.IsNullOrEmpty(release.ZipUrl))
                    {
                        BeginInvoke(new Action(TryAutoUpdate));
                        return UpdateState();
                    }
                    // Hinweis am Infobereich, einmal je Version und Programmstart; Klick startet das Update
                    if (tray != null && tray.Visible && balloonShownFor != release.Version)
                    {
                        balloonShownFor = release.Version;
                        balloonIsUpdate = true;
                        tray.ShowBalloonTip(10000, L.F("Sync Pilot {0} ist verfügbar", Ui.ShortVersion(release.Version)),
                            L.T("Klicken, um das Update zu installieren."), ToolTipIcon.Info);
                    }
                }
                else
                {
                    available = null;
                    ShowUpdateBar(false);
                }
            }
            catch (Exception ex)
            {
                // automatisch: still (nur im Info-Fenster sichtbar); von Hand: Fehlermeldung im Info-Fenster
                UpdateCheckError(ex, out updateError, out updateErrorMore);
            }
            finally { updateRunning = false; }
            return UpdateState();
        }

        void ShowUpdateBar(bool show)
        {
            show = show && available != null;
            if (show)
            {
                updateBar.SetAvailable(Ui.ShortVersion(available.Version), Ui.DisplayVersion);
                string blocker = Updater.InstallBlocker();
                // im Projektordner wird nie ersetzt: "Jetzt aktualisieren" öffnet dort die Release-Seite
                updateBar.Install.Enabled = true;
                updateTips.SetToolTip(updateBar.Install, blocker != null ? blocker + " " + L.T("Öffnet die Release-Seite.") :
                    L.T("ZIP herunterladen, Sync Pilot beenden, EXE und Anleitungen ersetzen und neu starten.\r\nEinstellungen bleiben erhalten."));
            }
            bool wasVisible = updateHost.Visible;
            updateHost.Visible = show;
            // Fenster um die Leiste vergrößern, soweit der Bildschirm reicht – und beim Ausblenden um genau diesen Betrag
            // wieder verkleinern (sonst wächst das Fenster mit jedem neuen Hinweis; Regel vom 03.12.2026)
            if (show && !wasVisible && WindowState == FormWindowState.Normal)
            {
                Rectangle area = Screen.FromControl(this).WorkingArea;
                int grow = Math.Min(updateHost.Height, Math.Max(0, area.Bottom - Bottom));
                if (grow > 0) { Height += grow; barGrow = grow; }
            }
            else if (!show && wasVisible && barGrow > 0)
            {
                if (WindowState == FormWindowState.Normal) Height = Math.Max(MinimumSize.Height, Height - barGrow);
                barGrow = 0;
            }
            updateHost.SendToBack(); // zuerst andocken: oben über der Seite
        }

        /// <summary>Um so viel ist das Fenster für die Hinweisleiste gewachsen (0 = nicht vergrößert).</summary>
        int barGrow;

        // ---------- Fenstergröße und -position (Globale Richtlinien vom 03.12.2026, Vorlage Wake on LAN 1.91) ----------

        /// <summary>Layout-Version der gespeicherten Fenstergröße: eine höhere Zahl verwirft gespeicherte Werte einmal.</summary>
        const int WindowLayout = 1;
        readonly System.Windows.Forms.Timer sizeSave = new System.Windows.Forms.Timer();
        FormWindowState lastState = FormWindowState.Normal;
        bool shownOnce;

        static int ScalePercent { get { return (int)Math.Round(Theme.Scale * 100); } }

        /// <summary>Standardgröße 1440 × 940, höchstens 90 % des Arbeitsbereichs.</summary>
        static Size DefaultWindowSize(Rectangle wa)
        {
            return new Size(Math.Min(Theme.P(1440), wa.Width * 9 / 10), Math.Min(Theme.P(940), wa.Height * 9 / 10));
        }

        /// <summary>
        /// Start: gespeicherte Größe (skalierungsunabhängig, auf Arbeitsbereich und Mindestgröße begrenzt), mittig auf dem
        /// Bildschirm, auf dem das Fenster zuletzt war; fehlt er (oder beim ersten Start): Bildschirm mit dem Mauszeiger.
        /// Mit „Fensterposition merken“ an der gespeicherten Stelle. Screenshots: immer Standard.
        /// </summary>
        void PlaceWindow()
        {
            AppSettings s = AppSettings.Current;
            bool keep = !Demo.Active && s.WindowLayout == WindowLayout && s.WindowWidth > 0 && s.WindowHeight > 0;
            Screen screen = Screen.FromPoint(Cursor.Position);
            if (!Demo.Active && !string.IsNullOrEmpty(s.WindowScreen))
                foreach (Screen sc in Screen.AllScreens)
                    if (string.Equals(sc.DeviceName, s.WindowScreen, StringComparison.OrdinalIgnoreCase)) { screen = sc; break; }
            Rectangle wa = screen.WorkingArea;
            Size want = DefaultWindowSize(wa);
            double f = s.WindowScale > 0 ? (double)ScalePercent / s.WindowScale : 1;
            if (keep) want = new Size((int)Math.Round(s.WindowWidth * f), (int)Math.Round(s.WindowHeight * f));
            Size = new Size(Math.Max(MinimumSize.Width, Math.Min(want.Width, wa.Width)), Math.Max(MinimumSize.Height, Math.Min(want.Height, wa.Height)));
            StartPosition = FormStartPosition.Manual;
            Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
            if (keep && s.WindowRememberPosition && string.Equals(screen.DeviceName, s.WindowScreen, StringComparison.OrdinalIgnoreCase))
            {
                int x = wa.X + (int)Math.Round(s.WindowX * f), y = wa.Y + (int)Math.Round(s.WindowY * f);
                x = Math.Max(wa.Left, Math.Min(x, wa.Right - Width));
                y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - Height));
                Location = new Point(x, y);
            }
            if (keep && s.WindowMaximized) WindowState = FormWindowState.Maximized;
            lastState = WindowState;
            // auch beim Ziehen speichern (etwa 1 s danach), damit nach einem Absturz nicht die alte Größe zurückkommt
            sizeSave.Interval = 1000;
            sizeSave.Tick += delegate { sizeSave.Stop(); SaveWindowSize(); };
            ResizeEnd += delegate { if (!Demo.Active) { sizeSave.Stop(); sizeSave.Start(); } };
            SizeChanged += delegate
            {
                if (Demo.Active || !IsHandleCreated || WindowState == lastState) return;
                lastState = WindowState; // Maximieren/Wiederherstellen
                if (WindowState != FormWindowState.Minimized) { sizeSave.Stop(); sizeSave.Start(); }
            };
        }

        /// <summary>
        /// Größe (normale Größe ohne Hinweisleiste), „maximiert“, Bildschirm und Position sichern. Nur lokal in den
        /// Einstellungen, zählt nicht als ungespeicherte Änderung. Minimiert bleibt der bisherige Stand.
        /// </summary>
        public void SaveWindowSize()
        {
            if (Demo.Active || !IsHandleCreated || !shownOnce || WindowState == FormWindowState.Minimized) return;
            AppSettings s = AppSettings.Current;
            bool maximized = WindowState == FormWindowState.Maximized;
            Rectangle normal = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            Screen scr = maximized ? Screen.FromControl(this) : Screen.FromRectangle(normal);
            int x = normal.X - scr.WorkingArea.X, y = normal.Y - scr.WorkingArea.Y;
            int w = normal.Width, h = normal.Height;
            // ohne die Höhe der Hinweisleiste, sonst kommt das Fenster nach dem Update-Neustart größer zurück
            if (barGrow > 0) h = Math.Max(MinimumSize.Height, h - barGrow);
            if (s.WindowLayout == WindowLayout && s.WindowWidth == w && s.WindowHeight == h && s.WindowMaximized == maximized &&
                string.Equals(s.WindowScreen, scr.DeviceName, StringComparison.Ordinal) && s.WindowX == x && s.WindowY == y &&
                s.WindowScale == ScalePercent) return;
            s.WindowLayout = WindowLayout;
            s.WindowWidth = w;
            s.WindowHeight = h;
            s.WindowMaximized = maximized;
            s.WindowScreen = scr.DeviceName;
            s.WindowX = x;
            s.WindowY = y;
            s.WindowScale = ScalePercent;
            s.Save();
        }

        /// <summary>Einstellungen › Fenster › „Standardgröße wiederherstellen“: Standardgröße, mittig auf dem aktuellen Bildschirm.</summary>
        public void ResetWindowSize()
        {
            WindowState = FormWindowState.Normal;
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            Size def = DefaultWindowSize(wa);
            int bar = updateHost != null && updateHost.Visible ? updateHost.Height : 0;
            Size = new Size(def.Width, Math.Min(def.Height + bar, wa.Height));
            barGrow = bar > 0 ? Math.Max(0, Height - def.Height) : 0;
            Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
            SaveWindowSize();
        }

        readonly ModernToolTip updateTips = new ModernToolTip();
        Panel noticeHost;
        InfoLine notice;

        /// <summary>Kurze Meldung oben im Inhalt (ok = Erfolg, sonst Warnung); Klick blendet sie aus.</summary>
        public void ShowNotice(string text, bool ok)
        {
            ShowNotice(text, ok ? InfoKind.Ok : InfoKind.Warn);
        }

        /// <summary>
        /// Meldung oben über die Inhaltsbreite (für Seiten ohne „Abbrechen“/„Speichern“; dort steht die Zeile links neben
        /// den Knöpfen). Erfolg verschwindet nach 5 Sekunden, danach erscheint wieder die Meldung davor.
        /// </summary>
        public void ShowNotice(string text, InfoKind kind)
        {
            notice.Show(text, kind);
            noticeHost.Visible = true;
            noticeHost.SendToBack();
            runHost.SendToBack();
            updateHost.SendToBack();
        }

        /// <summary>Meldung oben ausblenden (z. B. beim Wechsel auf eine Seite mit eigener Statuszeile).</summary>
        public void ClearNotice()
        {
            if (notice != null) notice.Clear();
            if (noticeHost != null) noticeHost.Visible = false;
        }
        ContextMenuStrip trayMenu;
        string balloonShownFor;   // Hinweis am Infobereich: einmal je Version und Programmstart
        bool balloonIsUpdate;

        /// <summary>
        /// Tray-Menü (einheitlicher Aufbau, Globale Richtlinien 03.12.2026, Vorlage Wake on LAN 1.91): Kopf mit Status |
        /// Öffnen, Einstellungen | Alle synchronisieren | Mit Windows starten | Update, Info, Beenden.
        /// </summary>
        ContextMenuStrip BuildTrayMenu()
        {
            ModernMenuBuilder b = new ModernMenuBuilder(this);
            ContextMenuStrip menu = b.CreateMenu();
            trayMenu = menu;
            string version = "v" + Ui.DisplayVersion;
            MenuHeader head = new MenuHeader(b.Theme, b.Scale, appIcon);
            head.Title = "Sync Pilot";
            head.Version = version;
            head.Badge = !Demo.Active && Elevation.IsAdmin ? "ADMIN" : null; // läuft mit Administratorrechten
            menu.Items.Add(head);
            menu.Items.Add(new ToolStripSeparator());
            // "Öffnen" fett: dasselbe wie ein Klick auf das Symbol
            GlyphMenuItem open = b.Item(L.T("Öffnen"), MenuHelper.Open, ShowFromTray);
            open.Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add(open);
            menu.Items.Add(b.Item(L.T("Einstellungen") + " \u2026", MenuHelper.Settings, delegate { ShowFromTray(); Navigate(new SettingsView(this)); }));
            menu.Items.Add(new ToolStripSeparator());
            // Funktion: alle Aufgaben synchronisieren (mit der gewohnten Rückfrage auf der Seite „Aufgaben“)
            GlyphMenuItem all = b.Item(L.T("Alle synchronisieren") + " \u2026", MenuHelper.Sync, TraySyncAll);
            menu.Items.Add(all);
            menu.Items.Add(new ToolStripSeparator());
            // Mit Windows starten (gleicher Schalter wie unter Einstellungen › Start und Hintergrund), gilt sofort
            GlyphMenuItem autostart = null;
            autostart = b.Item(L.T("Mit Windows starten"), MenuHelper.Startup, delegate
            {
                ToggleAutostart();
                autostart.ToggleOn = AppSettings.Current.Autostart; // Menü bleibt offen: Schalter sofort neu zeichnen
                autostart.Invalidate();
            });
            autostart.IsToggle = true;
            autostart.ShortcutKeyDisplayString = "\u2007\u2007\u2007\u2007\u2007\u2007"; // Platz rechts für den Schalter
            menu.Items.Add(autostart);
            menu.Items.Add(new ToolStripSeparator());
            // fett "Update auf x installieren …" (nur bei neuer Version) über "Info"
            GlyphMenuItem update = b.Item(L.F("Update auf {0} installieren", "") + " \u2026", MenuHelper.Download, async delegate
            {
                ShowFromTray();
                await InstallUpdate();
            });
            update.Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add(update);
            menu.Items.Add(b.Item(L.T("Info über Sync Pilot"), MenuHelper.Info, ShowInfo));
            menu.Items.Add(b.Item(L.T("Beenden"), MenuHelper.Power, ExitApp));
            menu.Opening += delegate
            {
                bool on = available != null && !updating;
                update.Visible = on;
                if (on) update.Text = L.F("Update auf {0} installieren", Ui.ShortVersion(available.Version)) + " \u2026";
                // neue Version auch im Kopf: "v1.123 → 1.124" in Akzentfarbe
                head.VersionHighlight = on;
                head.Version = on ? version + " \u2192 " + Ui.ShortVersion(available.Version) : version;
                TrayStatus(head);
                head.Size = head.GetPreferredSize(Size.Empty);
                all.Enabled = Jobs.Exists(j => !j.Disabled);
                autostart.ToggleOn = AppSettings.Current.Autostart;
            };
            return menu;
        }

        /// <summary>Status im Kopf des Tray-Menüs: nur, was auch im Hintergrund stimmt.</summary>
        void TrayStatus(MenuHeader head)
        {
            AppSettings s = AppSettings.Current;
            int auto = Jobs.Count(j => !j.Disabled && (j.Schedule != ScheduleKind.Manuell || j.HasEvents));
            if (BatchRun.Active || Triggers.SomeBusy || RemoteRun.SomeBusy || (current != null && current.Busy))
            { head.Status = L.T("Abgleich läuft"); head.StatusColor = MenuHeader.StatusActive; }
            else if (s.WebEnabled && !WebServer.Running)
            { head.Status = L.T("Handy-Zugriff nicht gestartet"); head.StatusColor = MenuHeader.StatusAttention; }
            else if (auto > 0)
            { head.Status = L.F(auto == 1 ? "1 Aufgabe läuft automatisch" : "{0} Aufgaben laufen automatisch", auto); head.StatusColor = MenuHeader.StatusActive; }
            else
            { head.Status = L.T("Keine automatischen Aufgaben"); head.StatusColor = MenuHeader.StatusOff; }
        }

        /// <summary>Tray-Menü: "Mit Windows starten" umschalten (gilt sofort, ohne „Speichern“).</summary>
        void ToggleAutostart()
        {
            if (Demo.Active) return;
            AppSettings s = AppSettings.Current;
            s.Autostart = !s.Autostart;
            s.Save();
            s.ApplyAutostart();
        }

        /// <summary>Tray-Menü: „Alle synchronisieren …“ – Fenster zeigen, Seite „Aufgaben“, dort mit Rückfrage starten.</summary>
        void TraySyncAll()
        {
            ShowFromTray();
            if (!(current is TasksView)) ShowTasks();
            TasksView tv = current as TasksView;
            if (tv != null) tv.RunAll();
        }

        void OpenReleasePage()
        {
            Ui.Open(available != null && !string.IsNullOrEmpty(available.PageUrl) ? available.PageUrl : Updater.ReleasesPage);
        }

        System.Windows.Forms.Timer autoUpdateRetry;

        /// <summary>Einstellungen: „Automatisch aktualisieren“ wurde eingeschaltet – ist schon eine neue Version bekannt, gleich versuchen.</summary>
        public void AutoUpdateEnabled()
        {
            if (available != null) TryAutoUpdate();
        }

        /// <summary>
        /// Automatisches Update: nur, wenn gerade kein Abgleich läuft und keine Seite ungespeicherte Änderungen hat –
        /// sonst alle 5 Minuten erneut versuchen.
        /// </summary>
        void TryAutoUpdate()
        {
            if (available == null || updating || !AppSettings.Current.AutoUpdate) return;
            bool busy = (current != null && current.Busy) || BatchRun.Active || RemoteRun.SomeBusy || Triggers.SomeBusy ||
                        (current != null && current.HasChanges) || DialogOpen();
            if (busy)
            {
                if (autoUpdateRetry == null)
                {
                    autoUpdateRetry = new System.Windows.Forms.Timer();
                    autoUpdateRetry.Interval = 5 * 60 * 1000;
                    autoUpdateRetry.Tick += delegate { autoUpdateRetry.Stop(); TryAutoUpdate(); };
                }
                autoUpdateRetry.Stop();
                autoUpdateRetry.Start();
                return;
            }
            BeginInvoke(new Action(async delegate { await InstallUpdate(true); }));
        }

        /// <summary>Ist gerade ein Dialog offen (Bearbeiten, Info-Fenster, Meldung …)? Dann nicht mittendrin beenden.</summary>
        static bool DialogOpen()
        {
            foreach (Form f in Application.OpenForms)
                if (f.Visible && f.Modal) return true;
            return false;
        }

        Task InstallUpdate() { return InstallUpdate(false); }

        async Task InstallUpdate(bool automatic)
        {
            if (updating || available == null) return;
            if (Updater.Busy)
            {
                if (!automatic) MessageBox.Show(this, Updater.Running, "Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // nicht (gültig) signiert oder ohne passendes ZIP: nur die Release-Seite anbieten, automatisch nie installieren
            if (available.Problem != null || string.IsNullOrEmpty(available.ZipUrl))
            {
                if (automatic) return;
                if (MessageBox.Show(this, L.F("Sync Pilot installiert dieses Update nicht: {0}", available.Problem ?? Updater.NoZip) +
                        (string.IsNullOrEmpty(available.ProblemDetail) ? "" : "\n\n" + available.ProblemDetail) + "\n\n" + L.T("Release-Seite auf GitHub öffnen?"),
                        "Update", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                    OpenReleasePage();
                return;
            }
            if ((current != null && current.Busy) || BatchRun.Active || RemoteRun.SomeBusy || Triggers.SomeBusy)
            {
                if (automatic) { TryAutoUpdate(); return; }
                MessageBox.Show(this, L.T("Es läuft gerade ein Abgleich. Bitte warten, bis er fertig ist, und dann aktualisieren."), "Update",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Updater.QuietCleanup();
            string blocker = Updater.InstallBlocker();
            if (blocker == Updater.PendingText)
            {
                // früheres Update nicht abgeschlossen: erst die vorherige Version wiederherstellen (nur von Hand)
                if (!automatic && Updater.OfferRepair(this, !Visible)) ExitForUpdate(false);
                return;
            }
            if (blocker != null) { if (!automatic) OpenReleasePage(); return; }
            if (!automatic && MessageBox.Show(this, L.F("Sync Pilot wird beendet, auf Version {0} aktualisiert und neu gestartet. Einstellungen bleiben erhalten.", Ui.ShortVersion(available.Version)),
                    "Update", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;
            updating = true;
            // ab jetzt keine neuen Abgleiche (Oberfläche, Handy, Überwachung); ein gerade gestarteter läuft zu Ende,
            // bevor das Update-Skript startet – sonst bliebe beim Beenden z. B. die Sperrdatei liegen
            Runner.CloseGate();
            foreach (FlatButton b in new FlatButton[] { updateBar.Install, updateBar.Page, updateBar.Later }) b.Enabled = false;
            string text = updateBar.Text;
            bool exiting = false;
            try
            {
                while (RunsBusy())
                {
                    updateBar.Text = L.T("Update wartet, bis der laufende Abgleich fertig ist …");
                    await Task.Delay(1000);
                }
                ReleaseInfo rel = available;
                bool hidden = !Visible; // im Infobereich: nach dem Update wieder dort starten
                await Updater.Install(rel, delegate (int percent)
                {
                    try { BeginInvoke(new Action(delegate { updateBar.Text = L.F("Lade Version {0} … {1} %", Ui.ShortVersion(rel.Version), percent); })); } catch { }
                }, hidden);
                updateBar.Text = L.T("Update wird installiert – Sync Pilot startet gleich neu.");
                exiting = true;
                ExitForUpdate(automatic);
                if (!IsDisposed && !exitRequested) exiting = false; // Beenden abgebrochen: Abgleiche wieder zulassen
            }
            catch (Exception ex)
            {
                if (automatic)
                {
                    // automatisch: keine Meldung mitten in der Arbeit – Hinweisleiste bleibt, Fehler steht im Info-Fenster
                    UpdateCheckError(ex, out updateError, out updateErrorMore);
                    updateBar.Text = text;
                    foreach (FlatButton b in new FlatButton[] { updateBar.Install, updateBar.Page, updateBar.Later }) b.Enabled = true;
                    return;
                }
                string detail = ex.Data["Detail"] as string;
                MessageBox.Show(this, ex.Message + (detail != null ? "\n\n" + detail : ""), "Update", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                updateBar.Text = text;
                foreach (FlatButton b in new FlatButton[] { updateBar.Page, updateBar.Later }) b.Enabled = true;
                updateBar.Install.Enabled = true;
            }
            finally
            {
                updating = false;
                if (!exiting) Runner.OpenGate();
            }
        }

        /// <summary>Läuft in diesem Programm gerade ein Abgleich (Oberfläche, Handy, Überwachung)?</summary>
        bool RunsBusy()
        {
            return Runner.ActiveRuns > 0 || BatchRun.Active || (current != null && current.Busy) || RemoteRun.SomeBusy || Triggers.SomeBusy;
        }

        /// <summary>Ganz beenden (nicht nur in den Infobereich), damit das Hilfsskript die EXE ersetzen kann.</summary>
        void ExitForUpdate(bool automatic)
        {
            SaveWindowSize(); // vor dem Update-Neustart
            exitRequested = true;
            closeAfterCancel = false;
            if (!Visible) { if (automatic) startHidden = true; Show(); } // automatisch: Fenster nicht aufblitzen lassen
            Close();
        }

        // nach dem Neustart durch das Hilfsskript: Ergebnis zeigen. Meldungen ohne Pfade und Technik, die Einzelheiten
        // stehen im Fehlerprotokoll (Protokollordner, Update-Fehler.txt).
        void ShowUpdateResult()
        {
            if (!AfterUpdate) return;
            AfterUpdate = false;
            string result = Updater.LastResult(AfterUpdateAttempt);
            if (result == null) return;
            if (result.StartsWith("OK"))
            {
                string v = result.Substring(2).Trim();
                if (tray != null) { balloonIsUpdate = false; tray.ShowBalloonTip(6000, "Sync Pilot", L.F("Update auf Version {0} installiert.", Ui.ShortVersion(v)), ToolTipIcon.Info); }
                return;
            }
            Updater.ErrorLog(result);
            if (result.StartsWith("ZURUECK"))
            {
                if (tray != null) { balloonIsUpdate = false; tray.ShowBalloonTip(6000, "Sync Pilot", L.T("Vorherige Version wiederhergestellt."), ToolTipIcon.Info); }
                return;
            }
            MessageBox.Show(this, L.T("Update nicht installiert – die bisherige Version läuft weiter. Einzelheiten stehen im Fehlerprotokoll."),
                "Update", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // Automatisch (bei einem Ereignis) gestarteter Lauf ist fertig: Ansicht auffrischen, Fehler melden
        void TriggerFinished(SyncJob job, HistoryEntry h, string reason)
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (current != null && !current.Busy)
                    {
                        if (current.NavKey == "tasks") ShowTasks();
                        else if (current.NavKey == "history") Navigate(new HistoryView(this));
                    }
                    if (tray != null && !h.Cancelled && (!h.IsOk || (h.Result ?? "").StartsWith("Stand fehlte")))
                    {
                        balloonIsUpdate = false;
                        tray.ShowBalloonTip(5000, "Sync Pilot: " + job.Name, reason + " – " + (h.Result != null ? LogText.T(h.Result) : L.T("Fehler")), ToolTipIcon.Warning);
                    }
                }));
            }
            catch { }
        }

        public void SaveJobs()
        {
            Triggers.Apply(Jobs);
            try { Store.SaveJobs(Jobs); }
            catch (Exception ex)
            {
                MessageBox.Show(L.T("Speichern fehlgeschlagen:") + "\n" + ex.Message, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void DeleteJob(SyncJob job)
        {
            BatchRun.Remove(job.Id);
            Scheduler.Remove(job);
            StateStore.Delete(job.Id);
            Jobs.Remove(job);
            SaveJobs();
        }

        public void ViewIdle()
        {
            if (closeAfterCancel && !BatchRun.Active && (current == null || !current.Busy)) BeginInvoke(new Action(Close));
        }

        /// <summary>
        /// Fortschrittsleiste oben: Stand von „Alle synchronisieren“ usw. (mit Abbrechen) bzw. Läufe von Zeitplan,
        /// Ereignis oder Handy. Auf der Seite „Aufgaben“ ausgeblendet – dort zeigt der Streifen den Stand.
        /// </summary>
        void UpdateRunBar()
        {
            if (runHost == null || IsDisposed) return;
            bool viewBusy = current != null && current.Busy;
            string l1 = null, l2 = "";
            double frac = -1;
            bool batch = BatchRun.Active;
            if (batch)
            {
                int d, t;
                BatchRun.Progress(out d, out t);
                l1 = BatchRun.Cancelling ? L.T("Wird abgebrochen …") : BatchRun.Status;
                string prefix = t > 1 ? L.F("Aufgabe {0} von {1}", Math.Min(d + 1, t), t) : null;
                if (t > 1)
                {
                    l2 = prefix;
                    frac = (double)d / t;
                }
                // genauer Stand der laufenden Aufgabe: Phase, Einträge, Bytes, Tempo, Restzeit, Laufzeit
                LiveProgress lp = BatchRun.Cancelling ? null : LiveProgress.For(BatchRun.CurrentId);
                if (lp != null) DescribeLive(lp, prefix, ref l1, ref l2, ref frac);
            }
            else if (!viewBusy)
            {
                // Läufe ohne eigene Anzeige: etwa alle halbe Sekunde nachsehen
                if (runTicks++ % 10 == 0)
                {
                    SyncJob[] running = Jobs.Where(j => Runner.IsRunning(j.Id) || LiveProgress.For(j.Id) != null).ToArray();
                    runBackground = running.Length == 0 ? null : string.Join(", ", running.Select(j => j.Name).ToArray());
                    runBackgroundId = running.Length == 1 ? running[0].Id : null;
                }
                if (runBackground != null)
                {
                    l1 = L.F("Läuft: {0}", runBackground);
                    l2 = L.T("Gestartet durch Zeitplan, Ereignis oder Handy");
                    // läuft er in diesem Prozess (Zeitplan, Ereignis, Handy), gibt es den genauen Stand
                    LiveProgress lp = LiveProgress.For(runBackgroundId);
                    if (lp != null) DescribeLive(lp, null, ref l1, ref l2, ref frac);
                }
            }
            bool show = l1 != null && current != null && current.NavKey != "tasks";
            if (show)
            {
                runBar.Cancel.Visible = batch;
                runBar.Cancel.Enabled = batch && !BatchRun.Cancelling;
                runBar.SetState(l1, l2, frac);
                runBar.Step();
            }
            if (show != runHost.Visible)
            {
                runHost.Visible = show;
                if (show)
                {
                    runBar.PerformLayout();
                    if (noticeHost != null) noticeHost.SendToBack();
                    runHost.SendToBack();
                    if (updateHost.Visible) updateHost.SendToBack();
                }
            }
        }

        string runBackgroundId;

        /// <summary>Zwei Zeilen und Anteil aus dem Fortschritt der laufenden Aufgabe (sonst bleibt die bisherige Anzeige).</summary>
        public static void DescribeLive(LiveProgress lp, string prefix, ref string l1, ref string l2, ref double frac)
        {
            string a, b;
            double f;
            lp.Describe(prefix, out a, out b, out f);
            if (a == null) return;
            l1 = a;
            l2 = b;
            frac = f;
        }

        /// <summary>„Alle synchronisieren“ usw. ist fertig: Ergebnis zeigen, ggf. herunterfahren bzw. Fenster schließen.</summary>
        void BatchFinished(string text, bool cancelled, bool all)
        {
            if (IsDisposed) return;
            UpdateRunBar();
            TasksView tv = current as TasksView;
            if (tv != null) tv.BatchEnded(text);
            else ShowNotice(text, BatchRun.LastOk);
            UpdateTray();
            if (closeAfterCancel) { ViewIdle(); return; }
            // Einstellung "Nach „Alle synchronisieren“": herunterfahren bzw. schlafen legen (mit Countdown)
            if (!cancelled && all) PowerAfter.Offer(this, AppSettings.Current.AfterAll);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Fenstergröße sichern (auch beim Wechsel in den Infobereich und vor dem Update-Neustart)
            SaveWindowSize();
            // ungespeicherte Änderungen: erst nachfragen (nicht beim Abmelden/Herunterfahren von Windows)
            if (e.CloseReason == CloseReason.UserClosing && current != null && current.HasChanges)
            {
                if (!ConfirmLeave())
                {
                    e.Cancel = true;
                    exitRequested = false;
                    closeAfterCancel = false;
                    return;
                }
                // Fenster geht nur in den Infobereich: verworfene Werte nicht stehen lassen
                if (!exitRequested && tray != null && AppSettings.Current.Background) ShowTasks();
            }
            // Fenster schließen = im Infobereich weiterlaufen (außer bei "Beenden" oder Windows-Abmeldung)
            if (!exitRequested && tray != null && e.CloseReason == CloseReason.UserClosing && AppSettings.Current.Background)
            {
                e.Cancel = true;
                // Läuft gerade ein Abgleich, nicht stillschweigend verschwinden: Hinweis, dass Sync Pilot im
                // Infobereich weiterläuft, mit der Wahl, abzubrechen und zu beenden oder das Fenster offen zu lassen
                if (RunsBusy())
                {
                    int c = MessageBox.Choose(this, L.T("Gerade läuft noch ein Abgleich. Beim Schließen geht Sync Pilot in den Infobereich (Symbol unten rechts) und arbeitet dort weiter, bis der Abgleich fertig ist.\n\nBeenden kannst du Sync Pilot später über das Symbol (Rechtsklick › Beenden)."), MessageBoxIcon.Information,
                        new[] { L.T("Im Infobereich weiterlaufen"), L.T("Abgleich abbrechen und beenden"), L.T("Zurück") }, 0);
                    if (c == 2) return; // Fenster bleibt offen
                    if (c == 1)
                    {
                        exitRequested = true;
                        if ((current != null && current.Busy) || BatchRun.Active)
                        {
                            // erst abbrechen, nach dem Abbruch schließt sich das Fenster (ViewIdle)
                            closeAfterCancel = true;
                            if (current != null && current.Busy) current.RequestCancel();
                            BatchRun.RequestCancel();
                        }
                        else BeginInvoke(new Action(Close)); // automatisch bzw. per Handy gestartete Läufe enden mit dem Programm
                        return;
                    }
                    Hide();
                    UpdateTray();
                    trayHintShown = true;
                    balloonIsUpdate = false;
                    tray.ShowBalloonTip(3000, "Sync Pilot", L.T("Der Abgleich läuft im Infobereich weiter. Beenden über das Symbol (Rechtsklick)."), ToolTipIcon.Info);
                    return;
                }
                Hide();
                UpdateTray();
                if (!trayHintShown)
                {
                    trayHintShown = true;
                    balloonIsUpdate = false;
                    tray.ShowBalloonTip(3000, "Sync Pilot", L.T("Läuft im Infobereich weiter. Beenden über das Symbol (Rechtsklick)."), ToolTipIcon.Info);
                }
                return;
            }
            if ((current != null && current.Busy) || BatchRun.Active)
            {
                DialogResult r = MessageBox.Show(L.T("Es läuft noch ein Vorgang. Abbrechen und beenden?"), "Sync Pilot",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                e.Cancel = true;
                if (r == DialogResult.Yes)
                {
                    closeAfterCancel = true;
                    if (current != null && current.Busy) current.RequestCancel();
                    BatchRun.RequestCancel();
                }
                return;
            }
            base.OnFormClosing(e);
        }
    }
}