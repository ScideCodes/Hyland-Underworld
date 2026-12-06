param([ValidateSet('start','stop','collect')][string]$Action, [string]$Script, [string]$Label='run', [switch]$Direct, [string]$EvidenceDirectory, [string]$ExpectedSteamId)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$game='D:\SteamLibrary\steamapps\common\Schedule I'
$data=Join-Path $game 'UserData\HylandUnderworld'
$evidence=Join-Path $root 'docs\verification\full-audit-2026-12-05'
if($EvidenceDirectory) { $evidence=[IO.Path]::GetFullPath($EvidenceDirectory) }
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$tracking=Join-Path $evidence 'owned-process.json'
if($Action -eq 'start') {
    if(Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue) { throw 'Existing game: will not stop or reuse it.' }
    if($ExpectedSteamId) {
        $activeUser=(Get-ItemProperty 'HKCU:\Software\Valve\Steam\ActiveProcess').ActiveUser
        $activeSteamId=([uint64]$activeUser + [uint64]76561197960265728).ToString()
        if($activeSteamId -ne $ExpectedSteamId) { throw "Steam account mismatch: expected $ExpectedSteamId, active $activeSteamId. No game launched." }
    }
    $built=Join-Path $root 'src\HylandUnderworld\bin\Release\net6.0\HylandUnderworld.dll'
    $newestSource=Get-ChildItem -LiteralPath (Join-Path $root 'src\HylandUnderworld') -Filter '*.cs' -File -Recurse | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if((Get-Item -LiteralPath $built).LastWriteTime -lt $newestSource.LastWriteTime) { throw 'Source is newer than DLL: build must succeed before launching.' }
    if((Get-FileHash -LiteralPath $built).Hash -ne (Get-FileHash -LiteralPath "$game\Mods\HylandUnderworld.dll").Hash) { throw 'Built/deployed DLL mismatch.' }
    if(-not (Test-Path -LiteralPath $Script)) { throw 'Test script missing' }
    Remove-Item -LiteralPath "$data\autotest.txt","$data\live.txt" -Force -ErrorAction SilentlyContinue
    Copy-Item -LiteralPath $Script -Destination "$data\autotest.txt"
    (Get-Item -LiteralPath "$data\autotest.txt").LastWriteTime=Get-Date
    $start=Get-Date
    $steam=(Get-ItemProperty 'HKCU:\Software\Valve\Steam').SteamExe
    if($Direct) {
        Start-Process -FilePath "$game\Schedule I.exe" -ArgumentList '-monitor 2 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080' -WindowStyle Hidden
    } else {
        Start-Process -FilePath $steam -ArgumentList '-applaunch 3164500 -monitor 2 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080' -WindowStyle Hidden
    }
    $deadline=$start.AddSeconds(50)
    do {
        Start-Sleep -Seconds 1
        $p=Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -ge $start.AddSeconds(-1) }
    } while(-not $p -and (Get-Date) -lt $deadline)
    if(-not $p -or @($p).Count -ne 1) {
        Remove-Item -LiteralPath "$data\autotest.txt","$data\live.txt" -Force -ErrorAction SilentlyContinue
        throw 'No uniquely attributable game process started.'
    }
    [pscustomobject]@{Id=$p.Id;StartTicks=$p.StartTime.Ticks.ToString();Label=$Label} | ConvertTo-Json | Set-Content -LiteralPath $tracking
    Get-CimInstance Win32_Process -Filter "ProcessId=$($p.Id)" | Select-Object ProcessId,CreationDate,CommandLine
} else {
    if(Test-Path -LiteralPath $tracking) {
        $owned=Get-Content -LiteralPath $tracking -Raw | ConvertFrom-Json
        if($Action -eq 'stop') {
            $p=Get-Process -Id $owned.Id -ErrorAction SilentlyContinue
            if($p) {
                if($p.ProcessName -ne 'Schedule I' -or $p.StartTime.Ticks.ToString() -ne $owned.StartTicks) { throw 'Process identity mismatch: refusing to stop it.' }
                Stop-Process -Id $p.Id -Force
                $p.WaitForExit()
            }
        }
        $Label=$owned.Label
    }
    Copy-Item -LiteralPath "$game\MelonLoader\Latest.log" -Destination "$evidence\$Label.log" -Force
    if($Action -eq 'stop') { Remove-Item -LiteralPath "$data\autotest.txt","$data\live.txt" -Force -ErrorAction SilentlyContinue }
    Select-String -LiteralPath "$evidence\$Label.log" -Pattern 'Autotest: loading|Autotest: done|\[ERROR\]|Exception|Autotest: unknown' | ForEach-Object {$_.Line}
}
