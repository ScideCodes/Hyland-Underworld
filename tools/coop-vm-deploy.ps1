$ErrorActionPreference='Stop'
if([Environment]::MachineName -ne 'SCIDE') { throw 'Run this helper on host SCIDE.' }
if(Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue) { throw 'Host game must be closed before deployment.' }
$root=Split-Path -Parent $PSScriptRoot
$source=Join-Path $root 'src\HylandUnderworld\bin\Release\net6.0\HylandUnderworld.dll'
$hostDLL='D:\SteamLibrary\steamapps\common\Schedule I\Mods\HylandUnderworld.dll'
$guestDLL='C:\Program Files (x86)\Steam\steamapps\common\Schedule I\Mods\HylandUnderworld.dll'
$expected=(Get-FileHash -LiteralPath $source).Hash
if((Get-FileHash -LiteralPath $hostDLL).Hash -ne $expected) { throw 'Built/host DLL mismatch.' }
$credential=Get-Credential -Message 'Enter the WINDOWS login inside ScheduleICoopGuest (not Steam).'
$session=New-PSSession -VMName 'ScheduleICoopGuest' -Credential $credential
try {
    $before=Invoke-Command -Session $session -ArgumentList $guestDLL -ScriptBlock {
        param($dll)
        if([Environment]::MachineName -ne 'DESKTOP-G68FF97') { throw 'Wrong guest machine.' }
        if(Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue) { throw 'Close the guest game first.' }
        (Get-FileHash -LiteralPath $dll).Hash
    }
    $backup=Join-Path 'D:\VMShare' "HylandUnderworld-guest-before-$before.dll"
    if(-not(Test-Path -LiteralPath $backup)) { Copy-Item -FromSession $session -LiteralPath $guestDLL -Destination $backup }
    Copy-Item -ToSession $session -LiteralPath $source -Destination $guestDLL -Force
    $after=Invoke-Command -Session $session -ArgumentList $guestDLL -ScriptBlock { param($dll) (Get-FileHash -LiteralPath $dll).Hash }
    if($after -ne $expected) { throw 'Guest DLL verification failed; leave the guest game closed.' }
    $result=[pscustomobject]@{Utc=[DateTime]::UtcNow.ToString('o');BeforeSHA256=$before;GuestSHA256=$after;HostSHA256=$expected;GuestGameClosed=$true;GuestPreviousDLLBackup=$backup}
    $result | ConvertTo-Json | Set-Content -LiteralPath 'D:\VMShare\guest-deploy.json'
    Write-Host "Guest DLL updated and verified: $after"
} finally { Remove-PSSession -Session $session }
