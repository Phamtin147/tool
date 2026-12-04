# 0-diag.ps1 - What is actually restricting the machine right now?
param([string]$SebDir = '')
# --- locate Safe Exam Browser (no hard-coded path) ---
. (Join-Path $PSScriptRoot 'lib\SebEnv.ps1')
if (-not $SebDir) { $SebDir = Get-SebDir }
if (-not $SebDir) { "WARNING: khong tim thay Safe Exam Browser tren may nay" }
elseif (-not (Test-Path $SebDir)) { "WARNING: SEB dir khong ton tai: $SebDir" }
$ErrorActionPreference = 'SilentlyContinue'
. (Join-Path $PSScriptRoot 'lib\SebLab.ps1')
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))

"=== SEB build ==="
$client = Join-Path $SebDir 'Application\SafeExamBrowser.Client.exe'
if (Test-Path $client) {
    $vi = (Get-Item $client).VersionInfo
    "Client : {0}" -f $vi.FileVersion
} else { "Client : not installed at $SebDir" }

"`n=== SEB processes ==="
Get-Process | Where-Object { $_.Name -match '^(SafeExamBrowser|SebWindowsClient|CefSharp)' } |
    Select-Object Name, Id, @{n='Elevated';e={ try { $_.Handle } catch {} } } | Format-Table -AutoSize | Out-String

"`n=== Windows owned by SEB (affinity matters) ==="
$rows = @()
foreach ($h in [SebLab.Api]::TopWindows($true)) {
    $pid_ = [SebLab.Api]::Pid($h)
    $p = Get-Process -Id $pid_ -ErrorAction SilentlyContinue
    if (-not $p -or $p.Name -notmatch 'SafeExam|SebWindows|CefSharp') { continue }
    $aff = 0; [void][SebLab.Api]::GetWindowDisplayAffinity($h, [ref]$aff)
    $r = New-Object SebLab.Api+RECT
    [void][SebLab.Api]::GetWindowRect($h, [ref]$r)
    $rows += [pscustomobject]@{
        pid = $pid_; exe = $p.Name; cls = [SebLab.Api]::Cls($h)
        title = [SebLab.Api]::Text($h); affinity = $aff
        size = "$($r.Right - $r.Left)x$($r.Bottom - $r.Top)"
    }
}
if ($rows) { $rows | Format-Table -AutoSize | Out-String -Width 200 } else { "no SEB window found (client not running)" }

"`n=== injection payload state ==="
$dll = Join-Path $SebDir 'Application\SebPatch.dll'
"payload in app base : {0}" -f (Test-Path $dll)
"APPDOMAIN_MANAGER_ASM  (user) : {0}" -f [Environment]::GetEnvironmentVariable('APPDOMAIN_MANAGER_ASM','User')
"APPDOMAIN_MANAGER_TYPE (user) : {0}" -f [Environment]::GetEnvironmentVariable('APPDOMAIN_MANAGER_TYPE','User')
$log = Join-Path $env:TEMP 'sebshots\payload.log'
"payload log : $log  (exists: {0})" -f (Test-Path $log)
if (Test-Path $log) {
    "--- last 12 lines ---"; Get-Content $log -Tail 12
    "`n=== patch completeness ==="
    try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'tools\verify-payload.ps1') -Log $log | Select-Object -Last 20 } catch { "verify-payload.ps1 loi: $($_.Exception.Message)" }
}

"`n=== capture support on this Windows build ==="
"build {0} - WDA_EXCLUDEFROMCAPTURE supported: {1}" -f [Environment]::OSVersion.Version, ([Environment]::OSVersion.Version.Build -ge 19041)



