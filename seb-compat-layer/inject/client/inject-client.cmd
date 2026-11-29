@echo off
rem Copy the bridge + managed payload next to SafeExamBrowser.Client.exe and inject the bridge
rem into the running client. Needs admin.
setlocal
cd /d "%~dp0"
set APPDIR=C:\Program Files\SafeExamBrowser\Application

echo [1/3] copying files...
copy /y "%~dp0bridge.dll"   "%APPDIR%\" >nul
copy /y "%~dp0SebPatch.dll" "%APPDIR%\" >nul
if not exist "%APPDIR%\bridge.dll" ( echo COPY FAILED & pause & exit /b 1 )

echo [2/3] waiting for SafeExamBrowser.Client.exe ...
set N=0
:wait
tasklist /fi "imagename eq SafeExamBrowser.Client.exe" | find /i "SafeExamBrowser.Client.exe" >nul
if errorlevel 1 (
  set /a N+=1
  if %N% GEQ 120 ( echo client not running & pause & exit /b 1 )
  timeout /t 1 >nul
  goto wait
)
echo     client is up

echo [3/3] injecting ...
"%~dp0Inject.exe" SafeExamBrowser.Client "%~dp0bridge.dll"
echo.
echo --- inject.log ---
type "%~dp0..\..\inject\client\inject.log" 2>nul
type "%APPDIR%\inject.log" 2>nul
echo.
echo --- payload.log (tail) ---
powershell -NoProfile -Command "Get-Content \"$env:TEMP\sebshots\payload.log\" -Tail 12" 2>nul
pause
