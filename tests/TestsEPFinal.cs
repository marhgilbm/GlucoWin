// EP-06..EP-09 (Codex review of feature/export-period-choice): calendar periods counting local dates, the calendar's month
// moves and focus ring agreeing, no sideways scrolling in the print preview's options, and long printer names kept clear of
// the drop-down arrow. Synthetic readings, a test-only time zone with fixed rules, and made-up printer names only.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        /// <summary>US Eastern rules written out (clocks forward the 2nd Sunday of March, back the 1st Sunday of November, at
        /// 02:00), so the test does not depend on the machine's zone data.</summary>
        static TimeZoneInfo EfEastern()
        {
            var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2099, 12, 31), TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 2, DayOfWeek.Sunday),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1, DayOfWeek.Sunday));
            return TimeZoneInfo.CreateCustomTimeZone("EP test Eastern", TimeSpan.FromHours(-5), "EP test Eastern", "EST", "EDT", new[] { rule });
        }

        static long EfUtc(int y, int mo, int d, int h, int mi) { return new DateTimeOffset(y, mo, d, h, mi, 0, TimeSpan.Zero).ToUnixTimeMilliseconds(); }

        /// <summary>The Statistics preview over custom dates, through the production builder (as MainForm.BuildExport runs it).</summary>
        static ExportDoc EfStats(List<GlucoseValue> vals, DateTime a, DateTime b, long now, DateTime today)
        {
            var t = ExportTarget.For(ExportKind.Statistics, VrStore(vals));
            t.StatsHours = 24; t.Today = today;
            return EpCardBuild(t, new ExportOptions { SpanCustom = true, CustomStart = a, CustomEnd = b }, now, today);
        }

        /// <summary>Would fail if a calendar period counted 24-hour blocks back from its end instead of local dates (a 25-hour
        /// date as two days, three dates with 73 hours as four, a short partial today merged into yesterday), if context
        /// readings or a reading exactly at the end were credited, if the comparison period borrowed the current period's
        /// count, or if a rolling span were counted by dates.</summary>
        static void Test_EPfinal_06_CalendarDayCounts()
        {
            Theme.Apply(new AppSettings());
            var zone = EfEastern();
            V21010At(zone, new DateTime(2026, 12, 26, 12, 10, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                // 1 November 2026: 01:30 happens twice (EDT then EST)
                var d1 = EfStats(new List<GlucoseValue> { new GlucoseValue(EfUtc(2026, 11, 1, 5, 30), 120), new GlucoseValue(EfUtc(2026, 11, 1, 6, 30), 130) }, new DateTime(2026, 11, 1), new DateTime(2026, 11, 1), now, today);
                Ok(d1.Error == null && d1.Cur != null, "EP6: the 25-hour date builds");
                if (d1.Cur != null)
                {
                    Eq(25L, (d1.Period.To - d1.Period.From) / 3600000L, "EP6: 1 Nov 2026 lasts 25 hours (fixture)");
                    Ok(d1.Cur.DaysWithData == 1 && d1.Cur.DaysTotal == 1, "EP6: 1 Nov with both 01:30s is 1 of 1 dates, not two days: " + d1.Cur.DaysWithData + " of " + d1.Cur.DaysTotal);
                    Eq(25, d1.Cur.HoursTotal, "EP6: the one-date period keeps its hours line: 25 hours");
                    Eq(2, d1.Cur.Count, "EP6: both 01:30 readings counted");
                }

                // 31 Oct to 2 Nov: readings on the first and last dates only (73 hours)
                var d2 = EfStats(new List<GlucoseValue> { new GlucoseValue(EfUtc(2026, 10, 31, 16, 0), 110), new GlucoseValue(EfUtc(2026, 11, 2, 17, 0), 140) }, new DateTime(2026, 10, 31), new DateTime(2026, 11, 2), now, today);
                if (d2.Cur != null)
                {
                    Eq(73L, (d2.Period.To - d2.Period.From) / 3600000L, "EP6: 31 Oct to 2 Nov lasts 73 hours (fixture)");
                    Ok(d2.Cur.DaysWithData == 2 && d2.Cur.DaysTotal == 3, "EP6: 2 of 3 dates, not of 4 blocks: " + d2.Cur.DaysWithData + " of " + d2.Cur.DaysTotal);
                }
                else Ok(false, "EP6: 31 Oct to 2 Nov builds");

                // 8 March 2026: clocks forward, 23 hours
                var d3 = EfStats(new List<GlucoseValue> { new GlucoseValue(EfUtc(2026, 3, 8, 6, 0), 100), new GlucoseValue(EfUtc(2026, 3, 8, 7, 30), 105) }, new DateTime(2026, 3, 8), new DateTime(2026, 3, 8), now, today);
                if (d3.Cur != null)
                {
                    Eq(23L, (d3.Period.To - d3.Period.From) / 3600000L, "EP6: 8 Mar 2026 lasts 23 hours (fixture)");
                    Ok(d3.Cur.DaysWithData == 1 && d3.Cur.DaysTotal == 1 && d3.Cur.HoursTotal == 23, "EP6: 8 Mar is 1 of 1 dates and 23 hours: " + d3.Cur.DaysWithData + " of " + d3.Cur.DaysTotal + ", " + d3.Cur.HoursTotal + " h");
                }
                else Ok(false, "EP6: 8 Mar builds");

                // sparse: a reading at noon on the first date, and one exactly at the period's end (the next date's midnight)
                long endDec13 = Gl.FromDate(new DateTime(2026, 12, 13));
                var d5 = EfStats(new List<GlucoseValue> { new GlucoseValue(Gl.FromDate(new DateTime(2026, 12, 10)) + 12 * 3600000L, 120), new GlucoseValue(endDec13, 150) }, new DateTime(2026, 12, 10), new DateTime(2026, 12, 12), now, today);
                if (d5.Cur != null)
                {
                    Eq(endDec13, d5.Period.To, "EP6: the period ends at 13 Dec's midnight (fixture)");
                    Ok(d5.Cur.DaysWithData == 1 && d5.Cur.DaysTotal == 3 && d5.Cur.Count == 1, "EP6: the reading at the end credits no date: " + d5.Cur.DaysWithData + " of " + d5.Cur.DaysTotal + ", " + d5.Cur.Count + " readings");
                }
                else Ok(false, "EP6: the sparse period builds");

                // only context and end readings: nothing credited, the empty display as before
                long f6 = Gl.FromDate(new DateTime(2026, 12, 10));
                var d6 = EfStats(new List<GlucoseValue> { new GlucoseValue(f6 - 60000, 111), new GlucoseValue(f6 - 2 * 3600000L, 112), new GlucoseValue(endDec13, 113), new GlucoseValue(endDec13 + 60000, 114) }, new DateTime(2026, 12, 10), new DateTime(2026, 12, 12), now, today);
                if (d6.Cur != null)
                {
                    Ok(d6.Cur.Count == 0 && d6.Cur.DaysWithData == 0 && d6.Cur.DaysTotal == 3, "EP6: only context and end readings: 0 of 3 dates, no readings: " + d6.Cur.DaysWithData + " of " + d6.Cur.DaysTotal + ", " + d6.Cur.Count);
                    // the rest of the empty display is what the Statistics calculation gives, unchanged (a context reading may
                    // still stand for the first minutes' time in range, as before)
                    var before = ReportCalc.Statistics(d6.Data.Range(d6.Period.From - Calc.ContextMs, d6.Period.To), d6.Period.From, d6.Period.To, d6.Data.TargetMin, d6.Data.TargetMax, ReportCalc.CoverageCadenceMs);
                    Ok(double.IsNaN(ExportFigures.Mean(d6.Cur)) && ExportFigures.Pct(ExportFigures.InRange(d6.Cur), VrCi) == ExportFigures.Pct(ExportFigures.InRange(before), VrCi)
                        && d6.Cur.Available == before.Available && d6.Cur.GmiOk == before.GmiOk && d6.Cur.HoursWithData == before.HoursWithData,
                        "EP6: the empty period's other figures are as before (no mean, same time in range " + ExportFigures.Pct(ExportFigures.InRange(before), VrCi) + ")");
                }
                else Ok(false, "EP6: the context-only period builds");

                // the Doctor Visit Report's current and previous periods are counted separately
                var vals = new List<GlucoseValue> { new GlucoseValue(Gl.FromDate(new DateTime(2026, 12, 8)) + 12 * 3600000L, 120), new GlucoseValue(f6, 130), new GlucoseValue(f6 + 36 * 3600000L, 140) };
                var visit = V21010Visit(VrStore(vals), VrSettings(), new ExportOptions { PeriodDays = 0, CustomStart = new DateTime(2026, 12, 10), CustomEnd = new DateTime(2026, 12, 12) }, now, today, "");
                Ok(visit.Error == null && visit.Cur != null && visit.Prev != null, "EP6: the visit report builds");
                if (visit.Cur != null && visit.Prev != null)
                {
                    Ok(visit.PrevPeriod.StartDate == new DateTime(2026, 12, 7) && visit.PrevPeriod.To == f6, "EP6: the comparison is 7 to 9 Dec (fixture)");
                    Ok(visit.Cur.DaysWithData == 2 && visit.Cur.DaysTotal == 3, "EP6: visit, current: 2 of 3 dates (10 and 11 Dec): " + visit.Cur.DaysWithData + " of " + visit.Cur.DaysTotal);
                    Ok(visit.Prev.DaysWithData == 1 && visit.Prev.DaysTotal == 3, "EP6: visit, previous: 1 of 3 dates; 10 Dec's midnight is not its: " + visit.Prev.DaysWithData + " of " + visit.Prev.DaysTotal);
                }
            });

            // yesterday through a partial today, readings 20 minutes apart either side of midnight
            V21010At(zone, new DateTime(2026, 12, 26, 0, 40, 0), now =>
            {
                var today = new DateTime(2026, 12, 26);
                long mid = Gl.FromDate(today);
                var d4 = EfStats(new List<GlucoseValue> { new GlucoseValue(mid - 10 * 60000, 120), new GlucoseValue(mid + 10 * 60000, 125) }, today.AddDays(-1), today, now, today);
                if (d4.Cur != null)
                {
                    Ok(d4.Period.Partial && d4.Period.To == now, "EP6: today stops now (fixture)");
                    Ok(d4.Cur.DaysWithData == 2 && d4.Cur.DaysTotal == 2, "EP6: yesterday and partial today: 2 of 2 dates: " + d4.Cur.DaysWithData + " of " + d4.Cur.DaysTotal);
                }
                else Ok(false, "EP6: yesterday through today builds");
            });

            // a rolling 48 hours across the clock change keeps its 24-hour blocks (dates would give 2 of 3)
            V21010At(zone, new DateTime(2026, 11, 2, 12, 0, 0), now =>
            {
                var today = new DateTime(2026, 11, 2);
                var t = ExportTarget.For(ExportKind.Statistics, VrStore(new List<GlucoseValue> { new GlucoseValue(EfUtc(2026, 10, 31, 17, 30), 120), new GlucoseValue(EfUtc(2026, 11, 2, 16, 0), 130) }));
                t.StatsHours = 48; t.Today = today;
                var d = EpCardBuild(t, new ExportOptions { SpanHours = 48 }, now, today);
                Ok(d.Period != null && !d.Period.Days && d.Cur != null, "EP6: the rolling span builds");
                if (d.Cur != null) Ok(d.Cur.DaysWithData == 2 && d.Cur.DaysTotal == 2, "EP6: rolling 48 h: 2 of 2 blocks, not dates: " + d.Cur.DaysWithData + " of " + d.Cur.DaysTotal);
            });
        }

        /// <summary>Would fail if Page Up/Down lost the preferred day where the month arrows keep it (31 Mar, Feb, Mar giving
        /// 28 Mar), if a mouse or wheel month move left the day unringed or the screen reader's date behind until a key was
        /// pressed, if a deliberate day move did not become the new preference, or if anything were picked before Enter.</summary>
        static void Test_EPfinal_07_MonthFocus()
        {
            Theme.Apply(new AppSettings());
            int pad = Theme.S(12);
            var cal = new DayCalendar(new DateTime(2025, 1, 1), new DateTime(2025, 12, 31), new DateTime(2025, 3, 31), new DateTime[0]);
            var prevArrow = new Point(pad + Theme.S(16), pad + Theme.S(20));
            var nextArrow = new Point(cal.Width - pad - Theme.S(16), pad + Theme.S(20));
            var picks = new List<DateTime>(); cal.Picked += d => picks.Add(d);
            Func<DateTime, string> said = d => d.ToString("D");

            DfKey(cal, Keys.PageUp);
            Ok(cal.MonthShown == new DateTime(2025, 2, 1) && cal.CursorDay == new DateTime(2025, 2, 28), "EP7: Page Up from 31 Mar: 28 Feb: " + cal.CursorDay.ToShortDateString());
            DfKey(cal, Keys.PageDown);
            Eq(new DateTime(2025, 3, 31), cal.CursorDay, "EP7: Page Down back: 31 Mar, not 28 Mar");

            // the mouse's month arrow, then the keyboard back
            var fresh = new DayCalendar(new DateTime(2025, 1, 1), new DateTime(2025, 12, 31), new DateTime(2025, 3, 31), new DateTime[0]);
            Ok(!fresh.RingShown, "EP7: no ring before any move (the chosen day is already marked)");
            EpClick(fresh, prevArrow);
            Ok(fresh.CursorDay == new DateTime(2025, 2, 28) && fresh.RingShown, "EP7: after the month arrow, 28 Feb is ringed before any key");
            Eq(said(new DateTime(2025, 2, 28)), fresh.AccessibleDescription, "EP7: the screen reader's date is 28 Feb before any key");
            DfKey(fresh, Keys.PageDown);
            Eq(new DateTime(2025, 3, 31), fresh.CursorDay, "EP7: arrow back, Page Down forward: 31 Mar");

            // the wheel: ring and screen reader at once
            EpWheel(cal, -120);
            Ok(cal.MonthShown == new DateTime(2025, 4, 1) && cal.CursorDay == new DateTime(2025, 4, 30) && cal.RingShown, "EP7: the wheel to April: 30 Apr, ringed");
            Eq(said(new DateTime(2025, 4, 30)), cal.AccessibleDescription, "EP7: the screen reader's date after the wheel");
            EpWheel(cal, 120);
            Eq(new DateTime(2025, 3, 31), cal.CursorDay, "EP7: the wheel back: 31 Mar");

            // a deliberate day move is the new preference for every kind of month move
            DfKey(cal, Keys.Left);
            Eq(new DateTime(2025, 3, 30), cal.CursorDay, "EP7: Left: 30 Mar");
            DfKey(cal, Keys.PageUp); DfKey(cal, Keys.PageDown);
            Eq(new DateTime(2025, 3, 30), cal.CursorDay, "EP7: Page Up and Down keep 30 Mar");
            EpClick(cal, nextArrow); EpClick(cal, prevArrow);
            Eq(new DateTime(2025, 3, 30), cal.CursorDay, "EP7: the arrows keep 30 Mar");
            Eq(0, picks.Count, "EP7: nothing picked before Enter");
            DfKey(cal, Keys.Enter);
            Ok(picks.Count == 1 && picks[0] == new DateTime(2025, 3, 30), "EP7: Enter picks 30 Mar, once");
        }

        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);

        /// <summary>No sideways scroll bar on the options (WinForms' flag and the window's own style), every shown control
        /// within the visible width, and the last control reachable by scrolling.</summary>
        static void EfCheckViewport(ExportDialog dlg, string k)
        {
            var side = VrField<Panel>(dlg, "side");
            var flow = VrField<FlowLayoutPanel>(dlg, "flow");
            Application.DoEvents();
            bool nativeH = (GetWindowLong(side.Handle, -16) & 0x00100000) != 0;
            Ok(!side.HorizontalScroll.Visible && !nativeH, k + "no sideways scroll bar (WinForms " + side.HorizontalScroll.Visible + ", window " + nativeH + ")");
            var over = new List<string>();
            Action<Control> walk = null;
            walk = parent =>
            {
                foreach (Control c in parent.Controls)
                {
                    if (!EpShown(c)) continue;
                    var r = side.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
                    if (r.Right > side.ClientSize.Width || r.Left < 0) over.Add(c.GetType().Name + " '" + c.Text + "' " + r.Left + ".." + r.Right);
                    walk(c);
                }
            };
            walk(flow);
            Ok(over.Count == 0, k + "every option within the visible width " + side.ClientSize.Width + (over.Count > 0 ? ": " + string.Join("; ", over) : ""));
            var last = flow.Controls.Cast<Control>().Last(c => EpShown(c));
            side.ScrollControlIntoView(last); Application.DoEvents();
            var lr = side.RectangleToClient(last.RectangleToScreen(last.ClientRectangle));
            Ok(lr.Top >= 0 && lr.Bottom <= side.ClientSize.Height, k + "the last option can be scrolled to: " + lr.Top + ".." + lr.Bottom + " of " + side.ClientSize.Height);
            bool nativeH2 = (GetWindowLong(side.Handle, -16) & 0x00100000) != 0;
            Ok(!side.HorizontalScroll.Visible && !nativeH2, k + "still no sideways scroll bar after scrolling down");
            side.AutoScrollPosition = new Point(0, 0); Application.DoEvents();
        }

        /// <summary>Would fail if the preview's options could scroll sideways (a stale range from a layout before the notes were
        /// wrapped, a field or message wider than the visible width after a vertical scroll bar appears) at a short size, after
        /// switching to custom dates, a long translated message, a preset, scrolling, or growing and shrinking the window.</summary>
        static void Test_EPfinal_08_OptionsViewport()
        {
            float keepDpi = OverlayForm.Dpi;
            string keepLang = I18n.Lang;
            var cul = System.Threading.Thread.CurrentThread.CurrentCulture; var ui = System.Threading.Thread.CurrentThread.CurrentUICulture;
            var dcul = System.Globalization.CultureInfo.DefaultThreadCurrentCulture; var dui = System.Globalization.CultureInfo.DefaultThreadCurrentUICulture;
            try
            {
                // the test machine's scale (actual), then 125 % (simulated: layout scale only, fonts stay at the machine's DPI)
                foreach (float dpi in new[] { keepDpi, 1.25f })
                    foreach (var lang in new[] { "en", "de" })
                        foreach (var kind in new[] { ExportKind.History, ExportKind.Statistics })
                        {
                            OverlayForm.Dpi = dpi;
                            I18n.Init(lang);
                            Theme.Apply(new AppSettings());
                            string k = "EP8 " + kind + " " + lang + " " + (dpi == keepDpi ? "actual " + dpi : "simulated " + dpi) + ": ";
                            V21010At(VrZone(), new DateTime(2026, 12, 26, 12, 10, 0), now =>
                            {
                                var today = new DateTime(2026, 12, 26);
                                var vals = new List<GlucoseValue>();
                                for (long x = now - 20 * 86400000L; x < now; x += 900000) vals.Add(new GlucoseValue(x, 90 + (int)((x / 900000) % 90)));
                                var t = ExportTarget.For(kind, VrStore(vals));
                                t.Ranges = new[] { 3, 6, 12, 24, 168 }; t.RangeNames = new[] { "3 h", "6 h", "12 h", "24 h", "7 d" }; t.Today = today;
                                if (kind == ExportKind.History) t.HistoryHours = 24; else t.StatsHours = 24;
                                using (var dlg = VrDialog(t, o => EpCardBuild(t, o, now, today), new VrRec(), new VrPrinter()))
                                {
                                    dlg.StartPosition = FormStartPosition.Manual; dlg.Location = new Point(-6000, 0);
                                    dlg.Show(); Application.DoEvents();
                                    var shortSize = new Size(Theme.S(900), dlg.MinimumSize.Height);
                                    dlg.Size = shortSize; dlg.FlushPending(); Application.DoEvents();
                                    EfCheckViewport(dlg, k + "short, card range: ");

                                    var period = VrField<ComboBox>(dlg, "period");
                                    period.SelectedIndex = period.Items.Count - 1; dlg.FlushPending(); Application.DoEvents();
                                    var side = VrField<Panel>(dlg, "side");
                                    Ok(side.VerticalScroll.Visible, k + "short height with custom dates scrolls up and down (fixture)");
                                    EfCheckViewport(dlg, k + "custom dates: ");

                                    // reversed dates: the long translated message
                                    var start = VrField<DateField>(dlg, "startPick"); var end = VrField<DateField>(dlg, "endPick");
                                    end.Value = start.Value.AddDays(-5); dlg.FlushPending(); Application.DoEvents();
                                    var err = VrField<Label>(dlg, "periodError");
                                    Ok(err != null && EpShown(err) && err.Text.Length > 40, k + "the reversed-dates message shows (fixture)");
                                    EfCheckViewport(dlg, k + "with the message: ");

                                    // grow, shrink, a narrow (stacked) layout, then a preset
                                    dlg.Size = new Size(Theme.S(1180), Theme.S(760)); Application.DoEvents();
                                    EfCheckViewport(dlg, k + "grown: ");
                                    dlg.Size = new Size(Math.Max(dlg.MinimumSize.Width, Theme.S(560)), dlg.MinimumSize.Height); Application.DoEvents();
                                    EfCheckViewport(dlg, k + "narrow: ");
                                    dlg.Size = shortSize; Application.DoEvents();
                                    period.SelectedIndex = 0; dlg.FlushPending(); Application.DoEvents();
                                    EfCheckViewport(dlg, k + "a preset again: ");
                                    dlg.Close();
                                }
                            });
                        }
            }
            finally
            {
                OverlayForm.Dpi = keepDpi;
                I18n.Init(keepLang);
                System.Threading.Thread.CurrentThread.CurrentCulture = cul; System.Threading.Thread.CurrentThread.CurrentUICulture = ui;
                System.Globalization.CultureInfo.DefaultThreadCurrentCulture = dcul; System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = dui;
                Theme.Apply(new AppSettings());
            }
        }

        /// <summary>Would fail if a long printer name ran under the drop-down arrow, if two names differing only at the end
        /// showed the same text, if a short name or an ampersand were changed, or if the shortened text replaced the printer's
        /// identity, tooltip or accessible text.</summary>
        static void Test_EPfinal_09_PrinterTextBounds()
        {
            Theme.Apply(new AppSettings());
            string prefix = "Finance department shared colour laser printer on the third floor beside the east stairs, queue ";
            var printers = new[] { prefix + "1042", prefix + "1043", "R&D lab" };
            var work = new Rectangle(0, 40, 1280, 680);
            using (var w = new PrintSetup(printers, printers[0], 5, 0, true))
            {
                w.FitTo(work);
                w.PerformLayout();
                var list = w.PrinterList;
                int normal = list.Width;
                Ok((DarkCombo.MiddleFlags & TextFormatFlags.NoPrefix) != 0, "EP9: & is drawn as it is (no mnemonic)");
                foreach (int width in new[] { normal, Theme.S(200) })
                {
                    list.Width = width; Application.DoEvents();
                    string k = "EP9 width " + width + ": ";
                    var box = new Rectangle(0, 0, list.ClientSize.Width, list.ClientSize.Height); // the closed box as Windows may give it, arrow included
                    var area = list.TextArea(box, true);
                    Ok(area.Right <= list.ClientSize.Width - DarkCombo.ArrowWidth && area.Width > 0, k + "the text ends before the arrow: " + area.Right + " of " + (list.ClientSize.Width - DarkCombo.ArrowWidth));
                    var narrowBox = new Rectangle(0, 0, list.ClientSize.Width - DarkCombo.ArrowWidth, list.ClientSize.Height); // Windows already leaving out the arrow
                    Eq(list.TextArea(narrowBox, true).Right, Math.Min(narrowBox.Right - Theme.S(2), list.ClientSize.Width - DarkCombo.ArrowWidth - Theme.S(4)), k + "the arrow is not taken off twice");
                    var shown = printers.Select(p => DarkCombo.FitMiddle(p, list.Font, area.Width)).ToArray();
                    Ok(shown.Take(2).All(s => DarkCombo.Measure(s, list.Font) <= area.Width), k + "the shown text fits: " + string.Join(" / ", shown.Take(2)));
                    Ok(shown[0] != shown[1] && shown[0].EndsWith("1042") && shown[1].EndsWith("1043"), k + "the queue numbers stay visible and distinct: " + shown[0] + " | " + shown[1]);
                    Ok(shown[0].Contains("\u2026") && shown[0].StartsWith("Finance"), k + "shortened in the middle, start kept");
                    Eq("R&D lab", shown[2], k + "a short name with & is shown whole");

                    // drawing the closed box with the production code paints without failing
                    using (var bmp = new Bitmap(Math.Max(1, list.ClientSize.Width), Math.Max(1, list.ClientSize.Height)))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        var args = new DrawItemEventArgs(g, list.Font, box, 0, DrawItemState.ComboBoxEdit);
                        typeof(DarkCombo).GetMethod("OnDrawItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(list, new object[] { args });
                    }
                }
                // each choice keeps its full identity
                for (int i = 0; i < printers.Length; i++)
                {
                    list.SelectedIndex = i; Application.DoEvents();
                    var tip = typeof(PrintSetup).GetField("tip", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(w) as ToolTip;
                    Ok((string)list.SelectedItem == printers[i] && list.AccessibleDescription == printers[i] && tip != null && tip.GetToolTip(list) == printers[i], "EP9: choice " + i + " keeps the full name for the list, tooltip and screen readers");
                    Ok(w.TryAccept() && w.Printer == printers[i], "EP9: choice " + i + " prints to exactly that printer");
                }
                Ok(list.Items.Cast<object>().Select(o => (string)o).SequenceEqual(printers), "EP9: the list's items are the printers' own names");
                w.Close();
            }
        }
    }
}
