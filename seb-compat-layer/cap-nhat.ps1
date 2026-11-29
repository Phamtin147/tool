# cap-nhat.ps1 - update the SEB compatibility layer from GitHub and reinstall it.
# Keeps: build\ (signing key so the PublicKeyToken stays stable), logs, user data.
param(
    [string]$Branch = 'main',
    [string]$Repo = 'Phamtin147/tool'
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot

function Get-Version { (Get-Content (Join-Path $here 'VERSION') -Raw).Trim() }

$old = try { Get-Version } catch { '?' }
"version hien tai : $old"

$zip = Join-Path $env:TEMP ("seb-layer-" + $Branch + ".zip")
$tmp = Join-Path $env:TEMP ("seb-layer-" + [guid]::NewGuid().ToString('N').Substring(0,8))
"tai ban moi tu https://github.com/$Repo ($Branch) ..."
Invoke-WebRequest -Uri "https://github.com/$Repo/archive/refs/heads/$Branch.zip" -OutFile $zip -UseBasicParsing -TimeoutSec 120
Expand-Archive -Path $zip -DestinationPath $tmp -Force

$newRoot = Get-ChildItem $tmp -Directory | Select-Object -First 1
$newSrc  = Join-Path $newRoot.FullName 'seb-compat-layer'
if (-not (Test-Path $newSrc)) { throw "khong thay seb-compat-layer trong ban tai ve" }

$newVersion = try { (Get-Content (Join-Path $newSrc 'VERSION') -Raw).Trim() } catch { '?' }
"version tren GitHub: $newVersion"

if ($newVersion -eq $old) {
    "da moi nhat ($old) - van cai lai de dong bo"
}

# copy source over, but never touch build\ or logs
$exclude = @('build', '.git', 'out')
Get-ChildItem $newSrc -Force | Where-Object { $exclude -notcontains $_.Name } | ForEach-Object {
    Copy-Item $_.FullName (Join-Path $here $_.Name) -Recurse -Force
}
"source da cap nhat"

# rebuild + reinstall (self-elevating, has its own rollback)
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here '3-install-payload.ps1')
if ($LASTEXITCODE -ne 0) { throw "buoc cai dat that bai - giu nguyen ban dang chay" }

$final = try { Get-Version } catch { '?' }
""
"xong: $old -> $final"
"kiem tra: Get-Content `"$env:TEMP\sebshots\payload.log`" -Tail 25"
