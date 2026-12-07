// Sync Pilot – Fortschritt eines laufenden Abgleichs (Phase, Zähler, Bytes, Restzeit) für die Anzeige
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace SyncPilot
{
    public enum LivePhase { Starting, Connecting, ReadA, ReadB, Compare, Script, Copy }

    /// <summary>
    /// Stand eines laufenden Abgleichs. Die Engine schreibt über <see cref="Current"/> (je Thread), die Oberfläche liest
    /// über <see cref="For"/> bzw. das Objekt selbst und baut daraus zwei Zeilen und den Anteil für den Balken.
    /// </summary>
    public sealed class LiveProgress
    {
        [ThreadStatic] static LiveProgress current;

        /// <summary>Fortschritt des Abgleichs, der auf diesem Thread läuft (oder null).</summary>
        public static LiveProgress Current { get { return current; } set { current = value; } }

        static readonly Dictionary<string, LiveProgress> running = new Dictionary<string, LiveProgress>();

        /// <summary>Laufender Abgleich dieser Aufgabe in diesem Prozess (oder null).</summary>
        public static LiveProgress For(string jobId)
        {
            if (jobId == null) return null;
            lock (running)
            {
                LiveProgress p;
                return running.TryGetValue(jobId, out p) ? p : null;
            }
        }

        /// <summary>Neuen Fortschritt für diesen Thread anlegen und anmelden; mit <see cref="End"/> wieder abmelden.</summary>
        public static LiveProgress Begin(SyncJob job)
        {
            LiveProgress p = new LiveProgress(job);
            lock (running) running[job.Id] = p;
            current = p;
            // Solange etwas läuft, nicht in den Standby (Einstellung „Standby während des Abgleichs verhindern“)
            p.awake = StayAwake.Acquire();
            return p;
        }

        public void End()
        {
            lock (running)
            {
                LiveProgress p;
                if (running.TryGetValue(jobId, out p) && p == this) running.Remove(jobId);
            }
            if (current == this) current = null;
            if (awake) { awake = false; StayAwake.Release(); }
        }

        /// <summary>Zählt bei <see cref="StayAwake"/> mit (genau einmal freigeben).</summary>
        bool awake;

        internal readonly object sync = new object();
        readonly string jobId;
        public readonly string JobName;
        readonly string sideA, sideB; // eigene Bezeichnungen der Ordner (sonst „Ordner A“/„Ordner B“)
        readonly Stopwatch total = Stopwatch.StartNew();
        internal readonly Stopwatch phaseWatch = Stopwatch.StartNew();
        internal LivePhase phase = LivePhase.Starting;
        internal string text = "";
        internal long scanA = -1, scanB = -1;
        internal int stepI, stepN;
        internal long bytesDone, bytesTotal;
        internal string item = "";

        LiveProgress(SyncJob job)
        {
            jobId = job.Id;
            JobName = job.Name;
            sideA = job.SideTitle(true);
            sideB = job.SideTitle(false);
        }

        // ---------- Lesen (Oberfläche) ----------

        /// <summary>
        /// Zwei Zeilen und Anteil (−1 = unbekannt) für Fortschrittsleiste und Streifen; line1 = null, wenn es noch keinen eigenen Text gibt. prefix (z. B. „Aufgabe 2 von 5“)
        /// steht vorn in der zweiten Zeile.
        /// </summary>
        public void Describe(string prefix, out string line1, out string line2, out double fraction)
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(prefix)) parts.Add(prefix);
            fraction = -1;
            lock (sync)
            {
                string head;
                switch (phase)
                {
                    case LivePhase.ReadA: head = Ui.Get(TextId.LiveReadA, sideA); break;
                    case LivePhase.ReadB: head = Ui.Get(TextId.LiveReadA, sideB); break;
                    case LivePhase.Compare: head = Ui.Get(TextId.LiveCompare); break;
                    case LivePhase.Copy: head = Ui.Get(TextId.LiveCopy); break;
                    default: head = text.TrimEnd(' ', '\u2026', '.'); break;
                }
                // ohne eigenen Text (Start, Warten auf die Sperrdatei): der Aufrufer nimmt die bisherige Statuszeile
                line1 = head.Length == 0 ? null : JobName + ": " + head;

                if (phase == LivePhase.ReadA || phase == LivePhase.ReadB || phase == LivePhase.Compare)
                {
                    if (scanA >= 0) parts.Add(Ui.Get(TextId.LiveEntriesX, sideA, scanA.ToString("N0")));
                    if (scanB >= 0) parts.Add(Ui.Get(TextId.LiveEntriesX, sideB, scanB.ToString("N0")));
                }
                if (phase == LivePhase.Compare && stepN > 0)
                {
                    parts.Add(Ui.Get(TextId.LiveComparedXofY, stepI.ToString("N0"), stepN.ToString("N0")));
                    fraction = (double)stepI / stepN;
                }
                else if (phase == LivePhase.Copy && stepN > 0)
                {
                    parts.Add(Ui.Get(TextId.XOfYActions, Math.Min(stepI, stepN).ToString("N0"), stepN.ToString("N0")));
                    double done;
                    if (bytesTotal > 0)
                    {
                        parts.Add(Ui.Get(TextId.LiveBytesXofY, Fmt.Size(bytesDone), Fmt.Size(bytesTotal)));
                        double sec = phaseWatch.Elapsed.TotalSeconds;
                        if (sec >= 2 && bytesDone > 0) parts.Add(Fmt.Size((long)(bytesDone / sec)) + "/s");
                        done = (double)bytesDone / bytesTotal;
                    }
                    else done = (double)stepI / stepN;
                    fraction = Math.Max(0, Math.Min(1, done));
                    // Restzeit erst nach einigen Sekunden, sonst springt sie stark
                    double el = phaseWatch.Elapsed.TotalSeconds;
                    if (el >= 5 && done > 0.01 && done < 1)
                        parts.Add(Ui.Get(TextId.LiveRemaining, Duration(TimeSpan.FromSeconds(el * (1 - done) / done))));
                }
                parts.Add(Ui.Get(TextId.LiveElapsed, Clock(total.Elapsed)));
                if (phase == LivePhase.Copy && item.Length > 0) parts.Add(item);
            }
            line2 = string.Join(" · ", parts.ToArray());
        }

        /// <summary>Laufzeit als 0:42 bzw. 1:02:03.</summary>
        static string Clock(TimeSpan t)
        {
            return t.TotalHours >= 1
                ? ((int)t.TotalHours) + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00")
                : t.Minutes + ":" + t.Seconds.ToString("00");
        }

        /// <summary>Restzeit grob: „weniger als 1 Min.“, „12 Min.“, „1 Std. 5 Min.“.</summary>
        static string Duration(TimeSpan t)
        {
            if (t.TotalMinutes < 1) return Ui.Get(TextId.LiveUnderMinute);
            if (t.TotalHours < 1) return Ui.Get(TextId.LiveMinutes, (int)Math.Ceiling(t.TotalMinutes));
            return Ui.Get(TextId.LiveHours, (int)t.TotalHours, t.Minutes);
        }
    }

    /// <summary>
    /// Schreiben aus der Engine. Erweiterungsmethoden, damit ein fehlender Fortschritt (null) nichts tut; die Engine
    /// holt sich <see cref="LiveProgress.Current"/> einmal am Anfang, so zählen auch Rückrufe aus anderen Threads.
    /// </summary>
    public static class LiveProgressWrite
    {
        public static void SetPhase(this LiveProgress l, LivePhase p, string text)
        {
            if (l == null) return;
            lock (l.sync)
            {
                if (l.phase != p) { l.phase = p; l.phaseWatch.Restart(); l.stepI = l.stepN = 0; }
                l.text = text ?? "";
            }
        }

        public static void SetScanned(this LiveProgress l, bool sideA, long count)
        {
            if (l == null) return;
            lock (l.sync) { if (sideA) l.scanA = count; else l.scanB = count; }
        }

        public static void SetStep(this LiveProgress l, int i, int n)
        {
            if (l == null) return;
            lock (l.sync) { l.stepI = i; l.stepN = n; }
        }

        public static void CopyStart(this LiveProgress l, int actions, long bytes)
        {
            if (l == null) return;
            lock (l.sync)
            {
                l.phase = LivePhase.Copy;
                l.phaseWatch.Restart();
                l.stepI = 0;
                l.stepN = actions;
                l.bytesDone = 0;
                l.bytesTotal = bytes;
                l.item = "";
            }
        }

        public static void CopyStep(this LiveProgress l, int i, string rel, long bytesDone)
        {
            if (l == null) return;
            lock (l.sync) { l.stepI = i; l.item = rel ?? ""; l.bytesDone = bytesDone; }
        }
    }
}
