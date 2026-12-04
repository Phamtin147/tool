# run-smoke.ps1 - build the payload and prove the patch engine works against the SEB assemblies
# that are actually installed on this machine, without touching the GAC or the machine environment.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-smoke.ps1
#
# It builds SebPatch.dll, drops it next to a host exe whose process name starts with
# "SafeExamBrowser", points APPDOMAIN_MANAGER_* at it for THIS process tree only, then reads the
# first bytes of every patched method.
param(
    [string]$SebDir = 'C:\Program Files\SafeExamBrowser\Application'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$build = Join-Path $root 'build'
$run = Join-Path $PSScriptRoot 'run'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }
if (-not (Test-Path (Join-Path $SebDir 'SafeExamBrowser.Monitoring.dll'))) { throw "SEB not installed at $SebDir" }
New-Item -ItemType Directory -Force -Path $build, $run | Out-Null

$snk = Join-Path $build 'SebPatch.snk'
if (-not (Test-Path $snk)) {
    $cp = New-Object System.Security.Cryptography.CspParameters 1
    $cp.KeyNumber = 2
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider(1024, $cp)
    [IO.File]::WriteAllBytes($snk, $rsa.ExportCspBlob($true))
}

"building payload..."
$verFile = Join-Path $build 'Version.g.cs'
@'
[assembly: System.Reflection.AssemblyVersion("1.2.0.77")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.77")]
'@ | Set-Content -Encoding UTF8 $verFile
$dll = Join-Path $run 'SebPatch.dll'
Remove-Item $dll -ErrorAction SilentlyContinue
& $csc /nologo /target:library /keyfile:"$snk" /out:"$dll" /reference:System.dll /reference:System.Drawing.dll `
    (Join-Path $root 'inject\Payload.cs') (Join-Path $root 'inject\EnvBridge.cs') (Join-Path $root 'inject\ProcHook.cs') $verFile
if ($LASTEXITCODE -ne 0) { throw "build failed" }

"building host..."
& $csc /nologo /target:exe /out:"$run\SafeExamBrowserLoadTest.exe" (Join-Path $PSScriptRoot 'TestHost.cs')
if ($LASTEXITCODE -ne 0) { throw "host build failed" }

$an = [Reflection.AssemblyName]::GetAssemblyName($dll)
$tok = ($an.GetPublicKeyToken() | ForEach-Object { $_.ToString('x2') }) -join ''
$env:APPDOMAIN_MANAGER_ASM = "$($an.Name), Version=$($an.Version), Culture=neutral, PublicKeyToken=$tok"
$env:APPDOMAIN_MANAGER_TYPE = 'SebPatch.DomainManager'
$env:SEBPATCH_DIR = Join-Path $run 'logs'
Remove-Item (Join-Path $run 'logs\payload.log') -ErrorAction SilentlyContinue

"running smoke test (host process name = SafeExamBrowserLoadTest)..."
& "$run\SafeExamBrowserLoadTest.exe" $SebDir
$code = $LASTEXITCODE
""
"payload.log:"
Get-Content (Join-Path $run 'logs\payload.log') -ErrorAction SilentlyContinue
""
if ($code -ne 0) { "SMOKE TEST FAILED (exit $code)" } else { "SMOKE TEST PASSED" }
exit $code
