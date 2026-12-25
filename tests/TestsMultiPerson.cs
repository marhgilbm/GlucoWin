using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GlucoPC.Tests
{
    // Multi-person audit (MP-01..MP-08): every value, alarm, export and widget stays with the right person.
    // Synthetic readings only; the alarm and animation tests drive the real classes step by step.
    static partial class Runner
    {
        static Reading MpR(int mg) { return new Reading { Time = Gl.Now() - 60000, Mgdl = mg, Rate = 0 }; }

        /// <summary>A pretend animation runner: keeps each job's step so a test can play it frame by frame.</summary>
        class FakeAnim
        {
            public readonly Dictionary<string, Action<double>> Jobs = new Dictionary<string, Action<double>>();
            public int Cancelled;
            public void Run(string k, double ms, Action<double> step) { Jobs[k] = step; }
            public void Cancel(string k) { if (Jobs.Remove(k)) Cancelled++; }
            public void Frames(params double[] ps) { foreach (var p in ps) foreach (var j in Jobs.Values.ToList()) j(p); }
        }

        static HeroValue MpHero(FakeAnim fa) { var h = new HeroValue(); h.Run = fa.Run; h.Cancel = fa.Cancel; return h; }

        /// <summary>MP-01. Would fail if, after choosing another person, any frame drew a number other than that person's
        /// reading (the old shared count-up went 280, 207, 88, 60 from Anna to Ben).</summary>
        static void Test_MP01_FirstFrameIsTheChosenPersonsReading()
        {
            object anna = new object(), ben = new object(), main = new object();
            Reading ra = MpR(280), rb = MpR(60), rm = MpR(110);
            var fa = new FakeAnim(); var h = MpHero(fa); int inv = 0; Action iv = () => inv++;

            h.Update(anna, ra, false, true, iv);
            Eq(280, h.Display(anna, ra), "MP01: Anna shown at 280");
            h.Update(ben, rb, false, true, iv);
            Eq(60, h.Display(ben, rb), "MP01: the first frame after choosing Ben is his 60");
            fa.Frames(0, 0.1, 0.5, 1);
            Eq(60, h.Display(ben, rb), "MP01: and every later frame too (no count from Anna's 280)");

            // a pending callback from Anna's animation must not touch Ben's number
            h.Update(anna, ra, false, true, iv);
            var r2 = MpR(250);
            h.Update(anna, r2, false, true, iv);          // a new reading for Anna starts a real count-up 280 -> 250
            Action<double> stale = fa.Jobs["value"];
            h.Update(ben, rb, false, true, iv);           // switch while it runs
            Ok(!fa.Jobs.ContainsKey("value"), "MP01: switching person cancels the running count-up");
            stale(0.5);
            Eq(60, h.Display(ben, rb), "MP01: a late frame of Anna's count-up never changes Ben's number");

            // rapid A -> B -> A, equal readings, no data
            h.Update(anna, ra, false, true, iv); h.Update(ben, rb, false, true, iv); h.Update(anna, ra, false, true, iv);
            Eq(280, h.Display(anna, ra), "MP01: rapid switching ends on Anna's own value");
            var same = MpR(280);
            h.Update(ben, same, false, true, iv);
            Eq(280, h.Display(ben, same), "MP01: equal readings: Ben's 280 shown at once");
            h.Update(main, null, false, true, iv);
            Eq(-1, h.Display(main, null), "MP01: a person with no reading shows the empty placeholder");
            h.Update(ben, rb, false, true, iv);
            Eq(60, h.Display(ben, rb), "MP01: from no data to Ben: 60 at once");

            // animations off, and the Dashboard shown again (entry count-up) with several people
            h.Update(anna, ra, false, false, iv);
            Eq(280, h.Display(anna, ra), "MP01: animations off: the value at once");
            h.Update(anna, ra, true, true, iv, false);
            fa.Frames(0);
            Eq(280, h.Display(anna, ra), "MP01: entering the Dashboard with several people: no count-up from 55 %");

            // one person only: the familiar entry count-up still runs, within that person's own value
            var f2 = new FakeAnim(); var h2 = MpHero(f2);
            h2.Update(main, rm, true, true, iv, true);
            f2.Frames(0);
            Ok(h2.Display(main, rm) < 110, "MP01: with one person the entry count-up still runs");
            f2.Frames(1);
            Eq(110, h2.Display(main, rm), "MP01: and ends on the reading");

            // a stale reading of another person, and a person removed (the view falls back to the main person)
            var old = new Reading { Time = Gl.Now() - 3 * 3600000L, Mgdl = 75, Rate = 0 };
            h.Update(ben, old, false, true, iv);
            Eq(75, h.Display(ben, old), "MP01: a stale reading is shown as itself");
            h.Update(main, rm, false, true, iv);
            Eq(110, h.Display(main, rm), "MP01: the chosen person removed: the main person's value at once");
            Eq(110, h.Display(main, MpR(110)), "MP01: drawing asks with the person shown");
            Eq(95, h.Display(ben, MpR(95)), "MP01: a number painted for a person other than the animated one is that person's reading");

            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("int shownVal = hv.Display(ViewEngine, r);") && !mf.Contains("shownMg"), "MP01: the card draws the number for the person it shows");
        }
    }
}
