# launch-seb.ps1 - start SafeExamBrowser with the payload registered machine-wide.
# The variables are copied from the User/Machine scope into THIS process so the child inherits
# them even when explorer.exe still carries an environment block from before the install.
param(
    [string]$SebDir = '',
    [string]$Config,
    [int]$TimeoutSec = 40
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
if (-not $asm) {
    $asm  = [Environment]::GetEnvironmentVariable('APPDOMAIN_MANAGER_ASM',  'User')
    $type = [Environment]::GetEnvironmentVariable('APPDOMAIN_MANAGER_TYPE', 'User')
}
if (-not $asm -or -not $type) {
    "WARNING: payload chua cai (thieu APPDOMAIN_MANAGER_*). Chay .\3-install-payload.ps1"
} else {
    $env:APPDOMAIN_MANAGER_ASM  = $asm
    $env:APPDOMAIN_MANAGER_TYPE = $type
    "payload: $asm"
}

# a stale session in the service makes the Runtime die with
# "service is mandatory but no connection could be established" - catch it before the exam
$svc = Get-Service -Name 'SafeExamBrowser' -ErrorAction SilentlyContinue
if ($svc -and $svc.Status -ne 'Running') {
    "service is $($svc.Status) - restarting it first..."
    try { Start-Service SafeExamBrowser -ErrorAction Stop } catch { "  could not start: $($_.Exception.Message)" }
    Start-Sleep -Seconds 2
}

"starting: $exe $Config"
if ($Config) { Start-Process $exe -ArgumentList "`"$Config`"" }
else         { Start-Process $exe }

# wait for the client instead of sleeping a fixed 12 s: the shell can only be rebuilt once SEB
# has actually killed explorer, and a slow machine otherwise ends up with no taskbar at all
$clientUp = $false
for ($i = 0; $i -lt $TimeoutSec; $i++) {
    Start-Sleep -Seconds 1
    if (Get-Process -Name 'SafeExamBrowser.Client' -ErrorAction SilentlyContinue) { $clientUp = $true; break }
}
if (-not $clientUp) {
    "CANH BAO: SafeExamBrowser.Client chua len sau $TimeoutSec s."
    "  - xem log runtime: $env:LOCALAPPDATA\SafeExamBrowser\Logs\*_Runtime.log"
    "  - neu log bao 'no connection could be established' -> .\sua-service.cmd roi mo lai MOT lan"
} else {
    "client up"
}

Start-Sleep -Seconds 2
try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'tools\bat-taskbar.ps1') } catch { }

"verify: Get-Content `"$env:TEMP\sebshots\payload.log`" -Tail 25"
