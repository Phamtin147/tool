@echo off
cd /d "%~dp0"
set PROFILE=%TEMP%\sebchrome
set BRAVE=C:\Program Files\BraveSoftware\Brave-Browser\Application\brave.exe
if not exist "%BRAVE%" set BRAVE=C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe
start "" "%BRAVE%" --user-data-dir="%PROFILE%" --proxy-server="http://127.0.0.1:8877" --ignore-certificate-errors --no-first-run --no-default-browser-check %*
