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
            add("", s.MainName, I18n.T("Persona principal"));
            int n = 0;
            foreach (var p in s.People ?? new List<PersonConfig>())
            {
                n++;
                if (p == null || res.ContainsKey(p.Id ?? "")) continue;
                add(p.Id ?? "", p.Name, I18n.T("Persona {0}", n));
            }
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
            return labels != null && labels.TryGetValue(id ?? "", out l) ? l : I18n.T("Persona");
        }
    }
}
