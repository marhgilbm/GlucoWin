// The live reading's colour (overlay, tray icon, dashboard, quick panel) follows the same bands as the Statistics card:
// below the target red, in range green, above the target the "Out of range" colour, very high orange. A high reading is
// never shown in the same red as a low. Synthetic values only.
// ALM-02 (2.10.14): the bands are now exactly Stats.Band (very low under 54 dark red, very high over 250 orange), no
// longer the Very high alarm limit: the checks at 50, 250 and 260 below follow that, with 251 added. ALM-01: alarm
// colours come from the alarm's type (Draw.AlarmTypeColor), no longer from a reading.

using System.Drawing;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        static void Test_ValueColor_MatchesStatistics()
        {
            var s = new AppSettings();   // target 70-180, alarms Very low 54, Low 70, High 180, Very high 250
            int red = Draw.C(s.ColorAlarm).ToArgb(), green = Draw.C(s.ColorOk).ToArgb(), outc = Draw.C(s.ColorOut).ToArgb();
            int orange = Draw.VeryHighColor.ToArgb();
            Ok(orange == Color.FromArgb(230, 126, 34).ToArgb(), "VCOL Very high is the Statistics card's orange");
            Eq(Draw.VeryLowColor.ToArgb(), Draw.ValueColor(s, 50).ToArgb(), "VCOL 50 (very low): the Statistics card's dark red (ALM-02)");
            Eq(red, Draw.ValueColor(s, 69).ToArgb(), "VCOL 69 (low): red");
            Eq(green, Draw.ValueColor(s, 70).ToArgb(), "VCOL 70: in range, green");
            Eq(green, Draw.ValueColor(s, 180).ToArgb(), "VCOL 180: in range, green");
            Eq(outc, Draw.ValueColor(s, 181).ToArgb(), "VCOL 181 (high): Out of range colour, not red");
            Eq(outc, Draw.ValueColor(s, 249).ToArgb(), "VCOL 249 (high): Out of range colour");
            Eq(outc, Draw.ValueColor(s, 250).ToArgb(), "VCOL 250 (the Very high alarm fires, but Statistics counts it as high): Out of range colour (ALM-02)");
            Eq(orange, Draw.ValueColor(s, 251).ToArgb(), "VCOL 251 (very high): orange");
            Eq(orange, Draw.ValueColor(s, 400).ToArgb(), "VCOL 400 (very high): orange");

            // a person's own limits: High alarm 250 (the old default) no longer turns a high reading red
            s.Alarm(AlarmTypes.High).Threshold = 250; s.Alarm(AlarmTypes.VeryHigh).Threshold = 300;
            Eq(orange, Draw.ValueColor(s, 260).ToArgb(), "VCOL 260 with High alarm 250, Very high 300: very high in Statistics, orange (alarm limits never change the colour, ALM-02)");
            Eq(orange, Draw.ValueColor(s, 300).ToArgb(), "VCOL 300 with Very high 300: orange");
            for (int mg = 181; mg <= 500; mg++)
                if (Draw.ValueColor(s, mg).ToArgb() == red) { Ok(false, "VCOL no high reading is red (" + mg + ")"); break; }
        }
        static void Test_ValueColor_OverlayFollowsItsOwnColours()
        {
            var s = new AppSettings();   // overlay: low animation at 70 or lower, high at 250 or higher
            s.OvFxLowColor = unchecked((int)0xFF0000AA); s.OvFxHighColor = unchecked((int)0xFF00AA00);
            int low = Draw.C(s.OvFxLowColor).ToArgb(), high = Draw.C(s.OvFxHighColor).ToArgb(), alarm = Draw.C(s.ColorAlarm).ToArgb();
            Eq(low, Draw.OverlayValueColor(s, 70).ToArgb(), "VCOL overlay 70: the low animation colour");
            Eq(Draw.C(s.ColorOk).ToArgb(), Draw.OverlayValueColor(s, 120).ToArgb(), "VCOL overlay 120: in range colour");
            Eq(Draw.C(s.ColorOut).ToArgb(), Draw.OverlayValueColor(s, 200).ToArgb(), "VCOL overlay 200: Out of range colour (below the high level)");
            Eq(high, Draw.OverlayValueColor(s, 250).ToArgb(), "VCOL overlay 250: the high animation colour");
            s.OvFxHighLevel = 200;
            Eq(high, Draw.OverlayValueColor(s, 210).ToArgb(), "VCOL overlay follows the chosen high level (200)");
            s.OvFxHighEnabled = false;
            Eq(Draw.ValueColor(s, 260).ToArgb(), Draw.OverlayValueColor(s, 260).ToArgb(), "VCOL overlay: high animation off, the usual colours");

            // ALM-01: from the alarm's type, no longer from the reading
            Eq(high, Draw.AlarmTypeColor(s, AlarmTypes.High).ToArgb(), "VCOL overlay High alarm: the high animation colour, not red");
            Eq(low, Draw.AlarmTypeColor(s, AlarmTypes.Low).ToArgb(), "VCOL overlay Low alarm: the low animation colour");
            Eq(alarm, Draw.AlarmTypeColor(s, AlarmTypes.Obsolete).ToArgb(), "VCOL overlay No data alarm: Alarm colour");
            Eq(alarm, Draw.AlarmTypeColor(s, null).ToArgb(), "VCOL overlay with no alarm type (style preview): Alarm colour");

            string ov = System.IO.File.ReadAllText(@"src\Overlay.cs");
            Ok(!ov.Contains("Draw.C(S.ColorAlarm)"), "VCOL the overlay never paints an alarm in the fixed Alarm colour");
            Ok(!ov.Contains("Draw.ValueColor("), "VCOL the overlay number uses its own colours");
            Ok(!ov.Contains("FromArgb(230, 20, 40)") && !ov.Contains("255, 80, 80"), "VCOL the siren and scan alarm styles use the alarm colour, not a fixed red");
        }
        /// <summary>Draws a chart of readings at one level and counts pixels painted exactly in a colour.</summary>
        static int ChartPixels(AppSettings s, int mg, Color look)
        {
            var vals = new System.Collections.Generic.List<GlucoseValue>();
            long from = 1700000000000L, to = from + 6 * 3600000L;
            for (long t = from; t <= to; t += 300000L) vals.Add(new GlucoseValue(t, mg));
            int n = 0;
            using (var bmp = new Bitmap(600, 300))
            {
                using (var g = Graphics.FromImage(bmp)) { g.Clear(Color.Black); Draw.Chart(g, new RectangleF(0, 0, 600, 300), vals, from, to, s, false, null, Color.Empty, Color.Empty); }
                int want = look.ToArgb();
                for (int x = 0; x < bmp.Width; x++) for (int y = 0; y < bmp.Height; y++) if (bmp.GetPixel(x, y).ToArgb() == want) n++;
            }
            return n;
        }

        static void Test_ValueColor_ChartsUseCardColours()
        {
            var s = new AppSettings();
            s.ColorAlarm = unchecked((int)0xFFFF00FF); s.ColorOut = unchecked((int)0xFF00FFFF);
            Color low = Draw.C(s.ColorAlarm), high = Draw.C(s.ColorOut);
            Ok(ChartPixels(s, 60, low) > 0, "VCOL chart: low readings are drawn in the Alarm colour (the check sees it)");
            int hiInHigh = ChartPixels(s, 220, high), hiInLow = ChartPixels(s, 220, low);
            Ok(hiInHigh > 0 && hiInLow == 0, "VCOL chart: high readings are drawn in the Out of range colour, never the low colour (" + hiInHigh + ", " + hiInLow + ")");
            Ok(ChartPixels(s, 300, low) == 0 && ChartPixels(s, 300, Draw.VeryHighColor) > 0, "VCOL chart: very high readings orange, never the low colour");
            string dr = System.IO.File.ReadAllText(@"src\Draw.cs"), mf = System.IO.File.ReadAllText(@"src\MainForm.cs");
            Ok(dr.Contains("Pen(Color.FromArgb(150, C(s.ColorOut)), 1) { DashStyle = DashStyle.Dash })"), "VCOL chart: the High alarm line uses the Out of range colour");
            Ok(mf.Contains("\"ALERT: LOW GLUCOSE\"), Draw.C(S.ColorAlarm))") && mf.Contains("\"ALERT: HIGH GLUCOSE\"), Draw.C(S.ColorOut))"), "VCOL Mecha banner: low and high in the card colours");
        }
    }
}
