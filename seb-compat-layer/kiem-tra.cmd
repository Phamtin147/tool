@echo off
rem Kiem tra payload da nap du chua (chay sau khi da mo de).
rem Dung duoc ca khi PowerShell dang bi ExecutionPolicy chan, vi lenh duoi day truyen Bypass.
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\verify-payload.ps1" %*
echo.
pause
