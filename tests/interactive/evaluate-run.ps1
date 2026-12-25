# Decides whether an interactive run passed, from its evidence folder only (the Sandbox has closed by then).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\interactive\evaluate-run.ps1 -Evidence C:\GlucoWinTest\evidence\<RunId>
#
# Writes summary.txt (for people) and evaluation.tsv (one row per check) into the evidence folder, and exits with:
#   0  every planned phase passed, every screenshot validated, every performance target met
#   1  a functional failure: a phase failed or timed out, a planned phase or its evidence is missing or inconsistent, a
#      screenshot failed validation, or a deliberately failing phase (negative test) did not fail
#   2  no failure and every performance target met, but some scenarios were BLOCKED (not run: never counted as passed)
#   3  no functional failure, but a performance target was missed (reported separately from the functional result)
# When several apply, the lowest-numbered failing class wins: 1, then 3, then 2.
#
# Performance targets (unchanged from the QA handoff; never raised to make a run pass):
#   first visit to a page in a process (a "cold" page build): first correct paint within 1000 ms
#   any other navigation ("warm"): first correct paint within 500 ms
#   UI-thread heartbeat: no gap over 250 ms during a navigation (reported where it is not met)
# "First correct paint" is the first paint that shows the destination page in full; the transition's first frame (which
# still shows the page being left) is reported but never counts. A click on the page already shown is not a navigation.
param(
    [Parameter(Mandatory = $true)][string]$Evidence,
    [string]$Plan = "",
    [int]$ColdMs = 1000,
    [int]$WarmMs = 500,
    [int]$GapMs = 250
)
$ErrorActionPreference = "Stop"
$inv = [Globalization.CultureInfo]::InvariantCulture
$rows = New-Object System.Collections.Generic.List[object]
function Add-Row([string]$class, [string]$status, [string]$what, [string]$detail) {
    $rows.Add([pscustomobject]@{ Class = $class; Status = $status; What = $what; Detail = $detail })
}
function Read-Lines([string]$name) { $f = Join-Path $Evidence $name; if (Test-Path $f) { @(Get-Content $f | Where-Object { $_.Trim() -ne "" }) } else { $null } }

if (-not (Test-Path $Evidence)) { Write-Output "Evidence folder not found: $Evidence"; exit 1 }

# ---- the plan: from the argument, else from run-info.txt
$info = @{}
$ri = Read-Lines "run-info.txt"
if ($ri) { foreach ($l in $ri) { $i = $l.IndexOf("`t"); if ($i -gt 0) { $info[$l.Substring(0, $i).Trim([char]0xFEFF)] = $l.Substring($i + 1) } } }
if ($Plan -eq "") { $Plan = [string]$info["plan"] }
if ($Plan -eq "") { Add-Row "functional" "FAIL" "plan" "no plan given and none in run-info.txt" }
$planned = @()
foreach ($step in $Plan.Split(";")) {
    if ($step.Trim() -eq "") { continue }
    $p = $step.Split("|"); $opt = if ($p.Count -gt 2) { $p[2] } else { "" }
    $planned += [pscustomobject]@{ Phase = $p[0]; Tag = $p[1]; Negative = ($p[0] -eq "selftest-fail" -or $opt -match "--expect-fail") }
}

# ---- the run finished
if (-not (Test-Path (Join-Path $Evidence "done.txt"))) { Add-Row "functional" "FAIL" "run" "done.txt missing: the run did not finish (timed out or stopped)" }
if ($info.ContainsKey("finished") -and $info["finished"] -notmatch "complete") { Add-Row "functional" "FAIL" "run" "run-info: $($info['finished'])" }
if (-not $info["exeSha256"]) { Add-Row "functional" "FAIL" "run" "run-info.txt does not name the tested build (exeSha256)" }

# ---- phases: exit codes, result counts, logs, manifests
$phases = @{}
$pl = Read-Lines "phases.txt"
if ($pl) { foreach ($l in $pl) { $c = $l.Split("`t"); if ($c.Count -ge 2) { $phases[$c[0].Trim([char]0xFEFF)] = $c[1].Trim() } } }
$results = @{}
$rl = Read-Lines "results.txt"
if ($rl) { foreach ($l in $rl) { $c = $l.Split("`t"); if ($c.Count -ge 6) { $results[$c[1]] = [pscustomobject]@{ Pass = [int]$c[2]; Fail = [int]$c[3]; Blocked = [int]$c[4]; Exit = [int]$c[5] } } } }

