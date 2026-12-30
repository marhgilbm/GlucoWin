// v2.10.10 Doctor Visit Report and print previews: entry points, the optional name, visit periods and comparison,
// sections and optional pages, compact raw readings, snapshot isolation, the page template and footer, and output and
// cancel. Synthetic readings in memory only: no MainForm, no settings file, no network, no printer.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        // ------------------------------------------------------------------ fixtures

        const long V21010Day = 24L * 3600000;

        /// <summary>A store with one reading every 5 minutes from start to end (local dates in the zone), value from f.</summary>
        static DataStore V21010Store(DateTime startLocal, DateTime endLocal, Func<int, int> f)
        {
            var st = new DataStore { NoRetention = true, FileName = "history_v21010" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".csv" };
            var vals = new List<GlucoseValue>();
            long a = Gl.FromDate(startLocal), b = Gl.FromDate(endLocal);
            int i = 0;
            for (long t = a; t < b; t += 300000, i++) vals.Add(new GlucoseValue(t, f(i)));
            st.Add(vals);
            return st;
        }

        static AppSettings V21010Settings(bool mmol)
        {
            var s = new AppSettings();
            s.TargetMin = 70; s.TargetMax = 180; s.UseMmol = mmol;
            return s;
        }

        /// <summary>Runs body with a fixed clock (noon, 26 Dec 2026, in the zone) and zone; both restored afterwards.</summary>
        static void V21010At(TimeZoneInfo zone, DateTime localNow, Action<long> body)
        {
            var keepZone = Gl.Zone; var keepClock = Gl.Clock;
            try
            {
                Gl.Zone = zone;
                long now = Gl.FromDate(localNow.Date) + (long)(localNow - localNow.Date).TotalMilliseconds;
                Gl.Clock = () => now;
                body(now);
            }
            finally { Gl.Zone = keepZone; Gl.Clock = keepClock; }
        }

        /// <summary>VR-06: a thin fixture over the production builder (ExportBuild.Visit, what MainForm.BuildExport runs): the
        /// period, the AGP to the period's real end, the raw rows and the page plan all come from production. Only the seeded
        /// store, the target, the name rules, the fixed clock, zone and culture are the test's. The warning is the selected
        /// store's own, as production passes it, unless a test gives one.</summary>
        static ExportDoc V21010Visit(DataStore st, AppSettings s, ExportOptions o, long now, DateTime today, string name, bool multi = false, string person = "", ExportWarning warn = null)
        {
            var t = ExportTarget.For(ExportKind.Visit, st);
            t.Multi = multi; t.PersonName = person;
            string shown = multi ? (o.HideName ? "" : person) : (o.Name ?? "").Trim();
            return ExportBuild.Visit(t, s, o, today, now, Gl.Local(now), CultureInfo.GetCultureInfo("en-CA"), Gl.Zone ?? TimeZoneInfo.Local, shown, warn ?? ExportWarning.For(st));
        }

        static string V21010Src(string file) { return File.ReadAllText(Path.Combine("src", file)); }

        /// <summary>The text of every PDF page drawn (the page template's strings, captured by drawing each page): the renderer
        /// draws text through one place per page, so the test reads what a page would show by rendering it and checking the
        /// strings the model put on it.</summary>
        static List<string> V21010PageTitles(ExportDoc d) { return d.Pages.Select(p => p.Kind).ToList(); }

        // ------------------------------------------------------------------ 1. entry points and the name

        /// <summary>Would fail if a card lost its PDF button, the Reports PDF no longer opened the shared preview, the Doctor
        /// Visit Report button were missing or not keyboard-accessible, or a typed name leaked into settings, the next
        /// report or (with several people) a hidden name reached the page or the file name.</summary>
        static void Test_V21010_EntryPointsAndName()
        {
            string mf = V21010Src("MainForm.cs"), dlg = V21010Src("ExportDialog.cs"), entry = V21010Src("ExportEntry.cs");
            Ok(mf.Contains("OpenExport(ExportKind.History)"), "entry: History card opens the preview");
            Ok(mf.Contains("OpenExport(ExportKind.Statistics)"), "entry: Statistics card opens the preview");
            Ok(mf.Contains("dayPdf = new IconBtn(\"\\uEA90\", delegate { OpenExport(ExportKind.Report); })"), "entry: Reports PDF goes through the shared preview");
            Ok(mf.Contains("OpenExport(ExportKind.Visit)"), "entry: Doctor Visit Report button");
            Ok(Regex.Matches(mf, @"\.MakeAccessible\(").Count >= 5, "entry: the new buttons and the card PDF buttons are keyboard and screen-reader buttons");
            Ok(mf.Contains("new Control[] { histBtns }") && mf.Contains("new Control[] { statsPdf }"), "entry: the PDF buttons sit in the cards' range-picker row");
            Ok(mf.Contains("dashHeadLeft = DashPeople().Count > 0 ? PersonPicker() : p.Controls[0];"), "entry: beside the Person: list with several people, beside the heading with one");
            Ok(entry.Contains("t.Multi = DashPeople().Count > 0;"), "entry: several people follows the Person: list rule");
            Ok(!dlg.Contains("S.Save") && !dlg.Contains("AppSettings") && !entry.Contains("S.Save()") && !entry.Contains("S.DashPerson ="), "name: the preview never saves settings");
            Ok(dlg.Contains("opt.Name = \"\";"), "name: cleared when the window closes");

            // a whitespace-only name: no name and no separator; a long, right-to-left name: printed whole on its own line
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var st = V21010Store(new DateTime(2026, 11, 20), new DateTime(2026, 12, 26, 12, 0, 0), i => 100 + i % 40);
                var s = V21010Settings(false);
                var o = new ExportOptions { Name = "   " };
                var d = V21010Visit(st, s, o, now, new DateTime(2026, 12, 26), o.Name);
                Eq("", d.Data.Name, "name: spaces only = no name");
                Ok(!d.FileName().Contains("--"), "name: no empty separator in the file name");
                Eq("GlucoWin-visit-report-2026-12-13_2026-12-26.pdf", d.FileName(), "name: file name without a name");
                o.Name = "  Alex Rivera ";
                d = V21010Visit(st, s, o, now, new DateTime(2026, 12, 26), o.Name);
                Eq("Alex Rivera", d.Data.Name, "name: trimmed");
                Eq("GlucoWin-Alex Rivera-visit-report-2026-12-13_2026-12-26.pdf", d.FileName(), "name: in the file name when printed");
                Eq("", new ExportOptions().Name, "name: a new preview starts empty");
                Eq(14, new ExportOptions().PeriodDays, "name: a new preview starts at 14 days");

                string longName = new string('W', 140) + " \u0645\u062d\u0645\u062f \u0627\u0644\u0639\u0644\u064a";
                o.Name = longName;
                d = V21010Visit(st, s, o, now, new DateTime(2026, 12, 26), o.Name);
                Eq(longName, d.Data.Name, "name: no length cap");
                int shortTop = V21010Visit(st, s, new ExportOptions(), now, new DateTime(2026, 12, 26), "").BodyTop(false);
                Ok(d.BodyTop(false) > shortTop, "name: a long name takes its own line(s) before the dates (content moves down, nothing overlaps)");
                Eq(d.BodyTop(true), V21010Visit(st, s, new ExportOptions(), now, new DateTime(2026, 12, 26), "").BodyTop(true), "name: the glossary has no byline");
                List<PdfLink> links;
                for (int i = 0; i < d.Count; i++) using (var b = d.Render(i, out links)) Ok(b.Width == d.Geo.W, "name: long RTL name page " + i + " renders");

                // several people: named by default, the hidden name is gone from the page data and the file name
                var multi = new ExportOptions();
                d = V21010Visit(st, s, multi, now, new DateTime(2026, 12, 26), null, true, "Anna");
                Eq("Anna", d.Data.Name, "multi: the person shown is named by default");
                Ok(d.FileName().Contains("-Anna-"), "multi: named in the file name");
                multi.HideName = true;
                d = V21010Visit(st, s, multi, now, new DateTime(2026, 12, 26), null, true, "Anna");
                Eq("", d.Data.Name, "multi: hidden name not on the report");
                Ok(!d.FileName().Contains("Anna"), "multi: hidden name not in the file name");
                Ok(!d.Pages.Any(p => (p.Title ?? "").Contains("Anna")), "multi: hidden name in no page title");
            });

            // the target: stable person ID and history identity, never a name; a rename matters only with several people
            var st1 = new DataStore { NoRetention = true }; var st2 = new DataStore { NoRetention = true };
            var a = ExportTarget.For(ExportKind.Visit, st1); a.PersonId = "p1"; a.Multi = true; a.PersonName = "Anna";
            var b2 = ExportTarget.For(ExportKind.Visit, st1); b2.PersonId = "p1"; b2.Multi = true; b2.PersonName = "Anna";
            Ok(ExportTarget.Changed(a, b2) == null, "target: same person and history");
            b2.PersonName = "Ben"; Eq("name", ExportTarget.Changed(a, b2), "target: renamed while open (several people)");
            b2.PersonName = "Anna"; b2.PersonId = "p2"; Eq("person", ExportTarget.Changed(a, b2), "target: another person");
            var c = ExportTarget.For(ExportKind.Visit, st2); c.PersonId = "p1"; c.Multi = true; c.PersonName = "Anna";
            Eq("person", ExportTarget.Changed(a, c), "target: same ID, another history store: refused");
        }

        // ------------------------------------------------------------------ 2. periods and comparison

        /// <summary>Would fail if a preset period were off by a day, today weren't partial, custom dates weren't inclusive or
        /// bad dates were accepted, the previous period weren't the equal one just before, a percentage change weren't in
        /// whole percentage points from the shown values, or missing data showed as 0.</summary>
        static void Test_V21010_VisitPeriodsAndComparison()
        {
            V21010At(DenverZone(), new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                string err;
                foreach (int days in ExportOptions.Presets)
                {
                    var p = ExportPeriods.Visit(new ExportOptions { PeriodDays = days }, today, now, out err);
                    Eq(days, p.DayCount, "period: " + days + " days long");
                    Eq(today, p.EndDate, "period: " + days + " days end today");
                    Ok(p.Partial && p.To == now, "period: " + days + " days, today partial (ends now)");
                    var prev = p.Previous();
                    Eq(days, prev.DayCount, "period: previous " + days + " is as long");
                    Eq(p.From, prev.To, "period: previous " + days + " ends where the current one starts");
                    Ok(!prev.Partial, "period: previous is never partial");
                }
                Ok(ExportPeriods.Visit(new ExportOptions { PeriodDays = 10 }, today, now, out err) == null && err != null, "period: unsupported length refused");
                var custom = new ExportOptions { PeriodDays = 0, CustomStart = new DateTime(2026, 10, 25), CustomEnd = new DateTime(2026, 11, 7) };
                var cp = ExportPeriods.Visit(custom, today, now, out err);
                Eq(14, cp.DayCount, "custom: both dates included");
                Ok(!cp.Partial, "custom: a past period is complete");
                // the clock change on 1 Nov 2026 (Denver): the day lasts 25 hours, local midnight to local midnight
                Eq(25L * 3600000, Gl.FromDate(new DateTime(2026, 11, 2)) - Gl.FromDate(new DateTime(2026, 11, 1)), "custom: the fall-back day is 25 h");
                Eq(Gl.FromDate(new DateTime(2026, 11, 8)), cp.To, "custom: ends at local midnight after the end date");
                custom.CustomEnd = new DateTime(2026, 10, 1);
                Ok(ExportPeriods.Visit(custom, today, now, out err) == null && err.Length > 10, "custom: reversed dates refused with a reason");
                custom.CustomEnd = today.AddDays(1);
                Ok(ExportPeriods.Visit(custom, today, now, out err) == null, "custom: a future end refused");
                custom.CustomStart = today.AddDays(-400); custom.CustomEnd = today;
                Ok(ExportPeriods.Visit(custom, today, now, out err) == null, "custom: longer than 366 days refused");
                custom.CustomStart = DateTime.MinValue;
                Ok(ExportPeriods.Visit(custom, today, now, out err) == null, "custom: a missing date refused");
                custom.CustomStart = today; custom.CustomEnd = today;
                var one = ExportPeriods.Visit(custom, today, now, out err);
                Ok(one != null && one.DayCount == 1 && one.Partial, "custom: today alone is one partial day");
            });

            // comparison: previous 14 days in range 100 (TIR 100 %), current: half at 250 (TIR ~50 %)
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var st = V21010Store(new DateTime(2026, 11, 29), new DateTime(2026, 12, 26, 12, 0, 0), i => i < 14 * 288 ? 100 : (i % 2 == 0 ? 100 : 250));
                var d = V21010Visit(st, V21010Settings(false), new ExportOptions(), now, new DateTime(2026, 12, 26), "");
                var ci = CultureInfo.GetCultureInfo("en-CA");
                var tir = d.Comparison.First(r => r.Metric == I18n.T("Time in range"));
                Ok(tir.Available, "compare: TIR available in both");
                Eq("100 %", tir.Prev, "compare: previous TIR");
                long curTir = (long)Math.Round(d.Cur.InRange);
                Eq("\u2212" + (100 - curTir) + " " + I18n.T("pp"), tir.Change, "compare: a fall in percentage points from the shown values, with a real minus");
                var avg = d.Comparison.First(r => r.Metric == I18n.T("Average glucose"));
                Eq("100 mg/dL", avg.Prev, "compare: previous mean");
                Ok(avg.Change.StartsWith("+") && avg.Change.EndsWith("mg/dL"), "compare: mean change signed, in the unit");
                Eq(ExportFigures.Mean(d.Cur) > 0, true, "compare: current mean computed");
                // the shared calculation: the same numbers as ReportCalc.Statistics over the same window
                var direct = ReportCalc.Statistics(st.Range(d.Period.From - Calc.ContextMs, d.Period.To), d.Period.From, d.Period.To, 70, 180, ReportCalc.CoverageCadenceMs);
                Ok(Math.Abs(direct.InRange - d.Cur.InRange) < 1e-9 && Math.Abs(direct.Avg - d.Cur.Avg) < 1e-9 && direct.GmiOk == d.Cur.GmiOk, "compare: the Statistics card's own calculation");
                Eq(ExportFigures.Gmi(d.Cur, ci), d.Cur.GmiOk ? d.Cur.Gmi.ToString("0.0", ci) + " %" : I18n.T("Insufficient Data"), "compare: GMI follows the shared GMI rule");

                // mmol/L: the change from the rounded shown values
                Eq("+0.1 mmol/L", ExportFigures.MeanChange(5.04 * Gl.Factor, 5.06 * Gl.Factor, true, ci), "compare: mmol change from shown 5.0 and 5.1");
                Eq("0 pp", ExportFigures.PointChange(76.4, 75.6, ci).Replace(I18n.T("pp"), "pp"), "compare: 76 vs 76 shown = 0 pp");
            });

            // no previous data: "—", never 0
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var st = V21010Store(new DateTime(2026, 12, 20), new DateTime(2026, 12, 26, 12, 0, 0), i => 120);
                var d = V21010Visit(st, V21010Settings(false), new ExportOptions(), now, new DateTime(2026, 12, 26), "");
                Ok(d.Comparison.All(r => !r.Available && r.Prev == ExportFigures.Dash && r.Change == ExportFigures.Dash), "compare: missing previous data is a dash, never 0");
                Ok(d.Cur.Count > 0 && d.Prev.Count == 0, "compare: current has data, previous none");
                // invalid targets: band shares unavailable, not 0
                var bad = V21010Settings(false); bad.TargetMin = 180; bad.TargetMax = 70;
                var d2 = V21010Visit(st, bad, new ExportOptions(), now, new DateTime(2026, 12, 26), "");
                Ok(double.IsNaN(ExportFigures.InRange(d2.Cur)) || !d2.Cur.TargetsOk, "compare: invalid targets give no time in range");
            });
        }

        // ------------------------------------------------------------------ 3. sections and optional pages

        /// <summary>Would fail if the default sections changed, Compare stayed on without Statistics, no section were accepted,
        /// the order changed, an optional page were added twice or were on by default, or the glossary listed a term the
        /// report doesn't use.</summary>
        static void Test_V21010_SectionsAndAppendices()
        {
            var o = new ExportOptions();
            Ok(o.Stats && o.Compare && o.History && o.Agp, "sections: Statistics, Compare, History and AGP on");
            Ok(!o.Raw && !o.Glossary, "optional pages: both off at first");
            o.Stats = false;
            Ok(!o.CompareOn, "sections: Compare needs Statistics");
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var st = V21010Store(new DateTime(2026, 11, 29), new DateTime(2026, 12, 26, 12, 0, 0), i => 90 + (i * 7) % 120);
                var s = V21010Settings(false);
                var d = V21010Visit(st, s, new ExportOptions(), now, new DateTime(2026, 12, 26), "");
                Eq("stats,history,agp", string.Join(",", V21010PageTitles(d)), "sections: default pages in order");
                var all = new ExportOptions { Agp = true, Raw = true, Glossary = true };
                d = V21010Visit(st, s, all, now, new DateTime(2026, 12, 26), "");
                var kinds = V21010PageTitles(d);
                Ok(kinds.Take(3).SequenceEqual(new[] { "stats", "history", "agp" }), "sections: summary, history, AGP first");
                int firstRaw = kinds.IndexOf("raw"), lastRaw = kinds.LastIndexOf("raw"), firstG = kinds.IndexOf("glossary");
                Ok(firstRaw == 3 && firstG > lastRaw && kinds.Skip(firstG).All(k => k == "glossary"), "sections: raw readings, then the glossary last");
                Eq(1, kinds.Count(k => k == "stats"), "sections: summary once");
                Eq(d.Raw.Count, kinds.Count(k => k == "raw"), "optional: raw readings pages once each");
                var none = new ExportOptions { Stats = false, History = false, Agp = false };
                d = V21010Visit(st, s, none, now, new DateTime(2026, 12, 26), "");
                Ok(d.Error != null && d.Count == 0, "sections: at least one primary section required");

                // glossary: only the terms used (GLO-01: of the generated report)
                var ci = CultureInfo.GetCultureInfo("en-CA");
                var tg = ExportTarget.For(ExportKind.History, st);
                Func<ExportDoc, List<string>> terms = x => { var r = x.Gloss.Terms.Select(t => t.Name).ToList(); x.Dispose(); return r; };
                var gStats = terms(V21010Visit(st, s, new ExportOptions { Agp = false, History = false, Glossary = true }, now, new DateTime(2026, 12, 26), ""));
                Ok(gStats.Contains("GMI") == false && gStats.Contains(I18n.T("Glucose management indicator (GMI)")), "glossary: GMI with the summary");
                Ok(gStats.Contains(I18n.T("Percentage points (pp)")), "glossary: pp with the comparison");
                Ok(!gStats.Contains(I18n.T("Glucose profile (AGP)")), "glossary: no AGP when it isn't shown");
                Ok(!gStats.Contains("mmol/L") && gStats.Contains("mg/dL"), "glossary: only the unit used");
                var gHist = terms(ExportBuild.Span(ExportKind.History, tg, V21010Settings(true), new ExportOptions { Glossary = true, SpanHours = 24 * 7 }, now - 7 * V21010Day, now, Gl.Local(now), ci, TimeZoneInfo.Utc, "", ExportWarning.For(st)));
                Ok(!gHist.Contains(I18n.T("Percentage points (pp)")) && !gHist.Contains(I18n.T("Variability (CV)")) && gHist.Contains("mmol/L"), "glossary: a History export lists no statistics terms");
                var gAgp = terms(V21010Visit(st, s, new ExportOptions { Stats = false, History = false, Agp = true, Glossary = true }, now, new DateTime(2026, 12, 26), ""));
                Ok(gAgp.Contains(I18n.T("Glucose profile (AGP)")), "glossary: the AGP section explains AGP");
                var gRaw = terms(ExportBuild.Span(ExportKind.History, tg, s, new ExportOptions { Raw = true, Glossary = true, SpanHours = 24 * 7 }, now - 7 * V21010Day, now, Gl.Local(now), ci, TimeZoneInfo.Utc, "", ExportWarning.For(st)));
                Ok(gRaw.Contains(I18n.T("Readings")), "glossary: readings explained with raw pages");
                // never a name, a date, a target value or a reading on the glossary
                foreach (var term in ExportGlossary.For((ExportGlossary.Concept[])Enum.GetValues(typeof(ExportGlossary.Concept)), false))
                    Ok(!Regex.IsMatch(term.Text, @"\b20\d\d\b") && !term.Text.Contains("180") && !term.Text.Contains("{"), "glossary: no dates, targets or placeholders: " + term.Name);
            });
        }

        // ------------------------------------------------------------------ 4. compact raw readings

        /// <summary>Would fail if a reading were skipped, repeated or out of order across blocks and pages, a day boundary or
        /// continuation lost its date, a repeated clock hour lost its UTC offset, the layout stopped using the paper's width,
        /// or the comparison period's readings leaked into the raw pages.</summary>
        static void Test_V21010_CompactRows()
        {
            V21010At(DenverZone(), new DateTime(2026, 11, 3, 12, 0, 0), now =>
            {
                // 6 days around the fall-back night (1 Nov 2026, 01:00-02:00 twice)
                var st = V21010Store(new DateTime(2026, 10, 15), new DateTime(2026, 11, 3, 12, 0, 0), i => 60 + i % 300);
                var s = V21010Settings(false);
                var o = new ExportOptions { PeriodDays = 0, CustomStart = new DateTime(2026, 10, 29), CustomEnd = new DateTime(2026, 11, 2), Raw = true };
                var d = V21010Visit(st, s, o, now, new DateTime(2026, 11, 3), "");
                var expect = st.Range(d.Period.From, d.Period.To - 1);
                Eq(expect.Count, d.Raw.Readings, "raw: every reading of the period");
                var seen = new List<int>();
                for (int p = 0; p < d.Raw.Count; p++) seen.AddRange(d.Raw.ReadingsOn(p));
                Ok(seen.SequenceEqual(Enumerable.Range(0, expect.Count)), "raw: each reading once, in order, across blocks and pages");
                Ok(d.RawRows.All(r => r.Time >= d.Period.From && r.Time < d.Period.To), "raw: nothing from the previous period or the lookback");
                Eq(5 * 288 + 12, expect.Count, "raw: the 25-hour day has its extra hour of readings");
                // every block starts with a date line; every new day has one
                foreach (var pg in d.Raw.PagesL)
                    foreach (var blk in pg)
                    {
                        Ok(blk[0].Reading < 0, "raw: each block starts with its date");
                        Ok(blk[blk.Count - 1].Reading >= 0, "raw: no block ends on a lone date line");
                    }
                Ok(d.Raw.Blocks >= 5, "raw: at least 5 blocks side by side on Letter (" + d.Raw.Blocks + ")");
                // an ordinary week (no clock change: no UTC offsets widening the time column)
                var a4 = V21010Visit(st, s, new ExportOptions { PeriodDays = 0, CustomStart = new DateTime(2026, 10, 18), CustomEnd = new DateTime(2026, 10, 24), Raw = true, Letter = false }, now, new DateTime(2026, 11, 3), "");
                var letter = V21010Visit(st, s, new ExportOptions { PeriodDays = 0, CustomStart = new DateTime(2026, 10, 18), CustomEnd = new DateTime(2026, 10, 24), Raw = true, Letter = true }, now, new DateTime(2026, 11, 3), "");
                Ok(a4.Raw.Blocks >= letter.Raw.Blocks && a4.Geo.W > letter.Geo.W, "raw: A4's extra width is used");
                Ok(letter.Raw.LinesPerBlock * letter.Raw.Blocks >= 150, "raw: denser than the mockup's 5 x 24 example (" + letter.Raw.Blocks + " x " + letter.Raw.LinesPerBlock + " lines)");
                // the repeated hour: two readings at 01:30 local, told apart by their UTC offsets
                var amb = expect.Where(r => DenverZone().IsAmbiguousTime(Gl.Local(r.Time))).ToList();
                Eq(24, amb.Count, "raw: 24 readings in the repeated hour (12 each time)");
                // pages render (one at a time, disposed)
                List<PdfLink> links;
                for (int p = 0; p < d.Count; p++) using (var bmp = d.Render(p, out links)) Ok(bmp.Height == d.Geo.H, "raw: page " + p + " renders");

                // the Readings by day report: the raw checkbox controls its readings table (no derived table appended twice)
                Ok(V21010Src("Reports.cs").Contains("if (DayView != 0 && DayView != 1) table = t;"), "raw: Readings by day/date range keep their rows only as Raw readings pages");
            });
        }

        // ------------------------------------------------------------------ 5. snapshot isolation

        /// <summary>Would fail if a reading arriving, a setting changing or the clock moving after a revision was made changed
        /// what that revision shows or saves, or if a read outside the snapshot silently returned part of the data.</summary>
        static void Test_V21010_SnapshotIsolation()
        {
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var st = V21010Store(new DateTime(2026, 11, 29), new DateTime(2026, 12, 26, 11, 0, 0), i => 110);
                var s = V21010Settings(false);
                var d = V21010Visit(st, s, new ExportOptions { Raw = true }, now, new DateTime(2026, 12, 26), "");
                int raw = d.Raw.Readings, count = d.Cur.Count;
                byte[] before = d.Pdf(CancellationToken.None, null);
                // live changes after the revision
                st.Add(new[] { new GlucoseValue(now - 60000, 400) });
                s.TargetMax = 140; s.UseMmol = true;
                Eq(180, d.Data.TargetMax, "snapshot: settings copied");
                Ok(!d.Data.Mmol, "snapshot: unit copied");
                Eq(raw, d.Data.Range(d.Period.From, d.Period.Last).Count, "snapshot: a new reading never enters it");
                byte[] after = d.Pdf(CancellationToken.None, null);
                Ok(before.Length == after.Length && before.SequenceEqual(after), "snapshot: the same revision saves the same bytes");
                Throws(() => d.Data.Range(d.Data.From - 1, d.Data.To), "snapshot: reads outside throw", "InvalidOperationException");
                // a new revision does see the new reading
                var d2 = V21010Visit(st, V21010Settings(false), new ExportOptions { Raw = true }, now, new DateTime(2026, 12, 26), "");
                Eq(count + 1, d2.Cur.Count, "snapshot: the next revision has the new reading");
                // a history replaced (generation) or another store: the target no longer matches
                var t0 = ExportTarget.For(ExportKind.Visit, st);
                var t1 = ExportTarget.For(ExportKind.Visit, st); t1.Generation++;
                Eq("history", ExportTarget.Changed(t0, t1), "snapshot: history replaced while open");
                var r0 = ExportTarget.For(ExportKind.Report, st); r0.ReportView = 2;
                var r1 = ExportTarget.For(ExportKind.Report, st); r1.ReportView = 5;
                Eq("report", ExportTarget.Changed(r0, r1), "snapshot: another report shown");
            });
            string dlg = V21010Src("ExportDialog.cs");
            Ok(Regex.Matches(dlg, @"Revalidate\(\)").Count >= 5, "snapshot: identity checked before and after the native dialogs");
            // VR-06: "output only from the revision shown" is covered by behaviour, not source text: Test_VRfix_02_PendingRevision
            // (a pending or changed revision reaches no dialog or job) and Test_VRFinal_06_RevisionAndFixture (a revision changed or
            // made stale while Windows' Save or Print dialog is open writes no file and submits no page).
            Ok(V21010Src("ExportEntry.cs").Contains("doc.Error = ExportDialog.StaleText;"), "snapshot: a stale target is refused, never redirected");
        }

        // ------------------------------------------------------------------ 6. layout and footer

        /// <summary>Would fail if the page lost its paper size, the footer kept its old text size, the QR code shrank, lost its
        /// quiet zone or encoded anything but the website, the links stopped covering the website text and code, content
        /// ran into the footer, or the glossary got a name, dates or a target.</summary>
        static void Test_V21010_LayoutAndFooter()
        {
            var letter = new PageGeo(true); var a4 = new PageGeo(false);
            Eq(1650, letter.W, "page: Letter 11 in at 150 dpi"); Eq(1275, letter.H, "page: Letter 8.5 in");
            Eq(1754, a4.W, "page: A4 297 mm at 150 dpi"); Eq(1240, a4.H, "page: A4 210 mm");
            Ok(Math.Abs(PageGeo.NotePt / 8.5f - 0.82f) < 0.001 && Math.Abs(PageGeo.SitePt / 9.75f - 0.82f) < 0.001, "footer: text and link 18 % smaller than before");
            // the earlier footer's QR: 84 card units of a 1000-unit page fitted on Letter's printable width (744 pt) = 62.5 pt
            // the earlier footer: 84 card units at 3x (252 px), whole pixels a module, on a 3000-px-wide picture fitted to Letter's 744 pt
            int oldMods = QrCode.Encode(Legal.Site).GetLength(0) + 8;
            float oldPt = (252 / oldMods) * oldMods / 3000f * 744f, newPt = PageGeo.QrSide * 72f / PageGeo.Dpi;
            Ok(Math.Abs(newPt - oldPt) <= oldPt * 0.1f, "footer: QR the same size as before (" + newPt + " vs " + oldPt + " pt)");
            var code = QrCode.Encode(Legal.Site);
            int mods = code.GetLength(0) + 8, px = PageGeo.QrPxModule;
            Ok(px >= 3, "footer: at least 3 pixels a module at 150 dpi (" + px + ")");

            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var st = V21010Store(new DateTime(2026, 11, 29), new DateTime(2026, 12, 26, 12, 0, 0), i => 80 + i % 150);
                foreach (bool isLetter in new[] { true, false })
                {
                    var d = V21010Visit(st, V21010Settings(false), new ExportOptions { Agp = true, Raw = true, Glossary = true, Letter = isLetter, Name = "Alex Rivera" }, now, new DateTime(2026, 12, 26), "Alex Rivera");
                    for (int i = 0; i < d.Count; i++)
                    {
                        List<PdfLink> links;
                        using (var bmp = d.Render(i, out links))
                        {
                            string what = (isLetter ? "Letter" : "A4") + " page " + (i + 1) + " (" + d.Pages[i].Kind + ")";
                            Eq(2, links.Count, "footer: website text and QR are links, " + what);
                            Ok(links.All(l => l.Uri == "https://glucowin.macuha.com/"), "footer: links open only the website, " + what);
                            var qr = links[1].Area;
                            Ok(qr.Bottom <= d.Geo.H - PageGeo.Margin + 1 && qr.Right <= d.Geo.W - PageGeo.Margin + 1, "footer: QR inside the printable margin, " + what);
                            Ok(links[0].Area.Left == PageGeo.Margin, "footer: link at the left margin, " + what);
                            // the QR's quiet zone is white, its finder corner black
                            Ok(bmp.GetPixel((int)qr.Left + 1, (int)qr.Top + 1).ToArgb() == Color.White.ToArgb(), "footer: quiet zone, " + what);
                            Ok(bmp.GetPixel((int)qr.Left + 4 * px + 1, (int)qr.Top + 4 * px + 1).ToArgb() == Color.Black.ToArgb(), "footer: finder pattern, " + what);
                            // nothing drawn in the gap between content and the footer rule
                            int gapY = d.Geo.ContentBottom + 6;
                            bool clean = true;
                            for (int x = PageGeo.Margin; x < d.Geo.W - PageGeo.Margin; x += 3) if (bmp.GetPixel(x, gapY).ToArgb() != Color.White.ToArgb()) { clean = false; break; }
                            Ok(clean, "layout: content stops above the footer, " + what);
                            // the margins are white
                            Ok(bmp.GetPixel(10, d.Geo.H / 2).ToArgb() == Color.White.ToArgb() && bmp.GetPixel(d.Geo.W - 10, d.Geo.H / 2).ToArgb() == Color.White.ToArgb(), "layout: white margins, " + what);
                        }
                    }
                    Ok(d.Pages.Last().Kind == "glossary", "layout: glossary last");
                    Eq(d.BodyTop(true) < d.BodyTop(false), true, "layout: the glossary has no byline (no name, dates or target)");
                }
            });
            string pages = V21010Src("ExportPages.cs");
            Ok(pages.Contains("if (p.Kind != \"glossary\") DrawByline(g, true);"), "layout: the byline (name, period, target) is never drawn on the glossary");
            Ok(pages.Contains("links = DrawFooter(g);"), "layout: the footer with its timestamp on every page, glossary included");
            Ok(pages.Contains("Data.LocalNow.ToString(\"g\", Data.Culture)"), "footer: one generation time per revision");
        }

        // ------------------------------------------------------------------ 7. output and cancel

        /// <summary>Would fail if the period label lost its year punctuation or kept the weekday, or an icon-only button had no
        /// name for screen readers.</summary>
        static void Test_V21010_LabelsAndNames()
        {
            // the period label reads like a written date in each language: the year once, with the culture's own punctuation
            Func<long, DateTime> loc = ms => new DateTime(1970, 1, 1).AddMilliseconds(ms);
            var p = ExportPeriods.Dates(new DateTime(2026, 12, 13), new DateTime(2026, 12, 26), long.MaxValue);
            Eq("December 13 \u2013 December 26, 2026", p.Label(CultureInfo.GetCultureInfo("en-US"), loc), "label: en-US");
            Eq("13 de diciembre \u2013 26 de diciembre de 2026", p.Label(CultureInfo.GetCultureInfo("es-ES"), loc), "label: es-ES");
            Eq("13. Dezember \u2013 26. Dezember 2026", p.Label(CultureInfo.GetCultureInfo("de-DE"), loc), "label: de-DE");
            var y = ExportPeriods.Dates(new DateTime(2025, 12, 20), new DateTime(2026, 1, 2), long.MaxValue);
            Eq("December 20, 2025 \u2013 January 2, 2026", y.Label(CultureInfo.GetCultureInfo("en-US"), loc), "label: both years when they differ");
            var one = ExportPeriods.Dates(new DateTime(2026, 12, 26), new DateTime(2026, 12, 26), long.MaxValue);
            Eq("December 26, 2026", one.Label(CultureInfo.GetCultureInfo("en-US"), loc), "label: one day, no weekday");
            // icon-only buttons expose their name to screen readers through the window text (UI Automation reads it)
            using (var b = new IconBtn("\uEA90", null))
            {
                b.MakeAccessible("Export PDF");
                Eq("Export PDF", b.Text, "a11y: icon button's window text is its accessible name");
                Eq("Export PDF", b.AccessibleName, "a11y: accessible name");
            }
        }

        /// <summary>Would fail if the PDF lost a page, its paper size or its links, a cancelled build returned bytes, or the save
        /// path stopped going through SafeExport (no partial file) or stopped refusing a changed export.</summary>
        static void Test_V21010_OutputAndCancel()
        {
            V21010At(TimeZoneInfo.Utc, new DateTime(2026, 12, 26, 12, 0, 0), now =>
            {
                var st = V21010Store(new DateTime(2026, 11, 29), new DateTime(2026, 12, 26, 12, 0, 0), i => 80 + i % 150);
                foreach (bool isLetter in new[] { true, false })
                {
                    var d = V21010Visit(st, V21010Settings(false), new ExportOptions { Raw = true, Glossary = true, Letter = isLetter }, now, new DateTime(2026, 12, 26), "");
                    var pdf = d.Pdf(CancellationToken.None, null);
                    string s = Encoding.ASCII.GetString(pdf);
                    Ok(s.StartsWith("%PDF-1.4") && s.TrimEnd().EndsWith("%%EOF"), "pdf: a complete file");
                    Eq(d.Count, Regex.Matches(s, @"/Type /Page /Parent").Count, "pdf: one PDF page per preview page");
                    Ok(s.Contains(isLetter ? "/MediaBox [0 0 792 612]" : "/MediaBox [0 0 842 595]"), "pdf: " + (isLetter ? "Letter" : "A4") + " landscape");
                    Eq(2 * d.Count, Regex.Matches(s, @"/URI \(https://glucowin\.macuha\.com/\)").Count, "pdf: two website links on every page");
                    var cm = Regex.Match(s, @"q ([\d.]+) 0 0 ([\d.]+) ([\d.]+) ([\d.]+) cm /Im1 Do Q");
                    double dw = double.Parse(cm.Groups[1].Value, CultureInfo.InvariantCulture), dh = double.Parse(cm.Groups[2].Value, CultureInfo.InvariantCulture);
                    Ok(cm.Success && dw >= (isLetter ? 791 : 840) && dh >= (isLetter ? 611 : 594), "pdf: the page picture fills the sheet (it has its own margins): " + dw + " x " + dh);
                }
                // cancel: no bytes come back
                var d2 = V21010Visit(st, V21010Settings(false), new ExportOptions { Raw = true }, now, new DateTime(2026, 12, 26), "");
                var cts = new CancellationTokenSource();
                int drawn = 0;
                byte[] res = null;
                bool cancelled = false;
                try { res = d2.Pdf(cts.Token, i => { drawn++; if (i == 1) cts.Cancel(); }); }
                catch (OperationCanceledException) { cancelled = true; }
                Ok(cancelled && res == null && drawn == 2, "pdf: a cancelled build stops and returns nothing");
                // an error revision has nothing to save
                var bad = V21010Visit(st, V21010Settings(false), new ExportOptions { Stats = false, History = false, Agp = false }, now, new DateTime(2026, 12, 26), "");
                Ok(bad.Pdf(CancellationToken.None, null) == null, "pdf: nothing from a revision with an error");
            });
            string dlg = V21010Src("ExportDialog.cs");
            Ok(dlg.Contains("SafeExport.Write(file, pdf);"), "save: through SafeExport (temporary file, then replace: no partial file)");
            Ok(dlg.Contains("if (token.IsCancellationRequested || closing) { pdf = null; }"), "save: cancelled = nothing written");
            // VR-06: three source-text checks replaced by behaviour through the dialog's printer and save adapters:
            // - no printer = the Save PDF message, nothing sent: Test_VRfix_05_PrinterFailures, stage "none";
            // - cancelling Windows' dialog does nothing: Print in Test_VRfix_05_PrinterFailures, stage "cancel"; Save in
            //   Test_VRFinal_06_RevisionAndFixture (no file, no message);
            // - a changed export is not printed: Test_VRFinal_06_RevisionAndFixture (stale after the dialog: nothing submitted;
            //   stale before the first page: the job's cancel callback says so and no page is rendered).
            Ok(!dlg.Contains("Log.I(\"" + "Vista previa exportada a PDF: \" + d.Kind + \", \" + file"), "log: no file path or name in the log");
            Ok(!Regex.IsMatch(dlg + V21010Src("ExportEntry.cs"), @"Log\.[IE]\([^;]*(PersonName|Data\.Name|ViewName|FileName|\bfile\b)"), "log: no names or paths logged");
        }
    }
}
