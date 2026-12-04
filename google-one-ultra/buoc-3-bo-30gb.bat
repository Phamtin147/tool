@echo off
chcp 65001 >nul
title Google One Plan A - strip-base
cd /d "%~dp0"
set PYTHONIOENCODING=utf-8
set PYTHONUTF8=1
set ADB_PATH=C:\ProgramData\chocolatey\lib\adb\tools\platform-tools\adb.exe
python multiline_ultra.py --stage strip-base --state multiline-ultra-report\acc1.json
echo.
echo Sau khi bam "Dang ky" tren emulator thi quay lai day va nhap y
pause
