# Builds:
#   1) dist\HylandUnderworld-Mod-<version>.zip   (lightweight mod + S1API GitHub Release archive)
#   2) dist\HylandUnderworld-Manifest.json       (dependency manifest: matching MelonLoader + .NET versions)
#   3) dist\HylandUnderworld-Setup.exe           (standalone setup wizard + offline fallback bundle)
# Run from anywhere: powershell -ExecutionPolicy Bypass -File installer\make-installer.ps1
param([string]$GameDir = 'D:\SteamLibrary\steamapps\common\Schedule I')

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$src = Join-Path $root 'src\HylandUnderworld'
$installerProj = Join-Path $here 'HylandUnderworld.Installer'
$offlineStage = [IO.Path]::GetFullPath((Join-Path $env:TEMP 'hu-installer-offline'))
$modStage = [IO.Path]::GetFullPath((Join-Path $env:TEMP 'hu-installer-mod'))
$pubDir = [IO.Path]::GetFullPath((Join-Path $env:TEMP 'hu-installer-publish'))
$dist = Join-Path $root 'dist'

if (Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue) {
    throw 'Close Schedule I first (the mod DLL is locked while it runs).'
}
if (-not (Test-Path (Join-Path $GameDir 'Schedule I.exe'))) {
    throw "Schedule I.exe not found at '$GameDir'. Pass -GameDir '<path>'."
}

# 1. Build the mod DLL cleanly without mutating the local game folder
& dotnet build $src -c Release -p:GameDir="$GameDir" -p:DeployToGame=false | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Mod build failed' }
$dll = Join-Path $src 'bin\Release\net6.0\HylandUnderworld.dll'
$dllHash = (Get-FileHash $dll -Algorithm SHA256).Hash
$shortHash = $dllHash.Substring(0, 8)
$version = "0.2.0-" + (Get-Date -Format 'yyyy.MM.dd-HHmm') + "-$shortHash"
$rt = '6.0.36'
$mlVer = '0.7.3'
$s1Ver = '3.2.4'
$gameVer = '0.4.7f12'

$manifestObj = [ordered]@{
    modVersion = $version
    gameVersion = $gameVer
    melonLoaderVersion = $mlVer
    dotNetRuntimeVersion = $rt
    s1ApiVersion = $s1Ver
    melonLoaderUrl = "https://github.com/LavaGang/MelonLoader/releases/download/v$mlVer/MelonLoader.x64.zip"
    dotNetRuntimeUrl = "https://builds.dotnet.microsoft.com/dotnet/Runtime/$rt/dotnet-runtime-$rt-win-x64.zip"
    modSha256 = $dllHash
}
$manifestJson = $manifestObj | ConvertTo-Json -Depth 3

New-Item -ItemType Directory -Force $dist | Out-Null
$manifestPath = Join-Path $dist 'HylandUnderworld-Manifest.json'
Set-Content $manifestPath $manifestJson -Encoding utf8

# 2. Stage lightweight GitHub Release mod + S1API zip (Setup.exe auto-fetches matching MelonLoader + .NET)
if (Test-Path -LiteralPath $modStage) { Remove-Item -LiteralPath $modStage -Recurse -Force }
$modPay = Join-Path $modStage 'payload'
New-Item -ItemType Directory -Force "$modPay\Mods", "$modPay\Plugins", "$modStage\config" | Out-Null
Copy-Item "$GameDir\UserData\Loader.cfg" "$modStage\config\Loader.cfg"
Copy-Item "$GameDir\Plugins\S1APILoader.MelonLoader.dll" "$modPay\Plugins"
Copy-Item "$GameDir\Mods\S1API.Il2Cpp.MelonLoader.dll" "$modPay\Mods"
if (Test-Path "$GameDir\Mods\S1API.Mono.MelonLoader.dll.disabled") {
    Copy-Item "$GameDir\Mods\S1API.Mono.MelonLoader.dll.disabled" "$modPay\Mods"
}
Copy-Item $dll "$modPay\Mods"
Set-Content "$modStage\VERSION.txt" $version -Encoding ascii
Set-Content "$modStage\MANIFEST.json" $manifestJson -Encoding utf8

