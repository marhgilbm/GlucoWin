// Card print previews (History, Statistics, Reports): the report period starts with the card's own selection and can be
// changed in the preview, without changing the card. Synthetic readings only, in the runner's temporary data folder.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        /// <summary>Would fail if the defaults did not follow the card (a preset only when the card's dates are exactly that
        /// many days ending today; otherwise the card's own dates), if a Readings-by-day report were not one day, if a future
        /// day were accepted, or if the History or Statistics span differed from the card's own rule for the same range.</summary>
        static void Test_ExportPeriod_Rules()
        {
            var today = new DateTime(2026, 12, 26);
            long now = Gl.FromDate(today) + 10 * 3600000L;

            // Reports: defaults from the card
            var t = new ExportTarget { Kind = ExportKind.Report, ReportView = 9, ReportStart = today.AddDays(-6), ReportEnd = today };
            var o = new ExportOptions(); ExportPeriods.ReportDefaults(o, t, today);
            Eq(7, o.PeriodDays, "EP: 7 days ending today on the card: the 7-day preset");
            Ok(o.CustomStart == today.AddDays(-6) && o.CustomEnd == today, "EP: the custom dates start as the card's dates");
            t.ReportStart = today.AddDays(-9);
            o = new ExportOptions(); ExportPeriods.ReportDefaults(o, t, today);
            Ok(o.PeriodDays == 0 && o.CustomStart == today.AddDays(-9) && o.CustomEnd == today, "EP: 10 days on the card: its own dates");
            t.ReportStart = today.AddDays(-7); t.ReportEnd = today.AddDays(-1);
            o = new ExportOptions(); ExportPeriods.ReportDefaults(o, t, today);
            Ok(o.PeriodDays == 0 && o.CustomStart == today.AddDays(-7) && o.CustomEnd == today.AddDays(-1), "EP: 7 days ending yesterday: its own dates, not the preset");
            t.ReportView = 0; t.ReportStart = t.ReportEnd = today.AddDays(-3);
            o = new ExportOptions(); ExportPeriods.ReportDefaults(o, t, today);
            Ok(o.PeriodDays == 0 && o.CustomStart == today.AddDays(-3) && o.CustomEnd == today.AddDays(-3), "EP: Readings by day: the card's day");

            // Reports: the period
            string err;
            var p = ExportPeriods.Report(o, 0, today, now, out err);
            Ok(p != null && p.StartDate == today.AddDays(-3) && p.EndDate == today.AddDays(-3) && !p.Partial, "EP: Readings by day: one whole day");
            o.CustomStart = today.AddDays(-9); // only the day counts for Readings by day
            p = ExportPeriods.Report(o, 0, today, now, out err);
            Ok(p != null && p.StartDate == p.EndDate && p.EndDate == today.AddDays(-3), "EP: Readings by day ignores a start date");
            o.CustomEnd = today.AddDays(1);
            p = ExportPeriods.Report(o, 0, today, now, out err);
            Ok(p == null && !string.IsNullOrEmpty(err), "EP: a future day is refused with a reason");
            o = new ExportOptions { PeriodDays = 30 };
            p = ExportPeriods.Report(o, 9, today, now, out err);
            Ok(p != null && p.StartDate == today.AddDays(-29) && p.EndDate == today && p.Partial, "EP: 30 days ends today (partial)");
            o = new ExportOptions { PeriodDays = 0, CustomStart = today.AddDays(-2), CustomEnd = today.AddDays(-5) };
            Ok(ExportPeriods.Report(o, 9, today, now, out err) == null && err != null, "EP: an end before the start is refused");

            // History and Statistics: the same span rule as the cards
            long first = now - 50 * 24 * 3600000L;
            Eq(now - 6 * 3600000L, ExportPeriods.SpanFrom(ExportKind.History, 6, now, first), "EP: History 6 h");
            Eq(first, ExportPeriods.SpanFrom(ExportKind.History, -1, now, first), "EP: History All starts at the oldest reading");
            Eq(now - 3 * 3600000L, ExportPeriods.SpanFrom(ExportKind.History, -1, now, now - 3600000L), "EP: History All covers at least 3 h");
            Eq(now - 168 * 3600000L, ExportPeriods.SpanFrom(ExportKind.History, -1, now, 0), "EP: History All with no readings: 7 days");
            foreach (int h in new[] { 24, 168, 720, -1 })
                Eq(Calc.StatsWindowStart(h, now, first), ExportPeriods.SpanFrom(ExportKind.Statistics, h, now, first), "EP: Statistics " + h + " h as on the card");
        }

        /// <summary>Would fail if a card's preview had no period list, did not start on the card's range or dates, did not
        /// rebuild with a period chosen in it, changed the card's own selection, or offered a range list for Readings by day
        /// instead of one date.</summary>
        static void Test_ExportPeriod_Dialog()
        {
            Theme.Apply(new AppSettings());
            var zone = VrZone();
            var localNow = new DateTime(2026, 12, 26, 12, 10, 0);
            V21010At(zone, localNow, now =>
            {
                var today = localNow.Date;
                var st = VrStore(VrSeries(new DateTime(2026, 11, 20), localNow, x => 90 + (int)((x / 300000) % 70)));
                var built = new List<ExportOptions>();
                var vt = ExportTarget.For(ExportKind.Visit, st);
                Func<ExportOptions, ExportDoc> rec = o => { built.Add(o.Clone()); return VrVisit(vt, o, now, today); };
                int[] ranges = { 3, 6, 24, 168, 720, -1 };
                string[] names = { "3 h", "6 h", "24 h", "7 d", "30 d", "All" };

                foreach (var kind in new[] { ExportKind.History, ExportKind.Statistics })
                {
                    var t = ExportTarget.For(kind, st);
                    t.Ranges = ranges; t.RangeNames = names; t.Today = today;
                    if (kind == ExportKind.History) t.HistoryHours = 24; else t.StatsHours = 24;
                    built.Clear();
                    using (var dlg = VrDialog(t, rec, new VrRec(), new VrPrinter()))
                    {
                        dlg.FlushPending();
                        var period = VrField<ComboBox>(dlg, "period");
                        // EP-01: every range of the card, in order, then exactly one Custom dates item
                        Ok(period != null && period.Items.Count == ranges.Length + 1 && Enumerable.Range(0, ranges.Length).All(i => (string)period.Items[i] == names[i])
                            && (string)period.Items[ranges.Length] == I18n.T("Fechas personalizadas"), "EP: " + kind + ": the card's ranges are offered, then Custom dates");
                        if (period == null) continue;
                        Eq("24 h", period.SelectedItem as string, "EP: " + kind + ": starts on the card's range");
                        Ok(built.Count > 0 && built.Last().SpanHours == 24, "EP: " + kind + ": first preview uses the card's range");
                        period.SelectedIndex = Array.IndexOf(ranges, 720);
                        Ok(dlg.Pending, "EP: " + kind + ": a new period waits for the rebuild");
                        dlg.FlushPending();
                        Ok(built.Last().SpanHours == 720, "EP: " + kind + ": the preview is rebuilt for 30 days");
                        Eq(24, kind == ExportKind.History ? t.HistoryHours : t.StatsHours, "EP: " + kind + ": the card's own range is unchanged");
                    }
                }

                // Reports, a date-range view: 7 days ending today on the card
                var tr = ExportTarget.For(ExportKind.Report, st);
                tr.ReportView = 9; tr.ReportStart = today.AddDays(-6); tr.ReportEnd = today; tr.Today = today;
                built.Clear();
                using (var dlg = VrDialog(tr, rec, new VrRec(), new VrPrinter()))
                {
                    dlg.FlushPending();
                    var period = VrField<ComboBox>(dlg, "period");
                    Ok(period != null && period.Items.Count == ExportOptions.Presets.Length + 1, "EP: Reports: 7/14/30/90 days and custom dates");
                    if (period != null)
                    {
                        Eq(Array.IndexOf(ExportOptions.Presets, 7), period.SelectedIndex, "EP: Reports: starts on 7 days, as on the card");
                        Ok(built.Last().PeriodDays == 7, "EP: Reports: first preview is 7 days");
                        period.SelectedIndex = Array.IndexOf(ExportOptions.Presets, 30);
                        dlg.FlushPending();
                        Ok(built.Last().PeriodDays == 30, "EP: Reports: rebuilt for 30 days");
                        period.SelectedIndex = period.Items.Count - 1;
                        dlg.FlushPending();
                        var sp = VrField<DateField>(dlg, "startPick"); var ep = VrField<DateField>(dlg, "endPick");
                        Ok(sp != null && ep != null && sp.Value.Date == today.AddDays(-6) && ep.Value.Date == today, "EP: Reports: custom dates start as the card's");
                        Ok(built.Last().PeriodDays == 0 && built.Last().CustomStart == today.AddDays(-6), "EP: Reports: custom dates are used");
                    }
                    Ok(tr.ReportStart == today.AddDays(-6) && tr.ReportEnd == today, "EP: Reports: the card's dates are unchanged");
                }

                // Reports, Readings by day: one date, no list
                var t0 = ExportTarget.For(ExportKind.Report, st);
                t0.ReportView = 0; t0.ReportStart = t0.ReportEnd = today.AddDays(-2); t0.Today = today;
                built.Clear();
                using (var dlg = VrDialog(t0, rec, new VrRec(), new VrPrinter()))
                {
                    dlg.FlushPending();
                    Ok(VrField<ComboBox>(dlg, "period") == null, "EP: Readings by day: no range list");
                    var sp = VrField<DateField>(dlg, "startPick");
                    Ok(sp != null && sp.Value.Date == today.AddDays(-2), "EP: Readings by day: starts on the card's day");
                    Ok(VrField<DateField>(dlg, "endPick") == null, "EP: Readings by day: one date only");
                    if (sp != null)
                    {
                        sp.Value = today.AddDays(-4);
                        dlg.FlushPending();
                        var b = built.Last();
                        Ok(b.PeriodDays == 0 && b.CustomStart == today.AddDays(-4) && b.CustomEnd == today.AddDays(-4), "EP: Readings by day: the chosen day is used");
                    }
                }
            });
        }
    }
}
