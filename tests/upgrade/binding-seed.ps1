# Writes settings and histories with patient bindings, the way an older GlucoWin build does (run with that build's exe).
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\upgrade\binding-seed.ps1 -Exe <old GlucoWin.exe> -Data <empty folder>
# Synthetic accounts and patients only ("A", "B"); never the installed copy or real settings.
#   main  LibreLinkUp, no patient chosen, bound to A        history 50 readings
#   anna  LibreLinkUp, no patient chosen, bound to A        history 40
#   mia   Medtrum (mg/dL), no patient chosen, bound to A    history 30
#   ben   Nightscout (unrelated profile)                    history 20
#   zed   LibreLinkUp, binding that cannot be read          history 10
#   nova  LibreLinkUp, no patient chosen, not bound yet     no history
param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$Data)
$ErrorActionPreference = "Stop"
$env:GLUCOWIN_DATA = $Data
New-Item -ItemType Directory -Force $Data | Out-Null
$a = [Reflection.Assembly]::LoadFrom($Exe)
$bf = [Reflection.BindingFlags]"Public,NonPublic,Static,Instance"
function T([string]$n) { $a.GetType("GlucoPC.$n", $true) }
function SetP($o, [string]$n, $v) { $p = $o.GetType().GetProperty($n); if ($p) { $p.SetValue($o, $v, $null) } else { $o.GetType().GetField($n, $bf).SetValue($o, $v) } }
function GetP($o, [string]$n) { $p = $o.GetType().GetProperty($n); if ($p) { return $p.GetValue($o, $null) }; return $o.GetType().GetField($n, $bf).GetValue($o) }
function Protect([string]$s) { (T "Crypto").GetMethod("Protect", $bf).Invoke($null, @($s)) }
$AS = T "AppSettings"; $PC = T "PersonConfig"
function Person([string]$id, [string]$name, [string]$src, [string]$bound) {
    $p = [Activator]::CreateInstance($PC, $true); SetP $p "Id" $id; SetP $p "Name" $name; SetP $p "Enabled" $true; SetP $p "UseAlarms" $true; SetP $p "Source" $src
    switch ($src) {
        "nightscout" { SetP $p "NsUrl" "http://127.0.0.1:1/$id"; SetP $p "NsSecretEnc" (Protect "secret-$id-synthetic") }
        "libre" { SetP $p "LibreUserEnc" (Protect "$id.synthetic@example.invalid"); SetP $p "LibrePassEnc" (Protect "pw-$id-synthetic"); SetP $p "LibrePatientId" ""; SetP $p "LibreBoundEnc" $bound }
        "medtrum" { SetP $p "MedUserEnc" (Protect "$id.med.synthetic@example.invalid"); SetP $p "MedPassEnc" (Protect "pw-$id-med"); SetP $p "MedPatientId" ""; SetP $p "MedUnit" "mgdl"; SetP $p "MedBoundEnc" $bound }
    }
    return $p
}
function SeedHistory([string]$file, [int]$n, [int]$base) {
    $DS = T "DataStore"; $ds = [Activator]::CreateInstance($DS, $true); SetP $ds "FileName" $file
    $GV = T "GlucoseValue"; $list = [Activator]::CreateInstance([System.Collections.Generic.List[int]].GetGenericTypeDefinition().MakeGenericType($GV))
    $now = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() - 3600000
    for ($i = 0; $i -lt $n; $i++) { $list.Add([Activator]::CreateInstance($GV, @([long]($now - ($n - $i) * 300000), [int]($base + ($i % 7))))) }
    $ds.GetType().GetMethod("Add", [Type[]]@([System.Collections.Generic.IEnumerable[int]].GetGenericTypeDefinition().MakeGenericType($GV))).Invoke($ds, [object[]]@(,$list)) | Out-Null
    $ds.GetType().GetMethod("Save", [Type[]]@()).Invoke($ds, $null) | Out-Null
}
(T "DataStore").GetField("Encrypt", $bf).SetValue($null, $true)
$s = [Activator]::CreateInstance($AS, $true)
SetP $s "EncryptHistory" $true; SetP $s "MultiEnabled" $true; SetP $s "MainName" "Main"; SetP $s "PhoneBoxEnabled" $true
SetP $s "Source" "libre"; SetP $s "LibreUserEnc" (Protect "main.synthetic@example.invalid"); SetP $s "LibrePassEnc" (Protect "pw-main-synthetic"); SetP $s "LibrePatientId" ""; SetP $s "LibreBoundEnc" (Protect "A")
$l = GetP $s "People"; if ($null -eq $l) { $l = [Activator]::CreateInstance([System.Collections.Generic.List[int]].GetGenericTypeDefinition().MakeGenericType($PC)); SetP $s "People" $l }
foreach ($p in @((Person "anna" "Anna" "libre" (Protect "A")), (Person "mia" "Mia" "medtrum" (Protect "A")), (Person "ben" "Ben" "nightscout" ""), (Person "zed" "Zed" "libre" "AQAAANCMnd8BFdERjHoAwE/Cl+sBAAAAdamaged"), (Person "nova" "Nova" "libre" ""))) { $l.GetType().GetMethod("Add").Invoke($l, @($p)) }
$s.GetType().GetMethod("Save", [Type[]]@()).Invoke($s, $null) | Out-Null
$s = $AS.GetMethod("Load", $bf).Invoke($null, $null)   # the seeding build's own start (its migrations, e.g. PhoneBox keys)
$s.GetType().GetMethod("Save", [Type[]]@()).Invoke($s, $null) | Out-Null
SeedHistory (GetP $s "MainHistoryFile") 50 111
foreach ($x in @(@("anna", 40, 111), @("mia", 30, 111), @("ben", 20, 64), @("zed", 10, 111))) { SeedHistory ("history_" + $x[0] + ".csv") $x[1] $x[2] }
"seeded with " + (Get-Item $Exe).VersionInfo.ProductVersion + " in $Data"
