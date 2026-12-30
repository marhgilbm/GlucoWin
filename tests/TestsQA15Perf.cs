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
    }
}
