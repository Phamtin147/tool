@echo off
cd /d "%~dp0"
start "seb-proxy" /min Proxy.exe --port=8877
timeout /t 2 >nul
echo Proxy listening on 127.0.0.1:8877
echo Log   : %~dp0proxy.log
echo Stop  : taskkill /f /im Proxy.exe
pause
