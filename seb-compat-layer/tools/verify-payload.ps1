# verify-payload.ps1 - assert that the payload really reached every SEB process and that every
# patch fired. Run it right after the exam window is open (or from 0-diag.ps1).
param(
    [string]$Log = (Join-Path $env:TEMP 'sebshots\payload.log'),
    [int]$MinStarts = 2
)
$ErrorActionPreference = 'Continue'
if (-not (Test-Path $Log)) {
    "FAIL: khong co $Log - payload chua chay (kiem tra APPDOMAIN_MANAGER_* + GAC)"
    exit 1
}
$lines = Get-Content $Log
$starts = @($lines | Where-Object { $_ -match ' start pid=' })
$required = @(
    'envbridge: re-exported APPDOMAIN_MANAGER_ASM',
    'patch: IsRemoteSession -> false',
    'patch: IsVirtualMachine -> false',
    'patch: KeyboardHookCallback -> false',
    'patch: MouseHookCallback -> false',
    'patch: ApplicationMonitor.MonitorProcesses -> nop',
    'patch: ApplicationMonitor.TryTerminate -> false',
    'patch: ApplicationMonitor.TryHide -> false',
    'patch: ApplicationMonitor.IsAllowed -> true',
    'patch: Clipboard.Timer_Elapsed -> nop',
    'patch: WindowGuard.Register -> nop',
    'patch: WindowGuard.Guard -> nop',
    'patch: WindowGuard.Triage -> nop',
    'patch: display predicates'
)
$fails = 0
"payload log : $Log"
"lines       : $($lines.Count)"
"start pid   : $($starts.Count)  (can >= ${MinStarts}: Runtime + Client)"
if ($starts.Count -lt $MinStarts) {
    $fails++
    "  FAIL: thieu 'start pid=' -> payload khong toi tien trinh con."
    "        xem lai EnvBridge ('envbridge: re-exported') hoac bat prochook: setx /M SEBPATCH_PROCHOOK 1"
}
foreach ($r in $required) {
    if ($lines | Where-Object { $_ -like "*$r*" }) { "PASS $r" }
    else { "FAIL $r"; $fails++ }
}
""
if ($fails -eq 0) { "RESULT: OK - payload day du, khong thieu patch nao"; exit 0 }
"RESULT: $fails loi - xem cac dong FAIL o tren"
exit 1
