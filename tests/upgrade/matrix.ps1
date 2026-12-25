# Upgrade and rollback matrix: seeds each scenario with the old build, starts it with the new one, rolls back on a copy.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\upgrade\matrix.ps1 -Old <v2.10.8 GlucoWin.exe> -New <candidate GlucoWin.exe> -Out <folder>
# Synthetic data only, in disposable folders under %TEMP%; never the installed copy or real settings.
param([Parameter(Mandatory)][string]$Old, [Parameter(Mandatory)][string]$New, [Parameter(Mandatory)][string]$Out)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$old = (Resolve-Path $Old).Path; $new = (Resolve-Path $New).Path
$root = Join-Path $env:TEMP ("gw-upg-" + [guid]::NewGuid().ToString("N").Substring(0, 6))
New-Item -ItemType Directory -Force $Out, $root | Out-Null
function Step([string]$exe, [string]$data, [string]$action, [string]$scen = "") {
    $o = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here "driver.ps1") -Exe $exe -Data $data -Action $action $(if ($scen) { "-Scenario"; $scen }) 2>&1
    if ($LASTEXITCODE -ne 0) { throw "step $action failed: $o" }
    return @($o | ForEach-Object { "$_" })
}
function Map($lines) { $h = [ordered]@{}; foreach ($l in $lines) { $i = $l.IndexOf("="); if ($i -gt 0) { $h[$l.Substring(0, $i)] = $l.Substring($i + 1) } }; $h }
function Get-Changes($a, $b) {
    $d = @(); foreach ($k in (@($a.Keys) + @($b.Keys) | Sort-Object -Unique)) { if ($k -in "file.sha256") { continue }; $x = if ($a.Contains($k)) { $a[$k] } else { "<absent>" }; $y = if ($b.Contains($k)) { $b[$k] } else { "<absent>" }; if ($x -ne $y) { $d += "  $k : $x -> $y" } }; $d
}
function CopyDir($a, $b) { New-Item -ItemType Directory -Force $b | Out-Null; Copy-Item (Join-Path $a "*") $b -Recurse -Force }
$report = New-Object System.Collections.Generic.List[string]
$report.Add("v2.10.8 build: $old  sha256 $((Get-FileHash $old).Hash)")
$report.Add("v2.10.9 build: $new  sha256 $((Get-FileHash $new).Hash)  version $((Get-Item $new).VersionInfo.ProductVersion)")
foreach ($sc in "fresh", "single", "multi", "dupes", "medtrum", "plainhistory", "copymarker", "copymarker-people") {
    $report.Add(""); $report.Add("==== scenario $sc")
    $d = Join-Path $root $sc; New-Item -ItemType Directory -Force $d | Out-Null
    $seedScen = if ($sc -eq "copymarker-people") { "copymarker-people" } elseif ($sc -eq "copymarker") { "copymarker" } else { $sc }
    if ($sc -ne "fresh") {
        if ($sc -like "copymarker*") { Step $old $d "seed" "multi" | Out-Null; $null = Step $old $d "inject" $seedScen } else { Step $old $d "seed" $sc | Out-Null }
    }
    $pre = [ordered]@{}
    # the 2.10.8 view of its own data, on a copy (loading may write)
    if ($sc -ne "fresh") { CopyDir $d (Join-Path $root "$sc-view"); $pre = Map (Step $old (Join-Path $root "$sc-view") "load") }
    CopyDir $d (Join-Path $root "$sc-backup")     # the pre-upgrade backup
    $u1 = Map (Step $new $d "load"); $u2 = Map (Step $new $d "load"); $u3 = Map (Step $new $d "load")
    $report.Add("upgrade (2.10.8 view -> first 2.10.9 start), changed:"); Get-Changes $pre $u1 | ForEach-Object { $report.Add($_) }
    $report.Add("second start changed anything: " + [bool]((Get-Changes $u1 $u2).Count -gt 0) + "; settings.json rewritten on second start: " + ($u1["file.sha256"] -ne $u2["file.sha256"]) + "; third start: " + ($u2["file.sha256"] -ne $u3["file.sha256"]))
    foreach ($k in $u1.Keys | Where-Object { $_.StartsWith("H[") -or $_ -like "file.plain*" -or $_ -eq "file.CopyNeedsPatient" -or $_ -like "*PhoneKey*" -or $_ -like "*CopyWaits" -or $_ -like "*MedUnit" -or $_ -eq "files" }) { $report.Add("  after upgrade $k = $($u1[$k])") }
    foreach ($k in $pre.Keys | Where-Object { $_.StartsWith("H[") }) { if ($pre[$k] -ne $u1[$k]) { $report.Add("  !! HISTORY CHANGED $k : $($pre[$k]) -> $($u1[$k])") } }
    # rollback: 2.10.8 on a copy of the upgraded data, saving once (any setting change), then 2.10.9 again
    $r = Join-Path $root "$sc-rollback"; CopyDir $d $r
    $rb = Map (Step $old $r "resave")
    $report.Add("rollback to 2.10.8 (load + save), compared with its own pre-upgrade view:"); Get-Changes $pre $rb | ForEach-Object { $report.Add($_) }
    $re = Map (Step $new $r "load")
    $report.Add("upgrade again after the rollback, compared with the first upgrade:"); Get-Changes $u1 $re | ForEach-Object { $report.Add($_) }
    Set-Content (Join-Path $Out "$sc-2.10.8-view.txt") ($pre.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" })
    Set-Content (Join-Path $Out "$sc-2.10.9-upgraded.txt") ($u1.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" })
    Set-Content (Join-Path $Out "$sc-rollback.txt") ($rb.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" })
}
# a failed rewrite during the upgrade: settings.json read-only on the first 2.10.9 start
$report.Add(""); $report.Add("==== failed rewrite during the upgrade (settings.json read-only)")
$d = Join-Path $root "ro"; Step $old $d "seed" "multi" | Out-Null; $null = Step $old $d "inject" "copymarker-people"
$f = Join-Path $d "settings.json"; $h0 = (Get-FileHash $f).Hash; Set-ItemProperty $f -Name IsReadOnly -Value $true
$x = Map (Step $new $d "load")
$report.Add("  file unchanged while read-only: " + ($h0 -eq (Get-FileHash $f).Hash) + "; in memory: anna CopyWaits=" + $x["P[anna].CopyWaits"] + ", keys anna/ben=" + $x["P[anna].PhoneKey"] + "/" + $x["P[ben].PhoneKey"] + "; history " + $x["H[anna]"])
Set-ItemProperty $f -Name IsReadOnly -Value $false
$y = Map (Step $new $d "load")
$report.Add("  next start with the file writable: CopyNeedsPatient left in file=" + $y["file.CopyNeedsPatient"] + ", plain email=" + $y["file.plainEmail"] + ", anna CopyWaits=" + $y["P[anna].CopyWaits"] + ", keys anna/ben=" + $y["P[anna].PhoneKey"] + "/" + $y["P[ben].PhoneKey"])
# an unreadable settings.json (cut short, e.g. by a power cut during an earlier version's save): what each version does
$report.Add(""); $report.Add("==== unreadable settings.json (cut short)")
foreach ($v in @(@("2.10.8", $old), @("2.10.9", $new))) {
    $d = Join-Path $root ("bad-" + $v[0]); Step $old $d "seed" "multi" | Out-Null
    $f = Join-Path $d "settings.json"; $t = [IO.File]::ReadAllText($f); [IO.File]::WriteAllText($f, $t.Substring(0, [int]($t.Length / 2))); $h0 = (Get-FileHash $f).Hash
    $x = Map (Step $v[1] $d "load")
    $report.Add("  " + $v[0] + ": starts with defaults (people " + @($x.Keys | Where-Object { $_ -like "P[[]*].Id" }).Count + ", multi " + $x["S.MultiEnabled"] + "); the unreadable file left as it was by loading: " + ($h0 -eq (Get-FileHash $f).Hash) + "; history files still on disk: " + $x["files"])
}
$report | Set-Content (Join-Path $Out "upgrade-matrix.txt")
$report
Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue

