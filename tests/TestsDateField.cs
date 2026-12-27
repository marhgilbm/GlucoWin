// Date pickers follow the theme everywhere: the print preview's dates use the same themed calendar as the Reports card
// (DateField + DayCalendar), never Windows' DateTimePicker, and the calendar can be used from the keyboard.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        static IEnumerable<Control> DfAll(Control c)
        {
            foreach (Control k in c.Controls) { yield return k; foreach (var x in DfAll(k)) yield return x; }
        }

        static void DfKey(Control c, Keys k)
        {
            c.GetType().GetMethod("OnKeyDown", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { new KeyEventArgs(k) });
        }

        /// <summary>Would fail if a date in the print preview (Doctor Visit Report custom dates, a Reports card's custom dates
        /// or its one day) were Windows' DateTimePicker, which ignores the theme, instead of the themed DateField.</summary>
        static void Test_DateField_PreviewUsesThemedDates()
        {
            foreach (var themeName in new[] { "Oscuro", "Claro" })
            {
                var s = new AppSettings(); Theme.LoadPreset(s, Array.IndexOf(Theme.PresetNames, themeName)); Theme.Apply(s);
                var st = VrStore(VrSeries(DateTime.Today.AddDays(-20), DateTime.Today, x => 120));
                var vt = ExportTarget.For(ExportKind.Visit, st);
                var tr = ExportTarget.For(ExportKind.Report, st); tr.ReportView = 9; tr.ReportStart = DateTime.Today.AddDays(-9); tr.ReportEnd = DateTime.Today;
                var t0 = ExportTarget.For(ExportKind.Report, st); t0.ReportView = 0; t0.ReportStart = t0.ReportEnd = DateTime.Today.AddDays(-1);
                foreach (var t in new[] { vt, tr, t0 })
                    using (var dlg = VrDialog(t, o => null, new VrRec(), new VrPrinter()))
                    {
                        var all = DfAll(dlg).ToList();
                        Ok(!all.OfType<DateTimePicker>().Any(), "DF: " + themeName + " " + t.Kind + " view " + t.ReportView + ": no Windows date picker");
                        Ok(all.OfType<DateField>().Any(), "DF: " + themeName + " " + t.Kind + " view " + t.ReportView + ": themed date fields");
                    }
            }
        }

        /// <summary>Would fail if the date field did not keep its value inside its limits, did not report a change, opened a
        /// calendar not drawn in the theme's colours, or if the calendar could not be moved and picked from the keyboard
        /// (arrows by day and week, Page Up/Down by month, Enter to pick, never past its limits).</summary>
        static void Test_DateField_CalendarAndKeys()
        {
            Theme.Apply(new AppSettings());
            var today = DateTime.Today;
            var f = new DateField("Start date", today.AddDays(-3)) { MinDate = today.AddDays(-40), MaxDate = today };
            int changes = 0; f.ValueChanged += delegate { changes++; };
            f.Value = today.AddDays(5);
            Ok(f.Value == today && changes == 1, "DF: a future day is held at the latest allowed day");
            f.Value = today.AddDays(-400);
            Ok(f.Value == today.AddDays(-40) && changes == 2, "DF: an early day is held at the earliest allowed day");
            f.Value = today.AddDays(-40);
            Eq(2, changes, "DF: the same day again is no change");
            Ok(f.AccessibleName.StartsWith("Start date") && f.TabStop, "DF: named and reachable with Tab");

            // the calendar it opens: themed, keyboard-driven
            var cal = new DayCalendar(today.AddDays(-40), today, today.AddDays(-10), new DateTime[0]);
            Ok(cal.BackColor.ToArgb() == System.Drawing.Color.FromArgb(255, Theme.Card).ToArgb(), "DF: the calendar uses the theme's card colour");
            DateTime picked = DateTime.MinValue; cal.Picked += d => picked = d;
            DfKey(cal, Keys.Left); DfKey(cal, Keys.Enter);
            Eq(today.AddDays(-11), picked, "DF: Left then Enter picks the day before");
            DfKey(cal, Keys.Down); DfKey(cal, Keys.Return);
            Eq(today.AddDays(-4), picked, "DF: Down moves a week");
            DfKey(cal, Keys.Down); DfKey(cal, Keys.Down); DfKey(cal, Keys.Space);
            Eq(today, picked, "DF: never past the latest allowed day");
            DfKey(cal, Keys.PageUp); DfKey(cal, Keys.Enter);
            Eq(today.AddMonths(-1) < today.AddDays(-40) ? today.AddDays(-40) : today.AddMonths(-1), picked, "DF: Page Up moves a month, within the limits");
            for (int i = 0; i < 5; i++) DfKey(cal, Keys.PageUp);
            DfKey(cal, Keys.Enter);
            Eq(today.AddDays(-40), picked, "DF: never before the earliest allowed day");
            Ok(cal.TabStop, "DF: the calendar takes the keyboard focus");
        }
    }
}
