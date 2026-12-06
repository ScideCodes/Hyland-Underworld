# Builds:
#   1) dist\HylandUnderworld-Payload-<version>.zip  (GitHub Release payload asset)
#   2) dist\HylandUnderworld-Setup.exe              (standalone self-contained Windows setup wizard with offline fallback)
# Run from anywhere: powershell -ExecutionPolicy Bypass -File installer\make-installer.ps1
param([string]$GameDir = 'D:\SteamLibrary\steamapps\common\Schedule I')

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$src = Join-Path $root 'src\HylandUnderworld'
$installerProj = Join-Path $here 'HylandUnderworld.Installer'
$stage = [IO.Path]::GetFullPath((Join-Path $env:TEMP 'hu-installer-stage'))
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

# 2. Stage ordered dependency + mod payload
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
$pay = Join-Path $stage 'payload'
New-Item -ItemType Directory -Force "$pay\MelonLoader", "$pay\Mods", "$pay\Plugins" | Out-Null

# Stage 1: MelonLoader 0.7.3 + bundled .NET 6.0.36 runtime + Loader.cfg
Copy-Item "$GameDir\version.dll" $pay
foreach ($d in 'Dependencies', 'Documentation', 'net35', 'net472', 'net6', 'Il2CppAssemblies') {
    Copy-Item "$GameDir\MelonLoader\$d" "$pay\MelonLoader\$d" -Recurse
}
$rt = '6.0.36'; $dn = 'C:\Program Files\dotnet'
New-Item -ItemType Directory -Force "$pay\MelonLoader\dotnet\host\fxr", "$pay\MelonLoader\dotnet\shared\Microsoft.NETCore.App" | Out-Null
Copy-Item "$dn\host\fxr\$rt" "$pay\MelonLoader\dotnet\host\fxr\$rt" -Recurse
Copy-Item "$dn\shared\Microsoft.NETCore.App\$rt" "$pay\MelonLoader\dotnet\shared\Microsoft.NETCore.App\$rt" -Recurse
Copy-Item "$dn\LICENSE.txt", "$dn\ThirdPartyNotices.txt" "$pay\MelonLoader\dotnet" -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$stage\config" | Out-Null
Copy-Item "$GameDir\UserData\Loader.cfg" "$stage\config\Loader.cfg"

# Stage 2: S1API (Il2Cpp) + loader
Copy-Item "$GameDir\Plugins\S1APILoader.MelonLoader.dll" "$pay\Plugins"
Copy-Item "$GameDir\Mods\S1API.Il2Cpp.MelonLoader.dll" "$pay\Mods"
if (Test-Path "$GameDir\Mods\S1API.Mono.MelonLoader.dll.disabled") {
    Copy-Item "$GameDir\Mods\S1API.Mono.MelonLoader.dll.disabled" "$pay\Mods"
}

# Stage 3: Hyland Underworld mod DLL + metadata
Copy-Item $dll "$pay\Mods"
Set-Content "$stage\VERSION.txt" $version -Encoding ascii
$manifest = @{
    modVersion = $version
    gameVersion = '0.4.7f12'
    melonLoaderVersion = '0.7.3'
    dotNetRuntimeVersion = $rt
    s1ApiVersion = '3.2.4'
    modSha256 = $dllHash
} | ConvertTo-Json -Depth 3
Set-Content "$stage\MANIFEST.json" $manifest -Encoding utf8

# 3. Package versioned payload zip
New-Item -ItemType Directory -Force $dist | Out-Null
$payloadZip = Join-Path $dist "HylandUnderworld-Payload-$version.zip"
Compress-Archive -Path "$stage\*" -DestinationPath $payloadZip -CompressionLevel Optimal -Force

# 4. Embed offline fallback payload and publish single-file WPF Setup.exe
$embeddedZip = Join-Path $installerProj 'payload.zip'
$embeddedVer = Join-Path $installerProj 'bundled_version.txt'
try {
    Copy-Item $payloadZip $embeddedZip -Force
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

    $builtExe = Join-Path $pubDir 'HylandUnderworld-Setup.exe'
    $outExe = Join-Path $dist 'HylandUnderworld-Setup.exe'
    Copy-Item $builtExe $outExe -Force
}
finally {
    Remove-Item $embeddedZip, $embeddedVer -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    if (Test-Path -LiteralPath $pubDir) { Remove-Item -LiteralPath $pubDir -Recurse -Force }
}

$exeMb = [math]::Round((Get-Item (Join-Path $dist 'HylandUnderworld-Setup.exe')).Length / 1MB, 1)
$zipMb = [math]::Round((Get-Item $payloadZip).Length / 1MB, 1)
Write-Output "Built:"
Write-Output "  Setup EXE : $dist\HylandUnderworld-Setup.exe ($exeMb MB)"
Write-Output "  Payload   : $payloadZip ($zipMb MB)"
Write-Output "  Version   : $version"
Write-Output "  Mod SHA256: $dllHash"
