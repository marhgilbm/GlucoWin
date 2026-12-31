using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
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
                case "qa15e-edge": Edge(); return true;
                case "qa15o-overlap": Overlap(); return true;
                case "qa15i-identity": Identity(); return true;
                case "qa15r-release": Release(); return true;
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
            if (what == "qa15long" || what == "qa15edge")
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
                if (what == "qa15edge") Ui.Set(Ui.S, "OvShowChart", true); // QA-07: the mini chart on, to click a row
            }
            if (what == "qa15overlap" || what == "qa15identity")
            {
                // harness-set (QA-08/QA-09): two readable names with the same long ASCII prefix and different last words; the
                // overlay at (275, 281) with the mini chart; only the main line on it at first; alarms silent (visual only)
                foreach (var p in Ui.People.Cast<object>())
                {
                    string id = (string)Ui.Get(p, "Id");
                    if (id == "anna") Ui.Set(p, "Name", OverlapPrefix + "Morning");
                    if (id == "ben") Ui.Set(p, "Name", OverlapPrefix + "Evening");
                }
                Ui.Set(Ui.S, "OvX", 275); Ui.Set(Ui.S, "OvY", 281);
                Ui.Set(Ui.S, "OvShowChart", true); Ui.Set(Ui.S, "MultiOverlay", what == "qa15identity"); Ui.Set(Ui.S, "AlarmSilent", true);
            }
            if (what == "qa15release")
            {
                // harness-set (QA-10A/QA-11A): Anna and Ben alike at both ends (only the middle differs), so a shortened name
                // needs its ID on the overlay and in an alarm window; 15 more people with the same long start and their own last
                // word; everyone on the overlay (no mini chart); alarms with sound (the harness's sound player only records them),
                // so each alarm opens its window even though the overlay shows its person; each window kept 10 minutes
                foreach (var p in Ui.People.Cast<object>())
                {
                    string id = (string)Ui.Get(p, "Id");
                    if (id == "anna") Ui.Set(p, "Name", OverlapPrefix + "Morning group, " + OverlapPrefix + "end");
                    if (id == "ben") Ui.Set(p, "Name", OverlapPrefix + "Evening group, " + OverlapPrefix + "end");
                }
                Ui.nsAnna.Mgdl = 110; Ui.nsBen.Mgdl = 110; // the same start for both, so their overlay rows (value and change) match
                extra = new FakeNs[ExtraWords.Length];
                for (int i = 0; i < extra.Length; i++)
                {
                    extra[i] = new FakeNs(17590 + i, 110, Ui.Ms);
                    var pc = Activator.CreateInstance(Ui.T("PersonConfig"));
                    Ui.Set(pc, "Id", "x" + i); Ui.Set(pc, "Name", OverlapPrefix + ExtraWords[i]); Ui.Set(pc, "Source", "nightscout");
                    Ui.Set(pc, "NsUrl", extra[i].Url); Ui.Set(pc, "Enabled", true); Ui.Set(pc, "UseAlarms", false);
                    Ui.People.Add(pc);
                }
                Ui.Set(Ui.S, "OvX", 20); Ui.Set(Ui.S, "OvY", 20);
                Ui.Set(Ui.S, "OvShowChart", false); Ui.Set(Ui.S, "MultiOverlay", true); Ui.Set(Ui.S, "AlarmSilent", false);
                // 18 long rows cover most of the screen: the overlay's own "let clicks pass through" setting, so pointer clicks
                // reach the sidebar and the alarm window under it
                Ui.Set(Ui.S, "OvClickThrough", true);
                foreach (var a in ((IEnumerable)Ui.Get(Ui.S, "Alarms")).Cast<object>()) Ui.Set(a, "SoundSec", 600);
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
        // ------------------------------------------------------------ QA-07 and the alarm accessible name (v2.10.15 edge)
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Ui.WRECT r);
        [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);

        static Form Ov() { return Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.GetType().Name == "OverlayForm"); }

        /// <summary>The overlay as Windows has it (GetWindowRect), its transparent effect margin, the visible box inside it, the
        /// usable area of its monitor and the saved spot, in memory and in settings.json: logged and returned.</summary>
        static Rectangle Geo(string when, out Rectangle area)
        {
            var h = Ui.UI(() => Ov().Handle);
            Ui.WRECT r; GetWindowRect(h, out r);
            int m = Ui.UI(() => (int)Ui.Get(Ov(), "fxMargin"));
            int sx = Ui.UI(() => (int)Ui.Get(Ui.S, "OvX")), sy = Ui.UI(() => (int)Ui.Get(Ui.S, "OvY"));
            var wa = Screen.FromPoint(new Point(sx, sy)).WorkingArea;
            string js = File.ReadAllText(Path.Combine(Ui.dataDir, "settings.json"));
            string fx = System.Text.RegularExpressions.Regex.Match(js, "\"OvX\":\\s*(-?\\d+)").Groups[1].Value, fy = System.Text.RegularExpressions.Regex.Match(js, "\"OvY\":\\s*(-?\\d+)").Groups[1].Value;
            var win = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
            var box = Rectangle.FromLTRB(r.L + m, r.T + m, r.R - m, r.B - m);
            string row = when + "\t" + win + "\t" + m + "\t" + box + "\t" + wa + "\t" + sx + "," + sy + "\t" + fx + "," + fy;
            File.AppendAllText(Path.Combine(Ui.outDir, "qa07-geometry.tsv"), row + Environment.NewLine, new UTF8Encoding(false));
            Ui.Note("QA07 " + when + ": window " + win + ", effect margin " + m + ", visible box " + box + ", work area " + wa + ", saved spot " + sx + "," + sy + " (settings.json " + fx + "," + fy + ")");
            area = wa;
            return box;
        }

        static void Mouse(uint flags) { var i = new Ui.INPUT { type = 0 }; i.u.mi.dwFlags = flags; Ui.Send(i); }

        /// <summary>The centre of a person's line on the overlay, on the screen ("" the main line).</summary>
        static Point RowPoint(string id)
        {
            return Ui.UI(() =>
            {
                var ov = Ov();
                foreach (var o in (IEnumerable)Ui.Get(ov, "rowHits"))
                {
                    var rect = (RectangleF)o.GetType().GetProperty("Key").GetValue(o, null);
                    if ((string)o.GetType().GetProperty("Value").GetValue(o, null) == id)
                    {
                        Ui.WRECT w; GetWindowRect(ov.Handle, out w); // where Windows has the window (WinForms' Left can be stale)
                        return new Point(w.L + (int)(rect.Left + rect.Width / 2), w.T + (int)(rect.Top + rect.Height / 2));
                    }
                }
                return Point.Empty;
            });
        }

        /// <summary>The name screen readers get for a window, read through Windows: MSAA (oleacc) and UI Automation.</summary>
        static string[] Spoken(IntPtr h)
        {
            string msaa, uia;
            try
            {
                var iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"); object o;
                int hr = AccessibleObjectFromWindow(h, 0xFFFFFFFC, ref iid, out o);
                msaa = hr != 0 || o == null ? "(hr " + hr + ")" : (string)o.GetType().InvokeMember("accName", BindingFlags.GetProperty, null, o, new object[] { 0 });
            }
            catch (Exception ex) { msaa = "(" + ex.GetType().Name + ")"; }
            try
            {
                var ua = Assembly.Load("UIAutomationClient, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
                var at = ua.GetType("System.Windows.Automation.AutomationElement");
                var el = at.GetMethod("FromHandle").Invoke(null, new object[] { h });
                var cur = at.GetProperty("Current").GetValue(el, null);
                uia = (string)cur.GetType().GetProperty("Name").GetValue(cur, null);
            }
            catch (Exception ex) { uia = "(" + ex.GetType().Name + ")"; }
            return new[] { msaa ?? "(null)", uia ?? "(null)" };
        }

        static void Edge()
        {
            Ui.Front();
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 280 && Ui.CurMg("ben") == 60, 20000), "QA07: Anna's 280 and Ben's 60 mg/dL arrived");
            Mapping("edge start");
            var al = Aliases();
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa15e-aliases.txt"), al.Select(kv => (kv.Key == "" ? "main" : kv.Key) + "=" + kv.Value), new UTF8Encoding(false));
            Ui.Note("QA07: dpi " + Ui.UI(() => { using (var g = Ui.form.CreateGraphics()) return g.DpiX; }) + "; screen " + Screen.PrimaryScreen.Bounds + "; work area " + Screen.PrimaryScreen.WorkingArea);
            Ui.Ok(WaitFor(() => Ui.UI(() => Ov() != null && Ov().Visible), 5000), "QA07: the overlay is shown");
            Thread.Sleep(1500);
            // A. at the edge: nothing moves the overlay but the app (no harness positioning anywhere in this phase)
            Rectangle wa;
            var b0 = Geo("first display", out wa);
            Capture("edge-start");
            Ui.Ok(wa.Contains(b0), "QA07: on first display the visible overlay " + b0 + " is inside the work area " + wa);
            Ui.Ok(b0.Width > 1518 - 1240, "QA07: the overlay is wider than the room right of the saved spot (" + b0.Width + " px), so it had to move in");
            Ui.Ok(Ui.UI(() => (int)Ui.Get(Ui.S, "OvX")) == 1240 && Ui.UI(() => (int)Ui.Get(Ui.S, "OvY")) == 600, "QA07: the saved spot is still 1240,600");
            Ui.UI(() => Ui.Call(Ov(), "Render")); Thread.Sleep(800); // harness-triggered redraw (the app redraws the same way every 30 s)
            var b1 = Geo("after a redraw", out wa);
            Capture("edge-redraw");
            Ui.Ok(b1 == b0, "QA07: the next redraw keeps it in the same place");
            // content change: Show everyone off (one line), then on again (harness-set settings, the app places it)
            Ui.UI(() => { Ui.Set(Ui.S, "MultiOverlay", false); Ui.Call(Ui.form, "SettingsChanged", false); }); Thread.Sleep(1000);
            var b2 = Geo("everyone off (harness-set)", out wa);
            Capture("edge-one-line");
            Ui.Ok(b2.Location == new Point(1240, 600) && wa.Contains(b2), "QA07: smaller again, it returns to the saved spot (" + b2.Location + ")");
            Ui.UI(() => { Ui.Set(Ui.S, "MultiOverlay", true); Ui.Call(Ui.form, "SettingsChanged", false); }); Thread.Sleep(1000);
            var b3 = Geo("everyone on again (harness-set)", out wa);
            Capture("edge-everyone-again");
            Ui.Ok(b3 == b0 && wa.Contains(b3), "QA07: wider again, it moves in the same way (" + b3 + ")");
            // a real click on Ben's shifted line chooses his chart and writes no position
            var pb = RowPoint("ben");
            Ui.Note("QA07: Ben's line on the overlay is at " + pb);
            Ui.MoveTo(pb); Thread.Sleep(150); Mouse(2); Thread.Sleep(80); Mouse(4); Thread.Sleep(1200);
            var b4 = Geo("after a click on Ben's line", out wa);
            Capture("edge-chart-ben");
            Ui.Ok(Ui.UI(() => (string)Ui.Get(Ui.S, "OvChartPerson")) == "ben", "QA07: the click chose Ben's mini chart");
            Ui.Ok(b4 == b0 && Ui.UI(() => (int)Ui.Get(Ui.S, "OvX")) == 1240 && Ui.UI(() => (int)Ui.Get(Ui.S, "OvY")) == 600, "QA07: the click moved nothing and wrote no position");
            // one deliberate drag by the main line
            var pm = RowPoint("");
            var to = new Point(pm.X - 500, pm.Y - 300);
            Ui.MoveTo(pm); Thread.Sleep(150); Mouse(2); Thread.Sleep(150);
            for (int i = 1; i <= 10; i++) { Ui.MoveTo(new Point(pm.X + (to.X - pm.X) * i / 10, pm.Y + (to.Y - pm.Y) * i / 10)); Thread.Sleep(40); }
            Thread.Sleep(150); Mouse(4); Thread.Sleep(1200);
            var b5 = Geo("after a drag by (-500, -300)", out wa);
            int nx = Ui.UI(() => (int)Ui.Get(Ui.S, "OvX")), ny = Ui.UI(() => (int)Ui.Get(Ui.S, "OvY"));
            Ui.Ok(nx == b5.X && ny == b5.Y && nx < 1240, "QA07: the drag saved the new spot " + nx + "," + ny + " where it was dropped");
            Ui.UI(() => Ui.Call(Ov(), "Render")); Thread.Sleep(800);
            var b6 = Geo("dragged, after a redraw", out wa);
            Capture("edge-dragged");
            Ui.Ok(b6 == b5 && wa.Contains(b6), "QA07: the dragged spot survives a redraw");
            // B. a live alarm window's person label, read through Windows before and after a rename
            Ui.UI(() =>
            {
                Ui.Set(Ui.S, "AlarmsEnabled", true); Ui.Set(Ui.S, "MultiOverlay", false);
                foreach (var r in Ui.Runners.Cast<object>()) Ui.Set(Ui.Get(r, "P"), "UseAlarms", true);
                Ui.Call(Ui.form, "SettingsChanged", false);
            }); // harness-set
            Thread.Sleep(31000);
            long tNext = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 500;
            foreach (var s in new[] { Ui.nsMain, Ui.nsAnna, Ui.nsBen }) s.ValueTime = tNext;
            Ui.nsMain.Mgdl = 110; Ui.nsAnna.Mgdl = 150; Ui.nsBen.Mgdl = 60;
            foreach (var id in new[] { "", "anna", "ben" }) { var w = id; new Thread(() => Ui.Poll(w)) { IsBackground = true }.Start(); } // harness-triggered poll
            Ui.Ok(WaitFor(() => Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Visible)), 15000), "AX: a silent alarm window is shown for Ben");
            Thread.Sleep(800);
            var hs = Ui.UI(() =>
            {
                var af = Application.OpenForms.Cast<Form>().First(f => f.GetType().Name == "AlarmForm");
                var wl = Ui.Walk(af).OfType<Label>().First(l => l.Name == "who");
                return new[] { af.Handle, wl.Handle };
            });
            Func<string> shownText = () => Ui.UI(() => Control.FromHandle(hs[1]).Text);
            string t0 = shownText(); var s0 = Spoken(hs[1]);
            Ui.Note("AX before: alarm window 0x" + hs[0].ToString("X") + ", label 0x" + hs[1].ToString("X") + ": shown '" + t0 + "', MSAA '" + s0[0] + "', UI Automation '" + s0[1] + "'");
            Capture("edge-alarm-before");
            string full0 = Ui.NameOf("ben") + " #" + al["ben"];
            Ui.Ok(s0[0] == full0 && s0[1] == full0, "AX: before, Windows gives the whole name with Ben's ID (" + s0[0] + ")");
            // assisted rename: the person's name set by the harness, then the app's own settings path (People page Save does the same)
            Ui.UI(() =>
            {
                foreach (var p in Ui.People.Cast<object>()) if ((string)Ui.Get(p, "Id") == "ben") Ui.Set(p, "Name", "Ben & Co");
                Ui.Call(Ui.form, "SettingsChanged", false);
            });
            Ui.Ok(WaitFor(() => shownText() == "Ben & Co", 8000), "AX: the open alarm now shows the new name (" + shownText() + ")");
            var s1 = Spoken(hs[1]);
            var still = Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Handle == hs[0] && f.Visible));
            Ui.Note("AX after: alarm window 0x" + hs[0].ToString("X") + " still open " + still + ": shown '" + shownText() + "', MSAA '" + s1[0] + "', UI Automation '" + s1[1] + "'");
            Capture("edge-alarm-after");
            Ui.Ok(still, "AX: the same alarm window stayed open");
            Ui.Ok(s1[0] == "Ben & Co" && s1[1] == "Ben & Co", "AX: after, Windows gives only the new name, & as typed, no old ID");
            File.WriteAllLines(Path.Combine(Ui.outDir, "ax-readings.tsv"), new[] { "when\twindow\tlabel\tshown\tmsaa\tuia",
                "before\t0x" + hs[0].ToString("X") + "\t0x" + hs[1].ToString("X") + "\t" + t0 + "\t" + s0[0] + "\t" + s0[1],
                "after\t0x" + hs[0].ToString("X") + "\t0x" + hs[1].ToString("X") + "\t" + shownText() + "\t" + s1[0] + "\t" + s1[1] }, new UTF8Encoding(false));
            Mapping("edge end");
        }
        // ------------------------------------------------------------ QA-08 and QA-09 (v2.10.15 overlap)
        internal const string OverlapPrefix = "Alexandra Catherine Wellington-Smythe of the Northern Regional Diabetes Clinic, Paediatric Endocrinology Wing, Room 14, Continuous Glucose Monitoring Follow-up Group, Weekend and Holiday Cover, ";
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);

        /// <summary>Where each window is in Windows' order of top-level windows (0 = top), via EnumWindows.</summary>
        static int[] ZIndex(params IntPtr[] hs)
        {
            var all = new List<IntPtr>();
            EnumProc cb = (h, l) => { all.Add(h); return true; };
            EnumWindows(cb, IntPtr.Zero); GC.KeepAlive(cb);
            return hs.Select(h => all.IndexOf(h)).ToArray();
        }

        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        /// <summary>The visible top-level windows above this one, top first: handle, class and process id (native calls only).</summary>
        static string Above(IntPtr w)
        {
            var all = new List<IntPtr>();
            EnumProc cb = (h, l) => { all.Add(h); return true; };
            EnumWindows(cb, IntPtr.Zero); GC.KeepAlive(cb);
            int me = all.IndexOf(w); var parts = new List<string>();
            for (int i = 0; i < Math.Max(0, me); i++)
            {
                if (!IsWindowVisible(all[i])) continue;
                var sb = new StringBuilder(128); GetClassName(all[i], sb, 128); uint pid; GetWindowThreadProcessId(all[i], out pid);
                parts.Add(i + ":0x" + all[i].ToString("X") + " " + sb + (pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id ? " (this GlucoWin)" : " (pid " + pid + ")"));
            }
            return parts.Count == 0 ? "none" : string.Join("; ", parts);
        }

        /// <summary>New synthetic readings for main, Anna and Ben, half a second old, then each source polled once.</summary>
        static void Fresh(int main, int anna, int ben)
        {
            long tn = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 500;
            foreach (var s in new[] { Ui.nsMain, Ui.nsAnna, Ui.nsBen }) s.ValueTime = tn;
            Ui.nsMain.Mgdl = main; Ui.nsAnna.Mgdl = anna; Ui.nsBen.Mgdl = ben;
            foreach (var id in new[] { "", "anna", "ben" }) { var w = id; new Thread(() => Ui.Poll(w)) { IsBackground = true }.Start(); } // harness-triggered poll
        }

        static Rectangle WinRect(IntPtr h) { Ui.WRECT r; GetWindowRect(h, out r); return Rectangle.FromLTRB(r.L, r.T, r.R, r.B); }

        static void Trace(string when, IntPtr ov, IntPtr al)
        {
            var z = ZIndex(ov, al);
            Rectangle ro = WinRect(ov), ra = al == IntPtr.Zero ? Rectangle.Empty : WinRect(al), x = Rectangle.Intersect(ro, ra);
            int tick = Ui.UI(() => (int)Ui.Get(Ui.form, "tickCount"));
            string line = when + "\t" + tick + "\t0x" + ov.ToString("X") + "\t" + ro + "\t" + z[0] + "\t0x" + al.ToString("X") + "\t" + ra + "\t" + z[1] + "\t" + x;
            File.AppendAllText(Path.Combine(Ui.outDir, "qa08-zorder.tsv"), line + Environment.NewLine, new UTF8Encoding(false));
            Ui.Note("QA08 " + when + ": windows above the overlay: " + Above(ov));
            Ui.Note("QA08 " + when + ": tick " + tick + "; overlay 0x" + ov.ToString("X") + " " + ro + " at z " + z[0] + "; alarm 0x" + al.ToString("X") + " " + ra + " at z " + z[1] + "; overlap " + x);
        }

        static List<string[]> Fitted()
        {
            return Ui.UI(() =>
            {
                var r = new List<string[]>();
                var ln = Ui.Get(Ov(), "LastNames") as IEnumerable;
                if (ln != null) foreach (var x in ln)
                {
                    var lab = Ui.Get(x, "Label");
                    r.Add(new[] { (string)Ui.Get(x, "Id"), ((int)Ui.Get(x, "Room")).ToString(), (string)Ui.Get(lab, "Name"), (string)Ui.Get(lab, "Tag") ?? "", (string)Ui.Get(x, "Shown") });
                }
                return r;
            });
        }

        static void Overlap()
        {
            Ui.Front();
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 280 && Ui.CurMg("ben") == 60, 20000), "QA08: the synthetic readings arrived");
            var al = Aliases();
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa15o-aliases.txt"), al.Select(kv => (kv.Key == "" ? "main" : kv.Key) + "=" + kv.Value), new UTF8Encoding(false));
            Ui.Ok(WaitFor(() => Ui.UI(() => Ov() != null && Ov().Visible), 5000), "QA08: the overlay is shown");
            IntPtr ov = Ui.UI(() => Ov().Handle);
            // A. a stand-in alarm window for Ben (his line is not on the overlay) where the overlay is.
            // First the new readings with alarms still off (Anna 280 -> 150), so the only alarm afterwards is Ben's.
            Thread.Sleep(31000);
            Fresh(110, 150, 60);
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 150 && Ui.CurMg("ben") == 60 && Ui.CurMg("") == 110, 15000), "QA08: main 110, Anna 150, Ben 60 with alarms off");
            Ui.UI(() =>
            {
                Ui.Set(Ui.S, "AlarmsEnabled", true);
                foreach (var r in Ui.Runners.Cast<object>()) Ui.Set(Ui.Get(r, "P"), "UseAlarms", true);
                Ui.Call(Ui.form, "SettingsChanged", false);
            }); // harness-set
            Thread.Sleep(31000);
            Fresh(110, 150, 60); // the same values, newer: Ben is still low
            Ui.Ok(WaitFor(() => Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Visible)), 15000), "QA08: a silent alarm window is shown for Ben");
            Thread.Sleep(800);
            IntPtr alarm = Ui.UI(() => Application.OpenForms.Cast<Form>().First(f => f.GetType().Name == "AlarmForm" && f.Visible).Handle);
            Trace("alarm shown", ov, alarm);
            Capture("qa08-shown");
            var x0 = Rectangle.Intersect(WinRect(ov), WinRect(alarm));
            Ui.Ok(!x0.IsEmpty, "QA08: the overlay and the alarm window really overlap (" + x0 + ")");
            // wait for the app's own periodic topmost refresh (every 10 ticks) to happen at least once, plus a redraw
            int t0 = Ui.UI(() => (int)Ui.Get(Ui.form, "tickCount"));
            Ui.Ok(WaitFor(() => { int t = Ui.UI(() => (int)Ui.Get(Ui.form, "tickCount")); return t / 10 > t0 / 10 && t % 10 >= 1; }, 30000), "QA08: a periodic refresh (tickCount % 10 == 0) happened");
            Ui.UI(() => Ui.Call(Ov(), "Render")); Thread.Sleep(600); // harness-triggered redraw (the app also redraws every 2 ticks)
            Trace("after a periodic refresh and a redraw", ov, alarm);
            Capture("qa08-after-refresh");
            var z1 = ZIndex(ov, alarm);
            Ui.Ok(z1[1] >= 0 && z1[1] < z1[0], "QA08: Windows has the alarm window above the overlay (z " + z1[1] + " < " + z1[0] + ")");
            Ui.Ok(Ui.UI(() => Form.ActiveForm == null || Form.ActiveForm.GetType().Name != "OverlayForm"), "QA08: the overlay never became the active window");
            var before = WinRect(ov);
            // one normal pointer click on Stop (no window brought forward first)
            Ui.Ok(Ui.UI(() => { var f = Control.FromHandle(alarm) as Form; return f != null && !f.IsDisposed && f.Visible; }), "QA08: the same alarm window is still open before the click");
            var sb = Ui.UI(() =>
            {
                var b = Ui.Walk(Control.FromHandle(alarm)).First(c => c.GetType().Name == "FlatBtn" && c.Text == (string)Ui.Call(Ui.T("I18n"), "T", "Stop"));
                var r = b.RectangleToScreen(b.ClientRectangle);
                return Tuple.Create(b.Handle, new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
            });
            Ui.MoveTo(sb.Item2); Thread.Sleep(150);
            IntPtr under = WindowFromPoint(sb.Item2);
            Ui.Ok(under == sb.Item1, "QA08: the Stop button is what is under the pointer at " + sb.Item2 + " (0x" + under.ToString("X") + ")");
            Mouse(2); Thread.Sleep(80); Mouse(4);
            Ui.Ok(WaitFor(() => Ui.UI(() => !Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Visible)), 5000), "QA08: the alarm window closed");
            int t2 = Ui.UI(() => (int)Ui.Get(Ui.form, "tickCount"));
            WaitFor(() => Ui.UI(() => (int)Ui.Get(Ui.form, "tickCount")) / 10 > t2 / 10, 15000);
            Thread.Sleep(300);
            Trace("alarm closed, after a refresh", ov, IntPtr.Zero);
            Capture("qa08-closed");
            string js = File.ReadAllText(Path.Combine(Ui.dataDir, "settings.json"));
            Ui.Ok(WinRect(ov) == before && Ui.UI(() => Ov().Visible) && js.Contains("\"OvX\":275") && js.Contains("\"OvY\":281"), "QA08: the overlay is still shown where it was; saved spot 275,281");
            Ui.Note("QA08 overlay z after the alarm closed: " + ZIndex(ov)[0] + " (" + Above(ov) + ")");

            // B. both long names on the overlay with equal-width readings
            // the same step for both (+10 mg/dL) so the change and trend text are as wide: 100 -> 110 and 110 -> 120
            Thread.Sleep(31000);
            Fresh(110, 100, 110);
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 100 && Ui.CurMg("ben") == 110, 15000), "QA09: Anna 100 and Ben 110 mg/dL first");
            Thread.Sleep(31000);
            Fresh(110, 110, 120);
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 110 && Ui.CurMg("ben") == 120, 15000), "QA09: Anna 110 and Ben 120 mg/dL");
            Ui.UI(() => { Ui.Set(Ui.S, "AlarmsEnabled", false); Ui.Set(Ui.S, "MultiOverlay", true); Ui.Call(Ui.form, "SettingsChanged", false); }); // harness-set: show everyone
            Thread.Sleep(1200);
            // what the overlay compares and measures with: its text font at its size (Compose: 15 x scale x DPI)
            string font = Ui.UI(() => (string)Ui.Get(Ui.S, "OvFontText")); bool bold = Ui.UI(() => (bool)Ui.Get(Ui.S, "OvBoldText"));
            float size = Ui.UI(() => 15f * (int)Ui.Get(Ui.S, "OvScale") / 100f * (float)Ui.Get(Ui.T("OverlayForm"), "Dpi"));
            var fam = new FontFamily(string.IsNullOrEmpty(font) ? "Segoe UI" : font);
            int fst = (int)(bold && fam.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : fam.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold);
            Func<string, string> look = x => (string)Ui.Call(Ui.T("LabelLooks"), "PathLook", x, fam, fst, size);
            Func<string, int> measure = x => (int)Math.Ceiling((float)Ui.Call(Ui.T("OverlayForm"), "NameWidth", x, font, bold, size));
            var sp = ((Type)Ui.T("PeopleNames")).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).First(m => m.Name == "ShownParts" && m.GetParameters().Length == 3 && m.GetParameters()[2].ParameterType == typeof(Func<string, string>));
            var parts = Ui.UI(() => (IDictionary)sp.Invoke(null, new object[] { Ui.S, new List<string> { "", "anna", "ben" }, look }));
            var rows = Fitted();
            var tsv = new List<string> { "id\tprofile\talias\troom px\ttag at start\tone-by-one fit\tfinal shown" };
            var oneByOne = new Dictionary<string, string>();
            foreach (var r in rows)
            {
                string id = r[0];
                var lab = parts[id];
                string start = (string)Ui.Get(lab, "Tag") ?? "";
                string one = Ui.UI(() => (string)Ui.Call(Ui.T("OverlayForm"), "FitRowName", lab, measure, int.Parse(r[1])));
                oneByOne[id] = one;
                tsv.Add((id == "" ? "main" : id) + "\t" + Ui.NameOf(id) + "\t" + (al.ContainsKey(id) ? al[id] : "") + "\t" + r[1] + "\t" + start + "\t" + one + "\t" + r[4]);
                Ui.Note("QA09 " + (id == "" ? "main" : id) + ": room " + r[1] + " px; tag at start '" + start + "'; one by one '" + one + "'; shown '" + r[4] + "'");
            }
            Ui.Ok(rows.Count == 3 && rows.All(r => (string)Ui.Get(parts[r[0]], "Tag") == null), "QA09: no name had an ID before shortening (the full names differ)");
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa09-names.tsv"), tsv, new UTF8Encoding(false));
            Capture("qa09-names");
            var fa = rows.FirstOrDefault(r => r[0] == "anna"); var fb = rows.FirstOrDefault(r => r[0] == "ben");
            Ui.Ok(fa != null && fb != null && oneByOne["anna"] == oneByOne["ben"] && oneByOne["anna"].EndsWith("\u2026"), "QA09: shortened one by one, the two names would look the same ('" + oneByOne["anna"] + "')");
            Ui.Ok(fa != null && fa[4].EndsWith(" #" + al["anna"]) && fb[4].EndsWith(" #" + al["ben"]) && fa[4] != fb[4], "QA09: shown with each person's own whole ID ('" + (fa == null ? "" : fa[4]) + "' | '" + (fb == null ? "" : fb[4]) + "')");
            Ui.UI(() => Ui.Call(Ov(), "Render")); Thread.Sleep(600);
            var again = Fitted();
            Ui.Ok(again.Select(r => r[0] + "=" + r[4]).SequenceEqual(rows.Select(r => r[0] + "=" + r[4])), "QA09: the same labels after a redraw");
            var pa = RowPoint("anna");
            Ui.MoveTo(pa); Thread.Sleep(150); Mouse(2); Thread.Sleep(80); Mouse(4); Thread.Sleep(1200);
            Ui.Ok(Ui.UI(() => (string)Ui.Get(Ui.S, "OvChartPerson")) == "anna", "QA09: a click on Anna's line (" + pa + ") shows her mini chart");
            Capture("qa09-chart-anna");
            Mapping("overlap end");
        }

        static string I18nT(string s) { return Ui.UI(() => (string)Ui.Call(Ui.T("I18n"), "T", s)); }
        // ------------------------------------------------------------ QA-10 and QA-11 (v2.10.15 identity)
        static Rectangle Scr(Control c) { return Ui.UI(() => c.RectangleToScreen(c.ClientRectangle)); }

        static FakeNs[] extra = new FakeNs[0];
        static readonly string[] ExtraWords = { "Night", "Dawn", "Noon", "Dusk", "Sunrise", "Sunset", "Midday", "Twilight", "Afternoon", "Lunchtime", "Daybreak", "Nightfall", "Weekday", "Weekend", "Holiday" };

        static IEnumerable<string> AllIds() { return new[] { "", "anna", "ben" }.Concat(Enumerable.Range(0, extra.Length).Select(i => "x" + i)); }

        /// <summary>A new reading for everyone (the extra people all get xmg), then a harness-triggered poll of each.</summary>
        static void FreshAll(int main, int anna, int ben, int xmg)
        {
            long tn = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 500;
            foreach (var s in new[] { Ui.nsMain, Ui.nsAnna, Ui.nsBen }.Concat(extra)) s.ValueTime = tn;
            Ui.nsMain.Mgdl = main; Ui.nsAnna.Mgdl = anna; Ui.nsBen.Mgdl = ben; foreach (var s in extra) s.Mgdl = xmg;
            foreach (var id in AllIds()) { var w = id; new Thread(() => Ui.Poll(w)) { IsBackground = true }.Start(); }
        }

        static string TagOf(string id) { return Ui.UI(() => (string)Ui.Call(Ui.T("FittedTags"), "Of", id)); }

        /// <summary>The People page headings of Anna, Ben and the extra people (the label controls and their text).</summary>
        static Dictionary<string, Label> Heads()
        {
            var r = new Dictionary<string, Label>();
            var labels = Ui.UI(() => Ui.Walk(Ui.form).OfType<Label>().Where(l => l.Text.StartsWith(OverlapPrefix) && l.Parent != null && l.Parent.GetType().Name == "Page").ToList());
            foreach (var id in AllIds().Where(x => x != ""))
            {
                string full = Ui.NameOf(id);
                var l = labels.FirstOrDefault(x => Ui.UI(() => x.Text) == full || Ui.UI(() => x.Text).StartsWith(full + "  #"));
                if (l != null) r[id] = l;
            }
            return r;
        }

        static void HeadsTo(string file, string when, Dictionary<string, Label> h)
        {
            var lines = h.Select(kv => when + "	" + kv.Key + "	" + Ui.NameOf(kv.Key) + "	" + (TagOf(kv.Key) ?? "") + "	" + Ui.UI(() => kv.Value.Text)).ToList();
            File.AppendAllLines(Path.Combine(Ui.outDir, file), lines, new UTF8Encoding(false));
        }

        /// <summary>QA-10A and QA-11A together: 17 people with long names alarm at once (one window, the others in a part that
        /// scrolls inside the work area), and the overlay's IDs leave and return on the People page with "Show everyone in the
        /// overlay" switched off and on, while the ID the open alarm window shows stays.</summary>
        static void Release()
        {
            Ui.Front();
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 110 && Ui.CurMg("ben") == 110 && Ui.CurMg("x14") == 110, 30000), "QA11A: the synthetic readings arrived for all 18");
            var al = Aliases();
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa15r-aliases.txt"), al.Select(kv => (kv.Key == "" ? "main" : kv.Key) + "=" + kv.Value), new UTF8Encoding(false));
            string tagA = "#" + al["anna"], tagB = "#" + al["ben"];
            // 1. everyone on the overlay with the same +10 step, so Anna's and Ben's rows are alike
            Thread.Sleep(31000);
            FreshAll(110, 100, 100, 100);
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 100 && Ui.CurMg("ben") == 100 && Ui.CurMg("x14") == 100, 15000), "QA11A: everyone at 100 mg/dL first");
            Thread.Sleep(31000);
            FreshAll(110, 110, 110, 110);
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 110 && Ui.CurMg("ben") == 110 && Ui.CurMg("x14") == 110, 15000), "QA11A: everyone at 110 mg/dL");
            Thread.Sleep(2000);
            var rows = Fitted();
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa11a-overlay-on.tsv"), rows.Select(r => string.Join("	", r)), new UTF8Encoding(false));
            Ui.Ok(TagOf("anna") == tagA && TagOf("ben") == tagB, "QA11A: the overlay added Anna's and Ben's IDs (" + TagOf("anna") + ", " + TagOf("ben") + ")");
            Ui.Ok(rows.Count >= 18, "QA11A: the overlay draws everyone (" + rows.Count + " names)");
            var tags1 = AllIds().ToDictionary(id => id, id => TagOf(id));
            Capture("qa11a-overlay-on");
            Go(7);
            Thread.Sleep(1500);
            var heads = Heads();
            Ui.Ok(heads.Count == 17, "QA11A: People shows a heading for each of the 17 people (" + heads.Count + ")");
            HeadsTo("qa11a-people.tsv", "1 overlay on", heads);
            Func<string, string> head = id => heads.ContainsKey(id) ? Ui.UI(() => heads[id].Text) : "";
            Ui.Ok(head("anna") == Ui.NameOf("anna") + "  " + tagA && head("ben") == Ui.NameOf("ben") + "  " + tagB, "QA11A: People shows both overlay IDs");
            if (heads.ContainsKey("anna")) Ui.UI(() => { var pg = heads["anna"].Parent as ScrollableControl; if (pg != null) pg.ScrollControlIntoView(heads["anna"]); }); // harness scroll
            Thread.Sleep(700);
            Capture("qa11a-people-on");

            // 2. alarms: Ben and the 15 others low (60), then Anna very low (50) last, so her window is the one shown; readings
            // first, alarms on after
            Thread.Sleep(31000);
            FreshAll(110, 110, 60, 60);
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 110 && Ui.CurMg("ben") == 60 && Ui.CurMg("x14") == 60, 15000), "QA10A: Anna 110, everyone else 60 mg/dL with alarms off");
            Ui.UI(() =>
            {
                Ui.Set(Ui.S, "AlarmsEnabled", true);
                foreach (var r in Ui.Runners.Cast<object>()) Ui.Set(Ui.Get(r, "P"), "UseAlarms", true);
                Ui.Call(Ui.form, "SettingsChanged", false);
            }); // harness-set
            Thread.Sleep(31000);
            FreshAll(110, 110, 60, 60);
            Ui.Ok(WaitFor(() => Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Visible)), 20000), "QA10A: an alarm window is shown for the low alarms");
            Thread.Sleep(4000);
            Thread.Sleep(27000);
            long ta = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 500;
            Ui.nsAnna.ValueTime = ta; Ui.nsAnna.Mgdl = 50; Ui.Poll("anna"); // harness-triggered poll of Anna only
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 50 && Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Visible
                && Ui.Walk(f).Any(c => c.Name == "who" && c.Text.Replace("\n", " ").Contains(" #" + al["anna"])))), 20000), "QA10A: Anna's very low alarm (the last) has the window");
            Thread.Sleep(3000); // the other alarms join the window's list
            IntPtr alarm = Ui.UI(() => Application.OpenForms.Cast<Form>().Last(f => f.GetType().Name == "AlarmForm" && f.Visible).Handle);
            int windows = Ui.UI(() => Application.OpenForms.Cast<Form>().Count(f => f.GetType().Name == "AlarmForm" && f.Visible));
            Ui.Ok(windows == 1, "QA10A: one alarm window for the 17 alarms (" + windows + ")");
            var info = Ui.UI(() =>
            {
                var af = (Form)Control.FromHandle(alarm);
                return Tuple.Create(Screen.FromHandle(alarm).WorkingArea, Ui.Walk(af).Where(c => c.Visible).ToList());
            });
            var area = info.Item1; var win = WinRect(alarm);
            var geo = new List<string> { "part	text	screen rectangle", "work area		" + area, "window (native)		" + win };
            Label who = null, oth = null; Panel box = null;
            foreach (var c in info.Item2)
            {
                geo.Add(c.GetType().Name + (c.Name != "" ? " " + c.Name : "") + "	" + Ui.UI(() => c.Text).Replace("\n", " | ") + "	" + Scr(c));
                if (c.Name == "who") who = (Label)c;
                if (c.Name == "others") oth = (Label)c;
                if (c.Name == "othersBox") box = (Panel)c;
            }
            Ui.Ok(box != null && oth != null, "QA10A: the other alarms have their own part");
            if (box == null || oth == null) { File.WriteAllLines(Path.Combine(Ui.outDir, "qa10a-geometry.tsv"), geo, new UTF8Encoding(false)); return; }
            var sc = Ui.UI(() => Tuple.Create(box.VerticalScroll.Visible, box.ClientSize, oth.PreferredSize, box.AccessibleName, oth.AccessibleName));
            geo.Add("others part: scroll bar " + sc.Item1 + ", visible " + sc.Item2 + ", list " + sc.Item3);
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa10a-geometry.tsv"), geo, new UTF8Encoding(false));
            Ui.Note("QA10A work area " + area + "; alarm window " + win + "; others part " + Scr(box) + " showing " + sc.Item2.Height + " of " + sc.Item3.Height + " px, scroll bar " + sc.Item1);
            Capture("qa10a-alarm-top");
            Ui.Ok(area.Contains(win), "QA10A: the alarm window " + win + " is inside the work area " + area);
            var boxR = Scr(box);
            foreach (var c in info.Item2.Where(c => c != oth && c.Parent != box && !(c is Panel && c != box)))
            {
                var rr = Scr(c);
                Ui.Ok(win.Contains(rr), "QA10A: " + c.GetType().Name + " '" + Ui.UI(() => c.Text).Replace("\n", " | ") + "' " + rr + " is inside the window");
                if (c != box) Ui.Ok(!rr.IntersectsWith(boxR), "QA10A: '" + Ui.UI(() => c.Text).Replace("\n", " | ") + "' is not covered by the other alarms");
            }
            Ui.Ok(sc.Item1 && sc.Item3.Height > sc.Item2.Height, "QA10A: the 16 other alarms are more than the space left, so their part scrolls (" + sc.Item2.Height + " of " + sc.Item3.Height + " px)");
            string full = Ui.UI(() => oth.Text);
            var lines = full.Split('\n');
            foreach (var id in AllIds().Where(x => x != "" && x != "anna"))
            {
                string nm = Ui.NameOf(id), word = id == "ben" ? null : ExtraWords[int.Parse(id.Substring(1))];
                Ui.Ok(word == null ? lines.Any(l => l.StartsWith(nm)) : lines.Count(l => l.Contains(word + " · ")) == 1, "QA10A: one line for " + (word ?? "Ben (his whole name: it shortens like Anna's)"));
            }
            Ui.Ok(sc.Item4 != null && sc.Item4.Contains(Ui.NameOf("ben")) && AllIds().Skip(3).All(id => sc.Item4.Contains(Ui.NameOf(id))), "QA10A: the part's accessible name lists every other alarm in full");
            string shown = who == null ? "" : Ui.UI(() => who.Text);
            Ui.Ok(shown.Replace("\n", " ").TrimEnd().EndsWith(" " + tagA), "QA10A: the window's owner is Anna with her ID ('" + shown.Replace("\n", " | ") + "')");
            foreach (var b in new[] { "Stop", "Snooze 30 min", "1 h", "2 h" })
            {
                var bt = info.Item2.FirstOrDefault(c => c.GetType().Name == "FlatBtn" && Ui.UI(() => c.Text) == (b.EndsWith(" h") ? b : (string)Ui.Call(Ui.T("I18n"), "T", b)));
                Ui.Ok(bt != null && win.Contains(Scr(bt)), "QA10A: the " + b + " button is whole in the window" + (bt == null ? "" : " " + Scr(bt)));
            }
            // scroll the list to its end with the real mouse wheel over it
            var mid = new Point(boxR.X + boxR.Width / 2, boxR.Y + boxR.Height / 2);
            Ui.MoveTo(mid); Thread.Sleep(150);
            Mouse(2); Thread.Sleep(80); Mouse(4); Thread.Sleep(300); // a plain click on the list first (it does nothing), so the window takes the wheel
            for (int i = 0; i < 12; i++) { var w = new Ui.INPUT { type = 0 }; w.u.mi.dwFlags = 0x0800; w.u.mi.mouseData = unchecked((uint)-120); Ui.Send(w); Thread.Sleep(60); }
            Thread.Sleep(400);
            int sv = Ui.UI(() => box.VerticalScroll.Value);
            var last = Ui.UI(() => { var r = box.RectangleToScreen(box.ClientRectangle); var lr = oth.RectangleToScreen(oth.ClientRectangle); return Tuple.Create(r, lr); });
            Ui.Ok(sv > 0 && last.Item2.Bottom <= last.Item1.Bottom + 2, "QA10A: the mouse wheel scrolls the list to its last alarm (scroll " + sv + ", list bottom " + last.Item2.Bottom + ", part bottom " + last.Item1.Bottom + ")");
            Capture("qa10a-alarm-scrolled");

            // 3. "Show everyone in the overlay" off: one row; Ben's overlay ID goes, Anna's stays (her alarm window shows it)
            var before = Heads();
            Ui.UI(() => { Ui.Set(Ui.S, "MultiOverlay", false); Ui.Call(Ui.form, "SettingsChanged", false); }); // harness-set
            Thread.Sleep(2500);
            var after = Heads();
            HeadsTo("qa11a-people.tsv", "2 overlay off, alarm open", after);
            Ui.Ok(Fitted().Count <= 1, "QA11A: the overlay draws no other people (" + Fitted().Count + " fitted names)");
            Ui.Ok(TagOf("ben") == null && !head("ben").Contains("#"), "QA11A: Ben's overlay ID left the People page ('" + head("ben").Substring(Math.Max(0, head("ben").Length - 10)) + "')");
            Ui.Ok(TagOf("anna") == tagA && head("anna").EndsWith("  " + tagA), "QA11A: Anna keeps her ID while her alarm window shows it");
            Ui.Ok(after.Count == before.Count && after.All(kv => before.ContainsKey(kv.Key) && ReferenceEquals(before[kv.Key], kv.Value)), "QA11A: the People page was updated in place (same heading controls)");
            Ui.Ok(AllIds().Skip(3).All(id => TagOf(id) == null), "QA11A: none of the 15 others has an ID");
            if (heads.ContainsKey("ben")) Ui.UI(() => { var pg = heads["ben"].Parent as ScrollableControl; if (pg != null) pg.ScrollControlIntoView(heads["ben"]); }); // harness scroll
            Thread.Sleep(700);
            Capture("qa11a-people-off");

            // 4. back on: both overlay IDs return
            Ui.UI(() => { Ui.Set(Ui.S, "MultiOverlay", true); Ui.Call(Ui.form, "SettingsChanged", false); }); // harness-set
            Thread.Sleep(2500);
            HeadsTo("qa11a-people.tsv", "3 overlay on again", Heads());
            // the overlay adds an ID only where its shortened names now look alike (the rows changed with the alarms): People must
            // show exactly those, plus Anna's from her open alarm window
            var rows4 = Fitted();
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa11a-overlay-on-again.tsv"), rows4.Select(r => string.Join("\t", r)), new UTF8Encoding(false));
            int back = 0, same = 0; var wrong = new List<string>();
            foreach (var r in rows4.Where(r => r[0] != ""))
            {
                string id = r[0], ov = string.IsNullOrEmpty(r[3]) ? null : r[3], want = ov ?? (id == "anna" ? tagA : null), h = head(id);
                if (TagOf(id) != want || (want != null ? !h.EndsWith("  " + want) : h.Contains("  #"))) wrong.Add(id + " overlay '" + ov + "' People '" + h.Substring(Math.Max(0, h.Length - 8)) + "'");
                if (ov != null) { back++; if (tags1.ContainsKey(id) && tags1[id] == ov) same++; }
            }
            Ui.Ok(wrong.Count == 0 && back >= 10, "QA11A: turned back on, People shows every ID the overlay adds again (" + back + " people) and Anna's alarm ID" + (wrong.Count > 0 ? "; wrong: " + string.Join("; ", wrong) : ""));
            Ui.Ok(same == back, "QA11A: each returning ID is the one the person had before (" + same + " of " + back + ")");
            Ui.Note("QA11A after turning back on: Anna " + TagOf("anna") + ", Ben '" + TagOf("ben") + "' (their rows now differ: alarm values)");
            Capture("qa11a-people-on-again");

            // 5. one real pointer click on Stop
            var sb = Ui.UI(() =>
            {
                var bt = Ui.Walk(Control.FromHandle(alarm)).First(c => c.GetType().Name == "FlatBtn" && c.Text == (string)Ui.Call(Ui.T("I18n"), "T", "Stop"));
                var r = bt.RectangleToScreen(bt.ClientRectangle);
                return Tuple.Create(bt.Handle, new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
            });
            Ui.MoveTo(sb.Item2); Thread.Sleep(150);
            Ui.Ok(WindowFromPoint(sb.Item2) == sb.Item1, "QA10A: the Stop button is under the pointer at " + sb.Item2);
            Mouse(2); Thread.Sleep(80); Mouse(4);
            Thread.Sleep(1500);
            Ui.Ok(Ui.UI(() => { try { return !Control.FromHandle(alarm).Visible; } catch { return true; } }), "QA10A: Stop closed that alarm window");
            Mapping("release end");
        }

        static void Identity()
        {
            Ui.Front();
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 280 && Ui.CurMg("ben") == 60, 20000), "QA11: the synthetic readings arrived");
            var al = Aliases();
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa15i-aliases.txt"), al.Select(kv => (kv.Key == "" ? "main" : kv.Key) + "=" + kv.Value), new UTF8Encoding(false));
            // 1. everyone on the overlay, the same +10 step for both so their rows are alike
            Thread.Sleep(31000);
            Fresh(110, 100, 110);
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 100 && Ui.CurMg("ben") == 110, 15000), "QA11: Anna 100 and Ben 110 mg/dL first");
            Thread.Sleep(31000);
            Fresh(110, 110, 120);
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 110 && Ui.CurMg("ben") == 120, 15000), "QA11: Anna 110 and Ben 120 mg/dL");
            Thread.Sleep(1500);
            var rows = Fitted();
            var fa = rows.FirstOrDefault(r => r[0] == "anna"); var fb = rows.FirstOrDefault(r => r[0] == "ben");
            string tagA = "#" + al["anna"], tagB = "#" + al["ben"];
            Ui.Ok(fa != null && fb != null && fa[3] == tagA && fb[3] == tagB && fa[4].EndsWith(" " + tagA) && fb[4].EndsWith(" " + tagB),
                "QA11: the overlay shortened both names and added their own IDs ('" + (fa == null ? "" : fa[4]) + "' | '" + (fb == null ? "" : fb[4]) + "')");
            var fitted = Ui.UI(() => new[] { "", "anna", "ben" }.Select(id => (string)Ui.Call(Ui.T("FittedTags"), "Of", id)).ToArray());
            Ui.Note("QA11 FittedTags: main '" + fitted[0] + "', anna '" + fitted[1] + "', ben '" + fitted[2] + "'");
            Capture("qa11-overlay");
            // 2. the People page through the sidebar
            Go(7);
            Thread.Sleep(1500);
            string fullA = Ui.NameOf("anna"), fullB = Ui.NameOf("ben");
            var heads = Ui.UI(() => Ui.Walk(Ui.form).OfType<Label>().Where(l => l.Text.StartsWith(OverlapPrefix) && l.Parent != null && l.Parent.GetType().Name == "Page" && l.Visible).ToList());
            var hA = heads.FirstOrDefault(l => Ui.UI(() => l.Text).StartsWith(fullA)); var hB = heads.FirstOrDefault(l => Ui.UI(() => l.Text).StartsWith(fullB));
            string tA = hA == null ? "" : Ui.UI(() => hA.Text), tB = hB == null ? "" : Ui.UI(() => hB.Text);
            Ui.Ok(tA == fullA + "  " + tagA, "QA11: People shows Anna's heading with her overlay ID ('" + tA + "')");
            Ui.Ok(tB == fullB + "  " + tagB, "QA11: People shows Ben's heading with his overlay ID ('" + tB + "')");
            var boxes = Ui.UI(() => Ui.Walk(Ui.form).OfType<TextBox>().Where(x => x.Text.StartsWith(OverlapPrefix)).Select(x => x.Text).ToList());
            Ui.Ok(boxes.Count == 2 && boxes.Contains(fullA) && boxes.Contains(fullB) && boxes.All(x => !x.Contains("#")), "QA11: the editable names are the full names, no ID in them (" + boxes.Count + ")");
            var mainHead = Ui.UI(() => Ui.Walk(Ui.form).OfType<Label>().Where(l => l.Text.StartsWith((string)Ui.Call(Ui.T("I18n"), "T", "Name of the main person"))).Select(l => l.Text).FirstOrDefault());
            Ui.Ok(mainHead != null && !mainHead.Contains("#"), "QA11: the main person (not shortened) has no ID ('" + mainHead + "')");
            var map = new List<string> { "id\tprofile name\talias\toverlay shown\toverlay tag\tPeople heading\teditable name" };
            map.Add("anna\t" + fullA + "\t" + al["anna"] + "\t" + (fa == null ? "" : fa[4]) + "\t" + (fa == null ? "" : fa[3]) + "\t" + tA + "\t" + boxes.FirstOrDefault(x => x == fullA));
            map.Add("ben\t" + fullB + "\t" + al["ben"] + "\t" + (fb == null ? "" : fb[4]) + "\t" + (fb == null ? "" : fb[3]) + "\t" + tB + "\t" + boxes.FirstOrDefault(x => x == fullB));
            map.Add("main\t" + Ui.NameOf("") + "\t" + al[""] + "\tMain\t\t" + mainHead + "\t");
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa11-mapping.tsv"), map, new UTF8Encoding(false));
            foreach (var h in new[] { hA, hB }.Where(x => x != null))
            {
                var hh = h;
                Ui.UI(() => { var pg = hh.Parent as ScrollableControl; if (pg != null) pg.ScrollControlIntoView(hh); }); // harness scroll
                Thread.Sleep(700);
                Capture(hh == hA ? "qa11-people-anna" : "qa11-people-ben");
            }
            // 3. one line on the overlay again, then only Ben's silent Low (Anna 150 first, alarms still off)
            Ui.UI(() => { Ui.Set(Ui.S, "MultiOverlay", false); Ui.Call(Ui.form, "SettingsChanged", false); }); // harness-set
            Thread.Sleep(31000);
            Fresh(110, 150, 60);
            Ui.Ok(WaitFor(() => Ui.CurMg("anna") == 150 && Ui.CurMg("ben") == 60 && Ui.CurMg("") == 110, 15000), "QA10: main 110, Anna 150, Ben 60 with alarms off");
            Ui.UI(() =>
            {
                Ui.Set(Ui.S, "AlarmsEnabled", true);
                foreach (var r in Ui.Runners.Cast<object>()) Ui.Set(Ui.Get(r, "P"), "UseAlarms", true);
                Ui.Call(Ui.form, "SettingsChanged", false);
            }); // harness-set
            Thread.Sleep(31000);
            Fresh(110, 150, 60);
            Ui.Ok(WaitFor(() => Ui.UI(() => Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Visible)), 15000), "QA10: a silent alarm window is shown for Ben");
            Thread.Sleep(900);
            IntPtr alarm = Ui.UI(() => Application.OpenForms.Cast<Form>().First(f => f.GetType().Name == "AlarmForm" && f.Visible).Handle);
            var info = Ui.UI(() =>
            {
                var af = (Form)Control.FromHandle(alarm);
                var all = Ui.Walk(af).Where(c => c.Visible && !(c is Panel)).ToList();
                return Tuple.Create(Screen.FromHandle(alarm).WorkingArea, all);
            });
            var area = info.Item1; var win = WinRect(alarm);
            var lines = new List<string> { "part\ttext\tscreen rectangle" , "work area\t\t" + area, "window (native)\t\t" + win };
            Label who = null;
            foreach (var c in info.Item2)
            {
                string txt = Ui.UI(() => c.Text).Replace("\n", " | ");
                var rr = Scr(c);
                lines.Add(c.GetType().Name + (c.Name != "" ? " " + c.Name : "") + "\t" + txt + "\t" + rr);
                if (c.Name == "who") who = (Label)c;
            }
            File.WriteAllLines(Path.Combine(Ui.outDir, "qa10-geometry.tsv"), lines, new UTF8Encoding(false));
            Ui.Note("QA10 work area " + area + "; alarm window " + win);
            Capture("qa10-alarm");
            Ui.Ok(area.Contains(win), "QA10: the alarm window " + win + " is inside the work area " + area);
            foreach (var c in info.Item2)
            {
                var rr = Scr(c);
                Ui.Ok(win.Contains(rr), "QA10: " + c.GetType().Name + " '" + Ui.UI(() => c.Text).Replace("\n", " | ") + "' " + rr + " is inside the window");
            }
            for (int i = 0; i < info.Item2.Count; i++)
                for (int j = i + 1; j < info.Item2.Count; j++)
                    if (Scr(info.Item2[i]).IntersectsWith(Scr(info.Item2[j]))) Ui.Ok(false, "QA10: '" + Ui.UI(() => info.Item2[i].Text) + "' and '" + Ui.UI(() => info.Item2[j].Text) + "' overlap");
            string shown = who == null ? "" : Ui.UI(() => who.Text);
            Ui.Ok(shown.Replace("\n", " ").TrimEnd().EndsWith("Evening") && !shown.Contains("Morning"), "QA10: the owner line ends in Evening ('" + shown.Replace("\n", " | ") + "')");
            var sp = who == null ? new[] { "", "" } : Spoken(Ui.UI(() => who.Handle));
            Ui.Note("QA10 owner: shown '" + shown.Replace("\n", " | ") + "', MSAA '" + sp[0] + "', UI Automation '" + sp[1] + "'");
            Ui.Ok(sp[0] == fullB && sp[1] == fullB, "QA10: Windows gives the whole name (" + sp[0] + ")");
            foreach (var b in new[] { "Stop", "Snooze 30 min", "1 h", "2 h" })
                Ui.Ok(info.Item2.Any(c => c.GetType().Name == "FlatBtn" && Ui.UI(() => c.Text) == (b.EndsWith(" h") ? b : (string)Ui.Call(Ui.T("I18n"), "T", b))), "QA10: the " + b + " button is shown");
            // one real pointer click on Stop
            var sb = Ui.UI(() =>
            {
                var bt = Ui.Walk(Control.FromHandle(alarm)).First(c => c.GetType().Name == "FlatBtn" && c.Text == (string)Ui.Call(Ui.T("I18n"), "T", "Stop"));
                var r = bt.RectangleToScreen(bt.ClientRectangle);
                return Tuple.Create(bt.Handle, new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
            });
            Ui.MoveTo(sb.Item2); Thread.Sleep(150);
            Ui.Ok(WindowFromPoint(sb.Item2) == sb.Item1, "QA10: the Stop button is under the pointer at " + sb.Item2);
            Mouse(2); Thread.Sleep(80); Mouse(4);
            Ui.Ok(WaitFor(() => Ui.UI(() => !Application.OpenForms.Cast<Form>().Any(f => f.GetType().Name == "AlarmForm" && f.Visible)), 5000), "QA10: the alarm window closed");
            Mapping("identity end");
        }
    }
}
