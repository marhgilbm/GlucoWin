using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC
{
    /// <summary>v2.10.10: the Dashboard's print previews (History, Statistics and Reports cards, and the Doctor Visit Report):
    /// who and what each one is for, and each preview revision built from one snapshot.</summary>
    partial class MainForm
    {
        /// <summary>The export the Dashboard shows now: the person shown (by ID), their history's identity and generation, and the
        /// card's own selection. Several people follow the Dashboard's Person: list rule.</summary>
        internal ExportTarget CurrentExportTarget(ExportKind kind)
        {
            var pr = ViewRunner;
            var t = ExportTarget.For(kind, ViewStore);
            t.Multi = DashPeople().Count > 0;
            t.PersonId = pr != null ? pr.P.Id ?? "" : "";
            t.PersonName = t.Multi ? ViewName ?? "" : "";
            t.Source = pr != null ? pr.P.Source ?? "" : S.Source ?? "";
            t.HistoryHours = S.ChartHours;
            t.StatsHours = S.StatsHours;
            t.ReportView = DayView;
            t.ReportStart = dayStart; t.ReportEnd = dayEnd; t.ReportFollowsToday = dayFollowsToday;
            t.Ranges = RangeHours.Concat(LongRanges()).ToArray();
            t.RangeNames = t.Ranges.Select(RangeName).ToArray();
            t.Today = DateTime.Today;
            return t;
        }

        /// <summary>One preview revision for the options, from one snapshot. Refused (Error set, nothing captured) when the
        /// Dashboard no longer shows what the preview was opened for: it never falls back to another person.</summary>
        internal ExportDoc BuildExport(ExportOptions o, ExportTarget t)
        {
            var ci = CultureInfo.CurrentCulture;
            var zone = Gl.Zone ?? TimeZoneInfo.Local;
            long now = Gl.Now();
            DateTime localNow = DateTime.Now, today = DateTime.Today;
            string name = t.Multi ? (o.HideName ? "" : t.PersonName ?? "") : (o.Name ?? "").Trim();
            var doc = new ExportDoc { Kind = t.Kind, Options = o.Clone() };
            string err = null;
            string why = ExportTarget.Changed(t, CurrentExportTarget(t.Kind));
            if (why != null)
            {
                doc.Data = ExportData.Capture(t, S, now, now, now, localNow, ci, zone, "");
                doc.Error = ExportDialog.StaleText;
                doc.Stale = why;
                doc.Plan();
                return doc;
            }
            // VR-03: the selected history's own warning, checked now and kept with this snapshot
            var warn = ExportWarning.For(t.Store);
            switch (t.Kind)
            {
                case ExportKind.Visit:
                    return ExportBuild.Visit(t, S, o, today, now, localNow, ci, zone, name, warn);
                case ExportKind.History:
                    return ExportBuild.Span(ExportKind.History, t, S, o, ExportPeriods.SpanFrom(ExportKind.History, Span(o, t), now, ViewStore.FirstTime), now, localNow, ci, zone, name, warn);
                case ExportKind.Statistics:
                    return ExportBuild.Span(ExportKind.Statistics, t, S, o, ExportPeriods.SpanFrom(ExportKind.Statistics, Span(o, t), now, ViewStore.FirstTime), now, localNow, ci, zone, name, warn);
                case ExportKind.Report:
                {
                    // the period chosen in the preview (it starts as the card's); the card keeps its own dates
                    string perr;
                    var p = ExportPeriods.Report(o, t.ReportView, today, now, out perr);
                    if (p == null)
                    {
                        doc.Data = ExportData.Capture(t, S, now, now, now, localNow, ci, zone, name, warn);
                        return ExportBuild.Finish(doc, perr);
                    }
                    // the report drawing reads the card's dates: point it at the chosen ones for this picture only (on the UI
                    // thread, nothing paints in between) and put the card's back afterwards
                    DateTime keepStart = dayStart, keepEnd = dayEnd; bool keepFollows = dayFollowsToday;
                    dayStart = p.StartDate; dayEnd = p.EndDate; dayFollowsToday = p.EndDate == today;
                    ReportSnapshot rs = null;
                    try
                    {
                        rs = ReportSnapshot.Capture(ViewStore, S, dayStart, dayEnd, now, localNow, ci, zone);
                        List<string[]> table;
                        doc.ReportBody = ReportBodyImage(rs, out table);
                        doc.ReportTable = table;
                        doc.ReportView = DayView;
                        doc.ReportName = DayViewName(DayView);
                        doc.ReportTag = DayViewTags[DayView];
                        doc.Data = ExportData.FromReport(t, rs, name, warn);
                        doc.Period = p;
                        if (doc.ReportBody == null) err = I18n.T("No hay lecturas para exportar.");
                    }
                    finally { if (rs != null) rs.Clear(); dayStart = keepStart; dayEnd = keepEnd; dayFollowsToday = keepFollows; }
                    break;
                }
            }
            return ExportBuild.Finish(doc, err);
        }

        /// <summary>The History or Statistics range for this revision: chosen in the preview, or the card's own.</summary>
        static int Span(ExportOptions o, ExportTarget t)
        {
            if (o.SpanHours != 0) return o.SpanHours;
            return t.Kind == ExportKind.History ? t.HistoryHours : t.StatsHours;
        }

        /// <summary>Opens the print preview for a card or the Doctor Visit Report, for the person shown now.</summary>
        void OpenExport(ExportKind kind)
        {
            var t = CurrentExportTarget(kind);
            if (t.Store == null) return;
            Log.I("Vista previa de impresión abierta: " + kind);
            using (var dlg = new ExportDialog(t, o => BuildExport(o, t), () => CurrentExportTarget(kind)))
                dlg.ShowDialog(this);
        }
    }
}
