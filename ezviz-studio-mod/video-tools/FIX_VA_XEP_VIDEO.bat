@echo off
chcp 65001 >nul
title EZVIZ Video - Fix Mat Tieng & Xep Theo Gio Quay
python -X utf8 "%~dp0ezviz_fix_and_sort.py" %*
echo.
echo === HOAN TAT ===
pause
