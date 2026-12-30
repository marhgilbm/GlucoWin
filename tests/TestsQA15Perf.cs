using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>QA-03: the first visit to General or People paused the window for about 500 to 600 ms. A profile of the cold
    /// visits (the harness's own sampler, broken down by navigation step) put most of it in laying out: each section's
    /// card (a table) was laid out again for every row added while the page was built, at a width that was not the page's,
    /// and again when the page got its real width. The page's own layout was already held until it is shown (PERF-01);
    /// its section cards are now held with it and each is laid out once, when the page is shown at its size. Counted, not
    /// timed: no stopwatch.</summary>
    static partial class Runner
    {
        static Page Qa15PerfPage(Dictionary<Control, int> layouts, int sections, int rows)
        {
            var p = new Page("Settings", "A page built like General and People.");
            for (int s = 0; s < sections; s++)
            {
                var c = p.Section("Section " + s);
                c.Layout += (o, e) => { int n; layouts.TryGetValue(c, out n); layouts[c] = n + 1; };
                layouts[c] = 0;
                for (int r = 0; r < rows; r++) c.Row("Row " + r, r % 2 == 0 ? "A description long enough to wrap onto a second line when the card is narrow." : null, new TextBox { Width = Theme.S(220) });
            }
            return p;
        }

        static List<Rectangle> Qa15Bounds(Control root)
        {
            var l = new List<Rectangle>();
            Action<Control> walk = null;
            walk = c => { foreach (Control k in c.Controls) { l.Add(k.Bounds); walk(k); } };
            walk(root);
            return l;
        }

        /// <summary>Would fail if a section card were laid out while its page is being built, if showing the page laid a card
        /// out more than once, or if the result were not a finished layout (laying everything out again moves nothing) at the
        /// page's content width, with each card's rows one below the other.</summary>
        static void Test_QA15_Perf01_PageLaidOutOnce()
        {
            Theme.Apply(new AppSettings());
            var layouts = new Dictionary<Control, int>();
            var page = Qa15PerfPage(layouts, 6, 8);
            int during = layouts.Values.Sum();
            Eq(0, during, "QA15 perf: no section card is laid out while its page is built (" + during + " card layouts)");

            using (var host = new Form { ClientSize = new Size(1100, 700) })
            {
                var content = new Panel { Dock = DockStyle.Fill };
                host.Controls.Add(content);
                foreach (var k in layouts.Keys.ToList()) layouts[k] = 0;
                // as MainForm.Navigate shows a page
                content.SuspendLayout();
                content.Controls.Add(page);
                content.ResumeLayout(true);
                page.Release();
                page.Fit();
                int most = layouts.Values.Max();
                Ok(most <= 1, "QA15 perf: showing the page lays each card out at most once (most " + most + ", total " + layouts.Values.Sum() + " for " + layouts.Count + " cards)");

                int w = page.ContentWidth;
                var cards = layouts.Keys.ToList();
                Ok(cards.All(c => c.Width == w), "QA15 perf: every card has the page's content width " + w + " (" + string.Join(", ", cards.Select(c => c.Width)) + ")");
                foreach (var c in cards)
                {
                    var tops = c.Controls.Cast<Control>().Where(x => c is TableLayoutPanel && ((TableLayoutPanel)c).GetColumn(x) == 0).OrderBy(x => ((TableLayoutPanel)c).GetRow(x)).ToList();
                    bool stacked = true;
                    for (int i = 1; i < tops.Count; i++) if (tops[i].Top < tops[i - 1].Bottom) stacked = false;
                    Ok(stacked && c.Height >= tops.Sum(x => x.Height), "QA15 perf: card '" + cards.IndexOf(c) + "' has its rows one below the other and is tall enough for them (" + c.Height + ")");
                }
                var before = Qa15Bounds(page);
                foreach (var c in cards) c.PerformLayout();
                page.PerformLayout();
                var after = Qa15Bounds(page);
                Ok(before.SequenceEqual(after), "QA15 perf: laying everything out again moves nothing (the layout shown is finished)");

                // a section added to a page already shown is laid out normally
                foreach (var k in layouts.Keys.ToList()) layouts[k] = 0;
                var late = page.Section("Added later");
                int lateLayouts = 0; late.Layout += (o, e) => lateLayouts++;
                late.Row("Late row", null, new TextBox());
                Ok(lateLayouts > 0 && late.Width == page.ContentWidth, "QA15 perf: a section added to a page already shown is laid out at once (" + lateLayouts + " layouts, width " + late.Width + ")");

                // leaving and coming back: held again, released again, still finished
                page.Hold();
                page.Release();
                Ok(Qa15Bounds(page).Take(before.Count).SequenceEqual(before), "QA15 perf: holding and releasing the page again keeps the same layout");
            }
            page.Dispose();
        }

        /// <summary>Would fail if painting the background behind something inside a card (each transparent label inside it asks
        /// for this when it paints) still redrew the page background and the card's whole rounded shape, or if the quick way
        /// painted different pixels from the full one. In the Sandbox profile this was the largest cost of the first visit to
        /// General and People. A translucent card (Appearance > card opacity under 100 %) and an area that touches the card's
        /// edge keep the full painting.</summary>
        static void Test_QA15_Perf02_CardInteriorPaint()
        {
            int keepAlpha = Theme.CardAlpha;
            try
            {
              foreach (var style in new[] { "", "mecha" })
              {
                var st = new AppSettings(); if (style != "") st.UiStyle = style;
                Theme.Apply(st);
                var paint = typeof(Control).GetMethod("OnPaintBackground", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Func<Card, Rectangle, Bitmap> draw = (c, clip) =>
                {
                    var b = new Bitmap(c.Width, c.Height);
                    using (var g = Graphics.FromImage(b))
                    {
                        g.Clear(Color.Magenta);
                        g.SetClip(clip);
                        paint.Invoke(c, new object[] { new PaintEventArgs(g, clip) });
                    }
                    return b;
                };
                Func<Bitmap, Bitmap, Rectangle, int> differ = (a, b, r) =>
                {
                    int n = 0;
                    for (int y = r.Top; y < r.Bottom; y++) for (int x = r.Left; x < r.Right; x++) if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb()) n++;
                    return n;
                };
                foreach (var alpha in new[] { 255, 150 })
                {
                    if (style == "mecha" && alpha != 255) continue; // the Mecha style keeps its cards opaque
                    Theme.CardAlpha = alpha;
                    using (var host = new Panel { Size = new Size(700, 400), BackColor = Color.FromArgb(20, 30, 40) })
                    using (var c = new Card { AutoSize = false, Size = new Size(600, 300) })
                    {
                        host.Controls.Add(c);
                        var whole = new Rectangle(0, 0, 600, 300);
                        var inner = new Rectangle(120, 40, 240, 30);      // a label's place well inside the card
                        var edge = new Rectangle(0, 0, 160, 40);           // touches the rounded corner
                        long f0 = Card.FullPaints;
                        using (var full = draw(c, whole))
                        {
                            long f1 = Card.FullPaints;
                            using (var quick = draw(c, inner))
                            {
                                long f2 = Card.FullPaints;
                                using (var corner = draw(c, edge))
                                {
                                    long f3 = Card.FullPaints;
                                    string at = "QA15 perf 2 (" + (style == "" ? "default style" : style) + ", card opacity " + alpha + "): ";
                                    Ok(f1 - f0 == 1, at + "the whole card is painted in full (" + (f1 - f0) + ")");
                                    if (alpha == 255) Ok(f2 - f1 == 0, at + "the area of a label inside the card is filled without redrawing the page and the card's shape (" + (f2 - f1) + " full paints)");
                                    else Ok(f2 - f1 == 1, at + "a translucent card is still painted in full behind a label (" + (f2 - f1) + ")");
                                    Ok(f3 - f2 == 1, at + "an area touching the card's rounded edge is painted in full (" + (f3 - f2) + ")");
                                    int d1 = differ(full, quick, inner), d2 = differ(full, corner, edge);
                                    Ok(d1 == 0, at + "the label's area has exactly the pixels of the full painting (" + d1 + " differ)");
                                    Ok(d2 == 0, at + "the corner area has exactly the pixels of the full painting (" + d2 + " differ)");
                                }
                            }
                        }
                    }
                }
              }
            }
            finally { Theme.CardAlpha = keepAlpha; Theme.Apply(new AppSettings()); }
        }
    }
}
