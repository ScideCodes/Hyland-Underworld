$ErrorActionPreference='Stop'
if(Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue) { throw 'Close the owned game before restoration.' }
$root=Split-Path -Parent $PSScriptRoot
$ev=Join-Path $root 'docs\verification\full-audit-2026-12-05'
$saves=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData\LocalLow\TVGS\Schedule I\Saves\76561198749211348'))
$slot=[IO.Path]::GetFullPath((Join-Path $saves 'SaveGame_5'))
$backup=[IO.Path]::GetFullPath((Join-Path $saves 'SaveGame_5_before_audit'))
foreach($target in @($slot,$backup)) {
    if((Split-Path -Parent $target) -ne $saves -or (Get-Item -LiteralPath $target).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Unsafe save path.' }
}
if((Split-Path -Leaf $slot) -ne 'SaveGame_5' -or (Split-Path -Leaf $backup) -ne 'SaveGame_5_before_audit') { throw 'Unexpected slot.' }
$manifest=Get-Content -LiteralPath "$ev\save-manifest-before.json" -Raw | ConvertFrom-Json
function Compare-Slot([string]$path,[string]$name) {
    $expected=@($manifest | Where-Object Slot -eq $name)
    $actual=@(Get-ChildItem -LiteralPath $path -File -Recurse)
    $diff=[Collections.Generic.List[string]]::new()
    if($actual.Count -ne $expected.Count) { $diff.Add("file count $($actual.Count) != $($expected.Count)") }
    foreach($row in $expected) {
        $file=Join-Path $path $row.Path
        if(-not(Test-Path -LiteralPath $file -PathType Leaf)) { $diff.Add("missing $($row.Path)"); continue }
        $info=Get-Item -LiteralPath $file
        if((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $row.Hash) { $diff.Add("hash $($row.Path)") }
        if($info.LastWriteTimeUtc.Ticks -ne $row.Ticks) { $diff.Add("timestamp $($row.Path)") }
    }
    [pscustomobject]@{Slot=$name;Files=$actual.Count;Exact=($diff.Count -eq 0);Differences=@($diff)}
}
$verifiedBackup=Compare-Slot $backup 'SaveGame_5'
if(-not $verifiedBackup.Exact) { throw "Backup does not match the pre-test manifest: $($verifiedBackup.Differences)" }
# Only this exact, verified disposable test slot is replaced. Protected slots are read-only checks.
Remove-Item -LiteralPath $slot -Recurse -Force
Copy-Item -LiteralPath $backup -Destination $slot -Recurse
$slots=@(Compare-Slot $slot 'SaveGame_5'; Compare-Slot (Join-Path $saves 'SaveGame_1') 'SaveGame_1'; Compare-Slot (Join-Path $saves 'SaveGame_1_ready') 'SaveGame_1_ready')
if(@($slots | Where-Object { -not $_.Exact }).Count) { throw 'A final slot comparison failed.' }
$key='HKCU:\Software\TVGS\Schedule I'
$registry=Get-Content -LiteralPath "$ev\playerprefs-before.reg" -Raw
$original=@([regex]::Matches($registry,'(?m)^"([^"\r\n]+)"=') | ForEach-Object {$_.Groups[1].Value})
foreach($value in (Get-Item -LiteralPath $key).GetValueNames()) {
    if($value -notin $original) { Remove-ItemProperty -LiteralPath $key -Name $value }
}
& reg.exe import "$ev\playerprefs-before.reg" | Out-Null
if($LASTEXITCODE -ne 0) { throw 'Registry import failed.' }
& reg.exe export 'HKCU\Software\TVGS\Schedule I' "$ev\playerprefs-after.reg" /y | Out-Null
if($LASTEXITCODE -ne 0) { throw 'Registry export failed.' }
$prefsExact=(Get-FileHash -LiteralPath "$ev\playerprefs-before.reg").Hash -eq (Get-FileHash -LiteralPath "$ev\playerprefs-after.reg").Hash
if(-not $prefsExact) { throw 'PlayerPrefs differ from backup.' }
$data='D:\SteamLibrary\steamapps\common\Schedule I\UserData\HylandUnderworld'
Copy-Item -LiteralPath "$ev\history-before.json" -Destination "$data\history.json" -Force
$historyExact=(Get-FileHash -LiteralPath "$ev\history-before.json").Hash -eq (Get-FileHash -LiteralPath "$data\history.json").Hash
Remove-Item -LiteralPath "$data\autotest.txt","$data\live.txt","$data\reload-next.txt" -Force -ErrorAction SilentlyContinue
foreach($file in Get-ChildItem -LiteralPath $data -Filter 'audit-*.json' -File) {
    $copy=Join-Path $ev $file.Name
    if(-not(Test-Path -LiteralPath $copy) -or (Get-FileHash -LiteralPath $copy).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) { throw 'Audit snapshot not preserved.' }
    Remove-Item -LiteralPath $file.FullName -Force
}
$result=[pscustomobject]@{At=(Get-Date).ToString('o');BackupVerified=$verifiedBackup;Slots=$slots;PlayerPrefsExact=$prefsExact;HistoryExact=$historyExact;GameClosed=(-not [bool](Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue));AutotestAbsent=(-not(Test-Path -LiteralPath "$data\autotest.txt"));LiveAbsent=(-not(Test-Path -LiteralPath "$data\live.txt"));BackupRetained=(Test-Path -LiteralPath $backup)}
$result | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath "$ev\restoration.json"
$result | ConvertTo-Json -Depth 8
