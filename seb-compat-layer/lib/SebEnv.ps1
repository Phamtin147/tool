# SebEnv.ps1 - locate Safe Exam Browser on any machine (no hard-coded paths).
# Dot-source this from scripts:  . (Join-Path $PSScriptRoot 'lib\SebEnv.ps1')

function Get-SebDir {
    # 1) the service registry key is the most reliable source: <install>\Service\SafeExamBrowser.Service.exe
    $ip = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Services\SafeExamBrowser' -ErrorAction SilentlyContinue).ImagePath
    if ($ip) {
        $exe = $ip.Trim('"')
        $root = Split-Path (Split-Path $exe -Parent) -Parent
        if (Test-Path (Join-Path $root 'Application\SafeExamBrowser.exe')) { return $root }
    }

    # 2) common install roots
    $candidates = @(
        (Join-Path ${env:ProgramFiles} 'SafeExamBrowser'),
        (Join-Path ${env:ProgramFiles(x86)} 'SafeExamBrowser')
    ) | Where-Object { $_ -and $_ -ne '' }
    foreach ($c in $candidates) {
        if (Test-Path (Join-Path $c 'Application\SafeExamBrowser.exe')) { return $c }
    }

    # 3) last resort: search Program Files for the client exe
    foreach ($root in @(${env:ProgramFiles}, ${env:ProgramFiles(x86)})) {
        if (-not $root) { continue }
        $hit = Get-ChildItem $root -Recurse -Filter 'SafeExamBrowser.Client.exe' -ErrorAction SilentlyContinue |
               Select-Object -First 1
        if ($hit) { return (Split-Path (Split-Path $hit.FullName -Parent) -Parent) }
    }
    return $null
}

function Get-SebExe {
    $dir = Get-SebDir
    if (-not $dir) { return $null }
    return (Join-Path $dir 'Application\SafeExamBrowser.exe')
}

function Get-SebVersion {
    $exe = Get-SebExe
    if (-not $exe) { return $null }
    return (Get-Item $exe).VersionInfo.FileVersion
}

function Get-ClrVersion {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (Test-Path $csc) { return '4.0.30319 (ok)' }
    return $null
}
