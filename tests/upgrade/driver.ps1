# Upgrade/rollback driver: runs one step with one GlucoWin build, in its own process, on a disposable data folder.
#   -Action seed  -Scenario <name>   (normally with v2.10.8): writes settings and histories the way that version does
#   -Action load                     loads settings the way the app starts (migrations included) and prints a dump
#   -Action resave                   loads and saves again (what any settings change does), then prints a dump
param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$Data, [Parameter(Mandatory)][string]$Action, [string]$Scenario = "")
$ErrorActionPreference = "Stop"
$env:GLUCOWIN_DATA = $Data
New-Item -ItemType Directory -Force $Data | Out-Null
$a = [Reflection.Assembly]::LoadFrom($Exe)
$bf = [Reflection.BindingFlags]"Public,NonPublic,Static,Instance"
function T([string]$n) { $a.GetType("GlucoPC.$n", $true) }
function SetP($o, [string]$n, $v) { $p = $o.GetType().GetProperty($n); if ($p) { $p.SetValue($o, $v, $null) } else { $f = $o.GetType().GetField($n, $bf); if ($f) { $f.SetValue($o, $v) } else { throw "no member $n" } } }
function GetP($o, [string]$n) { $p = $o.GetType().GetProperty($n); if ($p) { return $p.GetValue($o, $null) }; $f = $o.GetType().GetField($n, $bf); if ($f) { return $f.GetValue($o) }; return "<none>" }
function Protect([string]$s) { (T "Crypto").GetMethod("Protect", $bf).Invoke($null, @($s)) }
function Unprotect([string]$s) { (T "Crypto").GetMethod("Unprotect", $bf).Invoke($null, @($s)) }
$AS = T "AppSettings"; $PC = T "PersonConfig"

function Person([string]$id, [string]$name, [bool]$en, [string]$src) {
    $p = [Activator]::CreateInstance($PC, $true); SetP $p "Id" $id; SetP $p "Name" $name; SetP $p "Enabled" $en; SetP $p "UseAlarms" $true; SetP $p "Source" $src
    switch ($src) {
        "nightscout" { SetP $p "NsUrl" "http://127.0.0.1:1/$id"; SetP $p "NsSecretEnc" (Protect "secret-$id-synthetic") }
        "libre" { SetP $p "LibreUserEnc" (Protect "$id.synthetic@example.invalid"); SetP $p "LibrePassEnc" (Protect "pw-$id-synthetic"); SetP $p "LibrePatientId" "pat-$id" }
        "dexcom" { SetP $p "DexUserEnc" (Protect "$id.dex.synthetic@example.invalid"); SetP $p "DexPassEnc" (Protect "pw-$id-dex") }
        "medtrum" { SetP $p "MedUserEnc" (Protect "$id.med.synthetic@example.invalid"); SetP $p "MedPassEnc" (Protect "pw-$id-med"); SetP $p "MedPatientId" "med-$id" }
    }
    return $p
}
function AddPeople($s, $list) { $l = GetP $s "People"; if ($null -eq $l) { $l = [Activator]::CreateInstance([System.Collections.Generic.List[int]].GetGenericTypeDefinition().MakeGenericType($PC)); SetP $s "People" $l }; foreach ($p in $list) { $l.GetType().GetMethod("Add").Invoke($l, @($p)) } }
function SeedHistory([string]$file, [int]$n, [int]$base) {
    $DS = T "DataStore"; $ds = [Activator]::CreateInstance($DS, $true); SetP $ds "FileName" $file
    $GV = T "GlucoseValue"; $list = [Activator]::CreateInstance([System.Collections.Generic.List[int]].GetGenericTypeDefinition().MakeGenericType($GV))
    $now = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
    for ($i = 0; $i -lt $n; $i++) { $list.Add([Activator]::CreateInstance($GV, @([long]($now - ($n - $i) * 300000), [int]($base + ($i % 7))))) }
    $ds.GetType().GetMethod("Add", [Type[]]@([System.Collections.Generic.IEnumerable[int]].GetGenericTypeDefinition().MakeGenericType($GV))).Invoke($ds, [object[]]@(,$list)) | Out-Null
    $ds.GetType().GetMethod("Save", [Type[]]@()).Invoke($ds, $null) | Out-Null
}
function CountHistory([string]$file) {
    $DS = T "DataStore"; $ds = [Activator]::CreateInstance($DS, $true); SetP $ds "FileName" $file; SetP $ds "ReadOnly" $true
    $ds.GetType().GetMethod("Load", [Type[]]@()).Invoke($ds, $null) | Out-Null
    $vals = $ds.GetType().GetField("vals", $bf).GetValue($ds)
    $sum = 0; foreach ($v in $vals) { $sum += $v.Mgdl }
    return "$($vals.Count) readings, sum $sum"
}

