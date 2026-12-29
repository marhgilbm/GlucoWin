using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace GlucoPC
{
    /// <summary>Translations. Spanish text is the key; other languages are embedded resources
    /// (lang/keys.txt = numbered Spanish keys, lang/xx.txt = "number|translation").</summary>
    static class I18n
    {
        public static string Lang = "es";
        // Windows display language, read once before Init switches the thread culture to the chosen language
        static readonly string windowsLang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        static Dictionary<string, string> map;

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
            map = null;
            if (code != "es") map = Load(code);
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

        static Dictionary<string, string> Load(string code)
        {
            var d = new Dictionary<string, string>();
            try
            {
                string keys = Res("keys"), tr = Res(code);
                if (keys == null || tr == null) return d;
                var k = new Dictionary<int, string>();
                foreach (var line in keys.Split('\n'))
                {
                    int p = line.IndexOf('|');
                    int n;
                    if (p > 0 && int.TryParse(line.Substring(0, p), out n)) k[n] = Unescape(line.Substring(p + 1).TrimEnd('\r'));
                }
                foreach (var line in tr.Split('\n'))
                {
                    int p = line.IndexOf('|');
                    int n;
                    string key;
                    if (p > 0 && int.TryParse(line.Substring(0, p), out n) && k.TryGetValue(n, out key))
                    {
                        string v = Unescape(line.Substring(p + 1).TrimEnd('\r'));
                        if (v.Length > 0) d[key] = v;
                    }
                }
            }
            catch (Exception ex) { Log.E("Language " + code + ": " + ex.Message); }
            return d;
        }

        public static string T(string es)
        {
            if (map == null || es == null) return es;
            string v;
            if (!map.TryGetValue(es, out v)) return es;
            // a text that ends in a space (a label followed by a value) keeps it: the translation files lose
            // trailing spaces, which glued the value to the label ("Invalid file:invalid values")
            if (es.Length > 0 && es[es.Length - 1] == ' ' && v.Length > 0 && !char.IsWhiteSpace(v[v.Length - 1])) v += " ";
            return v;
        }

        static readonly object revLock = new object();
        static string revLang;
        static Dictionary<string, string> enMap;
        static System.Text.RegularExpressions.Regex revRx;
        static List<string> revEnglish;
        static List<bool[]> revSpaces;
        static readonly System.Text.RegularExpressions.Regex placeholder = new System.Text.RegularExpressions.Regex(@"\{(\d+)(?:[,:][^}]*)?\}");

        /// <summary>The English version of a text shown in the chosen language, for log.txt (owner decision 2026-12-28: the log is in
        /// English). Translated pieces are swapped for their English text, longest first, so a composed message ("invalid response" +
        /// "next attempt in 5 min") comes out whole; anything else (text from a server, numbers) is kept as it is.</summary>
        public static string English(string shown)
        {
            if (string.IsNullOrEmpty(shown) || Lang == "en") return shown;
            try
            {
                System.Text.RegularExpressions.Regex rx; List<string> english; List<bool[]> spaces;
                lock (revLock)
                {
                    if (revLang != Lang) BuildEnglish();
                    rx = revRx; english = revEnglish; spaces = revSpaces;
                }
                if (rx == null) return shown;
                return rx.Replace(shown, m =>
                {
                    for (int i = 0; i < english.Count; i++)
                    {
                        if (!m.Groups["k" + i].Success) continue;
                        string en = placeholder.Replace(english[i], p =>
                        {
                            var g = m.Groups["k" + i + "a" + p.Groups[1].Value];
                            return g.Success ? g.Value : p.Value;
                        });
                        // the spaces the Spanish text has around this piece, which some translations (Japanese, Chinese) leave out
                        int end = m.Index + m.Length;
                        if (spaces[i][0] && m.Index > 0 && !char.IsWhiteSpace(shown[m.Index - 1])) en = " " + en;
                        if (spaces[i][1] && end < shown.Length && !char.IsWhiteSpace(shown[end])) en += " ";
                        return en;
                    }
                    return m.Value;
                });
            }
            catch { return shown; }
        }

        static void BuildEnglish()
        {
            if (enMap == null) enMap = Load("en");
            var shownMap = Lang == "es" ? null : map;
            var entries = new List<string[]>();
            foreach (var kv in enMap)
            {
                string shown;
                if (shownMap == null) shown = kv.Key;
                else if (!shownMap.TryGetValue(kv.Key, out shown)) continue;
                shown = shown.Trim();
                string en = kv.Value.Trim();
                if (shown.Length < 4 || shown == en || shown.Contains("{{") || en.Contains("{{")) continue;
                entries.Add(new[] { shown, en, kv.Key });
            }
            entries = entries.GroupBy(x => x[0]).Select(g => g.First()).OrderByDescending(x => x[0].Length).ThenBy(x => x[0], StringComparer.Ordinal).ToList();
            var sb = new StringBuilder();
            revEnglish = new List<string>();
            revSpaces = new List<bool[]>();
            for (int i = 0; i < entries.Count; i++)
            {
                string s = entries[i][0];
                var pat = new StringBuilder();
                int at = 0;
                foreach (System.Text.RegularExpressions.Match p in placeholder.Matches(s))
                {
                    pat.Append(System.Text.RegularExpressions.Regex.Escape(s.Substring(at, p.Index - at)));
                    bool last = p.Index + p.Length == s.Length;
                    pat.Append("(?<k" + i + "a" + p.Groups[1].Value + ">" + (last ? @"\S+" : @"[^\n]+?") + ")");
                    at = p.Index + p.Length;
                }
                pat.Append(System.Text.RegularExpressions.Regex.Escape(s.Substring(at)));
                // a piece that starts or ends with a Latin, Greek or Cyrillic letter matches whole words only
                string pre = s[0] < 0x2E80 && char.IsLetterOrDigit(s[0]) ? @"(?<!\w)" : "";
                string post = s[s.Length - 1] < 0x2E80 && char.IsLetterOrDigit(s[s.Length - 1]) ? @"(?!\w)" : "";
                if (sb.Length > 0) sb.Append('|');
                sb.Append("(?<k" + i + ">" + pre + pat + post + ")");
                revEnglish.Add(entries[i][1]);
                string key = entries[i][2];
                revSpaces.Add(new[] { key.Length > 0 && char.IsWhiteSpace(key[0]), key.Length > 0 && char.IsWhiteSpace(key[key.Length - 1]) });
            }
            revRx = entries.Count == 0 ? null : new System.Text.RegularExpressions.Regex(sb.ToString(), System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            revLang = Lang;
        }

        public static string T(string es, params object[] args)
        {
            try { return string.Format(T(es), args); }
            catch { return string.Format(es, args); }
        }
    }
}
