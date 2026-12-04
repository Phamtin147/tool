@echo off
chcp 65001 >nul
title Plan A GUI
cd /d "%~dp0"
set PYTHONIOENCODING=utf-8
set PYTHONUTF8=1
set ADB_PATH=C:\ProgramData\chocolatey\lib\adb\tools\platform-tools\adb.exe
echo ============================================================
echo   Plan A GUI - 30GB + Gmail Add On  ->  Google AI Ultra
echo   Trinh duyet se tu mo http://127.0.0.1:8770
echo   Dong cua so nay = tat GUI
echo ============================================================
start "" cmd /c "timeout /t 2 >nul & start http://127.0.0.1:8770"
python "%~dp0plan_a_gui.py"
pause