if ($Action -eq "seed") {
    $s = [Activator]::CreateInstance($AS, $true)
    (T "DataStore").GetField("Encrypt", $bf).SetValue($null, $true)
    SetP $s "Source" "nightscout"; SetP $s "NsUrl" "http://127.0.0.1:1/main"; SetP $s "NsSecretEnc" (Protect "secret-main-synthetic")
    SetP $s "EncryptHistory" $true
    switch ($Scenario) {
        "single" {
            SetP $s "UseMmol" $true; SetP $s "TargetMin" 80; SetP $s "TargetMax" 170; SetP $s "UiLanguage" "fr"; SetP $s "UiTheme" "light"; SetP $s "OvEnabled" $true; SetP $s "OvX" 123; SetP $s "OvY" 45; SetP $s "OvScale" 130
            SetP $s "AlarmSilent" $true; SetP $s "InactiveEnabled" $true; SetP $s "InactiveStart" "22:30"; SetP $s "InactiveEnd" "06:15"; SetP $s "ForceVeryLow" $true; SetP $s "HideFromCapture" $true; SetP $s "PhoneBoxEnabled" $true
            $al = GetP $s "Alarms"; if ($al.Count -gt 0) { SetP $al[0] "Threshold" 65; SetP $al[0] "RepeatMin" 7 }
        }
        "multi" {
            SetP $s "MultiEnabled" $true; SetP $s "MainName" "Main"; SetP $s "PhoneBoxEnabled" $true; SetP $s "MultiOverlay" $true; SetP $s "DashPerson" "ben"
            AddPeople $s @((Person "anna" "Anna" $true "nightscout"), (Person "cara" "Cara" $false "dexcom"), (Person "ben" "Ben" $true "libre"), (Person "dan" "Dan" $true ""))
        }
        "dupes" {
            SetP $s "MultiEnabled" $true; SetP $s "PhoneBoxEnabled" $true
            AddPeople $s @((Person "sam1" "Sam" $true "nightscout"), (Person "sam2" "Sam" $true "nightscout"), (Person "nn" "" $true "nightscout"))
        }
        "medtrum" {
            SetP $s "MultiEnabled" $true
            $m1 = Person "med1" "Med running" $true "medtrum"; $m2 = Person "med2" "Med off" $false "medtrum"; $m3 = Person "med3" "Med mmol" $true "medtrum"; SetP $m3 "MedUnit" "mmol"
            AddPeople $s @($m1, $m2, $m3)
        }
        "sandbox" {
            # the interactive upgrade run: the harness's fake Nightscout servers (main 17580, Anna 17581, Ben 17582), English,
            # no start-up prompts, PhoneBox on (its sends go to the harness's sink), screen capture allowed for the screenshots
            SetP $s "NsUrl" "http://127.0.0.1:17580"; SetP $s "NsSecretEnc" ""
            SetP $s "UiLanguage" "en"; SetP $s "StartWithWindows" $false; SetP $s "InstallOffered" $true; SetP $s "AutoUpdateCheck" $false; SetP $s "PublicBetaNoticeSeen" 1000
            SetP $s "HideFromCapture" $false; SetP $s "HistoryUnit" "all"; SetP $s "AlarmsEnabled" $false; SetP $s "OvEnabled" $false; SetP $s "UseMmol" $false
            SetP $s "MultiEnabled" $true; SetP $s "MainName" "Main"; SetP $s "PhoneBoxEnabled" $true
            $pa = Person "anna" "Anna" $true "nightscout"; SetP $pa "NsUrl" "http://127.0.0.1:17581"; SetP $pa "UseAlarms" $false
            $pb = Person "ben" "Ben" $true "nightscout"; SetP $pb "NsUrl" "http://127.0.0.1:17582"; SetP $pb "UseAlarms" $false
            AddPeople $s @($pa, (Person "cara" "Cara" $false "dexcom"), $pb)
        }
        "plainhistory" { SetP $s "EncryptHistory" $false; (T "DataStore").GetField("Encrypt", $bf).SetValue($null, $false); SetP $s "MultiEnabled" $true; AddPeople $s @((Person "anna" "Anna" $true "nightscout")) }
        default { }
    }
    $s.GetType().GetMethod("Save", [Type[]]@()).Invoke($s, $null) | Out-Null
    # histories, under the file names this version gives each person
    $s = $AS.GetMethod("Load", $bf).Invoke($null, $null)
    SeedHistory "history.csv" 300 100
    $k = 0; foreach ($p in (GetP $s "People")) { $k++; SeedHistory (GetP $p "HistoryFile") (100 + 20 * $k) (120 + 10 * $k) }
    "seeded $Scenario"
    exit 0
}
if ($Action -eq "inject") {
    if ($Scenario -eq "copymarker") {
        # an intermediate development build stored a copied account's wait with the account in plain text
        $f = Join-Path $Data "settings.json"; $t = [IO.File]::ReadAllText($f)
        $t = $t.TrimEnd().TrimEnd("}") + ",`"CopyNeedsPatient`":`"copied.synthetic@example.invalid`"}"
        [IO.File]::WriteAllText($f, $t)
    }
    if ($Scenario -eq "copymarker-people") {
        $f = Join-Path $Data "settings.json"; $t = [IO.File]::ReadAllText($f)
        $t = $t -replace '("Id":"anna"[^}]*?)("Name")', '$1"CopyNeedsPatient":"anna.copied.synthetic@example.invalid",$2'
        [IO.File]::WriteAllText($f, $t)
    }
    "injected $Scenario"
    exit 0
}

