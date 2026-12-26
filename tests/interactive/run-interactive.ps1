# Runs the interactive Windows harness in a fresh Windows Sandbox (networking off) and keeps the evidence on the host.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\interactive\run-interactive.ps1 -Exe GlucoWin.exe -RunId cand1
#
# -Exe      the GlucoWin.exe to test (copied into the kit; never the installed copy)
# -RunId    a name for this run; evidence goes to C:\GlucoWinTest\evidence\<RunId> (outside Temp, kept after the Sandbox closes)
# -Plan     phases to run, separated by ';', each "phase|tag|options" (default: the full acceptance plan)
# The Sandbox window opens on this PC while the run lasts; do not use the mouse or keyboard inside it meanwhile.
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$RunId,
    [string]$Plan = "",
    [string]$OldExe = "",     # v2.10.8 build for the --upgrade steps (seeds that version's data inside the Sandbox)
    [int]$TimeoutMin = 90,
    [switch]$KeepOpen
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$harness = Join-Path $root "tests\bin\interactive\GlucoWinUi.exe"
if (-not (Test-Path $harness)) { throw "Build the harness first: tests\interactive\build-interactive.bat" }
$base = "C:\GlucoWinTest"
$kit = Join-Path $base "ui\$RunId"; $ev = Join-Path $base "evidence\$RunId"
if (Test-Path $ev) { throw "Evidence folder $ev exists already: choose another -RunId" }
New-Item -ItemType Directory -Force $kit, $ev | Out-Null
Copy-Item $Exe (Join-Path $kit "GlucoWin.exe"); Copy-Item $harness (Join-Path $kit "GlucoWinUi.exe")
if ($OldExe) { Copy-Item $OldExe (Join-Path $kit "GlucoWin-old.exe"); Copy-Item (Join-Path $root "tests\upgrade\driver.ps1") (Join-Path $kit "driver.ps1") }
if ($Plan -eq "") {
    $Plan = "cold|cold1|--fresh --capture;cold|cold2|--fresh;cold|cold3|--fresh;cold|cold4|--fresh;cold|cold5|--fresh;" +
            "warm|warm|--fresh;" +
            "save|save-short|--fresh --name=short;restart|restart-short|--expect=save-short;save|save-400|--name=400 --side=folded;restart|restart-400|--expect=save-400;" +
            "save|save-1024|--name=1024 --rebuild;restart|restart-1024|--expect=save-1024;save-negative|save-negative|;" +
            "rollback|rollback|--fresh --alarms;live|live-hidden|--fresh --alarms --ov=off;live|live-main|--fresh --alarms --ov=main;live|live-all|--fresh --alarms --ov=all;live|live-silent|--fresh --alarms --ov=all --silent;" +
            "own|own|--fresh;soak|soak|--fresh;" +
            "privacy|privacy|--fresh --prodcapture --ov=all;addperson|addperson|--fresh --phonebox;export|export|--fresh --dash=Anna;tray|tray|--fresh;bindrace|bindrace|--fresh --libre;bindcheck|bindcheck|;lostbind|lostbind|--fresh --libre --lost;" +
            $(if ($OldExe) { "upgrade|upgrade|--upgrade;upgrade|upgrade-restart|--upgrade-expect=`$o\upgrade-expect-upgrade.txt;" } else { "" }) +
            "selftest-fail|selftest|--fresh"
}
$info = [ordered]@{
    run = $RunId; exe = (Resolve-Path $Exe).Path; exeSha256 = (Get-FileHash $Exe -Algorithm SHA256).Hash.ToLowerInvariant()
    harnessSha256 = (Get-FileHash $harness -Algorithm SHA256).Hash.ToLowerInvariant()
    commit = (git -C $root rev-parse HEAD); dirty = [bool](git -C $root status --porcelain -- src tests); started = (Get-Date).ToString("s"); plan = $Plan
}
$info.GetEnumerator() | ForEach-Object { "$($_.Key)`t$($_.Value)" } | Set-Content (Join-Path $ev "run-info.txt") -Encoding UTF8
$lines = @(('$k = "' + $kit + '"; $o = "' + $ev + '"; $d = Join-Path $env:TEMP "gw-data"'),
    ('"sandbox " + (Get-CimInstance Win32_OperatingSystem).Caption + " " + [Environment]::OSVersion.Version + "; scale " + (Get-ItemProperty "HKCU:\Control Panel\Desktop\WindowMetrics" -Name AppliedDPI -ErrorAction SilentlyContinue).AppliedDPI + " dpi; screen " + (Get-CimInstance Win32_VideoController | Select-Object -First 1).VideoModeDescription | Out-File -Append "$o\environment.txt"'))