foreach ($ph in $planned) {
    $t = $ph.Tag; $what = "phase $t ($($ph.Phase))"
    if (-not $phases.ContainsKey($t)) { Add-Row "functional" "FAIL" $what "missing from phases.txt: the phase never ran or never ended"; continue }
    $code = $phases[$t]
    if ($code -eq "timeout") { Add-Row "functional" "FAIL" $what "timed out"; continue }
    $r = $results[$t]
    if ($null -eq $r) { Add-Row "functional" "FAIL" $what "missing from results.txt"; continue }
    if ([string]$r.Exit -ne $code) { Add-Row "functional" "FAIL" $what "inconsistent: phases.txt says exit $code, results.txt says $($r.Exit)" }
    $expectExit = if ($r.Fail -gt 0) { 1 } elseif ($r.Blocked -gt 0) { 2 } else { 0 }
    if ($r.Exit -ne $expectExit) { Add-Row "functional" "FAIL" $what "inconsistent: $($r.Pass) passed, $($r.Fail) failed, $($r.Blocked) blocked, but exit $($r.Exit)" }
    $log = Join-Path $Evidence "log-$t.txt"
    if (-not (Test-Path $log)) { Add-Row "functional" "FAIL" $what "log-$t.txt missing" }
    else {
        $res = Select-String -Path $log -Pattern ("RESULT " + [regex]::Escape($ph.Phase) + ": (\d+) passed, (\d+) failed, (\d+) blocked") | Select-Object -Last 1
        if (-not $res) { Add-Row "functional" "FAIL" $what "the log has no RESULT line" }
        elseif ([int]$res.Matches[0].Groups[1].Value -ne $r.Pass -or [int]$res.Matches[0].Groups[2].Value -ne $r.Fail -or [int]$res.Matches[0].Groups[3].Value -ne $r.Blocked) {
            Add-Row "functional" "FAIL" $what "inconsistent: the log's RESULT line does not match results.txt" }
    }
    if (-not (Test-Path (Join-Path $Evidence "manifest-$t.tsv"))) { Add-Row "functional" "FAIL" $what "manifest-$t.tsv missing" }
    if ($ph.Negative) {
        if ($r.Fail -ge 1 -and $r.Exit -eq 1) { Add-Row "negative" "PASS" $what "failed as designed ($($r.Fail) deliberate failure)" }
        else { Add-Row "functional" "FAIL" $what "a deliberately failing phase did not fail (exit $($r.Exit), $($r.Fail) failed): the harness cannot report failures" }
        continue
    }
    if ($r.Exit -eq 0 -and $r.Fail -eq 0 -and $r.Blocked -eq 0) { Add-Row "functional" "PASS" $what "$($r.Pass) passed" }
    elseif ($r.Fail -gt 0 -or $r.Exit -eq 1) { Add-Row "functional" "FAIL" $what "$($r.Fail) failed ($($r.Pass) passed, $($r.Blocked) blocked)" }
    elseif ($r.Exit -eq 2) {
        $why = @(); if (Test-Path $log) { $why = @(Select-String -Path $log -Pattern "BLOCKED\s+(.*)$" | ForEach-Object { $_.Matches[0].Groups[1].Value.Trim() }) }
        Add-Row "functional" "PASS" $what "$($r.Pass) passed"
        foreach ($b in $why) { Add-Row "blocked" "BLOCKED" $what $b }
        if ($why.Count -eq 0) { Add-Row "blocked" "BLOCKED" $what "$($r.Blocked) blocked (no reason in the log)" }
    }
    else { Add-Row "functional" "FAIL" $what "unexpected exit code $($r.Exit)" }
}
# phases that ran but were not planned are reported, not trusted
foreach ($k in $phases.Keys) { if ($k -ne "verify" -and -not ($planned | Where-Object { $_.Tag -eq $k })) { Add-Row "functional" "FAIL" "phase $k" "ran but is not in the plan" } }

