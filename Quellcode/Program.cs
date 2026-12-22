// Sync Pilot – Einstiegspunkt und Kommandozeile
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Sync Pilot")]
[assembly: AssemblyDescription("Ordner abgleichen, sichern und spiegeln")]
[assembly: AssemblyProduct("Sync Pilot")]
[assembly: AssemblyCopyright("© 2026 Günther Schoder")]
// Versionsnummer: erzeugt die Erstellen.bat in Quellcode\VersionInfo.cs (AppInfo.Version)

namespace SyncPilot
{
    static class Program
    {
        // Aufruf:
        //   "Sync Pilot.exe"                  Oberflaeche
        //   "Sync Pilot.exe" /run <ID|Name|Gruppe\Name>   Aufgabe ohne Fenster ausfuehren (Zeitplan)
        //   "Sync Pilot.exe" /runall          alle Aufgaben ohne Fenster ausfuehren
        //   Rueckgabewert: 0 OK, 1 Fehler/Abbruch, 2 nicht gefunden, 3 Aufgaben nicht lesbar, 4 deaktiviert, 5 offline ausgelassen
        //   "Sync Pilot.exe" --nach-update [Versuch]  vom Update-Hilfsskript nach dem Ersetzen der EXE
        //   "Sync Pilot.exe" /sync <ID|Name>  Oberflaeche oeffnen, Aufgabe analysieren und synchronisieren (Verknuepfung)
        //   "Sync Pilot.exe" --screenshots [Zielordner]   Screenshots fuer GitHub aus Beispieldaten
        //   "Sync Pilot.exe" /tray            unsichtbar im Infobereich starten (Autostart)
        //   ... --neustart                    Neustart mit Administratorrechten: auf das Ende der alten Oberfläche warten
        //   "Sync Pilot.exe" /ordner-a <Pfad> Explorer-Kontextmenü: Ordner A merken
        //   "Sync Pilot.exe" /ordner-b <Pfad> Explorer-Kontextmenü: Ordner B, dann Richtung wählen
        //   "Sync Pilot.exe" /ordner-x        Explorer-Kontextmenü: Auswahl aufheben
        [STAThread]
        static int Main(string[] args)
        {
            // Regex-Prüfungen fremder Daten (Globale Richtlinien, 25.11.2026): Jeder Abgleich ohne eigenes Zeitlimit bekommt
            // 250 ms. Muss vor der ersten Verwendung von Regex gesetzt werden. Eine Zeitüberschreitung gilt als „nicht
            // eindeutig prüfbar“ und führt an den Prüfstellen zur Ablehnung (RegexMatchTimeoutException).
            AppDomain.CurrentDomain.SetData("REGEX_DEFAULT_MATCH_TIMEOUT", TimeSpan.FromMilliseconds(250));
            // vor jedem Dateizugriff: Pfade über 260 Zeichen erlauben (siehe LongPath)
            LongPath.Enable();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Laufzeitdaten einmalig von %APPDATA% nach %LOCALAPPDATA% übernehmen (gilt auch für Läufe ohne Fenster)
            bool shots = args.Any(x => x.Equals("--screenshots", StringComparison.OrdinalIgnoreCase));
            if (!shots) Store.Migrate();
            // Sprache der Oberfläche (Screenshots für GitHub immer deutsch)
            if (!shots) L.Set(L.AutoSetting); // Meldungen zu einer nicht lesbaren Einstellungsdatei in der Windows-Sprache
            L.Set(shots ? "de" : AppSettings.Current.Language);
            bool explorer = false, startSync = false;
            if (args.Length > 0)
            {
                string cmd = args[0].ToLowerInvariant();
                if (cmd == "/run" || cmd == "-run")
                    return RunHeadless(args.Length > 1 ? string.Join(" ", args, 1, args.Length - 1) : null);
                if (cmd == "/runall" || cmd == "-runall")
                    return RunHeadless("*");
                if ((cmd == "/sync" || cmd == "-sync") && args.Length > 1)
                {
                    Shortcuts.SetPending(string.Join(" ", args, 1, args.Length - 1).Trim('"'));
                    startSync = true;
                }
                if (cmd == "--screenshots")
                {
                    string dir = args.Length > 1 ? string.Join(" ", args, 1, args.Length - 1).Trim('"')
                        : System.IO.Path.Combine(Application.StartupPath, "Screenshots");
                    return Demo.RunScreenshots(dir) ? 0 : 1;
                }
                if (cmd == "/ordner-a" || cmd == "/ordner-b" || cmd == "/ordner-x")
                {
                    Theme.Init();
                    string path = ExplorerMenu.ArgPath(args);
                    if (cmd == "/ordner-x") { ExplorerMenu.Clear(); return 0; }
                    if (cmd == "/ordner-a") { ExplorerMenu.PickA(path); return 0; }
                    if (!ExplorerMenu.PickB(path)) return 0;
                    explorer = true; // weiter wie ein normaler Start, die Oberfläche holt das Ordnerpaar ab
                }
            }

            bool tray = args.Any(x => x.Equals("/tray", StringComparison.OrdinalIgnoreCase));
            bool restarted = args.Any(x => x.Equals("--neustart", StringComparison.OrdinalIgnoreCase));
            // "Immer als Administrator starten": Oberfläche mit Administratorrechten neu starten (einmal, nicht im Kreis)
            // Läuft die Oberfläche schon, holt der Start sie nur nach vorn – dafür keine Abfrage von Windows.
            // Explorer-Menü: Ordnerpaar ist schon gewählt, ein zweiter Start würde erneut fragen.
            if (!restarted && !explorer && !Elevation.IsAdmin && AppSettings.Current.AlwaysAdmin && !GuiRunning() &&
                Elevation.Restart(Elevation.JoinArgs(args)))
                return 0;
            // Neustart durch das Update-Hilfsskript: Ergebnis zeigen
            // ab 1.99 mit Versuchskennung (32 Hex-Zeichen) direkt dahinter: Ergebnis genau dieses Versuchs
            int afterUpdate = Array.FindIndex(args, x => x.Equals("--nach-update", StringComparison.OrdinalIgnoreCase));
            if (afterUpdate >= 0)
            {
                MainForm.AfterUpdate = true;
                if (afterUpdate + 1 < args.Length && Updater.IsAttemptId(args[afterUpdate + 1])) MainForm.AfterUpdateAttempt = args[afterUpdate + 1];
            }

            // Nur eine Oberfläche: ein zweiter Start holt das laufende Fenster nach vorn
            bool first;
            using (Mutex single = Ipc.Mutex(true, "Local\\SyncPilot_GUI", out first))
            {
                // Neustart nach dem Update bzw. mit Administratorrechten: die alte Oberfläche gibt den Mutex gerade erst frei – darauf warten
                if (!first && (MainForm.AfterUpdate || restarted))
                {
                    try { first = single.WaitOne(30000); }
                    catch (AbandonedMutexException) { first = true; }
                }
                if (!first)
                {
                    if (startSync)
                    {
                        if (!Signal(Shortcuts.EventName)) Signal("Local\\SyncPilot_Show");
                    }
                    else if (!tray)
                    {
                        if (!Signal(explorer ? ExplorerMenu.EventName : "Local\\SyncPilot_Show") && explorer)
                            Signal("Local\\SyncPilot_Show"); // Oberfläche startet gerade erst: sie holt das Paar beim Anzeigen ab
                    }
                    return 0;
                }

                if (!explorer) Theme.Init();
                if (!CheckData()) return 0;
                AppSettings.Current.ApplyAutostart(); // Pfad aktuell halten (falls das Programm verschoben wurde)
                ExplorerMenu.Apply();
                WebServer.Apply();
                Application.Run(new MainForm(tray));
                Triggers.Stop();
                WebServer.Stop();
            }
            return 0;
        }

