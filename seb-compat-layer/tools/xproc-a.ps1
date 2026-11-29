# xproc-a.ps1 - Part A: own a window, stamp it with WDA_EXCLUDEFROMCAPTURE, publish its hwnd.
param([string]$File = "$PSScriptRoot\..\out\xproc-hwnd.txt", [int]$Seconds = 10)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\lib\SebLab.ps1')
Add-Type -AssemblyName System.Windows.Forms
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))

$form = New-Object System.Windows.Forms.Form
$form.FormBorderStyle = 'None'
$form.StartPosition = 'Manual'
$form.Location = New-Object System.Drawing.Point(100, 100)
$form.Size = New-Object System.Drawing.Size(500, 360)
$form.TopMost = $true
$form.BackColor = [System.Drawing.Color]::Lime
$form.ShowInTaskbar = $false
$form.Show()
$form.Activate()
[System.Windows.Forms.Application]::DoEvents()

$h = $form.Handle
[void][SebLab.Api]::SetWindowDisplayAffinity($h, 0x11)
$a = 0
[void][SebLab.Api]::GetWindowDisplayAffinity($h, [ref]$a)
New-Item -ItemType Directory -Force -Path (Split-Path $File) | Out-Null
Set-Content -LiteralPath $File -Value ("{0}" -f [int64]$h)
"A: hwnd={0} affinity={1} pid={2}" -f [int64]$h, $a, $PID

$deadline = (Get-Date).AddSeconds($Seconds)
while ((Get-Date) -lt $deadline) {
    [System.Windows.Forms.Application]::DoEvents()
    Start-Sleep -Milliseconds 100
}
$form.Close()
