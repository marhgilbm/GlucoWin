using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>v2.10.15 final review fixes: QA-06 (a long name never hides its generated ID), GLO-02 (the Readings
    /// definition fits both raw values and counts) and AGP-02 (a full AGP data table on two pages when readable).</summary>
    static partial class Runner
    {
        const string Qa06Prefix = "Dr. A&B Very long patient name for the clinic visit ";

        /// <summary>The main person, two people whose long labels differ only in their last character (drawn alike by the
        /// test's font map) and a person whose own name ends in what looks like another person's ID.</summary>
        static AppSettings Qa06Settings()
        {
            var s = new AppSettings { SaveHook = () => { } }; s.EnsureDefaults();
            s.MultiEnabled = true; s.OvEnabled = false;
            s.MainName = "Ben Cole";
            s.People = new List<PersonConfig> {
                new PersonConfig { Id = "qa06-person-a", Name = Qa06Prefix + "\u674E\u5C0F\u9F8D", Source = "demo", Enabled = true },
                new PersonConfig { Id = "qa06-person-b", Name = Qa06Prefix + "\u674E\u5C0F\u660E", Source = "demo", Enabled = true },
                new PersonConfig { Id = "qa06-literal", Name = "x", Source = "demo", Enabled = true } };
            // the control: a person's own name that ends in " #" + another person's generated ID
            s.People[2].Name = "Very long patient name for the clinic visit #" + PeopleNames.Aliases(s)["qa06-person-a"];
            return s;
        }

        /// <summary>Which pixels differ clearly from the background.</summary>
        static bool[,] Qa06Mask(Bitmap b, Color bg)
        {
            var m = new bool[b.Width, b.Height];
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                {
                    var c = b.GetPixel(x, y);
                    m[x, y] = Math.Abs(c.R - bg.R) + Math.Abs(c.G - bg.G) + Math.Abs(c.B - bg.B) > 90;
                }
            return m;
        }

        /// <summary>The ID as the font draws it (fg on bg), cut to its inked box.</summary>
        static bool[,] Qa06Needle(string tag, Font f, Color fg, Color bg) { return Qa06Needle(tag, f, fg, bg, true); }

        static bool[,] Qa06Needle(string tag, Font f, Color fg, Color bg, bool withBg)
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            var sz = TextRenderer.MeasureText(tag, f, new Size(int.MaxValue, int.MaxValue), flags);
            using (var b = new Bitmap(sz.Width + 12, sz.Height + 12))
            {
                using (var g = Graphics.FromImage(b)) { g.Clear(bg); if (withBg) TextRenderer.DrawText(g, tag, f, new Point(6, 6), fg, bg, flags); else TextRenderer.DrawText(g, tag, f, new Point(6, 6), fg, flags); }
                var m = Qa06Mask(b, bg);
                int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
                for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) if (m[x, y]) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
                if (x1 < 0) return new bool[0, 0];
                var n = new bool[x1 - x0 + 1, y1 - y0 + 1];
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) n[x - x0, y - y0] = m[x, y];
                return n;
            }
        }

        /// <summary>Whether the whole ID is drawn inside within (at most 4 % of its box may differ: edge pixels).</summary>
        static bool Qa06Finds(Bitmap hay, Color bg, bool[,] needle, Rectangle within)
        {
            int nw = needle.GetLength(0), nh = needle.GetLength(1);
            if (nw == 0) return false;
            var m = Qa06Mask(hay, bg);
            int allowed = Math.Max(1, nw * nh * 4 / 100);
            var r = Rectangle.Intersect(within, new Rectangle(0, 0, hay.Width, hay.Height));
            for (int y = r.Top; y + nh <= r.Bottom; y++)
                for (int x = r.Left; x + nw <= r.Right; x++)
                {
                    int bad = 0;
                    for (int j = 0; j < nh && bad <= allowed; j++)
                        for (int i = 0; i < nw && bad <= allowed; i++)
                            if (m[x + i, y + j] != needle[i, j]) bad++;
                    if (bad <= allowed) return true;
                }
            return false;
        }

        static bool Qa06SamePixels(Bitmap a, Bitmap b)
        {
            if (a.Width != b.Width || a.Height != b.Height) return false;
            for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++) if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
            return true;
        }

        /// <summary>Whether the whole tag is drawn inside within, drawn with or without a background colour.</summary>
        static bool Qa06FindsTag(Bitmap hay, string tag, Font f, Color fg, Color bg, Rectangle within)
        {
            return Qa06Finds(hay, bg, Qa06Needle(tag, f, fg, bg, false), within) || Qa06Finds(hay, bg, Qa06Needle(tag, f, fg, bg, true), within);
        }

        static readonly MethodInfo Qa06DrawItem = typeof(DarkCombo).GetMethod("OnDrawItem", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>Draws item i of the picker through its own OnDrawItem, in the open list (closed = false) or the closed box.</summary>
        static Bitmap Qa06DrawPick(DarkCombo pick, int i, bool closed, out Rectangle bounds)
        {
            bounds = closed ? new Rectangle(3, 3, pick.ClientSize.Width - 6, pick.ItemHeight) : new Rectangle(0, 0, pick.DropDownWidth - 2, pick.ItemHeight);
            var b = new Bitmap(pick.Width + 400, pick.ItemHeight + 8);
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                Qa06DrawItem.Invoke(pick, new object[] { new DrawItemEventArgs(g, pick.Font, bounds, i, closed ? DrawItemState.ComboBoxEdit : DrawItemState.None) });
            }
            return b;
        }

        /// <summary>QA-06. Would fail if a long name pushed its generated ID out of sight or under the arrow in the open or
        /// closed Person: list, in a narrow list, with a longer ID, in the Dashboard heading, the sidebar (both widths) or the
        /// alarm window; if the two people's visible IDs were not whole, different and their own; if the item drawn were not
        /// exactly the fitted text (clipped); if a literal "&" were lost; if a person's own "#…" were taken for an ID; or if a
        /// very long name made the fitting unbounded.</summary>
        static void Test_QA15Final_Qa06_LongNamesKeepWholeIds()
        {
            var keepWin = LabelLooks.WindowMap;
            Theme.Apply(new AppSettings());
            try
            {
                // the simulated window font draws the two endings alike (any machine, any fonts)
                LabelLooks.WindowMap = t => t.Replace('\u9F8D', '\u660E');
                SideCard.ClearCache();
                var s = Qa06Settings();
                var alias = PeopleNames.Aliases(s);
                var keys = new[] { "", "qa06-person-a", "qa06-person-b", "qa06-literal" };
                var parts = PeopleNames.ShownParts(s, keys, Theme.Base);
                foreach (var k in new[] { "qa06-person-a", "qa06-person-b" })
                    Ok(parts[k].Tag == "#" + alias[k] && parts[k].Name == PeopleNames.Pick(PeopleNames.Labels(s), k),
                        "QA06: " + k + " carries its own ID apart from its name (" + parts[k].Tag + ")");
                Ok(parts["qa06-literal"].Tag == null && parts["qa06-literal"].Name == s.People[2].Name,
                    "QA06: a person's own trailing '#" + alias["qa06-person-a"] + "' is part of the name, not a generated ID");
                Ok(parts[""].Tag == null, "QA06: the main person, drawn differently, gets no ID");

                // the Person: list: open and closed, the normal 240 width and a narrow one
                foreach (int width in new[] { 240, 110 })
                    using (var host = new Form())
                    {
                        var pick = new DarkCombo { Width = Theme.S(width) };
                        host.Controls.Add(pick);
                        var hnd = pick.Handle;
                        foreach (var k in keys) pick.Items.Add(new UiItem(k, PeopleNames.Pick(PeopleNames.Labels(s), k)));
                        pick.SelectedIndex = 1;
                        MainForm.RelabelPicker(pick, s);
                        // a longer generated ID (as when two short IDs would be the same)
                        pick.Items.Add(new PersonItem("qa06-longer", new ShownLabel(s.People[0].Name, "#KZ7QW")));
                        for (int i = 0; i < pick.Items.Count; i++)
                        {
                            var it = pick.Items[i] as UiItem;
                            Ok(it.Key == (i < keys.Length ? keys[i] : "qa06-longer"), "QA06: the list keeps its keys and order");
                        }
                        foreach (bool closed in new[] { false, true })
                        {
                            var seen = new List<string>();
                            for (int i = 0; i < pick.Items.Count; i++)
                            {
                                var it = pick.Items[i] as UiItem;
                                string w = "QA06 picker " + width + (closed ? " closed" : " open") + " '" + it.Key + "': ";
                                var pi = it as PersonItem;
                                if (it.Key == "" || it.Key == "qa06-literal")
                                {
                                    Ok(pi == null || pi.Tag == null, w + "no generated ID");
                                    continue;
                                }
                                Ok(pi != null && pi.Tag != null, w + "the item carries its ID apart from its name");
                                if (pi == null || pi.Tag == null) continue;
                                if (it.Key != "qa06-longer") Ok(pi.Tag == "#" + alias[it.Key], w + "the ID is this person's own");
                                Ok(pi.Text == pi.Name + " " + pi.Tag, w + "the accessible text is the whole label with its ID");
                                Rectangle bounds;
                                using (var drawn = Qa06DrawPick(pick, i, closed, out bounds))
                                {
                                    var area = pick.TextArea(bounds, closed);
                                    string vis = DarkCombo.PersonText(pi, pick.Font, area.Width);
                                    Ok(vis.EndsWith(" " + pi.Tag) || vis == pi.Tag, w + "the visible text ends in the whole ID ('" + vis + "')");
                                    Ok(DarkCombo.Measure(vis, pick.Font) <= area.Width, w + "the visible text fits before the arrow");
                                    if (width == 240 && !closed) Ok(vis.Contains("A&B"), w + "a literal '&' stays ('" + vis + "')");
                                    if (it.Key != "qa06-longer") seen.Add(vis);
                                    // what was painted is exactly the fitted text, unclipped
                                    using (var want = new Bitmap(drawn.Width, drawn.Height))
                                    {
                                        using (var g = Graphics.FromImage(want))
                                        {
                                            g.Clear(Color.White);
                                            using (var bb = new SolidBrush(Theme.Input)) g.FillRectangle(bb, bounds);
                                            TextRenderer.DrawText(g, vis, pick.Font, new Rectangle(area.X, area.Y, 4000, area.Height), Theme.Fg, DarkCombo.MiddleFlags);
                                        }
                                        Ok(Qa06SamePixels(drawn, want), w + "the item is drawn whole, nothing clipped");
                                    }
                                    Ok(Qa06FindsTag(drawn, pi.Tag, pick.Font, Theme.Fg, Theme.Input, area),
                                        w + "the whole ID is painted inside the text area, clear of the arrow");
                                }
                            }
                            Ok(seen.Count == 2 && seen[0] != seen[1], "QA06 picker " + width + (closed ? " closed" : " open") + ": the two people look different (" + string.Join(" | ", seen) + ")");
                        }
                    }

                // the Dashboard heading, in the room left before the next block
                using (var hf = Theme.Semi(14f))
                    foreach (int room in new[] { Theme.S(260), Theme.S(90) })
                        foreach (var k in new[] { "qa06-person-a", "qa06-person-b" })
                        {
                            string w = "QA06 heading " + room + " '" + k + "': ";
                            string vis = MainForm.HeadingText(parts[k], hf, room);
                            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                            int vw = TextRenderer.MeasureText(vis, hf, new Size(int.MaxValue, int.MaxValue), flags).Width;
                            Ok(vw <= room && (vis.EndsWith(" " + parts[k].Tag) || vis == parts[k].Tag), w + "fits with its whole ID ('" + vis + "', " + vw + " of " + room + ")");
                            using (var b = new Bitmap(room + 200, hf.Height + 12))
                            {
                                using (var g = Graphics.FromImage(b)) { g.Clear(Theme.Card); TextRenderer.DrawText(g, vis, hf, new Point(0, 4), Theme.Accent, flags); }
                                Ok(Qa06FindsTag(b, parts[k].Tag, hf, Theme.Accent, Theme.Card, new Rectangle(0, 0, room, b.Height)), w + "the ID is painted inside the room");
                            }
                        }

                // the sidebar, folded and open, through its own drawing
                var labels = new List<string> { PeopleNames.Pick(PeopleNames.Labels(s), ""), s.People[0].Name.Trim(), s.People[1].Name.Trim(), s.People[2].Name.Trim() };
                using (var small = new Font("Segoe UI", 8.5f))
                using (var big = new Font("Segoe UI Semibold", 12f))
                    foreach (var k in new[] { 1, 2 })
                    {
                        string tag = "#" + alias[k == 1 ? "qa06-person-a" : "qa06-person-b"];
                        int side = Theme.S(68);
                        var rc = new RectangleF(Theme.S(8), Theme.S(4), side - Theme.S(16), Theme.S(80));
                        Rectangle cap, val, arr;
                        SideCard.FoldedLayout(rc, true, out cap, out val, out arr);
                        using (var b = new Bitmap(side, Theme.S(90)))
                        using (var g = Graphics.FromImage(b))
                        {
                            g.Clear(Color.White);
                            SideCard.DrawFolded(g, rc, labels[k], labels, "", null, small, big, Color.Black, Color.White);
                            Ok(Qa06FindsTag(b, tag, small, Color.Black, Color.White, cap), "QA06 sidebar folded '" + labels[k].Substring(labels[k].Length - 1) + "': the whole ID inside the caption");
                        }
                        int open = Theme.S(240);
                        var lr = SideCard.OpenCaptionRect(Theme.S(18), open - Theme.S(36));
                        using (var b = new Bitmap(open, Theme.S(90)))
                        using (var g = Graphics.FromImage(b))
                        {
                            g.Clear(Color.White);
                            SideCard.DrawOpenCaption(g, lr, labels[k], labels, small, Color.Black);
                            Ok(Qa06FindsTag(b, tag, small, Color.Black, Color.White, lr), "QA06 sidebar open '" + labels[k].Substring(labels[k].Length - 1) + "': the whole ID inside the caption");
                        }
                    }

                // the alarm window's owner line
                var r = new Reading { Time = Gl.Now(), Mgdl = 62, Rate = -1 };
                foreach (var k in new[] { "qa06-person-a", "qa06-person-b" })
                    using (var f = new AlarmForm(s, m => { }, AlarmTypes.Low, r, s.Alarm(AlarmTypes.Low), parts[k].Full, null))
                    {
                        f.SetWho(parts[k]);
                        var who = f.WhoLabel;
                        who.UseCompatibleTextRendering = false; // as the app draws every label (Program.cs)
                        string w = "QA06 alarm '" + k + "': ";
                        Ok(who.AccessibleName == parts[k].Full, w + "the accessible name is the whole label with its ID");
                        Ok(!who.UseMnemonic && who.Text.Contains("&"), w + "a literal '&' stays");
                        Ok(who.PreferredSize.Width <= Theme.S(420) + who.Padding.Horizontal + 2, w + "the line stays inside the window's text width (" + who.PreferredSize.Width + ")");
                        Ok(who.Text.EndsWith(" " + parts[k].Tag), w + "the line ends in the whole ID ('" + who.Text + "')");
                        who.Size = who.PreferredSize;
                        using (var b = new Bitmap(who.Width, who.Height))
                        {
                            who.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
                            Ok(Qa06FindsTag(b, parts[k].Tag, who.Font, who.ForeColor, who.BackColor, new Rectangle(0, 0, b.Width, b.Height)), w + "the ID is painted");
                        }
                    }

                // the People page: each person's section title shows the name as typed (a literal "&") with its whole ID; the title wraps
                using (var page = new Page("People", null))
                {
                    page.Width = Theme.S(600);
                    var sec = typeof(Page).GetMethods().Where(m => m.Name == "Section").OrderByDescending(m => m.GetParameters().Length).First();
                    object[] args = sec.GetParameters().Length == 2 ? new object[] { parts["qa06-person-a"].Full, true } : new object[] { parts["qa06-person-a"].Full };
                    sec.Invoke(page, args);
                    var title = page.Controls.OfType<Label>().LastOrDefault();
                    Ok(title != null && !title.UseMnemonic && title.Text == parts["qa06-person-a"].Full, "QA06 People: the section title is the whole label with its ID, its & shown as typed");
                    string src = System.IO.File.ReadAllText(@"src\Pages.cs");
                    Ok(src.Contains("var c = tags.Section(p, pc.Id, title);") && System.IO.File.ReadAllText(@"src\PeopleTagView.cs").Contains("p.Section(title + Tag(id), true)"), "QA06 People: each person's section uses the literal title"); // QA-11: built through PeopleTagView
                    if (title != null)
                    {
                        title.UseCompatibleTextRendering = false;
                        var wrapped = title.GetPreferredSize(new Size(Theme.S(300), 0));
                        Ok(wrapped.Width <= Theme.S(300) && wrapped.Height > title.Font.Height + 2, "QA06 People: a long title wraps within the page rather than being cut (" + wrapped + ")");
                    }
                }

                // bounded work for a very long name
                var huge = new PersonItem("qa06-huge", new ShownLabel(string.Concat(Enumerable.Repeat("Name ", 2000)), "#KZ"));
                var sw = Stopwatch.StartNew();
                string hv = DarkCombo.PersonText(huge, Theme.Base, Theme.S(220));
                sw.Stop();
                Ok(hv.EndsWith(" #KZ") && DarkCombo.Measure(hv, Theme.Base) <= Theme.S(220) && sw.ElapsedMilliseconds < 500,
                    "QA06: a 10,000-character name is fitted quickly with its ID (" + sw.ElapsedMilliseconds + " ms, '" + (hv.Length > 60 ? hv.Substring(0, 60) : hv) + "')");
            }
            finally
            {
                LabelLooks.WindowMap = keepWin;
                SideCard.ClearCache();
            }
        }

        const string Glo02English = "Individual glucose measurements recorded by the sensor. In summary tables, this is the number of measurements used in the calculation.";
        static readonly string[] Glo02Langs = { "en", "de", "es", "fil", "fr", "it", "ja", "nl", "pl", "pt", "ru", "tr", "zh" };

        /// <summary>GLO-02. Would fail if the glossary's Readings definition still described only raw values, if it were listed
        /// twice when a count table and the Raw readings pages are both printed, or if any of the 13 languages had no
        /// translation of the new definition (or still showed the old one) in the generated glossary.</summary>
        static void Test_QA15Final_Glo02_ReadingsDefinition()
        {
            var snap = I18nTestState.Capture();
            try
            {
                Theme.Apply(new AppSettings());
                V21010At(TimeZoneInfo.Utc, Qa15Now, now =>
                {
                    var today = Qa15Now.Date;
                    var st = Qa15GlossStore();
                    var s = V21010Settings(false);
                    var f = VfForm(s);
                    Func<bool, ExportOptions> sections = raw => { var o = Qa15Sections(false, false, false, true); o.AgpData = true; o.Raw = raw; return o; };
                    foreach (var lang in Glo02Langs)
                    {
                        I18n.Init(lang);
                        string oldText = I18n.T("Every stored glucose value, with its local time, without averaging.");
                        foreach (bool raw in new[] { false, true })
                            using (var d = VfVisit(st, s, sections(raw), now, today, new MainForm.CardForExport(f)))
                            {
                                string w = "GLO02 " + lang + (raw ? " count table and raw readings" : " count table, no raw readings") + ": ";
                                Ok(d.Error == null && d.Gloss != null, w + "builds with its glossary (" + d.Error + ")");
                                if (d.Gloss == null) continue;
                                var rd = d.Gloss.Terms.Where(x => x.Name == I18n.T("Readings")).ToList();
                                Eq(1, rd.Count, w + "Readings is defined once");
                                if (rd.Count != 1) continue;
                                if (lang == "en") Eq(Glo02English, rd[0].Text, w + "the revised English definition");
                                else
                                {
                                    Ok(!string.IsNullOrWhiteSpace(rd[0].Text) && rd[0].Text != Glo02English, w + "a translated definition (" + rd[0].Text + ")");
                                    Ok(rd[0].Text != oldText, w + "not the old raw-values-only definition");
                                }
                                Eq(I18n.T(Glo02English), rd[0].Text, w + "the definition comes from the language's own resources");
                            }
                    }
                });
            }
            finally { I18nTestState.Restore(snap); }
        }

        /// <summary>The rows of one table page, in order (the times in the first column).</summary>
        static List<string> Agp02PageRows(ExportDoc d, int part)
        {
            var g = d.AgpGrid;
            int first = 1 + part * g.RowsPerPage, last = Math.Min(d.AgpTable.Count - 1, (part + 1) * g.RowsPerPage);
            return Enumerable.Range(first, Math.Max(0, last - first + 1)).Select(r => d.AgpTable[r][0]).ToList();
        }

        /// <summary>AGP-02. Would fail if a full 48-row AGP table in the Doctor Visit Report did not split 00:00 to 11:30 and
        /// 12:00 to 23:30 on Letter and A4 (or used a third page), if a row were lost, repeated or out of order, if a page lost
        /// its heading row, if a row fell below MinRowH or the table reached the footer's clearance, if a case with too little
        /// room were squeezed instead of continuing normally, or if a sparse table or the Reports card's own AGP table changed.</summary>
        static void Test_QA15Final_Agp02_TwoPages()
        {
            Theme.Apply(new AppSettings());
            V21010At(TimeZoneInfo.Utc, Qa15Now, now =>
            {
                var today = Qa15Now.Date;
                var full = VfStore(VfEvery5(new DateTime(2026, 12, 12), Qa15Now, t => 120));
                var s = V21010Settings(false);
                foreach (bool letter in new[] { true, false })
                {
                    string w = "AGP02F " + (letter ? "Letter" : "A4") + ": ";
                    var o = Qa15AgpOnly(true); o.Letter = letter;
                    using (var d = VfVisit(full, s, o, now, today, null))
                    {
                        var g = d.AgpGrid;
                        Eq(49, d.AgpTable.Count, w + "48 populated half hours and the heading");
                        Ok(g != null && g.Count == 2 && d.Pages.Count(p => p.Kind == "agptable") == 2, w + "two table pages (" + (g == null ? 0 : g.Count) + ")");
                        if (g == null || g.Count != 2) continue;
                        var p0 = Agp02PageRows(d, 0); var p1 = Agp02PageRows(d, 1);
                        Ok(p0.Count == 24 && p0[0] == "00:00" && p0[23] == "11:30", w + "page 1: 00:00 to 11:30 (" + p0.Count + " rows, " + p0.FirstOrDefault() + " to " + p0.LastOrDefault() + ")");
                        Ok(p1.Count == 24 && p1[0] == "12:00" && p1[23] == "23:30", w + "page 2: 12:00 to 23:30 (" + p1.Count + " rows, " + p1.FirstOrDefault() + " to " + p1.LastOrDefault() + ")");
                        var all = p0.Concat(p1).ToList();
                        Ok(all.Distinct().Count() == 48 && all.SequenceEqual(d.AgpTable.Skip(1).Select(r => r[0])), w + "every row once, in time order, across the boundary");
                        Ok(g.RowH >= g.MinRowH && g.RowH <= g.NormalRowH, w + "row height " + g.RowH + " between MinRowH " + g.MinRowH + " and normal " + g.NormalRowH);
                        Ok(g.Top + g.RowH * (g.RowsPerPage / g.Blocks + 1) + 1 <= d.Geo.ContentBottom, w + "the heading, 24 rows and the border stay above the footer's clearance");
                        for (int part = 0; part < 2; part++)
                        {
                            int idx = d.Pages.FindIndex(p => p.Kind == "agptable" && p.Part == part);
                            List<PdfLink> links;
                            using (var b = d.Render(idx, out links))
                            {
                                Ok(b.GetPixel(PageGeo.Margin + 3, g.Top + 3).ToArgb() == PagePaint.Head.ToArgb(), w + "table page " + (part + 1) + " repeats the heading row");
                                bool clear = true;
                                for (int y = d.Geo.ContentBottom + 1; y < d.Geo.FootTop - 1 && clear; y++)
                                    for (int x = PageGeo.Margin; x < PageGeo.Margin + d.Geo.ContentW; x++)
                                        if (b.GetPixel(x, y).ToArgb() != Color.White.ToArgb()) { clear = false; break; }
                                Ok(clear, w + "table page " + (part + 1) + ": nothing drawn between the content's bottom and the footer");
                            }
                        }
                        // the same plan for preview, PDF and print: the pages a revision lays out
                        Eq(1 + 2, d.Pages.Count, w + "the AGP page and its two table pages");

                        // a page with too little room for 24 rows even at MinRowH: normal pagination, every row once
                        int tight = d.Geo.ContentBottom - g.MinRowH * 25 + 2;
                        var c = new GridLayout(d.AgpTable, d.Geo, tight, 5, true);
                        Ok(c.RowH == c.NormalRowH && !c.Compact && c.Fits, w + "too little room: normal row height, not squeezed (" + c.RowH + ")");
                        Ok(c.Count == (48 + c.RowsPerPage - 1) / c.RowsPerPage && c.Count >= 3, w + "too little room: continues on more pages (" + c.Count + " of " + c.RowsPerPage + " rows)");

                        // the Reports card's own AGP table (no Visit flag) keeps its layout
                        var card = new GridLayout(d.AgpTable, d.Geo, g.Top, 5);
                        Ok(card.RowH == card.NormalRowH && !card.Compact, w + "the Reports card's AGP table is unchanged");
                    }

                    // an already sparse table (45 half hours): unchanged
                    using (var d = VfVisit(Qa15AgpStore(), s, o, now, today, null))
                    {
                        var g = d.AgpGrid;
                        var plain = new GridLayout(d.AgpTable, d.Geo, g.Top, 5);
                        Ok(d.AgpTable.Count - 1 < 48 && g.RowH == plain.RowH && g.RowsPerPage == plain.RowsPerPage && g.Count == plain.Count && !g.Compact,
                            w + "a sparse table keeps its layout (" + (d.AgpTable.Count - 1) + " rows, " + g.Count + " pages)");
                    }
                }
            });
        }
    }
}
