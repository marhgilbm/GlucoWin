using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>QA-04: the sidebar checks (ALM-07, ALM-09) simulate a display scale by scaling the layout (OverlayForm.Dpi),
    /// but the test process is not DPI aware: in a 125 % session Windows gives it a smaller virtual screen and caps every
    /// window at that screen's track size, and its window frame is the 96 DPI one. The windows were therefore shorter than
    /// the app's real ones (a 632 pixel client instead of about 651 at the minimum size) and the menu met the value card in
    /// the test only. The fixture now gives the test window exactly the client a DPI-aware window of the same outer size has
    /// at the simulated scale: the frame comes from Windows for that DPI, the window is sized natively, and the track limit
    /// is lifted, so no machine setting can shrink it. The fixture checks it got the client it asked for.</summary>
    static partial class Runner
    {
        [StructLayout(LayoutKind.Sequential)] struct Alm07Rect { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct Alm07MinMax { public int ResX, ResY, MaxSizeX, MaxSizeY, MaxPosX, MaxPosY, MinTrackX, MinTrackY, MaxTrackX, MaxTrackY; }
        [DllImport("user32.dll", EntryPoint = "SetWindowPos")] static extern bool Alm07SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "AdjustWindowRectExForDpi")] static extern bool Alm07AdjustForDpi(ref Alm07Rect r, int style, bool menu, int exStyle, uint dpi);

        /// <summary>A test window Windows does not cap at the (virtualized) screen's track size.</summary>
        sealed class Alm07Form : Form
        {
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg == 0x24 && m.LParam != IntPtr.Zero) // WM_GETMINMAXINFO
                {
                    var mmi = (Alm07MinMax)Marshal.PtrToStructure(m.LParam, typeof(Alm07MinMax));
                    mmi.MaxTrackX = mmi.MaxTrackY = 32000;
                    Marshal.StructureToPtr(mmi, m.LParam, false);
                }
            }
        }

        /// <summary>The frame (outer minus client) Windows gives this window's style at the given scale.</summary>
        static Size Alm07Frame(Form f, float scale)
        {
            var r = new Alm07Rect();
            Alm07AdjustForDpi(ref r, GetWindowLong(f.Handle, -16), false, GetWindowLong(f.Handle, -20), (uint)Math.Round(96 * scale));
            return new Size(r.R - r.L, r.B - r.T);
        }

        static Size Alm07FrameAt(float scale) { using (var p = new Alm07Form()) return Alm07Frame(p, scale); }

        /// <summary>The app's outer window size for its designed client at the scale.</summary>
        static Size Alm07Designed(float scale) { return MainLayout.DesignedClient + Alm07FrameAt(scale); }

        /// <summary>Gives the window the client a DPI-aware window of the outer size (and minimum) has at the scale, off screen.</summary>
        static void Alm07Size(Form f, Size outer, Size minOuter, float scale)
        {
            var frame = Alm07Frame(f, scale);
            Size client = outer - frame;
            Size own = f.Size - f.ClientSize; // this process's own frame for the window
            f.MinimumSize = minOuter - frame + own;
            Size o = client + own;
            Alm07SetWindowPos(f.Handle, IntPtr.Zero, -4000, -4000, o.Width, o.Height, 0x0014); // SWP_NOZORDER | SWP_NOACTIVATE
            Eq(client, f.ClientSize, "QA04 fixture: the window has the client asked for at " + scale);
        }

        /// <summary>Would fail if the fixture could still be shrunk by the screen's track size (a plain window is, the fixture
        /// is not), or if at any of the five scales, in a work area where the minimum window fits, at the designed and minimum
        /// sizes, open and folded, with both notices and after each Got it, the menu reached the value card or the card or
        /// Adjust mode were not whole.</summary>
        static void Test_QA15_Layout01_SidebarAtScale()
        {
            var snap = I18nTestState.Capture();
            float keepDpi = OverlayForm.Dpi;
            try
            {
                int tall = SystemInformation.MaxWindowTrackSize.Height + 200;
                using (var plainForm = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual })
                {
                    plainForm.Bounds = new Rectangle(-4000, -4000, 800, tall);
                    Ok(plainForm.Height < tall, "QA04: a plain test window is capped at the screen's track size (" + plainForm.Height + " < " + tall + ")");
                }
                using (var f = new Alm07Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual })
                {
                    var frame = Alm07Frame(f, keepDpi);
                    Alm07Size(f, new Size(800, tall), new Size(200, 200), keepDpi);
                    Eq(tall - frame.Height, f.ClientSize.Height, "QA04: the fixture is not capped");
                }

                bool save;
                var s = AppSettings.FromText(AlmLegacy(250, 300, true, true, false, null), out save);
                var cases = new[] { Tuple.Create(1f, new Size(1920, 1032)), Tuple.Create(1.25f, new Size(1518, 754)), Tuple.Create(1.5f, new Size(1920, 1032)),
                    Tuple.Create(1.75f, new Size(2560, 1392)), Tuple.Create(2f, new Size(2560, 1392)) };
                foreach (var c in cases)
                {
                    OverlayForm.Dpi = c.Item1;
                    I18n.Init("en");
                    Theme.Apply(new AppSettings());
                    Size min;
                    var work = new Rectangle(Point.Empty, c.Item2);
                    var fit = MainForm.FitStart(Alm07Designed(c.Item1), MainLayout.MinWindow, work, out min);
                    Eq(MainLayout.MinWindow, min, "QA04 " + c.Item1 + ": the minimum window fits the work area " + c.Item2);
                    foreach (var size in new[] { fit, new Rectangle(Point.Empty, min) })
                        foreach (bool collapsed in new[] { false, true })
                        {
                            string k = "QA04 " + c.Item1 + " " + size.Size + (collapsed ? " folded" : " open") + ": ";
                            int sideH; Rectangle sideRef;
                            using (var plain = Alm0809Make(size, min, collapsed, false, null)) { sideH = plain.L.Side.Height; sideRef = Alm07In(plain.L.Side, plain.F); }
                            using (var w = Alm0809Make(size, min, collapsed, true, s))
                            {
                                Alm0809Check(w, sideH, sideRef, k + "both notices: ");
                                int clear = Alm07In(w.L.Status, w.F).Top - Alm07NavBottom(new Alm07Win { F = w.F, L = w.L });
                                Console.WriteLine("  NOTE " + k + "client " + w.F.ClientSize + ", menu to value card " + clear + " px");
                                AlmClick(w.Alarm.Controls.Find("gotIt", true)[0]);
                                Alm0809Check(w, sideH, sideRef, k + "after the alarm notice's Got it: ");
                                AlmClick(w.Beta.Controls.Find("gotIt", true)[0]);
                                Alm0809Check(w, sideH, sideRef, k + "after both: ");
                            }
                        }
                }
            }
            finally { OverlayForm.Dpi = keepDpi; I18nTestState.Restore(snap); Theme.Apply(new AppSettings()); }
        }
    }
}
