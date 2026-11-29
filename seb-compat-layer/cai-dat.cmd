@echo off
setlocal
cd /d "%~dp0"
echo === Cai payload vao SEB (can quyen admin) ===
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp03-install-payload.ps1"
echo.
echo === Xong. Kiem tra log o tren. ===
pause
