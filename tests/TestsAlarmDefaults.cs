// Alarm defaults 2: High and Very high follow the 70-180 mg/dL target range and the reports' "very high" band (180 and
// 250 mg/dL instead of 250 and 300). A settings file from before moves only the limits still at the old default that the
// person never changed; limits the person chose stay. Synthetic settings only.

using System;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        static string AlarmFile(int high, int veryHigh, bool highCustom, bool vhCustom, string extra)
        {
            return "{\"Alarms\":[{\"Type\":\"very_low\",\"Enabled\":true,\"Threshold\":54,\"RepeatMin\":5,\"SoundSec\":30},"
                + "{\"Type\":\"low\",\"Enabled\":true,\"Threshold\":70,\"RepeatMin\":15,\"SoundSec\":30},"
                + "{\"Type\":\"high\",\"Enabled\":true,\"Threshold\":" + high + ",\"RepeatMin\":30,\"SoundSec\":30" + (highCustom ? ",\"Customized\":true" : "") + "},"
                + "{\"Type\":\"very_high\",\"Enabled\":true,\"Threshold\":" + veryHigh + ",\"RepeatMin\":15,\"SoundSec\":30" + (vhCustom ? ",\"Customized\":true" : "") + "}]"
                + (extra ?? "") + "}";
        }

        static AppSettings AlarmLoad(string text, out bool save)
        {
            var s = AppSettings.FromText(text, out save);
            return s;
        }

        static void Test_AlarmDefaults_NewAndUpdated()
        {
            var fresh = new AppSettings();
            Ok(fresh.Alarm(AlarmTypes.VeryLow).Threshold == 54 && fresh.Alarm(AlarmTypes.Low).Threshold == 70, "ALD new setup: Very low 54, Low 70");
            Ok(fresh.Alarm(AlarmTypes.High).Threshold == 180 && fresh.Alarm(AlarmTypes.VeryHigh).Threshold == 250, "ALD new setup: High 180, Very high 250");
            Ok(fresh.Alarm(AlarmTypes.Low).Threshold == fresh.TargetMin && fresh.Alarm(AlarmTypes.High).Threshold == fresh.TargetMax,
                "ALD new setup: Low and High equal the default target range");
            Ok(fresh.Alarm(AlarmTypes.VeryLow).Threshold == Stats.VeryLowBelow && fresh.Alarm(AlarmTypes.VeryHigh).Threshold == Stats.VeryHighAbove,
                "ALD new setup: Very low and Very high equal the reports' bands");
            Ok(fresh.AlarmDefaults == AppSettings.CurrentAlarmDefaults, "ALD new setup records the current defaults");

            bool save;
            var s = AlarmLoad(AlarmFile(250, 300, false, false, null), out save);
            Ok(s.Alarm(AlarmTypes.High).Threshold == 180 && s.Alarm(AlarmTypes.VeryHigh).Threshold == 250, "ALD untouched old defaults move to 180 and 250");
            Ok(save && s.AlarmDefaults == 2, "ALD the updated file is written again and records defaults 2");
            Ok(s.Alarm(AlarmTypes.Low).Threshold == 70 && s.Alarm(AlarmTypes.VeryLow).Threshold == 54, "ALD Low and Very low unchanged");

            s = AlarmLoad(AlarmFile(200, 280, false, false, null), out save);
            Ok(s.Alarm(AlarmTypes.High).Threshold == 200 && s.Alarm(AlarmTypes.VeryHigh).Threshold == 280, "ALD limits the person chose are kept (200, 280)");

            s = AlarmLoad(AlarmFile(220, 300, false, false, null), out save);
            Ok(s.Alarm(AlarmTypes.High).Threshold == 220 && s.Alarm(AlarmTypes.VeryHigh).Threshold == 250, "ALD chosen High kept, untouched Very high moved");

            s = AlarmLoad(AlarmFile(250, 270, false, false, null), out save);
            Ok(s.Alarm(AlarmTypes.High).Threshold == 180 && s.Alarm(AlarmTypes.VeryHigh).Threshold == 270, "ALD untouched High moved, chosen Very high kept");

            s = AlarmLoad(AlarmFile(250, 300, true, true, null), out save);
            Ok(s.Alarm(AlarmTypes.High).Threshold == 250 && s.Alarm(AlarmTypes.VeryHigh).Threshold == 300, "ALD 250 and 300 set by the person on purpose are kept");
        }

        static void Test_AlarmDefaults_OrderOnceAndFlag()
        {
            bool save;
            // a chosen High above the new Very high: Very high stays at 300 so High stays below it
            var s = AlarmLoad(AlarmFile(260, 300, false, false, null), out save);
            Ok(s.Alarm(AlarmTypes.High).Threshold == 260 && s.Alarm(AlarmTypes.VeryHigh).Threshold == 300, "ALD order: Very high not moved below a chosen High");
            // a chosen Very high below the new High is impossible (Very high minimum 120 < 180): High is not moved above it
            s = AlarmLoad(AlarmFile(250, 150, false, false, null), out save);
            Ok(s.Alarm(AlarmTypes.High).Threshold == 250 && s.Alarm(AlarmTypes.VeryHigh).Threshold == 150, "ALD order: High not moved above a chosen Very high");

            // once the file records defaults 2, a High of 250 is the person's choice and stays
            s = AlarmLoad(AlarmFile(250, 300, false, false, ",\"AlarmDefaults\":2"), out save);
            Ok(s.Alarm(AlarmTypes.High).Threshold == 250 && s.Alarm(AlarmTypes.VeryHigh).Threshold == 300, "ALD runs only once: 250 and 300 kept");
            Ok(!AppSettings.UpdateAlarmDefaults(AlarmFile(250, 300, false, false, ",\"AlarmDefaults\":2"), s), "ALD runs only once: nothing to update");

            // the saved file keeps the flag and the defaults marker, so a second load changes nothing
            s = AlarmLoad(AlarmFile(250, 300, false, false, null), out save);
            s.Alarm(AlarmTypes.High).Threshold = 190; s.Alarm(AlarmTypes.High).Customized = true;
            string text = Json.Ser(s);
            Ok(text.Contains("\"AlarmDefaults\":2") && text.Contains("\"Customized\":true"), "ALD saved file holds the marker and the flag");
            var again = AlarmLoad(text, out save);
            Ok(again.Alarm(AlarmTypes.High).Threshold == 190 && again.Alarm(AlarmTypes.High).Customized && again.Alarm(AlarmTypes.VeryHigh).Threshold == 250 && !save,
                "ALD reloading the saved file changes nothing");

            // the settings check accepts the new defaults
            var fresh = new AppSettings();
            var probs = Safe.SettingsProblems(fresh);
            Ok(probs == null || probs.Count == 0, "ALD new defaults pass the settings check");
        }
    }
}
