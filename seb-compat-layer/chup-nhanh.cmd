@echo off
cd /d "%~dp0"
powershell -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0tools\capture-to-clipboard.ps1"
timeout /t 3 >nul
