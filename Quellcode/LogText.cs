// Sync Pilot – Verlauf und Protokoll in der Sprache der Anzeige (gespeichert bleibt alles deutsch)
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// Regel vom 02.12.2026: Verlauf und Protokoll erscheinen vollständig in der eingestellten Sprache. Die Protokolldateien
// und verlauf.xml bleiben deutsch (gespeicherte Daten); übersetzt wird erst bei der Anzeige, im Fenster und auf der
// Handy-Seite. Freie Texte (Ausgaben von Skripten, Meldungen von Windows oder Servern) bleiben, wie sie sind.

using System;
using System.Text.RegularExpressions;

namespace SyncPilot
{
    internal static class LogText
    {
        static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(250);
        static readonly Regex SideWord = new Regex(@"(?<![\w\\:])([AB])(?![\w:])", RegexOptions.CultureInvariant, Timeout);

        /// <summary>Gespeicherten Text übersetzen; mehrere Meldungen mit „ · “ werden einzeln übersetzt.</summary>
        public static string T(string de)
        {
            return T(de, null, null);
        }

        /// <summary>
        /// Wie T, für Texte mit den Bezeichnungen der Ordner (Modus, Grund eines Konflikts): eigene Namen werden zum
        /// Erkennen wieder zu „A“ bzw. „B“ und in der Übersetzung danach wieder eingesetzt.
        /// </summary>
        public static string T(string de, string sideA, string sideB)
        {
            if (string.IsNullOrEmpty(de) || Ui.Language == UiLanguage.DE) return de;
            string[] parts = de.Split(new[] { " · " }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++) parts[i] = One(parts[i], sideA, sideB);
            return string.Join(" · ", parts);
        }

        /// <summary>Grund eines Konflikts („Neu in A – Inhalt gleich“): Teile einzeln übersetzen.</summary>
        public static string Reason(string de, string sideA, string sideB)
        {
            return Join(de, " – ", sideA, sideB);
        }

        /// <summary>Modus aus dem Protokoll („Abgleichen A ⇄ B, ohne Unterordner, endgültig löschen“).</summary>
        public static string Mode(string de, string sideA, string sideB)
        {
            return Join(de, ", ", sideA, sideB);
        }

        /// <summary>Ergebnis eines Laufs für Verlauf, Hinweise und Handy-Seite.</summary>
        public static string Result(HistoryEntry h)
        {
            if (h.Cancelled) return Ui.Get(TextId.Cancelled);
            if (string.IsNullOrEmpty(h.Result)) return "OK";
            return T(h.Result);
        }

        static string Join(string de, string sep, string sideA, string sideB)
        {
            if (string.IsNullOrEmpty(de) || Ui.Language == UiLanguage.DE) return de;
            string whole = Try(de, sideA, sideB);
            if (whole != null) return whole;
            string[] parts = de.Split(new[] { sep }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++) parts[i] = One(parts[i], sideA, sideB);
            return string.Join(sep, parts);
        }

        static string One(string de, string sideA, string sideB)
        {
            return Try(de, sideA, sideB) ?? de;
        }

        static string Try(string de, string sideA, string sideB)
        {
            try
            {
                string plain = Ui.FromGerman(de);
                if (plain != null) return plain;
                // eigene Ordnernamen: zum Erkennen durch A/B ersetzen, danach wieder einsetzen
                string norm = de;
                if (Named(sideA, "A")) norm = Replace(norm, sideA, "A");
                if (Named(sideB, "B")) norm = Replace(norm, sideB, "B");
                if (norm == de) return null;
                string t = Ui.FromGerman(norm);
                if (t == null) return null;
                return SideWord.Replace(t, delegate (Match m)
                {
                    if (m.Value == "A") return Named(sideA, "A") ? sideA : "A";
                    return Named(sideB, "B") ? sideB : "B";
                });
            }
            catch (RegexMatchTimeoutException) { return null; }
        }

        static bool Named(string name, string letter)
        {
            return !string.IsNullOrWhiteSpace(name) && name != letter;
        }

        static string Replace(string text, string name, string letter)
        {
            return Regex.Replace(text, @"(?<![\w])" + Regex.Escape(name) + @"(?![\w])", letter, RegexOptions.CultureInvariant, Timeout);
        }
    }
}
