# Launches Schedule I via Steam, waits for mods to load, reports mod/error log lines, then closes the game.
# Usage: powershell -File test-launch.ps1 [-WaitAfterLoadSec 60] [-KeepOpen]
param([int]$WaitAfterLoadSec = 60, [int]$TimeoutSec = 600, [switch]$KeepOpen)

$game = "D:\SteamLibrary\steamapps\common\Schedule I"
$log = "$game\MelonLoader\Latest.log"

if (Get-Process -Name "Schedule I" -ErrorAction SilentlyContinue) { Write-Output "Game already running; aborting."; exit 2 }

$start = Get-Date
Start-Process "steam://rungameid/3164500"

# Wait for a fresh log that reports mods loaded.
$loaded = $false
while (((Get-Date) - $start).TotalSeconds -lt $TimeoutSec) {
    Start-Sleep -Seconds 5
    if ((Test-Path $log) -and (Get-Item $log).LastWriteTime -gt $start) {
        if (Select-String -Path $log -Pattern "Mods loaded|Mod loaded" -Quiet) { $loaded = $true; break }
    }
}
if (-not $loaded) { Write-Output "TIMEOUT: mods never reported loaded." }
else { Start-Sleep -Seconds $WaitAfterLoadSec }

Write-Output "=== Mod / S1API lines ==="
Select-String -Path $log -Pattern "Hyland|HylandUnderworld|S1API|Mods loaded|Mod loaded" | Select-Object -First 40 | ForEach-Object { $_.Line }
Write-Output "=== Errors / exceptions ==="
Select-String -Path $log -Pattern "\[ERROR\]|Exception" | Select-Object -First 40 | ForEach-Object { $_.Line }

if (-not $KeepOpen) {
    Get-Process -Name "Schedule I" -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Output "Game closed."
}
