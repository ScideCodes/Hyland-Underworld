# Hyland Underworld - one-click installer for Schedule I.
# Installs MelonLoader 0.7.3, S1API and the Hyland Underworld mod into your Schedule I folder.
# Your saves are never touched. Run Uninstall.bat to remove everything again.
param([switch]$Uninstall, [string]$GameDir)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$payload = Join-Path $here 'payload'
$AppId = '3164500'

function Say($t, $c = 'Gray') { Write-Host $t -ForegroundColor $c }
function Finish($code) { Write-Host ''; Read-Host 'Press Enter to close'; exit $code }

function Find-Game {
    $roots = New-Object System.Collections.Generic.List[string]
    foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam') {
        try {
            $p = (Get-ItemProperty $key -ErrorAction Stop)
            foreach ($v in @($p.SteamPath, $p.InstallPath)) { if ($v) { $roots.Add(($v -replace '/', '\')) } }
        } catch { }
    }
    $libs = New-Object System.Collections.Generic.List[string]
    foreach ($r in $roots) {
        $libs.Add($r)
        $vdf = Join-Path $r 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) { $libs.Add(($m.Groups[1].Value -replace '\\\\', '\')) }
        }
    }
    foreach ($l in ($libs | Select-Object -Unique)) {
        $g = Join-Path $l 'steamapps\common\Schedule I'
        if (Test-Path (Join-Path $g 'Schedule I.exe')) { return $g }
    }
    return $null
}

function Pick-Game {
    Add-Type -AssemblyName System.Windows.Forms
    $d = New-Object System.Windows.Forms.FolderBrowserDialog
    $d.Description = 'Select your Schedule I game folder (the one with "Schedule I.exe")'
    if ($d.ShowDialog() -eq 'OK' -and (Test-Path (Join-Path $d.SelectedPath 'Schedule I.exe'))) { return $d.SelectedPath }
    return $null
}

Say '=== Hyland Underworld installer ===' 'Yellow'
if (Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue) { Say 'Schedule I is running. Close the game first, then run this again.' 'Red'; Finish 1 }

$game = if ($GameDir) { $GameDir } else { Find-Game }
if ($game) { Say "Found Schedule I: $game" 'Green' }
else {
    Say 'Could not find Schedule I automatically. Please select the game folder.' 'Yellow'
    $game = Pick-Game
    if (-not $game) { Say 'No game folder selected. Nothing was changed.' 'Red'; Finish 1 }
}

# ---------------- uninstall ----------------
if ($Uninstall) {
    $remove = @('version.dll', 'MelonLoader', 'Plugins\S1APILoader.MelonLoader.dll', 'Mods\HylandUnderworld.dll',
                'Mods\S1API.Il2Cpp.MelonLoader.dll', 'Mods\S1API.Mono.MelonLoader.dll', 'Mods\S1API.Mono.MelonLoader.dll.disabled', 'Mods\S1API.Il2Cpp.MelonLoader.dll.disabled', 'UserData\Loader.cfg', 'UserData\HylandUnderworld\music')
    foreach ($r in $remove) { $p = Join-Path $game $r; if (Test-Path $p) { Remove-Item $p -Recurse -Force; Say "removed $r" } }
    Say 'Uninstalled. Your saves were not touched. (Steam > Schedule I > Properties > Verify files restores a clean game if needed.)' 'Green'
    Finish 0
}

# ---------------- copy ----------------
if (-not (Test-Path $payload)) { Say "The 'payload' folder is missing next to this script. Extract the whole zip first." 'Red'; Finish 1 }
Say 'Copying files...'
$files = Get-ChildItem $payload -Recurse -File
$n = 0
foreach ($f in $files) {
    $rel = $f.FullName.Substring($payload.Length + 1)
    $dst = Join-Path $game $rel
    New-Item -ItemType Directory -Force -Path (Split-Path $dst) | Out-Null
    Copy-Item $f.FullName $dst -Force
    Unblock-File $dst -ErrorAction SilentlyContinue   # files from a downloaded zip are blocked by Windows
    $n++
}
# only one S1API flavour may be active: this game is IL2CPP
$mono = Join-Path $game 'Mods\S1API.Mono.MelonLoader.dll'
if (Test-Path $mono) { Move-Item $mono "$mono.disabled" -Force }

# point MelonLoader at the bundled .NET runtime, so nothing has to be installed on the PC
$fxr = Get-ChildItem (Join-Path $game 'MelonLoader\dotnet\host\fxr') -Directory -ErrorAction SilentlyContinue | Select-Object -First 1
if ($fxr) {
    $override = (Join-Path $fxr.FullName 'hostfxr.dll').Replace('\', '/')
    $cfgDir = Join-Path $game 'UserData'
    New-Item -ItemType Directory -Force $cfgDir | Out-Null
    $cfg = Join-Path $cfgDir 'Loader.cfg'
    if (-not (Test-Path $cfg)) { Copy-Item (Join-Path $here 'config\Loader.cfg') $cfg }
    $line = 'hostfxr_path_override = "' + $override + '"'
    $text = Get-Content $cfg -Raw
    if ($text -match '(?m)^hostfxr_path_override\s*=') { $text = [regex]::Replace($text, '(?m)^hostfxr_path_override\s*=.*$', $line.Replace('$', '$$')) }
    else { $text = [regex]::Replace($text, '(?m)^\[loader\]\s*$', ("[loader]`r`n" + $line).Replace('$', '$$')) }
    Set-Content $cfg $text -NoNewline -Encoding ascii
    Say "Using the bundled .NET runtime ($($fxr.Name))"
}

$ver = Get-Content (Join-Path $here 'VERSION.txt') -ErrorAction SilentlyContinue
Say "Installed $n files. Mod version: $ver" 'Green'
Say ''
Say 'Start Schedule I from Steam as usual.' 'Yellow'
Say 'A console window next to the game is normal. No downloads or extra installs needed.'
Say 'Co-op: every player needs the same mod version. Check VERSION.txt.'
Finish 0
