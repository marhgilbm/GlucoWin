using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    /// <summary>v2.10.15 edge fix QA-07: the overlay stays inside the screen's usable area when its content grows.</summary>
    static partial class Runner
    {
        /// <summary>QA-07. Would fail if the overlay's shown position were taken from the saved origin alone (a wide overlay
        /// spilling past the right or bottom edge), if it jumped monitor or ignored a taskbar inset, if an effect margin moved
        /// the content, if an over-wide name pushed an ID out or shortened the ID, if an automatic shift wrote the saved
        /// position, or if a click on a shifted overlay counted as a drag.</summary>
        static void Test_QA15Edge_OverlayBounds()
        {
            var primary = new Rectangle(0, 0, 1518, 754);
            var one = new[] { primary };

            // 1. the reported case: saved origin (1240, 600), a 743 x 113 overlay, a 1518 x 754 work area, no margin
            Ok(OverlayForm.PlaceOverlay(new Point(1240, 600), new Size(743, 113), 0, one) == new Point(775, 600),
                "QA07: the reported overlay is shown at (775, 600), inside the work area (got " + OverlayForm.PlaceOverlay(new Point(1240, 600), new Size(743, 113), 0, one) + ")");
            Ok(OverlayForm.PlaceOverlay(new Point(100, 120), new Size(743, 113), 0, one) == new Point(100, 120), "QA07: an overlay already inside stays where it was put");

            // 2. a table of cases: each one must end inside the intended area, content placed the same whatever the margin
            var secondary = new Rectangle(-1280, 40, 1280, 984); // left of the primary, taskbar at its top
            var two = new[] { new Rectangle(0, 0, 1920, 1040), secondary };
            var cases = new[] {
                new { Name = "bottom overflow", Pref = new Point(100, 700), Box = new Size(300, 113), Areas = one, Want = primary },
                new { Name = "right and bottom", Pref = new Point(1500, 750), Box = new Size(400, 200), Areas = one, Want = primary },
                new { Name = "negative-origin monitor with a top taskbar", Pref = new Point(-300, 1000), Box = new Size(743, 200), Areas = two, Want = secondary },
                new { Name = "above the inset taskbar", Pref = new Point(-900, 10), Box = new Size(200, 100), Areas = two, Want = secondary },
                new { Name = "monitor no longer there", Pref = new Point(3000, 500), Box = new Size(400, 100), Areas = one, Want = primary },
                new { Name = "wider than the monitor", Pref = new Point(50, 50), Box = new Size(2000, 100), Areas = one, Want = primary } };
            foreach (var c in cases)
            {
                Ok(OverlayForm.OverlayArea(c.Pref, c.Areas) == c.Want, "QA07 " + c.Name + ": the intended monitor's work area is used");
                Point first = Point.Empty;
                foreach (int margin in new[] { 0, 12, 40 })
                {
                    var bmp = new Size(c.Box.Width + 2 * margin, c.Box.Height + 2 * margin);
                    var win = OverlayForm.PlaceOverlay(c.Pref, bmp, margin, c.Areas);
                    var content = new Rectangle(win.X + margin, win.Y + margin, c.Box.Width, c.Box.Height);
                    if (margin == 0) first = content.Location;
                    bool fits = c.Box.Width <= c.Want.Width ? c.Want.Contains(content) : content.Left == c.Want.Left && content.Top >= c.Want.Top && content.Bottom <= c.Want.Bottom;
                    Ok(fits, "QA07 " + c.Name + ", margin " + margin + ": the content " + content + " is inside " + c.Want);
                    Ok(content.Location == first, "QA07 " + c.Name + ", margin " + margin + ": an effect margin doesn't move the content");
                    Ok(OverlayForm.PlaceOverlay(c.Pref, bmp, margin, c.Areas) == win, "QA07 " + c.Name + ": the same place on every redraw");
                }
            }

            // 3. an over-wide pair of names drawn alike: whole, distinct IDs within the room left for the name
            float keepDpi = OverlayForm.Dpi;
            try
            {
                OverlayForm.Dpi = 1f;
                var s = Qa06Settings();
                var parts = PeopleNames.ShownParts(s, new[] { "", "qa06-person-a", "qa06-person-b", "qa06-literal" }.ToList(),
                    t => LabelLooks.PathLook(t.Replace('\u9F8D', '\u660E'), new FontFamily("Segoe UI"), (int)FontStyle.Bold, 15f));
                var a = parts["qa06-person-a"]; var b = parts["qa06-person-b"];
                Ok(a.Tag != null && b.Tag != null && a.Tag != b.Tag, "QA07: the two names drawn alike carry different IDs (" + a.Tag + ", " + b.Tag + ")");
                Func<string, int> measure = t => (int)Math.Ceiling(OverlayForm.NameWidth(t, "Segoe UI", true, 15f));
                foreach (int room in new[] { 300, 140, 40 })
                {
                    string fa = OverlayForm.FitRowName(a, measure, room), fb = OverlayForm.FitRowName(b, measure, room);
                    Ok(fa.EndsWith(" " + a.Tag) || fa == a.Tag, "QA07 room " + room + ": the first ID stays whole (" + fa + ")");
                    Ok(fb.EndsWith(" " + b.Tag) || fb == b.Tag, "QA07 room " + room + ": the second ID stays whole (" + fb + ")");
                    Ok(fa != fb, "QA07 room " + room + ": the two rows still differ");
                    Ok(measure(fa) <= room || fa == a.Tag, "QA07 room " + room + ": the first name fits the room (" + measure(fa) + " px)");
                }
                Ok(OverlayForm.FitRowName(a, measure, 5000) == a.Full, "QA07: a name with room to spare is shown whole");
                var lit = parts["qa06-literal"];
                string fl = OverlayForm.FitRowName(lit, measure, 200);
                Ok(lit.Tag == null && fl.EndsWith("\u2026") && measure(fl) <= 200, "QA07: a person's own '#..' text is shortened like any name, never kept as an ID (" + fl + ")");

                // growth then shrink: the saved position is never written; the preferred spot comes back
                s.OvX = 1240; s.OvY = 600;
                var grown = OverlayForm.PlaceOverlay(new Point(s.OvX, s.OvY), new Size(743, 113), 0, one);
                var shrunk = OverlayForm.PlaceOverlay(new Point(s.OvX, s.OvY), new Size(200, 60), 0, one);
                Ok(grown == new Point(775, 600) && shrunk == new Point(1240, 600) && s.OvX == 1240 && s.OvY == 600,
                    "QA07: grown it moves in, shrunk it returns to the saved spot; the saved position stays 1240,600");

                // a press on the shifted overlay: compared with where it is shown, not with the saved spot
                int saves = 0; s.SaveHook = () => saves++;
                Ok(!OverlayForm.EndPress(s, grown, grown) && s.OvX == 1240 && s.OvY == 600 && saves == 0, "QA07: a click on the shifted overlay is a click (no position written)");
                Ok(OverlayForm.EndPress(s, grown, new Point(400, 300)) && s.OvX == 400 && s.OvY == 300 && saves == 1, "QA07: a real drag saves the new spot once");
                Ok(OverlayForm.PlaceOverlay(new Point(s.OvX, s.OvY), new Size(743, 113), 0, one) == new Point(400, 300), "QA07: the dragged spot survives the next redraw");
            }
            finally { OverlayForm.Dpi = keepDpi; }

            // the app draws with these: the window's spot, the row names and the press all go through them
            string ov = File.ReadAllText(@"src\Overlay.cs");
            int sb = ov.IndexOf("void SetBitmap(", StringComparison.Ordinal);
            string setBitmap = sb < 0 ? "" : ov.Substring(sb, Math.Min(1600, ov.Length - sb));
            Ok(setBitmap.Contains("PlaceOverlay(") && !setBitmap.Contains("S.OvX =") && !setBitmap.Contains("S.Save()"), "QA07: the shown position comes from PlaceOverlay and is never saved there");
            Ok(ov.Contains("FitRowName(") && ov.Contains("EndPress(S,"), "QA07: the overlay fits row names and ends a press through the tested code");
            Ok(!setBitmap.Contains("new Point(Left, Top)"), "QA07: a redraw during a drag keeps the window where Windows has it, not at a stale WinForms spot");
            // the press compares where Windows shows the window (WinForms' Left/Top is not updated by UpdateLayeredWindow)
            int md = ov.IndexOf("protected override void OnMouseDown(", StringComparison.Ordinal);
            string down = md < 0 ? "" : ov.Substring(md, Math.Min(2400, ov.Length - md));
            Ok(down.Contains("var before = ShownOrigin();") && down.Contains("EndPress(S, before, ShownOrigin())") && ov.Contains("GetWindowRect(Handle, out"), "QA07: a press compares the shown origin Windows reports, before and after");
            Ok(ov.Contains("SystemEvents.DisplaySettingsChanged +=") && ov.Contains("SystemEvents.DisplaySettingsChanged -="), "QA07: a display change redraws the overlay (and the handler is removed)");
        }
    }
}
