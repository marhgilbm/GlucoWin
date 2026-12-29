// LOG-01..04 (v2.10.13): a failed poll writes an English line to log.txt, made together with the translated message from
// the same template and values, and text from a server is never changed before the secret mask runs. These tests go through
// the real engine poll, the real provider response checks (LibreLinkUp, Dexcom) and the real log writer, with synthetic
// server answers and synthetic secrets only.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        /// <summary>The real LibreLinkUp source, with its own response check fed a synthetic answer instead of the network.</summary>
        sealed class Eng13Libre : LibreSource
        {
            public Func<HttpResult> Answer;
            public Func<Reading> Success;
            public override Reading Fetch(AppSettings s, DataStore st)
            {
                Error = Msg.None; // as the real Fetch: every attempt starts without a reason
                if (Success != null) { var r = Success(); if (r != null) return r; }
                typeof(LibreSource).GetMethod("Check", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(this, new object[] { s, Answer(), null });
                return null;
            }
        }

        /// <summary>The real Dexcom source, with its own error reading (DexErr) fed a synthetic answer.</summary>
        sealed class Eng13Dexcom : DexcomSource
        {
            public Func<HttpResult> Answer;
            public Func<Reading> Success;
            public override Reading Fetch(AppSettings s, DataStore st)
            {
                Error = Msg.None;
                if (Success != null) { var r = Success(); if (r != null) return r; }
                Error = (Msg)typeof(DexcomSource).GetMethod("DexErr", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(this, new object[] { Answer() });
                return null;
            }
        }

        static HttpResult Eng13LibreAnswer(int status, string serverMessage)
        {
            return new HttpResult { Code = 200, Body = Json.Ser(new Dictionary<string, object> { { "status", status }, { "error", new Dictionary<string, object> { { "message", serverMessage } } } }) };
        }

        static HttpResult Eng13DexAnswer(string serverMessage)
        {
            return new HttpResult { Code = 500, Body = Json.Ser(new Dictionary<string, object> { { "Code", "SessionNotValid" }, { "Message", serverMessage } }) };
        }

        static Engine Eng13Engine(string id, string tag, Source src)
        {
            var s = new AppSettings { MainHistoryId = id, Source = "demo" };
            s.EnsureDefaults();
            s.MainHistoryId = id;
            s.SaveHook = () => { };
            var e = new Engine(s, "history_" + id + ".csv", tag);
            e.SourceFactory = () => src;
            return e;
        }

        static long Eng13LogSize() { return File.Exists(Log.LogFile) ? new FileInfo(Log.LogFile).Length : 0; }

        /// <summary>What the log got since the given size.</summary>
        static string Eng13LogSince(long at)
        {
            try
            {
                using (var fs = new FileStream(Log.LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Length < at) at = 0; // the log was rotated
                    fs.Seek(at, SeekOrigin.Begin);
                    return new StreamReader(fs, Encoding.UTF8).ReadToEnd();
                }
            }
            catch (FileNotFoundException) { return ""; }
        }

        /// <summary>Runs body with the given language and secret list, and puts both (and the clock) back afterwards, even
        /// when an assertion inside throws.</summary>
        static void Eng13With(string lang, string[] secrets, Action body)
        {
            string before = I18n.Lang;
            var oldSecrets = Log.Secrets;
            var culture = Thread.CurrentThread.CurrentUICulture;
            try
            {
                I18n.Init(lang);
                Log.Secrets = () => secrets;
                body();
            }
            finally
            {
                Log.Secrets = oldSecrets;
                I18n.Init(before);
                Thread.CurrentThread.CurrentUICulture = culture;
                Gl.Clock = null;
            }
        }

        static void Test_Eng13_SecretsRemainRedacted()
        {
            const string secret = "Datos-4417-Guardar";      // the case Codex reproduced: Spanish words a translator would change
            const string person = "Anabelle Quintero-Sol";
            const string token = "tok-SENTINEL-778899";
            const string password = "Pa ss/Word+1";           // reaches the log URL-encoded
            const string label = "Sin conexión 5521";         // starts like a translated label ("Sin conexión: ")
            var secrets = new[] { secret, person, token, password, label };
            Eng13With("es", secrets, () =>
            {
                var cases = new List<string[]> {
                    new[] { "exact Codex case", secret },
                    new[] { "name and token", "user " + person + " token " + token + " expired" },
                    new[] { "encoded credential", "bad credential pw=" + Uri.EscapeDataString(password) },
                    new[] { "secret that looks like a label", label + " rechazado" },
                    new[] { "secret ending exactly at the 300-character limit", new string('x', Msg.MaxExternalInLog - secret.Length) + secret },
                };
                foreach (var c in cases)
                {
                    var src = new Eng13Libre { Answer = () => Eng13LibreAnswer(9, c[1]) };
                    var e = Eng13Engine("eng13sec", "P1", src);
                    long at = Eng13LogSize();
                    e.Poll();
                    string log = Eng13LogSince(at);
                    string w = "LOG-01 " + c[0] + ": ";
                    Ok(log.Contains("[P1] Source LibreLinkUp: LibreLinkUp error 9: "), w + "a useful English diagnostic is written: " + log.Trim());
                    Ok(log.Contains("***"), w + "the secret is masked, not dropped silently");
                    foreach (var bad in new[] { secret, "Data-4417-Guardar", "4417", "Guardar", person, "Quintero", "Anabelle", token, "SENTINEL", "778899",
                                                password, "Word+1", Uri.EscapeDataString(password), "Word%2B1", label, "5521" })
                        Ok(!log.Contains(bad), w + "no \"" + bad + "\" in the log");
                    Ok(e.LastError.Contains(I18n.T("LibreLinkUp error ").Trim()), w + "the window still shows the provider's error");
                    H6Gone("eng13sec");
                }

                // over the limit: the whole server text is left out, never cut (a cut could keep part of a secret)
                string longText = new string('x', 290) + secret;
                var src2 = new Eng13Libre { Answer = () => Eng13LibreAnswer(9, longText) };
                var e2 = Eng13Engine("eng13sec", "P1", src2);
                long at2 = Eng13LogSize();
                e2.Poll();
                string log2 = Eng13LogSince(at2);
                Ok(log2.Contains("LibreLinkUp error 9: [" + longText.Length + " characters of external text not logged]"), "LOG-01 over the limit: replaced by a note: " + log2.Trim());
                Ok(!log2.Contains("Guardar") && !log2.Contains("4417") && !log2.Contains("Datos") && !log2.Contains("xxxxxxxxxx"), "LOG-01 over the limit: no fragment of it");
                H6Gone("eng13sec");
            });
        }

        static void Test_Eng13_ServerMessagesPreserved()
        {
            Eng13With("es", new string[0], () =>
            {
                // words that are also GlucoWin labels, braces that look like a template, Unicode, punctuation and line breaks
                string text = "Sin datos nuevos. Tiempo {0} {1:N} {{x}} – ñ 日本 \"quoted\";\nsecond line\u2028third";
                var src = new Eng13Libre { Answer = () => Eng13LibreAnswer(7, text) };
                var e = Eng13Engine("eng13srv", "P1", src);
                long at = Eng13LogSize();
                e.Poll();
                string log = Eng13LogSince(at);
                string expected = "LibreLinkUp error 7: " + Log.OneLine(text);
                Ok(log.Contains(expected), "LOG-03 server text: kept literally in the log, only made one line: " + log.Trim());
                Ok(!log.Contains("No new data") && !log.Contains("Time "), "LOG-03 server text: words matching GlucoWin labels are not translated");
                Ok(log.Split('\n').Count(l => l.Trim().Length > 0) == 1, "LOG-03 server text: its line breaks add no log lines");
                Ok(e.LastError.EndsWith(text), "LOG-03 server text: the window shows it exactly as received");
                H6Gone("eng13srv");

                // Dexcom's message, the same way
                var dex = new Eng13Dexcom { Answer = () => Eng13DexAnswer("Cuenta {0} – Contraseña") };
                var e2 = Eng13Engine("eng13srv", "P2", dex);
                long at2 = Eng13LogSize();
                e2.Poll();
                string log2 = Eng13LogSince(at2);
                Ok(log2.Contains("[P2] Source Dexcom Share: Dexcom: Cuenta {0} – Contraseña"), "LOG-03 Dexcom text kept literally: " + log2.Trim());
                H6Gone("eng13srv");
            });
        }

        static void Test_Eng13_BoundedWork()
        {
            // structure: no reverse translator is left (no catalog-wide expression, no generated groups, no reverse cache)
            var i18nFields = typeof(I18n).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Ok(!i18nFields.Any(f => typeof(Regex).IsAssignableFrom(f.FieldType)), "LOG-02: I18n holds no regular expression");
            Ok(typeof(I18n).GetMethod("English", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(string) }, null) == null,
                "LOG-02: the reverse translator I18n.English is gone");
            Ok(!typeof(Msg).GetFields(BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Any(f => typeof(Regex).IsAssignableFrom(f.FieldType)),
                "LOG-02: Msg holds no regular expression");

            Eng13With("es", new string[0], () =>
            {
                foreach (int size in new[] { 12, Msg.MaxExternalInLog, Msg.MaxExternalInLog + 1, 960, 200000 })
                {
                    string text = string.Concat(Enumerable.Repeat("Datos Guardar ", size / 14 + 1)).Substring(0, size);
                    var src = new Eng13Libre { Answer = () => Eng13LibreAnswer(9, text) };
                    var e = Eng13Engine("eng13big", "P1", src);
                    long at = Eng13LogSize();
                    e.Poll();
                    string log = Eng13LogSince(at).Trim();
                    // one line, and its length is bounded by the limit for server text plus GlucoWin's own short sentence
                    Ok(log.Split('\n').Length == 1 && log.Length < Msg.MaxExternalInLog + 200, "LOG-02 " + size + " characters: one bounded log line (" + log.Length + ")");
                    if (size <= Msg.MaxExternalInLog) Ok(log.EndsWith(text.TrimEnd()), "LOG-02 " + size + " characters: short text kept whole");
                    else Ok(log.EndsWith("[" + size + " characters of external text not logged]"), "LOG-02 " + size + " characters: long text left out whole");
                    H6Gone("eng13big");
                }
            });
            // the English twin is made from the template, whatever the length of a value put into it
            var m = Msg.T("Próximo intento en {0} min.", new string('9', 100000));
            Ok(m.English.StartsWith("Next attempt in 999") && m.English.EndsWith(" min."), "LOG-02: a value is put into the English template once, not translated");
        }

        static void Test_Eng13_LocalizedUIEnglishDiagnostic()
        {
            foreach (var lang in I18n.Languages.Select(l => l[0]))
            {
                Eng13With(lang, new string[0], () =>
                {
                    var culture = Thread.CurrentThread.CurrentUICulture.Name;
                    // a rate-limited answer: the provider's status message plus the engine's retry time
                    var src = new Eng13Libre { Answer = () => new HttpResult { Code = 429, Body = "" } };
                    var e = Eng13Engine("eng13loc", "P1", src);
                    long at = Eng13LogSize();
                    e.Poll();
                    string log = Eng13LogSince(at);
                    string shownStatus = I18n.T("Sin conexión: "), shownBusy = I18n.T("Demasiadas solicitudes (HTTP 429). Espera unos minutos o aumenta el intervalo.");
                    string shownRetry = I18n.T("Próximo intento en {0} min.", 15);
                    Ok(log.Contains("[P1] Source LibreLinkUp: Too many requests (HTTP 429). Wait a few minutes or increase the interval. Next attempt in 15 min."),
                        "LOG-04 " + lang + ": the log is English: " + log.Trim());
                    Eq(shownBusy + " " + shownRetry, e.LastError, "LOG-04 " + lang + ": the window shows the message in its language");
                    if (lang != "en") Ok(e.LastError != "Too many requests (HTTP 429). Wait a few minutes or increase the interval. Next attempt in 15 min.", "LOG-04 " + lang + ": the window is not forced to English");
                    Eq(culture, Thread.CurrentThread.CurrentUICulture.Name, "LOG-04 " + lang + ": the UI culture is not changed to make the English line");
                    Eq(lang, I18n.Lang, "LOG-04 " + lang + ": the language is not switched");
                    H6Gone("eng13loc");

                    // a network failure from Windows: GlucoWin's own words in English, Windows' text kept as it is
                    var net = new Eng13Libre { Answer = () => new HttpResult { Code = -1, Error = Msg.External("Windows says: Host unknown") } };
                    var e2 = Eng13Engine("eng13loc", "P1", net);
                    long at2 = Eng13LogSize();
                    e2.Poll();
                    string log2 = Eng13LogSince(at2);
                    Ok(log2.Contains("Source LibreLinkUp: Offline: Windows says: Host unknown"), "LOG-04 " + lang + ": composed status in English: " + log2.Trim());
                    Ok(e2.LastError.StartsWith(shownStatus.TrimEnd()), "LOG-04 " + lang + ": composed status shown in its language");
                    H6Gone("eng13loc");

                    // an alarm: its name is shown translated, the log names its stable type code
                    var s = new AppSettings(); s.EnsureDefaults(); s.AlarmsEnabled = true; s.InactiveEnabled = false;
                    var am = new AlarmManager(s);
                    string fired = null;
                    am.Fired += (t, r) => fired = t;
                    long at3 = Eng13LogSize();
                    am.Check(new Reading { Time = Gl.Now() - 30000, Mgdl = 40, Rate = 0, Source = "eng13" });
                    string log3 = Eng13LogSince(at3);
                    Eq(AlarmTypes.VeryLow, fired, "LOG-04 " + lang + ": a very low reading fires the very low alarm");
                    Ok(log3.Contains("Alarm: " + AlarmTypes.VeryLow), "LOG-04 " + lang + ": the log names the alarm by its code: " + log3.Trim());
                    Ok(!string.IsNullOrEmpty(AlarmTypes.Name(AlarmTypes.VeryLow)) && (lang == "en" || AlarmTypes.Name(AlarmTypes.VeryLow) != "Very low"),
                        "LOG-04 " + lang + ": the alarm's name is shown in the chosen language (" + AlarmTypes.Name(AlarmTypes.VeryLow) + ")");
                });
            }
        }

        static void Test_Eng13_ConcurrentFailures()
        {
            Eng13With("de", new[] { "Owner-A-Secret", "Owner-B-Secret" }, () =>
            {
                long t0 = Gl.Now();
                int callsA = 0, callsB = 0;
                // person A: LibreLinkUp, alternating failure and success; person B: Dexcom, failing with its own text
                var a = new Eng13Libre
                {
                    Answer = () => Eng13LibreAnswer(9, "alpha Owner-A-Secret"),
                    Success = () => Interlocked.Increment(ref callsA) % 3 == 0 ? new Reading { Time = Gl.Now() - 60000, Mgdl = 120, Source = "eng13" } : null
                };
                var b = new Eng13Dexcom
                {
                    Answer = () => Eng13DexAnswer("bravo Owner-B-Secret"),
                    Success = () => Interlocked.Increment(ref callsB) % 4 == 0 ? new Reading { Time = Gl.Now() - 60000, Mgdl = 140, Source = "eng13" } : null
                };
                var ea = Eng13Engine("eng13cA", "A1", a);
                var eb = Eng13Engine("eng13cB", "B2", b);
                long at = Eng13LogSize();
                var culture = Thread.CurrentThread.CurrentUICulture.Name;
                var errors = new List<string>();
                var ta = new Thread(() => { try { for (int i = 0; i < 12; i++) ea.Poll(); } catch (Exception x) { lock (errors) errors.Add(x.ToString()); } });
                var tb = new Thread(() => { try { for (int i = 0; i < 12; i++) eb.Poll(); } catch (Exception x) { lock (errors) errors.Add(x.ToString()); } });
                ta.Start(); tb.Start(); ta.Join(); tb.Join();
                Ok(errors.Count == 0, "LOG-04 concurrent: no poll crashed " + string.Join(" ", errors));
                var lines = Eng13LogSince(at).Split('\n').Select(l => l.Trim()).Where(l => l.Contains("Source ")).ToList();
                var la = lines.Where(l => l.Contains("[A1]")).ToList();
                var lb = lines.Where(l => l.Contains("[B2]")).ToList();
                Ok(la.Count >= 6 && lb.Count >= 6, "LOG-04 concurrent: both people logged their failures (" + la.Count + ", " + lb.Count + ")");
                Ok(la.All(l => l.Contains("Source LibreLinkUp: LibreLinkUp error 9: alpha ***") && !l.Contains("bravo") && !l.Contains("Dexcom")),
                    "LOG-04 concurrent: person A's lines have only A's source and text");
                Ok(lb.All(l => l.Contains("Source Dexcom Share: Dexcom: bravo ***") && !l.Contains("alpha") && !l.Contains("LibreLinkUp")),
                    "LOG-04 concurrent: person B's lines have only B's source and text");
                Ok(lines.All(l => l.Contains("[A1]") || l.Contains("[B2]")), "LOG-04 concurrent: every line names its person");
                Ok(!lines.Any(l => l.Contains("Next attempt")), "LOG-04 concurrent: no retry suffix where no retry was set");
                Ok(!lines.Any(l => l.Contains("Owner-A-Secret") || l.Contains("Owner-B-Secret")), "LOG-04 concurrent: both owners' secrets masked");
                Eq(culture, Thread.CurrentThread.CurrentUICulture.Name, "LOG-04 concurrent: the UI culture is unchanged");
                Eq("de", I18n.Lang, "LOG-04 concurrent: the language is unchanged");
                // after a success the reason is cleared: a later success leaves no stale error behind
                a.Success = () => new Reading { Time = Gl.Now() - 30000, Mgdl = 110, Source = "eng13" };
                ea.Poll();
                Eq("", ea.LastError, "LOG-04 concurrent: no stale error after a success");
                H6Gone("eng13cA", "eng13cB");
            });
        }
    }
}
