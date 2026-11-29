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

function Assert-SebInstalled {
    $dir = Get-SebDir
    if (-not $dir) {
        throw @"
Chua cai Safe Exam Browser tren may nay.

Thu tu dung:
  1) cai SEB goc truoc (goi cai cua truong, vd CaiDatSEB_3.10.2.exe) - can admin
  2) kiem tra: Get-Service SafeExamBrowser   va   Test-Path "${env:ProgramFiles}\SafeExamBrowser\Application\SafeExamBrowser.exe"
  3) roi moi chay lai: .\cai-dat.cmd
Neu SEB nam o duong dan khac: .\3-install-payload.ps1 -SebDir "D:\...\SafeExamBrowser"
"@
    }
    $svc = Get-Service -Name 'SafeExamBrowser' -ErrorAction SilentlyContinue
    if (-not $svc) {
        "CANH BAO: khong thay service 'SafeExamBrowser'. Lop nay can service nay de xac dinh duong dan va khoi dong lai."
    }
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path $csc)) {
        throw "Thieu .NET Framework 4.x (khong thay $csc). Bat Windows feature '.NET Framework 4.8' roi thu lai."
    }
    if ([Environment]::OSVersion.Version.Build -lt 19041) {
        "CANH BAO: Windows build $([Environment]::OSVersion.Version.Build) < 19041 - WDA_EXCLUDEFROMCAPTURE khong ho tro, chuc nang chup man hinh se khac."
    }
    return $dir
}
