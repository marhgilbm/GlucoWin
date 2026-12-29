// VC-01, VC-02, VC-04, VC-05: the Doctor Visit Report's optional Reports charts, through the production builder and the
// Reports card's own calculations (MainForm's report code on a form made without its constructor, so no engine, alarm,
// window or history file of the app is touched). Synthetic readings only.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        const BindingFlags VfAll = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>The real Reports card: MainForm's report code with only the settings it reads, its view following the
        /// export. Nothing of the app starts (no engine, store, alarm, window or file).</summary>
        static MainForm VfForm(AppSettings s)
        {
            Theme.Apply(new AppSettings());
            var f = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            typeof(MainForm).GetField("liveS", VfAll).SetValue(f, s);
            typeof(MainForm).GetField("exportView", VfAll).SetValue(f, -1);
            return f;
        }

        static ExportDoc VfVisit(DataStore st, AppSettings s, ExportOptions o, long now, DateTime today, IReportCard card)
        {
            var t = ExportTarget.For(ExportKind.Visit, st);
            return ExportBuild.Visit(t, s, o, today, now, Gl.Local(now), CultureInfo.GetCultureInfo("en-CA"), Gl.Zone ?? TimeZoneInfo.Local, "", ExportWarning.For(st), card);
        }

        static DataStore VfStore(IEnumerable<GlucoseValue> v)
        {
            var st = new DataStore { NoRetention = true, FileName = "history_vcfix" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".csv" };
            st.Add(v.ToList());
            return st;
        }

        /// <summary>Readings every 5 minutes from a (included) to b (excluded), value from the time.</summary>
        static IEnumerable<GlucoseValue> VfEvery5(DateTime a, DateTime b, Func<DateTime, int> f)
        {
            for (var t = a; t < b; t = t.AddMinutes(5)) yield return new GlucoseValue(Gl.FromDate(t.Date) + (long)(t - t.Date).TotalMilliseconds, f(t));
        }

        static GlucoseValue VfAt(DateTime t, int mg) { return new GlucoseValue(Gl.FromDate(t.Date) + (long)(t - t.Date).TotalMilliseconds, mg); }

        static ExportOptions VfOnly(params int[] views)
        {
            var o = new ExportOptions { Stats = false, Compare = false, History = false, Agp = false };
            foreach (int v in views) { o.SetView(v, true); o.SetData(v, true); }
            return o;
        }

        static ExportOptions VfCustom(ExportOptions o, DateTime a, DateTime b) { o.PeriodDays = 0; o.CustomStart = a; o.CustomEnd = b; return o; }

        static List<string[]> VfTable(ExportDoc d, int view)
        {
            var c = d.Charts == null ? null : d.Charts.FirstOrDefault(x => x.View == view);
            return c == null ? null : c.Table;
        }

        static string VfFlat(List<string[]> t) { return t == null ? "<none>" : string.Join("\n", t.Select(r => string.Join("|", r))); }

        static string[] VfRow(List<string[]> t, string first) { return t == null ? null : t.Skip(1).FirstOrDefault(r => r[0] == first); }

        static int VfInt(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>The readings column of a table, summed.</summary>
        static int VfSum(List<string[]> t, string header)
        {
            int k = Array.IndexOf(t[0], header);
            return t.Skip(1).Sum(r => VfInt(r[k]));
        }

        static bool VfRenders(ExportDoc d)
        {
            for (int i = 0; i < d.Count; i++)
            {
                List<PdfLink> links;
                using (var b = d.Render(i, out links, false)) if (b == null || b.Width < 10) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ VC-01

        /// <summary>Would fail if a Doctor Visit Report revision read the history twice (the summary and raw rows from one
        /// copy, the Reports charts from a later one), so a reading arriving in between reached some sections and not others;
        /// or if a later render, or a fresh revision, did not keep to its own copy.</summary>
        static void Test_VCfix_01_OneSnapshot()
        {
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var s = V21010Settings(false);
                // 9 Dec and the 10:00 slot of 23 Dec are missing: they arrive later, as a backfill would
                DateTime inPeriod = new DateTime(2026, 12, 23, 10, 0, 0);
                var st = VfStore(VfEvery5(new DateTime(2026, 11, 20), new DateTime(2026, 12, 26, 12, 0, 0), t => 100 + (int)((t.Ticks / TimeSpan.TicksPerMinute / 5) % 80))
                    .Where(x => Gl.Local(x.Time).Date != new DateTime(2026, 12, 9) && Gl.Local(x.Time) != inPeriod));
                var late = new List<GlucoseValue> { VfAt(inPeriod, 333) };
                late.AddRange(VfEvery5(new DateTime(2026, 12, 9), new DateTime(2026, 12, 10), t => 44));
                var f = VfForm(s);
                // a 7-day visit: its comparison period starts on 13 Dec, while GMI on 20 Dec looks back to 7 Dec
                var o = VfOnly(2, 4, 9, 10); o.PeriodDays = 7; o.Stats = true; o.Raw = true;
                ExportDoc before;
                using (before = VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)))
                {
                    Ok(before.Error == null && before.Charts != null && before.Charts.Count == 4, "VC01: the reference revision has the four charts");
                    string[] refT = new[] { 2, 4, 9, 10 }.Select(v => VfFlat(VfTable(before, v))).ToArray();
                    int refRaw = before.RawRows.Count, refCount = before.Cur.Count;

                    int copies = DataStore.CopyCount;
                    bool fired = false;
                    ExportBuild.AfterCapture = () =>
                    {
                        if (fired) return;
                        fired = true;
                        st.Add(late);
                    };
                    try
                    {
                        using (var d1 = VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)))
                        {
                            Ok(fired, "VC01: the backfilled readings arrived after the copy and before the charts");
                            Eq(1, DataStore.CopyCount - copies, "VC01: one copy of the history for the whole revision");
                            Eq(refRaw, d1.RawRows.Count, "VC01: raw rows: the late reading is not there");
                            Ok(!d1.RawRows.Any(r => r.Mgdl == 333), "VC01: raw rows hold no 333");
                            Eq(refCount, d1.Cur.Count, "VC01: summary: same number of readings as the copy");
                            int[] views = { 2, 4, 9, 10 };
                            for (int i = 0; i < views.Length; i++)
                                Ok(VfFlat(VfTable(d1, views[i])) == refT[i], "VC01: chart " + views[i] + " table from the same copy as the summary");
                            Ok(VfRenders(d1), "VC01: every page renders after the store changed");
                            for (int i = 0; i < views.Length; i++)
                                Ok(VfFlat(VfTable(d1, views[i])) == refT[i], "VC01: chart " + views[i] + " unchanged after rendering");
                            Ok(VfRenders(d1), "VC01: rendering again (a PDF or print after the preview) still works");
                        }
                    }
                    finally { ExportBuild.AfterCapture = null; }

                    using (var d2 = VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)))
                    {
                        Eq(1, d2.RawRows.Count(r => r.Mgdl == 333), "VC01: a fresh revision has the late reading once in the raw rows");
                        Eq(refCount + 1, d2.Cur.Count, "VC01: ... and once in the summary");
                        Eq(VfSum(VfTable(before, 10), I18n.T("Readings")) + 1, VfSum(VfTable(d2, 10), I18n.T("Readings")), "VC01: ... and once in Distribution");
                        var dr = VfRow(VfTable(d2, 9), "2026-12-23");
                        Ok(dr != null && dr[2] == "333", "VC01: ... and is the day's highest in Daily range (" + (dr == null ? "none" : dr[2]) + ")");
                        var g0 = VfRow(VfTable(before, 2), "2026-12-20"); var g1 = VfRow(VfTable(d2, 2), "2026-12-20");
                        Ok(g0 != null && g1 != null && g0[3] != g1[3], "VC01: ... and the backfilled 9 Dec reaches GMI's 14 days before the visit (" + (g0 == null ? "?" : g0[3]) + " -> " + (g1 == null ? "?" : g1[3]) + ")");
                    }
                }
            });
        }

        // ------------------------------------------------------------------ VC-02

        /// <summary>Would fail if any of the seven charts or their tables counted a reading at or after the visit's end (today:
        /// the capture time; a finished range: midnight after its last date), or counted the context before the start, or if
        /// the context the calculations legitimately read (GMI's 14 days, an episode running past the end) were lost.</summary>
        static void Test_VCfix_02_SharedCutoff()
        {
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var s = V21010Settings(false);
                var f = VfForm(s);
                // ---- a period ending today: 24 Dec to 26 Dec, stopping at 12:00 on the 26th
                var v = new List<GlucoseValue>();
                v.AddRange(VfEvery5(new DateTime(2026, 12, 23, 22, 0, 0), new DateTime(2026, 12, 24), t => 55));   // low, before the start
                v.Add(VfAt(new DateTime(2026, 12, 24), 141));                                                      // at the start
                v.AddRange(VfEvery5(new DateTime(2026, 12, 24, 0, 5, 0), new DateTime(2026, 12, 26, 11, 55, 0),
                    t => t >= new DateTime(2026, 12, 25, 10, 0, 0) && t < new DateTime(2026, 12, 25, 11, 0, 0) ? 260 : 120));
                v.Add(VfAt(new DateTime(2026, 12, 26, 11, 55, 0), 222));                                           // just before the cutoff
                v.Add(VfAt(new DateTime(2026, 12, 26, 12, 0, 0), 399));                                            // exactly at it
                v.AddRange(VfEvery5(new DateTime(2026, 12, 26, 12, 5, 0), new DateTime(2026, 12, 26, 18, 5, 0), t => 390)); // later today
                var st = VfStore(v);
                var o = VfCustom(VfOnly(2, 6, 7, 8, 4, 9, 10), new DateTime(2026, 12, 24), today);
                o.Stats = true;
                using (var d = VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)))
                {
                    Ok(d.Error == null && d.Charts.Count == 7, "VC02: seven charts for the partial period");
                    int inPeriod = 288 + 288 + 144;
                    Eq(inPeriod, d.Cur.Count, "VC02: the summary counts the period's readings");
                    // Daily range
                    var dr = VfTable(d, 9);
                    Ok(VfFlat(dr).Contains("2026-12-24|120|141|"), "VC02: daily range 24 Dec: lowest 120, highest 141 (the reading at the start), not the 55s before it");
                    var r26 = VfRow(dr, "2026-12-26");
                    Ok(r26 != null && r26[2] == "222" && r26[4] == "144", "VC02: daily range 26 Dec: highest 222 over 144 readings, nothing at or after the cutoff (" + string.Join("|", r26 ?? new string[0]) + ")");
                    Eq(288, VfInt(VfRow(dr, "2026-12-25")[4]), "VC02: daily range 25 Dec: 288 readings");
                    // Distribution
                    var dist = VfTable(d, 10);
                    Eq(inPeriod, VfSum(dist, I18n.T("Readings")), "VC02: distribution: the period's readings only");
                    Ok(!dist.Skip(1).Any(r => VfInt(r[3]) > 0 && double.Parse(r[0], CultureInfo.InvariantCulture) >= 390), "VC02: distribution: no 390 or 399 bin");
                    // Average by hour of day
                    var hr = VfTable(d, 4);
                    foreach (var h in new[] { "12:00", "18:00" })
                    {
                        var r = VfRow(hr, h);
                        Ok(r != null && r[1] == "120" && r[2] == "24", "VC02: average by hour " + h + ": the 24 readings of 24 and 25 Dec only, not today's after the cutoff (" + string.Join("|", r ?? new string[0]) + ")");
                    }
                    var h11 = VfRow(hr, "11:00");
                    Ok(h11 != null && h11[2] == "36" && h11[1] == "123", "VC02: average by hour 11:00: 36 readings, mean 123 with the 222 (" + string.Join("|", h11 ?? new string[0]) + ")");
                    Eq(inPeriod, VfSum(hr, I18n.T("Readings")), "VC02: average by hour: the period's readings only");
                    // In range by hour and by weekday
                    var tir = VfTable(d, 7);
                    foreach (var h in new[] { "12:00", "18:00" })
                    {
                        var r = VfRow(tir, h);
                        Ok(r != null && r[1] == "0.0" && r[2] == "100.0" && r[3] == "0.0" && r[4] == "24", "VC02: in range by hour " + h + ": all in range over 24 readings, nothing from after the cutoff (" + string.Join("|", r ?? new string[0]) + ")");
                    }
                    Eq(inPeriod, VfSum(tir, I18n.T("Readings")), "VC02: in range by hour: the period's readings only");
                    var wd = VfTable(d, 8);
                    Eq(inPeriod, VfSum(wd, I18n.T("Readings")), "VC02: by weekday: the period's readings only");
                    string sat = CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(DayOfWeek.Saturday);
                    var rs = VfRow(wd, sat);
                    Ok(rs != null && rs[4] == "121", "VC02: by weekday, Saturday 26 Dec: mean 121 with the 222, not the 390s (" + string.Join("|", rs ?? new string[0]) + ")");
                    // Lows and highs
                    var ev = VfTable(d, 6);
                    var e24 = VfRow(ev, "2026-12-24"); var e25 = VfRow(ev, "2026-12-25"); var e26 = VfRow(ev, "2026-12-26");
                    Ok(e24 != null && e24[1] == "0", "VC02: lows and highs 24 Dec: the low before the start is not counted (" + string.Join("|", e24 ?? new string[0]) + ")");
                    Ok(e25 != null && e25[3] == "1", "VC02: lows and highs 25 Dec: one high episode (" + string.Join("|", e25 ?? new string[0]) + ")");
                    Ok(e26 != null && e26[3] == "0" && e26[4] == "0", "VC02: lows and highs 26 Dec: nothing from the highs after the cutoff (" + string.Join("|", e26 ?? new string[0]) + ")");
                    // GMI: three rows, today partial, too little history before 23 Dec for any GMI
                    var gmi = VfTable(d, 2);
                    Eq(4, gmi.Count, "VC02: GMI by day: one row per day of the period");
                    Ok(VfFlat(VfTable(d, 9)) == VfFlat(VfTable(d, 9)), "VC02: tables are stable");
                    Ok(VfRenders(d), "VC02: every page renders");
                }

                // ---- a finished range, 10 to 12 Dec, with 14 days of history before it and readings after midnight of the 13th
                var w = new List<GlucoseValue>();
                w.AddRange(VfEvery5(new DateTime(2026, 11, 20), new DateTime(2026, 12, 12, 23, 45, 0), t => 150));
                w.AddRange(VfEvery5(new DateTime(2026, 12, 12, 23, 45, 0), new DateTime(2026, 12, 13, 0, 30, 0), t => 60)); // a low running past the end
                w.Add(VfAt(new DateTime(2026, 12, 13, 0, 30, 0), 399));
                var st2 = VfStore(w);
                var o2 = VfCustom(VfOnly(2, 6, 9, 10), new DateTime(2026, 12, 10), new DateTime(2026, 12, 12));
                using (var d = VfVisit(st2, s, o2, now, today, new MainForm.CardForExport(f)))
                {
                    Ok(d.Error == null && d.Charts.Count == 4, "VC02: four charts for the finished range");
                    var r12 = VfRow(VfTable(d, 9), "2026-12-12");
                    Ok(r12 != null && r12[1] == "60" && r12[2] == "150" && r12[4] == "288", "VC02: daily range 12 Dec: 288 readings, no reading from the 13th (" + string.Join("|", r12 ?? new string[0]) + ")");
                    Eq(3 * 288, VfSum(VfTable(d, 10), I18n.T("Readings")), "VC02: distribution: three whole days, midnight of the 13th not included");
                    var g10 = VfRow(VfTable(d, 2), "2026-12-10");
                    Ok(g10 != null && g10[1] != "" && g10[3] == "150", "VC02: GMI 10 Dec uses the 14 days before the start (" + string.Join("|", g10 ?? new string[0]) + ")");
                    var e12 = VfRow(VfTable(d, 6), "2026-12-12");
                    Ok(e12 != null && e12[1] == "1" && e12[2] == "15", "VC02: a low starting 23:45 on 12 Dec is judged on its full length past midnight and counted for its 15 minutes in the period (" + string.Join("|", e12 ?? new string[0]) + ")");
                }
            });
        }

        // ------------------------------------------------------------------ VC-04

        /// <summary>A card that draws through the real one but fails on one view, and records the pictures it handed out.</summary>
        sealed class VfFailCard : IReportCard
        {
            readonly IReportCard real;
            public int FailOn = -1;
            public readonly List<Bitmap> Made = new List<Bitmap>();
            public VfFailCard(IReportCard real) { this.real = real; }
            public DateTime Start { get { return real.Start; } set { real.Start = value; } }
            public DateTime End { get { return real.End; } set { real.End = value; } }
            public bool FollowsToday { get { return real.FollowsToday; } set { real.FollowsToday = value; } }
            public int View { get { return real.View; } set { real.View = value; } }
            public string ViewName { get { return real.ViewName; } }
            public string ViewTag { get { return real.ViewTag; } }
            public Bitmap Body(ReportSnapshot rs, out List<string[]> table)
            {
                if (real.View == FailOn) throw new InvalidOperationException("drawing failed");
                var b = real.Body(rs, out table);
                if (b != null) Made.Add(b);
                return b;
            }
        }

        /// <summary>Would fail if a ticked chart with nothing to draw were silently left out (a blank 0-of-0 preview, or a
        /// glossary standing in for the chart), if it got a made-up table, or if a real drawing error looked like an empty
        /// period instead of stopping the report.</summary>
        static void Test_VCfix_04_UnavailableChart()
        {
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var s = V21010Settings(false);
                var f = VfForm(s);
                string noReadings = I18n.T("There are no readings in this period for this chart.");
                string dist = MainForm.DayViewName(10);
                // readings long before the period only
                var st = VfStore(VfEvery5(new DateTime(2026, 11, 1), new DateTime(2026, 11, 3), t => 120));
                var o = VfCustom(VfOnly(10), new DateTime(2026, 12, 20), new DateTime(2026, 12, 22));
                using (var d = VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)))
                {
                    Ok(d.Error == null, "VC04: an empty chart is not an error (" + d.Error + ")");
                    Eq("report", string.Join(",", d.Pages.Select(p => p.Kind)), "VC04: Distribution alone: its page, no table");
                    Ok(d.Pages.Count == 1 && d.Pages[0].Title == dist, "VC04: the page has the chart's title");
                    var c = d.Charts.Single();
                    Ok(c.Body == null && c.Table == null && c.Reason == noReadings, "VC04: no picture, no table, the reason: no readings (" + c.Reason + ")");
                    List<PdfLink> links;
                    using (var b = d.Render(0, out links, false))
                    {
                        int ink = 0;
                        for (int y = b.Height / 4; y < b.Height * 3 / 4; y += 3) for (int x = 0; x < b.Width; x += 3) { var px = b.GetPixel(x, y); if (px.R < 160) ink++; }
                        Ok(ink > 50, "VC04: the page shows the reason in its body (" + ink + " dark samples)");
                    }
                }
                o.Glossary = true;
                using (var d = VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)))
                    Eq("report,glossary", string.Join(",", d.Pages.Select(p => p.Kind)), "VC04: with the glossary, the chart's page still comes first");

                // a sparse period: one day with half an hour of readings; mixed with charts that cannot be drawn (target range)
                var st2 = VfStore(VfEvery5(new DateTime(2026, 12, 21, 3, 0, 0), new DateTime(2026, 12, 21, 3, 35, 0), t => 150));
                var o2 = VfCustom(VfOnly(6, 9, 10), new DateTime(2026, 12, 20), new DateTime(2026, 12, 22));
                o2.Stats = true;
                using (var d = VfVisit(st2, s, o2, now, today, new MainForm.CardForExport(f)))
                {
                    Eq("stats,report,table,report,table,report,table", string.Join(",", d.Pages.Select(p => p.Kind)), "VC04: sparse data: every chart and its table, in order");
                    Eq(2, VfTable(d, 9).Count, "VC04: sparse data: daily range has one real row, no invented days");
                    Ok(d.Charts.All(c => c.Reason == null), "VC04: sparse data: nothing marked unavailable");
                }
                var bad = V21010Settings(false); bad.TargetMin = 200; bad.TargetMax = 100;
                var fb = VfForm(bad);
                using (var d = VfVisit(st2, bad, o2, now, today, new MainForm.CardForExport(fb)))
                {
                    Eq("stats,report,report,table,report,table", string.Join(",", d.Pages.Select(p => p.Kind)), "VC04: mixed: lows and highs unavailable (no table), daily range and distribution drawn");
                    Ok(d.Charts[0].View == 6 && d.Charts[0].Body == null && d.Charts[0].Reason == I18n.T("Invalid target range"), "VC04: mixed: the unavailable chart says why (" + d.Charts[0].Reason + ")");
                    Ok(VfRenders(d), "VC04: mixed: every page renders");
                }

                // a real drawing error stops the revision and releases the pictures already drawn
                var fail = new VfFailCard(new MainForm.CardForExport(f)) { FailOn = 10 };
                bool threw = false;
                try { using (VfVisit(st2, s, VfCustom(VfOnly(9, 10), new DateTime(2026, 12, 20), new DateTime(2026, 12, 22)), now, today, fail)) { } }
                catch (InvalidOperationException) { threw = true; }
                Ok(threw, "VC04: a drawing error is not turned into an empty chart");
                Ok(fail.Made.Count == 1 && VcDisposed(fail.Made[0]), "VC04: the picture drawn before the error is released");
            });
        }

        // ------------------------------------------------------------------ VC-05

        /// <summary>Would fail if the message for no section still named only three sections, if raw readings or the glossary
        /// alone could be output, if ticking one chart did not clear it, or if the new texts were missing in a language.</summary>
        static void Test_VCfix_05_SectionMessage()
        {
            string msg = I18n.T("Choose at least one report section to continue.");
            Ok(msg != "" && !msg.Contains("AGP"), "VC05: the message names no particular section (" + msg + ")");
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                var s = V21010Settings(false);
                var st = VfStore(VfEvery5(new DateTime(2026, 12, 10), new DateTime(2026, 12, 26, 12, 0, 0), t => 120));
                var f = VfForm(s);
                var none = VfOnly();
                foreach (var extra in new[] { "none", "raw", "glossary", "both" })
                {
                    var o = none.Clone(); o.Raw = extra == "raw" || extra == "both"; o.Glossary = extra == "glossary" || extra == "both";
                    using (var d = VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)))
                        Ok(d.Error == msg && d.Count == 0, "VC05: " + extra + ": the generic message, nothing to output");
                }
                var tg = ExportTarget.For(ExportKind.Visit, st);
                Theme.Apply(new AppSettings());
                using (var dlg = new ExportDialog(tg, o => VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)), () => tg))
                {
                    dlg.FlushPending();
                    var boxes = new List<CheckBox>(); var stack = new Stack<Control>(); stack.Push(dlg);
                    while (stack.Count > 0) { var c = stack.Pop(); var cb = c as CheckBox; if (cb != null) boxes.Add(cb); foreach (Control k in c.Controls) stack.Push(k); }
                    foreach (var name in new[] { I18n.T("Statistics summary"), I18n.T("History graph"), I18n.T("Daily patterns (AGP)") })
                    {
                        var b = boxes.FirstOrDefault(x => x.Text == name);
                        Ok(b != null, "VC05: dialog has " + name);
                        if (b != null) b.Checked = false;
                    }
                    dlg.FlushPending();
                    var save = (Button)typeof(ExportDialog).GetField("save", VfAll).GetValue(dlg);
                    var print = (Button)typeof(ExportDialog).GetField("print", VfAll).GetValue(dlg);
                    var err = (Label)typeof(ExportDialog).GetField("periodError", VfAll).GetValue(dlg);
                    Ok(!dlg.CanOutput() && !save.Enabled && !print.Enabled, "VC05: dialog: no section, Save and Print disabled");
                    Ok(EpShown(err) && err.Text == msg, "VC05: dialog shows the generic message (" + err.Text + ")");
                    boxes.First(x => x.Text == MainForm.DayViewName(9)).Checked = true;
                    dlg.FlushPending();
                    Ok(dlg.CanOutput() && save.Enabled && print.Enabled && !EpShown(err), "VC05: one chart ticked clears the message");
                }
            });
            // the new and changed texts, in every language
            var keys = File.ReadAllLines(Path.Combine("lang", "keys.txt"));
            string keep = I18n.Lang;
            try
            {
                foreach (var en in new[] { "Choose at least one report section to continue.", "There are no readings in this period for this chart.",
                    "There is not enough data for this chart in this period." })
                {
                    var line = keys.FirstOrDefault(l => l.EndsWith("|" + en, StringComparison.Ordinal));
                    Ok(line != null, "VC05: key for " + en);
                    if (line == null) continue;
                    string id = line.Substring(0, line.IndexOf('|'));
                    foreach (var lang in new[] { "es", "de", "fil", "fr", "it", "ja", "nl", "pl", "pt", "ru", "tr", "zh" })
                    {
                        var tr = File.ReadAllLines(Path.Combine("lang", lang + ".txt")).FirstOrDefault(l => l.StartsWith(id + "|", StringComparison.Ordinal));
                        Ok(tr != null && tr.Length > id.Length + 1, "VC05: " + lang + " has " + id);
                        I18n.Init(lang);
                        Ok(I18n.T(en) != en && tr != null && I18n.T(en) == tr.Substring(id.Length + 1), "VC05: " + lang + " looks up " + id);
                    }
                    I18n.Init("en");
                    Eq(en, I18n.T(en), "VC05: English keeps its text for " + id);
                }
                Ok(!File.ReadAllLines(Path.Combine("lang", "es.txt")).Any(l => l.EndsWith("|Elige al menos una sección: resumen de estadísticas, gráfico del historial o patrones diarios (AGP).", StringComparison.Ordinal)),
                    "VC05: the old three-section text is gone");
            }
            finally { I18n.Init(keep); }
        }
    }
}
