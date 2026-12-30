using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>QA-01: whether people's labels look different on screen, found by drawing them, not by comparing their text
    /// (a font without a name's characters draws the same box for each, so "李小龍" and "李小明" can look identical). When
    /// two or more look the same, each of them shows a short readable ID ("#K7") made from the person's profile, the same in
    /// every place and after reordering, restarting or turning someone off. Only what is shown on screen changes: stored
    /// names, tooltips, accessible names, exports, file names and PhoneBox keep the label itself.</summary>
    static class LabelLooks
    {
        /// <summary>For the tests: text to draw in place of the text asked about (to make two names look the same on any machine).</summary>
        internal static Func<string, string> RenderMap;
        /// <summary>For the tests: as RenderMap, for the window font only (Look) or for the overlay's shapes only (PathLook).</summary>
        internal static Func<string, string> WindowMap, ShapeMap;

        /// <summary>Drawings made since the tests last reset it (nothing in the app reads it).</summary>
        internal static long Rendered;

        const int CacheEntries = 512;
        static readonly Dictionary<string, string> looks = new Dictionary<string, string>(StringComparer.Ordinal);
        static Dictionary<string, string> aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        static HashSet<string> forced = new HashSet<string>(StringComparer.Ordinal);
        static readonly object gate = new object();

        /// <summary>The IDs of the current labels (label → ID), set whenever the labels are made.</summary>
        internal static void SetAliases(Dictionary<string, string> byLabel)
        {
            lock (gate) aliases = new Dictionary<string, string>(byLabel ?? new Dictionary<string, string>(), StringComparer.Ordinal);
        }

        /// <summary>The labels that show their ID everywhere: those drawn like another person's in the window font or on the
        /// overlay (while it is on), so the same person carries the same ID in the window, the sidebar and the overlay rows.</summary>
        internal static void SetForced(IEnumerable<string> labels)
        {
            var h = new HashSet<string>((labels ?? new string[0]).Select(x => (x ?? "").Trim()), StringComparer.Ordinal);
            lock (gate) forced = h;
        }

        /// <summary>Whether label shows its ID everywhere (see SetForced).</summary>
        internal static bool IsForced(string label)
        {
            lock (gate) return forced.Contains((label ?? "").Trim());
        }

        static readonly Dictionary<string, FontFamily> families = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase);
        /// <summary>A font family by name (Segoe UI when it is missing or blank), kept for reuse.</summary>
        internal static FontFamily Family(string name)
        {
            if (string.IsNullOrEmpty(name)) name = "Segoe UI";
            lock (gate)
            {
                FontFamily f;
                if (families.TryGetValue(name, out f)) return f;
                try { f = new FontFamily(name); } catch { f = new FontFamily("Segoe UI"); }
                families[name] = f;
                return f;
            }
        }

        /// <summary>A label's ID: its person's, or, for a label that isn't one of the current people's, one made from the text.</summary>
        internal static string AliasOf(string label)
        {
            string a, t = (label ?? "").Trim();
            lock (gate) if (aliases.TryGetValue(t, out a)) return a;
            return PeopleNames.AliasCode("label|" + t, 3);
        }

        /// <summary>What the text looks like drawn with f: its size and the pixels it inks. Remembered (at most CacheEntries).</summary>
        internal static string Look(string text, Font f)
        {
            string t = RenderMap != null ? RenderMap(text ?? "") : (text ?? "");
            if (WindowMap != null) t = WindowMap(t);
            string key = t + "\u0001" + f.Name + "|" + f.SizeInPoints + "|" + f.Style;
            lock (gate)
            {
                string hit;
                if (looks.TryGetValue(key, out hit)) return hit;
            }
            Rendered++;
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            var sz = TextRenderer.MeasureText(t, f, new Size(int.MaxValue, int.MaxValue), flags);
            int w = Math.Max(1, Math.Min(4000, sz.Width)) + 4, h = Math.Max(1, Math.Min(400, sz.Height)) + 4;
            ulong hash = 14695981039346656037UL;
            int inked = 0;
            using (var b = new Bitmap(w, h))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.Clear(Color.White);
                    TextRenderer.DrawText(g, t, f, new Point(2, 2), Color.Black, flags);
                }
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (b.GetPixel(x, y).GetBrightness() < 0.5f) { inked++; hash = (hash ^ (ulong)(y * 8191 + x)) * 1099511628211UL; }
            }
            string look = w + "x" + h + ":" + inked + ":" + hash.ToString("x16");
            lock (gate)
            {
                if (looks.Count >= CacheEntries) looks.Clear();
                looks[key] = look;
            }
            return look;
        }

        /// <summary>What the text looks like drawn as a shape (the overlay draws its text this way: a family without a
        /// character has no fallback there). Remembered like Look.</summary>
        internal static string PathLook(string text, FontFamily fam, int style, float size)
        {
            string t = RenderMap != null ? RenderMap(text ?? "") : (text ?? "");
            if (ShapeMap != null) t = ShapeMap(t);
            string key = t + "" + fam.Name + "|" + style + "|" + size;
            lock (gate)
            {
                string hit;
                if (looks.TryGetValue(key, out hit)) return hit;
            }
            Rendered++;
            string look;
            using (var p = new System.Drawing.Drawing2D.GraphicsPath())
            {
                p.AddString(t, fam, style, size, PointF.Empty, StringFormat.GenericTypographic);
                var r = p.GetBounds();
                int w = Math.Max(1, Math.Min(4000, (int)Math.Ceiling(r.Right))) + 4, h = Math.Max(1, Math.Min(400, (int)Math.Ceiling(r.Bottom))) + 4;
                ulong hash = 14695981039346656037UL;
                int inked = 0;
                using (var b = new Bitmap(w, h))
                {
                    using (var g = Graphics.FromImage(b))
                    {
                        g.Clear(Color.White);
                        g.TranslateTransform(2, 2);
                        g.FillPath(Brushes.Black, p);
                    }
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                            if (b.GetPixel(x, y).GetBrightness() < 0.5f) { inked++; hash = (hash ^ (ulong)(y * 8191 + x)) * 1099511628211UL; }
                }
                look = w + "x" + h + ":" + inked + ":" + hash.ToString("x16");
            }
            lock (gate)
            {
                if (looks.Count >= CacheEntries) looks.Clear();
                looks[key] = look;
            }
            return look;
        }

        /// <summary>Whether two texts look the same drawn with f.</summary>
        internal static bool Same(string a, string b, Font f) { return Look(a, f) == Look(b, f); }

        /// <summary>For each text, whether another one of the list looks the same with f.</summary>
        internal static bool[] Ambiguous(IList<string> texts, Font f) { return Ambiguous(texts, x => Look(x, f)); }

        /// <summary>For each text, whether another one of the list looks the same, as look draws it.</summary>
        internal static bool[] Ambiguous(IList<string> texts, Func<string, string> look)
        {
            var l = texts.Select(look).ToList();
            return l.Select((x, i) => l.Where((y, j) => j != i && y == x).Any()).ToArray();
        }

        /// <summary>The labels as shown in full with f: unchanged, except that each one that looks like another gets its " #ID".</summary>
        internal static List<string> Tell(IList<string> labels, Font f) { return Tell(labels, x => Look(x, f)); }

        /// <summary>As Tell, with the labels drawn by look.</summary>
        internal static List<string> Tell(IList<string> labels, Func<string, string> look)
        {
            return TellParts(labels, look).Select(p => p.Full).ToList();
        }

        /// <summary>Longest start of a name tried when fitting it before its ID (in text elements): longer never fits a screen.</summary>
        internal const int MaxFitElements = 512;

        /// <summary>Measurements made by FitTagged since the tests last reset it (nothing in the app reads it).</summary>
        internal static long FitMeasured;

        /// <summary>QA-06: a name and its generated ID as they fit width, measured by measure as they are drawn: the whole
        /// "name #ID" when it fits, otherwise the longest start of the name that fits before it ("Very long na… #ID",
        /// cut between whole text elements), otherwise the ID alone. The ID is never shortened. At most a few measurements
        /// (a binary search over at most MaxFitElements elements), whatever the name's length.</summary>
        internal static string FitTagged(string name, string tag, Func<string, int> measure, int width)
        {
            string full = (name ?? "").Trim(), sep = " " + tag;
            Func<string, int> m = s => { FitMeasured++; return measure(s); };
            var starts = System.Globalization.StringInfo.ParseCombiningCharacters(full);
            // each element is at least a pixel wide: a name with more elements than pixels can't fit whole
            if (starts.Length <= Math.Max(0, width) && m(full + sep) <= width) return full + sep;
            int lo = 1, hi = Math.Min(starts.Length - 1, MaxFitElements);
            string best = null;
            while (lo <= hi)
            {
                int n = (lo + hi) / 2;
                string pre = full.Substring(0, starts[n]).TrimEnd();
                string s = pre + "\u2026" + sep;
                if (pre != "" && m(s) <= width) { best = s; lo = n + 1; }
                else hi = n - 1;
            }
            return best ?? tag;
        }

        /// <summary>QA-06: as Tell, with each generated ID kept apart from the label (Tag "#K7", or null when none is shown), so
        /// what draws the label can keep the ID whole and shorten only the name. A person's own text is never read as an ID.</summary>
        internal static List<ShownLabel> TellParts(IList<string> labels, Func<string, string> look)
        {
            var amb = Ambiguous(labels, look);
            return labels.Select((x, i) => amb[i] || IsForced(x) ? new ShownLabel((x ?? "").Trim(), "#" + AliasOf(x)) : new ShownLabel(x, null)).ToList();
        }
    }

    /// <summary>QA-06: a person's label as shown on screen: the label itself and, apart from it, the generated ID that tells it
    /// from another one drawn the same (null when none is needed). Full is the whole text (tooltips, accessible names).</summary>
    sealed class ShownLabel
    {
        public readonly string Name, Tag;
        public ShownLabel(string name, string tag) { Name = name ?? ""; Tag = tag; }
        public string Full { get { return Tag == null ? Name : Name + " " + Tag; } }
        public override string ToString() { return Full; }
    }
}
