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
        readonly ToggleSwitch tBackground, tAutostart, tAskBg, tAwake, tAdmin, tExplorer, tWeb, tHttps, tAllowHttp, tInternet;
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
        readonly InfoLine saveMsg;
        string pendingPass;      // neues Kennwort (verschlüsselt), gilt erst beim Speichern
        bool pendingLogoutAll;   // "Alle Handys abmelden" erst beim Speichern

        public override string NavKey { get { return "settings"; } }
        public override string PageTitle { get { return L.T("Einstellungen"); } }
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

            title = Ui.Label(L.T("Einstellungen"), Theme.H1, Theme.Text, Theme.Bg);
            content.Controls.Add(title);

            // ---------- Allgemein ----------
            cLogs = Section(L.T("Allgemein"));
            // Sprache (Regel „Sprachen“): Automatisch (erkannte Sprache) / Deutsch / English
            cbLanguage = Ui.Combo();
            cbLanguage.AccessibleName = L.T("Sprache");
            cbLanguage.Items.AddRange(L.Choices());
            cbLanguage.SelectedIndex = L.ChoiceIndex(s.Language);
            cbLanguage.SelectedIndexChanged += delegate { MarkDirty(); };
            ComboRow(cLogs, L.T("Sprache"), L.T("Sprache der Oberfläche und der Handy-Seite. Automatisch: Fenster nach der Windows-Anzeigesprache, Handy-Seite nach der Sprache des Browsers. Verlauf und Protokolle erscheinen ebenfalls in dieser Sprache."), cbLanguage);
            cbLogDays = Ui.Combo();
            cbLogDays.AccessibleName = L.T("Protokolle aufbewahren");
            foreach (int d in LogDayChoices) cbLogDays.Items.Add(d == 0 ? L.T("Unbegrenzt") : L.F("{0} Tage", d));
            int li = Array.IndexOf(LogDayChoices, s.LogDays);
            if (li < 0) { cbLogDays.Items.Add(L.F("{0} Tage", s.LogDays)); li = cbLogDays.Items.Count - 1; }
            cbLogDays.SelectedIndex = li;
            cbLogDays.SelectedIndexChanged += delegate { MarkDirty(); };
            ComboRow(cLogs, L.T("Protokolle aufbewahren"), L.T("Ältere Protokolle werden automatisch gelöscht, der Verlauf bleibt. Automatische Läufe ohne Änderungen schreiben kein Protokoll."), cbLogDays);
            cbAfterAll = Ui.Combo();
            cbAfterAll.AccessibleName = L.T("Nach „Alle synchronisieren“");
            cbAfterAll.Items.AddRange(new object[] { L.T("Nichts tun"), L.T("Herunterfahren"), L.T("Ruhezustand"), L.T("Energiesparmodus") });
            cbAfterAll.SelectedIndex = Math.Max(0, Array.IndexOf(AfterAllKeys, s.AfterAll ?? "Nichts"));
            cbAfterAll.SelectedIndexChanged += delegate { MarkDirty(); };
            ComboRow(cLogs, L.T("Nach „Alle synchronisieren“"), L.T("Den PC danach ausschalten oder schlafen legen – mit 60 Sekunden Countdown zum Abbrechen. Nicht nach einem Abbruch."), cbAfterAll);

            // ---------- Start und Hintergrund ----------
            cBack = Section(L.T("Start und Hintergrund"));
            tBackground = Row(cBack, L.T("Im Infobereich weiterlaufen"), L.T("Beim Schließen des Fensters läuft Sync Pilot unten rechts im Infobereich weiter – nötig für den Handy-Zugriff."));
            tAutostart = Row(cBack, L.T("Mit Windows starten"), L.T("Startet nach der Anmeldung unsichtbar im Infobereich."));
            // Rückfrage beim Speichern von Aufgaben mit Ereignissen (dort per „Nicht mehr fragen“ abschaltbar)
            tAskBg = Row(cBack, L.T("Bei Aufgaben mit Ereignissen nachfragen"), L.T("Fragt beim Speichern, ob Sync Pilot im Hintergrund und mit Windows laufen soll, solange das noch aus ist."));
            tAwake = Row(cBack, L.T("Standby während des Abgleichs verhindern"), L.T("Solange ein Abgleich oder eine Analyse läuft, geht der PC nicht von selbst in den Standby. Der Bildschirm darf trotzdem ausgehen."));
            tAdmin = Row(cBack, L.T("Immer als Administrator starten"),
                L.T(Elevation.IsAdmin ? "Läuft gerade als Administrator." : "Läuft gerade ohne.") + " " + L.T("Nur nötig für Admin-Aufgaben bei Ereignissen oder vom Handy. Windows fragt bei jedem Start nach."));
            tBackground.Checked = s.Background;
            tAutostart.Checked = s.Autostart;
            autostartWas = s.Autostart;
            tAskBg.Checked = !s.NoAskBackground;
            tAwake.Checked = s.PreventSleep;
            tAdmin.Checked = s.AlwaysAdmin;

            // ---------- Darstellung (Fachkarte): Zeilenhöhe der Aufgabenliste ----------
            cLook = Section(L.T("Darstellung"));
            cbRowHeight = Ui.Combo();
            cbRowHeight.AccessibleName = L.T("Zeilenhöhe");
            cbRowHeight.Items.AddRange(new object[] { L.T("Kompakt"), L.T("Normal"), L.T("Groß") });
            cbRowHeight.SelectedIndex = Math.Max(0, Array.IndexOf(RowHeightChoices, s.ListRowHeight));
            cbRowHeight.SelectedIndexChanged += delegate { MarkDirty(); };
            ComboRow(cLook, L.T("Zeilenhöhe"), L.T("Höhe der Zeilen in der Aufgabenliste (Listenansicht)."), cbRowHeight);

            // ---------- Explorer (Fachkarte) ----------
            cExplorer = Section(L.T("Explorer"));
            tExplorer = Row(cExplorer, L.T("Im Rechtsklickmenü von Ordnern"), L.T("Rechtsklick auf Ordner A › Sync Pilot › „Als Ordner A wählen“, dann Rechtsklick auf Ordner B › „Mit … abgleichen“. Unter Windows 11 bei „Weitere Optionen anzeigen“."));
            tExplorer.Checked = s.ExplorerEntry;

            // ---------- Steuerung per Handy ----------
            cPhone = Section(L.T("Steuerung per Handy"));
            tWeb = Row(cPhone, L.T("Webseite für Handy und Tablet"), L.T("Aufgaben ansehen, analysieren, synchronisieren und Konflikte entscheiden – im Browser des Handys."));
            tWeb.Checked = s.WebEnabled;
            lPort = FieldLabel(cPhone, L.T("Port"));
            port = Field(cPhone, L.T("Port"), false);
            port.Text = s.WebPort.ToString();
            lAddress = FieldLabel(cPhone, L.T("Adresse für das Handy"));
            address = Field(cPhone, L.T("Adresse für das Handy"), false);
            address.Text = s.WebHost ?? "";
            addressHint = Hint(cPhone, L.T("Rechnername, IP-Adresse oder Domain/DynDNS-Name (wie im Zertifikat). Leer = automatisch. Daraus entstehen Link und QR-Code."));
            lPass = FieldLabel(cPhone, L.T("Kennwort"));
            btnPass = new FlatButton(L.T("Festlegen") + " …", "\uE72E", BtnKind.Secondary);
            btnPass.Click += delegate { SetPassword(MinPassword()); };
            btnLogoutAll = new FlatButton(L.T("Alle Handys abmelden"), "\uE7E8", BtnKind.Secondary);
            FlatButton.Row(btnPass, btnLogoutAll);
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
            cTls = Section(L.T("Verschlüsselung (HTTPS)"));
            tHttps = Row(cTls, L.T("Verschlüsselt über HTTPS"), L.T("Mit eigenem Zertifikat, z. B. von Let's Encrypt. Nötig für den Zugriff aus dem Internet."));
            tHttps.Checked = s.WebHttps;
            // Regel „Weboberflächen: HTTP im Heimnetz“ (22.12.2026): ohne HTTPS nur nach ausdrücklichem Einschalten
            tAllowHttp = Row(cTls, L.T("Unverschlüsselt im Heimnetz erlauben (HTTP)"),
                L.T("Nur ohne HTTPS: Kennwort und Daten gehen lesbar durchs Heimnetz. Die Anmeldung gilt dann höchstens 12 Stunden und nur bis zum Schließen des Browsers."));
            tAllowHttp.Checked = s.WebAllowHttp;
            pFile = new Pill(L.T("Zertifikatsdatei"), false);
            pStore = new Pill(L.T("Windows-Zertifikatspeicher"), false);
            pFile.Checked = s.CertMode == "Datei";
            pStore.Checked = !pFile.Checked;
            pFile.CheckedChanged += delegate { if (pFile.Checked) { UpdateCertMode(); LayoutAll(); MarkDirty(); } };
            pStore.CheckedChanged += delegate { if (pStore.Checked) { UpdateCertMode(); LayoutAll(); MarkDirty(); } };
            lCert = FieldLabel(cTls, L.T("Zertifikat (.crt, .pem, .cer, .pfx, .p12)"));
            certFile = Field(cTls, L.T("Zertifikatsdatei"), false);
            certFile.Text = s.CertFile ?? "";
            browseCert = new FlatButton("", Theme.GOpenFolder, BtnKind.Secondary);
            browseCert.AccessibleName = L.T("Zertifikat auswählen");
            browseCert.Click += delegate { ChooseFile(certFile, L.T("Zertifikat auswählen"), L.T("Zertifikate (*.crt;*.pem;*.cer;*.pfx;*.p12)") + "|*.crt;*.pem;*.cer;*.pfx;*.p12|" + L.T("Alle Dateien (*.*)") + "|*.*", true); };
            lKey = FieldLabel(cTls, L.T("Privater Schlüssel (.key, .pem) – nicht bei .pfx/.p12"));
            keyFile = Field(cTls, L.T("Privater Schlüssel"), false);
            keyFile.Text = s.CertKeyFile ?? "";
            browseKey = new FlatButton("", Theme.GOpenFolder, BtnKind.Secondary);
            FlatButton.Icon(browseCert, Theme.P(32));
            FlatButton.Icon(browseKey, Theme.P(32));
            // Durchsuchen: Ordner-Symbol mit Tooltip (Symbolliste vom 21.12.2026)
            ModernToolTip browseTip = new ModernToolTip();
            browseTip.SetToolTip(browseCert, L.T("Durchsuchen …"));
            browseTip.SetToolTip(browseKey, L.T("Durchsuchen …"));
            browseKey.AccessibleName = L.T("Privaten Schlüssel auswählen");
            browseKey.Click += delegate { ChooseFile(keyFile, L.T("Privaten Schlüssel auswählen"), L.T("Schlüssel (*.key;*.pem)") + "|*.key;*.pem|" + L.T("Alle Dateien (*.*)") + "|*.*", false); };
            lCertPass = FieldLabel(cTls, L.T("Kennwort (nur .pfx/.p12)"));
            certPass = Field(cTls, L.T("Kennwort der PFX-Datei"), false);
            certPass.Box.UseSystemPasswordChar = true;
            certPass.Text = Secret.Unprotect(s.CertPass);
            lName = FieldLabel(cTls, L.T("Domain im Zertifikat (z. B. sync.meinedomain.de)"));
            certName = Field(cTls, L.T("Domain im Zertifikat"), false);
            certName.Text = s.CertName ?? "";
            storeHint = Hint(cTls, L.T("Z. B. von win-acme abgelegt und automatisch verlängert – Sync Pilot nimmt immer das neueste gültige Zertifikat."));
            btnCertApply = new FlatButton(L.T("Prüfen und übernehmen"), Theme.GCheck, BtnKind.Secondary);
            FlatButton.Row(btnCertApply);
            btnCertApply.Click += delegate { ApplyCertificate(); };
            certStatus = Hint(cTls, "");
            cTls.Controls.AddRange(new Control[] { pFile, pStore, browseCert, browseKey, btnCertApply });

            // ---------- Internet ----------
            cNet = Section(L.T("Zugriff aus dem Internet"));
            tInternet = Row(cNet, L.T("Auch aus dem Internet erreichbar"), L.T("Portweiterleitung im Router auf diesen PC. Nur mit HTTPS und einem Kennwort ab 12 Zeichen."));
            tInternet.Checked = s.WebInternet && s.WebHttps;
            netHint = Hint(cNet, L.T("Schutz: Nach 5 falschen Kennwörtern ist eine Adresse 10 Minuten gesperrt, nach 15 in einer Stunde die Anmeldung von außen 1 Stunde – im Heimnetz geht es weiter. Aus: Die Seite nimmt nur Verbindungen aus dem Heimnetz und per VPN an."));

            // ---------- Auf dem Handy öffnen ----------
            cOpen = Section(L.T("Auf dem Handy öffnen"));
            qr = new QrBox();
            qr.AccessibleName = L.T("QR-Code zum Anmelden am Handy");
            url = Ui.Label("", Theme.Bold, Theme.AccentSoftText, Theme.Surface);
            url.AutoSize = false;
            url.AutoEllipsis = true;
            url.TextAlign = ContentAlignment.MiddleCenter;
            btnCopy = new FlatButton(L.T("Link kopieren"), "\uE8C8", BtnKind.Secondary);
            FlatButton.Row(btnCopy);
            btnCopy.Click += delegate
            {
                try { Clipboard.SetText(WebServer.PhoneUrl() + "/"); SetCopyText(L.T("Kopiert")); } catch { }
            };
            qrHint = Hint(cOpen, L.T("Der QR-Code meldet das Handy ohne Kennwort an. Er gilt nur einmal, nur solange er hier zu sehen ist (höchstens 10 Minuten) und wird von selbst erneuert."));
            steps = Hint(cOpen, L.T("1. QR-Code mit der Handy-Kamera scannen (Handy im WLAN, per VPN oder – wenn eingeschaltet – aus dem Internet).\n2. Das Handy ist sofort angemeldet und bleibt es 30 Tage. Ohne Kamera: Link öffnen und Kennwort eingeben.\n3. Im Browsermenü „Zum Startbildschirm hinzufügen“ bzw. „App installieren“ – Sync Pilot öffnet sich dann wie eine App."));
            lStatus = Ui.Label(L.T("Status"), Theme.Bold, Theme.Text, Theme.Surface);
            status = Hint(cOpen, "");
            lFirewall = Ui.Label(L.T("Windows-Firewall"), Theme.Bold, Theme.Text, Theme.Surface);
            firewall = Hint(cOpen, "");
            btnFirewall = new FlatButton(L.T("Freigeben") + " …", "\uE8FB", BtnKind.Secondary);
            FlatButton.Row(btnFirewall);
            btnFirewall.Click += delegate { AllowFirewall(); };
            cOpen.Controls.AddRange(new Control[] { qr, url, btnCopy, lStatus, lFirewall, btnFirewall });

            qrTimer = new System.Windows.Forms.Timer();
            qrTimer.Interval = 9 * 60 * 1000; // vor Ablauf des 10-Minuten-Codes erneuern
            qrTimer.Tick += delegate { qrBase = null; UpdateQr(); };
            qrTimer.Start();

            // ---------- Fenster ----------
            cWindow = Section(L.T("Fenster"));
            tRememberPos = Row(cWindow, L.T("Fensterposition merken"), L.T("Aus: Das Fenster öffnet mittig auf dem Bildschirm, auf dem es zuletzt war. Ein: Es öffnet genau dort, wo es zuletzt war."));
            tRememberPos.Checked = s.WindowRememberPosition;
            tRememberPos.CheckedChanged += delegate { MarkDirty(); };
            // wirkt sofort (ändert keine Einstellung auf dieser Seite)
            FlatButton btnResetSize = ActionRow(cWindow, L.T("Standardgröße"), L.T("Setzt das Fenster auf die Standardgröße zurück, mittig auf dem aktuellen Bildschirm."),
                new FlatButton(L.T("Wiederherstellen"), "\uE7A7", BtnKind.Secondary));
            btnResetSize.Click += delegate { Main.ResetWindowSize(); };

            // ---------- Updates ----------
            cUpdates = Section(L.T("Updates"));
            tAutoCheck = Row(cUpdates, L.T("Automatisch prüfen"), L.T("Kurz nach jedem Start und danach alle 6 Stunden still auf GitHub nach einer neuen Version sehen."));
            tAutoInstall = Row(cUpdates, L.T("Automatisch aktualisieren"), L.T("Eine neue Version ohne Rückfrage installieren, sobald kein Abgleich läuft. Sync Pilot startet danach von selbst neu (im Infobereich, wenn das Fenster vorher zu war)."));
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
            cImport = Section(L.T("Sichern und Wiederherstellen"));
            FlatButton btnExp = ActionRow(cImport, L.T("Aufgaben exportieren"), L.T("Speichert alle Aufgaben in einer Datei – als Sicherung oder für einen anderen PC. Kennwörter werden nicht mitgespeichert."),
                new FlatButton(L.T("Exportieren") + " \u2026", "\uE898", BtnKind.Secondary));
            btnExp.Click += delegate { ExportJobs(); };
            FlatButton btnInp = ActionRow(cImport, L.T("Aufgaben importieren"), L.T("Liest eine exportierte Datei ein. Vorhandene Aufgaben bleiben unverändert; Aufgaben mit gleichem Namen in derselben Gruppe werden ausgelassen."),
                new FlatButton(L.T("Importieren") + " \u2026", "\uE896", BtnKind.Secondary));
            btnInp.Click += delegate { ImportJobs(); };
            FlatButton btnImp = ActionRow(cImport, L.T("Aus Easy2Sync"), L.T("Übernimmt Name, Ordner, Richtung, Filter, Bezeichnungen, Sperrdatei und Befehle aus der Datei easy2sync.sdb. Kennwörter, Zeitplan und Ordnerüberwachung bitte danach selbst eintragen."),
                new FlatButton(L.T("Datei auswählen") + " \u2026", Theme.GOpenFolder, BtnKind.Secondary));
            btnImp.Click += delegate { ImportEasy2Sync(); };
            // Datenordner (%LOCALAPPDATA%\Sync Pilot) im Explorer öffnen – ändert nichts, wirkt sofort
            FlatButton btnData = ActionRow(cImport, L.T("Datenordner öffnen"), L.T("Zeigt den Ordner mit Aufgaben, Einstellungen, Verlauf und Protokollen dieses Benutzerkontos im Explorer."),
                new FlatButton(L.T("Öffnen"), Theme.GOpenFolder, BtnKind.Secondary));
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
                        L.T("Damit läuft das ganze Programm mit Administratorrechten – auch der Handy-Zugang und alle Aufgaben samt Skripten.\n\nFür einzelne Aufgaben reicht meist „Für Profis“ › „Mit Administratorrechten ausführen“: Nach Zeitplan laufen sie dann ohne Rückfrage, beim Start von Hand fragt Windows nach.\n\nNötig ist diese Einstellung nur, wenn solche Aufgaben auch bei Ereignissen (Ordner überwachen, Auslöserdatei, Laufwerk erreichbar) oder vom Handy mit Administratorrechten starten sollen.\n\nTrotzdem immer als Administrator starten?"),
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
            btnSave = new FlatButton(L.T("Speichern"), Theme.GSave, BtnKind.Primary);
            btnCancel = new FlatButton(L.T("Abbrechen"), null, BtnKind.Secondary);
            FlatButton.Footer(btnCancel, btnSave); // 36 hoch, gleich breit (Regel vom 21.12.2026)
            // Info-/Statuszeile links neben den Knöpfen (Regel vom 21.12.2026): Fehler beim Prüfen, „Gespeichert“
            saveMsg = new InfoLine();
            btnSave.Click += delegate { Save(); };
            btnCancel.Click += delegate { Discard(); };
            content.Controls.AddRange(new Control[] { btnSave, btnCancel, saveMsg });
            btnCancel.TabIndex = 100;
            btnSave.TabIndex = 101;
            tWeb.CheckedChanged += delegate { WebToggled(); };
            tHttps.CheckedChanged += delegate { HttpsToggled(); };
            tAllowHttp.CheckedChanged += delegate { AllowHttpToggled(); };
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
                MessageBox.Show(L.T("Es gibt noch keine Aufgaben zum Exportieren."), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string file;
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = L.T("Aufgaben exportieren");
                d.Filter = L.T("Sync-Pilot-Aufgaben (*.xml)") + "|*.xml";
                d.DefaultExt = "xml";
                d.FileName = L.F("Sync Pilot Aufgaben {0}", DateTime.Now.ToString("yyyy-MM-dd")) + ".xml";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                file = d.FileName;
            }
            try { Store.ExportJobs(Main.Jobs, file); }
            catch (Exception ex)
            {
                MessageBox.Show(L.T("Die Datei konnte nicht geschrieben werden:") + "\n" + ex.Message, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int withPass = Main.Jobs.Count(j => !string.IsNullOrEmpty(j.PassA) || !string.IsNullOrEmpty(j.PassB));
            MessageBox.Show(L.F(Main.Jobs.Count == 1 ? "{0} Aufgabe wurde exportiert." : "{0} Aufgaben wurden exportiert.", Main.Jobs.Count) +
                (withPass > 0 ? "\n\n" + L.F(withPass == 1 ? "Kennwörter sind nicht enthalten – bei {0} Aufgabe nach dem Importieren neu eintragen." : "Kennwörter sind nicht enthalten – bei {0} Aufgaben nach dem Importieren neu eintragen.", withPass) : ""),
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
                d.Title = L.T("Exportierte Aufgaben auswählen");
                d.Filter = L.T("Sync-Pilot-Aufgaben (*.xml)") + "|*.xml|" + L.T("Alle Dateien (*.*)") + "|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                file = d.FileName;
            }
            List<SyncJob> found;
            try { found = Store.ReadExport(file); }
            catch (Exception ex)
            {
                MessageBox.Show(ex is InvalidDataException ? ex.Message : L.T("Die Datei ist keine Aufgabenliste von Sync Pilot oder nicht lesbar."),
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
                MessageBox.Show(found.Count == 0 ? L.T("In der Datei wurden keine Aufgaben gefunden.")
                    : L.F("Alle {0} Aufgaben gibt es in Sync Pilot schon (gleicher Name und gleiche Gruppe).", found.Count), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // Vorschau: Die Datei kann von außen kommen. Skripte und „Mit Administratorrechten ausführen“ werden
            // hervorgehoben und nur mit eigenem Haken übernommen (Standard aus); Vorauswahl „Abbrechen“.
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(L.F(fresh.Count == 1 ? "{0} Aufgabe gefunden" : "{0} Aufgaben gefunden", fresh.Count) +
                (dup > 0 ? " " + L.F("({0} mit schon vorhandenem Namen werden ausgelassen)", dup) : "") + ":");
            sb.AppendLine();
            foreach (SyncJob j in fresh.Take(10))
            {
                sb.AppendLine("• " + (string.IsNullOrWhiteSpace(j.Group) ? "" : j.Group + " › ") + j.Name + "  –  " + j.ModeText);
                sb.AppendLine("   " + Shorten(j.FolderA) + "  ⇄  " + Shorten(j.FolderB));
            }
            if (fresh.Count > 10) sb.AppendLine("• … " + L.F("und {0} weitere", fresh.Count - 10));
            List<SyncJob> risky = fresh.Where(j => j.RunAsAdmin || !string.IsNullOrWhiteSpace(j.ScriptBefore) || !string.IsNullOrWhiteSpace(j.ScriptAfter)).ToList();
            if (risky.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(L.T(risky.Count == 1 ? "Achtung – diese Aufgabe führt Befehle aus oder läuft mit Administratorrechten" : "Achtung – diese Aufgaben führen Befehle aus oder laufen mit Administratorrechten") + ":");
                foreach (SyncJob j in risky.Take(8))
                {
                    List<string> what = new List<string>();
                    if (j.RunAsAdmin) what.Add(L.T("mit Administratorrechten"));
                    if (!string.IsNullOrWhiteSpace(j.ScriptBefore)) what.Add(L.F("vorher {0}", L.Quote(Shorten(j.ScriptBefore))));
                    if (!string.IsNullOrWhiteSpace(j.ScriptAfter)) what.Add(L.F("nachher {0}", L.Quote(Shorten(j.ScriptAfter))));
                    sb.AppendLine("• " + j.Name + ": " + string.Join(", ", what));
                }
                if (risky.Count > 8) sb.AppendLine("• … " + L.F("und {0} weitere", risky.Count - 8));
                sb.AppendLine(L.T("Ohne Haken unten werden sie ohne Skripte und ohne Administratorrechte übernommen."));
            }
            sb.AppendLine();
            sb.AppendLine(L.T("Der erste Lauf gleicht ab wie beim ersten Mal: Was nur auf einer Seite liegt, wird kopiert, nichts wird gelöscht. Bitte vorher „Analysieren“. Kennwörter bitte neu eintragen."));

            int auto = fresh.Count(j => !j.Disabled && (j.Schedule != ScheduleKind.Manuell || j.HasEvents));
            bool asDisabled = false, keepRisky = false;
            string question = auto > 0
                ? "\n" + L.F(auto == 1 ? "{0} Aufgabe startet von selbst (Zeitplan oder Ereignis)." : "{0} Aufgaben starten von selbst (Zeitplan oder Ereignis).", auto) + "\n\n" + L.T("Ja = so übernehmen, Zeitplan und Ereignisse sind gleich aktiv\nNein = diese Aufgaben deaktiviert übernehmen und später einzeln einschalten")
                : "\n" + L.T("Jetzt übernehmen?");
            DialogResult answer;
            using (MsgDialog d = new MsgDialog(sb.ToString() + question, "Sync Pilot",
                auto > 0 ? MessageBoxButtons.YesNoCancel : MessageBoxButtons.OKCancel,
                risky.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
                auto > 0 ? MessageBoxDefaultButton.Button3 : MessageBoxDefaultButton.Button2,
                risky.Count > 0 ? L.T("Skripte und Administratorrechte übernehmen") : null))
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
            string msg = L.F(fresh.Count == 1 ? "{0} Aufgabe wurde importiert." : "{0} Aufgaben wurden importiert.", fresh.Count);
            if (stripped > 0)
                msg += "\n\n" + L.F(stripped == 1 ? "Bei {0} Aufgabe wurden Skripte und Administratorrechte weggelassen." : "Bei {0} Aufgaben wurden Skripte und Administratorrechte weggelassen.", stripped);
            if (disabledNow > 0)
                msg += "\n\n" + L.F(disabledNow == 1 ? "{0} davon ist deaktiviert" : "{0} davon sind deaktiviert", disabledNow) +
                    (AppSettings.Current.HideDisabled ? " " + L.T("und gerade ausgeblendet – in der Aufgabenliste über das Auge einblenden.") : ".");
            if (errors.Count > 0)
                msg += "\n\n" + L.T("Zeitplan nicht eingerichtet:") + "\n" + string.Join("\n", errors.Take(10).Select(x => "• " + x));
            MessageBox.Show(msg, "Sync Pilot", MessageBoxButtons.OK, errors.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        void ImportEasy2Sync()
        {
            string file;
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = L.T("Aufgabenliste von Easy2Sync auswählen");
                d.Filter = L.T("Easy2Sync-Aufgaben (*.sdb)") + "|*.sdb|" + L.T("Alle Dateien (*.*)") + "|*.*";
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
                MessageBox.Show(L.T("Die Datei konnte nicht gelesen werden:") + "\n" + ex.Message, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Cursor = Cursors.Default;
            // nicht lesbare Aufgaben nicht still verschlucken
            string skippedText = Easy2SyncImport.LastSkipped.Count == 0 ? "" :
                "\n\n" + L.T("Nicht übernommen:") + "\n" + string.Join("\n", Easy2SyncImport.LastSkipped.Take(10).Select(x => "• " + x)) +
                (Easy2SyncImport.LastSkipped.Count > 10 ? "\n• … " + L.F("und {0} weitere", Easy2SyncImport.LastSkipped.Count - 10) : "");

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
                DialogResult gr = MessageBox.Show(L.F("{0} von {1} Aufgaben lassen sich nach Gruppen ordnen und kürzer benennen, z. B.:\n\n{2}\n→ Gruppe {3}, Name {4}\n\nJa = mit Gruppen und kurzen Namen übernehmen\nNein = Namen unverändert übernehmen", canGroup, found.Count, L.Quote(sample.Job.Name), L.Quote(sg), L.Quote(sn)),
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
                MessageBox.Show(found.Count == 0 ? L.T("In der Datei wurden keine Aufgaben gefunden.")
                    : L.F("Alle {0} Aufgaben gibt es in Sync Pilot schon (gleicher Name und gleiche Gruppe).", found.Count) + skippedText, "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(L.F(fresh.Count == 1 ? "{0} Aufgabe gefunden" : "{0} Aufgaben gefunden", fresh.Count) +
                (dup > 0 ? " " + L.F("({0} mit schon vorhandenem Namen werden ausgelassen)", dup) : "") + ":");
            sb.AppendLine();
            foreach (ImportedJob ij in fresh.Take(15))
                sb.AppendLine("• " + (string.IsNullOrWhiteSpace(ij.Job.Group) ? "" : ij.Job.Group + " › ") + ij.Job.Name + "  –  " + ij.Job.ModeText);
            if (fresh.Count > 15) sb.AppendLine("• … " + L.F("und {0} weitere", fresh.Count - 15));
            sb.AppendLine();
            sb.AppendLine(L.T("Übernommen werden sie ohne Zeitplan (nur manuell). Der erste Lauf gleicht ab wie beim ersten Mal: Was nur auf einer Seite liegt, wird kopiert, nichts wird gelöscht. Bitte vorher „Analysieren“."));
            if (MessageBox.Show(sb.ToString() + skippedText + "\n\n" + L.T("Jetzt übernehmen?"), "Sync Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            List<string> notes = new List<string>();
            foreach (ImportedJob ij in fresh)
            {
                Main.Jobs.Add(ij.Job);
                StateStore.Reset(ij.Job.Id); // neu anfangen, nicht nach einem verlorenen Stand fragen
                List<string> imp = ij.Notes.Where(n => n.StartsWith(L.T("Anmeldung"))).ToList();
                foreach (string n in imp) notes.Add(ij.Job.Name + ": " + n);
            }
            Main.SaveJobs();
            string msg = L.F(fresh.Count == 1 ? "{0} Aufgabe wurde übernommen." : "{0} Aufgaben wurden übernommen.", fresh.Count);
            if (notes.Count > 0) msg += "\n\n" + L.T("Bitte nachtragen:") + "\n" + string.Join("\n", notes.Select(n => "• " + n));
            msg += "\n\n" + L.T("Zeitplan und Ordnerüberwachung bitte je Aufgabe neu einstellen.");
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
            FlatButton.Row(button); // Knopf in einer Kartenzeile: 32 hoch, mindestens 96 breit (Regel vom 21.12.2026)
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
                // Karten wachsen mit der Fensterbreite (Entscheidung des Nutzers vom 21.12.2026: keine Höchstbreite von
                // 1200 mehr, sonst bleibt rechts in großen Fenstern eine leere Fläche)
                int W = Math.Max(Theme.P(420), cw - 2 * pad);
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
                // "Abbrechen" links, "Speichern" (primär) ganz rechts, 10 Abstand; links davon die Info-/Statuszeile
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
            int bw = certFile.Height; // Symbolknopf quadratisch und so hoch wie das Feld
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
            if (saveMsg.HasText && saveMsg.Kind != InfoKind.Ok) saveMsg.Clear();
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
            // Fehler: zum betroffenen Feld blättern dürfen und die Position danach nicht zurücksetzen
            saveFailed = true;
            ScrollPanel sp = scroll as ScrollPanel;
            if (sp != null) sp.Hold = false;
            saveMsg.Show(text, InfoKind.Error);
            LayoutAll();
            if (focus != null) focus.Focus();
        }

        bool saveFailed;

        /// <summary>
        /// Speichern, ohne dass die Seite nach oben springt: Während des Speicherns wird nicht geblättert (Fokuswechsel,
        /// neu angeordnete Karten), danach steht die Seite wieder an derselben Stelle. Bei einem Fehler wird zum Feld geblättert.
        /// </summary>
        void Save()
        {
            ScrollPanel sp = scroll as ScrollPanel;
            int keep = scroll.VerticalScroll.Value;
            saveFailed = false;
            if (sp != null) sp.Hold = true;
            try { SaveCore(); }
            finally
            {
                if (!saveFailed) KeepScroll(keep);
                if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(delegate
                {
                    if (!saveFailed) KeepScroll(keep);
                    if (sp != null) sp.Hold = false;
                }));
            }
        }

        void KeepScroll(int y)
        {
            try { if (!IsDisposed && scroll.VerticalScroll.Value != y) scroll.AutoScrollPosition = new Point(0, y); } catch { }
        }

        /// <summary>Alle gesammelten Änderungen übernehmen; den Webserver nur neu starten, wenn nötig.</summary>
        void SaveCore()
        {
            AppSettings s = AppSettings.Current;
            if (AppSettings.LoadProblem != null)
            { Fail(L.F("„{0}“ wird bis zum Neustart nicht geschrieben. {1}", "einstellungen.xml", AppSettings.LoadProblem), null); return; }
            int p;
            if (!int.TryParse(port.Text.Trim(), out p) || p < 1024 || p > 65535) { Fail(L.T("Der Port muss zwischen 1024 und 65535 liegen."), port.Box); return; }
            string a = address.Text.Trim();
            if (a.Contains("/") || a.Contains(" ") || a.Contains("://"))
            { Fail(L.T("Bei der Adresse bitte nur den Namen bzw. die IP eintragen, ohne http:// und ohne Pfad."), address.Box); return; }
            if (tWeb.Checked && !HasPassword()) { Fail(L.T("Bitte unter „Festlegen …“ ein Kennwort festlegen."), btnPass); return; }
            if (tInternet.Checked && !tHttps.Checked) { Fail(L.T("Zugriff aus dem Internet geht nur mit HTTPS."), tHttps); return; }
            if (tWeb.Checked && !tHttps.Checked && !tAllowHttp.Checked)
            { Fail(L.T("Ohne HTTPS startet die Steuerung per Handy nur mit „Unverschlüsselt im Heimnetz erlauben (HTTP)“."), tAllowHttp); return; }
            if (tInternet.Checked && PendingPasswordLength() < 12)
            { Fail(L.T("Für den Zugriff aus dem Internet braucht das Kennwort mindestens 12 Zeichen – bitte unter „Ändern …“ ein neues festlegen."), btnPass); return; }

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
                    Fail(mode == "Datei" ? L.T("Bitte die Zertifikatsdatei auswählen.") : L.T("Bitte die Domain des Zertifikats eintragen."),
                        mode == "Datei" ? certFile.Box : certName.Box);
                    return;
                }
                Cursor = Cursors.WaitCursor;
                try
                {
                    using (X509Certificate2 c = CertProvider.Load(mode, name, cf, kf, protectedCertPass, CertLoader.TestKeyName))
                    {
                        names = CertProvider.DnsNames(c);
                        if (c.NotAfter < DateTime.Now) { Fail(L.F("Das Zertifikat ist abgelaufen ({0}).", L.Date(c.NotAfter)), null); return; }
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
            string langKey = L.ChoiceSetting(cbLanguage.SelectedIndex);
            bool langChanged = langKey != L.ParseSetting(s.Language);
            s.Language = langKey;
            // Firewall nur neu prüfen, wenn sich etwas geändert hat, das sie betrifft
            bool firewallChanged = s.WebEnabled != tWeb.Checked || s.WebPort != p || s.WebHttps != tHttps.Checked || s.WebInternet != tInternet.Checked;
            s.WebEnabled = tWeb.Checked;
            s.WebPort = p;
            // Adresse aus dem Zertifikat übernehmen, wenn keine eingetragen ist
            if (a.Length == 0 && names != null && names.Count > 0 && !names[0].StartsWith("*")) a = names[0];
            s.WebHost = a;
            s.WebHttps = tHttps.Checked;
            s.WebAllowHttp = tAllowHttp.Checked;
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
            try { s.SaveOrThrow(); }
            catch (Exception ex) { Fail(L.T("Speichern fehlgeschlagen:") + " " + ex.Message, null); return; }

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
                L.Set(s.Language);
                Main.RefreshLanguage();
                if (s.ExplorerEntry) ExplorerMenu.Apply(); // Einträge im Explorer-Menü in der neuen Sprache
            }
            // kurze Meldung in der Statuszeile links neben „Abbrechen“/„Speichern“
            string done = s.WebEnabled && WebServer.Running ? L.F("Gespeichert · Steuerung per Handy: {0}", WebServer.PhoneUrl() + "/")
                        : s.WebEnabled ? L.F("Gespeichert · Steuerung per Handy: nicht gestartet – {0}", WebServer.LastError ?? L.T("unbekannter Fehler"))
                        : L.T("Gespeichert");
            MainForm main = Main;
            if (adminNow && MessageBox.Show(L.T("Sync Pilot jetzt als Administrator neu starten?"), "Sync Pilot",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                BeginInvoke(new Action(delegate { main.RestartAsAdmin(null); }));
                return;
            }
            // Speichern schließt die Seite nicht; links neben den Knöpfen die kurze Meldung (Erfolg verschwindet nach 5 s,
            // eine Warnung bleibt stehen)
            InfoKind doneKind = !s.WebEnabled || WebServer.Running ? InfoKind.Ok : InfoKind.Warn;
            if (!langChanged)
            {
                // Seite stehen lassen und nur Status, QR-Code und Firewall neu zeigen; ein Neuaufbau der ganzen Seite
                // ließ sie kurz leer bzw. halb aufgebaut erscheinen und an den Anfang springen
                UpdateState();
                if (firewallChanged) CheckFirewall();
                saveMsg.Show(done, doneKind);
                return;
            }
            // neue Sprache: die Seite muss mit den neuen Texten neu aufgebaut werden (gleiche Bildlaufposition)
            int keepScroll = scroll.VerticalScroll.Value;
            BeginInvoke(new Action(delegate
            {
                SettingsView fresh = new SettingsView(main);
                main.Navigate(fresh);
                fresh.ScrollTo(keepScroll);
                fresh.saveMsg.Show(done, doneKind);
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
                ShowCertStatus(mode == "Datei" ? L.T("Bitte die Zertifikatsdatei auswählen.") : L.T("Bitte die Domain des Zertifikats eintragen."), Theme.Err);
                return;
            }
            int run = ++certRun;
            btnCertApply.Enabled = false;
            ShowCertStatus(L.T("Prüfe Zertifikat …"), Theme.TextDim);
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
                        text = (names.Count > 0 ? string.Join(", ", names) : c.Subject) + " · " + L.F("gültig bis {0}", L.Date(c.NotAfter));
                        ok = true;
                        if (c.NotAfter < DateTime.Now.AddDays(14)) { text += " – " + L.T("läuft bald ab"); warn = true; }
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
                        ShowCertStatus(L.F("Geprüft: {0} – wird mit „Speichern“ übernommen.", text), warn ? Theme.Warn : Theme.Ok);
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

        /// <summary>Unverschlüsseltes HTTP einschalten: erst warnen (Vorauswahl „Nein“).</summary>
        void AllowHttpToggled()
        {
            if (loading) return;
            if (tAllowHttp.Checked && MessageBox.Show(L.T("Ohne HTTPS gehen Kennwort, Anmeldung und alle Daten der Handy-Seite unverschlüsselt durchs Heimnetz. Jeder im selben Netz kann sie mitlesen.\n\nBesser HTTPS mit einem Zertifikat einrichten. Trotzdem unverschlüsseltes HTTP im Heimnetz erlauben?"), "Sync Pilot",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                SetLoading(tAllowHttp, false);
                return;
            }
            MarkDirty();
            UpdateState();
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
                    DialogResult r = MessageBox.Show(L.T("Für den Zugriff aus dem Internet braucht das Kennwort mindestens 12 Zeichen. Jetzt ein neues festlegen?\n\nAlle angemeldeten Handys werden beim Speichern abgemeldet (neu anmelden per QR-Code)."), "Sync Pilot",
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
                qr.Message = AppSettings.Current.WebEnabled ? L.T("Nicht gestartet") : L.T("Ausgeschaltet");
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
                qr.Message = L.T("Adresse zu lang für einen QR-Code");
            }
        }

        void UpdateState()
        {
            AppSettings s = AppSettings.Current;
            bool on = s.WebEnabled;
            btnPass.Text = (HasPassword() ? L.T("Ändern") : L.T("Festlegen")) + " …";
            btnPass.FitWidth();
            btnLogoutAll.Enabled = s.HasWebPassword && !pendingLogoutAll;
            if (pendingPass != null)
                passHint.Text = L.T("Das neue Kennwort wird beim Speichern übernommen – angemeldete Handys müssen sich dann neu anmelden.");
            else if (pendingLogoutAll)
                passHint.Text = L.T("Alle Handys werden beim Speichern abgemeldet und müssen sich neu anmelden.");
            else
                passHint.Text = L.F("Mindestens {0} Zeichen, am besten Buchstaben, Ziffern und Sonderzeichen gemischt. Nur nötig, wenn das Handy keine Kamera hat – sonst meldet der QR-Code an.", MinPassword());
            tInternet.Enabled = tHttps.Checked;
            tAllowHttp.Enabled = !tHttps.Checked || tAllowHttp.Checked; // mit HTTPS ohne Bedeutung (abschaltbar bleibt es)
            pFile.Enabled = pStore.Enabled = true;

            UpdateQr();
            string link = WebServer.PhoneUrl() + "/";
            url.Text = on ? link : "";
            btnCopy.Enabled = on && WebServer.Running;
            SetCopyText(L.T("Link kopieren"));

            if (!on)
            {
                status.Text = L.T("Ausgeschaltet") + ".";
                status.ForeColor = Theme.TextDim;
            }
            else if (WebServer.Running)
            {
                status.Text = L.T(WebServer.Https ? "Läuft verschlüsselt (HTTPS)" : "Läuft") + " – " +
                    L.T(s.WebInternet && WebServer.Https ? "auch aus dem Internet erreichbar." : "nur im Heimnetz und per VPN erreichbar.");
                status.ForeColor = Theme.Ok;
                DateTime locked = WebAuth.ExternalLockedUntil;
                if (s.WebInternet && locked > DateTime.UtcNow)
                {
                    status.Text = L.F("Anmeldung aus dem Internet wegen vieler Fehlversuche gesperrt bis {0} Uhr. Im Heimnetz geht es weiter.", locked.ToLocalTime().ToString("HH:mm"));
                    status.ForeColor = Theme.Warn;
                }
            }
            else
            {
                status.Text = L.T("Nicht gestartet") + ": " + (WebServer.LastError ?? (s.HasWebPassword ? L.T("unbekannter Fehler") : L.T("kein Kennwort festgelegt")));
                status.ForeColor = Theme.Err;
            }
            LayoutAll();
        }

        void CheckFirewall()
        {
            int p = AppSettings.Current.WebPort;
            int run = ++firewallRun;
            firewall.Text = L.T("Prüfe …");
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
                    text = L.F("Die Firewall von {0} ist aktiv. Bitte dort eingehende Verbindungen auf TCP-Port {1} für Sync Pilot erlauben", L.Quote(other), p) +
                           (AppSettings.Current.WebInternet && AppSettings.Current.WebHttps ? "." : " " + L.T("(nur Heimnetz)") + ".");
                    problem = null;
                    hint = text;
                }
                else
                {
                    text = problem == null ? L.F("Port {0} ist freigegeben.", p) : problem + ".";
                    if (other != null)
                        text += " " + L.F("Zusätzlich ist die Firewall von {0} aktiv – dort ggf. TCP-Port {1} für Sync Pilot freigeben.", L.Quote(other), p);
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
        readonly InfoLine error;
        public string Password { get { return p1.Text; } }

        public PasswordDialog(bool change, int minLength)
        {
            Text = change ? L.T("Kennwort ändern") : L.T("Kennwort festlegen");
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
            Label info = Ui.WrapLabel(L.F("Mit diesem Kennwort meldest du dich am Handy an (falls du nicht den QR-Code scannst). Mindestens {0} Zeichen.", minLength) + (change ? " " + L.T("Alle bisher angemeldeten Geräte werden abgemeldet.") : ""), Theme.Small, Theme.TextDim, Theme.Bg);
            int ih = TextRenderer.MeasureText(info.Text, Theme.Small, new Size(w, 0), TextFormatFlags.WordBreak).Height;
            info.SetBounds(pad, y, w, ih);
            y += ih + Theme.P(8);
            Label l1 = Ui.Label(L.T("Kennwort"), Theme.Body, Theme.Text, Theme.Bg);
            l1.Location = new Point(pad, y);
            p1 = new InputBox(false, false);
            p1.BackColor = Theme.Bg;
            p1.Box.UseSystemPasswordChar = true;
            p1.Box.AccessibleName = L.T("Kennwort");
            p1.SetBounds(pad, y + Theme.P(22), w, p1.Height);
            y += Theme.P(70);
            Label l2 = Ui.Label(L.T("Kennwort wiederholen"), Theme.Body, Theme.Text, Theme.Bg);
            l2.Location = new Point(pad, y);
            p2 = new InputBox(false, false);
            p2.BackColor = Theme.Bg;
            p2.Box.UseSystemPasswordChar = true;
            p2.Box.AccessibleName = L.T("Kennwort wiederholen");
            p2.SetBounds(pad, y + Theme.P(22), w, p2.Height);
            y += Theme.P(66);
            // Eingabehinweis über die Inhaltsbreite direkt über den Knöpfen, Platz fest vorgesehen
            error = new InfoLine();
            error.TwoLines = true;
            error.SetBounds(pad, y, w, InfoLine.TwoLineHeight);
            y += error.Height + Theme.P(12);
            FlatButton ok = new FlatButton(L.T("OK"), Theme.GCheck, BtnKind.Primary);
            FlatButton cancel = new FlatButton(L.T("Abbrechen"), null, BtnKind.Secondary);
            FlatButton.Footer(cancel, ok);
            ok.Location = new Point(W - pad - ok.Width, y);
            cancel.Location = new Point(ok.Left - Theme.P(10) - cancel.Width, y);
            ok.Click += delegate
            {
                if (p1.Text.Length < minLength) { error.Show(L.F("Mindestens {0} Zeichen.", minLength), InfoKind.Error); return; }
                if (p1.Text != p2.Text) { error.Show(L.T("Die beiden Eingaben sind nicht gleich."), InfoKind.Error); return; }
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
