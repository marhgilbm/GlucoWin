using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// GlucoWin interactive Windows harness (PERF-01, UI-01, QA-01). Test tooling only, never shipped.
//
// It runs the newly built GlucoWin.exe's real main window in this process, in a disposable interactive Windows session
// (Windows Sandbox, networking off), with an isolated GLUCOWIN_DATA folder and synthetic people whose readings come from
// fake Nightscout servers on 127.0.0.1 through GlucoWin's normal source path. A driver thread uses real pointer and
// keyboard input (SendInput); a heartbeat thread measures how long the window takes to answer; every screenshot is the
// visible desktop, checked against GlucoWin's own rendering of its window and the expected page before it counts.
// Alarm sounds, balloons and PhoneBox messages go to timestamped test sinks; nothing is sent anywhere.
//
// Usage: GlucoWinUi.exe <GlucoWin.exe> <evidence folder> <data folder> <phase> <run id> [options]
// See tests\interactive\README.md.
namespace GlucoPC.Tests
{
    static partial class Ui
    {
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        internal static Assembly asm; internal static Form form; internal static object S; internal static Thread uiThread;
        internal static string outDir, dataDir, phase, tag, runId, exePath; internal static IntPtr hwnd;
        internal static StreamWriter log; internal static int pass, fail, blocked;
        internal static readonly Stopwatch clock = Stopwatch.StartNew();
        internal static double Ms() { return clock.Elapsed.TotalMilliseconds; }
        internal static readonly Dictionary<string, string> opts = new Dictionary<string, string>();

        // ------------------------------------------------------------ reporting
        internal static void Note(string s) { lock (log) { log.WriteLine(Ms().ToString("0").PadLeft(8) + "  " + s); log.Flush(); } }
        internal static bool Ok(bool c, string what) { lock (log) { if (c) pass++; else fail++; log.WriteLine(Ms().ToString("0").PadLeft(8) + (c ? "  PASS  " : "  FAIL  ") + what); log.Flush(); } return c; }
        internal static void Blocked(string what, string why) { lock (log) { blocked++; log.WriteLine(Ms().ToString("0").PadLeft(8) + "  BLOCKED  " + what + ": " + why); log.Flush(); } }

        // ------------------------------------------------------------ reflection on the built app
        internal static Type T(string n) { return asm.GetType("GlucoPC." + n, true); }
        internal static object Get(object o, string n)
        {
            var t = o is Type ? (Type)o : o.GetType(); var inst = o is Type ? null : o;
            for (var tt = t; tt != null; tt = tt.BaseType)
            {
                var p = tt.GetProperty(n, All | BindingFlags.DeclaredOnly); if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(inst, null);
                var f = tt.GetField(n, All | BindingFlags.DeclaredOnly); if (f != null) return f.GetValue(inst);
            }
            throw new MissingMemberException(t.Name + "." + n);
        }
        internal static void Set(object o, string n, object v)
        {
            var t = o is Type ? (Type)o : o.GetType(); var inst = o is Type ? null : o;
            for (var tt = t; tt != null; tt = tt.BaseType)
            {
                var p = tt.GetProperty(n, All | BindingFlags.DeclaredOnly); if (p != null && p.CanWrite) { p.SetValue(inst, v, null); return; }
                var f = tt.GetField(n, All | BindingFlags.DeclaredOnly); if (f != null) { f.SetValue(inst, v); return; }
            }
            throw new MissingMemberException(t.Name + "." + n);
        }
        internal static object Call(object o, string n, params object[] a)
        {
            var t = o is Type ? (Type)o : o.GetType(); var inst = o is Type ? null : o;
            return t.GetMethods(All).First(m => m.Name == n && m.GetParameters().Length == a.Length).Invoke(inst, a);
        }
        internal static T2 UI<T2>(Func<T2> f) { if (Exited) throw new ObjectDisposedException("main window (GlucoWin has exited)"); return (T2)form.Invoke(f); }
        internal static volatile bool ExitExpected, Exited; // tray phase: GlucoWin's own Exit ends the window loop
        internal static void UI(Action a) { if (Exited) throw new ObjectDisposedException("main window (GlucoWin has exited)"); form.Invoke(a); }
        internal static IEnumerable<Control> Walk(Control c) { foreach (Control k in c.Controls) { yield return k; foreach (var x in Walk(k)) yield return x; } }
        internal static IList People { get { return (IList)Get(S, "People"); } }
        internal static IList Runners { get { return (IList)Get(form, "people"); } }
        internal static object Runner(string id) { return Runners.Cast<object>().FirstOrDefault(r => (string)Get(Get(r, "P"), "Id") == id); }
        internal static int Current { get { return UI(() => (int)Get(form, "current")); } }
        internal static Control[] Pages { get { return UI(() => (Control[])Get(form, "pages")); } }
        internal static Control Nav(int tag) { return UI(() => ((IList)Get(form, "navs")).Cast<Control>().First(n => (int)n.Tag == tag)); }
        internal static object Pg { get { return UI(() => Get(form, "pg")); } }
        internal static bool PeopleDirty { get { return UI(() => (bool)Get(Get(form, "pg"), "peopleDirty")); } }
        internal static string Short(string s) { return s == null ? "null" : s.Length > 44 ? s.Substring(0, 22) + "…" + s.Substring(s.Length - 18) + " [" + s.Length + "]" : s; }
        internal static string ViewId()
        {
            return UI(() => (string)Call(T("MainForm"), "ViewId", Get(S, "DashPerson"), Runners.Cast<object>().Select(r => (string)Get(Get(r, "P"), "Id")).ToList(), Get(S, "MultiEnabled")));
        }
        internal static string NameOf(string id) { return UI(() => id == "" ? (string)Get(S, "MainName") : (string)Get(People.Cast<object>().First(p => (string)Get(p, "Id") == id), "Name")); }
        static readonly string[] PageNames = { "Dashboard", "Data source", "Display", "Overlay", "Appearance", "Alarms", "General", "People" };
        internal static string PageName(int i) { return i >= 0 && i < PageNames.Length ? PageNames[i] : "page " + i; }

