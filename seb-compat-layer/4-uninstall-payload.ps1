# 4-uninstall-payload.ps1 - remove the payload: GAC entry, environment variables, stray files.
param([string]$SebDir = '')
$ErrorActionPreference = 'Stop'
# --- locate Safe Exam Browser (no hard-coded path) ---
. (Join-Path $PSScriptRoot 'lib\SebEnv.ps1')
if (-not $SebDir) { $SebDir = Get-SebDir }
if (-not $SebDir) { throw "Khong tim thay Safe Exam Browser tren may nay (da thu registry service + Program Files)." }
if (-not (Test-Path $SebDir)) { throw "SEB dir khong ton tai: $SebDir" }
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
$admin = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

foreach ($scope in 'Machine','User') {
    if ($scope -eq 'Machine' -and -not $admin) { "skip Machine scope (needs admin)"; continue }
    foreach ($v in 'APPDOMAIN_MANAGER_ASM','APPDOMAIN_MANAGER_TYPE') {
        try { [Environment]::SetEnvironmentVariable($v, $null, $scope); "cleared $scope\$v" }
        catch { "could not clear $scope\$v : $($_.Exception.Message)" }
    }
}
Remove-Item Env:APPDOMAIN_MANAGER_ASM, Env:APPDOMAIN_MANAGER_TYPE -ErrorAction SilentlyContinue

$gacRoot = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\SebPatch'
if (Test-Path $gacRoot) {
    if ($admin) { Remove-Item $gacRoot -Recurse -Force; "removed $gacRoot" }
    else { "needs admin to remove $gacRoot" }
} else { "no GAC entry" }

foreach ($f in @((Join-Path $SebDir 'Application\SebPatch.dll'), (Join-Path $SebDir 'Configuration\SebPatch.dll'))) {
    if (Test-Path $f) {
        try { Remove-Item $f -Force; "removed $f" } catch { "could not remove $f" }
    }
}
"done"