$s = $AS.GetMethod("Load", $bf).Invoke($null, $null)
if ($Action -eq "resave") { $s.GetType().GetMethod("Save", [Type[]]@()).Invoke($s, $null) | Out-Null; $s = $AS.GetMethod("Load", $bf).Invoke($null, $null) }
# the dump: every setting (secrets as their decrypted fingerprint), every person, history counts, and plain-text checks
$out = New-Object System.Collections.Generic.List[string]
function DumpObj($o, [string]$pre) {
    foreach ($p in ($o.GetType().GetProperties() | Sort-Object Name)) {
        if ($p.GetIndexParameters().Length -gt 0 -or $p.Name -in "People", "Alarms", "SourceFields") { continue }
        $v = $p.GetValue($o, $null)
        if ($p.Name -like "*Enc") { $v = if ([string]::IsNullOrEmpty($v)) { "" } else { "enc:" + (Unprotect $v) } }
        $out.Add("$pre$($p.Name)=$v")
    }
}
DumpObj $s "S."
$al = GetP $s "Alarms"; $i = 0; foreach ($x in $al) { DumpObj $x "S.Alarms[$i]."; $i++ }
foreach ($p in (GetP $s "People")) { DumpObj $p ("P[" + (GetP $p "Id") + "].") }
(T "DataStore").GetField("Encrypt", $bf).SetValue($null, [bool](GetP $s "EncryptHistory"))
$out.Add("H[main]=" + (CountHistory "history.csv"))
foreach ($p in (GetP $s "People")) { $out.Add("H[" + (GetP $p "Id") + "]=" + (CountHistory (GetP $p "HistoryFile"))) }
$f = Join-Path $Data "settings.json"
$txt = if (Test-Path $f) { [IO.File]::ReadAllText($f) } else { "" }
$out.Add("file.plainEmail=" + [bool]($txt -match "synthetic@example\.invalid"))
$out.Add("file.plainSecret=" + [bool]($txt -match "secret-\w+-synthetic|pw-\w+"))
$out.Add("file.CopyNeedsPatient=" + [bool]($txt -match "CopyNeedsPatient"))
$out.Add("file.sha256=" + $(if (Test-Path $f) { (Get-FileHash $f -Algorithm SHA256).Hash } else { "none" }))
$out.Add("files=" + ((Get-ChildItem $Data -File | Where-Object { $_.Name -notlike "log*" } | ForEach-Object Name | Sort-Object) -join ","))
$out | Sort-Object



