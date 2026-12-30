using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>The save (C), rollback, live (D), ownership (E) and soak (F) phases. Every click here is a real pointer click
    /// (SendInput); anything else the harness does is labelled where it happens (e.g. "harness-triggered poll").</summary>
    static class PhasesMore
    {
        internal static void Run(string ph)
        {
            switch (ph)
            {
                case "save": Save(); break;
                case "restart": Restart(); break;
                case "save-negative": SaveNegative(); break;
                case "rollback": Rollback(); break;
                case "live": Live(); break;
                case "own": Own(); break;
                case "soak": Soak(); break;
                default: Ui.Ok(false, "unknown phase " + ph); break;
            }
        }

        // ------------------------------------------------------------ shared
        static int Version { get { return Ui.UI(() => (int)Ui.Get(Ui.S, "sourceVersion")); } }
        static string Committed(string id) { return Ui.UI(() => { var p = Ui.People.Cast<object>().FirstOrDefault(x => (string)Ui.Get(x, "Id") == id); return p == null ? null : (string)Ui.Get(p, "Name"); }); }
        static string CommittedUrl(string id) { return Ui.UI(() => { var p = Ui.People.Cast<object>().FirstOrDefault(x => (string)Ui.Get(x, "Id") == id); return p == null ? null : (string)Ui.Get(p, "NsUrl"); }); }
        static Control PeoplePage { get { return Ui.UI(() => ((Control[])Ui.Get(Ui.form, "pages"))[7]); } }
        static string DraftName(string id) { var d = Ui.DraftOf(id); return d == null ? null : Ui.UI(() => (string)Ui.Get(d, "Name")); }
        static string DraftUrl(string id) { var d = Ui.DraftOf(id); return d == null ? null : Ui.UI(() => (string)Ui.Get(d, "NsUrl")); }
        static void GoPeople() { if (Ui.Current != 7) { var ck = Ui.NavClick(7, "to-people"); Ui.Ok(ck.Delivered, "the click on People reached the sidebar entry"); } }

        /// <summary>A name of exactly n UTF-16 characters (n ≥ 1) that GlucoWin keeps as it is (no leading or trailing space,
        /// no half of a character pair at the end).</summary>
        internal static string ExactName(string unit, int n)
        {
            var s = new StringBuilder(Ui.Rep(unit, n));
            if (char.IsWhiteSpace(s[0])) s[0] = 'A';
            if (char.IsWhiteSpace(s[n - 1]) || char.IsHighSurrogate(s[n - 1])) s[n - 1] = 'Z';
            for (int i = 1; i < n - 1; i++) if (char.IsHighSurrogate(s[i]) && !char.IsLowSurrogate(s[i + 1])) s[i] = 'x';
            var r = s.ToString();
            if (r.Length != n || r.Trim() != r) throw new InvalidOperationException("name generator");
            return r;
        }
        static string NameFor(string kind)
        {
            switch (kind)
            {
                case "400": return ExactName("Anna Lindqvist-Öberg ", 400);
                case "1024": return ExactName("Anna Øberg 😀 أنا Ünïcødé ", 1024);
                default: return "Annabel";
            }
        }

        static void LogButton(Control b, string what)
        {
            var info = Ui.UI(() =>
            {
                var r = b.RectangleToScreen(b.ClientRectangle);
                var wa = Screen.FromHandle(Ui.hwnd).WorkingArea;
                return what + ": handle " + b.Handle.ToInt64().ToString("X") + ", screen bounds " + r + ", enabled " + b.Enabled + ", visible " + b.Visible +
                    ", inside work area " + wa.Contains(r) + ", transition running " + (Ui.Get(Ui.form, "curTr") != null) + ", modal open " + Application.OpenForms.Cast<Form>().Any(f => f.Modal);
            });
            Ui.Note(info);
        }

        /// <summary>Clicks Save and connect with the real pointer and records the trace: input -> down -> up -> Click -> commit ->
        /// rebuild. Returns the click.</summary>
        static Ui.Click ClickSave(string what, out int commits, out int writes, out bool rebuilt)
        {
            var page = PeoplePage;
            var save = Ui.SaveButton(page);
            if (save == null) { Ui.Ok(false, what + ": the Save and connect button exists"); commits = writes = 0; rebuilt = false; return null; }
            bool inView = Ui.WheelTo(page, save);
            Ui.Note(what + ": Save and connect scrolled fully into the visible part of the window: " + inView);
            LogButton(save, what + " button before the click");
            int v0 = Version, w0 = Ui.writeAttempts;
            var ck = Ui.PointerClick(save, what);
            Ui.Note(what + ": pointer at " + new Point(ck.BoundsAtPress.X + ck.BoundsAtPress.Width / 2, ck.BoundsAtPress.Y + ck.BoundsAtPress.Height / 2) + " (the button as it was at the press; a save that worked has already replaced it), window under the pointer " + ck.UnderPointer + ", foreground " + ck.Foreground + ", mouse capture " + ck.Capture);
            Ui.Finish(ck, save, () => !(bool)Ui.Get(Ui.Get(Ui.form, "pg"), "peopleDirty"), 15000);
            double end = Ui.Ms() + 3000; while (Ui.Ms() < end && Ui.writeAttempts == w0 && ck.Clicked >= 0) Thread.Sleep(20);
            Thread.Sleep(300); Ui.UI(() => { });
            commits = Version - v0; writes = Ui.writeAttempts - w0;
            rebuilt = !ReferenceEquals(page, PeoplePage) || Ui.UI(() => save.IsDisposed);
            Func<double, string> f = x => x < 0 ? "never" : (x - ck.Sent).ToString("0") + " ms";
            // QA-02: where the click went, from the low-level hook and the facts recorded at the press and the release
            var ll = Ui.LowLevelEvents(ck.Sent - 20, ck.Sent + 15000);
            var facts = new ClickCheck.Facts { SentDown = ck.SentDownOk, SentUp = ck.SentUpOk, CoveredAtPress = ck.CoveredAtPress, CoveredAtRelease = ck.CoveredAtRelease, Moved = ck.Moved,
                LowRecording = Ui.LLStatus == "recording", LowDown = ll.Count(e => e.Msg == 0x201), LowUp = ll.Count(e => e.Msg == 0x202),
                LowDownOnTarget = ll.Count(e => e.Msg == 0x201 && ck.BoundsAtPress.Contains(e.Pt)),
                AppDown = ck.Down >= 0, AppUp = ck.Up >= 0, AppClick = ck.Clicked >= 0, Commits = commits, Writes = writes, StillDirty = Ui.PeopleDirty };
            ck.Verdict = ClickCheck.Classify(facts);
            Ui.Note(what + " input: SendInput " + ck.Inputs + "; " + Ui.LowLevelBetween(ck.Sent - 20, ck.Sent + 15000) + "; bounds at press " + ck.BoundsAtPress + ", at release " + ck.BoundsAtRelease +
                "; under the pointer at press " + ck.UnderPointer + ", at release " + ck.UnderAtRelease + "; focus " + ck.Focus + "; capture " + ck.Capture);
            Ui.Note(what + " verdict: " + ck.Verdict);
            Ui.Note(what + " trace: input sent \u2192 mouse down " + f(ck.Down) + " \u2192 mouse up " + f(ck.Up) + " \u2192 Click " + f(ck.Clicked) + " \u2192 saved and not dirty " + f(ck.Done) +
                "; commits " + commits + ", settings writes " + writes + ", People page rebuilt " + rebuilt);
            return ck;
        }

        // ------------------------------------------------------------ C: saving with the real pointer
        static void Save()
        {
            string kind = Ui.opts.ContainsKey("name") ? Ui.opts["name"] : "short";
            bool folded = Ui.opts.ContainsKey("side") && Ui.opts["side"] == "folded";
            bool paste = kind == "1024";
            string name = NameFor(kind);
            Ui.Front();
            if (folded != Ui.UI(() => (bool)Ui.Get(Ui.S, "SideCollapsed"))) Ui.ToggleSide();
            GoPeople();
            if (Ui.opts.ContainsKey("rebuild"))
            {
                var before = PeoplePage;
                Ui.UI(() => Ui.Call(Ui.form, "RebuildPages", true)); // harness-triggered rebuild (the same one a save or a theme change does)
                Thread.Sleep(400);
                Ui.Ok(!ReferenceEquals(before, PeoplePage) || Ui.UI(() => before.IsDisposed || before.Controls.Count == 0), "C: the People page was rebuilt before editing (controls are found again after it)");
            }
            string was = Committed("anna");
            var box = Ui.NameBox(PeoplePage, was);
            Ui.Ok(box != null, "C: Anna's name box found (\"" + Ui.Short(was) + "\")");
            if (box == null) return;
            bool typed = Ui.ReplaceText(PeoplePage, box, name, paste);
            Ui.Ok(typed, "C: Anna's name box holds exactly the new " + name.Length + "-character name, entered with " + (paste ? "a real Ctrl+V" : "real typing"));
            Ui.Ok(DraftName("anna") == name, "C: the unsaved People draft has the exact new name");
            Ui.Ok(Ui.PeopleDirty, "C: the People page has unsaved changes before the click");
            int d0 = Ui.Dialogs;
            int commits, writes; bool rebuilt;
            var ck = ClickSave("C save " + kind + (folded ? " (sidebar folded)" : "") + (Ui.opts.ContainsKey("rebuild") ? " (after a rebuild)" : ""), out commits, out writes, out rebuilt);
            if (ck == null) return;
            bool pointer = ck.Down >= 0 && ck.Up >= 0 && ck.Clicked >= 0;
            if (!pointer)
            {
                // QA-02: a missed click is reported as such (no retry, no direct call); the typed name must still be waiting
                Ui.Ok(DraftName("anna") == name && Ui.PeopleDirty, "C: after the missed click the unsaved draft still holds the exact new name");
            }
            Ui.Ok(pointer, "C: the real pointer click reached Save and connect (mouse down, mouse up and Click on the button itself)");
            Ui.Ok(commits == 1, "C: exactly one commit (" + commits + ")");
            Ui.Ok(writes >= 1, "C: the settings file was written (" + writes + " write" + (writes == 1 ? "" : "s") + ")");
            Ui.Ok(!Ui.PeopleDirty, "C: no unsaved changes are left");
            Ui.Ok(Committed("anna") == name, "C: the saved name is exactly the " + name.Length + "-character name");
            Ui.Ok(Ui.Dialogs == d0, "C: no dialog appeared");
            Ui.Ok(rebuilt, "C: the People page was rebuilt with the saved values");
            Ui.Ok(Ui.NameBox(PeoplePage, name) != null, "C: the rebuilt People page shows the exact saved name");
            var raw = File.ReadAllText((string)Ui.Get(Ui.T("AppSettings"), "FilePath"), Encoding.UTF8);
            Ui.Ok(raw.Contains(Json(name)) || raw.Contains(name), "C: settings.json on disk contains the exact name");
            Ui.Checkpoint("C/saved-" + kind, "Save and connect clicked", Ui.Expect0(7, "", folded), Ui.Observe, 7, true, false);
            File.WriteAllText(Path.Combine(Ui.outDir, "expected-name-" + Ui.tag + ".txt"), name, new UTF8Encoding(false));
            File.AppendAllText(Path.Combine(Ui.outDir, "click-trace.tsv"), string.Join("\t", new[] { Ui.runId, Ui.tag, kind, folded ? "folded" : "open", pointer ? "pointer" : "NOT DELIVERED",
                commits.ToString(), writes.ToString(), ck.UnderPointer, ck.Foreground, ck.Verdict ?? "" }) + Environment.NewLine);
        }
        static string Json(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s) { if (c == '"' || c == '\\') sb.Append('\\').Append(c); else if (c < 0x20 || c > 0x7e) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); }
            return sb.ToString();
        }

        /// <summary>The restart after a save: a new process reads the settings back.</summary>
        static void Restart()
        {
            string from = Ui.opts["expect"];
            var name = File.ReadAllText(Path.Combine(Ui.outDir, "expected-name-" + from + ".txt"), Encoding.UTF8);
            var anna = Ui.UI(() => Ui.People.Cast<object>().FirstOrDefault(x => (string)Ui.Get(x, "Name") == name));
            Ui.Ok(anna != null, "restart after " + from + ": the person with the exact " + name.Length + "-character name is loaded");
            Ui.Ok(anna != null && Ui.UI(() => (string)Ui.Get(anna, "Id")) == "anna", "restart after " + from + ": with the same ID (anna)");
            Ui.Ok(Ui.Runner("anna") != null && Ui.CurMg("anna") == 280, "restart after " + from + ": Anna's connection runs and shows her reading (" + Ui.CurMg("anna") + ")");
            Ui.Front();
            GoPeople();
            Ui.Ok(Ui.NameBox(PeoplePage, name) != null, "restart after " + from + ": the People page shows the exact saved name");
            Ui.Checkpoint("C/restart-" + from, "restart", Ui.Expect0(7, "", Ui.UI(() => (bool)Ui.Get(Ui.S, "SideCollapsed"))), Ui.Observe, 7, true, false);
        }

        // ------------------------------------------------------------ C negative: no click reaches the button
        static void SaveNegative()
        {
            Ui.Front();
            GoPeople();
            string was = Committed("anna");
            var box = Ui.NameBox(PeoplePage, was);
            Ui.Ok(box != null && Ui.ReplaceText(PeoplePage, box, "Annette", false), "C negative: Anna's name typed as \"Annette\"");
            var page = PeoplePage; var save = Ui.SaveButton(page);
            Ui.WheelTo(page, save);
            var r = Ui.UI(() => save.RectangleToScreen(save.ClientRectangle));
            Form decoy = null;
            var t = new Thread(() =>
            {
                decoy = new Form { Text = "decoy over Save", FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, TopMost = true, ShowInTaskbar = false,
                    BackColor = Color.Magenta, Bounds = Rectangle.Inflate(r, 30, 20) };
                Application.Run(decoy);
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
            Thread.Sleep(800);
            int v0 = Version, w0 = Ui.writeAttempts;
            int commits, writes; bool rebuilt;
            var ck = ClickSave("C negative (a window covers the button)", out commits, out writes, out rebuilt);
            Ui.Ok(ck != null && ck.Clicked < 0 && ck.Down < 0, "C negative: the click did not reach Save and connect (under the pointer: " + (ck == null ? "?" : ck.UnderPointer) + ")");
            Ui.Ok(commits == 0 && writes == 0, "C negative: nothing was saved (" + commits + " commits, " + writes + " writes)");
            Ui.Ok(Ui.PeopleDirty && DraftName("anna") == "Annette" && Committed("anna") == was, "C negative: the draft is kept and the saved name is unchanged");
            Ui.Checkpoint("negative/save-covered", "a window covers Save and connect", Ui.Expect0(7, "", false), Ui.Observe, 7, false, true);
            decoy.Invoke(new Action(decoy.Close)); Thread.Sleep(300);
            // another save path: leaving the page and answering Yes saves too. That is a navigation-triggered save, never a
            // pointer pass on the button.
            Ui.Expect("unapplied changes in People", "Yes");
            int clicksOnButton = 0;
            var save2 = Ui.SaveButton(PeoplePage);
            EventHandler cnt = (s, e) => clicksOnButton++;
            Ui.UI(() => save2.Click += cnt);
            var nav = Ui.NavClick(0, "leave-people");
            Ui.UI(() => { if (!save2.IsDisposed) save2.Click -= cnt; });
            Ui.Ok(Version == v0 + 1 && Committed("anna") == "Annette", "C negative: answering Yes when leaving the page saved the draft (navigation-triggered save path)");
            Ui.Ok(clicksOnButton == 0, "C negative: that save is not a click on Save and connect, so it can never count as the pointer pass (" + clicksOnButton + " clicks on the button)");
            File.AppendAllText(Path.Combine(Ui.outDir, "click-trace.tsv"), string.Join("\t", new[] { Ui.runId, Ui.tag, "negative", "open", "NOT DELIVERED (covered)", commits.ToString(), writes.ToString(), ck == null ? "" : ck.UnderPointer, ck == null ? "" : ck.Foreground }) + Environment.NewLine);
            File.AppendAllText(Path.Combine(Ui.outDir, "click-trace.tsv"), string.Join("\t", new[] { Ui.runId, Ui.tag, "navigation save", "open", "not a pointer pass (Leave page \u2192 Yes)", (Version - v0).ToString(), (Ui.writeAttempts - w0).ToString(), "", "" }) + Environment.NewLine);
        }

        // ------------------------------------------------------------ UI-01 rollback cases
        static object RunnerObj(string id) { return Ui.UI(() => Ui.Runner(id)); }
        static int Count(string id) { return Ui.UI(() => (int)Ui.Call(Ui.Store(id), "CountBefore", long.MaxValue)); }
        static List<string> Pending() { return Ui.UI(() => ((IList)Ui.Get(Ui.Get(Ui.form, "Center"), "Pending")).Cast<object>().Select(e => Ui.Get(e, "Owner") + ":" + Ui.Get(e, "Type")).ToList()); }
        static TextBox BoxWith(string text) { return Ui.UI(() => Ui.Walk(PeoplePage).OfType<TextBox>().FirstOrDefault(t => t.Visible && t.Text == text)); }

        static void Rollback()
        {
            Ui.Front();
            PrepareAlerts();
            GoPeople();
            var benRun = RunnerObj("ben"); int benCount = Count("ben"); var pend0 = Pending();
            Ui.Note("rollback: start; Ben's readings " + benCount + ", alarms pending: " + string.Join(", ", pend0));
            var annaRun0 = RunnerObj("anna");

            // 1. rapid double-click
            Ui.Ok(Ui.ReplaceText(PeoplePage, Ui.NameBox(PeoplePage, Committed("anna")), "Anna Double", false), "rollback 1: name typed");
            {
                var page = PeoplePage; var save = Ui.SaveButton(page); Ui.WheelTo(page, save);
                int v0 = Version, w0 = Ui.writeAttempts, clicks = 0, dbl = 0;
                EventHandler c1 = (s, e) => clicks++, c2 = (s, e) => dbl++;
                Ui.UI(() => { save.Click += c1; save.DoubleClick += c2; });
                var ck = Ui.PointerClick(save, "double-click 1st");
                Thread.Sleep(40);
                var d = new Ui.INPUT { type = 0 }; d.u.mi.dwFlags = 2; var u = new Ui.INPUT { type = 0 }; u.u.mi.dwFlags = 4; Ui.Send(d); Thread.Sleep(40); Ui.Send(u);
                Thread.Sleep(1500); Ui.UI(() => { }); ck.Unhook();
                Ui.UI(() => { if (!save.IsDisposed) { save.Click -= c1; save.DoubleClick -= c2; } });
                Ui.Note("rollback 1: rapid double-click: Click " + clicks + ", DoubleClick " + dbl + ", commits " + (Version - v0) + ", writes " + (Ui.writeAttempts - w0));
                Ui.Ok(Version - v0 == 1, "rollback 1: a rapid double-click saves exactly once (" + (Version - v0) + " commits)");
                Ui.Ok(Committed("anna") == "Anna Double" && !Ui.PeopleDirty, "rollback 1: the name is saved and nothing is left unsaved");
            }

            // 2. cancelled confirmation (a new connection for Anna asks what to do with her history)
            var nsX = new FakeNs(17583, 140, Ui.Ms);
            string annaUrl = CommittedUrl("anna");
            {
                int v0 = Version, w0 = Ui.writeAttempts; string h0 = Ui.SettingsHash();
                var ub = BoxWith(annaUrl);
                Ui.Ok(ub != null && Ui.ReplaceText(PeoplePage, ub, nsX.Url, false), "rollback 2: Anna's server address typed");
                Ui.Expect("can't check whether the new connection belongs to the same person", "Cancel");
                int c, w; bool rb; ClickSave("rollback 2 (confirmation cancelled)", out c, out w, out rb);
                Ui.Ok(c == 0 && Ui.writeAttempts == w0 && Ui.SettingsHash() == h0, "rollback 2: cancelling the confirmation writes nothing (" + c + " commits, " + (Ui.writeAttempts - w0) + " writes, file unchanged)");
                Ui.Ok(Ui.PeopleDirty && DraftUrl("anna") == nsX.Url && CommittedUrl("anna") == annaUrl, "rollback 2: the draft keeps the new address; the saved one is unchanged");
                Ui.Ok(ReferenceEquals(RunnerObj("anna"), annaRun0) && Ui.CurMg("anna") == 280, "rollback 2: Anna keeps running on her saved connection");
                var ub2 = BoxWith(nsX.Url);
                Ui.Ok(ub2 != null && Ui.ReplaceText(PeoplePage, ub2, annaUrl, false), "rollback 2: the address typed back");
            }

            // 3. invalid duplicate patient (Ben set to Anna's connection)
            string benUrl = CommittedUrl("ben");
            {
                int v0 = Version, w0 = Ui.writeAttempts; string h0 = Ui.SettingsHash();
                var bb = BoxWith(benUrl);
                Ui.Ok(bb != null && Ui.ReplaceText(PeoplePage, bb, annaUrl, false), "rollback 3: Ben's server address set to Anna's");
                Ui.Expect("so they would show the same readings", "OK");
                int c, w; bool rb; ClickSave("rollback 3 (duplicate patient)", out c, out w, out rb);
                Ui.Ok(c == 0 && Ui.writeAttempts == w0 && Ui.SettingsHash() == h0, "rollback 3: the duplicate is refused and nothing is written");
                Ui.Ok(Ui.PeopleDirty && DraftUrl("ben") == annaUrl && CommittedUrl("ben") == benUrl, "rollback 3: the draft is kept for correcting; the saved address is unchanged");
                Ui.Ok(ReferenceEquals(RunnerObj("ben"), benRun), "rollback 3: Ben keeps running");
                var bb2 = Ui.UI(() => Ui.Walk(PeoplePage).OfType<TextBox>().Where(t => t.Visible && t.Text == annaUrl).LastOrDefault());
                Ui.Ok(bb2 != null && Ui.ReplaceText(PeoplePage, bb2, benUrl, false), "rollback 3: Ben's address typed back");
            }

            // 4. a Medtrum check still running
            Ui.Blocked("rollback 4: save while a Medtrum unit check is pending", "the check needs Medtrum's own service (https, fixed address); with networking off it cannot be pending in the Sandbox. Covered by the automated MP-04 tests");

            // 5. disk write failure, then one successful retry
            {
                var nb = Ui.NameBox(PeoplePage, Committed("anna"));
                Ui.Ok(nb != null && Ui.ReplaceText(PeoplePage, nb, "Anna Disk", false), "rollback 5: name typed");
                string file = (string)Ui.Get(Ui.T("AppSettings"), "FilePath");
                string h0 = Ui.SettingsHash(); int v0 = Version;
                using (var lk = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Ui.Note("rollback 5: settings.json locked by another handle (FileShare.None), as an antivirus or backup tool can");
                    Ui.Expect("couldn't be saved to disk", "OK");
                    int c, w; bool rb; ClickSave("rollback 5 (disk write fails)", out c, out w, out rb);
                    Thread.Sleep(500);
                    Ui.Ok(c == 0 && Committed("anna") == "Anna Double", "rollback 5: the failed write changes nothing in memory (" + c + " commits)");
                    Ui.Ok(Ui.PeopleDirty && DraftName("anna") == "Anna Disk", "rollback 5: the draft is kept for a retry");
                }
                Ui.Ok(Ui.SettingsHash() == h0, "rollback 5: settings.json on disk is unchanged");
                Ui.Ok(Ui.Runner("anna") != null && Ui.CurMg("anna") == 280 && Ui.CurMg("ben") == 60, "rollback 5: everyone still runs after the failure");
                int c2, w2; bool rb2; var ck2 = ClickSave("rollback 5 retry", out c2, out w2, out rb2);
                Ui.Ok(ck2 != null && ck2.Clicked >= 0 && c2 == 1 && Committed("anna") == "Anna Disk" && !Ui.PeopleDirty, "rollback 5: one successful retry (" + c2 + " commit)");
            }
            Ui.Ok(ReferenceEquals(RunnerObj("ben"), benRun), "rollback: Ben, never changed, kept the same running connection through every case");
            Ui.Ok(Count("ben") >= benCount, "rollback: Ben's history kept (" + benCount + " \u2192 " + Count("ben") + " readings)");
            var pend1 = Pending();
            Ui.Ok(pend0.Where(p => p.StartsWith("ben:")).All(pend1.Contains), "rollback: Ben's alarms in progress are kept (" + string.Join(", ", pend0.Where(p => p.StartsWith("ben:"))) + " \u2192 " + string.Join(", ", pend1.Where(p => p.StartsWith("ben:"))) + ")");
            Ui.Checkpoint("rollback/end", "after the rollback cases", Ui.Expect0(7, "", false), Ui.Observe, 7, true, false);
            nsX.Stop();
        }

        // ------------------------------------------------------------ D: live readings and alerts during navigation
        static readonly List<string> overlayCalls = new List<string>();
        static readonly List<string> windows = new List<string>();
        static bool alertsHooked;
        /// <summary>Alarm windows: recorded, then hidden by the harness so they cannot cover the window under test (the alarm
        /// itself stays in progress; a test-only step). Windows already open (alarms from the first readings) are hidden too.</summary>
        static void PrepareAlerts()
        {
            if (!alertsHooked) { alertsHooked = true; HookAlerts(); }
            var open = Ui.UI(() => Application.OpenForms.Cast<Form>().Where(f => f.Visible && f.GetType().Name == "AlarmForm").ToList());
            foreach (var f in open) { var fm = f; Ui.Note("alarm window already open: '" + Ui.UI(() => fm.Text) + "', recorded and hidden by the harness"); Ui.Sink("visual window " + fm.GetType().Name + " (already open)"); Ui.UI(() => fm.Hide()); }
        }
        static void HookAlerts()
        {
            Ui.UI(() =>
            {
                var center = Ui.Get(Ui.form, "Center");
                var setOv = (Delegate)Ui.Get(center, "SetOverlay");
                Ui.Set(center, "SetOverlay", (Action<bool, bool, IList<string>>)((f, x, o) => { lock (overlayCalls) overlayCalls.Add(Ui.Ms().ToString("0") + " " + f + " " + string.Join(",", o)); setOv.DynamicInvoke(f, x, o); }));
                var show = (Action<Form>)Ui.Get(center, "Show");
                Ui.Set(center, "Show", (Action<Form>)(fm => { lock (windows) windows.Add(Ui.Ms().ToString("0") + " " + fm.GetType().Name); Ui.Sink("visual window " + fm.GetType().Name); show(fm);
                    // recorded, shown, then hidden by the harness so it cannot cover the window under test (a test-only step)
                    var tm = new System.Windows.Forms.Timer { Interval = 400 }; tm.Tick += delegate { tm.Dispose(); if (!fm.IsDisposed) fm.Hide(); }; tm.Start(); }));
            });
        }
        /// <summary>The next reading for everyone, measured now: GlucoWin keeps one reading per 30 s (Core SameReadingMs), so the
        /// harness waits until 31 s have passed since the previous one. A reading every 31 s is still more often than any CGM.</summary>
        static long lastReading;
        static void NextReading(int main, int anna, int ben)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (lastReading == 0) lastReading = now - 60000;
            if (now - lastReading < 31000) { Thread.Sleep((int)(31000 - (now - lastReading))); now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }
            long t = now - 500; lastReading = t;
            foreach (var s in new[] { Ui.nsMain, Ui.nsAnna, Ui.nsBen }) s.ValueTime = t;
            Ui.nsMain.Mgdl = main; Ui.nsAnna.Mgdl = anna; Ui.nsBen.Mgdl = ben;
        }
        /// <summary>Milliseconds from the poll to the first matching request in this round (alarm sound, balloon or window; or a
        /// PhoneBox request); "none" when there was none (an alarm already in progress is not repeated).</summary>
        static string Latency(List<string> sinks, double t0, Func<string, bool> match)
        {
            var t = sinks.Where(match).Select(s => double.Parse(s.Substring(0, s.IndexOf(' ')), System.Globalization.CultureInfo.InvariantCulture)).ToList();
            return t.Count == 0 ? "none" : (t.Min() - t0).ToString("0");
        }
        static double WaitFor(Func<bool> c, int ms) { double t0 = Ui.Ms(), end = t0 + ms; while (Ui.Ms() < end) { if (c()) return Ui.Ms(); Thread.Sleep(5); } return -1; }

        static void Live()
        {
            string mode = Ui.opts.ContainsKey("ov") ? Ui.opts["ov"] : "off";
            bool silent = Ui.opts.ContainsKey("silent");
            PrepareAlerts();
            Ui.Front();
            Ui.Note("live: overlay " + mode + ", silent " + silent + ", alarms pending at start: " + string.Join(", ", Pending()));
            var rows = new List<string>();
            int[] seq = { 6, 0, 7, 0 };
            int[][] values = { new[] { 60, 300, 50 }, new[] { 45, 230, 40 }, new[] { 120, 320, 65 }, new[] { 50, 180, 50 } };
            for (int round = 0; round < 8; round++)
            {
                var v = values[round % values.Length];
                NextReading(v[0], v[1], v[2]);
                int sinks0; lock (Ui.sink) sinks0 = Ui.sink.Count;
                int ov0; lock (overlayCalls) ov0 = overlayCalls.Count;
                // a real navigation click, and while the page is being built and shown, the next reading arrives for everyone
                int to = seq[round % seq.Length];
                var nav = Ui.Nav(to); Ui.PaintTarget = to;
                var ck = Ui.PointerClick(nav, "live nav " + Ui.PageName(to));
                Thread.Sleep(15);
                double tPoll = Ui.Ms();
                foreach (var id in new[] { "", "anna", "ben" }) { var who = id; new Thread(() => Ui.Poll(who)) { IsBackground = true }.Start(); } // harness-triggered poll (the app's timer would do this later)
                double tMain = WaitFor(() => Ui.CurMg("") == v[0], 15000), tAnna = WaitFor(() => Ui.CurMg("anna") == v[1], 15000), tBen = WaitFor(() => Ui.CurMg("ben") == v[2], 15000);
                Ui.Finish(ck, nav, () => (int)Ui.Get(Ui.form, "current") == to, 30000);
                Thread.Sleep(1500);
                int sinks1; lock (Ui.sink) sinks1 = Ui.sink.Count;
                List<string> newSinks; lock (Ui.sink) newSinks = Ui.sink.Skip(sinks0).ToList();
                int ov1; lock (overlayCalls) ov1 = overlayCalls.Count;
                Func<double, string> f = x => x < 0 ? "TIMEOUT" : (x - tPoll).ToString("0");
                var row = round + "\t" + Ui.PageName(to) + "\t" + v[0] + "/" + v[1] + "/" + v[2] + "\t" + f(tMain) + "\t" + f(tAnna) + "\t" + f(tBen) + "\t" + (ck.Clicked >= 0 ? (ck.Done - ck.Sent).ToString("0") : "not delivered") + "\t" + Ui.Worst(ck.Sent, ck.Done + 200)[0].ToString("0") + "\t" +
                    newSinks.Count(s => s.Contains(" sound ")) + "\t" + newSinks.Count(s => s.Contains(" balloon ")) + "\t" + newSinks.Count(s => s.Contains(" visual window ")) + "\t" + newSinks.Count(s => s.Contains(" phonebox ")) + "\t" + (ov1 - ov0) + "\t" + (ck.Correct >= 0 ? (ck.Correct - ck.Sent).ToString("0") : "missing") + "\t" + Latency(newSinks, tPoll, s => s.Contains(" sound ") || s.Contains(" balloon ") || s.Contains(" visual window ")) + "\t" + Latency(newSinks, tPoll, s => s.Contains(" phonebox ")) + "\t" + string.Join(", ", Pending());
                rows.Add(row);
                Ui.Note("live round " + row.Replace("\t", " | "));
                Ui.Ok(tMain >= 0 && tAnna >= 0 && tBen >= 0, "D round " + round + ": every person's new reading arrived during navigation to " + Ui.PageName(to));
                Ui.Ok(ck.Clicked >= 0, "D round " + round + ": the navigation click was delivered");
                if (round == 0 || round == 3) Ui.Checkpoint("D-" + mode + "/" + round, "live readings during navigation", Ui.Expect0(to, "main", false), Ui.Observe, to, true, false);
            }
            File.AppendAllText(Path.Combine(Ui.outDir, "live.tsv"), string.Join(Environment.NewLine, rows.Select(r => Ui.runId + "\t" + Ui.tag + "\t" + mode + "\t" + (silent ? "silent" : "sound") + "\t" + r)) + Environment.NewLine);
            List<string> all; lock (Ui.sink) all = Ui.sink.ToList();
            Ui.Note("live sinks: " + all.Count + " requests; first 40:" + Environment.NewLine + string.Join(Environment.NewLine, all.Take(40).Select(s => "      " + s)));
            if (silent) Ui.Ok(!all.Any(s => s.Contains(" sound ") && !s.Contains("sound stop")) && !all.Any(s => s.Contains(" balloon ")), "D silent: no sound and no balloon was requested");
            else Ui.Ok(all.Any(s => s.Contains(" sound ")), "D: alarm sounds were requested (to the test sink)");
            Ui.Ok(all.Any(s => s.Contains(" phonebox ")), "D: PhoneBox requests were made (to the test sink)");
            // MP-06: each person's readings go to their own PhoneBox widget
            var widgets = new Dictionary<string, HashSet<string>>();
            foreach (var s in all.Where(x => x.Contains(" phonebox /api/push/")))
            {
                var parts = s.Split(' '); string path = parts[2]; int ti = s.IndexOf("\"title\":\""); if (ti < 0) continue;
                string who = s.Substring(ti + 9); who = who.Substring(0, who.IndexOf('"'));
                if (!widgets.ContainsKey(who)) widgets[who] = new HashSet<string>(); widgets[who].Add(path);
            }
            Ui.Note("D PhoneBox widgets: " + string.Join("; ", widgets.Select(k => k.Key + " \u2192 " + string.Join(", ", k.Value))));
            Ui.Ok(widgets.Count == 3 && widgets.Values.All(v => v.Count == 1) && widgets.Values.Select(v => v.First()).Distinct().Count() == 3, "D: Main, Anna and Ben each send to one PhoneBox widget of their own");
            if (mode == "off") Ui.Ok(windows.Count > 0, "D overlay hidden: visual alarms appear as windows (" + windows.Count + ")");
            else Ui.Ok(overlayCalls.Count > 0, "D overlay " + mode + ": the overlay was updated with the alarms (" + overlayCalls.Count + " updates)");

            // PERF-01: overlapping alerts survive a rebuild (a real save on the People page rebuilds every page)
            NextReading(45, Ui.nsAnna.Mgdl, 45); Ui.Poll(""); Ui.Poll("ben"); Thread.Sleep(1500);
            var before = Pending();
            int sounds0; lock (Ui.sink) sounds0 = Ui.sink.Count(s => s.Contains(" sound ") && !s.Contains("sound stop"));
            GoPeople();
            var nb = Ui.NameBox(PeoplePage, Committed("anna"));
            Ui.Ok(nb != null && Ui.ReplaceText(PeoplePage, nb, "Anna Live", false), "D rebuild: Anna's name typed");
            int c, w; bool rb; ClickSave("D rebuild (save with alerts in progress)", out c, out w, out rb);
            Thread.Sleep(800);
            var after = Pending();
            int sounds1; lock (Ui.sink) sounds1 = Ui.sink.Count(s => s.Contains(" sound ") && !s.Contains("sound stop"));
            Ui.Note("D rebuild: alerts before " + string.Join(", ", before) + "; after " + string.Join(", ", after) + "; sound requests during the save " + (sounds1 - sounds0));
            Ui.Ok(c == 1 && rb, "D rebuild: the save committed once and rebuilt the pages");
            Ui.Ok(before.Where(p => !p.StartsWith("anna:")).All(after.Contains), "D rebuild: the overlapping alerts of Main and Ben survived the rebuild");
            Ui.Ok(after.Count == after.Distinct().Count(), "D rebuild: no alert is duplicated");
        }

        // ------------------------------------------------------------ E: ownership, names and scale
        static void Own()
        {
            Ui.Front();
            PrepareAlerts();
            var dpi = Ui.UI(() => { using (var g = Ui.form.CreateGraphics()) return g.DpiX; });
            Ui.Note("E: display " + Screen.FromHandle(Ui.hwnd).Bounds + " at " + dpi + " dpi (" + (dpi * 100 / 96).ToString("0") + " %)");
            foreach (var sc in new[] { 100, 125, 150, 200 }) if (Math.Abs(sc - dpi * 100 / 96) > 1) Ui.Blocked("E at " + sc + " %", "Windows Sandbox runs at one scale (" + (dpi * 100 / 96).ToString("0") + " %); changing it would change the host's display settings");
            // Ben's Dashboard, then his settings, both sidebar widths
            Ui.ChoosePerson(2);
            Ui.Checkpoint("E/ben-dashboard", "Person: Ben", Ui.Expect0(0, "ben", false), Ui.Observe, 0, true, false);
            Ui.ToggleSide();
            Ui.Checkpoint("E/ben-folded", "sidebar folded", Ui.Expect0(0, "ben", true), Ui.Observe, 0, true, false);
            Ui.ToggleSide();
            GoPeople();
            // names: duplicates, Arabic, emoji, a long one; and Ben turned off
            var plan = new[] { new[] { "anna", "Sam" }, new[] { "ben", "Sam" } };
            foreach (var p in plan) { var b = Ui.NameBox(PeoplePage, Committed(p[0])); Ui.Ok(b != null && Ui.ReplaceText(PeoplePage, b, p[1], false), "E: " + p[0] + " renamed " + p[1]); }
            int c, w; bool rb; ClickSave("E save two Sams", out c, out w, out rb);
            Ui.Ok(c == 1, "E: two people named Sam are saved");
            var labels = Ui.UI(() => ((IList)Ui.Get(Ui.form, "people")).Cast<object>().Select(r => (string)Ui.Get(r, "Label")).ToList());
            Ui.Note("E: labels " + string.Join(" | ", labels));
            Ui.Ok(labels.Distinct().Count() == labels.Count, "E: the two Sams have different labels");
            Ui.NavClick(0, "own"); Ui.ChoosePerson(2);
            Ui.Checkpoint("E/two-sams", "two Sams", Ui.Expect0(0, "ben", false), Ui.Observe, 0, true, false);
            GoPeople();
            var b1 = Ui.NameBox(PeoplePage, "Sam"); Ui.Ok(b1 != null && Ui.ReplaceText(PeoplePage, b1, "أنا سارة 😀", true), "E: Arabic name with an emoji pasted");
            var b2 = Ui.NameBox(PeoplePage, "Sam"); Ui.Ok(b2 != null && Ui.ReplaceText(PeoplePage, b2, ExactName("Benedikt Ølstrøm-Àlvarez ", 400), true), "E: 400-character name pasted");
            ClickSave("E save Arabic, emoji and long names", out c, out w, out rb);
            Ui.Ok(c == 1 && Committed("anna") == "أنا سارة 😀" && Committed("ben").Length == 400, "E: the names are saved exactly");
            foreach (bool fold in new[] { false, true })
            {
                if (fold) Ui.ToggleSide();
                for (int i = 0; i < 3; i++) { Ui.NavClick(0, "own"); Ui.ChoosePerson(i); Ui.Checkpoint("E/names-" + i + (fold ? "-folded" : "-open"), "names, person " + i, Ui.Expect0(0, new[] { "main", "anna", "ben" }[i], fold), Ui.Observe, 0, true, false); }
                if (fold) Ui.ToggleSide();
            }
            // mmol/L everywhere (the setting, as the Display page sets it), then Ben turned off
            Ui.UI(() => { Ui.Set(Ui.S, "UseMmol", true); Ui.Call(Ui.form, "RebuildPages", true); }); // harness-set unit (the Display page's switch does the same)
            Ui.NavClick(0, "own"); Ui.ChoosePerson(2);
            Ui.Checkpoint("E/mmol-ben", "mmol/L", Ui.Expect0(0, "ben", false), Ui.Observe, 0, true, false);
            GoPeople();
            var toggles = Ui.UI(() => Ui.Walk(PeoplePage).Where(x => x.GetType().Name == "Toggle" && x.Visible).ToList());
            Ui.Note("E: People page has " + toggles.Count + " switches");
            // Ben's "Enabled" is the switch just after his name box
            var benBox = Ui.UI(() => Ui.Walk(PeoplePage).OfType<TextBox>().First(t => t.Visible && t.Text == Committed("ben")));
            var benCard = Ui.UI(() => benBox.Parent.Parent); // TextBox -> InputBox -> Ben's card (its first switch is Enabled)
            var en = Ui.UI(() => Ui.Walk(benCard).FirstOrDefault(x => x.GetType().Name == "Toggle" && x.Visible));
            Ui.Ok(en != null && Ui.WheelTo(PeoplePage, en), "E: Ben's Enabled switch is in view");
            if (en != null) { var tc = Ui.PointerClick(en, "Ben Enabled"); Ui.Finish(tc, en, null, 3000); }
            ClickSave("E save Ben off", out c, out w, out rb);
            Ui.Ok(c == 1 && Ui.Runner("ben") == null, "E: Ben turned off stops his connection");
            Ui.NavClick(0, "own");
            Ui.Ok(Ui.ViewId() != "ben", "E: the Dashboard no longer shows Ben (" + Ui.ViewId() + ")");
            Ui.Checkpoint("E/ben-off", "Ben turned off", Ui.Expect0(0, Ui.ViewId() == "" ? "main" : Ui.ViewId(), false), Ui.Observe, 0, true, false);
            Ui.Note("E end: " + Ui.Resources());
        }

        // ------------------------------------------------------------ F: soak
        static void Soak()
        {
            int cycles = Ui.opts.ContainsKey("cycles") ? int.Parse(Ui.opts["cycles"]) : 100;
            Ui.Front();
            var res = new List<string>();
            Func<string> sample = () => { var p = System.Diagnostics.Process.GetCurrentProcess(); p.Refresh(); return p.PrivateMemorySize64 / 1048576 + "\t" + GC.GetTotalMemory(true) / 1048576 + "\t" + Ui.Resources(); };
            res.Add("0\t" + sample());
            int[] seq = { 6, 0, 7, 0 };
            int failed = 0; double worst = 0; string firstState = null;
            for (int cyc = 1; cyc <= cycles; cyc++)
            {
                foreach (var to in seq) { var ck = Ui.NavClick(to, "soak"); if (!ck.Delivered) failed++; worst = Math.Max(worst, ck.Done - ck.Sent); }
                if (cyc % 5 == 0) { Ui.ChoosePerson(cyc % 3); }
                if (cyc % 10 == 0) { Ui.ToggleSide(); Ui.ToggleSide(); }
                if (cyc % 10 == 0) res.Add(cyc + "\t" + sample());
                if (cyc == 1 || cyc == cycles)
                {
                    // The person shown rotates every 5 cycles; the last picture must differ from the first only when the state does.
                    string st = Ui.Expect0(0, Ui.ViewId() == "" ? "main" : Ui.ViewId(), false);
                    if (firstState == null) firstState = st;
                    Ui.Checkpoint("F/cycle-" + cyc, "soak cycle " + cyc, st, Ui.Observe, 0, cyc == 1 || st != firstState, false);
                }
            }
            File.WriteAllLines(Path.Combine(Ui.outDir, "soak-" + Ui.tag + ".tsv"), res);
            Ui.Note("soak: " + cycles + " cycles, " + (cycles * 4) + " navigations, " + failed + " undelivered, slowest handled click " + worst.ToString("0") + " ms" + "; low-level mouse record: " + Ui.LowLevelSummary());
            foreach (var r in res) Ui.Note("   " + r.Replace("\t", " | "));
            Ui.Ok(failed == 0, "F: every soak click was delivered");
            Func<string, string, int> num = (s, key) => { int i = s.IndexOf(key + " "); if (i < 0) return -1; var t = new string(s.Substring(i + key.Length + 1).TakeWhile(char.IsDigit).ToArray()); return t.Length > 0 ? int.Parse(t) : -1; };
            int gdi0 = num(res[1], "GDI"), gdiN = num(res[res.Count - 1], "GDI"), usr0 = num(res[1], "USER"), usrN = num(res[res.Count - 1], "USER");
            Ui.Ok(gdiN - gdi0 <= 40 && usrN - usr0 <= 60, "F: GDI and USER objects stay flat from cycle 10 to the end (GDI " + gdi0 + " \u2192 " + gdiN + ", USER " + usr0 + " \u2192 " + usrN + ")");
        }
    }
}
