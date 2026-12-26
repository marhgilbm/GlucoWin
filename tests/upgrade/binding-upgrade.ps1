# Patient bindings across an upgrade: data written by the real older builds, read and polled by the committed code.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\upgrade\binding-upgrade.ps1 -Old <v2.10.8 GlucoWin.exe> -Rc2 <rc2 GlucoWin.exe> -Out <folder>
# Each older build seeds its data with binding-seed.ps1 (its own code, its own encryption and migrations). Then the
# committed HEAD (from a git archive, as the independent binding probe does) loads that data the way GlucoWin starts and
# polls it with pretend LibreLinkUp and Medtrum accounts. No app window, no network, synthetic data under %TEMP% only.
# Exit 0: every check passed. The "lost" case (RC4, L8) is enforced: a history whose binding was lost never takes in
# another patient automatically; it stays as it is until the patient is chosen explicitly.
#   -Rc3 <rc3 GlucoWin.exe> (optional) seeds with RC3 too.
param([Parameter(Mandatory)][string]$Old, [Parameter(Mandatory)][string]$Rc2, [string]$Rc3 = "", [Parameter(Mandatory)][string]$Out)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = (Resolve-Path (Join-Path $here "..\..")).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$root = Join-Path $env:TEMP ("gw-bind-" + [guid]::NewGuid().ToString("N").Substring(0, 6)); New-Item -ItemType Directory $root | Out-Null
$head = (git -C $repo rev-parse HEAD); git -C $repo archive HEAD -o "$root\src.zip"; if ($LASTEXITCODE) { throw "git archive failed" }
Expand-Archive "$root\src.zip" "$root\repo"
@'
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace GlucoPC.Tests {
sealed class UpgSrc : Source {
    public bool Med; public Dictionary<string, string> Patients = new Dictionary<string, string>(); public string LastPid;
    public override string Name { get { return Med ? "medtrum" : "libre"; } }
    public override Dictionary<string, string> GetPatients(AppSettings s) { return Patients; }
    public override Reading Fetch(AppSettings s, DataStore st) {
        string chosen = Med ? s.MedPatientId : s.LibrePatientId, bound = Med ? s.MedBoundEnc : s.LibreBoundEnc;
        string pid = Med ? ResolvePatient(s.MedPatientId, s.MedBoundEnc, Patients, b => { s.MedBoundEnc = b; s.Save(); }, s.CopyWaits)
                         : ResolvePatient(s.LibrePatientId, s.LibreBoundEnc, Patients, b => { s.LibreBoundEnc = b; s.Save(); }, s.CopyWaits);
        if (pid == null) { LastError = BoundNow ? "" : NoPatient(chosen, bound); return null; }
        LastPid = pid; return new Reading { Time = Gl.Now() - 60000, Mgdl = pid == "A" ? 150 : 250, Rate = 0, Source = Name };
    }
    public static string Gone(string bound) { return NoPatient("", bound); }
}
static class UpgCheck {
    static int fail; static List<string> outl = new List<string>();
    static void Ok(bool c, string what) { outl.Add((c ? "PASS  " : "FAIL  ") + what); if (!c) fail++; }
    static void Info(string s) { outl.Add("      " + s); }
    static long now;
    static string Bound(AppSettings s, string id) { if (id == "") return s.Source == "medtrum" ? s.MedBoundEnc : s.LibreBoundEnc; var p = s.People.First(x => x.Id == id); return p.Source == "medtrum" ? p.MedBoundEnc : p.LibreBoundEnc; }
    static string Plain(string enc) { if (string.IsNullOrEmpty(enc)) return ""; string p = Crypto.Unprotect(enc) ?? ""; return p == "" ? "<unreadable>" : p; }
    sealed class Run { public AppSettings S; public PeopleRoster R; public Engine Main; public Dictionary<string, UpgSrc> Src = new Dictionary<string, UpgSrc>(); }
    /// <summary>GlucoWin's start on the data folder: settings loaded (migrations), the main connection and each person's runner.</summary>
    static Run Start(string[] avail) {
        var r = new Run(); r.S = AppSettings.Load();
        r.Main = new Engine(r.S); var ms = new UpgSrc { Med = r.S.Source == "medtrum" }; foreach (var a in avail) ms.Patients[a] = a; r.Src[""] = ms; r.Main.SourceFactory = () => ms;
        r.R = new PeopleRoster(); var s = r.S; r.R.Make = c => new PersonRunner(s, c); r.R.Start = pr => { }; r.R.Sync(r.S);
        foreach (var pr in r.R.List) { if (pr.P.Source != "libre" && pr.P.Source != "medtrum") continue; var src = new UpgSrc { Med = pr.P.Source == "medtrum" }; foreach (var a in avail) src.Patients[a] = a; r.Src[pr.P.Id] = src; pr.Engine.SourceFactory = () => src; }
        return r;
    }
    static object Prop(object o, string n) { var t = o.GetType(); var p = t.GetProperty(n); if (p != null) return p.GetValue(o, null); var f = t.GetField(n); return f == null ? null : f.GetValue(o); }
    /// <summary>RC4's "this history's patient is unknown" state; false on a build without it.</summary>
    static bool Unknown(Engine e) { var v = Prop(e, "OwnerUnknown"); return v is bool && (bool)v; }
    static void SetBound(AppSettings s, string id, string v) { if (id == "") { if (s.Source == "medtrum") s.MedBoundEnc = v; else s.LibreBoundEnc = v; return; } var p = s.People.First(x => x.Id == id); if (p.Source == "medtrum") p.MedBoundEnc = v; else p.LibreBoundEnc = v; }
    static Engine Eng(Run r, string id) { return id == "" ? r.Main : r.R.List.First(x => x.P.Id == id).Engine; }
    static int Rows(Run r, string id) { return Eng(r, id).Store.CountBefore(long.MaxValue); }
    static void Poll(Run r, string id) { now += 300000; Eng(r, id).Poll(); }
    static void Stop(Run r) { r.Main.Stop(); foreach (var pr in r.R.List) pr.Engine.Stop(); }
    static Dictionary<string, int> Keys(AppSettings s) { return s.People.ToDictionary(p => p.Id, p => p.PhoneKey); }
    static readonly string[] Bound3 = { "", "anna", "mia" };
    static readonly Dictionary<string, int> Seeded = new Dictionary<string, int> { { "", 50 }, { "anna", 40 }, { "mia", 30 }, { "ben", 20 }, { "zed", 10 } };

    [STAThread] static int Main(string[] a) {
        string scen = a[0], label = a[1]; now = Gl.Now(); Gl.Clock = () => now;
        outl.Add("== " + label + " / " + scen);
        if (scen == "restart-b-only") {
            // a bound patient is gone after the upgrade and an unrelated patient is the account's only one
            var r = Start(new[] { "B" }); var keys = Keys(r.S); var before = Bound3.Concat(new[] { "zed" }).ToDictionary(x => x, x => Bound(r.S, x));
            foreach (var id in Bound3) Ok(Plain(before[id]) == "A", "'" + (id == "" ? "main" : id) + "' upgraded still bound to A");
            Ok(Plain(Bound(r.S, "zed")) == "<unreadable>", "zed's damaged binding is still there after the upgrade");
            foreach (var id in Seeded.Keys) Ok(id == "ben" || Rows(r, id) == Seeded[id], "'" + id + "' history readable, " + Seeded[id] + " readings (" + (id == "ben" ? "-" : Rows(r, id).ToString()) + ")");
            foreach (var id in Bound3.Concat(new[] { "zed" })) {
                int r0 = Rows(r, id); Poll(r, id); Poll(r, id);
                Ok(r.Src[id].LastPid == null && Rows(r, id) == r0, "'" + id + "' with only B: nothing read, no reading stored (" + (Rows(r, id) - r0) + ")");
                Ok(Bound(r.S, id) == before[id] && Plain(Bound(r.S, id)) != "B", "'" + id + "' binding not replaced by B (" + Plain(Bound(r.S, id)) + ")");
                Ok(Eng(r, id).LastError == UpgSrc.Gone(Bound(r.S, id)), "'" + id + "' says to choose the patient again");
            }
            Stop(r);
            var r2 = Start(new[] { "A", "B" });
            foreach (var id in Bound3) { int r0 = Rows(r2, id); Poll(r2, id); Poll(r2, id); Ok(r2.Src[id].LastPid == "A" && Rows(r2, id) == r0 + 2, "'" + id + "' with A back (and B): reads A again, a new reading on each of the 2 polls (" + (Rows(r2, id) - r0) + ")"); }
            { int r0 = Rows(r2, "zed"); Poll(r2, "zed"); Poll(r2, "zed"); Ok(r2.Src["zed"].LastPid == null && Rows(r2, "zed") == r0, "zed (unreadable binding) never reads until the patient is chosen again"); }
            Ok(Keys(r2.S).All(k => keys[k.Key] == k.Value), "PhoneBox keys unchanged: " + string.Join(", ", Keys(r2.S).Select(k => k.Key + "=" + k.Value)));
            Stop(r2);
            var r3 = Start(new string[0]);
            Ok(Rows(r3, "ben") == 20, "ben (unrelated) history unchanged: " + Rows(r3, "ben"));
            foreach (var id in Bound3) Ok(Rows(r3, id) == Seeded[id] + 2 && Plain(Bound(r3.S, id)) == "A", "'" + id + "' after another restart: " + Rows(r3, id) + " readings, bound to " + Plain(Bound(r3.S, id)));
            Stop(r3);
        } else if (scen == "race") {
            // the RC2 defect on upgraded data: nova binds during a People save, then the account shows only B
            var r = Start(new[] { "A" }); var nova = r.S.People.First(p => p.Id == "nova");
            var plan = r.S.People.Select(SourceIdentity.Clone).ToList(); plan.First(p => p.Id == "anna").Name = "Anna renamed";
            Poll(r, "nova");
            Ok(Plain(nova.LibreBoundEnc) == "A", "nova bound to A by its first poll (" + Plain(nova.LibreBoundEnc) + ")");
            bool ok = r.R.Commit(r.S, PeopleRoster.ChangedBy(plan, true), () => r.S.CommitSource(Pages.PeopleChange(r.S, plan)));
            Ok(ok, "People save (rename Anna) from a plan taken before nova bound");
            Poll(r, "nova"); Ok(r.Src["nova"].LastPid == "A" && Rows(r, "nova") == 1, "nova reads A (" + Rows(r, "nova") + ")");
            Stop(r);
            var r2 = Start(new[] { "B" });
            Ok(Plain(Bound(r2.S, "nova")) == "A", "after restart nova is still bound to A (" + Plain(Bound(r2.S, "nova")) + ")");
            Poll(r2, "nova"); Poll(r2, "nova");
            Ok(r2.Src["nova"].LastPid == null && Rows(r2, "nova") == 1, "after restart with only B: nothing from B (" + Rows(r2, "nova") + " readings)");
            Ok(r2.S.People.First(p => p.Id == "anna").Name == "Anna renamed", "the rename was kept");
            Ok(Rows(r2, "anna") == 40 && Rows(r2, "") == 50 && Rows(r2, "mia") == 30, "other histories unchanged");
            Stop(r2);
        } else if (scen == "persist-fail") {
            // first binding while settings.json cannot be written (read-only): nothing is read until it is saved
            string file = Paths.Get("settings.json"); File.SetAttributes(file, FileAttributes.ReadOnly);
            var r = Start(new[] { "A" }); var nova = r.S.People.First(p => p.Id == "nova");
            Poll(r, "nova"); Poll(r, "nova"); Poll(r, "nova");
            var disk = Json.De<AppSettings>(File.ReadAllText(file)).People.First(p => p.Id == "nova");
            Ok(Rows(r, "nova") == 0 && r.Src["nova"].LastPid == null, "write refused: no reading stored (" + Rows(r, "nova") + ")");
            Ok(string.IsNullOrEmpty(disk.LibreBoundEnc), "write refused: no binding on disk");
            Ok(Eng(r, "nova").LastError == Engine.UnsavedText(), "write refused: says the patient could not be saved");
            File.SetAttributes(file, FileAttributes.Normal);
            Poll(r, "nova"); Poll(r, "nova");
            disk = Json.De<AppSettings>(File.ReadAllText(file)).People.First(p => p.Id == "nova");
            Ok(Plain(disk.LibreBoundEnc) == "A", "write allowed again: binding A saved (" + Plain(disk.LibreBoundEnc) + ")");
            Ok(r.Src["nova"].LastPid == "A" && Rows(r, "nova") == 2, "write allowed again: reads A on both polls (" + Rows(r, "nova") + ")");
            Stop(r);
            var r2 = Start(new[] { "B" }); Poll(r2, "nova"); Poll(r2, "nova");
            Ok(r2.Src["nova"].LastPid == null && Rows(r2, "nova") == 2, "after restart with only B: nothing from B (" + Rows(r2, "nova") + " readings)");
            Stop(r2);
        } else if (scen == "lost") {
            // RC4, L8: data where an older build had lost the bindings of histories that already hold readings (main 50,
            // anna 40 LibreLinkUp, mia 30 Medtrum). Nothing can say whose those readings are, so no patient is taken
            // automatically, whatever the account lists, until the patient is chosen; a person with no history still binds.
            { var s0 = AppSettings.Load(); foreach (var id in Bound3) SetBound(s0, id, ""); s0.Save(); }
            var lost = Bound3;
            for (int round = 0; round < 2; round++) {
                var r = Start(new[] { "B" });
                string when = round == 0 ? "after the upgrade" : "after a restart";
                foreach (var id in lost) {
                    string who = "'" + (id == "" ? "main" : id) + "' (" + (id == "mia" ? "Medtrum" : "LibreLinkUp") + ", " + Seeded[id] + " readings, binding lost) ";
                    Ok(Rows(r, id) == Seeded[id] && Bound(r.S, id) == "", who + when + ": history intact, no binding");
                    for (int i = 0; i < 4; i++) Poll(r, id);
                    Ok(r.Src[id].LastPid == null, who + when + ": B is never read (" + (r.Src[id].LastPid ?? "none") + ")");
                    Ok(Rows(r, id) == Seeded[id], who + when + ": the history stays at " + Seeded[id] + " readings (" + Rows(r, id) + ")");
                    Ok(Bound(r.S, id) == "", who + when + ": B is not bound (" + Plain(Bound(r.S, id)) + ")");
                    Ok(Unknown(Eng(r, id)), who + when + ": reported as a history whose patient is unknown");
                    Ok(!string.IsNullOrEmpty(Eng(r, id).LastError), who + when + ": the person is told to choose the patient");
                }
                // a person with no history yet: the account's only patient is still taken (first use)
                if (round == 0) {
                    Poll(r, "nova");
                    Ok(Plain(Bound(r.S, "nova")) == "B" && Rows(r, "nova") == 0, "'nova' (no history) " + when + ": the first poll binds the only patient B and saves it before any reading (" + Rows(r, "nova") + ")");
                    Poll(r, "nova");
                    Ok(r.Src["nova"].LastPid == "B" && Rows(r, "nova") == 1, "'nova' (no history): the next poll reads B (" + Rows(r, "nova") + ")");
                }
                Stop(r);
            }
            var disk = AppSettings.Load();
            foreach (var id in lost) Ok(Bound(disk, id) == "", "'" + (id == "" ? "main" : id) + "' on disk: still no binding");
            // anna is resolved explicitly: patient B chosen, with a new history; her old 40 readings stay where they are
            var r2 = Start(new[] { "A", "B" });
            var anna = r2.S.People.First(p => p.Id == "anna"); string oldFile = anna.HistoryFile;
            var plan = r2.S.People.Select(SourceIdentity.Clone).ToList(); var pa = plan.First(p => p.Id == "anna");
            pa.LibrePatientId = "B"; pa.Id = HistoryIds.NewUnused(r2.S, plan.Select(p => p.Id).ToArray());
            bool ok = r2.R.Commit(r2.S, PeopleRoster.ChangedBy(plan, true), () => r2.S.CommitSource(Pages.PeopleChange(r2.S, plan)));
            Ok(ok, "anna: the explicit choice (B, new history) is saved");
            var na = r2.R.List.FirstOrDefault(x => x.P.Id == pa.Id);
            Ok(na != null, "anna: her connection runs with the new history");
            if (na != null) {
                var src = new UpgSrc { Med = false }; src.Patients["A"] = "A"; src.Patients["B"] = "B"; r2.Src[pa.Id] = src; na.Engine.SourceFactory = () => src;
                Poll(r2, pa.Id); Poll(r2, pa.Id);
                Ok(src.LastPid == "B" && Rows(r2, pa.Id) == 2, "anna: B goes to the new history only (" + Rows(r2, pa.Id) + ")");
            }
            Stop(r2);
            var r3 = Start(new string[0]);
            var oldStore = new DataStore { FileName = oldFile, ReadOnly = true }; oldStore.Load();
            int oldRows = oldStore.Range(0, long.MaxValue).Count();
            Ok(oldRows == 40, "anna's old history file still has its 40 readings (" + oldRows + ")");
            Ok(Rows(r3, "") == 50 && Rows(r3, "mia") == 30 && Rows(r3, "ben") == 20, "the other histories are unchanged");
            Stop(r3);
        }
        foreach (var l in outl) Console.WriteLine(l);
        Console.WriteLine("result " + (fail == 0 ? "ok" : fail + " failed"));
        return fail == 0 ? 0 : 1;
    }
}}
'@ | Set-Content "$root\repo\tests\TestsUpgradeBinding.cs" -Encoding ascii
(Get-Content "$root\repo\tests\run-tests.bat" -Raw).Replace('/main:GlucoPC.Tests.Runner', '/main:GlucoPC.Tests.UpgCheck').Replace('GlucoWinTests.exe', 'UpgCheck.exe') -replace "(?m)^tests.bin.UpgCheck.exe\s*$", "rem run by binding-upgrade.ps1" | Set-Content "$root\repo\tests\upg.bat" -Encoding ascii
$ErrorActionPreference = "Continue"; $c = cmd /c "cd /d `"$root\repo`" && tests\upg.bat" 2>&1; $ErrorActionPreference = "Stop"; if ($LASTEXITCODE) { $c; throw "compile failed" }
$exe = "$root\repo\tests\bin\UpgCheck.exe"
$report = New-Object System.Collections.Generic.List[string]
$report.Add("checked code: HEAD $head"); $report.Add("v2.10.8: $Old  sha256 $((Get-FileHash $Old).Hash)"); $report.Add("rc2: $Rc2  sha256 $((Get-FileHash $Rc2).Hash)"); if ($Rc3) { $report.Add("rc3: $Rc3  sha256 $((Get-FileHash $Rc3).Hash)") }
$bad = 0
$builds = @(@("v2.10.8", $Old), @("rc2", $Rc2)); if ($Rc3) { $builds += ,@("rc3", $Rc3) }
foreach ($b in $builds) {
    foreach ($sc in "restart-b-only", "race", "persist-fail", "lost") {
        $d = Join-Path $root "$($b[0])-$sc"
        $ErrorActionPreference = "Continue"; $o = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here "binding-seed.ps1") -Exe $b[1] -Data $d 2>&1; $ErrorActionPreference = "Stop"; if ($LASTEXITCODE) { throw "seed failed: $o" }
        $env:GLUCOWIN_DATA = $d
        $ErrorActionPreference = "Continue"; $res = & $exe $sc $b[0] 2>&1; $code = $LASTEXITCODE; $ErrorActionPreference = "Stop"
        $res | ForEach-Object { $report.Add("$_") }; if ($code -ne 0) { $bad++ }
    }
}
$report.Add(""); $report.Add("binding upgrade: " + $(if ($bad -eq 0) { "ALL PASSED" } else { "$bad scenario(s) failed" }))
$report | Set-Content (Join-Path $Out "binding-upgrade.txt") -Encoding utf8
$report
exit $(if ($bad -eq 0) { 0 } else { 1 })
