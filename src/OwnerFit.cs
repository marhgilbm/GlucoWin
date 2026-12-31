using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GlucoPC
{
    /// <summary>QA-10: an alarm owner's name as it fits a width in a few lines. The whole name when it fits; otherwise shortened
    /// in the middle so its start and its distinguishing end (the last word: "Morning" or "Evening") stay, with any generated
    /// ID always whole at the end. Cuts fall between whole text elements (no broken characters).</summary>
    static class OwnerFit
    {
        /// <summary>text in lines no wider than width (measure: one line's drawn width): words kept whole where they fit, a
        /// longer word cut between text elements. Stops once it has more than stopAfter lines.</summary>
        internal static List<string> Wrap(string text, Func<string, int> measure, int width, int stopAfter)
        {
            var lines = new List<string>();
            string line = "";
            foreach (var word in (text ?? "").Split(' '))
            {
                if (lines.Count > stopAfter) break;
                string cand = line == "" ? word : line + " " + word;
                if (measure(cand) <= width) { line = cand; continue; }
                if (line != "") { lines.Add(line); line = ""; }
                string w = word;
                while (w != "" && measure(w) > width && lines.Count <= stopAfter)
                {
                    var st = StringInfo.ParseCombiningCharacters(w);
                    int lo = 1, hi = st.Length - 1, best = 1;
                    while (lo <= hi) { int mid = (lo + hi) / 2; if (measure(w.Substring(0, st[mid])) <= width) { best = mid; lo = mid + 1; } else hi = mid - 1; }
                    int cut = best < st.Length ? st[best] : w.Length;
                    lines.Add(w.Substring(0, cut)); w = w.Substring(cut);
                }
                line = w;
            }
            if (line != "" || lines.Count == 0) lines.Add(line);
            return lines;
        }

        /// <summary>The name and its ID (tag "#KZ" or null) in at most maxLines lines of width, joined with "\n".</summary>
        internal static string Fit(string name, string tag, Func<string, int> measure, int width, int maxLines)
        {
            name = (name ?? "").Trim();
            string tail = tag == null ? "" : " " + tag;
            var whole = Wrap(name + tail, measure, width, maxLines);
            if (whole.Count <= maxLines) return string.Join("\n", whole);
            var st = StringInfo.ParseCombiningCharacters(name);
            int n = st.Length, sp = name.LastIndexOf(' ');
            int endWord = sp < 0 ? n : n - st.Count(i => i <= sp);
            Func<int, string> cut = k =>
            {
                int e = Math.Min(k, Math.Max(endWord, k / 3)), h = k - e;
                string head = name.Substring(0, h < n ? st[h] : name.Length).TrimEnd();
                string end = e == 0 ? "" : name.Substring(st[n - e]).TrimStart();
                return head + "\u2026" + end + tail;
            };
            string best = cut(0);
            int lo = 1, hi = n - 1;
            while (lo <= hi)
            {
                int k = (lo + hi) / 2;
                string s = cut(k);
                if (Wrap(s, measure, width, maxLines).Count <= maxLines) { best = s; lo = k + 1; } else hi = k - 1;
            }
            return string.Join("\n", Wrap(best, measure, width, int.MaxValue - 1));
        }

        /// <summary>The owner's line: as Fit, and when it would look the same as another person's fitted line, again with the
        /// owner's own ID (added = "#ID"; null when none was added). Only the owner's ID is ever used: never one read from text.</summary>
        internal static string ForOwner(ShownLabel me, string meId, IList<KeyValuePair<string, ShownLabel>> peers, Func<string, string> aliasOf,
            Func<string, int> measure, int width, int maxLines, out string added)
        {
            added = null;
            string mine = Fit(me.Name, me.Tag, measure, width, maxLines);
            if (me.Tag != null || peers == null || aliasOf == null || meId == null) return mine;
            string flat = mine.Replace("\n", " ");
            foreach (var p in peers)
            {
                if (p.Value == null || string.Equals(p.Key ?? "", meId, StringComparison.OrdinalIgnoreCase)) continue;
                if (Fit(p.Value.Name, p.Value.Tag, measure, width, maxLines).Replace("\n", " ") != flat) continue;
                added = "#" + aliasOf(meId);
                return Fit(me.Name, added, measure, width, maxLines);
            }
            return mine;
        }
    }
}
