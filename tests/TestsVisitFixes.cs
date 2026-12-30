using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>v2.10.10 VR-01..VR-05 (Codex review of 76e79e5): behaviour of the production builder, page model, history
    /// warning, print-preview dialog and printer boundary. Synthetic data only, in the runner's own temporary data folder.</summary>
    static partial class Runner
    {
        static readonly CultureInfo VrCi = CultureInfo.GetCultureInfo("en-CA");

        static TimeZoneInfo VrZone()
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("Mountain Standard Time"); } catch { return TimeZoneInfo.Utc; }
        }

        /// <summary>Readings every 5 minutes in [a, b) with the value f(time); the same list is returned for independent checks.</summary>
        static List<GlucoseValue> VrSeries(DateTime a, DateTime b, Func<long, int> f)
        {
            var l = new List<GlucoseValue>();
            for (long t = Gl.FromDate(a); t < Gl.FromDate(b); t += 300000) l.Add(new GlucoseValue(t, f(t)));
            return l;
        }

        static DataStore VrStore(List<GlucoseValue> vals, string file = "history.csv")
        {
            var st = new DataStore { NoRetention = true, FileName = file };
            st.Add(vals.Select(v => new GlucoseValue(v.Time, v.Mgdl)).ToList());
            return st;
        }

        /// <summary>The production Doctor Visit Report builder (what MainForm.BuildExport runs), with a fixed clock and zone.</summary>
        static ExportDoc VrVisit(ExportTarget t, ExportOptions o, long now, DateTime today, ExportWarning warn = null)
        {
            string name = t.Multi ? (o.HideName ? "" : t.PersonName ?? "") : (o.Name ?? "").Trim();
            return ExportBuild.Visit(t, VrSettings(), o, today, now, Gl.Local(now), VrCi, Gl.Zone ?? TimeZoneInfo.Local, name, warn);
        }

        static AppSettings VrSettings()
        {
            var s = new AppSettings();
            s.TargetMin = 70; s.TargetMax = 180; s.UseMmol = false;
            return s;
        }

        static bool VrSameAgp(Calc.AgpResult a, Calc.AgpResult b)
        {
            for (int i = 0; i < Calc.AgpResult.Bins; i++)
            {
                if (a.N[i] != b.N[i] || a.Days[i] != b.Days[i] || a.Windows[i] != b.Windows[i]) return false;
                for (int k = 0; k < 5; k++)
                {
                    double x = a.P[i, k], y = b.P[i, k];
                    if (!(double.IsNaN(x) && double.IsNaN(y)) && x != y) return false;
                }
            }
            return true;
        }

        static string VrStats(Stats s)
        {
            if (s == null) return "null";
            return string.Join("|", typeof(Stats).GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name)
                .Select(f => { var v = f.GetValue(s); var arr = v as int[]; return f.Name + "=" + (arr != null ? string.Join(",", arr) : Convert.ToString(v, CultureInfo.InvariantCulture)); }));
        }

        // ================================================================== VR-01

        /// <summary>Would fail if the AGP of a period that ends now (mid-day) took readings at or after now (the old code passed
        /// the following midnight), if a completed custom period dropped its last reading or took the next midnight's, or if
        /// readings outside the period could change the AGP, the summary or the raw readings.</summary>
        static void Test_VRfix_01_AgpCutoff()
        {
            var zone = VrZone();
            var localNow = new DateTime(2026, 12, 26, 12, 10, 0);
            V21010At(zone, localNow, now =>
            {
                var today = localNow.Date;
                long cut = now;
                Func<long, int> f = t =>
                {
                    if (t == cut - 300000) return 300;      // just before the cutoff (12:05 today): belongs
                    if (t == cut) return 390;               // exactly at the cutoff: the period is [From, now)
                    if (t > cut) return 400;                // after the cutoff (today's afternoon, tomorrow)
                    return 90 + (int)((t / 300000) % 70);
                };
                var all = VrSeries(new DateTime(2026, 11, 20), new DateTime(2026, 12, 28), f);
                var st = VrStore(all);
                var t0 = ExportTarget.For(ExportKind.Visit, st);
                var o = new ExportOptions { Agp = true, Raw = true };
                var d = VrVisit(t0, o, now, today);
                Ok(d.Error == null && d.Period != null, "VR-01: the 14-day report builds");
                Eq(cut, d.Period.To, "VR-01: today's period ends now");
                long from = Gl.FromDate(new DateTime(2026, 12, 13));
                Eq(from, d.Period.From, "VR-01: the period starts at 13 Dec, local midnight");

                // an independently bounded fixture: the generated list, cut by hand at [13 Dec 00:00, now)
                var inside = all.Where(v => v.Time >= from && v.Time < cut).ToList();
                var expected = Calc.Agp(inside, from, cut);
                Ok(VrSameAgp(expected, d.Agp), "VR-01: the AGP bins match the bounded fixture (no reading at or after now)");
                Ok(d.Agp.N[24] > 0 && !double.IsNaN(d.Agp.P[24, 2]), "VR-01: the 12:00 half hour is filled (enough days)");
                // the fixture is sensitive: the old bound (the next midnight) gives a different AGP
                long midnight = Gl.FromDate(today.AddDays(1));
                var old = Calc.Agp(all.Where(v => v.Time >= from && v.Time < midnight).ToList(), from, midnight);
                Ok(!VrSameAgp(old, d.Agp), "VR-01: the old next-midnight bound would differ (the fixture catches it)");
                Ok(old.N[26] > d.Agp.N[26], "VR-01: today's afternoon would have entered the 13:00 half hour");

                // raw readings: the period's own instants, the 12:05 reading last, nothing at or after now
                Eq(inside.Count, d.RawRows.Count, "VR-01: raw readings = the period's readings");
                Ok(d.RawRows.All(v => v.Time >= from && v.Time < cut), "VR-01: raw readings inside [From, now)");
                Eq(300, d.RawRows.Last().Mgdl, "VR-01: the last raw reading is 12:05 (just before the cutoff)");
                Ok(!d.RawRows.Any(v => v.Mgdl == 390 || v.Mgdl == 400), "VR-01: no raw reading at or after the cutoff");
                Eq(inside.Count, d.Cur.Count, "VR-01: the summary counts the period's readings only");

                // excluded values cannot change the graph, the summary or the raw readings
                var changed = all.Select(v => new GlucoseValue(v.Time, v.Time >= cut ? 41 : v.Mgdl)).ToList();
                var d2 = VrVisit(ExportTarget.For(ExportKind.Visit, VrStore(changed)), o, now, today);
                Ok(VrSameAgp(d.Agp, d2.Agp), "VR-01: values after the cutoff do not change the AGP");
                Eq(VrStats(d.Cur), VrStats(d2.Cur), "VR-01: values after the cutoff do not change the summary");
                Ok(d.RawRows.Select(v => v.Time + ":" + v.Mgdl).SequenceEqual(d2.RawRows.Select(v => v.Time + ":" + v.Mgdl)), "VR-01: values after the cutoff do not change the raw readings");
                d.Dispose(); d2.Dispose();

                // a completed custom period (10–20 Dec): its last reading (23:55 on 20 Dec) belongs, the next midnight does not
                long end = Gl.FromDate(new DateTime(2026, 12, 21));
                Func<long, int> g = t => t == end - 300000 ? 350 : t == end ? 45 : 90 + (int)((t / 300000) % 70);
                var all2 = VrSeries(new DateTime(2026, 11, 20), new DateTime(2026, 12, 26), g);
                var oc = new ExportOptions { PeriodDays = 0, CustomStart = new DateTime(2026, 12, 10), CustomEnd = new DateTime(2026, 12, 20), Agp = true, Raw = true };
                var dc = VrVisit(ExportTarget.For(ExportKind.Visit, VrStore(all2)), oc, now, today);
                Ok(dc.Error == null, "VR-01: the custom period builds");
                Eq(end, dc.Period.To, "VR-01: a completed period ends at the next midnight (exclusive)");
                long from2 = Gl.FromDate(new DateTime(2026, 12, 10));
                var inside2 = all2.Where(v => v.Time >= from2 && v.Time < end).ToList();
                Ok(VrSameAgp(Calc.Agp(inside2, from2, end), dc.Agp), "VR-01: the custom AGP matches the bounded fixture");
                Ok(!VrSameAgp(Calc.Agp(inside2.Where(v => v.Time != end - 300000).ToList(), from2, end), dc.Agp), "VR-01: the final 23:55 reading is part of the AGP (dropping it would change it)");
                Eq(350, dc.RawRows.Last().Mgdl, "VR-01: the final valid reading (23:55) is the last raw reading");
                Ok(!dc.RawRows.Any(v => v.Time >= end), "VR-01: the next midnight's reading is not a raw reading");
                Eq(inside2.Count, dc.Cur.Count, "VR-01: the custom summary counts exactly the period's readings");
                dc.Dispose();

                // an empty period (no readings at all): no error from the AGP or the raw rows
                var de = VrVisit(ExportTarget.For(ExportKind.Visit, VrStore(new List<GlucoseValue>())), o, now, today);
                Ok(de.Error == null && de.RawRows.Count == 0 && de.Agp.N.All(n => n == 0), "VR-01: an empty period has an empty AGP and no raw rows");
                de.Dispose();
            });
        }

        // ================================================================== dialog test helpers

        sealed class VrPrinter : IPrintHost
        {
            public string Fail;                 // discovery, paper, dialog, submit
            public bool None;                   // no printer installed
            public int First = 0, Last = -1;    // the range the fake dialog returns (Last -1 = all)
            public bool Cancel;
            public readonly List<string> Jobs = new List<string>();
            public readonly List<VrJob> Made = new List<VrJob>();
            public int Asked, Submitted;
            public readonly List<KeyValuePair<int, Bitmap>> Pages = new List<KeyValuePair<int, Bitmap>>();

            public bool AnyPrinter()
            {
                if (Fail == "discovery") throw new System.ComponentModel.Win32Exception(1722);
                return !None;
            }

            public IPrintJob Prepare(bool letter, string jobName)
            {
                Jobs.Add(jobName);
                if (Fail == "paper") throw new System.Drawing.Printing.InvalidPrinterException(new System.Drawing.Printing.PrinterSettings());
                var j = new VrJob { Host = this };
                Made.Add(j);
                return j;
            }
        }

        sealed class VrJob : IPrintJob
        {
            public VrPrinter Host;
            public bool Disposed;
            public bool Ask(IWin32Window owner, int count, int current, out int first, out int last)
            {
                Host.Asked++;
                if (Host.Fail == "dialog") throw new System.ComponentModel.Win32Exception(1801);
                first = Host.First; last = Host.Last < 0 ? count - 1 : Host.Last;
                return !Host.Cancel;
            }
            public void Submit(int first, int last, Func<int, Bitmap> render, Func<bool> cancelled)
            {
                Host.Submitted++;
                for (int i = first; i <= last; i++)
                {
                    Host.Pages.Add(new KeyValuePair<int, Bitmap>(i, render(i)));
                    if (Host.Fail == "submit") throw new System.ComponentModel.Win32Exception(1722);
                }
            }
            public void Dispose() { Disposed = true; }
        }

        sealed class VrRec
        {
            public readonly List<string> Saves = new List<string>();     // the suggested file names Windows' dialog would get
            public readonly List<int> SaveRevs = new List<int>();
            public readonly List<string> SaveNames = new List<string>(); // the name printed by the revision handed over
            public readonly List<string> Said = new List<string>();
        }

        static ExportDialog VrDialog(ExportTarget t, Func<ExportOptions, ExportDoc> build, VrRec rec, VrPrinter pr)
        {
            var dlg = new ExportDialog(t, build, () => t);
            dlg.AskSaveFile = (d, name) => { rec.Saves.Add(name); rec.SaveRevs.Add(d.Revision); rec.SaveNames.Add(d.Data.Name); return null; };
            dlg.Say = (text, warn) => rec.Said.Add(text);
            dlg.Printer = pr;
            return dlg;
        }

        static T VrField<T>(ExportDialog d, string name) where T : class
        {
            return typeof(ExportDialog).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(d) as T;
        }

        static ExportDoc VrDoc(ExportDialog d) { return VrField<ExportDoc>(d, "doc"); }

        static void VrKey(ExportDialog d, Keys k)
        {
            typeof(ExportDialog).GetMethod("OnKeyDown", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(d, new object[] { new KeyEventArgs(Keys.Control | k) });
        }

        /// <summary>Raises the button's Click as a mouse click would (even when it is disabled, to prove the handler's own check).</summary>
        static void VrClick(ExportDialog d, string button)
        {
            var b = VrField<Button>(d, button);
            typeof(Button).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(b, new object[] { EventArgs.Empty });
        }

        /// <summary>All four output paths: Ctrl+S, Ctrl+P, the Save PDF button, the Print button.</summary>
        static void VrAllOutputs(ExportDialog d) { VrKey(d, Keys.S); VrKey(d, Keys.P); VrClick(d, "save"); VrClick(d, "print"); }

        // ================================================================== VR-02

        /// <summary>Would fail if a change of options left the previous revision usable before the 150 ms rebuild (by keys or
        /// buttons), if hiding or clearing a name left the old name for a file name or a print job, if invalid dates, a failed
        /// rebuild or no sections still allowed output, or if a print job's queue title carried the name.</summary>
        static void Test_VRfix_02_PendingRevision()
        {
            Theme.Apply(new AppSettings());
            var zone = VrZone();
            var localNow = new DateTime(2026, 12, 26, 12, 10, 0);
            V21010At(zone, localNow, now =>
            {
                var today = localNow.Date;
                var st = VrStore(VrSeries(new DateTime(2026, 11, 20), localNow, t => 90 + (int)((t / 300000) % 70)));

                // ---- several people: the name comes from the person; hiding it
                var tm = ExportTarget.For(ExportKind.Visit, st); tm.Multi = true; tm.PersonName = "Anna Testperson";
                var rec = new VrRec(); var pr = new VrPrinter { Cancel = true };
                using (var dlg = VrDialog(tm, o => VrVisit(tm, o, now, today), rec, pr))
                {
                    Ok(dlg.Pending && !dlg.CanOutput(), "VR-02: nothing can be output before the first revision is built");
                    VrAllOutputs(dlg);
                    Eq(0, rec.Saves.Count + pr.Jobs.Count, "VR-02: no dialog or job before the first revision");
                    dlg.FlushPending();
                    Ok(dlg.CanOutput(), "VR-02: the built revision can be output");
                    VrKey(dlg, Keys.S);
                    Ok(rec.Saves.Count == 1 && rec.Saves[0].Contains("Anna Testperson") && rec.SaveNames[0] == "Anna Testperson", "VR-02: Ctrl+S offers the current revision (name shown)");
                    VrClick(dlg, "print");
                    Ok(pr.Jobs.Count == 1 && !pr.Jobs[0].Contains("Anna") && pr.Jobs[0].StartsWith("GlucoWin-visit-report", StringComparison.Ordinal), "VR-02: the print queue title has no name");

                    // hide the name and output at once, before any timer tick
                    VrField<CheckBox>(dlg, "hideName").Checked = true;
                    Ok(!dlg.Pending && VrDoc(dlg).Data.Name == "", "VR-02: hiding the name builds the nameless revision at once");
                    VrKey(dlg, Keys.S); VrClick(dlg, "save"); VrKey(dlg, Keys.P); VrClick(dlg, "print");
                    Ok(rec.Saves.Count == 3 && rec.Saves.Skip(1).All(n => !n.Contains("Anna")) && rec.SaveNames.Skip(1).All(n => n == ""), "VR-02: after hiding, both save paths get the nameless revision and file name");
                    Ok(pr.Jobs.Count == 3 && pr.Jobs.All(j => !j.Contains("Anna")), "VR-02: after hiding, both print paths get a nameless job");
                    Ok(rec.SaveRevs.Skip(1).All(r => r == VrDoc(dlg).Revision), "VR-02: only the current revision reaches the save dialog");

                    // any other change: refused until the new revision is built
                    int saves = rec.Saves.Count, jobs = pr.Jobs.Count;
                    VrField<CheckBox>(dlg, "cRaw").Checked = true;
                    Ok(dlg.Pending && !dlg.CanOutput(), "VR-02: a change makes the shown revision unusable at once");
                    Ok(!VrField<Button>(dlg, "save").Enabled && !VrField<Button>(dlg, "print").Enabled, "VR-02: the buttons are disabled while pending");
                    VrAllOutputs(dlg);
                    Ok(rec.Saves.Count == saves && pr.Jobs.Count == jobs, "VR-02: keys and buttons do nothing while pending (no queued action)");
                    dlg.FlushPending();
                    Ok(dlg.CanOutput() && VrDoc(dlg).Options.Raw, "VR-02: after the rebuild the new options are on screen");
                    VrKey(dlg, Keys.S);
                    Ok(rec.Saves.Count == saves + 1 && rec.SaveRevs.Last() == VrDoc(dlg).Revision, "VR-02: the rebuilt revision is the one offered");

                    // showing the name again (not a removal): pending until built
                    VrField<CheckBox>(dlg, "hideName").Checked = false;
                    Ok(dlg.Pending, "VR-02: showing the name waits for the rebuild");
                    saves = rec.Saves.Count; VrAllOutputs(dlg);
                    Eq(saves, rec.Saves.Count, "VR-02: nothing offered while the name change is pending");
                }

                // ---- one person: the typed name; clearing, changing; dates; failures
                var ts = ExportTarget.For(ExportKind.Visit, st);
                rec = new VrRec(); pr = new VrPrinter { Cancel = true };
                bool boom = false;
                using (var dlg = VrDialog(ts, o => { if (boom) throw new IOException("synthetic"); return VrVisit(ts, o, now, today); }, rec, pr))
                {
                    dlg.FlushPending();
                    var nameBox = VrField<TextBox>(dlg, "nameBox");
                    nameBox.Text = "Ben Example";
                    Ok(dlg.Pending, "VR-02: typing a name is pending");
                    VrAllOutputs(dlg);
                    Eq(0, rec.Saves.Count + pr.Jobs.Count, "VR-02: nothing while the typed name is pending");
                    dlg.FlushPending();
                    VrKey(dlg, Keys.S);
                    Ok(rec.Saves.Count == 1 && rec.Saves[0].Contains("Ben Example"), "VR-02: the built name is in the file name");
                    nameBox.Text = "Ben Ex";
                    Ok(dlg.Pending, "VR-02: changing the name is pending");
                    VrAllOutputs(dlg);
                    Eq(1, rec.Saves.Count, "VR-02: the old name's revision is refused while the change is pending");
                    nameBox.Text = "";
                    Ok(!dlg.Pending && VrDoc(dlg).Data.Name == "", "VR-02: clearing the name builds at once");
                    VrClick(dlg, "save"); VrKey(dlg, Keys.P);
                    Ok(rec.Saves.Count == 2 && !rec.Saves[1].Contains("Ben") && rec.SaveNames[1] == "", "VR-02: after clearing, the file name has no name");
                    Ok(pr.Jobs.All(j => !j.Contains("Ben")), "VR-02: after clearing, no job has the name");

                    // dates: a custom range, then an invalid one
                    var period = VrField<ComboBox>(dlg, "period");
                    period.SelectedIndex = period.Items.Count - 1;
                    Ok(dlg.Pending, "VR-02: changing the period is pending");
                    // the dialog fills custom dates from the real clock; this test runs on a fixed one (26 December): use its dates
                    VrField<DateField>(dlg, "endPick").Value = today;
                    VrField<DateField>(dlg, "startPick").Value = today.AddDays(-13);
                    dlg.FlushPending();
                    Ok(dlg.CanOutput(), "VR-02: a valid custom period can be output");
                    VrField<DateField>(dlg, "endPick").Value = today.AddDays(-5);
                    VrField<DateField>(dlg, "startPick").Value = today.AddDays(-1);
                    dlg.FlushPending();
                    Ok(VrDoc(dlg).Error != null && !dlg.CanOutput(), "VR-02: invalid dates block output");
                    int saves = rec.Saves.Count, jobs = pr.Jobs.Count;
                    VrAllOutputs(dlg);
                    Ok(rec.Saves.Count == saves && pr.Jobs.Count == jobs, "VR-02: invalid dates: no dialog, no job");
                    VrField<DateField>(dlg, "startPick").Value = today.AddDays(-9);
                    dlg.FlushPending();
                    Ok(dlg.CanOutput(), "VR-02: fixing the dates allows output again");

                    // no section selected
                    foreach (var c in new[] { "cStats", "cHistory", "cAgp", "cRaw", "cGloss" }) VrField<CheckBox>(dlg, c).Checked = false;
                    dlg.FlushPending();
                    Ok(!dlg.CanOutput(), "VR-02: no section: no output");
                    VrAllOutputs(dlg);
                    Ok(rec.Saves.Count == saves && pr.Jobs.Count == jobs, "VR-02: no section: no dialog, no job");
                    VrField<CheckBox>(dlg, "cStats").Checked = true;

                    // a failed rebuild
                    boom = true;
                    dlg.FlushPending();
                    Ok(VrDoc(dlg) == null && !dlg.CanOutput(), "VR-02: a failed rebuild leaves nothing to output");
                    VrAllOutputs(dlg);
                    Ok(rec.Saves.Count == saves && pr.Jobs.Count == jobs, "VR-02: a failed rebuild: no dialog, no job");
                    boom = false;
                    dlg.FlushPending();
                    Ok(dlg.CanOutput(), "VR-02: the next good rebuild allows output");
                }
            });
        }

        // ================================================================== VR-03

        static bool VrWarnPixel(Bitmap b, ExportDoc.PageBox box)
        {
            if (box.Warning.Height <= 0) return false;
            var c = b.GetPixel(PageGeo.Margin + 3, box.Warning.Top + box.Warning.Height / 2);
            var w = PagePaint.VeryHigh;
            return Math.Abs(c.R - w.R) < 8 && Math.Abs(c.G - w.G) < 8 && Math.Abs(c.B - w.B) < 8;
        }

        static string VrHash(Bitmap b)
        {
            using (var ms = new MemoryStream())
            {
                b.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                using (var sha = System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(ms.ToArray()));
            }
        }

        /// <summary>Would fail if the warning came from another history (same display name, or the aggregate status), if an
        /// unreadable integrity record or folder looked clean, if a later change rewrote an existing revision, if the warning
        /// were missing from the preview, the PDF's first data page or the first page of a partial printout, if it named
        /// anyone or anything, or if exporting wrote or acknowledged an integrity record.</summary>
        static void Test_VRfix_03_HistoryWarning()
        {
            Theme.Apply(new AppSettings());
            string ip = Paths.Get(HistoryIntegrity.FileName);
            byte[] original = File.Exists(ip) ? File.ReadAllBytes(ip) : null;
            string ma = "vrfixA" + Guid.NewGuid().ToString("N").Substring(0, 6), mb = "vrfixB" + Guid.NewGuid().ToString("N").Substring(0, 6), mm = "vrmain" + Guid.NewGuid().ToString("N").Substring(0, 6);
            string sa = "history_" + ma, sb = "history_" + mb, sm = "history_" + mm;
            var zone = VrZone();
            var localNow = new DateTime(2026, 12, 26, 12, 10, 0);
            try
            {
                if (File.Exists(ip)) File.Delete(ip);
                V21010At(zone, localNow, now =>
                {
                    var today = localNow.Date;
                    var vals = VrSeries(new DateTime(2026, 11, 20), localNow, t => 90 + (int)((t / 300000) % 70));
                    var a = VrStore(vals, sa + ".csv"); var b = VrStore(vals, sb + ".csv"); var m = VrStore(vals, sm + ".csv");
                    Func<DataStore, ExportWarningKind> kind = s => ExportWarning.For(s).Kind;
                    Eq(ExportWarningKind.None, kind(a), "VR-03: a clean history has no warning");

                    // two people with the same display name: isolation in both directions, and a main history with its own file
                    Ok(HistoryIntegrity.Record(sa, "damaged", 40, null), "VR-03: fixture: a gap in A");
                    Eq(ExportWarningKind.Incomplete, kind(a), "VR-03: A's unresolved gap warns A");
                    Eq(ExportWarningKind.None, kind(b), "VR-03: B (same display name) is not warned by A's gap");
                    Eq(ExportWarningKind.None, kind(m), "VR-03: the main history (own file) is not warned by A's gap");
                    Ok(HistoryIntegrity.Acknowledge(sa), "VR-03: fixture: A's gap acknowledged");
                    Eq(ExportWarningKind.None, kind(a), "VR-03: an acknowledged gap does not warn");
                    Ok(HistoryIntegrity.Record(sb, "damaged", 12, null), "VR-03: fixture: a gap in B");
                    Eq(ExportWarningKind.Incomplete, kind(b), "VR-03: B's gap warns B");
                    Eq(ExportWarningKind.None, kind(a), "VR-03: A is not warned by B's gap");
                    Ok(HistoryIntegrity.Record(sm, "damaged", 5, null), "VR-03: fixture: a gap in the main history");
                    Eq(ExportWarningKind.Incomplete, kind(m), "VR-03: the main history's own file is checked by its own stem");
                    Eq(ExportWarningKind.None, kind(new DataStore { FileName = "history.csv" }), "VR-03: the default main stem is not warned by the main history's own-file gap");

                    // a revision keeps the warning it was captured with
                    var ta = ExportTarget.For(ExportKind.Visit, a); ta.Multi = true; ta.PersonName = "Sam";
                    var o = new ExportOptions { Raw = true, Glossary = true };
                    var dClean = VrVisit(ta, o, now, today, ExportWarning.For(a));
                    Eq(ExportWarningKind.None, dClean.Data.Warning.Kind, "VR-03: captured clean");
                    byte[] before = File.ReadAllBytes(ip);
                    Ok(HistoryIntegrity.Record(sa, "damaged", 3, null), "VR-03: fixture: a later gap in A");
                    Eq(ExportWarningKind.None, dClean.Data.Warning.Kind, "VR-03: a later change does not rewrite the captured revision");
                    var dWarn = VrVisit(ta, o, now, today, ExportWarning.For(a));
                    Eq(ExportWarningKind.Incomplete, dWarn.Data.Warning.Kind, "VR-03: the next revision has the new state");
                    Ok(HistoryIntegrity.Acknowledge(sa), "VR-03: fixture: acknowledged again");
                    Eq(ExportWarningKind.Incomplete, dWarn.Data.Warning.Kind, "VR-03: acknowledging later does not rewrite the captured revision");

                    // unreadable metadata, a held file, a failed folder scan: never clean
                    byte[] good = File.ReadAllBytes(ip);
                    File.WriteAllText(ip, "{\"Schema\":1,\"Histories\":[{\"Stem\":");
                    Eq(ExportWarningKind.Unverified, kind(b), "VR-03: malformed integrity.json: cannot verify");
                    Eq(ExportWarningKind.Unverified, kind(a), "VR-03: malformed integrity.json: cannot verify (A too)");
                    File.WriteAllBytes(ip, good);
                    using (new FileStream(ip, FileMode.Open, FileAccess.Read, FileShare.None))
                        Eq(ExportWarningKind.Unverified, kind(a), "VR-03: integrity.json held: cannot verify");
                    HistoryIntegrity.ForceScanFailure = true;
                    try { Eq(ExportWarningKind.Unverified, kind(a), "VR-03: the folder cannot be listed: cannot verify"); }
                    finally { HistoryIntegrity.ForceScanFailure = false; }
                    Eq(ExportWarningKind.None, kind(a), "VR-03: readable again and acknowledged: no warning");
                    Eq(ExportWarningKind.Unverified, kind(null), "VR-03: no store: cannot verify");
                    var dUnv = VrVisit(ta, o, now, today, ExportWarning.Of(ExportWarningKind.Unverified));

                    // the message: translated, no name, path, file or code
                    foreach (var w in new[] { dWarn.Data.Warning, dUnv.Data.Warning })
                    {
                        Ok(w.Text.Length > 20, "VR-03: the warning has its sentence");
                        Ok(!w.Text.Contains("Sam") && !w.Text.Contains("history") && !w.Text.Contains(Paths.Dir) && !w.Text.Contains(ma) && !w.Text.Contains(".csv") && !w.Text.Contains(".json"), "VR-03: the warning names no one and nothing");
                    }
                    Ok(dWarn.Data.Warning.Text != dUnv.Data.Warning.Text, "VR-03: known loss and cannot-verify are different messages");
                    string lang0 = I18n.Lang;
                    try { I18n.Init("en"); Ok(ExportWarning.Of(ExportWarningKind.Incomplete).Text.StartsWith("Warning: readings may be missing", StringComparison.Ordinal), "VR-03: translated (English)"); }
                    finally { I18n.Init(lang0); }

                    // the page model: the first data page shows it, the glossary and later pages do not, same body on all
                    int fd = dWarn.FirstDataPage;
                    Eq(0, fd, "VR-03: the first data page is page 1");
                    Ok(dWarn.Pages.Count >= 3, "VR-03: fixture: several pages (statistics, history, raw, glossary)");
                    List<PdfLink> links;
                    using (var p0 = dWarn.Render(fd, out links))
                    using (var p1 = dWarn.Render(1, out links))
                    using (var c0 = dClean.Render(0, out links))
                    {
                        var box0 = dWarn.Bounds(fd, true);
                        Ok(VrWarnPixel(p0, box0), "VR-03: the warning is drawn on the first data page (preview and PDF path)");
                        Ok(!VrWarnPixel(p1, box0), "VR-03: not repeated on the next page");
                        Ok(!VrWarnPixel(c0, box0), "VR-03: a clean history has no warning band");
                        Ok(box0.Warning.Top >= box0.Byline.Bottom && box0.Warning.Bottom <= box0.Body.Top, "VR-03: the warning sits between the byline and the body");
                        Ok(box0.Body.Bottom <= box0.FootTop, "VR-03: the footer (timestamp, disclaimer, QR) keeps its room");
                    }
                    Ok(dWarn.Pages.Last().Kind == "glossary", "VR-03: fixture: glossary page");
                    var gl = dWarn.Bounds(dWarn.Count - 1, true);
                    Eq(0, gl.Warning.Height, "VR-03: the glossary has no warning (generic)");
                    // the glossary is alphabetical in the report's language (owner's request with this fix set)
                    string langG = I18n.Lang;
                    try
                    {
                        foreach (var lg in new[] { "es", "en", "de" })
                        {
                            I18n.Init(lg);
                            var names = ExportGlossary.For((ExportGlossary.Concept[])Enum.GetValues(typeof(ExportGlossary.Concept)), false).Select(x => x.Name).ToList(); // GLO-01: every term
                            var cmp = StringComparer.Create(CultureInfo.GetCultureInfo(lg), false);
                            Ok(names.Count >= 10 && names.SequenceEqual(names.OrderBy(x => x, cmp)), "glossary: alphabetical in " + lg + " (" + string.Join(", ", names.Take(3)) + ", …)");
                        }
                        I18n.Init("es");
                        var es = ExportGlossary.For((ExportGlossary.Concept[])Enum.GetValues(typeof(ExportGlossary.Concept)), false).Select(x => x.Name).ToList();
                        Ok(es.IndexOf("Cobertura de datos") < es.IndexOf("Glucosa media") && es.IndexOf("Glucosa media") < es.IndexOf("Variabilidad (CV)"), "glossary: Spanish order C < G < V (not the old section order)");
                    }
                    finally { I18n.Init(langG); }
                    // the PDF holds the warned first page
                    var pdf = dWarn.Pdf(System.Threading.CancellationToken.None, null);
                    var pdfClean = dClean.Pdf(System.Threading.CancellationToken.None, null);
                    Ok(pdf != null && pdf.Length > 0 && !pdf.SequenceEqual(pdfClean), "VR-03: the PDF is made, and differs from the clean one");

                    // a partial printout (pages 2..last) shows the warning on its own first data page
                    var rec = new VrRec(); var pr = new VrPrinter { First = 1 };
                    using (var dlg = VrDialog(ta, x => VrVisit(ta, x, now, today, ExportWarning.Of(ExportWarningKind.Incomplete)), rec, pr))
                    {
                        dlg.FlushPending();
                        foreach (var c in new[] { "cRaw", "cGloss" }) VrField<CheckBox>(dlg, c).Checked = true;
                        dlg.FlushPending();
                        var dd = VrDoc(dlg);
                        Ok(dd.Data.Warning.Kind == ExportWarningKind.Incomplete && dd.Count >= 3, "VR-03: fixture: the dialog's revision is warned");
                        var warnLabel = VrField<Label>(dlg, "warnLabel");
                        Ok((bool)typeof(Control).GetMethod("GetState", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(int) }, null).Invoke(warnLabel, new object[] { 2 }) && warnLabel.Text == dd.Data.Warning.Text, "VR-03: the preview's side panel shows the warning");
                        VrClick(dlg, "print");
                        Ok(pr.Submitted == 1 && pr.Pages.Count == dd.Count - 1 && pr.Pages[0].Key == 1, "VR-03: pages 2..last were sent");
                        var box = dd.Bounds(1, true);
                        Ok(VrWarnPixel(pr.Pages[0].Value, box), "VR-03: the printout's first page carries the warning");
                        Ok(pr.Pages.Skip(1).All(p => !VrWarnPixel(p.Value, box)), "VR-03: the other printed pages do not");
                        foreach (var p in pr.Pages) p.Value.Dispose();
                        Ok(rec.Said.Count == 0, "VR-03: printing reported nothing (no error)");
                    }

                    // hidden name: the warning stays, the name is nowhere
                    var hidden = VrVisit(ta, new ExportOptions { HideName = true, Raw = true }, now, today, ExportWarning.Of(ExportWarningKind.Incomplete));
                    Ok(hidden.Data.Name == "" && !hidden.FileName().Contains("Sam") && !hidden.JobName().Contains("Sam") && hidden.Data.Warning.Kind == ExportWarningKind.Incomplete, "VR-03: hidden name: warned, nameless page, file and job");

                    // nothing written or acknowledged by exporting
                    byte[] after = File.ReadAllBytes(ip);
                    Ok(after.SequenceEqual(good), "VR-03: building, rendering, PDF and printing wrote nothing to integrity.json");
                    Eq(1, HistoryIntegrity.Open(sb).Count, "VR-03: B's gap is still unacknowledged after exporting");
                    Ok(before.Length > 0, "VR-03: fixture: integrity.json existed");
                    foreach (var d in new[] { dClean, dWarn, dUnv, hidden }) d.Dispose();
                });
            }
            finally
            {
                HistoryIntegrity.ForceScanFailure = false;
                try { if (original != null) File.WriteAllBytes(ip, original); else if (File.Exists(ip)) File.Delete(ip); } catch { }
            }
        }

        // ================================================================== VR-04

        static void VrBoundsOk(ExportDoc d, string w)
        {
            int fd = d.FirstDataPage;
            bool ok = true; string why = "";
            for (int i = 0; i < d.Count; i++)
            {
                var b = d.Bounds(i, i == fd);
                var kind = d.Pages[i].Kind;
                bool gl = kind == "glossary";
                if (!gl && b.Byline.Top < b.Title.Bottom) { ok = false; why = "byline over title, page " + i; }
                if (!gl && b.Warning.Height > 0 && (b.Warning.Top < b.Byline.Bottom || b.Warning.Bottom > b.Body.Top)) { ok = false; why = "warning overlaps, page " + i; }
                if (b.Body.Top < (gl ? b.Title.Bottom : b.Byline.Bottom)) { ok = false; why = "body under the header, page " + i; }
                if (b.Body.Bottom > b.FootTop) { ok = false; why = "body over the footer, page " + i; }
                if (b.Body.Height < d.Need(kind)) { ok = false; why = "too little room for " + kind + ", page " + i; }
            }
            Ok(ok, w + ": header, warning, body and footer do not overlap and each page has its room" + (ok ? "" : " (" + why + ")"));
            if (d.Raw != null)
            {
                Ok(d.Raw.LinesPerBlock >= RawLayout.MinLines, w + ": the raw table has its minimum lines");
                var seen = d.Raw.PagesL.SelectMany(p => p).SelectMany(bl => bl).Where(l => l.Reading >= 0).Select(l => l.Reading).ToList();
                Ok(seen.Count == d.RawRows.Count && seen.Distinct().Count() == seen.Count, w + ": pagination advanced over every reading once");
            }
        }

        /// <summary>Would fail if a long name could push the page content into the footer or below zero height, if a too-long
        /// name were cut, replaced or squeezed instead of blocking output with a way out, if shortening or hiding did not
        /// recover, or if a file name or print-job title grew with the name.</summary>
        static void Test_VRfix_04_HeaderBudget()
        {
            Theme.Apply(new AppSettings());
            var zone = VrZone();
            var localNow = new DateTime(2026, 12, 26, 12, 10, 0);
            V21010At(zone, localNow, now =>
            {
                var today = localNow.Date;
                var st = VrStore(VrSeries(new DateTime(2026, 11, 20), localNow, t => 90 + (int)((t / 300000) % 70)));
                var warn = ExportWarning.Of(ExportWarningKind.Incomplete);
                string shorten = I18n.T(ExportDoc.NameShortenKey), hide = I18n.T(ExportDoc.NameHideKey);
                foreach (bool letter in new[] { true, false })
                {
                    string w = "VR-04 " + (letter ? "Letter" : "A4");
                    Func<string, ExportDoc> make = name =>
                    {
                        var t = ExportTarget.For(ExportKind.Visit, st);
                        return VrVisit(t, new ExportOptions { Name = name, Letter = letter, Agp = true, Raw = true, Glossary = true }, now, today, warn);
                    };
                    // the measured boundary: the most words that fit, and one more
                    Func<int, string> words = k => string.Join(" ", Enumerable.Repeat("Wolfeschlegel", k));
                    int lo = 1, hi = 600;
                    using (var d = make(words(lo))) Ok(d.Error == null, w + ": a short name fits");
                    using (var d = make(words(hi))) Ok(d.Error == shorten && d.Count == 0, w + ": a very long name is blocked with the shorten message");
                    while (hi - lo > 1)
                    {
                        int mid = (lo + hi) / 2;
                        using (var d = make(words(mid))) if (d.Error == null) lo = mid; else hi = mid;
                    }
                    using (var d = make(words(lo)))
                    {
                        Ok(d.Error == null && d.Count > 0 && d.Data.Name == words(lo), w + ": at the boundary (" + lo + " words) the whole name is printed");
                        VrBoundsOk(d, w + " boundary");
                        Ok(d.FileName().Length < 120 && d.JobName().IndexOf("Wolfeschlegel", StringComparison.Ordinal) < 0, w + ": file name limited, job title nameless");
                    }
                    using (var d = make(words(lo + 1)))
                        Ok(d.Error == shorten && d.Count == 0, w + ": one word more is blocked (never squeezed or cut)");

                    // 1,024 characters with no break; 4,096 Unicode and right-to-left characters
                    string unbroken = new string('M', 1024);
                    var sb = new System.Text.StringBuilder();
                    while (sb.Length < 4096) sb.Append("\u0645\u062d\u0645\u062f \u05d3\u05d5\u05d3 \u00e9\u00df\u4e2d\u6587 \U0001F600 ");
                    string uni = sb.ToString(0, 4096);
                    foreach (var name in new[] { unbroken, uni })
                        using (var d = make(name))
                        {
                            string ww = w + (name == unbroken ? " 1024 unbroken" : " 4096 Unicode/RTL");
                            if (d.Error == null) VrBoundsOk(d, ww);
                            else Ok(d.Error == shorten && d.Count == 0, ww + ": blocked with the shorten message");
                            Eq(name.Trim(), d.Data.Name, ww + ": the name is kept whole (not altered)");
                            Ok(d.FileName().Length < 120 && !d.JobName().Contains("MMMM") && !d.JobName().Contains("\u0645"), ww + ": file name limited, job title nameless");
                        }
                    // recovery by shortening
                    using (var d = make("Alex Rivera")) { Ok(d.Error == null && d.Count > 0, w + ": shortening recovers"); VrBoundsOk(d, w + " short"); }

                    // several people: hiding is the way out
                    var tm = ExportTarget.For(ExportKind.Visit, st); tm.Multi = true; tm.PersonName = uni;
                    using (var d = VrVisit(tm, new ExportOptions { Letter = letter, Raw = true }, now, today, warn))
                        Ok(d.Error == hide && d.Count == 0, w + ": several people: blocked with the hide message");
                    using (var d = VrVisit(tm, new ExportOptions { Letter = letter, Raw = true, HideName = true }, now, today, warn))
                    { Ok(d.Error == null && d.Count > 0, w + ": hiding the name recovers"); VrBoundsOk(d, w + " hidden"); }

                    // the card exports use the same budget
                    var ts = ExportTarget.For(ExportKind.Statistics, st);
                    using (var d = ExportBuild.Span(ExportKind.Statistics, ts, VrSettings(), new ExportOptions { Letter = letter, Raw = true }, now - 14 * 86400000L, now, Gl.Local(now), VrCi, zone, uni, warn))
                        Ok(d.Error == shorten && d.Count == 0, w + ": the Statistics card export is blocked the same way");
                    using (var d = ExportBuild.Span(ExportKind.History, ExportTarget.For(ExportKind.History, st), VrSettings(), new ExportOptions { Letter = letter, Raw = true }, now - 86400000L, now, Gl.Local(now), VrCi, zone, "Alex", warn))
                    { Ok(d.Error == null && d.Count > 0, w + ": a History card export with a short name"); VrBoundsOk(d, w + " history"); }
                }

                // in the dialog: blocked, then recovered with real input
                Theme.Apply(new AppSettings());
                var t1 = ExportTarget.For(ExportKind.Visit, st);
                var rec = new VrRec(); var pr = new VrPrinter { Cancel = true };
                using (var dlg = VrDialog(t1, o => VrVisit(t1, o, now, today, warn), rec, pr))
                {
                    dlg.FlushPending();
                    VrField<TextBox>(dlg, "nameBox").Text = new string('M', 1024) + new string('W', 3072);
                    dlg.FlushPending();
                    Ok(!dlg.CanOutput() && VrField<Label>(dlg, "periodError").Text == shorten, "VR-04: the dialog shows the shorten message and blocks output");
                    VrAllOutputs(dlg);
                    Eq(0, rec.Saves.Count + pr.Jobs.Count, "VR-04: blocked: no dialog, no job");
                    VrField<TextBox>(dlg, "nameBox").Text = "Alex";
                    dlg.FlushPending();
                    VrKey(dlg, Keys.S);
                    Ok(dlg.CanOutput() && rec.Saves.Count == 1, "VR-04: shortening in the dialog recovers output");
                }
            });
        }

        // ================================================================== VR-05

        /// <summary>Would fail if a printer failure at discovery, paper lookup, Windows' dialog or submission crashed, sent a job
        /// early or twice, claimed success or "nothing printed" after a partial submission, kept resources, or left Save PDF
        /// unavailable afterwards.</summary>
        static void Test_VRfix_05_PrinterFailures()
        {
            Theme.Apply(new AppSettings());
            var zone = VrZone();
            var localNow = new DateTime(2026, 12, 26, 12, 10, 0);
            V21010At(zone, localNow, now =>
            {
                var today = localNow.Date;
                var st = VrStore(VrSeries(new DateTime(2026, 11, 20), localNow, t => 90 + (int)((t / 300000) % 70)));
                var t1 = ExportTarget.For(ExportKind.Visit, st);
                string fail = I18n.T(ExportDialog.PrintFailKey), partial = I18n.T(ExportDialog.PrintPartialKey), none = I18n.T(ExportDialog.NoPrinterKey);
                string exported = I18n.T("Report exported to:\n{0}", "").Split('\n')[0];
                foreach (var stage in new[] { "discovery", "paper", "dialog", "submit", "none", "ok", "cancel" })
                {
                    string w = "VR-05 " + stage;
                    var rec = new VrRec();
                    var pr = new VrPrinter { Fail = stage == "none" || stage == "ok" || stage == "cancel" ? null : stage, None = stage == "none", Cancel = stage == "cancel" };
                    using (var dlg = VrDialog(t1, o => VrVisit(t1, o, now, today), rec, pr))
                    {
                        dlg.FlushPending();
                        Exception escaped = null;
                        try { if (stage == "dialog") VrKey(dlg, Keys.P); else VrClick(dlg, "print"); }
                        catch (Exception ex) { escaped = ex; }
                        Ok(escaped == null, w + ": no unhandled exception");
                        switch (stage)
                        {
                            case "discovery":
                            case "paper":
                            case "dialog":
                                Ok(rec.Said.Count == 1 && rec.Said[0] == fail, w + ": the printer message with Save PDF as the way out");
                                Eq(0, pr.Submitted, w + ": nothing was submitted");
                                break;
                            case "submit":
                                Ok(rec.Said.Count == 1 && rec.Said[0] == partial, w + ": the partial-print message (check the printer; never 'nothing printed')");
                                Eq(1, pr.Submitted, w + ": submitted once, never retried");
                                foreach (var p in pr.Pages) p.Value.Dispose();
                                break;
                            case "none":
                                Ok(rec.Said.Count == 1 && rec.Said[0] == none && pr.Jobs.Count == 0, w + ": no printer: the Save PDF message, no job prepared");
                                break;
                            case "ok":
                                Ok(rec.Said.Count == 0 && pr.Submitted == 1 && pr.Pages.Count == VrDoc(dlg).Count, w + ": one job with every page, no message");
                                foreach (var p in pr.Pages) p.Value.Dispose();
                                break;
                            case "cancel":
                                Ok(rec.Said.Count == 0 && pr.Submitted == 0, w + ": cancelled in Windows' dialog: nothing sent, no message");
                                break;
                        }
                        Ok(!rec.Said.Any(s => s.StartsWith(exported, StringComparison.Ordinal)), w + ": never a success message");
                        Ok(!rec.Said.Any(s => s.Contains("1722") || s.Contains("1801") || s.Contains("Exception") || s.Contains("RPC")), w + ": no technical details shown");
                        Ok(pr.Made.All(j => j.Disposed), w + ": every print job was disposed");
                        Ok(pr.Made.Count <= 1, w + ": at most one job prepared");
                        Ok(dlg.CanOutput() && VrField<Button>(dlg, "save").Enabled, w + ": Save PDF stays available");
                        VrClick(dlg, "save");
                        Eq(1, rec.Saves.Count, w + ": Save PDF still opens its dialog");
                        Eq(pr.Submitted, stage == "submit" || stage == "ok" ? 1 : 0, w + ": no extra job after the failure");
                    }
                }
            });
        }
    }
}
