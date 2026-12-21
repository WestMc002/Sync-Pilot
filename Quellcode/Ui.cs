// Sync Pilot – kurze Versionsnummer für die Anzeige
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// Die Texte stehen seit 1.157 im Code auf Deutsch (L.T, L.F) mit der Tabelle in L.en.cs; Sprachtechnik, Datum,
// Anführungszeichen und Anleitung in L.cs.

namespace SyncPilot
{
    // Teil 2 der Klasse Ui (Teil 1 mit Hilfsfunktionen in Controls.cs)
    public static partial class Ui
    {
        /// <summary>Angezeigte Version: nur Haupt.Neben (z. B. 1.126); die volle Nummer steht in der Dateiversion.</summary>
        public static string DisplayVersion { get { return ShortVersion(AppInfo.Version); } }

        /// <summary>"1.126.2026.1205" → "1.126"; kurze Nummern bleiben unverändert.</summary>
        public static string ShortVersion(string version)
        {
            string[] parts = (version ?? "").Split('.');
            return parts.Length > 2 ? parts[0] + "." + parts[1] : version ?? "";
        }
    }
}
