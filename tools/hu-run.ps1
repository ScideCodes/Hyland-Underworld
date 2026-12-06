param([string]$auto, [switch]$KeepSave, [switch]$StopOnly, [ValidateSet('SaveGame_3_pre_playthrough','SaveGame_3_pre_act1')][string]$Template = 'SaveGame_3_pre_playthrough')
$ErrorActionPreference = 'Stop'
$gameRoot = 'D:/SteamLibrary/steamapps/common/Schedule I'
$saveRoot = [IO.Path]::GetFullPath("$env:USERPROFILE/AppData/LocalLow/TVGS/Schedule I/Saves/76561198749211348")
$ownerFile = Join-Path $PSScriptRoot 'fulltest-process.json'
$owned = if (Test-Path -LiteralPath $ownerFile) { Get-Content -LiteralPath $ownerFile -Raw | ConvertFrom-Json } else { $null }
$running = @(Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue)
foreach ($p in $running) {
    if (!$owned -or $p.Id -ne $owned.Id -or $p.StartTime.ToUniversalTime().Ticks.ToString() -ne $owned.StartTicks) {
        throw "Schedule I process $($p.Id) was not started by this test runner; refusing to stop it."
    }
}
foreach ($p in $running) { Stop-Process -Id $p.Id -Force; $p.WaitForExit() }
if ($StopOnly) { return }
if (!$auto -or ($auto -split '\|')[0] -ne 'autoload') { throw 'First step must be autoload.' }
if (!$KeepSave) {
    $target = [IO.Path]::GetFullPath((Join-Path $saveRoot 'SaveGame_3'))
    $source = [IO.Path]::GetFullPath((Join-Path $saveRoot $Template))
    if ([IO.Path]::GetDirectoryName($target) -ne $saveRoot -or [IO.Path]::GetDirectoryName($source) -ne $saveRoot -or !(Test-Path -LiteralPath $source)) { throw 'Save path verification failed.' }
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
    Copy-Item -LiteralPath $source -Destination $target -Recurse
    Get-ChildItem -LiteralPath $target -Recurse -File | ForEach-Object { $_.LastWriteTime = Get-Date }
}
Set-Content -LiteralPath "$gameRoot/UserData/HylandUnderworld/autotest.txt" -Value ($auto -replace '\|', "`n") -Encoding utf8
$p = Start-Process -FilePath "$gameRoot/Schedule I.exe" -WorkingDirectory $gameRoot -ArgumentList '-monitor 2 -screen-fullscreen 0 -screen-width 1280 -screen-height 720' -WindowStyle Hidden -PassThru
@{ Id = $p.Id; StartTicks = $p.StartTime.ToUniversalTime().Ticks.ToString() } | ConvertTo-Json | Set-Content -LiteralPath $ownerFile
Write-Output "Started owned test process $($p.Id) at $($p.StartTime)."
