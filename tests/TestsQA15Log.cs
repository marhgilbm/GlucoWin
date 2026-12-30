using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace GlucoPC.Tests
{
    /// <summary>QA-05: the bounded-log check read the whole log since a size, so a PhoneBox line written meanwhile by a
    /// background send (another test's queued message reaching its 3 s timeout) was counted as part of the source's entry.
    /// The check now reads the log as entries: an entry starts with the timestamp and level, any other line belongs to the
    /// entry before it. The source's entry must be the only one with its tag, a single line, bounded, with the exact
    /// omission marker, and no part of the external text may appear anywhere else.</summary>
    static partial class Runner
    {
        static readonly Regex Qa15EntryStart = new Regex(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d \[[A-Z]+\] ", RegexOptions.CultureInvariant);

        /// <summary>The log text as entries, each with its continuation lines. Text before the first entry is returned as an
        /// entry of its own (it has no timestamp), so it can never pass as part of another.</summary>
        static List<string> Qa15LogEntries(string captured)
        {
            var entries = new List<string>();
            foreach (var raw in (captured ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0) continue;
                if (Qa15EntryStart.IsMatch(line) || entries.Count == 0) entries.Add(line);
                else entries[entries.Count - 1] += "\n" + line;
            }
            return entries;
        }

        /// <summary>Null when the captured log holds exactly one entry tagged "[tag] ", on one line, bounded, ending with the
        /// external text (when short) or the exact omission marker (when long), and the external text (a fragment of it,
        /// and the sentinel inside it) appears nowhere outside that entry; otherwise why not.</summary>
        static string Qa15CheckTarget(string captured, string tag, string text, string fragment, string sentinel)
        {
            var entries = Qa15LogEntries(captured);
            if (entries.Count > 0 && !Qa15EntryStart.IsMatch(entries[0])) return "text outside any entry";
            var targets = entries.Where(e => Qa15EntryStart.Replace(e, "").StartsWith("[" + tag + "] ", StringComparison.Ordinal)).ToList();
            if (targets.Count != 1) return targets.Count + " entries for [" + tag + "]";
            string t = targets[0].TrimEnd();
            if (t.Contains("\n")) return "the entry has a continuation line";
            if (t.Length >= Msg.MaxExternalInLog + 200) return "the entry is not bounded (" + t.Length + ")";
            bool whole = text.Length <= Msg.MaxExternalInLog;
            if (whole ? !t.EndsWith(text.TrimEnd(), StringComparison.Ordinal) : !t.EndsWith("[" + text.Length + " characters of external text not logged]", StringComparison.Ordinal))
                return "the entry does not end as expected";
            if (!whole && t.Contains(fragment)) return "the long text is in the entry";
            foreach (var e in entries)
                if (!ReferenceEquals(e, targets[0]) && (e.Contains(fragment) || e.Contains(sentinel))) return "external text outside the entry";
            if (!whole && captured.Contains(sentinel)) return "the sentinel was logged";
            if (whole && Regex.Matches(captured, Regex.Escape(sentinel)).Count != 1) return "the sentinel is not exactly once";
            return null;
        }

        /// <summary>External text of the given length, the sentinel in its middle.</summary>
        static string Qa15Text(int size, string sentinel)
        {
            string text = string.Concat(Enumerable.Repeat("Datos Guardar ", size / 14 + 2)).Substring(0, size);
            if (size <= sentinel.Length) return sentinel.Substring(0, size);
            int at = size / 2 - sentinel.Length / 2;
            return text.Substring(0, at) + sentinel + text.Substring(at + sentinel.Length);
        }

        /// <summary>Would fail if a PhoneBox entry written just before and just after the source's error (a real send to a
        /// closed local port, on this thread, so always in between) made the check fail, or if the source's entry were not
        /// the single bounded line with the exact marker, or the external text leaked anywhere.</summary>
        static void Test_QA15_Log01_Interleaved()
        {
            const string sentinel = "QA15SENTINEL";
            Eng13With("es", new string[0], () =>
            {
                foreach (int size in new[] { 12, Msg.MaxExternalInLog, Msg.MaxExternalInLog + 1, 960, 200000 })
                {
                    string text = Qa15Text(size, sentinel);
                    var src = new Eng13Libre { Answer = () => { PhoneBox.Send("http://127.0.0.1:1", "/api/notify", "{}"); return Eng13LibreAnswer(9, text); } };
                    var e = Eng13Engine("qa15log", "P1", src);
                    long at = Eng13LogSize();
                    e.Poll();
                    PhoneBox.Send("http://127.0.0.1:1", "/api/notify", "{}");
                    string log = Eng13LogSince(at);
                    var entries = Qa15LogEntries(log);
                    Ok(entries.Count(x => x.Contains("] PhoneBox: ")) >= 2, "QA05 " + size + ": PhoneBox entries before and after the source's (" + entries.Count + " entries)");
                    string why = Qa15CheckTarget(log, "P1", text, "Datos Guardar", sentinel);
                    Ok(why == null, "QA05 " + size + ": one bounded entry with the exact ending, nothing leaked: " + (why ?? "ok"));
                    H6Gone("qa15log");
                }
            });
        }

        /// <summary>Would fail if the check accepted a continuation line on the source's entry, a second entry for it, a
        /// leaked sentinel or fragment in another entry, or text before the first entry; or refused a clean interleave.</summary>
        static void Test_QA15_Log02_CheckerRejects()
        {
            const string sentinel = "QA15SENTINEL";
            string text = Qa15Text(200000, sentinel);
            string ts = "2026-12-30 10:00:00 ";
            string pb = ts + "[INFO] PhoneBox: ConnectFailure\r\n";
            string target = ts + "[ERROR] [P1] Source LibreLinkUp: LibreLinkUp: server error [200000 characters of external text not logged]\r\n";
            Func<string, string> check = c => Qa15CheckTarget(c, "P1", text, "Datos Guardar", sentinel);
            Ok(check(pb + target + pb) == null, "QA05 checker: a clean interleave is accepted");
            Ok(check(pb + target.TrimEnd() + "\r\nDatos Guardar Datos\r\n" + pb) == "the entry has a continuation line", "QA05 checker: a continuation on the entry is refused");
            Ok(check(pb + target + target) == "2 entries for [P1]", "QA05 checker: a duplicate entry is refused");
            Ok(check(target + ts + "[INFO] PhoneBox: " + sentinel + "\r\n") == "external text outside the entry", "QA05 checker: a sentinel in another entry is refused");
            Ok(check(target + pb.TrimEnd() + "\r\nxx " + sentinel + "\r\n") == "external text outside the entry", "QA05 checker: a sentinel on another entry's continuation is refused");
            Ok(check(target + pb.TrimEnd() + "\r\nDatos Guardar\r\n") == "external text outside the entry", "QA05 checker: a fragment after another entry is refused");
            Ok(check("Datos\r\n" + target) == "text outside any entry", "QA05 checker: text before the first entry is refused");
            Ok(check(pb + target.Replace(" not logged]", " not logged] x")) == "the entry does not end as expected", "QA05 checker: a changed marker is refused");
        }
    }
}
