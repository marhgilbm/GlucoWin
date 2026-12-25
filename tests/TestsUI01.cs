using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    // UI-01: the main window opens inside the work area of its screen (the interactive suite clicks Save and connect with the
    // real pointer; this checks the start-bounds rule on screens the Sandbox cannot show).
    static partial class Runner
    {
        /// <summary>UI-01: the main window opens inside the work area of its screen (the taskbar never covers its bottom, where
        /// Save and connect is), on small or scaled screens too; on large screens it keeps its designed size.</summary>
        static void Test_UI01_WindowOpensInsideWorkArea()
        {
            var fit = typeof(MainForm).GetMethod("FitStart", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Ok(fit != null, "UI-01: the main window has a start-bounds rule (MainForm.FitStart)");
            if (fit == null) return;
            Func<Size, Size, Rectangle, Rectangle[]> call = (want, min, work) => { var args = new object[] { want, min, work, null }; var b = (Rectangle)fit.Invoke(null, args); return new[] { b, new Rectangle(Point.Empty, (Size)args[3]) }; };
            // designed size 1120×760 client (+ frame), minimum 860×560, at several scales and screens
            var cases = new[]
            {
                new { Name = "1920×1080 at 100 %", Scale = 1.0, Work = new Rectangle(0, 0, 1920, 1032) },
                new { Name = "1366×768 at 100 %", Scale = 1.0, Work = new Rectangle(0, 0, 1366, 728) },
                new { Name = "Windows Sandbox (1518×814 at 125 %)", Scale = 1.25, Work = new Rectangle(0, 0, 1518, 754) },
                new { Name = "1366×768 at 125 %", Scale = 1.25, Work = new Rectangle(0, 0, 1366, 720) },
                new { Name = "1920×1080 at 150 %", Scale = 1.5, Work = new Rectangle(0, 0, 1920, 1020) },
                new { Name = "1920×1080 at 200 %", Scale = 2.0, Work = new Rectangle(0, 0, 1920, 1000) },
                new { Name = "2560×1440 at 150 %, taskbar on the left", Scale = 1.5, Work = new Rectangle(72, 0, 2488, 1440) },
                new { Name = "second screen left of the main one, 1280×1024", Scale = 1.0, Work = new Rectangle(-1280, 0, 1280, 984) },
            };
            foreach (var c in cases)
            {
                var want = new Size((int)(1136 * c.Scale), (int)(799 * c.Scale)); var min = new Size((int)(876 * c.Scale), (int)(599 * c.Scale));
                var r = call(want, min, c.Work);
                Ok(c.Work.Contains(r[0]), "UI-01 " + c.Name + ": the window " + r[0] + " is inside the work area " + c.Work);
                Ok(r[1].Width <= c.Work.Width && r[1].Height <= c.Work.Height, "UI-01 " + c.Name + ": the minimum size " + r[1].Size + " fits the work area");
                bool roomy = want.Width <= c.Work.Width && want.Height <= c.Work.Height;
                if (roomy) Ok(r[0].Size == want, "UI-01 " + c.Name + ": with room enough the designed size is kept (" + r[0].Size + ")");
                else Ok(r[0].Width == Math.Min(want.Width, c.Work.Width) && r[0].Height == Math.Min(want.Height, c.Work.Height), "UI-01 " + c.Name + ": the window is only as much smaller as the screen needs (" + r[0].Size + ")");
                Ok(Math.Abs((r[0].Left - c.Work.Left) - (c.Work.Right - r[0].Right)) <= 1 && Math.Abs((r[0].Top - c.Work.Top) - (c.Work.Bottom - r[0].Bottom)) <= 1, "UI-01 " + c.Name + ": centred in the work area");
                Ok(r[1].Width <= min.Width && r[1].Height <= min.Height && (roomy ? r[1].Size == min : true), "UI-01 " + c.Name + ": the minimum size is never raised");
            }
        }
    }
}
