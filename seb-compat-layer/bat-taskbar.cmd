@echo off
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\bat-taskbar.ps1"
timeout /t 4 >nul
