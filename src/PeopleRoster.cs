using System;
using System.Collections.Generic;
using System.Linq;

namespace GlucoPC
{
    /// <summary>MP-02 follow-up: the running connections of the other followed people, kept in step with the settings. A save
    /// or a removal stops only the people whose connection changes or goes; everyone else keeps their runner (same engine,
    /// same alarm state, same subscriptions), so their alarm in progress is never ended by someone else's change. A person
    /// whose runner has to be replaced but who still follows the same patient (a new password, a save that failed) keeps
    /// their alarm state; a switched patient never inherits one.</summary>
    class PeopleRoster
    {
        /// <summary>The runners, in the settings' order (the window's people list).</summary>
        public readonly List<PersonRunner> List = new List<PersonRunner>();
        /// <summary>Makes and wires a person's runner (MainForm: readings, PhoneBox); not started.</summary>
        public Func<PersonConfig, PersonRunner> Make;
        public Action<PersonRunner> Start = pr => pr.Engine.Start();
        /// <summary>An alarm of a current runner fired (never one of a runner already stopped or replaced).</summary>
        public Action<PersonRunner, string, Reading> Fired = (pr, t, r) => { };
        /// <summary>Alarms in progress move from a replaced runner's alarm manager to the new one (same person, same patient).</summary>
        public Action<AlarmManager, AlarmManager> Retarget = (a, b) => { };

        // runners stopped during the change in progress, until Sync decides whether a replacement continues them
        readonly List<PersonRunner> retired = new List<PersonRunner>();

        /// <summary>The runner can go on unchanged for the committed person p: the same person, turned on, and exactly the
        /// same connection (only the name, alarms, overlay line or order may differ).</summary>
        internal static bool Keeps(PersonRunner pr, PersonConfig p)
        {
            return pr != null && p != null && p.Enabled && !string.IsNullOrEmpty(p.Source) && string.Equals(pr.P.Id, p.Id, StringComparison.OrdinalIgnoreCase)
                && SourceIdentity.Compare(pr.P, p) == SourceChange.None
                // MP-05 follow-up: a copied account's wait for a patient choice is part of what the connection does
                && pr.P.CopyWaits == p.CopyWaits;
        }

        /// <summary>A new runner for p continues the alarms of the earlier runner of a: the same person following the same,
        /// known patient. A switched account, server, patient or Nightscout secret never does, and neither does a connection
        /// that waits for its patient to be chosen, or one that did (four-fixes 2): until then it follows no one, so an alarm,
        /// its repeat times and conditions end there and never come back with the patient chosen later.</summary>
        internal static bool Continues(PersonConfig a, PersonConfig p)
        {
            return a != null && p != null && string.Equals(a.Id, p.Id, StringComparison.OrdinalIgnoreCase)
                && SourceIdentity.Key(a) != "" && SourceIdentity.Compare(a, p) != SourceChange.Identity
                && !a.CopyWaits && !p.CopyWaits;
        }

        /// <summary>Which runners a save of plan stops before it is written (GW-15): those whose person goes, is turned off or
        /// whose connection changes. everyone = following several people is being turned off.</summary>
        internal static Func<PersonRunner, bool> ChangedBy(IList<PersonConfig> plan, bool multi)
        {
            return pr => !multi || !Keeps(pr, plan.FirstOrDefault(c => string.Equals(c.Id, pr.P.Id, StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>The reading may be used: from a current runner's own live engine (not one stopped or replaced).</summary>
        public bool Accepts(PersonRunner pr, Reading r) { return List.Contains(pr) && pr.Engine.IsLive(r); }

        /// <summary>An alarm's person is still followed, by the very runner (or its continuation) that raised it, alarms on.</summary>
        public bool IsCurrent(AlarmEntry e, AlarmManager main)
        {
            if (string.IsNullOrEmpty(e.Owner)) return ReferenceEquals(e.Mgr, main);
            return List.Any(p => p.P.Id == e.Owner && ReferenceEquals(p.Alarms, e.Mgr) && p.P.UseAlarms);
        }

        /// <summary>Stops the matching runners (their polls are fenced off, GW-15) and takes them out of the list.</summary>
        public void Stop(Func<PersonRunner, bool> which)
        {
            foreach (var pr in List.Where(which).ToList())
            {
                try { pr.Retire(); } catch { } // RC3: no session or binding from it after this
                try { pr.Engine.Stop(); } catch { }
                List.Remove(pr);
                retired.Add(pr);
            }
        }

        /// <summary>A change of the people: stops the runners it affects, writes it, then brings the runners in line with the
        /// settings as they are now (the new ones, or the old ones if writing failed). false = not written.</summary>
        public bool Commit(AppSettings s, Func<PersonRunner, bool> affected, Func<bool> write)
        {
            Stop(affected);
            bool ok = false;
            try { ok = write(); }
            finally { Sync(s); }
            return ok;
        }

        /// <summary>Brings the runners in line with s: unchanged ones stay (renamed, reordered, rebound to the committed
        /// settings), the rest are stopped, then the missing ones are made and started.</summary>
        public void Sync(AppSettings s)
        {
            var wanted = s.MultiEnabled ? s.People.Where(x => x.Enabled && !string.IsNullOrEmpty(x.Source)).ToList() : new List<PersonConfig>();
            var kept = new Dictionary<PersonConfig, PersonRunner>();
            var old = List.ToList();
            foreach (var p in wanted)
            {
                var k = old.FirstOrDefault(pr => Keeps(pr, p));
                if (k != null) { old.Remove(k); kept[p] = k; }
            }
            // first everything that goes is stopped, so no two engines ever hold the same history
            foreach (var pr in old)
            {
                try { pr.Retire(); } catch { }
                try { pr.Engine.Stop(); } catch { }
                List.Remove(pr);
                retired.Add(pr);
            }
            var next = new List<PersonRunner>();
            var made = new List<PersonRunner>();
            foreach (var p in wanted)
            {
                PersonRunner pr;
                if (kept.TryGetValue(p, out pr)) { pr.Rebind(p, s); next.Add(pr); continue; }
                pr = Make(p);
                var from = retired.LastOrDefault(x => Continues(x.P, p));
                if (from != null) { pr.Alarms.TakeOver(from.Alarms); Retarget(from.Alarms, pr.Alarms); }
                var me = pr;
                pr.Alarms.Fired += (t, r) => { if (List.Contains(me)) Fired(me, t, r); };
                next.Add(pr); made.Add(pr);
            }
            retired.Clear();
            List.Clear();
            List.AddRange(next);
            foreach (var pr in made) Start(pr);
        }
    }
}
