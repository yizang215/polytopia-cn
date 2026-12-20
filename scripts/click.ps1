param(
    [int]$x = 960,
    [int]$y = 540,
    [int]$delayMs = 800,
    [string]$procName = "Polytopia",
    [switch]$key,
    [string]$keys = ""
)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class M {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, IntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
}
"@
$p = Get-Process -Name $procName -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $p) { Write-Output "no game window"; exit 1 }
[void][M]::ShowWindow($p.MainWindowHandle, 9)
Start-Sleep -Milliseconds 300
[void][M]::SetForegroundWindow($p.MainWindowHandle)
Start-Sleep -Milliseconds 300

if ($key -and $keys) {
    # keys like "ESC" or "TAB"
    $map = @{ "ESC" = 0x1B; "TAB" = 0x09; "ENTER" = 0x0D; "SPACE" = 0x20 }
    $vk = $map[$keys.ToUpper()]
    if ($vk) {
        [M]::keybd_event([byte]$vk, 0, 0, [IntPtr]::Zero)
        Start-Sleep -Milliseconds 60
        [M]::keybd_event([byte]$vk, 0, 2, [IntPtr]::Zero)
    }
} else {
    [void][M]::SetCursorPos($x, $y)
    Start-Sleep -Milliseconds 150
    [M]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)   # left down
    Start-Sleep -Milliseconds 70
    [M]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)   # left up
}
Start-Sleep -Milliseconds $delayMs
Write-Output "done x=$x y=$y key=$keys"
