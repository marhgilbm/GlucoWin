using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GlucoPC
{
    /// <summary>MP-07: one label per person, the same everywhere (the Person: list, overlay, alarms, tray, PhoneBox, report
    /// and PDF headers, export file names). A name used twice (once characters Windows doesn't allow in file names are left
    /// out and case is ignored) gets " (2)", " (3)"... in list order, the main person first; a blank name is "Person N" (N
    /// as on the People page), the main person "Main person". Only names are used: never an account or a patient ID.</summary>
    static class PeopleNames
    {
        /// <summary>How two labels are compared: as they would be in a file name, ignoring case.</summary>
        internal static string Fold(string label)
        {
            var bad = Path.GetInvalidFileNameChars();
            return new string((label ?? "").Where(c => !bad.Contains(c)).ToArray()).Trim().ToUpperInvariant();
        }

        /// <summary>Labels by person ID ("" = the main person).</summary>
        public static Dictionary<string, string> Labels(AppSettings s)
        {
            var res = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var used = new HashSet<string>();
            Action<string, string, string> add = (id, name, fallback) =>
            {
                string label = (name ?? "").Trim();
                if (Fold(label) == "") label = fallback;
                string l = label;
                for (int k = 2; !used.Add(Fold(l)); k++) l = label + " (" + k + ")";
                res[id] = l;
            };
            add("", s.MainName, I18n.T("Main person"));
            int n = 0;
            foreach (var p in s.People ?? new List<PersonConfig>())
            {
                n++;
                if (p == null || res.ContainsKey(p.Id ?? "")) continue;
                add(p.Id ?? "", p.Name, I18n.T("Person {0}", n));
            }
            // QA-01: the ID each label shows when it looks like another one on screen
            var ids = Aliases(s);
            LabelLooks.SetAliases(res.Where(kv => ids.ContainsKey(kv.Key)).ToDictionary(kv => kv.Value.Trim(), kv => ids[kv.Key]));
            // ... and which of the people shown (the main person and everyone turned on) carry it everywhere: those drawn like
            // another one in the window font, or on the overlay while it is on (one ID per person in every place)
            var shown = new List<string> { res[""] };
            foreach (var p in s.People ?? new List<PersonConfig>()) if (p != null && p.Enabled && res.ContainsKey(p.Id ?? "")) shown.Add(res[p.Id ?? ""]);
            shown = shown.Distinct().ToList();
            var font = Theme.Base ?? FallbackFont;
            var win = LabelLooks.Ambiguous(shown, font);
            bool[] ov = null;
            if (s.OvEnabled)
            {
                var fam = LabelLooks.Family(s.OvFontText);
                int st = (int)(s.OvBoldText && fam.IsStyleAvailable(System.Drawing.FontStyle.Bold) ? System.Drawing.FontStyle.Bold : fam.IsStyleAvailable(System.Drawing.FontStyle.Regular) ? System.Drawing.FontStyle.Regular : System.Drawing.FontStyle.Bold);
                ov = LabelLooks.Ambiguous(shown, x => LabelLooks.PathLook(x, fam, st, 16f));
            }
            LabelLooks.SetForced(shown.Where((x, i) => win[i] || (ov != null && ov[i])));
            return res;
        }

        static readonly System.Drawing.Font FallbackFont = new System.Drawing.Font("Segoe UI", 9f);

        const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ", Chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        /// <summary>QA-01: a short readable code made from seed (a letter, then letters and digits that can't be mistaken for
        /// one another: no I, O, 0 or 1).</summary>
        internal static string AliasCode(string seed, int len)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in "GlucoWin person|" + (seed ?? "")) h = (h ^ c) * 1099511628211UL;
            var sb = new System.Text.StringBuilder();
            sb.Append(Letters[(int)(h % (ulong)Letters.Length)]); h /= (ulong)Letters.Length;
            for (int i = 1; i < len; i++) { sb.Append(Chars[(int)(h % (ulong)Chars.Length)]); h /= (ulong)Chars.Length; }
            return sb.ToString();
        }

        /// <summary>QA-01: each person's ID by person ID ("" = the main person), made from the profile's stable ID only (never
        /// its place in the list, its name, account or patient), so it stays the same after reordering, renaming, restarting or
        /// turning someone off. Everyone set up counts, turned off or not; two characters, more only if two would be the same.</summary>
        public static Dictionary<string, string> Aliases(AppSettings s)
        {
            var ids = new List<string> { "" };
            foreach (var p in s.People ?? new List<PersonConfig>()) if (p != null && !ids.Contains(p.Id ?? "", StringComparer.OrdinalIgnoreCase)) ids.Add(p.Id ?? "");
            for (int len = 2; ; len++)
            {
                var res = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var id in ids) res[id] = AliasCode(id == "" ? "main" : "id|" + id.ToUpperInvariant(), len);
                if (res.Values.Distinct().Count() == res.Count || len >= 13) return res;
            }
        }

        /// <summary>QA-01: the labels of the given people as shown on screen with font f (the Person: list, the heading, the overlay
        /// rows, the alarms, the People page): unchanged, but with " #ID" for each one that is drawn like another one of them.</summary>
        public static Dictionary<string, string> Shown(AppSettings s, IList<string> ids, System.Drawing.Font f)
        {
            return Shown(s, ids, x => LabelLooks.Look(x, f));
        }

        /// <summary>As Shown, with the labels drawn by look (the overlay draws them as shapes).</summary>
        public static Dictionary<string, string> Shown(AppSettings s, IList<string> ids, Func<string, string> look)
        {
            return ShownParts(s, ids, look).ToDictionary(kv => kv.Key, kv => kv.Value.Full, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>QA-06: as Shown, with each generated ID kept apart from the label (see ShownLabel).</summary>
        public static Dictionary<string, ShownLabel> ShownParts(AppSettings s, IList<string> ids, System.Drawing.Font f)
        {
            return ShownParts(s, ids, x => LabelLooks.Look(x, f));
        }

        /// <summary>As ShownParts, with the labels drawn by look.</summary>
        public static Dictionary<string, ShownLabel> ShownParts(AppSettings s, IList<string> ids, Func<string, string> look)
        {
            var labels = Labels(s);
            var told = LabelLooks.TellParts(ids.Select(id => Pick(labels, id)).ToList(), look);
            var res = new Dictionary<string, ShownLabel>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ids.Count; i++) res[ids[i] ?? ""] = told[i];
            return res;
        }

        /// <summary>MP-07 follow-up: the main person's label where several people are shown (others = someone else is followed
        /// now), the same as in the Person: list, also for a blank or unusable name; null with one person (unchanged).</summary>
        public static string MainShown(AppSettings s, bool others)
        {
            return others ? Pick(Labels(s), "") : null;
        }

        /// <summary>The label of one person, or "Person" for someone not in the list.</summary>
        public static string Pick(Dictionary<string, string> labels, string id)
        {
            string l;
            return labels != null && labels.TryGetValue(id ?? "", out l) ? l : I18n.T("Person");
        }
    }
}