        // ------------------------------------------------------------ real input
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] i, int size);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr res);
        [DllImport("user32.dll")] internal static extern uint GetGuiResources(IntPtr p, uint f);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetCapture();
        [DllImport("user32.dll")] static extern IntPtr GetFocus();
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out WRECT r);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [StructLayout(LayoutKind.Sequential)] internal struct WRECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] internal struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] internal struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] internal struct UNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] internal struct INPUT { public uint type; public UNION u; }
        internal static uint Send(params INPUT[] i) { return SendInput((uint)i.Length, i, Marshal.SizeOf(typeof(INPUT))); }
        static INPUT Key(ushort vk, bool up) { bool ext = vk >= 0x21 && vk <= 0x2E; var i = new INPUT { type = 1 }; i.u.ki.wVk = vk; i.u.ki.dwFlags = (up ? 2u : 0u) | (ext ? 1u : 0u); return i; }
        static INPUT Uni(char c, bool up) { var i = new INPUT { type = 1 }; i.u.ki.wScan = c; i.u.ki.dwFlags = 4u | (up ? 2u : 0u); return i; }
        internal static void Press(params ushort[] vks) { foreach (var vk in vks) { Send(Key(vk, false)); Send(Key(vk, true)); Thread.Sleep(30); } }
        internal static void Chord(ushort mod, ushort vk) { Send(Key(mod, false), Key(vk, false), Key(vk, true), Key(mod, true)); Thread.Sleep(40); }
        internal static void ShiftChord(ushort vk) { Send(Key(0x10, false), Key(vk, false), Key(vk, true), Key(0x10, true)); Thread.Sleep(40); }
        internal static void TypeText(string s) { foreach (char c in s) Send(Uni(c, false), Uni(c, true)); }
        internal static void MoveTo(Point p)
        {
            var vs = SystemInformation.VirtualScreen; var mv = new INPUT { type = 0 };
            mv.u.mi.dx = (int)Math.Round((p.X - vs.Left) * 65535.0 / (vs.Width - 1)); mv.u.mi.dy = (int)Math.Round((p.Y - vs.Top) * 65535.0 / (vs.Height - 1));
            mv.u.mi.dwFlags = 0x0001 | 0x8000 | 0x4000; Send(mv); SetCursorPos(p.X, p.Y);
        }
        // ------------------------------------------------------------ low-level mouse record (diagnostics only)
        // A WH_MOUSE_LL hook on its own thread records every button press and release Windows' input stack processes, with
        // the point and whether it was injected. It changes nothing and blocks nothing (the callback only appends and passes
        // the event on). It tells an undelivered click apart: lost before Windows processed it (no low-level event), or
        // processed by Windows but not received by GlucoWin's window (a low-level event, but no MouseDown).
        delegate IntPtr LLProc(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct MSLL { public Point pt; public uint data, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint msg; public IntPtr w, l; public uint time; public Point pt; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, LLProc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);
        internal struct LLEvent { public double Ms; public uint Msg; public Point Pt; public bool Injected; }
        static readonly List<LLEvent> llEvents = new List<LLEvent>();
        static LLProc llProc; static volatile bool llStarted; internal static volatile string LLStatus = "not started";
        internal static void StartLowLevelRecord()
        {
            if (llStarted) return; llStarted = true;
            var ready = new ManualResetEvent(false);
            var t = new Thread(() =>
            {
                llProc = (code, w, l) =>
                {
                    if (code >= 0)
                    {
                        uint m = (uint)w.ToInt64();
                        if (m == 0x201 || m == 0x202) // WM_LBUTTONDOWN, WM_LBUTTONUP
                        {
                            var s = (MSLL)Marshal.PtrToStructure(l, typeof(MSLL));
                            lock (llEvents) { llEvents.Add(new LLEvent { Ms = Ms(), Msg = m, Pt = s.pt, Injected = (s.flags & 1) != 0 }); if (llEvents.Count > 4000) llEvents.RemoveRange(0, 2000); }
                        }
                    }
                    return CallNextHookEx(IntPtr.Zero, code, w, l);
                };
                IntPtr hk = SetWindowsHookEx(14, llProc, GetModuleHandle(null), 0);
                LLStatus = hk == IntPtr.Zero ? "hook refused (error " + Marshal.GetLastWin32Error() + ")" : "recording";
                ready.Set();
                if (hk == IntPtr.Zero) return;
                MSG msg; while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) { }
            });
            t.IsBackground = true; t.Name = "low-level mouse record"; t.Start();
            ready.WaitOne(3000);
        }
        /// <summary>The low-level button events recorded from <paramref name="from"/> to <paramref name="to"/> (ms), described.</summary>
        internal static string LowLevelSummary() { int d, u; lock (llEvents) { d = llEvents.Count(e => e.Msg == 0x201); u = llEvents.Count(e => e.Msg == 0x202); } return LLStatus + ", " + d + " presses and " + u + " releases in the last " + (d + u) + " button events kept"; }
        /// <summary>QA-02: the low-level button events recorded from from to to (ms).</summary>
        internal static List<LLEvent> LowLevelEvents(double from, double to) { lock (llEvents) return llEvents.Where(e => e.Ms >= from && e.Ms <= to).ToList(); }
        internal static string LowLevelBetween(double from, double to)
        {
            List<LLEvent> got; lock (llEvents) got = llEvents.Where(e => e.Ms >= from && e.Ms <= to).ToList();
            if (got.Count == 0) return "low-level hook (" + LLStatus + ") recorded no button event";
            return "low-level hook recorded " + string.Join(", ", got.Select(e => (e.Msg == 0x201 ? "down" : "up") + " at +" + (e.Ms - from).ToString("0") + " ms (" + e.Pt.X + "," + e.Pt.Y + (e.Injected ? ", injected" : "") + ")"));
        }

        internal static Point Center(Control c) { return UI(() => { var r = c.RectangleToScreen(c.ClientRectangle); return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }); }
        internal static string Describe(IntPtr h)
        {
            if (h == IntPtr.Zero) return "nothing";
            var sb = new StringBuilder(128); GetClassName(h, sb, 128); uint pid; GetWindowThreadProcessId(h, out pid);
            var c = Control.FromHandle(h); string pn = ""; try { pn = Process.GetProcessById((int)pid).ProcessName; } catch { }
            return (c != null ? c.GetType().Name + (c.Text != "" && c.Text.Length < 40 ? " '" + c.Text + "'" : "") : sb.ToString()) + " (" + pn + ")";
        }

        /// <summary>The time line of one pointer click on a control: input sent, events received, page reached, painted, idle.</summary>
        internal class Click
        {
            public string What; public double Sent, Down = -1, Up = -1, Clicked = -1, Done = -1, Paint = -1, TrPaint = -1, Correct = -1, Idle = -1, AnimDone = -1;
            // Paint: first paint of the transition or the destination page (whatever comes first; the transition's first frame
            // still shows the page being left). TrPaint: first transition frame. Correct: first paint showing the destination
            // page in full (the page itself with no transition over it, or the transition's last frame).
            public bool SamePage;
            public bool Delivered { get { return Down >= 0 && Clicked >= 0; } }
            public string UnderPointer, Foreground, Capture, Inputs; public Point Target; public Action Unhook;
            // QA-02: what the press and the release met (for ClickCheck): SendInput's answers, the window under the pointer and
            // the target's screen bounds at each, the focused control at the press, and the verdict once the click is finished
            public bool SentDownOk, SentUpOk, CoveredAtPress, CoveredAtRelease, Moved;
            public Rectangle BoundsAtPress, BoundsAtRelease;
            public string UnderAtRelease, Focus, Verdict;
            public override string ToString()
            {
                Func<double, string> f = x => x < 0 ? "-" : (x - Sent).ToString("0");
                return What + ": down " + f(Down) + ", click " + f(Clicked) + ", handled " + f(Done) + ", first paint " + f(Paint) + ", first transition frame " + f(TrPaint) + ", first correct paint " + f(Correct) + ", idle " + f(Idle) + ", animation done " + f(AnimDone) + " ms after the press";
            }
        }
        internal static volatile Click active;

        /// <summary>A genuine pointer click on a control: pointer moved there, pressed, released. Before the press the target
        /// must be the window under the pointer and GlucoWin the foreground window; nothing else is done if not.</summary>
        internal static Click PointerClick(Control target, string what)
        {
            var ck = new Click { What = what };
            StartLowLevelRecord();
            Front();
            var p = Center(target);
            IntPtr th = UI(() => target.Handle);
            MoveTo(p); Thread.Sleep(60);
            var under = WindowFromPoint(p);
            ck.UnderPointer = Describe(under); ck.Foreground = Describe(GetForegroundWindow()); ck.Capture = Describe(UI(() => GetCapture()));
            bool onTarget = under == th;
            ck.CoveredAtPress = !onTarget;
            ck.BoundsAtPress = UI(() => target.RectangleToScreen(target.ClientRectangle));
            ck.Focus = Describe(UI(() => GetFocus()));
            if (!onTarget) Note("pointer target " + what + " at " + p + " is covered by " + ck.UnderPointer + " (foreground " + ck.Foreground + ")");
            EventHandler click = (s, e) => { if (ck.Clicked < 0) ck.Clicked = Ms(); };
            MouseEventHandler down = (s, e) => { if (ck.Down < 0) ck.Down = Ms(); }, up = (s, e) => { if (ck.Up < 0) ck.Up = Ms(); };
            UI(() => { target.MouseDown += down; target.MouseUp += up; target.Click += click; });
            ck.Unhook = () => UI(() => { target.MouseDown -= down; target.MouseUp -= up; target.Click -= click; });
            active = ck;
            var d = new INPUT { type = 0 }; d.u.mi.dwFlags = 2; var u = new INPUT { type = 0 }; u.u.mi.dwFlags = 4;
            ck.Sent = Ms(); uint s1 = Send(d); int e1 = Marshal.GetLastWin32Error(); Thread.Sleep(60); uint s2 = Send(u); int e2 = Marshal.GetLastWin32Error();
            if (s1 != 1 || s2 != 1) Note("SendInput refused the " + what + " click: down " + s1 + " (error " + e1 + "), up " + s2 + " (error " + e2 + ")");
            ck.Inputs = s1 + "/" + s2;
            ck.SentDownOk = s1 == 1; ck.SentUpOk = s2 == 1;
            var ur = WindowFromPoint(p);
            ck.UnderAtRelease = Describe(ur); ck.CoveredAtRelease = ur != th;
            ck.BoundsAtRelease = UI(() => target.IsDisposed ? Rectangle.Empty : target.RectangleToScreen(target.ClientRectangle));
            ck.Moved = ck.BoundsAtRelease != ck.BoundsAtPress;
            ck.Target = p;
            return ck;
        }
        /// <summary>Waits (state based, with a deadline) for the click's events, the destination and idle; then unhooks.</summary>
        internal static Click Finish(Click ck, Control target, Func<bool> reached, int deadlineMs)
        {
            double end = ck.Sent + deadlineMs;
            while (Ms() < end && !(ck.Clicked >= 0 && (reached == null || UI(reached)))) Thread.Sleep(10);
            if (ck.Clicked >= 0 && (reached == null || UI(reached))) ck.Done = Ms();
            UI(() => { }); ck.Idle = Ms();
            while (Ms() < end && UI(() => Get(form, "curTr") != null)) Thread.Sleep(10);
            ck.AnimDone = UI(() => Get(form, "curTr") == null) ? Ms() : -1;
            double pend = Math.Min(end, Math.Max(ck.AnimDone, ck.Idle) + 2000); // a correct paint missing 2 s after the page settled is reported as missing
            while (Ms() < pend && ck.Correct < 0 && ck.Done >= 0 && !ck.SamePage) Thread.Sleep(10);
            active = null;
            try { if (ck.Unhook != null) ck.Unhook(); } catch { }
            return ck;
        }

        // ------------------------------------------------------------ first paint tracking
        static readonly HashSet<Control> hooked = new HashSet<Control>();
        internal static int PaintTarget = -1;
        static void HookPaint(Control c)
        {
            if (c == null || hooked.Contains(c)) return; hooked.Add(c);
            c.Paint += (s, e) =>
            {
                var ck = active; if (ck == null || ck.Clicked < 0 || ck.SamePage) return;
                int cur = (int)Get(form, "current");
                bool isTr = c.GetType().Name == "Transition";
                bool isDest = cur == PaintTarget && ReferenceEquals(c, ((Control[])Get(form, "pages"))[cur]);
                if (!isTr && !isDest) return;
                double now = Ms();
                if (ck.Paint < 0) ck.Paint = now;
                if (isTr && ck.TrPaint < 0) ck.TrPaint = now;
                if (ck.Correct < 0 && (isTr ? (float)Get(c, "p") >= 0.999f : Get(form, "curTr") == null)) ck.Correct = now;
            };
        }
        internal static void TrackPaints()
        {
            UI(() =>
            {
                var content = (Control)Get(form, "content");
                content.ControlAdded += (s, e) => HookPaint(e.Control);
                foreach (Control c in content.Controls) HookPaint(c);
            });
        }

        // ------------------------------------------------------------ heartbeat: one WM_NULL outstanding at a time
        internal static volatile bool beating;
        internal static readonly List<double[]> beats = new List<double[]>();
        static void Beat()
        {
            while (beating)
            {
                double t0 = Ms(); IntPtr r; var ok = SendMessageTimeout(hwnd, 0, IntPtr.Zero, IntPtr.Zero, 2, 30000, out r); double dt = Ms() - t0;
                lock (beats) beats.Add(new[] { t0, dt, ok == IntPtr.Zero ? 1 : 0 });
                Thread.Sleep(20);
            }
        }
        internal static double[] Worst(double from, double to)
        {
            double[][] g; lock (beats) g = beats.Where(x => x[0] + x[1] >= from && x[0] <= to).ToArray();
            if (g.Length == 0) return new double[] { 0, 0, 0, 0 };
            var w = g.OrderByDescending(x => x[1]).First();
            return new[] { w[1], w[2], g.Count(x => x[1] > 250), g.Length };
        }
        internal static string Gaps(double from, double to)
        {
            var w = Worst(from, to);
            return "heartbeat worst " + w[0].ToString("0") + " ms" + (w[1] > 0 ? " (TIMED OUT at 30 s: lower bound)" : "") + ", " + w[2] + " of " + w[3] + " over 250 ms";
        }

        // ------------------------------------------------------------ sampled stacks (diagnostic runs only: --profile)
        static volatile bool sampling; static readonly List<string[]> samples = new List<string[]>();
