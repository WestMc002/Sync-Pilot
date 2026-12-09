// Sync Pilot – Einstellungen (Hintergrund, Explorer, Handy-Zugriff)
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;

namespace SyncPilot
{
    /// <summary>
    /// Einstellungen. Handy-Zugriff in zwei Spalten: links Steuerung, HTTPS und Internet,
    /// rechts QR-Code (meldet ohne Kennwort an), Link, Kurzanleitung, Status und Windows-Firewall.
    /// Änderungen gelten sofort (wie in den Windows-Einstellungen).
    /// </summary>
    public class SettingsView : BaseView
    {
        readonly Panel scroll;
        // Alles liegt auf einer Inhaltsfläche: Windows blättert nur diese eine Fläche, ihre Höhe ist der Bildlaufbereich.
        // (Vorher lagen die Karten direkt im Bildlauf und wurden mit der Bildlaufposition verrechnet – dabei konnte
        // der Inhalt nach oben „wegrutschen“, unten blieb eine große leere Fläche.)
        readonly Panel content;
        readonly Label title;
        readonly Card cBack, cLook, cExplorer, cLogs, cPhone, cTls, cNet, cOpen, cWindow, cUpdates, cImport;
        /// <summary>Feste Reihenfolge der Karten (Globale Richtlinien, Einstellungen › Einheitliche Anordnung).</summary>
        readonly Card[] cards;
        readonly ChoiceBox cbLanguage, cbLogDays, cbAfterAll, cbRowHeight;
        static readonly int[] RowHeightChoices = { 40, 44, 48 };
        static readonly string[] AfterAllKeys = { "Nichts", "Herunterfahren", "Ruhezustand", "Energiesparen" };
        static readonly int[] LogDayChoices = { 7, 14, 30, 90, 180, 365, 0 };
        readonly ToggleSwitch tBackground, tAutostart, tAskBg, tAwake, tAdmin, tExplorer, tWeb, tHttps, tInternet;
        readonly ToggleSwitch tRememberPos, tAutoCheck, tAutoInstall;
        // „Mit Windows starten“ beim Aufbau: das Tray-Menü kann es inzwischen geändert haben, Speichern übernimmt es
        // nur, wenn es auf dieser Seite umgeschaltet wurde
        readonly bool autostartWas;

        // Steuerung per Handy
        readonly InputBox port, address;
        readonly Label lPort, lAddress, addressHint, lPass, passHint;
        readonly FlatButton btnPass, btnLogoutAll;

        // HTTPS
        readonly Pill pFile, pStore;
        readonly Label lCert, lKey, lCertPass, lName, storeHint, certStatus;
        readonly InputBox certFile, keyFile, certPass, certName;
        readonly FlatButton browseCert, browseKey, btnCertApply;

        // Internet
        readonly Label netHint;

        // Auf dem Handy öffnen
        readonly QrBox qr;
        readonly Label url, qrHint, steps, lStatus, status, lFirewall, firewall;
        readonly FlatButton btnCopy, btnFirewall;
        readonly System.Windows.Forms.Timer qrTimer;
        string qrBase;
        int firewallRun, certRun;

        bool loading = true;

        // Änderungen werden gesammelt und erst mit "Speichern" übernommen (wie Wake on LAN)
        readonly FlatButton btnSave, btnCancel;
        readonly Label saveMsg;
        string pendingPass;      // neues Kennwort (verschlüsselt), gilt erst beim Speichern
        bool pendingLogoutAll;   // "Alle Handys abmelden" erst beim Speichern

        public override string NavKey { get { return "settings"; } }
        public override string PageTitle { get { return Ui.Get(TextId.NavSettings); } }
        protected override string ExtraState() { return (pendingPass ?? "") + "|" + pendingLogoutAll; }

