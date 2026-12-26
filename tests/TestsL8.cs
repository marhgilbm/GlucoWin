// RC4, L8: an existing history whose patient is not known never gets a patient automatically.
//
// A history written while no patient was chosen and no binding was kept (an older version, a lost binding, a restored
// settings file) cannot say whose readings it holds. RC3 bound the account's only patient into it on the next poll, so a
// different patient's readings could join it (RC3 report, section 7, "lost": 40 -> 41 rows). RC4 binds automatically only
// into a history known to be empty (DataStore.ProvablyEmpty); otherwise nothing is fetched, bound, stored, shown, alarmed
// or sent until the user chooses the patient explicitly, and the save asks what to do with the history (a separate history
// by default; continuing needs a confirmation).
//
// RC4-only members are reached by reflection, so this file also compiles against RC3 for the failing control run.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace GlucoPC.Tests
{
    static partial class Runner
    {
        // ------------------------------------------------------------------------------------------------ helpers

        static bool L8Unknown(Engine e)
        {
            var f = typeof(Engine).GetField("OwnerUnknown", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f != null && (bool)f.GetValue(e);
        }

        /// <summary>DataStore.ProvablyEmpty, or null when this build has none (RC3).</summary>
        static bool? L8Empty(DataStore d)
        {
            var m = typeof(DataStore).GetMethod("ProvablyEmpty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return m == null ? (bool?)null : (bool)m.Invoke(d, null);
        }

        /// <summary>The main connection save's settings change (MainForm.MainChange); in RC3, where it is inside
        /// CommitMainSource, the same steps.</summary>
        static Action L8MainChange(AppSettings s, PersonConfig draft, SourceChange change, string newId)
        {
            var m = typeof(MainForm).GetMethod("MainChange", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (m != null) return (Action)m.Invoke(null, new object[] { s, draft, change, newId });
            bool reset = change == SourceChange.Identity || change == SourceChange.Credentials;
            return () =>
            {
                string state = s.LibreStateEnc, version = s.LibreVersion, lb = s.LibreBoundEnc, mb = s.MedBoundEnc;
                draft.ApplyTo(s);
                s.LibreStateEnc = reset ? "" : state; s.LibreVersion = version;
                s.LibreBoundEnc = change == SourceChange.Identity ? "" : lb;
                s.MedBoundEnc = change == SourceChange.Identity ? "" : mb;
                s.MainHistoryId = newId;
            };
        }

        /// <summary>n readings of mg, every 5 minutes, ending two hours before now, written to a history file.</summary>
        static void L8Seed(string file, int n, int mg)
        {
            var ds = new DataStore { FileName = file };
            ds.Load();
            ds.Add(Enumerable.Range(0, n).Select(i => new GlucoseValue(pbNow - 2 * 3600000L - (n - i) * 300000L, mg)).ToList());
            ds.Save();
            ds.Close();
        }

        /// <summary>The readings on disk in a history file, read without writing anything.</summary>
        static List<int> L8Disk(string file)
        {
            var ds = new DataStore { FileName = file, ReadOnly = true };
            ds.Load();
            return ds.Range(0, long.MaxValue).Select(v => v.Mgdl).ToList();
        }

        /// <summary>The main person following an automatic-patient account of the given provider, history mainId.</summary>
        static void L8MainSetup(AppSettings s, bool med, string mainId)
        {
            var main = Mp5Main(med);
            s.Source = main.Source; s.LibreUserEnc = main.LibreUserEnc; s.LibreTld = main.LibreTld; s.MedUserEnc = main.MedUserEnc;
            s.MedTld = main.MedTld; s.MedUnit = main.MedUnit; s.LibrePatientId = ""; s.MedPatientId = ""; s.MainHistoryId = mainId;
            if (med) s.MedPassEnc = Crypto.Protect("pw-1"); else s.LibrePassEnc = Crypto.Protect("pw-1");
            s.LibreBoundEnc = ""; s.MedBoundEnc = "";
        }

        static string L8Who(bool med, bool main) { return "L8 " + PbProvider(med) + (main ? ", main person: " : ", extra person: "); }

        // ------------------------------------------------------------------------------------------------ tests

        /// <summary>L8-T1. The RC3 upgrade test's "lost" case, enforced: 40 of A's readings, no binding, the account now
        /// lists only B. Both providers, main and extra person, several polls, a forced poll, a restart. Would fail if B were
        /// bound, requested, stored, shown, alarmed or sent, or the 40 readings changed (RC3: B bound, 41 rows).</summary>
        static void Test_L8_LostBindingUpgradeRefusesAutomaticPatient()
        {
            var sent = new List<string>();
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                PhoneBox.SendHook = (p, j) => { lock (sent) sent.Add(p + " " + j); };
                foreach (bool med in new[] { false, true })
                    foreach (bool main in new[] { false, true })
                    {
                        string w = L8Who(med, main);
                        const string pid = "l8t1a", other = "l8t1c", mid = "l8t1main";
                        H6Gone(pid, other, mid);
                        lock (sent) sent.Clear();
                        // Ben: a new connection with an empty history (ordinary first setup, the unaffected control)
                        var people = new List<PersonConfig> { PbPerson(med, other, "Ben", "ben@example.test") };
                        if (!main) people.Insert(0, PbPerson(med, pid, "Anna", "anna@example.test"));
                        var f = PbMake(med, people.ToArray());
                        PbFix g = null; Engine e = null, e2 = null;
                        try
                        {
                            var hi = f.S.Alarm(AlarmTypes.High); hi.Enabled = true; hi.Threshold = 200; // B's 222 would alarm
                            var lo = f.S.Alarm(AlarmTypes.Low); lo.Enabled = true; lo.Threshold = 70;    // Ben's 64 alarms
                            if (main) L8MainSetup(f.S, med, mid);
                            f.S.Save();
                            string file = main ? f.S.MainHistoryFile : f.S.People.First(x => x.Id == pid).HistoryFile;
                            L8Seed(file, 40, PbMgA);
                            f.Done();
                            // GlucoWin (upgraded) starts: the settings and histories as they are on disk
                            g = PbAttach(med, AppSettings.Load());
                            PbSrc sa;
                            if (main) { e = new Engine(g.S); sa = new PbSrc { Med = med }; e.SourceFactory = () => sa; }
                            else sa = g.SrcOf(pid);
                            sa.Only(PbB);
                            g.SrcOf(other).Only(PbC);
                            Func<Engine> eng = () => main ? e : g.Of(pid).Engine;
                            for (int i = 0; i < 4; i++)
                            {
                                pbNow += 300000;
                                if (main) { e.Poll(); WaitFor(() => PhoneBox.Queued == 0, 3000); } else PbP(g.Of(pid));
                                PbP(g.Of(other));
                            }
                            eng().PollNow(true); pbNow += 300000; eng().Poll(); // a forced refresh
                            Eq(0, sa.Requests.Count, w + "B is never requested " + PbList(sa.Requests));
                            Ok(string.IsNullOrEmpty(main ? PbDiskSettings().LibreBoundEnc + PbDiskSettings().MedBoundEnc
                                                         : PbDisk(pid).LibreBoundEnc + PbDisk(pid).MedBoundEnc), w + "no patient is bound on disk");
                            var rows = PbRows(eng());
                            Ok(rows.Count == 40 && rows.All(x => x == PbMgA), w + "the history keeps exactly its 40 readings " + rows.Count);
                            Ok(eng().Store.Current == null || eng().Store.Current.Mgdl == PbMgA, w + "B is never shown as the current value");
                            Ok(eng().LastError.Length > 0, w + "the connection says why nothing comes (" + eng().LastError + ")");
                            Ok(L8Unknown(eng()), w + "the engine reports the history's patient as unknown");
                            if (!main)
                            {
                                Ok(g.NewsOf(pid).Count == 0, w + "nothing new shown " + PbList(g.NewsOf(pid)));
                                lock (g.Alarms) Ok(!g.Alarms.Any(x => x.StartsWith(pid + ":")), w + "no alarm " + PbList(g.Alarms));
                                string key = PhoneKeys.KeyOf(g.S.People.First(x => x.Id == pid));
                                lock (sent) Ok(!sent.Any(x => x.StartsWith("/api/push/" + key + " ")), w + "nothing sent to the person's PhoneBox widget");
                            }
                            lock (sent) Ok(!sent.Any(x => x.Contains(PbMgB.ToString())), w + "B is never sent to PhoneBox");
                            // the control: an empty history is still set up automatically
                            Eq(PbC, PbDiskBound(med, other), w + "Ben's new connection (empty history) still binds its only patient");
                            Ok(PbRows(g.Of(other)).Count >= 3 && PbRows(g.Of(other)).All(x => x == PbMgC), w + "and receives " + PbList(PbRows(g.Of(other))));
                            lock (g.Alarms) Ok(g.Alarms.Any(x => x == other + ":" + AlarmTypes.Low + ":" + PbMgC), w + "Ben's low alarm is raised");
                            // a restart: still nothing, still 40
                            if (main) { e.Stop(); e = null; } else g.Done();
                            var back = AppSettings.Load();
                            var sb = new PbSrc { Med = med }; sb.Only(PbB);
                            if (main) { e2 = new Engine(back); e2.SourceFactory = () => sb; }
                            else { var bp = back.People.First(x => x.Id == pid); var pr = new PersonRunner(back, bp); pr.Engine.SourceFactory = () => sb; e2 = pr.Engine; }
                            for (int i = 0; i < 3; i++) { pbNow += 300000; e2.Poll(); }
                            Eq(0, sb.Requests.Count, w + "after a restart: B is never requested");
                            Ok(PbRows(e2).Count == 40, w + "after a restart: still 40 readings " + PbRows(e2).Count);
                            Ok(L8Unknown(e2) && e2.LastError.Length > 0, w + "after a restart: the recovery state is shown again (" + e2.LastError + ")");
                            Ok(L8Disk(file).Count == 40 && L8Disk(file).All(x => x == PbMgA), w + "on disk: the 40 readings of A, unchanged");
                        }
                        finally
                        {
                            if (e != null) try { e.Stop(); } catch { }
                            if (e2 != null) try { e2.Stop(); } catch { }
                            f.Done(); if (g != null) g.Done(); H6Gone(pid, other, mid);
                        }
                    }
            }
            finally { PhoneBox.SendHook = null; H6Reset(); }
        }

        /// <summary>L8-T2. Which histories are "known to be empty", and what each patient list does with each history and
        /// patient state. Would fail if a history with readings, stale readings, damaged, unreadable or not yet loaded were
        /// taken for empty, if a new connection no longer bound its only patient, or if a chosen or bound patient changed.</summary>
        static void Test_L8_HistoryAndIdentityMatrix()
        {
            bool enc = DataStore.Encrypt;
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                // ---- the history states (DataStore.ProvablyEmpty)
                Func<string, DataStore> load = file => { var d = new DataStore { FileName = file }; d.Load(); return d; };
                const string m = "l8t2m";
                H6Gone(m);
                var notLoaded = new DataStore { FileName = "history_" + m + ".csv" };
                Ok(L8Empty(notLoaded) == false, "L8-T2: a history not loaded yet is not taken for empty");
                var fresh = load("history_" + m + ".csv");
                Ok(L8Empty(fresh) == true, "L8-T2: a new history with no file is empty");
                fresh.Close(); H6Gone(m);
                foreach (bool encrypted in new[] { true, false })
                {
                    DataStore.Encrypt = encrypted; DataStore.ResetRun();
                    string how = encrypted ? " (encrypted)" : " (plain)";
                    L8Seed("history_" + m + ".csv", 1, PbMgA);
                    var one = load("history_" + m + ".csv");
                    Ok(L8Empty(one) == false, "L8-T2: one reading" + how + " is not empty");
                    one.Close(); H6Gone(m);
                    // readings older than what is kept: pruned when loaded, but they were there
                    var old = new DataStore { FileName = "history_" + m + ".csv" }; old.Load();
                    old.Add(new[] { new GlucoseValue(pbNow - 2 * 3600000L, PbMgA) }); old.Save(); old.Close();
                    long saved = pbNow; pbNow += 40L * 24 * 3600000; // the reading is now 40 days old
                    var stale = load("history_" + m + ".csv");
                    Ok(L8Empty(stale) == false, "L8-T2: a history whose readings are all older than what is kept" + how + " is not empty (" + stale.CountBefore(long.MaxValue) + " in memory)");
                    stale.Close(); pbNow = saved; H6Gone(m);
                }
                DataStore.Encrypt = true; DataStore.ResetRun();
                // an empty file (nothing in it) is empty: a file alone is not history
                File.WriteAllBytes(Safe.HistoryPath("history_" + m + ".csv"), new byte[0]);
                DataStore.Encrypt = false; DataStore.ResetRun();
                var blank = load("history_" + m + ".csv");
                Ok(L8Empty(blank) == true, "L8-T2: an empty history file (no readings) is empty");
                blank.Close(); H6Gone(m);
                DataStore.Encrypt = true; DataStore.ResetRun();
                // damaged encrypted file
                File.WriteAllBytes(Safe.HistoryPath("history_" + m + ".dat"), Enumerable.Range(0, 300).Select(i => (byte)(i * 37 + 11)).ToArray());
                var dmg = load("history_" + m + ".csv");
                Ok(L8Empty(dmg) == false, "L8-T2: a damaged encrypted history is not empty (unread " + dmg.FilesUnread + ", damaged lines " + dmg.DamagedAtLoad + ")");
                dmg.Close(); H6Gone(m);
                // a history file that cannot be opened while loading (held by another program)
                DataStore.Encrypt = false; DataStore.ResetRun();
                L8Seed("history_" + m + ".csv", 3, PbMgA);
                using (new FileStream(Safe.HistoryPath("history_" + m + ".csv"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    var locked = load("history_" + m + ".csv");
                    Ok(L8Empty(locked) == false, "L8-T2: a history that cannot be read is not empty (in memory " + locked.CountBefore(long.MaxValue) + ")");
                    locked.ReadOnly = true; // nothing written for it
                }
                H6Gone(m);
                DataStore.Encrypt = true; DataStore.ResetRun();
                // deleted on purpose (General > Data): empty again
                L8Seed("history_" + m + ".csv", 2, PbMgA);
                var cleared = load("history_" + m + ".csv");
                var del = cleared.Clear(true);
                Ok(del != null && L8Empty(cleared) == true, "L8-T2: a history deleted completely (with its recovery copies) is empty");
                cleared.Close(); H6Gone(m);

                // ---- what each patient list does, for each history and patient state (engine level, both providers)
                foreach (bool med in new[] { false, true })
                    foreach (string hist in new[] { "empty", "40 rows" })
                        foreach (string state in new[] { "none", "bound A", "chosen A" })
                            foreach (string list in new[] { "none", "A", "B", "A+B" })
                            {
                                string w = "L8-T2 " + PbProvider(med) + ", history " + hist + ", patient " + state + ", account lists " + list + ": ";
                                const string id = "l8t2e";
                                H6Gone(id);
                                var s = new AppSettings(); s.EnsureDefaults(); s.SaveHook = () => { };
                                L8MainSetup(s, med, id);
                                if (state == "bound A") { if (med) s.MedBoundEnc = Crypto.Protect(PbA); else s.LibreBoundEnc = Crypto.Protect(PbA); }
                                if (state == "chosen A") { if (med) s.MedPatientId = PbA; else s.LibrePatientId = PbA; }
                                if (hist != "empty") L8Seed(s.MainHistoryFile, 40, PbMgA);
                                var e = new Engine(s);
                                var src = new PbSrc { Med = med };
                                src.Only(list == "none" ? new string[0] : list == "A+B" ? new[] { PbA, PbB } : new[] { list == "A" ? PbA : PbB });
                                e.SourceFactory = () => src;
                                try
                                {
                                    for (int i = 0; i < 3; i++) { pbNow += 300000; e.Poll(); }
                                    string bound = Crypto.Unprotect(med ? s.MedBoundEnc : s.LibreBoundEnc) ?? "";
                                    var req = src.Requests.Distinct().ToList();
                                    int before = hist == "empty" ? 0 : 40;
                                    string expect; // the patient whose readings are fetched, or "" for none
                                    if (state == "chosen A" || state == "bound A") expect = list.Contains("A") ? PbA : "";
                                    else if (list == "A" || list == "B") expect = hist == "empty" ? (list == "A" ? PbA : PbB) : "";
                                    else expect = "";
                                    if (expect == "") Ok(req.Count == 0, w + "nothing is fetched " + PbList(req));
                                    else Ok(req.SequenceEqual(new[] { expect }), w + "only " + expect + " is fetched " + PbList(req));
                                    if (state == "none")
                                    {
                                        bool autoBind = hist == "empty" && (list == "A" || list == "B");
                                        Ok(autoBind ? bound == expect : bound == "", w + (autoBind ? "the only patient is bound (first setup)" : "no patient is bound") + " [" + bound + "]");
                                        bool unknown = hist != "empty" && (list == "A" || list == "B");
                                        Ok(L8Unknown(e) == unknown, w + (unknown ? "the history's patient is reported unknown" : "no unknown-patient state"));
                                    }
                                    else Ok(state == "chosen A" ? bound == "" : bound == PbA, w + "the patient state is unchanged [" + bound + "]");
                                    var rows = PbRows(e);
                                    int fetched = expect == "" ? 0 : 3 - (state == "none" ? 1 : 0); // a binding poll takes nothing in
                                    Ok(rows.Count == before + fetched && rows.Skip(before).All(x => x == PbMg(expect)), w + "the history holds " + rows.Count + " (expected " + (before + fetched) + ")");
                                    Ok(rows.Take(before).All(x => x == PbMgA), w + "the earlier readings are unchanged");
                                }
                                finally { e.Stop(); H6Gone(id); }
                            }
            }
            finally { DataStore.Encrypt = enc; DataStore.ResetRun(); H6Reset(); }
        }

        /// <summary>L8-T3. The way out is explicit and atomic, through both save paths (People, and the main connection's
        /// settings change). Search alone, a cancelled save, "Automatic", a failed write and a delayed poll of the old
        /// connection all leave it blocked; choosing B with a separate history stores B only in a new history and leaves A's
        /// untouched; choosing A and confirming it is the same person resumes A in its history. Would fail if anything but an
        /// explicit, saved choice let readings in, or if the old history were changed.</summary>
        static void Test_L8_ExplicitRecoveryIsAtomic()
        {
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                foreach (bool med in new[] { false, true })
                    foreach (bool main in new[] { false, true })
                        foreach (bool continueA in new[] { false, true })
                        {
                            string w = "L8-T3 " + PbProvider(med) + (main ? ", main person" : ", extra person") + (continueA ? ", choose A and continue: " : ", choose B, separate history: ");
                            const string pid = "l8t3a", mid = "l8t3main";
                            H6Gone(pid, mid);
                            var f = PbMake(med, main ? new PersonConfig[0] : new[] { PbPerson(med, pid, "Anna", "anna@example.test") });
                            Engine e = null;
                            string newId = null;
                            try
                            {
                                if (main) L8MainSetup(f.S, med, mid);
                                f.S.Save();
                                string oldFile = main ? f.S.MainHistoryFile : f.S.People[0].HistoryFile;
                                L8Seed(oldFile, 40, PbMgA);
                                f.Done();
                                f = PbAttach(med, AppSettings.Load());
                                PbSrc src;
                                if (main) { e = new Engine(f.S); src = new PbSrc { Med = med }; var s0 = src; e.SourceFactory = () => s0; }
                                else src = f.SrcOf(pid);
                                src.Only(continueA ? new[] { PbA } : new[] { PbB });
                                Func<Engine> eng = () => main ? e : f.Of(newId ?? pid).Engine;
                                Action poll = () => { pbNow += 300000; eng().Poll(); };
                                poll();
                                Ok(src.Requests.Count == 0 && PbRows(eng()).Count == 40, w + "blocked at start");
                                // Search: the patient list is read (allowed), nothing else changes
                                var listed = src.GetPatients(main ? f.S : (AppSettings)null);
                                Ok(listed.Count == 1, w + "Search lists the account's patient");
                                poll();
                                Ok(src.Requests.Count == 0 && PbRows(eng()).Count == 40, w + "after Search alone: still blocked");
                                string pick = continueA ? PbA : PbB;
                                // "Automatic" chosen: not a change of who is followed: nothing is saved, still blocked
                                Ok(SourceIdentity.Compare(main ? SourceIdentity.MainOf(f.S) : f.S.People[0], main ? SourceIdentity.MainOf(f.S) : SourceIdentity.Clone(f.S.People[0])) == SourceChange.None,
                                    w + "Automatic again is no change (nothing to save)");
                                poll();
                                Ok(src.Requests.Count == 0, w + "after Automatic: still blocked");
                                // the user picks the patient but cancels the history question: nothing is saved (the draft is dropped)
                                poll();
                                Ok(src.Requests.Count == 0 && string.IsNullOrEmpty(main ? f.S.LibrePatientId + f.S.MedPatientId : f.S.People[0].LibrePatientId + f.S.People[0].MedPatientId),
                                    w + "after a cancelled save: still blocked, no patient saved");
                                // the save of the choice fails on disk
                                Func<bool> commit = () =>
                                {
                                    if (main)
                                    {
                                        var draft = SourceIdentity.MainOf(f.S);
                                        if (med) draft.MedPatientId = pick; else draft.LibrePatientId = pick;
                                        var ch = SourceIdentity.Compare(SourceIdentity.MainOf(f.S), draft);
                                        string id = continueA ? f.S.MainHistoryId : HistoryIds.NewUnused(f.S, null);
                                        if (ch != SourceChange.Identity) return false;
                                        e.Stop();
                                        bool ok = f.S.CommitSource(L8MainChange(f.S, draft, ch, id));
                                        e = new Engine(f.S); var s1 = src; e.SourceFactory = () => s1;
                                        if (ok) newId = id;
                                        return ok;
                                    }
                                    var plan = PbPlan(f, l => { if (med) l[0].MedPatientId = pick; else l[0].LibrePatientId = pick; });
                                    if (!continueA) plan[0].Id = HistoryIds.NewUnused(f.S, new[] { pid });
                                    bool ok2 = PbCommit(f, plan, null, null);
                                    if (ok2) newId = plan[0].Id;
                                    return ok2;
                                };
                                // a poll of the old connection is held at the provider while the failed save runs
                                PbPoll held = null;
                                if (!main) { src.Hold(); held = PbBg(f.Of(pid)); Ok(src.Entered.Wait(10000), w + "setup: an old poll is in progress"); }
                                AppSettings.ForceSaveFailure = true;
                                bool failed;
                                try { failed = !commit(); }
                                finally { AppSettings.ForceSaveFailure = false; }
                                if (held != null) { src.Release.Set(); Ok(held.Join() && held.Error == null, w + "the old poll ended"); }
                                Ok(failed, w + "the save failed on disk");
                                poll(); poll();
                                Ok(src.Requests.Count == 0 && PbRows(eng()).Count == 40, w + "after the failed save: still blocked, 40 readings");
                                Ok(string.IsNullOrEmpty(main ? PbDiskSettings().LibrePatientId + PbDiskSettings().MedPatientId : PbDisk(pid).LibrePatientId + PbDisk(pid).MedPatientId),
                                    w + "no patient on disk after the failed save");
                                // the save succeeds
                                Ok(commit(), w + "the explicit choice is saved");
                                // from now on the account lists both patients: only the chosen one is read
                                if (!main && newId != pid) src = f.SrcOf(newId);
                                src.Only(PbA, PbB);
                                for (int i = 0; i < 2; i++) poll();
                                Ok(src.Requests.Distinct().SequenceEqual(new[] { pick }), w + "only the chosen patient is read " + PbList(src.Requests.Distinct()));
                                string nowFile = main ? f.S.MainHistoryFile : f.S.People[0].HistoryFile;
                                if (continueA)
                                {
                                    Ok(nowFile == oldFile, w + "the same history continues");
                                    var rows = PbRows(eng());
                                    Ok(rows.Count == 42 && rows.All(x => x == PbMgA), w + "A's readings join A's history " + rows.Count);
                                }
                                else
                                {
                                    Ok(nowFile != oldFile, w + "a new history is used");
                                    Ok(PbRows(eng()).Count == 2 && PbRows(eng()).All(x => x == PbMgB), w + "the new history holds B only " + PbList(PbRows(eng())));
                                    Ok(L8Disk(oldFile).Count == 40 && L8Disk(oldFile).All(x => x == PbMgA), w + "A's old history is untouched on disk (40)");
                                }
                                // restart
                                if (main) { e.Stop(); } else f.Done();
                                var back = AppSettings.Load();
                                var sb = new PbSrc { Med = med }; sb.Only(pick, continueA ? PbB : PbA);
                                Engine e2;
                                if (main) { e2 = new Engine(back); } else { var pr = new PersonRunner(back, back.People.First()); e2 = pr.Engine; }
                                e2.SourceFactory = () => sb;
                                try
                                {
                                    pbNow += 300000; e2.Poll();
                                    Ok(sb.Requests.SequenceEqual(new[] { pick }), w + "after a restart: the chosen patient only, even with another listed " + PbList(sb.Requests));
                                }
                                finally { e2.Stop(); }
                                Ok(L8Disk(oldFile).All(x => x == PbMgA), w + "A's history never holds another patient's reading");
                            }
                            finally
                            {
                                AppSettings.ForceSaveFailure = false;
                                if (e != null) try { e.Stop(); } catch { }
                                f.Done(); H6Gone(pid, mid); if (newId != null) H6Gone(newId);
                            }
                        }
            }
            finally { H6Reset(); }
        }

        /// <summary>L8-T4. No other path lets an unknown history get a patient: turning the person off and on, the runners
        /// rebuilt, a People save of someone else while a poll runs, a copied account, a settings import, Medtrum's unit check,
        /// forced polls. The history's own outputs stay A's (current value, report, CSV), and an unaffected person keeps
        /// receiving, alarming and sending. Would fail on any B fetch, binding, row, alarm or send for the blocked person.</summary>
        static void Test_L8_NoCrossPatientOutputsOrBypass()
        {
            var sent = new List<string>();
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                PhoneBox.SendHook = (p, j) => { lock (sent) sent.Add(p + " " + j); };
                foreach (bool med in new[] { false, true })
                {
                    string w = "L8-T4 " + PbProvider(med) + ": ";
                    const string a = "l8t4a", b = "l8t4b";
                    H6Gone(a, b);
                    lock (sent) sent.Clear();
                    var f = PbMake(med, PbPerson(med, a, "Anna", "anna@example.test"), PbPerson(med, b, "Ben", "ben@example.test"));
                    try
                    {
                        var hi = f.S.Alarm(AlarmTypes.High); hi.Enabled = true; hi.Threshold = 200;
                        var lo = f.S.Alarm(AlarmTypes.Low); lo.Enabled = true; lo.Threshold = 70;
                        f.S.Save();
                        L8Seed(f.S.People[0].HistoryFile, 40, PbMgA);
                        f.Done();
                        f = PbAttach(med, AppSettings.Load());
                        var sa = f.SrcOf(a); sa.Only(PbB);
                        f.SrcOf(b).Only(PbC);
                        string keyA = PhoneKeys.KeyOf(f.S.People[0]), keyB = PhoneKeys.KeyOf(f.S.People[1]);
                        Action both = () => { pbNow += 300000; PbP(f.Of(a)); PbP(f.Of(b)); };
                        both(); both();
                        // turned off and on again (a new runner on the same history)
                        var off = PbPlan(f, l => l[0].Enabled = false);
                        Ok(PbCommit(f, off, null, null), w + "setup: Anna turned off");
                        var on = PbPlan(f, l => l[0].Enabled = true);
                        Ok(PbCommit(f, on, null, null), w + "setup: Anna turned on again");
                        both();
                        Ok(sa.Requests.Count == 0, w + "after turning off and on: B is never requested");
                        // runners rebuilt
                        lock (f.RosterLock) f.Roster.Sync(f.S);
                        both();
                        // a People save of Ben while Anna's poll is held at the provider
                        sa.Hold();
                        var held = PbBg(f.Of(a));
                        Ok(sa.Entered.Wait(10000), w + "setup: Anna's poll reached the provider");
                        var plan = PbPlan(f, l => l[1].Name = "Ben 2");
                        bool blocked = true;
                        Ok(PbCommit(f, plan, () => blocked = PbLetGoUntilBlocked(sa, held), null) && held.Join() && blocked, w + "Ben's save during Anna's poll: no deadlock");
                        both();
                        // forced polls
                        f.Of(a).Engine.PollNow(true); both();
                        Ok(sa.Requests.Count == 0, w + "after rebuilds, a concurrent save and forced polls: B is never requested " + PbList(sa.Requests));
                        Ok(string.IsNullOrEmpty(PbDisk(a).LibreBoundEnc + PbDisk(a).MedBoundEnc), w + "no patient bound on disk");
                        // Medtrum's unit check reads the only patient's value for the comparison and binds nothing
                        if (med)
                        {
                            var chk = typeof(MedtrumSource).GetMethod("CheckPatient", BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                            Ok(chk != null && chk.IsStatic, w + "setup: the unit check's patient pick is found");
                            if (chk != null && chk.IsStatic)
                            {
                                var copy = f.S.People[0];
                                var r = chk.Invoke(null, new object[] { "", AppSettings.Load(), new Dictionary<string, string> { { PbB, PbB } } });
                                Ok(string.IsNullOrEmpty(PbDisk(a).MedBoundEnc), w + "the unit check binds nothing (it compared " + r + ")");
                            }
                        }
                        // outputs of Anna's history
                        var ra = f.Of(a);
                        var rows = PbRows(ra);
                        Ok(rows.Count == 40 && rows.All(x => x == PbMgA), w + "Anna's history: 40 readings of A " + rows.Count);
                        Ok(ra.Engine.Store.Current == null || ra.Engine.Store.Current.Mgdl == PbMgA, w + "the current value (dashboard, overlay, tray) is never B's");
                        var vals = ra.Engine.Store.Range(0, long.MaxValue);
                        var stats = ReportCalc.Statistics(vals, 0, pbNow, 70, 180, 300000);
                        Ok(stats != null && Math.Abs(stats.Avg - PbMgA) < 0.01, w + "Anna's report uses A only");
                        string csv = MainForm.BuildCsv(new List<KeyValuePair<string, List<GlucoseValue>>> { new KeyValuePair<string, List<GlucoseValue>>(PeopleNames.Pick(PeopleNames.Labels(f.S), a), vals) },
                            true, System.Globalization.CultureInfo.InvariantCulture);
                        Ok(!csv.Contains(PbMgB.ToString()), w + "Anna's CSV never holds B");
                        Ok(f.NewsOf(a).Count == 0, w + "nothing new shown for Anna");
                        lock (f.Alarms) Ok(!f.Alarms.Any(x => x.StartsWith(a + ":")), w + "no alarm for Anna");
                        lock (sent) Ok(!sent.Any(x => x.StartsWith("/api/push/" + keyA + " ")), w + "nothing sent to Anna's widget");
                        // Ben, unaffected
                        Ok(PbRows(f.Of(b)).Count >= 3 && PbRows(f.Of(b)).All(x => x == PbMgC), w + "Ben keeps receiving " + PbList(PbRows(f.Of(b))));
                        lock (f.Alarms) Ok(f.Alarms.Any(x => x == b + ":" + AlarmTypes.Low + ":" + PbMgC), w + "Ben's alarm is raised");
                        lock (sent) Ok(sent.Any(x => x.StartsWith("/api/push/" + keyB + " ")), w + "Ben's readings go to his own widget");
                        // a copied account on top: its own wait comes first, nothing changes
                        var copied = PbPlan(f, l => { l[0].CopyWaits = true; });
                        if (PbCommit(f, copied, null, null))
                        {
                            both();
                            Ok(sa.Requests.Count == 0 && PbRows(f.Of(a)).Count == 40, w + "a copied account waiting for its patient: still nothing");
                        }
                        // a settings import of these settings (Anna without a binding): either her history is kept (the same account,
                        // verified) and stays blocked, or she gets a new, empty history; A's 40 readings never get another patient
                        // the fixtures use a LibreLinkUp region ("eu") that an import refuses: the real ones ("io") here and in the file
                        foreach (var q in f.S.People) if (q.LibreTld == "eu") q.LibreTld = "io";
                        var plan2 = SettingsTransfer.Prepare(Json.Ser(f.S), f.S, x => DataStore.HistoryExists(x));
                        string oldFile = f.S.People[0].HistoryFile;
                        f.Done();
                        plan2.Settings.Save();
                        f = PbAttach(med, AppSettings.Load());
                        var ia = f.S.People.First(x => x.Name == "Anna");
                        var si = f.SrcOf(ia.Id); si.Only(PbB);
                        for (int i = 0; i < 3; i++) { pbNow += 300000; PbP(f.Of(ia.Id)); }
                        if (ia.Id == a) Ok(si.Requests.Count == 0 && PbRows(f.Of(a)).Count == 40, w + "imported, same history: still blocked " + PbList(si.Requests));
                        else Ok(PbRows(f.Of(ia.Id)).All(x => x == PbMgB), w + "imported with a new, empty history: B goes there only");
                        Ok(L8Disk(oldFile).Count == 40 && L8Disk(oldFile).All(x => x == PbMgA), w + "after the import, A's history is unchanged (40)");
                        if (ia.Id != a) H6Gone(ia.Id);
                    }
                    finally { f.Done(); H6Gone(a, b); }
                }
            }
            finally { PhoneBox.SendHook = null; H6Reset(); }
        }

        /// <summary>RC5 (L8 integrity lock). Would fail if a patient were bound automatically, a patient's readings requested
        /// or a row added while the history's integrity record could not be established: integrity.json held exclusively by
        /// another program (two polls, then released in the same run with its 40-reading gap still recorded), a malformed
        /// integrity.json, or a recovery-copy scan that failed. Also fails if a genuinely empty history with valid metadata
        /// could not then bind on the next poll and take in a reading only on the poll after that.</summary>
        static void Test_L8_IntegrityLockDeniesAutomaticPatient()
        {
            string ip = Paths.Get(HistoryIntegrity.FileName);
            byte[] original = File.Exists(ip) ? File.ReadAllBytes(ip) : null;
            try
            {
                pbNow = H6Now; Gl.Clock = () => pbNow;
                foreach (bool med in new[] { false, true })
                {
                    string w = "L8-LOCK " + (med ? "medtrum" : "libre") + ": ";
                    string id = med ? "l8lockmed" : "l8locklib";
                    string stem = "history_" + id;
                    H6Gone(id);
                    var main = Mp5Main(med);
                    var p = new PersonConfig { Id = id, Enabled = true, Name = "Anna" };
                    p.CopyFrom(main); p.LibrePatientId = ""; p.MedPatientId = ""; p.LibreBoundEnc = ""; p.MedBoundEnc = "";
                    main.People = new List<PersonConfig> { p };
                    var savedBound = new List<string>();
                    Func<string> bound = () => { var q = main.People[0]; return (med ? q.MedBoundEnc : q.LibreBoundEnc) ?? ""; };
                    main.SaveHook = () => savedBound.Add(bound());
                    var pr = new PersonRunner(main, p);
                    var src = new Mp5Src { Med = med }; src.Patients.Add("A", "A");
                    pr.Engine.SourceFactory = () => src;
                    Action<string> blocked = what =>
                    {
                        Ok(bound() == "" && (pr.P.LibreBoundEnc ?? "") == "" && (pr.P.MedBoundEnc ?? "") == "", w + what + ": no binding in memory");
                        Ok(savedBound.All(b => b == ""), w + what + ": no binding saved");
                        Ok(src.LastPid == null, w + what + ": no patient's readings requested");
                        Ok(pr.Engine.Store.CountBefore(long.MaxValue) == 0, w + what + ": no row added");
                        Ok(L8Unknown(pr.Engine), w + what + ": the patient-choice message is shown");
                    };
                    try
                    {
                        // ---- same-run recovery: a recorded 40-reading gap, integrity.json held exclusively across two polls
                        Ok(HistoryIntegrity.Record(stem, "damaged", 40, null) && HistoryIntegrity.Open(stem).Count == 1, w + "gap fixture");
                        using (new FileStream(ip, FileMode.Open, FileAccess.Read, FileShare.None))
                        {
                            pr.Engine.Poll(); blocked("locked, poll 1");
                            pr.Engine.Poll(); blocked("locked, poll 2");
                        }
                        pr.Engine.Poll(); blocked("released, gap still recorded");
                        Ok(HistoryIntegrity.Open(stem).Count == 1, w + "the gap is neither repaired nor acknowledged");

                        // ---- uncertain inputs, otherwise empty history (no gap, no recovery copy)
                        H6Gone(id);
                        File.WriteAllText(ip, "{\"Schema\":1,\"Histories\":[{\"Stem\":");
                        pr.Engine.Poll(); blocked("malformed integrity.json");
                        File.WriteAllText(ip, "{\"Schema\":1,\"Histories\":[]}");
                        HistoryIntegrity.ForceScanFailure = true;
                        try { pr.Engine.Poll(); blocked("recovery-copy scan failed"); }
                        finally { HistoryIntegrity.ForceScanFailure = false; }

                        // ---- recovery control: valid metadata, no gap, no recovery copy
                        pr.Engine.Poll();
                        Ok(bound() != "" && savedBound.Any(b => b != ""), w + "control: the next poll binds the only patient");
                        Ok(src.LastPid == null && pr.Engine.Store.CountBefore(long.MaxValue) == 0, w + "control: the binding poll takes in nothing");
                        pr.Engine.Poll();
                        Ok(src.LastPid == "A" && pr.Engine.Store.CountBefore(long.MaxValue) == 1, w + "control: only the following poll takes in a reading (" + pr.Engine.Store.CountBefore(long.MaxValue) + ")");
                    }
                    finally { pr.Engine.Stop(); H6Gone(id); }
                }
            }
            finally
            {
                HistoryIntegrity.ForceScanFailure = false;
                if (original != null) File.WriteAllBytes(ip, original); else if (File.Exists(ip)) File.Delete(ip);
                HistoryIntegrity.Invalidate();
            }
        }
    }
}
