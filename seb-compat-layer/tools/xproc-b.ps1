# xproc-b.ps1 - Part B: try to clear another process's window display affinity.
param([string]$File = "$PSScriptRoot\..\out\xproc-hwnd.txt")
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\lib\SebLab.ps1')

$raw = Get-Content -LiteralPath $File -Raw
$hwnd = [IntPtr][int64]$raw.Trim()
$before = 0
[void][SebLab.Api]::GetWindowDisplayAffinity($hwnd, [ref]$before)

$ok = [SebLab.Api]::SetWindowDisplayAffinity($hwnd, 0)
$err = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
$after = 0
[void][SebLab.Api]::GetWindowDisplayAffinity($hwnd, [ref]$after)

"B: hwnd=0x{0:X}  before={1}  SetWindowDisplayAffinity(WDA_NONE)={2} err={3}  after={4}" -f [int64]$hwnd, $before, $ok, $err, $after
if ($after -eq 0) { "B: => CROSS-PROCESS CLEAR WORKS (no injection needed)" }
else { "B: => blocked, need in-process hook" }
