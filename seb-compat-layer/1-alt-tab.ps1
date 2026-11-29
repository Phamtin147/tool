# 1-alt-tab.ps1 - Alt+Tab that survives an exam client eating the real Alt+Tab.
# Installs a low-level keyboard hook AFTER the exam client's hook, so this one is called first.
param(
    [int]$Seconds = 0,
    [string]$Log = "$PSScriptRoot\out\alt-tab.log",
    [switch]$Quiet
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\SebLab.ps1')
New-Item -ItemType Directory -Force -Path (Split-Path $Log) | Out-Null
if (-not $Quiet) {
    "Alt+Tab hook armed. Alt+Tab / Win / Alt+Esc handled here. Seconds=$Seconds (0 = until Ctrl+C)"
    "Log: $Log"
}
[SebLab.AltTab]::Run($Log, $Seconds)
Get-Content -LiteralPath $Log -Tail 20
