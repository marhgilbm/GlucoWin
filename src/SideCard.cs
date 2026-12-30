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

        /// <summary>Release review: the height of each of the sidebar's menu rows. They keep their designed height when they fit
        /// between the logo and the value card; otherwise they share that room, never below a readable minimum, so on a short
        /// window the menu no longer runs into the value card and covers the person caption above the value (MP-08).</summary>
        internal static int NavRowHeight(int available, int count, int natural, int minimum)
        {
            if (count <= 0 || available >= count * natural) return natural;
            return Math.Max(minimum, Math.Min(natural, available / count));
        }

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

        // Sidebar performance: the work per label is bounded, whatever the length of the names. A short form keeps at most
        // MaxPrefix characters of the start and MaxEnd of the end (a longer one can't fit in either sidebar width: the font
        // grows with the display scaling, so the same number of characters fits at every scale). Candidates are made one at
        // a time, in the order below, and only what can still fit is measured. Collisions are found by matching a candidate
        // against each other label directly, not by listing every form of every label. Text longer than MeasureCap characters
        // is measured only when its first MeasureCap characters fit.
        internal const int MaxPrefix = 32, MaxEnd = 32, MeasureCap = 64;
        const int CacheEntries = 64, CacheChars = 65536;

        /// <summary>Work done since the tests last reset them: candidate strings made, their characters, width measurements,
        /// the characters measured, and collision comparisons. Plain counts; nothing reads them in the app.</summary>
        internal static long Built, BuiltChars, Measured, MeasuredChars, Compared;

        /// <summary>A label, split once: the name (b), its " (2)" number (k), its characters and where each starts.</summary>
        sealed class Info
        {
            internal string Label, Trim, B, K, FullK, Ini;
            internal string[] El;
            internal int[] Off; // Off[i]: where character i starts in B; Off[El.Length] == B.Length
            internal Info(string label)
            {
                Label = label ?? ""; Trim = Label.Trim();
                Split(Label, out B, out K);
                El = Elems(B);
                Off = new int[El.Length + 1];
                for (int i = 0; i < El.Length; i++) Off[i + 1] = Off[i] + El[i].Length;
                FullK = K == "" ? B : B + " (" + K + ")";
                Ini = Initials(Label);
            }
        }

        static string Made(string s) { Built++; BuiltChars += s.Length; return s; }

        /// <summary>The short forms tried for a label, in order: for each prefix (2, 3, ... characters, then 1, at most
        /// MaxPrefix and fewer than the whole name), the prefix alone, then with 1, 2, ... characters of the end (at most
        /// MaxEnd), always with the label's " (2)" number; never cut next to one of the name's own "…" characters (the
        /// shown "……" would not say where the name was cut). Made one at a time.</summary>
        internal static IEnumerable<string> Candidates(string label)
        {
            var i = new Info(label);
            foreach (int n in PrefixLengths(i.El.Length))
            {
                if (i.El[n - 1] == Dots) continue;
                string pre = Join(i.El, 0, n) + Dots;
                yield return Made(pre + i.K);
                for (int e = 1; e <= MaxEnd && n + e < i.El.Length; e++) if (i.El[i.El.Length - e] != Dots) yield return Made(pre + Join(i.El, i.El.Length - e, e) + i.K);
            }
        }

        /// <summary>The prefix lengths tried: 2, 3, ... (fewer than the whole name, at most MaxPrefix), then 1.</summary>
        static IEnumerable<int> PrefixLengths(int len)
        {
            for (int n = 2; n < len && n <= MaxPrefix; n++) yield return n;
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

        /// <summary>Whether another label could be read as s (letter case ignored): it is the label itself, its initials or
        /// one of its short forms, of any length (a start of the name, "…", an end of it, then its " (2)" number, together
        /// fewer characters than the whole name). Checked directly: the work grows with the length of s, not of the label.</summary>
        internal static bool ReadsAs(string label, string s) { return ReadsAs(new Info(label), s); }

        static bool ReadsAs(Info o, string s)
        {
            Compared++;
            if (string.IsNullOrEmpty(s)) return false;
            if (o.Trim != "" && string.Equals(o.Trim, s, StringComparison.OrdinalIgnoreCase)) return true;
            if (o.B != "" && string.Equals(o.FullK, s, StringComparison.OrdinalIgnoreCase)) return true;
            if (o.Ini != "" && string.Equals(o.Ini, s, StringComparison.OrdinalIgnoreCase)) return true;
            if (o.El.Length < 2 || !s.EndsWith(o.K, StringComparison.Ordinal)) return false;
            for (int d = s.IndexOf(Dots, StringComparison.Ordinal); d >= 0; d = s.IndexOf(Dots, d + 1, StringComparison.Ordinal))
            {
                int yl = s.Length - d - Dots.Length - o.K.Length;
                if (d == 0 || yl < 0 || d > o.B.Length || yl > o.B.Length) continue;
                if (string.Compare(o.B, 0, s, 0, d, StringComparison.OrdinalIgnoreCase) != 0) continue;
                int nx = Array.BinarySearch(o.Off, d);
                if (nx < 1) continue;
                int ny = 0;
                if (yl > 0)
                {
                    if (string.Compare(o.B, o.B.Length - yl, s, d + Dots.Length, yl, StringComparison.OrdinalIgnoreCase) != 0) continue;
                    int at = Array.BinarySearch(o.Off, o.B.Length - yl);
                    if (at < 0) continue;
                    ny = o.El.Length - at;
                }
                if (nx + ny < o.El.Length) return true;
            }
            return false;
        }

        static readonly Dictionary<string, List<string>> cache = new Dictionary<string, List<string>>();
        static int cacheChars;

        /// <summary>How many groups are remembered, and the characters their keys hold (for the tests).</summary>
        internal static int CacheCount { get { lock (cache) return cache.Count; } }
        internal static int CacheSize { get { lock (cache) return cacheChars; } }
        internal static void ClearCache() { lock (cache) { cache.Clear(); cacheChars = 0; } }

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
        /// label, short form and initials (letter case ignored). Remembered (at most CacheEntries groups and CacheChars
        /// characters of names), so unchanged repaints do no fitting work; callers get their own copy.</summary>
        internal static List<string> FitAll(Graphics g, IList<string> labels, Font f, int w)
        {
            string key = string.Join("\u0001", labels) + "\u0003" + string.Join("\u0001", labels.Select(LabelLooks.AliasOf)) + "\u0004" + string.Join("", labels.Select(x => LabelLooks.IsForced(x) ? "1" : "0")) + "\u0002" + f.Name + "|" + f.SizeInPoints + "|" + f.Style + "|" + w + "|" + g.DpiX;
            lock (cache)
            {
                List<string> hit;
                if (cache.TryGetValue(key, out hit)) return hit.ToList();
            }
            var res = Choose(g, labels, f, w);
            lock (cache)
            {
                if (key.Length <= CacheChars && !cache.ContainsKey(key))
                {
                    if (cache.Count >= CacheEntries || cacheChars + key.Length > CacheChars) { cache.Clear(); cacheChars = 0; }
                    cache[key] = res.ToList();
                    cacheChars += key.Length;
                }
            }
            return res;
        }

        static List<string> Choose(Graphics g, IList<string> labels, Font f, int w)
        {
            Func<string, int> width = s => { Measured++; MeasuredChars += s.Length; return TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width; };
            // fits: a long text is measured whole only if its first MeasureCap characters fit
            Func<string, bool> fits = s =>
            {
                if (s.Length > MeasureCap)
                {
                    var el = Elems(s);
                    if (el.Length > MeasureCap && width(Join(el, 0, MeasureCap)) > w) return false;
                }
                return width(s) <= w;
            };
            int count = labels.Count;
            var info = labels.Select(l => new Info(l)).ToList();
            var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var res = new List<string>();
            for (int i = 0; i < count; i++)
            {
                var me = info[i];
                int self = i;
                // another person's label could be read as s, or s is already shown for someone
                Func<string, bool> taken = s =>
                {
                    if (shown.Contains(s)) return true;
                    for (int j = 0; j < count; j++) if (j != self && ReadsAs(info[j], s)) return true;
                    return false;
                };
                Func<string, bool> ok = s => s.Trim() != "" && !taken(s) && fits(s);
                string pick = null;
                if (me.Trim != "" && ok(me.Label)) pick = me.Label;
                if (pick == null) pick = ShortForm(me, taken, fits);
                if (pick == null && me.Ini != "" && ok(me.Ini)) pick = me.Ini;
                for (int k = i + 1; pick == null && k < i + 1 + 10 * (count + 1); k += count + 1)
                {
                    if (ok("#" + k)) pick = "#" + k;
                    else if (ok(k.ToString())) pick = k.ToString();
                }
                if (pick == null) pick = "#" + (i + 1); // narrower than any number: nothing can be shown whole
                shown.Add(pick);
                res.Add(pick);
            }
            // QA-01: forms that are different text but drawn the same (missing characters) each get their person's ID
            var amb = LabelLooks.Ambiguous(res, f);
            for (int i = 0; i < count; i++) if (amb[i] || LabelLooks.IsForced(labels[i])) res[i] = Tagged(info[i], LabelLooks.AliasOf(labels[i]), fits);
            return res;
        }

        /// <summary>QA-01: the label with its ID ("#K7"), the ID always whole: the full label and the ID, else the longest start
        /// of the name that fits before it ("李小…#K7"), else the ID alone.</summary>
        static string Tagged(Info me, string alias, Func<string, bool> fits)
        {
            string tag = "#" + alias;
            if (me.Trim != "" && fits(me.Trim + " " + tag)) return me.Trim + " " + tag;
            var el = Elems(me.Trim);
            for (int n = Math.Min(el.Length - 1, MaxPrefix); n >= 1; n--)
            {
                if (el[n - 1] == Dots || el[n - 1].Trim() == "") continue;
                string s = Made(Join(el, 0, n) + Dots + tag);
                if (fits(s)) return s;
            }
            return tag;
        }

        /// <summary>The first short form, in the order of Candidates, that is not taken and fits, measuring only what can
        /// still fit: a longer end or prefix is never narrower.</summary>
        static string ShortForm(Info me, Func<string, bool> taken, Func<string, bool> fits)
        {
            var el = me.El; string k = me.K;
            bool wide = false; // a prefix of n characters didn't fit: no longer one will (one character is still tried)
            foreach (int n in PrefixLengths(el.Length))
            {
                if (wide && n > 1) continue;
                if (el[n - 1] == Dots) continue; // cut next to the name's own "…": "……" can't be read back
                string pre = Join(el, 0, n) + Dots;
                string p = Made(pre + k);
                if (!fits(p)) { if (n > 1) { wide = true; continue; } break; }
                if (!taken(p)) return p;
                for (int e = 1; e <= MaxEnd && n + e < el.Length; e++)
                {
                    if (el[el.Length - e] == Dots) continue;
                    string s = Made(pre + Join(el, el.Length - e, e) + k);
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

        /// <summary>Where the open card's caption text is fitted and drawn: its place less a small margin on the right, where
        /// the last letter's edge pixels can go (they used to be cut off at the place's edge).</summary>
        internal static Rectangle OpenTextRect(Rectangle lr)
        {
            return new Rectangle(lr.X, lr.Y, Math.Max(1, lr.Width - Theme.S(2)), lr.Height);
        }

        /// <summary>The open card's caption, fitted into its place.</summary>
        internal static void DrawOpenCaption(Graphics g, Rectangle lr, string caption, IList<string> labels, Font small, Color dim)
        {
            var r = OpenTextRect(lr);
            TextRenderer.DrawText(g, Fit(g, caption, labels, small, r.Width), small, r, dim,
                TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);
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
            // the caption is as tall as its line at every scale (emoji and Arabic fill the whole line; S(15) cut their last row)
            cap = new Rectangle(x + Theme.S(3), y + Theme.S(4), w - Theme.S(6), Theme.S(16));
            val = new Rectangle(x, y + Theme.S(20), w, Theme.S(28));
            arrow = new Rectangle(x, y + Theme.S(49), w, Theme.S(26));
        }
    }
}
