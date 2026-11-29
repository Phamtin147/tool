# cap-nhat.ps1 - update the SEB compatibility layer from GitHub and reinstall it.
# Keeps build\ (signing key => stable PublicKeyToken, so GAC path + env var stay valid).
param(
    [string]$Branch = 'main',
    [string]$Repo   = 'Phamtin147/tool',
    [switch]$NoElevate
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot

function Test-Admin {
    (New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)
}

if (-not (Test-Admin)) {
    if ($NoElevate) { throw "needs administrator" }
    "elevating..."
    Start-Process powershell -Verb RunAs -ArgumentList @(
        '-NoProfile','-ExecutionPolicy','Bypass','-File', $PSCommandPath, '-Branch', $Branch, '-Repo', $Repo
    ) | Out-Null
    return
}

function Get-Version { (Get-Content (Join-Path $here 'VERSION') -Raw).Trim() }

$old = try { Get-Version } catch { '?' }
"version hien tai : $old"

# close SEB client/runtime only - the service must stay alive
$busy = Get-Process | Where-Object {
    $_.Name -match '^(SafeExamBrowser|SafeExamBrowser\.Client|CefSharp)' -and
    $_.Name -ne 'SafeExamBrowser.Service'
}
if ($busy) {
    "dong SEB dang chay: " + (($busy.Name | Sort-Object -Unique) -join ', ')
    $busy | ForEach-Object { try { $_.Kill() } catch { } }
    Start-Sleep -Seconds 3
}

# pin the exact commit: GitHub caches the branch archive for a few minutes and would hand back
# the previous build (which is how a stale installer got copied over a fixed one)
$sha = $null
try {
    $sha = (Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/commits/$Branch" -Headers @{ 'User-Agent' = 'seb-compat-layer' } -TimeoutSec 30).sha
} catch { "khong lay duoc commit sha, dung branch archive" }
$url = if ($sha) { "https://github.com/$Repo/archive/$sha.zip" } else { "https://github.com/$Repo/archive/refs/heads/$Branch.zip" }
$zip = Join-Path $env:TEMP ("seb-layer-" + ($(if ($sha) { $sha.Substring(0, 8) } else { $Branch })) + ".zip")
$tmp = Join-Path $env:TEMP ("seb-layer-" + [guid]::NewGuid().ToString('N').Substring(0,8))
"tai ban moi: $url"
if (-not (Test-Path $zip)) {
    Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing -TimeoutSec 120
}
Expand-Archive -Path $zip -DestinationPath $tmp -Force

$root = Get-ChildItem $tmp -Directory | Select-Object -First 1
$src  = Join-Path $root.FullName 'seb-compat-layer'
if (-not (Test-Path $src)) { throw "khong thay seb-compat-layer trong ban tai ve" }

$newVersion = try { (Get-Content (Join-Path $src 'VERSION') -Raw).Trim() } catch { '?' }
"version GitHub   : $newVersion"

$skip = @('build', '.git', 'out')
Get-ChildItem $src -Force | Where-Object { $skip -notcontains $_.Name } | ForEach-Object {
    Copy-Item $_.FullName (Join-Path $here $_.Name) -Recurse -Force
}
"source da cap nhat"

& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here '3-install-payload.ps1')
if ($LASTEXITCODE -ne 0) { throw "buoc cai dat that bai (exit $LASTEXITCODE)" }

$asm = [Environment]::GetEnvironmentVariable('APPDOMAIN_MANAGER_ASM','Machine')
if (-not $asm) { throw "xac minh that bai: thieu APPDOMAIN_MANAGER_ASM (Machine)" }
$ver = ([regex]::Match($asm, 'Version=([0-9.]+)')).Groups[1].Value
$gac = Join-Path $env:WINDIR ("Microsoft.NET\assembly\GAC_MSIL\SebPatch\v4.0_{0}__" -f $ver)
$hit = Get-ChildItem (Split-Path $gac) -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -like ("v4.0_{0}__*" -f $ver) }
if (-not $hit) { throw "xac minh that bai: khong thay GAC entry cho version $ver" }
"da xac minh    : $asm"
""
if (-not $want) { $want = $newVersion }
"xong: $old -> $want"
"kiem tra: Get-Content `"$env:TEMP\sebshots\payload.log`" -Tail 25"