        /// <summary>
        /// Einstellungen, Aufgaben und Verlauf vor dem Öffnen prüfen. Ist eine Datei nicht lesbar oder von einer neueren
        /// Version, fragt Sync Pilot; ohne ausdrückliches „Neu beginnen“ wird sie bis zum Neustart nicht geschrieben.
        /// Rückgabe: false = beenden.
        /// </summary>
        static bool CheckData()
        {
            if (!AskData(AppSettings.Location, AppSettings.LoadProblem, L.T("Die Einstellungen können nicht geladen werden."),
                    L.T("Ohne Einstellungen laufen Steuerung per Handy und automatische Updates nicht."),
                    delegate { AppSettings.StartOver(); L.Set(AppSettings.Current.Language); })) return false;
            if (!AskData(Store.JobsFile, Store.CheckFile(false), L.T("Die Aufgaben können nicht geladen werden."),
                    L.T("Die Aufgabenliste bleibt leer, Zeitpläne und Ereignisse laufen nicht."),
                    delegate { Store.StartOver(false); })) return false;
            return AskData(Store.HistoryPath, Store.CheckFile(true), L.T("Der Verlauf kann nicht geladen werden."),
                L.T("Neue Läufe werden nicht in den Verlauf eingetragen."), delegate { Store.StartOver(true); });
        }

