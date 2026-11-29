# capture-to-clipboard.ps1 - capture the exam window straight into the clipboard (and also save a PNG).
# Run with -STA (the .cmd does that) because the clipboard needs an STA thread.
param(
    [string]$OutDir = (Join-Path $env:USERPROFILE 'Desktop\anh-de-thi')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
. (Join-Path $PSScriptRoot '..\lib\SebLab.ps1')
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# find the biggest SEB window
$target = [IntPtr]::Zero; $area = 0
foreach ($h in [SebLab.Api]::TopWindows($false)) {
    $t = [SebLab.Api]::Text($h); if (-not $t) { continue }
    $pr = Get-Process -Id ([SebLab.Api]::Pid($h)) -ErrorAction SilentlyContinue
    if (-not $pr -or $pr.Name -notmatch 'SafeExam') { continue }
    $r = New-Object SebLab.Api+RECT
    [void][SebLab.Api]::GetWindowRect($h, [ref]$r)
    $a = ($r.Right - $r.Left) * ($r.Bottom - $r.Top)
    if ($a -gt $area) { $area = $a; $target = $h }
}

$bmp = $null
if ($target -ne [IntPtr]::Zero) {
    $bmp = [SebLab.Api]::PrintWin($target, $true)      # exam window, works even if covered
}
if ($bmp -eq $null) {
    # fallback: whole primary screen
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = [SebLab.Api]::Screen($b.X, $b.Y, $b.Width, $b.Height)
}

$d = 0; $l = [SebLab.Api]::Luma($bmp, [ref]$d)
$file = Join-Path $OutDir ("de-thi_" + (Get-Date -Format 'yyyyMMdd_HHmmss') + ".png")
[SebLab.Api]::SavePng($bmp, $file)

try {
    [System.Windows.Forms.Clipboard]::SetImage($bmp)
    "da copy vao clipboard: co the Ctrl+V ngay"
} catch {
    "khong dat duoc clipboard: " + $_.Exception.Message
}
$bmp.Dispose()

"cua so  : " + $(if ($target -ne [IntPtr]::Zero) { [SebLab.Api]::Text($target) } else { "<man hinh>" })
"chat luong: luma=$([math]::Round($l,1)) colors=$d"
"file    : $file"
