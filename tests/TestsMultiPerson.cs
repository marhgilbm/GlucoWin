using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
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

        /// <summary>The real alarm managers and the alarm centre, with pretend windows that are created but never put on screen.</summary>
        class MpAlarms
        {
            public readonly AppSettings S = new AppSettings();
            public readonly AlarmCenter C;
            public readonly Dictionary<string, AlarmManager> M = new Dictionary<string, AlarmManager>();
            public readonly HashSet<AlarmManager> Live = new HashSet<AlarmManager>();
            public readonly HashSet<string> Rows = new HashSet<string>();   // owners whose line the overlay shows
            public int Sounds, Stops, Balloons, Popups, Windows, OverlaySets;
            public bool Flash, Fx; public List<string> FxOwners = new List<string>();
            public Form Popup, Window;   // the last made
            public readonly List<Action> SilentDone = new List<Action>();
            public MpAlarms(string mode)
            {
                S.AlarmsEnabled = true; S.InactiveEnabled = false; S.AlarmSilent = false;
                foreach (var t in new[] { AlarmTypes.Low, AlarmTypes.High, AlarmTypes.VeryLow, AlarmTypes.VeryHigh }) { S.Alarm(t).Mode = mode; S.Alarm(t).Popup = true; }
                C = new AlarmCenter(S)
                {
                    RowShown = o => Rows.Contains(o),
                    Current = e => Live.Contains(e.Mgr),
                    SetOverlay = (f, x, o) => { OverlaySets++; Flash = f; Fx = x; FxOwners = o.ToList(); },
                    MakePopup = (e, others, sound) => { Popups++; Popup = new Form { Text = "P|" + e.Type + "|" + e.Reading.Mgdl + "|" + e.Name + "|" + (sound ? "sound" : "silent") + "|" + others }; return Popup; },
                    MakeWindow = (e, others) => { Windows++; Window = new Form { Text = "W|" + e.Type + "|" + e.Reading.Mgdl + "|" + e.Name + "|" + others }; return Window; },
                    Show = f => { var h = f.Handle; },
                    StartSilent = (f, done) => SilentDone.Add(done),
                    PlaySound = c => Sounds++, StopSound = () => Stops++, Balloon = e => Balloons++,
                    UpdateOthers = (f, t) => { f.Tag = t; },
                };
                foreach (var who in new[] { "", "anna", "ben", "carla" })
                {
                    var m = new AlarmManager(S); string w = who;
                    m.Fired += (t, r) => C.Fire(w, w == "" ? null : w, t, r, m, false);
                    M[who] = m; Live.Add(m);
                }
            }
            public void Reading(string who, int mg) { M[who].Check(MpR(mg)); C.Reconcile(false); }
            public string Shown { get { var w = C.WindowForm; return w != null ? w.Text : "-"; } }
            public string PopupShown { get { var p = C.PopupForm; return p != null ? p.Text : "-"; } }
        }

        /// <summary>MP-02. Would fail if, after a second person's alarm replaced the first and then cleared, the first person's
        /// alarm (still true) were no longer shown, or came back only with a new sound.</summary>
        static void Test_MP02_OverlappingAlarmsStayShownUntilEachClears()
        {
            // visual-only alarms, overlay hidden: the stand-in window shows them
            var a = new MpAlarms("visual");
            a.Reading("ben", 60);
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|"), "MP02: Ben's low is shown (" + a.Shown + ")");
            a.Reading("anna", 220);
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.High + "|220|anna|") && a.Shown.Contains("ben"), "MP02: Anna's high is shown, and names Ben's low too (" + a.Shown + ")");
            int made = a.Windows;
            a.Reading("anna", 110);
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|"), "MP02: Anna back in range: Ben's low is shown again at once (" + a.Shown + ")");
            Eq(0, a.Sounds, "MP02: visual-only alarms never sound");
            Ok(a.C.Pending.Count == 1 && a.C.Pending[0].Owner == "ben", "MP02: only Ben's alarm is still pending");
            a.Reading("ben", 110);
            Ok(a.Shown == "-" && a.C.Pending.Count == 0 && !a.Fx, "MP02: Ben back in range: nothing left to show");

            // the other order: clear the first one first
            a = new MpAlarms("visual");
            a.Reading("anna", 220); a.Reading("ben", 60);
            a.Reading("anna", 110);
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|"), "MP02: other order, clearing the earlier alarm keeps Ben's shown");
            a.Reading("ben", 110);
            Ok(a.Shown == "-", "MP02: and ends when Ben clears");

            // the same alarm type for two people at once
            a = new MpAlarms("visual");
            a.Reading("ben", 60); a.Reading("carla", 62);
            Eq(2, a.C.Pending.Count, "MP02: two people's lows are both pending");
            a.Reading("carla", 110);
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|"), "MP02: Carla clears: Ben's low is shown");
            a.Reading("ben", 61);
            Eq(1, a.C.Pending.Count, "MP02: a repeat reading inside the repeat time adds nothing");

            // overlay showing everyone: the overlay marks each alarming person; one clearing leaves the other marked
            a = new MpAlarms("visual"); a.Rows.UnionWith(new[] { "", "anna", "ben" });
            a.Reading("ben", 60); a.Reading("anna", 220);
            Ok(a.Fx && a.FxOwners.Contains("ben") && a.FxOwners.Contains("anna") && a.Shown == "-", "MP02: overlay on: both people marked, no window");
            a.Reading("anna", 110);
            Ok(a.Fx && a.FxOwners.SequenceEqual(new[] { "ben" }), "MP02: Anna clears: the overlay still shows Ben's alarm");

            // the user dismisses one alarm's window: the other is shown, the dismissed one does not come back
            a = new MpAlarms("visual");
            a.Reading("ben", 60); a.Reading("anna", 220);
            a.C.WindowForm.Close();
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|"), "MP02: closing Anna's window shows Ben's");
            a.Reading("anna", 221);
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|"), "MP02: Anna's dismissed alarm does not come back inside its repeat time");

            // snooze: every alarm ends (global snooze), unless a forced very low
            a = new MpAlarms("visual");
            a.Reading("ben", 60); a.Reading("anna", 220);
            foreach (var m in a.M.Values) m.SnoozeUntil = Gl.Now() + 3600000;
            a.C.Reconcile(true);
            Ok(a.C.Pending.Count == 0 && a.Shown == "-", "MP02: snoozing ends every alarm shown");

            // a person removed or their runner rebuilt: only their alarm goes
            a = new MpAlarms("visual");
            a.Reading("ben", 60); a.Reading("anna", 220);
            a.Live.Remove(a.M["anna"]); a.C.Reconcile(false);
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|") && a.C.Pending.Count == 1, "MP02: removing Anna ends her alarm and shows Ben's");
            a.Live.Remove(a.M["ben"]); a.C.Reconcile(false);
            Ok(a.C.Pending.Count == 0 && a.Shown == "-", "MP02: removing Ben too: nothing stranded");

            // alarms turned off for a type, or altogether, while one is shown
            a = new MpAlarms("visual");
            a.Reading("ben", 60);
            a.S.Alarm(AlarmTypes.Low).Enabled = false; a.C.Reconcile(false);
            Eq(0, a.C.Pending.Count, "MP02: turning that alarm off ends it");

            // sound and window: the newer alarm sounds; closing it shows the earlier one again without sound
            a = new MpAlarms("both");
            a.Reading("ben", 60);
            Ok(a.PopupShown.StartsWith("P|" + AlarmTypes.Low + "|60|ben|sound"), "MP02: Ben's alarm sounds with its window");
            a.Reading("anna", 220);
            Ok(a.PopupShown.StartsWith("P|" + AlarmTypes.High + "|220|anna|sound") && a.PopupShown.Contains("ben"), "MP02: Anna's alarm sounds and names Ben's");
            Eq(2, a.Sounds, "MP02: two alarms, two sounds");
            a.C.PopupForm.Close();
            Ok(a.PopupShown.StartsWith("P|" + AlarmTypes.Low + "|60|ben|silent"), "MP02: closing Anna's window shows Ben's again, silently (" + a.PopupShown + ")");
            Eq(2, a.Sounds, "MP02: no sound is played twice");
            Eq(2, a.Balloons, "MP02: no notification is shown twice");
            a.C.PopupForm.Close();
            Ok(a.PopupShown == "-" && a.C.Pending.Count == 0 && !a.Fx, "MP02: closing Ben's window ends everything");

            // the window is kept for an alarm whose condition cleared until the user closes it (as before), then the rest shows
            a = new MpAlarms("both");
            a.Reading("ben", 60); a.Reading("anna", 220);
            a.Reading("anna", 110);
            Ok(a.PopupShown.StartsWith("P|" + AlarmTypes.High + "|220|anna|"), "MP02: Anna's open window stays until closed");
            a.C.PopupForm.Close();
            Ok(a.PopupShown.StartsWith("P|" + AlarmTypes.Low + "|60|ben|silent"), "MP02: then Ben's is shown");

            // a late 'done' from an earlier sound-only alarm never ends a newer one
            a = new MpAlarms("both");
            foreach (var t in new[] { AlarmTypes.Low, AlarmTypes.High }) a.S.Alarm(t).Popup = false;
            a.Reading("ben", 60); a.Reading("anna", 220);
            Eq(2, a.SilentDone.Count, "MP02: two sound-only alarms");
            a.SilentDone[0]();
            Ok(a.C.Pending.Any(e => e.Owner == "anna"), "MP02: Ben's late end never ends Anna's alarm");
            a.SilentDone[1]();
            Ok(!a.C.Pending.Any(e => e.Owner == "anna"), "MP02: Anna's own end does");

            string center = File.ReadAllText(@"src\AlarmCenter.cs");
            Ok(!center.Contains("PhoneBox"), "MP02: showing an alarm again never sends it to PhoneBox");
            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("Center.Fire(who != null ? who.P.Id : \"\", name, type, r, who != null ? who.Alarms : Alarms, test);"), "MP02: every alarm goes to the alarm centre, by person ID");
            Ok(System.Text.RegularExpressions.Regex.IsMatch(mf, @"void CheckVisualEnd\(\)\s*\{\s*Center\.Reconcile\(false\);"), "MP02: every check reconciles every pending alarm");
            Ok(mf.Contains("            Center.Reconcile(true);"), "MP02: snoozing reconciles (and ends snoozed alarms)");
        }

        /// <summary>MP-03. Would fail if another person's visual alarm could flash an overlay that shows only the main person, with
        /// nothing saying whose alarm it is.</summary>
        static void Test_MP03_VisualAlarmNamesThePerson()
        {
            // the overlay shows the main person only
            var a = new MpAlarms("visual"); a.Rows.Add("");
            a.Reading("ben", 60);
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|"), "MP03: Ben's alarm opens a window naming him (" + a.Shown + ")");
            Ok(!a.Fx, "MP03: the overlay showing only the main person does not flash for Ben");
            // showing everyone during the alarm: the overlay marks Ben's line, the window closes
            a.Rows.Add("ben"); a.C.Present();
            Ok(a.Fx && a.FxOwners.SequenceEqual(new[] { "ben" }) && a.Shown == "-", "MP03: everyone shown: Ben's line is marked instead of the window");
            a.Rows.Remove("ben"); a.C.Present();
            Ok(a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|") && !a.Fx, "MP03: hidden again: the window comes back");
            // the main person and Ben both alarming with only the main line shown
            a.Reading("", 280);
            Ok(a.Fx && a.FxOwners.SequenceEqual(new[] { "" }) && a.Shown.StartsWith("W|" + AlarmTypes.Low + "|60|ben|"), "MP03: main's alarm on the overlay, Ben's in the window");
            Eq(0, a.Sounds, "MP03: silent stays silent");

            string ov = File.ReadAllText(@"src\Overlay.cs");
            Ok(ov.Contains("public HashSet<string> AlarmOwners"), "MP03: the overlay is told whose alarms are on");
            Ok(ov.Contains("AlarmMark(") , "MP03: an alarming person's line is marked");
            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("bool RowShownOnOverlay(string owner)") && mf.Contains("S.MultiEnabled && S.MultiOverlay"), "MP03: a person counts as shown only when their line is on the overlay");
        }


        /// <summary>MP-02/MP-03: the new alarm texts are translated in every language.</summary>
        static void Test_MP02_NewTextsTranslated()
        {
            var keys = File.ReadAllLines(@"lang\keys.txt");
            foreach (var en in new[] { "Also: {0}", "This window appears because the overlay doesn't show this person and this alarm is only shown as an animation.",
                "{0} and {1} follow the same patient (or none chosen) with the same {2} account. Click \\\"Search\\\" and choose {0}'s patient: each person needs their own.",
                "{0} and {1} use the same {2} connection, so they would show the same readings. Change or remove {0}'s connection.",
                "PhoneBox widget key", "Given when saved",
                "Until you fix it, both show the same readings. Change it in People or Data source.",
                "Choose this person's patient in People (Search): their account was copied from the main person." })
            {
                var k = keys.FirstOrDefault(l => l.EndsWith("|" + en));
                string label = en.Substring(0, Math.Min(12, en.Length));  // some English keys are shorter than 12 characters
                Ok(k != null, "key exists: " + label);
                if (k == null) continue;
                string id = k.Substring(0, k.IndexOf('|') + 1);
                foreach (var f in Directory.GetFiles("lang", "*.txt").Where(f => !f.EndsWith("keys.txt")))
                    Ok(File.ReadAllLines(f).Any(l => l.StartsWith(id) && l.Length > id.Length), Path.GetFileName(f) + " translates " + label);
            }
        }


        static PersonConfig MpConn(string src, string user, string patient = "", string bound = "", string tld = null)
        {
            var c = new PersonConfig { Id = Guid.NewGuid().ToString("N"), Enabled = true, Source = src };
            switch (src)
            {
                case "libre": c.LibreUserEnc = Crypto.Protect(user); c.LibrePatientId = patient; c.LibreBoundEnc = bound == "" ? "" : Crypto.Protect(bound); if (tld != null) c.LibreTld = tld; break;
                case "medtrum": c.MedUserEnc = Crypto.Protect(user); c.MedPatientId = patient; c.MedBoundEnc = bound == "" ? "" : Crypto.Protect(bound); if (tld != null) c.MedTld = tld; break;
                case "dexcom": c.DexUserEnc = Crypto.Protect(user); break;
                case "nightscout": c.NsUrl = user; c.NsSecretEnc = Crypto.Protect(patient); break;
            }
            return c;
        }

        /// <summary>MP-04: a Medtrum unit counts as confirmed only when the user chose or checked it for this very identity
        /// (service, server, account and patient); a copied unit or a later patient change is asked again, and a connection
        /// saved while turned off stays "not confirmed" until it is checked.</summary>
        static void Test_MP04_MedtrumConfirmationBelongsToTheIdentity()
        {
            var p = MpConn("medtrum", "fam@example.test", "p1");
            string k = SourceIdentity.Key(p);
            Ok(MedtrumSource.NeedsConfirm(true, null, k, "mgdl"), "a unit copied from the main account (never chosen for this patient) is checked");
            Ok(!MedtrumSource.NeedsConfirm(true, k, k, "mgdl"), "a unit chosen by hand for this patient counts as confirmed");
            p.MedPatientId = "p2";
            Ok(MedtrumSource.NeedsConfirm(true, k, SourceIdentity.Key(p), "mgdl"), "choosing another patient after choosing the unit asks again");
            Ok(MedtrumSource.NeedsConfirm(false, null, k, MedtrumSource.Pending), "a connection not confirmed (e.g. saved while off) is checked when saved again");
            Ok(!MedtrumSource.NeedsConfirm(false, null, k, ""), "an older connection never checked keeps working (asked once at start)");
            Ok(!MedtrumSource.NeedsConfirm(false, null, k, "mmol"), "a confirmed connection whose password changed asks nothing");
            Ok(MedtrumSource.NeedsConfirm(true, k, k, ""), "choosing 'not checked' for a new connection doesn't skip the check");

            string pg = File.ReadAllText(@"src\Pages.cs").Replace("\r\n", "\n");
            var cm = new PersonConfig(); var ms = new AppSettings(); ms.EnsureDefaults(); ms.Source = "medtrum"; ms.MedUnit = "mgdl"; ms.MedPatientId = "x";
            SourceIdentity.CopyMainAccount(cm, ms);
            Ok(pg.Contains("SourceIdentity.CopyMainAccount(pc, S);") && cm.MedUnit == MedtrumSource.Pending && cm.MedPatientId == "",
                "copying a Medtrum account copies it as not confirmed");
            Ok(!pg.Contains("if (!d.Enabled || (d.Source ?? \"\") != \"medtrum\""), "a turned-off Medtrum connection is not skipped by the check");
            string mc = File.ReadAllText(@"src\MedConfirm.cs").Replace("\r\n", "\n");
            Ok(mc.Contains("|| !d.Enabled) { d.MedUnit = MedtrumSource.Pending; continue; }"), "a turned-off new connection is saved as not confirmed");
            Ok(mc.Contains("return r.Rev == rev && SourceIdentity.Key(r.Draft) == r.Key;"), "a check result for an identity edited meanwhile is discarded (MP-04 follow-up: also any edit)");
            Ok(pg.Contains("med.Chose(draftOf(), it.Key)") && pg.Contains("MedUnitRow(() => pc, temp, dirty)") && pg.Contains("MedUnitRow(() => D, DraftSettings, SrcChanged)")
                && mc.Contains("ChosenFor[d] = SourceIdentity.Key(d);"), "a hand-chosen unit is recorded with its identity on both pages");
        }

        /// <summary>MP-05: two connections that would show the same person's readings are found: the same service, server and
        /// account and the same patient (chosen or bound), or a patient not chosen yet on an account someone else uses.</summary>
        static void Test_MP05_DuplicatePatientIsFound()
        {
            Ok(SourceIdentity.SamePerson(MpConn("libre", "fam@example.test"), MpConn("libre", "FAM@example.test ")), "the same account with no patient chosen on either is the same person");
            Ok(SourceIdentity.SamePerson(MpConn("libre", "fam@example.test", "", "kid1"), MpConn("libre", "fam@example.test")), "no patient chosen on an account whose patient another uses is a duplicate");
            Ok(SourceIdentity.SamePerson(MpConn("libre", "fam@example.test", "kid1"), MpConn("libre", "fam@example.test", "", "kid1")), "a chosen patient equal to another's bound patient is a duplicate");
            Ok(!SourceIdentity.SamePerson(MpConn("libre", "fam@example.test", "kid1"), MpConn("libre", "fam@example.test", "kid2")), "two different patients on one account are allowed");
            Ok(!SourceIdentity.SamePerson(MpConn("libre", "fam@example.test", "", "kid1"), MpConn("libre", "fam@example.test", "kid2")), "a bound patient and another chosen patient are allowed");
            Ok(!SourceIdentity.SamePerson(MpConn("libre", "fam@example.test"), MpConn("libre", "other@example.test")), "different accounts are allowed");
            Ok(!SourceIdentity.SamePerson(MpConn("libre", "fam@example.test", "", "", "io"), MpConn("libre", "fam@example.test", "", "", "eu")), "different servers are allowed");
            Ok(SourceIdentity.SamePerson(MpConn("medtrum", "m@example.test", "p1"), MpConn("medtrum", "m@example.test", "p1")), "Medtrum: the same patient is a duplicate");
            Ok(!SourceIdentity.SamePerson(MpConn("medtrum", "m@example.test", "p1"), MpConn("libre", "m@example.test", "p1")), "different services are allowed");
            Ok(SourceIdentity.SamePerson(MpConn("dexcom", "d@example.test"), MpConn("dexcom", "d@example.test")), "Dexcom: the same account is a duplicate");
            Ok(SourceIdentity.SamePerson(MpConn("nightscout", "https://ns.example.test/", "s1"), MpConn("nightscout", "https://ns.example.test", "s1")), "Nightscout: the same site and secret is a duplicate");
            Ok(!SourceIdentity.SamePerson(MpConn("nightscout", "https://ns.example.test", "s1"), MpConn("nightscout", "https://ns.example.test", "s2")), "Nightscout: another secret may be another person");
            Ok(!SourceIdentity.SamePerson(new PersonConfig { Source = "demo" }, new PersonConfig { Source = "demo" }), "demo connections (test values) are never duplicates");
            Ok(!SourceIdentity.SamePerson(MpConn("libre", ""), MpConn("libre", "")), "connections without an account are not compared");

            string pg = File.ReadAllText(@"src\Pages.cs");
            int i = pg.IndexOf("bool ApplyPeople()", StringComparison.Ordinal), j = pg.IndexOf("public bool ApplySource()", StringComparison.Ordinal);
            Ok(i > 0 && pg.IndexOf("DuplicateOf(", i, StringComparison.Ordinal) > i && pg.IndexOf("DuplicateOf(", j, StringComparison.Ordinal) > j,
                "saving People and the Data source page both check for a duplicate");
            Ok(pg.Contains("static string DuplicateOf("), "one rule for both pages");
            string src = File.ReadAllText(@"src\Sources.cs");
            Ok(src.Contains("return bound != \"\" && patients != null && patients.ContainsKey(bound) ? bound : null;"), "a bound patient is still never replaced by another (RC3: nor an unreadable one)");
        }


        static PersonConfig MpP(string name, bool on) { return new PersonConfig { Id = Guid.NewGuid().ToString("N"), Name = name, Enabled = on, Source = "demo" }; }

        /// <summary>MP-06: each person keeps their own PhoneBox widget key whatever happens to the others: existing setups keep
        /// the keys their position gave them (migrated once), new people get a number never used before, and the main person
        /// keeps "glucosa".</summary>
        static void Test_MP06_PhoneBoxKeysStayWithTheirPerson()
        {
            var s = new AppSettings { SaveHook = () => { } };
            s.EnsureDefaults();
            var a = MpP("Ana", true); var b = MpP("Ben", false); var c = MpP("Cara", true);
            s.People = new List<PersonConfig> { a, b, c };
            s.PhoneKeysAssigned = false; s.PhoneKeyNext = 0;
            Ok(PhoneKeys.Assign(s), "an existing setup is migrated once");
            Eq(PhoneKeys.KeyOf(a), "glucosa-2", "migration keeps the key the first active person had");
            Eq(PhoneKeys.KeyOf(c), "glucosa-3", "migration keeps the key the second active person had (the turned-off one is skipped)");
            Eq(PhoneKeys.KeyOf(b), "glucosa-4", "a turned-off person gets the next number");
            Ok(!PhoneKeys.Assign(s), "nothing changes the second time");

            a.Enabled = false;                       // disable
            s.People.Reverse();                      // reorder
            c.Name = "Carla";                        // rename
            Ok(!PhoneKeys.Assign(s), "turning off, reordering and renaming keep every key");
            Eq(PhoneKeys.KeyOf(c), "glucosa-3", "Carla keeps her key when Ana is turned off and the list is reordered");

            s.People.Remove(c);                      // delete
            var d = MpP("Dan", true);
            s.People.Add(d);
            Ok(PhoneKeys.Assign(s), "a new person is given a key");
            Eq(PhoneKeys.KeyOf(d), "glucosa-5", "a deleted person's key is never given to someone else");

            // restart: what was saved comes back the same
            var back = Json.De<AppSettings>(Json.Ser(s)); back.SaveHook = () => { }; back.EnsureDefaults();
            Eq(PhoneKeys.KeyOf(back.People.First(x => x.Id == d.Id)), "glucosa-5", "keys survive a restart");
            Eq(PhoneKeys.KeyOf(back.People.First(x => x.Id == b.Id)), "glucosa-4", "a turned-off person's key survives a restart");

            // a copied or damaged settings file: a repeated or invalid key gets a fresh number
            d.PhoneKey = 4; a.PhoneKey = -7;
            PhoneKeys.Assign(s);
            Ok(s.People.Select(x => x.PhoneKey).Distinct().Count() == s.People.Count && s.People.All(x => x.PhoneKey >= 2), "repeated or invalid keys are repaired");
            Eq(PhoneKeys.KeyOf(b), "glucosa-4", "the first holder of a repeated key keeps it");

            // what is actually sent: the person's own key, nothing once they are stopped
            var sent = new List<string>();
            var ps = new AppSettings { SaveHook = () => { } }; ps.EnsureDefaults(); ps.PhoneBoxEnabled = true;
            try
            {
                PhoneBox.SendHook = (p, j) => { lock (sent) sent.Add(p); };
                var r = MpR(120);
                PhoneBox.PushReading(ps, r, PhoneKeys.KeyOf(b), "Ben", () => true);
                PhoneBox.PushReading(ps, r, PhoneKeys.KeyOf(d), "Dan", () => false);
                for (int i = 0; i < 100 && (PhoneBox.Queued > 0); i++) System.Threading.Thread.Sleep(20);
                lock (sent) Ok(sent.Count == 1 && sent[0] == "/api/push/glucosa-4", "a live person's value goes to their own key; a stopped one sends nothing");
            }
            finally { PhoneBox.SendHook = null; }

            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(!mf.Contains("\"glucosa-\" + (slot + 2)"), "the key no longer depends on the person's position");
            Ok(mf.Contains("string key = PhoneKeys.KeyOf(p);"), "each runner sends with its person's stored key");
            Ok(mf.Contains("PhoneBox.PushReading(S, r, \"glucosa\", "), "the main person keeps 'glucosa'");
            string pg = File.ReadAllText(@"src\Pages.cs");
            Ok(pg.Contains("c.PhoneKey = old.PhoneKey;"), "saving People keeps each person's key (drafts may be older than the key)");
        }


        /// <summary>MP-07: every person shown has a label of their own, the same everywhere (picker, overlay, alarms, PDF
        /// headers, file names): names that match once characters Windows doesn't allow in file names are removed and case is
        /// ignored get " (2)", " (3)"...; a blank name is "Person N" (as on the People page), the main person "Main person".</summary>
        static void Test_MP07_SameNamesAreToldApart()
        {
            var s = new AppSettings { SaveHook = () => { } };
            s.EnsureDefaults();
            s.MainName = "Sam";
            var ps = new List<PersonConfig> { MpP("Sam", true), MpP("sam ", true), MpP("Sam?", true), MpP("", true), MpP("  ", false), MpP("Ann", true), MpP("Sam (2)", true), MpP("<>|", true) };
            s.People = ps.ToList();
            var l = PeopleNames.Labels(s);
            Eq(l[""], "Sam", "the main person keeps their name");
            Eq(l[ps[0].Id], "Sam (2)", "a person with the main person's name is told apart");
            Eq(l[ps[1].Id], "sam (3)", "case and spaces don't make a name different");
            Eq(l[ps[2].Id], "Sam? (4)", "a name that only differs by a character not allowed in file names is told apart");
            Eq(l[ps[3].Id], I18n.T("Person {0}", 4), "a blank name is 'Person N', as on the People page");
            Eq(l[ps[4].Id], I18n.T("Person {0}", 5), "a name of spaces is blank");
            Eq(l[ps[5].Id], "Ann", "a name used once is unchanged");
            Eq(l[ps[6].Id], "Sam (2) (2)", "a name that looks like a suffix is never given twice");
            Eq(l[ps[7].Id], I18n.T("Person {0}", 8), "a name with nothing usable in a file name falls back to 'Person N'");

            var tags = ps.Select(p => MainForm.FileTag(l[p.Id]).ToUpperInvariant()).ToList();
            tags.Add(MainForm.FileTag(l[""]).ToUpperInvariant());
            Ok(tags.All(t => t.Length > 1) && tags.Distinct().Count() == tags.Count, "every person's export file tag is different and not empty");
            Ok(tags.All(t => t.IndexOf('@') < 0), "file tags only come from names");

            s.MainName = "";
            l = PeopleNames.Labels(s);
            Eq(l[""], I18n.T("Main person"), "a main person without a name is 'Main person'");
            s.People.Add(MpP(I18n.T("Main person").ToUpperInvariant(), true));
            Eq(PeopleNames.Labels(s)[s.People.Last().Id], I18n.T("Main person").ToUpperInvariant() + " (2)", "a person named like the main person's label is told apart");

            string en = File.ReadAllText(@"src\Engine.cs");
            Ok(en.Contains("public volatile string Label;"), "each runner keeps its label (set on the window's thread, read by the poll thread)");
            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("pr.Label = PeopleNames.Pick(PeopleNames.Labels(S), p.Id);") && mf.Contains("RelabelPeople(); // MP-07"), "runners get their label when they are made, and again after every change of the people");
            Ok(mf.Contains("RelabelPeople();"), "labels follow a change of the main person's name");
            Ok(mf.Contains("new UiItem(pc.Id, PeopleNames.Pick(labels, pc.Id))"), "the Person: list uses the labels");
            Ok(mf.Contains("pr != null ? pr.Name : (people.Count > 0 ? MainLabel : S.MainName ?? \"\")"), "the main person's label is shown (and used in file names) when several people are followed");
            Ok(mf.Contains("(S.MultiEnabled && people.Count > 0 ? ShownName(\"\") : null)"), "the main person's alarms say whose they are"); // QA-01: the label as shown (with its ID when it looks like another)
        }


        /// <summary>MP-08: with several people followed, the sidebar's value card says whose value it is: the label in the card,
        /// and (folded or not) a tooltip and accessible name with the label and value. With one person, nothing changes.</summary>
        static void Test_MP08_SidebarValueSaysWhose()
        {
            Ok(MainForm.SideTipText(null, MpR(120), false) == null, "one person: no tooltip");
            Eq(MainForm.SideTipText("Anna", MpR(120), false), "Anna: " + Gl.Fmt(120, false) + " " + Gl.Unit(false) + " " + Gl.ArrowChar(0), "the tooltip names the person and the value");
            Eq(MainForm.SideTipText("Anna", null, true), "Anna: ---", "no value yet");

            string mf = File.ReadAllText(@"src\MainForm.cs");
            int i = mf.IndexOf("void PaintSideStatus(", StringComparison.Ordinal);
            int j = mf.IndexOf("// ------------------------------------------------------------------ alarms", i, StringComparison.Ordinal);
            string body = i > 0 && j > i ? mf.Substring(i, j - i) : "";
            Ok(body.Contains("string cap = SideCaption;") && body.Contains("SideCard.DrawOpenCaption(g, SideCard.OpenCaptionRect(x, sideStatus.Width - Theme.S(36)), cap, SideLabels(), Theme.Small, Theme.Dim);"),
                "the expanded card shows the person's label, shortened so it still tells people apart");
            var one = new AppSettings { SaveHook = () => { } }; one.EnsureDefaults(); one.MultiEnabled = true; List<string> oneLabels;
            Ok(MainForm.SideCaptionOf(one, new List<string>(), out oneLabels) == null
                && mf.Contains("string SideCaption { get { List<string> l; return SideCaptionOf(S, people.Select(p => p.P.Id).ToList(), out l); } }"), "the label shows only with several people followed");
            Ok(mf.Contains("sideTip.SetToolTip(sideStatus, t);") && mf.Contains("sideStatus.AccessibleName ="), "folded or not, a tooltip and accessible name say whose value it is");
            Ok(mf.Contains("            UpdateSideTip();"), "the tooltip follows the person shown and new values");
        }


        /// <summary>Review R1 (MP-06): a real upgrade. A settings file from 2.10.8 has no key fields: reading it must keep each
        /// sending person's old key (not count the turned-off ones), and say the file is to be saved.</summary>
        static void Test_MP06_RealUpgradeKeepsOldKeys()
        {
            Ok(!new AppSettings().PhoneKeysAssigned, "a new settings object hasn't assigned keys yet (so a file without the field is migrated)");
            var s = new AppSettings { SaveHook = () => { } };
            var ana = MpP("Ana", true); var ben = MpP("Ben", false); var cara = MpP("Cara", true);
            s.People = new List<PersonConfig> { ana, ben, cara };
            string json = Json.Ser(s);
            json = System.Text.RegularExpressions.Regex.Replace(json, "\"(PhoneKey|PhoneKeyNext|PhoneKeysAssigned)\":[^,}]*,?", "");
            Ok(!json.Contains("PhoneKey"), "the file looks like one from 2.10.8");
            bool save;
            var back = AppSettings.FromText(json, out save);
            Eq(PhoneKeys.KeyOf(back.People.First(x => x.Id == ana.Id)), "glucosa-2", "after the upgrade Ana keeps glucosa-2");
            Eq(PhoneKeys.KeyOf(back.People.First(x => x.Id == cara.Id)), "glucosa-3", "after the upgrade Cara keeps glucosa-3 (Ben was off)");
            Eq(PhoneKeys.KeyOf(back.People.First(x => x.Id == ben.Id)), "glucosa-4", "Ben, turned off, gets the next number");
            Ok(save, "the migrated keys are saved at once");
            bool save2;
            AppSettings.FromText(Json.Ser(back), out save2);
            Ok(!save2, "a file with keys already is not rewritten");
        }

        /// <summary>Review R3 (MP-02): alarms are kept per person and type. A newer alarm of another type doesn't hide an older
        /// one that is still on, and the Test button never replaces a real alarm.</summary>
        static void Test_MP02_AlarmsAreKeptPerType()
        {
            var a = new MpAlarms("visual");
            a.Reading("anna", 220);   // high
            a.Reading("anna", 320);   // very high too
            Ok(a.C.Pending.Count(e => e.Owner == "anna") == 2, "Anna's high and very high are both in progress");
            a.Reading("anna", 220);   // very high over, high still on
            Ok(a.C.Pending.Any(e => e.Owner == "anna" && e.Type == AlarmTypes.High) && !a.C.Pending.Any(e => e.Type == AlarmTypes.VeryHigh),
                "when the very high ends, Anna's high (still true) is still shown");
            a.C.Fire("anna", "anna", AlarmTypes.High, MpR(120), a.M["anna"], true);
            a.Reading("anna", 220);
            Ok(a.C.Pending.Any(e => e.Owner == "anna" && e.Type == AlarmTypes.High && !e.Test), "a test alarm doesn't replace Anna's real high");

            // nothing redrawn on the overlay when nothing changed (a running overlay preview isn't cut short)
            int sets = a.OverlaySets;
            a.C.Reconcile(false); a.C.Reconcile(false);
            Eq(a.OverlaySets, sets, "the overlay is only told again when what it shows changes");

            // closing the app: no window is made again while alarms are being closed
            var b = new MpAlarms("sound");
            b.Reading("anna", 280); b.Reading("ben", 50);
            int made = b.Popups;
            b.C.Closing = true;
            foreach (var e in b.C.Pending) b.C.Ack(e);
            Eq(b.Popups, made, "while closing, dismissing alarms opens no new window");

            string mf = File.ReadAllText(@"src\MainForm.cs").Replace("\r\n", "\n");
            int i = mf.IndexOf("public void SettingsChanged(bool sourceChanged)", StringComparison.Ordinal);
            Ok(i > 0 && mf.IndexOf("Center.Reconcile(false);", i, StringComparison.Ordinal) - i < 2500, "turning alarms or a type off ends them at once");
            Ok(mf.Contains("if (center != null) center.Closing = true;"), "the app tells the alarm centre it is closing");
        }

        /// <summary>Review R2 (MP-04) and R5 (MP-05).</summary>
        static void Test_MP04_MP05_ReviewFixes()
        {
            string pg = File.ReadAllText(@"src\Pages.cs").Replace("\r\n", "\n");
            string mc = File.ReadAllText(@"src\MedConfirm.cs").Replace("\r\n", "\n");
            Ok(mc.Contains("(AskedFor.TryGetValue(d, out asked) && asked == key)"), "R2: 'already asked' is remembered with the account and patient it was asked for");
            Ok(!pg.Contains("medUnitAsked.Contains("), "R2: a check result is never reused for another account or patient");
            Ok(mc.Contains("if (ok && u != null) { Chose(d, u); apply(u); }"), "R2: a check confirming the unit already chosen still counts as chosen");
            Ok(pg.Contains("bool changed = old == null || !old.Enabled || SourceIdentity.Key(old) != SourceIdentity.Key(d);"),
                "R5: only a new, turned-on or switched connection is checked (a password change on an older duplicate isn't blocked)");
            Ok(pg.Contains("if (change == SourceChange.Identity && S.MultiEnabled)"), "R5: the main connection is compared only when switched and others are followed");
            Ok(pg.Contains("var pl = peopleDraft ?? S.People;"), "R5: naming a person doesn't create the People draft");

            var main = MpConn("libre", "fam@example.test");              // main: no patient chosen
            var kid = MpConn("libre", "fam@example.test", "kid1");        // the person being saved chose one
            string msg = Pages.DuplicateOf("Kid", kid, new[] { new KeyValuePair<string, PersonConfig>("Mum", main) });
            Ok(msg != null && msg.StartsWith("Mum"), "R5: the advice names the person who has no patient chosen (" + msg + ")");
        }


        /// <summary>Owner decisions 2026-12-25: (1) a setup that already follows the same patient twice is told once at start (again
        /// only for another duplicate); (2) a turned-off Medtrum connection never checked is "not confirmed", so it is checked when
        /// turned on. (3) a person keeps their PhoneBox key after a patient switch and (4) one alarm window per person with the
        /// rest under "Also:" are already how it works.</summary>
        static void Test_MP_OwnerDecisions()
        {
            // (2)
            var s = new AppSettings { SaveHook = () => { } };
            var off = MpConn("medtrum", "m1@example.test", "p1"); off.Enabled = false; off.MedUnit = "";
            var on = MpConn("medtrum", "m2@example.test", "p2"); on.MedUnit = "";
            var ok = MpConn("medtrum", "m3@example.test", "p3"); ok.Enabled = false; ok.MedUnit = "mmol";
            s.People = new List<PersonConfig> { off, on, ok };
            bool save;
            var back = AppSettings.FromText(Json.Ser(s), out save);
            Eq(back.People[0].MedUnit, MedtrumSource.Pending, "(2) a turned-off connection never checked becomes 'not confirmed'");
            Eq(back.People[1].MedUnit, "", "(2) a running older connection keeps working (asked once, as before)");
            Eq(back.People[2].MedUnit, "mmol", "(2) a confirmed one is unchanged");
            Ok(save, "(2) the change is saved");
            bool save2; AppSettings.FromText(Json.Ser(back), out save2);
            Ok(!save2, "(2) nothing to change the next time");

            // (1)
            var d = new AppSettings { SaveHook = () => { } };
            d.MultiEnabled = true; d.MainName = "Mum";
            d.Source = "libre"; d.LibreUserEnc = Crypto.Protect("fam@example.test"); d.LibreBoundEnc = Crypto.Protect("kid1");
            var kid = MpConn("libre", "fam@example.test"); kid.Name = "Kid";
            d.People = new List<PersonConfig> { kid };
            string sig;
            string msg = Pages.FindDuplicate(d, out sig);
            Ok(msg != null && msg.Contains("Mum") && msg.Contains("Kid") && sig != "", "(1) a duplicate already set up is found and names both people");
            d.MultiEnabled = false;
            Ok(Pages.FindDuplicate(d, out sig) == null, "(1) not while following several people is off");
            d.MultiEnabled = true; kid.LibrePatientId = "kid2";
            Ok(Pages.FindDuplicate(d, out sig) == null, "(1) two different patients are fine");
            kid.Enabled = false; kid.LibrePatientId = "";
            Ok(Pages.FindDuplicate(d, out sig) == null, "(1) a turned-off person isn't counted");

            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("            WarnDuplicatesOnce();"), "(1) checked when the window first updates");
            Ok(mf.Contains("if (msg == null || sig == (S.DuplicateWarned ?? \"\")) return;") && mf.Contains("S.DuplicateWarned = sig;"), "(1) told once per duplicate");
        }


        // ------------------------------------------------------------------ follow-up handoff: MP-02 (People changes)

        static PersonConfig Mp2P(string id, string name)
        {
            return new PersonConfig { Id = id, Name = name, Source = "nightscout", NsUrl = "http://127.0.0.1:9/" + id, Enabled = true, UseAlarms = true };
        }

        /// <summary>The real roster, runners, alarm managers and alarm centre on disk-backed settings in the test data folder,
        /// with pretend windows (made, never shown) and counted sounds, notifications and alarm fires. Engines are never started.</summary>
        class MpRoster
        {
            public readonly AppSettings S;
            public readonly AlarmManager Main;
            public readonly AlarmCenter C;
            public readonly PeopleRoster R = new PeopleRoster();
            public int Made, Started, Fires, Sounds, Balloons, Popups, Windows;
            public bool Flash; public List<string> FxOwners = new List<string>();
            /// <summary>src: the people's (and the main person's) service: "nightscout" (each their own site), or "libre" /
            /// "medtrum": the main person's follower account, which Anna (no patient chosen, bound to kid2 earlier) and Ben
            /// (kid3 chosen) also use.</summary>
            public MpRoster(string mode, string src = "nightscout")
            {
                try { File.Delete(AppSettings.FilePath); } catch { }
                S = new AppSettings(); S.EnsureDefaults();
                S.Source = "nightscout"; S.NsUrl = "http://127.0.0.1:9/main"; S.MainHistoryId = "mp2main"; S.MainName = "Main";
                S.MultiEnabled = true; S.MultiOverlay = false; S.AlarmsEnabled = true; S.InactiveEnabled = false; S.AlarmSilent = false;
                foreach (var t in new[] { AlarmTypes.Low, AlarmTypes.High, AlarmTypes.VeryLow, AlarmTypes.VeryHigh }) { S.Alarm(t).Mode = mode; S.Alarm(t).Popup = true; S.Alarm(t).Enabled = true; }
                S.People = new List<PersonConfig> { Mp2P("mp2anna", "Anna"), Mp2P("mp2ben", "Ben") };
                if (src != "nightscout")
                {
                    var m = MpAcct(src, "x", "x", "kid1", "");
                    m.ApplyTo(S); S.NsUrl = "";
                    S.People = new List<PersonConfig> { MpAcct(src, "mp2anna", "Anna", "", "kid2"), MpAcct(src, "mp2ben", "Ben", "kid3", "") };
                }
                S.Save();
                Main = new AlarmManager(S);
                C = new AlarmCenter(S)
                {
                    RowShown = o => false,
                    Current = e => R.IsCurrent(e, Main),
                    MakePopup = (e, others, sound) => { Popups++; return new Form { Text = "P|" + e.Name + "|" + e.Type }; },
                    MakeWindow = (e, others) => { Windows++; return new Form { Text = "W|" + e.Name + "|" + e.Type }; },
                    Show = f => { var h = f.Handle; },
                    StartSilent = (f, done) => { },
                    PlaySound = c => Sounds++, StopSound = () => { }, Balloon = e => Balloons++,
                    UpdateOthers = (f, t) => { f.Tag = t; },
                    RenameForm = (f, e) => { f.Text = f.Text.Substring(0, 2) + e.Name + "|" + e.Type; },
                    SetOverlay = (f, x, o) => { Flash = f; FxOwners = o.ToList(); },
                };
                C.NameOf = id => { var p = R.List.FirstOrDefault(x => x.P.Id == id); return p == null ? null : p.Name; };
                Main.Fired += (t, r) => { Fires++; C.Fire("", null, t, r, Main, false); };
                // as MainForm.MakeRunner: a new runner starts with the snooze of every alarm (the global snooze)
                R.Make = p => { Made++; var pr = new PersonRunner(S, p); pr.Alarms.SnoozeUntil = Main.SnoozeUntil; return pr; };
                R.Start = pr => Started++;
                R.Fired = (pr, t, r) => { Fires++; C.Fire(pr.P.Id, pr.Name, t, r, pr.Alarms, false); };
                R.Retarget = C.Retarget;
                R.Sync(S);
            }
            public PersonRunner Of(string id) { return R.List.FirstOrDefault(x => x.P.Id == id); }
            /// <summary>As MainForm does with a person's new reading: their alarms are checked, then every alarm is reconciled.</summary>
            public void Reading(string id, int mg) { var pr = Of(id); pr.Sync(S); pr.Alarms.Check(MpR(mg)); C.Reconcile(false); }
            public AlarmEntry Entry(string id) { return C.Pending.FirstOrDefault(e => e.Owner == id); }
            public List<PersonConfig> Plan() { return S.People.Select(SourceIdentity.Clone).ToList(); }
            /// <summary>The People page's "Save and connect" (ApplyPeople): only changed people stop, then MainForm reconciles.</summary>
            public bool Save(List<PersonConfig> plan)
            {
                bool ok = R.Commit(S, PeopleRoster.ChangedBy(plan, S.MultiEnabled), () => S.CommitSource(() => { S.People = plan; }));
                C.Reconcile(false);
                return ok;
            }
            /// <summary>The People page's "Remove person" (RemovePerson).</summary>
            public bool Remove(string id)
            {
                bool ok = R.Commit(S, pr => pr.P.Id == id, () => S.CommitSource(() => { S.People = S.People.Where(p => p.Id != id).ToList(); }));
                C.Reconcile(false);
                return ok;
            }
            public string Shown { get { var f = C.PopupForm ?? C.WindowForm; return f == null ? "-" : f.Text; } }
            public void Done() { foreach (var pr in R.List) try { pr.Engine.Stop(); } catch { } }
        }

        static void Mp2Cleanup() { H6Reset(); H6Gone("mp2main", "mp2anna", "mp2ben", "mp2carla", "mp2anna2"); }

        /// <summary>A LibreLinkUp or Medtrum connection of the synthetic parent account (pid: the chosen patient, bound: the
        /// patient bound earlier, both may be "").</summary>
        static PersonConfig MpAcct(string src, string id, string name, string pid, string bound, string user = "parent@example.test")
        {
            var p = new PersonConfig { Id = id, Name = name, Source = src, Enabled = true, UseAlarms = true };
            if (src == "medtrum")
            {
                p.MedUserEnc = Crypto.Protect(user); p.MedPassEnc = Crypto.Protect("synthetic-pass"); p.MedTld = "eu"; p.MedPatientId = pid;
                p.MedBoundEnc = bound == "" ? "" : Crypto.Protect(bound); p.MedUnit = "mgdl";
            }
            else
            {
                p.LibreUserEnc = Crypto.Protect(user); p.LibrePassEnc = Crypto.Protect("synthetic-pass"); p.LibreTld = "eu"; p.LibrePatientId = pid;
                p.LibreBoundEnc = bound == "" ? "" : Crypto.Protect(bound);
            }
            return p;
        }

        /// <summary>MP-02 follow-up. Would fail if removing or turning off one person (through the People page's own commit
        /// sequence) ended another person's alarm in progress, restarted their connection, or sounded or notified again.</summary>
        static void Test_MP02_RemoveOrDisableKeepsOtherAlarm()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (var mode in new[] { "visual", "both" })
                    foreach (var path in new[] { "remove", "disable" })
                        foreach (var gone in new[] { "mp2anna", "mp2ben" })
                            foreach (bool benFirst in new[] { true, false })
                                foreach (bool sameType in new[] { false, true })
                                {
                                    string keep = gone == "mp2anna" ? "mp2ben" : "mp2anna";
                                    string w = "MP02-R " + mode + "/" + path + "/" + gone + (benFirst ? "/ben first" : "/anna first") + (sameType ? "/both low" : "") + ": ";
                                    var f = new MpRoster(mode);
                                    try
                                    {
                                        int annaMg = sameType ? 60 : 280;
                                        if (benFirst) { f.Reading("mp2ben", 60); f.Reading("mp2anna", annaMg); }
                                        else { f.Reading("mp2anna", annaMg); f.Reading("mp2ben", 60); }
                                        var keepEntry = f.Entry(keep); var keepRunner = f.Of(keep);
                                        Ok(keepEntry != null && f.Entry(gone) != null, w + "both alarms in progress");
                                        int made = f.Made, started = f.Started, fires = f.Fires, sounds = f.Sounds, balloons = f.Balloons;
                                        bool ok;
                                        if (path == "remove") ok = f.Remove(gone);
                                        else { var plan = f.Plan(); plan.First(p => p.Id == gone).Enabled = false; ok = f.Save(plan); }
                                        Ok(ok, w + "saved");
                                        Ok(ReferenceEquals(f.Entry(keep), keepEntry), w + "the other person's alarm is still the same one in progress");
                                        Ok(f.Entry(gone) == null, w + "the removed or turned-off person's alarm ended");
                                        Ok(ReferenceEquals(f.Of(keep), keepRunner) && f.Made == made && f.Started == started, w + "the other person's connection kept running (no new poll)");
                                        Ok(f.Fires == fires && f.Sounds == sounds && f.Balloons == balloons, w + "nothing fired, sounded or was notified again");
                                        string name = keep == "mp2anna" ? "Anna" : "Ben";
                                        Ok(f.Shown.Contains("|" + name + "|"), w + "the other person's alarm is what is shown now (" + f.Shown + ")");
                                        f.Reading(keep, 110);
                                        // an alarm with a window waits for the user to close it (existing design); a visual one ends with its condition
                                        if (mode == "both") { var p = f.C.PopupForm; Ok(p != null, w + "back in range: the alarm window waits to be closed"); if (p != null) p.Close(); }
                                        Ok(f.C.Pending.Count == 0 && f.C.PopupForm == null && f.C.WindowForm == null, w + "back in range (and its window closed): nothing is shown any more");
                                    }
                                    finally { f.Done(); }
                                }
            }
            finally { Mp2Cleanup(); }
        }

        /// <summary>MP-02 follow-up. Would fail if renaming, reordering or adding someone, or a save that could not be written,
        /// restarted another person's connection, lost their repeat time, snooze or dismissal, showed an old name, or added a
        /// second subscription to their alarms.</summary>
        static void Test_MP02_EditAndRollbackKeepAlarmState()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (var mode in new[] { "visual", "both" })
                {
                    string w = "MP02-E " + mode + ": ";
                    var f = new MpRoster(mode);
                    try
                    {
                        f.Reading("mp2ben", 60);
                        var e = f.Entry("mp2ben"); var ben = f.Of("mp2ben");
                        int made = f.Made, fires = f.Fires, sounds = f.Sounds;

                        var plan = f.Plan(); plan.First(p => p.Id == "mp2ben").Name = "Benjamin";
                        Ok(f.Save(plan), w + "rename saved");
                        Ok(ReferenceEquals(f.Of("mp2ben"), ben) && f.Made == made, w + "rename: the same connection keeps running");
                        Ok(ben.Name == "Benjamin" && ReferenceEquals(ben.P, f.S.People.First(p => p.Id == "mp2ben")), w + "rename: the runner follows the committed settings");
                        Ok(ReferenceEquals(f.Entry("mp2ben"), e) && f.Shown.Contains("|Benjamin|"), w + "rename: the alarm in progress shows the new name (" + f.Shown + ")");

                        plan = f.Plan(); plan.Reverse();
                        Ok(f.Save(plan), w + "reorder saved");
                        Ok(f.R.List.Select(x => x.P.Id).SequenceEqual(new[] { "mp2ben", "mp2anna" }) && f.Made == made, w + "reorder: same runners, new order");

                        plan = f.Plan(); plan.Add(Mp2P("mp2carla", "Carla"));
                        Ok(f.Save(plan), w + "add saved");
                        Ok(f.Made == made + 1 && ReferenceEquals(f.Of("mp2ben"), ben), w + "add: only Carla's connection is new");
                        Ok(ReferenceEquals(f.Entry("mp2ben"), e) && f.Fires == fires && f.Sounds == sounds, w + "rename, reorder and add: Ben's alarm unchanged, nothing sounded again");

                        // a save that replaces Ben's connection (same patient, another option) but cannot be written
                        AppSettings.ForceSaveFailure = true;
                        plan = f.Plan(); plan.First(p => p.Id == "mp2ben").NsIobCob = !plan.First(p => p.Id == "mp2ben").NsIobCob;
                        Ok(!f.Save(plan), w + "failed save reported");
                        AppSettings.ForceSaveFailure = false;
                        var ben2 = f.Of("mp2ben");
                        Ok(ben2 != null && !ReferenceEquals(ben2, ben) && !ben.Engine.Running, w + "failed save: Ben's connection was stopped and is running again from the settings as they were");
                        Ok(ReferenceEquals(f.Entry("mp2ben"), e) && ReferenceEquals(e.Mgr, ben2.Alarms), w + "failed save: his alarm in progress carries on with his new connection");
                        f.Reading("mp2ben", 60);
                        Ok(f.Fires == fires && f.Sounds == sounds, w + "failed save: the next reading doesn't sound again before the repeat time");
                        f.Reading("mp2ben", 40);
                        Ok(f.Fires == fires + 1, w + "failed save: a new very low fires exactly once (no second subscription; got " + (f.Fires - fires) + ")");
                        fires = f.Fires; sounds = f.Sounds;

                        // dismissed, then the same failed save: it doesn't come back
                        foreach (var x in f.C.Pending.Where(x => x.Owner == "mp2ben").ToList()) f.C.Ack(x);
                        AppSettings.ForceSaveFailure = true; f.Save(plan); AppSettings.ForceSaveFailure = false;
                        f.Reading("mp2ben", 40);
                        Ok(f.Entry("mp2ben") == null && f.Fires == fires, w + "dismissed alarms stay dismissed after a failed save");

                        // snoozed, then the same failed save: still snoozed
                        f.Of("mp2ben").Alarms.SnoozeUntil = H6Now + 30 * 60000L;
                        AppSettings.ForceSaveFailure = true; f.Save(plan); AppSettings.ForceSaveFailure = false;
                        Ok(f.Of("mp2ben").Alarms.SnoozeUntil == H6Now + 30 * 60000L, w + "the snooze carries on after a failed save");
                        Ok(f.S.People.First(p => p.Id == "mp2ben").Name == "Benjamin" && File.ReadAllText(AppSettings.FilePath).Contains("Benjamin"), w + "the settings as they were are still in memory and on disk");
                    }
                    finally { f.Done(); AppSettings.ForceSaveFailure = false; }
                }
                string pg = File.ReadAllText(@"src\Pages.cs");
                int apply = pg.IndexOf("bool ok = m.CommitPeople(PeopleRoster.ChangedBy(plan, S.MultiEnabled)", StringComparison.Ordinal);
                int rem = pg.IndexOf("bool ok = m.CommitPeople(pr => pr.P.Id == pc.Id,", StringComparison.Ordinal);
                Ok(apply > 0 && rem > 0, "MP02-E: Save and connect and Remove person use the roster's commit (only affected people stop)");
                Ok(apply < pg.IndexOf("foreach (var f in toDelete) all.Add(DataStore.DeleteFiles(f, false));", apply, StringComparison.Ordinal)
                    && pg.IndexOf("return;", rem, StringComparison.Ordinal) < pg.IndexOf("m.ShowDeleteResult(DataStore.DeleteFiles(pc.HistoryFile, archives));", rem, StringComparison.Ordinal),
                    "MP02-E: histories are deleted only after the change was written (nothing deleted on failure)");
                string mf = File.ReadAllText(@"src\MainForm.cs");
                Ok(mf.Contains("bool AlarmStillCurrent(AlarmEntry e) { return roster.IsCurrent(e, Alarms); }") && mf.Contains("if (!roster.Accepts(pr, r)) return;"),
                    "MP02-E: the window uses the roster for current alarms and readings");
            }
            finally { Mp2Cleanup(); }
        }

        /// <summary>MP-02 follow-up. Would fail if a stopped or replaced runner could still raise or end an alarm: readings or
        /// alarm checks of an old runner, late window closes, a switched patient inheriting an alarm, or turning several
        /// people off ending the main person's alarm.</summary>
        static void Test_MP02_RetiredRunnerCannotAffectReplacement()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (var mode in new[] { "visual", "both" })
                {
                    string w = "MP02-X " + mode + ": ";
                    var f = new MpRoster(mode);
                    try
                    {
                        f.Reading("mp2anna", 280);
                        var oldAnna = f.Of("mp2anna");
                        var oldForm = f.C.PopupForm ?? f.C.WindowForm;
                        int fires = f.Fires;

                        // another patient for Anna (same person entry): a new runner, no alarm carried over
                        var plan = f.Plan(); plan.First(p => p.Id == "mp2anna").NsUrl = "http://127.0.0.1:9/other";
                        Ok(f.Save(plan), w + "patient switch saved");
                        var newAnna = f.Of("mp2anna");
                        Ok(newAnna != null && !ReferenceEquals(newAnna, oldAnna), w + "a new connection for the other patient");
                        Ok(f.Entry("mp2anna") == null, w + "the earlier patient's alarm doesn't move to the new one");
                        var stale = MpR(40);
                        oldAnna.Alarms.Check(stale);
                        Ok(f.Fires == fires && f.Entry("mp2anna") == null, w + "the old runner's alarm check raises nothing");
                        Ok(!f.R.Accepts(oldAnna, stale), w + "the old runner's readings are not accepted");

                        f.Reading("mp2anna", 300);
                        var cur = f.Entry("mp2anna");
                        Ok(cur != null && ReferenceEquals(cur.Mgr, newAnna.Alarms), w + "the new patient's own alarm");
                        if (oldForm != null && !oldForm.IsDisposed) oldForm.Close();
                        Ok(ReferenceEquals(f.Entry("mp2anna"), cur), w + "a late close of the old alarm's window doesn't end the current one");

                        // alarms turned off for Anna, then on again: the alarm ends and nothing stale returns
                        plan = f.Plan(); plan.First(p => p.Id == "mp2anna").UseAlarms = false;
                        Ok(f.Save(plan) && ReferenceEquals(f.Of("mp2anna"), newAnna), w + "alarms off: same connection");
                        Ok(f.Entry("mp2anna") == null, w + "alarms off: her alarm ends");
                        plan = f.Plan(); plan.First(p => p.Id == "mp2anna").UseAlarms = true;
                        f.Save(plan);
                        Ok(f.Entry("mp2anna") == null, w + "alarms on again: no old alarm comes back by itself");

                        // removed and added again (a new person entry): nothing of before
                        f.Reading("mp2anna", 40);
                        Ok(f.Remove("mp2anna"), w + "removed");
                        plan = f.Plan(); var again = Mp2P("mp2anna2", "Anna"); again.NsUrl = "http://127.0.0.1:9/other"; plan.Add(again);
                        Ok(f.Save(plan), w + "added again");
                        newAnna.Alarms.Check(MpR(40));
                        Ok(f.Entry("mp2anna") == null && f.Entry("mp2anna2") == null, w + "re-added: the removed runner can't raise an alarm");

                        // following several people turned off: their alarms end, the main person's stays
                        f.Main.Check(MpR(300)); f.Reading("mp2ben", 60);
                        var mainE = f.Entry("");
                        Ok(mainE != null && f.Entry("mp2ben") != null, w + "main and Ben alarming");
                        f.S.MultiEnabled = false; f.R.Sync(f.S); f.C.Reconcile(false);
                        Ok(ReferenceEquals(f.Entry(""), mainE) && f.Entry("mp2ben") == null && f.R.List.Count == 0, w + "several people off: only the main person's alarm stays");
                    }
                    finally { f.Done(); }
                }
            }
            finally { Mp2Cleanup(); }
        }


        // ------------------------------------------------------------------ follow-up handoff: MP-04 (Medtrum checks while editing)

        static PersonConfig Mp4D(string id, string pid, string unit)
        {
            return new PersonConfig { Id = id, Name = id, Source = "medtrum", MedUserEnc = Crypto.Protect("u@example.test"), MedTld = "eu", MedPatientId = pid, MedUnit = unit, Enabled = true };
        }

        /// <summary>The pages' save sequence around MedConfirm: a save is refused while a check runs; a valid result resumes it.</summary>
        class Mp4Save
        {
            public readonly MedConfirm M = new MedConfirm();
            public readonly List<PersonConfig> Drafts = new List<PersonConfig>();
            public readonly List<Action<string>> Calls = new List<Action<string>>();
            public Func<PersonConfig, bool> NewOrSwitched = d => true;
            public int Commits, Resumes;
            public bool Save()
            {
                if (M.Busy) return false;
                if (!M.Settle(Drafts, NewOrSwitched, d => Drafts.Contains(d), (d, done) => Calls.Add(done), () => { Resumes++; Save(); })) return false;
                Commits++;
                return true;
            }
        }

        /// <summary>MP-04 follow-up. Would fail if a second Save while a Medtrum check is still running committed the connection
        /// (reproduced in Windows Sandbox on 1ea7a30: committed with a leftover "mmol"), if a result resumed more than once, or
        /// if any save or page-change path skipped the guard.</summary>
        static void Test_MP04_DoubleSaveWhileChecking()
        {
            var f = new Mp4Save(); var d = Mp4D("mp4a", "p1", "mmol"); f.Drafts.Add(d);
            Ok(!f.Save() && f.Calls.Count == 1 && f.M.Busy, "MP04-D: the first save starts the check and waits");
            Ok(!f.Save() && f.Calls.Count == 1 && f.Commits == 0 && d.MedUnit == "mmol", "MP04-D: a second save while it runs commits nothing and starts no second check");
            f.Calls[0]("mgdl");
            Ok(f.Commits == 1 && f.Resumes == 1 && d.MedUnit == "mgdl" && !f.M.Busy, "MP04-D: the answer resumes the save once, with the confirmed unit");
            f.Calls[0]("mmol");
            Ok(f.Commits == 1 && d.MedUnit == "mgdl", "MP04-D: the same answer delivered again changes nothing");
            Ok(f.Save() && f.Calls.Count == 1, "MP04-D: once confirmed, saving again asks nothing");

            // declined or failed: saved as not confirmed, not asked again for the same account and patient
            var g = new Mp4Save(); var e = Mp4D("mp4b", "p1", "mmol"); g.Drafts.Add(e);
            g.Save(); g.Calls[0](null);
            Ok(g.Commits == 1 && e.MedUnit == MedtrumSource.Pending, "MP04-D: declined: saved as not confirmed (accepts no readings)");
            Ok(g.Save() && g.Calls.Count == 1 && e.MedUnit == MedtrumSource.Pending, "MP04-D: and saving again doesn't ask again");
            e.MedPatientId = "p2"; g.M.Edited();
            Ok(!g.Save() && g.Calls.Count == 2, "MP04-D: another patient is checked again");

            string pg = File.ReadAllText(@"src\Pages.cs");
            Ok(System.Text.RegularExpressions.Regex.Matches(pg, @"if \(med\.Busy\) return false;").Count == 4,
                "MP04-D: Save and connect (both pages) and leaving either page all wait for a check in progress");
            Ok(pg.Contains("if (!med.Settle(new[] { srcDraft },") && pg.Contains("if (!med.Settle(peopleDraft,") && !pg.Contains("medChecking") && !pg.Contains("AskedFor(d)"),
                "MP04-D: both pages use the one guarded check");
        }

        /// <summary>MP-04 follow-up. Would fail if a check's result were used after the draft was edited (also A->B->A), removed,
        /// discarded or given a newer unit by hand, if a stale result left saving stuck, if a failed check undid a valid
        /// confirmation, or if the main person's confirmation were saved for a patient other than the one it was asked for.</summary>
        static void Test_MP04_StaleManualAndAutomaticResults()
        {
            var f = new Mp4Save(); var d = Mp4D("mp4c", "p1", "mmol"); f.Drafts.Add(d);
            f.Save(); d.MedPatientId = "p2"; f.M.Edited();
            f.Calls[0]("mgdl");
            Ok(d.MedUnit == "mmol" && f.Resumes == 0 && !f.M.Busy, "MP04-S: edited to another patient: the old answer is not used and saving isn't stuck");
            Ok(!f.Save() && f.Calls.Count == 2, "MP04-S: the next save checks the new patient");
            d.MedPatientId = "p1"; f.M.Edited(); d.MedPatientId = "p2"; f.M.Edited();
            f.Calls[1]("mgdl");
            Ok(d.MedUnit == "mmol" && f.Resumes == 0, "MP04-S: B -> A -> B while checking: the answer is still not used");

            f.Save(); f.M.Chose(d, "mmol");
            f.Calls[2]("mgdl");
            Ok(d.MedUnit == "mmol" && f.Resumes == 0, "MP04-S: a newer choice by hand wins over a check still running");
            Ok(f.Save() && f.Calls.Count == 3, "MP04-S: and that choice counts as confirmed for this patient");

            var g = new Mp4Save(); var e = Mp4D("mp4d", "p1", "mmol"); g.Drafts.Add(e);
            g.Save(); g.Drafts.Remove(e);
            g.Calls[0]("mgdl");
            Ok(e.MedUnit == "mmol" && !g.M.Busy, "MP04-S: a person removed from the draft: the answer is not used");
            var h = new Mp4Save(); var k = Mp4D("mp4e", "p1", "mmol"); h.Drafts.Add(k);
            h.Save(); h.M.Reset();
            h.Calls[0]("mgdl");
            Ok(k.MedUnit == "mmol" && h.Resumes == 0 && !h.M.Busy, "MP04-S: drafts discarded: the answer is not used");

            // "Check with my app" by hand
            var m = new MedConfirm(); var x = Mp4D("mp4f", "p1", "mmol"); var calls = new List<Action<string>>(); string applied = null; int ended = 0;
            Ok(m.CheckByHand(x, (z, done) => calls.Add(done), u => applied = u, () => ended++), "MP04-S: a check by hand starts");
            Ok(!m.CheckByHand(x, (z, done) => calls.Add(done), u => applied = u, () => ended++) && calls.Count == 1, "MP04-S: not a second one at the same time");
            m.Chose(x, "mgdl");
            calls[0]("mmol");
            Ok(applied == null && x.MedUnit == "mgdl" && ended == 1, "MP04-S: an answer older than a choice by hand is not used (its button is released)");
            m.CheckByHand(x, (z, done) => calls.Add(done), u => applied = u, () => ended++);
            calls[1](null);
            Ok(x.MedUnit == "mgdl" && m.ChosenFor[x] == SourceIdentity.Key(x), "MP04-S: a failed check by hand leaves the valid confirmation as it was");
            m.CheckByHand(x, (z, done) => calls.Add(done), u => applied = u, () => ended++);
            calls[2]("mmol");
            Ok(applied == "mmol" && x.MedUnit == "mmol", "MP04-S: a valid answer by hand is applied");
            var y = new Mp4Save(); var yy = Mp4D("mp4g", "p1", "mmol"); y.Drafts.Add(yy); y.Save();
            Ok(!y.M.CheckByHand(yy, (z, done) => { }, u => { }, null), "MP04-S: no check by hand while a save's check runs");

            // the main person's confirmation: the same connection, same committed version
            try
            {
                var s = H6DiskSettings();
                s.Source = "medtrum"; s.MedUserEnc = Crypto.Protect("u@example.test"); s.MedTld = "eu"; s.MedPatientId = "p1";
                Ok(s.CommitSource(() => { }), "MP04-S: main settings saved");
                string key = SourceIdentity.Key(SourceIdentity.MainOf(s)); int ver = s.MainVersion;
                Ok(MedConfirm.SameMain(s, key, ver), "MP04-S: main: the connection asked for is still there");
                s.CommitSource(() => { s.MedPatientId = "p2"; });
                Ok(!MedConfirm.SameMain(s, key, ver), "MP04-S: main: another patient saved meanwhile: not used");
                s.CommitSource(() => { s.MedPatientId = "p1"; });
                Ok(!MedConfirm.SameMain(s, key, ver), "MP04-S: main: switched away and back meanwhile: still not used");
                string mf = File.ReadAllText(@"src\MainForm.cs");
                Ok(mf.Contains("if (u == null || !MedConfirm.SameMain(S, asked, version)) return;"), "MP04-S: the main confirmation uses that check");
            }
            finally { H6Reset(); H6Gone("h6disk"); }
        }

        sealed class Mp4Src : Source
        {
            public string Cur = "5.9"; public object[] Rows;
            public override string Name { get { return "medtrum"; } }
            public override Reading Fetch(AppSettings s, DataStore st)
            {
                var m = new MedtrumSource();
                var r = MedParse(m, Cur, s.MedUnit);          // the production parser of Medtrum's current value
                UnitUnconfirmed = m.UnitUnconfirmed; UnitMismatch = m.UnitMismatch; LastError = m.LastError;
                if (Rows != null) st.Add(MedtrumSource.ParseGraph(Rows, 0, s.MedUnit).OrderBy(v => v.Time)); // and of its graph
                return r;
            }
        }

        static int Mp4Ingest(string unit, string cur, out Engine eng, out int news)
        {
            var s = new AppSettings { Source = "medtrum", MainHistoryId = "mp4ing" }; s.EnsureDefaults();
            s.MainHistoryId = "mp4ing"; s.MedUnit = unit; s.SaveHook = () => { };
            H6Gone("mp4ing");
            var e = new Engine(s);
            var src = new Mp4Src { Cur = cur, Rows = Json.Arr(JsonOf("{\"data\":[[0,1767225000,0," + cur + "],[0,1767225300,0," + cur + "]]}"), "data") };
            e.SourceFactory = () => src;
            int n = 0; e.NewValue += r => n++;
            e.Poll();
            eng = e; news = n;
            return e.Store.CountBefore(long.MaxValue);
        }

        /// <summary>MP-04 follow-up. Would fail if a connection saved as not confirmed (declined, failed or timed-out check,
        /// or turned off and turned on again after a restart) stored, showed, alarmed or sent any reading, or if confirming
        /// either unit didn't then accept correctly converted values.</summary>
        static void Test_MP04_PendingBlocksAllIngestion()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (var why in new[] { "cancelled", "provider failure", "timeout" })
                {
                    var f = new Mp4Save(); var d = Mp4D("mp4h", "p1", "mmol"); f.Drafts.Add(d);
                    f.Save(); f.Calls[0](null); // every one of these ends without a unit
                    Ok(f.Commits == 1 && d.MedUnit == MedtrumSource.Pending, "MP04-P " + why + ": saved as not confirmed");
                    Engine e; int news;
                    int rows = Mp4Ingest(d.MedUnit, "5.9", out e, out news);
                    Ok(rows == 0 && news == 0 && e.Store.Current == null && e.UnitUnconfirmed,
                        "MP04-P " + why + ": no history rows, no value shown, so no alarm or PhoneBox send (rows " + rows + ", values " + news + ")");
                    e.Stop();
                }
                // turned off: saved as not confirmed; after a restart (settings file read again) it is still not confirmed, and
                // turning it on asks
                var g = new Mp4Save(); var off = Mp4D("mp4i", "p1", ""); off.Enabled = false; g.Drafts.Add(off);
                Ok(g.Save() && off.MedUnit == MedtrumSource.Pending && g.Calls.Count == 0, "MP04-P: turned off: saved as not confirmed without asking");
                var st = new AppSettings(); st.EnsureDefaults(); st.People = new List<PersonConfig> { off };
                bool resave;
                var back = AppSettings.FromText(Json.Ser(st), out resave);
                var again = back.People[0];
                Ok(again.MedUnit == MedtrumSource.Pending, "MP04-P: after a restart it is still not confirmed");
                again.Enabled = true; g.Drafts.Clear(); g.Drafts.Add(again); g.NewOrSwitched = z => false;
                Ok(!g.Save() && g.Calls.Count == 1, "MP04-P: turning it on checks the unit before saving");
                g.Calls[0]("mgdl");
                Ok(g.Commits == 2 && again.MedUnit == "mgdl", "MP04-P: confirmed then saved");

                Engine e2; int n2;
                Ok(Mp4Ingest("mmol", "5.9", out e2, out n2) == 3 && e2.Store.Current != null && e2.Store.Current.Mgdl == 106 && n2 == 1, "MP04-P: confirmed mmol/L: 5.9 is accepted as 106 mg/dL (current and graph)");
                e2.Stop();
                Ok(Mp4Ingest("mgdl", "106", out e2, out n2) == 3 && e2.Store.Current != null && e2.Store.Current.Mgdl == 106 && n2 == 1, "MP04-P: confirmed mg/dL: 106 is accepted as 106");
                e2.Stop();
            }
            finally { H6Reset(); H6Gone("mp4ing"); }
        }

        /// <summary>MP-04 follow-up. Would fail if, with two new Medtrum people in one save, the save went ahead before both were
        /// settled, resumed more than once per answer, or committed twice.</summary>
        static void Test_MP04_MultipleDraftsResumeOnce()
        {
            var f = new Mp4Save(); var a = Mp4D("mp4j", "p1", "mmol"); var b = Mp4D("mp4k", "p2", "mgdl"); f.Drafts.Add(a); f.Drafts.Add(b);
            Ok(!f.Save() && f.Calls.Count == 1, "MP04-M: the first person is checked");
            Ok(!f.Save() && f.Calls.Count == 1, "MP04-M: a second save waits");
            f.Calls[0]("mmol");
            Ok(f.Commits == 0 && f.Calls.Count == 2 && f.Resumes == 1, "MP04-M: the answer resumes once and checks the second person");
            f.Calls[0]("mgdl");
            Ok(f.Calls.Count == 2 && f.Resumes == 1, "MP04-M: the first answer again does nothing");
            f.Calls[1]("mgdl");
            Ok(f.Commits == 1 && f.Resumes == 2 && a.MedUnit == "mmol" && b.MedUnit == "mgdl", "MP04-M: both settled: committed exactly once");
            var g = new Mp4Save(); var c = Mp4D("mp4l", "p1", "mmol"); var dd = Mp4D("mp4m", "p2", "mmol"); g.Drafts.Add(c); g.Drafts.Add(dd);
            g.Save(); g.Calls[0]("mgdl"); g.Calls[1](null);
            Ok(g.Commits == 1 && c.MedUnit == "mgdl" && dd.MedUnit == MedtrumSource.Pending, "MP04-M: one confirmed, one declined: one commit, the second not confirmed");
        }


        // ------------------------------------------------------------------ follow-up handoff: MP-05 (copied accounts)

        /// <summary>A pretend LibreLinkUp or Medtrum account: the production ResolvePatient decides which patient is fetched,
        /// exactly as the real providers call it.</summary>
        sealed class Mp5Src : Source
        {
            public bool Med; public Dictionary<string, string> Patients = new Dictionary<string, string>(); public int Calls;
            /// <summary>The patient the last fetch read (null: none).</summary>
            public string LastPid;
            public override string Name { get { return Med ? "medtrum" : "libre"; } }
            public override Dictionary<string, string> GetPatients(AppSettings s) { return Patients; }
            public override Reading Fetch(AppSettings s, DataStore st)
            {
                Calls++;
                string pid = Med ? ResolvePatient(s.MedPatientId, s.MedBoundEnc, Patients, b => { s.MedBoundEnc = b; s.Save(); }, s.CopyWaits)
                                 : ResolvePatient(s.LibrePatientId, s.LibreBoundEnc, Patients, b => { s.LibreBoundEnc = b; s.Save(); }, s.CopyWaits);
                if (pid == null) { LastError = "no patient"; return null; }
                LastPid = pid;
                return new Reading { Time = Gl.Now() - 60000, Mgdl = 120, Rate = 0, Source = Name };
            }
        }

        static AppSettings Mp5Main(bool med)
        {
            var s = new AppSettings(); s.EnsureDefaults(); s.SaveHook = () => { };
            s.MultiEnabled = true; s.MainHistoryId = "mp5main";
            if (med) { s.Source = "medtrum"; s.MedUserEnc = Crypto.Protect("parent@example.test"); s.MedTld = "eu"; s.MedPatientId = "kid1"; s.MedUnit = "mgdl"; }
            else { s.Source = "libre"; s.LibreUserEnc = Crypto.Protect("parent@example.test"); s.LibreTld = "eu"; s.LibrePatientId = "kid1"; }
            return s;
        }

        /// <summary>Polls a person's real runner twice (a first poll may only bind) with the pretend account.</summary>
        static int Mp5Poll(AppSettings main, PersonConfig p, Mp5Src src, out PersonRunner pr, out int news)
        {
            H6Gone(p.Id);
            // a runner always belongs to a person committed in the main settings (RC3: what its provider binds is saved there, by ID)
            if (main.People == null) main.People = new List<PersonConfig>();
            if (!main.People.Any(x => x.Id == p.Id)) main.People.Add(p);
            pr = new PersonRunner(main, p);
            pr.Engine.SourceFactory = () => src;
            int n = 0; pr.Engine.NewValue += r => n++;
            pr.Engine.Poll(); pr.Engine.Poll();
            news = n;
            return pr.Engine.Store.CountBefore(long.MaxValue);
        }

        /// <summary>MP-05 follow-up. Would fail if a copied LibreLinkUp or Medtrum account, before a patient was chosen
        /// explicitly, ever fetched, bound a sole patient, stored or showed a reading, even after being saved turned off,
        /// reloaded, the main person's account changed and the copy turned on; or if a search or the preselected first
        /// item counted as a choice.</summary>
        static void Test_MP05_CopiedAccountRequiresExplicitChoice()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (bool med in new[] { false, true })
                    foreach (int n in new[] { 0, 1, 3 })
                        foreach (bool mainChanged in new[] { false, true })
                        {
                            string w = "MP05-C " + (med ? "medtrum" : "libre") + "/" + n + " patients" + (mainChanged ? "/main changed" : "") + ": ";
                            var main = Mp5Main(med);
                            var pc = new PersonConfig { Id = "mp5kid", Name = "Kid", Enabled = false };
                            SourceIdentity.CopyMainAccount(pc, main);
                            Ok(SourceIdentity.NeedsPatient(pc) && (med ? pc.MedPatientId : pc.LibrePatientId) == "", w + "the copy waits for a patient");
                            // saved turned off, GlucoWin restarted (settings read from their text again)
                            main.People = new List<PersonConfig> { pc };
                            bool resave;
                            var back = AppSettings.FromText(Json.Ser(main), out resave);
                            var again = back.People[0];
                            Ok(SourceIdentity.NeedsPatient(again), w + "still waiting after saving turned off and a restart");
                            var draft = SourceIdentity.Clone(again);
                            Ok(SourceIdentity.NeedsPatient(draft), w + "and in a draft copy");
                            if (mainChanged) { if (med) main.MedUserEnc = Crypto.Protect("other@example.test"); else main.LibreUserEnc = Crypto.Protect("other@example.test"); }
                            // a search shows the list; leaving it on the first item (automatic) is no choice
                            SourceIdentity.ChoosePatient(draft, med, "");
                            Ok(SourceIdentity.NeedsPatient(draft), w + "the preselected automatic item is not a choice");
                            draft.Enabled = true;
                            var src = new Mp5Src { Med = med };
                            for (int i = 0; i < n; i++) src.Patients["kid" + (i + 1)] = "Kid " + (i + 1);
                            PersonRunner pr; int news;
                            int rows = Mp5Poll(main, draft, src, out pr, out news);
                            Ok(rows == 0 && news == 0 && src.Calls == 0, w + "turned on: nothing fetched, stored or shown (" + src.Calls + " fetches)");
                            Ok(string.IsNullOrEmpty(med ? pr.Ps.MedBoundEnc : pr.Ps.LibreBoundEnc), w + "no patient bound");
                            Ok(pr.Engine.LastError.Length > 0, w + "it says why (" + pr.Engine.LastError + ")");
                            pr.Engine.Stop();
                            // even if the provider were asked, it would not bind the sole patient
                            var t = new AppSettings(); draft.ApplyTo(t); t.SaveHook = () => { };
                            Ok(src.Fetch(t, new DataStore()) == null && string.IsNullOrEmpty(med ? t.MedBoundEnc : t.LibreBoundEnc), w + "the provider itself never binds a sole patient for it");
                        }
            }
            finally { H6Reset(); H6Gone("mp5kid", "mp5main"); }
        }

        /// <summary>MP-05 follow-up. Would fail if an explicit choice for the copied account didn't let it work, if a choice
        /// made after the account was changed to another one met the old requirement, if a replaced setup still waited, or
        /// if a chosen patient that disappeared were replaced by another.</summary>
        static void Test_MP05_ExplicitChoiceAndDisappearingPatient()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (bool med in new[] { false, true })
                {
                    string w = "MP05-E " + (med ? "medtrum" : "libre") + ": ";
                    var main = Mp5Main(med);
                    var pc = new PersonConfig { Id = "mp5kid", Name = "Kid" };
                    SourceIdentity.CopyMainAccount(pc, main);
                    if (med) pc.MedUnit = "mgdl";
                    SourceIdentity.ChoosePatient(pc, med, "kid2");
                    Ok(!SourceIdentity.NeedsPatient(pc) && pc.CopyWaits, w + "an explicit patient for this account meets the requirement (once saved)");
                    SourceIdentity.FinalizeChoice(pc);
                    Ok(!pc.CopyWaits, w + "saved: the copy no longer waits");
                    var src = new Mp5Src { Med = med }; src.Patients["kid1"] = "Kid 1"; src.Patients["kid2"] = "Kid 2";
                    PersonRunner pr; int news;
                    Ok(Mp5Poll(main, pc, src, out pr, out news) == 1 && news == 1, w + "then the chosen patient's readings come in");
                    pr.Engine.Stop();
                    src.Patients.Remove("kid2");
                    int before = src.Calls;
                    Ok(Mp5Poll(main, pc, src, out pr, out news) == 0 && news == 0 && src.Calls > before, w + "the chosen patient gone: no reading of anyone else");
                    pr.Engine.Stop();

                    // a choice made after the account was changed to another one is about that other account
                    var c2 = new PersonConfig { Id = "mp5kid2", Name = "Kid2" };
                    SourceIdentity.CopyMainAccount(c2, main);
                    if (med) c2.MedUserEnc = Crypto.Protect("else@example.test"); else c2.LibreUserEnc = Crypto.Protect("else@example.test");
                    Ok(!SourceIdentity.NeedsPatient(c2), w + "a copy changed to another account is a new setup (no longer a copy waiting)");
                    var c3 = new PersonConfig { Id = "mp5kid3", Name = "Kid3" };
                    SourceIdentity.CopyMainAccount(c3, main);
                    if (med) c3.MedTld = "com"; else c3.LibreTld = "us";
                    SourceIdentity.ChoosePatient(c3, med, "kid1");
                    if (med) c3.MedTld = "eu"; else c3.LibreTld = "eu";
                    Ok(c3.CopyWaits && SourceIdentity.NeedsPatient(c3), w + "a choice for another server leaves the copy's requirement as it was");
                }
                string pg = File.ReadAllText(@"src\Pages.cs");
                Ok(pg.Contains("SourceIdentity.CopyMainAccount(pc, S);") && pg.Contains("v => SourceIdentity.ChoosePatient(pc, false, v)") && pg.Contains("v => SourceIdentity.ChoosePatient(pc, true, v)"),
                    "MP05-E: the People page copies and chooses through these functions");
                Ok(pg.Contains("if (acct() != searched) return;"), "MP05-E: search results for an account changed meanwhile are not offered");
                Ok(pg.Contains("SourceIdentity.FinalizeChoice(c);\r\n                plan.Add(c);"), "MP05-E: what is saved goes through FinalizeChoice (a replaced setup is saved without the requirement)");
            }
            finally { H6Reset(); H6Gone("mp5kid", "mp5kid2", "mp5kid3", "mp5main"); }
        }

        /// <summary>MP-05 follow-up. Would fail if an ordinary new setup (not a copy) with one patient stopped binding it, or
        /// if existing duplicates were no longer found for the warn-once message.</summary>
        static void Test_MP05_OrdinarySetupAndLegacyDuplicates()
        {
            try
            {
                Gl.Clock = () => H6Now;
                var main = Mp5Main(false);
                var pc = new PersonConfig { Id = "mp5own", Name = "Own", Source = "libre", LibreUserEnc = Crypto.Protect("own@example.test"), LibreTld = "eu" };
                var src = new Mp5Src(); src.Patients["only"] = "Only";
                PersonRunner pr; int news;
                Ok(Mp5Poll(main, pc, src, out pr, out news) == 1 && news == 1 && !string.IsNullOrEmpty(pr.Ps.LibreBoundEnc), "MP05-O: an ordinary setup still binds its only patient and reads");
                pr.Engine.Stop();
                var s = Mp5Main(false);
                var a = new PersonConfig { Id = "mp5d1", Name = "A", Source = "libre", LibreUserEnc = Crypto.Protect("x@example.test"), LibreTld = "eu", LibrePatientId = "p" };
                var b = SourceIdentity.Clone(a); b.Id = "mp5d2"; b.Name = "B";
                s.People = new List<PersonConfig> { a, b };
                string sig;
                Ok(Pages.FindDuplicate(s, out sig) != null, "MP05-O: two people already following the same patient are still found (warned once)");
            }
            finally { H6Reset(); H6Gone("mp5own", "mp5main"); }
        }


        // ------------------------------------------------------------------ follow-up handoff: MP-07 and MP-08 (labels)

        /// <summary>MP-07 follow-up. Would fail if, with several people, the main person's label on any surface (PhoneBox title,
        /// alarm "Also" line, overlay main line, tray) differed from the Person: list, including for a blank, whitespace-only
        /// or unusable name and a name another person also has; or if one person (no one else followed) got a label at all.</summary>
        static void Test_MP07_MainLabelAcrossSurfaces()
        {
            var cases = new[] { new[] { "Sam", "Sam" }, new[] { "", "Ben" }, new[] { "   ", "Ben" }, new[] { "<>|", "Ben" }, new[] { "Ana", "ana" } };
            foreach (var c in cases)
            {
                var s = new AppSettings { SaveHook = () => { } }; s.EnsureDefaults();
                s.MultiEnabled = true; s.PhoneBoxEnabled = true; s.MainName = c[0]; s.AlarmsEnabled = true; s.InactiveEnabled = false;
                s.People = new List<PersonConfig> { new PersonConfig { Id = "mp7b", Name = c[1], Source = "demo", Enabled = true } };
                string w = "MP07-M main '" + c[0] + "', other '" + c[1] + "': ";
                var labels = PeopleNames.Labels(s);
                string picker = PeopleNames.Pick(labels, ""), other = PeopleNames.Pick(labels, "mp7b");
                Ok(PeopleNames.MainShown(s, true) == picker && !string.IsNullOrWhiteSpace(picker) && !string.Equals(PeopleNames.Fold(picker), PeopleNames.Fold(other)),
                    w + "the shown main label is the Person: list's (" + picker + " / " + other + ")");
                Ok(PeopleNames.MainShown(s, false) == null, w + "with no one else followed, no label (as before)");

                // PhoneBox: the main title as captured from the real send
                var sent = new List<string>();
                try
                {
                    PhoneBox.SendHook = (p, j) => { lock (sent) sent.Add(j); };
                    PhoneBox.PushReading(s, MpR(120), "glucosa", PeopleNames.MainShown(s, true), () => true);
                    WaitFor(() => { lock (sent) return sent.Count > 0; }, 3000);
                    lock (sent) Ok(sent.Count == 1 && sent[0].Contains(Json.Ser(picker).Trim('"')), w + "PhoneBox's main title is the same label");
                }
                finally { PhoneBox.SendHook = null; }

                // alarm "Also" line: the real centre with the window's hook
                string othersSeen = null;
                var ac = new AlarmCenter(s)
                {
                    MainLabel = () => PeopleNames.MainShown(s, true),
                    MakeWindow = (e, o) => { othersSeen = o; return new Form(); },
                    MakePopup = (e, o, snd) => new Form(), Show = f => { }, PlaySound = x => { }, StopSound = () => { }, UpdateOthers = (f, t) => { othersSeen = t; },
                };
                foreach (var t in new[] { AlarmTypes.Low, AlarmTypes.High }) s.Alarm(t).Mode = "visual";
                var m1 = new AlarmManager(s); var m2 = new AlarmManager(s);
                ac.Fire("", null, AlarmTypes.Low, MpR(60), m1, false);
                ac.Fire("mp7b", other, AlarmTypes.High, MpR(280), m2, false);
                Ok(othersSeen != null && othersSeen.Contains(picker + " · "), w + "the alarm window's 'Also' line names the main person the same way (" + othersSeen + ")");
            }
            string ov = File.ReadAllText(@"src\Overlay.cs"), mf = File.ReadAllText(@"src\MainForm.cs"), pg = File.ReadAllText(@"src\Pages.cs");
            Ok(ov.Contains("var rowNames = PeopleNames.Shown(S, new[] { \"\" }") && ov.Contains("Txt(rowNames[\"\"], small,") && !ov.Contains("S.MainName != \"\""), "MP07-M: the overlay's main line uses the label (also for a blank name)"); // QA-01: via PeopleNames.Shown (the label, with its ID when needed)
            Ok(mf.Contains("PhoneBox.PushReading(S, r, \"glucosa\", MainSendLabel,") && pg.Contains("PhoneBox.PushReading(S, cur, \"glucosa\", m.MainSendLabel,"), "MP07-M: both main PhoneBox sends use the committed label");
            Ok(mf.Contains("\"GlucoWin: --\" : MainLabel + \" \""), "MP07-M: the tray names the main person with the label");
            Ok(!System.Text.RegularExpressions.Regex.IsMatch(mf + pg + ov, @"S\.MultiEnabled && S\.MainName != """" \? S\.MainName"), "MP07-M: no raw main name is sent or shown with several people");
        }

        /// <summary>MP-07 follow-up. Would fail if, after renaming, two people's export file names could collide (case ignored),
        /// or a send queued by a stopped runner still went out.</summary>
        static void Test_MP07_RenameAndExportOwnership()
        {
            var s = new AppSettings { SaveHook = () => { } }; s.EnsureDefaults(); s.MultiEnabled = true; s.PhoneBoxEnabled = true;
            s.MainName = "Sam";
            s.People = new List<PersonConfig> { new PersonConfig { Id = "mp7x", Name = "Ben", Source = "demo" }, new PersonConfig { Id = "mp7y", Name = "Cy", Source = "demo" } };
            foreach (var rename in new[] { "sam", "SAM", "Sam:", "ben", "  " })
            {
                s.People[1].Name = rename;
                var labels = PeopleNames.Labels(s);
                var tags = new[] { "", "mp7x", "mp7y" }.Select(id => MainForm.FileTag(PeopleNames.Pick(labels, id)).ToUpperInvariant()).ToList();
                Ok(tags.Distinct().Count() == 3 && tags.All(t => t != ""), "MP07-R rename to '" + rename + "': three different file names, case ignored (" + string.Join(", ", tags) + ")");
            }
            var sent = new List<string>();
            try
            {
                PhoneBox.SendHook = (p, j) => { lock (sent) sent.Add(p); };
                bool live = true;
                PhoneBox.PushReading(s, MpR(120), "glucosa-3", "Cy", () => live);
                live = false; // the runner stopped before the queued send went out
                WaitFor(() => PhoneBox.Queued == 0, 3000);
                lock (sent) Ok(sent.Count == 0, "MP07-R: a send queued by a runner that stopped meanwhile doesn't go out");
            }
            finally { PhoneBox.SendHook = null; }
        }

        /// <summary>MP-08 follow-up. Would fail if, in either sidebar width at 100/125/150/200 % scaling, the card didn't show a
        /// visible label per person that tells them apart (shared prefixes, a " (2)" number), if that label overlapped the
        /// number or arrow, or if one person got a label.</summary>
        static void Test_MP08_BothWidthsRenderUniqueLabels()
        {
            float keep = OverlayForm.Dpi;
            try
            {
                var sets = new[] { new[] { "Sam", "Sam (2)", "Person 2", "Ben" }, new[] { "Alexandra", "Alexander", "Alex", "Al" }, new[] { "Christopher Robinson", "Christopher Robertson", "Main person" } };
                foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
                {
                    OverlayForm.Dpi = dpi;
                    using (var font = new Font("Segoe UI", 8.5f * dpi))
                    using (var bmp = new Bitmap(400, 200))
                    using (var g = Graphics.FromImage(bmp))
                        foreach (var set in sets)
                        {
                            // folded: the card is the sidebar's 68 px less 16 px of margin; open: half of the card's top line
                            int foldedW = Theme.S(68) - Theme.S(16);
                            Rectangle cap, val, arr;
                            SideCard.FoldedLayout(new RectangleF(Theme.S(8), Theme.S(4), foldedW, Theme.S(80)), true, out cap, out val, out arr);
                            Ok(!cap.IntersectsWith(val) && !cap.IntersectsWith(arr) && !val.IntersectsWith(arr) && cap.Bottom <= Theme.S(84) && arr.Bottom <= Theme.S(84),
                                "MP08-W " + dpi + ": folded label, number and arrow don't overlap and stay in the card");
                            foreach (var width in new[] { cap.Width, (int)((Theme.S(240) - Theme.S(36)) * 0.5f) - Theme.S(12) })
                            {
                                var shown = set.Select(l => SideCard.Fit(g, l, set, font, width)).ToList();
                                string w = "MP08-W " + dpi + "x, width " + width + ": ";
                                Ok(shown.Select(x => x.ToUpperInvariant()).Distinct().Count() == set.Length, w + "every person's visible label differs (" + string.Join(" | ", shown) + ")");
                                for (int i = 0; i < set.Length; i++)
                                {
                                    var sz = TextRenderer.MeasureText(g, shown[i], font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                                    if (set[i].EndsWith(" (2)")) Ok(shown[i].EndsWith("2") || shown[i].EndsWith("(2)"), w + "the number of '" + set[i] + "' stays visible (" + shown[i] + ")");
                                    // four-fixes 4: what is drawn always fits (no exception when no short form would)
                                    var taken = new HashSet<string>(set.Where((x, j) => j != i).SelectMany(Mp8Forms).Select(x => x.ToUpperInvariant()));
                                    Ok(sz.Width <= width, w + "'" + set[i] + "' is drawn within the width (" + shown[i] + ", " + sz.Width + " px)");
                                    Ok(!taken.Contains(shown[i].ToUpperInvariant()), w + "'" + shown[i] + "' can't be mistaken for another person's label");
                                }
                                using (var red = new Bitmap(width + 20, 40))
                                using (var rg = Graphics.FromImage(red))
                                {
                                    rg.Clear(Color.White);
                                    TextRenderer.DrawText(rg, shown[0], font, new Rectangle(0, 0, width, 40), Color.Black, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                                    bool ink = false; for (int x = 0; x < red.Width && !ink; x++) for (int y = 0; y < 40 && !ink; y++) ink = red.GetPixel(x, y).R < 128;
                                    Ok(ink, w + "the label is really drawn");
                                }
                            }
                        }
                }
                Rectangle c0, v0, a0;
                SideCard.FoldedLayout(new RectangleF(8, 4, 52, 80), false, out c0, out v0, out a0);
                Ok(c0.IsEmpty && v0.Y == (int)4 + Theme.S(10), "MP08-W: one person: the folded card is as before (no label)");
                string mf = File.ReadAllText(@"src\MainForm.cs");
                Ok(mf.Contains("SideCard.DrawFolded(g, rc, SideCaption, SideLabels(),") && mf.Contains("SideCard.DrawOpenCaption(g, SideCard.OpenCaptionRect(x, sideStatus.Width - Theme.S(36)), cap, SideLabels(),")
                    && !mf.Contains("TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);"), "MP08-W: both widths of the real card draw the fitted label");
            }
            finally { OverlayForm.Dpi = keep; }
        }

        /// <summary>MP-08 follow-up. Would fail if the tooltip and accessible name didn't name the person, value and unit
        /// together (both units, stale and missing readings).</summary>
        static void Test_MP08_NavigationAndFallbackStayTogether()
        {
            var r = MpR(126);
            Ok(MainForm.SideTipText("Ben", r, false) == "Ben: 126 mg/dL " + Gl.ArrowChar(r.Rate), "MP08-N: mg/dL tooltip names Ben, value and unit");
            Ok(MainForm.SideTipText("Ben", r, true).StartsWith("Ben: " + Gl.Fmt(126, true) + " mmol/L"), "MP08-N: mmol/L tooltip");
            Ok(MainForm.SideTipText("Ben", null, true) == "Ben: ---", "MP08-N: no reading: the name and ---");
            var old = new Reading { Time = Gl.Now() - 3 * 3600000L, Mgdl = 75, Rate = 0 };
            Ok(MainForm.SideTipText("Sam (2)", old, false).StartsWith("Sam (2): 75 mg/dL"), "MP08-N: a stale reading keeps the full label");
            Ok(MainForm.SideTipText(null, r, false) == null, "MP08-N: one person: no tooltip");
            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("sideTip.SetToolTip(sideStatus, t);") && mf.Contains("sideStatus.AccessibleName = t ?? I18n.T(\"Glucose\");"), "MP08-N: tooltip and accessible name change together");
        }


        /// <summary>MP-05 follow-up (found in the Windows check). Would fail if pressing "Use the main person's account" for
        /// someone who already follows that account with no patient chosen (the same settings key) kept their running
        /// connection without the wait, so it went on binding the account's only patient by itself.</summary>
        static void Test_MP05_RecopySameAccountRestartsAndWaits()
        {
            Mp2Cleanup();
            var x = new MpRoster("visual");
            try
            {
                int made = x.Made;
                var plan = x.Plan();
                plan.First(p => p.Id == "mp2anna").CopyWaits = true;
                Ok(SourceIdentity.Compare(x.Of("mp2anna").P, plan.First(p => p.Id == "mp2anna")) == SourceChange.None, "MP05-S setup: the settings key is unchanged");
                Ok(x.Save(plan), "MP05-S: saved");
                var anna = x.Of("mp2anna");
                Ok(x.Made == made + 1 && anna.Ps.CopyWaits, "MP05-S: Anna's connection is restarted with the wait (made " + (x.Made - made) + ")");
                Ok(x.Of("mp2ben").P.Id == "mp2ben" && x.Made == made + 1, "MP05-S: Ben's connection is not restarted");
            }
            finally { x.Done(); Mp2Cleanup(); }
        }

        /// <summary>MP-07 follow-up (found in the Windows check). Would fail if renaming the main person left the Dashboard's
        /// Person: list (built once) with the old labels while every other surface used the new ones.</summary>
        static void Test_MP07_PickerFollowsRename()
        {
            Theme.Apply(new AppSettings()); // QA-15: the Person: list is a themed control (it crashed when this method ran alone)
            var s = new AppSettings { SaveHook = () => { } }; s.EnsureDefaults(); s.MultiEnabled = true; s.MainName = "Sam";
            s.People = new List<PersonConfig> { new PersonConfig { Id = "mp7p", Name = "Sam", Source = "demo", Enabled = true } };
            var labels = PeopleNames.Labels(s);
            using (var pick = new DarkCombo())
            {
                pick.Items.Add(new UiItem("", PeopleNames.Pick(labels, ""))); pick.Items.Add(new UiItem("mp7p", PeopleNames.Pick(labels, "mp7p")));
                pick.SelectedIndex = 1;
                Ok(pick.Items[1].ToString() == "Sam (2)", "MP07-P setup: Sam (2)");
                int changed = 0; pick.SelectedIndexChanged += delegate { changed++; };
                s.MainName = "";
                MainForm.RelabelPicker(pick, s);
                Ok(pick.Items[0].ToString() == PeopleNames.MainShown(s, true) && pick.Items[1].ToString() == "Sam", "MP07-P: after the rename the list shows '" + pick.Items[0] + "' and '" + pick.Items[1] + "'");
                Ok(pick.SelectedIndex == 1 && ((UiItem)pick.SelectedItem).Key == "mp7p", "MP07-P: the chosen person stays chosen");
            }
            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("RelabelPicker(personPick, S);"), "MP07-P: RelabelPeople refreshes the Dashboard's list");
        }

        // ------------------------------------------------------------------ four-fixes handoff: MP-02, MP-05, MP-08

        /// <summary>s, or s read as base64 (UTF-8 or UTF-16 text), contains the address (letter case ignored).</summary>
        static bool MpHasText(string s, string email)
        {
            if (string.IsNullOrEmpty(s)) return false;
            if (s.IndexOf(email, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            try
            {
                var b = Convert.FromBase64String(s);
                foreach (var enc in new System.Text.Encoding[] { System.Text.Encoding.UTF8, System.Text.Encoding.Unicode })
                    if (enc.GetString(b).IndexOf(email, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            catch { }
            return false;
        }

        /// <summary>Where a settings text shows the address: the raw text, or any string value once JSON escapes are undone
        /// and base64 is decoded (never by decrypting a protected value).</summary>
        static List<string> MpLeaks(string json, string email)
        {
            var found = new List<string>();
            if (json.IndexOf(email, StringComparison.OrdinalIgnoreCase) >= 0) found.Add("raw text");
            Action<object, string> walk = null;
            walk = (o, path) =>
            {
                var d = o as Dictionary<string, object>;
                if (d != null) { foreach (var kv in d) walk(kv.Value, path + "." + kv.Key); return; }
                var a = o as object[];
                if (a != null) { for (int i = 0; i < a.Length; i++) walk(a[i], path + "[" + i + "]"); return; }
                var s = o as string;
                if (s != null && MpHasText(s, email)) found.Add(path);
            };
            walk(Json.Parse(json), "");
            return found;
        }

        /// <summary>Files in the data folder written since t that show the address (as UTF-8 or UTF-16).</summary>
        static List<string> MpLeakFiles(DateTime since, string email)
        {
            var bad = new List<string>();
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(AppSettings.FilePath), "*", SearchOption.AllDirectories))
            {
                if (File.GetLastWriteTimeUtc(f) < since) continue;
                byte[] b; try { b = File.ReadAllBytes(f); } catch { continue; }
                if (System.Text.Encoding.UTF8.GetString(b).IndexOf(email, StringComparison.OrdinalIgnoreCase) >= 0
                    || System.Text.Encoding.Unicode.GetString(b).IndexOf(email, StringComparison.OrdinalIgnoreCase) >= 0) bad.Add(Path.GetFileName(f));
            }
            return bad;
        }

        /// <summary>Disk-backed main settings (the test data folder) following the synthetic parent account's kid1.</summary>
        static AppSettings MpDiskMain(bool med, string email)
        {
            try { File.Delete(AppSettings.FilePath); } catch { }
            var s = new AppSettings(); s.EnsureDefaults();
            s.MultiEnabled = true; s.MainHistoryId = "mp5main"; s.MainName = "Parent";
            MpAcct(med ? "medtrum" : "libre", "x", "x", "kid1", "", email).ApplyTo(s);
            s.People = new List<PersonConfig>();
            Ok(s.CommitSource(() => { }), "MP05 setup: settings written");
            return s;
        }

        /// <summary>The People page's save of a plan: what is saved goes through FinalizeChoice, then one atomic commit.</summary>
        static bool MpCommitPeople(AppSettings s, IEnumerable<PersonConfig> drafts)
        {
            var plan = drafts.Select(SourceIdentity.Clone).ToList();
            foreach (var c in plan) SourceIdentity.FinalizeChoice(c);
            return s.CommitSource(() => { s.People = plan; });
        }

        /// <summary>Four-fixes 1. Would fail if copying the main person's LibreLinkUp or Medtrum account into another person
        /// put the account's email address anywhere in the settings text, in any decoded string value, or in a file written
        /// meanwhile, through a copy, a save, a reload and a second save; or if the copy then stopped waiting for a patient
        /// or could not follow the chosen patient with the pretend account.</summary>
        static void Test_MP05_CopyMarkerDoesNotExposeAccount()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (bool med in new[] { false, true })
                {
                    string w = "MP05-L " + (med ? "medtrum" : "libre") + ": ";
                    string email = (med ? "Mp5Leak.Med+" : "Mp5Leak.Libre+") + Guid.NewGuid().ToString("N").Substring(0, 8) + "@Example.TEST";
                    var since = DateTime.UtcNow.AddSeconds(-2);
                    var s = MpDiskMain(med, email);
                    var pc = new PersonConfig { Id = "mp5leak", Name = "Kid", Enabled = false };
                    SourceIdentity.CopyMainAccount(pc, s);
                    Ok(SourceIdentity.NeedsPatient(pc), w + "setup: the copy waits for a patient");
                    var l = MpLeaks(Json.Ser(pc), email.ToUpperInvariant());
                    Ok(l.Count == 0, w + "the copied person's settings don't show the address (" + string.Join(", ", l) + ")");
                    Ok(MpCommitPeople(s, new[] { pc }), w + "saved turned off");
                    l = MpLeaks(File.ReadAllText(AppSettings.FilePath), email);
                    Ok(l.Count == 0, w + "settings.json doesn't show the address after the save (" + string.Join(", ", l) + ")");
                    var back = AppSettings.Load();
                    Ok(back.People.Count == 1 && SourceIdentity.NeedsPatient(back.People[0]), w + "reloaded: still waiting for a patient");
                    back.Save();
                    var again = AppSettings.Load();
                    l = MpLeaks(File.ReadAllText(AppSettings.FilePath), email);
                    Ok(l.Count == 0, w + "settings.json doesn't show the address after a second save (" + string.Join(", ", l) + ")");
                    Ok(SourceIdentity.NeedsPatient(again.People[0]), w + "second reload: still waiting");
                    var files = MpLeakFiles(since, email);
                    Ok(files.Count == 0, w + "no file written meanwhile shows the address (" + string.Join(", ", files) + ")");
                    Ok(SourceIdentity.Account(again.People[0]) == SourceIdentity.Account(SourceIdentity.MainOf(again)), w + "the copy still names the main person's account (decrypted in memory only)");

                    // turned on without a choice: nothing fetched; with a patient chosen and saved: that patient's readings
                    var src = new Mp5Src { Med = med }; src.Patients["kid1"] = "Kid 1"; src.Patients["kid2"] = "Kid 2";
                    var on = SourceIdentity.Clone(again.People[0]); on.Enabled = true;
                    PersonRunner pr; int news;
                    Ok(Mp5Poll(again, on, src, out pr, out news) == 0 && src.Calls == 0, w + "turned on without a choice: nothing fetched");
                    pr.Engine.Stop();
                    SourceIdentity.ChoosePatient(on, med, "kid2");
                    if (med) on.MedUnit = "mgdl";
                    Ok(MpCommitPeople(again, new[] { on }), w + "patient chosen and saved");
                    var done = AppSettings.Load();
                    Ok(!SourceIdentity.NeedsPatient(done.People[0]), w + "after the saved choice: no longer waiting");
                    Ok(Mp5Poll(done, done.People[0], src, out pr, out news) == 1 && news == 1 && src.LastPid == "kid2", w + "the chosen patient's readings come in with the pretend account");
                    pr.Engine.Stop();
                    l = MpLeaks(File.ReadAllText(AppSettings.FilePath), email);
                    Ok(l.Count == 0 && MpLeakFiles(since, email).Count == 0, w + "and still nothing shows the address");
                    l = MpLeaks(SettingsTransfer.ForExport(done), email);
                    Ok(l.Count == 0, w + "an exported settings file doesn't show it either");
                }
            }
            finally { H6Reset(); H6Gone("mp5leak", "mp5main"); try { File.Delete(AppSettings.FilePath); } catch { } }
        }

        /// <summary>A settings.json text as an earlier build wrote it: the person's "CopyNeedsPatient" holds marker (a JSON
        /// value) in plain text. Made from a dictionary, independently of the current writer.</summary>
        static string MpLegacyText(string baseText, object marker)
        {
            var raw = (Dictionary<string, object>)Json.Parse(baseText);
            var people = (object[])raw["People"];
            var p = (Dictionary<string, object>)people[0];
            p["CopyNeedsPatient"] = marker;
            raw["CopyNeedsPatient"] = "";
            return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(raw);
        }

        /// <summary>Release review L1. Would fail if the copy-marker migration paired the file's people with the loaded ones
        /// after empty entries were dropped: with a null entry before the copied person, the wait went to the next person or
        /// was lost (the copy would then bind the account's only patient, usually the main person's). Checks a null entry
        /// before, between and after the marked person, and that the right person waits.</summary>
        static void Test_MP05_CopyMarkerSurvivesEmptyPeopleEntries()
        {
            foreach (int at in new[] { 0, 1, 2 })
            {
                string w = "MP05-L1 null at " + at + ": ";
                var s = new AppSettings();
                s.MultiEnabled = true;
                s.People = new List<PersonConfig>
                {
                    new PersonConfig { Id = "l1a", Name = "Ann", Enabled = true, Source = "nightscout", NsUrl = "http://127.0.0.1:1/a" },
                    new PersonConfig { Id = "l1b", Name = "Bea", Enabled = false, Source = "libre" },
                };
                var raw = (Dictionary<string, object>)Json.Parse(Json.Ser(s));
                var people = new List<object>((object[])raw["People"]);
                ((Dictionary<string, object>)people[1])["CopyNeedsPatient"] = "l1.copied@example.test";
                people.Insert(at, null);
                raw["People"] = people.ToArray();
                string text = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(raw);
                bool save;
                var m = AppSettings.FromText(text, out save);
                var bea = m.People.FirstOrDefault(p => p.Id == "l1b"); var ann = m.People.FirstOrDefault(p => p.Id == "l1a");
                Ok(m.People.Count == 2 && bea != null && ann != null, w + "both people loaded, the empty entry dropped");
                Ok(bea != null && bea.CopyWaits, w + "the copied person (Bea) still waits for a patient");
                Ok(ann != null && !ann.CopyWaits, w + "the other person (Ann) does not wait");
                Ok(save, w + "the file is written again without the marker");
            }
        }

        /// <summary>Four-fixes 1. Would fail if a settings file from the earlier build, with the copied account's email in
        /// plain text, kept it after loading, lost the wait for a patient, changed anything else (sign-in, history ID, PhoneBox
        /// key), wrote again on every start, treated files without the marker differently, or, when the file could not be
        /// written or the marker could not be read, let the connection run or reported the file as cleaned.</summary>
        static void Test_MP05_LegacyCopyMarkerMigratesSafely()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (bool med in new[] { false, true })
                {
                    string w = "MP05-M " + (med ? "medtrum" : "libre") + ": ";
                    string email = "Mp5Old." + (med ? "med" : "libre") + Guid.NewGuid().ToString("N").Substring(0, 6) + "@example.test";
                    var s = MpDiskMain(med, email);
                    var kid = MpAcct(med ? "medtrum" : "libre", "mp5old", "Kid", "", "", email); kid.Enabled = false;
                    if (med) kid.MedUnit = MedtrumSource.Pending;
                    Ok(s.CommitSource(() => { s.People = new List<PersonConfig> { kid }; }), w + "setup written");
                    AppSettings.Load(); // PhoneBox keys given once, as on any start
                    string baseText = File.ReadAllText(AppSettings.FilePath);
                    var before = AppSettings.Load().People[0];

                    // files without the marker keep their meaning and are not written again
                    var t0 = File.GetLastWriteTimeUtc(AppSettings.FilePath);
                    var plain = AppSettings.Load();
                    Ok(!SourceIdentity.NeedsPatient(plain.People[0]) && File.ReadAllText(AppSettings.FilePath) == baseText,
                        w + "a file without the marker: no wait, nothing rewritten");

                    string legacy = MpLegacyText(baseText, (med ? "medtrum|eu|" : "libre|eu|") + email.ToLowerInvariant() + "|");
                    Ok(legacy.IndexOf(email, StringComparison.OrdinalIgnoreCase) >= 0, w + "setup: the old file shows the address");
                    File.WriteAllText(AppSettings.FilePath, legacy);
                    var m1 = AppSettings.Load();
                    string after1 = File.ReadAllText(AppSettings.FilePath);
                    var l = MpLeaks(after1, email);
                    Ok(l.Count == 0, w + "after loading, settings.json no longer shows the address (" + string.Join(", ", l) + ")");
                    var p1 = m1.People[0];
                    Ok(SourceIdentity.NeedsPatient(p1), w + "the copy still waits for a patient");
                    Ok(SourceIdentity.Key(p1) == SourceIdentity.Key(before) && p1.Id == before.Id && p1.PhoneKey == before.PhoneKey
                        && (med ? p1.MedUserEnc == before.MedUserEnc && p1.MedPassEnc == before.MedPassEnc && p1.MedUnit == before.MedUnit
                                : p1.LibreUserEnc == before.LibreUserEnc && p1.LibrePassEnc == before.LibrePassEnc),
                        w + "sign-in, history ID, PhoneBox key and unit unchanged");
                    Ok(m1.MainHistoryId == "mp5main" && SourceIdentity.Key(SourceIdentity.MainOf(m1)) == SourceIdentity.Key(SourceIdentity.MainOf(s)), w + "the main person unchanged");
                    var m2 = AppSettings.Load(); var m3 = AppSettings.Load();
                    Ok(File.ReadAllText(AppSettings.FilePath) == after1 && SourceIdentity.NeedsPatient(m2.People[0]) && SourceIdentity.NeedsPatient(m3.People[0]),
                        w + "loading twice more: the same file, still waiting (nothing migrated again)");

                    // the file can't be written: nothing reported as cleaned, the original file kept, the copy still blocked
                    File.WriteAllText(AppSettings.FilePath, legacy);
                    long logAt = File.Exists(Log.LogFile) ? new FileInfo(Log.LogFile).Length : 0;
                    AppSettings locked;
                    using (new FileStream(AppSettings.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                        locked = AppSettings.Load();
                    Ok(File.ReadAllText(AppSettings.FilePath) == legacy, w + "write failed: the original file is still there, unchanged");
                    Ok(locked.People.Count == 1 && SourceIdentity.NeedsPatient(locked.People[0]), w + "write failed: the copy still waits (not unlocked)");
                    string log = "";
                    try { using (var fs = new FileStream(Log.LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { fs.Seek(logAt, SeekOrigin.Begin); log = new StreamReader(fs).ReadToEnd(); } } catch { }
                    Ok(log.Contains("Copy marker") && !log.Contains("Copy marker migrated"), w + "write failed: the log says so, not that the file was cleaned");
                    Ok(log.IndexOf(email, StringComparison.OrdinalIgnoreCase) < 0, w + "the log never shows the address");
                    var unlocked = AppSettings.Load();
                    Ok(MpLeaks(File.ReadAllText(AppSettings.FilePath), email).Count == 0 && SourceIdentity.NeedsPatient(unlocked.People[0]), w + "next start: migrated, still waiting");

                    // a marker that can't be read safely: the connection stays blocked, and choosing the patient recovers it
                    foreach (object odd in new object[] { "garbage", 12345, new Dictionary<string, object> { { "a", "b" } }, "nightscout|https://x|" })
                    {
                        File.WriteAllText(AppSettings.FilePath, MpLegacyText(baseText, odd));
                        var u = AppSettings.Load();
                        string ow = w + "unreadable marker " + Json.Ser(odd) + ": ";
                        Ok(u.People.Count == 1, ow + "the settings still load (the person is there)");
                        if (u.People.Count != 1) continue;
                        Ok(SourceIdentity.NeedsPatient(u.People[0]), ow + "still blocked");
                        var src = new Mp5Src { Med = med }; src.Patients["kid1"] = "Kid 1"; src.Patients["kid2"] = "Kid 2";
                        var on = SourceIdentity.Clone(u.People[0]); on.Enabled = true; if (med) on.MedUnit = "mgdl";
                        PersonRunner pr; int news;
                        Ok(Mp5Poll(u, on, src, out pr, out news) == 0 && src.Calls == 0 && pr.Engine.LastError.Length > 0, ow + "turned on: nothing fetched, and it says what to do");
                        pr.Engine.Stop();
                        SourceIdentity.ChoosePatient(on, med, "kid2");
                        Ok(MpCommitPeople(u, new[] { on }), ow + "recovery: the patient chosen and saved");
                        var r = AppSettings.Load();
                        Ok(!SourceIdentity.NeedsPatient(r.People[0]) && Mp5Poll(r, r.People[0], src, out pr, out news) == 1 && src.LastPid == "kid2", ow + "then only the chosen patient is followed");
                        pr.Engine.Stop();
                    }
                }
            }
            finally { H6Reset(); H6Gone("mp5old", "mp5main"); try { File.Delete(AppSettings.FilePath); } catch { } }
        }

        /// <summary>A re-copy of the main person's account into Anna's (as the People page does), saved through the roster.</summary>
        static List<PersonConfig> MpRecopyPlan(MpRoster f, string id)
        {
            var plan = f.Plan();
            SourceIdentity.CopyMainAccount(plan.First(p => p.Id == id), f.S);
            foreach (var c in plan) SourceIdentity.FinalizeChoice(c);
            return plan;
        }

        /// <summary>Four-fixes 2. Would fail if Anna's alarm in progress (her account and server unchanged, no patient chosen,
        /// bound automatically before) moved to her re-copied connection, which now waits for a patient and polls nothing:
        /// her entry, overlay marker or window stayed, or Ben's alarm was ended, restarted, sounded or sent again.</summary>
        static void Test_MP02_RecopyClearsOnlyUnresolvedAlarm()
        {
            int sends = 0;
            try
            {
                Gl.Clock = () => H6Now;
                PhoneBox.SendHook = (p, j) => sends++;
                foreach (var src in new[] { "libre", "medtrum" })
                    foreach (var mode in new[] { "visual", "both" })
                        foreach (bool benFirst in new[] { false, true })
                            foreach (bool alone in new[] { false, true })
                            {
                                if (alone && benFirst) continue;
                                string w = "MP02-C " + src + "/" + mode + (alone ? "/Anna alone" : benFirst ? "/Ben first" : "/Anna first") + ": ";
                                var f = new MpRoster(mode, src);
                                try
                                {
                                    if (benFirst) f.Reading("mp2ben", 60);
                                    f.Reading("mp2anna", 280);
                                    if (!alone && !benFirst) f.Reading("mp2ben", 60);
                                    var annaRunner = f.Of("mp2anna");
                                    Ok(f.Entry("mp2anna") != null && (alone || f.Entry("mp2ben") != null), w + "setup: alarms in progress");
                                    var benEntry = f.Entry("mp2ben"); var benRunner = f.Of("mp2ben");
                                    int made = f.Made, fires = f.Fires, sounds = f.Sounds, balloons = f.Balloons; sends = 0;
                                    var plan = MpRecopyPlan(f, "mp2anna");
                                    Ok(f.Save(plan), w + "re-copy saved");
                                    var anna = f.Of("mp2anna");
                                    Ok(anna != null && !ReferenceEquals(anna, annaRunner) && SourceIdentity.NeedsPatient(anna.P), w + "Anna's connection was replaced and waits for a patient");
                                    Ok(f.Entry("mp2anna") == null, w + "Anna has no alarm entry any more");
                                    Ok(anna.Alarms.Active.Count == 0, w + "her new connection carries no condition (" + string.Join(",", anna.Alarms.Active) + ")");
                                    Ok(!f.FxOwners.Contains("mp2anna"), w + "the overlay doesn't mark Anna");
                                    Ok(!f.Shown.Contains("|Anna|"), w + "no window for Anna (" + f.Shown + ")");
                                    Ok(f.Made == made + 1 && f.Fires == fires && f.Sounds == sounds && f.Balloons == balloons && sends == 0,
                                        w + "nothing restarted but Anna, nothing fired, sounded, notified or sent");
                                    if (alone)
                                        Ok(f.C.Pending.Count == 0 && f.C.PopupForm == null && f.C.WindowForm == null && !f.Flash, w + "nothing is shown any more");
                                    else
                                    {
                                        Ok(ReferenceEquals(f.Entry("mp2ben"), benEntry) && ReferenceEquals(f.Of("mp2ben"), benRunner), w + "Ben's alarm and connection are the same ones");
                                        Ok(f.Shown.Contains("|Ben|"), w + "Ben's alarm is what is shown (" + f.Shown + ")");
                                    }
                                }
                                finally { f.Done(); }
                            }
            }
            finally { Mp2Cleanup(); }
        }

        /// <summary>Four-fixes 2. Would fail if a re-copy that could not be written lost Anna's working connection or her alarm,
        /// if after a successful retry anything from her retired connections (an alarm check, a reading, a late window close)
        /// changed a current alarm, if choosing her patient later brought the old alarm back, if her new patient's first
        /// reading could not alarm, or if the global snooze was lost.</summary>
        static void Test_MP02_RecopyRollbackAndLateCallbacks()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (var src in new[] { "libre", "medtrum" })
                    foreach (var mode in new[] { "visual", "both" })
                    {
                        string w = "MP02-K " + src + "/" + mode + ": ";
                        bool med = src == "medtrum";
                        var f = new MpRoster(mode, src);
                        try
                        {
                            f.Reading("mp2anna", 280);
                            var firstForm = f.C.PopupForm ?? f.C.WindowForm; // Anna's window
                            Ok(firstForm != null && firstForm.Text.Contains("|Anna|"), w + "setup: Anna's window (" + (firstForm == null ? "-" : firstForm.Text) + ")");
                            f.Reading("mp2ben", 60);
                            var e = f.Entry("mp2anna"); var benE = f.Entry("mp2ben"); var first = f.Of("mp2anna");

                            AppSettings.ForceSaveFailure = true;
                            Ok(!f.Save(MpRecopyPlan(f, "mp2anna")), w + "the re-copy can't be written");
                            AppSettings.ForceSaveFailure = false;
                            var back = f.Of("mp2anna");
                            Ok(back != null && !SourceIdentity.NeedsPatient(back.P) && !SourceIdentity.NeedsPatient(f.S.People.First(p => p.Id == "mp2anna")),
                                w + "failed: Anna follows her patient as before (no wait in memory or settings)");
                            Ok(ReferenceEquals(f.Entry("mp2anna"), e) && ReferenceEquals(e.Mgr, back.Alarms) && ReferenceEquals(f.Entry("mp2ben"), benE),
                                w + "failed: her alarm in progress continues with her working connection; Ben's too");

                            int fires = f.Fires, sounds = f.Sounds;
                            Ok(f.Save(MpRecopyPlan(f, "mp2anna")), w + "retried: saved");
                            var waiting = f.Of("mp2anna");
                            Ok(f.Entry("mp2anna") == null && waiting.Alarms.Active.Count == 0, w + "retried: Anna's old alarm is gone");
                            Ok(ReferenceEquals(f.Entry("mp2ben"), benE) && f.Fires == fires && f.Sounds == sounds, w + "Ben's alarm is the same one, nothing sounded again");

                            // late callbacks of both retired connections
                            foreach (var old in new[] { first, back })
                            {
                                var r = MpR(300);
                                old.Alarms.Check(r);
                                Ok(!f.R.Accepts(old, r) && f.Entry("mp2anna") == null && f.Fires == fires, w + "a retired connection's reading or alarm check changes nothing");
                            }
                            if (firstForm != null && !firstForm.IsDisposed) firstForm.Close();
                            Ok(ReferenceEquals(f.Entry("mp2ben"), benE) && f.Entry("mp2anna") == null, w + "a late close of Anna's old window changes nothing");

                            // the global snooze (every alarm, MainForm.Snooze; it ends the alarms in progress by design)
                            long snooze = H6Now + 20 * 60000L;
                            f.Main.SnoozeUntil = snooze; foreach (var pr in f.R.List) pr.Alarms.SnoozeUntil = snooze;
                            f.C.Reconcile(true);

                            // her patient chosen later: no old alarm comes back; her new patient's own reading alarms normally
                            var plan = f.Plan();
                            var a = plan.First(p => p.Id == "mp2anna");
                            SourceIdentity.ChoosePatient(a, med, "kid2"); if (med) a.MedUnit = "mgdl";
                            foreach (var c in plan) SourceIdentity.FinalizeChoice(c);
                            Ok(f.Save(plan), w + "patient chosen and saved");
                            var chosen = f.Of("mp2anna");
                            Ok(!SourceIdentity.NeedsPatient(chosen.P) && f.Entry("mp2anna") == null && chosen.Alarms.Active.Count == 0, w + "chosen: no old alarm comes back");
                            Ok(chosen.Alarms.SnoozeUntil == snooze && f.Of("mp2ben").Alarms.SnoozeUntil == snooze && f.Main.SnoozeUntil == snooze, w + "chosen: the global snooze stays, her new connection included");
                            foreach (var x in new[] { f.Main }.Concat(f.R.List.Select(p => p.Alarms))) x.SnoozeUntil = 0;
                            f.Reading("mp2anna", 280);
                            var fresh = f.Entry("mp2anna");
                            Ok(fresh != null && fresh != e && ReferenceEquals(fresh.Mgr, chosen.Alarms) && f.Fires == fires + 1, w + "her new patient's first high alarms once (" + (f.Fires - fires) + ")");
                        }
                        finally { f.Done(); AppSettings.ForceSaveFailure = false; }
                    }
            }
            finally { Mp2Cleanup(); }
        }

        /// <summary>Four-fixes 3. Would fail if, after copying the main person's account, choosing a patient and then going
        /// back to Automatic before saving, the copy no longer waited: after a save turned off, a restart, the main person's
        /// account changed (so the duplicate check can't stop it) and the copy turned on, it bound or fetched a patient,
        /// stored a reading, alarmed or sent anything.</summary>
        static void Test_MP05_ExplicitThenAutomaticStillWaits()
        {
            int sends = 0;
            try
            {
                Gl.Clock = () => H6Now;
                PhoneBox.SendHook = (p, j) => sends++;
                foreach (bool med in new[] { false, true })
                    foreach (int n in new[] { 0, 1, 3 })
                    {
                        string w = "MP05-A " + (med ? "medtrum" : "libre") + "/" + n + " patients: ";
                        var main = Mp5Main(med);
                        var pc = new PersonConfig { Id = "mp5auto", Name = "Kid", Enabled = false };
                        SourceIdentity.CopyMainAccount(pc, main);
                        SourceIdentity.ChoosePatient(pc, med, "kid2");
                        SourceIdentity.ChoosePatient(pc, med, "");
                        Ok(SourceIdentity.NeedsPatient(pc), w + "back to Automatic: the copy waits again");
                        var plan = SourceIdentity.Clone(pc); SourceIdentity.FinalizeChoice(plan);
                        main.People = new List<PersonConfig> { plan };
                        bool resave;
                        var back = AppSettings.FromText(Json.Ser(main), out resave);
                        Ok(SourceIdentity.NeedsPatient(back.People[0]), w + "saved turned off and reloaded: still waiting");
                        if (med) back.MedUserEnc = Crypto.Protect("other@example.test"); else back.LibreUserEnc = Crypto.Protect("other@example.test");
                        var on = SourceIdentity.Clone(back.People[0]); on.Enabled = true;
                        back.People = new List<PersonConfig> { on };
                        string sig;
                        Ok(Pages.FindDuplicate(back, out sig) == null, w + "setup: with the main person's account changed, no duplicate is reported");
                        var saved = SourceIdentity.Clone(on); SourceIdentity.FinalizeChoice(saved);
                        Ok(SourceIdentity.NeedsPatient(saved), w + "turned on and saved: still waiting");
                        var src = new Mp5Src { Med = med };
                        for (int i = 0; i < n; i++) src.Patients["kid" + (i + 1)] = "Kid " + (i + 1);
                        PersonRunner pr; int news; int fired = 0; sends = 0;
                        H6Gone(saved.Id);
                        pr = new PersonRunner(back, saved);
                        pr.Engine.SourceFactory = () => src;
                        pr.Alarms.Fired += (t, r) => fired++;
                        news = 0; pr.Engine.NewValue += r => { news++; pr.Alarms.Check(r); };
                        pr.Engine.Poll(); pr.Engine.Poll();
                        Ok(src.Calls == 0 && news == 0 && pr.Engine.Store.CountBefore(long.MaxValue) == 0, w + "nothing fetched, shown or stored (" + src.Calls + " fetches)");
                        Ok(string.IsNullOrEmpty(med ? pr.Ps.MedBoundEnc : pr.Ps.LibreBoundEnc) && fired == 0 && sends == 0, w + "no patient bound, no alarm, nothing sent");
                        pr.Engine.Stop();
                    }
            }
            finally { H6Reset(); H6Gone("mp5auto", "mp5main"); }
        }

        /// <summary>Four-fixes 3. Would fail if a patient choice ended the copy's wait before it was saved: a cancelled save, a
        /// failed write and a retry, a choice made for another account or server; or if a choice saved successfully didn't
        /// survive a restart, followed another patient, or replaced a patient that disappeared; or if an ordinary one-patient
        /// setup no longer bound its patient.</summary>
        static void Test_MP05_ChoiceFinalizesOnlyOnSuccessfulSave()
        {
            try
            {
                Gl.Clock = () => H6Now;
                foreach (bool med in new[] { false, true })
                {
                    string w = "MP05-F " + (med ? "medtrum" : "libre") + ": ";
                    var s = MpDiskMain(med, "parent@example.test");
                    var draft = new PersonConfig { Id = "mp5fin", Name = "Kid" };
                    SourceIdentity.CopyMainAccount(draft, s);
                    if (med) draft.MedUnit = "mgdl";

                    // cancelled: the page made its copy to save, then the user cancelled (nothing committed)
                    SourceIdentity.ChoosePatient(draft, med, "kid2");
                    var cancelled = SourceIdentity.Clone(draft); SourceIdentity.FinalizeChoice(cancelled);
                    SourceIdentity.ChoosePatient(draft, med, "");
                    Ok(SourceIdentity.NeedsPatient(draft), w + "cancelled save, back to Automatic: waits");

                    // the write fails
                    SourceIdentity.ChoosePatient(draft, med, "kid2");
                    AppSettings.ForceSaveFailure = true;
                    Ok(!MpCommitPeople(s, new[] { draft }), w + "the write fails");
                    AppSettings.ForceSaveFailure = false;
                    Ok(s.People.Count == 0 && AppSettings.Load().People.Count == 0, w + "failed: nothing saved");
                    SourceIdentity.ChoosePatient(draft, med, "");
                    Ok(SourceIdentity.NeedsPatient(draft), w + "failed, back to Automatic: waits");

                    // a choice made while another server was set, then the server set back: no choice for this account
                    if (med) draft.MedTld = "com"; else draft.LibreTld = "us";
                    SourceIdentity.ChoosePatient(draft, med, "kid2");
                    if (med) draft.MedTld = "eu"; else draft.LibreTld = "eu";
                    Ok(SourceIdentity.NeedsPatient(draft), w + "a choice made for another server doesn't count for this one");
                    var other = SourceIdentity.Clone(draft); SourceIdentity.FinalizeChoice(other);
                    Ok(SourceIdentity.NeedsPatient(other), w + "and it isn't saved as a choice");

                    // retry: the choice for this account saved successfully, kept after a restart, only that patient followed
                    SourceIdentity.ChoosePatient(draft, med, "kid2");
                    Ok(!SourceIdentity.NeedsPatient(draft), w + "a choice for this account meets the requirement");
                    Ok(MpCommitPeople(s, new[] { draft }), w + "retry: saved");
                    var r1 = AppSettings.Load();
                    var kid = r1.People[0];
                    Ok(!SourceIdentity.NeedsPatient(kid) && (med ? kid.MedPatientId : kid.LibrePatientId) == "kid2", w + "restart: the choice is kept");
                    var src = new Mp5Src { Med = med }; src.Patients["kid1"] = "Kid 1"; src.Patients["kid2"] = "Kid 2"; src.Patients["kid3"] = "Kid 3";
                    PersonRunner pr; int news;
                    Ok(Mp5Poll(r1, kid, src, out pr, out news) == 1 && news == 1 && src.LastPid == "kid2", w + "only kid2 is followed");
                    pr.Engine.Stop();
                    src.Patients.Remove("kid2"); src.LastPid = null;
                    Ok(Mp5Poll(r1, kid, src, out pr, out news) == 0 && news == 0 && src.LastPid == null, w + "kid2 gone: no one else instead");
                    pr.Engine.Stop();
                    string sig;
                    Ok(Pages.FindDuplicate(r1, out sig) == null, w + "kid2 and the main person's kid1 are not duplicates");

                    // the Medtrum check may read the chosen patient before the save, but ingestion waits for the save
                    if (!med) continue;
                    var check = new PersonConfig { Id = "mp5chk", Name = "Chk" };
                    SourceIdentity.CopyMainAccount(check, s);
                    SourceIdentity.ChoosePatient(check, med, "kid3");
                    var t = new AppSettings(); check.ApplyTo(t); t.SaveHook = () => { };
                    var src3 = new Mp5Src { Med = med }; src3.Patients["kid1"] = "Kid 1"; src3.Patients["kid3"] = "Kid 3";
                    Ok(MedtrumSource.CheckPatient(t.MedPatientId, t, src3.Patients) == "kid3", w + "the unit check reads the chosen patient");
                    var pend = new AppSettings(); check.ApplyTo(pend); pend.SaveHook = () => { };
                    var eng = new PersonRunner(s, check); eng.Engine.SourceFactory = () => src3; H6Gone(check.Id);
                    eng.Engine.Poll(); eng.Engine.Poll();
                    Ok(src3.Calls == 0 && eng.Engine.Store.CountBefore(long.MaxValue) == 0, w + "but before the save nothing is taken in for it");
                    eng.Engine.Stop();
                    var t2 = new AppSettings(); var auto = new PersonConfig(); SourceIdentity.CopyMainAccount(auto, s); auto.ApplyTo(t2);
                    var one = new Dictionary<string, string> { { "kid1", "Kid 1" } };
                    Ok(MedtrumSource.CheckPatient(t2.MedPatientId, t2, one) == null, w + "the unit check of a copy without a choice never reads the account's only patient");
                    Ok(MedtrumSource.CheckPatient("gone", t2, one) == null, w + "the unit check never reads another patient for one that disappeared");
                }
                // an ordinary new setup (not a copy) with one patient still binds it and reads
                var main = Mp5Main(false);
                var own = new PersonConfig { Id = "mp5own2", Name = "Own", Source = "libre", LibreUserEnc = Crypto.Protect("own@example.test"), LibreTld = "eu" };
                var so = new Mp5Src(); so.Patients["only"] = "Only";
                PersonRunner p2; int n2;
                Ok(Mp5Poll(main, own, so, out p2, out n2) == 1 && n2 == 1 && so.LastPid == "only", "MP05-F: an ordinary one-patient setup still binds and reads");
                p2.Engine.Stop();
                var single = new AppSettings(); single.MedUserEnc = Crypto.Protect("own@example.test");
                Ok(MedtrumSource.CheckPatient("", single, new Dictionary<string, string> { { "only", "Only" } }) == "only", "MP05-F: an ordinary Medtrum check reads the account's only patient");
                string pg = File.ReadAllText(@"src\Pages.cs");
                Ok(pg.Contains("if (acct() != searched) return;"), "MP05-F: search results for an account changed meanwhile are not offered");
            }
            finally { H6Reset(); H6Gone("mp5fin", "mp5chk", "mp5own2", "mp5main"); try { File.Delete(AppSettings.FilePath); } catch { } }
        }

        static readonly string[][] Mp8Sets =
        {
            new[] { "Alexandra Marie Robinson", "Alexandra Jane Robinson" },
            new[] { "Christopher Robinson", "Christopher Robertson", "Main person" },
            new[] { "Maximilian Alexander Fitzgerald-Smythe of Somewhere", "Maximilian Alexandra Fitzgerald-Smythe of Somewhere", "Maximilian Alexander Fitzgerald-Smythe of Elsewhere" },
            new[] { "Sam", "Sam", "sam", "SAM" },
            new[] { "", " ", "Ben", "" },
            new[] { "1", "2", "#1", "Person 2", "Person 2 (2)", "12", "#2" },
            new[] { "Zoë Ångström", "Zoë Ångströn", "李小龍", "李小明", "\U0001F600 Emoji Kid", "\U0001F600 Emoji Kim" },
            new[] { "Anna", "Ben" },
        };

        static int Mp8Width(Graphics g, string s, Font f)
        {
            return TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        }

        /// <summary>Four-fixes 4. Would fail if any label shown in the sidebar (folded or open, 100 to 200 %) were wider than
        /// its place, blank, the same as another person's (letter case ignored), the same as another person's full label or
        /// short form, or cut through a character; for names that differ only in the middle, share long beginnings and
        /// endings, are the same, blank, numbers or not Latin; or if fitting long names took long.</summary>
        static void Test_MP08_LongMiddleDifferenceAlwaysFits()
        {
            float keep = OverlayForm.Dpi;
            try
            {
                foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
                {
                    OverlayForm.Dpi = dpi;
                    using (var font = new Font("Segoe UI", 8.5f * dpi))
                    using (var bmp = new Bitmap(10, 10))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        Rectangle cap, val, arr;
                        SideCard.FoldedLayout(new RectangleF(Theme.S(8), Theme.S(4), Theme.S(68) - Theme.S(16), Theme.S(80)), true, out cap, out val, out arr);
                        var open = SideCard.OpenCaptionRect(Theme.S(18), Theme.S(240) - Theme.S(36));
                        foreach (int width in new[] { cap.Width, open.Width })
                            foreach (var set in Mp8Sets)
                            {
                                string w = "MP08-F " + dpi + "x/" + width + "px [" + string.Join(" | ", set) + "]: ";
                                var shown = SideCard.FitAll(g, set, font, width);
                                Ok(shown.Count == set.Length, w + "one label per person");
                                Ok(shown.Select(x => (x ?? "").ToUpperInvariant()).Distinct().Count() == set.Length, w + "all different (" + string.Join(" | ", shown) + ")");
                                for (int i = 0; i < set.Length; i++)
                                {
                                    string x = shown[i] ?? "";
                                    Ok(x.Trim().Length > 0, w + "label " + i + " is not blank ('" + x + "')");
                                    int px = Mp8Width(g, x, font);
                                    Ok(px <= width, w + "'" + x + "' fits (" + px + " of " + width + " px)");
                                    bool pairs = true;
                                    for (int k = 0; k < x.Length; k++)
                                        if (char.IsHighSurrogate(x[k])) { if (k + 1 >= x.Length || !char.IsLowSurrogate(x[k + 1])) pairs = false; else k++; }
                                        else if (char.IsLowSurrogate(x[k])) pairs = false;
                                    Ok(pairs, w + "'" + x + "' cuts no character in two");
                                    for (int j = 0; j < set.Length; j++)
                                        if (j != i && !string.Equals(set[j], set[i], StringComparison.OrdinalIgnoreCase))
                                            Ok(!string.Equals(x, set[j], StringComparison.OrdinalIgnoreCase) && !Mp8Forms(set[j]).Any(o => string.Equals(o, x, StringComparison.OrdinalIgnoreCase)),
                                                w + "'" + x + "' is not another person's label or short form ('" + set[j] + "')");
                                }
                                // the single-label call the window makes gives the same as the group
                                for (int i = 0; i < set.Length; i++)
                                    if (set.Count(y => y == set[i]) == 1)
                                        Ok(SideCard.Fit(g, set[i], set, font, width) == shown[i], w + "Fit and FitAll agree for '" + set[i] + "'");
                            }
                        // long names: fitting stays quick (it runs on every paint)
                        var longs = new[] { new string('A', 90) + " Robinson", new string('A', 90) + " Robertson", new string('A', 90) + " Richardson" };
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        for (int k = 0; k < 30; k++) SideCard.FitAll(g, longs, font, cap.Width);
                        Ok(sw.ElapsedMilliseconds < 1500, "MP08-F " + dpi + "x: 30 fits of three long names took " + sw.ElapsedMilliseconds + " ms");
                    }
                }
            }
            finally { OverlayForm.Dpi = keep; }
        }

        /// <summary>The dark pixels of a bitmap region (text drawn black on white).</summary>
        static List<Point> Mp8Ink(Bitmap b)
        {
            var l = new List<Point>();
            for (int x = 0; x < b.Width; x++) for (int y = 0; y < b.Height; y++) if (b.GetPixel(x, y).R < 160) l.Add(new Point(x, y));
            return l;
        }

        static Rectangle Mp8Box(List<Point> ink)
        {
            if (ink.Count == 0) return Rectangle.Empty;
            int x0 = ink.Min(p => p.X), y0 = ink.Min(p => p.Y);
            return Rectangle.FromLTRB(x0, y0, ink.Max(p => p.X) + 1, ink.Max(p => p.Y) + 1);
        }

        /// <summary>Four-fixes 4. Would fail if, drawn by the window's own sidebar code at 100 to 200 % with the real card
        /// geometry, any person's label were clipped, drawn outside its place, over the number or arrow, or looked the same
        /// as another's; or if, through choosing another person, renaming and turning off the one shown, the label, tooltip,
        /// accessible name and value didn't name the same person (the main person when the one chosen isn't running).</summary>
        static void Test_MP08_RenderedLabelsRemainDistinct()
        {
            float keep = OverlayForm.Dpi;
            try
            {
                foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
                {
                    OverlayForm.Dpi = dpi;
                    using (var small = new Font("Segoe UI", 8.5f * dpi))
                    using (var big = new Font("Segoe UI Semibold", 12f * dpi))
                        foreach (var set in Mp8Sets.Where(x => x.Distinct(StringComparer.OrdinalIgnoreCase).Count() == x.Length && x.All(y => y.Trim() != "")))
                        {
                            int side = Theme.S(68);
                            var rc = new RectangleF(Theme.S(8), Theme.S(4), side - Theme.S(16), Theme.S(80));
                            Rectangle cap, val, arr;
                            SideCard.FoldedLayout(rc, true, out cap, out val, out arr);
                            var looks = new List<string>();
                            foreach (var label in set)
                            {
                                string w = "MP08-R folded " + dpi + "x '" + label + "': ";
                                using (var b = new Bitmap(side, Theme.S(90)))
                                using (var g = Graphics.FromImage(b))
                                {
                                    g.Clear(Color.White);
                                    SideCard.DrawFolded(g, rc, label, set, "", null, small, big, Color.Black, Color.White);
                                    var ink = Mp8Ink(b); var box = Mp8Box(ink);
                                    Ok(ink.Count > 0 && cap.Contains(box), w + "drawn inside its place (" + box + " in " + cap + ")");
                                    string shown = SideCard.Fit(g, label, set, small, cap.Width);
                                    using (var full = new Bitmap(side * 4, Theme.S(90)))
                                    using (var fg = Graphics.FromImage(full))
                                    {
                                        fg.Clear(Color.White);
                                        TextRenderer.DrawText(fg, shown, small, new Rectangle(cap.X, cap.Y, cap.Width, cap.Height), Color.Black,
                                            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);
                                        Ok(Mp8Ink(full).Count == ink.Count, w + "not clipped ('" + shown + "')");
                                    }
                                    looks.Add(string.Join(";", ink.Select(p => p.X + "," + p.Y)));
                                    g.Clear(Color.White);
                                    SideCard.DrawFolded(g, rc, null, set, "400", Gl.ArrowChar(2f), small, big, Color.White, Color.Black);
                                    var nb = Mp8Box(Mp8Ink(b));
                                    Ok(!nb.IntersectsWith(box), w + "the number and arrow (" + nb + ") stay clear of the label (" + box + ")");
                                }
                            }
                            Ok(looks.Distinct().Count() == set.Length, "MP08-R folded " + dpi + "x [" + string.Join(" | ", set) + "]: every label looks different");

                            // open sidebar: the caption in the card's top right corner, the value on the left
                            int sw = Theme.S(240);
                            float x0 = Theme.S(18);
                            var lr = SideCard.OpenCaptionRect(x0, sw - Theme.S(36));
                            var olooks = new List<string>();
                            using (var vf = new Font("Segoe UI Semibold", 22f * dpi))
                                foreach (var label in set)
                                {
                                    string w = "MP08-R open " + dpi + "x '" + label + "': ";
                                    using (var b = new Bitmap(sw, Theme.S(90)))
                                    using (var g = Graphics.FromImage(b))
                                    {
                                        g.Clear(Color.White);
                                        SideCard.DrawOpenCaption(g, lr, label, set, small, Color.Black);
                                        var ink = Mp8Ink(b); var box = Mp8Box(ink);
                                        Ok(ink.Count > 0 && lr.Contains(box), w + "drawn inside its place (" + box + " in " + lr + ")");
                                        olooks.Add(string.Join(";", ink.Select(p => p.X + "," + p.Y)));
                                        var vsz = TextRenderer.MeasureText(g, "400 " + Gl.ArrowChar(2f), vf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                                        var vr = new Rectangle((int)(x0 + Theme.S(14)), Theme.S(12), vsz.Width, vsz.Height);
                                        Ok(!vr.IntersectsWith(box), w + "the value (" + vr + ") stays clear of the label (" + box + ")");
                                    }
                                }
                            Ok(olooks.Distinct().Count() == set.Length, "MP08-R open " + dpi + "x [" + string.Join(" | ", set) + "]: every label looks different");
                        }
                }
            }
            finally { OverlayForm.Dpi = keep; }

            // the label, tooltip, accessible name and value name the same person through choosing, renaming and turning off
            var s = new AppSettings { SaveHook = () => { } }; s.EnsureDefaults(); s.MultiEnabled = true; s.MainName = "Alexandra Marie Robinson";
            s.People = new List<PersonConfig>
            {
                new PersonConfig { Id = "mp8a", Name = "Alexandra Jane Robinson", Source = "demo", Enabled = true },
                new PersonConfig { Id = "mp8b", Name = "Ben", Source = "demo", Enabled = true },
            };
            var readings = new Dictionary<string, Reading> { { "", MpR(110) }, { "mp8a", MpR(280) }, { "mp8b", MpR(60) } };
            Action<string, string, int> check = (step, expect, mg) =>
            {
                var running = s.People.Where(p => p.Enabled).Select(p => p.Id).ToList();
                List<string> labels;
                string cap = MainForm.SideCaptionOf(s, running, out labels);
                string id = MainForm.ViewId(s.DashPerson, running, s.MultiEnabled);
                var r = readings[id];
                string tip = MainForm.SideTipText(cap, r, false);
                Ok(cap == expect && labels.Contains(cap), "MP08-R " + step + ": the card names '" + cap + "'");
                Ok(r.Mgdl == mg && tip == expect + ": " + mg + " mg/dL " + Gl.ArrowChar(r.Rate), "MP08-R " + step + ": tooltip and accessible name '" + tip + "'");
                using (var b = new Bitmap(100, 100)) using (var g = Graphics.FromImage(b)) using (var sf = new Font("Segoe UI", 8.5f))
                    Ok(SideCard.FitAll(g, labels, sf, 46)[labels.IndexOf(cap)] == SideCard.Fit(g, cap, labels, sf, 46),
                        "MP08-R " + step + ": the card draws the label of that very person");
            };
            s.DashPerson = "mp8a"; check("Alexandra Jane chosen", "Alexandra Jane Robinson", 280);
            s.DashPerson = "mp8b"; check("Ben chosen", "Ben", 60);
            s.DashPerson = "mp8a"; s.People[0].Name = "Alexandra Jane Robinson-Smith"; check("renamed", "Alexandra Jane Robinson-Smith", 280);
            s.People[0].Enabled = false; check("turned off: back to the main person", "Alexandra Marie Robinson", 110);
            s.MultiEnabled = false; List<string> none;
            Ok(MainForm.SideCaptionOf(s, new List<string>(), out none) == null, "MP08-R several people off: no label");
            string mf = File.ReadAllText(@"src\MainForm.cs");
            Ok(mf.Contains("SideCard.DrawFolded(g, rc, SideCaption, SideLabels(),") && mf.Contains("string t = SideTipText(SideCaption, ViewEngine.Store.Current, S.UseMmol);"),
                "MP08-R: the window draws and describes the card from the same caption");
        }

        /// <summary>Four-fixes 4, found in the Windows smoke check. Would fail if the short forms were not made of the label's own
        /// characters (they were "System.String[]02…": every short form was too wide, so the sidebar fell back to initials or
        /// "#3" even where "Ch…nson" fits), or if the sidebar skipped a readable short form that fits and tells the people apart.</summary>
        static void Test_MP08_ShortFormsAreReadable()
        {
            var forms = SideCard.Candidates("Alexandra").ToList();
            Ok(forms.Count > 0 && forms[0] == "Al…", "MP08-S: the first short form of 'Alexandra' is 'Al…' (" + (forms.Count > 0 ? forms[0] : "none") + ")");
            Ok(forms.Contains("Al…ra"), "MP08-S: 'Alexandra' can be shown as 'Al…ra'");
            Ok(forms.All(x => x.IndexOf("System.", StringComparison.Ordinal) < 0), "MP08-S: no short form contains a type name");
            Ok(SideCard.Candidates("Ben (2)").Contains("B… (2)") || SideCard.Candidates("Ben (2)").Contains("B…(2)") || SideCard.Candidates("Ben (2)").Any(x => x.StartsWith("B") && x.EndsWith("2")),
                "MP08-S: a short form keeps the person's number");
            using (var bmp = new Bitmap(10, 10))
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Segoe UI", 8.5f))
            {
                var set = new List<string> { "Christopher Robinson", "Christopher Robertson" };
                int w = Math.Max(Mp8Width(g, "Ch…nson", font), Mp8Width(g, "Ch…tson", font)) + 2;
                Ok(Mp8Width(g, "Christopher Robinson", font) > w, "MP08-S setup: the full names don't fit in " + w + " px");
                var shown = SideCard.FitAll(g, set, font, w);
                for (int i = 0; i < set.Count; i++)
                {
                    string s = shown[i];
                    Ok(s.StartsWith("Ch") && s.Contains("…") && Mp8Width(g, s, font) <= w,
                        "MP08-S: '" + set[i] + "' in " + w + " px is a readable short form that fits ('" + s + "'), not initials or a number");
                }
                Ok(shown[0] != shown[1], "MP08-S: the two short forms differ");
                var two = new List<string> { "Alexandra", "Alexander" };
                int w2 = Math.Max(Mp8Width(g, "Al…ra", font), Mp8Width(g, "Al…er", font)) + 1;
                var s2 = SideCard.FitAll(g, two, font, w2);
                Ok(s2[0] != s2[1] && s2.All(x => x.StartsWith("Al…") && x.Length > 3 && Mp8Width(g, x, font) <= w2),
                    "MP08-S: 'Alexandra' / 'Alexander' in " + w2 + " px show readable, different short forms that fit, like 'Al…a' / 'Al…r' (" + string.Join(" / ", s2) + ")");
            }
        }

        // ------------------------------------------------------------------ sidebar performance handoff: MP-08

        /// <summary>The label split as the sidebar splits it: the name and its " (2)" number.</summary>
        static void Mp8Split(string label, out string b, out string k)
        {
            b = (label ?? "").Trim(); k = "";
            int i = b.LastIndexOf(" (", StringComparison.Ordinal);
            if (i > 0 && b.EndsWith(")") && b.Length - i - 3 > 0 && b.Substring(i + 2, b.Length - i - 3).All(char.IsDigit))
            { k = b.Substring(i + 2, b.Length - i - 3); b = b.Substring(0, i).Trim(); }
        }

        static string[] Mp8Elems(string s)
        {
            var l = new List<string>();
            var e = System.Globalization.StringInfo.GetTextElementEnumerator(s ?? "");
            while (e.MoveNext()) l.Add(e.GetTextElement());
            return l.ToArray();
        }

        /// <summary>The test oracle (independent of the app's code): every short form a label could be read as, listed
        /// exhaustively as the sidebar did before the performance fix (every prefix, with every end), then the full label.
        /// Only used on names of up to a few dozen characters.</summary>
        static List<string> Mp8Forms(string label)
        {
            string b, k; Mp8Split(label, out b, out k);
            var el = Mp8Elems(b);
            var l = new List<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            Action<string> add = s => { if (seen.Add(s)) l.Add(s); };
            var lens = new List<int>(); for (int n = 2; n < el.Length; n++) lens.Add(n); if (el.Length > 1) lens.Add(1);
            foreach (int n in lens)
            {
                string pre = string.Concat(el.Take(n)) + "…";
                add(pre + k);
                for (int e = 1; n + e < el.Length; e++) add(pre + string.Concat(el.Skip(el.Length - e)) + k);
            }
            if (b != "") add(k == "" ? b : b + " (" + k + ")");
            return l;
        }

        static string Mp8Initials(string label)
        {
            string b, k; Mp8Split(label, out b, out k);
            var words = b.Split(new[] { ' ', '\t', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            return words.Length < 2 ? "" : string.Concat(words.Select(x => Mp8Elems(x)[0].ToUpperInvariant())) + k;
        }

        /// <summary>Everything a label could be read as (oracle): itself, its short forms and its initials.</summary>
        static HashSet<string> Mp8Reads(string label)
        {
            var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if ((label ?? "").Trim() != "") r.Add(label.Trim());
            foreach (var x in Mp8Forms(label)) r.Add(x);
            string ini = Mp8Initials(label); if (ini != "") r.Add(ini);
            return r;
        }

        /// <summary>The labels the sidebar showed before the performance fix (oracle: the exhaustive algorithm, unchanged).</summary>
        static List<string> Mp8OldFitAll(Graphics g, IList<string> labels, Font f, int w)
        {
            Func<string, int> width = s => Mp8Width(g, s, f);
            var reads = labels.Select(Mp8Reads).ToList();
            var times = new Dictionary<string, int>();
            foreach (var r in reads) foreach (var x in r) { int c; times.TryGetValue(x.ToUpperInvariant(), out c); times[x.ToUpperInvariant()] = c + 1; }
            var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var res = new List<string>();
            for (int i = 0; i < labels.Count; i++)
            {
                string label = labels[i] ?? ""; var mine = reads[i];
                Func<string, bool> taken = s => { if (shown.Contains(s)) return true; int c; times.TryGetValue(s.ToUpperInvariant(), out c); return c - (mine.Contains(s) ? 1 : 0) > 0; };
                Func<string, bool> ok = s => s.Trim() != "" && !taken(s) && width(s) <= w;
                string pick = null;
                if (label.Trim() != "" && ok(label)) pick = label;
                if (pick == null)
                {
                    string b, k; Mp8Split(label, out b, out k); var el = Mp8Elems(b); bool wide = false;
                    var lens = new List<int>(); for (int n = 2; n < el.Length; n++) lens.Add(n); if (el.Length > 1) lens.Add(1);
                    foreach (int n in lens)
                    {
                        if (pick != null) break;
                        if (wide && n > 1) continue;
                        string pre = string.Concat(el.Take(n)) + "…";
                        if (width(pre + k) > w) { if (n > 1) { wide = true; continue; } break; }
                        if (!taken(pre + k)) { pick = pre + k; break; }
                        for (int e = 1; n + e < el.Length; e++)
                        {
                            string s = pre + string.Concat(el.Skip(el.Length - e)) + k;
                            if (taken(s)) continue;
                            if (width(s) <= w) pick = s;
                            break;
                        }
                    }
                }
                if (pick == null) { string ini = Mp8Initials(label); if (ini != "" && ok(ini)) pick = ini; }
                for (int k2 = i + 1; pick == null && k2 < i + 1 + 10 * (labels.Count + 1); k2 += labels.Count + 1)
                {
                    if (ok("#" + k2)) pick = "#" + k2; else if (ok(k2.ToString())) pick = k2.ToString();
                }
                if (pick == null) pick = "#" + (i + 1);
                shown.Add(pick); res.Add(pick);
            }
            return res;
        }

        static void Mp8Reset() { SideCard.Built = 0; SideCard.BuiltChars = 0; SideCard.Measured = 0; SideCard.MeasuredChars = 0; SideCard.Compared = 0; }

        /// <summary>A shown label is made of the label's own whole characters: the label, its initials, a number, or a start of
        /// the name, "…", an end of it and its number (oracle, by text elements).</summary>
        /// <summary>QA-01: what is shown without the person's " #ID" ("…#ID" keeps its "…", the ID alone gives ""), or null if
        /// it carries no ID.</summary>
        static string Qa15Untag(string shown, string label)
        {
            string tag = "#" + LabelLooks.AliasOf(label);
            if (shown == tag) return "";
            if (shown.EndsWith(" " + tag)) return shown.Substring(0, shown.Length - tag.Length - 1);
            if (shown.EndsWith("…" + tag)) return shown.Substring(0, shown.Length - tag.Length);
            return null;
        }

        static bool Mp8Whole(string shown, string label)
        {
            if (shown == (label ?? "").Trim() || shown == Mp8Initials(label)) return true;
            if (System.Text.RegularExpressions.Regex.IsMatch(shown, @"^#?\d+$")) return true;
            string b, k; Mp8Split(label, out b, out k);
            var el = Mp8Elems(b);
            int d = shown.IndexOf('…');
            if (d <= 0 || !shown.EndsWith(k)) return false;
            var pre = Mp8Elems(shown.Substring(0, d));
            var end = Mp8Elems(shown.Substring(d + 1, shown.Length - d - 1 - k.Length));
            if (pre.Length + end.Length >= el.Length) return false;
            for (int i = 0; i < pre.Length; i++) if (pre[i] != el[i]) return false;
            for (int i = 0; i < end.Length; i++) if (end[i] != el[el.Length - end.Length + i]) return false;
            return true;
        }

        /// <summary>The fixed work budget per label (sidebar performance handoff), for one fit of a group of n labels at one
        /// width: candidates made, their characters, width measurements, the characters measured and collision comparisons.
        /// From SideCard's caps: at most MaxPrefix prefixes, each alone and with at most MaxEnd ends; two measurements per
        /// prefix, two for the full label and two for the initials, 20 for the numbers; text over MeasureCap characters is
        /// measured only by its first MeasureCap characters.</summary>
        static void Mp8Budget(string w, int n, int kLen)
        {
            long built = (long)SideCard.MaxPrefix * (SideCard.MaxEnd + 1);
            long chars = built * (SideCard.MaxPrefix + SideCard.MaxEnd + 1 + kLen);
            long measured = 2 * SideCard.MaxPrefix + 2 + 2 + 2 + 20;
            long mchars = measured * (2 * SideCard.MeasureCap + 4);
            long compared = (built + 2 + 20) * Math.Max(1, n - 1);
            Ok(SideCard.Built <= built * n, w + "candidates made " + SideCard.Built + " (budget " + built * n + ")");
            Ok(SideCard.BuiltChars <= chars * n, w + "candidate characters " + SideCard.BuiltChars + " (budget " + chars * n + ")");
            Ok(SideCard.Measured <= measured * n, w + "width measurements " + SideCard.Measured + " (budget " + measured * n + ")");
            Ok(SideCard.MeasuredChars <= mchars * n, w + "characters measured " + SideCard.MeasuredChars + " (budget " + mchars * n + ")");
            Ok(SideCard.Compared <= compared * n, w + "collision comparisons " + SideCard.Compared + " (budget " + compared * n + ")");
        }

        static string Mp8Rep(string unit, int len) { var sb = new System.Text.StringBuilder(); while (sb.Length < len) sb.Append(unit); return sb.ToString(0, len); }

        /// <summary>Sidebar performance. Would fail if the work of fitting a group of names grew with the length of the names:
        /// before the fix a 400-character name made 79,805 candidate strings (about 200 MB allocated, 0.6 s). Checks a fixed
        /// budget of candidates, candidate characters, measurements, characters measured and collision comparisons per label
        /// at both sidebar widths and 100 to 200 %, for 50 to 4,096 characters, names differing only in the middle, repeated
        /// characters and many short words; and that 4,096 characters cost exactly as much work as 400.</summary>
        static void Test_MP08_LongNamesBoundCandidateWork()
        {
            float keep = OverlayForm.Dpi;
            AppDomain.MonitoringIsEnabled = true;
            try
            {
                foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
                {
                    OverlayForm.Dpi = dpi;
                    using (var font = new Font("Segoe UI", 8.5f * dpi))
                    using (var bmp = new Bitmap(10, 10))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        Rectangle cap, val, arr;
                        SideCard.FoldedLayout(new RectangleF(Theme.S(8), Theme.S(4), Theme.S(68) - Theme.S(16), Theme.S(80)), true, out cap, out val, out arr);
                        var open = SideCard.OpenTextRect(SideCard.OpenCaptionRect(Theme.S(18), Theme.S(240) - Theme.S(36)));
                        foreach (int width in new[] { cap.Width, open.Width })
                        {
                            var work = new Dictionary<int, string>();
                            foreach (int len in new[] { 50, 100, 200, 400, 1024, 4096 })
                            {
                                var groups = new List<string[]>
                                {
                                    new[] { Mp8Rep("Abcdefghij", len), "Ben" },
                                    new[] { Mp8Rep("M", len / 2) + "Xx" + Mp8Rep("M", len / 2), Mp8Rep("M", len / 2) + "Yy" + Mp8Rep("M", len / 2), "Main person" },
                                    new[] { Mp8Rep("a", len), Mp8Rep("a", len - 1) + "b", Mp8Rep("A", len) + " (2)" },
                                    new[] { Mp8Rep("ab cd ", len), Mp8Rep("ab ce ", len), "Anna" },
                                };
                                foreach (var set in groups)
                                {
                                    string w = "MP08-P " + dpi + "x/" + width + "px, " + len + " chars [" + set[0].Substring(0, 6) + "…]: ";
                                    SideCard.ClearCache(); Mp8Reset();
                                    long a0 = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
                                    var shown = SideCard.FitAll(g, set, font, width);
                                    long kb = (AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - a0) / 1024;
                                    Mp8Budget(w, set.Length, 3);
                                    Ok(kb < 4096 + set.Sum(x => x.Length) / 64, w + "allocated " + kb + " KB for the fit");
                                    Ok(shown.Count == set.Length && shown.All(x => x.Trim() != "" && Mp8Width(g, x, font) <= width)
                                        && shown.Select(x => x.ToUpperInvariant()).Distinct().Count() == set.Length, w + "every label shown, fits and differs (" + string.Join(" | ", shown.Select(x => x.Length > 12 ? x.Substring(0, 12) + "…" : x)) + ")");
                                    for (int i = 0; i < set.Length; i++)
                                        for (int j = 0; j < set.Length; j++)
                                            if (i != j) Ok(!SideCard.ReadsAs(set[j], shown[i]) && !string.Equals(set[j].Trim(), shown[i], StringComparison.OrdinalIgnoreCase),
                                                w + "'" + shown[i] + "' can't be read as person " + j);
                                    if (set == groups[0] && len >= 400) work[len] = SideCard.Built + "/" + SideCard.BuiltChars + "/" + SideCard.Measured + "/" + SideCard.MeasuredChars + "/" + SideCard.Compared;
                                }
                            }
                            Ok(work[400] == work[1024] && work[400] == work[4096], "MP08-P " + dpi + "x/" + width + "px: 400, 1,024 and 4,096 characters cost the same work (" + work[400] + " / " + work[1024] + " / " + work[4096] + ")");
                        }
                    }
                }
            }
            finally { OverlayForm.Dpi = keep; SideCard.ClearCache(); }
        }

        /// <summary>Sidebar, names with "…" in them. Would fail if a short form cut the name next to one of its own "…"
        /// characters (the shown "……" could not be read back: where the name was cut is ambiguous), or if names made of
        /// repeated "…" made the fitter try every prefix and end (before the fix: 2,120 candidates for six such names at a
        /// wide caption, 465 for two at the open sidebar). Checks both sidebar widths at 100 to 200 %: every label shown,
        /// fits, differs and can't be read as another person; no cut next to a name's own "…"; at most MaxPrefix candidates
        /// per label for names made only of "…" and a letter or two; the general per-label budget for every group.</summary>
        static void Test_MP08_EllipsisNamesStayCheap()
        {
            float keep = OverlayForm.Dpi;
            try
            {
                string dots = new string('…', 400);
                var groups = new List<string[]>
                {
                    new[] { dots, dots.Substring(1) + "x" },
                    new[] { dots, dots.Substring(1) + "x", dots.Substring(1) + "y", dots.Substring(1) + "z", "x" + dots.Substring(1), dots.Substring(2) + "xy" },
                    new[] { dots, dots + " (2)", "Ben" },
                    new[] { Mp8Rep("a…", 400), Mp8Rep("a…", 399) + "b", Mp8Rep("…a", 400) },
                    new[] { "Anna…Maria", "Anna…Marta", "Ana" },
                };
                foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
                {
                    OverlayForm.Dpi = dpi;
                    using (var font = new Font("Segoe UI", 8.5f * dpi))
                    using (var bmp = new Bitmap(10, 10))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        Rectangle cap, val, arr;
                        SideCard.FoldedLayout(new RectangleF(Theme.S(8), Theme.S(4), Theme.S(68) - Theme.S(16), Theme.S(80)), true, out cap, out val, out arr);
                        var open = SideCard.OpenTextRect(SideCard.OpenCaptionRect(Theme.S(18), Theme.S(240) - Theme.S(36)));
                        foreach (int width in new[] { cap.Width, open.Width, open.Width * 2 })
                            foreach (var set in groups)
                            {
                                string w = "MP08-E " + dpi + "x/" + width + "px [" + set[0].Substring(0, 4) + "… x" + set.Length + "]: ";
                                SideCard.ClearCache(); Mp8Reset();
                                var shown = SideCard.FitAll(g, set, font, width);
                                Mp8Budget(w, set.Length, 4);
                                if (set.All(x => x.Trim().TrimEnd(')', '2', ' ', '(').Count(ch => ch != '…') <= 2))
                                    Ok(SideCard.Built <= (long)SideCard.MaxPrefix * set.Length, w + "names of repeated '…' cost at most " + SideCard.MaxPrefix + " candidates each (" + SideCard.Built + " made)");
                                Ok(shown.Count == set.Length && shown.All(x => x.Trim() != "" && Mp8Width(g, x, font) <= width)
                                    && shown.Select(x => x.ToUpperInvariant()).Distinct().Count() == set.Length, w + "every label shown, fits and differs");
                                for (int i = 0; i < set.Length; i++)
                                {
                                    if (shown[i] != set[i].Trim()) Ok(!shown[i].Contains("……"), w + "'" + shown[i] + "' is not cut next to the name's own '…'");
                                    for (int j = 0; j < set.Length; j++)
                                        if (i != j) Ok(!SideCard.ReadsAs(set[j], shown[i]), w + "'" + shown[i] + "' can't be read as person " + j);
                                }
                            }
                    }
                }
                // a name with "…" only inside keeps its ordinary short forms
                using (var font = new Font("Segoe UI", 8.5f))
                using (var bmp = new Bitmap(10, 10))
                using (var g = Graphics.FromImage(bmp))
                {
                    SideCard.ClearCache();
                    var s = SideCard.FitAll(g, new[] { "Anna…Maria", "Anna…Marta" }, font, Mp8Width(g, "An…ria", font));
                    Ok(s[0] == "An…ia" && s[1] == "An…ta", "MP08-E: 'Anna…Maria' / 'Anna…Marta' still shown as 'An…ia' / 'An…ta' (" + string.Join(" | ", s) + ")");
                }
            }
            finally { OverlayForm.Dpi = keep; SideCard.ClearCache(); }
        }

        /// <summary>Sidebar performance. Would fail if an unchanged repaint fitted the names again, if a changed name, roster,
        /// order, width, font or display scaling reused an old result, if the remembered results grew without bound (in groups
        /// or in characters held, also with very long names), if results changed after being forgotten, or if a caller could
        /// change a remembered result.</summary>
        static void Test_MP08_ColdAndWarmSidebarFits()
        {
            try
            {
                using (var font = new Font("Segoe UI", 8.5f))
                using (var font2 = new Font("Segoe UI", 10.5f))
                using (var bmp = new Bitmap(10, 10))
                using (var bmp2 = new Bitmap(10, 10))
                using (var g = Graphics.FromImage(bmp))
                {
                    bmp2.SetResolution(192, 192);
                    using (var g2 = Graphics.FromImage(bmp2))
                    {
                        Func<IList<string>, Font, int, Graphics, List<string>> fresh = (l, f, w, gr) => Mp8OldFitAll(gr, l, f, w);
                        var set = new List<string> { "Alexandra Marie Robinson", "Alexandra Jane Robinson", "Christopher Robinson", "Ben" };
                        SideCard.ClearCache(); Mp8Reset();
                        var cold = SideCard.FitAll(g, set, font, 46);
                        Ok(SideCard.Built > 0 && SideCard.Measured > 0, "MP08-C: a first fit does the work (" + SideCard.Built + " made, " + SideCard.Measured + " measured)");
                        Ok(cold.SequenceEqual(fresh(set, font, 46, g)), "MP08-C: the first fit is right (" + string.Join(" | ", cold) + ")");
                        for (int i = 0; i < 50; i++)
                        {
                            Mp8Reset();
                            var warm = SideCard.FitAll(g, set, font, 46);
                            foreach (var l in set) SideCard.Fit(g, l, set, font, 46);
                            if (i == 0) Ok(SideCard.Built == 0 && SideCard.Measured == 0 && SideCard.Compared == 0 && warm.SequenceEqual(cold), "MP08-C: unchanged repaints reuse the fit (no work, same labels)");
                        }
                        Ok(SideCard.Built == 0 && SideCard.Measured == 0, "MP08-C: 50 unchanged repaints did no fitting work");
                        // a returned list can't change what is remembered
                        var mine = SideCard.FitAll(g, set, font, 46); mine[0] = "HACKED"; mine.Clear();
                        Ok(SideCard.FitAll(g, set, font, 46).SequenceEqual(cold), "MP08-C: changing a returned list doesn't change the next result");
                        // each change gives fresh, right labels
                        var variants = new List<Tuple<string, IList<string>, Font, int, Graphics>>
                        {
                            Tuple.Create("renamed", (IList<string>)new List<string> { "Alexandra Marie Robinson", "Alexandra Jane Robinson-Smith", "Christopher Robinson", "Ben" }, font, 46, g),
                            Tuple.Create("roster", (IList<string>)new List<string> { "Alexandra Marie Robinson", "Alexandra Jane Robinson", "Christopher Robinson", "Christopher Robertson", "Ben" }, font, 46, g),
                            Tuple.Create("reordered", (IList<string>)new List<string> { "Ben", "Christopher Robinson", "Alexandra Jane Robinson", "Alexandra Marie Robinson" }, font, 46, g),
                            Tuple.Create("wider", (IList<string>)set, font, 88, g),
                            Tuple.Create("font", (IList<string>)set, font2, 46, g),
                            Tuple.Create("dpi", (IList<string>)set, font, 46, g2),
                        };
                        foreach (var v in variants)
                        {
                            Mp8Reset();
                            var got = SideCard.FitAll(v.Item5, v.Item2, v.Item3, v.Item4);
                            Ok(SideCard.Measured > 0, "MP08-C " + v.Item1 + ": fitted afresh");
                            Ok(got.SequenceEqual(fresh(v.Item2, v.Item3, v.Item4, v.Item5)), "MP08-C " + v.Item1 + ": right labels (" + string.Join(" | ", got) + ")");
                        }
                        // renamed on every keystroke: always the label of the current name, never a stale one; memory stays bounded
                        string typed = "";
                        int maxCount = 0, maxSize = 0;
                        foreach (char ch in Mp8Rep("Alexandra Jane Robinson the Third of Somewhere Far Away ", 400))
                        {
                            typed += ch;
                            var l = new List<string> { typed, "Alexandra Marie Robinson", "Ben" };
                            var got = SideCard.FitAll(g, l, font, 46);
                            if (typed.Length <= 60 && (typed.Length % 5 == 0 || typed.Length < 30))
                                Ok(got.SequenceEqual(fresh(l, font, 46, g)), "MP08-C typing " + typed.Length + ": right labels (" + string.Join(" | ", got) + ")");
                            Ok(Mp8Whole(got[0], typed) && !SideCard.ReadsAs("Alexandra Marie Robinson", got[0]) && !SideCard.ReadsAs("Ben", got[0]),
                                "MP08-C typing " + typed.Length + ": the label '" + got[0] + "' comes from the name as typed now and is no one else's");
                            Ok(got.Count == 3 && got.All(x => x.Trim() != "" && Mp8Width(g, x, font) <= 46) && got.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 3,
                                "MP08-C typing " + typed.Length + ": fits and differs");
                            maxCount = Math.Max(maxCount, SideCard.CacheCount); maxSize = Math.Max(maxSize, SideCard.CacheSize);
                        }
                        Ok(maxCount <= 64 && maxSize <= 65536, "MP08-C: typing a 400-character name kept at most " + maxCount + " groups and " + maxSize + " characters remembered");
                        // past the capacity: bounded, and an early group gives the same labels after being forgotten
                        SideCard.ClearCache();
                        var first = SideCard.FitAll(g, set, font, 46);
                        for (int i = 0; i < 300; i++) SideCard.FitAll(g, new List<string> { "Person number " + i, "Ben" }, font, 46);
                        Ok(SideCard.CacheCount <= 64 && SideCard.CacheSize <= 65536, "MP08-C: 300 groups later, " + SideCard.CacheCount + " groups and " + SideCard.CacheSize + " characters remembered");
                        Ok(SideCard.FitAll(g, set, font, 46).SequenceEqual(first), "MP08-C: the same labels after being forgotten");
                        // very long names: not remembered beyond the character limit, still right on every call
                        var huge = Enumerable.Range(0, 20).Select(i => Mp8Rep("Abcdefghij", 4096) + i).ToList();
                        var h1 = SideCard.FitAll(g, huge, font, 46);
                        var h2 = SideCard.FitAll(g, huge, font, 46);
                        Ok(SideCard.CacheSize <= 65536 && h1.SequenceEqual(h2) && h1.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 20,
                            "MP08-C: twenty 4,096-character names: " + SideCard.CacheSize + " characters remembered, same 20 different labels each time");
                    }
                }
            }
            finally { SideCard.ClearCache(); }
        }

        /// <summary>Sidebar performance. Would fail if the bounded fitting changed what people see: the labels must equal the
        /// exhaustive algorithm's for ordinary names (AMR / AJR at 46 px, readable Christopher and Alexandra short forms), be
        /// not blank, all different, within their actual place at both widths and 100 to 200 %, drawn unclipped and different
        /// on screen, made of whole characters (accents, combining marks, non-Latin, emoji), and never readable as another
        /// person's label, short form, initials or number; and the app's direct collision check must agree with the oracle.</summary>
        static void Test_MP08_LongLabelsRemainUniqueAndReadable()
        {
            float keep = OverlayForm.Dpi;
            var sets = new List<string[]>(Mp8Sets)
            {
                new[] { "Alexandra", "Alexander", "Main person" },
                new[] { "AMR", "Alexandra Marie Robinson", "Alexandra Jane Robinson" },
                new[] { "#1", "1", "#2", "2", "Ben" },
                new[] { "Jose\u0301 Garci\u0301a", "José García (2)", "Αλέξανδρος Παπαδόπουλος", "Αλέξανδρος Παπαδάκης", "محمد عبد الله", "محمد عبد الرحمن" },
                new[] { "Ben \U0001F44D", "Ben \U0001F44E", "Main person" },
                new[] { Mp8Rep("Abcdefghij", 400), Mp8Rep("Abcdefghij", 399) + "k", "Ben" },
            };
            // names as the app makes them: duplicates and blanks numbered by PeopleNames
            var ps = new AppSettings { SaveHook = () => { } }; ps.EnsureDefaults(); ps.MainName = "Sam";
            ps.People = new List<PersonConfig> { new PersonConfig { Id = "d1", Name = "Sam" }, new PersonConfig { Id = "d2", Name = "sam" }, new PersonConfig { Id = "d3", Name = " " }, new PersonConfig { Id = "d4", Name = "" } };
            var made = PeopleNames.Labels(ps);
            sets.Add(new[] { "", "d1", "d2", "d3", "d4" }.Select(id => PeopleNames.Pick(made, id)).ToArray());
            try
            {
                foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 2f })
                {
                    OverlayForm.Dpi = dpi;
                    using (var small = new Font("Segoe UI", 8.5f * dpi))
                    using (var big = new Font("Segoe UI Semibold", 12f * dpi))
                    {
                        int side = Theme.S(68);
                        var rc = new RectangleF(Theme.S(8), Theme.S(4), side - Theme.S(16), Theme.S(80));
                        Rectangle cap, val, arr;
                        SideCard.FoldedLayout(rc, true, out cap, out val, out arr);
                        int sw = Theme.S(240);
                        var lr = SideCard.OpenCaptionRect(Theme.S(18), sw - Theme.S(36));
                        foreach (var set in sets)
                            foreach (bool folded in new[] { true, false })
                            {
                                int width = folded ? cap.Width : SideCard.OpenTextRect(lr).Width;
                                string w = "MP08-U " + (folded ? "folded " : "open ") + dpi + "x/" + width + "px [" + string.Join(" | ", set.Select(x => x.Length > 14 ? x.Substring(0, 14) + "…" : x)) + "]: ";
                                List<string> shown;
                                using (var b0 = new Bitmap(10, 10)) using (var g0 = Graphics.FromImage(b0))
                                {
                                    SideCard.ClearCache();
                                    shown = SideCard.FitAll(g0, set, small, width);
                                    bool shortNames = set.All(x => x.Length <= 60);
                                    // QA-01: on a machine that draws some of these labels the same, those carry their person's ID
                                    bool anyTag = shown.Where((x, n) => Qa15Untag(x, set[n]) != null).Any();
                                    if (shortNames && !anyTag) Ok(shown.SequenceEqual(Mp8OldFitAll(g0, set, small, width)), w + "the same labels as the exhaustive algorithm (" + string.Join(" | ", shown) + ")");
                                    Ok(shown.Select(x => x.ToUpperInvariant()).Distinct().Count() == set.Length, w + "all different (" + string.Join(" | ", shown) + ")");
                                    for (int i = 0; i < set.Length; i++)
                                    {
                                        string x = shown[i];
                                        Ok(x.Trim() != "" && Mp8Width(g0, x, small) <= width, w + "'" + x + "' is not blank and fits (" + Mp8Width(g0, x, small) + " px)");
                                        string core = Qa15Untag(x, set[i]);
                                        if (core != null) Ok(LabelLooks.Ambiguous(set, small)[i] || LabelLooks.Ambiguous(shown.Select((y, n) => Qa15Untag(y, set[n]) ?? y).ToList(), small)[i], w + "'" + x + "' has an ID only because it looks like another label");
                                        if (core != "") Ok(Mp8Whole(core ?? x, set[i]), w + "'" + x + "' is made of whole characters of '" + set[i] + "'");
                                        for (int j = 0; j < set.Length; j++)
                                        {
                                            if (j == i) continue;
                                            Ok(!string.Equals(x, (set[j] ?? "").Trim(), StringComparison.OrdinalIgnoreCase), w + "'" + x + "' is not person " + j + "'s label");
                                            if (set[j].Length <= 60) Ok(!Mp8Reads(set[j]).Contains(x), w + "'" + x + "' can't be read as '" + set[j] + "' (oracle)");
                                            else Ok(!SideCard.ReadsAs(set[j], x), w + "'" + x + "' can't be read as person " + j);
                                        }
                                    }
                                }
                                if (set.Distinct(StringComparer.Ordinal).Count() != set.Length) continue; // the window never has two identical labels
                                // drawn by the window's own sidebar code: inside its place, unclipped, and different on screen
                                var looks = new List<string>();
                                for (int i = 0; i < set.Length; i++)
                                {
                                    string label = set[i], x = shown[i];
                                    using (var b = new Bitmap(sw, Theme.S(90)))
                                    using (var g = Graphics.FromImage(b))
                                    {
                                        g.Clear(Color.White);
                                        Rectangle place = folded ? cap : lr;
                                        if (folded) SideCard.DrawFolded(g, rc, label, set, "", null, small, big, Color.Black, Color.White);
                                        else SideCard.DrawOpenCaption(g, lr, label, set, small, Color.Black);
                                        var ink = Mp8Ink(b); var box = Mp8Box(ink);
                                        Ok(ink.Count > 0 && place.Contains(box), w + "'" + x + "' drawn inside its place (" + box + " in " + place + ")");
                                        using (var full = new Bitmap(sw * 4, Theme.S(90)))
                                        using (var fg = Graphics.FromImage(full))
                                        {
                                            fg.Clear(Color.White);
                                            var fl = (folded ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Right) | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.NoClipping;
                                            TextRenderer.DrawText(fg, x, small, folded ? cap : SideCard.OpenTextRect(lr), Color.Black, fl);
                                            Ok(Mp8Ink(full).Count == ink.Count, w + "'" + x + "' not clipped");
                                        }
                                        looks.Add(string.Join(";", ink.Select(p => p.X + "," + p.Y)));
                                    }
                                }
                                Ok(looks.Distinct().Count() == set.Length, w + "every label looks different on screen");
                            }
                    }
                }
                // named cases at 100 %
                OverlayForm.Dpi = 1f;
                using (var f = new Font("Segoe UI", 8.5f))
                using (var b = new Bitmap(10, 10)) using (var g = Graphics.FromImage(b))
                {
                    SideCard.ClearCache();
                    var a = SideCard.FitAll(g, new[] { "Alexandra Marie Robinson", "Alexandra Jane Robinson" }, f, 46);
                    Ok(a[0] == "AMR" && a[1] == "AJR", "MP08-U: Alexandra Marie / Jane Robinson at 46 px are still AMR / AJR (" + string.Join(" / ", a) + ")");
                    var c = SideCard.FitAll(g, new[] { "Christopher Robinson", "Christopher Robertson" }, f, 46);
                    Ok(c.All(x => x.StartsWith("C") && x.Contains("…") && x.Length > 3) && c[0] != c[1] && c[0].EndsWith("nson") && c[1].EndsWith("tson"),
                        "MP08-U: the Christopher pair stays readable at 46 px (" + string.Join(" / ", c) + ")");
                    var x2 = SideCard.FitAll(g, new[] { "Alexandra", "Alexander" }, f, Math.Max(Mp8Width(g, "Al…a", f), Mp8Width(g, "Al…r", f)));
                    Ok(x2[0] == "Al…a" && x2[1] == "Al…r", "MP08-U: Alexandra / Alexander stay readable when shortened (" + string.Join(" / ", x2) + ")");
                }
                // the app's direct collision check agrees with the exhaustive oracle on every candidate of short names
                var names = new[] { "Alexandra Marie Robinson", "Alexandra Jane Robinson", "Christopher Robinson", "Christopher Robertson", "Sam", "Sam (2)", "Ben (12)", "Zoë Ångström", "Jose\u0301 Garci\u0301a", "\U0001F600 Emoji Kid", "李小龍", "AMR", "a…b", "Ana…na" };
                var probes = new HashSet<string>(names.SelectMany(Mp8Reads));
                foreach (var p in names.SelectMany(n => Mp8Forms(n))) { probes.Add(p.ToUpperInvariant()); probes.Add(p.ToLowerInvariant()); }
                foreach (var p in new[] { "", "…", "A…", "…a", "Sam…", "S…2", "S… (2)", "#1", "1", "Al…on", "AL…ON", "C…n", "Ana…a", "a…", "A…B" }) probes.Add(p);
                int bad = 0, checkedN = 0;
                foreach (var n in names)
                {
                    var r = Mp8Reads(n);
                    foreach (var p in probes)
                    {
                        checkedN++;
                        if (SideCard.ReadsAs(n, p) != r.Contains(p)) { if (bad++ < 5) Ok(false, "MP08-U: the collision check differs from the oracle for '" + n + "' / '" + p + "'"); }
                    }
                }
                Ok(bad == 0, "MP08-U: the collision check agrees with the oracle on " + checkedN + " label/text pairs (" + bad + " differ)");
            }
            finally { OverlayForm.Dpi = keep; SideCard.ClearCache(); }
        }

        /// <summary>Sidebar performance. Would fail if, through the window's own caption, label and tooltip functions and its
        /// card drawing (100 % and 200 %, both widths), renaming the main person and others to long names, choosing Ben,
        /// folding, unfolding, turning Ben off and back on, both units and missing or stale readings, the card, tooltip and
        /// accessible name didn't name the same person with that person's reading on the first paint; if the main person
        /// weren't shown when the one chosen isn't running; if a reload changed or cut the full saved names; or if one person
        /// alone got a label.</summary>
        static void Test_MP08_RenameAndFallbackPreserveOwnership()
        {
            float keep = OverlayForm.Dpi;
            string long400 = Mp8Rep("Alexandra Marie Robinson ", 400).Trim(), long1024 = Mp8Rep("Benjamin ", 1024).Trim() + "X";
            try
            {
                var s = new AppSettings(); s.EnsureDefaults(); s.MultiEnabled = true; s.MainName = "Parent";
                s.People = new List<PersonConfig>
                {
                    new PersonConfig { Id = "mp8ra", Name = "Anna", Source = "demo", Enabled = true },
                    new PersonConfig { Id = "mp8rb", Name = "Ben", Source = "demo", Enabled = true },
                };
                var readings = new Dictionary<string, Reading> { { "", MpR(110) }, { "mp8ra", MpR(280) }, { "mp8rb", MpR(60) } };
                Func<string, string> who = id => id == "" ? s.MainName : s.People.First(p => p.Id == id).Name;
                Action<string, string> check = (step, expectId) =>
                {
                    var running = s.People.Where(p => p.Enabled).Select(p => p.Id).ToList();
                    foreach (float dpi in new[] { 1f, 2f })
                        foreach (bool mmol in new[] { false, true })
                            foreach (bool folded in new[] { true, false })
                            {
                                OverlayForm.Dpi = dpi;
                                string w = "MP08-O " + step + " (" + dpi + "x, " + (mmol ? "mmol/L" : "mg/dL") + ", " + (folded ? "folded" : "open") + "): ";
                                List<string> labels;
                                string capText = MainForm.SideCaptionOf(s, running, out labels);
                                string id = MainForm.ViewId(s.DashPerson, running, s.MultiEnabled);
                                var r = readings.ContainsKey(id) ? readings[id] : null;
                                string tip = MainForm.SideTipText(capText, r, mmol);
                                Ok(id == expectId, w + "the card shows person '" + expectId + "' (" + id + ")");
                                Ok(capText == PeopleNames.Pick(PeopleNames.Labels(s), expectId) && capText.StartsWith(who(expectId).Trim().Length > 0 ? who(expectId).Trim().Substring(0, Math.Min(10, who(expectId).Trim().Length)) : "", StringComparison.Ordinal),
                                    w + "the caption is that person's full label");
                                string expectTip = capText + ": " + (r == null ? "---" : Gl.Fmt(r.Mgdl, mmol) + " " + Gl.Unit(mmol) + " " + Gl.ArrowChar(r.Rate));
                                Ok(tip == expectTip, w + "tooltip and accessible name '" + (tip.Length > 40 ? tip.Substring(0, 20) + "…" + tip.Substring(tip.Length - 18) : tip) + "'");
                                using (var small = new Font("Segoe UI", 8.5f * dpi))
                                using (var big = new Font("Segoe UI Semibold", 12f * dpi))
                                {
                                    int sw = folded ? Theme.S(68) : Theme.S(240);
                                    var rc = new RectangleF(Theme.S(8), Theme.S(4), sw - Theme.S(16), Theme.S(80));
                                    Rectangle cap, val, arr; SideCard.FoldedLayout(rc, true, out cap, out val, out arr);
                                    var lr = SideCard.OpenCaptionRect(Theme.S(18), sw - Theme.S(36));
                                    using (var b = new Bitmap(sw, Theme.S(90))) using (var g = Graphics.FromImage(b))
                                    using (var b2 = new Bitmap(sw, Theme.S(90))) using (var g2 = Graphics.FromImage(b2))
                                    {
                                        // the first paint after the change, then the same paint with nothing remembered: identical
                                        g.Clear(Color.White);
                                        if (folded) SideCard.DrawFolded(g, rc, capText, labels, r == null ? "---" : Gl.Fmt(r.Mgdl, mmol), r == null ? null : Gl.ArrowChar(r.Rate), small, big, Color.Black, Color.Black);
                                        else SideCard.DrawOpenCaption(g, lr, capText, labels, small, Color.Black);
                                        string shown = SideCard.Fit(g, capText, labels, small, folded ? cap.Width : SideCard.OpenTextRect(lr).Width);
                                        SideCard.ClearCache();
                                        g2.Clear(Color.White);
                                        if (folded) SideCard.DrawFolded(g2, rc, capText, labels, r == null ? "---" : Gl.Fmt(r.Mgdl, mmol), r == null ? null : Gl.ArrowChar(r.Rate), small, big, Color.Black, Color.Black);
                                        else SideCard.DrawOpenCaption(g2, lr, capText, labels, small, Color.Black);
                                        var i1 = Mp8Ink(b); var i2 = Mp8Ink(b2);
                                        Ok(i1.Count > 0 && i1.Count == i2.Count && i1.SequenceEqual(i2), w + "the first paint draws the current label ('" + shown + "'), not a remembered older one");
                                        Ok(Mp8Whole(shown, capText) && !labels.Where(l => l != capText).Any(l => l.Length <= 60 ? Mp8Reads(l).Contains(shown) : SideCard.ReadsAs(l, shown)),
                                            w + "'" + shown + "' belongs to that person only");
                                    }
                                }
                            }
                    OverlayForm.Dpi = keep;
                };
                SideCard.ClearCache();
                s.DashPerson = ""; check("main person", "");
                s.DashPerson = "mp8rb"; check("Ben chosen", "mp8rb");
                s.MainName = long400; check("main renamed to 400 characters, Ben chosen", "mp8rb");
                s.DashPerson = ""; check("main (400 characters) chosen", "");
                s.People[0].Name = long1024; s.DashPerson = "mp8ra"; check("Anna renamed to 1,024 characters and chosen", "mp8ra");
                s.People[0].Name = long400; check("Anna renamed to the main person's name (numbered)", "mp8ra");
                s.SideCollapsed = true; s.DashPerson = "mp8rb"; check("folded, Ben chosen", "mp8rb");
                s.SideCollapsed = false;
                s.People[1].Enabled = false; check("Ben turned off: back to the main person", "");
                readings[""] = null; check("main person without a reading", "");
                readings[""] = new Reading { Time = Gl.Now() - 3 * 3600000L, Mgdl = 75, Rate = 0 }; check("main person with a stale reading", "");
                s.People[1].Enabled = true; check("Ben back on: Ben again", "mp8rb");
                // reload: the full names are kept as typed
                s.Save();
                var back = AppSettings.Load();
                Ok(back.MainName == long400 && back.People[0].Name == long400 && back.People[1].Name == "Ben" && back.DashPerson == "mp8rb",
                    "MP08-O: after a reload the saved names are whole (" + back.MainName.Length + " and " + back.People[0].Name.Length + " characters) and Ben is still chosen");
                back.People[0].Name = long1024; back.Save();
                Ok(AppSettings.Load().People[0].Name == long1024, "MP08-O: a 1,024-character name is saved and reloaded whole");
                // one person: no label, the folded card as before
                s.MultiEnabled = false; List<string> none;
                Ok(MainForm.SideCaptionOf(s, new List<string> { "mp8ra", "mp8rb" }, out none) == null && MainForm.SideTipText(null, MpR(110), false) == null,
                    "MP08-O: one person: no label and no person in the tooltip");
            }
            finally { OverlayForm.Dpi = keep; SideCard.ClearCache(); try { File.Delete(AppSettings.FilePath); } catch { } }
        }

    }
}
