// Sync Pilot – Programmeinstellungen (Hintergrundbetrieb, Autostart, Handy-Zugriff)
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace SyncPilot
{
    [XmlRoot("Einstellungen")]
    public class AppSettings
    {
        /// <summary>Version der Datei (siehe DataFile.Version); fehlt sie, ist es eine ältere Datei.</summary>
        [XmlAttribute("Version")]
        public int FileVersion = DataFile.Version;
        /// <summary>Beim Schließen des Fensters im Infobereich weiterlaufen.</summary>
        public bool Background = true;
        /// <summary>Mit Windows starten (im Hintergrund).</summary>
        public bool Autostart;
        /// <summary>Eintrag „Sync Pilot“ im Rechtsklickmenü des Explorers.</summary>
        public bool ExplorerEntry;
        /// <summary>Sprache der Oberfläche: "Auto" (nach Windows bzw. Browser), "DE" oder "EN".</summary>
        [XmlElement("Sprache")]
        public string Language = "Auto";
        /// <summary>Navigation links angepinnt (immer ausgeklappt); sonst nur Symbole, Ausklappen über ☰.</summary>
        public bool NavPinned = true;
        /// <summary>Protokolle älter als so viele Tage automatisch löschen (0 = nie).</summary>
        public int LogDays = 30;
        /// <summary>Nach „Alle synchronisieren“: "Nichts", "Herunterfahren", "Ruhezustand" oder "Energiesparen" (mit Countdown).</summary>
        public string AfterAll = "Nichts";
        /// <summary>Beim Speichern einer Aufgabe mit Ereignissen nicht mehr anbieten, im Hintergrund zu laufen.</summary>
        public bool NoAskBackground;
        /// <summary>Aufgaben als kompakte Liste statt als Kacheln zeigen.</summary>
        public bool TaskList;
        /// <summary>Aufgaben nach Gruppe ordnen (nur wenn mindestens eine Aufgabe eine Gruppe hat).</summary>
        public bool TaskGrouped = true;
        /// <summary>Zeilenhöhe der Aufgabenliste (Listenansicht) in Einheiten: 40 Kompakt, 44 Normal, 48 Groß. Nur lokal.</summary>
        [XmlElement("Zeilenhoehe")]
        public int RowHeight = 44;

        /// <summary>Gültige Zeilenhöhe (unbekannte Werte aus der Datei gelten als Normal).</summary>
        public int ListRowHeight { get { return RowHeight == 40 || RowHeight == 48 ? RowHeight : 44; } }
        /// <summary>Deaktivierte Aufgaben in der Aufgabenliste ausblenden.</summary>
        public bool HideDisabled;
        /// <summary>Sync Pilot immer mit Administratorrechten starten (Windows fragt bei jedem Start nach).</summary>
        public bool AlwaysAdmin;
        /// <summary>Solange ein Abgleich oder eine Analyse läuft, geht der Rechner nicht von selbst in den Standby. Standard: an.</summary>
        [XmlElement("StandbyVerhindern")]
        public bool PreventSleep = true;
        /// <summary>
        /// Eigene Reihenfolge der Gruppen (per Ziehen bzw. „Nach Name sortieren“ festgelegt); "" = „Ohne Gruppe“.
        /// Gruppen, die hier fehlen, folgen alphabetisch, „Ohne Gruppe“ zuletzt. Die Reihenfolge der Aufgaben
        /// selbst ist die Reihenfolge in der Aufgabendatei.
        /// </summary>
        [XmlArray("Gruppenreihenfolge")]
        public List<string> GroupOrder = new List<string>();
        /// <summary>1 = Aufgaben haben eine eigene Reihenfolge (beim ersten Start einmal alphabetisch sortiert).</summary>
        [XmlElement("ReihenfolgeVersion")]
        public int TaskOrderVersion;
        /// <summary>Zugeklappte Gruppen.</summary>
        public List<string> CollapsedGroups = new List<string>();
        /// <summary>Beim Start auf GitHub nach einer neuen Version sehen (höchstens einmal täglich).</summary>
        public bool UpdateCheck = true;
        /// <summary>Neue Version gleich selbst installieren (ohne Rückfrage, sobald kein Abgleich läuft). Standard: aus.</summary>
        public bool AutoUpdate;
        public DateTime LastUpdateCheck;
        // Fenster (nur lokal: nicht in Export oder Sicherung; zählt nicht als ungespeicherte Änderung)
        /// <summary>Layout-Version der gespeicherten Fenstergröße (0 = noch nichts gespeichert).</summary>
        public int WindowLayout;
        /// <summary>Normale Fenstergröße ohne Hinweisleiste, bei WindowScale Prozent Anzeigeskalierung.</summary>
        public int WindowWidth, WindowHeight, WindowScale;
        public bool WindowMaximized;
        /// <summary>Bildschirm beim letzten Schließen (Gerätename); dort startet das Fenster mittig.</summary>
        public string WindowScreen;
        /// <summary>Position relativ zum Arbeitsbereich dieses Bildschirms (nur mit „Fensterposition merken“ benutzt).</summary>
        public int WindowX, WindowY;
        /// <summary>Einstellungen › Fenster › „Fensterposition merken“ (Standard aus: immer mittig).</summary>
        public bool WindowRememberPosition;
        /// <summary>Webseite für Handy und Tablet.</summary>
        public bool WebEnabled;
        public int WebPort = 8090;
        /// <summary>Kennwort der Webseite (mit Secret.Protect verschlüsselt).</summary>
        public string WebPass;
        /// <summary>Auch Verbindungen aus dem Internet annehmen (sonst nur Heimnetz und VPN).</summary>
        public bool WebInternet;
        /// <summary>Verschlüsselt (HTTPS) mit eigenem Zertifikat, z. B. von Let's Encrypt.</summary>
        public bool WebHttps;
        /// <summary>
        /// Ohne HTTPS unverschlüsselt (HTTP) im Heimnetz erlauben. Standard aus: ohne HTTPS und ohne diesen Schalter startet
        /// die Handy-Seite nicht (Regel „Weboberflächen: HTTP im Heimnetz“ vom 22.12.2026).
        /// </summary>
        [XmlElement("HttpImHeimnetz")]
        public bool WebAllowHttp;
        /// <summary>Einmalige Übernahme beim Update erledigt (vorhandene Einrichtungen ohne HTTPS bekamen den Schalter an).</summary>
        [XmlElement("HttpImHeimnetzGeprueft")]
        public bool WebAllowHttpChecked;
        /// <summary>"Speicher" = Windows-Zertifikatspeicher (nach Domain), "Datei" = PFX-Datei.</summary>
        public string CertMode = "Speicher";
        public string CertName;
        public string CertFile;
        /// <summary>Privater Schlüssel zu einer .crt/.pem-Datei (leer bei .pfx/.p12).</summary>
        public string CertKeyFile;
        /// <summary>Kennwort der PFX-Datei (verschlüsselt).</summary>
        public string CertPass;
        /// <summary>Name, unter dem das Handy den PC erreicht (bei HTTPS der Name im Zertifikat).</summary>
        public string WebHost;
        /// <summary>Angemeldete Geräte: "SHA256(Token)|Ablauf-Ticks".</summary>
        public List<string> WebSessions = new List<string>();

        static readonly object Sync = new object();
        static AppSettings _current;

        static string FilePath { get { return Path.Combine(Store.Dir, "einstellungen.xml"); } }

        public static AppSettings Current
        {
            get
            {
                if (Demo.Active) return Demo.Settings; // Screenshots: feste Werte statt der Einstellungen des Benutzers
                lock (Sync)
                {
                    if (_current == null) _current = Load();
                    return _current;
                }
            }
        }

        /// <summary>Pfad der Einstellungsdatei (für die Meldung beim Start).</summary>
        public static string Location { get { return FilePath; } }

        /// <summary>Grund, warum die Einstellungen nicht geladen wurden und deshalb nicht gespeichert werden; sonst null.</summary>
        public static string LoadProblem { get { object o = Current; return o == null || Demo.Active ? null : DataFile.Problem(FilePath); } }

        /// <summary>Nach Bestätigung mit Standardwerten neu beginnen; die alte Datei bleibt als Kopie.</summary>
        public static void StartOver()
        {
            lock (Sync)
            {
                DataFile.StartOver(FilePath);
                _current = null;
            }
        }

        static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    {
                        AppSettings s = DataFile.Read<AppSettings>(FilePath, "Einstellungen", DataFile.MaxSettings);
                        s.FileVersion = DataFile.Version;
                        if (s.WebSessions == null) s.WebSessions = new List<string>();
                        if (s.GroupOrder == null) s.GroupOrder = new List<string>();
                        if (s.WebPort <= 0 || s.WebPort > 65535) s.WebPort = 8090;
                        // Anmeldungen ohne Kennzeichen des Transports (altes Format „Hash|Ablauf“ bis 1.162) widerrufen:
                        // ob sie über HTTP vergeben wurden, ist nicht mehr feststellbar (Sicherheitsbefund vom 22.12.2026)
                        if (s.WebSessions != null)
                            s.WebSessions.RemoveAll(delegate (string e) { return e == null || e.Split('|').Length != 3; });
                        // einmal beim Update: eine vorhandene Einrichtung ohne HTTPS behält HTTP, damit nach dem Update nichts ausfällt
                        if (!s.WebAllowHttpChecked)
                        {
                            if (s.WebEnabled && !s.WebHttps) s.WebAllowHttp = true;
                            s.WebAllowHttpChecked = true;
                        }
                        return s;
                    }
            }
            catch (Exception ex)
            {
                // Nicht lesbar: melden (Program.CheckData) und bis zum Neustart nicht speichern. Vorsichtige Werte statt der
                // Standardwerte: keine Protokolle löschen, keine Update-Prüfung, Reihenfolge der Aufgaben nicht neu sortieren;
                // Autostart und Explorer-Menü bleiben unverändert (siehe ApplyAutostart, ExplorerMenu.Apply).
                DataFile.Block(FilePath, ex.Message);
                return new AppSettings { WebAllowHttpChecked = true, LogDays = 0, UpdateCheck = false, TaskOrderVersion = 1 };
            }
            return new AppSettings { WebAllowHttpChecked = true };
        }

        /// <summary>Nebenbei speichern (Fenstergröße, Ansicht …): Fehler kommen ins Fehlerprotokoll, eine gesperrte Datei bleibt unberührt.</summary>
        public void Save()
        {
            if (Demo.Active || DataFile.Problem(FilePath) != null) return;
            try { SaveOrThrow(); }
            catch (Exception ex) { DataFile.Log(FilePath + ": " + ex.Message); }
        }

        /// <summary>Speichern auf Wunsch des Benutzers (Einstellungsseite): Fehler gehen an den Aufrufer.</summary>
        public void SaveOrThrow()
        {
            if (Demo.Active) return;
            lock (Sync)
            lock (WebSessions)
                DataFile.Write(FilePath, this, DataFile.MaxSettings);
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        /// <summary>Autostart-Eintrag setzen bzw. entfernen (immer mit dem aktuellen Programmpfad).</summary>
        public void ApplyAutostart()
        {
            if (Demo.Active || LoadProblem != null) return; // Einstellungen nicht geladen: vorhandenen Autostart nicht anfassen
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (Autostart) k.SetValue("Sync Pilot", "\"" + Application.ExecutablePath + "\" /tray");
                    else k.DeleteValue("Sync Pilot", false);
                }
            }
            catch { }
        }

        public bool HasWebPassword { get { return !string.IsNullOrEmpty(Secret.Unprotect(WebPass)); } }
    }
}