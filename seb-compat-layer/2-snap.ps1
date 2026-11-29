# 2-snap.ps1 - External screenshot tool with hotkey. Only useful when the target window
# has display affinity 0 (i.e. either the exam config allows capture, or the payload from
# 3-install-payload.ps1 already cleared it).
param(
    [string]$OutDir = (Join-Path $env:TEMP 'sebshots'),
    [int]$Seconds = 0,
    [switch]$Once
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\SebLab.ps1')
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$target = [SebLab.Snap]::FindSebWindow()
if ($target -eq [IntPtr]::Zero) {
    # no exam window: fall back to the largest visible window so the tool still works standalone
    $best = 0; $area = 0
    foreach ($h in [SebLab.Api]::TopWindows($false)) {
        $r = New-Object SebLab.Api+RECT
        [void][SebLab.Api]::GetWindowRect($h, [ref]$r)
        $a = ($r.Right - $r.Left) * ($r.Bottom - $r.Top)
        if ($a -gt $area -and [SebLab.Api]::Text($h).Length -gt 0) { $area = $a; $best = $h }
    }
    $target = $best
}
$aff = 0; [void][SebLab.Api]::GetWindowDisplayAffinity($target, [ref]$aff)
"target hwnd=0x{0:X}  affinity={1}  title='{2}'" -f [int64]$target, $aff, [SebLab.Api]::Text($target)
if ($aff -ne 0) { "WARNING: affinity=$aff -> window content will be blank/redacted. Run 3-install-payload.ps1 first." }

if ($Once) {
    $p = Join-Path $OutDir ("once_" + (Get-Date -Format 'yyyyMMdd_HHmmss_fff') + ".png")
    [SebLab.Snap]::Target = $target
    [SebLab.Snap]::Grab($p)
    "saved: $p"
    return
}
"armed: press F9 or PrintScreen to capture. Seconds=$Seconds (0 = until Ctrl+C)"
[SebLab.Snap]::Run($OutDir, (Join-Path $OutDir 'snap.log'), $Seconds)
Get-Content (Join-Path $OutDir 'snap.log') -Tail 15