        public SettingsView(MainForm main) : base(main)
        {
            TrackChanges();
            AppSettings s = AppSettings.Current;
            scroll = new ScrollPanel();
            scroll.Dock = DockStyle.Fill;
            scroll.AutoScroll = true;
            scroll.BackColor = Theme.Bg;
            scroll.HandleCreated += delegate { Theme.DarkScroll(scroll); };
            scroll.Resize += delegate { LayoutAll(); };
            scroll.HandleCreated += delegate { BeginInvoke(new Action(LayoutAll)); };
            Controls.Add(scroll);
            content = new Panel();
            content.BackColor = Theme.Bg;
            content.Location = Point.Empty;
            scroll.Controls.Add(content);

            title = Ui.Label(Ui.Get(TextId.NavSettings), Theme.H1, Theme.Text, Theme.Bg);
            content.Controls.Add(title);

            // ---------- Allgemein ----------
            cLogs = Section(Ui.Get(TextId.SecGeneral));
            // Sprache (Regel „Sprachen“): Automatisch (erkannte Sprache) / Deutsch / English
            cbLanguage = Ui.Combo();
            cbLanguage.AccessibleName = Ui.Get(TextId.LanguageLabel);
            cbLanguage.Items.AddRange(Ui.LanguageChoices());
            UiLanguage langSel = Ui.ParseLanguage(s.Language);
            cbLanguage.SelectedIndex = langSel == UiLanguage.DE ? 1 : langSel == UiLanguage.EN ? 2 : 0;
            cbLanguage.SelectedIndexChanged += delegate { MarkDirty(); };
            ComboRow(cLogs, Ui.Get(TextId.LanguageLabel), Ui.Get(TextId.LanguageHint), cbLanguage);
            cbLogDays = Ui.Combo();
            cbLogDays.AccessibleName = Ui.Get(TextId.KeepLogs);
            foreach (int d in LogDayChoices) cbLogDays.Items.Add(d == 0 ? Ui.Get(TextId.Unlimited) : Ui.Get(TextId.DaysX, d));
            int li = Array.IndexOf(LogDayChoices, s.LogDays);
            if (li < 0) { cbLogDays.Items.Add(Ui.Get(TextId.DaysX, s.LogDays)); li = cbLogDays.Items.Count - 1; }
            cbLogDays.SelectedIndex = li;
            cbLogDays.SelectedIndexChanged += delegate { MarkDirty(); };
            ComboRow(cLogs, Ui.Get(TextId.KeepLogs), Ui.Get(TextId.KeepLogsDesc), cbLogDays);
            cbAfterAll = Ui.Combo();
            cbAfterAll.AccessibleName = Ui.Get(TextId.AfterSyncAll);
            cbAfterAll.Items.AddRange(new object[] { Ui.Get(TextId.DoNothing), Ui.Get(TextId.ShutDown), Ui.Get(TextId.Hibernate), Ui.Get(TextId.Sleep) });
            cbAfterAll.SelectedIndex = Math.Max(0, Array.IndexOf(AfterAllKeys, s.AfterAll ?? "Nichts"));
            cbAfterAll.SelectedIndexChanged += delegate { MarkDirty(); };
            ComboRow(cLogs, Ui.Get(TextId.AfterSyncAll), Ui.Get(TextId.AfterSyncAllDesc), cbAfterAll);

            // ---------- Start und Hintergrund ----------
            cBack = Section(Ui.Get(TextId.SecBackground));
            tBackground = Row(cBack, Ui.Get(TextId.SetTray), Ui.Get(TextId.SetTrayDesc));
            tAutostart = Row(cBack, Ui.Get(TextId.SetAutostart), Ui.Get(TextId.SetAutostartDesc));
            // Rückfrage beim Speichern von Aufgaben mit Ereignissen (dort per „Nicht mehr fragen“ abschaltbar)
            tAskBg = Row(cBack, Ui.Get(TextId.SetAskBg), Ui.Get(TextId.SetAskBgDesc));
            tAwake = Row(cBack, Ui.Get(TextId.SetPreventSleep), Ui.Get(TextId.SetPreventSleepDesc));
            tAdmin = Row(cBack, Ui.Get(TextId.SetAlwaysAdmin),
                Ui.Get(Elevation.IsAdmin ? TextId.SetAdminNow : TextId.SetAdminNot) + " " + Ui.Get(TextId.SetAlwaysAdminDesc));
            tBackground.Checked = s.Background;
            tAutostart.Checked = s.Autostart;
            autostartWas = s.Autostart;
            tAskBg.Checked = !s.NoAskBackground;
            tAwake.Checked = s.PreventSleep;
            tAdmin.Checked = s.AlwaysAdmin;

            // ---------- Darstellung (Fachkarte): Zeilenhöhe der Aufgabenliste ----------
            cLook = Section(Ui.Get(TextId.SecAppearance));
            cbRowHeight = Ui.Combo();
            cbRowHeight.AccessibleName = Ui.Get(TextId.RowHeightLabel);
            cbRowHeight.Items.AddRange(new object[] { Ui.Get(TextId.RowHeightCompact), Ui.Get(TextId.RowHeightNormal), Ui.Get(TextId.RowHeightLarge) });
            cbRowHeight.SelectedIndex = Math.Max(0, Array.IndexOf(RowHeightChoices, s.ListRowHeight));
            cbRowHeight.SelectedIndexChanged += delegate { MarkDirty(); };
            ComboRow(cLook, Ui.Get(TextId.RowHeightLabel), Ui.Get(TextId.RowHeightDesc), cbRowHeight);

            // ---------- Explorer (Fachkarte) ----------
            cExplorer = Section(Ui.Get(TextId.SecExplorer));
            tExplorer = Row(cExplorer, Ui.Get(TextId.SetExplorer), Ui.Get(TextId.SetExplorerDesc));
            tExplorer.Checked = s.ExplorerEntry;

            // ---------- Steuerung per Handy ----------
            cPhone = Section(Ui.Get(TextId.SecPhone));
            tWeb = Row(cPhone, Ui.Get(TextId.SetWeb), Ui.Get(TextId.SetWebDesc));
            tWeb.Checked = s.WebEnabled;
            lPort = FieldLabel(cPhone, Ui.Get(TextId.Port));
            port = Field(cPhone, Ui.Get(TextId.Port), false);
            port.Text = s.WebPort.ToString();
            lAddress = FieldLabel(cPhone, Ui.Get(TextId.PhoneAddress));
            address = Field(cPhone, Ui.Get(TextId.PhoneAddress), false);
            address.Text = s.WebHost ?? "";
            addressHint = Hint(cPhone, Ui.Get(TextId.PhoneAddressHint));
            lPass = FieldLabel(cPhone, Ui.Get(TextId.Password));
            btnPass = new FlatButton(Ui.Get(TextId.SetPassword) + " …", "\uE72E", BtnKind.Secondary);
            btnPass.Click += delegate { SetPassword(MinPassword()); };
            btnLogoutAll = new FlatButton(Ui.Get(TextId.LogoutAllPhones), null, BtnKind.Subtle);
            btnLogoutAll.Click += delegate
            {
                pendingLogoutAll = true;
                MarkDirty();
                UpdateState();
            };
            passHint = Hint(cPhone, "");
            cPhone.Controls.AddRange(new Control[] { btnPass, btnLogoutAll });
            port.Box.TextChanged += delegate { MarkDirty(); };
            address.Box.TextChanged += delegate { MarkDirty(); };

            // ---------- Verschlüsselung ----------
            cTls = Section(Ui.Get(TextId.SecHttps));
            tHttps = Row(cTls, Ui.Get(TextId.SetHttps), Ui.Get(TextId.SetHttpsDesc));
            tHttps.Checked = s.WebHttps;
            pFile = new Pill(Ui.Get(TextId.CertFile), false);
            pStore = new Pill(Ui.Get(TextId.CertStore), false);
            pFile.Checked = s.CertMode == "Datei";
            pStore.Checked = !pFile.Checked;
            pFile.CheckedChanged += delegate { if (pFile.Checked) { UpdateCertMode(); LayoutAll(); MarkDirty(); } };
            pStore.CheckedChanged += delegate { if (pStore.Checked) { UpdateCertMode(); LayoutAll(); MarkDirty(); } };
            lCert = FieldLabel(cTls, Ui.Get(TextId.CertFileLabel));
            certFile = Field(cTls, Ui.Get(TextId.CertFile), false);
            certFile.Text = s.CertFile ?? "";
            browseCert = new FlatButton("", Theme.GFolder, BtnKind.Secondary);
            browseCert.AccessibleName = Ui.Get(TextId.ChooseCert);
            browseCert.Click += delegate { ChooseFile(certFile, Ui.Get(TextId.ChooseCert), Ui.Get(TextId.CertFilter) + "|*.crt;*.pem;*.cer;*.pfx;*.p12|" + Ui.Get(TextId.AllFiles) + "|*.*", true); };
            lKey = FieldLabel(cTls, Ui.Get(TextId.KeyFileLabel));
            keyFile = Field(cTls, Ui.Get(TextId.PrivateKey), false);
            keyFile.Text = s.CertKeyFile ?? "";
            browseKey = new FlatButton("", Theme.GFolder, BtnKind.Secondary);
            browseKey.AccessibleName = Ui.Get(TextId.ChooseKey);
            browseKey.Click += delegate { ChooseFile(keyFile, Ui.Get(TextId.ChooseKey), Ui.Get(TextId.KeyFilter) + "|*.key;*.pem|" + Ui.Get(TextId.AllFiles) + "|*.*", false); };
            lCertPass = FieldLabel(cTls, Ui.Get(TextId.CertPassLabel));
            certPass = Field(cTls, Ui.Get(TextId.CertPassName), false);
            certPass.Box.UseSystemPasswordChar = true;
            certPass.Text = Secret.Unprotect(s.CertPass);
            lName = FieldLabel(cTls, Ui.Get(TextId.CertDomainLabel));
            certName = Field(cTls, Ui.Get(TextId.CertDomain), false);
            certName.Text = s.CertName ?? "";
            storeHint = Hint(cTls, Ui.Get(TextId.CertStoreHint));
            btnCertApply = new FlatButton(Ui.Get(TextId.CheckAndApply), "\uEA18", BtnKind.Secondary);
            btnCertApply.Click += delegate { ApplyCertificate(); };
            certStatus = Hint(cTls, "");
            cTls.Controls.AddRange(new Control[] { pFile, pStore, browseCert, browseKey, btnCertApply });

            // ---------- Internet ----------
            cNet = Section(Ui.Get(TextId.SecInternet));
            tInternet = Row(cNet, Ui.Get(TextId.SetInternet), Ui.Get(TextId.SetInternetDesc));
            tInternet.Checked = s.WebInternet && s.WebHttps;
            netHint = Hint(cNet, Ui.Get(TextId.InternetHint));

            // ---------- Auf dem Handy öffnen ----------
            cOpen = Section(Ui.Get(TextId.SecOpenOnPhone));
            qr = new QrBox();
            qr.AccessibleName = Ui.Get(TextId.QrAccessible);
            url = Ui.Label("", Theme.Bold, Theme.AccentSoftText, Theme.Surface);
            url.AutoSize = false;
            url.AutoEllipsis = true;
            url.TextAlign = ContentAlignment.MiddleCenter;
            btnCopy = new FlatButton(Ui.Get(TextId.CopyLink), "\uE8C8", BtnKind.Secondary);
            btnCopy.Click += delegate
            {
                try { Clipboard.SetText(WebServer.PhoneUrl() + "/"); SetCopyText(Ui.Get(TextId.Copied)); } catch { }
            };
            qrHint = Hint(cOpen, Ui.Get(TextId.QrHint));
            steps = Hint(cOpen, Ui.Get(TextId.PhoneSteps));
            lStatus = Ui.Label(Ui.Get(TextId.Status), Theme.Bold, Theme.Text, Theme.Surface);
            status = Hint(cOpen, "");
            lFirewall = Ui.Label(Ui.Get(TextId.WindowsFirewall), Theme.Bold, Theme.Text, Theme.Surface);
            firewall = Hint(cOpen, "");
            btnFirewall = new FlatButton(Ui.Get(TextId.Allow) + " …", "\uEA18", BtnKind.Secondary);
            btnFirewall.Click += delegate { AllowFirewall(); };
            cOpen.Controls.AddRange(new Control[] { qr, url, btnCopy, lStatus, lFirewall, btnFirewall });

            qrTimer = new System.Windows.Forms.Timer();
            qrTimer.Interval = 9 * 60 * 1000; // vor Ablauf des 10-Minuten-Codes erneuern
            qrTimer.Tick += delegate { qrBase = null; UpdateQr(); };
            qrTimer.Start();

            // ---------- Fenster ----------
            cWindow = Section(Ui.Get(TextId.SecWindow));
            tRememberPos = Row(cWindow, Ui.Get(TextId.RememberPos), Ui.Get(TextId.RememberPosDesc));
            tRememberPos.Checked = s.WindowRememberPosition;
            tRememberPos.CheckedChanged += delegate { MarkDirty(); };
            // wirkt sofort (ändert keine Einstellung auf dieser Seite)
            FlatButton btnResetSize = ActionRow(cWindow, Ui.Get(TextId.DefaultSize), Ui.Get(TextId.DefaultSizeDesc),
                new FlatButton(Ui.Get(TextId.RestoreButton), "\uE73F", BtnKind.Secondary));
            btnResetSize.Click += delegate { Main.ResetWindowSize(); };

            // ---------- Updates ----------
            cUpdates = Section(Ui.Get(TextId.SecUpdates));
            tAutoCheck = Row(cUpdates, Ui.Get(TextId.AutoCheck), Ui.Get(TextId.AutoCheckDesc));
            tAutoInstall = Row(cUpdates, Ui.Get(TextId.AutoInstall), Ui.Get(TextId.TipAutoInstall));
            tAutoCheck.Checked = s.UpdateCheck;
            tAutoInstall.Checked = s.UpdateCheck && s.AutoUpdate;
            tAutoInstall.Enabled = s.UpdateCheck;
            // „Automatisch aktualisieren“ nur zusammen mit „Automatisch prüfen“ (sofort sichtbar, übernommen beim Speichern)
            tAutoCheck.CheckedChanged += delegate
            {
                tAutoInstall.Enabled = tAutoCheck.Checked;
                if (!tAutoCheck.Checked) tAutoInstall.Checked = false;
                MarkDirty();
            };
            tAutoInstall.CheckedChanged += delegate { MarkDirty(); };

            // ---------- Sichern und Wiederherstellen ----------
            cImport = Section(Ui.Get(TextId.SecImport));
            FlatButton btnExp = ActionRow(cImport, Ui.Get(TextId.ExportJobs), Ui.Get(TextId.ExportJobsDesc),
                new FlatButton(Ui.Get(TextId.ExportButton) + " \u2026", "\uEDE1", BtnKind.Secondary));
            btnExp.Click += delegate { ExportJobs(); };
            FlatButton btnInp = ActionRow(cImport, Ui.Get(TextId.ImportJobs), Ui.Get(TextId.ImportJobsDesc),
                new FlatButton(Ui.Get(TextId.ImportButton) + " \u2026", "\uE8B5", BtnKind.Secondary));
            btnInp.Click += delegate { ImportJobs(); };
            FlatButton btnImp = ActionRow(cImport, Ui.Get(TextId.FromEasy2Sync), Ui.Get(TextId.FromEasy2SyncDesc),
                new FlatButton(Ui.Get(TextId.ChooseFile) + " \u2026", Theme.GFolder, BtnKind.Secondary));
            btnImp.Click += delegate { ImportEasy2Sync(); };
            // Datenordner (%LOCALAPPDATA%\Sync Pilot) im Explorer öffnen – ändert nichts, wirkt sofort
            FlatButton btnData = ActionRow(cImport, Ui.Get(TextId.OpenDataFolder), Ui.Get(TextId.OpenDataFolderDesc),
                new FlatButton(Ui.Get(TextId.OpenButton), Theme.GFolder, BtnKind.Secondary));
            btnData.Click += delegate
            {
                try { Directory.CreateDirectory(Store.Dir); } catch { }
                Ui.Explore(Store.Dir, false);
            };
            // gleiche Knopfbreite, damit die Knöpfe bündig untereinander stehen (beim Anordnen)
            sameWidth = new FlatButton[] { btnExp, btnInp, btnImp, btnData };

            // feste Reihenfolge: Allgemein, Start und Hintergrund, Fachkarten, Fenster, Updates, Sichern und Wiederherstellen
            cards = new Card[] { cLogs, cBack, cLook, cExplorer, cPhone, cTls, cNet, cOpen, cWindow, cUpdates, cImport };
            for (int i = 0; i < cards.Length; i++) cards[i].TabIndex = i + 1;
            foreach (Card c in cards) c.Resize += delegate { LayoutAll(); };

            tBackground.CheckedChanged += delegate { MarkDirty(); };
            tAutostart.CheckedChanged += delegate { MarkDirty(); };
            tAskBg.CheckedChanged += delegate { MarkDirty(); };
            tAwake.CheckedChanged += delegate { MarkDirty(); };
            tAdmin.CheckedChanged += delegate
            {
                // Beim Einschalten kurz erklären: Meist reicht „Mit Administratorrechten ausführen“ je Aufgabe
                if (!loading && tAdmin.Checked && !AppSettings.Current.AlwaysAdmin)
                {
                    DialogResult r = MessageBox.Show(FindForm(),
                        Ui.Get(TextId.AskAlwaysAdmin),
                        "Sync Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                    if (r != DialogResult.Yes)
                    {
                        loading = true;
                        tAdmin.Checked = false;
                        loading = false;
                    }
                }
                MarkDirty();
            };
            tExplorer.CheckedChanged += delegate { MarkDirty(); };
            foreach (InputBox b in new InputBox[] { certFile, keyFile, certPass, certName })
                b.Box.TextChanged += delegate { MarkDirty(); };

            // ---------- Speichern / Abbrechen (rechts unter den Karten) ----------
            btnSave = new FlatButton(Ui.Get(TextId.Save), null, BtnKind.Primary);
            btnCancel = new FlatButton(Ui.Get(TextId.Cancel), null, BtnKind.Secondary);
            saveMsg = Ui.WrapLabel("", Theme.Body, Theme.TextDim, Theme.Bg);
            btnSave.Click += delegate { Save(); };
            btnCancel.Click += delegate { Discard(); };
            content.Controls.AddRange(new Control[] { btnSave, btnCancel, saveMsg });
            btnCancel.TabIndex = 100;
            btnSave.TabIndex = 101;
            tWeb.CheckedChanged += delegate { WebToggled(); };
            tHttps.CheckedChanged += delegate { HttpsToggled(); };
            tInternet.CheckedChanged += delegate { InternetToggled(); };
            UpdateCertMode();
            loading = false;
            UpdateState();
            CheckFirewall();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                qrTimer.Dispose();
                WebAuth.CancelPairCode(); // QR-Code gilt nur, solange er zu sehen ist
            }
            base.Dispose(disposing);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (qrTimer == null) return;
            if (!Visible)
            {
                // Fenster geschlossen bzw. im Infobereich: angezeigten Code ungültig machen, beim Wiederanzeigen neuer Code
                WebAuth.CancelPairCode();
                qrBase = null;
            }
            else UpdateQr();
        }

