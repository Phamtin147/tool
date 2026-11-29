# launch-seb.ps1 - start SafeExamBrowser with the payload registered machine-wide.
# The variables are copied from the Machine scope into THIS process so the child inherits them
# even when explorer.exe still carries an environment block from before the install.
param(
    [string]$SebDir = '',
    [string]$Config
)
$ErrorActionPreference = 'Stop'
# --- locate Safe Exam Browser (no hard-coded path) ---
. (Join-Path $PSScriptRoot 'lib\SebEnv.ps1')
if (-not $SebDir) { $SebDir = Get-SebDir }
if (-not $SebDir) { throw "Khong tim thay Safe Exam Browser tren may nay (da thu registry service + Program Files)." }
if (-not (Test-Path $SebDir)) { throw "SEB dir khong ton tai: $SebDir" }
$exe = Join-Path $SebDir 'Application\SafeExamBrowser.exe'
if (-not (Test-Path $exe)) { throw "not found: $exe" }

$asm  = [Environment]::GetEnvironmentVariable('APPDOMAIN_MANAGER_ASM',  'Machine')
$type = [Environment]::GetEnvironmentVariable('APPDOMAIN_MANAGER_TYPE', 'Machine')
if (-not $asm -or -not $type) {
    "WARNING: payload chua cai (thieu APPDOMAIN_MANAGER_* trong HKLM). Chay .\3-install-payload.ps1"
} else {
    $env:APPDOMAIN_MANAGER_ASM  = $asm
    $env:APPDOMAIN_MANAGER_TYPE = $type
    "payload: $asm"
}

if ($Config) { Start-Process $exe -ArgumentList "`"$Config`"" }
else         { Start-Process $exe }

# SEB kills the shell on start: bring the taskbar back so Win / Ctrl+Esc / taskbar work again.
Start-Sleep -Seconds 12
try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'tools\bat-taskbar.ps1') } catch { }

"started $exe"
"verify: Get-Content `"$env:TEMP\sebshots\payload.log`" -Tail 20"


