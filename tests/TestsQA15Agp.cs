using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>AGP-01: the Doctor Visit Report's Daily patterns (AGP) section can add its own data table, like the seven
    /// optional charts: an indented Include data box under AGP, unticked at first, only with AGP ticked, the table right after
    /// the AGP chart and built from the report's own AGP (never the Reports card's).</summary>
    static partial class Runner
    {
        static readonly DateTime Qa15Now = new DateTime(2026, 12, 26, 12, 0, 0);

        /// <summary>Readings every 5 minutes at 120 mg/dL from 12 Dec 00:00 to the fixed now, except 02:00 to 06:00 (none, but
        /// two readings at 03:30 on 20 Dec, too few for percentiles), and 400 mg/dL readings from now to 12:30 (at and after
        /// the period's end, never counted). Each half hour of the AGP also uses the half hours before and after it.</summary>
        static DataStore Qa15AgpStore()
        {
            var v = VfEvery5(new DateTime(2026, 12, 12), Qa15Now, t => 120)
                .Where(x => { var l = Gl.Local(x.Time); return l.Hour < 2 || l.Hour >= 6; }).ToList();
            v.Add(VfAt(new DateTime(2026, 12, 20, 3, 30, 0), 120));
            v.Add(VfAt(new DateTime(2026, 12, 20, 3, 35, 0), 120));
            v.AddRange(VfEvery5(Qa15Now, Qa15Now.AddMinutes(30), t => 400));
            return VfStore(v);
        }

        static ExportOptions Qa15AgpOnly(bool data)
        {
            var o = new ExportOptions { Stats = false, Compare = false, History = false, Agp = true };
            o.AgpData = data;
            return o;
        }

        static string Qa15Kinds(ExportDoc d) { return string.Join(",", d.Pages.Select(p => p.Kind)); }

        /// <summary>Would fail if AGP's table were on at first, AGP itself off at first, a copy lost the choice, or the remembered
        /// choice alone (AGP unticked) counted as a section or asked for a table.</summary>
        static void Test_QA15_Agp01_Defaults()
        {
            var o = new ExportOptions();
            Ok(o.Agp && !o.AgpData && !o.AgpTableOn, "AGP01: AGP ticked, its Include data unticked, no table by default");
            o.AgpData = true;
            Ok(o.AgpTableOn && o.Clone().AgpData, "AGP01: ticked: the table is asked for, and a copy keeps it");
            var only = new ExportOptions { Stats = false, History = false, Agp = false };
            only.AgpData = true;
            Ok(!only.AgpTableOn && !only.AnySection, "AGP01: remembered under an unticked AGP: no table and no section");
        }

        /// <summary>Would fail if the table were missing, placed anywhere but right after the AGP chart, built from anything
        /// but the report's AGP, invented zeros or rows for empty half hours, counted readings at or after the period's end,
        /// ignored the unit, broke the row order across pages, changed when a later reading arrived, or appeared with AGP
        /// unticked or with only another chart's Include data.</summary>
        static void Test_QA15_Agp02_TablePages()
        {
            Theme.Apply(new AppSettings());
            V21010At(TimeZoneInfo.Utc, Qa15Now, now =>
            {
                var today = Qa15Now.Date;
                var st = Qa15AgpStore();
                var s = V21010Settings(false);
                var f = VfForm(s);
                using (var d = VfVisit(st, s, Qa15AgpOnly(false), now, today, null))
                    Eq("agp", Qa15Kinds(d), "AGP02: Include data unticked: the AGP chart only");

                var o = Qa15AgpOnly(true);
                o.SetView(9, true); o.SetData(9, true);
                using (var d = VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)))
                {
                    var kinds = d.Pages.Select(p => p.Kind).ToList();
                    int first = kinds.IndexOf("agptable"), n = kinds.Count(k => k == "agptable");
                    Ok(first == 1 && kinds[0] == "agp", "AGP02: the table comes right after the AGP chart (" + Qa15Kinds(d) + ")");
                    Ok(n >= 1 && kinds.Skip(first).Take(n).All(k => k == "agptable") && kinds[first + n] == "report",
                        "AGP02: its pages are together, before the other charts (" + Qa15Kinds(d) + ")");
                    var pages = d.Pages.Where(p => p.Kind == "agptable").ToList();
                    Ok(pages.Select(p => p.Part).SequenceEqual(Enumerable.Range(0, n)) && pages.All(p => p.Parts == n),
                        "AGP02: continuation pages in order, each knowing the count");
                    Eq(I18n.T("{0}: data", I18n.T("Daily patterns (AGP)")), pages[0].Title, "AGP02: titled like the charts' tables");
                    Ok(d.AgpGrid != null && n == (d.AgpTable.Count - 1 + d.AgpGrid.RowsPerPage - 1) / d.AgpGrid.RowsPerPage,
                        "AGP02: every row is on a page, none twice");
                    Ok(kinds.Contains("table"), "AGP02: the other chart's own table stays");

                    var t = d.AgpTable;
                    Eq(string.Join("|", I18n.Tc("clock", "Time"), "5 % (mg/dL)", "25 % (mg/dL)", I18n.T("Median") + " (mg/dL)", "75 % (mg/dL)", "95 % (mg/dL)",
                        I18n.T("Days"), I18n.T("Readings"), I18n.T("Note")), string.Join("|", t[0]),
                        "AGP02: the Reports card's AGP columns");
                    var rows = t.Skip(1).ToList();
                    Eq(45, rows.Count, "AGP02: a row for every half hour with readings in its window, none for 02:30, 04:30 and 05:00");
                    Ok(!rows.Any(r => r[0] == "02:30" || r[0] == "04:30" || r[0] == "05:00"), "AGP02: no row, never zeros, where there is nothing");
                    Ok(rows.Select(r => r[0]).SequenceEqual(rows.Select(r => r[0]).OrderBy(x => x, StringComparer.Ordinal)), "AGP02: in time order");
                    foreach (var few in new[] { "03:00", "03:30", "04:00" })
                        Eq("|||||1|2|" + I18n.T("Insufficient Data"), string.Join("|", rows.First(r => r[0] == few).Skip(1)), "AGP02: " + few + ": too few readings: blank percentiles, never zeros");
                    Eq("120|120|120|120|120|14|240|", string.Join("|", rows.First(r => r[0] == "12:00").Skip(1)), "AGP02: 12:00 (11:30 to 13:00): none of the 400s at or after the period's end");
                    Eq("120|120|120|120|120|13|234|", string.Join("|", rows.First(r => r[0] == "12:30").Skip(1)), "AGP02: 12:30 (12:00 to 13:30): 13 days, today's cut at the end");
                    Eq("120|120|120|120|120|14|252|", string.Join("|", rows.First(r => r[0] == "11:00").Skip(1)), "AGP02: 11:00: the period's 14 days");
                    for (int b = 0; b < Calc.AgpResult.Bins; b++)
                    {
                        string time = (b / 2).ToString("00") + ":" + (b % 2 * 30).ToString("00");
                        var row = rows.FirstOrDefault(r => r[0] == time);
                        Ok((row != null) == (d.Agp.N[b] > 0) && (row == null || row[7] == d.Agp.N[b].ToString(CultureInfo.InvariantCulture)),
                            "AGP02: " + time + " from the report's own AGP");
                    }

                    string before = string.Join("\n", t.Select(r => string.Join("|", r)));
                    st.Add(new List<GlucoseValue> { VfAt(new DateTime(2026, 12, 26, 11, 50, 0), 390), VfAt(new DateTime(2026, 12, 26, 11, 55, 0), 390) });
                    d.Plan();
                    Eq(before, string.Join("\n", d.AgpTable.Select(r => string.Join("|", r))), "AGP02: a later reading changes nothing in this revision");
                }

                var off = Qa15AgpOnly(true); off.Agp = false; off.Stats = true;
                using (var d = VfVisit(st, s, off, now, today, null))
                    Ok(!d.Pages.Any(p => p.Kind == "agp" || p.Kind == "agptable") && d.AgpTable == null, "AGP02: AGP unticked: no table, whatever is remembered");
                var other = Qa15AgpOnly(false); other.SetView(9, true); other.SetData(9, true);
                using (var d = VfVisit(st, s, other, now, today, new MainForm.CardForExport(f)))
                    Ok(!d.Pages.Any(p => p.Kind == "agptable") && d.Pages.Any(p => p.Kind == "table"), "AGP02: another chart's Include data does not add AGP's table");
                var raw = Qa15AgpOnly(false); raw.Raw = true;
                using (var d = VfVisit(st, s, raw, now, today, null))
                    Ok(!d.Pages.Any(p => p.Kind == "agptable"), "AGP02: Raw readings does not add AGP's table");

                var sm = V21010Settings(true);
                using (var d = VfVisit(st, sm, Qa15AgpOnly(true), now, today, null))
                {
                    Eq("5 % (mmol/L)", d.AgpTable[0][1], "AGP02: mmol/L heading");
                    Eq("6.7|6.7|6.7|6.7|6.7", string.Join("|", d.AgpTable.First(r => r[0] == "11:00").Skip(1).Take(5)), "AGP02: mmol/L values");
                }
            });
        }

        /// <summary>Would fail if the Include data box were missing, not right under AGP and indented like the charts' boxes,
        /// ticked at first, usable with AGP unticked, forgotten when AGP is unticked and ticked again, able to add a table on
        /// its own, did not refresh the preview at once, or carried over to a new dialog.</summary>
        static void Test_QA15_Agp03_Dialog()
        {
            V21010At(TimeZoneInfo.Utc, Qa15Now, now =>
            {
                var today = Qa15Now.Date;
                var st = Qa15AgpStore();
                var s = V21010Settings(false);
                var f = VfForm(s);
                var tg = ExportTarget.For(ExportKind.Visit, st);
                Theme.Apply(new AppSettings());
                for (int round = 0; round < 2; round++)
                    using (var dlg = new ExportDialog(tg, o => VfVisit(st, s, o, now, today, new MainForm.CardForExport(f)), () => tg))
                    {
                        dlg.FlushPending();
                        var boxes = new List<CheckBox>(); var stack = new Stack<Control>(); stack.Push(dlg);
                        while (stack.Count > 0) { var c = stack.Pop(); var cb = c as CheckBox; if (cb != null) boxes.Add(cb); foreach (Control k in c.Controls) stack.Push(k); }
                        var agp = boxes.First(b => b.Text == I18n.T("Daily patterns (AGP)"));
                        var data = boxes.FirstOrDefault(b => b.AccessibleName == I18n.T("Daily patterns (AGP)") + ": " + I18n.T("Include data"));
                        Ok(data != null, "AGP03: Include data under AGP");
                        if (data == null) return;
                        var flow = agp.Parent;
                        Ok(data.Parent == flow && flow.Controls.GetChildIndex(data) == flow.Controls.GetChildIndex(agp) + 1, "AGP03: right under AGP");
                        var chartData = boxes.First(b => b.AccessibleName == MainForm.DayViewName(2) + ": " + I18n.T("Include data"));
                        Ok(data.Text == chartData.Text && data.Margin == chartData.Margin && data.Font.Equals(chartData.Font) && data.ForeColor == chartData.ForeColor,
                            "AGP03: the same label, indent and style as the charts' boxes");
                        Ok(data.TabIndex == flow.Controls.GetChildIndex(data) || data.TabStop, "AGP03: reachable by keyboard");
                        Ok(agp.Checked && !data.Checked && data.Enabled, "AGP03: round " + round + ": AGP ticked, its table unticked (new dialog starts afresh)");
                        Func<ExportDoc> doc = () => (ExportDoc)typeof(ExportDialog).GetField("doc", VfAll).GetValue(dlg);
                        Ok(!doc().Pages.Any(p => p.Kind == "agptable"), "AGP03: no table at first");
                        if (round == 1) continue;
                        data.Checked = true; dlg.FlushPending();
                        Ok(doc().Pages.Any(p => p.Kind == "agptable"), "AGP03: ticked: the preview has the table");
                        agp.Checked = false; dlg.FlushPending();
                        Ok(!data.Enabled && data.Checked, "AGP03: AGP unticked: disabled, the tick remembered");
                        Ok(!doc().Pages.Any(p => p.Kind == "agp" || p.Kind == "agptable"), "AGP03: AGP unticked: neither page");
                        agp.Checked = true; dlg.FlushPending();
                        Ok(data.Enabled && data.Checked && doc().Pages.Any(p => p.Kind == "agptable"), "AGP03: AGP ticked again: the table is back");
                    }
            });
        }
    }
}
