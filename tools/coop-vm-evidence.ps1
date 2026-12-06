param([switch]$Watch)
$ErrorActionPreference='Stop'
if([Environment]::MachineName -ne 'SCIDE') { throw 'Run this collector on the host PC SCIDE.' }
$vmName='ScheduleICoopGuest'
$game='C:\Program Files (x86)\Steam\steamapps\common\Schedule I'
$destination=[IO.Path]::GetFullPath('D:\VMShare\guest-evidence')
if((Split-Path -Parent $destination) -ne 'D:\VMShare') { throw 'Unexpected evidence destination.' }
if(Test-Path -LiteralPath $destination) {
    if((Get-Item -LiteralPath $destination).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Evidence destination must not be a reparse point.' }
}
New-Item -ItemType Directory -Path $destination -Force | Out-Null
# No network listener, queued commands, game input, launch/stop, or save access.
# This uses only fixed read operations inside the named guest. The owner enters
# the guest WINDOWS credential privately, directly into PowerShell's prompt.
Get-VM -ComputerName localhost -Name $vmName | Out-Null
$credential=Get-Credential -Message 'Enter the WINDOWS username/password INSIDE ScheduleICoopGuest (not a Steam account).'
$session=New-PSSession -VMName $vmName -Credential $credential
$copied=@{}
$deadline=[DateTime]::UtcNow.AddHours(2)
try {
    do {
        $status=Invoke-Command -Session $session -ArgumentList $game -ScriptBlock {
            param($game)
            $log=Join-Path $game 'MelonLoader\Latest.log'
            $shots=Join-Path $game 'UserData\HylandUnderworld\shots'
            $logBase64=$null
            if(Test-Path -LiteralPath $log) {
                # MelonLoader keeps the log open for writing. The default remote
                # Copy-Item stream can conflict with it; explicitly share writes.
                $inputFile=[IO.File]::Open($log,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite)
                $memory=[IO.MemoryStream]::new()
                try {
                    if($inputFile.Length -gt 64MB) { throw 'Guest log exceeds the collector size limit.' }
                    $inputFile.CopyTo($memory)
                    $logBase64=[Convert]::ToBase64String($memory.ToArray())
                } finally { $inputFile.Dispose(); $memory.Dispose() }
            }
            $pngs=@()
            if(Test-Path -LiteralPath $shots) {
                $pngs=@(Get-ChildItem -LiteralPath $shots -Filter 'vmcoop_*.png' -File | Select-Object Name,Length,@{Name='Ticks';Expression={$_.LastWriteTimeUtc.Ticks.ToString()}})
            }
            [pscustomobject]@{
                Machine=[Environment]::MachineName
                Utc=[DateTime]::UtcNow.ToString('o')
                DLLSHA256=(Get-FileHash -LiteralPath (Join-Path $game 'Mods\HylandUnderworld.dll')).Hash
                LogExists=Test-Path -LiteralPath $log
                LogBase64=$logBase64
                Shots=$pngs
            }
        }
        if($status.Machine -ne 'DESKTOP-G68FF97') { throw 'Unexpected guest machine identity.' }
        if($status.LogExists) {
            [IO.File]::WriteAllBytes("$destination\guest-Latest.log",[Convert]::FromBase64String($status.LogBase64))
        }
        foreach($shot in $status.Shots) {
            if($shot.Name -notmatch '^vmcoop_[A-Za-z0-9_.-]+\.png$') { continue }
            $signature="$($shot.Length):$($shot.Ticks)"
            if($copied[$shot.Name] -eq $signature) { continue }
            Copy-Item -FromSession $session -LiteralPath "$game\UserData\HylandUnderworld\shots\$($shot.Name)" -Destination (Join-Path $destination $shot.Name) -Force
            $copied[$shot.Name]=$signature
            Write-Host "Copied native capture $($shot.Name)"
        }
        $status | Select-Object Machine,Utc,DLLSHA256,LogExists,Shots | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath "$destination\collector-status.json"
        Write-Host "Guest evidence refreshed $($status.Utc)"
        if($Watch) { Start-Sleep -Seconds 5 }
    } while($Watch -and [DateTime]::UtcNow -lt $deadline)
} finally {
    Remove-PSSession -Session $session
}
