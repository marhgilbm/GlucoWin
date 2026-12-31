using System;
using System.Collections.Generic;
using System.Linq;

namespace GlucoPC
{
    /// <summary>QA-11: the IDs shown only because a shortened name would have looked like another person's (the overlay after
    /// fitting, an alarm window), by person ID ("" = the main person), each with the "#". Kept in memory only: never saved,
    /// never part of a name, history, export, file name or widget key. Changed is raised on the thread that set them.</summary>
    static class FittedTags
    {
        static readonly object gate = new object();
        static readonly Dictionary<string, Dictionary<string, string>> bySource = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        static Action changed;
        static int listeners;

        /// <summary>Raised after the IDs change.</summary>
        internal static event Action Changed
        {
            add { lock (gate) { changed += value; listeners++; } }
            remove { lock (gate) { changed -= value; listeners--; } }
        }

        /// <summary>How many listen (for the tests).</summary>
        internal static int Listeners { get { lock (gate) return listeners; } }

        /// <summary>Replaces the IDs one place shows (source: "overlay", or one alarm window's own key); an empty set removes them.</summary>
        internal static void Set(string source, IDictionary<string, string> tags)
        {
            var n = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (tags != null) foreach (var kv in tags) if (!string.IsNullOrEmpty(kv.Value)) n[kv.Key ?? ""] = kv.Value;
            Action h;
            lock (gate)
            {
                Dictionary<string, string> o;
                bool had = bySource.TryGetValue(source, out o);
                bool same = had ? o.Count == n.Count && o.All(kv => { string v; return n.TryGetValue(kv.Key, out v) && v == kv.Value; }) : n.Count == 0;
                if (same) return;
                if (n.Count == 0) bySource.Remove(source); else bySource[source] = n;
                h = changed;
            }
            if (h != null) h();
        }

        /// <summary>The ID shown for this person somewhere because of shortening ("#KZ"), or null.</summary>
        internal static string Of(string personId)
        {
            lock (gate)
                foreach (var d in bySource.Values) { string t; if (d.TryGetValue(personId ?? "", out t)) return t; }
            return null;
        }

        /// <summary>Forgets every ID (the tests).</summary>
        internal static void Reset() { lock (gate) bySource.Clear(); }
    }
}
