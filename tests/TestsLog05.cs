// LOG-05: Msg.LogDetail builds an exception's log entry from safe parts (type, checked message, stack frames), never from
// ex.ToString(), so no message, nested ones included, gets past the 300-character rule for outside text.
// Synthetic values only.

using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Log05Thrower(string message) { throw new InvalidOperationException(message); }

        static Exception Log05Caught(string message)
        {
            try { Log05Thrower(message); } catch (Exception ex) { return ex; }
            return null;
        }

        static int Log05Count(string text, string part) { return Regex.Matches(text, Regex.Escape(part)).Count; }

        sealed class Log05Weird { public override string ToString() { throw new InvalidOperationException("ToString failed"); } }
        sealed class Log05Sentinel { public override string ToString() { return "SENTINEL_TOSTRING_5512"; } }
        sealed class Log05BadMessage : Exception { public override string Message { get { throw new InvalidOperationException("no message"); } } }

        static void Test_LOG05_DetailMessagesAndTrace()
        {
            // the confirmed case: an ordinary exception with 400 X and a marker (411 characters)
            string d = Msg.LogDetail(new Exception(new string('X', 400) + "TAIL_MARKER"));
            Ok(d.StartsWith("System.Exception: [411 characters of external text not logged]"), "LOG-05 411 characters: type and the whole omission note: " + d);
            Ok(!d.Contains("TAIL_MARKER") && !d.Contains("XXXXXXXXXX"), "LOG-05 411 characters: no part of the message");

            // the 300/301 limit, through this path
            string at300 = new string('Y', 288) + "BOUNDARY_END";
            string at301 = new string('Y', 289) + "BOUNDARY_END";
            Ok(at300.Length == 300 && at301.Length == 301, "LOG-05 boundary texts are 300 and 301 characters");
            Ok(Msg.LogDetail(new Exception(at300)) == "System.Exception: " + at300, "LOG-05 300 characters: written whole");
            string d301 = Msg.LogDetail(new Exception(at301));
            Ok(d301 == "System.Exception: [301 characters of external text not logged]", "LOG-05 301 characters: left out whole: " + d301);

            // a short exception thrown in a named helper: reason, type and a useful frame, without file names or lines
            var thrown = Log05Caught("short reason 7731");
            string dt = Msg.LogDetail(thrown);
            Ok(dt.StartsWith("System.InvalidOperationException: short reason 7731"), "LOG-05 thrown: type and reason: " + dt);
            Ok(dt.Contains("\n   at ") && dt.Contains(".Runner.Log05Thrower(String)"), "LOG-05 thrown: the helper's frame is written");
            Ok(!dt.Contains(".cs") && !dt.Contains(":line") && !dt.Contains(":\\"), "LOG-05 thrown: no file names, line numbers or paths");

            // through Log.E: a configured secret is masked, the newline gives no second record, the context stays
            const string secret = "Log05-Secret-6621";
            Eng13With("en", new[] { secret }, () =>
            {
                var ex = Log05Caught("connection refused for " + secret + "\nsecond line");
                long start = Eng13LogSize();
                Log.E("LOG05 check: " + Msg.LogDetail(ex));
                string log = Eng13LogSince(start);
                Ok(log.Contains("LOG05 check: System.InvalidOperationException: connection refused for *** | second line"), "LOG-05 Log.E: secret masked, newline kept in one record: " + log.Trim());
                Ok(!log.Contains(secret) && !log.Contains("6621"), "LOG-05 Log.E: no part of the secret");
                Ok(log.TrimEnd('\r', '\n').Split('\n').Length == 1, "LOG-05 Log.E: one physical line");
                Ok(log.Contains("Log05Thrower(String)"), "LOG-05 Log.E: the stack frame is kept");
            });
        }

        static void Test_LOG05_NestedAndBoundedDetails()
        {
            // tagged outer (localized text, English twin) around an oversized untagged cause
            var inner = new Exception(new string('Z', 350) + "INNER_TAIL");
            var outer = Msg.Tag(new InvalidOperationException("Texto localizado LOG05", inner), Msg.Plain("English outer LOG05"));
            string d = Msg.LogDetail(outer);
            Ok(d.StartsWith("System.InvalidOperationException: English outer LOG05"), "LOG-05 nested: outer in English: " + d);
            Ok(!d.Contains("Texto localizado"), "LOG-05 nested: no localized duplicate");
            Ok(d.Contains("\n--- Caused by: System.Exception: [360 characters of external text not logged]"), "LOG-05 nested: inner type and omission note");
            Ok(!d.Contains("INNER_TAIL") && !d.Contains("ZZZZZZZZZZ"), "LOG-05 nested: no part of the inner message");

            // each level on its own: untagged outer, tagged middle, oversized untagged inner, in order
            var deep = new Exception(new string('V', 305) + "DEEP_TAIL");
            var middle = Msg.Tag(new ArgumentException("Mitte lokal LOG05", deep), Msg.Plain("Middle English LOG05"));
            string d2 = Msg.LogDetail(new System.IO.IOException("outer short LOG05", middle));
            int a = d2.IndexOf("System.IO.IOException: outer short LOG05"), b = d2.IndexOf("--- Caused by: System.ArgumentException: Middle English LOG05"), c = d2.IndexOf("--- Caused by: System.Exception: [314 characters of external text not logged]");
            Ok(a == 0 && b > a && c > b, "LOG-05 levels: each written in order with its own rule: " + d2);
            Ok(!d2.Contains("Mitte lokal") && !d2.Contains("DEEP_TAIL"), "LOG-05 levels: no localized text, no oversized text");

            // an aggregate with a short and an oversized cause: a summary, then each cause once
            var agg = new AggregateException(new Exception("short child LOG05"), new ArgumentException(new string('Q', 320) + "AGG_TAIL"));
            string da = Msg.LogDetail(agg);
            Ok(da.StartsWith("System.AggregateException: One or more errors occurred (2 inner exceptions)"), "LOG-05 aggregate: safe summary: " + da);
            Ok(da.Contains("\n--- Inner exception 1 of 2: System.Exception: short child LOG05") && Log05Count(da, "short child LOG05") == 1, "LOG-05 aggregate: first cause once");
            Ok(da.Contains("\n--- Inner exception 2 of 2: System.ArgumentException: [328 characters of external text not logged]"), "LOG-05 aggregate: oversized cause left out");
            Ok(!da.Contains("AGG_TAIL") && !da.Contains("QQQQQQQQQQ"), "LOG-05 aggregate: no raw child text");
            var dup = new Exception("dup-child LOG05");
            string dd = Msg.LogDetail(new AggregateException(dup, dup));
            Ok(Log05Count(dd, "dup-child LOG05") == 1, "LOG-05 aggregate: a cause listed twice is written once");

            // a chain deeper than the limit: the outer levels, then the note
            Exception chain = null;
            for (int i = 11; i >= 0; i--) chain = new Exception("chain-level-" + i.ToString("00") + "-end", chain);
            string dc = Msg.LogDetail(chain);
            int levels = Enumerable.Range(0, 12).Count(i => dc.Contains("chain-level-" + i.ToString("00") + "-end"));
            Ok(levels == Msg.MaxDetailDepth + 1 && dc.Contains("chain-level-00-end") && !dc.Contains("chain-level-11-end"), "LOG-05 chain: " + levels + " levels written, from the outer one");
            Ok(dc.EndsWith(Msg.DetailOmitted), "LOG-05 chain: ends with the omission note");

            // a group larger than the limit
            var many = Enumerable.Range(0, 20).Select(i => (Exception)new Exception("group-child-" + i.ToString("00") + "-end")).ToArray();
            string dg = Msg.LogDetail(new AggregateException(many));
            int kids = Enumerable.Range(0, 20).Count(i => dg.Contains("group-child-" + i.ToString("00") + "-end"));
            Ok(kids <= Msg.MaxDetailExceptions - 1 && kids > 0 && dg.Contains("group-child-00-end") && !dg.Contains("group-child-19-end"), "LOG-05 group: " + kids + " causes written");
            Ok(dg.EndsWith(Msg.DetailOmitted), "LOG-05 group: ends with the omission note");

            // the length limit: long English parts are added whole or not at all, and the entry stays under the limit
            Exception big = null;
            for (int i = 0; i < 6; i++) big = Msg.Tag(new Exception("lokal " + i, big), Msg.Plain(new string('W', 1500)));
            string db = Msg.LogDetail(big);
            Ok(db.Length <= Msg.MaxDetailChars && db.EndsWith(Msg.DetailOmitted), "LOG-05 length: " + db.Length + " characters, with the note");
            Ok(Regex.Matches(db, "W+").Cast<Match>().All(m => m.Length == 1500), "LOG-05 length: no part cut");
            foreach (var s in new[] { d, d2, da, dc, dg })
                Ok(s.Length <= Msg.MaxDetailChars, "LOG-05 every entry stays under " + Msg.MaxDetailChars + " characters");

            // null, things that are not exceptions, and an exception whose message cannot be read
            Ok(Msg.LogDetail(null) == "", "LOG-05 null: empty");
            string w = null;
            try { w = Msg.LogDetail(new Log05Weird()); } catch { }
            Ok(w != null && w.StartsWith("[non-exception object of type ") && w.Contains("Log05Weird"), "LOG-05 object with a failing ToString: type only: " + w);
            string sn = Msg.LogDetail(new Log05Sentinel());
            Ok(!sn.Contains("SENTINEL_TOSTRING") && sn.Contains("Log05Sentinel"), "LOG-05 object: its ToString is not used: " + sn);
            string bm = null;
            try { bm = Msg.LogDetail(new Log05BadMessage()); } catch { }
            Ok(bm != null && bm.Contains("Log05BadMessage: [message not available]"), "LOG-05 unreadable message: safe text, no exception: " + bm);
        }
    }
}
