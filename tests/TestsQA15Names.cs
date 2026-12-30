using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>QA-01: two people whose labels are different strings but are drawn the same (a font without the characters
    /// draws the same empty box for each) must still be told apart on screen. Each affected person then shows a short
    /// readable ID ("#K7") made from their profile's stable identity, never from their place in the list, their name or
    /// their account; the rest of the name is shortened around it, and in the narrowest place the ID alone is shown.
    /// Labels that already look different are left as they were.</summary>
    static partial class Runner
    {
        static readonly Regex Qa15AliasForm = new Regex(@"^[A-Z][A-Z2-9]+$");

        /// <summary>Two people whose labels differ only in a way the (simulated) font can't draw, and a third, plain one.</summary>
        static AppSettings Qa15NameSettings(bool reversed)
        {
            var s = new AppSettings { SaveHook = () => { } }; s.EnsureDefaults();
            s.MultiEnabled = true;
            s.MainName = "Ben Cole";
            var a = new PersonConfig { Id = "qa15-person-a", Name = "Mia Lee", Source = "demo", Enabled = true };
            var b = new PersonConfig { Id = "qa15-person-b", Name = "Mia Lea", Source = "demo", Enabled = true };
            s.People = reversed ? new List<PersonConfig> { b, a } : new List<PersonConfig> { a, b };
            return s;
        }

        static Bitmap Qa15Draw(string text, Font f)
        {
            var sz = TextRenderer.MeasureText(text, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            var b = new Bitmap(Math.Max(1, sz.Width) + 8, Math.Max(1, sz.Height) + 8);
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                TextRenderer.DrawText(g, text, f, new Point(4, 4), Color.Black, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
            return b;
        }

        /// <summary>Would fail if a pair forced to look the same (whatever fonts the machine has) were shown without an ID, if
        /// the ID came from the list position or the name (reordering, a fresh load or turning someone off would change it), if
        /// it were not readable ASCII or not the same for a person in every place, if it didn't fit, or if a person whose label
        /// looks different from everyone else's got one.</summary>
        static void Test_QA15_Names01_ForcedSame()
        {
            var keepMap = LabelLooks.RenderMap; float keepDpi = OverlayForm.Dpi;
            Theme.Apply(new AppSettings());
            try
            {
                // the simulated font draws "a" and "e" the same: "Mia Lee" and "Mia Lea" look identical, "Ben Cole" does not
                LabelLooks.RenderMap = t => t.Replace('a', 'e');
                var s = Qa15NameSettings(false);
                var labels = PeopleNames.Labels(s);
                var ids = new[] { "", "qa15-person-a", "qa15-person-b" };
                var alias = PeopleNames.Aliases(s);
                Ok(ids.All(i => alias.ContainsKey(i) && Qa15AliasForm.IsMatch(alias[i])), "QA15 names: every person has a readable ASCII ID (" + string.Join(", ", ids.Select(i => alias.ContainsKey(i) ? alias[i] : "?")) + ")");
                Ok(ids.Select(i => alias[i]).Distinct().Count() == ids.Length, "QA15 names: the IDs are all different");
                Ok(ids.All(i => !alias[i].Contains("qa15") && !alias[i].Contains("MIA")), "QA15 names: the ID shows neither the profile's internal ID nor the name");

                // the same ID after reordering, a fresh load and turning a person off
                var r = PeopleNames.Aliases(Qa15NameSettings(true));
                Ok(ids.All(i => r[i] == alias[i]), "QA15 names: reordering the people keeps every person's ID");
                var off = Qa15NameSettings(false); off.People[1].Enabled = false;
                Ok(ids.All(i => PeopleNames.Aliases(off)[i] == alias[i]), "QA15 names: turning a person off keeps every person's ID");
                var renamed = Qa15NameSettings(false); renamed.People[0].Name = "Someone Else";
                Ok(ids.All(i => PeopleNames.Aliases(renamed)[i] == alias[i]), "QA15 names: renaming a person keeps every person's ID (it isn't made from the name)");

                using (var f = new Font("Segoe UI", 8.5f))
                {
                    Ok(LabelLooks.Same(labels["qa15-person-a"], labels["qa15-person-b"], f) && !LabelLooks.Same(labels[""], labels["qa15-person-a"], f),
                        "QA15 names: the simulated font draws the two Mia labels the same and Ben's differently");
                    // the screens' full labels (Person: list, heading, overlay rows, alarms, People page)
                    var shown = PeopleNames.Shown(s, ids, f);
                    Eq("Ben Cole", shown[""], "QA15 names: the plain label is unchanged");
                    Eq("Mia Lee #" + alias["qa15-person-a"], shown["qa15-person-a"], "QA15 names: person A's label carries A's ID");
                    Eq("Mia Lea #" + alias["qa15-person-b"], shown["qa15-person-b"], "QA15 names: person B's label carries B's ID");
                    var shownR = PeopleNames.Shown(Qa15NameSettings(true), ids, f);
                    Ok(ids.All(i => shownR[i] == shown[i]), "QA15 names: after reordering each person keeps the same shown label");

                    // the Dashboard's Person: list follows (it is drawn with its own font)
                    using (var pick = new DarkCombo())
                    {
                        foreach (var i in ids) pick.Items.Add(new UiItem(i, labels[i]));
                        pick.SelectedIndex = 2;
                        MainForm.RelabelPicker(pick, s);
                        var texts = pick.Items.Cast<UiItem>().Select(x => x.Text).ToList();
                        Ok(texts[0] == "Ben Cole" && texts[1].EndsWith("#" + alias["qa15-person-a"]) && texts[2].EndsWith("#" + alias["qa15-person-b"]) && pick.SelectedIndex == 2,
                            "QA15 names: the Person: list shows the IDs and keeps the chosen person (" + string.Join(" | ", texts) + ")");
                    }
                }

                // both sidebar widths at every scale: the ID is kept whole, the name shortened around it, the ID alone when narrow
                var set = ids.Select(i => labels[i]).ToList();
                foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
                {
                    OverlayForm.Dpi = dpi;
                    using (var small = new Font("Segoe UI", 8.5f * dpi))
                    using (var b0 = new Bitmap(10, 10)) using (var g0 = Graphics.FromImage(b0))
                    {
                        var rc = new RectangleF(Theme.S(8), Theme.S(4), Theme.S(68) - Theme.S(16), Theme.S(80));
                        Rectangle cap, val, arr;
                        SideCard.FoldedLayout(rc, true, out cap, out val, out arr);
                        var open = SideCard.OpenTextRect(SideCard.OpenCaptionRect(Theme.S(18), Theme.S(240) - Theme.S(36)));
                        foreach (var w in new[] { cap.Width, open.Width })
                        {
                            var map = LabelLooks.RenderMap;
                            LabelLooks.RenderMap = null; PeopleNames.Labels(s); SideCard.ClearCache(); // the labels are made again (as on every relabel)
                            var plain = SideCard.FitAll(g0, set, small, w);
                            LabelLooks.RenderMap = map; PeopleNames.Labels(s); SideCard.ClearCache();
                            var fit = SideCard.FitAll(g0, set, small, w);
                            string at = "QA15 names " + dpi + "x/" + w + "px [" + string.Join(" | ", fit) + "]: ";
                            Eq(plain[0], fit[0], at + "Ben's label is as without the look-alikes");
                            Ok(plain.All(x => !x.Contains("#")), at + "with a font that draws them differently, no ID is added (" + string.Join(" | ", plain) + ")");
                            for (int k = 1; k < 3; k++)
                            {
                                string tag = "#" + alias[ids[k]];
                                Ok(fit[k].EndsWith(tag), at + "person " + k + " shows their own ID " + tag);
                                Ok(TextRenderer.MeasureText(g0, fit[k], small, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width <= w, at + "'" + fit[k] + "' fits");
                            }
                            Ok(!LabelLooks.Same(fit[1], fit[2], small), at + "the two Mia labels look different in the simulated font");
                        }
                    }
                }
            }
            finally { LabelLooks.RenderMap = keepMap; OverlayForm.Dpi = keepDpi; SideCard.ClearCache(); }

            // control: with a font that draws them differently, nothing is added
            var c = Qa15NameSettings(false);
            using (var f = new Font("Segoe UI", 8.5f))
            {
                var shown = PeopleNames.Shown(c, new[] { "", "qa15-person-a", "qa15-person-b" }, f);
                Ok(shown[""] == "Ben Cole" && shown["qa15-person-a"] == "Mia Lee" && shown["qa15-person-b"] == "Mia Lea", "QA15 names control: labels that look different are left as they are");
            }
        }

        /// <summary>Would fail if two labels that this machine really draws the same (characters from the Supplementary Private
        /// Use Area, which no font draws: every machine shows the same box for each) were drawn the same in either sidebar
        /// width, as found by drawing them with the window's own sidebar code, or if the IDs were not drawn in full.</summary>
        static void Test_QA15_Names02_RealRendering()
        {
            float keepDpi = OverlayForm.Dpi;
            var s = new AppSettings { SaveHook = () => { } }; s.EnsureDefaults(); s.MultiEnabled = true; s.MainName = "Ben Cole";
            s.People = new List<PersonConfig> {
                new PersonConfig { Id = "qa15-pua-a", Name = "\U000F0001\U000F0002", Source = "demo", Enabled = true },
                new PersonConfig { Id = "qa15-pua-b", Name = "\U000F0001\U000F0003", Source = "demo", Enabled = true } };
            var labels = PeopleNames.Labels(s);
            var alias = PeopleNames.Aliases(s);
            var set = new[] { labels[""], labels["qa15-pua-a"], labels["qa15-pua-b"] };
            try
            {
                foreach (float dpi in new[] { 1f, 2f })
                {
                    OverlayForm.Dpi = dpi;
                    using (var small = new Font("Segoe UI", 8.5f * dpi))
                    using (var big = new Font("Segoe UI Semibold", 12f * dpi))
                    {
                        using (Bitmap x = Qa15Draw(set[1], small), y = Qa15Draw(set[2], small))
                            Ok(Mp8Ink(x).Select(p => p.X + "," + p.Y).SequenceEqual(Mp8Ink(y).Select(p => p.X + "," + p.Y)), "QA15 real " + dpi + "x: this machine draws the two raw labels the same (the case to fix)");
                        SideCard.ClearCache();
                        int side = Theme.S(68);
                        var rc = new RectangleF(Theme.S(8), Theme.S(4), side - Theme.S(16), Theme.S(80));
                        var looks = new List<string>();
                        foreach (var label in set)
                            using (var b = new Bitmap(side, Theme.S(90))) using (var g = Graphics.FromImage(b))
                            {
                                g.Clear(Color.White);
                                SideCard.DrawFolded(g, rc, label, set, "", null, small, big, Color.Black, Color.White);
                                looks.Add(string.Join(";", Mp8Ink(b).Select(p => p.X + "," + p.Y)));
                            }
                        Ok(looks.Distinct().Count() == 3, "QA15 real " + dpi + "x folded: every label looks different");
                        int sw = Theme.S(240);
                        var lr = SideCard.OpenCaptionRect(Theme.S(18), sw - Theme.S(36));
                        var olooks = new List<string>();
                        foreach (var label in set)
                            using (var b = new Bitmap(sw, Theme.S(90))) using (var g = Graphics.FromImage(b))
                            {
                                g.Clear(Color.White);
                                SideCard.DrawOpenCaption(g, lr, label, set, small, Color.Black);
                                olooks.Add(string.Join(";", Mp8Ink(b).Select(p => p.X + "," + p.Y)));
                            }
                        Ok(olooks.Distinct().Count() == 3, "QA15 real " + dpi + "x open: every label looks different");
                        using (var b0 = new Bitmap(10, 10)) using (var g0 = Graphics.FromImage(b0))
                        {
                            var fit = SideCard.FitAll(g0, set, small, SideCard.OpenTextRect(lr).Width);
                            Ok(fit[1].EndsWith("#" + alias["qa15-pua-a"]) && fit[2].EndsWith("#" + alias["qa15-pua-b"]) && fit[0] == "Ben Cole",
                                "QA15 real " + dpi + "x open: the two get their IDs, Ben doesn't (" + string.Join(" | ", fit) + ")");
                        }
                    }
                }
            }
            finally { OverlayForm.Dpi = keepDpi; SideCard.ClearCache(); }
        }

        /// <summary>Would fail if a person carried an ID in the main window but not on the overlay (or the reverse) when only
        /// one of the two draws their names the same: in the Sandbox the window font has no Chinese characters (two boxes,
        /// "#KZ" and "#E3") while the overlay draws 李小龍 and 李小明 properly, so without the ID there the overlay's rows
        /// could not be matched to the window. The overlay counts only while it is on; names that look different everywhere
        /// get no ID.</summary>
        static void Test_QA15_Names03_SameIdOnEverySurface()
        {
            var keepWin = LabelLooks.WindowMap; var keepShape = LabelLooks.ShapeMap;
            Theme.Apply(new AppSettings());
            try
            {
                var s = Qa15NameSettings(false); s.OvEnabled = true; s.OvFontText = "Segoe UI"; s.OvBoldText = true;
                var ids = new List<string> { "", "qa15-person-a", "qa15-person-b" };
                var al = PeopleNames.Aliases(s);
                var fam = new FontFamily("Segoe UI");
                Func<string, string> shape = x => LabelLooks.PathLook(x, fam, (int)FontStyle.Bold, 14f);
                Func<Dictionary<string, string>, string> show = d => string.Join(" | ", ids.Select(i => d[i]));
                Action<string, bool> check = (what, tagged) =>
                {
                    var win = PeopleNames.Shown(s, ids, Theme.Base);
                    var ov = PeopleNames.Shown(s, ids, shape);
                    foreach (var pair in new[] { new { n = "window", d = win }, new { n = "overlay", d = ov } })
                    {
                        if (pair.n == "overlay" && !s.OvEnabled) continue; // no overlay rows are shown
                    {
                        Ok(pair.d["qa15-person-a"] == (tagged ? "Mia Lee #" + al["qa15-person-a"] : "Mia Lee") && pair.d["qa15-person-b"] == (tagged ? "Mia Lea #" + al["qa15-person-b"] : "Mia Lea"),
                            "QA15 names 3: " + what + ": the " + pair.n + " shows " + (tagged ? "each look-alike person's ID" : "the names alone") + " (" + show(pair.d) + ")");
                        Ok(pair.d[""] == "Ben Cole", "QA15 names 3: " + what + ": the " + pair.n + " shows the distinct main name alone (" + pair.d[""] + ")");
                    }
                    }
                    using (var bmp = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bmp))
                    {
                        var labels = PeopleNames.Labels(s); var list = ids.Select(i => labels[i]).ToList();
                        var fit = SideCard.FitAll(g, list, Theme.Base, 400);
                        Ok(fit[1].Contains("#" + al["qa15-person-a"]) == tagged && fit[2].Contains("#" + al["qa15-person-b"]) == tagged && !fit[0].Contains("#"),
                            "QA15 names 3: " + what + ": the sidebar agrees (" + string.Join(" | ", fit) + ")");
                    }
                };
                LabelLooks.WindowMap = null; LabelLooks.ShapeMap = null;
                check("drawn differently everywhere", false);
                LabelLooks.WindowMap = x => x.Replace('a', 'e');
                check("the same in the window font only", true);
                LabelLooks.WindowMap = null; LabelLooks.ShapeMap = x => x.Replace('a', 'e');
                check("the same on the overlay only", true);
                s.OvEnabled = false;
                check("the same on the overlay only, overlay off", false);
            }
            finally { LabelLooks.WindowMap = keepWin; LabelLooks.ShapeMap = keepShape; }
        }
    }
}
