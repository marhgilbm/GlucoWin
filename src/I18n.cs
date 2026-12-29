using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace GlucoPC
{
    /// <summary>Translations. English is the reference language: the text written in the code is the English text, and it
    /// is also what is shown when a language has no translation for it.
    ///
    /// lang/keys.txt numbers every English text: "id|English". Where one English text needs different words in other
    /// languages (Spanish "Baja" for an alarm, "Bajo" for a range), the line carries a context: "id@context|English", and
    /// the code asks for it with Tc(context, English). lang/xx.txt holds "id|translation" for each other language, Spanish
    /// included. Embedded as resources GlucoPC.lang.*.txt by build.bat and tests\run-tests.bat.
    ///
    /// The numbers never change: a translation stays tied to its number when the English wording is edited.</summary>
    static class I18n
    {
        /// <summary>The language shown. English until Init chooses one.</summary>
        public static string Lang = "en";
        // Windows display language, read once before Init switches the thread culture to the chosen language
        static readonly string windowsLang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        // lookup key (English, or context + ContextMark + English) -> text in the chosen language; null while English is shown
        static Dictionary<string, string> map;

        /// <summary>Separates a context from the English text in a lookup key. A control character, so it never occurs in a text.</summary>
        internal const char ContextMark = '\u001f';

        /// <summary>code, native name</summary>
        public static readonly string[][] Languages = {
            new[] { "es", "Español" }, new[] { "en", "English" }, new[] { "pt", "Português" }, new[] { "fr", "Français" },
            new[] { "de", "Deutsch" }, new[] { "it", "Italiano" }, new[] { "nl", "Nederlands" }, new[] { "pl", "Polski" },
            new[] { "tr", "Türkçe" }, new[] { "ru", "Русский" }, new[] { "zh", "中文 (简体)" },
            new[] { "ja", "日本語" }, new[] { "fil", "Filipino" } };

        public static bool Supported(string code) { return Languages.Any(l => l[0] == code); }

        /// <summary>Language of Windows (falls back to English if not translated).</summary>
        public static string Detect()
        {
            string c = windowsLang;
            if (c == "ca" || c == "gl" || c == "eu") c = "es";
            if (c == "uk" || c == "be") c = "ru";
            if (c == "tl") c = "fil";
            return Supported(c) ? c : "en";
        }

        /// <summary>setting = "" (automatic) or a language code.</summary>
        public static void Init(string setting)
        {
            string code = string.IsNullOrEmpty(setting) || !Supported(setting) ? Detect() : setting;
            Lang = code;
            map = code == "en" ? null : Load(code);
            try
            {
                var ci = CultureInfo.CurrentCulture;
                // keep the user's regional formats if they match the language, else use the language's culture
                if (ci.TwoLetterISOLanguageName != code)
                {
                    var c2 = CultureInfo.CreateSpecificCulture(code == "zh" ? "zh-CN" : code);
                    Thread.CurrentThread.CurrentCulture = c2;
                    CultureInfo.DefaultThreadCurrentCulture = c2;
                }
                var ui = CultureInfo.CreateSpecificCulture(code == "zh" ? "zh-CN" : code);
                Thread.CurrentThread.CurrentUICulture = ui;
                CultureInfo.DefaultThreadCurrentUICulture = ui;
            }
            catch { }
        }

        static string Res(string name)
        {
            using (var s = typeof(I18n).Assembly.GetManifestResourceStream("GlucoPC.lang." + name + ".txt"))
            {
                if (s == null) return null;
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        static string Unescape(string s)
        {
            return s.Replace("\\n", "\n").Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        /// <summary>One numbered English text of keys.txt.</summary>
        internal struct Ref
        {
            public int Id;
            public string Context;  // null for most texts
            public string English;
            public string Key { get { return LookupKey(Context, English); } }
        }

        static string LookupKey(string context, string english) { return context == null ? english : context + ContextMark + english; }

        static readonly object refsLock = new object();
        static List<Ref> refs;

        /// <summary>keys.txt, read once.</summary>
        internal static List<Ref> Refs()
        {
            lock (refsLock)
            {
                if (refs != null) return refs;
                var list = new List<Ref>();
                foreach (var line in (Res("keys") ?? "").Split('\n'))
                {
                    int p = line.IndexOf('|');
                    if (p <= 0) continue;
                    string head = line.Substring(0, p), ctx = null;
                    int at = head.IndexOf('@');
                    if (at > 0) { ctx = head.Substring(at + 1); head = head.Substring(0, at); }
                    int n;
                    if (int.TryParse(head, NumberStyles.None, CultureInfo.InvariantCulture, out n))
                        list.Add(new Ref { Id = n, Context = ctx, English = Unescape(line.Substring(p + 1).TrimEnd('\r')) });
                }
                return refs = list;
            }
        }

        /// <summary>Texts of keys.txt whose lookup key is shared by numbers translated differently in a language, as
        /// "language: id, id": the lookup cannot know which one is meant, so it shows the English text instead of picking
        /// one. Expected empty (the tests check it); filled by Load.</summary>
        internal static readonly List<string> Conflicts = new List<string>();

        /// <summary>The translations of one language, by lookup key.</summary>
        static Dictionary<string, string> Load(string code)
        {
            var d = new Dictionary<string, string>();
            try
            {
                string tr = Res(code);
                if (tr == null) return d;
                var byId = new Dictionary<int, string>();
                foreach (var line in tr.Split('\n'))
                {
                    int p = line.IndexOf('|');
                    int n;
                    if (p > 0 && int.TryParse(line.Substring(0, p), NumberStyles.None, CultureInfo.InvariantCulture, out n))
                    {
                        string v = Unescape(line.Substring(p + 1).TrimEnd('\r'));
                        if (v.Length > 0) byId[n] = v;  // an empty translation counts as missing: English is shown
                    }
                }
                // the same English text may be numbered more than once (written twice over the years); that is fine while
                // every number has the same translation. Where they differ, neither is chosen: the text stays English.
                var owner = new Dictionary<string, int>();
                var clash = new HashSet<string>();
                foreach (var r in Refs())
                {
                    string v;
                    if (!byId.TryGetValue(r.Id, out v)) continue;
                    string key = r.Key, have;
                    if (d.TryGetValue(key, out have))
                    {
                        if (have != v && clash.Add(key))
                        {
                            string c = code + ": " + owner[key] + ", " + r.Id;
                            lock (Conflicts) Conflicts.Add(c);
                            Log.E("Language " + c + ": the same English text has different translations; it is shown in English");
                        }
                        continue;
                    }
                    d[key] = v;
                    owner[key] = r.Id;
                }
                foreach (var key in clash) d.Remove(key);
            }
            catch (Exception ex) { Log.E("Language " + code + ": " + Msg.LogMessage(ex)); }
            return d;
        }

        /// <summary>The text shown for an English text in the chosen language.</summary>
        public static string T(string english) { return Lookup(null, english); }

        /// <summary>For an English text that keys.txt numbers with a context ("id@context|English"), because other
        /// languages need different words for it there.</summary>
        public static string Tc(string context, string english) { return Lookup(context, english); }

        public static string T(string english, params object[] args) { return Format(T(english), english, args); }

        public static string Tc(string context, string english, params object[] args) { return Format(Tc(context, english), english, args); }

        static string Format(string shown, string english, object[] args)
        {
            try { return string.Format(shown, args); }
            catch { return string.Format(english, args); }  // a broken translation: the English wording
        }

        static string Lookup(string context, string english)
        {
            var m = map;
            if (m == null || english == null) return english;
            string v;
            if (!m.TryGetValue(LookupKey(context, english), out v)) return english;
            // a text that ends in a space (a label followed by a value) keeps it: the translation files lose
            // trailing spaces, which glued the value to the label ("Invalid file:invalid values")
            if (english.Length > 0 && english[english.Length - 1] == ' ' && v.Length > 0 && !char.IsWhiteSpace(v[v.Length - 1])) v += " ";
            return v;
        }

        /// <summary>The text shown for a number of keys.txt in the chosen language (for tests and checks of the files).</summary>
        internal static string Text(int id)
        {
            foreach (var r in Refs()) if (r.Id == id) return Lookup(r.Context, r.English);
            return null;
        }
    }
}
