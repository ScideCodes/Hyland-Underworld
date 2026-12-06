param([switch]$Watch)
# Owner-started native game command copier. Fixed VM and fixed live.txt only.
# No listener, PowerShell payload execution, OS input, game launch/stop or save access.
$ErrorActionPreference='Stop'
if([Environment]::MachineName -ne 'SCIDE') { throw 'Run this helper on host SCIDE.' }
$source=Join-Path $PSScriptRoot 'coop-guest-next.txt'
$statusPath='D:\VMShare\guest-queue.json'
$allowed=@('hu_audit','hu_state','hu_actors','hu_shot','hu_look','hu_tp','hu_talk','hu_down','hu_dt','hu_coop','hu_checkpoint','hu_cash','hu_give','hu_lab','hu_plugs','hu_crew','hu_stash','hu_rave','hu_burner')
function Read-NativeBatch {
    $info=Get-Item -LiteralPath $source
    if($info.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Batch must be a regular file.' }
    if($info.LastWriteTimeUtc -lt [DateTime]::UtcNow.AddMinutes(-10)) { return $null }
    $lines=@(Get-Content -LiteralPath $source | Where-Object { $_.Trim().Length -gt 0 })
    if($lines.Count -lt 1 -or $lines.Count -gt 100) { throw 'Expected 1..100 native game commands.' }
    foreach($line in $lines) {
        if($line -match '^wait ([0-9]{1,3})$') {
            if([int]$Matches[1] -gt 180) { throw 'Wait exceeds 180 seconds.' }
            continue
        }
        $word=($line -split ' ',2)[0]
        if($word -notin $allowed -or $line -match '[;|`$<>\r\n]') { throw "Not an allowed native test command: $line" }
    }
    $text=($lines -join "`n")+"`n"
    $sha=[Security.Cryptography.SHA256]::Create()
    try { $digest=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($text)))).Replace('-','') } finally { $sha.Dispose() }
    [pscustomobject]@{Text=$text;Digest=$digest;Ticks=$info.LastWriteTimeUtc.Ticks.ToString();Lines=$lines}
}
$initial=Read-NativeBatch
if(-not $Watch -and $null -eq $initial) { throw 'Batch is stale; ask Codex to prepare the next batch.' }
if($Watch) { Write-Host 'Native batch watch: validated hu_* / wait data only, fixed VM live.txt. Ctrl+C stops it; maximum 2 hours.' }
elseif($initial) { $initial.Lines | ForEach-Object { Write-Host "  $_" } }
$credential=Get-Credential -Message 'Enter the VM WINDOWS login privately (not Steam). Native game batch copy only.'
$session=New-PSSession -VMName 'ScheduleICoopGuest' -Credential $credential
$lastSignature=''
if($Watch -and $initial -and (Test-Path -LiteralPath $statusPath)) {
    $previous=Get-Content -LiteralPath $statusPath -Raw | ConvertFrom-Json
    if($previous.SHA256 -eq $initial.Digest) { $lastSignature=$initial.Digest+'|'+$initial.Ticks }
}
$deadline=[DateTime]::UtcNow.AddHours(2)
try {
    Write-Host 'Guest native command channel connected.'
    do {
        $batch=Read-NativeBatch
        if($batch -and ($batch.Digest+'|'+$batch.Ticks) -ne $lastSignature) {
            Write-Host "Native guest batch SHA-256 $($batch.Digest)"
            $batch.Lines | ForEach-Object { Write-Host "  $_" }
            $result=Invoke-Command -Session $session -ArgumentList $batch.Text,$batch.Digest -ScriptBlock {
                param($text,$expected)
                if([Environment]::MachineName -ne 'DESKTOP-G68FF97') { throw 'Wrong guest machine.' }
                if(-not(Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue)) { return $null }
                $data='C:\Program Files (x86)\Steam\steamapps\common\Schedule I\UserData\HylandUnderworld'
                if(-not(Test-Path -LiteralPath $data -PathType Container)) { throw 'Guest mod data directory missing.' }
                $dest=Join-Path $data 'live.txt'
                if(Test-Path -LiteralPath $dest) { return $null }
                $bytes=[Text.Encoding]::UTF8.GetBytes($text)
                $sha=[Security.Cryptography.SHA256]::Create()
                try { $actual=([BitConverter]::ToString($sha.ComputeHash($bytes))).Replace('-','') } finally { $sha.Dispose() }
                if($actual -ne $expected) { throw 'Batch transfer hash mismatch.' }
                # Data consumed by the native mod runner, never evaluated as PowerShell.
                [IO.File]::WriteAllBytes($dest,$bytes)
                [pscustomobject]@{Utc=[DateTime]::UtcNow.ToString('o');Machine=[Environment]::MachineName;SHA256=$actual;Commands=$text}
            }
            if($result) {
                $lastSignature=$batch.Digest+'|'+$batch.Ticks
                $result | Select-Object Utc,Machine,SHA256,Commands | ConvertTo-Json | Set-Content -LiteralPath $statusPath
                Write-Host "Guest native batch queued and verified: $($batch.Digest)"
            } elseif(-not $Watch) { throw 'Guest game closed or previous live.txt not consumed; nothing overwritten.' }
        }
        if($Watch) { Start-Sleep -Seconds 2 }
    } while($Watch -and [DateTime]::UtcNow -lt $deadline)
} finally { Remove-PSSession -Session $session }
