using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace GlucoPC
{
    /// <summary>v2.10.10: what a print preview exports. The History, Statistics and Reports cards export their own current
    /// selection; the Doctor Visit Report combines sections over a chosen period.</summary>
    enum ExportKind { History, Statistics, Report, Visit }

    /// <summary>The choices on the left of the preview. Used only by this dialog: nothing here is saved or changes the
    /// dashboard, the sidebar or the person's settings.</summary>
    sealed class ExportOptions
    {
        public static readonly int[] Presets = { 7, 14, 30, 90 };
        /// <summary>Doctor Visit Report period: 7, 14 (default), 30 or 90 days ending today; 0 = the custom dates.</summary>
        public int PeriodDays = 14;
        /// <summary>History and Statistics previews: the range in hours (-1 = everything stored); starts as the card's own range.</summary>
        public int SpanHours;
        /// <summary>EP-01: History and Statistics previews use the custom dates (CustomStart..CustomEnd, whole local days) instead
        /// of a range back from now.</summary>
        public bool SpanCustom;
        public DateTime CustomStart, CustomEnd;
        /// <summary>One person: an optional name for this report only (blank or spaces: no name and no separator).</summary>
        public string Name = "";
        /// <summary>Several people: the person shown is named unless this is ticked.</summary>
        public bool HideName;
        /// <summary>Doctor Visit Report sections: Statistics summary, Compare previous period (needs Statistics), History graph,
        /// Daily patterns (AGP).</summary>
        public bool Stats = true, Compare = true, History = true, Agp = true;
        /// <summary>AGP-01: Daily patterns (AGP)'s own data table after its chart, unticked at first, only with AGP ticked (the
        /// tick is remembered while AGP is unticked, and alone asks for nothing).</summary>
        public bool AgpData;
        public bool AgpTableOn { get { return Agp && AgpData; } }
        /// <summary>Doctor Visit Report: the Reports card's charts that can be added, in the order offered and printed: GMI by
        /// day, lows and highs by day, in range by hour of day, by day of the week, average by hour of day, daily range,
        /// distribution. Not the reading lists (the Recorded readings pages) nor AGP (its own section).</summary>
        public static readonly int[] VisitViews = { 2, 6, 7, 8, 4, 9, 10 };
        /// <summary>The charts ticked, one bit per Reports card view; none at first.</summary>
        public int Views;
        public bool HasView(int view) { return view >= 0 && view < 31 && (Views & (1 << view)) != 0; }
        public void SetView(int view, bool on) { if (view < 0 || view >= 31) return; if (on) Views |= 1 << view; else Views &= ~(1 << view); }
        /// <summary>The charts whose data table is included after them, one bit per view; none at first. Only with the chart
        /// itself ticked.</summary>
        public int DataViews;
        public bool HasData(int view) { return HasView(view) && (DataViews & (1 << view)) != 0; }
        public void SetData(int view, bool on) { if (view < 0 || view >= 31) return; if (on) DataViews |= 1 << view; else DataViews &= ~(1 << view); }
        /// <summary>Optional pages, on every export, both off at first.</summary>
        public bool Raw, Glossary;
        /// <summary>Paper: Letter (true) or A4.</summary>
        public bool Letter;
        public ExportOptions Clone() { return (ExportOptions)MemberwiseClone(); }
        /// <summary>The comparison is shown only with the Statistics summary.</summary>
        public bool CompareOn { get { return Stats && Compare; } }
        /// <summary>At least one primary section (Doctor Visit Report).</summary>
        public bool AnySection { get { return Stats || History || Agp || VisitViews.Any(HasView); } }
    }

    /// <summary>Who and what the export is for: the person (by their stable ID and their history's identity and generation,
    /// never by name), whether other people are followed, and the card's own selection. Taken when the preview opens and
    /// compared again before anything is printed or saved (ExportTarget.Changed).</summary>
    sealed class ExportTarget
    {
        public ExportKind Kind;
        /// <summary>Other people are followed: the person shown is named on the report unless the user hides the name.</summary>
        public bool Multi;
        /// <summary>"" = the main person.</summary>
        public string PersonId = "";
        /// <summary>The person's label as shown on the dashboard (several people only).</summary>
        public string PersonName = "";
        public DataStore Store;
        public long StoreId;
        public int Generation;
        /// <summary>History card: its range in hours (-1 = everything stored). Statistics card: its own range.</summary>
        public int HistoryHours, StatsHours;
        /// <summary>The History and Statistics cards' ranges (hours, -1 = everything stored) and their names, offered in the
        /// preview; choosing one there changes only that export.</summary>
        public int[] Ranges = new int[0];
        public string[] RangeNames = new string[0];
        /// <summary>Today when the preview opened (tests use a fixed day).</summary>
        public DateTime Today;
        /// <summary>Reports card: the report on show and its dates.</summary>
        public int ReportView;
        public DateTime ReportStart, ReportEnd;
        public bool ReportFollowsToday;
        /// <summary>The source of the person shown (a change of source is a different export).</summary>
        public string Source = "";

        public static ExportTarget For(ExportKind kind, DataStore store)
        {
            return new ExportTarget { Kind = kind, Store = store, StoreId = store != null ? store.Id : 0, Generation = store != null ? store.Generation : 0 };
        }

        /// <summary>Null when b is still the export a was opened for; otherwise why not (a short code for the log: never a
        /// name, a reading or a path).</summary>
        public static string Changed(ExportTarget a, ExportTarget b)
        {
            if (a == null || b == null) return "missing";
            if (a.Kind != b.Kind) return "kind";
            if (a.Multi != b.Multi) return "people";
            if (a.PersonId != b.PersonId) return "person";
            if (!ReferenceEquals(a.Store, b.Store) || a.StoreId != b.StoreId) return "person";
            if (a.Generation != b.Generation) return "history";
            if ((a.Source ?? "") != (b.Source ?? "")) return "source";
            if (a.Multi && (a.PersonName ?? "") != (b.PersonName ?? "")) return "name";
            switch (a.Kind)
            {
                case ExportKind.History: if (a.HistoryHours != b.HistoryHours) return "range"; break;
                case ExportKind.Statistics: if (a.StatsHours != b.StatsHours) return "range"; break;
                case ExportKind.Report:
                    if (a.ReportView != b.ReportView) return "report";
                    if (a.ReportStart.Date != b.ReportStart.Date || a.ReportEnd.Date != b.ReportEnd.Date) return "dates";
                    break;
            }
            return null;
        }
    }

    /// <summary>One fixed copy of everything a preview revision reads: the person's readings over the period (and the
    /// previous one, with Calc.ContextMs on each side, as new objects read under the store's lock with their key), the as-of
    /// instant, the local time for the footer, the time zone, the culture, a copy of the settings, and the name shown.
    /// Statistics, graphs and raw rows all come from it, so they agree; a reading or a setting that changes later reaches
    /// none of them. Memory only.</summary>
    sealed class ExportData
    {
        static int seq;
        public readonly ExportTarget Target;
        public readonly long Now, From, To, FirstTime;
        public readonly DateTime LocalNow;
        public readonly TimeZoneInfo Zone;
        public readonly CultureInfo Culture;
        public readonly AppSettings Settings;
        public readonly string Key;
        /// <summary>The name printed on the report ("" = none: no name and no separator).</summary>
        public readonly string Name;
        /// <summary>VR-03: what was known about this history's completeness when the snapshot was taken (never null).</summary>
        public readonly ExportWarning Warning;
        readonly List<GlucoseValue> vals;
        readonly string storeKey;

        ExportData(ExportTarget t, List<GlucoseValue> v, string storeKey, long from, long to, long first, long now, DateTime localNow, CultureInfo ci, TimeZoneInfo zone, AppSettings s, string name, ExportWarning warn)
        {
            Target = t; vals = v; From = from; To = to; FirstTime = first; Now = now; LocalNow = localNow; Culture = ci; Zone = zone; Settings = s; Name = name ?? "";
            Warning = warn ?? ExportWarning.None;
            this.storeKey = storeKey;
            Key = "export#" + Interlocked.Increment(ref seq) + "|" + storeKey;
        }

        /// <summary>Copies the readings with from &lt;= Time &lt;= to (sorted, cleaned of exact duplicates by the store), with the
        /// history's warning as checked at that moment.</summary>
        public static ExportData Capture(ExportTarget t, AppSettings s, long from, long to, long now, DateTime localNow, CultureInfo ci, TimeZoneInfo zone, string name, ExportWarning warn = null)
        {
            string key;
            var v = t.Store.CopyRange(from, to, out key);
            v.Sort((a, b) => a.Time.CompareTo(b.Time));
            return new ExportData(t, v, key, from, to, t.Store.FirstTime, now, localNow, ci, zone, s.CopyForReport(), name, warn);
        }

        /// <summary>VC-01: the Reports charts' view of this same copy (no second read of the store), with the clock, zone,
        /// culture and settings of this revision.</summary>
        public ReportSnapshot ForReport() { return ReportSnapshot.Over(vals, storeKey, From, To, Now, LocalNow, Culture, Zone, Settings); }

        /// <summary>The Reports card's export: the same readings, clock, zone, culture and settings as the report's own snapshot (one
        /// copy for the graph, its table and the raw pages).</summary>
        public static ExportData FromReport(ExportTarget t, ReportSnapshot rs, string name, ExportWarning warn = null)
        {
            var v = rs.Range(rs.From, rs.To);
            return new ExportData(t, v, rs.Key, rs.From, rs.To, t.Store.FirstTime, rs.Now, rs.LocalNow, rs.Culture, rs.Zone, rs.Settings.CopyForReport(), name, warn);
        }

        /// <summary>The readings with a &lt;= Time &lt;= b, as new objects. Anything outside the copy throws: a report never
        /// gets part of a range without knowing.</summary>
        public List<GlucoseValue> Range(long a, long b)
        {
            if (a < From || b > To) throw new InvalidOperationException("outside the export snapshot");
            var r = new List<GlucoseValue>();
            foreach (var x in ReportCalc.Between(vals, a, b)) r.Add(new GlucoseValue(x.Time, x.Mgdl));
            return r;
        }

        public bool Mmol { get { return Settings.UseMmol; } }
        public int TargetMin { get { return Settings.TargetMin; } }
        public int TargetMax { get { return Settings.TargetMax; } }

        /// <summary>A reading's local time in the snapshot's zone.</summary>
        public DateTime Local(long ms) { return TimeZoneInfo.ConvertTimeFromUtc(DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime, Zone); }
    }

    /// <summary>The span of time a page covers. Whole local days (Doctor Visit Report, Reports card: midnight of the first day
    /// to midnight after the last, inclusive end date, today only up to now) or a span back from now (History and
    /// Statistics cards). [From, To) in milliseconds.</summary>
    sealed class ExportPeriod
    {
        public DateTime StartDate, EndDate;
        public long From, To;
        /// <summary>The period ends now because its last day (today) is not over.</summary>
        public bool Partial;
        /// <summary>Whole local days (false: a span back from now, whose end is included).</summary>
        public bool Days;
        public int DayCount { get { return (int)(EndDate.Date - StartDate.Date).TotalDays + 1; } }
        /// <summary>The last instant whose readings belong to the period.</summary>
        public long Last { get { return Days ? To - 1 : To; } }

        /// <summary>The immediately preceding period of the same number of local days (never partial).</summary>
        public ExportPeriod Previous()
        {
            var s = StartDate.AddDays(-DayCount);
            return new ExportPeriod { StartDate = s, EndDate = StartDate.AddDays(-1), From = Gl.FromDate(s), To = Gl.FromDate(StartDate), Days = true };
        }

        /// <summary>"13 Dec – 26 Dec 2026", one date when the period is one day; a span back from now gives its start and end
        /// times.</summary>
        public string Label(CultureInfo ci, Func<long, DateTime> local)
        {
            if (!Days)
            {
                var a = local(From); var b = local(To);
                if (a.Date == b.Date) return b.ToString(DatePattern(ci), ci) + " \u00b7 " + a.ToString("t", ci) + "\u2013" + b.ToString("t", ci);
                return a.ToString("g", ci) + " \u2013 " + b.ToString("g", ci);
            }
            string full = DatePattern(ci);
            if (StartDate.Date == EndDate.Date) return EndDate.ToString(full, ci);
            string first = StartDate.ToString(StartDate.Year != EndDate.Year ? full : ci.DateTimeFormat.MonthDayPattern, ci);
            return first + " \u2013 " + EndDate.ToString(full, ci);
        }

        /// <summary>The culture's long date without the weekday ("MMMM d, yyyy", "d' de 'MMMM' de 'yyyy", "d. MMMM yyyy").</summary>
        static string DatePattern(CultureInfo ci)
        {
            string p = ci.DateTimeFormat.LongDatePattern;
            p = System.Text.RegularExpressions.Regex.Replace(p, @"^\s*dddd\s*,?\s*|\s*,?\s*dddd\s*$", "");
            return p.Contains("d") && p.Contains("y") ? p : "D";
        }
    }

    static class ExportPeriods
    {
        /// <summary>The longest custom period accepted, in days.</summary>
        public const int MaxDays = 366;

        /// <summary>The Doctor Visit Report period from the options, or null with a translated, actionable reason. Presets end
        /// today; custom dates are both included; a period ending today stops now (partial).</summary>
        public static ExportPeriod Visit(ExportOptions o, DateTime today, long now, out string error)
        {
            error = null;
            DateTime start, end;
            if (o.PeriodDays > 0)
            {
                if (Array.IndexOf(ExportOptions.Presets, o.PeriodDays) < 0) { error = I18n.T("Choose a period of 7, 14, 30 or 90 days, or custom dates."); return null; }
                end = today.Date; start = end.AddDays(-(o.PeriodDays - 1));
            }
            else
            {
                if (o.CustomStart == DateTime.MinValue || o.CustomEnd == DateTime.MinValue) { error = I18n.T("Choose the start and end dates."); return null; }
                return Custom(o.CustomStart, o.CustomEnd, today, now, MaxDays, out error);
            }
            return Dates(start, end, now);
        }

        /// <summary>Custom dates, both included, checked: an end before the start, after today or before 2000 is refused with a
        /// translated reason; maxDays &gt; 0 caps the length (Doctor Visit Report), 0 = no cap (the cards' previews, EP-01 and
        /// EP-03: a long range is never shortened). A period ending today stops now.</summary>
        public static ExportPeriod Custom(DateTime startDay, DateTime endDay, DateTime today, long now, int maxDays, out string error)
        {
            error = null;
            if (startDay == DateTime.MinValue || endDay == DateTime.MinValue) { error = I18n.T("Choose the start and end dates."); return null; }
            DateTime start = startDay.Date, end = endDay.Date;
            if (end < start) { error = I18n.T("The end date is before the start date. Choose an end date on or after the start date."); return null; }
            if (end > today.Date) { error = I18n.T("The end date is after today. Choose today or an earlier date."); return null; }
            if (maxDays > 0 && (end - start).TotalDays + 1 > maxDays) { error = I18n.T("The period can be at most {0} days. Choose a shorter range.", maxDays); return null; }
            if (start.Year < 2000) { error = I18n.T("Choose a start date in the year 2000 or later."); return null; }
            return Dates(start, end, now);
        }

        /// <summary>The Reports preview starts with the card's selection: Readings by day its one day; the other views the
        /// matching preset when the card shows exactly that many days ending today, otherwise the card's own dates. The custom
        /// dates always start as the card's.</summary>
        public static void ReportDefaults(ExportOptions o, ExportTarget t, DateTime today)
        {
            DateTime start = t.ReportStart.Date, end = t.ReportEnd.Date;
            if (end == DateTime.MinValue.Date || end > today.Date) end = today.Date;
            if (start == DateTime.MinValue.Date || start > end) start = end;
            if (t.ReportView == 0) start = end;
            o.CustomStart = start; o.CustomEnd = end;
            int days = (int)(end - start).TotalDays + 1;
            o.PeriodDays = t.ReportView != 0 && end == today.Date && Array.IndexOf(ExportOptions.Presets, days) >= 0 ? days : 0;
        }

        /// <summary>The Reports preview's period: one day for Readings by day (view 0, the chosen day), otherwise as the Doctor
        /// Visit Report (a preset ending today, or the custom dates with no length limit); null with a translated reason.</summary>
        public static ExportPeriod Report(ExportOptions o, int view, DateTime today, long now, out string error)
        {
            // EP-03: a preset as the Doctor Visit Report; the custom dates (the card's own to begin with) in full, however long:
            // the dashboard accepts longer ranges, so the preview never shortens or refuses one
            if (view != 0) return o.PeriodDays > 0 ? Visit(o, today, now, out error) : Custom(o.CustomStart, o.CustomEnd, today, now, 0, out error);
            error = null;
            DateTime day = o.CustomEnd.Date;
            if (o.CustomEnd == DateTime.MinValue) { error = I18n.T("Choose the start and end dates."); return null; }
            if (day > today.Date) { error = I18n.T("The end date is after today. Choose today or an earlier date."); return null; }
            if (day.Year < 2000) { error = I18n.T("Choose a start date in the year 2000 or later."); return null; }
            return Dates(day, day, now);
        }

        /// <summary>Start of a History or Statistics span, the cards' own rule: History, the range back from now or, for
        /// everything stored, the oldest reading (at least 3 hours; 7 days when there are none); Statistics as its card.</summary>
        public static long SpanFrom(ExportKind kind, int hours, long now, long first)
        {
            if (kind == ExportKind.Statistics) return Calc.StatsWindowStart(hours, now, first);
            if (hours > 0) return now - hours * 3600000L;
            return first > 0 ? Math.Min(first, now - 3 * 3600000L) : now - 168 * 3600000L;
        }

        /// <summary>Whole local days start..end (both included); a period reaching past now ends now.</summary>
        public static ExportPeriod Dates(DateTime start, DateTime end, long now)
        {
            long from = Gl.FromDate(start.Date), endEx = Gl.FromDate(end.Date.AddDays(1));
            return new ExportPeriod { StartDate = start.Date, EndDate = end.Date, From = from, To = Math.Min(endEx, Math.Max(from, now)), Partial = now < endEx, Days = true };
        }

        /// <summary>A span back from now, as the History and Statistics cards use (the end, now, included).</summary>
        public static ExportPeriod Back(long from, long now)
        {
            return new ExportPeriod { StartDate = Gl.Local(from).Date, EndDate = Gl.Local(now).Date, From = from, To = now, Days = false };
        }
    }

    /// <summary>One row of the previous-period comparison: what is compared, the previous and current values, and the signed
    /// change ("—" when either is unavailable; never 0 for missing data).</summary>
    sealed class CompareRow
    {
        public string Metric, Prev, Cur, Change;
        public bool Available;
        /// <summary>A percentage row (its change in percentage points), not the average.</summary>
        public bool Points;
    }

    /// <summary>The figures of the Statistics summary, from the same function as the Statistics card (ReportCalc.Statistics):
    /// band shares of covered time, reading-based mean, SD, CV and GMI with the shared GMI rule.</summary>
    static class ExportFigures
    {
        public static Stats Compute(ExportData d, ExportPeriod p)
        {
            long end = p.To; // [From, To): a reading exactly at the end of a day period belongs to the next day
            var ctx = d.Range(p.From - Calc.ContextMs, Math.Min(d.To, end));
            var st = ReportCalc.Statistics(ctx, p.From, end, d.TargetMin, d.TargetMax, ReportCalc.CoverageCadenceMs);
            // EP-06: whole local days are counted as dates, not as 24-hour blocks back from the end (a 25-hour date is one day,
            // a short partial today is its own day); a span back from now keeps its blocks
            if (p.Days) { st.DaysWithData = ReportCalc.DatesWithData(ctx, p.From, end, d.Zone); st.DaysTotal = p.DayCount; }
            return st;
        }

        public const string Dash = "\u2014";
        const string Minus = "\u2212";

        /// <summary>A percentage as the Statistics card shows it ("76 %"), "—" when not available.</summary>
        public static string Pct(double p, CultureInfo ci) { return double.IsNaN(p) ? Dash : Math.Round(p).ToString("0", ci) + " %"; }

        public static double Below(Stats s) { return s.Available ? s.VeryLow + s.Low : double.NaN; }
        public static double Above(Stats s) { return s.Available ? s.High + s.VeryHigh : double.NaN; }
        public static double InRange(Stats s) { return s.Available ? s.InRange : double.NaN; }
        /// <summary>The share of the period's time readings stand for, in %, or NaN when nothing could be judged.</summary>
        public static double Coverage(Stats s) { return s.Count > 0 && s.TimeBased && s.WindowMs > 0 ? s.CoveredMs * 100.0 / s.WindowMs : double.NaN; }
        public static double Mean(Stats s) { return s.Count > 0 ? s.Avg : double.NaN; }

        /// <summary>"+8 pp", "−1 pp", "0 pp": the difference of the two percentages as shown (whole numbers), so the table adds up.</summary>
        public static string PointChange(double prev, double cur, CultureInfo ci)
        {
            if (double.IsNaN(prev) || double.IsNaN(cur)) return Dash;
            long d = (long)Math.Round(cur) - (long)Math.Round(prev);
            return Signed(d.ToString(CultureInfo.InvariantCulture), d) + " " + I18n.T("pp");
        }

        /// <summary>The change of the mean as shown: whole mg/dL, or mmol/L to one decimal (each converted before rounding).</summary>
        public static string MeanChange(double prev, double cur, bool mmol, CultureInfo ci)
        {
            if (double.IsNaN(prev) || double.IsNaN(cur)) return Dash;
            string unit = " " + Gl.Unit(mmol);
            if (mmol)
            {
                decimal a = Math.Round((decimal)(prev / Gl.Factor), 1, MidpointRounding.AwayFromZero), b = Math.Round((decimal)(cur / Gl.Factor), 1, MidpointRounding.AwayFromZero);
                decimal d = b - a;
                return Signed(Math.Abs(d).ToString("0.0", ci), d == 0 ? 0 : d > 0 ? 1 : -1) + unit;
            }
            long dm = (long)Math.Round(cur) - (long)Math.Round(prev);
            return Signed(Math.Abs(dm).ToString(CultureInfo.InvariantCulture), dm) + unit;
        }

        static string Signed(string magnitude, decimal sign)
        {
            magnitude = magnitude.TrimStart('-');
            return sign > 0 ? "+" + magnitude : sign < 0 ? Minus + magnitude : magnitude;
        }

        /// <summary>The comparison of the current period with the previous one: average glucose, time in, below and above range,
        /// and coverage. Unavailable figures (no readings, invalid targets) show "—", never 0.</summary>
        public static List<CompareRow> Compare(Stats prev, Stats cur, bool mmol, CultureInfo ci)
        {
            var rows = new List<CompareRow>();
            Func<double, string> mean = v => double.IsNaN(v) ? Dash : ReportCalc.Mean(v, mmol, ci) + " " + Gl.Unit(mmol);
            Action<string, double, double, bool> add = (metric, a, b, isMean) => rows.Add(new CompareRow
            {
                Metric = metric, Prev = isMean ? mean(a) : Pct(a, ci), Cur = isMean ? mean(b) : Pct(b, ci),
                Change = isMean ? MeanChange(a, b, mmol, ci) : PointChange(a, b, ci), Available = !double.IsNaN(a) && !double.IsNaN(b), Points = !isMean
            });
            add(I18n.T("Average glucose"), Mean(prev), Mean(cur), true);
            add(I18n.T("Time in range"), InRange(prev), InRange(cur), false);
            add(I18n.T("Below range"), Below(prev), Below(cur), false);
            add(I18n.T("Above range"), Above(prev), Above(cur), false);
            add(I18n.T("Data coverage"), Coverage(prev), Coverage(cur), false);
            return rows;
        }

        /// <summary>The GMI as shown, or "Insufficient data" when the shared GMI rule does not allow it.</summary>
        public static string Gmi(Stats s, CultureInfo ci) { return s.Count > 0 && s.GmiOk ? s.Gmi.ToString("0.0", ci) + " %" : I18n.T("Insufficient Data"); }
    }

    /// <summary>The glossary: plain-language explanations of the terms the report prints, in the report's language. GLO-01:
    /// which terms is decided from the pages actually planned (ExportDoc.UsedConcepts), each page naming the concepts its own
    /// headings, labels, legends, captions, units and table columns print, never from the options alone. Never a name, a date,
    /// a target value or a reading.</summary>
    static class ExportGlossary
    {
        public sealed class Term { public string Name, Text; public Term(string n, string t) { Name = n; Text = t; } }

        /// <summary>The concepts a glossary can explain; a concept printed under several names (GMI and its full name) is one.</summary>
        public enum Concept { Unit, TargetRange, TimeInRange, LowHigh, VeryLowHigh, AboveBelow, Average, Gmi, Cv, Sd, Coverage, Pp, Agp, Median, Percentiles, Episodes, Readings, DailyRange, Distribution }

        public const string LowHighText = "Low: below the target range, but not very low. High: above the target range, but not very high.";
        public const string MedianText = "The middle value: half of the readings are below it and half above it.";
        public const string PercentilesText = "The value a given share of the readings is below. For example, 25% of the readings are below the 25th percentile.";
        public const string DailyRangeText = "The lowest and highest reading of each day.";
        public const string DistributionText = "How the readings are spread over bands of glucose values. Each band runs from its lower value up to, but not including, its upper value.";

        static Term Of(Concept c, bool mmol)
        {
            switch (c)
            {
                case Concept.Unit: return mmol ? new Term("mmol/L", I18n.T("Millimoles per litre, the glucose unit used in this report."))
                                                : new Term("mg/dL", I18n.T("Milligrams per decilitre, the glucose unit used in this report."));
                case Concept.TargetRange: return new Term(I18n.T("Target range"), I18n.T("The lower and upper glucose limits shown in the report."));
                case Concept.TimeInRange: return new Term(I18n.T("Time in range (TIR)"), I18n.T("The percentage of the time with data when glucose was within the target range."));
                case Concept.LowHigh: return new Term(I18n.T("Low and high"), I18n.T(LowHighText));
                case Concept.VeryLowHigh: return new Term(I18n.T("Very low and very high"), I18n.T("Below 54 mg/dL (3.0 mmol/L) and above 250 mg/dL (13.9 mmol/L)."));
                case Concept.AboveBelow: return new Term(I18n.T("Above and below range"), I18n.T("The time with glucose above the upper limit or below the lower limit, including very high and very low values."));
                case Concept.Average: return new Term(I18n.T("Average glucose"), I18n.T("The average of the glucose readings in the chosen period."));
                case Concept.Gmi: return new Term(I18n.T("Glucose management indicator (GMI)"), I18n.T("An estimate from the sensor's average glucose. It can differ from a laboratory HbA1c result."));
                case Concept.Cv: return new Term(I18n.T("Variability (CV)"), I18n.T("Coefficient of variation: the standard deviation divided by the average, as a percentage."));
                case Concept.Sd: return new Term(I18n.T("Standard deviation (SD)"), I18n.T("How far readings spread from the average, in the glucose unit."));
                case Concept.Coverage: return new Term(I18n.T("Data coverage"), I18n.T("The part of the period with glucose readings. It is estimated from the spacing between the stored readings."));
                case Concept.Pp: return new Term(I18n.T("Percentage points (pp)"), I18n.T("The difference between two percentages. Going from 68% to 76% is an increase of 8 percentage points."));
                case Concept.Agp: return new Term(I18n.T("Glucose profile (AGP)"), I18n.T("All readings of the period laid over a single 24-hour day: the line is the median and the bands hold the middle 50% and 90% of the readings."));
                case Concept.Median: return new Term(I18n.T("Median"), I18n.T(MedianText));
                case Concept.Percentiles: return new Term(I18n.T("Percentiles"), I18n.T(PercentilesText));
                case Concept.Episodes: return new Term(I18n.T("Low or high episode"), I18n.T("At least 15 minutes in a row below or above the target range."));
                case Concept.Readings: return new Term(I18n.T("Readings"), I18n.T("Individual glucose measurements recorded by the sensor. In summary tables, this is the number of measurements used in the calculation.")); // GLO-02: raw values and counts
                case Concept.DailyRange: return new Term(I18n.T("Daily range"), I18n.T(DailyRangeText));
                default: return new Term(I18n.T("Distribution"), I18n.T(DistributionText));
            }
        }

        /// <summary>The terms for the concepts used, each once, in the report's alphabetical order.</summary>
        public static List<Term> For(IEnumerable<Concept> used, bool mmol) { return Alphabetical(used.Distinct().Select(c => Of(c, mmol)).ToList()); }

        static readonly Concept[] None = new Concept[0];

        /// <summary>What a Reports chart's page title names (MainForm.DayViewNames).</summary>
        public static Concept[] TitleConcepts(int view)
        {
            switch (view)
            {
                case 0: case 1: return new[] { Concept.Readings };                  // Readings by day, by date range
                case 2: return new[] { Concept.Gmi };                               // GMI by day
                case 4: return new[] { Concept.Average };                           // Average by hour of day
                case 5: return new[] { Concept.Agp };                               // Glucose profile (AGP)
                case 6: return new[] { Concept.Episodes };                          // Lows and highs by day
                case 7: case 8: return new[] { Concept.TimeInRange };               // In range by hour of day, by day of the week
                case 9: return new[] { Concept.DailyRange };                        // Daily range
                case 10: return new[] { Concept.Distribution };                     // Distribution
                default: return None;
            }
        }

        /// <summary>What a Reports chart's data table names in its columns (MainForm.ReportTable, ReportCalc.GmiRows,
        /// StackedRows and AgpRows); the reading lists (views 0 and 1) have no table here.</summary>
        public static Concept[] TableConcepts(int view)
        {
            switch (view)
            {
                case 2: return new[] { Concept.Gmi, Concept.Average, Concept.Unit, Concept.Coverage };   // GMI (%), 14-day average (u), Coverage (%), Coverage basis
                case 4: return new[] { Concept.Average, Concept.Unit, Concept.Readings };                // Average (u), Readings
                case 5: return new[] { Concept.Percentiles, Concept.Median, Concept.Unit, Concept.Readings }; // 5 %..95 % (u), Median (u), Readings
                case 6: return new[] { Concept.Episodes, Concept.AboveBelow };                           // Low/High episodes, Minutes below/above range
                case 7: return new[] { Concept.LowHigh, Concept.TimeInRange, Concept.Readings, Concept.Coverage }; // Low/In range/High (%), Readings, Coverage
                case 8: return new[] { Concept.LowHigh, Concept.TimeInRange, Concept.Average, Concept.Unit, Concept.Readings, Concept.Coverage }; // and Average (u)
                case 9: return new[] { Concept.Average, Concept.Unit, Concept.Readings };                // Minimum, Maximum, Average (u), Readings
                case 10: return new[] { Concept.Unit, Concept.Readings };                                // From, To (u), %, Readings
                default: return None;
            }
        }

        /// <summary>The terms in alphabetical order of their name in the report's language (that language's own rules; case
        /// and accents only break ties).</summary>
        public static List<Term> Alphabetical(List<Term> l)
        {
            CultureInfo ci;
            try { ci = CultureInfo.GetCultureInfo(I18n.Lang ?? "es"); } catch (CultureNotFoundException) { ci = CultureInfo.InvariantCulture; }
            var cmp = StringComparer.Create(ci, false);
            return l.OrderBy(t => t.Name, cmp).ToList();
        }
    }

    // ====================================================================== VR-03: the selected history's warning

    enum ExportWarningKind { None, Incomplete, Unverified }

    /// <summary>What a report says about its own history's completeness, fixed when its snapshot is taken: nothing, readings
    /// known to be missing (an unacknowledged gap, an unexplained recovery copy, or a history file that cannot be read), or
    /// completeness that could not be checked (integrity.json or the folder could not be read). Never another person's
    /// state; never a name, path or code in the text. Read-only: nothing is written, repaired or acknowledged.</summary>
    sealed class ExportWarning
    {
        public readonly ExportWarningKind Kind;
        /// <summary>The translated sentence printed on the report ("" for None).</summary>
        public readonly string Text;
        ExportWarning(ExportWarningKind k, string text) { Kind = k; Text = text ?? ""; }

        public static readonly ExportWarning None = new ExportWarning(ExportWarningKind.None, "");

        internal const string IncompleteKey = "Warning: readings may be missing from this history. Part of it was damaged or could not be read, so the results in this report may be incomplete.";
        internal const string UnverifiedKey = "Warning: GlucoWin could not check whether readings are missing from this history. The results in this report might be incomplete.";

        public static ExportWarning Of(ExportWarningKind k)
        {
            switch (k)
            {
                case ExportWarningKind.Incomplete: return new ExportWarning(k, I18n.T(IncompleteKey));
                case ExportWarningKind.Unverified: return new ExportWarning(k, I18n.T(UnverifiedKey));
                default: return None;
            }
        }

        /// <summary>The warning for this store's own history, found by its file stem (the store's identity: a main history with
        /// its own file is checked under that file, never under a display name).</summary>
        public static ExportWarning For(DataStore store)
        {
            if (store == null) return Of(ExportWarningKind.Unverified);
            // VR-03A: an actual failed read of this store's own files, whatever the status says (a key problem can hide it)
            if (store.ReadFailed) return Of(ExportWarningKind.Incomplete);
            switch (HistoryIntegrity.Check(store.StatusName))
            {
                case HistoryIntegrity.Verdict.Incomplete: return Of(ExportWarningKind.Incomplete);
                case HistoryIntegrity.Verdict.Unverified: return Of(ExportWarningKind.Unverified);
                default: return None;
            }
        }
    }

    // ====================================================================== the production builder

    /// <summary>Builds preview revisions from a snapshot. MainForm.BuildExport uses it for the Doctor Visit Report and the
    /// History and Statistics cards (tests use the same code).</summary>
    static class ExportBuild
    {
        /// <summary>Tests only (never set by GlucoWin): called right after a Doctor Visit Report revision copied the history,
        /// before any section is computed, so a test can change the live history at that exact point (VC-01).</summary>
        internal static Action AfterCapture;

        /// <summary>A Doctor Visit Report revision. VR-01: every figure, graph and row of the period uses the period's own
        /// local days, [From, To) (To = now when today is not over): the summary, the AGP and the raw readings. The extra
        /// context around them is used only by the calculations that need it.</summary>
        public static ExportDoc Visit(ExportTarget t, AppSettings s, ExportOptions o, DateTime today, long now, DateTime localNow, CultureInfo ci, TimeZoneInfo zone, string name, ExportWarning warn, IReportCard card = null)
        {
            var doc = new ExportDoc { Kind = ExportKind.Visit, Options = o.Clone() };
            string err;
            doc.Period = ExportPeriods.Visit(o, today, now, out err);
            if (doc.Period == null)
            {
                doc.Data = ExportData.Capture(t, s, now, now, now, localNow, ci, zone, name, warn);
                return Finish(doc, err);
            }
            doc.PrevPeriod = doc.Period.Previous();
            // VC-01: one copy for every section of this revision: the comparison period and the edges the summary needs, and
            // what the Reports charts read (GMI's 14 days before the start, episodes past the end), whichever reaches further
            long from = doc.PrevPeriod.From - Calc.ContextMs, to = doc.Period.To + Calc.ContextMs;
            if (ExportOptions.VisitViews.Any(o.HasView))
            {
                long rf, rt;
                ReportSnapshot.Bounds(doc.Period.StartDate, doc.Period.EndDate, zone, out rf, out rt);
                from = Math.Min(from, rf); to = Math.Max(to, rt);
            }
            doc.Data = ExportData.Capture(t, s, from, to, now, localNow, ci, zone, name, warn);
            if (AfterCapture != null) AfterCapture();
            doc.Cur = ExportFigures.Compute(doc.Data, doc.Period);
            doc.Prev = ExportFigures.Compute(doc.Data, doc.PrevPeriod);
            doc.Comparison = ExportFigures.Compare(doc.Prev, doc.Cur, doc.Data.Mmol, ci);
            doc.Agp = Calc.Agp(PeriodRows(doc.Data, doc.Period), doc.Period.From, doc.Period.To);
            // AGP-01: its table from this revision's own AGP (the Reports card's columns), never the card's live calculation
            doc.AgpTable = o.AgpTableOn ? ReportCalc.AgpRows(doc.Agp, doc.Data.Mmol, doc.Data.Culture) : null;
            if (card != null && ExportOptions.VisitViews.Any(o.HasView))
            {
                try { doc.Charts = VisitCharts(doc.Data, o, doc.Period, today, card); }
                catch { doc.Dispose(); throw; }
            }
            return Finish(doc, null);
        }

        /// <summary>The Reports card's charts ticked for the Doctor Visit Report, drawn by the card over the visit's own days
        /// from one snapshot, in the offered order. The card's view and dates point at each chart for one picture and are always
        /// put back, also after an error (then the pictures already drawn are released). A view with nothing to draw is left
        /// out.</summary>
        static List<VisitChart> VisitCharts(ExportData data, ExportOptions o, ExportPeriod p, DateTime today, IReportCard card)
        {
            var charts = new List<VisitChart>();
            DateTime keepStart = card.Start, keepEnd = card.End; bool keepFollows = card.FollowsToday; int keepView = card.View;
            ReportSnapshot rs = null;
            bool done = false;
            try
            {
                card.Start = p.StartDate; card.End = p.EndDate; card.FollowsToday = p.EndDate == today.Date;
                rs = data.ForReport();
                rs.Cutoff = p.To; // VC-02: nothing at or after the period's end is counted (today: the capture time)
                foreach (int v in ExportOptions.VisitViews)
                {
                    if (!o.HasView(v)) continue;
                    card.View = v;
                    List<string[]> table;
                    var body = card.Body(rs, out table);
                    // the chart's own table (as the Reports card exports it) only when its data is asked for
                    if (body != null) charts.Add(new VisitChart { View = v, Name = card.ViewName, Body = body, Table = o.HasData(v) && table != null && table.Count > 1 ? table : null });
                    // VC-04: nothing to draw is never left out silently: the chart keeps its page, which says why (no table)
                    else charts.Add(new VisitChart { View = v, Name = card.ViewName, Reason = Unavailable(data, p, v), TargetInvalid = UnavailableTarget(data, v) });
                }
                done = true;
                return charts;
            }
            finally
            {
                if (rs != null) rs.Clear();
                card.View = keepView; card.Start = keepStart; card.End = keepEnd; card.FollowsToday = keepFollows;
                if (!done) foreach (var c in charts) if (c.Body != null) c.Body.Dispose();
            }
        }

        /// <summary>VC-04: why a Reports chart has nothing to draw for the period: a target range it cannot use (the charts by
        /// range), no readings in the period, or too little to draw from.</summary>
        static bool UnavailableTarget(ExportData data, int view) { return (view == 6 || view == 7 || view == 8) && !Stats.TargetsValid(data.TargetMin, data.TargetMax); }

        static string Unavailable(ExportData data, ExportPeriod p, int view)
        {
            if (UnavailableTarget(data, view)) return I18n.T("Invalid target range");
            if (PeriodRows(data, p).Count == 0) return I18n.T("There are no readings in this period for this chart.");
            return I18n.T("There is not enough data for this chart in this period.");
        }

        /// <summary>The History or Statistics card's revision: the span back from now that the card shows.</summary>
        public static ExportDoc Span(ExportKind kind, ExportTarget t, AppSettings s, ExportOptions o, long from, long now, DateTime localNow, CultureInfo ci, TimeZoneInfo zone, string name, ExportWarning warn)
        {
            var doc = new ExportDoc { Kind = kind, Options = o.Clone() };
            doc.Period = ExportPeriods.Back(from, now);
            doc.Data = ExportData.Capture(t, s, from - Calc.ContextMs, now, now, localNow, ci, zone, name, warn);
            if (kind == ExportKind.Statistics) doc.Cur = ExportFigures.Compute(doc.Data, doc.Period);
            return Finish(doc, null);
        }

        /// <summary>EP-01: the History or Statistics preview over custom dates: whole local days, midnight of the first day to
        /// midnight after the last (inclusive end date; today stops at now), across clock changes by local date. The graph,
        /// figures, coverage, byline, file name and raw rows all use this one period; readings either side are read only as
        /// calculation context and never shown. Null period with a translated reason for dates that cannot be used.</summary>
        public static ExportDoc SpanDays(ExportKind kind, ExportTarget t, AppSettings s, ExportOptions o, DateTime today, long now, DateTime localNow, CultureInfo ci, TimeZoneInfo zone, string name, ExportWarning warn)
        {
            var doc = new ExportDoc { Kind = kind, Options = o.Clone() };
            string err;
            doc.Period = ExportPeriods.Custom(o.CustomStart, o.CustomEnd, today, now, 0, out err);
            if (doc.Period == null)
            {
                doc.Data = ExportData.Capture(t, s, now, now, now, localNow, ci, zone, name, warn);
                return Finish(doc, err);
            }
            doc.Data = ExportData.Capture(t, s, doc.Period.From - Calc.ContextMs, doc.Period.To + Calc.ContextMs, now, localNow, ci, zone, name, warn);
            if (kind == ExportKind.Statistics) doc.Cur = ExportFigures.Compute(doc.Data, doc.Period);
            return Finish(doc, null);
        }

        /// <summary>EP-03: the Reports card's export for the period chosen in the preview (the card's own to begin with, any
        /// length). The card's drawing reads its dates, so they point at the chosen ones for this one picture and are always
        /// put back, also after an error. One body picture, however many pages.</summary>
        public static ExportDoc Report(ExportTarget t, AppSettings s, ExportOptions o, DateTime today, long now, DateTime localNow, CultureInfo ci, TimeZoneInfo zone, string name, ExportWarning warn, IReportCard card)
        {
            var doc = new ExportDoc { Kind = ExportKind.Report, Options = o.Clone() };
            string perr;
            var p = ExportPeriods.Report(o, t.ReportView, today, now, out perr);
            if (p == null)
            {
                doc.Data = ExportData.Capture(t, s, now, now, now, localNow, ci, zone, name, warn);
                return Finish(doc, perr);
            }
            DateTime keepStart = card.Start, keepEnd = card.End; bool keepFollows = card.FollowsToday;
            string err = null;
            ReportSnapshot rs = null;
            try
            {
                card.Start = p.StartDate; card.End = p.EndDate; card.FollowsToday = p.EndDate == today.Date;
                rs = ReportSnapshot.Capture(t.Store, s, p.StartDate, p.EndDate, now, localNow, ci, zone);
                List<string[]> table;
                doc.ReportBody = card.Body(rs, out table);
                doc.ReportTable = table;
                doc.ReportView = t.ReportView;
                doc.ReportName = card.ViewName;
                doc.ReportTag = card.ViewTag;
                doc.Data = ExportData.FromReport(t, rs, name, warn);
                doc.Period = p;
                if (doc.ReportBody == null) err = I18n.T("There are no readings to export.");
            }
            finally { if (rs != null) rs.Clear(); card.Start = keepStart; card.End = keepEnd; card.FollowsToday = keepFollows; }
            return Finish(doc, err);
        }

        /// <summary>The readings that belong to the period: From up to its last instant, inside the snapshot; none for an empty
        /// period.</summary>
        public static List<GlucoseValue> PeriodRows(ExportData d, ExportPeriod p)
        {
            long last = Math.Min(p.Last, d.To);
            if (p.To <= p.From || last < p.From) return new List<GlucoseValue>();
            return d.Range(p.From, last);
        }

        /// <summary>Sets the error, the raw rows (the period's own readings) and lays out the pages.</summary>
        public static ExportDoc Finish(ExportDoc doc, string err)
        {
            doc.Error = err;
            if (err == null && doc.Period != null) doc.RawRows = PeriodRows(doc.Data, doc.Period);
            doc.Plan();
            return doc;
        }
    }
}

namespace GlucoPC
{
    /// <summary>EP-03: the Reports card as its export uses it: the dates its drawing reads (pointed at the export's period for
    /// one picture, then put back) and that picture.</summary>
    interface IReportCard
    {
        DateTime Start { get; set; }
        DateTime End { get; set; }
        bool FollowsToday { get; set; }
        /// <summary>The view drawn for an export (-1: the card's own view, as the Dashboard shows it).</summary>
        int View { get; set; }
        string ViewName { get; }
        string ViewTag { get; }
        System.Drawing.Bitmap Body(ReportSnapshot rs, out List<string[]> table);
    }
}
