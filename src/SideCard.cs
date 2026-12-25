using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>MP-08 follow-up: whose value the sidebar card shows, readable in both sidebar widths. The full label goes in the
    /// tooltip and accessible name; the card shows the full label if it fits, otherwise the shortest form that still tells
    /// the people apart: a prefix, then a prefix with the end of the name ("Al…ra" / "Al…er"), always keeping a " (2)"
    /// number, never an end that is just cut off.</summary>
    static class SideCard
    {
        static void Split(string label, out string b, out string k)
        {
            b = (label ?? "").Trim(); k = "";
            int i = b.LastIndexOf(" (", StringComparison.Ordinal);
            if (i > 0 && b.EndsWith(")") && b.Substring(i + 2, b.Length - i - 3).All(char.IsDigit) && b.Length - i - 3 > 0)
            { k = b.Substring(i + 2, b.Length - i - 3); b = b.Substring(0, i).Trim(); }
        }

        /// <summary>Short forms of a label, shortest first; the last is the full label.</summary>
        internal static List<string> Forms(string label)
        {
            string b, k; Split(label, out b, out k);
            var l = new List<string>();
            Action<string> add = s => { if (!l.Contains(s)) l.Add(s); };
            string num = k == "" ? "" : k;
            for (int n = Math.Min(2, b.Length); n < b.Length; n++)
            {
                add(b.Substring(0, n) + "…" + num);
                for (int e = 1; n + e < b.Length; e++) add(b.Substring(0, n) + "…" + b.Substring(b.Length - e) + num);
            }
            add(k == "" ? b : b + " (" + k + ")");
            return l;
        }

        /// <summary>The form of label shown in width w with font f: the full label if it fits, else the shortest form that fits
        /// and is told apart from every other label's forms (case ignored).</summary>
        internal static string Fit(Graphics g, string label, IEnumerable<string> all, Font f, int w)
        {
            if (string.IsNullOrEmpty(label)) return label;
            Func<string, int> width = s => TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            if (width(label) <= w) return label;
            var others = (all ?? new string[0]).Where(x => !string.Equals(x, label, StringComparison.Ordinal)).ToList();
            var taken = new HashSet<string>(others.SelectMany(Forms).Select(x => x.ToUpperInvariant()));
            var mine = Forms(label);
            string best = null;
            foreach (var s in mine)
            {
                if (taken.Contains(s.ToUpperInvariant())) continue;
                if (best == null) best = s;
                if (width(s) <= w) return s;
            }
            return best ?? mine[mine.Count - 1];
        }

        /// <summary>The folded card's areas: caption (only with several people), value and arrow, in the card rc.</summary>
        internal static void FoldedLayout(RectangleF rc, bool caption, out Rectangle cap, out Rectangle val, out Rectangle arrow)
        {
            int x = (int)rc.X, w = (int)rc.Width, y = (int)rc.Y;
            if (!caption)
            {
                cap = Rectangle.Empty;
                val = new Rectangle(x, y + Theme.S(10), w, Theme.S(30));
                arrow = new Rectangle(x, y + Theme.S(42), w, Theme.S(28));
                return;
            }
            cap = new Rectangle(x + Theme.S(3), y + Theme.S(4), w - Theme.S(6), Theme.S(15));
            val = new Rectangle(x, y + Theme.S(20), w, Theme.S(28));
            arrow = new Rectangle(x, y + Theme.S(49), w, Theme.S(26));
        }
    }
}
