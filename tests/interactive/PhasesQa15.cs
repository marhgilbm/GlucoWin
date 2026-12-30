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
    /// <summary>v2.10.15 QA-01 and QA-04 checks in the real window. Every switch, list opening, sidebar fold, navigation and
    /// "Got it" is a real pointer click or key; what the harness sets directly is labelled where it happens ("harness-set").
    /// Names and readings are synthetic. Plain desktop captures ("capture ...") are used where another window is meant to
    /// be on top (the open list, the overlay, an alarm window); the rest are validated checkpoints.</summary>
    static class PhasesQa15
    {
        internal static bool Run(string ph)
        {
            switch (ph)
            {
                case "qa15-names": Names(); return true;
                case "qa15-names-restart": NamesRestart(); return true;
                case "qa15-notices": Notices(); return true;
                case "qa15f-long": LongNames(); return true;
            }
            return false;
        }

        /// <summary>Settings made before the window is built (harness-set).</summary>
        internal static void Setup(string what)
        {
            if (what == "qa15cjk")
            {
                // harness-set: Anna and Ben get two Chinese names a font without CJK characters draws the same
                foreach (var p in Ui.People.Cast<object>())
                {
                    string id = (string)Ui.Get(p, "Id");
                    if (id == "anna") Ui.Set(p, "Name", "李小龍");
                    if (id == "ben") Ui.Set(p, "Name", "李小明");
                }
                // the overlay in the bottom-right corner, so it does not cover the folded sidebar's toggle (a covered click is refused)
                Ui.Set(Ui.S, "OvX", 1240); Ui.Set(Ui.S, "OvY", 600);
            }
            if (what == "qa15long")
            {
                // harness-set (QA-06): Anna and Ben keep their profiles (and readings 280 and 60) and get the same long prefix
                // with the two Chinese endings a font without CJK characters draws the same; alarms silent (visual only)
                foreach (var p in Ui.People.Cast<object>())
                {
                    string id = (string)Ui.Get(p, "Id");
                    if (id == "anna") Ui.Set(p, "Name", LongPrefix + "\u674E\u5C0F\u9F8D");
                    if (id == "ben") Ui.Set(p, "Name", LongPrefix + "\u674E\u5C0F\u660E");
                }
                Ui.Set(Ui.S, "OvX", 1240); Ui.Set(Ui.S, "OvY", 600);
                Ui.Set(Ui.S, "AlarmSilent", true);
            }
            if (what == "qa15notices")
            {
                // harness-set: both notices pending (the Public Beta notice not yet seen, the alarm limits moved)
                Ui.Set(Ui.S, "PublicBetaNoticeSeen", 0);
                Ui.Set(Ui.S, "AlarmNotice", "high:250:180;very_high:300:250");
            }
            Ui.Call(Ui.S, "Save");
        }

        static void Capture(string name)
        {
            Ui.UI(() => Ui.form.Update()); Thread.Sleep(250);
            string f = "qa15-" + Ui.tag + "-" + name + ".png";
            using (var b = Ui.ScreenNow()) b.Save(Path.Combine(Ui.outDir, f));
            Ui.Note("capture " + f + " (plain desktop capture, not a validated checkpoint)");
        }

        static string Shown(string id) { return Ui.UI(() => (string)Ui.Call(Ui.form, "ShownName", id)); }

        static Dictionary<string, string> Aliases()
        {
            return Ui.UI(() => new Dictionary<string, string>((IDictionary<string, string>)Ui.Call(Ui.T("PeopleNames"), "Aliases", Ui.S)));
        }

        static List<string> PickerTexts()
        {
            return Ui.UI(() =>
            {
                var pick = (ComboBox)Ui.Get(Ui.form, "personPick");
                return pick == null ? new List<string>() : pick.Items.Cast<object>().Select(x => (string)Ui.Get(x, "Text")).ToList();
            });
        }

        /// <summary>Who is shown as what, with which reading (the visible ID-to-reading mapping), to the log and qa15-mapping.tsv.</summary>
        static void Mapping(string when)
        {
            var al = Aliases();
            var rows = new List<string>();
            foreach (var id in new[] { "", "anna", "ben" })
            {
                string name = Ui.NameOf(id), shown = Shown(id);
                int mg = Ui.CurMg(id);
                string row = when + "\t" + (id == "" ? "main" : id) + "\t" + name + "\t" + shown + "\t" + (al.ContainsKey(id) ? al[id] : "?") + "\t" + mg;
                rows.Add(row);
                Ui.Note("QA01 " + when + ": " + (id == "" ? "main" : id) + " named '" + name + "' is shown as '" + shown + "' with " + mg + " mg/dL");
            }
            Ui.Note("QA01 " + when + ": Person: list " + string.Join(" | ", PickerTexts()));
            File.AppendAllText(Path.Combine(Ui.outDir, "qa15-mapping.tsv"), string.Join(Environment.NewLine, rows) + Environment.NewLine, new UTF8Encoding(false));
        }

        static bool WaitFor(Func<bool> f, int ms) { double end = Ui.Ms() + ms; while (Ui.Ms() < end) { if (f()) return true; Thread.Sleep(50); } return f(); }

        static void Go(int page) { if (Ui.Current != page) { var ck = Ui.NavClick(page, "qa15"); Ui.Ok(ck.Delivered, "QA15: the click on " + Ui.PageName(page) + " reached the sidebar entry"); } }

        // ------------------------------------------------------------ QA-01: two names drawn the same
        static void Names()
        {
            Ui.Front();
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 280 && Ui.CurMg("ben") == 60, 20000), "QA01: Anna's 280 and Ben's 60 mg/dL arrived");
            Mapping("start");
            string a = Shown("anna"), b = Shown("ben");
            var al = Aliases();
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa15-aliases.txt"), al.Select(kv => (kv.Key == "" ? "main" : kv.Key) + "=" + kv.Value), new UTF8Encoding(false));
            bool same = Ui.UI(() => (bool)Ui.Call(Ui.T("LabelLooks"), "Same", "李小龍", "李小明", Ui.Get(Ui.T("Theme"), "Base")));
            Ui.Note("QA01: this Windows draws 李小龍 and 李小明 the same in the app's font: " + same);
            if (same)
            {
                Ui.Ok(a == "李小龍 #" + al["anna"] && b == "李小明 #" + al["ben"], "QA01: each look-alike name carries its own ID (" + a + " / " + b + ")");
                Ui.Ok(Shown("") == "Main", "QA01: the main person's name has no ID (" + Shown("") + ")");
            }
            else Ui.Note("QA01: the names are drawn differently here, so no ID is expected (" + a + " / " + b + ")");

            // switching both ways with the real Person: list
            Ui.ChoosePerson(1);
            Ui.Checkpoint("QA01/anna-open", "Person: " + a, Ui.Expect0(0, "anna", false), Ui.Observe, 0, true, false);
            Ui.ChoosePerson(2);
            Ui.Checkpoint("QA01/ben-open", "Person: " + b, Ui.Expect0(0, "ben", false), Ui.Observe, 0, true, false);
            Ui.ChoosePerson(1);
            Ui.Checkpoint("QA01/anna-again", "Person: " + a + " again", Ui.Expect0(0, "anna", false), Ui.Observe, 0, true, false);

            // the list open: every row readable, the chosen one distinguishable
            var pick = Ui.UI(() => (Control)Ui.Get(Ui.form, "personPick"));
            var ck = Ui.PointerClick(pick, "Person list"); Ui.Finish(ck, pick, null, 5000);
            Thread.Sleep(400);
            Capture("list-open");
            Ui.Press(0x1B); Thread.Sleep(300);

            // the folded sidebar (the smallest label) for both people
            Ui.ToggleSide();
            Ui.Checkpoint("QA01/anna-folded", "sidebar folded", Ui.Expect0(0, "anna", true), Ui.Observe, 0, true, false);
            Ui.ChoosePerson(2);
            Ui.Checkpoint("QA01/ben-folded", "sidebar folded, Ben", Ui.Expect0(0, "ben", true), Ui.Observe, 0, true, false);
            Ui.ToggleSide();

            // People: the same IDs next to each profile
            Go(7);
            var titles = Ui.UI(() => Ui.Walk(Ui.Pages[7]).OfType<Label>().Where(l => l.Visible && l.Text.Contains("#")).Select(l => l.Text).ToList());
            Ui.Note("QA01: People page labels with an ID: " + string.Join(" | ", titles));
            if (same) Ui.Ok(titles.Any(t => t.EndsWith("#" + al["anna"])) && titles.Any(t => t.EndsWith("#" + al["ben"])), "QA01: the People page shows each look-alike person's ID next to their profile");
            Ui.Checkpoint("QA01/people", "People page", Ui.Expect0(7, "", false), Ui.Observe, 7, true, false);
            Go(0);

            // the overlay's rows (as the overlay draws them)
            Ui.Ok(WaitFor(() => Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "OverlayForm" && f.Visible)), 5000), "QA01: the overlay is shown");
            Capture("overlay");
            Ui.UI(() => { var ov = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.GetType().Name == "OverlayForm"); if (ov != null) Ui.Note("QA01: overlay at " + ov.Bounds); });

            // a synthetic alarm: harness-set alarms on, then the next reading (harness-triggered poll) is low for Ben
            Ui.UI(() =>
            {
                Ui.Set(Ui.S, "AlarmsEnabled", true);
                foreach (var r in Ui.Runners.Cast<object>()) Ui.Set(Ui.Get(r, "P"), "UseAlarms", true);
            });
            Thread.Sleep(31000); // the next reading must be newer than the last one
            long tNext = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 500;
            foreach (var s in new[] { Ui.nsMain, Ui.nsAnna, Ui.nsBen }) s.ValueTime = tNext;
            Ui.nsMain.Mgdl = 110; Ui.nsAnna.Mgdl = 280; Ui.nsBen.Mgdl = 60;
            foreach (var id in new[] { "", "anna", "ben" }) { var who = id; new Thread(() => Ui.Poll(who)) { IsBackground = true }.Start(); } // harness-triggered poll
            bool alarm = WaitFor(() => Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Visible)), 15000);
            Ui.Ok(alarm, "QA01: an alarm window is shown");
            Thread.Sleep(500);
            var alarmText = Ui.UI(() => string.Join(" | ", Application.OpenForms.Cast<Form>().Where(f => f.GetType().Name == "AlarmForm").SelectMany(f => Ui.Walk(f)).Where(c => c.Visible && c.Text != "").Select(c => c.Text.Replace("\n", " / "))));
            Ui.Note("QA01: alarm window texts: " + alarmText);
            List<string> sinks; lock (Ui.sink) sinks = Ui.sink.ToList();
            Ui.Note("QA01: alarm notifications recorded: " + string.Join(" || ", sinks.Skip(Math.Max(0, sinks.Count - 6))));
            if (same) Ui.Ok(alarmText.Contains("#" + al["ben"]) || alarmText.Contains("#" + al["anna"]), "QA01: the alarm names its owner with their ID");
            Capture("alarm");
            Mapping("alarm");

            // harness-set reorder (People has no reorder control): Ben first, then the restart phase reads it back
            Ui.UI(() => { var ppl = Ui.People; var first = ppl[0]; ppl.RemoveAt(0); ppl.Add(first); Ui.Call(Ui.S, "Save"); });
            Ui.Note("QA01: harness-set reorder saved: " + string.Join(", ", Ui.UI(() => Ui.People.Cast<object>().Select(p => (string)Ui.Get(p, "Id")).ToList())));
        }

        static void NamesRestart()
        {
            Ui.Front();
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") >= 0 && Ui.CurMg("ben") >= 0, 20000), "QA01 restart: readings arrived");
            var order = Ui.UI(() => Ui.People.Cast<object>().Select(p => (string)Ui.Get(p, "Id")).ToList());
            Ui.Ok(order.SequenceEqual(new[] { "ben", "anna" }), "QA01 restart: the reordered list was read back (" + string.Join(", ", order) + ")");
            var before = File.ReadAllLines(Path.Combine(Ui.outDir, "qa15-aliases.txt")).Select(l => l.Split('=')).ToDictionary(p => p[0] == "main" ? "" : p[0], p => p[1]);
            var now = Aliases();
            Ui.Ok(before.All(kv => now.ContainsKey(kv.Key) && now[kv.Key] == kv.Value), "QA01 restart: after reordering and restarting every person keeps their ID (" + string.Join(", ", now.Select(kv => (kv.Key == "" ? "main" : kv.Key) + "=" + kv.Value)) + ")");
            Mapping("after reorder and restart");
            // the list now starts with Ben (index 1) then Anna (index 2)
            Ui.ChoosePerson(2);
            Ui.Checkpoint("QA01/restart-anna", "Person: Anna after restart", Ui.Expect0(0, "anna", false), Ui.Observe, 0, true, false);
            Ui.ChoosePerson(1);
            Ui.Checkpoint("QA01/restart-ben", "Person: Ben after restart", Ui.Expect0(0, "ben", false), Ui.Observe, 0, true, false);
            Capture("restart-overlay");

            // control pair with characters every Windows font has: no ID is added
            Ui.UI(() =>
            {
                foreach (var p in Ui.People.Cast<object>())
                {
                    string id = (string)Ui.Get(p, "Id");
                    if (id == "anna") Ui.Set(p, "Name", "Zoë Ångström");
                    if (id == "ben") Ui.Set(p, "Name", "Zoë Ångströn");
                }
                Ui.Call(Ui.form, "RelabelPeople");
                Ui.Call(Ui.form, "UpdateAll");
            }); // harness-set names (a control pair)
            Thread.Sleep(500);
            Mapping("control pair");
            Ui.Ok(!Shown("anna").Contains("#") && !Shown("ben").Contains("#"), "QA01 control: names drawn differently get no ID (" + Shown("anna") + " / " + Shown("ben") + ")");
            Ui.Ok(PickerTexts().All(x => !x.Contains("#")), "QA01 control: the Person: list has no IDs (" + string.Join(" | ", PickerTexts()) + ")");
            Ui.Front();
            Ui.ToggleSide();
            Ui.Checkpoint("QA01/control-folded", "control pair, sidebar folded", Ui.Expect0(0, "ben", true), Ui.Observe, 0, true, false);
            Ui.ToggleSide();
        }

        // ------------------------------------------------------------ QA-04: both notices at the minimum window size
        static string Clearance()
        {
            return Ui.UI(() =>
            {
                var navs = ((IList)Ui.Get(Ui.form, "navs")).Cast<Control>().Where(n => n.Visible).ToList();
                var st = (Control)Ui.Get(Ui.form, "sideStatus");
                int bottom = navs.Max(n => n.RectangleToScreen(n.ClientRectangle).Bottom);
                int top = st.RectangleToScreen(st.ClientRectangle).Top;
                var adj = Ui.Walk(Ui.form).FirstOrDefault(c => c.Visible && (c.AccessibleName ?? "").Contains("Adjust"));
                return "menu bottom " + bottom + ", value card top " + top + ", clearance " + (top - bottom) + " px" + (adj != null ? "; Adjust mode button " + adj.RectangleToScreen(adj.ClientRectangle) : "") +
                    "; client " + Ui.form.ClientSize + ", window " + Ui.form.Size + ", minimum " + Ui.form.MinimumSize;
            });
        }

        static int ClearancePx() { var s = Clearance(); int i = s.IndexOf("clearance ") + 10; return int.Parse(s.Substring(i, s.IndexOf(" px") - i)); }

        static void Notices()
        {
            Ui.Front();
            Ui.UI(() => { Ui.form.WindowState = FormWindowState.Normal; Ui.form.Size = Ui.form.MinimumSize; }); // harness-set: the minimum window size
            Thread.Sleep(600);
            Ui.Note("QA04: dpi " + Ui.UI(() => { using (var g = Ui.form.CreateGraphics()) return g.DpiX; }) + " (real Windows scaling inside the Sandbox, not simulated)");
            var beta = Ui.UI(() => (Control)Ui.Get(Ui.form, "betaBanner"));
            var notice = Ui.UI(() => (Control)Ui.Get(Ui.form, "alarmNotice"));
            Ui.Ok(beta != null && notice != null && Ui.UI(() => beta.Visible && notice.Visible), "QA04: both notices are pending and shown");
            foreach (bool fold in new[] { false, true })
            {
                if (fold) Ui.ToggleSide();
                string c = Clearance();
                Ui.Note("QA04 both notices, " + (fold ? "folded" : "open") + ": " + c);
                Ui.Ok(ClearancePx() >= 0, "QA04 both notices, " + (fold ? "folded" : "open") + ": the menu stays clear of the value card (" + ClearancePx() + " px)");
                Ui.Checkpoint("QA04/both-" + (fold ? "folded" : "open"), "both notices, minimum size", Ui.Expect0(0, "main", fold), Ui.Observe, 0, true, false);
                if (fold) Ui.ToggleSide();
            }
            // "Got it" on the Public Beta notice, a real click
            var got = Ui.UI(() => Ui.Walk(beta).FirstOrDefault(x => x.Visible && x.Text.IndexOf("Got it", StringComparison.OrdinalIgnoreCase) >= 0));
            Ui.Ok(got != null, "QA04: the Public Beta notice has its Got it button");
            if (got != null) { var ck = Ui.PointerClick(got, "Public Beta Got it"); Ui.Finish(ck, got, null, 5000); Ui.Ok(ck.Delivered, "QA04: the click on Got it reached the button"); }
            Thread.Sleep(600);
            Ui.Ok(Ui.UI(() => beta.IsDisposed || !beta.Visible) && Ui.UI(() => notice.Visible), "QA04: the Public Beta notice is gone, the alarm notice stays");
            foreach (bool fold in new[] { false, true })
            {
                if (fold) Ui.ToggleSide();
                string c = Clearance();
                Ui.Note("QA04 one notice, " + (fold ? "folded" : "open") + ": " + c);
                Ui.Ok(ClearancePx() >= 0, "QA04 one notice, " + (fold ? "folded" : "open") + ": the menu stays clear of the value card (" + ClearancePx() + " px)");
                Ui.Checkpoint("QA04/one-" + (fold ? "folded" : "open"), "one notice, minimum size", Ui.Expect0(0, "main", fold), Ui.Observe, 0, true, false);
                if (fold) Ui.ToggleSide();
            }
        }

        // ------------------------------------------------------------ QA-06: long look-alike names keep their whole ID
        internal const string LongPrefix = "Dr. A&B Very long patient name for the clinic visit ";

        static object PickItem(int i) { return Ui.UI(() => ((ComboBox)Ui.Get(Ui.form, "personPick")).Items[i]); }

        /// <summary>What the closed Person: list draws for its chosen item (the app's own fitting, at the box's real size).</summary>
        static string ClosedText()
        {
            return Ui.UI(() =>
            {
                var pick = (ComboBox)Ui.Get(Ui.form, "personPick");
                var it = pick.SelectedItem;
                if (it == null || it.GetType().Name != "PersonItem" || Ui.Get(it, "Tag") == null) return (string)Ui.Get(it, "Text");
                var area = (Rectangle)Ui.Call(pick, "TextArea", new Rectangle(3, 3, pick.ClientSize.Width - 6, pick.ItemHeight), true);
                return (string)Ui.Call(pick.GetType(), "PersonText", it, pick.Font, area.Width);
            });
        }

        static void LongNames()
        {
            Ui.Front();
            Ui.UI(() => { Ui.form.WindowState = FormWindowState.Normal; Ui.form.Size = Ui.form.MinimumSize; }); // harness-set: the minimum window size
            Thread.Sleep(600);
            Ui.Note("QA06: dpi " + Ui.UI(() => { using (var g = Ui.form.CreateGraphics()) return g.DpiX; }) + "; window " + Ui.UI(() => Ui.form.Size) + " (minimum " + Ui.UI(() => Ui.form.MinimumSize) + ")");
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 280 && Ui.CurMg("ben") == 60, 20000), "QA06: Anna's 280 and Ben's 60 mg/dL arrived");
            Mapping("long names");
            var al = Aliases();
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa15f-aliases.txt"), al.Select(kv => (kv.Key == "" ? "main" : kv.Key) + "=" + kv.Value), new UTF8Encoding(false));
            string na = Ui.NameOf("anna"), nb = Ui.NameOf("ben");
            bool same = Ui.UI(() => (bool)Ui.Call(Ui.T("LabelLooks"), "Same", na, nb, Ui.Get(Ui.T("Theme"), "Base")));
            Ui.Note("QA06: this Windows draws the two long names the same in the app's font: " + same + " (real font, not simulated)");
            Ui.Ok(same, "QA06: the long names are drawn alike here, so IDs are needed (real missing-font case)");
            var widths = Ui.UI(() =>
            {
                var pick = (ComboBox)Ui.Get(Ui.form, "personPick");
                var area = (Rectangle)Ui.Call(pick, "TextArea", new Rectangle(3, 3, pick.ClientSize.Width - 6, pick.ItemHeight), true);
                return new[] { TextRenderer.MeasureText(na, pick.Font).Width, area.Width, pick.Width };
            });
            Ui.Note("QA06: full name " + widths[0] + " px wide; closed list text area " + widths[1] + " px; list " + widths[2] + " px");
            Ui.Ok(widths[0] > widths[1], "QA06: the original names are wider than the list");
            foreach (var who in new[] { "anna", "ben" })
            {
                int idx = who == "anna" ? 1 : 2;
                var it = PickItem(idx);
                string tag = Ui.UI(() => (string)Ui.Get(it, "Tag"));
                Ui.Ok(Ui.UI(() => it.GetType().Name) == "PersonItem" && tag == "#" + al[who], "QA06: the list's item for " + who + " carries its own ID apart from the name (" + tag + ")");
                Ui.ChoosePerson(idx);
                string vis = ClosedText();
                Ui.Note("QA06: " + who + " chosen: the closed list draws '" + vis + "'; heading person " + Ui.UI(() => (string)Ui.Get(Ui.form, "ViewName")).Length + " characters");
                Ui.Ok(vis.EndsWith(" #" + al[who]) || vis == "#" + al[who], "QA06: the closed list shows " + who + "'s whole ID (" + vis + ")");
                Ui.Checkpoint("QA06/" + who + "-closed", "Person: " + vis, Ui.Expect0(0, who, false), Ui.Observe, 0, true, false);
            }
            // the list open
            var pk = Ui.UI(() => (Control)Ui.Get(Ui.form, "personPick"));
            var ck = Ui.PointerClick(pk, "Person list"); Ui.Finish(ck, pk, null, 5000);
            Thread.Sleep(400);
            Capture("long-list-open");
            Ui.Press(0x1B); Thread.Sleep(300);
            // the folded sidebar for both
            Ui.ToggleSide();
            Ui.ChoosePerson(1);
            Ui.Checkpoint("QA06/anna-folded", "sidebar folded, Anna", Ui.Expect0(0, "anna", true), Ui.Observe, 0, true, false);
            Ui.ChoosePerson(2);
            Ui.Checkpoint("QA06/ben-folded", "sidebar folded, Ben", Ui.Expect0(0, "ben", true), Ui.Observe, 0, true, false);
            Ui.ToggleSide();
            // People
            Go(7);
            var titles = Ui.UI(() => Ui.Walk(Ui.Pages[7]).OfType<Label>().Where(l => l.Visible && l.Text.Contains("#")).Select(l => l.Text + " [" + l.Width + " of " + l.Parent.ClientSize.Width + " px]").ToList());
            Ui.Note("QA06: People page labels with an ID: " + string.Join(" | ", titles));
            Ui.Ok(titles.Any(x => x.Contains("#" + al["anna"])) && titles.Any(x => x.Contains("#" + al["ben"])), "QA06: the People page shows both IDs");
            Ui.Checkpoint("QA06/people", "People page", Ui.Expect0(7, "", false), Ui.Observe, 7, true, false);
            Go(0);
            // the overlay
            Ui.Ok(WaitFor(() => Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "OverlayForm" && f.Visible)), 5000), "QA06: the overlay is shown");
            Ui.UI(() => { var ov = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.GetType().Name == "OverlayForm"); if (ov != null) { ov.Left = 20; ov.Top = 420; Ui.Note("QA06: overlay moved into view (harness-set) at " + ov.Bounds); } });
            Thread.Sleep(400);
            Capture("long-overlay");
            // one silent synthetic alarm (visual only): Ben's line is not on the overlay, so the alarm opens its window
            Ui.UI(() =>
            {
                Ui.Set(Ui.S, "AlarmsEnabled", true); Ui.Set(Ui.S, "MultiOverlay", false);
                foreach (var r in Ui.Runners.Cast<object>()) Ui.Set(Ui.Get(r, "P"), "UseAlarms", true);
            }); // harness-set
            Thread.Sleep(31000);
            long tNext = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 500;
            foreach (var s in new[] { Ui.nsMain, Ui.nsAnna, Ui.nsBen }) s.ValueTime = tNext;
            Ui.nsMain.Mgdl = 110; Ui.nsAnna.Mgdl = 150; Ui.nsBen.Mgdl = 60;
            foreach (var id in new[] { "", "anna", "ben" }) { var w = id; new Thread(() => Ui.Poll(w)) { IsBackground = true }.Start(); } // harness-triggered poll
            bool alarm = WaitFor(() => Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Visible)), 15000);
            Ui.Ok(alarm, "QA06: a silent alarm window is shown for Ben");
            Thread.Sleep(600);
            var whoInfo = Ui.UI(() =>
            {
                var af = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.GetType().Name == "AlarmForm");
                var wl = af == null ? null : Ui.Walk(af).OfType<Label>().FirstOrDefault(l => l.Name == "who");
                return wl == null ? null : new[] { wl.Text, wl.AccessibleName ?? "", wl.Width.ToString(), af.Width.ToString(), wl.UseMnemonic.ToString() };
            });
            Ui.Note("QA06: alarm owner line '" + (whoInfo == null ? "-" : whoInfo[0]) + "', accessible '" + (whoInfo == null ? "-" : whoInfo[1]) + "', " + (whoInfo == null ? "" : whoInfo[2] + " px in a " + whoInfo[3] + " px window, mnemonic " + whoInfo[4]));
            Ui.Ok(whoInfo != null && whoInfo[0].EndsWith(" #" + al["ben"]) && whoInfo[0].Contains("&"), "QA06: the alarm names Ben with his whole ID and the literal &");
            List<string> sinks; lock (Ui.sink) sinks = Ui.sink.ToList();
            Ui.Note("QA06: notifications recorded (contained, not shown): " + string.Join(" || ", sinks.Skip(Math.Max(0, sinks.Count - 4))));
            Capture("long-alarm");
            Mapping("long names, alarm");
        }
    }
}
