using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>The Doctor Visit Report's optional Reports charts: offered unticked, History and AGP ticked by default, drawn by
    /// the Reports card over the visit period, and the card's own view and dates always put back.</summary>
    static partial class Runner
    {
        /// <summary>The Reports card as the visit report uses it: which view it was asked for, over which dates, and a picture
        /// whose width says which view drew it.</summary>
        sealed class VcCard : IReportCard
        {
            public DateTime Start { get; set; }
            public DateTime End { get; set; }
            public bool FollowsToday { get; set; }
            public int View { get; set; }
            public string ViewName { get { return "view " + View; } }
            public string ViewTag { get { return "view-" + View; } }
            public readonly List<string> Seen = new List<string>();
            public int FailOn = -1;
            /// <summary>Data rows in each view's table (its heading row comes first).</summary>
            public int Rows = 5;
            public readonly List<Bitmap> Made = new List<Bitmap>();
            public Bitmap Body(ReportSnapshot rs, out List<string[]> table)
            {
                Seen.Add(View + ":" + Start.ToString("yyyy-MM-dd") + ".." + End.ToString("yyyy-MM-dd") + (FollowsToday ? ":today" : ""));
                if (View == FailOn) throw new InvalidOperationException("drawing failed");
                table = new List<string[]> { new[] { "Day", "Value of view " + View } };
                for (int r = 0; r < Rows; r++) table.Add(new[] { "row " + r, (View * 1000 + r).ToString() });
                var b = new Bitmap(400 + View, 200);
                Made.Add(b);
                return b;
            }
        }

        static ExportDoc VcVisit(DataStore st, ExportOptions o, long now, DateTime today, IReportCard card)
        {
            var t = ExportTarget.For(ExportKind.Visit, st);
            return ExportBuild.Visit(t, V21010Settings(false), o, today, now, Gl.Local(now), CultureInfo.GetCultureInfo("en-CA"),
                Gl.Zone ?? TimeZoneInfo.Local, "", ExportWarning.For(st), card);
        }

        static bool VcDisposed(Bitmap b) { try { return b.Width < 0; } catch (ArgumentException) { return true; } }

        /// <summary>Would fail if a Reports chart were ticked by default, History or AGP weren't, the readings lists, AGP or the
        /// removed view were offered as charts, or a copied option shared its ticks with the original.</summary>
        static void Test_VCharts_01_Defaults()
        {
            var o = new ExportOptions();
            Ok(o.History && o.Agp, "defaults: History graph and AGP ticked");
            Ok(o.Stats && o.Compare, "defaults: the statistics summary and comparison stay as they were");
            Eq("2,6,7,8,4,9,10", string.Join(",", ExportOptions.VisitViews), "charts: GMI, lows and highs, in range by hour, weekday, average by hour, daily range, distribution");
            Ok(ExportOptions.VisitViews.All(v => !o.HasView(v)), "defaults: no Reports chart ticked");
            Ok(!ExportOptions.VisitViews.Contains(0) && !ExportOptions.VisitViews.Contains(1) && !ExportOptions.VisitViews.Contains(3) && !ExportOptions.VisitViews.Contains(5),
                "charts: not the readings lists (optional pages), not the removed view, not AGP (its own section)");
            o.SetView(2, true); o.SetView(10, true);
            var c = o.Clone();
            o.SetView(10, false);
            Ok(o.HasView(2) && !o.HasView(10) && c.HasView(2) && c.HasView(10), "options: ticks are set and cleared one at a time, and a copy keeps its own");
            var only = new ExportOptions { Stats = false, History = false, Agp = false };
            Ok(!only.AnySection, "sections: nothing ticked is nothing");
            only.SetView(9, true);
            Ok(only.AnySection, "sections: a Reports chart alone is enough");
        }

        /// <summary>Would fail if a chosen chart were missing, drawn for the wrong view or dates, out of order or added twice,
        /// a chart were drawn when none was chosen, the card's own view or dates were left changed (also after a drawing
        /// error), or the charts' pictures outlived the document.</summary>
        static void Test_VCharts_02_PagesAndCard()
        {
            Theme.Apply(new AppSettings());
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var st = V21010Store(new DateTime(2026, 11, 20), new DateTime(2026, 12, 26, 12, 0, 0), i => 90 + (i * 7) % 120);
                var keepStart = new DateTime(2026, 3, 1); var keepEnd = new DateTime(2026, 3, 9);
                Func<VcCard> fresh = () => new VcCard { View = -1, Start = keepStart, End = keepEnd, FollowsToday = false };

                var card = fresh();
                using (var d = VcVisit(st, new ExportOptions(), now, today, card))
                {
                    Eq("stats,history,agp", string.Join(",", V21010PageTitles(d)), "default pages: summary, history, AGP");
                    Eq(0, card.Seen.Count, "default: no Reports chart drawn");
                }

                card = fresh();
                var o = new ExportOptions(); o.SetView(10, true); o.SetView(2, true); o.SetView(6, true);
                ExportDoc doc;
                using (doc = VcVisit(st, o, now, today, card))
                {
                    Eq(null, doc.Error, "charts: no error");
                    Eq("stats,history,agp,report,report,report", string.Join(",", V21010PageTitles(doc)), "charts: after the sections, one page each");
                    Eq("view 2|view 6|view 10", string.Join("|", doc.Pages.Where(p => p.Kind == "report").Select(p => p.Title)), "charts: in the offered order, titled with the view's name");
                    Eq("2:2026-12-13..2026-12-26:today|6:2026-12-13..2026-12-26:today|10:2026-12-13..2026-12-26:today", string.Join("|", card.Seen), "charts: each drawn once, over the visit's 14 days");
                    Eq(-1, card.View, "card: its own view put back");
                    Ok(card.Start == keepStart && card.End == keepEnd && !card.FollowsToday, "card: its own dates put back");
                    var widths = new List<int>();
                    for (int i = 0; i < doc.Count; i++)
                        if (doc.Pages[i].Kind == "report")
                        {
                            List<PdfLink> links;
                            using (var page = doc.Render(i, out links, false)) Ok(page != null && page.Width == doc.Geo.W, "charts: page " + (i + 1) + " renders");
                            widths.Add(doc.Charts[doc.Pages[i].Chart].Body.Width);
                        }
                    Eq("402,406,410", string.Join(",", widths), "charts: each page draws its own view's picture");
                }
                Ok(card.Made.All(VcDisposed), "charts: pictures released with the document");

                card = fresh();
                var alone = new ExportOptions { Stats = false, History = false, Agp = false }; alone.SetView(4, true);
                using (var d = VcVisit(st, alone, now, today, card))
                    Ok(d.Error == null && string.Join(",", V21010PageTitles(d)) == "report", "charts: a chart alone makes a report");

                card = fresh(); card.FailOn = 6;
                bool threw = false;
                try { VcVisit(st, o, now, today, card).Dispose(); } catch (InvalidOperationException) { threw = true; }
                Ok(threw, "error: a drawing failure is not hidden");
                Ok(card.View == -1 && card.Start == keepStart && card.End == keepEnd && !card.FollowsToday, "error: the card's view and dates still put back");
                Ok(card.Made.Count == 1 && card.Made.All(VcDisposed), "error: pictures already drawn are released");

                var custom = new ExportOptions { PeriodDays = 0, CustomStart = new DateTime(2026, 12, 1), CustomEnd = new DateTime(2026, 12, 10) }; custom.SetView(8, true);
                card = fresh();
                using (VcVisit(st, custom, now, today, card))
                    Eq("8:2026-12-01..2026-12-10", string.Join("|", card.Seen), "custom dates: the chart uses them, not following today");
            });
        }

        /// <summary>Would fail if a chart's data were included by default or without its chart, a chosen chart's table were
        /// missing, out of place, another chart's, cut short or not drawn, or a table too long for one page lost rows.</summary>
        static void Test_VCharts_05_Data()
        {
            var o = new ExportOptions();
            Ok(ExportOptions.VisitViews.All(v => !o.HasData(v)), "defaults: no chart's data included");
            o.SetData(2, true);
            Ok(!o.HasData(2), "data: needs its chart ticked");
            o.SetView(2, true);
            Ok(o.HasData(2), "data: with its chart ticked");
            var c = o.Clone(); o.SetData(2, false);
            Ok(!o.HasData(2) && c.HasData(2), "data: a copy keeps its own tick");

            Theme.Apply(new AppSettings());
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var st = V21010Store(new DateTime(2026, 11, 20), new DateTime(2026, 12, 26, 12, 0, 0), i => 90 + (i * 7) % 120);
                var opt = new ExportOptions(); opt.SetView(2, true); opt.SetView(10, true); opt.SetData(10, true);
                var card = new VcCard { View = -1 };
                using (var d = VcVisit(st, opt, now, today, card))
                {
                    Eq(null, d.Error, "data: no error");
                    Eq("stats,history,agp,report,report,table", string.Join(",", V21010PageTitles(d)), "data: the table right after its own chart, only for the chart that asks");
                    var tp = d.Pages.Last();
                    Eq(I18n.T("{0}: data", "view 10"), tp.Title, "data: titled like the Reports card's own data pages");
                    Eq(d.Pages[4].Chart, tp.Chart, "data: the table belongs to its chart");
                    List<PdfLink> links;
                    using (var page = d.Render(d.Count - 1, out links, false)) Ok(page != null, "data: the table page renders");
                    Eq("10000,10001,10002,10003,10004", string.Join(",", d.Charts[tp.Chart].Table.Skip(1).Select(r => r[1])), "data: every row of that chart's own table");
                }

                // a long table continues on more pages, every row once
                var big = new VcCard { View = -1, Rows = 400 };
                var one = new ExportOptions { Stats = false, History = false, Agp = false }; one.SetView(7, true); one.SetData(7, true);
                using (var d = VcVisit(st, one, now, today, big))
                {
                    var tables = d.Pages.Where(p => p.Kind == "table").ToList();
                    var grid = d.Charts[0].Grid;
                    Ok(tables.Count > 1 && tables.Count == grid.Count, "long table: " + tables.Count + " pages, as laid out");
                    Ok(tables.Select((p, i) => p.Part == i && p.Parts == tables.Count).All(x => x), "long table: parts numbered in order");
                    Ok(grid.RowsPerPage * tables.Count >= 400 && grid.RowsPerPage * (tables.Count - 1) < 400, "long table: room for all 400 rows, no empty page");
                    for (int i = 0; i < d.Count; i++) { List<PdfLink> links; using (d.Render(i, out links, false)) { } }
                    Ok(true, "long table: every page renders");
                }

                var dataOnly = new ExportOptions(); dataOnly.SetData(8, true);
                using (var d = VcVisit(st, dataOnly, now, today, new VcCard { View = -1 }))
                    Ok(!V21010PageTitles(d).Contains("table") && !V21010PageTitles(d).Contains("report"), "data: nothing without its chart");
            });
        }

        /// <summary>Would fail if a chosen chart's terms were missing from the glossary, or listed when it isn't chosen.</summary>
        static void Test_VCharts_03_Glossary()
        {
            Theme.Apply(new AppSettings());
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var st = V21010Store(new DateTime(2026, 11, 20), new DateTime(2026, 12, 26, 12, 0, 0), i => 90 + (i * 7) % 120);
                // GLO-01: the glossary of the generated report (its planned pages), not of the options
                Func<ExportOptions, List<string>> names = o => { o.Glossary = true; using (var d = VcVisit(st, o, now, today, new VcCard())) return d.Gloss.Terms.Select(t => t.Name).ToList(); };
                string gmi = I18n.T("Glucose management indicator (GMI)"), episode = I18n.T("Low or high episode"), tir = I18n.T("Time in range (TIR)");
                var plain = new ExportOptions { Stats = false };
                Ok(!names(plain).Contains(gmi) && !names(plain).Contains(episode) && !names(plain).Contains(tir), "glossary: no chart terms without charts");
                var g = new ExportOptions { Stats = false }; g.SetView(2, true);
                Ok(names(g).Contains(gmi), "glossary: GMI by day explains GMI");
                var e = new ExportOptions { Stats = false }; e.SetView(6, true);
                Ok(names(e).Contains(episode), "glossary: lows and highs explains an episode");
                var w = new ExportOptions { Stats = false }; w.SetView(8, true);
                Ok(names(w).Contains(tir), "glossary: by day of the week explains time in range");
            });
        }

        /// <summary>Would fail if the dialog lost a section, ticked a Reports chart by default, left History or AGP unticked, or
        /// a tick no longer reached the report's options.</summary>
        static void Test_VCharts_04_Dialog()
        {
            Theme.Apply(new AppSettings());
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var st = V21010Store(new DateTime(2026, 12, 1), new DateTime(2026, 12, 26, 12, 0, 0), i => 100 + i % 50);
                var t = ExportTarget.For(ExportKind.Visit, st);
                ExportOptions last = null;
                using (var dlg = new ExportDialog(t, o => { last = o.Clone(); return VcVisit(st, o, now, today, null); }, () => t))
                {
                    dlg.FlushPending();
                    var boxes = new List<CheckBox>();
                    var stack = new Stack<Control>(); stack.Push(dlg);
                    while (stack.Count > 0) { var c = stack.Pop(); var cb = c as CheckBox; if (cb != null) boxes.Add(cb); foreach (Control k in c.Controls) stack.Push(k); }
                    Func<string, CheckBox> box = n => boxes.FirstOrDefault(b => b.AccessibleName == n);
                    Ok(box(I18n.T("History graph")) != null && box(I18n.T("History graph")).Checked, "dialog: History graph ticked");
                    Ok(box(I18n.T("Daily patterns (AGP)")) != null && box(I18n.T("Daily patterns (AGP)")).Checked, "dialog: AGP ticked");
                    foreach (var v in ExportOptions.VisitViews)
                    {
                        var b = box(MainForm.DayViewName(v));
                        Ok(b != null && !b.Checked, "dialog: " + MainForm.DayViewName(v) + " offered, unticked");
                    }
                    string data = I18n.T("Include data");
                    foreach (var v in ExportOptions.VisitViews)
                    {
                        var chart = box(MainForm.DayViewName(v));
                        var db = box(MainForm.DayViewName(v) + ": " + data);
                        Ok(db != null && db.Text == data && !db.Checked && !db.Enabled, "dialog: " + MainForm.DayViewName(v) + " has its own Include data, unticked, off until the chart is ticked");
                        if (chart != null && db != null)
                        {
                            Ok(db.Margin.Left > chart.Margin.Left, "dialog: Include data indented under " + MainForm.DayViewName(v));
                            int at = chart.Parent.Controls.GetChildIndex(chart);
                            Ok(chart.Parent == db.Parent && db.Parent.Controls.GetChildIndex(db) == at + 1, "dialog: Include data right under " + MainForm.DayViewName(v));
                        }
                    }
                    var gmiBox = box(MainForm.DayViewName(2));
                    var gmiData = box(MainForm.DayViewName(2) + ": " + data);
                    if (gmiBox != null && gmiData != null)
                    {
                        gmiBox.Checked = true;
                        dlg.FlushPending();
                        Ok(last != null && last.HasView(2), "dialog: ticking GMI by day reaches the report");
                        Ok(gmiData.Enabled && !gmiData.Checked, "dialog: ticking the chart offers its data, still unticked");
                        gmiData.Checked = true;
                        dlg.FlushPending();
                        Ok(last != null && last.HasData(2), "dialog: ticking Include data reaches the report");
                        gmiBox.Checked = false;
                        dlg.FlushPending();
                        Ok(!gmiData.Enabled && last != null && !last.HasData(2), "dialog: unticking the chart turns its data off");
                    }
                }
            });
        }

        /// <summary>The first column, past the tick box, holding the label's ink.</summary>
        static int VcFirstInk(Bitmap bmp, Color bg)
        {
            double lb = VcLum(bg);
            for (int x = Theme.S(18); x < bmp.Width; x++)
                for (int y = 0; y < bmp.Height; y++)
                {
                    double l = VcLum(bmp.GetPixel(x, y));
                    if ((Math.Max(l, lb) + 0.05) / (Math.Min(l, lb) + 0.05) > 1.5) return x;
                }
            return -1;
        }

        static double VcLum(Color c)
        {
            Func<int, double> ch = v => { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            return 0.2126 * ch(c.R) + 0.7152 * ch(c.G) + 0.0722 * ch(c.B);
        }

        /// <summary>Would fail if a switched-off box in the dialog (Compare previous period with no Statistics, Include data with
        /// its chart unticked) drew its label in Windows' own disabled grey, unreadable on a dark theme: in every theme the
        /// label must still stand out from the background by 4.5:1.</summary>
        static void Test_VCharts_06_DisabledReadable()
        {
            foreach (var themeName in Theme.PresetNames)
            {
                var s = new AppSettings(); Theme.LoadPreset(s, Array.IndexOf(Theme.PresetNames, themeName)); Theme.Apply(s);
                var st = VrStore(VrSeries(DateTime.Today.AddDays(-20), DateTime.Today, x => 120));
                var t = ExportTarget.For(ExportKind.Visit, st);
                using (var dlg = new ExportDialog(t, o => null, () => t))
                {
                    dlg.CreateControl();
                    var all = new List<CheckBox>(); var stack = new Stack<Control>(); stack.Push(dlg);
                    while (stack.Count > 0) { var c = stack.Pop(); var cb = c as CheckBox; if (cb != null) all.Add(cb); foreach (Control k in c.Controls) stack.Push(k); }
                    var stats = all.First(b => b.Text == I18n.T("Statistics summary"));
                    stats.Checked = false;
                    var off = all.Where(b => !b.Enabled).ToList();
                    Ok(off.Count == ExportOptions.VisitViews.Length + 1, "DR: " + themeName + ": Compare and every Include data are switched off (" + off.Count + ")");
                    foreach (var b in off)
                    {
                        double best = 0; double lb = VcLum(b.BackColor);
                        using (var bmp = new Bitmap(Math.Max(1, b.Width), Math.Max(1, b.Height)))
                        {
                            // Windows' own disabled grey is drawn only on screen, not here; ReadableCheckBox draws its label itself on both
                            Ok(b is ReadableCheckBox, "DR: " + themeName + ": \"" + b.AccessibleName + "\" draws its own label");
                            b.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                            int xOff = VcFirstInk(bmp, b.BackColor);
                            b.Enabled = true; b.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height)); int xOn = VcFirstInk(bmp, b.BackColor);
                            b.Enabled = false; b.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                            Ok(Math.Abs(xOff - xOn) <= Theme.S(1), "DR: " + themeName + ": \"" + b.AccessibleName + "\" label stays in place when switched off (" + xOn + " vs " + xOff + ")");
                            int x0 = bmp.Width / 3;
                            for (int y = 0; y < bmp.Height; y++)
                                for (int x = x0; x < bmp.Width; x++)
                                {
                                    double l = VcLum(bmp.GetPixel(x, y));
                                    best = Math.Max(best, (Math.Max(l, lb) + 0.05) / (Math.Min(l, lb) + 0.05));
                                }
                        }
                        Ok(best >= 4.5, "DR: " + themeName + ": switched-off \"" + b.AccessibleName + "\" label contrast " + best.ToString("0.0") + ":1");
                    }
                }
            }
            Theme.Apply(new AppSettings());
        }
    }
}
