@echo off
setlocal
title Plan A - 06 strip-base
fltmc >nul 2>&1
if not errorlevel 1 goto :elevated
echo   Requesting administrator privileges - please click "Yes" on the UAC prompt...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%~f0' -Verb RunAs" >nul 2>&1
exit /b

:elevated
call "%~dp0_common.bat"
if errorlevel 1 goto :fail

"%PYEXE%" "%~dp0plan_a_launcher.py" --stage strip-base
set "RC=%ERRORLEVEL%"
echo.
pause
exit /b %RC%

:fail
echo.
echo   [X] Environment init failed. Run 01 first.
echo.
pause
exit /b 1