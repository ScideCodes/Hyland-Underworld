$ErrorActionPreference='Stop'
if(Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue) { throw 'Close the owned game before packaging.' }
$root=Split-Path -Parent $PSScriptRoot
$ev=Join-Path $root 'docs\verification\full-audit-2026-12-05'
$restore=Get-Content -LiteralPath "$ev\restoration.json" -Raw | ConvertFrom-Json
if(-not $restore.PlayerPrefsExact -or -not $restore.HistoryExact -or @($restore.Slots | Where-Object {-not $_.Exact}).Count) { throw 'Restoration is incomplete.' }
& powershell -ExecutionPolicy Bypass -File "$root\installer\make-installer.ps1" | Tee-Object -FilePath "$ev\installer-build.log"
if($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
$zip=Get-ChildItem -LiteralPath "$root\dist" -Filter 'HylandUnderworld-Installer-*.zip' -File | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
if(-not $zip) { throw 'Installer missing.' }
$built=Join-Path $root 'src\HylandUnderworld\bin\Release\net6.0\HylandUnderworld.dll'
$deployed='D:\SteamLibrary\steamapps\common\Schedule I\Mods\HylandUnderworld.dll'
$builtHash=(Get-FileHash -LiteralPath $built -Algorithm SHA256).Hash
$deployedHash=(Get-FileHash -LiteralPath $deployed -Algorithm SHA256).Hash
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead($zip.FullName)
try {
    $entry=$archive.Entries | Where-Object { $_.FullName.Replace('\','/') -eq 'payload/Mods/HylandUnderworld.dll' }
    if(@($entry).Count -ne 1) { throw 'Bundled DLL entry missing or ambiguous.' }
    $stream=$entry.Open(); $sha=[Security.Cryptography.SHA256]::Create()
    try { $bundledHash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $stream.Dispose(); $sha.Dispose() }
} finally { $archive.Dispose() }
if($builtHash -ne $deployedHash -or $builtHash -ne $bundledHash) { throw 'Built/deployed/bundled DLL mismatch.' }
$downloads=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'Downloads'))
if(-not(Test-Path -LiteralPath $downloads -PathType Container)) { throw 'Downloads missing.' }
$target=[IO.Path]::GetFullPath((Join-Path $downloads $zip.Name))
if((Split-Path -Parent $target) -ne $downloads) { throw 'Unsafe Downloads target.' }
Copy-Item -LiteralPath $zip.FullName -Destination $target -Force
$zipHash=(Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash
if($zipHash -ne (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash) { throw 'Downloads ZIP copy mismatch.' }
$removed=@()
foreach($old in Get-ChildItem -LiteralPath $downloads -Filter 'HylandUnderworld-Installer-*.zip' -File) {
    $resolved=[IO.Path]::GetFullPath($old.FullName)
    if((Split-Path -Parent $resolved) -ne $downloads) { throw 'Unsafe old ZIP target.' }
    if($resolved -ne $target) { $removed+=$old.Name; Remove-Item -LiteralPath $resolved -Force }
}
$result=[pscustomobject]@{At=(Get-Date).ToString('o');Restoration=$restore;Installer=$target;Dist=$zip.FullName;Bytes=$zip.Length;ZipSHA256=$zipHash;BuiltDLLSHA256=$builtHash;DeployedDLLSHA256=$deployedHash;BundledDLLSHA256=$bundledHash;DLLHashesMatch=($builtHash -eq $deployedHash -and $builtHash -eq $bundledHash);DownloadsZipMatches=$true;OldDownloadsInstallersRemoved=$removed;DownloadsInstallerCount=@(Get-ChildItem -LiteralPath $downloads -Filter 'HylandUnderworld-Installer-*.zip' -File).Count;GameClosed=(-not [bool](Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue))}
$result | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath "$ev\final-delivery.json"
$result | Select-Object Installer,Bytes,DLLHashesMatch,DownloadsZipMatches,DownloadsInstallerCount,GameClosed | Format-List