        // =============== Aufbau ===============

        /// <summary>Aufgaben aus einer easy2sync.sdb lesen, Liste zeigen und nach Rückfrage anlegen (nur manuell, ohne Zeitplan).</summary>
        void ExportJobs()
        {
            if (Main.Jobs.Count == 0)
            {
                MessageBox.Show(Ui.Get(TextId.NothingToExport), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string file;
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = Ui.Get(TextId.ExportJobs);
                d.Filter = Ui.Get(TextId.JobFileFilter) + "|*.xml";
                d.DefaultExt = "xml";
                d.FileName = Ui.Get(TextId.ExportFileName, DateTime.Now.ToString("yyyy-MM-dd")) + ".xml";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                file = d.FileName;
            }
            try { Store.ExportJobs(Main.Jobs, file); }
            catch (Exception ex)
            {
                MessageBox.Show(Ui.Get(TextId.FileNotWritten) + "\n" + ex.Message, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int withPass = Main.Jobs.Count(j => !string.IsNullOrEmpty(j.PassA) || !string.IsNullOrEmpty(j.PassB));
            MessageBox.Show(Ui.Get(Main.Jobs.Count == 1 ? TextId.ExportedOne : TextId.ExportedMany, Main.Jobs.Count) +
                (withPass > 0 ? "\n\n" + Ui.Get(withPass == 1 ? TextId.ExportNoPassOne : TextId.ExportNoPassMany, withPass) : ""),
                "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>Langen Pfad oder Befehl für die Vorschau kürzen (Mitte mit „…“).</summary>
        static string Shorten(string text)
        {
            text = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (text.Length == 0) return "–";
            return text.Length <= 70 ? text : text.Substring(0, 34) + " … " + text.Substring(text.Length - 32);
        }

        void ImportJobs()
        {
            string file;
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = Ui.Get(TextId.ChooseExported);
                d.Filter = Ui.Get(TextId.JobFileFilter) + "|*.xml|" + Ui.Get(TextId.AllFiles) + "|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                file = d.FileName;
            }
            List<SyncJob> found;
            try { found = Store.ReadExport(file); }
            catch (Exception ex)
            {
                MessageBox.Show(ex is InvalidDataException ? ex.Message : Ui.Get(TextId.NotAJobFile),
                    "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            // Doppelt ist, was es mit gleichem Namen in derselben Gruppe schon gibt (auch innerhalb der Datei)
            HashSet<string> names = new HashSet<string>(Main.Jobs.Select(x => (x.Group ?? "").Trim() + "\n" + x.Name), StringComparer.OrdinalIgnoreCase);
            List<SyncJob> fresh = new List<SyncJob>();
            foreach (SyncJob j in found)
                if (!string.IsNullOrWhiteSpace(j.Name) && names.Add((j.Group ?? "").Trim() + "\n" + j.Name)) fresh.Add(j);
            int dup = found.Count - fresh.Count;
            if (fresh.Count == 0)
            {
                MessageBox.Show(found.Count == 0 ? Ui.Get(TextId.NoJobsInFile)
                    : Ui.Get(TextId.AllJobsExist, found.Count), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // Vorschau: Die Datei kann von außen kommen. Skripte und „Mit Administratorrechten ausführen“ werden
            // hervorgehoben und nur mit eigenem Haken übernommen (Standard aus); Vorauswahl „Abbrechen“.
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Ui.Get(fresh.Count == 1 ? TextId.FoundOne : TextId.FoundMany, fresh.Count) +
                (dup > 0 ? " " + Ui.Get(TextId.DupSkipped, dup) : "") + ":");
            sb.AppendLine();
            foreach (SyncJob j in fresh.Take(10))
            {
                sb.AppendLine("• " + (string.IsNullOrWhiteSpace(j.Group) ? "" : j.Group + " › ") + j.Name + "  –  " + j.ModeText);
                sb.AppendLine("   " + Shorten(j.FolderA) + "  ⇄  " + Shorten(j.FolderB));
            }
            if (fresh.Count > 10) sb.AppendLine("• … " + Ui.Get(TextId.AndMore, fresh.Count - 10));
            List<SyncJob> risky = fresh.Where(j => j.RunAsAdmin || !string.IsNullOrWhiteSpace(j.ScriptBefore) || !string.IsNullOrWhiteSpace(j.ScriptAfter)).ToList();
            if (risky.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(Ui.Get(risky.Count == 1 ? TextId.RiskyOne : TextId.RiskyMany) + ":");
                foreach (SyncJob j in risky.Take(8))
                {
                    List<string> what = new List<string>();
                    if (j.RunAsAdmin) what.Add(Ui.Get(TextId.WithAdminRights));
                    if (!string.IsNullOrWhiteSpace(j.ScriptBefore)) what.Add(Ui.Get(TextId.BeforeX, Ui.Quote(Shorten(j.ScriptBefore))));
                    if (!string.IsNullOrWhiteSpace(j.ScriptAfter)) what.Add(Ui.Get(TextId.AfterX, Ui.Quote(Shorten(j.ScriptAfter))));
                    sb.AppendLine("• " + j.Name + ": " + string.Join(", ", what));
                }
                if (risky.Count > 8) sb.AppendLine("• … " + Ui.Get(TextId.AndMore, risky.Count - 8));
                sb.AppendLine(Ui.Get(TextId.RiskyStripHint));
            }
            sb.AppendLine();
            sb.AppendLine(Ui.Get(TextId.FirstRunHintPass));

            int auto = fresh.Count(j => !j.Disabled && (j.Schedule != ScheduleKind.Manuell || j.HasEvents));
            bool asDisabled = false, keepRisky = false;
            string question = auto > 0
                ? "\n" + Ui.Get(auto == 1 ? TextId.AutoStartsOne : TextId.AutoStartsMany, auto) + "\n\n" + Ui.Get(TextId.AutoStartsChoice)
                : "\n" + Ui.Get(TextId.TakeOverNow);
            DialogResult answer;
            using (MsgDialog d = new MsgDialog(sb.ToString() + question, "Sync Pilot",
                auto > 0 ? MessageBoxButtons.YesNoCancel : MessageBoxButtons.OKCancel,
                risky.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
                auto > 0 ? MessageBoxDefaultButton.Button3 : MessageBoxDefaultButton.Button2,
                risky.Count > 0 ? Ui.Get(TextId.KeepScriptsAdmin) : null))
            {
                answer = d.Map(d.ShowDialog(FindForm()));
                keepRisky = d.Checked;
            }
            if (answer == DialogResult.Cancel || answer == DialogResult.None) return;
            asDisabled = answer == DialogResult.No;
            int stripped = 0;
            if (!keepRisky)
                foreach (SyncJob j in risky)
                {
                    j.RunAsAdmin = false;
                    j.ScriptBefore = null;
                    j.ScriptAfter = null;
                    stripped++;
                }

            HashSet<string> ids = new HashSet<string>(Main.Jobs.Select(x => x.Id ?? ""), StringComparer.OrdinalIgnoreCase);
            List<string> errors = new List<string>();
            int disabledNow = 0;
            foreach (SyncJob j in fresh)
            {
                // die ID bleibt, wenn sie frei ist (Aufrufe mit /run gehen dann weiter), sonst eine neue
                if (string.IsNullOrEmpty(j.Id) || !ids.Add(j.Id)) { j.Id = Guid.NewGuid().ToString("N"); ids.Add(j.Id); }
                if (asDisabled && !j.Disabled && (j.Schedule != ScheduleKind.Manuell || j.HasEvents)) { j.Disabled = true; disabledNow++; }
                Main.Jobs.Add(j);
                StateStore.Reset(j.Id); // neu anfangen, nicht nach einem verlorenen Stand fragen
                if (!j.Disabled && j.Schedule != ScheduleKind.Manuell)
                {
                    string err = Scheduler.Apply(j);
                    if (err != null) errors.Add(j.Name + ": " + err);
                }
            }
            Main.SaveJobs();
            string msg = Ui.Get(fresh.Count == 1 ? TextId.ImportedOne : TextId.ImportedMany, fresh.Count);
            if (stripped > 0)
                msg += "\n\n" + Ui.Get(stripped == 1 ? TextId.StrippedOne : TextId.StrippedMany, stripped);
            if (disabledNow > 0)
                msg += "\n\n" + Ui.Get(disabledNow == 1 ? TextId.DisabledNowOne : TextId.DisabledNowMany, disabledNow) +
                    (AppSettings.Current.HideDisabled ? " " + Ui.Get(TextId.DisabledHiddenHint) : ".");
            if (errors.Count > 0)
                msg += "\n\n" + Ui.Get(TextId.ScheduleNotSet) + "\n" + string.Join("\n", errors.Take(10).Select(x => "• " + x));
            MessageBox.Show(msg, "Sync Pilot", MessageBoxButtons.OK, errors.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        void ImportEasy2Sync()
        {
            string file;
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = Ui.Get(TextId.ChooseE2SFile);
                d.Filter = Ui.Get(TextId.E2SFilter) + "|*.sdb|" + Ui.Get(TextId.AllFiles) + "|*.*";
                d.FileName = "easy2sync.sdb";
                try
                {
                    string guess = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Easy2Sync für Dateien");
                    if (Directory.Exists(guess)) d.InitialDirectory = guess;
                }
                catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                file = d.FileName;
            }
            List<ImportedJob> found;
            Cursor = Cursors.WaitCursor;
            try { found = Easy2SyncImport.Read(file); }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                MessageBox.Show(Ui.Get(TextId.FileNotRead) + "\n" + ex.Message, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Cursor = Cursors.Default;
            // nicht lesbare Aufgaben nicht still verschlucken
            string skippedText = Easy2SyncImport.LastSkipped.Count == 0 ? "" :
                "\n\n" + Ui.Get(TextId.NotTakenOver) + "\n" + string.Join("\n", Easy2SyncImport.LastSkipped.Take(10).Select(x => "• " + x)) +
                (Easy2SyncImport.LastSkipped.Count > 10 ? "\n• … " + Ui.Get(TextId.AndMore, Easy2SyncImport.LastSkipped.Count - 10) : "");

            // Gruppen und kurze Namen vorschlagen ("Sync PC <-> NAS (Dokumente)" -> Gruppe "NAS", Name "Dokumente")
            int canGroup = 0;
            foreach (ImportedJob ij in found)
            {
                string g, n;
                if (string.IsNullOrWhiteSpace(ij.Job.Group) && Easy2SyncImport.SuggestGroup(ij.Job.Name, out g, out n)) canGroup++;
            }
            if (canGroup > 0)
            {
                ImportedJob sample = found.First(x => { string g0, n0; return Easy2SyncImport.SuggestGroup(x.Job.Name, out g0, out n0); });
                string sg, sn;
                Easy2SyncImport.SuggestGroup(sample.Job.Name, out sg, out sn);
                DialogResult gr = MessageBox.Show(Ui.Get(TextId.GroupSuggest, canGroup, found.Count, Ui.Quote(sample.Job.Name), Ui.Quote(sg), Ui.Quote(sn)),
                    "Sync Pilot", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (gr == DialogResult.Cancel) return;
                if (gr == DialogResult.Yes)
                    foreach (ImportedJob ij in found)
                    {
                        string g, n;
                        if (!string.IsNullOrWhiteSpace(ij.Job.Group) || !Easy2SyncImport.SuggestGroup(ij.Job.Name, out g, out n)) continue;
                        ij.Job.Group = g;
                        ij.Job.Name = n;
                    }
            }

            // Doppelt ist, was es mit gleichem Namen in derselben Gruppe schon gibt (auch innerhalb der Datei)
            HashSet<string> names = new HashSet<string>(Main.Jobs.Select(x => (x.Group ?? "").Trim() + "\n" + x.Name), StringComparer.OrdinalIgnoreCase);
            List<ImportedJob> fresh = new List<ImportedJob>();
            foreach (ImportedJob ij in found)
                if (names.Add((ij.Job.Group ?? "").Trim() + "\n" + ij.Job.Name)) fresh.Add(ij);
            int dup = found.Count - fresh.Count;
            if (fresh.Count == 0)
            {
                MessageBox.Show(found.Count == 0 ? Ui.Get(TextId.NoJobsInFile)
                    : Ui.Get(TextId.AllJobsExist, found.Count) + skippedText, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Ui.Get(fresh.Count == 1 ? TextId.FoundOne : TextId.FoundMany, fresh.Count) +
                (dup > 0 ? " " + Ui.Get(TextId.DupSkipped, dup) : "") + ":");
            sb.AppendLine();
            foreach (ImportedJob ij in fresh.Take(15))
                sb.AppendLine("• " + (string.IsNullOrWhiteSpace(ij.Job.Group) ? "" : ij.Job.Group + " › ") + ij.Job.Name + "  –  " + ij.Job.ModeText);
            if (fresh.Count > 15) sb.AppendLine("• … " + Ui.Get(TextId.AndMore, fresh.Count - 15));
            sb.AppendLine();
            sb.AppendLine(Ui.Get(TextId.E2SFirstRunHint));
            if (MessageBox.Show(sb.ToString() + skippedText + "\n\n" + Ui.Get(TextId.TakeOverNow), "Sync Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            List<string> notes = new List<string>();
            foreach (ImportedJob ij in fresh)
            {
                Main.Jobs.Add(ij.Job);
                StateStore.Reset(ij.Job.Id); // neu anfangen, nicht nach einem verlorenen Stand fragen
                List<string> imp = ij.Notes.Where(n => n.StartsWith(Ui.Get(TextId.SignIn))).ToList();
                foreach (string n in imp) notes.Add(ij.Job.Name + ": " + n);
            }
            Main.SaveJobs();
            string msg = Ui.Get(fresh.Count == 1 ? TextId.TakenOverOne : TextId.TakenOverMany, fresh.Count);
            if (notes.Count > 0) msg += "\n\n" + Ui.Get(TextId.PleaseAdd) + "\n" + string.Join("\n", notes.Select(n => "• " + n));
            msg += "\n\n" + Ui.Get(TextId.E2SScheduleHint);
            MessageBox.Show(msg, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

        /// <summary>Eine Zeile: Titel, darunter grau die Erklärung, rechts Schalter, Auswahl oder Knopf.</summary>
        sealed class SettingRow
        {
            public Label Title, Desc;
            public Control Right;
        }

        readonly Dictionary<Card, List<SettingRow>> rows = new Dictionary<Card, List<SettingRow>>();
        FlatButton[] sameWidth;

        T AddRow<T>(Card c, string titleText, string desc, T right) where T : Control
        {
            Label t = Ui.Label(titleText, Theme.Body, Theme.Text, Theme.Surface);
            Label d = Ui.WrapLabel(desc, Theme.Small, Theme.TextDim, Theme.Surface);
            c.Controls.AddRange(new Control[] { t, d, right });
            List<SettingRow> list;
            if (!rows.TryGetValue(c, out list)) rows[c] = list = new List<SettingRow>();
            list.Add(new SettingRow { Title = t, Desc = d, Right = right });
            return right;
        }

        ToggleSwitch Row(Card c, string titleText, string desc)
        {
            ToggleSwitch tg = new ToggleSwitch();
            tg.AccessibleName = titleText;
            AddRow(c, titleText, desc, tg);
            Label t = rows[c][rows[c].Count - 1].Title;
            t.Click += delegate { if (tg.Enabled) tg.Checked = !tg.Checked; };
            return tg;
        }

        ChoiceBox ComboRow(Card c, string titleText, string desc, ChoiceBox cb)
        {
            return AddRow(c, titleText, desc, cb);
        }

        FlatButton ActionRow(Card c, string titleText, string desc, FlatButton button)
        {
            return AddRow(c, titleText, desc, button);
        }

        /// <summary>
        /// Zeilen einer Karte ab y anordnen (Breite W); die Höhe richtet sich nach der Erklärung (mindestens 64).
        /// Liefert das y unter der letzten Zeile.
        /// </summary>
        int LayoutRows(Card c, int W, int y)
        {
            List<SettingRow> list;
            if (!rows.TryGetValue(c, out list)) return y;
            int p = Theme.P(20);
            foreach (SettingRow r in list)
            {
                int rw = r.Right is ChoiceBox ? Theme.P(190) : r.Right.Width;
                int dw = Math.Max(Theme.P(60), W - 2 * p - rw - Theme.P(12));
                int dh = TextHeight(r.Desc, dw);
                int h = Math.Max(Theme.P(64), Theme.P(30) + dh + Theme.P(12));
                r.Title.Location = new Point(p, y + Theme.P(10));
                r.Desc.SetBounds(p, y + Theme.P(30), dw, Math.Max(1, dh));
                r.Desc.Visible = dh > 0;
                if (r.Right is ChoiceBox) r.Right.SetBounds(W - p - rw, y + (h - r.Right.Height) / 2, rw, r.Right.Height);
                else r.Right.Location = new Point(W - p - rw, y + (h - r.Right.Height) / 2);
                y += h;
            }
            return y;
        }

        /// <summary>Höhe einer Karte bei Breite W (ordnet ihren Inhalt dabei an).</summary>
        int LayoutCard(Card c, int W)
        {
            if (c == cImport && sameWidth != null)
            {
                int bw = sameWidth.Max(b => b.Width);
                foreach (FlatButton fb in sameWidth) fb.Width = bw;
            }
            int y = LayoutRows(c, W, Theme.P(52));
            if (c == cPhone) return LayoutPhone(W, y);
            if (c == cTls) return LayoutTls(W, y);
            if (c == cNet) return LayoutNet(W, y);
            if (c == cOpen) return LayoutOpen(W);
            return y + Theme.P(12);
        }

        static Label FieldLabel(Card c, string text)
        {
            Label l = Ui.Label(text, Theme.Body, Theme.Text, Theme.Surface);
            l.AutoSize = false;
            l.AutoEllipsis = true;
            c.Controls.Add(l);
            return l;
        }

        static InputBox Field(Card c, string accessibleName, bool mono)
        {
            InputBox b = new InputBox(mono, false);
            b.BackColor = Theme.Surface;
            b.Box.AccessibleName = accessibleName;
            c.Controls.Add(b);
            return b;
        }

        static Label Hint(Card c, string text)
        {
            Label l = Ui.WrapLabel(text, Theme.Small, Theme.TextDim, Theme.Surface);
            c.Controls.Add(l);
            return l;
        }

        /// <summary>Höhe eines Hinweistexts bei gegebener Breite.</summary>
        static int TextHeight(Label l, int width)
        {
            if (string.IsNullOrEmpty(l.Text)) return 0;
            return TextRenderer.MeasureText(l.Text, l.Font, new Size(Math.Max(10, width), 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Theme.P(2);
        }

        /// <summary>Hinweis an Position y setzen, liefert das neue y (darunter).</summary>
        static int PlaceHint(Label l, int x, int y, int w)
        {
            int h = TextHeight(l, w);
            l.SetBounds(x, y, w, Math.Max(1, h));
            l.Visible = h > 0;
            return h > 0 ? y + h + Theme.P(10) : y;
        }

        // =============== Anordnung ===============

        bool laying;

        void LayoutAll()
        {
            if (cards == null || laying) return;
            // Noch nicht an seinem Platz (beim Aufbau ist die Seite nur 150 px breit) oder minimiert: nicht anordnen.
            // Sonst entsteht eine einspaltige, sehr hohe Anordnung, deren Bildlaufbereich Windows danach nicht mehr
            // verkleinert – unten blieb eine große leere Fläche.
            if (!scroll.IsHandleCreated || scroll.Width < Theme.P(400) || scroll.Height < Theme.P(100)) return;
            laying = true;
            try
            {
                int pad = Theme.P(28), gap = Theme.P(16);
                // feste Breite ohne Bildlaufleiste: sonst springt beim Ein-/Ausblenden der Leiste auch eine waagrechte Leiste ein
                int cw = Math.Max(Theme.P(420) + 2 * pad, scroll.Width - SystemInformation.VerticalScrollBarWidth);
                // Inhaltsbreite höchstens 1200, keine Karten über die volle Breite großer Fenster
                int W = Math.Max(Theme.P(420), Math.Min(cw - 2 * pad, Theme.P(1200)));
                title.Location = new Point(pad - Theme.P(3), Theme.P(20));
                int top = Theme.P(84), y;
                if (W >= Theme.P(900))
                {
                    // zwei Spalten: jede Karte der Reihe nach in die gerade kürzere Spalte (Lesereihenfolge bleibt erhalten)
                    int lw = (W - gap) / 2, rw = W - gap - lw, rx = pad + lw + gap;
                    int ly = top, ry = top;
                    foreach (Card c in cards)
                    {
                        bool left = ly <= ry;
                        int w = left ? lw : rw;
                        int h = LayoutCard(c, w);
                        if (left) { c.SetBounds(pad, ly, w, h); ly += h + gap; }
                        else { c.SetBounds(rx, ry, w, h); ry += h + gap; }
                    }
                    y = Math.Max(ly, ry) - gap;
                }
                else
                {
                    y = top;
                    foreach (Card c in cards)
                    {
                        int h = LayoutCard(c, W);
                        c.SetBounds(pad, y, W, h);
                        y += h + gap;
                    }
                    y -= gap;
                }
                foreach (Card c in cards) c.Invalidate();
                // "Abbrechen" links, "Speichern" (primär) ganz rechts, 10 Abstand; links davon die Fehlerzeile
                y += gap + Theme.P(4);
                btnSave.Location = new Point(pad + W - btnSave.Width, y);
                btnCancel.Location = new Point(btnSave.Left - Theme.P(10) - btnCancel.Width, y);
                saveMsg.SetBounds(pad, y, Math.Max(Theme.P(40), btnCancel.Left - pad - Theme.P(12)), btnSave.Height);
                y += btnSave.Height;
                content.Size = new Size(cw, y + Theme.P(24));
                scroll.PerformLayout(); // Bildlaufbereich gleich an die neue Höhe anpassen (auch kleiner)
            }
            finally { laying = false; }
        }

        int LayoutPhone(int W, int y)
        {
            int p = Theme.P(20), w = W - 2 * p, g = Theme.P(12);
            y += Theme.P(8);
            int portW = Theme.P(96);
            lPort.SetBounds(p, y, portW, Theme.P(22));
            lAddress.SetBounds(p + portW + g, y, w - portW - g, Theme.P(22));
            y += Theme.P(24);
            port.SetBounds(p, y, portW, port.Height);
            address.SetBounds(p + portW + g, y, w - portW - g, address.Height);
            y += address.Height + Theme.P(8);
            y = PlaceHint(addressHint, p, y, w);
            lPass.SetBounds(p, y, w, Theme.P(22));
            y += Theme.P(24);
            btnPass.Location = new Point(p, y);
            btnLogoutAll.Location = new Point(btnPass.Right + Theme.P(8), y);
            y += btnPass.Height + Theme.P(8);
            y = PlaceHint(passHint, p, y, w);
            return y + Theme.P(8);
        }

        int LayoutTls(int W, int y)
        {
            int p = Theme.P(20), w = W - 2 * p, g = Theme.P(8);
            y += Theme.P(8);
            pFile.Location = new Point(p, y);
            pStore.Location = new Point(pFile.Right + g, y);
            y += pFile.Height + Theme.P(14);
            int bw = Theme.P(40);
            if (pFile.Checked)
            {
                lCert.SetBounds(p, y, w, Theme.P(22));
                y += Theme.P(24);
                certFile.SetBounds(p, y, w - bw - g, certFile.Height);
                browseCert.SetBounds(p + w - bw, y, bw, certFile.Height);
                y += certFile.Height + Theme.P(12);
                lKey.SetBounds(p, y, w, Theme.P(22));
                y += Theme.P(24);
                keyFile.SetBounds(p, y, w - bw - g, keyFile.Height);
                browseKey.SetBounds(p + w - bw, y, bw, keyFile.Height);
                y += keyFile.Height + Theme.P(12);
                lCertPass.SetBounds(p, y, w, Theme.P(22));
                y += Theme.P(24);
                int pw = Math.Min(Theme.P(200), w - btnCertApply.Width - g);
                certPass.SetBounds(p, y, pw, certPass.Height);
                btnCertApply.Location = new Point(p + pw + g, y + (certPass.Height - btnCertApply.Height) / 2);
                y += certPass.Height + Theme.P(10);
            }
            else
            {
                lName.SetBounds(p, y, w, Theme.P(22));
                y += Theme.P(24);
                int nw = w - btnCertApply.Width - g;
                certName.SetBounds(p, y, nw, certName.Height);
                btnCertApply.Location = new Point(p + nw + g, y + (certName.Height - btnCertApply.Height) / 2);
                y += certName.Height + Theme.P(10);
                y = PlaceHint(storeHint, p, y, w);
            }
            y = PlaceHint(certStatus, p, y, w);
            return y + Theme.P(8);
        }

        int LayoutNet(int W, int y)
        {
            int p = Theme.P(20), w = W - 2 * p;
            y += Theme.P(4);
            y = PlaceHint(netHint, p, y, w);
            return y + Theme.P(8);
        }

        int LayoutOpen(int W)
        {
            int p = Theme.P(20), w = W - 2 * p;
            int y = Theme.P(52);
            int q = Math.Min(Theme.P(220), w);
            qr.SetBounds((W - q) / 2, y, q, q);
            y += q + Theme.P(10);
            url.SetBounds(p, y, w, Theme.P(24));
            y += Theme.P(28);
            btnCopy.Location = new Point((W - btnCopy.Width) / 2, y);
            y += btnCopy.Height + Theme.P(12);
            y = PlaceHint(qrHint, p, y, w);
            y = PlaceHint(steps, p, y, w);
            lStatus.Location = new Point(p, y);
            y += Theme.P(24);
            y = PlaceHint(status, p, y, w);
            lFirewall.Location = new Point(p, y);
            y += Theme.P(24);
            y = PlaceHint(firewall, p, y, w);
            btnFirewall.Location = new Point(p, y);
            y += btnFirewall.Height + Theme.P(16);
            return y;
        }

        void SetCopyText(string text)
        {
            if (btnCopy.Text == text) return;
            btnCopy.Text = text;
            btnCopy.FitWidth();
            LayoutAll();
        }

        // =============== Hintergrund ===============

        // Änderung auf der Seite: eine alte Fehlermeldung verschwindet (übernommen wird erst mit "Speichern")
        void MarkDirty()
        {
            if (loading || saveMsg == null) return;
            if (saveMsg.Text.Length > 0) { saveMsg.Text = ""; }
        }

        // Enter = Speichern, Esc = Abbrechen (wie AcceptButton/CancelButton); Enter auf einem Knopf löst diesen aus
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Discard(); return true; }
            if (keyData == Keys.Enter)
            {
                Control a = ActiveDeepest();
                bool multi = a is TextBox && ((TextBox)a).Multiline;
                if (!(a is ButtonBase) && !(a is ChoiceBox) && !multi) { Save(); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        Control ActiveDeepest()
        {
            Control c = ActiveControl;
            while (c is ContainerControl && ((ContainerControl)c).ActiveControl != null) c = ((ContainerControl)c).ActiveControl;
            Form f = FindForm();
            if (f != null && f.ActiveControl != null)
            {
                c = f.ActiveControl;
                while (c is ContainerControl && ((ContainerControl)c).ActiveControl != null) c = ((ContainerControl)c).ActiveControl;
            }
            return c;
        }

        // "Abbrechen": Seite aus den gespeicherten Einstellungen neu aufbauen (Änderungen verwerfen)
        /// <summary>Nach dem Speichern wieder an dieselbe Stelle blättern.</summary>
        public void ScrollTo(int y)
        {
            if (y <= 0) return;
            BeginInvoke(new Action(delegate
            {
                try { scroll.AutoScrollPosition = new Point(0, y); } catch { }
            }));
        }

        void Discard()
        {
            DropChanges(); // Abbrechen verwirft ohne Rückfrage
            BeginInvoke(new Action(delegate { Main.Navigate(new SettingsView(Main)); }));
        }

        // =============== Steuerung per Handy ===============

        int MinPassword() { return tInternet.Checked ? 12 : 8; }

        void SetLoading(ToggleSwitch t, bool value)
        {
            loading = true;
            t.Checked = value;
            loading = false;
        }

        void WebToggled()
        {
            if (loading) return;
            // ohne Kennwort geht es nicht: gleich festlegen (gilt erst beim Speichern)
            if (tWeb.Checked && !HasPassword() && !SetPassword(MinPassword()))
            {
                SetLoading(tWeb, false);
                return;
            }
            // ohne Hintergrundbetrieb wäre die Seite weg, sobald das Fenster zu ist
            if (tWeb.Checked && !tBackground.Checked) tBackground.Checked = true;
            MarkDirty();
            UpdateState();
        }

        /// <summary>Kennwort-Dialog; das neue Kennwort wird erst beim Speichern übernommen.</summary>
        bool SetPassword(int minLength)
        {
            using (PasswordDialog d = new PasswordDialog(HasPassword(), minLength))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return false;
                pendingPass = Secret.Protect(d.Password);
            }
            MarkDirty();
            UpdateState();
            return true;
        }

        int PendingPasswordLength()
        {
            return Secret.Unprotect(pendingPass ?? AppSettings.Current.WebPass).Length;
        }

        bool HasPassword() { return pendingPass != null || AppSettings.Current.HasWebPassword; }

        // =============== Speichern ===============

        void Fail(string text, Control focus)
        {
            saveMsg.Text = text;
            saveMsg.ForeColor = Theme.Err;
            LayoutAll();
            if (focus != null) focus.Focus();
        }

        /// <summary>Alle gesammelten Änderungen übernehmen; den Webserver nur neu starten, wenn nötig.</summary>
        void Save()
        {
            AppSettings s = AppSettings.Current;
            int p;
            if (!int.TryParse(port.Text.Trim(), out p) || p < 1024 || p > 65535) { Fail(Ui.Get(TextId.PortRange), port.Box); return; }
            string a = address.Text.Trim();
            if (a.Contains("/") || a.Contains(" ") || a.Contains("://"))
            { Fail(Ui.Get(TextId.AddressOnlyName), address.Box); return; }
            if (tWeb.Checked && !HasPassword()) { Fail(Ui.Get(TextId.PleaseSetPassword), btnPass); return; }
            if (tInternet.Checked && !tHttps.Checked) { Fail(Ui.Get(TextId.InternetNeedsHttps), tHttps); return; }
            if (tInternet.Checked && PendingPasswordLength() < 12)
            { Fail(Ui.Get(TextId.InternetNeeds12), btnPass); return; }

            string mode = pFile.Checked ? "Datei" : "Speicher";
            string cf = certFile.Text.Trim(), kf = CertLoader.IsPfx(cf) ? "" : keyFile.Text.Trim(), name = certName.Text.Trim();
            bool passOfCertChanged = certPass.Text != Secret.Unprotect(s.CertPass);
            string protectedCertPass = passOfCertChanged ? Secret.Protect(certPass.Text) : s.CertPass;
            bool certChanged = mode != (s.CertMode ?? "Speicher") || cf != (s.CertFile ?? "") || kf != (s.CertKeyFile ?? "") ||
                               name != (s.CertName ?? "") || passOfCertChanged;
            List<string> names = null;
            if (tHttps.Checked && (certChanged || !s.WebHttps))
            {
                // Zertifikat vor dem Übernehmen prüfen (wie Wake on LAN)
                if (mode == "Datei" ? cf.Length == 0 : name.Length == 0)
                {
                    Fail(mode == "Datei" ? Ui.Get(TextId.PleaseChooseCert) : Ui.Get(TextId.PleaseEnterDomain),
                        mode == "Datei" ? certFile.Box : certName.Box);
                    return;
                }
                Cursor = Cursors.WaitCursor;
                try
                {
                    using (X509Certificate2 c = CertProvider.Load(mode, name, cf, kf, protectedCertPass, CertLoader.TestKeyName))
                    {
                        names = CertProvider.DnsNames(c);
                        if (c.NotAfter < DateTime.Now) { Fail(Ui.Get(TextId.CertExpired, Ui.Date(c.NotAfter)), null); return; }
                    }
                }
                catch (Exception ex) { Fail(ex.Message, null); return; }
                finally { Cursor = Cursors.Default; CertLoader.DeleteTestKey(); }
            }

            int logDays = cbLogDays.SelectedIndex >= 0 && cbLogDays.SelectedIndex < LogDayChoices.Length ? LogDayChoices[cbLogDays.SelectedIndex] : s.LogDays;
            bool explorerChanged = tExplorer.Checked != s.ExplorerEntry;
            bool logsChanged = logDays != s.LogDays;
            bool passChanged = pendingPass != null;

            s.Background = tBackground.Checked;
            // „Mit Windows starten“ nur übernehmen, wenn es hier umgeschaltet wurde (das Tray-Menü ändert es sofort)
            bool autostartChanged = tAutostart.Checked != autostartWas;
            if (autostartChanged) s.Autostart = tAutostart.Checked;
            s.WindowRememberPosition = tRememberPos.Checked;
            bool autoInstallNow = tAutoCheck.Checked && tAutoInstall.Checked && !s.AutoUpdate;
            s.UpdateCheck = tAutoCheck.Checked;
            s.AutoUpdate = tAutoCheck.Checked && tAutoInstall.Checked;
            s.NoAskBackground = !tAskBg.Checked;
            s.PreventSleep = tAwake.Checked;
            bool adminNow = tAdmin.Checked && !s.AlwaysAdmin && !Elevation.IsAdmin;
            s.AlwaysAdmin = tAdmin.Checked;
            s.ExplorerEntry = tExplorer.Checked;
            s.LogDays = logDays;
            s.AfterAll = AfterAllKeys[Math.Max(0, Math.Min(AfterAllKeys.Length - 1, cbAfterAll.SelectedIndex))];
            s.RowHeight = RowHeightChoices[Math.Max(0, Math.Min(RowHeightChoices.Length - 1, cbRowHeight.SelectedIndex))];
            string langKey = cbLanguage.SelectedIndex == 1 ? "DE" : cbLanguage.SelectedIndex == 2 ? "EN" : "Auto";
            bool langChanged = !string.Equals(langKey, s.Language ?? "Auto", StringComparison.OrdinalIgnoreCase);
            s.Language = langKey;
            s.WebEnabled = tWeb.Checked;
            s.WebPort = p;
            // Adresse aus dem Zertifikat übernehmen, wenn keine eingetragen ist
            if (a.Length == 0 && names != null && names.Count > 0 && !names[0].StartsWith("*")) a = names[0];
            s.WebHost = a;
            s.WebHttps = tHttps.Checked;
            s.WebInternet = tInternet.Checked;
            if (certChanged)
            {
                s.CertMode = mode;
                s.CertFile = cf;
                s.CertKeyFile = kf;
                s.CertPass = protectedCertPass;
                s.CertName = name;
            }
            if (passChanged) s.WebPass = pendingPass;
            try { s.Save(); }
            catch (Exception ex) { Fail(Ui.Get(TextId.SaveFailed) + " " + ex.Message, null); return; }

            if (autostartChanged) s.ApplyAutostart();
            Main.UpdateTray();
            if (autoInstallNow) Main.AutoUpdateEnabled(); // schon eine neue Version bekannt: gleich versuchen
            if (explorerChanged) { if (s.ExplorerEntry) ExplorerMenu.Apply(); else ExplorerMenu.Disable(); }
            if (logsChanged) ThreadPool.QueueUserWorkItem(delegate { Store.CleanupLogs(true); });
            if (passChanged || pendingLogoutAll) WebAuth.LogoutAll();
            if (certChanged)
            {
                CertProvider.Reset();
                if (s.WebHttps) WebServer.Stop(); // neues Zertifikat laden
            }
            WebServer.Apply(); // startet nur neu, wenn sich Ein/Aus, Port, HTTPS oder das Zertifikat geändert haben

            pendingPass = null;
            pendingLogoutAll = false;
            loading = true;
            address.Text = s.WebHost ?? "";
            loading = false;
            RememberState(); // gespeichert: keine Rückfrage beim Neuaufbau oder Neustart
            if (langChanged)
            {
                // neue Sprache gleich übernehmen: Hauptfenster (Navigation, Infobereich, Hinweisleiste) und diese Seite neu
                Ui.Language = Ui.ParseLanguage(s.Language);
                Main.RefreshLanguage();
                if (s.ExplorerEntry) ExplorerMenu.Apply(); // Einträge im Explorer-Menü in der neuen Sprache
            }
            // kurze Meldung oben im Hauptfenster
            string done = s.WebEnabled && WebServer.Running ? Ui.Get(TextId.SavedPhone, WebServer.PhoneUrl() + "/")
                        : s.WebEnabled ? Ui.Get(TextId.SavedPhoneNotStarted, WebServer.LastError ?? Ui.Get(TextId.UnknownError))
                        : Ui.Get(TextId.Saved);
            MainForm main = Main;
            if (adminNow && MessageBox.Show(Ui.Get(TextId.AskRestartAdmin), "Sync Pilot",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                BeginInvoke(new Action(delegate { main.RestartAsAdmin(null); }));
                return;
            }
            // Speichern schließt die Seite nicht: frisch mit den gespeicherten Werten anzeigen (gleiche Bildlaufposition),
            // oben die kurze grüne Meldung
            int keepScroll = scroll.VerticalScroll.Value;
            BeginInvoke(new Action(delegate
            {
                SettingsView fresh = new SettingsView(main);
                main.Navigate(fresh);
                fresh.ScrollTo(keepScroll);
                main.ShowNotice(done, !s.WebEnabled || WebServer.Running);
            }));
        }

        // =============== HTTPS ===============

        void UpdateCertMode()
        {
            bool file = pFile.Checked;
            foreach (Control c in new Control[] { lCert, certFile, browseCert, lKey, keyFile, browseKey, lCertPass, certPass })
                c.Visible = file;
            foreach (Control c in new Control[] { lName, certName, storeHint }) c.Visible = !file;
            certStatus.Text = "";
        }

        void ChooseFile(InputBox box, string titleText, string filter, bool isCert)
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = titleText;
                d.Filter = filter;
                d.CheckFileExists = true;
                try
                {
                    string cur = box.Text.Trim().Length > 0 ? box.Text.Trim() : certFile.Text.Trim();
                    string dir = cur.Length > 0 ? Path.GetDirectoryName(cur) : null;
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) d.InitialDirectory = dir;
                }
                catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                box.Text = d.FileName;
                if (isCert)
                {
                    // passenden Schlüssel daneben vorschlagen, bei .pfx/.p12 keinen
                    if (CertLoader.IsPfx(d.FileName)) keyFile.Text = "";
                    else if (keyFile.Text.Trim().Length == 0 || !File.Exists(keyFile.Text.Trim())) keyFile.Text = CertLoader.GuessKeyFile(d.FileName);
                }
                certStatus.Text = "";
                LayoutAll();
            }
        }

        /// <summary>Zertifikat im Hintergrund prüfen (übernommen wird es erst mit "Speichern").</summary>
        void ApplyCertificate()
        {
            string mode = pFile.Checked ? "Datei" : "Speicher";
            string cf = certFile.Text.Trim(), kf = CertLoader.IsPfx(certFile.Text.Trim()) ? "" : keyFile.Text.Trim();
            string protectedPass = Secret.Protect(certPass.Text);
            string name = certName.Text.Trim();
            if (mode == "Datei" ? cf.Length == 0 : name.Length == 0)
            {
                ShowCertStatus(mode == "Datei" ? Ui.Get(TextId.PleaseChooseCert) : Ui.Get(TextId.PleaseEnterDomain), Theme.Err);
                return;
            }
            int run = ++certRun;
            btnCertApply.Enabled = false;
            ShowCertStatus(Ui.Get(TextId.CheckingCert), Theme.TextDim);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string text;
                bool ok = false, warn = false;
                List<string> names = null;
                try
                {
                    using (X509Certificate2 c = CertProvider.Load(mode, name, cf, kf, protectedPass, CertLoader.TestKeyName))
                    {
                        names = CertProvider.DnsNames(c);
                        text = (names.Count > 0 ? string.Join(", ", names) : c.Subject) + " · " + Ui.Get(TextId.ValidUntil, Ui.Date(c.NotAfter));
                        ok = true;
                        if (c.NotAfter < DateTime.Now.AddDays(14)) { text += " – " + Ui.Get(TextId.ExpiresSoon); warn = true; }
                    }
                }
                catch (Exception ex) { text = ex.Message; }
                finally { CertLoader.DeleteTestKey(); }
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (run != certRun) return;
                        btnCertApply.Enabled = true;
                        if (!ok)
                        {
                            ShowCertStatus(text, Theme.Err);
                            return;
                        }
                        // Adresse aus dem Zertifikat vorschlagen, wenn bisher keine eingetragen ist
                        if (address.Text.Trim().Length == 0 && names != null && names.Count > 0 && !names[0].StartsWith("*"))
                            address.Text = names[0];
                        ShowCertStatus(Ui.Get(TextId.CertChecked, text), warn ? Theme.Warn : Theme.Ok);
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        void ShowCertStatus(string text, Color color)
        {
            certStatus.Text = text;
            certStatus.ForeColor = color;
            LayoutAll();
        }

        bool CertConfigured()
        {
            AppSettings s = AppSettings.Current;
            return s.CertMode == "Datei" ? !string.IsNullOrEmpty(s.CertFile) : !string.IsNullOrEmpty(s.CertName);
        }

        void HttpsToggled()
        {
            if (loading) return;
            // aus dem Internet nur mit HTTPS
            if (!tHttps.Checked && tInternet.Checked) SetLoading(tInternet, false);
            MarkDirty();
            UpdateState();
        }

        // =============== Internet ===============

        void InternetToggled()
        {
            if (loading) return;
            if (tInternet.Checked)
            {
                if (!tHttps.Checked)
                {
                    SetLoading(tInternet, false);
                    return;
                }
                if (PendingPasswordLength() < 12)
                {
                    DialogResult r = MessageBox.Show(Ui.Get(TextId.AskNew12Password), "Sync Pilot",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (r != DialogResult.Yes || !SetPassword(12))
                    {
                        SetLoading(tInternet, false);
                        return;
                    }
                }
            }
            MarkDirty();
            UpdateState();
        }

        // =============== QR-Code, Status, Firewall ===============

        void UpdateQr()
        {
            if (!WebServer.Running)
            {
                qrBase = null;
                qr.Text = "";
                qr.Message = AppSettings.Current.WebEnabled ? Ui.Get(TextId.NotStarted) : Ui.Get(TextId.SwitchedOff);
                return;
            }
            string b = WebServer.PhoneUrl();
            if (b == qrBase) return;
            qrBase = b;
            try
            {
                qr.Text = b + "/#pair=" + WebAuth.NewPairCode();
                qr.Message = null;
            }
            catch (ArgumentException)
            {
                qr.Text = "";
                qr.Message = Ui.Get(TextId.AddressTooLongQr);
            }
        }

        void UpdateState()
        {
            AppSettings s = AppSettings.Current;
            bool on = s.WebEnabled;
            btnPass.Text = (HasPassword() ? Ui.Get(TextId.Change) : Ui.Get(TextId.SetPassword)) + " …";
            btnPass.FitWidth();
            btnLogoutAll.Enabled = s.HasWebPassword && !pendingLogoutAll;
            if (pendingPass != null)
                passHint.Text = Ui.Get(TextId.PassHintNew);
            else if (pendingLogoutAll)
                passHint.Text = Ui.Get(TextId.PassHintLogout);
            else
                passHint.Text = Ui.Get(TextId.PassHintMin, MinPassword());
            tInternet.Enabled = tHttps.Checked;
            pFile.Enabled = pStore.Enabled = true;

            UpdateQr();
            string link = WebServer.PhoneUrl() + "/";
            url.Text = on ? link : "";
            btnCopy.Enabled = on && WebServer.Running;
            SetCopyText(Ui.Get(TextId.CopyLink));

            if (!on)
            {
                status.Text = Ui.Get(TextId.SwitchedOff) + ".";
                status.ForeColor = Theme.TextDim;
            }
            else if (WebServer.Running)
            {
                status.Text = Ui.Get(WebServer.Https ? TextId.RunningHttps : TextId.Running) + " – " +
                    Ui.Get(s.WebInternet && WebServer.Https ? TextId.ReachInternet : TextId.ReachHome);
                status.ForeColor = Theme.Ok;
                DateTime locked = WebAuth.ExternalLockedUntil;
                if (s.WebInternet && locked > DateTime.UtcNow)
                {
                    status.Text = Ui.Get(TextId.InternetLocked, locked.ToLocalTime().ToString("HH:mm"));
                    status.ForeColor = Theme.Warn;
                }
            }
            else
            {
                status.Text = Ui.Get(TextId.NotStarted) + ": " + (WebServer.LastError ?? (s.HasWebPassword ? Ui.Get(TextId.UnknownError) : Ui.Get(TextId.NoPasswordSet)));
                status.ForeColor = Theme.Err;
            }
            LayoutAll();
        }

        void CheckFirewall()
        {
            int p = AppSettings.Current.WebPort;
            int run = ++firewallRun;
            firewall.Text = Ui.Get(TextId.Checking);
            firewall.ForeColor = Theme.TextDim;
            btnFirewall.Enabled = false;
            LayoutAll();
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool windowsActive;
                string problem = Firewall.Problem(p, out windowsActive);
                string other = Firewall.ThirdParty();
                string text, hint = null;
                if (other != null && !windowsActive)
                {
                    // Windows-Firewall aus, eine andere Firewall (z. B. ESET) übernimmt
                    text = Ui.Get(TextId.OtherFirewall, Ui.Quote(other), p) +
                           (AppSettings.Current.WebInternet && AppSettings.Current.WebHttps ? "." : " " + Ui.Get(TextId.HomeOnly) + ".");
                    problem = null;
                    hint = text;
                }
                else
                {
                    text = problem == null ? Ui.Get(TextId.PortAllowed, p) : problem + ".";
                    if (other != null)
                        text += " " + Ui.Get(TextId.AlsoOtherFirewall, Ui.Quote(other), p);
                }
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (run != firewallRun) return;
                        firewall.Text = text;
                        firewall.ForeColor = problem != null ? Theme.Warn : hint != null || other != null ? Theme.TextDim : Theme.Ok;
                        btnFirewall.Enabled = problem != null;
                        LayoutAll();
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        void AllowFirewall()
        {
            string error = Firewall.Allow(AppSettings.Current.WebPort);
            if (error != null) MessageBox.Show(error, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            CheckFirewall();
        }
    }

    /// <summary>QR-Code als Bild (dunkle Module auf weißem Grund, auch im Dunkelmodus); ohne Inhalt ein Hinweistext.</summary>
    public sealed class QrBox : Control
    {
        QrCode code;
        string message;

        public QrBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = Theme.Body;
        }

        /// <summary>Hinweis statt QR-Code (z. B. "Ausgeschaltet").</summary>
        public string Message
        {
            get { return message; }
            set { message = value; Invalidate(); }
        }

        /// <summary>Inhalt des QR-Codes. Wirft ArgumentException, wenn er zu lang ist.</summary>
        public override string Text
        {
            get { return base.Text; }
            set
            {
                QrCode c = string.IsNullOrEmpty(value) ? null : new QrCode(value);
                code = c;
                base.Text = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, r, Theme.P(8), Color.White);
            Theme.DrawRound(g, r, Theme.P(8), Theme.Border, 1f);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            if (code == null)
            {
                TextRenderer.DrawText(g, message ?? "", Font, ClientRectangle, Color.FromArgb(140, 140, 140),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            int modules = code.Size + 8; // 4 Module Ruhezone ringsum
            int cell = Math.Max(1, Math.Min(Width, Height) / modules);
            int total = cell * modules;
            int ox = (Width - total) / 2 + 4 * cell, oy = (Height - total) / 2 + 4 * cell;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(20, 20, 20)))
                for (int y = 0; y < code.Size; y++)
                    for (int x = 0; x < code.Size; x++)
                        if (code[x, y]) g.FillRectangle(b, ox + x * cell, oy + y * cell, cell, cell);
        }
    }

    /// <summary>Kennwort für den Handy-Zugriff festlegen (zweimal eingeben, mindestens 8 bzw. 12 Zeichen).</summary>
    public class PasswordDialog : Form
    {
        readonly InputBox p1, p2;
        readonly Label error;
        public string Password { get { return p1.Text; } }

        public PasswordDialog(bool change, int minLength)
        {
            Text = change ? Ui.Get(TextId.ChangePassword) : Ui.Get(TextId.SetPasswordTitle);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            FormBorderStyle = FormBorderStyle.Sizable;
            SizeGripStyle = SizeGripStyle.Hide;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            int W = Theme.P(400), pad = Theme.P(24), w = W - 2 * pad, y = Theme.P(20);
            Label info = Ui.WrapLabel(Ui.Get(TextId.PasswordInfo, minLength) + (change ? " " + Ui.Get(TextId.AllDevicesLoggedOut) : ""), Theme.Small, Theme.TextDim, Theme.Bg);
            int ih = TextRenderer.MeasureText(info.Text, Theme.Small, new Size(w, 0), TextFormatFlags.WordBreak).Height;
            info.SetBounds(pad, y, w, ih);
            y += ih + Theme.P(8);
            Label l1 = Ui.Label(Ui.Get(TextId.Password), Theme.Body, Theme.Text, Theme.Bg);
            l1.Location = new Point(pad, y);
            p1 = new InputBox(false, false);
            p1.BackColor = Theme.Bg;
            p1.Box.UseSystemPasswordChar = true;
            p1.Box.AccessibleName = Ui.Get(TextId.Password);
            p1.SetBounds(pad, y + Theme.P(22), w, p1.Height);
            y += Theme.P(70);
            Label l2 = Ui.Label(Ui.Get(TextId.RepeatPassword), Theme.Body, Theme.Text, Theme.Bg);
            l2.Location = new Point(pad, y);
            p2 = new InputBox(false, false);
            p2.BackColor = Theme.Bg;
            p2.Box.UseSystemPasswordChar = true;
            p2.Box.AccessibleName = Ui.Get(TextId.RepeatPassword);
            p2.SetBounds(pad, y + Theme.P(22), w, p2.Height);
            y += Theme.P(66);
            error = Ui.WrapLabel("", Theme.Small, Theme.Err, Theme.Bg);
            error.SetBounds(pad, y, w, Theme.P(22));
            y += Theme.P(30);
            FlatButton ok = new FlatButton(Ui.Get(TextId.Ok), null, BtnKind.Primary);
            FlatButton cancel = new FlatButton(Ui.Get(TextId.Cancel), null, BtnKind.Secondary);
            ok.Width = Math.Max(ok.Width, Theme.P(90));
            ok.Location = new Point(W - pad - ok.Width, y);
            cancel.Location = new Point(ok.Left - Theme.P(10) - cancel.Width, y);
            ok.Click += delegate
            {
                if (p1.Text.Length < minLength) { error.Text = Ui.Get(TextId.MinChars, minLength); return; }
                if (p1.Text != p2.Text) { error.Text = Ui.Get(TextId.EntriesDiffer); return; }
                DialogResult = DialogResult.OK;
            };
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            y += ok.Height + Theme.P(20);
            Controls.AddRange(new Control[] { info, l1, p1, l2, p2, error, ok, cancel });
            ClientSize = new Size(W, y);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            MinimumSize = Size;
            MaximumSize = Size;
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x0084)
            {
                int hit = m.Result.ToInt32();
                if (hit >= 10 && hit <= 17) m.Result = (IntPtr)1;
            }
        }
    }

    /// <summary>Gemeinsame Grundlage der kleinen Dialoge: normaler Rahmen, feste Größe, dunkle Titelleiste.</summary>
    public class FixedDialog : Form
    {
        public FixedDialog(string title)
        {
            Text = title;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            FormBorderStyle = FormBorderStyle.Sizable;
            SizeGripStyle = SizeGripStyle.Hide;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            MinimumSize = Size;
            MaximumSize = Size;
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x0084)
            {
                int hit = m.Result.ToInt32();
                if (hit >= 10 && hit <= 17) m.Result = (IntPtr)1;
            }
        }
    }
}
