# wda-test.ps1 - Do SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE) really kill each capture method?
# Runs against a synthetic window painted solid red: if a method still returns red pixels,
# that method survives SEB's screenshot protection.
param(
    [string]$OutDir = (Join-Path $PSScriptRoot '..\out\wda-test'),
    [uint32]$Affinity = 0x11
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\lib\SebLab.ps1')
Add-Type -AssemblyName System.Windows.Forms
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$form = New-Object System.Windows.Forms.Form
$form.FormBorderStyle = 'None'
$form.StartPosition = 'Manual'
$form.Location = New-Object System.Drawing.Point(80, 80)
$form.Size = New-Object System.Drawing.Size(560, 400)
$form.TopMost = $true
$form.BackColor = [System.Drawing.Color]::Red
$form.ShowInTaskbar = $false
$form.Show()
$form.Activate()
[System.Windows.Forms.Application]::DoEvents()
Start-Sleep -Milliseconds 500

$h = $form.Handle
$before = 0
[void][SebLab.Api]::GetWindowDisplayAffinity($h, [ref]$before)
"window hwnd=0x{0:X}  affinity_before={1}" -f [int64]$h, $before

function Measure-All([string]$tag) {
    Start-Sleep -Milliseconds 250
    [System.Windows.Forms.Application]::DoEvents()
    $r = New-Object SebLab.Api+RECT
    [void][SebLab.Api]::GetWindowRect($h, [ref]$r)
    $w = $r.Right - $r.Left; $hgt = $r.Bottom - $r.Top
    $rows = @()
    $tests = [ordered]@{
        'screen(CopyFromScreen)' = { [SebLab.Api]::Screen($r.Left, $r.Top, $w, $hgt) }
        'PrintWindow(full=2)'    = { [SebLab.Api]::PrintWin($h, $true) }
        'PrintWindow(full=0)'    = { [SebLab.Api]::PrintWin($h, $false) }
        'BitBlt(window DC)'      = { [SebLab.Api]::BitBlitWin($h) }
    }
    foreach ($k in $tests.Keys) {
        $bmp = $null
        try { $bmp = & $tests[$k] } catch { $rows += [pscustomobject]@{ method = $k; luma = 'EXC'; colors = $_.Exception.Message }; continue }
        if ($null -eq $bmp) { $rows += [pscustomobject]@{ method = $k; luma = 'null'; colors = '' }; continue }
        $distinct = 0
        $luma = [SebLab.Api]::Luma($bmp, [ref]$distinct)
        [SebLab.Api]::SavePng($bmp, (Join-Path $OutDir ("$tag-" + ($k -replace '[^A-Za-z]', '_') + '.png')))
        $rows += [pscustomobject]@{ method = $k; luma = [math]::Round($luma, 1); colors = $distinct }
        $bmp.Dispose()
    }
    $rows
}

"`n--- baseline (affinity=$before) ---"
Measure-All 'base' | Format-Table -AutoSize | Out-String -Width 120

[void][SebLab.Api]::SetWindowDisplayAffinity($h, $Affinity)
$after = 0
[void][SebLab.Api]::GetWindowDisplayAffinity($h, [ref]$after)
"`n--- with WDA (requested=$Affinity, actual=$after) ---"
Measure-All 'wda' | Format-Table -AutoSize | Out-String -Width 120

[void][SebLab.Api]::SetWindowDisplayAffinity($h, 0)
$form.Close()
$form.Dispose()
"`nPNG written to: $OutDir"
