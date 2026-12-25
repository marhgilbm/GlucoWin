using System;
using System.Reflection;

namespace GlucoPC.Tests
{
    // Release review: on short windows (the window now fits the work area, UI-01) the sidebar's menu rows ran into the value
    // card at its bottom and covered the person caption above the value (MP-08).
    static partial class Runner
    {
        /// <summary>The sidebar's menu rows keep their designed height when there is room, and otherwise share the room left
        /// between the logo and the value card, never below a readable minimum, so the menu ends where the card begins.</summary>
        static void Test_SideMenuRowsLeaveTheValueCardUncovered()
        {
            var m = typeof(SideCard).GetMethod("NavRowHeight", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Ok(m != null, "sidebar: a rule sizes the menu rows to the room left (SideCard.NavRowHeight)");
            if (m == null) return;
            Func<int, int, int, int, int> rows = (avail, count, natural, min) => (int)m.Invoke(null, new object[] { avail, count, natural, min });
            // scale, sidebar client height (window inside the work area), as measured or computed for these screens
            var cases = new[]
            {
                new { Name = "1920×1080 at 100 %", Scale = 1.0, Side = 960 },
                new { Name = "1366×768 at 100 %", Scale = 1.0, Side = 690 },
                new { Name = "Windows Sandbox (1518×814 at 125 %)", Scale = 1.25, Side = 716 },
                new { Name = "1366×768 at 125 %", Scale = 1.25, Side = 682 },
                new { Name = "1920×1080 at 150 %", Scale = 1.5, Side = 980 },
                new { Name = "1920×1080 at 200 %", Scale = 2.0, Side = 960 },
            };
            foreach (var c in cases)
            {
                Func<double, int> S = v => (int)Math.Round(v * c.Scale);
                int natural = S(44), logo = S(78), status = S(150), min = S(36);
                int avail = c.Side - logo - status;
                int h = rows(avail, 8, natural, min);
                Ok(h <= natural, c.Name + ": rows never grow beyond their designed height (" + h + " of " + natural + ")");
                Ok(h >= min, c.Name + ": rows never shrink below the readable minimum (" + h + ", minimum " + min + ")");
                if (8 * natural <= avail) Eq(natural, h, c.Name + ": with room to spare the rows keep their designed height");
                if (8 * min <= avail) Ok(8 * h <= avail, c.Name + ": the eight rows end above the value card (" + 8 * h + " of " + avail + " px)");
            }
            // the Sandbox case is the one seen in the release-candidate screenshots: 8 rows of 55 px did not fit in 430 px
            int sandbox = rows(716 - 98 - 188, 8, 55, 45);
            Ok(sandbox < 55 && 8 * sandbox <= 430, "Windows Sandbox at 125 %: the rows shrink just enough (" + sandbox + " px each)");
            Eq(36, rows(100, 8, 44, 36), "a very short window: the rows stop at the minimum (the menu may then run under the card)");
            Eq(44, rows(10000, 8, 44, 36), "a tall window: designed height");
            Eq(44, rows(352, 8, 44, 36), "exactly enough room: designed height");
            Eq(43, rows(351, 8, 44, 36), "one pixel short: one pixel less per row");
            Eq(44, rows(500, 0, 44, 36), "no rows: designed height");
        }
    }
}
