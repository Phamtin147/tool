# capture-exam.ps1 - take a screenshot of the exam window itself (works even if it is covered,
# because WDA is no longer set on it). Saves a PNG and prints the path.
param(
    [string]$OutDir = (Join-Path $env:USERPROFILE 'Desktop\anh-de-thi')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\lib\SebLab.ps1')
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$target = [IntPtr]::Zero; $area = 0
foreach ($h in [SebLab.Api]::TopWindows($false)) {
    $t = [SebLab.Api]::Text($h); if (-not $t) { continue }
    $p = [SebLab.Api]::Pid($h)
    $pr = Get-Process -Id $p -ErrorAction SilentlyContinue
    if (-not $pr -or $pr.Name -notmatch 'SafeExam') { continue }
    $r = New-Object SebLab.Api+RECT
    [void][SebLab.Api]::GetWindowRect($h, [ref]$r)
    $a = ($r.Right - $r.Left) * ($r.Bottom - $r.Top)
    if ($a -gt $area) { $area = $a; $target = $h }
}
if ($target -eq [IntPtr]::Zero) { throw "khong thay cua so SEB - mo de truoc da" }

$aff = 0; [void][SebLab.Api]::GetWindowDisplayAffinity($target, [ref]$aff)
$bmp = [SebLab.Api]::PrintWin($target, $true)
if ($bmp -eq $null) { throw "PrintWindow failed" }
$d = 0; $l = [SebLab.Api]::Luma($bmp, [ref]$d)

$file = Join-Path $OutDir ("de-thi_" + (Get-Date -Format 'yyyyMMdd_HHmmss') + ".png")
[SebLab.Api]::SavePng($bmp, $file)
$bmp.Dispose()

"cua so : '$([SebLab.Api]::Text($target))'  affinity=$aff"
"chat luong: luma=$([math]::Round($l,1)) colors=$d"
"da luu : $file"
