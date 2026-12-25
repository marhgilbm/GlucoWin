using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace GlucoPC.Tests
{
    // MP-06 follow-up (found by the interactive suite): people added on the People page sent their PhoneBox readings to
    // "glucosa-0" until GlucoWin restarted, because their connections started (and took their key) before keys were given
    // out; two people added in one save shared one widget.
    static partial class Runner
    {
        static void Test_MP06_NewPeopleSendWithTheirOwnKeyRightAway()
        {
            var change = typeof(Pages).GetMethod("PeopleChange", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Ok(change != null, "MP-06: the People save has one change that stores the people and their keys (Pages.PeopleChange)");
            if (change == null) return;
            try { File.Delete(AppSettings.FilePath); } catch { }
            var s = new AppSettings(); s.EnsureDefaults();
            s.Source = "nightscout"; s.NsUrl = "http://127.0.0.1:9/main"; s.MultiEnabled = true; s.PhoneBoxEnabled = true;
            s.People = new List<PersonConfig> { Mp2P("mp6anna", "Anna") };
            PhoneKeys.Assign(s);
            s.Save();
            string annaKey = PhoneKeys.KeyOf(s.People[0]);
            // the roster as MainForm.MakeRunner uses it: a runner takes its person's key when it is made
            var taken = new Dictionary<string, string>();
            var roster = new PeopleRoster();
            roster.Make = p => { taken[p.Id] = PhoneKeys.KeyOf(p); return new PersonRunner(s, p); };
            roster.Start = pr => { };
            roster.Sync(s);
            Eq(taken["mp6anna"], annaKey, "MP-06: Anna's runner sends with her key");

            // the user adds Ben and Cara and clicks Save and connect (as Pages.ApplyPeople: clones of the draft, new ones keyless)
            var plan = new List<PersonConfig> { SourceIdentity.Clone(s.People[0]), Mp2P("mp6ben", "Ben"), Mp2P("mp6cara", "Cara") };
            Ok(plan[1].PhoneKey == 0 && plan[2].PhoneKey == 0, "the new people have no key yet (as in the draft)");
            bool ok = roster.Commit(s, PeopleRoster.ChangedBy(plan, s.MultiEnabled), () => s.CommitSource((Action)change.Invoke(null, new object[] { s, plan })));
            Ok(ok, "MP-06: the save succeeds");
            Ok(taken.ContainsKey("mp6ben") && taken.ContainsKey("mp6cara"), "MP-06: Ben's and Cara's connections started");
            var keys = new[] { taken["mp6anna"], taken["mp6ben"], taken["mp6cara"] };
            Ok(keys.All(k => k != "glucosa-0" && k != "glucosa-1" && k != "glucosa"), "MP-06: no new person sends to a widget that is not theirs (" + string.Join(", ", keys) + ")");
            Ok(keys.Distinct().Count() == 3, "MP-06: everyone sends to a widget of their own right away, without a restart (" + string.Join(", ", keys) + ")");
            Eq(taken["mp6anna"], annaKey, "MP-06: Anna keeps her widget");
            // what was taken is what is saved: a restart sends to the same widgets
            bool save;
            var back = AppSettings.FromText(File.ReadAllText(AppSettings.FilePath), out save);
            foreach (var id in new[] { "mp6anna", "mp6ben", "mp6cara" })
                Eq(PhoneKeys.KeyOf(back.People.First(p => p.Id == id)), taken[id], "MP-06: " + id + "'s key on disk is the one its connection uses");

            // a failed write changes nothing: no key is given out and none is used
            var plan2 = s.People.Select(SourceIdentity.Clone).ToList(); plan2.Add(Mp2P("mp6dan", "Dan"));
            int nextBefore = s.PhoneKeyNext; string disk = File.ReadAllText(AppSettings.FilePath);
            AppSettings.ForceSaveFailure = true;
            try { ok = roster.Commit(s, PeopleRoster.ChangedBy(plan2, s.MultiEnabled), () => s.CommitSource((Action)change.Invoke(null, new object[] { s, plan2 }))); }
            finally { AppSettings.ForceSaveFailure = false; }
            Ok(!ok && s.PhoneKeyNext == nextBefore && s.People.Count == 3 && File.ReadAllText(AppSettings.FilePath) == disk && !taken.ContainsKey("mp6dan"),
                "MP-06: a failed save gives out no key and starts no one");
            foreach (var pr in roster.List.ToList()) try { pr.Engine.Stop(); } catch { }
        }
    }
}
