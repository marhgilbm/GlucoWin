using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>The interactive scenarios (A–F of the Windows acceptance matrix) and the interactive regression tests.</summary>
    static partial class Ui
    {
        // ------------------------------------------------------------ dialogs: answered by the harness only as expected
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr l);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        internal static readonly Queue<string[]> answers = new Queue<string[]>(); // {text fragment, button text}
        internal static readonly List<string> dialogs = new List<string>();
        internal static readonly List<string> dialogBodies = new List<string>(); // the full text of each dialog (dialogs keeps a short record)
        static readonly HashSet<IntPtr> seenDialogs = new HashSet<IntPtr>();
        /// <summary>The next dialog must contain this text; it is answered with this button.</summary>
        internal static void Expect(string fragment, string button) { lock (answers) answers.Enqueue(new[] { fragment, button }); }
        /// <summary>Run once on the watcher thread when the next expected dialog is found, before it is answered (the dialog is
        /// still open, so the window thread is inside it). Used to make something happen exactly while a question is shown.</summary>
        internal static volatile Action BeforeAnswer;
        internal static void DialogWatcher()
        {
            uint me = (uint)Process.GetCurrentProcess().Id;
            while (true)
            {
                Thread.Sleep(120);
                var found = new List<IntPtr>();
                EnumWindows((h, l) =>
                {
                    uint pid; GetWindowThreadProcessId(h, out pid);
                    if (pid == me && IsWindowVisible(h) && h != hwnd && !seenDialogs.Contains(h))
                    {
                        var c = new StringBuilder(64); GetClassNameW(h, c, 64);
                        var ctl = Control.FromHandle(h);
                        bool msgBox = c.ToString() == "#32770";
                        bool winDlg = ctl is Form && ((Form)ctl).Modal;
                        if (msgBox || winDlg) found.Add(h);
                    }
                    return true;
                }, IntPtr.Zero);
                foreach (var h in found)
                {
                    seenDialogs.Add(h);
                    var text = new StringBuilder(); var buttons = new List<KeyValuePair<string, IntPtr>>();
                    EnumChildWindows(h, (k, l) =>
                    {
                        var t = new StringBuilder(1024); GetWindowText(k, t, 1024); var c = new StringBuilder(64); GetClassNameW(k, c, 64);
                        if (c.ToString().IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) >= 0) buttons.Add(new KeyValuePair<string, IntPtr>(t.ToString().Replace("&", ""), k));
                        else if (t.Length > 0) text.Append(t).Append(' ');
                        return true;
                    }, IntPtr.Zero);
                    string body = text.ToString().Trim();
                    string[] want = null;
                    lock (answers) if (answers.Count > 0 && body.IndexOf(answers.Peek()[0], StringComparison.OrdinalIgnoreCase) >= 0) want = answers.Dequeue();
                    string btn = want != null ? want[1] : buttons.Any(b => b.Key == "Cancel") ? "Cancel" : buttons.Any(b => b.Key == "No") ? "No" : "OK";
                    var target = buttons.FirstOrDefault(b => b.Key.Equals(btn, StringComparison.OrdinalIgnoreCase));
                    string rec = Ms().ToString("0") + " dialog '" + Short(body) + "' buttons [" + string.Join(", ", buttons.Select(b => b.Key)) + "] answered '" + btn + "'" + (want == null ? " (UNEXPECTED)" : "");
                    lock (dialogs) { dialogs.Add(rec); dialogBodies.Add(body); }
                    Note(rec);
                    if (want == null) { lock (log) fail++; }
                    if (want != null) { var ba = BeforeAnswer; BeforeAnswer = null; if (ba != null) { try { ba(); } catch (Exception ex) { Note("step before answering failed: " + ex.GetType().Name + ": " + ex.Message); lock (log) fail++; } } }
                    if (target.Value != IntPtr.Zero) PostMessage(target.Value, 0x00F5, IntPtr.Zero, IntPtr.Zero); // BM_CLICK
                }
            }
        }
        internal static int Dialogs { get { lock (dialogs) return dialogs.Count; } }

        // ------------------------------------------------------------ settings writes (WriteAtomic's temporary files)
        static FileSystemWatcher fsw; internal static int writeAttempts; internal static readonly List<double> writeTimes = new List<double>();
        internal static void WatchWrites()
        {
            fsw = new FileSystemWatcher(dataDir, "~settings.json.*.tmp") { NotifyFilter = NotifyFilters.FileName, IncludeSubdirectories = false };
            fsw.Created += (s, e) => { Interlocked.Increment(ref writeAttempts); lock (writeTimes) writeTimes.Add(Ms()); };
            fsw.EnableRaisingEvents = true;
        }
        internal static string SettingsHash() { var f = (string)Get(T("AppSettings"), "FilePath"); return File.Exists(f) ? CaptureCheck.Sha256File(f) : ""; }

        // ------------------------------------------------------------ timings
        internal static void Timing(string kind, string anim, string from, string to, Click ck)
        {
            var w = Worst(ck.Sent, Math.Max(ck.AnimDone, ck.Idle) + 100);
            Func<double, string> f = x => x < 0 ? "" : (x - ck.Sent).ToString("0");
            File.AppendAllText(Path.Combine(outDir, "timings.tsv"), string.Join("\t", new[] { runId, tag, kind, anim, from, to, f(ck.Down), f(ck.Clicked), f(ck.Done), f(ck.Paint), f(ck.Idle), f(ck.AnimDone), w[0].ToString("0"), w[1] > 0 ? "timeout" : "", w[2].ToString(), f(ck.TrPaint), f(ck.Correct) }) + Environment.NewLine);
        }
        internal static string Observe()
        {
            return UI(() =>
            {
                int cur = (int)Get(form, "current");
                bool folded = (bool)Get(S, "SideCollapsed");
                string who = "";
                if (cur == 0) { var id = (string)Call(T("MainForm"), "ViewId", Get(S, "DashPerson"), Runners.Cast<object>().Select(r => (string)Get(Get(r, "P"), "Id")).ToList(), Get(S, "MultiEnabled")); who = " \u00B7 " + (id == "" ? "main" : id); }
                return PageName(cur) + who + " \u00B7 " + (folded ? "folded" : "open");
            });
        }
        internal static string Expect0(int page, string who, bool folded) { return PageName(page) + (page == 0 ? " \u00B7 " + who : "") + " \u00B7 " + (folded ? "folded" : "open"); }

        /// <summary>A real click on a sidebar entry, measured.</summary>
        internal static Click NavClick(int tag, string kind)
        {
            int from = Current; var nav = Nav(tag); PaintTarget = tag;
            if (from == tag) kind = "same-page"; // a click on the page already shown: GlucoWin does nothing; never counted as a navigation
            ProfileStart();
            var ck = PointerClick(nav, "nav " + PageName(tag));
            ck.SamePage = from == tag;
            Finish(ck, nav, () => (int)Get(form, "current") == tag, from == tag ? 3000 : 30000);
            ProfileStop(kind + " " + PageName(from) + " \u2192 " + PageName(tag));
            Timing(kind, (bool)Get(T("Anim"), "Enabled") ? "on" : "off", PageName(from), PageName(tag), ck);
            Note(kind + " " + PageName(from) + " \u2192 " + PageName(tag) + ": " + ck + "; " + Gaps(ck.Sent, Math.Max(ck.AnimDone, ck.Idle) + 100));
            if (!ck.Delivered) Note("   the click was not delivered: under pointer " + ck.UnderPointer + ", foreground " + ck.Foreground + ", inputs accepted " + ck.Inputs + ", mouse capture " + ck.Capture + ", mouse down seen " + (ck.Down >= 0) + ", up seen " + (ck.Up >= 0) + "; target point " + ck.Target.X + "," + ck.Target.Y + "; " + Ui.LowLevelBetween(ck.Sent - 5, ck.Sent + 1000));
            return ck;
        }

        /// <summary>Chooses the person shown on the Dashboard with the real "Person:" list (pointer opens it, keys choose).</summary>
        internal static void ChoosePerson(int index)
        {
            var pick = UI(() => (Control)Get(form, "personPick"));
            var ck = PointerClick(pick, "Person list"); Finish(ck, pick, null, 5000);
            Thread.Sleep(250); Press(0x24); for (int i = 0; i < index; i++) Press(0x28); Press(0x0D);
            Thread.Sleep(300); UI(() => { });
        }
        internal static void ToggleSide()
        {
            var tg = UI(() => (Control)Get(form, "sideToggle"));
            var ck = PointerClick(tg, "sidebar toggle"); Finish(ck, tg, null, 5000);
            int last = -1; double end = Ms() + 3000;
            while (Ms() < end) { Thread.Sleep(60); int w = UI(() => ((Control)Get(form, "side")).Width); if (w == last) break; last = w; }
            Thread.Sleep(150);
        }

        // ------------------------------------------------------------ text editing through the real controls
        internal static void Clipboard(string text) { var t = new Thread(() => System.Windows.Forms.Clipboard.SetText(text)); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); }
        /// <summary>Scrolls the page with the real mouse wheel until the control is fully inside the visible part of the
        /// window (on the screen, above the taskbar) and is the window under its centre.</summary>
        internal static bool WheelTo(Control page, Control c)
        {
            var pc = Center(page);
            for (int i = 0; i < 80; i++)
            {
                var r = UI(() => c.RectangleToScreen(c.ClientRectangle));
                var view = UI(() => Rectangle.Intersect(page.RectangleToScreen(page.ClientRectangle), Screen.FromHandle(hwnd).WorkingArea));
                if (view.Contains(r) && WindowFromPoint(new Point(r.X + r.Width / 2, r.Y + r.Height / 2)) == UI(() => c.Handle)) return true;
                MoveTo(new Point(pc.X, Math.Min(pc.Y, view.Bottom - 20))); Thread.Sleep(30);
                var wh = new INPUT { type = 0 }; wh.u.mi.dwFlags = 0x0800; wh.u.mi.mouseData = unchecked((uint)(r.Bottom > view.Bottom ? -120 : 120)); Send(wh);
                Thread.Sleep(80); UI(() => { });
            }
            return false;
        }
        internal static TextBox NameBox(Control page, string current) { return UI(() => Walk(page).OfType<TextBox>().FirstOrDefault(t => t.Visible && t.Text == current)); }
        /// <summary>Replaces a text box's text with real input: pointer click, End, Shift+Home, then typing or Ctrl+V.</summary>
        internal static bool ReplaceText(Control page, TextBox box, string text, bool paste)
        {
            if (!WheelTo(page, box)) { Note("the text box could not be scrolled into view"); return false; }
            var ck = PointerClick(box, "text box"); Finish(ck, box, null, 5000);
            Press(0x23); ShiftChord(0x24); Thread.Sleep(100);
            var sel = UI(() => new[] { box.SelectionStart, box.SelectionLength, box.Text.Length });
            Note("selection after End, Shift+Home: " + sel[0] + "+" + sel[1] + " of " + sel[2] + " (real keys, no harness-assisted selection)");
            if (sel[1] != sel[2]) { Note("not everything was selected"); return false; }
            if (paste) { Clipboard(text); Chord(0x11, 0x56); } else TypeText(text);
            double end = Ms() + 5000; while (Ms() < end && UI(() => box.Text) != text) Thread.Sleep(30);
            UI(() => { });
            return UI(() => box.Text) == text;
        }
        internal static Control SaveButton(Control page)
        {
            return UI(() => Walk(page).Where(c => c.GetType().Name == "FlatBtn" && c.Text == "Save and connect" && c.Visible).LastOrDefault());
        }
        internal static object DraftOf(string id) { return UI(() => { var d = (IList)Get(Get(form, "pg"), "peopleDraft"); return d == null ? null : d.Cast<object>().FirstOrDefault(x => (string)Get(x, "Id") == id); }); }

        internal static string Rep(string u, int n) { var sb = new StringBuilder(); while (sb.Length < n) sb.Append(u); return sb.ToString(0, n); }
        internal static string Exact(string u, int n) { var s = Rep(u, n - 1).TrimEnd(); return (s + Rep("Z", n)).Substring(0, n); }
    }

    static class Phases
    {
        internal static void Run(string ph)
        {
            new Thread(Ui.DialogWatcher) { IsBackground = true }.Start();
            Ui.WatchWrites();
            switch (ph)
            {
                case "cold": Cold(); break;
                case "warm": Warm(); break;
                case "selftest-fail": Ui.Ok(false, "deliberate failure: the harness must exit unsuccessfully"); break;
                default: if (!PhasesRc.Run(ph) && !PhasesQa15.Run(ph)) PhasesMore.Run(ph); break;
            }
        }

        /// <summary>A — target and capture (first cold run only), then B — the cold navigation sequence of a fresh process.</summary>
        static void Cold()
        {
            Ui.Front();
            var fg = Ui.GetForegroundWindow();
            Ui.Ok(fg == Ui.hwnd, "GlucoWin's window is the foreground window before any input (" + Ui.Describe(fg) + ")");
            var fb = Ui.UI(() => Ui.form.Bounds); var wa = Screen.FromHandle(Ui.hwnd).WorkingArea;
            Ui.Ok(wa.Contains(fb), "UI-01: the window " + fb + " opens inside the work area " + wa + " (nothing of it behind the taskbar)");
            var sideFit = Ui.UI(() => { var nv = ((IList)Ui.Get(Ui.form, "navs")).Cast<Control>().ToList(); var st = (Control)Ui.Get(Ui.form, "sideStatus"); return new[] { nv.Max(b => b.Bottom), st.Top, nv[0].Height }; });
            Ui.Ok(sideFit[0] <= sideFit[1], "sidebar: the menu (rows of " + sideFit[2] + " px) ends at " + sideFit[0] + ", above the value card at " + sideFit[1] + " (it does not cover the person caption)");
            Ui.Checkpoint("B/start", "fresh start", Ui.Expect0(0, "main", false), Ui.Observe, 0, false, false);
            if (Ui.opts.ContainsKey("capture"))
            {
                string[] ids = { "main", "anna", "ben" };
                foreach (bool folded in new[] { false, true })
                {
                    if (folded) Ui.ToggleSide();
                    for (int i = 0; i < 3; i++)
                    {
                        Ui.ChoosePerson(i);
                        Ui.Checkpoint("A/" + ids[i] + (folded ? "-folded" : "-open"), "Person: " + ids[i], Ui.Expect0(0, ids[i], folded), Ui.Observe, 0, i > 0 || folded, false);
                    }
                }
                Ui.ToggleSide(); Ui.ChoosePerson(0);
                Ui.Checkpoint("A/main-again", "back to Main, sidebar open", Ui.Expect0(0, "main", false), Ui.Observe, 0, true, false);
                // QA-01 negative: the harness's own window in front of GlucoWin must be rejected
                Form decoy = null;
                var t = new Thread(() =>
                {
                    decoy = new Form { Text = "GlucoWinUi harness (decoy)", BackColor = Color.FromArgb(12, 12, 12), StartPosition = FormStartPosition.Manual, TopMost = true,
                        Bounds = new Rectangle(fb.X + 60, fb.Y + 60, fb.Width - 120, fb.Height - 120) };
                    decoy.Controls.Add(new Label { Text = "C:\\GlucoWinTest\\GlucoWinUi.exe", ForeColor = Color.Silver, AutoSize = true, Location = new Point(8, 8), Font = new Font("Consolas", 10) });
                    Application.Run(decoy);
                });
                t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
                Thread.Sleep(1200);
                Ui.Checkpoint("negative/decoy-in-front", "the harness's own window in front of GlucoWin", Ui.Expect0(0, "main", false), Ui.Observe, 0, false, true);
                decoy.Invoke(new Action(decoy.Close)); Thread.Sleep(400);
                Ui.Front();
                Ui.Checkpoint("A/restored", "decoy closed, GlucoWin in front again", Ui.Expect0(0, "main", false), Ui.Observe, 0, false, false);
            }
            // B: General -> Dashboard -> People -> Dashboard, from a fresh start
            int[] seq = { 6, 0, 7, 0 };
            for (int k = 0; k < seq.Length; k++)
            {
                var ck = Ui.NavClick(seq[k], k < 3 ? "cold" : "cold-return");
                Ui.Ok(ck.Delivered, "B cold: the click on " + Ui.PageName(seq[k]) + " reached the sidebar entry");
                Ui.Checkpoint("B/" + k + "-" + Ui.PageName(seq[k]).ToLowerInvariant().Replace(" ", ""), "click " + Ui.PageName(seq[k]), Ui.Expect0(seq[k], "main", false), Ui.Observe, seq[k], true, false);
            }
        }

        /// <summary>B — warm navigation, at least 20 rounds with animations on and off.</summary>
        static void Warm()
        {
            int rounds = Ui.opts.ContainsKey("rounds") ? int.Parse(Ui.opts["rounds"]) : 20;
            Ui.Front();
            Ui.NavClick(6, "first"); Ui.NavClick(0, "first"); Ui.NavClick(7, "first"); Ui.NavClick(0, "first");
            foreach (bool anim in new[] { true, false })
            {
                Ui.UI(() => { Ui.Set(Ui.T("Anim"), "Enabled", anim); Ui.Set(Ui.S, "UiAnimations", anim); });
                string a = anim ? "on" : "off";
                int[] seq = { 6, 0, 7, 0 };
                for (int r = 0; r < rounds; r++)
                    for (int k = 0; k < seq.Length; k++)
                    {
                        var ck = Ui.NavClick(seq[k], "warm");
                        if (!ck.Delivered) Ui.Ok(false, "warm: click on " + Ui.PageName(seq[k]) + " delivered");
                        if (r == 0 || r == rounds - 1)
                            Ui.Checkpoint("B-warm-" + a + "/" + r + "-" + k, "click " + Ui.PageName(seq[k]) + ", animations " + a, Ui.Expect0(seq[k], "main", false), Ui.Observe, seq[k], true, false);
                    }
            }
            Ui.Note("after warm navigation: " + Ui.Resources());
        }
    }
}
