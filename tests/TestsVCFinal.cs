// VC-08 and VC-09: the Lows and highs table tells days without data from days without episodes, and the 24 hourly rows
// share one page when the padding can safely be trimmed. Production builders, card code and page planning; synthetic
// readings only (UTC, fixed clock).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        const string VnDash = "\u2014";

        /// <summary>The VC-08 fixture, 18 to 26 Dec 2026 (now: 26 Dec 12:00 UTC).
        /// 18: every 5 min, in range (observed, no episodes). 19: nothing (no coverage). 20: every 5 min with a low 03:00-03:25
        /// (55, 30 min) and a high 18:00-18:55 (250, 60 min), plus 23:58, whose time runs past midnight. 21: no reading of its
        /// own, only that carried-in minute or two (observed). 22: nothing (the carry-in expired at about 00:03 on the 21st).
        /// 23: 08:00-11:55 in range. 24, 25: nothing. 26: one reading exactly at now, the report's exclusive cutoff, which
        /// covers nothing (the partial last day has no coverage).</summary>
        static List<GlucoseValue> VnFixture(long now)
        {
            var v = new List<GlucoseValue>();
            v.AddRange(VfEvery5(new DateTime(2026, 12, 18), new DateTime(2026, 12, 19), t => 120));
            v.AddRange(VfEvery5(new DateTime(2026, 12, 20), new DateTime(2026, 12, 21),
                t => t.Hour == 3 && t.Minute < 30 ? 55 : t.Hour == 18 ? 250 : 120));
            v.Add(VfAt(new DateTime(2026, 12, 20, 23, 58, 0), 120));
            v.AddRange(VfEvery5(new DateTime(2026, 12, 23, 8, 0, 0), new DateTime(2026, 12, 23, 12, 0, 0), t => 130));
            v.Add(new GlucoseValue(now, 140));
            return v;
        }

        /// <summary>Would fail if a day with no observed time showed four zeros like a day without episodes (or the other way
        /// round: a day observed only by a reading carried over midnight, or by nothing but a reading at the cutoff), if the
        /// dashes reached the CSV, or if real episode counts and minutes changed.</summary>
        static void Test_VCfinal_08_EpisodeCoverage()
        {
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var s = V21010Settings(false);
                var f = VfForm(s);
                var st = VfStore(VnFixture(now));
                DateTime a = new DateTime(2026, 12, 18), b = new DateTime(2026, 12, 26);
                string noData = I18n.T("Sin datos");
                Ok(!string.IsNullOrEmpty(noData), "VC08: the note has a translation (" + noData + ")");
                var expected = new Dictionary<string, string>
                {
                    { "2026-12-18", "0|0|0|0|" },
                    { "2026-12-19", "-" },
                    { "2026-12-20", "1|30|1|60|" },
                    { "2026-12-21", "0|0|0|0|" },
                    { "2026-12-22", "-" },
                    { "2026-12-23", "0|0|0|0|" },
                    { "2026-12-24", "-" },
                    { "2026-12-25", "-" },
                    { "2026-12-26", "-" },
                };
                Action<List<string[]>, string> check = (t, path) =>
                {
                    Ok(t != null && t.Count == 10, "VC08 " + path + ": a header and every date of the period (" + (t == null ? 0 : t.Count) + " rows)\n" + VfFlat(t));
                    if (t == null) return;
                    Eq(6, t[0].Length, "VC08 " + path + ": six columns");
                    var dates = t.Skip(1).Select(r => r[0]).ToList();
                    Eq(string.Join(",", expected.Keys), string.Join(",", dates), "VC08 " + path + ": each date once, in order");
                    foreach (var kv in expected)
                    {
                        var r = VfRow(t, kv.Key);
                        if (r == null) { Ok(false, "VC08 " + path + ": row " + kv.Key); continue; }
                        string got = string.Join("|", r.Skip(1));
                        if (kv.Value == "-")
                            Eq(VnDash + "|" + VnDash + "|" + VnDash + "|" + VnDash + "|" + noData, got, "VC08 " + path + ": " + kv.Key + " has no observed time: four dashes and the note");
                        else
                            Eq(kv.Value, got, "VC08 " + path + ": " + kv.Key + " observed: real numbers, no missing-data note");
                    }
                };

                // the Doctor Visit Report
                var o = VfCustom(VfOnly(6), a, b);
                using (var d = VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)))
                {
                    Ok(d.Error == null, "VC08 visit: no error (" + d.Error + ")");
                    var c = d.Charts.Single();
                    Ok(c.Reason == null && c.Body != null, "VC08 visit: a mixed period draws the chart (not the unavailable page)");
                    check(VfTable(d, 6), "visit");
                    Eq("report,table", string.Join(",", d.Pages.Select(p => p.Kind)), "VC08 visit: the chart and its table");
                    Ok(VfRenders(d), "VC08 visit: every page renders");
                }

                // the Reports card's own PDF
                var t1 = ExportTarget.For(ExportKind.Report, st);
                t1.ReportView = 6; t1.ReportStart = a; t1.ReportEnd = b; t1.Today = today;
                var ro = new ExportOptions();
                ExportPeriods.ReportDefaults(ro, t1, today);
                ro.PeriodDays = 0; ro.CustomStart = a; ro.CustomEnd = b;
                var card = new MainForm.CardForExport(f);
                card.View = 6;
                using (var d = ExportBuild.Report(t1, s, ro, today, now, Gl.Local(now), CultureInfo.GetCultureInfo("en-CA"), TimeZoneInfo.Utc, "", null, card))
                {
                    Ok(d.Error == null, "VC08 card: no error (" + d.Error + ")");
                    check(d.ReportTable, "card");
                    Ok(d.Table != null && d.Pages.Any(p => p.Kind == "table"), "VC08 card: the table is laid out");
                    Ok(VfRenders(d), "VC08 card: every page renders");
                }
                card.View = -1;

                // the CSV: the same rows from the same kind of snapshot keep plain numbers (no dash, no note)
                var ci = CultureInfo.GetCultureInfo("en-CA");
                var snap = ReportSnapshot.Capture(st, s, a, b, now, Gl.Local(now), ci, TimeZoneInfo.Utc);
                List<string[]> csvRows;
                try
                {
                    typeof(MainForm).GetField("rsnap", VfAll).SetValue(f, snap);
                    typeof(MainForm).GetField("rsnapThread", VfAll).SetValue(f, System.Threading.Thread.CurrentThread.ManagedThreadId);
                    typeof(MainForm).GetField("exportView", VfAll).SetValue(f, 6);
                    typeof(MainForm).GetField("dayStart", VfAll).SetValue(f, a);
                    typeof(MainForm).GetField("dayEnd", VfAll).SetValue(f, b);
                    typeof(MainForm).GetField("evKey", VfAll).SetValue(f, null);
                    csvRows = (List<string[]>)typeof(MainForm).GetMethod("ReportTable", VfAll).Invoke(f, new object[] { ci });
                }
                finally
                {
                    typeof(MainForm).GetField("rsnap", VfAll).SetValue(f, null);
                    typeof(MainForm).GetField("exportView", VfAll).SetValue(f, -1);
                    typeof(MainForm).GetField("evKey", VfAll).SetValue(f, null);
                    snap.Clear();
                }
                string csv = ReportCalc.Csv(csvRows, ci);
                Ok(!csv.Contains(VnDash) && !csv.Contains(noData), "VC08 csv: no dash and no note in the CSV");
                Eq("0|0|0|0|", string.Join("|", VfRow(csvRows, "2026-12-19").Skip(1)), "VC08 csv: a day without data keeps its numeric zeros");
                Eq("1|30|1|60|", string.Join("|", VfRow(csvRows, "2026-12-20").Skip(1)), "VC08 csv: real episodes unchanged");
                Eq(10, csvRows.Count, "VC08 csv: same rows as before");

                // the coverage itself, from the production rule: carry-in counts, the reading at the cutoff does not
                var cover = Calc.TimeByLocalDay(VnFixture(now), a, 9, now, 70, 180, ReportCalc.CoverageCadenceMs);
                Ok(cover[3].CoveredMs > 0 && cover[3].CoveredMs <= 10 * 60000L, "VC08: the 21st is covered only by the minutes carried over midnight (" + cover[3].CoveredMs / 1000 + " s)");
                Ok(cover[4].CoveredMs == 0, "VC08: the 22nd: the carry-in had expired, nothing covered");
                Ok(cover[8].CoveredMs == 0, "VC08: the 26th: the reading at the cutoff covers nothing");
                Ok(cover[1].CoveredMs == 0, "VC08: the 19th: the 18th's last reading stops at midnight");
            });
        }

        /// <summary>The page geometry and planning of one visit chart's table (Letter or A4).</summary>
        static ExportDoc VnHourly(int view, bool letter, long now, DateTime today, AppSettings s, MainForm f, DataStore st)
        {
            var o = VfCustom(VfOnly(view), new DateTime(2026, 12, 20), new DateTime(2026, 12, 25));
            o.Letter = letter;
            return VfVisit(st, s, o, now, today, new MainForm.CardForExport(f));
        }

        /// <summary>Which data rows each page of a layout draws (Draw's own arithmetic), in page order.</summary>
        static List<int> VnRowsDrawn(GridLayout g, int dataRows)
        {
            var o = new List<int>();
            for (int p = 0; p < g.Count; p++)
            {
                int first = 1 + p * g.RowsPerPage, last = Math.Min(dataRows, (p + 1) * g.RowsPerPage);
                for (int r = first; r <= last; r++) o.Add(r);
            }
            return o;
        }

        /// <summary>Would fail if In range by hour still left 23:00 alone on a second page when trimming the padding is safe,
        /// if the trimmed rows were smaller than the text, overran the footer clearance or lost, repeated or reordered an
        /// hour, if a table that already fits (Average by hour) were changed, or if a page without room were squeezed instead
        /// of continuing normally.</summary>
        static void Test_VCfinal_09_HourlyPagination()
        {
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var s = V21010Settings(false);
                var f = VfForm(s);
                var st = VfStore(VfEvery5(new DateTime(2026, 12, 20), new DateTime(2026, 12, 26), t => 90 + 5 * t.Hour));
                foreach (bool letter in new[] { true, false })
                {
                    string paper = letter ? "Letter" : "A4";
                    using (var d = VnHourly(7, letter, now, today, s, f, st))
                    {
                        var ch = d.Charts.Single();
                        var g = ch.Grid;
                        var t = ch.Table;
                        Ok(g != null && t != null && t.Count == 25, "VC09 " + paper + ": In range by hour has 24 rows (" + (t == null ? 0 : t.Count - 1) + ")");
                        if (g == null || t == null) continue;
                        Eq(string.Join(",", Enumerable.Range(0, 24).Select(h => h.ToString("00") + ":00")), string.Join(",", t.Skip(1).Select(r => r[0])), "VC09 " + paper + ": each hour once, in order");
                        // the layout before VC-09 (same table, same page): 23 rows and then 23:00 alone
                        var plain = new GridLayout(t, d.Geo, g.Top);
                        Ok(plain.Count == 2 && plain.RowsPerPage < 24, "VC09 " + paper + ": without trimming the table spills (" + plain.RowsPerPage + " rows a page, " + plain.Count + " pages)");
                        Eq(1, plain.Blocks, "VC09 " + paper + ": one block (the table is wide)");
                        Ok(g.Compact && g.Count == 1, "VC09 " + paper + ": all 24 hours on one page (" + g.Count + " pages, compact " + g.Compact + ")");
                        Eq(1, d.Pages.Count(p => p.Kind == "table"), "VC09 " + paper + ": one table page in the plan");
                        Eq(string.Join(",", Enumerable.Range(1, 24)), string.Join(",", VnRowsDrawn(g, 24)), "VC09 " + paper + ": every data row drawn exactly once");
                        Ok(g.RowH >= g.MinRowH && g.RowH < g.NormalRowH, "VC09 " + paper + ": rows a little shorter but never below the text and its 2 px margins (" + g.NormalRowH + " -> " + g.RowH + ", minimum " + g.MinRowH + ")");
                        int bottom = g.Top + g.RowH * 25;
                        Ok(bottom + 1 <= d.Geo.ContentBottom, "VC09 " + paper + ": the last row and its border stay above the footer clearance (" + bottom + " <= " + d.Geo.ContentBottom + ")");
                        Ok(d.Geo.ContentBottom < d.Geo.FootTop, "VC09 " + paper + ": the footer is where it was (clearance " + (d.Geo.FootTop - d.Geo.ContentBottom) + " px)");
                        // on the rendered page: the whole table, then nothing but white down to the footer rule
                        int tp = d.Pages.FindIndex(p => p.Kind == "table");
                        List<PdfLink> links;
                        using (var bmp = d.Render(tp, out links, false))
                        {
                            int below = 0, border = 0, x0 = PageGeo.Margin, x1 = Math.Min(bmp.Width - 1, PageGeo.Margin + 600);
                            for (int x = x0 + 5; x < x1; x += 2)
                            {
                                for (int y = bottom + 3; y < d.Geo.FootTop - 2; y++) { var c = bmp.GetPixel(x, y); if (c.R < 200 || c.G < 200 || c.B < 200) below++; }
                                var e = bmp.GetPixel(x, bottom); if (e.R < 235) border++;
                            }
                            Eq(0, below, "VC09 " + paper + ": nothing drawn between the table's border and the footer");
                            Ok(border > 100, "VC09 " + paper + ": the table's bottom border is drawn at the last row's edge (" + border + " samples)");
                        }
                    }

                    // Average by hour already fits (two blocks): left exactly as before
                    using (var d = VnHourly(4, letter, now, today, s, f, st))
                    {
                        var ch = d.Charts.Single();
                        var g = ch.Grid;
                        Ok(g != null && !g.Compact && g.Count == 1 && g.RowH == g.NormalRowH, "VC09 " + paper + ": Average by hour already fits on one page and is not changed (blocks " + (g == null ? 0 : g.Blocks) + ")");
                        if (g != null) Eq(string.Join(",", Enumerable.Range(1, 24)), string.Join(",", VnRowsDrawn(g, 24)), "VC09 " + paper + ": Average by hour: every row once");
                    }

                    // not enough room even trimmed: normal pagination with no row lost or repeated
                    using (var d = VnHourly(7, letter, now, today, s, f, st))
                    {
                        var ch = d.Charts.Single();
                        int tight = d.Geo.ContentBottom - 25 * ch.Grid.MinRowH + 10;
                        var g = new GridLayout(ch.Table, d.Geo, tight, 7);
                        Ok(!g.Compact && g.RowH == g.NormalRowH && g.Fits && g.Count >= 2, "VC09 " + paper + ": without room the table continues on another page, rows not squeezed (" + g.Count + " pages, row " + g.RowH + ")");
                        Eq(string.Join(",", Enumerable.Range(1, 24)), string.Join(",", VnRowsDrawn(g, 24)), "VC09 " + paper + ": continued table: every row once, in order");
                        Ok(tight + g.RowH * (g.RowsPerPage + 1) <= d.Geo.ContentBottom, "VC09 " + paper + ": continued table: each page's rows stay above the footer");
                        // other tables are never made compact, whatever their size
                        var other = new GridLayout(ch.Table, d.Geo, g.Top - 40, 9);
                        Ok(!other.Compact, "VC09 " + paper + ": only the hourly views may be made compact");
                    }
                }
            });
        }
    }
}
