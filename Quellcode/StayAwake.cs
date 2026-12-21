// Sync Pilot – Standby während eines laufenden Abgleichs verhindern
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Runtime.InteropServices;

namespace SyncPilot
{
    /// <summary>
    /// Hält den Rechner wach, solange ein Abgleich oder eine Analyse läuft (Einstellung „Standby während des Abgleichs
    /// verhindern“, Standard an). Über eine Energieanforderung von Windows (PowerCreateRequest/PowerSetRequest, Art
    /// „System erforderlich“): verhindert nur den automatischen Standby nach Leerlauf, der Bildschirm darf ausgehen.
    /// Zuklappen, „Energie sparen“ von Hand und ein fast leerer Akku wirken weiter. Die Anforderung gilt für den ganzen
    /// Prozess (nicht je Thread) und erscheint mit Grund unter „powercfg /requests“; Windows hebt sie spätestens beim
    /// Beenden des Programms auf. Mehrere gleichzeitige Läufe werden gezählt, die Anforderung fällt mit dem letzten.
    /// </summary>
    public static class StayAwake
    {
        const int PowerRequestSystemRequired = 1;
        const uint POWER_REQUEST_CONTEXT_VERSION = 0, POWER_REQUEST_CONTEXT_SIMPLE_STRING = 1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ReasonContext
        {
            public uint Version;
            public uint Flags;
            [MarshalAs(UnmanagedType.LPWStr)] public string SimpleReasonString;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr PowerCreateRequest(ref ReasonContext context);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool PowerSetRequest(IntPtr request, int type);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool PowerClearRequest(IntPtr request, int type);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr handle);

        static readonly object sync = new object();
        static int count;
        static IntPtr request = IntPtr.Zero;

        /// <summary>Ein Lauf beginnt. Liefert true, wenn er mitgezählt wird (dann genau einmal <see cref="Release"/>).</summary>
        public static bool Acquire()
        {
            if (Demo.Active) return false;
            AppSettings s = AppSettings.Current;
            if (s != null && !s.PreventSleep) return false;
            lock (sync)
            {
                count++;
                if (count == 1) Set();
                return true;
            }
        }

        /// <summary>Ein Lauf ist zu Ende; mit dem letzten darf Windows wieder in den Standby.</summary>
        public static void Release()
        {
            lock (sync)
            {
                if (count == 0) return;
                count--;
                if (count == 0) Clear();
            }
        }

        static void Set()
        {
            try
            {
                if (request == IntPtr.Zero)
                {
                    ReasonContext ctx = new ReasonContext
                    {
                        Version = POWER_REQUEST_CONTEXT_VERSION,
                        Flags = POWER_REQUEST_CONTEXT_SIMPLE_STRING,
                        SimpleReasonString = L.T("Sync Pilot: Abgleich läuft")
                    };
                    IntPtr h = PowerCreateRequest(ref ctx);
                    if (h == IntPtr.Zero || h == new IntPtr(-1)) return; // ohne Anforderung läuft der Abgleich trotzdem
                    request = h;
                }
                PowerSetRequest(request, PowerRequestSystemRequired);
            }
            catch { } // z. B. EntryPointNotFound auf sehr alten Systemen: dann eben ohne
        }

        static void Clear()
        {
            if (request == IntPtr.Zero) return;
            try
            {
                PowerClearRequest(request, PowerRequestSystemRequired);
                CloseHandle(request); // neu anlegen beim nächsten Lauf: so folgt der Grund der eingestellten Sprache
            }
            catch { }
            request = IntPtr.Zero;
        }
    }
}
