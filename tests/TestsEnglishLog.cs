// log.txt is written in English whatever language GlucoWin is shown in (owner decision 2026-12-28).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        static void Test_EnglishLog_SourceErrorsInEnglish()
        {
            // LOG-01: the English line is made with the translated one from the same template and values (Msg), in every
            // language; nothing translated is turned back into English
            var before = I18nTestState.Capture();
            try
            {
                const string en = "Dexcom: invalid response. Next attempt in 5 min.";
                const string enNet = "HTTP error 503 (invalid response)";
                const string enPick = "Choose this person's patient in People (Search): their account was copied from the main person.";
                foreach (var lang in I18n.Languages.Select(l => l[0]))
                {
                    I18n.Init(lang);
                    var composed = Msg.T("Dexcom: invalid response.") + Msg.Plain(" ") + Msg.T("Next attempt in {0} min.", 5);
                    Eq(en, composed.English, lang + ": a composed error is logged in English");
                    Eq(I18n.T("Dexcom: invalid response.") + " " + I18n.T("Next attempt in {0} min.", 5), composed.Shown, lang + ": and shown in its language");
                    var net = Msg.T("HTTP error ") + Msg.Plain("503") + Msg.T(" (invalid response)");
                    Eq(enNet, net.English, lang + ": a network error, built as the app builds it");
                    Eq(enPick, Msg.T("Choose this person's patient in People (Search): their account was copied from the main person.").English, lang + ": a whole message");
                    Eq("Medtrum: server says no", (Msg.Plain("Medtrum: ") + Msg.External("server says no")).English, lang + ": text from the server is kept as it is");
                    Ok(Msg.None.IsEmpty && Msg.None.English == "" && Msg.None.Shown == "", lang + ": no message is empty");
                }
            }
            finally { I18nTestState.Restore(before); }
        }

        static readonly Regex SpanishWord = new Regex(@"[áéíóúñ¿¡]|\b(de|del|el|la|los|las|se|sin|una|por|para|con|lecturas|historial|nuevo|nueva|fuente|aviso|copia|borrado)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static void Test_EnglishLog_MessagesInTheCodeAreEnglish()
        {
            var call = new Regex(@"\b(Log\.[IE]|Diag)\(");
            var literal = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
            int calls = 0;
            var bad = new List<string>();
            foreach (var f in Directory.GetFiles("src", "*.cs"))
            {
                string text = File.ReadAllText(f);
                foreach (Match m in call.Matches(text))
                {
                    if (m.Groups[1].Value == "Diag" && text.Substring(Math.Max(0, m.Index - 5), 5).Contains("void")) continue; // the definition
                    int end = text.IndexOf(';', m.Index);
                    string stmt = text.Substring(m.Index, (end < 0 ? text.Length : end) - m.Index);
                    calls++;
                    string where = Path.GetFileName(f) + ":" + (text.Substring(0, m.Index).Count(c => c == '\n') + 1);
                    if (stmt.Contains("I18n.T(")) bad.Add(where + " logs a translated text");
                    if (stmt.Contains("AlarmTypes.Name(")) bad.Add(where + " logs a translated alarm name");
                    foreach (Match l in literal.Matches(stmt))
                        if (SpanishWord.IsMatch(l.Groups[1].Value)) bad.Add(where + ": \"" + l.Groups[1].Value + "\"");
                }
            }
            Ok(calls > 150, "the log calls were found (" + calls + ")");
            Ok(bad.Count == 0, "every log message is English" + (bad.Count > 0 ? ":\n    " + string.Join("\n    ", bad) : ""));
        }
    }
}
