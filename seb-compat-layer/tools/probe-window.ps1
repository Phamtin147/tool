# probe-window.ps1 - Capture an arbitrary live window with 4 strategies and report which one yields real content.
# Usage: .\tools\probe-window.ps1 -Match 'Brave|Chrome|Safe Exam'
param(
    [string]$Match = 'Chrome_WidgetWin',
    [string]$OutDir = "$PSScriptRoot\..\out\probe"
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\lib\SebLab.ps1')
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$all = [SebLab.Api]::TopWindows($false)
$hits = @()
foreach ($h in $all) {
    $cls = [SebLab.Api]::Cls($h); $t = [SebLab.Api]::Text($h)
    if (($cls + ' ' + $t) -match $Match -and $t.Length -gt 0) {
        $r = New-Object SebLab.Api+RECT
        [void][SebLab.Api]::GetWindowRect($h, [ref]$r)
        $hits += [pscustomobject]@{ hwnd = $h; cls = $cls; title = $t; w = ($r.Right - $r.Left); h = ($r.Bottom - $r.Top) }
    }
}
$hits | Format-Table -AutoSize | Out-String -Width 200

if (-not $hits) { "no window matched '$Match'"; return }
$t0 = $hits | Sort-Object { $_.w * $_.h } -Descending | Select-Object -First 1
"target hwnd=0x{0:X}  {1}x{2}  '{3}'" -f [int64]$t0.hwnd, $t0.w, $t0.h, $t0.title

$aff = 0
[void][SebLab.Api]::GetWindowDisplayAffinity($t0.hwnd, [ref]$aff)
"display affinity = $aff   (0=none, 1=monitor, 17=exclude-from-capture)"

$r = New-Object SebLab.Api+RECT
[void][SebLab.Api]::GetWindowRect($t0.hwnd, [ref]$r)
$rows = @()
$tests = [ordered]@{
    'screen'            = { [SebLab.Api]::Screen($r.Left, $r.Top, ($r.Right - $r.Left), ($r.Bottom - $r.Top)) }
    'printwindow-full'  = { [SebLab.Api]::PrintWin($t0.hwnd, $true) }
    'printwindow'       = { [SebLab.Api]::PrintWin($t0.hwnd, $false) }
    'bitblt'            = { [SebLab.Api]::BitBlitWin($t0.hwnd) }
}
foreach ($k in $tests.Keys) {
    $bmp = $null
    try { $bmp = & $tests[$k] } catch { $rows += [pscustomobject]@{ method = $k; luma = 'EXC'; colors = $_.Exception.Message }; continue }
    if ($null -eq $bmp) { $rows += [pscustomobject]@{ method = $k; luma = 'null'; colors = '' }; continue }
    $d = 0
    $l = [SebLab.Api]::Luma($bmp, [ref]$d)
    [SebLab.Api]::SavePng($bmp, (Join-Path $OutDir ($k + '.png')))
    $rows += [pscustomobject]@{ method = $k; luma = [math]::Round($l, 1); colors = $d }
    $bmp.Dispose()
}
$rows | Format-Table -AutoSize | Out-String -Width 120
"PNG: $OutDir"
