@echo off
setlocal
cd /d "%~dp0"

rem Con tien trinh SEB cu dang chay -> service se tu choi ket noi ("Received connection request
rem without authentication token"). Phai dong han no (hoac chay sua-service.cmd) truoc.
tasklist /fi "imagename eq SafeExamBrowser.exe" 2>nul | find /i "SafeExamBrowser.exe" >nul
if not errorlevel 1 (
  echo.
  echo [X] SafeExamBrowser.exe dang chay san.
  echo     Hay thoat SEB dung cach, hoac chay sua-service.cmd de don sach roi mo lai.
  echo.
  pause
  exit /b 1
)

if "%~1"=="" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0launch-seb.ps1"
) else (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0launch-seb.ps1" -Config "%~1"
)

echo.
echo Da gui lenh mo SEB. Trong 5 giay phai thay cua so SEB hien ra.
echo Kiem tra payload: type "%TEMP%\sebshots\payload.log"
pause
