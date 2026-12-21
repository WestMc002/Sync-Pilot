// Sync Pilot – Aufgaben nacheinander im Hintergrund abgleichen (Alle, Gruppe, Ausgewählte, Play-Knopf)
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace SyncPilot
{
    /// <summary>
    /// Warteschlange für Abgleiche ohne Vorschau. Läuft unabhängig von der angezeigten Seite: Während des Laufs
    /// kann man Seiten wechseln, Aufgaben öffnen und weitere Aufgaben anhängen; oben zeigt die Fortschrittsleiste
    /// den Stand. Aufgaben werden über die Kennung gemerkt und erst beim Start nachgeschlagen – so gilt der Stand
    /// nach dem Bearbeiten, gelöschte oder deaktivierte Aufgaben fallen weg.
    /// </summary>
    public static class BatchRun
    {
        static readonly object sync = new object();
        static readonly List<string> queue = new List<string>();
        static MainForm main;
        static volatile bool active, cancel;
        static volatile string status = "";
        static string currentId, currentName;
        static int done, total, ok, bad;
        static bool isAll;
        static HistoryEntry lastRun;
        static string lastName;
        static volatile bool lastOk;

        /// <summary>Ende eines Laufs (im Thread der Oberfläche): Ergebnistext, abgebrochen, war „Alle synchronisieren“.</summary>
        public static event Action<string, bool, bool> Finished;

        public static bool Active { get { return active; } }
        public static bool Cancelling { get { return active && cancel; } }
        public static string Status { get { return status; } }
        /// <summary>Letzter Lauf ohne Fehler und nicht abgebrochen.</summary>
        public static bool LastOk { get { return lastOk; } }
        public static string CurrentName { get { lock (sync) return currentName; } }
        /// <summary>Kennung der Aufgabe, die gerade läuft (für den Fortschritt, LiveProgress.For).</summary>
        public static string CurrentId { get { lock (sync) return currentId; } }

        /// <summary>Fertige und insgesamt geplante Aufgaben dieses Laufs.</summary>
        public static void Progress(out int doneCount, out int totalCount)
        {
            lock (sync) { doneCount = done; totalCount = total; }
        }

        /// <summary>Läuft die Aufgabe gerade in diesem Lauf oder wartet sie darauf?</summary>
        public static bool Contains(string jobId)
        {
            lock (sync) return active && (jobId == currentId || queue.Contains(jobId));
        }

        public static void RequestCancel()
        {
            if (active) cancel = true;
        }

        /// <summary>Gelöschte Aufgabe aus der Warteschlange nehmen.</summary>
        public static void Remove(string jobId)
        {
            lock (sync)
            {
                if (queue.Remove(jobId)) total--;
            }
        }

        /// <summary>
        /// Aufgaben anhängen; läuft noch nichts, startet der Lauf. Liefert die Zahl der neu angehängten Aufgaben
        /// (schon laufende oder wartende werden nicht doppelt eingereiht).
        /// </summary>
        public static int Start(MainForm form, IEnumerable<SyncJob> jobs, bool all)
        {
            bool startThread;
            int added = 0;
            lock (sync)
            {
                if (active && cancel) return 0; // wird gerade abgebrochen
                foreach (SyncJob j in jobs)
                {
                    if (j == null || j.Disabled || j.Id == currentId || queue.Contains(j.Id)) continue;
                    queue.Add(j.Id);
                    added++;
                }
                if (added == 0) return 0;
                startThread = !active;
                if (startThread)
                {
                    main = form;
                    active = true;
                    cancel = false;
                    done = ok = bad = 0;
                    total = added;
                    isAll = all;
                    lastRun = null;
                    lastName = null;
                    currentId = currentName = null;
                    status = L.T("Starte …");
                }
                else total += added;
            }
            if (startThread)
            {
                Thread t = new Thread(Loop);
                t.IsBackground = true;
                t.Start();
            }
            return added;
        }

        static void Loop()
        {
            while (true)
            {
                string id;
                lock (sync)
                {
                    if (cancel || queue.Count == 0) break;
                    id = queue[0];
                    queue.RemoveAt(0);
                }
                SyncJob j = Lookup(id);
                if (j == null)
                {
                    lock (sync) total--; // inzwischen gelöscht oder deaktiviert
                    continue;
                }
                int n, count;
                lock (sync)
                {
                    currentId = j.Id;
                    currentName = j.Name;
                    n = done + 1;
                    count = total;
                }
                string prefix = count == 1 ? j.Name + ": " : "(" + n + "/" + count + ") " + j.Name + ": ";
                status = prefix + L.T("Starte …");
                HistoryEntry h;
                try
                {
                    h = Runner.Run(j, false, delegate { return cancel; },
                        delegate (string s)
                        {
                            int c;
                            lock (sync) c = total;
                            status = (c == 1 ? j.Name + ": " : "(" + n + "/" + c + ") " + j.Name + ": ") + s;
                        });
                }
                catch (Exception ex) { h = Runner.Crash(j, false, ex); }
                lock (sync)
                {
                    done++;
                    if (h.IsOk) ok++; else bad++;
                    lastRun = h;
                    lastName = j.Name;
                    currentId = currentName = null;
                }
            }

            string text;
            bool wasCancelled, all;
            lock (sync)
            {
                wasCancelled = cancel;
                all = isAll;
                queue.Clear();
                if (done == 1 && lastRun != null)
                    // eine Aufgabe (z. B. Play-Knopf): Ergebnis direkt nennen
                    text = lastName + ": " + (wasCancelled ? L.T("Abgebrochen") : L.F("Fertig – {0}", Fmt.Result(lastRun))) +
                        (lastRun.Conflicts > 0 ? ". " + L.T("Konflikte prüfen: „Analysieren“") : !lastRun.IsOk ? ". " + L.T("Details im Verlauf") : "");
                else
                    text = (wasCancelled ? L.T("Abgebrochen") : L.T("Fertig")) + ". " + L.F("{0} ohne Fehler, {1} mit Fehlern oder Hinweisen. Details im Verlauf.", ok, bad);
                lastOk = !wasCancelled && bad == 0;
                active = false;
                cancel = false;
                status = "";
            }
            MainForm f = main;
            Action<string, bool, bool> fin = Finished;
            if (f == null || fin == null) return;
            try { f.BeginInvoke(new Action(delegate { fin(text, wasCancelled, all); })); }
            catch (InvalidOperationException) { }
        }

        /// <summary>Aufgabe im Thread der Oberfläche nachschlagen (aktueller Stand nach Bearbeiten, Löschen, Deaktivieren).</summary>
        static SyncJob Lookup(string id)
        {
            MainForm f = main;
            if (f == null) return null;
            try
            {
                return (SyncJob)f.Invoke(new Func<SyncJob>(delegate
                {
                    return f.Jobs.FirstOrDefault(x => x.Id == id && !x.Disabled);
                }));
            }
            catch (Exception) { return null; } // Fenster wird gerade geschlossen
        }
    }
}