#pragma warning disable 618
        static void Sampler()
        {
            while (true)
            {
                Thread.Sleep(15); if (!sampling) continue;
                try
                {
                    uiThread.Suspend(); string[] fr;
                    try { fr = new StackTrace(uiThread, false).GetFrames().Select(f => { var m = f.GetMethod(); return m == null ? "?" : (m.DeclaringType == null ? "" : m.DeclaringType.Name) + "." + m.Name; }).ToArray(); }
                    finally { uiThread.Resume(); }
                    lock (samples) samples.Add(fr);
                }
                catch { }
            }
        }
#pragma warning restore 618
        internal static void ProfileStart() { if (!opts.ContainsKey("profile")) return; lock (samples) samples.Clear(); sampling = true; }
        internal static void ProfileStop(string what)
        {
            if (!opts.ContainsKey("profile")) return;
            sampling = false; string[][] sm; lock (samples) sm = samples.ToArray();
            var busy = sm.Where(f => !f.Take(3).Any(x => x.Contains("WaitMessage"))).ToArray();
            Note("   profile of " + what + ": " + sm.Length + " samples, " + busy.Length + " busy");
            var inner = new Dictionary<string, int>();
            foreach (var f in busy) { var m = f.FirstOrDefault(x => x.StartsWith("Page") || x.StartsWith("MainForm") || x.StartsWith("Pages") || x.StartsWith("Card") || x.StartsWith("SideCard") || x.StartsWith("Draw") || x.StartsWith("AppSettings") || x.StartsWith("DataStore")) ?? f[0]; int c; inner.TryGetValue(m, out c); inner[m] = c + 1; }
            foreach (var kv in inner.OrderByDescending(k => k.Value).Take(10)) Note("      " + kv.Value.ToString().PadLeft(4) + "  " + kv.Key);
            // QA-03: where the time inside a navigation goes: the step Navigate was in (the frame it called), and inclusive
            // counts of the steps that build, lay out, create handles for and paint a page (one sample is about 15 ms)
            var step = new Dictionary<string, int>();
            foreach (var f in busy)
            {
                int at = Array.IndexOf(f, "MainForm.Navigate");
                string k = at < 0 ? "(outside Navigate)" : at == 0 ? "MainForm.Navigate (itself)" : f[at - 1];
                int c; step.TryGetValue(k, out c); step[k] = c + 1;
            }
            foreach (var kv in step.OrderByDescending(k => k.Value).Take(10)) Note("      step " + kv.Value.ToString().PadLeft(4) + "  " + kv.Key);
            foreach (var name in new[] { "MainForm.BuildPage", "Pages.General", "Pages.People", "Page.Fit", "Page.Release", "Control.CreateHandle", "Control.CreateControl",
                "Control.DrawToBitmap", "Control.PerformLayout", "Control.WmPaint", "Card.OnPaintBackground", "Control.ResumeLayout", "ControlCollection.Add", "ControlCollection.Clear" })
            {
                int n = busy.Count(fr => fr.Contains(name));
                if (n > 0) Note("      incl " + n.ToString().PadLeft(4) + "  " + name);
            }
        }

        // ------------------------------------------------------------ screenshots
        static readonly Dictionary<string, Bitmap> lastOf = new Dictionary<string, Bitmap>();
        static readonly List<ManifestEntry> entries = new List<ManifestEntry>();
        internal static Bitmap ScreenNow()
        {
            var vs = SystemInformation.VirtualScreen; var b = new Bitmap(vs.Width, vs.Height);
            using (var g = Graphics.FromImage(b)) g.CopyFromScreen(vs.Location, Point.Empty, vs.Size);
            return b;
        }
        internal static Bitmap Reference()
        {
            var r = UI(() => form.Bounds); var b = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height));
            using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); try { PrintWindow(hwnd, dc, 2); } finally { g.ReleaseHdc(dc); } }
            return b;
        }
        internal static Color Accent { get { return UI(() => (Color)Get(T("Theme"), "Accent")); } }
        internal static int Sc(int v) { return UI(() => (int)Call(T("Theme"), "S", v)); }
        /// <summary>Accent-bar anchors of the sidebar: present on the expected page's entry, absent on every other.</summary>
        internal static List<CaptureAnchor> NavAnchors(int page)
        {
            var acc = Accent; int s10 = Sc(10), s3 = Sc(3), s6 = Sc(6);
            return UI(() =>
            {
                var fb = form.Bounds; var l = new List<CaptureAnchor>();
                foreach (Control n in (IList)Get(form, "navs"))
                {
                    if (!n.Visible) continue;
                    var r = n.RectangleToScreen(n.ClientRectangle); int h = n.Height - s6; int bar = h / 2;
                    var rect = new Rectangle(r.X - fb.X + s10 + 1, r.Y - fb.Y + s3 + (h - bar) / 2 + 3, 1, Math.Max(1, bar - 6));
                    bool sel = (int)n.Tag == page;
                    l.Add(new CaptureAnchor { Name = (sel ? "accent bar of " : "no accent bar on ") + PageName((int)n.Tag), Rect = rect, Want = acc, Tolerance = 45, MinShare = sel ? 0.6 : 0.3, Absent = !sel });
                }
                return l;
            });
        }
        static int seq;
        /// <summary>Captures the visible desktop and records a checkpoint: the picture must show GlucoWin's window as it drew
        /// itself, on the expected page, and must differ from the previous picture of the sequence when the state changed;
        /// the observed state must equal the expected one. negative = a deliberate wrong-evidence check that must be rejected.</summary>
        /// <summary>QA-01: the windows above GlucoWin in the z-order that cover part of its visible area (other programs, its own
        /// alarm windows, the harness). GlucoWin's overlay is part of the state under test and only noted; tooltips too.</summary>
        internal static List<string> Covering(Rectangle visible, List<string> noted)
        {
            var list = new List<string>();
            uint me = (uint)Process.GetCurrentProcess().Id;
            for (IntPtr h = GetWindow(hwnd, 3); h != IntPtr.Zero; h = GetWindow(h, 3))
            {
                if (!IsWindowVisible(h)) continue;
                int cloaked; if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) continue;
                WRECT w; if (!GetWindowRect(h, out w)) continue;
                var r = Rectangle.Intersect(new Rectangle(w.L, w.T, w.R - w.L, w.B - w.T), visible);
                if (r.Width <= 2 || r.Height <= 2) continue;
                var cls = new StringBuilder(128); GetClassName(h, cls, 128); uint pid; GetWindowThreadProcessId(h, out pid);
                var ctl = pid == me ? Control.FromHandle(h) : null;
                string d = Describe(h) + " over " + r;
                if (cls.ToString() == "tooltips_class32" || (ctl != null && ctl.GetType().Name == "OverlayForm")) noted.Add(d); else list.Add(d);
            }
            return list;
        }

        internal static bool Checkpoint(string cp, string action, string expected, Func<string> observe, int page, bool expectChange, bool negative)
        {
            // state-based wait for a settled window: no transition running, idle, a paint after the last change
            double end = Ms() + 5000;
            while (Ms() < end && UI(() => Get(form, "curTr") != null)) Thread.Sleep(20);
            UI(() => form.Update()); Thread.Sleep(120); UI(() => { });
            string observed = observe != null ? observe() : expected;
            var fg = GetForegroundWindow();
            Bitmap screen = ScreenNow(); Bitmap reference = Reference();
            var vs = SystemInformation.VirtualScreen; var fb = UI(() => form.Bounds);
            var win = new Rectangle(fb.X - vs.X, fb.Y - vs.Y, fb.Width, fb.Height);
            // the part of the window that is on the screen and not under the taskbar is what must match
            var wa = Screen.FromHandle(hwnd).WorkingArea; var visible = Rectangle.Intersect(fb, wa);
            var check = new Rectangle(visible.X - vs.X, visible.Y - vs.Y, visible.Width, visible.Height);
            Bitmap refPart = reference.Clone(new Rectangle(visible.X - fb.X, visible.Y - fb.Y, visible.Width, visible.Height), reference.PixelFormat);
            var anchors = page >= 0 ? NavAnchors(page).Select(a => new CaptureAnchor { Name = a.Name, Rect = new Rectangle(a.Rect.X - (visible.X - fb.X), a.Rect.Y - (visible.Y - fb.Y), a.Rect.Width, a.Rect.Height), Want = a.Want, Tolerance = a.Tolerance, MinShare = a.MinShare, Absent = a.Absent }).ToList() : null;
            string sq = cp.Contains("/") ? cp.Substring(0, cp.IndexOf('/')) : cp;
            Bitmap prev; lastOf.TryGetValue(sq, out prev);
            var v = CaptureCheck.Check(screen, check, refPart, negative ? null : prev, expectChange, anchors);
            var noted = new List<string>(); var covering = UI(() => Covering(visible, noted));
            if (covering.Count > 0) { v.Ok = false; v.Problems.Add("covered by " + string.Join("; ", covering)); }
            bool stateOk = observed == expected;
            bool fgOk = fg == hwnd;
            string file = (++seq).ToString("000") + "-" + tag + "-" + cp.Replace('/', '-').Replace(' ', '_') + ".png";
            screen.Save(Path.Combine(outDir, file));
            string res, note = v.ToString() + (fgOk ? "" : "; foreground is " + Describe(fg)) + (stateOk ? "" : "; observed state differs") + (noted.Count > 0 ? "; also on top (part of the state): " + string.Join("; ", noted) : "");
            if (negative) res = v.Ok ? "fail" : "expected-fail";
            else res = v.Ok && stateOk && fgOk ? "pass" : "fail";
            note += "; match " + (v.Match * 100).ToString("0.0") + "%" + (v.ChangeFromPrevious >= 0 ? ", change " + (v.ChangeFromPrevious * 100).ToString("0.00") + "%" : "");
            entries.Add(new ManifestEntry
            {
                Seq = seq, RunId = runId, Checkpoint = cp, Action = action, TimeMs = Ms(), Expected = expected, Observed = observed, Hwnd = hwnd.ToInt64(),
                Dpi = (int)GetDpiForWindow(hwnd), Method = "desktop capture (CopyFromScreen) vs PrintWindow(PW_RENDERFULLCONTENT) of the app window", File = file,
                Sha256 = CaptureCheck.Sha256File(Path.Combine(outDir, file)), ExpectChange = expectChange && !negative, Result = res, Note = note
            });
            RunManifest.Write(Path.Combine(outDir, "manifest-" + tag + ".tsv"), entries);
            if (!negative) { if (prev != null) prev.Dispose(); lastOf[sq] = screen; } else screen.Dispose();
            reference.Dispose(); refPart.Dispose();
            if (negative) return Ok(!v.Ok, "screenshot " + cp + ": deliberately wrong evidence is rejected (" + v + ")");
            return Ok(res == "pass", "screenshot " + cp + ": " + (res == "pass" ? "valid, shows " + expected : note));
        }

        /// <summary>Brings GlucoWin to the front. When Windows refuses (foreground lock), a real pointer click on the
        /// window's title bar does it, as a user would.</summary>
        internal static void Front()
        {
            UI(() => { if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal; form.Activate(); });
            SetForegroundWindow(hwnd); Thread.Sleep(80);
            if (GetForegroundWindow() == hwnd) return;
            var fb = UI(() => form.Bounds); var p = new Point(fb.X + fb.Width / 2, fb.Y + Math.Max(8, SystemInformation.CaptionHeight / 2));
            MoveTo(p); Thread.Sleep(40);
            var d = new INPUT { type = 0 }; d.u.mi.dwFlags = 2; var u = new INPUT { type = 0 }; u.u.mi.dwFlags = 4; Send(d); Thread.Sleep(50); Send(u);
            Thread.Sleep(150);
            Note("GlucoWin brought to the front by a click on its title bar: foreground now " + Describe(GetForegroundWindow()));
        }

        // ------------------------------------------------------------ sinks for sounds, balloons and PhoneBox
        internal static readonly List<string> sink = new List<string>();
        internal static void Sink(string s) { lock (sink) sink.Add(Ms().ToString("0") + " " + s); }
        static void HookSinks()
        {
            // PhoneBox: what would be sent goes to the sink instead of the network
            var hookField = T("PhoneBox").GetField("SendHook", All);
            hookField.SetValue(null, (Action<string, string>)((path, json) => Sink("phonebox " + path + " " + (json.Length > 160 ? json.Substring(0, 160) : json))));
            UI(() =>
            {
                var center = Get(form, "Center");
                var cfgT = T("AlarmConfig");
                // AlarmCenter.PlaySound / StopSound / Balloon: recorded, no sound is played
                var pS = Expression.Parameter(cfgT, "c");
                var play = Expression.Lambda(typeof(Action<>).MakeGenericType(cfgT), Expression.Call(typeof(Ui).GetMethod("SoundRequested", All), Expression.Convert(pS, typeof(object))), pS).Compile();
                Set(center, "PlaySound", play);
                Set(center, "StopSound", (Action)(() => Sink("sound stop")));
                var eT = T("AlarmEntry"); var pE = Expression.Parameter(eT, "e");
                var bal = Expression.Lambda(typeof(Action<>).MakeGenericType(eT), Expression.Call(typeof(Ui).GetMethod("BalloonRequested", All), Expression.Convert(pE, typeof(object))), pE).Compile();
                Set(center, "Balloon", bal);
            });
        }
        static void SoundRequested(object cfg) { Sink("sound " + Get(cfg, "Type")); }
        static void BalloonRequested(object e) { Sink("balloon " + Get(e, "Owner") + " " + Get(e, "Type") + " '" + Get(e, "Name") + "'"); }

        // ------------------------------------------------------------ fake sources
        internal static FakeNs nsMain, nsAnna, nsBen;
        internal static void Poll(string id)
        {
            UI(() => { var e = id == "" ? Get(form, "Engine") : Get(Runner(id), "Engine"); Call(e, "PollNow", true); });
        }
        internal static object Store(string id) { return UI(() => Get(id == "" ? Get(form, "Engine") : Get(Runner(id), "Engine"), "Store")); }
        internal static int CurMg(string id) { return UI(() => { var c = Get(Store(id), "Current"); return c == null ? -1 : (int)Get(c, "Mgdl"); }); }

        // ------------------------------------------------------------ set-up
        internal static void Seed(bool fresh)
        {
            if (!fresh) return;
            Set(S, "UiLanguage", "en"); Set(S, "StartWithWindows", false); Set(S, "InstallOffered", true); Set(S, "AutoUpdateCheck", false);
            Set(S, "PublicBetaNoticeSeen", 1000); Set(S, "HideFromCapture", opts.ContainsKey("prodcapture")); // --prodcapture: as GlucoWin ships it // QA-01: GlucoWin hides its windows from screen capture by default
            Set(S, "UseMmol", false); Set(S, "HistoryUnit", "all"); Set(S, "AlarmsEnabled", false); Set(S, "OvEnabled", false); Set(S, "PhoneBoxEnabled", false);
            Set(S, "MultiEnabled", true); Set(S, "Source", "nightscout"); Set(S, "NsUrl", nsMain.Url); Set(S, "MainName", "Main");
            Set(S, "SideCollapsed", false); Set(S, "DashPerson", ""); Set(S, "UiAnimations", !opts.ContainsKey("noanim"));
            // live and rollback runs: alarms for everyone, the overlay as asked, PhoneBox on (its sends go to the test sink)
            bool alarms = opts.ContainsKey("alarms");
            if (alarms) { Set(S, "AlarmsEnabled", true); Set(S, "PhoneBoxEnabled", true); }
            if (opts.ContainsKey("ov") && opts["ov"] != "off") { Set(S, "OvEnabled", true); Set(S, "MultiOverlay", opts["ov"] == "all"); }
            if (opts.ContainsKey("silent")) Set(S, "AlarmSilent", true);
            if (opts.ContainsKey("phonebox")) Set(S, "PhoneBoxEnabled", true);
            if (opts.ContainsKey("dash")) Set(S, "DashPerson", opts["dash"].ToLowerInvariant());
            var ppl = People; ppl.Clear();
            foreach (var p in new[] { new object[] { "anna", "Anna", nsAnna }, new object[] { "ben", "Ben", nsBen } })
            {
                var pc = Activator.CreateInstance(T("PersonConfig"));
                Set(pc, "Id", p[0]); Set(pc, "Name", p[1]); Set(pc, "Source", "nightscout"); Set(pc, "NsUrl", ((FakeNs)p[2]).Url); Set(pc, "Enabled", true); Set(pc, "UseAlarms", opts.ContainsKey("alarms"));
                ppl.Add(pc);
            }
            if (opts.ContainsKey("libre")) // --libre: a LibreLinkUp person with no patient chosen and none bound yet (networking is off: its own polls fail)
            {
                var lp = Activator.CreateInstance(T("PersonConfig"));
                Set(lp, "Id", "lia"); Set(lp, "Name", "Lia"); Set(lp, "Source", "libre"); Set(lp, "Enabled", true); Set(lp, "UseAlarms", false);
                Set(lp, "LibreUserEnc", Call(T("Crypto"), "Protect", "lia.synthetic@example.invalid")); Set(lp, "LibrePassEnc", Call(T("Crypto"), "Protect", "pw-lia-synthetic"));
                Set(lp, "LibrePatientId", ""); Set(lp, "LibreBoundEnc", "");
                ppl.Insert(0, lp); // first in the list: a People save builds her saved copy before asking about anyone after her
                if (opts.ContainsKey("lost"))
                {
                    // --lost (RC4, L8): Lia already has 40 readings but no saved patient, as after an older build lost it
                    var ds = Activator.CreateInstance(T("DataStore"));
                    Set(ds, "FileName", (string)Get(lp, "HistoryFile"));
                    long now = (long)Call(T("Gl"), "Now");
                    var gv = T("GlucoseValue"); var arr = Array.CreateInstance(gv, 40);
                    for (int i = 0; i < 40; i++) arr.SetValue(Activator.CreateInstance(gv, now - 3600000L - (39 - i) * 300000L, 111), i);
                    Call(ds, "Add", arr); Call(ds, "Save");
                }
            }
            S.GetType().GetMethod("Save", All, null, Type.EmptyTypes, null).Invoke(S, null);
        }

        [STAThread]
        static int Main(string[] a)
        {
            // the same process start as GlucoWin's own Program.Main: DPI aware, visual styles, GDI+ text rendering off
            // --dpiunaware: Windows scales the window as a bitmap and reports a 96-dpi screen (the geometry of the earlier
            // evidence runs, and of a screen that size at 100 %)
            if (!a.Contains("--dpiunaware")) try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            exePath = a[0]; outDir = a[1]; dataDir = a[2]; phase = a[3]; runId = a[4];
            for (int i = 5; i < a.Length; i++) { var kv = a[i].TrimStart('-').Split(new[] { '=' }, 2); opts[kv[0]] = kv.Length > 1 ? kv[1] : "1"; }
            Directory.CreateDirectory(outDir);
            tag = opts.ContainsKey("tag") ? opts["tag"] : phase;
            if (phase == "verify") return VerifyRun();
            log = new StreamWriter(Path.Combine(outDir, "log-" + tag + ".txt"), true, new UTF8Encoding(false));
            Note("==== run " + runId + ", phase " + phase + ", options " + string.Join(" ", opts.Select(k => k.Key + "=" + k.Value)));
            bool fresh = opts.ContainsKey("fresh");
            if (fresh && Directory.Exists(dataDir)) Directory.Delete(dataDir, true);
            Directory.CreateDirectory(dataDir);
            Environment.SetEnvironmentVariable("GLUCOWIN_DATA", dataDir);
            asm = Assembly.LoadFrom(exePath);
            string exeHash = CaptureCheck.Sha256File(exePath);
            Note("target " + exePath + " version " + FileVersionInfo.GetVersionInfo(exePath).FileVersion + " sha256 " + exeHash + "; process " + Process.GetCurrentProcess().Id + "; data " + Call(T("Paths"), "Get", "settings.json"));
            Ok(((string)Call(T("Paths"), "Get", "settings.json")).StartsWith(dataDir, StringComparison.OrdinalIgnoreCase), "GlucoWin uses the isolated data folder");
            Func<double> clk = Ms;
            nsMain = new FakeNs(17580, 110, clk); nsAnna = new FakeNs(17581, 280, clk); nsBen = new FakeNs(17582, 60, clk);
            Application.ThreadException += (s, e) => { Note("EXCEPTION on the window thread: " + e.Exception); lock (log) fail++; };
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Set(T("OverlayForm"), "Dpi", g.DpiX / 96f);
            S = T("AppSettings").GetMethod("Load", All).Invoke(null, null);
            Set(T("Log"), "Secrets", Delegate.CreateDelegate(typeof(Func<IEnumerable<string>>), S, "SecretValues"));
            Seed(fresh);
            // as GlucoWin starts: the settings are read back from disk (loading gives every person a PhoneBox key, MP-06)
            if (fresh) { S = T("AppSettings").GetMethod("Load", All).Invoke(null, null); Set(T("Log"), "Secrets", Delegate.CreateDelegate(typeof(Func<IEnumerable<string>>), S, "SecretValues")); }
            if (opts.ContainsKey("setup")) Setup(opts["setup"]);
            Call(T("I18n"), "Init", (string)Get(S, "UiLanguage"));
            Call(T("Theme"), "Apply", S);
            uiThread = Thread.CurrentThread;
            double t0 = Ms();
            form = (Form)Activator.CreateInstance(T("MainForm"), All, null, new object[] { S, false }, null);
            Note("main window constructed in " + (Ms() - t0).ToString("0") + " ms; animations " + Get(T("Anim"), "Enabled"));
            new Thread(Sampler) { IsBackground = true }.Start();
            int code = 0;
            form.Shown += delegate
            {
                hwnd = form.Handle;
                Note("window " + hwnd.ToInt64().ToString("X") + " shown at " + Ms().ToString("0") + " ms, bounds " + form.Bounds + ", screen " + Screen.FromHandle(hwnd).Bounds + ", work area " + Screen.FromHandle(hwnd).WorkingArea + ", dpi " + GetDpiForWindow(hwnd));
                beating = true; new Thread(Beat) { IsBackground = true }.Start();
                new Thread(() =>
                {
                    try { HookSinks(); TrackPaints(); WaitStarted(); Phases.Run(phase); }
                    catch (Exception ex) { Note("EXCEPTION in the driver: " + ex); lock (log) fail++; }
                    beating = false;
                    try { RunManifest.Write(Path.Combine(outDir, "manifest-" + tag + ".tsv"), entries); File.WriteAllText(Path.Combine(outDir, "hwnd-" + tag + ".txt"), hwnd.ToInt64().ToString("X")); } catch { }
                    var pr = Process.GetCurrentProcess(); pr.Refresh();
                    Note("end: " + Resources());
                    lock (sink) if (sink.Count > 0) Note("sink: " + sink.Count + " requests");
                    Note("RESULT " + phase + ": " + pass + " passed, " + fail + " failed, " + blocked + " blocked");
                    code = RunManifest.ExitCode(fail, blocked);
                    File.AppendAllText(Path.Combine(outDir, "results.txt"), runId + "\t" + tag + "\t" + pass + "\t" + fail + "\t" + blocked + "\t" + code + Environment.NewLine);
                    log.Flush();
                    Environment.Exit(code);
                }) { IsBackground = true }.Start();
            };
            Application.Run(form);
            Exited = true; if (ExitExpected) Thread.Sleep(Timeout.Infinite); // the driver finishes the phase and ends the process
            return code;
        }

        internal static string Resources()
        {
            var pr = Process.GetCurrentProcess(); pr.Refresh();
            long cc = -1, cs = -1; try { cc = UI(() => (long)(int)Get(T("SideCard"), "CacheCount")); cs = UI(() => (long)(int)Get(T("SideCard"), "CacheSize")); } catch { }
            return "private " + (pr.PrivateMemorySize64 / 1048576) + " MB, managed " + (GC.GetTotalMemory(false) / 1048576) + " MB, GDI " + GetGuiResources(pr.Handle, 0) + ", USER " + GetGuiResources(pr.Handle, 1) + ", handles " + pr.HandleCount + ", sidebar cache " + cc + " groups / " + cs + " chars";
        }

        /// <summary>Waits until every person's first reading from the fake server is shown.</summary>
        static void WaitStarted()
        {
            double end = Ms() + 20000;
            while (Ms() < end && !(CurMg("") > 0 && (Runners.Count == 0 || Runners.Cast<object>().All(r => CurMg((string)UI(() => Get(Get(r, "P"), "Id"))) > 0)))) Thread.Sleep(100);
            UI(() => { }); Thread.Sleep(800);
            Note("started: readings main " + CurMg("") + (Runners.Count > 0 ? ", anna " + NoteMg("anna") + ", ben " + NoteMg("ben") : "") + "; " + Gaps(0, Ms()) + "; " + Resources());
        }

        /// <summary>For the start-up note only: a person this run removed or gave a new history (a new id) shows as "none".</summary>
        static string NoteMg(string id) { return UI(() => Runner(id)) == null ? "none" : CurMg(id).ToString(); }

        static void Setup(string what) { PhasesQa15.Setup(what); }

        /// <summary>The "verify" phase: re-checks every phase's manifest from its files and writes the gallery.</summary>
        static int VerifyRun()
        {
            var lines = new List<string>(); int fails = 0, blk = 0;
            var req = File.Exists(Path.Combine(outDir, "required.txt")) ? File.ReadAllLines(Path.Combine(outDir, "required.txt")) : new string[0];
            var blockedReq = new Dictionary<string, string>();
            if (File.Exists(Path.Combine(outDir, "blocked.txt"))) foreach (var l in File.ReadAllLines(Path.Combine(outDir, "blocked.txt"))) { var p = l.Split('\t'); if (p.Length == 2) blockedReq[p[0]] = p[1]; }
            var all = new List<ManifestEntry>();
            foreach (var mf in Directory.GetFiles(outDir, "manifest-*.tsv"))
            {
                string ph = Path.GetFileNameWithoutExtension(mf).Substring(9);
                long hw = Convert.ToInt64(File.ReadAllText(Path.Combine(outDir, "hwnd-" + ph + ".txt")).Trim(), 16);
                var myReq = req.Where(r => r.StartsWith(ph + ":")).Select(r => r.Substring(ph.Length + 1)).ToList();
                var bo = new List<string>();
                var f = RunManifest.Verify(outDir, Path.GetFileName(mf), runId, hw, myReq, blockedReq, bo);
                fails += f.Count; blk += bo.Count;
                lines.Add(ph + ": " + RunManifest.Read(mf).Count + " pictures, " + f.Count + " failures, " + bo.Count + " blocked");
                lines.AddRange(f.Select(x => "   FAIL " + x)); lines.AddRange(bo.Select(x => "   BLOCKED " + x));
                all.AddRange(RunManifest.Read(mf));
            }
            RunManifest.Write(Path.Combine(outDir, "manifest-all.tsv.txt"), all);
            File.Copy(Path.Combine(outDir, "manifest-all.tsv.txt"), Path.Combine(outDir, "gallery.tsv"), true);
            RunManifest.Gallery(outDir, "gallery.tsv", "GlucoWin interactive run " + runId);
            lines.Add("exit code " + RunManifest.ExitCode(fails, blk));
            File.WriteAllLines(Path.Combine(outDir, "verify.txt"), lines);
            return RunManifest.ExitCode(fails, blk);
        }
    }
}
