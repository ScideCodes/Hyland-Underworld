# Brings the Schedule I game window (not the MelonLoader console) to the foreground.
$p = Get-Process -Name "Schedule I" -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $p) { Write-Output "game not running"; exit 1 }
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Win {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
}
"@
$h = $p.MainWindowHandle
if ($h -eq [IntPtr]::Zero) { Write-Output "no main window"; exit 1 }
if ([Win]::IsIconic($h)) { [Win]::ShowWindow($h, 9) | Out-Null }
$ok = [Win]::SetForegroundWindow($h)
if (-not $ok) { (New-Object -ComObject WScript.Shell).AppActivate($p.Id) | Out-Null }
Write-Output "focused: $ok ($($p.MainWindowTitle))"
