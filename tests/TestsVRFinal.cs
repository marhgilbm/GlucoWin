// v2.10.10 final review fixes (VR-03A, VR-06). Synthetic readings in the runner's temporary data folder only: the key
// failure is the test switch (HistoryCrypto.ForceFailure), the read failure an exclusive handle on a test file, and the
// printer and Save dialog are the dialog's own replaceable adapters. No real data, key, printer or dialog is used.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        // ================================================================== VR-03A

        /// <summary>Would fail if a history file that actually failed to load (encrypted or plain) reached a report without the
        /// Incomplete warning because the status reason was not "unreadable" (here "key") and the integrity record was clean;
        /// if a key problem alone with nothing unread warned; if a healthy load afterwards kept the warning; or if an
        /// acknowledged copy set aside at load still warned.</summary>
        static void Test_VRFinal_03A_ActualReadFailure()
        {
            Theme.Apply(new AppSettings());
            string ip = Paths.Get(HistoryIntegrity.FileName);
            byte[] original = File.Exists(ip) ? File.ReadAllBytes(ip) : null;
            bool enc0 = DataStore.Encrypt;
            var made = new List<string>();
            Func<string> uid = () => Guid.NewGuid().ToString("N").Substring(0, 6);
            try
            {
                if (File.Exists(ip)) File.Delete(ip); // clean metadata: no event, no record at all
                foreach (var fmt in new[] { "dat", "csv" })
                {
                    string w = "VR-03A " + fmt + ": ", id = "vrf" + fmt + uid(), stem = "history_" + id;
                    made.Add(stem);
                    HistoryCrypto.ForceFailure = null; HistoryCrypto.Reset(); DataStore.ResetRun();
                    DataStore.Encrypt = fmt == "dat";
                    var src = Synth(30);
                    var wr = Store(id); wr.Add(src); wr.Save();
                    string file = fmt == "dat" ? Dat(id) : Csv(id), other = fmt == "dat" ? Csv(id) : Dat(id);
                    Ok(File.Exists(file) && !File.Exists(other), w + "fixture: the history is stored only in this format");

                    // the key cannot be used (status reason "key") AND the file cannot be opened: an actual failed read
                    DataStore.Encrypt = true;
                    HistoryCrypto.Reset(); HistoryCrypto.ForceFailure = "key";
                    long now = Gl.Now();
                    var today = Gl.Local(now).Date;
                    ExportDoc held;
                    using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
                    {
                        var m = LoadNew(id);
                        Ok(m.Status.Problem, w + "precondition: the history reports a problem");
                        Eq("key", m.Status.Reason, w + "precondition: the status reason is the key, not \"unreadable\"");
                        Eq(HistoryIntegrity.Verdict.Clean, HistoryIntegrity.Check(stem), w + "precondition: the integrity record is clean");
                        Eq(0, Vals(m).Count, w + "precondition: the file's readings were not read");
                        Ok(m.ReadFailed, w + "the store knows its own file failed to load");
                        Eq(ExportWarningKind.Incomplete, ExportWarning.For(m).Kind, w + "an actual failed read warns Incomplete");
                        var t = ExportTarget.For(ExportKind.Visit, m);
                        held = VrVisit(t, new ExportOptions { Raw = true }, now, today, ExportWarning.For(m));
                        Eq(ExportWarningKind.Incomplete, held.Data.Warning.Kind, w + "the snapshot carries it to preview, PDF and print");
                        Ok(held.Data.Warning.Text.Length > 20, w + "with the existing translated sentence");
                        var clean = VrVisit(t, new ExportOptions { Raw = true }, now, today, ExportWarning.None);
                        Ok(held.BodyTop(false) > clean.BodyTop(false), w + "the planned pages reserve the warning band");
                        Eq(ExportWarningKind.None, ExportWarning.For(VrStore(Synth(5), "history_vrfok" + uid() + ".csv")).Kind, w + "another store is not warned by this one");
                    }

                    // a key problem alone, with nothing that failed to read, is not proof of lost readings
                    string kid = "vrfkey" + uid();
                    made.Add("history_" + kid);
                    var k = LoadNew(kid);
                    Eq("key", k.Status.Reason, w + "precondition: the key problem is reported for an empty history too");
                    Ok(!k.ReadFailed, w + "precondition: nothing failed to read");
                    Eq(ExportWarningKind.None, ExportWarning.For(k).Kind, w + "a key problem alone does not warn");

                    // healthy again: a fresh load and a fresh revision have no warning; the captured revision keeps its own
                    HistoryCrypto.ForceFailure = null; HistoryCrypto.Reset();
                    var h = LoadNew(id);
                    Ok(!h.ReadFailed && Vals(h).Count == src.Count, w + "the healthy load reads every reading");
                    Eq(ExportWarningKind.None, ExportWarning.For(h).Kind, w + "the healthy load has no warning");
                    var fresh = VrVisit(ExportTarget.For(ExportKind.Visit, h), new ExportOptions { Raw = true }, now, today, ExportWarning.For(h));
                    Eq(ExportWarningKind.None, fresh.Data.Warning.Kind, w + "the fresh revision reflects the recovery");
                    Eq(ExportWarningKind.Incomplete, held.Data.Warning.Kind, w + "the earlier revision is not rewritten");
                    Ok(File.Exists(Dat(id)) || File.Exists(Csv(id)), w + "the history is still stored");
                }

                // a copy set aside at load (another history's encrypted file) is judged by its record, not as a failed read
                {
                    string w = "VR-03A set aside: ";
                    HistoryCrypto.ForceFailure = null; HistoryCrypto.Reset(); DataStore.ResetRun();
                    DataStore.Encrypt = true;
                    string ia = "vrfsa" + uid(), ib = "vrfsb" + uid();
                    made.Add("history_" + ia); made.Add("history_" + ib);
                    var a = Store(ia); a.Add(Synth(10)); a.Save();
                    File.Copy(Dat(ia), Dat(ib), true);
                    var b = LoadNew(ib);
                    Ok(b.FilesUnread && !b.ReadFailed, w + "precondition: set aside at load, not an active read failure");
                    Eq(ExportWarningKind.Incomplete, ExportWarning.For(b).Kind, w + "while its record is open it warns");
                    Ok(HistoryIntegrity.Acknowledge("history_" + ib), w + "fixture: acknowledged by the user");
                    Eq(ExportWarningKind.None, ExportWarning.For(b).Kind, w + "an acknowledged set-aside copy does not warn");
                }
            }
            finally
            {
                HistoryCrypto.ForceFailure = null; HistoryCrypto.Reset();
                DataStore.Encrypt = enc0;
                foreach (var s in made) try { HistoryIntegrity.DeleteHistory(s, true, true); } catch (Exception) { }
                if (original != null) File.WriteAllBytes(ip, original); else if (File.Exists(ip)) File.Delete(ip);
            }
        }

        // ================================================================== VR-06

        /// <summary>A print host whose job follows the IPrintJob contract the real job keeps (asks the cancel callback before
        /// the job starts and before each page) and lets the test act while Windows' dialog is open or before the first page.</summary>
        sealed class FinalPrinter : IPrintHost
        {
            public Action OnAsk, OnSubmit;
            public int Submitted, Rendered;
            public readonly List<bool> CancelSeen = new List<bool>();
            public bool AnyPrinter() { return true; }
            public IPrintJob Prepare(bool letter, string jobName) { return new FinalJob { Host = this }; }
        }

        sealed class FinalJob : IPrintJob
        {
            public FinalPrinter Host;
            public bool Ask(IWin32Window owner, int count, int current, out int first, out int last)
            {
                first = 0; last = count - 1;
                if (Host.OnAsk != null) Host.OnAsk();
                return true;
            }
            public void Submit(int first, int last, Func<int, Bitmap> render, Func<bool> cancelled)
            {
                Host.Submitted++;
                Host.CancelSeen.Add(cancelled());
                if (Host.OnSubmit != null) Host.OnSubmit();
                for (int i = first; i <= last; i++)
                {
                    bool c = cancelled();
                    Host.CancelSeen.Add(c);
                    if (c) return;
                    using (render(i)) Host.Rendered++;
                }
            }
            public void Dispose() { }
        }

        static void FinalCall(ExportDialog d, string method)
        {
            typeof(ExportDialog).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(d, null);
        }

        /// <summary>Would fail if a revision changed (options) or made stale (Dashboard) while Windows' Save or Print dialog was
        /// open could still be written or submitted, if a job that became stale before its first page still rendered a page
        /// (the cancel callback must say so), if cancelling Save wrote or said anything, or if the visit fixture stopped using
        /// the production builder (the selected store's warning would no longer reach the planned document).</summary>
        static void Test_VRFinal_06_RevisionAndFixture()
        {
            Theme.Apply(new AppSettings());
            var zone = VrZone();
            var localNow = new DateTime(2026, 12, 26, 12, 10, 0);
            string ip = Paths.Get(HistoryIntegrity.FileName);
            byte[] original = File.Exists(ip) ? File.ReadAllBytes(ip) : null;
            try
            {
                V21010At(zone, localNow, now =>
                {
                    var today = localNow.Date;
                    var st = VrStore(VrSeries(new DateTime(2026, 11, 20), localNow, t => 90 + (int)((t / 300000) % 70)));
                    var t1 = ExportTarget.For(ExportKind.Visit, st);
                    string exported = I18n.T("Informe exportado a:\n{0}", "").Split('\n')[0];
                    string tmp = Path.Combine(Paths.Dir, "vrfinal-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".pdf");
                    foreach (var path in new[] { "save", "print" })
                    foreach (var change in new[] { "options", "dashboard", "none" })
                    {
                        if (path == "save" && change == "none") continue; // the Save cancel case below
                        string w = "VR-06 " + path + "/" + change + ": ";
                        ExportTarget cur = t1;
                        var said = new List<string>();
                        var pr = new FinalPrinter();
                        using (var dlg = new ExportDialog(t1, o => VrVisit(t1, o, now, today), () => cur))
                        {
                            dlg.Say = (text, warn) => said.Add(text);
                            dlg.Printer = pr;
                            dlg.FlushPending();
                            Ok(dlg.CanOutput(), w + "precondition: the built revision can be output");
                            Action act = () =>
                            {
                                if (change == "options") FinalCall(dlg, "Changed");
                                else { var t2 = ExportTarget.For(ExportKind.Visit, st); t2.Generation++; cur = t2; }
                            };
                            int asked = 0;
                            dlg.AskSaveFile = (d, name) => { asked++; act(); return tmp; };
                            if (path == "print" && change != "none") pr.OnAsk = act;
                            if (path == "print" && change == "none")
                                pr.OnSubmit = () => { var t2 = ExportTarget.For(ExportKind.Visit, st); t2.Generation++; cur = t2; FinalCall(dlg, "CheckStale"); };
                            VrClick(dlg, path);
                            if (path == "save")
                            {
                                Eq(1, asked, w + "precondition: Windows' Save dialog was reached");
                                Ok(!File.Exists(tmp), w + "no file is written");
                                Ok(!said.Any(s => s.StartsWith(exported, StringComparison.Ordinal)), w + "no success message");
                            }
                            else if (change != "none")
                            {
                                Eq(0, pr.Submitted, w + "nothing is submitted after the dialog");
                                Eq(0, pr.Rendered, w + "no page is rendered");
                            }
                            else
                            {
                                Eq(1, pr.Submitted, w + "precondition: the job was submitted");
                                Ok(pr.CancelSeen.Count >= 2 && !pr.CancelSeen[0], w + "the callback says go while nothing changed");
                                Ok(pr.CancelSeen.Last(), w + "stale before the first page: the cancel callback says so");
                                Eq(0, pr.Rendered, w + "no page is rendered or sent");
                            }
                            if (change == "options") Ok(dlg.Pending && !dlg.CanOutput(), w + "the changed revision is pending, not output");
                            else Ok(said.Contains(ExportDialog.StaleText) || change == "none" && !dlg.CanOutput(), w + "the stale preview is refused");
                        }
                    }

                    // Save cancelled in Windows' dialog: nothing written, nothing said, still usable
                    {
                        var said = new List<string>();
                        using (var dlg = new ExportDialog(t1, o => VrVisit(t1, o, now, today), () => t1))
                        {
                            int asked = 0;
                            dlg.Say = (text, warn) => said.Add(text);
                            dlg.AskSaveFile = (d, name) => { asked++; return null; };
                            dlg.FlushPending();
                            VrClick(dlg, "save");
                            Eq(1, asked, "VR-06 save cancel: precondition: the dialog was shown");
                            Ok(!File.Exists(tmp) && said.Count == 0, "VR-06 save cancel: no file and no message");
                            Ok(dlg.CanOutput(), "VR-06 save cancel: the preview stays usable");
                        }
                    }

                    // a print job with nothing changed renders every page (the fake's control case)
                    {
                        var pr = new FinalPrinter();
                        using (var dlg = new ExportDialog(t1, o => VrVisit(t1, o, now, today), () => t1))
                        {
                            dlg.Say = (text, warn) => { };
                            dlg.Printer = pr;
                            dlg.FlushPending();
                            VrClick(dlg, "print");
                            Eq(VrDoc(dlg).Count, pr.Rendered, "VR-06 print control: every page rendered when nothing changed");
                        }
                    }

                    // the visit fixture is the production builder: the selected store's own warning reaches the planned document
                    var gap = V21010Store(new DateTime(2026, 11, 20), localNow, i => 100 + i % 60);
                    var calm = V21010Store(new DateTime(2026, 11, 20), localNow, i => 100 + i % 60);
                    Ok(HistoryIntegrity.Record(gap.StatusName, "damaged", 7, null), "VR-06 fixture: a gap in the selected store");
                    var dg = V21010Visit(gap, V21010Settings(false), new ExportOptions { Raw = true }, now, today, "");
                    var dc = V21010Visit(calm, V21010Settings(false), new ExportOptions { Raw = true }, now, today, "");
                    Eq(ExportWarningKind.Incomplete, dg.Data.Warning.Kind, "VR-06 fixture: the selected store's warning is in the snapshot");
                    Eq(ExportWarningKind.None, dc.Data.Warning.Kind, "VR-06 fixture: a clean store has none");
                    Ok(dg.BodyTop(false) > dc.BodyTop(false), "VR-06 fixture: the planned pages reserve the warning band");
                    Ok(dg.Period != null && dg.Agp != null && dg.Error == null && dg.Count > 0, "VR-06 fixture: a planned production document");
                    Ok(dg.RawRows.Count > 0 && dg.RawRows.All(r => r.Time >= dg.Period.From && r.Time <= dg.Period.Last), "VR-06 fixture: raw rows inside the period");
                });
            }
            finally
            {
                if (original != null) File.WriteAllBytes(ip, original); else if (File.Exists(ip)) File.Delete(ip);
            }
        }
    }
}
