@echo off
chcp 65001 >nul
setlocal
title EZVIZ Studio Mod - Go Bo Ve Ban Goc

net session >nul 2>&1
if errorlevel 1 (
    powershell -NoProfile -Command "Start-Process '%~f0' -Verb RunAs"
    exit /b
)

set "EZ_DIR="
if exist "C:\Program Files (x86)\Ezviz Studio\EzvizStudio.exe" set "EZ_DIR=C:\Program Files (x86)\Ezviz Studio"
if not defined EZ_DIR if exist "C:\Program Files\Ezviz Studio\EzvizStudio.exe" set "EZ_DIR=C:\Program Files\Ezviz Studio"
if not defined EZ_DIR (
    for /f "usebackq delims=" %%I in (`powershell -NoProfile -Command "$p = Get-ItemProperty 'HKLM:\Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*','HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -match 'Ezviz Studio' } | Select-Object -First 1 -ExpandProperty InstallLocation; if ($p) { $p.TrimEnd('\') }"`) do set "EZ_DIR=%%I"
)

if not defined EZ_DIR (
    echo Khong tim thay thu muc EZVIZ Studio.
    pause
    exit /b 1
)

taskkill /IM EzvizStudio.exe >nul 2>&1
timeout /t 2 /nobreak >nul
taskkill /F /IM EzvizStudio.exe >nul 2>&1

if exist "%EZ_DIR%\winmm.dll" (
    del /f /q "%EZ_DIR%\winmm.dll"
    echo [OK] Da xoa %EZ_DIR%\winmm.dll
) else (
    echo [INFO] Khong co winmm.dll trong thu muc EZVIZ Studio.
)

if exist "%EZ_DIR%\RemConfig\qss\ABRemConfig.qss.bak" (
    copy /y "%EZ_DIR%\RemConfig\qss\ABRemConfig.qss.bak" "%EZ_DIR%\RemConfig\qss\ABRemConfig.qss" >nul
    echo [OK] Da khoi phuc file ABRemConfig.qss goc.
)

echo.
echo Hoan tat! EZVIZ Studio da tro ve trang thai goc 100%%.
pause