# ---- screenshots: the independent verify phase, and every picture's file and hash
if (-not $phases.ContainsKey("verify")) { Add-Row "functional" "FAIL" "verify" "the screenshot verification phase did not run" }
elseif ($phases["verify"] -ne "0") { Add-Row "functional" "FAIL" "verify" "screenshot verification exit $($phases['verify'])" }
$vl = Read-Lines "verify.txt"
if (-not $vl) { Add-Row "functional" "FAIL" "verify" "verify.txt missing" }
else {
    foreach ($ph in $planned) {
        $m = $vl | Where-Object { $_ -match ("^" + [regex]::Escape($ph.Tag) + ": (\d+) pictures, (\d+) failures") } | Select-Object -First 1
        if (-not $m) { Add-Row "functional" "FAIL" "screenshots $($ph.Tag)" "not in verify.txt" }
        elseif (([string]$m) -match ": (\d+) pictures, (\d+) failures" -and [int]$Matches[2] -gt 0) { Add-Row "functional" "FAIL" "screenshots $($ph.Tag)" "$($Matches[2]) of $($Matches[1]) pictures failed verification" }
    }
    if (-not ($vl | Where-Object { $_ -match "^exit code 0" })) { Add-Row "functional" "FAIL" "verify" "verify.txt does not end with exit code 0" }
}
$pics = 0; $badPics = 0; $negPics = 0
foreach ($ph in $planned) {
    $mf = Join-Path $Evidence "manifest-$($ph.Tag).tsv"
    if (-not (Test-Path $mf)) { continue }
    foreach ($row in (Import-Csv $mf -Delimiter "`t")) {
        if (-not $row.file) { continue }
        $pics++
        $f = Join-Path $Evidence $row.file
        if (-not (Test-Path $f)) { $badPics++; Add-Row "functional" "FAIL" "screenshot $($row.file)" "listed in the manifest but missing"; continue }
        $h = (Get-FileHash $f -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($h -ne $row.sha256) { $badPics++; Add-Row "functional" "FAIL" "screenshot $($row.file)" "SHA-256 differs from the manifest (changed after it was validated)" }
        if ($row.result -eq "expected-fail") { $negPics++ }
        elseif ($row.result -ne "pass" -and $row.result -ne "blocked") { $badPics++; Add-Row "functional" "FAIL" "screenshot $($row.file)" "manifest result '$($row.result)'" }
    }
}
Add-Row "screenshots" $(if ($badPics -eq 0) { "PASS" } else { "FAIL" }) "screenshots" "$pics pictures checked against their manifests, $badPics bad ($negPics deliberately wrong pictures, correctly rejected by the validator)"

# ---- performance: navigation timings
$perf = New-Object System.Collections.Generic.List[object]
$tl = Read-Lines "timings.tsv"
if ($tl) {
    $seen = @{}
    foreach ($l in $tl) {
        $c = $l.Split("`t")
        if ($c.Count -lt 15) { continue }
        $tag = $c[1]; $kind = $c[2]; $to = $c[5]
        if ($kind -eq "same-page" -or $c[4] -eq $to) { continue }   # not a navigation
        $key = "$tag|$to"; $cold = ($to -ne "Dashboard") -and -not $seen.ContainsKey($key); $seen[$key] = 1   # the Dashboard is built when the window opens
        $num = { param($s) if ($s -eq $null -or $s -eq "") { -1 } else { [double]::Parse($s, $inv) } }
        $correct = if ($c.Count -ge 17) { & $num $c[16] } else { -2 }   # -2: an older harness without the measurement
        $perf.Add([pscustomobject]@{ Tag = $tag; Kind = $kind; Anim = $c[3]; From = $c[4]; To = $to; Cold = $cold
            Handled = (& $num $c[8]); AnyPaint = (& $num $c[9]); TrPaint = $(if ($c.Count -ge 16) { & $num $c[15] } else { -1 })
            Correct = $correct; AnimDone = (& $num $c[11]); Gap = (& $num $c[12]); GapTimeout = ($c[13] -ne "") })
    }
}
foreach ($n in $perf) {
    $limit = if ($n.Cold) { $ColdMs } else { $WarmMs }
    $label = "$($n.Tag) $($n.From) -> $($n.To) ($(if ($n.Cold) { 'first visit' } else { 'warm' }), animations $($n.Anim))"
    if ($n.Correct -eq -2) { Add-Row "performance" "MISS" $label "no first-correct-paint measurement (older harness)" }
    elseif ($n.Correct -lt 0) { Add-Row "performance" "MISS" $label "no correct paint of the destination was recorded" }
    elseif ($n.Correct -gt $limit) { Add-Row "performance" "MISS" $label ("first correct paint {0:0} ms > {1} ms" -f $n.Correct, $limit) }
    if ($n.GapTimeout -or $n.Gap -gt $GapMs) { Add-Row "performance" "MISS" $label ("UI heartbeat gap {0:0} ms > {1} ms{2}" -f $n.Gap, $GapMs, $(if ($n.GapTimeout) { " (timed out)" } else { "" })) }
}

# ---- reading, alarm and PhoneBox latency during navigation (reported; no target is set for these)
$live = New-Object System.Collections.Generic.List[object]
$ll = Read-Lines "live.tsv"
if ($ll) {
    foreach ($l in $ll) {
        $c = $l.Split("`t"); if ($c.Count -lt 17) { continue }
        foreach ($k in 7, 8, 9) { if ($c[$k] -eq "TIMEOUT") { Add-Row "functional" "FAIL" "live $($c[1]) round $($c[4])" "a reading did not arrive" } }
        $live.Add([pscustomobject]@{ Tag = $c[1]; Reading = (@($c[7], $c[8], $c[9]) | Where-Object { $_ -ne "TIMEOUT" } | ForEach-Object { [double]$_ } | Measure-Object -Maximum).Maximum
            Correct = $(if ($c.Count -ge 20 -and $c[17] -ne "missing") { [double]$c[17] } else { $null })
            Alarm = $(if ($c.Count -ge 20 -and $c[18] -ne "none") { [double]$c[18] } else { $null })
            PhoneBox = $(if ($c.Count -ge 20 -and $c[19] -ne "none") { [double]$c[19] } else { $null }) })
    }
}

# ---- the summary
$fail = @($rows | Where-Object { $_.Status -eq "FAIL" }).Count
$miss = @($rows | Where-Object { $_.Status -eq "MISS" }).Count
$blocked = @($rows | Where-Object { $_.Status -eq "BLOCKED" }).Count
$code = if ($fail -gt 0) { 1 } elseif ($miss -gt 0) { 3 } elseif ($blocked -gt 0) { 2 } else { 0 }
$out = New-Object System.Collections.Generic.List[string]
$out.Add("Interactive run evaluation: $Evidence")
$out.Add("Functional: " + $(if ($fail -gt 0) { "FAILED ($fail failures)" } else { "passed" }) + "; blocked scenarios: $blocked (not run, not counted as passed); performance: " + $(if ($miss -gt 0) { "$miss targets missed" } else { "all targets met" }))
$out.Add("Exit code $code (0 all passed, 1 functional failure, 2 blocked scenarios only, 3 performance targets missed)")
$out.Add("")
$stat = {
    param($vals)
    $v = @($vals | Where-Object { $_ -ne $null -and $_ -ge 0 } | Sort-Object)
    if ($v.Count -eq 0) { return "n/a" }
    "median {0:0}, worst {1:0} (n={2})" -f $v[[int][math]::Floor(($v.Count - 1) / 2)], $v[$v.Count - 1], $v.Count
}
if ($perf.Count -gt 0) {
    $out.Add("Navigation (ms after the press; same-page clicks excluded)")
    foreach ($g in ($perf | Group-Object { "$(if ($_.Cold) { 'first visit' } else { 'warm' }), animations $($_.Anim)" } | Sort-Object Name)) {
        $out.Add("  $($g.Name):")
        $out.Add("    first correct paint  " + (& $stat ($g.Group | ForEach-Object { $_.Correct })))
        $out.Add("    first transition frame " + (& $stat ($g.Group | ForEach-Object { $_.TrPaint })))
        $out.Add("    handled (worst response) " + (& $stat ($g.Group | ForEach-Object { $_.Handled })))
        $out.Add("    animation done       " + (& $stat ($g.Group | ForEach-Object { $_.AnimDone })))
        $out.Add("    UI heartbeat gap     " + (& $stat ($g.Group | ForEach-Object { $_.Gap })) + "; over $GapMs ms: " + @($g.Group | Where-Object { $_.Gap -gt $GapMs }).Count)
    }
    $out.Add("")
}
if ($live.Count -gt 0) {
    $out.Add("Live readings during navigation (ms after the poll)")
    foreach ($g in ($live | Group-Object Tag | Sort-Object Name)) {
        $out.Add("  $($g.Name): slowest reading per round " + (& $stat ($g.Group | ForEach-Object { $_.Reading })) + "; alarm presented " + (& $stat ($g.Group | ForEach-Object { $_.Alarm })) + "; PhoneBox request " + (& $stat ($g.Group | ForEach-Object { $_.PhoneBox })) + "; destination correct paint " + (& $stat ($g.Group | ForEach-Object { $_.Correct })))
    }
    $out.Add("")
}
foreach ($cls in "functional", "negative", "screenshots", "blocked", "performance") {
    $sel = @($rows | Where-Object { $_.Class -eq $cls })
    if ($sel.Count -eq 0) { continue }
    $out.Add("[$cls]")
    foreach ($r in $sel) { $out.Add(("  {0,-8} {1}: {2}" -f $r.Status, $r.What, $r.Detail)) }
}
$out | Set-Content (Join-Path $Evidence "summary.txt") -Encoding UTF8
($rows | ForEach-Object { "$($_.Class)`t$($_.Status)`t$($_.What)`t$($_.Detail)" }) | Set-Content (Join-Path $Evidence "evaluation.tsv") -Encoding UTF8
$out | Select-Object -First 3 | Write-Output
exit $code
