// Sync Pilot – Sprachen der Oberfläche (Technik; Texte in L.<Code>.cs)
// Copyright (C) 2026 Günther Schoder · https://www.westmc002.de
// Lizenz: GNU General Public License v3.0 oder später (siehe LICENSE)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// Regel „Texte und weitere Sprachen“ (Globale Richtlinien › Sprachen).
// Die Texte stehen im Code auf Deutsch: L.T("Text"), L.F("Text {0}", wert). Jede weitere Sprache hat ihre Tabelle
// (deutscher Text → Übersetzung) in einer eigenen Datei L.<Code>.cs (L.en.cs) und wird unten in s_languages
// eingetragen (Tabelle als Methode En(), Sk(), PtBR() …). Codes, Namen und Reihenfolge immer: de Deutsch, en English, fr Français, es Español,
// pt-BR Português (Brasil), pt-PT Português (Portugal), it Italiano, ru Русский, pl Polski, sk Slovenčina,
// nl Nederlands, zh-Hans 简体中文, ja 日本語, tr Türkçe – nur die, die es gibt; gespeichert wird der Code.
// Gleicher deutscher Text, verschiedene Übersetzung: L.T("Text", "Kontext"), in der Tabelle { K("Text", "Kontext"), "…" }.
// Fehlt ein Text in der Tabelle der Sprache, gilt der englische, fehlt auch der, der deutsche.
//
// Automatisch: Fenster nach der Windows-Anzeigesprache (keine unterstützte → Englisch), Handy-Seite nach der Sprache
// des Browsers. Für eine Web-Anfrage gilt deren Sprache nur in ihrem Thread (SetThreadLanguage).
// Gespeichert bleiben Verlauf, Protokolle der Abgleiche, Fehlerdetails, Skripte und Einstellungsdateien deutsch (L.De);
// Verlauf und Protokoll werden bei der Anzeige übersetzt (Shown, Regel vom 02.12.2026).
// Namen nach „Sprachen › Einheitliche Technik in L.cs“ (Globale Richtlinien, 21.12.2026).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace SyncPilot
{
    internal static partial class L
    {
        /// <summary>Eine Sprache: Code, Name in der Sprache selbst (für die Auswahl), Tabelle (null für Deutsch) und Kultur
        /// für Zahlen und Datum.</summary>
        internal sealed class Language
        {
            public readonly string Code;
            public readonly string NativeName;
            public readonly Dictionary<string, string> Map;
            public readonly CultureInfo Culture;

            public Language(string code, string nativeName, Dictionary<string, string> map, string culture)
            {
                Code = code;
                NativeName = nativeName;
                Map = map;
                Culture = CultureInfo.GetCultureInfo(culture);
            }
        }

        /// <summary>Wert der Einstellung „Sprache“ für automatisch.</summary>
        internal const string AutoSetting = "Auto";

        private static readonly Language[] s_languages;
        private static readonly Language s_de;
        private static readonly Dictionary<string, string> s_en;
        private static volatile Language s_cur;
        [ThreadStatic] private static Language s_thread;

        static L()
        {
            // Reihenfolge siehe oben. Neue Sprachen hier eintragen, die Tabelle steht in L.<Code>.cs.
            s_en = En();
            s_languages = new Language[] {
                new Language("de", "Deutsch", null, "de-DE"),
                new Language("en", "English", s_en, "en-GB")
            };
            s_de = s_languages[0];
            s_cur = s_de; // bis Program die Einstellung setzt
        }

        /// <summary>Alle Sprachen in der festen Reihenfolge (für die Auswahl).</summary>
        public static Language[] Languages
        {
            get { return (Language[])s_languages.Clone(); }
        }

        /// <summary>Sprache, die gerade gilt: im Thread einer Web-Anfrage deren Sprache, sonst die der Oberfläche.</summary>
        public static Language Current
        {
            get { return s_thread ?? s_cur; }
        }

        /// <summary>Sprache nur für diesen Thread (Web-Anfrage, Hintergrundlauf der Handy-Seite); null = Sprache der Oberfläche.</summary>
        public static Language ThreadLanguage
        {
            get { return s_thread; }
        }

        /// <summary>Sprache für diesen Thread festlegen (null = wieder die Sprache der Oberfläche).</summary>
        public static void SetThreadLanguage(Language language)
        {
            s_thread = language;
        }

        /// <summary>Sprache einer Web-Anfrage: Kopfzeile X-Sprache der Seite, sonst eine feste Einstellung, sonst die erste
        /// unterstützte Sprache aus Accept-Language („de-DE,de;q=0.9,en;q=0.8“), sonst Englisch.</summary>
        public static Language RequestLanguage(string headerLanguage, string acceptLanguage)
        {
            Language l = Find(headerLanguage);
            if (l != null) return l;
            l = Find(AppSettings.Current.Language);
            if (l != null) return l;
            foreach (string part in (acceptLanguage ?? "").Split(','))
            {
                l = Find(part.Split(';')[0]);
                if (l != null) return l;
            }
            return Find("en") ?? s_de;
        }

        /// <summary>Gerade gilt Deutsch (gespeicherte deutsche Texte bleiben dann, wie sie sind).</summary>
        public static bool German
        {
            get { return Current.Map == null; }
        }

        /// <summary>Gerade gilt Englisch (Datumsformat, Anführungszeichen).</summary>
        public static bool English
        {
            get { return Current.Code == "en"; }
        }

        /// <summary>Kultur der geltenden Sprache für Zahlen und Datum.</summary>
        public static CultureInfo Culture
        {
            get { return Current.Culture; }
        }

        /// <summary>Unterstützte Sprache zu einem Code (Einstellung, Windows, Browser), sonst null. Vergleicht den ganzen
        /// Code, dann den Teil vor dem Bindestrich („en-US“ → „en“), dann für einen Code ohne Region die erste Sprache dieses
        /// Codes („pt“ → „pt-BR“).</summary>
        public static Language Find(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            string c = code.Trim();
            foreach (Language l in s_languages)
                if (string.Equals(l.Code, c, StringComparison.OrdinalIgnoreCase)) return l;
            int dash = c.IndexOfAny(new[] { '-', '_' });
            if (dash > 0)
            {
                string head = c.Substring(0, dash);
                foreach (Language l in s_languages)
                    if (string.Equals(l.Code, head, StringComparison.OrdinalIgnoreCase)) return l;
            }
            else
            {
                string prefix = c + "-";
                foreach (Language l in s_languages)
                    if (l.Code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return l;
            }
            return null;
        }

        /// <summary>Wert der Einstellung vereinheitlichen: Code einer unterstützten Sprache oder „Auto“. Liest auch die
        /// alten Werte „DE“ und „EN“ (bis 1.156).</summary>
        public static string ParseSetting(string value)
        {
            Language l = Find(value);
            return l != null ? l.Code : AutoSetting;
        }

        /// <summary>Sprache zu einer Einstellung: die fest eingestellte, bei „Auto“ (oder unbekannt) die automatisch erkannte.</summary>
        public static Language Resolve(string setting)
        {
            return Find(setting) ?? AutoLanguage;
        }

        /// <summary>Was „Automatisch“ im Fenster ergibt: die Windows-Anzeigesprache, wenn es sie gibt, sonst Englisch.</summary>
        public static Language AutoLanguage
        {
            get
            {
                string name = "";
                try { name = System.Threading.Thread.CurrentThread.CurrentUICulture.Name; } catch { }
                return Find(name) ?? Find("en") ?? s_de;
            }
        }

        /// <summary>Sprache der Oberfläche festlegen (Wert der Einstellung oder Code; unbekannt oder „Auto“ = automatisch).</summary>
        public static void Set(string setting)
        {
            s_cur = Resolve(setting);
        }

        /// <summary>Einträge der Auswahl „Sprache“: Automatisch (erkannte Sprache), dann alle Sprachen. Index 0 = automatisch,
        /// Index i = Languages[i - 1].</summary>
        public static string[] Choices()
        {
            string[] items = new string[s_languages.Length + 1];
            items[0] = F("Automatisch ({0})", AutoLanguage.NativeName);
            for (int i = 0; i < s_languages.Length; i++) items[i + 1] = s_languages[i].NativeName;
            return items;
        }

        /// <summary>Index in der Auswahl zu einer Einstellung.</summary>
        public static int ChoiceIndex(string setting)
        {
            Language l = Find(setting);
            return l == null ? 0 : Array.IndexOf(s_languages, l) + 1;
        }

        /// <summary>Einstellung zu einem Index der Auswahl.</summary>
        public static string ChoiceSetting(int index)
        {
            return index >= 1 && index <= s_languages.Length ? s_languages[index - 1].Code : AutoSetting;
        }

        /// <summary>Text in der geltenden Sprache (fehlt er, englisch, sonst deutsch).</summary>
        public static string T(string de)
        {
            if (de == null) return null;
            return Lookup(de, de);
        }

        /// <summary>Text mit Kontext, wenn derselbe deutsche Text je nach Stelle verschieden übersetzt werden muss
        /// (z. B. „Ordner“ als Überschrift „Folders“ und als Gerät „Folder“). Der Kontext wird nie angezeigt.</summary>
        public static string T(string de, string context)
        {
            if (de == null) return null;
            if (string.IsNullOrEmpty(context)) return T(de);
            return Lookup(K(de, context), de);
        }

        /// <summary>Tabellenschlüssel für einen Text mit Kontext: Kontext, Trennzeichen U+0004 (wie bei gettext), Text.</summary>
        internal static string K(string de, string context)
        {
            return context + "\u0004" + de;
        }

        private static string Lookup(string key, string de)
        {
            Language cur = Current;
            if (cur.Map == null) return de;
            string s;
            if (cur.Map.TryGetValue(key, out s)) return s;
            if (cur.Map != s_en && s_en.TryGetValue(key, out s)) return s;
            return de;
        }

        /// <summary>Text mit Platzhaltern {0}, {1} … in der geltenden Sprache. Die Werte formatiert der Aufrufer selbst
        /// (Zahlen mit L.Culture); eingesetzt wird unabhängig von der Kultur.</summary>
        public static string F(string de, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(de), args);
        }

        /// <summary>Wie F, mit Kontext (siehe T(de, context)).</summary>
        public static string FC(string de, string context, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(de, context), args);
        }

        /// <summary>Deutscher Text für Verlauf, Protokoll und Einstellungsdateien (wird nicht übersetzt).</summary>
        public static string De(string de)
        {
            return de;
        }

        /// <summary>Deutscher Text mit Platzhaltern für Verlauf, Protokoll und Einstellungsdateien.</summary>
        public static string De(string de, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, de, args);
        }

        /// <summary>Datum in der geltenden Sprache: deutsch TT.MM.JJJJ, englisch „5 Dec 2026“.</summary>
        public static string Date(DateTime value)
        {
            return German ? value.ToString("dd.MM.yyyy", Culture) : value.ToString("d MMM yyyy", Culture);
        }

        /// <summary>Text in Anführungszeichen der Sprache: „x“ bzw. “x”.</summary>
        public static string Quote(string text)
        {
            return German ? "\u201E" + text + "\u201C" : "\u201C" + text + "\u201D";
        }

        /// <summary>Anleitung in der geltenden Sprache: Liesmich.txt (Deutsch) bzw. Readme.txt (andere Sprachen); fehlt sie, die andere.</summary>
        public static string ManualPath
        {
            get
            {
                string de = Path.Combine(Application.StartupPath, "Liesmich.txt");
                string en = Path.Combine(Application.StartupPath, "Readme.txt");
                string first = German ? de : en, second = German ? en : de;
                return File.Exists(first) || !File.Exists(second) ? first : second;
            }
        }

        // ---------- Gespeicherte deutsche Texte (Verlauf, Protokoll) bei der Anzeige übersetzen ----------
        // Feste Texte direkt über die Tabelle (alle Texte ohne Platzhalter). Texte mit {0} … als verankerter Regex
        // (Platzhalter = beliebiger Text), aber nur die, die Verlauf und Protokoll wirklich schreiben (LogText.Stored) – allgemeine Muster wie „{0} gewinnt“ würden sonst fremden Text halb übersetzen. Geprüft werden nur
        // Muster mit demselben ersten Wort.

        private sealed class GermanPattern
        {
            internal string De;
            internal Regex Rx;
            internal int[] Slots;   // Gruppe k gehört zu Platzhalter Slots[k]
            internal int Args;      // Anzahl Argumente (höchster Index + 1)
            internal int Literal;   // Länge des festen Textes – längere Muster zuerst
        }

        private static int ComparePatterns(GermanPattern a, GermanPattern b)
        {
            return b.Literal.CompareTo(a.Literal);
        }

        private static readonly object GermanLock = new object();
        private static Dictionary<string, List<GermanPattern>> _germanByWord;
        private static readonly Regex PlaceholderRx = new Regex(@"\{(\d+)(?:[,:][^}]*)?\}", RegexOptions.CultureInvariant);
        private static readonly TimeSpan GermanTimeout = TimeSpan.FromMilliseconds(250);

        private static string FirstWord(string s)
        {
            int i = s.IndexOf(' ');
            return i < 0 ? s : s.Substring(0, i);
        }

        private static void BuildGerman()
        {
            if (_germanByWord != null) return;
            lock (GermanLock)
            {
                if (_germanByWord != null) return;
                Dictionary<string, List<GermanPattern>> byWord = new Dictionary<string, List<GermanPattern>>(StringComparer.Ordinal);
                foreach (string de in LogText.Stored)
                {
                    if (string.IsNullOrEmpty(de) || de.Contains("{{") || de.Contains("}}")) continue;
                    MatchCollection ph = PlaceholderRx.Matches(de);
                    if (ph.Count == 0) continue; // feste Texte stehen in der Tabelle
                    StringBuilder rx = new StringBuilder("^");
                    List<int> slots = new List<int>();
                    int pos = 0, literal = 0, max = 0;
                    foreach (Match m in ph)
                    {
                        rx.Append(Regex.Escape(de.Substring(pos, m.Index - pos)));
                        literal += m.Index - pos;
                        rx.Append("(.*?)");
                        int n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                        slots.Add(n);
                        max = Math.Max(max, n + 1);
                        pos = m.Index + m.Length;
                    }
                    rx.Append(Regex.Escape(de.Substring(pos))).Append("$");
                    literal += de.Length - pos;
                    if (literal == 0) continue; // nur Platzhalter („{0}“, „{0} {1}“): passt auf alles
                    GermanPattern gp = new GermanPattern
                    {
                        De = de,
                        Rx = new Regex(rx.ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant, GermanTimeout),
                        Slots = slots.ToArray(),
                        Args = max,
                        Literal = literal
                    };
                    string key = de.StartsWith("{") ? "" : FirstWord(de);
                    if (key.Contains("{")) key = "";
                    List<GermanPattern> list;
                    if (!byWord.TryGetValue(key, out list)) byWord.Add(key, list = new List<GermanPattern>());
                    list.Add(gp);
                }
                foreach (List<GermanPattern> list in byWord.Values) list.Sort(ComparePatterns);
                _germanByWord = byWord;
            }
        }

        /// <summary>
        /// Gespeicherten deutschen Text (Verlauf, Protokoll) in die geltende Sprache übersetzen. Erkannt werden Texte aus
        /// der Tabelle, auch mit Platzhaltern; deren Werte werden, wenn sie selbst bekannte Texte sind, mit übersetzt.
        /// Liefert null, wenn der Text unbekannt ist (dann bleibt er, wie er ist).
        /// </summary>
        internal static string Shown(string de)
        {
            return Shown(de, 0);
        }

        private static string Shown(string de, int depth)
        {
            if (string.IsNullOrEmpty(de)) return null;
            if (German) return de;
            if (de.IndexOf('{') < 0 && s_en.ContainsKey(de)) return T(de);
            BuildGerman();
            List<GermanPattern> found = new List<GermanPattern>();
            List<GermanPattern> list;
            if (_germanByWord.TryGetValue(FirstWord(de), out list)) found.AddRange(list);
            // Werte innerhalb eines Textes nur mit Mustern, die mit festem Text beginnen („zu viele Löschungen“ ist kein „{0} Löschungen“)
            if (depth == 0 && _germanByWord.TryGetValue("", out list)) found.AddRange(list);
            found.Sort(ComparePatterns);
            foreach (GermanPattern gp in found)
            {
                Match m;
                try { m = gp.Rx.Match(de); }
                catch (RegexMatchTimeoutException) { continue; }
                if (!m.Success) continue;
                object[] args = new object[gp.Args];
                for (int k = 0; k < gp.Args; k++) args[k] = "";
                for (int k = 0; k < gp.Slots.Length; k++)
                {
                    string v = m.Groups[k + 1].Value;
                    // Werte, die selbst bekannte Texte sind („vor dem Kopieren“), mit übersetzen – Pfade und Zahlen nicht
                    if (depth < 2 && v.Length > 0 && v.IndexOf('\\') < 0 && v.IndexOf('/') < 0)
                    {
                        string t = Shown(v, depth + 1);
                        if (t != null) v = t;
                    }
                    args[gp.Slots[k]] = v;
                }
                try { return F(gp.De, args); }
                catch (FormatException) { return null; }
            }
            return null;
        }
    }
}