        static bool AskData(string path, string problem, string title, string effect, Action startOver)
        {
            if (problem == null) return true;
            int c = MessageBox.Choose(null, title + "\n" + problem + "\n\n" + path + "\n\n" +
                L.F("„Ohne Speichern weiter“: Die Datei bleibt unverändert und wird bis zum Neustart nicht geschrieben. {0}", effect) + "\n" +
                L.T("„Neu beginnen“: Sync Pilot fängt mit einer leeren Datei an, die alte bleibt als Kopie im selben Ordner."),
                MessageBoxIcon.Warning, new[] { L.T("Neu beginnen"), L.T("Ohne Speichern weiter"), L.T("Beenden") }, 1);
            if (c == 2) return false;
            if (c == 0)
            {
                try { startOver(); }
                catch (Exception ex)
                {
                    MessageBox.Show(L.F("Die alte Datei konnte nicht umbenannt werden: {0}", ex.Message), "Sync Pilot", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            return true;
        }

        static bool GuiRunning()
        {
            try
            {
                using (Mutex m = Mutex.OpenExisting("Local\\SyncPilot_GUI", System.Security.AccessControl.MutexRights.Synchronize)) return true;
            }
            catch (WaitHandleCannotBeOpenedException) { return false; }
            catch { return true; } // vorhanden, aber ohne Zugriff
        }

        static bool Signal(string name)
        {
            try
            {
                using (EventWaitHandle ev = EventWaitHandle.OpenExisting(name)) ev.Set();
                return true;
            }
            catch { return false; }
        }

        static int RunHeadless(string which)
        {
            if (string.IsNullOrEmpty(which)) return 2;
            List<SyncJob> jobs;
            try { jobs = Store.LoadJobs(); }
            catch (Exception ex) { DataFile.Log(Store.JobsFile + ": " + ex.Message); return 3; }
            // Rückgabewert: 0 = OK, 1 = Fehler/Abbruch, 2 = nicht gefunden, 3 = Aufgaben nicht lesbar,
            // 4 = Aufgabe deaktiviert (nicht gelaufen), 5 = Ziel offline, ohne Fehler ausgelassen
            bool all = which == "*";
            int errors = 0, found = 0, ran = 0, disabled = 0, offline = 0;
            foreach (SyncJob j in jobs)
            {
                if (!all && !Matches(j, which)) continue;
                found++;
                if (j.Disabled) { disabled++; continue; } // deaktivierte Aufgaben laufen nicht nach Zeitplan
                // Laufwerk, Freigabe oder Server fehlt: ohne Fehlermeldung auslassen (wenn so eingestellt)
                if (j.SkipOffline && Reach.Offline(j) != null) { offline++; continue; }
                ran++;
                HistoryEntry h;
                try { h = Runner.Run(j, true, delegate { return false; }, delegate (string s) { }); }
                catch (Exception ex) { h = Runner.Crash(j, true, ex); }
                if (!h.IsOk) errors++;
            }
            if (found == 0) return 2;
            if (errors > 0) return 1;
            if (offline > 0) return 5;                  // auch bei /runall: mindestens eine Aufgabe fehlte
            if (ran == 0 && disabled > 0 && !all) return 4; // bei /runall sind deaktivierte Aufgaben normal
            return 0;
        }

        /// <summary>/run-Ziel: ID, Name oder "Gruppe\Name" (auch "Gruppe/Name"); Groß-/Kleinschreibung egal.</summary>
        static bool Matches(SyncJob j, string which)
        {
            string w = which.Trim();
            if (string.Equals(j.Id, w, StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(j.Name.Trim(), w, StringComparison.OrdinalIgnoreCase)) return true;
            int cut = w.LastIndexOfAny(new[] { '\\', '/' });
            if (cut <= 0 || cut >= w.Length - 1) return false;
            return string.Equals((j.Group ?? "").Trim(), w.Substring(0, cut).Trim(), StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(j.Name.Trim(), w.Substring(cut + 1).Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }
}