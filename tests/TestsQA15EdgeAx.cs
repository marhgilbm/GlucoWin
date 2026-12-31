using System;
using System.IO;

namespace GlucoPC.Tests
{
    /// <summary>v2.10.15: the alarm window's accessible name is always the current person's, also after a rename.</summary>
    static partial class Runner
    {
        /// <summary>Alarm accessibility. Would fail if an open alarm window kept an earlier person's name or ID for screen
        /// readers after a change to a label with or without an ID, if a rename through the plain path left it stale, or if
        /// "&" were read as a shortcut marker.</summary>
        static void Test_QA15Edge_AlarmAccessibleName()
        {
            var s = Qa06Settings();
            var r = new Reading { Time = Gl.Now(), Mgdl = 60, Delta = 0, Rate = 0 };
            string longName = Qa06Prefix + "\u674E\u5C0F\u9F8D";
            using (var f = new AlarmForm(s, m => { }, AlarmTypes.Low, r, s.Alarm(AlarmTypes.Low), longName + " #KZ", null))
            {
                var who = f.WhoLabel;
                Func<string> spoken = () => who.AccessibilityObject.Name;
                Ok(who != null && spoken() == longName + " #KZ" && !who.UseMnemonic, "AX: the first label is spoken whole, & as typed (" + spoken() + ")");

                f.SetWho(new ShownLabel(longName, "#KZ"));
                Ok(who.Text.EndsWith(" #KZ") && spoken() == longName + " #KZ", "AX: a shortened tagged label speaks the whole name and ID (" + spoken() + ")");

                f.SetWho(new ShownLabel("Tom & Jerry", null));
                Ok(who.Text == "Tom & Jerry" && spoken() == "Tom & Jerry" && !spoken().Contains("#KZ") && !who.UseMnemonic, "AX: a plain label replaces the old name and ID (" + spoken() + ")");

                f.SetWho(new ShownLabel("Ann", "#E3"));
                Ok(who.Text == "Ann #E3" && spoken() == "Ann #E3" && !spoken().Contains("Jerry"), "AX: another tagged label speaks its own ID (" + spoken() + ")");

                // the plain rename path the alarm manager uses when no ID is needed
                var center = new AlarmCenter(s);
                center.RenameForm(f, new AlarmEntry { Owner = "qa06-person-a", Name = "Plain & Simple", Type = AlarmTypes.Low, Reading = r });
                Ok(who.Text == "Plain & Simple" && spoken() == "Plain & Simple" && !spoken().Contains("#E3"), "AX: a rename through SetName replaces the spoken name (" + spoken() + ")");
                Ok(!f.IsDisposed, "AX: the same alarm window stays open through every change");
            }
            using (var f = new AlarmForm(s, m => { }, AlarmTypes.Low, r, s.Alarm(AlarmTypes.Low), "R&D", null))
                Ok(f.WhoLabel.Text == "R&D" && f.WhoLabel.AccessibilityObject.Name == "R&D" && !f.WhoLabel.UseMnemonic, "AX: a plain first label keeps its & on screen and when spoken");
            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("AccessibilityNotifyClients(AccessibleEvents.NameChange"), "AX: the label tells accessibility clients when its name changes");
        }
    }
}
