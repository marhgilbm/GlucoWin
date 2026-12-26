// RC3 (independent review NO-GO on v2.10.9 RC2): the patient a LibreLinkUp or Medtrum connection binds automatically must
// never be lost by a People save planned before the binding, never be used before it is on disk, and never be changed by a
// stopped or replaced connection. Synthetic accounts and patients only, the test run's temporary data folder, no network.
// Orderings are forced with gates in the pretend provider and the settings lock, never with timing sleeps.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        const string PbA = "pat-anna-7f3", PbB = "pat-bea-9q2", PbC = "pat-cy-4k8";
        const int PbMgA = 111, PbMgB = 222, PbMgC = 64;
        static long pbNow;

        static int PbMg(string pid) { return pid == PbA ? PbMgA : pid == PbB ? PbMgB : pid == PbC ? PbMgC : 150; }

        /// <summary>A pretend LibreLinkUp or Medtrum account. The production ResolvePatient chooses the patient; every patient a
        /// reading is requested for is recorded; a fetch can be held at a gate after its patient was resolved.</summary>
        sealed class PbSrc : Source
        {
            public bool Med;
            readonly object l = new object();
            Dictionary<string, string> patients = new Dictionary<string, string>();
            readonly List<string> requests = new List<string>();
            int fetches;
            /// <summary>Set when a fetch has resolved its patient (it then waits at Release).</summary>
            public readonly ManualResetEventSlim Entered = new ManualResetEventSlim(false);
            public readonly ManualResetEventSlim Release = new ManualResetEventSlim(true);
            /// <summary>Set when a held fetch was released and returns to the engine.</summary>
            public readonly ManualResetEventSlim Returning = new ManualResetEventSlim(false);
            /// <summary>LibreLinkUp: the session each fetch renews (saved through the poll's copy, as the real source does).</summary>
            public string Session;
            public override string Name { get { return Med ? "medtrum" : "libre"; } }
            public void Only(params string[] ids) { lock (l) patients = ids.ToDictionary(x => x, x => x); }
            public List<string> Requests { get { lock (l) return requests.ToList(); } }
            public int Fetches { get { lock (l) return fetches; } }
            public void Hold() { Entered.Reset(); Returning.Reset(); Release.Reset(); }
            public override Dictionary<string, string> GetPatients(AppSettings s) { lock (l) return new Dictionary<string, string>(patients); }
            public override Reading Fetch(AppSettings s, DataStore st)
            {
                Dictionary<string, string> ps;
                lock (l) { fetches++; ps = new Dictionary<string, string>(patients); }
                if (!Med && Session != null) { s.LibreStateEnc = Crypto.Protect(Session); s.Save(); }
                string pid = Med ? ResolvePatient(s.MedPatientId, s.MedBoundEnc, ps, b => { s.MedBoundEnc = b; s.Save(); }, s.CopyWaits)
                                 : ResolvePatient(s.LibrePatientId, s.LibreBoundEnc, ps, b => { s.LibreBoundEnc = b; s.Save(); }, s.CopyWaits);
                Entered.Set();
                if (!Release.Wait(15000)) throw new TimeoutException("test gate never released");
                Returning.Set();
                if (BoundNow) return null; // as the real sources: the binding is saved before any reading (GW-20)
                if (pid == null) { LastError = Med ? NoPatient(s.MedPatientId, s.MedBoundEnc) : NoPatient(s.LibrePatientId, s.LibreBoundEnc); return null; }
                lock (l) requests.Add(pid);
                return new Reading { Time = Gl.Now() - 60000, Mgdl = PbMg(pid), Rate = 0, Source = Name };
            }
        }

        /// <summary>Main settings with followed people and their runners, wired as MainForm.MakeRunner wires them: readings
        /// shown, PhoneBox sends to each person's own key, alarms. Runners are not started: polls are run by the tests.</summary>
        sealed class PbFix
        {
            public bool Med;
            public AppSettings S;
            public readonly PeopleRoster Roster = new PeopleRoster();
            public readonly object RosterLock = new object();
            public readonly Dictionary<string, PbSrc> Src = new Dictionary<string, PbSrc>();
            /// <summary>"id:mg" of every reading shown (live when it arrived).</summary>
            public readonly List<string> News = new List<string>();
            /// <summary>"id:type:mg" of every alarm raised by a current runner.</summary>
            public readonly List<string> Alarms = new List<string>();
            public PbSrc SrcOf(string id) { PbSrc s; lock (Src) if (!Src.TryGetValue(id, out s)) { s = new PbSrc { Med = Med }; Src[id] = s; } return s; }
            public PersonRunner Of(string id) { lock (RosterLock) return Roster.List.FirstOrDefault(x => x.P.Id == id); }
            public List<string> NewsOf(string id) { lock (News) return News.Where(x => x.StartsWith(id + ":")).ToList(); }
            public void Done()
            {
                lock (Src) foreach (var s in Src.Values) s.Release.Set();
                lock (RosterLock) foreach (var pr in Roster.List.ToList()) try { pr.Engine.Stop(); } catch { }
            }
        }

        static PersonConfig PbPerson(bool med, string id, string name, string account)
        {
            var p = new PersonConfig { Id = id, Name = name, Enabled = true, UseAlarms = true };
            p.CopyFrom(Mp5Main(med));
            p.LibrePatientId = ""; p.MedPatientId = "";
            if (med) { p.MedUserEnc = Crypto.Protect(account); p.MedPassEnc = Crypto.Protect("pw-1"); }
            else { p.LibreUserEnc = Crypto.Protect(account); p.LibrePassEnc = Crypto.Protect("pw-1"); }
            return p;
        }

        static PbFix PbMake(bool med, params PersonConfig[] people)
        {
            foreach (var p in people) H6Gone(p.Id);
            var s = new AppSettings(); s.EnsureDefaults(); s.MultiEnabled = true; s.Source = "demo"; s.PhoneBoxEnabled = true;
            s.People = people.ToList();
            PhoneKeys.Assign(s);
            s.Save();
            return PbAttach(med, s);
        }

        /// <summary>The runners for settings s (made or read from disk), wired as MainForm.MakeRunner wires them.</summary>
        static PbFix PbAttach(bool med, AppSettings s)
        {
            var f = new PbFix { Med = med };
            f.S = s;
            var roster = f.Roster;
            roster.Start = pr => { };
            roster.Fired = (pr, t, r) => { lock (f.Alarms) f.Alarms.Add(pr.P.Id + ":" + t + ":" + r.Mgdl); };
            roster.Make = c =>
            {
                var pr = new PersonRunner(s, c);
                var src = f.SrcOf(c.Id);
                pr.Engine.SourceFactory = () => src;
                string key = PhoneKeys.KeyOf(c), id = c.Id;
                pr.Engine.NewValue += r =>
                {
                    if (!pr.Engine.IsLive(r)) return;
                    lock (f.News) f.News.Add(id + ":" + r.Mgdl);
                    PhoneBox.PushReading(s, r, key, pr.Name, () => pr.Engine.IsLive(r));
                };
                pr.Engine.NewValue += r =>
                {
                    bool current; lock (f.RosterLock) current = roster.Accepts(pr, r);
                    if (current && pr.P.UseAlarms) { pr.Sync(s); pr.Alarms.Check(r); }
                };
                return pr;
            };
            lock (f.RosterLock) roster.Sync(s);
            return f;
        }

        /// <summary>A People save as the People page builds it: copies of the committed people taken now (with the bound patient
        /// as it is now), edited; a person whose followed patient may change starts unbound and without a session, a new
        /// password drops the session (as ApplyPeople does).</summary>
        static List<PersonConfig> PbPlan(PbFix f, Action<List<PersonConfig>> edit)
        {
            var plan = f.S.People.Select(SourceIdentity.Clone).ToList();
            edit(plan);
            foreach (var c in plan)
            {
                var old = f.S.People.FirstOrDefault(x => x.Id == c.Id);
                var ch = old == null ? SourceChange.Identity : SourceIdentity.Compare(old, c);
                if (ch == SourceChange.Identity) { c.LibreBoundEnc = ""; c.MedBoundEnc = ""; c.LibreStateEnc = ""; }
                else if (ch == SourceChange.Credentials) c.LibreStateEnc = "";
            }
            return plan;
        }

        /// <summary>The production People commit (roster stop, atomic write, roster sync). during runs inside the write while
        /// the settings lock is held; afterWrite after the write, before the runners are brought in line.</summary>
        static bool PbCommit(PbFix f, List<PersonConfig> plan, Action during, Action afterWrite)
        {
            lock (f.RosterLock)
                return f.Roster.Commit(f.S, PeopleRoster.ChangedBy(plan, true), () =>
                {
                    bool ok = f.S.CommitSource(() => { Pages.PeopleChange(f.S, plan)(); if (during != null) during(); });
                    if (afterWrite != null) afterWrite();
                    return ok;
                });
        }

        sealed class PbPoll
        {
            public Thread T;
            public Exception Error;
            public bool Join() { return T.Join(15000); }
        }

        /// <summary>One real poll of the runner on another thread (as its poll thread would).</summary>
        static PbPoll PbBg(PersonRunner pr) { return PbBg(pr.Engine); }

        static PbPoll PbBg(Engine e)
        {
            var p = new PbPoll();
            p.T = new Thread(() => { try { e.Poll(); } catch (Exception ex) { p.Error = ex; } }) { IsBackground = true, Name = "rc3-poll" };
            p.T.Start();
            return p;
        }

        /// <summary>Lets a held fetch go on and waits until its poll has finished, or is blocked waiting for the settings lock
        /// (the caller holds it). false: neither within 10 s.</summary>
        static bool PbLetGoUntilBlocked(PbSrc src, PbPoll p)
        {
            src.Release.Set();
            if (!src.Returning.Wait(10000)) return false;
            var until = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < until)
            {
                if (!p.T.IsAlive) return true;
                if ((p.T.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0) return true;
                Thread.Sleep(1);
            }
            return false;
        }

        static AppSettings PbDiskSettings() { return Json.De<AppSettings>(File.ReadAllText(AppSettings.FilePath)); }
        static PersonConfig PbDisk(string id) { var d = PbDiskSettings(); return d.People == null ? null : d.People.FirstOrDefault(x => x.Id == id); }
        static string PbBound(bool med, PersonConfig p) { return p == null ? null : Crypto.Unprotect(med ? p.MedBoundEnc : p.LibreBoundEnc); }
        static string PbBound(bool med, AppSettings s) { return Crypto.Unprotect(med ? s.MedBoundEnc : s.LibreBoundEnc); }
        static string PbDiskBound(bool med, string id) { return PbBound(med, PbDisk(id)); }
        static List<int> PbRows(PersonRunner pr) { return PbRows(pr.Engine); }
        static List<int> PbRows(Engine e) { return e.Store.Range(0, long.MaxValue).Select(v => v.Mgdl).ToList(); }
        static string PbList<T>(IEnumerable<T> x) { return "[" + string.Join(",", x) + "]"; }

        /// <summary>GlucoWin restarted: the settings read from disk again, a fresh runner for the person on the same history.</summary>
        static PersonRunner PbRestart(string id, PbSrc src, out AppSettings back)
        {
            back = AppSettings.Load();
            var bp = back.People.First(x => x.Id == id);
            var pr = new PersonRunner(back, bp);
            pr.Engine.SourceFactory = () => src;
            return pr;
        }

        /// <summary>One poll, then the PhoneBox sends it queued are dispatched (a send goes only while its reading is still the
        /// current one, so the next poll must not replace it first).</summary>
        static void PbP(PersonRunner pr) { pr.Engine.Poll(); WaitFor(() => PhoneBox.Queued == 0, 3000); }

        static string PbProvider(bool med) { return med ? "Medtrum" : "LibreLinkUp"; }

        // ---------------------------------------------------------------------------------------------------------------

        /// <summary>RC3-T1. The independent probe's exact orderings, both providers. Would fail if a People save planned before
        /// the first binding poll erased the binding on disk (RC2: B was bound and stored after a restart).</summary>
        static void Test_Binding_StalePeoplePlanCannotEraseFirstBind()
        {
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                foreach (bool med in new[] { false, true })
                    foreach (bool race in new[] { false, true })
                    {
                        string w = "RC3-T1 " + PbProvider(med) + (race ? " (rename planned before the binding)" : " (control: bound before the plan)") + ": ";
                        string id = "pb1" + (med ? "m" : "l") + (race ? "r" : "c");
                        var f = PbMake(med, PbPerson(med, id, "Anna", "parent@example.test"));
                        try
                        {
                            var src = f.SrcOf(id); src.Only(PbA);
                            var pr = f.Of(id);
                            if (!race) pr.Engine.Poll();
                            var plan = PbPlan(f, l => l[0].Name = "Anna renamed");
                            if (race) pr.Engine.Poll();
                            Eq(PbA, PbDiskBound(med, id), w + "the binding poll saved A at once");
                            Eq(0, src.Requests.Count, w + "the binding poll took in no reading");
                            bool ok = PbCommit(f, plan, null, null);
                            Ok(ok && ReferenceEquals(f.Of(id), pr), w + "the rename is saved and the runner kept");
                            Eq(PbA, PbDiskBound(med, id), w + "A is still bound on disk after the older plan was saved");
                            Eq(PbA, PbBound(med, f.S.People[0]), w + "and in the committed settings");
                            f.S.TargetMax = 185; f.S.Save();
                            Eq(PbA, PbDiskBound(med, id), w + "and after another ordinary save");
                            pbNow += 300000; pr.Engine.Poll();
                            Ok(src.Requests.SequenceEqual(new[] { PbA }), w + "one reading of A requested " + PbList(src.Requests));
                            Ok(PbRows(pr).SequenceEqual(new[] { PbMgA }), w + "one row of A in the history " + PbList(PbRows(pr)));
                            f.Done();
                            // GlucoWin restarts; only B is on the account now
                            pbNow += 300000;
                            AppSettings back;
                            var srcB = new PbSrc { Med = med }; srcB.Only(PbB);
                            var r2 = PbRestart(id, srcB, out back);
                            r2.Engine.Poll(); r2.Engine.Poll();
                            Eq(0, srcB.Requests.Count, w + "after a restart B is never requested");
                            Ok(PbRows(r2).SequenceEqual(new[] { PbMgA }), w + "and nothing is added to A's history " + PbList(PbRows(r2)));
                            Ok(r2.Engine.LastError.Length > 0, w + "it says why (" + r2.Engine.LastError + ")");
                            Eq(PbA, PbDiskBound(med, id), w + "A stays bound on disk");
                            r2.Engine.Stop();
                            // A comes back
                            pbNow += 300000;
                            var srcA = new PbSrc { Med = med }; srcA.Only(PbA);
                            var r3 = PbRestart(id, srcA, out back);
                            r3.Engine.Poll();
                            Ok(srcA.Requests.SequenceEqual(new[] { PbA }), w + "A available again: A is read at once");
                            Ok(PbRows(r3).SequenceEqual(new[] { PbMgA, PbMgA }), w + "and continues A's history " + PbList(PbRows(r3)));
                            r3.Engine.Stop();
                        }
                        finally { f.Done(); H6Gone(id); }
                    }
            }
            finally { H6Reset(); }
        }

        /// <summary>RC3-T2. A real poll that binds A ends before the commit (after the plan was made), while the new list is
        /// being written (settings lock held), between the write and the roster sync, or after the runners were rebound; with a
        /// rename, a reorder, an added person, an unrelated person removed, and two people with the same name. Would fail if the
        /// binding were lost, went to another person, or a poll deadlocked against the save.</summary>
        static void Test_Binding_PollDuringCommitAndRebind()
        {
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                string[] orders = { "plan", "during", "between", "after" };
                string[] changes = { "rename", "reorder", "add", "remove-other", "same-name" };
                const string a = "pb2a", b = "pb2b", c = "pb2c";
                foreach (bool med in new[] { false, true })
                    foreach (var order in orders)
                        foreach (var change in changes)
                        {
                            string w = "RC3-T2 " + PbProvider(med) + ", poll ends " + order + ", " + change + ": ";
                            var f = PbMake(med, PbPerson(med, a, "Anna", "anna@example.test"), PbPerson(med, b, "Ben", "ben@example.test"));
                            H6Gone(c);
                            try
                            {
                                var src = f.SrcOf(a); src.Only(PbA);
                                f.SrcOf(b).Only(PbB);
                                var pr = f.Of(a);
                                src.Hold();
                                var poll = PbBg(pr);
                                Ok(src.Entered.Wait(10000), w + "setup: the binding poll reached the provider");
                                string ch = change;
                                var plan = PbPlan(f, l =>
                                {
                                    if (ch == "rename") l.First(x => x.Id == a).Name = "Anna 2";
                                    else if (ch == "reorder") l.Reverse();
                                    else if (ch == "add") l.Add(PbPerson(med, c, "Cy", "cy@example.test"));
                                    else if (ch == "remove-other") l.RemoveAll(x => x.Id == b);
                                    else l.First(x => x.Id == b).Name = "Anna";
                                });
                                bool ok, blocked = true;
                                if (order == "plan") { src.Release.Set(); Ok(poll.Join(), w + "setup: the poll ended before the save"); ok = PbCommit(f, plan, null, null); }
                                else if (order == "during") ok = PbCommit(f, plan, () => blocked = PbLetGoUntilBlocked(src, poll), null);
                                else if (order == "between") ok = PbCommit(f, plan, null, () => { src.Release.Set(); blocked = poll.Join(); });
                                else { ok = PbCommit(f, plan, null, null); src.Release.Set(); }
                                Ok(blocked, w + "setup: the poll ended at the intended point");
                                Ok(poll.Join() && poll.Error == null, w + "the poll ended without error or deadlock" + (poll.Error != null ? " (" + poll.Error.Message + ")" : ""));
                                Ok(ok, w + "the save succeeded");
                                var run = f.Of(a);
                                Ok(ReferenceEquals(run, pr), w + "Anna's runner was kept");
                                Eq(PbA, PbDiskBound(med, a), w + "A is bound to Anna's ID on disk");
                                Eq(PbA, PbBound(med, f.S.People.First(x => x.Id == a)), w + "and in the committed settings");
                                Ok(string.IsNullOrEmpty(PbDiskBound(med, b)), w + "Ben is bound to no one");
                                if (change == "add") Ok(string.IsNullOrEmpty(PbDiskBound(med, c)), w + "the added person is bound to no one");
                                f.S.Save();
                                Eq(PbA, PbDiskBound(med, a), w + "an ordinary save keeps it");
                                pbNow += 300000; run.Engine.Poll();
                                Ok(src.Requests.SequenceEqual(new[] { PbA }) && PbRows(run).SequenceEqual(new[] { PbMgA }),
                                    w + "Anna's next poll takes in one reading of A " + PbList(src.Requests) + " " + PbList(PbRows(run)));
                                f.Done();
                                pbNow += 300000;
                                AppSettings back;
                                var srcB = new PbSrc { Med = med }; srcB.Only(PbB);
                                var r2 = PbRestart(a, srcB, out back);
                                r2.Engine.Poll(); r2.Engine.Poll();
                                Ok(srcB.Requests.Count == 0 && PbRows(r2).SequenceEqual(new[] { PbMgA }), w + "restarted with only B: B is never taken in " + PbList(PbRows(r2)));
                                r2.Engine.Stop();
                            }
                            finally { f.Done(); H6Gone(a, b, c); }
                        }
            }
            finally { H6Reset(); }
        }

        /// <summary>RC3-T3. Would fail if a binding that could not be written to disk let readings in (current value, history,
        /// alarms, PhoneBox), if a failed write let a different patient be bound on retry, or if a retry with a working disk did
        /// not save A and take in one reading. Main person and another person; also a People save that fails.</summary>
        static void Test_Binding_FirstWriteFailureBlocksIngestion()
        {
            var sent = new List<string>();
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                PhoneBox.SendHook = (p, j) => { lock (sent) sent.Add(p + " " + j); };
                foreach (bool med in new[] { false, true })
                {
                    string w = "RC3-T3 " + PbProvider(med) + ", another person: ";
                    string id = "pb3" + (med ? "m" : "l"), id2 = id + "x";
                    var f = PbMake(med, PbPerson(med, id, "Anna", "anna@example.test"), PbPerson(med, id2, "Bea", "bea@example.test"));
                    lock (sent) sent.Clear();
                    try
                    {
                        var hi = f.S.Alarm(AlarmTypes.High); hi.Enabled = true; hi.Threshold = 100; // A's 111 would alarm
                        var src = f.SrcOf(id); src.Only(PbA);
                        var pr = f.Of(id);
                        string key = PhoneKeys.KeyOf(f.S.People[0]);
                        AppSettings.ForceSaveFailure = true;
                        try { for (int i = 0; i < 3; i++) { pbNow += 300000; PbP(pr); } }
                        finally { AppSettings.ForceSaveFailure = false; }
                        Eq(0, src.Requests.Count, w + "no reading is requested while the binding is not on disk");
                        Eq(1, src.Fetches, w + "the account is not asked again until the binding is saved");
                        Eq(0, PbRows(pr).Count, w + "nothing in the history");
                        Ok(pr.Engine.Store.Current == null, w + "no current value");
                        Eq(0, f.NewsOf(id).Count, w + "nothing shown");
                        lock (f.Alarms) Eq(0, f.Alarms.Count, w + "no alarm");
                        WaitFor(() => PhoneBox.Queued == 0, 3000);
                        lock (sent) Eq(0, sent.Count, w + "nothing sent to PhoneBox");
                        Ok(string.IsNullOrEmpty(PbDiskBound(med, id)), w + "nothing bound on disk");
                        Ok(pr.Engine.LastError.Length > 0, w + "it says so (" + pr.Engine.LastError + ")");
                        // meanwhile A left the account and B is its only patient: the retry saves A (never B) and reads nothing
                        src.Only(PbB);
                        pbNow += 300000; PbP(pr);
                        Eq(PbA, PbDiskBound(med, id), w + "the retry saves A, the patient it bound, never the new only patient");
                        Eq(0, src.Requests.Count, w + "and B is not read");
                        src.Only(PbA);
                        pbNow += 300000; PbP(pr);
                        Ok(src.Requests.SequenceEqual(new[] { PbA }) && PbRows(pr).SequenceEqual(new[] { PbMgA }), w + "A back: one reading of A " + PbList(PbRows(pr)));
                        Ok(f.NewsOf(id).SequenceEqual(new[] { id + ":" + PbMgA }), w + "shown once " + PbList(f.NewsOf(id)));
                        lock (f.Alarms) Ok(f.Alarms.SequenceEqual(new[] { id + ":" + AlarmTypes.High + ":" + PbMgA }), w + "its alarm once " + PbList(f.Alarms));
                        WaitFor(() => PhoneBox.Queued == 0, 3000);
                        lock (sent) Ok(sent.Count == 1 && sent[0].StartsWith("/api/push/" + key + " "), w + "sent once, to Anna's own key " + PbList(sent.Select(x => x.Split(' ')[0])));

                        // a People save that fails, then succeeds: A stays bound
                        var plan = PbPlan(f, l => l[0].Name = "Anna 2");
                        AppSettings.ForceSaveFailure = true;
                        bool ok;
                        try { ok = PbCommit(f, plan, null, null); }
                        finally { AppSettings.ForceSaveFailure = false; }
                        Ok(!ok, w + "setup: the People save fails");
                        Eq(PbA, PbDiskBound(med, id), w + "after the failed save A is bound on disk");
                        Eq(PbA, PbBound(med, f.S.People.First(x => x.Id == id)), w + "and in memory");
                        Ok(PbCommit(f, PbPlan(f, l => l[0].Name = "Anna 2"), null, null), w + "the retry saves");
                        Eq(PbA, PbDiskBound(med, id), w + "A still bound after the retry");
                        pbNow += 300000; f.Of(id).Engine.Poll();
                        Ok(src.Requests.SequenceEqual(new[] { PbA, PbA }), w + "and A is read on " + PbList(src.Requests));

                        // the binding poll ends during a People save that fails (the write fails for both)
                        var src2 = f.SrcOf(id2); src2.Only(PbB);
                        var pr2 = f.Of(id2);
                        src2.Hold();
                        var poll = PbBg(pr2);
                        Ok(src2.Entered.Wait(10000), w + "setup: Bea's binding poll reached the provider");
                        var plan2 = PbPlan(f, l => l.First(x => x.Id == id2).Name = "Bea 2");
                        bool blocked = false;
                        AppSettings.ForceSaveFailure = true;
                        try
                        {
                            ok = PbCommit(f, plan2, () => blocked = PbLetGoUntilBlocked(src2, poll), null);
                            Ok(poll.Join() && poll.Error == null, w + "Bea's poll ended (no deadlock)");
                        }
                        finally { AppSettings.ForceSaveFailure = false; }
                        Ok(!ok && blocked, w + "setup: the save failed while the poll waited for it");
                        Ok(string.IsNullOrEmpty(PbDiskBound(med, id2)), w + "Bea: nothing bound on disk");
                        Eq(0, PbRows(f.Of(id2)).Count, w + "Bea: nothing taken in");
                        pbNow += 300000; f.Of(id2).Engine.Poll();
                        Eq(PbB, PbDiskBound(med, id2), w + "Bea: the next poll saves her patient");
                        Ok(src2.Requests.SequenceEqual(new[] { PbB }) && PbRows(f.Of(id2)).SequenceEqual(new[] { PbMgB }), w + "and takes in one reading " + PbList(PbRows(f.Of(id2))));
                        Eq(PbA, PbDiskBound(med, id), w + "Anna's binding untouched");
                    }
                    finally { f.Done(); H6Gone(id, id2); }

                    // the main person
                    string wm = "RC3-T3 " + PbProvider(med) + ", main person: ";
                    string mid = "pb3main" + (med ? "m" : "l");
                    H6Gone(mid);
                    var ms = Mp5Main(med); ms.SaveHook = null; ms.MultiEnabled = false; ms.LibrePatientId = ""; ms.MedPatientId = ""; ms.MainHistoryId = mid;
                    var mhi = ms.Alarm(AlarmTypes.High); mhi.Enabled = true; mhi.Threshold = 100;
                    ms.Save();
                    var e = new Engine(ms);
                    try
                    {
                        var msrc = new PbSrc { Med = med }; msrc.Only(PbA);
                        e.SourceFactory = () => msrc;
                        var mnews = new List<int>();
                        var malarms = new AlarmManager(ms);
                        var mfired = new List<string>();
                        malarms.Fired += (t, r) => mfired.Add(t);
                        e.NewValue += r => { if (e.IsLive(r)) { mnews.Add(r.Mgdl); malarms.Check(r); } };
                        AppSettings.ForceSaveFailure = true;
                        try { for (int i = 0; i < 3; i++) { pbNow += 300000; e.Poll(); } }
                        finally { AppSettings.ForceSaveFailure = false; }
                        Eq(0, msrc.Requests.Count, wm + "no reading is requested while the binding is not on disk");
                        Eq(1, msrc.Fetches, wm + "the account is not asked again until the binding is saved");
                        Ok(PbRows(e).Count == 0 && e.Store.Current == null && mnews.Count == 0 && mfired.Count == 0, wm + "nothing stored, shown or alarmed");
                        Ok(string.IsNullOrEmpty(PbBound(med, PbDiskSettings())), wm + "nothing bound on disk");
                        Ok(e.LastError.Length > 0, wm + "it says so (" + e.LastError + ")");
                        msrc.Only(PbB);
                        pbNow += 300000; e.Poll();
                        Eq(PbA, PbBound(med, PbDiskSettings()), wm + "the retry saves A, never the new only patient");
                        Eq(0, msrc.Requests.Count, wm + "and B is not read");
                        msrc.Only(PbA);
                        pbNow += 300000; e.Poll();
                        Ok(msrc.Requests.SequenceEqual(new[] { PbA }) && PbRows(e).SequenceEqual(new[] { PbMgA }) && mnews.SequenceEqual(new[] { PbMgA }),
                            wm + "A back: one reading of A, shown once " + PbList(PbRows(e)));
                        Ok(mfired.SequenceEqual(new[] { AlarmTypes.High }), wm + "its alarm once " + PbList(mfired));
                    }
                    finally { try { e.Stop(); } catch { } H6Gone(mid); }
                }
            }
            finally { PhoneBox.SendHook = null; H6Reset(); }
        }

        /// <summary>RC3-T4. A poll of a connection that a save stops or replaces ends after the save: binding A and renewing a
        /// session, or with a reading of the already bound A. Would fail if it changed the new connection's settings, session,
        /// binding or history, or showed, alarmed or sent anything. Turned off, removed, account, region, provider, explicit
        /// patient, the same ID reused for someone else, and A -> B -> A.</summary>
        static void Test_Binding_RetiredPollCannotMutateReplacement()
        {
            var sent = new List<string>();
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                PhoneBox.SendHook = (p, j) => { lock (sent) sent.Add(p); };
                string[] kases = { "disable", "delete", "account", "region", "provider", "patient", "id-reuse", "a-b-a" };
                const string id = "pb4";
                foreach (bool med in new[] { false, true })
                    foreach (bool bindFirst in new[] { false, true })
                        foreach (var kase in kases)
                        {
                            string w = "RC3-T4 " + PbProvider(med) + ", " + kase + (bindFirst ? ", delayed reading: " : ", delayed binding: ");
                            var f = PbMake(med, PbPerson(med, id, "Anna", "anna@example.test"));
                            lock (sent) sent.Clear();
                            try
                            {
                                var src = f.SrcOf(id); src.Only(PbA);
                                var old = f.Of(id);
                                if (bindFirst) { old.Engine.Poll(); Eq(PbA, PbDiskBound(med, id), w + "setup: A bound"); }
                                int rowsBefore = PbRows(old).Count;
                                src.Session = "old-session";
                                src.Hold();
                                var poll = PbBg(old);
                                Ok(src.Entered.Wait(10000), w + "setup: the old poll reached the provider");
                                string k = kase;
                                Action<List<PersonConfig>> edit = l =>
                                {
                                    var x = l.FirstOrDefault(y => y.Id == id);
                                    switch (k)
                                    {
                                        case "disable": x.Enabled = false; break;
                                        case "delete": l.Remove(x); break;
                                        case "account": case "a-b-a":
                                            if (med) x.MedUserEnc = Crypto.Protect("other@example.test"); else x.LibreUserEnc = Crypto.Protect("other@example.test"); break;
                                        case "region": if (med) x.MedTld = "us"; else x.LibreTld = "us"; break;
                                        case "provider":
                                            x.Source = med ? "libre" : "medtrum";
                                            if (med) { x.LibreUserEnc = Crypto.Protect("anna@example.test"); x.LibreTld = "eu"; }
                                            else { x.MedUserEnc = Crypto.Protect("anna@example.test"); x.MedTld = "eu"; x.MedUnit = "mgdl"; }
                                            break;
                                        case "patient": if (med) x.MedPatientId = PbB; else x.LibrePatientId = PbB; break;
                                        case "id-reuse": l.Remove(x); l.Add(PbPerson(med, id, "Bea", "bea@example.test")); break;
                                    }
                                };
                                Ok(PbCommit(f, PbPlan(f, edit), null, null), w + "setup: the change is saved");
                                if (kase == "a-b-a")
                                    Ok(PbCommit(f, PbPlan(f, l => { var x = l.First(y => y.Id == id); if (med) x.MedUserEnc = Crypto.Protect("anna@example.test"); else x.LibreUserEnc = Crypto.Protect("anna@example.test"); }), null, null),
                                        w + "setup: and changed back to the first account");
                                var repl = f.Of(id);
                                var replSession = repl == null ? null : repl.Ps.LibreStateEnc;
                                src.Release.Set();
                                Ok(poll.Join() && poll.Error == null, w + "the old poll ended without error");
                                Ok(!old.Engine.Running && (repl == null || !ReferenceEquals(repl, old)), w + "setup: the old runner was stopped");
                                var disk = PbDisk(id);
                                if (disk != null)
                                {
                                    // turning a person off keeps their identity, so a binding saved before (delayed reading) stays; otherwise none
                                    string keep = bindFirst && kase == "disable" ? PbA : "";
                                    Eq(keep, PbBound(med, disk), w + "the saved connection is not bound by the old poll");
                                    Ok(Crypto.Unprotect(disk.LibreStateEnc) != "old-session", w + "and has no session from the old connection");
                                }
                                var mem = f.S.People.FirstOrDefault(x => x.Id == id);
                                if (mem != null) Ok(PbBound(med, mem) == (bindFirst && kase == "disable" ? PbA : "") && Crypto.Unprotect(mem.LibreStateEnc) != "old-session", w + "nor the committed settings in memory");
                                if (repl != null)
                                {
                                    Ok(string.IsNullOrEmpty(PbBound(med, repl.Ps)) && repl.Ps.LibreStateEnc == replSession, w + "nor the new runner's settings");
                                    Eq(0, PbRows(repl).Count, w + "nor its history");
                                    Ok(repl.Engine.Store.Current == null, w + "nor its current value");
                                }
                                Eq(rowsBefore, PbRows(old).Count, w + "the old history gets nothing");
                                Eq(0, f.NewsOf(id).Count, w + "nothing shown");
                                lock (f.Alarms) Eq(0, f.Alarms.Count, w + "no alarm");
                                WaitFor(() => PhoneBox.Queued == 0, 3000);
                                lock (sent) Eq(0, sent.Count, w + "nothing sent");
                            }
                            finally { f.Done(); H6Gone(id); }
                        }
            }
            finally { PhoneBox.SendHook = null; H6Reset(); }
        }

        /// <summary>RC3-T4b. The narrowest window: a stopped connection's poll has already passed the engine's own checks and
        /// waits for the settings lock to save the patient it bound; meanwhile the person is changed and changed back (A -> B
        /// -> A), or turned off and on again, so the saved person follows the same account again. Would fail if that stopped
        /// connection's late write reached the new connection (only the runner being retired under the lock prevents it).
        /// Also the store operation itself: a committed binding is never replaced by a runner proposing another patient.</summary>
        static void Test_Binding_RetiredWriteWaitingForLock()
        {
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                const string id = "pb4b";
                foreach (bool med in new[] { false, true })
                    foreach (var kase in new[] { "a-b-a", "off-on" })
                    {
                        string w = "RC3-T4b " + PbProvider(med) + ", " + kase + ": ";
                        var f = PbMake(med, PbPerson(med, id, "Anna", "anna@example.test"));
                        try
                        {
                            var src = f.SrcOf(id); src.Only(PbA); src.Session = "old-session";
                            var old = f.Of(id);
                            src.Hold();
                            var poll = PbBg(old);
                            Ok(src.Entered.Wait(10000), w + "setup: the old poll reached the provider");
                            bool waiting = false, c1 = false, c2 = false;
                            f.S.UnderSaveLock(() =>
                            {
                                waiting = PbLetGoUntilBlocked(src, poll) && poll.T.IsAlive; // its write now waits for this lock
                                string k = kase;
                                c1 = PbCommit(f, PbPlan(f, l =>
                                {
                                    var x = l[0];
                                    if (k == "off-on") x.Enabled = false;
                                    else if (med) x.MedUserEnc = Crypto.Protect("other@example.test"); else x.LibreUserEnc = Crypto.Protect("other@example.test");
                                }), null, null);
                                c2 = PbCommit(f, PbPlan(f, l =>
                                {
                                    var x = l[0];
                                    if (k == "off-on") x.Enabled = true;
                                    else if (med) x.MedUserEnc = Crypto.Protect("anna@example.test"); else x.LibreUserEnc = Crypto.Protect("anna@example.test");
                                }), null, null);
                            });
                            Ok(waiting && c1 && c2, w + "setup: the old poll's write waited while both saves were made");
                            Ok(poll.Join() && poll.Error == null, w + "the old poll ended without error");
                            var repl = f.Of(id);
                            Ok(repl != null && !ReferenceEquals(repl, old) && !old.Engine.Running, w + "setup: a new connection replaced the old one");
                            Ok(string.IsNullOrEmpty(PbDiskBound(med, id)), w + "the old poll's patient never reached the saved person");
                            Ok(Crypto.Unprotect(PbDisk(id).LibreStateEnc) != "old-session", w + "nor its session");
                            Ok(string.IsNullOrEmpty(PbBound(med, f.S.People[0])) && string.IsNullOrEmpty(PbBound(med, repl.Ps)), w + "nor the settings in memory or the new runner");
                            // the new connection binds for itself
                            src.Session = null;
                            pbNow += 300000; repl.Engine.Poll(); repl.Engine.Poll();
                            Ok(PbDiskBound(med, id) == PbA && PbRows(repl).SequenceEqual(new[] { PbMgA }), w + "the new connection binds and reads on its own " + PbList(PbRows(repl)));
                        }
                        finally { f.Done(); H6Gone(id); }
                    }

                // the store operation: a committed binding is never replaced, and the runner's copy takes the committed one
                foreach (bool med in new[] { false, true })
                {
                    string w = "RC3-T4b " + PbProvider(med) + ", store: ";
                    var f = PbMake(med, PbPerson(med, id, "Anna", "anna@example.test"));
                    try
                    {
                        var p = f.S.People[0];
                        if (med) p.MedBoundEnc = Crypto.Protect(PbA); else p.LibreBoundEnc = Crypto.Protect(PbA);
                        f.S.Save();
                        var ps = new AppSettings(); ps.EnsureDefaults(); p.ApplyTo(ps); ps.SaveHook = () => { };
                        if (med) ps.MedBoundEnc = Crypto.Protect(PbB); else ps.LibreBoundEnc = Crypto.Protect(PbB);
                        Ok(f.S.StorePersonSession(id, SourceIdentity.Key(p), () => true, ps), w + "setup: stored");
                        Eq(PbA, PbDiskBound(med, id), w + "the committed patient stays on disk");
                        Eq(PbA, PbBound(med, ps), w + "and the runner's copy is set to it");
                        Ok(!f.S.StorePersonSession(id, SourceIdentity.Key(p), () => false, ps), w + "a runner no longer current stores nothing");
                        Ok(!f.S.StorePersonSession("pb-unknown", SourceIdentity.Key(p), () => true, ps), w + "nor one whose person is not saved");
                        Ok(!f.S.StorePersonSession(id, "libre|eu|someone-else|", () => true, ps), w + "nor one following another account");
                    }
                    finally { f.Done(); H6Gone(id); }
                }
            }
            finally { H6Reset(); }
        }

        /// <summary>RC3-T5. With A bound, after a restart with no patient, only B, A and B, or only A, A alone is read. Would also
        /// fail if a binding that cannot be read made the account's only patient bound, if an explicit patient fell back to
        /// another one, if a copied account waiting for its choice fetched, or if an ordinary first setup no longer bound the
        /// only patient.</summary>
        static void Test_Binding_MissingPatientNeverFallsBack()
        {
            string again = "El paciente elegido ya no aparece en esta cuenta: el\u00edgelo otra vez en Fuente de datos (Buscar).";
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                foreach (bool med in new[] { false, true })
                {
                    string w = "RC3-T5 " + PbProvider(med) + ": ";
                    string id = "pb5" + (med ? "m" : "l");
                    var f = PbMake(med, PbPerson(med, id, "Anna", "anna@example.test"));
                    try
                    {
                        var src = f.SrcOf(id);
                        // first time, the account follows two patients: nothing is bound
                        src.Only(PbA, PbB);
                        f.Of(id).Engine.Poll();
                        Ok(string.IsNullOrEmpty(PbDiskBound(med, id)) && src.Requests.Count == 0, w + "first setup with two patients binds none");
                        // ordinary first setup: the only patient is bound, then read
                        src.Only(PbA);
                        f.Of(id).Engine.Poll(); f.Of(id).Engine.Poll();
                        Eq(PbA, PbDiskBound(med, id), w + "ordinary first setup binds the only patient");
                        Ok(src.Requests.SequenceEqual(new[] { PbA }), w + "and reads it " + PbList(src.Requests));
                        f.Done();
                        var cases = new[] { new string[0], new[] { PbB }, new[] { PbA, PbB }, new[] { PbA } };
                        int expected = 1;
                        foreach (var avail in cases)
                        {
                            string wc = w + "restart with " + PbList(avail) + ": ";
                            pbNow += 300000;
                            var s2 = new PbSrc { Med = med }; s2.Only(avail);
                            AppSettings back;
                            var r = PbRestart(id, s2, out back);
                            r.Engine.Poll(); r.Engine.Poll();
                            bool hasA = avail.Contains(PbA);
                            if (hasA) expected++;
                            Ok(s2.Requests.All(x => x == PbA) && s2.Requests.Count == (hasA ? 2 : 0), wc + "only A is ever read " + PbList(s2.Requests));
                            Eq(expected, PbRows(r).Count, wc + "rows");
                            Ok(PbRows(r).All(x => x == PbMgA), wc + "all of them A's");
                            if (!hasA) Eq(again, r.Engine.LastError, wc + "it asks to choose the patient again");
                            Eq(PbA, PbDiskBound(med, id), wc + "A stays bound on disk");
                            r.Engine.Stop();
                        }

                        // a binding that cannot be read (protected by another Windows account, damaged)
                        var raw = AppSettings.Load();
                        var rp = raw.People.First(x => x.Id == id);
                        if (med) rp.MedBoundEnc = "AQAAANCMnd8BFdERjHoAwE/Cl+sBAAAAdamaged"; else rp.LibreBoundEnc = "AQAAANCMnd8BFdERjHoAwE/Cl+sBAAAAdamaged";
                        raw.Save();
                        string unreadable = med ? PbDisk(id).MedBoundEnc : PbDisk(id).LibreBoundEnc;
                        var s3 = new PbSrc { Med = med }; s3.Only(PbB);
                        AppSettings b3;
                        var r3 = PbRestart(id, s3, out b3);
                        for (int i = 0; i < 3; i++) { pbNow += 300000; r3.Engine.Poll(); }
                        Eq(0, s3.Requests.Count, w + "unreadable binding: the only patient is not read");
                        Eq(unreadable, med ? PbDisk(id).MedBoundEnc : PbDisk(id).LibreBoundEnc, w + "unreadable binding: not replaced on disk");
                        Eq(unreadable, med ? r3.Ps.MedBoundEnc : r3.Ps.LibreBoundEnc, w + "unreadable binding: not replaced in memory");
                        Eq(again, r3.Engine.LastError, w + "unreadable binding: it asks to choose the patient");
                        r3.Engine.Stop();
                    }
                    finally { f.Done(); H6Gone(id); }

                    // an explicitly chosen patient never falls back
                    string ide = "pb5e" + (med ? "m" : "l");
                    var pe = PbPerson(med, ide, "Eve", "eve@example.test");
                    if (med) pe.MedPatientId = PbA; else pe.LibrePatientId = PbA;
                    var fe = PbMake(med, pe);
                    try
                    {
                        var se = fe.SrcOf(ide); se.Only(PbB);
                        for (int i = 0; i < 2; i++) { pbNow += 300000; fe.Of(ide).Engine.Poll(); }
                        Ok(se.Requests.Count == 0 && string.IsNullOrEmpty(PbDiskBound(med, ide)), w + "explicit A, only B: nothing read or bound");
                        se.Only(PbA, PbB);
                        pbNow += 300000; fe.Of(ide).Engine.Poll();
                        Ok(se.Requests.SequenceEqual(new[] { PbA }), w + "explicit A, A and B: A read " + PbList(se.Requests));
                    }
                    finally { fe.Done(); H6Gone(ide); }

                    // a copied account waiting for an explicit choice never fetches
                    string idc = "pb5c" + (med ? "m" : "l");
                    var pc = new PersonConfig { Id = idc, Name = "Kid", Enabled = true };
                    SourceIdentity.CopyMainAccount(pc, Mp5Main(med));
                    var fc = PbMake(med, pc);
                    try
                    {
                        var sc = fc.SrcOf(idc); sc.Only(PbA);
                        var rc = fc.Of(idc);
                        if (rc != null) { rc.Engine.Poll(); rc.Engine.Poll(); }
                        Ok(sc.Fetches == 0 && string.IsNullOrEmpty(PbDiskBound(med, idc)), w + "copied account waiting for its choice: nothing fetched or bound");
                    }
                    finally { fc.Done(); H6Gone(idc); }
                }
            }
            finally { H6Reset(); }
        }

        /// <summary>RC3-T6. Two people bind during one People save that also renames both and changes Ben's password; a session
        /// is renewed meanwhile. Would fail if a valid binding or current session were lost, a stopped connection's binding or
        /// session came back, identifiers or accounts were saved readable, histories mixed, or PhoneBox keys moved, through
        /// several restarts.</summary>
        static void Test_Binding_ConcurrentProfilesAndCredentials()
        {
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                foreach (bool med in new[] { false, true })
                {
                    string w = "RC3-T6 " + PbProvider(med) + ": ";
                    const string a = "pb6a", b = "pb6b";
                    var f = PbMake(med, PbPerson(med, a, "Anna", "anna@example.test"), PbPerson(med, b, "Ben", "ben@example.test"));
                    try
                    {
                        var keyA = PhoneKeys.KeyOf(f.S.People[0]); var keyB = PhoneKeys.KeyOf(f.S.People[1]);
                        var sa = f.SrcOf(a); sa.Only(PbA); sa.Session = "anna-s1";
                        var sb = f.SrcOf(b); sb.Only(PbB); sb.Session = "ben-s1";
                        var ra = f.Of(a); var rb = f.Of(b);
                        sa.Hold(); sb.Hold();
                        var pa = PbBg(ra); var pb = PbBg(rb);
                        Ok(sa.Entered.Wait(10000) && sb.Entered.Wait(10000), w + "setup: both binding polls reached their providers");
                        var plan = PbPlan(f, l =>
                        {
                            l[0].Name = "Anna 2"; l[1].Name = "Ben 2";
                            if (med) l[1].MedPassEnc = Crypto.Protect("pw-2"); else l[1].LibrePassEnc = Crypto.Protect("pw-2");
                        });
                        bool blocked = false;
                        bool ok = PbCommit(f, plan, () => blocked = PbLetGoUntilBlocked(sa, pa), null);
                        sb.Release.Set();
                        Ok(pa.Join() && pb.Join() && pa.Error == null && pb.Error == null, w + "both polls ended (no deadlock)");
                        Ok(ok && blocked, w + "the save succeeded with Anna's poll ending during it");
                        Ok(ReferenceEquals(f.Of(a), ra) && !ReferenceEquals(f.Of(b), rb) && !rb.Engine.Running, w + "Anna's runner kept, Ben's replaced (new password)");
                        Eq(PbA, PbDiskBound(med, a), w + "Anna's binding saved");
                        if (!med) Eq("anna-s1", Crypto.Unprotect(PbDisk(a).LibreStateEnc), w + "with her renewed session");
                        Ok(string.IsNullOrEmpty(PbDiskBound(med, b)), w + "Ben's stopped connection bound no one");
                        if (!med) Ok(Crypto.Unprotect(PbDisk(b).LibreStateEnc) == "", w + "and its session (old password) did not come back");
                        // Ben's new connection binds his patient itself
                        sb.Session = "ben-s2";
                        pbNow += 300000; f.Of(b).Engine.Poll(); f.Of(b).Engine.Poll();
                        Eq(PbB, PbDiskBound(med, b), w + "Ben's new connection binds B");
                        if (!med) Eq("ben-s2", Crypto.Unprotect(PbDisk(b).LibreStateEnc), w + "with the new session");
                        pbNow += 300000; f.Of(a).Engine.Poll();
                        Ok(PbRows(f.Of(a)).SequenceEqual(new[] { PbMgA }) && PbRows(f.Of(b)).SequenceEqual(new[] { PbMgB }), w + "separate histories " + PbList(PbRows(f.Of(a))) + " " + PbList(PbRows(f.Of(b))));
                        // a password-only change keeps the binding
                        var rb2 = f.Of(b);
                        Ok(PbCommit(f, PbPlan(f, l => { if (med) l[1].MedPassEnc = Crypto.Protect("pw-3"); else l[1].LibrePassEnc = Crypto.Protect("pw-3"); }), null, null), w + "a new password is saved");
                        Eq(PbB, PbDiskBound(med, b), w + "and keeps Ben's binding");
                        Eq(PbB, PbBound(med, f.Of(b).Ps), w + "in his new runner too");
                        sb.Only(PbC);
                        pbNow += 300000; f.Of(b).Engine.Poll(); f.Of(b).Engine.Poll();
                        Ok(sb.Requests.All(x => x == PbB), w + "so another only patient is never read for Ben " + PbList(sb.Requests));
                        f.Done();
                        // restarts: the same bindings, protected, separate histories, the same PhoneBox keys
                        for (int i = 0; i < 3; i++)
                        {
                            var back = AppSettings.Load();
                            var ba = back.People.First(x => x.Id == a); var bb = back.People.First(x => x.Id == b);
                            Ok(PbBound(med, ba) == PbA && PbBound(med, bb) == PbB, w + "restart " + (i + 1) + ": bindings kept");
                            Ok(PhoneKeys.KeyOf(ba) == keyA && PhoneKeys.KeyOf(bb) == keyB && keyA != keyB, w + "restart " + (i + 1) + ": PhoneBox keys kept");
                            Ok(ba.HistoryFile != bb.HistoryFile, w + "restart " + (i + 1) + ": separate history files");
                            back.Save();
                        }
                        string text = File.ReadAllText(AppSettings.FilePath);
                        Ok(!text.Contains(PbA) && !text.Contains(PbB) && !text.Contains("@example.test") && !text.Contains("anna-s1") && !text.Contains("ben-s2"),
                            w + "no patient ID, account or session is readable in settings.json");
                    }
                    finally { f.Done(); H6Gone(a, b); }
                }
            }
            finally { H6Reset(); }
        }

        /// <summary>RC3-T7. A People save is planned before Anna's and Ben's first polls bind A and C (the unsafe ordering),
        /// GlucoWin restarts, and then Anna's account has only B. Would fail if B appeared under Anna in the current value
        /// (what the dashboard, overlay and tray show), the history, the report statistics or the CSV export, raised an alarm or
        /// was sent to PhoneBox, or if Ben stopped receiving readings, sending to his own key or lost his alarm.</summary>
        static void Test_Binding_NoCrossPatientOutputs()
        {
            var sent = new List<string>();
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                PhoneBox.SendHook = (p, j) => { lock (sent) sent.Add(p + " " + j); };
                foreach (bool med in new[] { false, true })
                {
                    string w = "RC3-T7 " + PbProvider(med) + ": ";
                    const string a = "pb7a", b = "pb7b";
                    var f = PbMake(med, PbPerson(med, a, "Anna", "anna@example.test"), PbPerson(med, b, "Ben", "ben@example.test"));
                    PbFix g = null;
                    lock (sent) sent.Clear();
                    try
                    {
                        var hi = f.S.Alarm(AlarmTypes.High); hi.Enabled = true; hi.Threshold = 200; // B's 222 would alarm
                        var lo = f.S.Alarm(AlarmTypes.Low); lo.Enabled = true; lo.Threshold = 70;   // C's 64 alarms
                        f.S.Save();
                        string keyA = PhoneKeys.KeyOf(f.S.People[0]), keyB = PhoneKeys.KeyOf(f.S.People[1]);
                        f.SrcOf(a).Only(PbA); f.SrcOf(b).Only(PbC);
                        var plan = PbPlan(f, l => { l[0].Name = "Anna 2"; l[1].Name = "Ben 2"; }); // planned before the bindings
                        PbP(f.Of(a)); PbP(f.Of(b)); // the binding polls
                        Ok(PbCommit(f, plan, null, null), w + "setup: the older plan is saved");
                        pbNow += 300000; PbP(f.Of(a)); PbP(f.Of(b));
                        f.Done();
                        // GlucoWin restarts; Anna's account now has only B
                        g = PbAttach(med, AppSettings.Load());
                        var sa = g.SrcOf(a); sa.Only(PbB);
                        var sb = g.SrcOf(b); sb.Only(PbC);
                        for (int i = 0; i < 3; i++) { pbNow += 300000; PbP(g.Of(a)); PbP(g.Of(b)); }
                        var ra = g.Of(a); var rb = g.Of(b);
                        Ok(sa.Requests.Count == 0, w + "B is never requested for Anna " + PbList(sa.Requests));
                        Eq(PbA, PbDiskBound(med, a), w + "Anna stays bound to A");
                        Ok(PbRows(ra).SequenceEqual(new[] { PbMgA }), w + "Anna's history holds A only " + PbList(PbRows(ra)));
                        Ok(ra.Engine.Store.Current != null && ra.Engine.Store.Current.Mgdl == PbMgA, w + "Anna's current value (dashboard, overlay, tray) is A's");
                        Ok(ra.Engine.LastError.Length > 0, w + "Anna's connection says why nothing new comes (" + ra.Engine.LastError + ")");
                        var vals = ra.Engine.Store.Range(0, long.MaxValue);
                        var stats = ReportCalc.Statistics(vals, 0, pbNow, 70, 180, 300000);
                        Ok(stats != null && stats.Count == 1 && Math.Abs(stats.Avg - PbMgA) < 0.01, w + "Anna's report statistics use A only");
                        string csv = MainForm.BuildCsv(new List<KeyValuePair<string, List<GlucoseValue>>> { new KeyValuePair<string, List<GlucoseValue>>(PeopleNames.Pick(PeopleNames.Labels(g.S), a), vals) },
                            true, System.Globalization.CultureInfo.InvariantCulture);
                        Ok(csv.Contains("," + PbMgA + ","), w + "Anna's CSV export holds A's reading");
                        Ok(!csv.Contains(PbMgB.ToString()), w + "and never B's");
                        Ok(g.NewsOf(a).Count == 0, w + "nothing new shown for Anna after the restart " + PbList(g.NewsOf(a)));
                        lock (g.Alarms) Ok(!g.Alarms.Any(x => x.StartsWith(a + ":")), w + "no alarm for Anna " + PbList(g.Alarms));
                        Ok(!ra.Alarms.Active.Contains(AlarmTypes.High), w + "no high alarm in progress for Anna");
                        lock (sent)
                        {
                            Ok(!sent.Any(x => x.Contains(PbMgB.ToString())), w + "B is never sent to PhoneBox");
                            Eq(1, sent.Count(x => x.StartsWith("/api/push/" + keyA + " ")), w + "Anna's one A reading (before the restart) went to her own key");
                        }
                        // Ben is unaffected
                        Ok(PbRows(rb).Count == 4 && PbRows(rb).All(x => x == PbMgC), w + "Ben keeps receiving his readings " + PbList(PbRows(rb)));
                        Ok(rb.Alarms.Active.Contains(AlarmTypes.Low), w + "and his low alarm stays in progress");
                        lock (g.Alarms) Ok(g.Alarms.Any(x => x == b + ":" + AlarmTypes.Low + ":" + PbMgC), w + "it was raised for Ben");
                        lock (sent) Ok(sent.Count(x => x.StartsWith("/api/push/" + keyB + " ")) == 4, w + "Ben's readings go to his own key");
                        Ok(PbDiskBound(med, b) == PbC, w + "Ben stays bound to C");
                    }
                    finally { f.Done(); if (g != null) g.Done(); H6Gone(a, b); }
                }
            }
            finally { PhoneBox.SendHook = null; H6Reset(); }
        }

        /// <summary>RC3-T9 (main person). The main person's binding poll ends while a People save (of another person only) is
        /// being written; then A leaves the account and B is its only patient. Would fail if the main person's binding were
        /// dropped by the unrelated save (RC2: the next poll bound and read B for the main person).</summary>
        static void Test_Binding_MainPollDuringPeopleSave()
        {
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                foreach (bool med in new[] { false, true })
                    foreach (bool during in new[] { false, true })
                    {
                        string w = "RC3-T9 " + PbProvider(med) + (during ? ", ends during the People save: " : ", ends after it: ");
                        string mid = "pb9main", oid = "pb9o";
                        H6Gone(mid, oid);
                        var f = PbMake(med, PbPerson(med, oid, "Ben", "ben@example.test"));
                        // the main person follows their own account, automatic patient
                        var main = Mp5Main(med);
                        f.S.Source = main.Source; f.S.LibreUserEnc = main.LibreUserEnc; f.S.LibreTld = main.LibreTld; f.S.MedUserEnc = main.MedUserEnc;
                        f.S.MedTld = main.MedTld; f.S.MedUnit = main.MedUnit; f.S.LibrePatientId = ""; f.S.MedPatientId = ""; f.S.MainHistoryId = mid;
                        f.S.Save();
                        var e = new Engine(f.S);
                        try
                        {
                            var src = new PbSrc { Med = med }; src.Only(PbA);
                            e.SourceFactory = () => src;
                            src.Hold();
                            var poll = PbBg(e);
                            Ok(src.Entered.Wait(10000), w + "setup: the main binding poll reached the provider");
                            var plan = PbPlan(f, l => l[0].Name = "Ben 2");
                            bool blocked = true, ok;
                            if (during) ok = PbCommit(f, plan, () => blocked = PbLetGoUntilBlocked(src, poll), null);
                            else { ok = PbCommit(f, plan, null, null); src.Release.Set(); }
                            Ok(poll.Join() && poll.Error == null && blocked, w + "the poll ended where intended, no deadlock");
                            Ok(ok, w + "the People save succeeded");
                            Eq(PbA, PbBound(med, PbDiskSettings()), w + "the main person's binding A is on disk");
                            Eq(PbA, PbBound(med, f.S), w + "and in the settings");
                            src.Only(PbB);
                            for (int i = 0; i < 2; i++) { pbNow += 300000; e.Poll(); }
                            Eq(0, src.Requests.Count, w + "A gone, B the only patient: B is never read for the main person");
                            Eq(0, PbRows(e).Count, w + "nothing in the main history");
                            src.Only(PbA);
                            pbNow += 300000; e.Poll();
                            Ok(src.Requests.SequenceEqual(new[] { PbA }) && PbRows(e).SequenceEqual(new[] { PbMgA }), w + "A back: read " + PbList(PbRows(e)));
                        }
                        finally { try { e.Stop(); } catch { } f.Done(); H6Gone(mid, oid); }
                    }
            }
            finally { H6Reset(); }
        }

        /// <summary>RC3-T8. Every deterministic ordering repeated, then a fixed-seed stress run of concurrent polls of three
        /// people against People saves and ordinary saves. Would fail on a hang, an error, a patient bound to the wrong person,
        /// a reading in the wrong history, a duplicate reading, or growing threads or handles.</summary>
        static void Test_Binding_RepeatedInterleavings()
        {
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                int attempts = 0, errors = 0, timeouts = 0;
                string[] orders = { "plan", "during", "between", "after" };
                const string a = "pb8a";
                foreach (bool med in new[] { false, true })
                    for (int rep = 0; rep < 5; rep++)
                        foreach (var order in orders)
                        {
                            attempts++;
                            var f = PbMake(med, PbPerson(med, a, "Anna", "anna@example.test"));
                            try
                            {
                                var src = f.SrcOf(a); src.Only(PbA);
                                var pr = f.Of(a);
                                src.Hold();
                                var poll = PbBg(pr);
                                if (!src.Entered.Wait(10000)) timeouts++;
                                var plan = PbPlan(f, l => l[0].Name = "Anna " + rep);
                                bool ok;
                                if (order == "plan") { src.Release.Set(); if (!poll.Join()) timeouts++; ok = PbCommit(f, plan, null, null); }
                                else if (order == "during") ok = PbCommit(f, plan, () => { if (!PbLetGoUntilBlocked(src, poll)) timeouts++; }, null);
                                else if (order == "between") ok = PbCommit(f, plan, null, () => { src.Release.Set(); if (!poll.Join()) timeouts++; });
                                else { ok = PbCommit(f, plan, null, null); src.Release.Set(); }
                                if (!poll.Join()) timeouts++;
                                if (poll.Error != null || !ok) errors++;
                                if (PbDiskBound(med, a) != PbA) errors++;
                            }
                            finally { f.Done(); H6Gone(a); }
                        }
                Eq(0, timeouts, "RC3-T8: deterministic orderings, no timeout (" + attempts + " attempts)");
                Eq(0, errors, "RC3-T8: deterministic orderings, every one kept A bound");

                // stress: three people, fixed seed
                var rnd = new Random(20261225);
                var proc = Process.GetCurrentProcess();
                foreach (bool med in new[] { false, true })
                {
                    string w = "RC3-T8 " + PbProvider(med) + " stress: ";
                    string[] ids = { "pb8x", "pb8y", "pb8z" };
                    string[] pats = { PbA, PbB, PbC };
                    var f = PbMake(med, PbPerson(med, ids[0], "X", "x@example.test"), PbPerson(med, ids[1], "Y", "y@example.test"), PbPerson(med, ids[2], "Z", "z@example.test"));
                    int saves = 0, polls = 0, stuck = 0, wrong = 0, failed = 0;
                    proc.Refresh();
                    int handles0 = proc.HandleCount, threads0 = proc.Threads.Count;
                    try
                    {
                        for (int i = 0; i < 3; i++) f.SrcOf(ids[i]).Only(pats[i]);
                        for (int it = 0; it < 60; it++)
                        {
                            pbNow += 300000;
                            var running = new List<PbPoll>();
                            foreach (var id in ids)
                                if (rnd.Next(3) > 0) { var pr = f.Of(id); if (pr != null) { running.Add(PbBg(pr)); polls++; } }
                            int op = rnd.Next(4);
                            if (op == 0 || op == 1)
                            {
                                int seed = rnd.Next();
                                var plan = PbPlan(f, l =>
                                {
                                    var r2 = new Random(seed);
                                    foreach (var x in l) x.Name = "P" + r2.Next(100);
                                    if (r2.Next(2) == 0) l.Reverse();
                                });
                                if (!PbCommit(f, plan, null, null)) failed++;
                                saves++;
                            }
                            else if (op == 2) f.S.Save();
                            foreach (var p in running) { if (!p.Join()) stuck++; if (p.Error != null) failed++; }
                            for (int i = 0; i < 3; i++)
                            {
                                string bound = PbDiskBound(med, ids[i]);
                                if (!string.IsNullOrEmpty(bound) && bound != pats[i]) wrong++;
                                var pr = f.Of(ids[i]);
                                if (pr != null && PbRows(pr).Any(x => x != PbMg(pats[i]))) wrong++;
                            }
                        }
                        // a last poll each: every person bound to their own patient, one row per distinct poll time
                        for (int i = 0; i < 3; i++) { pbNow += 300000; f.Of(ids[i]).Engine.Poll(); f.Of(ids[i]).Engine.Poll(); }
                        for (int i = 0; i < 3; i++)
                        {
                            Eq(pats[i], PbDiskBound(med, ids[i]), w + ids[i] + " bound to its own patient");
                            var rows = f.Of(ids[i]).Engine.Store.Range(0, long.MaxValue);
                            Ok(rows.Select(x => x.Time).Distinct().Count() == rows.Count, w + ids[i] + " has no duplicate reading");
                            Ok(f.NewsOf(ids[i]).Count == rows.Count, w + ids[i] + " each stored reading shown once (" + f.NewsOf(ids[i]).Count + "/" + rows.Count + ")");
                        }
                    }
                    finally { f.Done(); H6Gone(ids); }
                    Console.WriteLine("  " + w + polls + " polls, " + saves + " People saves, " + stuck + " stuck, " + failed + " errors, " + wrong + " wrong attributions");
                    Eq(0, stuck, w + "no poll hung");
                    Eq(0, failed, w + "no error");
                    Eq(0, wrong, w + "no patient or reading attributed to the wrong person");
                    GC.Collect(); GC.WaitForPendingFinalizers(); Thread.Sleep(200);
                    proc.Refresh();
                    Ok(proc.Threads.Count <= threads0 + 4, w + "threads did not grow (" + threads0 + " -> " + proc.Threads.Count + ")");
                    Ok(proc.HandleCount <= handles0 + 200, w + "handles did not grow (" + handles0 + " -> " + proc.HandleCount + ")");
                }
            }
            finally { H6Reset(); }
        }
    }
}
