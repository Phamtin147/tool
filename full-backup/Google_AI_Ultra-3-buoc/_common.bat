@echo off
rem ============================================================
rem  Common environment init. Called by the other bats.
rem  ASCII only on purpose: cmd.exe can corrupt UTF-8 lines while
rem  reading a .bat under code page 65001, so all Chinese text
rem  lives in the python launcher instead.
rem ============================================================
chcp 65001 >nul
cd /d "%~dp0"

set "PYTHONUTF8=1"
set "PYTHONIOENCODING=utf-8"

rem ---- 1. reuse adb path recorded by 01 ----
if exist "%~dp0_env.local.bat" call "%~dp0_env.local.bat"

rem ---- 2. find python ----
set "PYEXE="
if exist "%~dp0.venv\Scripts\python.exe" set "PYEXE=%~dp0.venv\Scripts\python.exe"
if not defined PYEXE for /f "delims=" %%I in ('where python.exe 2^>nul') do if not defined PYEXE set "PYEXE=%%I"
if defined PYEXE "%PYEXE%" -c "import sys" >nul 2>&1 || set "PYEXE="
if not defined PYEXE if exist "E:\anaconda\python.exe" set "PYEXE=E:\anaconda\python.exe"
if not defined PYEXE if exist "E:\Python\python.exe" set "PYEXE=E:\Python\python.exe"
if not defined PYEXE if exist "%ProgramData%\anaconda3\python.exe" set "PYEXE=%ProgramData%\anaconda3\python.exe"
if not defined PYEXE if exist "%LOCALAPPDATA%\Programs\Python\Python313\python.exe" set "PYEXE=%LOCALAPPDATA%\Programs\Python\Python313\python.exe"
if not defined PYEXE if exist "%LOCALAPPDATA%\Programs\Python\Python312\python.exe" set "PYEXE=%LOCALAPPDATA%\Programs\Python\Python312\python.exe"
if not defined PYEXE if exist "%LOCALAPPDATA%\Programs\Python\Python311\python.exe" set "PYEXE=%LOCALAPPDATA%\Programs\Python\Python311\python.exe"
if not defined PYEXE if exist "C:\Python313\python.exe" set "PYEXE=C:\Python313\python.exe"
if not defined PYEXE if exist "C:\Python312\python.exe" set "PYEXE=C:\Python312\python.exe"

if not defined PYEXE (
  echo.
  echo   [X] python.exe not found. Run 01 first - it can install Python via winget.
  echo       Manual fix: install Python 3.12/3.13 and tick "Add python.exe to PATH".
  echo.
  exit /b 1
)

rem ---- 3. find adb ----
set "ADB="
if defined ADB_PATH if exist "%ADB_PATH%" set "ADB=%ADB_PATH%"
if not defined ADB for /f "delims=" %%I in ('where adb.exe 2^>nul') do if not defined ADB set "ADB=%%I"
if not defined ADB if exist "%LOCALAPPDATA%\Android\Sdk\platform-tools\adb.exe" set "ADB=%LOCALAPPDATA%\Android\Sdk\platform-tools\adb.exe"
if not defined ADB if exist "E:\MuMu\MuMuPlayer\nx_main\adb.exe" set "ADB=E:\MuMu\MuMuPlayer\nx_main\adb.exe"
if not defined ADB if exist "E:\MuMu\MuMuPlayer\nx_device\12.0\shell\adb.exe" set "ADB=E:\MuMu\MuMuPlayer\nx_device\12.0\shell\adb.exe"
if not defined ADB if exist "C:\Program Files\Netease\MuMuPlayer-12.0\shell\adb.exe" set "ADB=C:\Program Files\Netease\MuMuPlayer-12.0\shell\adb.exe"
if not defined ADB if exist "C:\Program Files\Netease\MuMu\nx_main\adb.exe" set "ADB=C:\Program Files\Netease\MuMu\nx_main\adb.exe"
if not defined ADB if exist "C:\Program Files (x86)\Netease\MuMuPlayer-12.0\shell\adb.exe" set "ADB=C:\Program Files (x86)\Netease\MuMuPlayer-12.0\shell\adb.exe"

if defined ADB (
  set "ADB_PATH=%ADB%"
  for %%D in ("%ADB%") do set "PATH=%%~dpD;%PATH%"
  "%ADB%" start-server >nul 2>&1
) else (
  echo   [!] adb.exe not found. Device steps will fail - run 01 first.
)

rem ---- 4. state dir ----
if not exist "multiline-ultra-report" mkdir "multiline-ultra-report" >nul 2>&1

echo   Python : %PYEXE%
if defined ADB (echo   adb    : %ADB%) else (echo   adb    : NOT FOUND)
echo   ------------------------------------------------------------
exit /b 0
