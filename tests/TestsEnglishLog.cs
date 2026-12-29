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
            string before = I18n.Lang;
            try
            {
                I18n.Init("en");
                string en = I18n.T("Dexcom: respuesta no válida.") + " " + I18n.T("Próximo intento en {0} min.", 5);
                string enNet = I18n.T("Error HTTP ") + 503 + I18n.T(" (respuesta no válida)");
                string enPick = I18n.T("Elige el paciente de esta persona en Personas (Buscar): su cuenta se copió de la persona principal.");
                Ok(en.StartsWith("Dexcom") && !en.Contains("válida"), "the English texts exist: " + en);
                foreach (var lang in new[] { "es", "de", "fil", "fr", "it", "ja", "nl", "pl", "pt", "ru", "tr", "zh", "en" })
                {
                    I18n.Init(lang);
                    string shown = I18n.T("Dexcom: respuesta no válida.") + " " + I18n.T("Próximo intento en {0} min.", 5);
                    Eq(en, I18n.English(shown), lang + ": a composed error is logged in English");
                    Eq(enNet, I18n.English(I18n.T("Error HTTP ") + 503 + I18n.T(" (respuesta no válida)")), lang + ": a network error, built as the app builds it");
                    Eq(enPick, I18n.English(I18n.T("Elige el paciente de esta persona en Personas (Buscar): su cuenta se copió de la persona principal.")), lang + ": a whole message");
                    Eq("Medtrum: server says no", I18n.English("Medtrum: server says no"), lang + ": text from the server is kept as it is");
                    Eq("", I18n.English(""), lang + ": empty stays empty");
                    Ok(I18n.English(null) == null, lang + ": null stays null");
                }
            }
            finally { I18n.Init(before); }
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
