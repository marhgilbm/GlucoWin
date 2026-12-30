using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>GLO-01: the Doctor Visit Report's optional glossary lists exactly the terms the generated report prints:
    /// headings, metric labels, legends and captions, units, abbreviations and table columns, on the pages actually planned.
    /// Never a term only implied by a colour, a calculation, a ticked option (a remembered Include data under an unticked
    /// chart, for instance), a name or the generic footer.</summary>
    static partial class Runner
    {
        /// <summary>Readings every 5 minutes from 1 Dec to the fixed now, cycling through very low, low, in range, high and
        /// very high (every band has readings, the comparison period too).</summary>
        static DataStore Qa15GlossStore()
        {
            var vals = new[] { 45, 60, 120, 200, 300 };
            return VfStore(VfEvery5(new DateTime(2026, 11, 20), Qa15Now, t => vals[(t.Hour * 12 + t.Minute / 5) % 5]));
        }

        static ExportOptions Qa15Sections(bool stats, bool compare, bool history, bool agp, params int[] views)
        {
            var o = new ExportOptions { Stats = stats, Compare = compare, History = history, Agp = agp, Glossary = true };
            foreach (int v in views) o.SetView(v, true);
            return o;
        }

        static List<string> Qa15Terms(ExportDoc d) { return d.Gloss == null ? new List<string>() : d.Gloss.Terms.Select(t => t.Name).ToList(); }

        /// <summary>The expected names, independently listed for each case (English keys, shown in the report's language).</summary>
        static string Qa15Expect(bool mmol, params string[] keys)
        {
            var names = keys.Select(k => k == "unit" ? (mmol ? "mmol/L" : "mg/dL") : I18n.T(k)).ToList();
            CultureInfo ci;
            try { ci = CultureInfo.GetCultureInfo(I18n.Lang); } catch (CultureNotFoundException) { ci = CultureInfo.InvariantCulture; }
            return string.Join(" | ", names.Distinct().OrderBy(n => n, StringComparer.Create(ci, false)));
        }

        const string QgTr = "Target range", QgTir = "Time in range (TIR)", QgLh = "Low and high", QgVlh = "Very low and very high", QgAb = "Above and below range",
            QgAvg = "Average glucose", QgGmi = "Glucose management indicator (GMI)", QgCv = "Variability (CV)", QgSd = "Standard deviation (SD)", QgCov = "Data coverage",
            QgPp = "Percentage points (pp)", QgAgp = "Glucose profile (AGP)", QgMed = "Median", QgPct = "Percentiles", QgEp = "Low or high episode", QgRd = "Readings",
            QgDr = "Daily range", QgDi = "Distribution";

        /// <summary>Would fail if any section, chart (alone, without and with its table), the AGP table, the comparison or raw
        /// readings were missing a term it prints, or if a term it does not print were listed: CGM (only in the generic
        /// footer), the unused unit, GMI or AGP without them, a chart's table terms without its table, a deselected chart's
        /// remembered Include data, or the comparison's terms without the comparison.</summary>
        static void Test_QA15_Gloss01_Cases()
        {
            var snap = I18nTestState.Capture();
            try
            {
                I18n.Init("en");
                Theme.Apply(new AppSettings());
                V21010At(TimeZoneInfo.Utc, Qa15Now, now =>
                {
                    var today = Qa15Now.Date;
                    var st = Qa15GlossStore();
                    var s = V21010Settings(false);
                    var f = VfForm(s);
                    Func<ExportOptions, ExportDoc> build = o => VfVisit(st, s, o, now, today, new MainForm.CardForExport(f));
                    Action<string, ExportOptions, string> check = (name, o, expected) =>
                    {
                        using (var d = build(o))
                        {
                            Ok(d.Error == null, "GLO01 " + name + ": builds (" + d.Error + ")");
                            Eq(expected, string.Join(" | ", Qa15Terms(d)), "GLO01 " + name);
                            Ok(!Qa15Terms(d).Contains(I18n.T("CGM")), "GLO01 " + name + ": no CGM (only in the generic footer)");
                        }
                    };
                    // each optional chart alone: the byline (target and unit) and the term its title names
                    var title = new Dictionary<int, string[]> { { 2, new[] { QgGmi } }, { 6, new[] { QgEp } }, { 7, new[] { QgTir } }, { 8, new[] { QgTir } },
                        { 4, new[] { QgAvg } }, { 9, new[] { QgDr } }, { 10, new[] { QgDi } } };
                    // with its table: what the table's columns name
                    var table = new Dictionary<int, string[]> { { 2, new[] { QgGmi, QgAvg, "unit", QgCov } }, { 6, new[] { QgEp, QgAb } },
                        { 7, new[] { QgLh, QgTir, QgRd, QgCov } }, { 8, new[] { QgLh, QgTir, QgAvg, "unit", QgRd, QgCov } }, { 4, new[] { QgAvg, "unit", QgRd } },
                        { 9, new[] { QgDr, QgAvg, "unit", QgRd } }, { 10, new[] { QgDi, "unit", QgRd } } };
                    foreach (int v in ExportOptions.VisitViews)
                    {
                        check(MainForm.DayViewName(v) + " alone", Qa15Sections(false, false, false, false, v), Qa15Expect(false, new[] { QgTr, "unit" }.Concat(title[v]).ToArray()));
                        var o = Qa15Sections(false, false, false, false, v); o.SetData(v, true);
                        check(MainForm.DayViewName(v) + " with its table", o, Qa15Expect(false, new[] { QgTr, "unit" }.Concat(title[v]).Concat(table[v]).ToArray()));
                    }
                    check("statistics with the comparison", Qa15Sections(true, true, false, false),
                        Qa15Expect(false, QgTr, "unit", QgTir, QgAvg, QgGmi, QgCv, QgSd, QgCov, QgRd, QgLh, QgVlh, QgAb, QgPp));
                    check("statistics without the comparison", Qa15Sections(true, false, false, false),
                        Qa15Expect(false, QgTr, "unit", QgTir, QgAvg, QgGmi, QgCv, QgSd, QgCov, QgRd, QgLh, QgVlh));
                    check("history alone", Qa15Sections(false, false, true, false), Qa15Expect(false, QgTr, "unit", QgAvg, QgRd));
                    check("AGP alone", Qa15Sections(false, false, false, true), Qa15Expect(false, QgTr, "unit", QgAgp, QgMed, QgPct, QgRd));
                    var agpData = Qa15Sections(false, false, false, true); agpData.AgpData = true;
                    check("AGP with its table", agpData, Qa15Expect(false, QgTr, "unit", QgAgp, QgMed, QgPct, QgRd));
                    var mixed = Qa15Sections(false, false, true, false, 6, 9); mixed.SetData(9, true); mixed.Raw = true;
                    check("mixed: history, lows and highs, daily range with its table, raw readings", mixed, Qa15Expect(false, QgTr, "unit", QgAvg, QgRd, QgEp, QgDr));
                    // a remembered Include data under a chart ticked off
                    var remembered = Qa15Sections(false, false, false, false, 9); remembered.SetView(6, true); remembered.SetData(6, true); remembered.SetView(6, false);
                    remembered.AgpData = true;
                    check("remembered Include data under unticked charts and AGP", remembered, Qa15Expect(false, QgTr, "unit", QgDr));

                    // no data: only what the pages still print
                    var old = VfStore(VfEvery5(new DateTime(2026, 9, 1), new DateTime(2026, 9, 3), t => 120));
                    using (var d = VfVisit(old, s, Qa15Sections(false, false, false, false, 2, 9), now, today, new MainForm.CardForExport(f)))
                        Eq(Qa15Expect(false, QgTr, "unit", QgGmi, QgDr), string.Join(" | ", Qa15Terms(d)), "GLO01 no data: the charts' titles and the byline only");
                    // no readings now, some before: the comparison's rows still print (no pp: no change can be worked out)
                    var before = VfStore(VfEvery5(new DateTime(2026, 11, 28), new DateTime(2026, 12, 12), t => 120));
                    using (var d = VfVisit(before, s, Qa15Sections(true, true, false, false), now, today, new MainForm.CardForExport(f)))
                        Eq(Qa15Expect(false, QgTr, "unit", QgAvg, QgTir, QgAb, QgCov), string.Join(" | ", Qa15Terms(d)), "GLO01 no current readings: the comparison's terms only");
                    // an invalid target: the byline says so (no unit there), the chart page says so
                    var bad = V21010Settings(false); bad.TargetMin = 180; bad.TargetMax = 70;
                    using (var d = VfVisit(st, bad, Qa15Sections(false, false, false, false, 7), now, today, new MainForm.CardForExport(VfForm(bad))))
                        Eq(Qa15Expect(false, QgTr, QgTir), string.Join(" | ", Qa15Terms(d)), "GLO01 invalid target: the target range and the chart's title, no unit");

                    // the glossary alone is still refused, and an empty glossary has no page
                    using (var d = build(Qa15Sections(false, false, false, false)))
                        Ok(d.Error != null && d.Count == 0, "GLO01 the glossary alone is refused");
                    Eq(0, new GlossaryLayout(new List<ExportGlossary.Term>(), new PageGeo(false), 200).Count, "GLO01 no terms: no glossary page");
                    // glossary pages carry no name, dates or target
                    using (var d = build(Qa15Sections(true, true, true, true, 2, 6, 7, 8, 4, 9, 10)))
                    {
                        var gl = d.Pages.Where(p => p.Kind == "glossary").ToList();
                        Ok(gl.Count >= 1 && d.BodyTop(true) < d.BodyTop(false), "GLO01 glossary pages without the byline");
                        foreach (var term in d.Gloss.Terms)
                            Ok(!term.Text.Contains("2026") && !term.Text.Contains("{"), "GLO01 no dates or placeholders: " + term.Name);
                    }
                });
            }
            finally { I18nTestState.Restore(snap); Theme.Apply(new AppSettings()); }
        }

        /// <summary>Would fail if a mmol/L report in another language listed mg/dL, missed mmol/L, or were not in that
        /// language's alphabetical order, or if a new term were untranslated in any of the 13 languages.</summary>
        static void Test_QA15_Gloss02_LocalizedMmol()
        {
            var snap = I18nTestState.Capture();
            try
            {
                foreach (var lang in new[] { "de", "es", "ja" })
                {
                    I18n.Init(lang);
                    Theme.Apply(new AppSettings());
                    V21010At(TimeZoneInfo.Utc, Qa15Now, now =>
                    {
                        var s = V21010Settings(true);
                        var o = Qa15Sections(true, true, false, true, 10); o.SetData(10, true);
                        using (var d = VfVisit(Qa15GlossStore(), s, o, now, Qa15Now.Date, new MainForm.CardForExport(VfForm(s))))
                            Eq(Qa15Expect(true, QgTr, "unit", QgTir, QgAvg, QgGmi, QgCv, QgSd, QgCov, QgRd, QgLh, QgVlh, QgAb, QgPp, QgAgp, QgMed, QgPct, QgDi),
                                string.Join(" | ", Qa15Terms(d)), "GLO02 " + lang + " mmol/L: the report's unit only, in " + lang + " order");
                    });
                }
                // the new terms, in every language
                var keys = System.IO.File.ReadAllLines(System.IO.Path.Combine("lang", "keys.txt"));
                foreach (var en in new[] { QgLh, QgMed, QgPct, QgDr, QgDi, ExportGlossary.LowHighText, ExportGlossary.MedianText, ExportGlossary.PercentilesText,
                    ExportGlossary.DailyRangeText, ExportGlossary.DistributionText })
                {
                    var line = keys.FirstOrDefault(l => l.EndsWith("|" + en, StringComparison.Ordinal));
                    Ok(line != null, "GLO02 key for " + en);
                    if (line == null) continue;
                    string id = line.Substring(0, line.IndexOf('|'));
                    foreach (var lang in I18n.Languages.Select(l => l[0]).Where(l => l != "en"))
                    {
                        var tr = System.IO.File.ReadAllLines(System.IO.Path.Combine("lang", lang + ".txt")).FirstOrDefault(l => l.StartsWith(id + "|", StringComparison.Ordinal));
                        // names may be spelled as in English (Median, Distribution); the explanations are always translated
                        Ok(tr != null && tr.Length > id.Length + 1 && (en.Length < 30 || tr.Substring(id.Length + 1) != en), "GLO02 " + lang + " translates " + en);
                    }
                }
            }
            finally { I18nTestState.Restore(snap); Theme.Apply(new AppSettings()); }
        }

        /// <summary>Would fail if the preview kept a term after the last section printing it was taken away, or did not add
        /// it when a section printing it was added.</summary>
        static void Test_QA15_Gloss03_PreviewRevision()
        {
            var snap = I18nTestState.Capture();
            try
            {
                I18n.Init("en");
                Theme.Apply(new AppSettings());
                V21010At(TimeZoneInfo.Utc, Qa15Now, now =>
                {
                    var st = Qa15GlossStore();
                    var s = V21010Settings(false);
                    var f = VfForm(s);
                    var tg = ExportTarget.For(ExportKind.Visit, st);
                    using (var dlg = new ExportDialog(tg, o => VfVisit(st, s, o, now, Qa15Now.Date, new MainForm.CardForExport(f)), () => tg))
                    {
                        dlg.FlushPending();
                        var boxes = new List<CheckBox>(); var stack = new Stack<Control>(); stack.Push(dlg);
                        while (stack.Count > 0) { var c = stack.Pop(); var cb = c as CheckBox; if (cb != null) boxes.Add(cb); foreach (Control k in c.Controls) stack.Push(k); }
                        Func<string, CheckBox> box = t => boxes.First(b => b.Text == t);
                        Func<List<string>> terms = () => Qa15Terms((ExportDoc)typeof(ExportDialog).GetField("doc", VfAll).GetValue(dlg));
                        foreach (var t in new[] { I18n.T("Statistics summary"), I18n.T("History graph"), I18n.T("Daily patterns (AGP)") }) box(t).Checked = false;
                        box(I18n.T("Glossary of terms")).Checked = true;
                        box(MainForm.DayViewName(2)).Checked = true;
                        box(MainForm.DayViewName(6)).Checked = true;
                        dlg.FlushPending();
                        Ok(terms().Contains(I18n.T(QgGmi)) && terms().Contains(I18n.T(QgEp)), "GLO03: GMI by day and lows and highs: both terms");
                        box(MainForm.DayViewName(2)).Checked = false; dlg.FlushPending();
                        Ok(!terms().Contains(I18n.T(QgGmi)) && terms().Contains(I18n.T(QgEp)), "GLO03: GMI by day removed: GMI goes, the episode stays");
                        box(MainForm.DayViewName(6)).Checked = false; box(MainForm.DayViewName(9)).Checked = true; dlg.FlushPending();
                        Ok(!terms().Contains(I18n.T(QgEp)) && terms().Contains(I18n.T(QgDr)), "GLO03: lows and highs swapped for daily range: the terms follow");
                    }
                });
            }
            finally { I18nTestState.Restore(snap); Theme.Apply(new AppSettings()); }
        }
    }
}
