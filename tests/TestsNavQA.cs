using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    // PERF-01 and UI-01: the parts that need no main window (the interactive suite in tests\interactive drives the real
    // window: pointer saves, navigation timing, readings and alarms during navigation).
    static partial class Runner
    {
        /// <summary>A settings-like page as Pages builds them: sections with rows of labels, switches and inputs.</summary>
        static Page NavQaPage(int sections, int rows, Action<Page> onLayout)
        {
            var p = new Page("General", "Start, tray, shortcuts and data.");
            if (onLayout != null) p.Layout += delegate { onLayout(p); };
            for (int s = 0; s < sections; s++)
            {
                var c = p.Section("Section " + s);
                for (int r = 0; r < rows; r++)
                    c.Row("Setting " + s + "." + r, r % 2 == 0 ? "A longer description of what this setting does, so the label wraps on narrow windows." : null,
                        r % 3 == 0 ? (Control)new TextBox { Text = "value " + r, Width = 200 } : new CheckBox { Text = "", AutoSize = true });
                c.Note("A note under section " + s + ".");
            }
            return p;
        }

        static MethodInfo PageMethod(string name) { return typeof(Page).GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null); }

        /// <summary>PERF-01: building a page does layout work that does not grow with its number of rows (it was laid out
        /// again for every row added: O(rows²)), its first layout happens once it is shown, and a page leaving the window
        /// is not laid out again on the way out. Navigating builds only the page it shows.</summary>
        static void Test_PERF01_NavigationBuildsOnlyNeededPages()
        {
            var counts = new List<int>();
            foreach (var n in new[] { 2, 6, 12 })
            {
                int layouts = 0;
                using (var p = NavQaPage(n, 8, x => layouts++)) { }
                counts.Add(layouts);
            }
            Ok(counts[2] <= 2, "PERF-01: building a 12-section page lays it out at most twice before it is shown (" + string.Join(" / ", counts) + " for 2, 6, 12 sections)");
            Ok(counts[2] <= counts[0] + 1, "PERF-01: the layout work while building does not grow with the number of rows (" + string.Join(" / ", counts) + ")");

            var release = PageMethod("Release"); var hold = PageMethod("Hold");
            Ok(release != null && hold != null, "PERF-01: a page can be held and released (Page.Hold, Page.Release)");
            if (release == null || hold == null) return;
            using (var host = new Form { ClientSize = new Size(900, 700), ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000) })
            {
                var content = new Panel { Dock = DockStyle.Fill };
                host.Controls.Add(content);
                host.Show();
                int layouts = 0;
                var p = NavQaPage(12, 8, x => layouts++);
                int whileBuilding = layouts;
                // as MainForm.Navigate shows a page
                content.SuspendLayout(); content.Controls.Add(p); content.ResumeLayout(true);
                int afterAdd = layouts;
                release.Invoke(p, null); p.Fit();
                int afterRelease = layouts;
                Ok(afterAdd - whileBuilding == 0, "PERF-01: adding a held page to the window does not lay it out (" + (afterAdd - whileBuilding) + ")");
                Ok(afterRelease - afterAdd >= 1 && afterRelease - afterAdd <= 3, "PERF-01: releasing it lays it out once at its final size (" + (afterRelease - afterAdd) + ")");
                // the laid-out page is correct: every card as wide as the content, below each other
                var cards = p.Controls.OfType<Card>().ToList();
                Ok(cards.Count == 12 && cards.All(c => c.Width == p.ContentWidth), "PERF-01: after release every card has the page's content width (" + p.ContentWidth + ")");
                Ok(cards.Zip(cards.Skip(1), (a, b) => b.Top >= a.Bottom).All(x => x) && cards.All(c => c.Height > 40), "PERF-01: after release the cards are laid out below each other with their rows");
                // leaving the window (MainForm.Navigate holds the outgoing page, then removes it)
                int beforeLeave = layouts;
                hold.Invoke(p, null);
                content.SuspendLayout(); content.Controls.Clear(); content.ResumeLayout(true);
                Ok(layouts - beforeLeave == 0, "PERF-01: a held page leaving the window is not laid out again (" + (layouts - beforeLeave) + ")");
                // coming back (a cached page shown again)
                content.SuspendLayout(); content.Controls.Add(p); content.ResumeLayout(true); release.Invoke(p, null);
                Ok(cards.All(c => c.Width == p.ContentWidth) && p.Controls.OfType<Card>().Count() == 12, "PERF-01: shown again, the page is intact and laid out");
                // holding twice and releasing twice is safe (a rebuild while a page is already held)
                hold.Invoke(p, null); hold.Invoke(p, null); release.Invoke(p, null); release.Invoke(p, null);
                int l0 = layouts; p.Controls.OfType<Card>().First().Row("Added later", null, null);
                Ok(layouts > l0, "PERF-01: after any number of holds and releases the page lays out normally again");
                host.Close();
                p.Dispose();
            }
        }

        /// <summary>PERF-01: holding and releasing a page (as navigation does) keeps what the user had there: the text being
        /// edited, the scroll position, which control has the keyboard, and the values of the controls.</summary>
        static void Test_PERF01_DraftsAndNavigationRemainConsistent()
        {
            var release = PageMethod("Release"); var hold = PageMethod("Hold");
            Ok(release != null && hold != null, "PERF-01: a page can be held and released");
            if (release == null || hold == null) return;
            using (var host = new Form { ClientSize = new Size(900, 500), ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000) })
            {
                var content = new Panel { Dock = DockStyle.Fill };
                host.Controls.Add(content);
                host.Show();
                var p = NavQaPage(12, 8, null);
                content.Controls.Add(p); release.Invoke(p, null); p.Fit();
                var box = p.Controls.OfType<Card>().ElementAt(9).Controls.OfType<TextBox>().First();
                box.Text = "a draft that is not saved";
                p.ScrollControlIntoView(box); box.Focus(); Application.DoEvents();
                int scroll = p.VerticalScroll.Value;
                Ok(scroll > 0, "PERF-01: the page is scrolled down to the edited box (" + scroll + ")");
                // away and back, as the sidebar does
                hold.Invoke(p, null);
                content.SuspendLayout(); content.Controls.Clear(); content.ResumeLayout(true);
                content.SuspendLayout(); content.Controls.Add(p); content.ResumeLayout(true);
                release.Invoke(p, null); p.Fit(); Application.DoEvents();
                Ok(box.Text == "a draft that is not saved", "PERF-01: the unsaved text is kept across navigation");
                Ok(!box.IsDisposed && p.Controls.OfType<Card>().ElementAt(9).Controls.Contains(box), "PERF-01: the same control is shown again (not rebuilt)");
                Ok(Math.Abs(p.VerticalScroll.Value - scroll) <= 2, "PERF-01: the scroll position is kept (" + scroll + " → " + p.VerticalScroll.Value + ")");
                host.Close();
                p.Dispose();
            }
        }
    }
}
