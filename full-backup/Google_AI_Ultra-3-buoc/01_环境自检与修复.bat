@echo off
setlocal
title Plan A - 01 env check and repair
fltmc >nul 2>&1
if not errorlevel 1 goto :elevated
echo   Requesting administrator privileges - please click "Yes" on the UAC prompt...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%~f0' -Verb RunAs" >nul 2>&1
exit /b

:elevated
call "%~dp0_common.bat"
if not errorlevel 1 goto :have_python

echo   [*] python.exe not found. Trying winget to install Python 3.12 ...
where winget >nul 2>&1
if errorlevel 1 goto :no_python
winget install --id Python.Python.3.12 -e --silent --accept-source-agreements --accept-package-agreements
echo.
echo   [i] After the install finishes, close this window and double-click 01 again.
pause
exit /b 1

:no_python
echo   [X] winget is not available, so Python cannot be installed automatically.
echo       Install Python 3.12 or 3.13 from python.org, tick "Add python.exe to PATH",
echo       then run 01 again.
echo.
pause
exit /b 1

:have_python
"%PYEXE%" "%~dp0plan_a_launcher.py" --stage envcheck
set "RC=%ERRORLEVEL%"
echo.
pause
exit /b %RC%