foreach ($step in $Plan.Split(";")) {
    if ($step.Trim() -eq "") { continue }
    $p = $step.Split("|"); $ph = $p[0]; $tag = $p[1]; $opt = if ($p.Count -gt 2) { $p[2] } else { "" }
    $extra = ($opt.Split(" ") | Where-Object { $_ } | ForEach-Object { ', "' + $_ + '"' }) -join ""
    if ($opt -match "--upgrade(\s|$)") {
        if (-not $OldExe) { throw "step $tag uses --upgrade: give -OldExe (the v2.10.8 build)" }
        # v2.10.8 writes its own settings and histories inside the Sandbox (encrypted for the Sandbox user), then records them
        $lines += 'Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue'
        $lines += '& powershell -NoProfile -ExecutionPolicy Bypass -File "$k\driver.ps1" -Exe "$k\GlucoWin-old.exe" -Data $d -Action seed -Scenario sandbox *> "$o\upgrade-seed-' + $tag + '.txt"'
        $lines += '& powershell -NoProfile -ExecutionPolicy Bypass -File "$k\driver.ps1" -Exe "$k\GlucoWin-old.exe" -Data $d -Action load *> "$o\upgrade-expect-' + $tag + '.txt"'
        $extra += ', "--upgrade-expect=$o\upgrade-expect-' + $tag + '.txt"'
    }
    $lines += '$p = Start-Process -FilePath "$k\GlucoWinUi.exe" -ArgumentList @("$k\GlucoWin.exe", $o, $d, "' + $ph + '", "' + $RunId + '", "--tag=' + $tag + '"' + $extra + ') -PassThru'
    $lines += 'if (-not $p.WaitForExit(1800000)) { $p.Kill(); "' + $tag + '`ttimeout" | Out-File -Append "$o\phases.txt" } else { "' + $tag + '`t" + $p.ExitCode | Out-File -Append "$o\phases.txt" }'
}
$lines += '$p = Start-Process -FilePath "$k\GlucoWinUi.exe" -ArgumentList @("$k\GlucoWin.exe", $o, $d, "verify", "' + $RunId + '") -PassThru -Wait; "verify`t" + $p.ExitCode | Out-File -Append "$o\phases.txt"'
$lines += '"done" | Out-File "$o\done.txt"'
$lines -join "`r`n" | Set-Content (Join-Path $kit "run.ps1") -Encoding UTF8
# the expected start-up for the sandbox (kept with the evidence so the run can be repeated)
Copy-Item (Join-Path $kit "run.ps1") (Join-Path $ev "sandbox-run.ps1")
$wsbCfg = @"
<Configuration>
  <MappedFolders><MappedFolder><HostFolder>$base</HostFolder><SandboxFolder>$base</SandboxFolder><ReadOnly>false</ReadOnly></MappedFolder></MappedFolders>
  <Networking>Disable</Networking>
  <MemoryInMB>4096</MemoryInMB>
  <LogonCommand><Command>powershell -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File $kit\run.ps1</Command></LogonCommand>
</Configuration>
"@
$wsbCfg | Set-Content (Join-Path $ev "sandbox.wsb") -Encoding UTF8
$wsb = Join-Path $env:LOCALAPPDATA "Microsoft\WindowsApps\wsb.exe"
$out = & $wsb start --config $wsbCfg 2>&1
$id = ([regex]::Match(($out -join " "), "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}")).Value
if (-not $id) { throw "Windows Sandbox did not start: $out" }
"sandbox`t$id" | Add-Content (Join-Path $ev "run-info.txt")
Start-Sleep 6
Start-Process $wsb -ArgumentList "connect", "--id", $id   # the session logs in (and the logon command runs) once connected
$deadline = (Get-Date).AddMinutes($TimeoutMin)
while (-not (Test-Path (Join-Path $ev "done.txt")) -and (Get-Date) -lt $deadline) { Start-Sleep 10 }
if (-not $KeepOpen) { & $wsb stop --id $id 2>&1 | Out-Null }
"finished`t" + (Get-Date).ToString("s") + "`t" + $(if (Test-Path (Join-Path $ev "done.txt")) { "complete" } else { "TIMED OUT" }) | Add-Content (Join-Path $ev "run-info.txt")
Get-Content (Join-Path $ev "phases.txt") -ErrorAction SilentlyContinue
Write-Output "Evidence: $ev"
# the verdict, from the evidence only: 0 passed, 1 functional failure, 2 blocked scenarios only, 3 performance targets missed
# (see evaluate-run.ps1; its own regression tests are evaluate-tests.ps1)
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "evaluate-run.ps1") -Evidence $ev -Plan $Plan
exit $LASTEXITCODE
