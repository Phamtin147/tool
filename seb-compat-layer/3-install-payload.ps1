# 3-install-payload.ps1 - install the payload through the GAC + global environment variables.
#
# Why this changed:
#   * Putting SebPatch.dll next to SafeExamBrowser.Client.exe made SEB log
#     "Application/Runtime integrity is compromised" (it notices the foreign file).
#   * Environment variables set only in a shell never reach the processes that the SYSTEM
#     service starts, so the Runtime process still saw "remote session".
#   => signed assembly in the GAC (resolvable by every .NET process) + Machine/User variables.
#      The payload has a guard: it only acts when ProcessName starts with "SafeExamBrowser".
param(
    [string]$SebDir = '',
    [switch]$NoElevate
)
$ErrorActionPreference = 'Stop'
# --- locate Safe Exam Browser (no hard-coded path) ---
. (Join-Path $PSScriptRoot 'lib\SebEnv.ps1')
if (-not $SebDir) { $SebDir = Assert-SebInstalled } else { if (-not (Test-Path $SebDir)) { throw "SEB dir khong ton tai: $SebDir" } }
"SEB       : $SebDir"
"SEB build : " + ((Get-Item (Join-Path $SebDir 'Application\SafeExamBrowser.exe')).VersionInfo.FileVersion)
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    if ($NoElevate) { throw "needs administrator" }
    "elevating..."
    Start-Process powershell -Verb RunAs -ArgumentList @(
        '-NoProfile','-ExecutionPolicy','Bypass','-File', $PSCommandPath, '-SebDir', "`"$SebDir`""
    )
    return
}

$build = Join-Path $PSScriptRoot 'build'
$snk   = Join-Path $build 'SebPatch.snk'
$dll   = Join-Path $build 'SebPatch.dll'
$src   = @((Join-Path $PSScriptRoot 'inject\Payload.cs'), (Join-Path $PSScriptRoot 'inject\EnvBridge.cs'), (Join-Path $PSScriptRoot 'inject\ProcHook.cs'))
$csc   = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path $build | Out-Null

# 1. remove old copies from the install folder (they trip the integrity monitor)
foreach ($f in @((Join-Path $SebDir 'Application\SebPatch.dll'), (Join-Path $SebDir 'Configuration\SebPatch.dll'))) {
    if (Test-Path $f) { Remove-Item $f -Force -ErrorAction SilentlyContinue; "removed $f" }
}

# 2. strong name key (snk == CAPI PRIVATEKEYBLOB, KeyNumber 2 == signature key)
if (-not (Test-Path $snk)) {
    $cp = New-Object System.Security.Cryptography.CspParameters 1
    $cp.KeyNumber = 2
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider(1024, $cp)
    [IO.File]::WriteAllBytes($snk, $rsa.ExportCspBlob($true))
    "created key $snk"
}

# 3. signed build
"building signed payload..."
# assembly version must be unique per build, otherwise the GAC file is locked by a running process
$base = Get-Date '2026-01-01'
$buildDay = [int]((Get-Date) - $base).TotalDays
$rev   = [int]((Get-Date).TimeOfDay.TotalMinutes)
$gacRoot = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\SebPatch'
# the folder name carries the public key token, so match by prefix
$existing = @(Get-ChildItem $gacRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object { $_.Name })
while ($existing | Where-Object { $_ -like ("v4.0_1.1.{0}.{1}__*" -f $buildDay, $rev) }) { $rev++ }
$verFile = Join-Path $build 'Version.g.cs'
@"
[assembly: System.Reflection.AssemblyVersion("1.1.$buildDay.$rev")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.$buildDay.$rev")]
"@ | Set-Content -Encoding UTF8 $verFile

Remove-Item $dll -Force -ErrorAction SilentlyContinue
& $csc /nologo /target:library /keyfile:"$snk" /out:"$dll" /reference:System.dll /reference:System.Drawing.dll $src $verFile 2>&1 |
    Where-Object { $_ -notmatch 'warning CS0105' } | ForEach-Object { "  $_" }
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $dll)) { throw "build failed (csc exit $LASTEXITCODE)" }

$an  = [Reflection.AssemblyName]::GetAssemblyName($dll)
$tok = ($an.GetPublicKeyToken() | ForEach-Object { $_.ToString('x2') }) -join ''
$ver = $an.Version.ToString()
"assembly : $($an.Name), Version=$ver, PublicKeyToken=$tok"

# 4. install into the GAC (.NET 4 GAC is a plain folder tree, no gacutil needed)
$gacDir = Join-Path $env:WINDIR ("Microsoft.NET\assembly\GAC_MSIL\{0}\v4.0_{1}__{2}" -f $an.Name, $ver, $tok)
New-Item -ItemType Directory -Force -Path $gacDir | Out-Null
# only the client/runtime lock the assembly, the service must stay alive
$busy = Get-Process | Where-Object { $_.Name -match '^(SafeExamBrowser|SafeExamBrowser\.Client|CefSharp)' -and $_.Name -ne 'SafeExamBrowser.Service' }
if ($busy) {
    "closing SEB processes holding the assembly: " + ($busy.Name -join ', ')
    $busy | ForEach-Object { try { $_.Kill() } catch { } }
    Start-Sleep -Seconds 3
}
try { Copy-Item $dll (Join-Path $gacDir 'SebPatch.dll') -Force }
catch { throw "GAC copy failed: $($_.Exception.Message)" }
# remove previous versions so only the current one stays
Get-ChildItem $gacRoot -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -ne $gacDir } | ForEach-Object { Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }
"gac      : $gacDir"

$asmName  = "$($an.Name), Version=$ver, Culture=neutral, PublicKeyToken=$tok"
$typeName = 'SebPatch.DomainManager'
[Environment]::SetEnvironmentVariable('APPDOMAIN_MANAGER_ASM',  $asmName,  'Machine')
[Environment]::SetEnvironmentVariable('APPDOMAIN_MANAGER_TYPE', $typeName, 'Machine')
[Environment]::SetEnvironmentVariable('APPDOMAIN_MANAGER_ASM',  $asmName,  'User')
[Environment]::SetEnvironmentVariable('APPDOMAIN_MANAGER_TYPE', $typeName, 'User')
"env      : $asmName"

# 4b. the service has been running since boot with an old environment block
$svc = Get-Service -Name 'SafeExamBrowser' -ErrorAction SilentlyContinue
if ($svc) {
    try { Restart-Service -Name 'SafeExamBrowser' -Force -ErrorAction Stop; "service restarted" }
    catch { "could not restart service: $($_.Exception.Message)" }
}

# 5. self test: any .NET app must still start (the guard keeps the payload silent)
"verifying that ordinary .NET apps still start..."
$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = 'powershell.exe'
$psi.Arguments = '-NoProfile -Command exit 0'
$psi.UseShellExecute = $false
$psi.EnvironmentVariables['APPDOMAIN_MANAGER_ASM']  = $asmName
$psi.EnvironmentVariables['APPDOMAIN_MANAGER_TYPE'] = $typeName
$p = [System.Diagnostics.Process]::Start($psi)
$p.WaitForExit(20000) | Out-Null
$code = $p.ExitCode
"cold-start test exit code: $code"

if ($code -ne 0) {
    "ROLLBACK: a plain .NET app cannot start with this configuration"
    foreach ($scope in 'Machine','User') {
        [Environment]::SetEnvironmentVariable('APPDOMAIN_MANAGER_ASM',  $null, $scope)
        [Environment]::SetEnvironmentVariable('APPDOMAIN_MANAGER_TYPE', $null, $scope)
    }
    Remove-Item $gacDir -Recurse -Force -ErrorAction SilentlyContinue
    throw "rolled back, nothing changed"
}

""
"CÃ€I XONG."
"  1) mo de:  .\mo-seb.cmd"
"  2) kiem:   Get-Content `"$env:TEMP\sebshots\payload.log`" -Tail 20"
"     can thay 'start pid=...' cua tien trinh SafeExamBrowser + 3 dong patch"
"  3) go:     .\4-uninstall-payload.ps1"








