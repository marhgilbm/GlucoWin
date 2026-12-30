// ENG-02..07 (v2.10.13): English is the reference language of the code and of lang/keys.txt; Spanish is lang/es.txt like
// every other language. These tests check that every number shows what it showed at 9e67e07 in all 13 languages (from a
// committed fixture, so they need no git history), that the code asks for English keys only, that settings written by
// older versions still load, and list the Spanish that remains in the repository and why.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace GlucoPC.Tests
{
    /// <summary>The translation state of a test run: the language, its texts and the four thread cultures. Tests that switch
    /// language put back exactly what they found, instead of calling I18n.Init again (which also changes the culture).</summary>
    static class I18nTestState
    {
        static readonly FieldInfo MapField = typeof(I18n).GetField("map", BindingFlags.NonPublic | BindingFlags.Static);

        public sealed class Snapshot
        {
            internal string Lang; internal object Map;
            internal CultureInfo Culture, UiCulture, DefaultCulture, DefaultUiCulture;
        }

        public static Snapshot Capture()
        {
            return new Snapshot
            {
                Lang = I18n.Lang, Map = MapField.GetValue(null),
                Culture = Thread.CurrentThread.CurrentCulture, UiCulture = Thread.CurrentThread.CurrentUICulture,
                DefaultCulture = CultureInfo.DefaultThreadCurrentCulture, DefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture
            };
        }

        public static void Restore(Snapshot s)
        {
            I18n.Lang = s.Lang;
            MapField.SetValue(null, s.Map);
            Thread.CurrentThread.CurrentCulture = s.Culture;
            Thread.CurrentThread.CurrentUICulture = s.UiCulture;
            CultureInfo.DefaultThreadCurrentCulture = s.DefaultCulture;
            CultureInfo.DefaultThreadCurrentUICulture = s.DefaultUiCulture;
        }

        /// <summary>The suite's starting point: Spanish texts with the machine's culture, as before English became the
        /// default (the older tests compare with Spanish fixtures).</summary>
        public static void StartSpanishTexts()
        {
            var load = typeof(I18n).GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Static);
            MapField.SetValue(null, load.Invoke(null, new object[] { "es" }));
            I18n.Lang = "es";
        }
    }

    static partial class Runner
    {
        static string Eng13Hash(string s)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(s ?? "")).Take(8).Select(b => b.ToString("x2")));
        }

        static readonly Regex Eng13Placeholder = new Regex(@"\{(\d+)[^{}]*\}");

        static void Test_Eng13_TranslationsMatch9e67e07()
        {
            var rows = File.ReadAllLines(@"tests\fixtures\i18n-9e67e07.tsv", Encoding.UTF8).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('\t')).ToList();
            Eq(12766, rows.Count, "ENG-07: the 9e67e07 reference holds 982 numbers in 13 languages");
            var refs = I18n.Refs();
            // later texts (996 and up, ALM-05) are checked by their own tests; the 982 of 9e67e07 are all still here
            Eq(982, refs.Count(r => r.Id <= 995), "ENG-02: keys.txt still numbers the 982 texts of 9e67e07");
            Eq(refs.Count, refs.Select(r => r.Id).Distinct().Count(), "ENG-02: every number appears once in keys.txt");
            var english = refs.ToDictionary(r => r.Id, r => r.English);
            Ok(rows.All(r => english.ContainsKey(int.Parse(r[1], CultureInfo.InvariantCulture))), "ENG-02: every number of 9e67e07 is still in keys.txt");
            Eq(13, rows.Select(r => r[0]).Distinct().Count(), "ENG-07: the reference covers the 13 languages");

            var st = I18nTestState.Capture();
            try
            {
                lock (I18n.Conflicts) I18n.Conflicts.Clear();
                var notes = new List<string>();
                int placeholderNotes = 0;
                foreach (var lang in rows.GroupBy(r => r[0]))
                {
                    I18n.Init(lang.Key);
                    int same = 0, nowEnglish = 0;
                    var differ = new List<string>();
                    foreach (var r in lang)
                    {
                        int id = int.Parse(r[1], CultureInfo.InvariantCulture);
                        string shown = I18n.Text(id);
                        if (Eng13Hash(shown) == r[3]) same++;
                        // a number this language never translated showed the Spanish text; it now shows the English one
                        else if (r[2] == "f" && shown == english[id]) nowEnglish++;
                        else differ.Add(id.ToString(CultureInfo.InvariantCulture));
                        // translations whose placeholders differ from the English text (pre-existing, reported only)
                        var a = new HashSet<string>(Eng13Placeholder.Matches(english[id]).Cast<Match>().Select(m => m.Groups[1].Value));
                        var b = new HashSet<string>(Eng13Placeholder.Matches(shown).Cast<Match>().Select(m => m.Groups[1].Value));
                        if (!a.SetEquals(b)) { placeholderNotes++; notes.Add("  NOTE placeholders " + lang.Key + " " + id + ": English {" + string.Join(",", a.OrderBy(x => x)) + "}, shown {" + string.Join(",", b.OrderBy(x => x)) + "}"); }
                    }
                    Ok(differ.Count == 0, "ENG-07 " + lang.Key + ": every number shows what it showed at 9e67e07" + (differ.Count == 0 ? "" : "; differs: " + string.Join(" ", differ.Take(20))));
                    Eq(982, same + nowEnglish, "ENG-07 " + lang.Key + ": all 982 numbers accounted for");
                    Console.WriteLine("  NOTE " + lang.Key + ": " + same + " shown exactly as at 9e67e07, " + nowEnglish + " untranslated now shown in English instead of Spanish");
                }
                foreach (var n in notes) Console.WriteLine(n);
                Console.WriteLine("  NOTE placeholder differences (pre-existing, unchanged): " + placeholderNotes);
                Ok(I18n.Conflicts.Count == 0, "ENG-02: no English text has two different translations in a language: " + string.Join("; ", I18n.Conflicts));

                // the five English texts that need different words elsewhere have contexts, and both forms stay apart
                I18n.Init("es");
                Eq("Bajo", I18n.T("Low"), "ENG-02: range 'Low' in Spanish"); Eq("Baja", I18n.Tc("alarm", "Low"), "ENG-02: alarm 'Low' in Spanish");
                Eq("Muy bajo", I18n.T("Very low"), "ENG-02: range 'Very low'"); Eq("Muy baja", I18n.Tc("alarm", "Very low"), "ENG-02: alarm 'Very low'");
                Eq("Alto", I18n.T("High"), "ENG-02: range 'High'"); Eq("Alta", I18n.Tc("alarm", "High"), "ENG-02: alarm 'High'");
                Eq("Muy alto", I18n.T("Very high"), "ENG-02: range 'Very high'"); Eq("Muy alta", I18n.Tc("alarm", "Very high"), "ENG-02: alarm 'Very high'");
                Eq("Tiempo", I18n.T("Time"), "ENG-02: 'Time' as a duration"); Eq("Hora", I18n.Tc("clock", "Time"), "ENG-02: 'Time' as a clock column");
                Eq("Sin conexión: ", I18n.T("Offline: "), "ENG-02: a label keeps the space before its value");
                Eq("Basso", Eng13In("it", () => I18n.T("Low")), "ENG-02: range 'Low' in Italian");
                Eq("Bassa", Eng13In("it", () => I18n.Tc("alarm", "Low")), "ENG-02: alarm 'Low' in Italian");
                I18n.Init("en");
                Eq("Low", I18n.Tc("alarm", "Low"), "ENG-02: in English a context changes nothing");
                Eq("Time", I18n.Tc("clock", "Time"), "ENG-02: in English 'Time' stays 'Time'");
                // fallbacks: a number a language lacks, a text never numbered, an unsupported language
                I18n.Init("de");
                Eq("a.m.", I18n.T("a.m."), "ENG-02: a number German never translated falls back to English (was Spanish 'a. m.')");
                Eq("A text that was never numbered", I18n.T("A text that was never numbered"), "ENG-02: an unnumbered text is shown in English");
                I18n.Init("xx");
                Ok(I18n.Supported(I18n.Lang) && I18n.Lang != "xx", "ENG-02: an unsupported language setting falls back to a supported one (" + I18n.Lang + ")");
                I18n.Init("");
                Eq(I18n.Detect(), I18n.Lang, "ENG-02: automatic language still follows Windows");
            }
            finally { I18nTestState.Restore(st); }
        }

        static string Eng13In(string lang, Func<string> f)
        {
            var st = I18nTestState.Capture();
            try { I18n.Init(lang); return f(); }
            finally { I18nTestState.Restore(st); }
        }

        /// <summary>C# string literals of a source file (comments and characters skipped): position and value.</summary>
        static List<KeyValuePair<int, string>> Eng13Literals(string s)
        {
            var r = new List<KeyValuePair<int, string>>();
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { int e = s.IndexOf('\n', i); if (e < 0) break; i = e; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*') { int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal); if (e < 0) break; i = e + 2; continue; }
                if (c == '\'') { i++; while (i < s.Length && s[i] != '\'') { if (s[i] == '\\') i++; i++; } i++; continue; }
                if (c == '"' || (c == '@' && i + 1 < s.Length && s[i + 1] == '"'))
                {
                    bool verbatim = c == '@';
                    int start = i;
                    i += verbatim ? 2 : 1;
                    var sb = new StringBuilder();
                    while (i < s.Length)
                    {
                        char d = s[i];
                        if (verbatim)
                        {
                            if (d == '"') { if (i + 1 < s.Length && s[i + 1] == '"') { sb.Append('"'); i += 2; continue; } break; }
                            sb.Append(d); i++; continue;
                        }
                        if (d == '\\' && i + 1 < s.Length)
                        {
                            char e = s[i + 1];
                            if (e == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 2, 4), 16)); i += 6; continue; }
                            sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e == '0' ? '\0' : e);
                            i += 2; continue;
                        }
                        if (d == '"' || d == '\n') break;
                        sb.Append(d); i++;
                    }
                    i++;
                    r.Add(new KeyValuePair<int, string>(start, sb.ToString()));
                    continue;
                }
                i++;
            }
            return r;
        }

        // Spanish texts that are only Spanish (their English differs), from the Spanish translation file
        static HashSet<string> Eng13SpanishOnly()
        {
            var en = I18n.Refs().ToDictionary(r => r.Id, r => r.English);
            var set = new HashSet<string>();
            foreach (var line in File.ReadAllLines(@"lang\es.txt", Encoding.UTF8))
            {
                int p = line.IndexOf('|'), id;
                if (p <= 0 || !int.TryParse(line.Substring(0, p), out id)) continue;
                string v = line.Substring(p + 1).Replace("\\n", "\n").Replace("\\\"", "\"").Replace("\\\\", "\\");
                string e;
                if (v.Length > 0 && en.TryGetValue(id, out e) && v != e) set.Add(v);
            }
            return set;
        }

        static void Test_Eng13_CallSitesUseEnglishKeys()
        {
            var refs = I18n.Refs();
            var plain = new HashSet<string>(refs.Where(r => r.Context == null).Select(r => r.English));
            var withContext = new HashSet<string>(refs.Where(r => r.Context != null).Select(r => r.Context + "|" + r.English));
            var spanish = Eng13SpanishOnly();
            var direct = new Regex(@"(?:I18n\.T|Msg\.T)\(\s*$");
            var ctxCall = new Regex(@"I18n\.Tc\(\s*""(\w+)"",\s*$");
            var usedContexts = new HashSet<string>();
            int calls = 0, ctxCalls = 0;
            var missing = new List<string>();
            var stale = new List<string>();
            foreach (var f in Directory.GetFiles("src", "*.cs").OrderBy(x => x))
            {
                string s = File.ReadAllText(f, Encoding.UTF8);
                foreach (var lit in Eng13Literals(s))
                {
                    string before = s.Substring(Math.Max(0, lit.Key - 80), Math.Min(80, lit.Key));
                    string where = Path.GetFileName(f) + ":" + (s.Take(lit.Key).Count(ch => ch == '\n') + 1);
                    var m = ctxCall.Match(before);
                    if (m.Success)
                    {
                        ctxCalls++;
                        usedContexts.Add(m.Groups[1].Value + "|" + lit.Value);
                        if (!withContext.Contains(m.Groups[1].Value + "|" + lit.Value)) missing.Add(where + " Tc(" + m.Groups[1].Value + ", \"" + lit.Value + "\")");
                    }
                    else if (direct.IsMatch(before))
                    {
                        calls++;
                        if (!plain.Contains(lit.Value)) missing.Add(where + " \"" + lit.Value + "\"");
                    }
                    // a Spanish text left in the code would show Spanish to everyone; only the saved theme ids may stay
                    if (spanish.Contains(lit.Value) && !(Path.GetFileName(f) == "Ui.cs" && Theme.PresetNames.Contains(lit.Value))
                        && !(Path.GetFileName(f) == "Pages.cs" && lit.Value == "Personalizado") && !(Path.GetFileName(f) == "Ui.cs" && lit.Value == "Personalizado"))
                        stale.Add(where + " \"" + lit.Value + "\"");
                }
            }
            Ok(calls > 1000, "ENG-03: the scan found the translation calls (" + calls + ")");
            Ok(missing.Count == 0, "ENG-03: every text the code translates is a key of keys.txt" + (missing.Count == 0 ? "" : ": " + string.Join("; ", missing.Take(15))));
            Ok(stale.Count == 0, "ENG-03: no Spanish lookup text is left in the code" + (stale.Count == 0 ? "" : ": " + string.Join("; ", stale.Take(15))));
            Eq(withContext.Count, usedContexts.Intersect(withContext).Count(), "ENG-02: every text with a context is asked for with that context (" + ctxCalls + " calls)");

            // texts handed to I18n.T later, from lists and constants: every one is a key
            var lists = new Dictionary<string, IEnumerable<string>> {
                { "MainForm.DayViewNames", (string[])typeof(MainForm).GetField("DayViewNames", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) },
                { "MainForm.DayViewInfo", (string[])typeof(MainForm).GetField("DayViewInfo", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) },
                { "notes", new[] { MainForm.CoverageNote, MainForm.DaysNote, MainForm.HoursNote, MainForm.EpisodeLengthNote, MainForm.AgpDaysNote,
                    Calc.AgpResult.FewDatesNote, Calc.AgpResult.OneNightNote, ExportDialog.StaleTextKey, ExportDialog.PrintFailKey,
                    ExportDialog.PrintPartialKey, ExportDialog.NoPrinterKey, ExportWarning.IncompleteKey, ExportWarning.UnverifiedKey,
                    ExportDoc.NameShortenKey, ExportDoc.NameHideKey } } };
            foreach (var l in lists)
                Ok(l.Value.All(plain.Contains), "ENG-03: " + l.Key + " are keys: " + string.Join("; ", l.Value.Where(v => !plain.Contains(v)).Take(5)));
            Eq("In range by day of the week", ((string[])lists["MainForm.DayViewNames"])[8], "ENG-03: report view 8 keeps its place and its new name (key 550)");
            Ok(refs.Any(r => r.Id == 550 && r.English == "In range by day of the week"), "ENG-03: key 550 is the weekday report's name");
            // alarm names: localized for the window, the stable type code everywhere else (settings, log)
            Eq("Muy baja", Eng13In("es", () => AlarmTypes.Name(AlarmTypes.VeryLow)), "ENG-03: the alarm name uses the alarm context");

            // no number is ever shown in place of a text: nothing outside I18n reads texts by number
            foreach (var f in Directory.GetFiles("src", "*.cs").Where(x => Path.GetFileName(x) != "I18n.cs"))
                Ok(!File.ReadAllText(f).Contains("I18n.Text("), "ENG-03: " + Path.GetFileName(f) + " never shows a text by its number");

            // the approved safety wording is the same text, word for word, in the code and in each file
            const string intended = "Supplementary informational display only. Not for diagnosis, treatment decisions, primary monitoring or emergency alerts.";
            Ok(File.ReadAllText(@"src\Pages.cs", Encoding.UTF8).Contains("I18n.T(\"" + intended + "\")"), "ENG-03: the About text asks for the approved English wording");
            Ok(File.ReadAllLines(@"lang\keys.txt", Encoding.UTF8).Contains("781|" + intended), "ENG-03: keys.txt 781 is the approved English wording");
            Ok(File.ReadAllLines(@"lang\es.txt", Encoding.UTF8).Contains("781|Solo es una pantalla informativa complementaria. No sirve para diagnosticar, decidir tratamientos, monitorizar la glucosa como sistema principal ni dar alertas de emergencia."),
                "ENG-03: es.txt 781 is the approved Spanish wording, unchanged");
        }

        static void Test_Eng13_OldSettingsStillLoad()
        {
            var st = I18nTestState.Capture();
            try
            {
                string de550 = File.ReadAllLines(@"lang\de.txt", Encoding.UTF8).First(l => l.StartsWith("550|")).Substring(4);
                foreach (var lang in new[] { "es", "", "de", "en" })
                {
                    // a settings file as versions up to 2.10.12 wrote it: Spanish theme id, the weekday report (view 8)
                    string json = "{\"UiLanguage\":\"" + lang + "\",\"UiTheme\":\"Océano\",\"DayReport\":8,\"Source\":\"demo\"}";
                    bool save;
                    var s = AppSettings.FromText(json, out save);
                    string w = "ENG-07 settings (language \"" + lang + "\"): ";
                    Ok(s != null, w + "loads");
                    if (s == null) continue;
                    Eq(lang, s.UiLanguage, w + "language kept");
                    Eq("Océano", s.UiTheme, w + "theme id kept as written");
                    Eq(8, s.DayReport, w + "report view kept");
                    I18n.Init(s.UiLanguage);
                    Ok(I18n.Supported(I18n.Lang), w + "a supported language is chosen (" + I18n.Lang + ")");
                    if (lang == "es") { Eq("En rango por día de la semana", MainForm.DayViewName(8), w + "the report shows its Spanish name"); Eq("Océano", Theme.ShownName(s.UiTheme), w + "theme shown in Spanish"); }
                    if (lang == "de") Eq(de550, MainForm.DayViewName(8), w + "the report shows its German name");
                    if (lang == "en") { Eq("In range by day of the week", MainForm.DayViewName(8), w + "the report shows its English name"); Eq("Ocean", Theme.ShownName(s.UiTheme), w + "theme shown in English"); }
                    var back = AppSettings.FromText(Json.Ser(s), out save);
                    Ok(back != null && back.UiTheme == "Océano" && back.DayReport == 8 && back.UiLanguage == lang, w + "written and read again unchanged");
                }
                I18n.Init("en");
                Eq("Custom", Theme.ShownName("Personalizado"), "ENG-07: a changed theme is shown as Custom");
                Eq("Unknown id", Theme.ShownName("Unknown id"), "ENG-07: an unknown theme id is shown as it is");
                Ok(Theme.PresetNames.All(id => I18n.Refs().Any(r => r.Context == null && r.English == Theme.TitleKey(id) && r.English != id)), "ENG-07: every theme id has an English title key");
            }
            finally { I18nTestState.Restore(st); }
        }

        static void Test_Eng13_RemainingSpanishInventory()
        {
            // Spanish here = a Spanish-only UI text of 12 or more characters, or a line with Spanish letters or marks
            var spanish = Eng13SpanishOnly().Where(t => t.Length >= 12).ToList();
            var marks = new Regex("[ñÑ¿¡áéíóúÁÉÍÓÚ]");
            var files = Directory.GetFiles("src", "*.cs").Concat(Directory.GetFiles("tests", "*.cs")).Concat(Directory.GetFiles(@"tests\interactive"))
                .Concat(Directory.GetFiles(@"tests\lab")).Concat(Directory.GetFiles(@"tests\upgrade")).Concat(Directory.GetFiles("tools"))
                .Concat(new[] { "build.bat", @"tests\run-tests.bat", @"tests\signing-script-tests.ps1" }).Concat(Directory.GetFiles(@".github\workflows"))
                .Where(f => Regex.IsMatch(f, @"\.(cs|ps1|bat|yml|md)$", RegexOptions.IgnoreCase)).Distinct().OrderBy(x => x).ToList();
            // where Spanish may remain, and why
            var rules = new List<Tuple<string, Regex, Regex>> {
                Tuple.Create("theme ids saved in settings (UiTheme): they keep their first, Spanish, spelling", new Regex(@"^src\\(Ui|Pages)\.cs$"), new Regex(@"PresetNames = \{|MechaName = |\{ ""[^""]+"", ""[^""]+"" \}|Personalizado")),
                Tuple.Create("language names written in their own language", new Regex(@"^src\\I18n\.cs$"), new Regex(@"new\[\] \{ ""\w+"", """)),
                Tuple.Create("tests: Spanish output checked on purpose, Spanish fixtures and synthetic names", new Regex(@"^tests\\"), new Regex(".")) };
            var byRule = rules.ToDictionary(r => r.Item1, r => new List<string>());
            var unexplained = new List<string>();
            foreach (var f in files)
            {
                var lines = File.ReadAllLines(f, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i];
                    if (!marks.IsMatch(l) && !spanish.Any(t => l.Contains(t))) continue;
                    var rule = rules.FirstOrDefault(r => r.Item2.IsMatch(f) && r.Item3.IsMatch(l));
                    string where = f + ":" + (i + 1) + "  " + l.Trim().Substring(0, Math.Min(110, l.Trim().Length));
                    if (rule != null) byRule[rule.Item1].Add(where); else unexplained.Add(where);
                }
            }
            Console.WriteLine("  NOTE remaining Spanish, by reason (lang\\es.txt, the Spanish translation, holds " + File.ReadAllLines(@"lang\es.txt").Length + " lines and is not listed):");
            foreach (var r in byRule)
            {
                Console.WriteLine("  NOTE   " + r.Value.Count + " lines: " + r.Key);
                foreach (var w in r.Value) Console.WriteLine("  NOTE     " + w);
            }
            Ok(unexplained.Count == 0, "ENG-01/04/05: no Spanish left in code, scripts or workflows without a reason" + (unexplained.Count == 0 ? "" : ": " + string.Join(" | ", unexplained.Take(10))));
            Ok(!File.Exists(@"lang\en.txt"), "ENG-02: there is no English translation file: English is the reference in keys.txt");
            Ok(File.ReadAllLines(@"lang\keys.txt", Encoding.UTF8).Where(l => l.Length > 0).All(l => Regex.IsMatch(l, @"^\d+(@[a-z]+)?\|")), "ENG-02: keys.txt lines are id|English or id@context|English");
        }
    }
}
