param([Parameter(Mandatory=$true)][ValidatePattern('^session[0-9]{2}$')][string]$Label)
$ErrorActionPreference='Stop'
if(Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue) { throw 'Close the tracked host before restoring slot 5.' }
$evidence=[IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $PSScriptRoot) 'docs\verification\live-coop-audit-2026-12-06'))
$saveRoot=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData\LocalLow\TVGS\Schedule I\Saves\76561198749211348'))
$baseline=Get-Content -LiteralPath (Join-Path $evidence 'save-manifest-before.json') -Raw | ConvertFrom-Json
$slot=[IO.Path]::GetFullPath((Join-Path $saveRoot 'SaveGame_5'))
$backup=[IO.Path]::GetFullPath((Join-Path $saveRoot 'SaveGame_5_before_vmcoop'))
$archive=[IO.Path]::GetFullPath((Join-Path $evidence ('SaveGame_5_'+$Label+'_tested')))
if((Split-Path -Parent $slot) -ne $saveRoot -or (Split-Path -Leaf $slot) -ne 'SaveGame_5' -or
   -not $archive.StartsWith($evidence+'\',[StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $archive)) { throw 'Restore path guard failed.' }
function VerifyFiles($entries) {
    foreach($group in ($entries | Group-Object Slot)) {
        if(@(Get-ChildItem -LiteralPath (Join-Path $saveRoot $group.Name) -File -Recurse).Count -ne $group.Count) { throw ('File-count mismatch: '+$group.Name) }
    }
    foreach($entry in $entries) {
        $path=Join-Path (Join-Path $saveRoot $entry.Slot) $entry.Path
        $file=Get-Item -LiteralPath $path
        if((Get-FileHash -LiteralPath $path).Hash -ne $entry.Hash -or $file.LastWriteTimeUtc.Ticks.ToString() -ne $entry.Ticks) { throw ('Protected mismatch: '+$entry.Slot+'/'+$entry.Path) }
    }
}
# All SaveGame_1* trees and the restoration source are read-only and must match first.
VerifyFiles @($baseline | Where-Object Slot -NE 'SaveGame_5')
# Keep the tested directory as evidence instead of recursively deleting any save.
Move-Item -LiteralPath $slot -Destination $archive
Copy-Item -LiteralPath $backup -Destination $slot -Recurse
VerifyFiles $baseline
[pscustomobject]@{AllHashesAndWriteTimestampsExact=$true;FileCountsExact=$true;BaselineFilesVerified=$baseline.Count;RestoredSlot=$slot;RestoredFrom=$backup;TestedSlotArchivedAt=$archive;HostGameClosed=$true} |
    ConvertTo-Json | Tee-Object -FilePath (Join-Path $evidence ($Label+'-save-restoration.json'))
