using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>MP-08 follow-up: whose value the sidebar card shows, readable in both sidebar widths. The full label goes in the
    /// tooltip and accessible name; the card shows the full label if it fits, otherwise the shortest form that fits and
    /// still tells the people apart: a prefix, then a prefix with the end of the name ("Al…ra" / "Al…er"), always keeping a
    /// " (2)" number, never an end that is just cut off. Four-fixes 4: the forms are chosen for the whole group at once, and
    /// what is shown always fits: when no such form fits, the initials ("AMR" / "AJR"), and as a last resort a short number
    /// ("#2"), none of which is another person's label or short form. Characters are never cut in two.</summary>
    static class SideCard
    {
        const string Dots = "…";

        /// <summary>The label's characters as shown (a character of two UTF-16 units, or with a combining mark, stays whole).</summary>
        static string[] Elems(string s)
        {
            var l = new List<string>();
            var e = System.Globalization.StringInfo.GetTextElementEnumerator(s ?? "");
            while (e.MoveNext()) l.Add(e.GetTextElement());
            return l.ToArray();
        }

        static string Join(string[] el, int start, int count) { return count <= 0 ? "" : string.Join("", el, start, count); }

        static void Split(string label, out string b, out string k)
        {
            b = (label ?? "").Trim(); k = "";
            int i = b.LastIndexOf(" (", StringComparison.Ordinal);
            if (i > 0 && b.EndsWith(")") && b.Substring(i + 2, b.Length - i - 3).All(char.IsDigit) && b.Length - i - 3 > 0)
            { k = b.Substring(i + 2, b.Length - i - 3); b = b.Substring(0, i).Trim(); }
        }

        /// <summary>Short forms of a label, shortest prefix first (two characters, then one); the last is the full label.</summary>
        internal static List<string> Forms(string label)
        {
            string b, k; Split(label, out b, out k);
            var el = Elems(b);
            var l = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            Action<string> add = s => { if (seen.Add(s)) l.Add(s); };
            foreach (int n in PrefixLengths(el.Length))
            {
                add(Join(el, 0, n) + Dots + k);
                for (int e = 1; n + e < el.Length; e++) add(Join(el, 0, n) + Dots + Join(el, el.Length - e, e) + k);
            }
            if (b != "") add(k == "" ? b : b + " (" + k + ")");
            return l;
        }

        /// <summary>The prefix lengths tried: 2, 3, ... (fewer than the whole name), then 1.</summary>
        static IEnumerable<int> PrefixLengths(int len)
        {
            for (int n = 2; n < len; n++) yield return n;
            if (len > 1) yield return 1;
        }

        /// <summary>The initials of a label's words, with its " (2)" number ("Alexandra Marie Robinson" → "AMR"); "" if none.</summary>
        internal static string Initials(string label)
        {
            string b, k; Split(label, out b, out k);
            var words = b.Split(new[] { ' ', '\t', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2) return "";
            return string.Concat(words.Select(x => Elems(x)[0].ToUpperInvariant())) + k;
        }

        static readonly Dictionary<string, List<string>> cache = new Dictionary<string, List<string>>();

        /// <summary>The form of label shown in width w with font f, as part of all (the Person: list).</summary>
        internal static string Fit(Graphics g, string label, IEnumerable<string> all, Font f, int w)
        {
            var labels = (all ?? new string[0]).ToList();
            int i = labels.FindIndex(x => string.Equals(x, label, StringComparison.Ordinal));
            if (i < 0) { labels.Add(label); i = labels.Count - 1; }
            return FitAll(g, labels, f, w)[i];
        }

        /// <summary>The visible form of every label of a group (the Person: list), in the same order: each fits in w with f
        /// (measured as it is drawn), is not blank and differs from every other one shown and from every other person's
        /// label, short form and initials (letter case ignored). Remembered, so painting stays quick for long names.</summary>
        internal static List<string> FitAll(Graphics g, IList<string> labels, Font f, int w)
        {
            string key = string.Join("\u0001", labels) + "\u0002" + f.Name + "|" + f.SizeInPoints + "|" + f.Style + "|" + w + "|" + g.DpiX;
            lock (cache)
            {
                List<string> hit;
                if (cache.TryGetValue(key, out hit)) return hit.ToList();
            }
            var res = Choose(g, labels, f, w);
            lock (cache)
            {
                if (cache.Count > 64) cache.Clear();
                cache[key] = res;
            }
            return res.ToList();
        }

        static List<string> Choose(Graphics g, IList<string> labels, Font f, int w)
        {
            Func<string, int> width = s => TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            int count = labels.Count;
            // what each person's label could be read as: the label itself, its short forms and its initials
            var reads = new List<HashSet<string>>();
            var times = new Dictionary<string, int>();
            foreach (var l in labels)
            {
                var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if ((l ?? "").Trim() != "") r.Add(l.Trim());
                foreach (var x in Forms(l)) r.Add(x);
                string ini = Initials(l);
                if (ini != "") r.Add(ini);
                reads.Add(r);
                foreach (var x in r) { int c; times.TryGetValue(x.ToUpperInvariant(), out c); times[x.ToUpperInvariant()] = c + 1; }
            }
            var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var res = new List<string>();
            for (int i = 0; i < count; i++)
            {
                string label = labels[i] ?? "";
                var mine = reads[i];
                // another person's label could be read as s, or s is already shown for someone
                Func<string, bool> taken = s =>
                {
                    if (shown.Contains(s)) return true;
                    int c; times.TryGetValue(s.ToUpperInvariant(), out c);
                    return c - (mine.Contains(s) ? 1 : 0) > 0;
                };
                Func<string, bool> ok = s => s.Trim() != "" && !taken(s) && width(s) <= w;
                string pick = null;
                if (label.Trim() != "" && ok(label)) pick = label;
                if (pick == null) pick = ShortForm(label, taken, s => width(s) <= w);
                if (pick == null) { string ini = Initials(label); if (ini != "" && ok(ini)) pick = ini; }
                for (int k = i + 1; pick == null && k < i + 1 + 10 * (count + 1); k += count + 1)
                {
                    if (ok("#" + k)) pick = "#" + k;
                    else if (ok(k.ToString())) pick = k.ToString();
                }
                if (pick == null) pick = "#" + (i + 1); // narrower than any number: nothing can be shown whole
                shown.Add(pick);
                res.Add(pick);
            }
            return res;
        }

        /// <summary>The shortest short form not taken that fits, in the order of Forms, measuring only what can still fit: a
        /// longer end or prefix is never narrower.</summary>
        static string ShortForm(string label, Func<string, bool> taken, Func<string, bool> fits)
        {
            string b, k; Split(label, out b, out k);
            var el = Elems(b);
            bool wide = false; // a prefix of n characters didn't fit: no longer one will (one character is still tried)
            foreach (int n in PrefixLengths(el.Length))
            {
                if (wide && n > 1) continue;
                string pre = Join(el, 0, n) + Dots;
                if (!fits(pre + k)) { if (n > 1) { wide = true; continue; } break; }
                if (!taken(pre + k)) return pre + k;
                for (int e = 1; n + e < el.Length; e++)
                {
                    string s = pre + Join(el, el.Length - e, e) + k;
                    if (taken(s)) continue;
                    if (fits(s)) return s;
                    break;
                }
            }
            return null;
        }

        /// <summary>The folded card's contents (the card's own background is drawn by the caller): the fitted caption, if
        /// any, above the value and the trend arrow. The window and the tests draw through this.</summary>
        internal static void DrawFolded(Graphics g, RectangleF rc, string caption, IList<string> labels, string value, string arrow,
            Font small, Font big, Color dim, Color c)
        {
            Rectangle capR, top, bottom;
            FoldedLayout(rc, caption != null, out capR, out top, out bottom);
            if (caption != null)
                TextRenderer.DrawText(g, Fit(g, caption, labels, small, capR.Width), small, capR, dim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            var fl = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, value, big, top, c, fl);
            if (arrow != null) TextRenderer.DrawText(g, arrow, big, bottom, c, fl);
        }

        /// <summary>Where the open card's caption goes: the right half of the card's top line (x: the card's left edge, cw: its width).</summary>
        internal static Rectangle OpenCaptionRect(float x, float cw)
        {
            return new Rectangle((int)(x + cw * 0.5f), Theme.S(10), (int)(cw * 0.5f) - Theme.S(12), Theme.S(18));
        }

        /// <summary>The open card's caption, fitted into its place.</summary>
        internal static void DrawOpenCaption(Graphics g, Rectangle lr, string caption, IList<string> labels, Font small, Color dim)
        {
            TextRenderer.DrawText(g, Fit(g, caption, labels, small, lr.Width), small, lr, dim,
                TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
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
