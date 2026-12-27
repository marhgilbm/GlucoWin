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
            switch (t.Kind)
            {
                case ExportKind.Visit:
                    doc.Period = ExportPeriods.Visit(o, today, now, out err);
                    if (doc.Period == null) { doc.Data = ExportData.Capture(t, S, now, now, now, localNow, ci, zone, name); break; }
                    doc.PrevPeriod = doc.Period.Previous();
                    long endDay = Gl.FromDate(doc.Period.EndDate.AddDays(1));
                    doc.Data = ExportData.Capture(t, S, doc.PrevPeriod.From - Calc.ContextMs, Math.Max(doc.Period.To, endDay) + Calc.ContextMs, now, localNow, ci, zone, name);
                    doc.Cur = ExportFigures.Compute(doc.Data, doc.Period);
                    doc.Prev = ExportFigures.Compute(doc.Data, doc.PrevPeriod);
                    doc.Comparison = ExportFigures.Compare(doc.Prev, doc.Cur, doc.Data.Mmol, ci);
                    doc.Agp = Calc.Agp(doc.Data.Range(doc.Period.From, endDay - 1), doc.Period.From, endDay);
                    break;
                case ExportKind.History:
                {
                    long from = ChartFrom(now);
                    doc.Period = ExportPeriods.Back(from, now);
                    doc.Data = ExportData.Capture(t, S, from - Calc.ContextMs, now, now, localNow, ci, zone, name);
                    break;
                }
                case ExportKind.Statistics:
                {
                    long from = Calc.StatsWindowStart(S.StatsHours, now, ViewStore.FirstTime);
                    doc.Period = ExportPeriods.Back(from, now);
                    doc.Data = ExportData.Capture(t, S, from - Calc.ContextMs, now, now, localNow, ci, zone, name);
                    doc.Cur = ExportFigures.Compute(doc.Data, doc.Period);
                    break;
                }
                case ExportKind.Report:
                {
                    var rs = ReportSnapshot.Capture(ViewStore, S, dayStart, dayEnd, now, localNow, ci, zone);
                    try
                    {
                        List<string[]> table;
                        doc.ReportBody = ReportBodyImage(rs, out table);
                        doc.ReportTable = table;
                        doc.ReportView = DayView;
                        doc.ReportName = DayViewName(DayView);
                        doc.ReportTag = DayViewTags[DayView];
                        doc.Data = ExportData.FromReport(t, rs, name);
                        doc.Period = ExportPeriods.Dates(dayStart, dayEnd, now);
                        if (doc.ReportBody == null) err = I18n.T("No hay lecturas para exportar.");
                    }
                    finally { rs.Clear(); }
                    break;
                }
            }
            doc.Error = err;
            if (err == null && doc.Period != null) doc.RawRows = doc.Data.Range(doc.Period.From, Math.Min(doc.Period.Last, doc.Data.To));
            doc.Plan();
            return doc;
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
