# bat-taskbar.ps1 - SEB kills the shell at startup, so the taskbar and the Win key stop working.
# This restarts explorer (only when the taskbar is really gone) and shows the tray again.
# Runs as the normal user, so explorer comes back as the real shell.
$ErrorActionPreference = 'Continue'

Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Shell {
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  public static IntPtr Tray() { return FindWindow("Shell_TrayWnd", null); }
  public static void ShowTray() {
    IntPtr h = Tray();
    if (h == IntPtr.Zero) return;
    ShowWindow(h, 5);
    SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
  }
}
'@

$tray = [Shell]::Tray()
"taskbar: " + $(if ($tray -eq [IntPtr]::Zero) { "khong co" } else { "co (visible=" + [Shell]::IsWindowVisible($tray) + ")" })

if ($tray -eq [IntPtr]::Zero) {
    "khong co taskbar -> khoi dong lai shell..."
    if (Get-Process explorer -ErrorAction SilentlyContinue) { taskkill /f /im explorer.exe 2>&1 | Out-Null }
    Start-Sleep -Seconds 2
    Start-Process explorer.exe
    Start-Sleep -Seconds 6
}

[Shell]::ShowTray()
$tray = [Shell]::Tray()
"taskbar sau khi sua: " + $(if ($tray -eq [IntPtr]::Zero) { "VAN khong co" } else { "ok (visible=" + [Shell]::IsWindowVisible($tray) + ")" })
"explorer: " + ((Get-Process explorer -ErrorAction SilentlyContinue | Select-Object -First 1).Id)
