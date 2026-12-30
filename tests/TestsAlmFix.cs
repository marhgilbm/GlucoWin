// ALM-01 to ALM-05 (2.10.14): the alarm colours come from the alarm's own type, the number's colour from the Statistics
// bands, the most urgent alarm leads when several are on, and the one-time move of the old High and Very high defaults is
// the same on start-up and on import, with a notice the user can act on. Synthetic values only; no window is put on screen.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        static Reading AlmR(int mg, float rate) { return new Reading { Time = Gl.Now() - 60000, Mgdl = mg, Rate = rate }; }

        static int AlmArgb(Color c) { return c.ToArgb(); }

        /// <summary>The pixel is the chart line's colour c (drawn at alpha 120 on black), within 4 per channel.</summary>
        static bool AlmLine(Color p, Color c)
        {
            Func<int, int> b = v => (int)Math.Round(v * 120 / 255.0);
            return Math.Abs(p.R - b(c.R)) <= 4 && Math.Abs(p.G - b(c.G)) <= 4 && Math.Abs(p.B - b(c.B)) <= 4;
        }

        /// <summary>ALM-01. Would fail if the overlay chose an alarm's colour from the reading again (a High alarm at 180, or with a
        /// High limit inside the target, would be the Alarm colour or green instead of the high animation colour).</summary>
        static void Test_AlmFix_01_ActiveType()
        {
            var a = new MpAlarms("visual"); a.Rows.Add("");
            var S = a.S;
            S.OvFxLowColor = unchecked((int)0xFF2040FF); S.OvFxHighColor = unchecked((int)0xFFFFA000); S.ColorAlarm = unchecked((int)0xFFFF00FF);
            int hi = AlmArgb(Draw.C(S.OvFxHighColor)), lo = AlmArgb(Draw.C(S.OvFxLowColor)), al = AlmArgb(Draw.C(S.ColorAlarm));

            // a fresh High at exactly 180: the alarm is high-coloured, the number is still in range
            a.Reading("", 180);
            Eq(AlarmTypes.High, a.C.OverlayState.Type, "ALM01 180: the active alarm is High");
            Eq(hi, AlmArgb(Draw.AlarmTypeColor(S, a.C.OverlayState.Type)), "ALM01 180: the High alarm uses the high animation colour");
            Eq(AlmArgb(Draw.C(S.ColorOk)), AlmArgb(Draw.ValueColor(S, 180)), "ALM01 180: the number itself stays in range (green)");
            int sets = a.OverlaySets, fires = a.C.Pending.Count;
            for (int i = 0; i < 5; i++) a.C.Present();
            Eq(sets, a.OverlaySets, "ALM01: repainting does not tell the overlay again (no animation restart)");
            a.Reading("", 200);
            Ok(a.C.Pending.Count == fires && a.OverlaySets == sets, "ALM01: a newer reading for the same High adds no alarm and keeps the overlay as it is");

            // the same person's alarm changes type: the overlay is told, and the colour follows
            a.Reading("", 260);
            Eq(AlarmTypes.VeryHigh, a.C.OverlayState.Type, "ALM01 260: Very high now leads");
            Ok(a.OverlaySets > sets, "ALM01: a type change for the same owners updates the overlay");
            Eq(hi, AlmArgb(Draw.AlarmTypeColor(S, a.C.OverlayState.Type)), "ALM01: Very high uses the high animation colour");

            // a High limit inside the target range (160 with 70-180)
            a = new MpAlarms("visual"); a.Rows.Add(""); S = a.S;
            S.OvFxHighColor = unchecked((int)0xFFFFA000);
            S.Alarm(AlarmTypes.High).Threshold = 160;
            a.Reading("", 165);
            Eq(AlarmTypes.High, a.C.OverlayState.Type, "ALM01 custom High 160: 165 raises High");
            Eq(AlmArgb(Draw.C(S.OvFxHighColor)), AlmArgb(Draw.AlarmTypeColor(S, AlarmTypes.High)), "ALM01 custom High inside the target: high animation colour, not the Alarm colour");

            // lows
            a = new MpAlarms("visual"); a.Rows.Add(""); S = a.S; S.OvFxLowColor = unchecked((int)0xFF2040FF);
            a.Reading("", 70);
            Eq(AlarmTypes.Low, a.C.OverlayState.Type, "ALM01 70: Low (inclusive)");
            Eq(AlmArgb(Draw.C(S.OvFxLowColor)), AlmArgb(Draw.AlarmTypeColor(S, a.C.OverlayState.Type)), "ALM01 Low: the low animation colour");

            // rising and falling fast inside the range
            foreach (var t in new[] { AlarmTypes.Rising, AlarmTypes.Falling })
            {
                a = new MpAlarms("visual"); a.Rows.Add(""); S = a.S;
                S.OvFxLowColor = unchecked((int)0xFF2040FF); S.OvFxHighColor = unchecked((int)0xFFFFA000);
                var c = S.Alarm(t); c.Enabled = true; c.Mode = "visual"; c.Threshold = 10; c.Border = t == AlarmTypes.Rising ? 0 : 400;
                a.M[""].Check(AlmR(120, t == AlarmTypes.Rising ? 5f : -5f)); a.C.Reconcile(false);
                Eq(t, a.C.OverlayState.Type, "ALM01 120 " + t + ": the alarm is " + t);
                int want = t == AlarmTypes.Rising ? AlmArgb(Draw.C(S.OvFxHighColor)) : AlmArgb(Draw.C(S.OvFxLowColor));
                Eq(want, AlmArgb(Draw.AlarmTypeColor(S, t)), "ALM01 " + t + " inside the range: its direction's colour");
            }

            // no data, no alarm (a style preview), unknown
            S = new AppSettings(); S.ColorAlarm = unchecked((int)0xFFFF00FF);
            al = AlmArgb(Draw.C(S.ColorAlarm));
            Eq(al, AlmArgb(Draw.AlarmTypeColor(S, AlarmTypes.Obsolete)), "ALM01 No data: the Alarm colour");
            Eq(al, AlmArgb(Draw.AlarmTypeColor(S, null)), "ALM01 no alarm (style preview): the Alarm colour");
            Eq(al, AlmArgb(Draw.AlarmTypeColor(S, "something_new")), "ALM01 unknown type: the Alarm colour");
            foreach (var t in new[] { AlarmTypes.VeryLow, AlarmTypes.Low, AlarmTypes.Falling }) Eq(-1, AlarmTypes.Direction(t), "ALM01 " + t + " is a low");
            foreach (var t in new[] { AlarmTypes.High, AlarmTypes.VeryHigh, AlarmTypes.Rising }) Eq(1, AlarmTypes.Direction(t), "ALM01 " + t + " is a high");

            string ov = File.ReadAllText(@"src\Overlay.cs"), mf = File.ReadAllText(@"src\MainForm.cs"), dr = File.ReadAllText(@"src\Draw.cs");
            Ok(ov.Contains("Draw.AlarmTypeColor(S, AlarmOn && (AlarmFx || Flash) ? Alarms.Type : null)"), "ALM01: the overlay's alarm colour comes from the active alarm's type");
            Ok(ov.Contains("MarkColour(pr.P.Id)") && ov.Contains("MarkColour(\"\")"), "ALM01: each line's marker comes from that person's alarm");
            Ok(ov.Contains(".Append(Alarms.Key)"), "ALM01: the overlay redraws when an alarm type changes");
            Ok(mf.Contains("overlay.Alarms = center.OverlayState;"), "ALM01: the alarm types reach the overlay through the update path");
            Ok(!dr.Contains("OverlayAlarmColor") && !ov.Contains("OverlayAlarmColor"), "ALM01: the reading-based alarm colour is gone");
        }

        static Color AlmExpected(AppSettings s, int mg)
        {
            // written out independently of Draw: the bands of the Statistics card
            if (mg < s.TargetMin) return mg < 54 ? Color.FromArgb(183, 28, 28) : Draw.C(s.ColorAlarm);
            if (mg > s.TargetMax) return mg > 250 ? Color.FromArgb(230, 126, 34) : Draw.C(s.ColorOut);
            return Draw.C(s.ColorOk);
        }

        /// <summary>ALM-02. Would fail if a reading's colour came from the alarm limits again, or a chart line crossing a band were
        /// drawn in one end's colour.</summary>
        static void Test_AlmFix_02_BandParity()
        {
            var s = new AppSettings();
            s.ColorAlarm = unchecked((int)0xFFFF00FF); s.ColorOut = unchecked((int)0xFF00FFFF); s.ColorOk = unchecked((int)0xFF00FF00);
            var cases = new[] { new[] { 53, -2 }, new[] { 54, -1 }, new[] { 69, -1 }, new[] { 70, 0 }, new[] { 180, 0 }, new[] { 181, 1 }, new[] { 249, 1 }, new[] { 250, 1 }, new[] { 251, 2 } };
            foreach (var c in cases)
            {
                Eq(c[1], Stats.Band(c[0], s.TargetMin, s.TargetMax), "ALM02 Stats.Band(" + c[0] + ") is unchanged");
                Eq(AlmArgb(AlmExpected(s, c[0])), AlmArgb(Draw.ValueColor(s, c[0])), "ALM02 " + c[0] + " mg/dL: the Statistics band's colour");
            }
            int bad = 0;
            foreach (var t in new[] { new[] { 70, 180 }, new[] { 80, 160 }, new[] { 60, 260 }, new[] { 100, 120 } })
            {
                s.TargetMin = t[0]; s.TargetMax = t[1];
                for (int mg = 30; mg <= 450; mg++) if (AlmArgb(Draw.ValueColor(s, mg)) != AlmArgb(AlmExpected(s, mg))) bad++;
            }
            Eq(0, bad, "ALM02: every value 30-450 matches the Statistics bands for four target ranges");

            s = new AppSettings(); s.ColorOut = unchecked((int)0xFF00FFFF);
            s.Alarm(AlarmTypes.High).Threshold = 250; s.Alarm(AlarmTypes.VeryHigh).Threshold = 300;
            Eq(AlmArgb(Draw.VeryHighColor), AlmArgb(Draw.ValueColor(s, 260)), "ALM02 260 with Very high alarm 300: orange (the alarm limit doesn't change the colour)");
            Eq(AlmArgb(Draw.C(s.ColorOut)), AlmArgb(Draw.ValueColor(s, 250)), "ALM02 250: high, the Out of range colour");

            // the overlay's level animations still colour the number while they are on, and only then
            s = new AppSettings(); s.OvFxHighColor = unchecked((int)0xFF123456); s.OvFxLowColor = unchecked((int)0xFF654321);
            s.OvFxHighEnabled = true; s.OvFxHighLevel = 200; s.OvFxLowEnabled = true; s.OvFxLowLevel = 65;
            Eq(AlmArgb(Draw.C(s.OvFxHighColor)), AlmArgb(Draw.OverlayValueColor(s, 210)), "ALM02 high level animation on: the number takes its colour");
            Eq(AlmArgb(Draw.C(s.OvFxLowColor)), AlmArgb(Draw.OverlayValueColor(s, 60)), "ALM02 low level animation on: the number takes its colour");
            Eq(AlmArgb(Draw.ValueColor(s, 190)), AlmArgb(Draw.OverlayValueColor(s, 190)), "ALM02 below the animation level: the band colour");
            s.OvFxHighEnabled = false; s.OvFxLowEnabled = false;
            Eq(AlmArgb(Draw.ValueColor(s, 210)), AlmArgb(Draw.OverlayValueColor(s, 210)), "ALM02 overrides off: the band colour");

            // a chart line from 170 to 260 (10 minutes apart, so joined) crosses in range, high and very high: each part in its own colour
            s = new AppSettings();
            s.ColorOk = unchecked((int)0xFF00FF00); s.ColorOut = unchecked((int)0xFF00FFFF); s.ColorAlarm = unchecked((int)0xFFFF00FF);
            var vals = new List<GlucoseValue>();
            long from = 1700000000000L;
            vals.Add(new GlucoseValue(from, 170)); vals.Add(new GlucoseValue(from + 600000L, 260));
            int green = 0, cyan = 0, orange = 0, magenta = 0;
            using (var bmp = new Bitmap(600, 300))
            {
                using (var g = Graphics.FromImage(bmp)) { g.Clear(Color.Black); Draw.Chart(g, new RectangleF(0, 0, 600, 300), vals, from, from + 600000L, s, false, null, Color.Empty, Color.Empty); }
                // the line is drawn at 120/255 over the black background: look for each colour as blended
                for (int x = 0; x < bmp.Width; x++) for (int y = 0; y < bmp.Height; y++)
                {
                    var p = bmp.GetPixel(x, y);
                    if (AlmLine(p, Draw.C(s.ColorOk))) green++;
                    else if (AlmLine(p, Draw.C(s.ColorOut))) cyan++;
                    else if (AlmLine(p, Draw.VeryHighColor)) orange++;
                    else if (AlmLine(p, Draw.C(s.ColorAlarm))) magenta++;
                }
            }
            Ok(green > 0 && cyan > 0 && orange > 0, "ALM02 chart: a line from 170 to 260 is drawn green, then the Out of range colour, then orange (" + green + "/" + cyan + "/" + orange + ")");
            Eq(0, magenta, "ALM02 chart: no part of a rising high line is in the low colour");
            string dr = File.ReadAllText(@"src\Draw.cs");
            Ok(dr.Contains("BandCuts(") && dr.Contains("Stats.Band(mg, s.TargetMin, s.TargetMax)"), "ALM02: colours and band edges come from Stats.Band and the target range");

            // the alarms themselves are unchanged: inclusive limits
            var ms = new AppSettings(); ms.AlarmsEnabled = true; ms.InactiveEnabled = false;
            var m = new AlarmManager(ms); var fired = new List<string>();
            m.Fired += (t, r) => fired.Add(t);
            m.Check(AlmR(179, 0)); Ok(!fired.Contains(AlarmTypes.High), "ALM02: 179 raises no High alarm");
            m.Check(AlmR(180, 0)); Ok(fired.Contains(AlarmTypes.High), "ALM02: 180 raises the High alarm (inclusive)");
        }

        static string AlmLegacy(int high, int veryHigh, bool highOn, bool vhOn, bool highCustom, string extra)
        {
            return "{\"Alarms\":[{\"Type\":\"very_low\",\"Enabled\":true,\"Threshold\":54,\"RepeatMin\":5,\"SoundSec\":30},"
                + "{\"Type\":\"low\",\"Enabled\":true,\"Threshold\":70,\"RepeatMin\":15,\"SoundSec\":30},"
                + "{\"Type\":\"high\",\"Enabled\":" + (highOn ? "true" : "false") + ",\"Threshold\":" + high + ",\"RepeatMin\":30,\"SoundSec\":30" + (highCustom ? ",\"Customized\":true" : "") + "},"
                + "{\"Type\":\"very_high\",\"Enabled\":" + (vhOn ? "true" : "false") + ",\"Threshold\":" + veryHigh + ",\"RepeatMin\":15,\"SoundSec\":30}]"
                + (extra ?? "") + "}";
        }

        /// <summary>ALM-03. Would fail if an imported settings file from 2.10.13 or older kept the old 250/300 defaults, if a
        /// customised or newer file were changed, or if a failed save left moved limits (or a notice) behind.</summary>
        static void Test_AlmFix_03_ImportMigration()
        {
            var cur = new AppSettings();
            string curBefore = Json.Ser(cur);

            var plan = SettingsTransfer.Prepare(AlmLegacy(250, 300, true, true, false, null), cur, x => false);
            var p = plan.Settings;
            Ok(p.Alarm(AlarmTypes.High).Threshold == 180 && p.Alarm(AlarmTypes.VeryHigh).Threshold == 250, "ALM03 import: old defaults 250/300 become 180/250");
            Ok(p.AlarmDefaults == AppSettings.CurrentAlarmDefaults && plan.AlarmChanges != null && plan.AlarmChanges.Changes.Count == 2, "ALM03 import: marker set, both changes recorded");
            Ok(p.Alarm(AlarmTypes.Low).Threshold == 70 && p.Alarm(AlarmTypes.VeryLow).Threshold == 54, "ALM03 import: Low and Very low untouched");
            Eq(curBefore, Json.Ser(cur), "ALM03 import: preparing (and then cancelling) changes nothing in the running settings");

            // same decision as on start-up
            bool save; var loaded = AppSettings.FromText(AlmLegacy(250, 300, true, true, false, null), out save);
            Ok(loaded.Alarm(AlarmTypes.High).Threshold == p.Alarm(AlarmTypes.High).Threshold && loaded.Alarm(AlarmTypes.VeryHigh).Threshold == p.Alarm(AlarmTypes.VeryHigh).Threshold
                && loaded.AlarmNotice == p.AlarmNotice, "ALM03: start-up and import decide the same way");

            // one old default, one own value (mmol/L user)
            plan = SettingsTransfer.Prepare(AlmLegacy(200, 300, true, true, false, ",\"UseMmol\":true"), cur, x => false);
            Ok(plan.Settings.Alarm(AlarmTypes.High).Threshold == 200 && plan.Settings.Alarm(AlarmTypes.VeryHigh).Threshold == 250, "ALM03: High 200 (own value) kept, Very high 300 moved to 250");
            Eq(1, plan.AlarmChanges.Changes.Count, "ALM03: one change recorded");
            // a limit marked customised is kept even at 250
            plan = SettingsTransfer.Prepare(AlmLegacy(250, 320, true, true, true, null), cur, x => false);
            Ok(plan.Settings.Alarm(AlarmTypes.High).Threshold == 250 && plan.Settings.Alarm(AlarmTypes.VeryHigh).Threshold == 320 && plan.AlarmChanges.Changes.Count == 0, "ALM03: customised 250 and own 320 kept");
            // disabled alarms move too, and stay off
            plan = SettingsTransfer.Prepare(AlmLegacy(250, 300, false, false, false, null), cur, x => false);
            Ok(plan.Settings.Alarm(AlarmTypes.High).Threshold == 180 && !plan.Settings.Alarm(AlarmTypes.High).Enabled && !plan.Settings.Alarm(AlarmTypes.VeryHigh).Enabled, "ALM03: disabled alarms move and stay disabled");
            // ordering guard: an own Very high of 175 would be below the new High of 180, so High stays
            plan = SettingsTransfer.Prepare(AlmLegacy(250, 175, true, true, false, null), cur, x => false);
            Ok(plan.Settings.Alarm(AlarmTypes.High).Threshold == 250 && plan.Settings.Alarm(AlarmTypes.VeryHigh).Threshold == 175, "ALM03 guard: High is never moved to or above Very high (175)");
            // current and newer markers: nothing changes, the marker is never lowered
            plan = SettingsTransfer.Prepare(AlmLegacy(250, 300, true, true, false, ",\"AlarmDefaults\":2"), cur, x => false);
            Ok(plan.Settings.Alarm(AlarmTypes.High).Threshold == 250 && plan.AlarmChanges == null, "ALM03: a file already at marker 2 keeps 250/300 (chosen on purpose)");
            plan = SettingsTransfer.Prepare(AlmLegacy(250, 300, true, true, false, ",\"AlarmDefaults\":7"), cur, x => false);
            Ok(plan.Settings.Alarm(AlarmTypes.High).Threshold == 250 && plan.Settings.AlarmDefaults == 7, "ALM03: a newer marker (7) is left as it is");
            // a pending notice from another computer is never replayed
            plan = SettingsTransfer.Prepare(AlmLegacy(180, 250, true, true, false, ",\"AlarmDefaults\":2,\"AlarmNotice\":\"high:250:180\""), cur, x => false);
            Eq("", plan.Settings.AlarmNotice, "ALM03: an imported file's notice is dropped");
            var mine = new AppSettings(); mine.AlarmNotice = "high:250:180";
            Ok(!SettingsTransfer.ForExport(mine).Contains("AlarmNotice\":\"high"), "ALM03: an export never carries the notice");
            // people, history and bindings are not touched
            var withPeople = AlmLegacy(250, 300, true, true, false, ",\"MainHistoryId\":\"x1\"");
            var a0 = AppSettings.FromText(withPeople.Replace("\"Alarms\"", "\"AlarmDefaults\":2,\"Alarms\""), out save);
            var a1 = AppSettings.FromText(withPeople, out save);
            Ok(a0.MainHistoryFile == a1.MainHistoryFile && Json.Ser(a0.People) == Json.Ser(a1.People), "ALM03: history file and people unchanged by the move");

            // start-up with a write failure: the limits stay as they were, no notice; the next good start moves them once
            string file = AppSettings.FilePath; string orig = File.Exists(file) ? File.ReadAllText(file) : null;
            try
            {
                File.WriteAllText(file, AlmLegacy(250, 300, true, true, false, null));
                AppSettings.ForceSaveFailure = true;
                var f1 = AppSettings.Load();
                AppSettings.ForceSaveFailure = false;
                Ok(f1.Alarm(AlarmTypes.High).Threshold == 250 && f1.Alarm(AlarmTypes.VeryHigh).Threshold == 300 && f1.AlarmNotice == "" && f1.AlarmDefaults == 0,
                    "ALM03 save failure: limits, marker and notice as they were (" + f1.Alarm(AlarmTypes.High).Threshold + "/" + f1.AlarmDefaults + "/" + f1.AlarmNotice + ")");
                var f2 = AppSettings.Load();
                Ok(f2.Alarm(AlarmTypes.High).Threshold == 180 && f2.AlarmNotice != "", "ALM03: the next start moves them and keeps the notice");
                Ok(File.ReadAllText(file).Contains("\"AlarmDefaults\":2"), "ALM03: and records it on disk");
                var f3 = AppSettings.Load();
                Ok(f3.Alarm(AlarmTypes.High).Threshold == 180 && f3.AlarmNotice == f2.AlarmNotice, "ALM03: a restart before Got it: same limits, the notice still pending");
            }
            finally
            {
                AppSettings.ForceSaveFailure = false;
                if (orig != null) File.WriteAllText(file, orig); else File.Delete(file);
            }
            string st = File.ReadAllText(@"src\Settings.cs"), pg = File.ReadAllText(@"src\Pages.cs");
            Ok(st.Contains("if (written) Log.I(AlarmMigration.Describe(s.alarmMigration));"), "ALM03: start-up logs the move only after it is saved");
            int w = pg.IndexOf("Paths.WriteAtomic(AppSettings.FilePath"), l = pg.IndexOf("Log.I(\"Settings import: \" + AlarmMigration.Describe(plan.AlarmChanges))");
            Ok(w > 0 && l > w, "ALM03: an import logs the move only after the file is written");
        }

        /// <summary>ALM-04. Would fail if the overlay's shared colour followed the main person or the newest alarm instead of the
        /// most urgent one, or if a person's marker took another person's colour.</summary>
        static void Test_AlmFix_04_MultipleOwners()
        {
            foreach (bool mainFirst in new[] { true, false })
            {
                var a = new MpAlarms("visual"); a.Rows.UnionWith(new[] { "", "ben" });
                if (mainFirst) { a.Reading("", 220); a.Reading("ben", 48); } else { a.Reading("ben", 48); a.Reading("", 220); }
                string w = mainFirst ? "ALM04 main first: " : "ALM04 Ben first: ";
                var st = a.C.OverlayState;
                Ok(st.Type == AlarmTypes.VeryLow && st.Owner == "ben", w + "Ben's Very low leads (" + st.Type + "@" + st.Owner + ")");
                Ok(st.ByOwner[""] == AlarmTypes.High && st.ByOwner["ben"] == AlarmTypes.VeryLow, w + "each line marks its own alarm");
                // acknowledge only the Very low
                var vl = a.C.Pending.Where(e => e.Owner == "ben").ToList();
                foreach (var e in vl) a.C.Ack(e);
                st = a.C.OverlayState;
                Ok(st.Type == AlarmTypes.High && st.Owner == "" && !st.ByOwner.ContainsKey("ben"), w + "after Ben's Very low is dismissed the main person's High leads");
                a.Reading("", 110);
                Ok(a.C.OverlayState.Type == null && !a.Fx, w + "the last alarm clears: nothing left");
            }
            // ties go to the owner ID, whatever the order or which person is main
            foreach (bool annaFirst in new[] { true, false })
            {
                var a = new MpAlarms("visual"); a.Rows.UnionWith(new[] { "anna", "ben" });
                if (annaFirst) { a.Reading("anna", 50); a.Reading("ben", 49); } else { a.Reading("ben", 49); a.Reading("anna", 50); }
                Eq("anna", a.C.OverlayState.Owner, "ALM04 two Very lows: the same one leads in either order");
            }
            // a person whose line isn't shown, or a sound-only alarm, doesn't take over the shared colour
            var b = new MpAlarms("visual"); b.Rows.Add("");
            b.Reading("", 220); b.Reading("ben", 48);
            Ok(b.C.OverlayState.Type == AlarmTypes.High && !b.C.OverlayState.ByOwner.ContainsKey("ben"), "ALM04: Ben's line hidden: his Very low doesn't colour the overlay");
            b = new MpAlarms("visual"); b.Rows.UnionWith(new[] { "", "ben" });
            b.S.Alarm(AlarmTypes.VeryLow).Mode = "sound";
            b.Reading("", 220); b.Reading("ben", 48);
            Ok(b.C.OverlayState.Type == AlarmTypes.High, "ALM04: a sound-only Very low doesn't take over the overlay");
            // the same person going from High to Very low: one owner, the more urgent type
            b = new MpAlarms("visual"); b.Rows.Add("");
            b.Reading("", 220); b.Reading("", 50);
            Eq(AlarmTypes.VeryLow, b.C.OverlayState.ByOwner[""], "ALM04: the same person's newer, more urgent alarm marks their line");
            // sounds: one per new alarm, none from redrawing
            b = new MpAlarms("both"); b.Rows.UnionWith(new[] { "", "ben" });
            b.Reading("", 220); b.Reading("ben", 48);
            int sounds = b.Sounds;
            for (int i = 0; i < 4; i++) b.C.Present();
            b.Reading("", 221);
            Eq(sounds, b.Sounds, "ALM04: redrawing and repeat readings never sound again");
            Ok(sounds <= 2, "ALM04: at most one sound per new alarm (" + sounds + ")");
        }

        static void AlmClick(Control c) { typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { EventArgs.Empty }); }

        /// <summary>ALM-05. Would fail if the moved limits were not told to the user once (old and new values, in their units),
        /// if the notice came back after Got it, or for someone whose limits did not move.</summary>
        static void Test_AlmFix_05_Notice()
        {
            var snap = I18nTestState.Capture();
            try
            {
                I18n.Init("en");
                bool save;
                var s = AppSettings.FromText(AlmLegacy(250, 300, true, true, false, null), out save);
                string text = AlarmMigration.NoticeText(s);
                Ok(text != null && text.Contains("High alarm changed from 250 to 180 mg/dL") && text.Contains("Very high alarm changed from 300 to 250 mg/dL"), "ALM05 mg/dL: " + text);
                Ok(text.Contains("even if you had chosen that value yourself"), "ALM05: the notice says a chosen 250/300 was moved too");
                var m = AppSettings.FromText(AlmLegacy(250, 300, true, true, false, ",\"UseMmol\":true"), out save);
                string tm = AlarmMigration.NoticeText(m);
                Ok(tm.Contains("from 13.9 to 10.0 mmol/L") && tm.Contains("from 16.6 to 13.9 mmol/L"), "ALM05 mmol/L: " + tm);
                var one = AppSettings.FromText(AlmLegacy(200, 300, true, true, false, null), out save);
                string to = AlarmMigration.NoticeText(one);
                Ok(to != null && !to.Contains("Your High alarm") && to.Contains("Very high alarm changed from 300 to 250"), "ALM05: only the limits that moved are listed");

                // the banner: both buttons, accessible, and Got it is final
                int reviews = 0, gots = 0;
                var bar = MainForm.AlarmNoticeBanner(s, () => reviews++, () => gots++);
                Ok(bar != null && bar.AccessibleRole == AccessibleRole.Alert && bar.AccessibleName == "Alarm limits updated" && bar.AccessibleDescription == text, "ALM05: the banner is an accessible alert with the text");
                var rev = bar.Controls.Find("review", true).FirstOrDefault() as Button; var ok = bar.Controls.Find("gotIt", true).FirstOrDefault() as Button;
                Ok(rev != null && ok != null && rev.Text == "Review alarm settings" && ok.Text == "Got it" && rev.TabIndex < ok.TabIndex, "ALM05: Review alarm settings, then Got it, in tab order");
                AlmClick(rev); AlmClick(ok);
                // laid out as a stack: no empty band between the title, the text and the buttons
                bar.Width = 1400; bar.PerformLayout();
                foreach (Control c in bar.Controls) c.PerformLayout();
                Control hd = bar.Controls.Find("title", true)[0], tx = bar.Controls.Find("text", true)[0];
                var hdTop = bar.PointToScreen(Point.Empty); Func<Control, int> top = c => c.PointToScreen(Point.Empty).Y - hdTop.Y;
                int gap1 = top(tx) - (top(hd) + hd.Height), gap2 = top(rev) - (top(tx) + tx.Height);
                Ok(gap1 >= 0 && gap1 <= Theme.S(16) && gap2 >= 0 && gap2 <= Theme.S(20), "ALM05: title, text and buttons follow each other without a gap (" + gap1 + ", " + gap2 + ")");
                Ok(reviews == 1 && gots == 1, "ALM05: each button runs its action");
                bar.Dispose();
                string mf = File.ReadAllText(@"src\MainForm.cs");
                Ok(mf.Contains("AckAlarmNotice(); ShowSettings(5);") || (mf.Contains("AckAlarmNotice()") && mf.Contains("ShowSettings(5)")), "ALM05: Review opens the Alarms page and ends the notice");

                // restart before Got it: still there; after: gone
                var back = AppSettings.FromText(Json.Ser(s), out save);
                Ok(AlarmMigration.NoticeText(back) == text, "ALM05: a restart before Got it shows the same notice");
                back.AlarmNotice = "";
                Ok(MainForm.AlarmNoticeBanner(AppSettings.FromText(Json.Ser(back), out save), () => { }, () => { }) == null, "ALM05: after Got it no notice comes back");

                // no notice when nothing moved
                Ok(AlarmMigration.NoticeText(new AppSettings()) == null, "ALM05: a new installation gets no notice");
                foreach (var f in new[] { AlmLegacy(250, 300, true, true, false, ",\"AlarmDefaults\":2"), AlmLegacy(200, 280, true, true, false, null), AlmLegacy(250, 175, true, true, false, null), AlmLegacy(180, 250, true, true, false, null) })
                    Ok(AlarmMigration.NoticeText(AppSettings.FromText(f, out save)) == null, "ALM05: no notice when no limit moved: " + f.Substring(f.IndexOf("\"high\""), 40));
                // a malformed notice is dropped, never shown
                var bad = new AppSettings(); bad.AlarmNotice = "high:abc:180;low:70:60";
                Ok(MainForm.AlarmNoticeBanner(bad, () => { }, () => { }) == null && bad.AlarmNotice == "", "ALM05: a malformed notice is cleared, not shown");
                // import: success keeps the notice for after the restart, cancel changes nothing
                var cur = new AppSettings();
                var plan = SettingsTransfer.Prepare(AlmLegacy(250, 300, true, true, false, null), cur, x => false);
                Ok(AlarmMigration.NoticeText(AppSettings.FromText(Json.Ser(plan.Settings), out save)) != null && cur.AlarmNotice == "", "ALM05 import: the saved file holds the notice; the running settings (cancel) none");

                // shown only once the Terms are accepted (the main window is made after them)
                string pr = File.ReadAllText(@"src\Program.cs");
                int terms = pr.IndexOf("TermsGate.Run"), main = pr.IndexOf("new MainForm(");
                Ok(terms > 0 && main > terms, "ALM05: the main window, and so the notice, comes only after the Terms");
                Ok(mf.IndexOf("AddAlarmNotice();") > mf.IndexOf("AddBetaBanner();"), "ALM05: the notice is added with the window, so a tray-only start shows it when the window opens");

                // the four new texts in all 13 languages, placeholders kept
                var ids = new[] { 996, 997, 998, 999 };
                var langs = new[] { "en", "de", "es", "fil", "fr", "it", "ja", "nl", "pl", "pt", "ru", "tr", "zh" };
                var english = ids.Select(i => I18n.Text(i)).ToArray();
                Ok(english[0] == "Alarm limits updated" && english[3] == "Review alarm settings", "ALM05: the English texts");
                int missing = 0; var notes = new List<string>();
                foreach (var l in langs)
                {
                    I18n.Init(l);
                    for (int k = 0; k < ids.Length; k++)
                    {
                        string t = I18n.Text(ids[k]);
                        if (string.IsNullOrEmpty(t) || (l != "en" && t == english[k])) { missing++; notes.Add(l + ":" + ids[k]); }
                        if (ids[k] == 997 && !(t.Contains("{0}") && t.Contains("{1}") && t.Contains("{2}"))) { missing++; notes.Add(l + ":997 placeholders"); }
                    }
                    Ok(AlarmMigration.NoticeText(s).Contains("250") && AlarmMigration.NoticeText(s).Contains("180"), "ALM05 " + l + ": the notice shows the values");
                }
                Eq(0, missing, "ALM05: 4 texts translated in 13 languages " + string.Join(", ", notes));
            }
            finally { I18nTestState.Restore(snap); }
        }
    }
}
