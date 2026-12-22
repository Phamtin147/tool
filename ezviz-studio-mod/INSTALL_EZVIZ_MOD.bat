@echo off
chcp 65001 >nul
setlocal EnableDelayedExpansion
title EZVIZ Studio V2.5.1 Mod - Cai Dat Tu Dong

:: Auto-elevate to Administrator (required for Program Files)
net session >nul 2>&1
if errorlevel 1 (
    powershell -NoProfile -Command "Start-Process '%~f0' -Verb RunAs"
    exit /b
)

set "ROOT=%~dp0"
set "EZ_DIR="

:: Locate existing Ezviz Studio installation
if exist "C:\Program Files (x86)\Ezviz Studio\EzvizStudio.exe" set "EZ_DIR=C:\Program Files (x86)\Ezviz Studio"
if not defined EZ_DIR if exist "C:\Program Files\Ezviz Studio\EzvizStudio.exe" set "EZ_DIR=C:\Program Files\Ezviz Studio"

:: Also query Registry Uninstall keys if installed in a custom path
if not defined EZ_DIR (
    for /f "usebackq delims=" %%I in (`powershell -NoProfile -Command "$p = Get-ItemProperty 'HKLM:\Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*','HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -match 'Ezviz Studio' } | Select-Object -First 1 -ExpandProperty InstallLocation; if ($p) { $p.TrimEnd('\') }"`) do set "EZ_DIR=%%I"
)

:: Install official EZVIZ Studio V2.5.1 first if not installed yet
if not defined EZ_DIR (
    echo [1/3] Chua thay EZVIZ Studio tren may. Dang chay bo cai goc V2.5.1...
    echo       Hay hoan tat trinh cai dat EZVIZ Studio ^(bo tick Launch neu hien^), sau do script se tu dong cai ban mod.
    if not exist "%ROOT%setup\EzvizStudio_Setup_V2.5.1_Win.exe" (
        echo [LOI] Khong tim thay file cai dat: %ROOT%setup\EzvizStudio_Setup_V2.5.1_Win.exe
        pause
        exit /b 1
    )
    "%ROOT%setup\EzvizStudio_Setup_V2.5.1_Win.exe"
    if exist "C:\Program Files (x86)\Ezviz Studio\EzvizStudio.exe" set "EZ_DIR=C:\Program Files (x86)\Ezviz Studio"
    if not defined EZ_DIR if exist "C:\Program Files\Ezviz Studio\EzvizStudio.exe" set "EZ_DIR=C:\Program Files\Ezviz Studio"
    if not defined EZ_DIR (
        for /f "usebackq delims=" %%I in (`powershell -NoProfile -Command "$p = Get-ItemProperty 'HKLM:\Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*','HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -match 'Ezviz Studio' } | Select-Object -First 1 -ExpandProperty InstallLocation; if ($p) { $p.TrimEnd('\') }"`) do set "EZ_DIR=%%I"
    )
)

if not defined EZ_DIR (
    echo [LOI] Khong tim thay thu muc cai dat EZVIZ Studio. Hay cai dat EZVIZ Studio truoc roi chay lai file nay.
    pause
    exit /b 1
)

echo [2/3] Tim thay EZVIZ Studio tai: %EZ_DIR%
echo       Dang dong EZVIZ Studio neu dang chay...
taskkill /IM EzvizStudio.exe >nul 2>&1
timeout /t 2 /nobreak >nul
taskkill /F /IM EzvizStudio.exe >nul 2>&1

echo [3/3] Dang cai dat module mod (winmm.dll + ABRemConfig.qss)...
copy /y "%ROOT%mod\winmm.dll" "%EZ_DIR%\winmm.dll" >nul
if errorlevel 1 (
    echo [LOI] Khong the ghi %EZ_DIR%\winmm.dll. Hay kiem tra EZVIZ Studio da tat han chua.
    pause
    exit /b 1
)

if exist "%EZ_DIR%\RemConfig\qss\ABRemConfig.qss" (
    if not exist "%EZ_DIR%\RemConfig\qss\ABRemConfig.qss.bak" (
        copy /y "%EZ_DIR%\RemConfig\qss\ABRemConfig.qss" "%EZ_DIR%\RemConfig\qss\ABRemConfig.qss.bak" >nul
    )
    copy /y "%ROOT%mod\ABRemConfig.qss" "%EZ_DIR%\RemConfig\qss\ABRemConfig.qss" >nul
)

echo.
echo ====================================================================
echo  CAI DAT THANH CONG EZVIZ STUDIO MOD!
echo  - Mo khoa keo gian & Maximize cac cua so modal (Remote Config, Download...)
echo  - Tu dong sua loi mat tieng AAC-LC (ch02) ngay khi tai xong video
echo  - Tu dong doi ten & cap nhat thoi gian file theo dung gio quay thuc te
echo  - Thu muc cai dat: %EZ_DIR%
echo  - Muon go ve ban goc: chay UNINSTALL_MOD.bat
echo ====================================================================
echo.
pause