$modZip = Join-Path $dist "HylandUnderworld-Mod-$version.zip"
Compress-Archive -Path "$modStage\*" -DestinationPath $modZip -CompressionLevel Optimal -Force

# 3. Stage full offline fallback payload for standalone Setup.exe
if (Test-Path -LiteralPath $offlineStage) { Remove-Item -LiteralPath $offlineStage -Recurse -Force }
$offPay = Join-Path $offlineStage 'payload'
New-Item -ItemType Directory -Force "$offPay\MelonLoader", "$offPay\Mods", "$offPay\Plugins", "$offlineStage\config" | Out-Null
Copy-Item "$GameDir\version.dll" $offPay
foreach ($d in 'Dependencies', 'Documentation', 'net35', 'net472', 'net6', 'Il2CppAssemblies') {
    Copy-Item "$GameDir\MelonLoader\$d" "$offPay\MelonLoader\$d" -Recurse
}
$dn = 'C:\Program Files\dotnet'
New-Item -ItemType Directory -Force "$offPay\MelonLoader\dotnet\host\fxr", "$offPay\MelonLoader\dotnet\shared\Microsoft.NETCore.App" | Out-Null
Copy-Item "$dn\host\fxr\$rt" "$offPay\MelonLoader\dotnet\host\fxr\$rt" -Recurse
Copy-Item "$dn\shared\Microsoft.NETCore.App\$rt" "$offPay\MelonLoader\dotnet\shared\Microsoft.NETCore.App\$rt" -Recurse
Copy-Item "$dn\LICENSE.txt", "$dn\ThirdPartyNotices.txt" "$offPay\MelonLoader\dotnet" -ErrorAction SilentlyContinue
Copy-Item "$modStage\config\Loader.cfg" "$offlineStage\config\Loader.cfg"
Copy-Item "$modPay\Plugins\*" "$offPay\Plugins"
Copy-Item "$modPay\Mods\*" "$offPay\Mods"
Copy-Item "$modStage\VERSION.txt", "$modStage\MANIFEST.json" $offlineStage

$embeddedZip = Join-Path $installerProj 'payload.zip'
$embeddedVer = Join-Path $installerProj 'bundled_version.txt'
try {
    Compress-Archive -Path "$offlineStage\*" -DestinationPath $embeddedZip -CompressionLevel Optimal -Force
    Set-Content $embeddedVer $version -Encoding ascii

    if (Test-Path -LiteralPath $pubDir) { Remove-Item -LiteralPath $pubDir -Recurse -Force }
    & dotnet publish $installerProj -c Release -r win-x64 `
        -p:PublishSingleFile=true `
        -p:SelfContained=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:PublishReadyToRun=false `
        -o $pubDir | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Installer publish failed' }

    $outExe = Join-Path $dist 'HylandUnderworld-Setup.exe'
    Copy-Item (Join-Path $pubDir 'HylandUnderworld-Setup.exe') $outExe -Force
}
finally {
    Remove-Item $embeddedZip, $embeddedVer -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $offlineStage) { Remove-Item -LiteralPath $offlineStage -Recurse -Force }
    if (Test-Path -LiteralPath $modStage) { Remove-Item -LiteralPath $modStage -Recurse -Force }
    if (Test-Path -LiteralPath $pubDir) { Remove-Item -LiteralPath $pubDir -Recurse -Force }
}

$exeMb = [math]::Round((Get-Item (Join-Path $dist 'HylandUnderworld-Setup.exe')).Length / 1MB, 1)
$modMb = [math]::Round((Get-Item $modZip).Length / 1MB, 1)
Write-Output "Built:"
Write-Output "  Setup EXE : $dist\HylandUnderworld-Setup.exe ($exeMb MB)"
Write-Output "  Mod Zip   : $modZip ($modMb MB)"
Write-Output "  Manifest  : $manifestPath"
Write-Output "  Version   : $version (MelonLoader $mlVer, .NET $rt, S1API $s1Ver)"
Write-Output "  Mod SHA256: $dllHash"
