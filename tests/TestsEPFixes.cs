// EP-01..EP-05 (Codex review of feature/export-period-choice): custom dates on the History and Statistics previews, the
// shared calendar's mouse and keyboard agreeing, long Reports ranges, the Print window inside the work area, and paper and
// orientation enforced on the chosen printer. Synthetic readings and made-up printers only; no physical printer is used.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        /// <summary>The production History and Statistics builders, as MainForm.BuildExport chooses them.</summary>
        static ExportDoc EpCardBuild(ExportTarget t, ExportOptions o, long now, DateTime today)
        {
            var zone = Gl.Zone ?? TimeZoneInfo.Local;
            if (o.SpanCustom) return ExportBuild.SpanDays(t.Kind, t, VrSettings(), o, today, now, Gl.Local(now), VrCi, zone, "", null);
            int h = o.SpanHours != 0 ? o.SpanHours : t.Kind == ExportKind.History ? t.HistoryHours : t.StatsHours;
            return ExportBuild.Span(t.Kind, t, VrSettings(), o, ExportPeriods.SpanFrom(t.Kind, h, now, t.Store.FirstTime), now, Gl.Local(now), VrCi, zone, "", null);
        }

        /// <summary>Would fail if History or Statistics had no Custom dates choice (also when only short ranges are offered), if
        /// custom dates still ended now or let in readings just before the first day or from the day after the last, if a
        /// 25-hour day were miscounted, if the label, file name, graph, figures or raw rows disagreed, if the card's own range
        /// changed, if the custom dates were lost on switching away and back, or if reversed dates could be printed or saved.</summary>
        static void Test_EPfix_01_CustomCardDates()
        {
            Theme.Apply(new AppSettings());
            var zone = VrZone();
            var localNow = new DateTime(2026, 12, 26, 12, 10, 0);
            V21010At(zone, localNow, now =>
            {
                var today = localNow.Date;
                DateTime a = new DateTime(2026, 10, 30), b = new DateTime(2026, 11, 2); // Nov 1: clocks go back (25 hours)
                long from = Gl.FromDate(a), to = Gl.FromDate(b.AddDays(1));
                // inside: every 5 minutes, 100..199; outside, just before and just after: 333
                var vals = new List<GlucoseValue>();
                for (long x = from; x < to; x += 300000) vals.Add(new GlucoseValue(x, 100 + (int)((x / 300000) % 100)));
                foreach (long x in new[] { from - 300000, from - 60000, to, to + 60000, to + 300000 }) vals.Add(new GlucoseValue(x, 333));
                foreach (long x in new[] { from - 3 * 86400000L, to + 3 * 86400000L }) vals.Add(new GlucoseValue(x, 333));
                var st = VrStore(vals);
                long inside = (to - from) / 300000;
                Eq(97L * 12, inside, "EP1: the period has one 25-hour day (fixture)");

                foreach (var kind in new[] { ExportKind.History, ExportKind.Statistics })
                {
                    string k = "EP1 " + kind + ": ";
                    var t = ExportTarget.For(kind, st);
                    t.Ranges = new[] { 3, 6, 12, 24 }; t.RangeNames = new[] { "3 h", "6 h", "12 h", "24 h" }; t.Today = today; // longer ranges hidden by retention
                    if (kind == ExportKind.History) t.HistoryHours = 24; else t.StatsHours = 24;
                    var pr = new VrPrinter(); var rec = new VrRec();
                    using (var dlg = VrDialog(t, o => EpCardBuild(t, o, now, today), rec, pr))
                    {
                        dlg.FlushPending();
                        var period = VrField<ComboBox>(dlg, "period");
                        Ok(period != null && period.Items.Count == 5, k + "the card's ranges plus one more");
                        if (period == null) continue;
                        Ok(Enumerable.Range(0, 4).All(i => (string)period.Items[i] == t.RangeNames[i]), k + "the card's ranges first, in order");
                        Eq(I18n.T("Fechas personalizadas"), period.Items[4] as string, k + "Custom dates last, even with only short ranges");
                        Eq("24 h", period.SelectedItem as string, k + "starts on the card's range");
                        var sp = VrField<DateField>(dlg, "startPick"); var ep = VrField<DateField>(dlg, "endPick");
                        var row = VrField<Panel>(dlg, "customRow");
                        Ok(sp != null && ep != null && row != null && !EpShown(row), k + "themed Start and End dates, hidden until chosen");
                        if (sp == null || ep == null) continue;
                        Ok(sp.Value == today.AddDays(-1) && ep.Value == today, k + "custom dates start as the calendar dates the card's 24 h cover");

                        period.SelectedIndex = 4;
                        sp.Value = a; ep.Value = b;
                        Ok(EpShown(row) && dlg.Pending, k + "custom dates shown; the preview waits for the rebuild");
                        dlg.FlushPending();
                        var d = VrDoc(dlg);
                        Ok(d != null && d.Error == null && d.Period != null && d.Period.Days, k + "built for whole days");
                        if (d == null || d.Period == null) continue;
                        Ok(d.Period.From == from && d.Period.To == to && !d.Period.Partial, k + "midnight of the first day to midnight after the last, not now");
                        Ok(d.FileName().EndsWith("-2026-10-30_2026-11-02.pdf"), k + "file name has the custom dates: " + d.FileName());
                        Ok(d.PeriodText == d.Period.Label(VrCi, d.Data.Local) && d.PeriodText.Contains("2026") && d.PeriodText.Contains("\u2013"), k + "byline shows the dates: " + d.PeriodText);
                        var graph = d.Data.Range(d.Period.From, d.Period.Last); // what the History graph page draws
                        Ok(graph.Count == inside && graph.All(v => v.Mgdl != 333), k + "graph: every reading of the days, none from outside");
                        Ok(d.RawRows.Count == inside && d.RawRows.First().Time == from && d.RawRows.Last().Time == to - 300000 && d.RawRows.All(v => v.Mgdl != 333), k + "raw rows: exactly the days");
                        if (kind == ExportKind.Statistics)
                        {
                            var expect = vals.Where(v => v.Time >= from && v.Time < to).ToList();
                            Ok(d.Cur != null && d.Cur.Count == expect.Count && Math.Abs(d.Cur.Avg - expect.Average(v => v.Mgdl)) < 1e-6, k + "figures: the days' readings only");
                        }
                        List<PdfLink> links;
                        using (var pg = d.Render(0, out links)) Ok(pg != null, k + "first page renders");
                        Eq(24, kind == ExportKind.History ? t.HistoryHours : t.StatsHours, k + "the card's own range is unchanged");

                        // away and back: the custom dates come back
                        period.SelectedIndex = 1; dlg.FlushPending();
                        d = VrDoc(dlg);
                        Ok(d.Period != null && !d.Period.Days && d.Period.To == now, k + "a range again ends now");
                        period.SelectedIndex = 4; dlg.FlushPending();
                        d = VrDoc(dlg);
                        Ok(d.Period != null && d.Period.From == from && d.Period.To == to, k + "Custom dates again: the same dates");

                        // reversed: nothing can be printed or saved
                        ep.Value = a.AddDays(-2);
                        dlg.FlushPending();
                        d = VrDoc(dlg);
                        Ok(d.Error != null && d.Error.Contains(I18n.T("La fecha de fin es anterior a la de inicio. Elige una fecha de fin igual o posterior.")), k + "reversed dates: a clear reason");
                        dlg.RequestPrint(); dlg.RequestSave();
                        Ok(pr.Asked == 0 && pr.Submitted == 0 && rec.Saves.Count == 0, k + "reversed dates: no print window, no page, no file");
                        Eq(24, kind == ExportKind.History ? t.HistoryHours : t.StatsHours, k + "the card's range is still unchanged");
                    }
                }
            });
        }

        /// <summary>Whether a control is set to show (its own flag; Visible is false for everything in a window never shown).</summary>
        static bool EpShown(Control c)
        {
            return (bool)typeof(Control).GetMethod("GetState", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { 2 });
        }

        static void EpClick(Control c, Point p)
        {
            c.GetType().GetMethod("OnMouseClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0) });
        }

        static void EpWheel(Control c, int delta)
        {
            c.GetType().GetMethod("OnMouseWheel", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { new MouseEventArgs(MouseButtons.None, 0, 10, 10, delta) });
        }

        /// <summary>Would fail if the month arrows or the wheel left the keyboard's day in a month no longer shown (Enter would
        /// pick a hidden day), if a short month gave a day it does not have, if a day outside the limits could be reached, if
        /// what a screen reader hears disagreed with the day Enter picks, or if closing the calendar picked anything.</summary>
        static void Test_EPfix_02_MixedCalendarInput()
        {
            Theme.Apply(new AppSettings());
            int pad = Theme.S(12);
            var prevArrow = new Point(pad + Theme.S(16), pad + Theme.S(20));

            // 31 March 2024 (a leap year), the month arrow to February, Enter
            var cal = new DayCalendar(new DateTime(2024, 1, 1), new DateTime(2024, 12, 31), new DateTime(2024, 3, 31), new DateTime[0]);
            var nextArrow = new Point(cal.Width - pad - Theme.S(16), pad + Theme.S(20));
            var picks = new List<DateTime>(); cal.Picked += d => picks.Add(d);
            EpClick(cal, prevArrow);
            Ok(cal.MonthShown == new DateTime(2024, 2, 1), "EP2: the arrow shows February");
            Eq(new DateTime(2024, 2, 29), cal.CursorDay, "EP2: the keyboard's day moves to 29 February (the month's last)");
            Eq(new DateTime(2024, 2, 29).ToString("D"), cal.AccessibleDescription, "EP2: a screen reader hears the same day");
            Ok(picks.Count == 0, "EP2: changing month picks nothing");
            DfKey(cal, Keys.Enter);
            Ok(picks.Count == 1 && picks[0] == new DateTime(2024, 2, 29), "EP2: Enter picks the day shown, not one in a hidden month");
            EpClick(cal, nextArrow);
            Ok(cal.MonthShown == new DateTime(2024, 3, 1) && cal.CursorDay == new DateTime(2024, 3, 31), "EP2: back to March keeps the 31st");
            DfKey(cal, Keys.Left); EpClick(cal, prevArrow); DfKey(cal, Keys.Space);
            Ok(picks.Last() == new DateTime(2024, 2, 29) && cal.MonthShown.Month == 2, "EP2: arrow key, month arrow, Space: a February day");

            // the wheel near the latest allowed day, then an arrow key and Space
            var c2 = new DayCalendar(new DateTime(2024, 4, 10), new DateTime(2024, 6, 15), new DateTime(2024, 5, 20), new DateTime[0]);
            var p2 = new List<DateTime>(); c2.Picked += d => p2.Add(d);
            EpWheel(c2, -120);
            Ok(c2.MonthShown == new DateTime(2024, 6, 1) && c2.CursorDay == new DateTime(2024, 6, 15), "EP2: wheel to June: held at the last allowed day");
            Eq(new DateTime(2024, 6, 15).ToString("D"), c2.AccessibleDescription, "EP2: wheel: a screen reader hears the day");
            EpWheel(c2, -120);
            Ok(c2.MonthShown == new DateTime(2024, 6, 1), "EP2: no wheel past the last allowed month");
            DfKey(c2, Keys.Right); DfKey(c2, Keys.Space);
            Ok(p2.Count == 1 && p2[0] == new DateTime(2024, 6, 15), "EP2: Right then Space never past the limit");
            EpWheel(c2, 120); EpWheel(c2, 120);
            Ok(c2.MonthShown == new DateTime(2024, 4, 1) && c2.CursorDay == new DateTime(2024, 4, 15), "EP2: wheel back to April: the same day of the month");
            EpWheel(c2, 120);
            Ok(c2.MonthShown == new DateTime(2024, 4, 1) && c2.CursorDay >= new DateTime(2024, 4, 10), "EP2: no wheel before the first allowed month");
            DfKey(c2, Keys.Home); DfKey(c2, Keys.Enter);
            Eq(new DateTime(2024, 4, 10), p2.Last(), "EP2: Home stays within the earliest allowed day");

            // closing the calendar picks nothing
            using (var host = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false })
            {
                var f = new DateField("End date", new DateTime(2026, 11, 20)) { MinDate = new DateTime(2026, 1, 1), MaxDate = new DateTime(2026, 12, 26) };
                host.Controls.Add(f); host.Show();
                int changes = 0; f.ValueChanged += delegate { changes++; };
                var drop = f.Open();
                var dc = drop.Items.OfType<ToolStripControlHost>().Select(h => h.Control).OfType<DayCalendar>().FirstOrDefault();
                if (dc != null) { EpWheel(dc, 120); DfKey(dc, Keys.Left); }
                drop.Close();
                Application.DoEvents();
                Ok(dc != null && changes == 0 && f.Value == new DateTime(2026, 11, 20), "EP2: closing the calendar keeps the date");
                host.Close();
            }
        }

        /// <summary>The Reports card for the export builder: its dates, a small body picture, and what it saw.</summary>
        sealed class EpCard : IReportCard
        {
            public DateTime Start { get; set; }
            public DateTime End { get; set; }
            public bool FollowsToday { get; set; }
            public int View { get; set; }
            public string ViewName { get { return "In range by day"; } }
            public string ViewTag { get { return "in-range-by-day"; } }
            public int Bodies; public DateTime SeenStart, SeenEnd; public bool Fail;
            public Bitmap Body(ReportSnapshot rs, out List<string[]> table)
            {
                Bodies++; SeenStart = Start; SeenEnd = End;
                if (Fail) throw new InvalidOperationException("drawing failed");
                table = new List<string[]> { new[] { "Day", "In range" }, new[] { Start.ToString("yyyy-MM-dd"), "70 %" } };
                return new Bitmap(400, 200);
            }
        }

        /// <summary>Would fail if a Reports range longer than 366 days were refused or shortened, if the first, middle or last
        /// reading were lost or a later one let in, if the card's dates were left pointing at the export (also after an
        /// error), if more than one body picture were drawn, or if the Doctor Visit Report lost its own limit.</summary>
        static void Test_EPfix_03_LongReportsRange()
        {
            Theme.Apply(new AppSettings());
            var zone = VrZone();
            var localNow = new DateTime(2026, 12, 26, 12, 10, 0);
            V21010At(zone, localNow, now =>
            {
                var today = localNow.Date;
                DateTime a = new DateTime(2025, 6, 1), b = new DateTime(2026, 11, 30); // 548 days
                var vals = new List<GlucoseValue>();
                for (var d = a; d <= b; d = d.AddDays(3)) vals.Add(new GlucoseValue(Gl.FromDate(d) + 12 * 3600000L, 120));
                long first = Gl.FromDate(a) + 5 * 60000, middle = Gl.FromDate(new DateTime(2026, 2, 14)) + 9 * 3600000L, last = Gl.FromDate(b) + 23 * 3600000L + 55 * 60000;
                vals.Add(new GlucoseValue(first, 91)); vals.Add(new GlucoseValue(middle, 92)); vals.Add(new GlucoseValue(last, 93));
                vals.Add(new GlucoseValue(Gl.FromDate(b.AddDays(1)) + 60000, 333));
                vals.Add(new GlucoseValue(Gl.FromDate(a) - 60000, 333));
                var st = VrStore(vals);

                var t = ExportTarget.For(ExportKind.Report, st);
                t.ReportView = 3; t.ReportStart = a; t.ReportEnd = b; t.Today = today;
                var o = new ExportOptions();
                ExportPeriods.ReportDefaults(o, t, today);
                Ok(o.PeriodDays == 0 && o.CustomStart == a && o.CustomEnd == b, "EP3: the preview starts on the card's 548 days");
                var card = new EpCard { Start = a, End = b, FollowsToday = false };
                var doc = ExportBuild.Report(t, VrSettings(), o, today, now, localNow, VrCi, zone, "", null, card);
                Ok(doc.Error == null && doc.Period != null, "EP3: a range over 366 days opens: " + doc.Error);
                if (doc.Period != null)
                {
                    Ok(doc.Period.StartDate == a && doc.Period.EndDate == b && doc.Period.DayCount == 548, "EP3: the full dates, not shortened");
                    Ok(doc.RawRows.First().Time == first && doc.RawRows.Last().Time == last && doc.RawRows.Any(v => v.Time == middle), "EP3: first, middle and last readings kept");
                    Ok(doc.RawRows.All(v => v.Mgdl != 333), "EP3: nothing from before or after the dates");
                    Ok(doc.FileName().Contains("2025-06-01_2026-11-30"), "EP3: file name has the full dates");
                    Ok(doc.Count >= 1, "EP3: pages planned");
                }
                Ok(card.Bodies == 1 && card.SeenStart == a && card.SeenEnd == b, "EP3: one body picture, drawn for the export's dates");
                Ok(card.Start == a && card.End == b && !card.FollowsToday, "EP3: the card's dates are back");
                Ok(t.ReportStart == a && t.ReportEnd == b, "EP3: the dashboard's selection is unchanged");
                doc.Dispose();

                // another long range chosen in the preview, then a drawing error: the card's dates still come back
                o.CustomStart = a.AddDays(10);
                var failing = new EpCard { Start = a, End = b, Fail = true };
                bool threw = false;
                try { ExportBuild.Report(t, VrSettings(), o, today, now, localNow, VrCi, zone, "", null, failing); } catch (InvalidOperationException) { threw = true; }
                Ok(threw && failing.SeenStart == a.AddDays(10) && failing.Start == a && failing.End == b, "EP3: after an error the card's dates are back");

                // the Doctor Visit Report keeps its own limit
                string err;
                Ok(ExportPeriods.Visit(new ExportOptions { PeriodDays = 0, CustomStart = a, CustomEnd = b }, today, now, out err) == null
                    && err == I18n.T("El periodo puede tener como máximo {0} días. Acorta el intervalo.", ExportPeriods.MaxDays), "EP3: the Doctor Visit Report still refuses 548 days");
            });
        }

        /// <summary>Would fail if a long printer name made the Print window wider or taller than the work area, put the list
        /// past the window's edge, hid Print or Cancel or a long message, chose a printer by its shortened text, or hid the
        /// whole name from a screen reader.</summary>
        static void Test_EPfix_04_PrintWindowBounds()
        {
            float keep = OverlayForm.Dpi;
            try
            {
                OverlayForm.Dpi = 2f;
                Theme.Apply(new AppSettings());
                string prefix = "Department printer on the third floor, finance wing, shared queue for statements and monthly reports, colour laser, duplex, stapler, tray 2 and tray 3, hole punch, booklet maker, secure release with badge, managed by the facilities team ";
                var printers = new[] { prefix + "(north side) made up", prefix + "(south side) made up", "Microsoft Print to PDF" };
                Ok(printers[0].Length >= 160 && printers[1].Length >= 160, "EP4: two long names sharing a prefix (fixture)");
                var work = new Rectangle(0, 40, 1280, 680);
                using (var w = new PrintSetup(printers, printers[1], 20, 0, false))
                {
                    w.FitTo(work);
                    w.PerformLayout();
                    Ok(w.Width <= work.Width && w.Height <= work.Height, "EP4: the window fits the work area at 200 %: " + w.Size);
                    var listRight = w.PrinterList.Right + w.PrinterList.Parent.Left;
                    Ok(listRight <= w.Body.ClientSize.Width && w.PrinterList.Width < TextRenderer.MeasureText(printers[0], w.PrinterList.Font).Width, "EP4: the list fits inside the window: list right " + listRight + ", window " + w.Body.ClientSize.Width);
                    Ok(w.PrinterList.DropDownWidth <= work.Width, "EP4: the open list fits the screen");
                    Ok(w.Bar.Bottom == w.ClientSize.Height && w.Bar.Contains(w.OkButton) && w.OkButton.Right + w.OkButton.Parent.Left <= w.Bar.Width
                        && w.OkButton.Top + w.OkButton.Parent.Top + w.OkButton.Height <= w.Bar.Height, "EP4: Print and Cancel stay in view at the bottom");
                    Eq(printers[1], w.PrinterList.AccessibleDescription, "EP4: the whole name for screen readers");

                    // a long message: wrapped inside the window, buttons still in view
                    string longMsg = string.Concat(Enumerable.Repeat(I18n.T("Esta impresora no tiene papel {0}. Elige otra impresora, o cancela para cambiar el papel en la vista previa o guardar un PDF.", "A4") + " ", 3));
                    w.Check = p => longMsg;
                    Ok(!w.TryAccept(), "EP4: refused while there is a problem");
                    w.PerformLayout();
                    Ok(EpShown(w.ErrorLabel) && w.ErrorLabel.Right + w.ErrorLabel.Parent.Left <= w.Body.ClientSize.Width && w.Width <= work.Width && w.Height <= work.Height, "EP4: a long message wraps inside the window: " + (w.ErrorLabel.Right + w.ErrorLabel.Parent.Left) + " of " + w.Body.ClientSize.Width + ", window " + w.Size);
                    Ok(w.Bar.Bottom == w.ClientSize.Height && w.Bar.Contains(w.OkButton), "EP4: buttons still in view with the message");

                    // the exact printer, not one picked by its shortened text
                    w.Check = null;
                    w.PrinterList.SelectedIndex = 0;
                    Ok(w.TryAccept() && w.Printer == printers[0], "EP4: the exact printer chosen (north)");
                    w.PrinterList.SelectedIndex = 1;
                    Ok(w.TryAccept() && w.Printer == printers[1] && w.PrinterList.AccessibleDescription == printers[1], "EP4: the exact printer chosen (south)");
                }
                // a very short screen: the choices scroll, the buttons stay
                using (var w = new PrintSetup(printers, printers[2], 3, 0, true))
                {
                    var tiny = new Rectangle(0, 0, 800, 420);
                    w.FitTo(tiny); w.PerformLayout();
                    Ok(w.Height <= tiny.Height && w.Width <= tiny.Width && w.Body.AutoScrollMinSize.Height > w.Body.ClientSize.Height, "EP4: a short screen scrolls the choices");
                    Ok(w.Bar.Bottom == w.ClientSize.Height && w.Bar.Height > 0, "EP4: short screen: Print and Cancel in view");
                }
            }
            finally { OverlayForm.Dpi = keep; Theme.Apply(new AppSettings()); }
        }

        /// <summary>Made-up printers: which paper each offers (or a failure), the driver's default portrait, and what is sent.</summary>
        sealed class EpPrinters : IPrinterSystem
        {
            public string[] Names; public string Default;
            public readonly Dictionary<string, PaperKind[]> Paper = new Dictionary<string, PaperKind[]>();
            public readonly HashSet<string> Broken = new HashSet<string>();
            public readonly List<PrintOrder> Sent = new List<PrintOrder>();
            public readonly List<bool> PageLandscape = new List<bool>();
            public readonly List<PaperKind> PagePaper = new List<PaperKind>();
            public readonly List<int> Rendered = new List<int>();
            public string[] Installed() { return Names; }
            public string DefaultPrinter() { return Default; }
            public PaperKind[] Papers(string printer)
            {
                if (Broken.Contains(printer)) throw new System.ComponentModel.Win32Exception(1801);
                PaperKind[] p; return Paper.TryGetValue(printer, out p) ? p : new PaperKind[0];
            }
            public void Send(PrintOrder order, Func<int, Bitmap> render, Func<bool> cancelled)
            {
                Sent.Add(order);
                for (int i = order.First; i <= order.Last; i++)
                {
                    // each page starts with the driver's own default (portrait); the production rule sets it
                    var ps = new PageSettings { Landscape = false };
                    WinPrinterSystem.ForcePage(ps, new PaperSize(order.Paper.ToString(), 827, 1169) { RawKind = (int)order.Paper });
                    PageLandscape.Add(ps.Landscape); PagePaper.Add(ps.PaperSize.Kind);
                    using (var b = render(i)) Rendered.Add(i);
                }
            }
        }

        /// <summary>Would fail if a printer without the report's paper (or whose paper could not be read) could be printed to,
        /// if the refusal had no clear next step, if a compatible printer could not be chosen instead of an incompatible
        /// default, or if any page were sent other than once, in landscape, on the requested paper, over a portrait default.</summary>
        static void Test_EPfix_05_PaperAndOrientation()
        {
            Theme.Apply(new AppSettings());
            const string letterOnly = "Office Letter-only (made up)", a4 = "Studio A4 (made up)", broken = "Old driver (made up)";
            var sys = new EpPrinters { Names = new[] { letterOnly, a4, broken }, Default = letterOnly };
            sys.Paper[letterOnly] = new[] { PaperKind.Letter, PaperKind.Legal };
            sys.Paper[a4] = new[] { PaperKind.A4, PaperKind.A5 };
            sys.Broken.Add(broken);

            // an A4 report: the default printer has only Letter, another has A4, a third cannot be read
            var job = new PrintJob(sys, false, "GlucoWin report");
            var seen = new List<string>();
            int shows = 0;
            job.ShowWindow = (w, owner) =>
            {
                shows++;
                Eq(letterOnly, w.PrinterList.SelectedItem as string, "EP5: starts on the default printer");
                Ok(!w.TryAccept(), "EP5: Letter-only printer refused for an A4 report");
                seen.Add(w.ErrorLabel.Text);
                w.PrinterList.SelectedItem = broken;
                Ok(!w.TryAccept(), "EP5: a printer whose paper cannot be read is refused");
                seen.Add(w.ErrorLabel.Text);
                w.PrinterList.SelectedItem = a4;
                w.SomeRadio.Checked = true; w.FromBox.Value = 2; w.ToBox.Value = 4;
                return w.TryAccept() ? DialogResult.OK : DialogResult.Cancel;
            };
            int first, last;
            bool ok = job.Ask(null, 6, 0, out first, out last);
            Ok(seen.Count == 2 && seen[0].Contains("A4") && seen[0] == job.PaperProblem(letterOnly), "EP5: the refusal names the paper: " + (seen.Count > 0 ? seen[0] : ""));
            Ok(seen.Count == 2 && seen[0].Length > 20 && seen[1] == job.PaperProblem(broken) && seen[1] != seen[0], "EP5: a failure to read paper says so");
            Ok(sys.Sent.Count == 0, "EP5: nothing sent while choosing");
            Ok(ok && shows == 1 && first == 1 && last == 3, "EP5: the compatible printer accepted, pages 2-4");
            job.Submit(first, last, i => new Bitmap(10, 10), () => false);
            Ok(sys.Sent.Count == 1 && sys.Sent[0].Printer == a4 && sys.Sent[0].Paper == PaperKind.A4 && sys.Sent[0].Landscape, "EP5: one job, on the A4 printer, A4, landscape");
            Ok(sys.Rendered.SequenceEqual(new[] { 1, 2, 3 }) && sys.PageLandscape.Count == 3 && sys.PageLandscape.All(x => x) && sys.PagePaper.All(p => p == PaperKind.A4), "EP5: every page landscape on A4 over a portrait default");
            job.Dispose();

            // a Letter report on the Letter-only default: accepted at once
            sys.Sent.Clear(); sys.PageLandscape.Clear(); sys.PagePaper.Clear(); sys.Rendered.Clear();
            var job2 = new PrintJob(sys, true, "GlucoWin report");
            job2.ShowWindow = (w, owner) => w.TryAccept() ? DialogResult.OK : DialogResult.Cancel;
            Ok(job2.Ask(null, 2, 0, out first, out last) && first == 0 && last == 1, "EP5: Letter on a Letter printer");
            job2.Submit(first, last, i => new Bitmap(10, 10), () => false);
            Ok(sys.Sent.Count == 1 && sys.Sent[0].Paper == PaperKind.Letter && sys.PageLandscape.All(x => x) && sys.PageLandscape.Count == 2, "EP5: Letter report: landscape on every page");
            job2.Dispose();

            // the user gives up on a mismatch: nothing is sent
            sys.Sent.Clear();
            var job3 = new PrintJob(sys, false, "GlucoWin report");
            job3.ShowWindow = (w, owner) => { w.TryAccept(); return DialogResult.Cancel; };
            Ok(!job3.Ask(null, 2, 0, out first, out last) && sys.Sent.Count == 0, "EP5: cancelled after the refusal: nothing sent");
            job3.Dispose();

            // the printer changes after the window accepted: asked again, never another paper in silence
            sys.Sent.Clear();
            var job4 = new PrintJob(sys, false, "GlucoWin report");
            int asks = 0;
            job4.ShowWindow = (w, owner) =>
            {
                asks++;
                if (asks == 1) { w.PrinterList.SelectedItem = a4; bool acc = w.TryAccept(); sys.Paper[a4] = new[] { PaperKind.Letter }; return acc ? DialogResult.OK : DialogResult.Cancel; }
                Ok(EpShown(w.ErrorLabel) && w.ErrorLabel.Text == job4.PaperProblem(a4), "EP5: the window comes back with the reason");
                return DialogResult.Cancel;
            };
            Ok(!job4.Ask(null, 2, 0, out first, out last) && asks == 2 && sys.Sent.Count == 0, "EP5: paper gone after accepting: nothing sent");
            job4.Dispose();
            Ok(new PrintJob(sys, false, "x").PaperProblem(a4) != null, "EP5: (fixture) A4 now missing");
        }
    }
}
