@echo off
setlocal
echo === Dong tien trinh SEB dang chay (neu con) ===
taskkill /f /im SafeExamBrowser.Client.exe >nul 2>&1
taskkill /f /im SafeExamBrowser.exe >nul 2>&1
taskkill /f /im SafeExamBrowser.Browser.exe >nul 2>&1
taskkill /f /im CefSharp.BrowserSubprocess.exe >nul 2>&1
timeout /t 2 >nul

echo === Khoi dong lai service SafeExamBrowser ===
net stop SafeExamBrowser
net start SafeExamBrowser
echo.
echo Xong. Gio mo de bang mo-seb.cmd (chi mo MOT lan).
pause
