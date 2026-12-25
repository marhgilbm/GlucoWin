# Regression tests for evaluate-run.ps1 (the interactive launcher's pass/fail decision). Each case builds a synthetic
# evidence folder in a temporary directory, breaks one thing, and checks the exit code and the reason given.
#
#   powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tests\interactive\evaluate-tests.ps1
param()
$ErrorActionPreference = "Stop"
$eval = Join-Path $PSScriptRoot "evaluate-run.ps1"
$tmp = Join-Path ([IO.Path]::GetTempPath()) ("gw-eval-tests-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory $tmp | Out-Null
$script:passed = 0; $script:failed = 0
$plan = "cold|cold1|--fresh;warm|warm|--fresh;rollback|rollback|--fresh;selftest-fail|selftest|--fresh"

function Write-Utf8([string]$path, [string[]]$lines) { [IO.File]::WriteAllLines($path, $lines, (New-Object Text.UTF8Encoding($false))) }
function T([string]$a, [string]$b, [string]$c) { ($a, $b, $c) -join "`t" }
# timings row: run tag kind anim from to down click handled anypaint idle animdone gap timeout over250 trpaint correct
function Timing([string]$tag, [string]$kind, [string]$from, [string]$to, [int]$correct, [int]$gap, [int]$tr = 40) {
    @("r", $tag, $kind, "on", $from, $to, "15", "100", "110", "$tr", "120", "400", "$gap", "", "0", "$tr", $(if ($correct -lt 0) { "" } else { "$correct" })) -join "`t"
}

function New-Evidence([string]$name) {
    $d = Join-Path $tmp ($name -replace "[^A-Za-z0-9]+", "-"); New-Item -ItemType Directory $d | Out-Null
    Write-Utf8 (Join-Path $d "run-info.txt") @("run`t$name", "exeSha256`tabc", "plan`t$plan", "finished`t2026-12-25T00:00:00`tcomplete")
    $tags = @(@("cold1", "cold", 10, 0, 0, 0), @("warm", "warm", 12, 0, 0, 0), @("rollback", "rollback", 20, 0, 1, 2), @("selftest", "selftest-fail", 1, 1, 0, 1))
    $ph = @(); $res = @(); $ver = @()
    foreach ($t in $tags) {
        $ph += "$($t[0])`t$($t[5])"
        $res += "$name`t$($t[0])`t$($t[2])`t$($t[3])`t$($t[4])`t$($t[5])"
        $log = @("    100  ==== phase $($t[1])")
        if ($t[4] -gt 0) { $log += "    200  BLOCKED  rollback 4: needs a provider service that is off in the Sandbox" }
        if ($t[3] -gt 0) { $log += "    300  FAIL  deliberate failure: the harness must exit unsuccessfully" }
        $log += "    400  RESULT $($t[1]): $($t[2]) passed, $($t[3]) failed, $($t[4]) blocked"
        Write-Utf8 (Join-Path $d "log-$($t[0]).txt") $log
        $pic = "001-$($t[0])-x.png"; [IO.File]::WriteAllBytes((Join-Path $d $pic), [Text.Encoding]::ASCII.GetBytes("picture $($t[0])"))
        $h = (Get-FileHash (Join-Path $d $pic) -Algorithm SHA256).Hash.ToLowerInvariant()
        Write-Utf8 (Join-Path $d "manifest-$($t[0]).tsv") @("seq`trun`tcheckpoint`taction`tms`texpected`tobserved`thwnd`tdpi`tmethod`tfile`tsha256`tstate`tresult`tnote",
            "1`t$name`tx`ty`t1`te`te`t1`t120`tm`t$pic`t$h`tsame`tpass`tvalid")
        $ver += "$($t[0]): 1 pictures, 0 failures, 0 blocked"
    }
    $ph += "verify`t0"; $ver += "exit code 0"
    Out-File -FilePath (Join-Path $d "phases.txt") -InputObject $ph   # UTF-16, as the Sandbox writes it
    Write-Utf8 (Join-Path $d "results.txt") $res
    Write-Utf8 (Join-Path $d "verify.txt") $ver
    Write-Utf8 (Join-Path $d "timings.tsv") @(
        (Timing "cold1" "cold" "Dashboard" "General" 640 120), (Timing "cold1" "cold" "General" "Dashboard" 180 60),
        (Timing "warm" "warm" "Dashboard" "General" 600 100), (Timing "warm" "warm" "General" "Dashboard" 190 60),
        (Timing "warm" "warm" "Dashboard" "General" 700 90))
    Write-Utf8 (Join-Path $d "done.txt") @("done")
    return $d
}
function Run-Eval([string]$d) { $o = & powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $eval -Evidence $d 2>&1; return @{ Code = $LASTEXITCODE; Summary = (Get-Content (Join-Path $d "summary.txt") -Raw -ErrorAction SilentlyContinue) + ($o -join "`n") } }
function Check([string]$name, [scriptblock]$break, [int]$code, [string]$reason) {
    $d = New-Evidence $name
    & $break $d
    $r = Run-Eval $d
    $ok = $r.Code -eq $code -and ($reason -eq "" -or $r.Summary -match $reason)
    if ($ok) { $script:passed++; Write-Output "  PASS  $name (exit $($r.Code))" }
    else { $script:failed++; Write-Output "  FAIL  ${name}: expected exit $code$(if ($reason) { " and /$reason/" }), got exit $($r.Code)"; Write-Output ($r.Summary -split "`n" | Select-Object -First 30 | ForEach-Object { "        $_" }) }
}
function Set-Phase([string]$d, [string]$tag, [string]$code) { $f = Join-Path $d "phases.txt"; $l = @(Get-Content $f | Where-Object { $_ -notmatch "^$tag`t" }); if ($code -ne "") { $l += "$tag`t$code" }; Out-File -FilePath $f -InputObject $l }
function Set-Result([string]$d, [string]$tag, [string]$counts) { $f = Join-Path $d "results.txt"; Write-Utf8 $f @(Get-Content $f | ForEach-Object { if ($_ -match "`t$tag`t") { ($_.Split("`t")[0..1] + $counts.Split(" ")) -join "`t" } else { $_ } }) }
function Set-LogResult([string]$d, [string]$tag, [string]$phase, [string]$line) { $f = Join-Path $d "log-$tag.txt"; Write-Utf8 $f @(Get-Content $f | ForEach-Object { if ($_ -match "RESULT") { "    400  RESULT ${phase}: $line" } else { $_ } }) }

try {
    Write-Output "evaluate-run.ps1 regression tests"
    # the baseline has one blocked scenario and one warm 700 ms paint: fix the paint for the clean cases
    $warmOk = { param($d) $f = Join-Path $d "timings.tsv"; Write-Utf8 $f @(Get-Content $f | ForEach-Object { $_ -replace "`t700$", "`t420" }) }
    $noBlock = { param($d) Set-Result $d "rollback" "20 0 0 0"; Set-Phase $d "rollback" "0"; Set-LogResult $d "rollback" "rollback" "20 passed, 0 failed, 0 blocked"; & $warmOk $d }

    Check "all passed" $noBlock 0 "all targets met"
    Check "blocked only: never counted as passed" $warmOk 2 "BLOCKED.*rollback 4"
    Check "unexpected failure in a phase" { param($d) & $noBlock $d; Set-Result $d "warm" "11 1 0 1"; Set-Phase $d "warm" "1"; Set-LogResult $d "warm" "warm" "11 passed, 1 failed, 0 blocked" } 1 "warm.*1 failed"
    Check "phase timed out" { param($d) & $noBlock $d; Set-Phase $d "warm" "timeout" } 1 "warm.*timed out"
    Check "planned phase missing" { param($d) & $noBlock $d; Set-Phase $d "warm" "" } 1 "warm.*missing from phases"
    Check "phase missing from results" { param($d) & $noBlock $d; $f = Join-Path $d "results.txt"; Write-Utf8 $f @(Get-Content $f | Where-Object { $_ -notmatch "`twarm`t" }) } 1 "missing from results"
    Check "run did not finish" { param($d) & $noBlock $d; Remove-Item (Join-Path $d "done.txt") } 1 "did not finish"
    Check "screenshot verification failed" { param($d) & $noBlock $d; $f = Join-Path $d "verify.txt"; Write-Utf8 $f @(Get-Content $f | ForEach-Object { $_ -replace "^warm: 1 pictures, 0 failures", "warm: 1 pictures, 1 failures" }) } 1 "pictures failed verification"
    Check "verify phase failed" { param($d) & $noBlock $d; Set-Phase $d "verify" "1" } 1 "verification exit 1"
    Check "screenshot changed after validation" { param($d) & $noBlock $d; [IO.File]::WriteAllBytes((Join-Path $d "001-warm-x.png"), [byte[]](1, 2, 3)) } 1 "SHA-256 differs"
    Check "screenshot missing" { param($d) & $noBlock $d; Remove-Item (Join-Path $d "001-cold1-x.png") } 1 "listed in the manifest but missing"
    Check "manifest missing" { param($d) & $noBlock $d; Remove-Item (Join-Path $d "manifest-warm.tsv") } 1 "manifest-warm.tsv missing"
    Check "results inconsistent with exit code" { param($d) & $noBlock $d; Set-Result $d "warm" "12 0 0 1"; Set-Phase $d "warm" "1" } 1 "inconsistent"
    Check "log RESULT inconsistent with results" { param($d) & $noBlock $d; Set-LogResult $d "warm" "warm" "13 passed, 0 failed, 0 blocked" } 1 "RESULT line does not match"
    Check "negative test unexpectedly succeeded" { param($d) & $noBlock $d; Set-Result $d "selftest" "2 0 0 0"; Set-Phase $d "selftest" "0"; Set-LogResult $d "selftest" "selftest-fail" "2 passed, 0 failed, 0 blocked" } 1 "deliberately failing phase did not fail"
    Check "phase run but not planned" { param($d) & $noBlock $d; $f = Join-Path $d "phases.txt"; Out-File -FilePath $f -InputObject (@(Get-Content $f) + "extra`t0") } 1 "not in the plan"
    Check "warm paint over 500 ms" { } 3 "first correct paint 700 ms > 500"
    Check "cold paint over 1 s" { param($d) & $noBlock $d; Write-Utf8 (Join-Path $d "timings.tsv") @((Timing "cold1" "cold" "Dashboard" "General" 1100 120)) } 3 "first correct paint 1100 ms > 1000"
    Check "heartbeat gap over 250 ms" { param($d) & $noBlock $d; Write-Utf8 (Join-Path $d "timings.tsv") @((Timing "warm" "warm" "Dashboard" "General" 300 300)) } 3 "UI heartbeat gap 300 ms > 250"
    Check "fast transition frame does not hide a slow correct paint" { param($d) & $noBlock $d; Write-Utf8 (Join-Path $d "timings.tsv") @((Timing "warm" "warm" "Dashboard" "General" 1050 80 30)) } 3 "first correct paint 1050 ms > 1000"
    Check "missing correct paint is a miss" { param($d) & $noBlock $d; Write-Utf8 (Join-Path $d "timings.tsv") @((Timing "warm" "warm" "Dashboard" "General" -1 80)) } 3 "no correct paint"
    Check "click on the page already shown is not a navigation" { param($d) & $noBlock $d; Write-Utf8 (Join-Path $d "timings.tsv") @((Timing "warm" "same-page" "Dashboard" "Dashboard" 4000 900)) } 0 ""
    Check "returning to the Dashboard is never a first visit" { param($d) & $noBlock $d; Write-Utf8 (Join-Path $d "timings.tsv") @((Timing "cold1" "cold" "General" "Dashboard" 700 60)) } 3 "warm.*700 ms > 500"
    Check "functional failure outranks performance" { param($d) Set-Phase $d "warm" "timeout" } 1 ""
    Check "performance outranks blocked" { } 3 "BLOCKED"
}
finally { Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue }
Write-Output ""
if ($script:failed -eq 0) { Write-Output "ALL PASSED: $($script:passed) passed"; exit 0 } else { Write-Output "FAILED: $($script:failed) failed, $($script:passed) passed"; exit 1 }
