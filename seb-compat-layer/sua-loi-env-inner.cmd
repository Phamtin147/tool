@echo off
setlocal
echo ================================================================
echo  Go bien APPDOMAIN_MANAGER_ASM / APPDOMAIN_MANAGER_TYPE
echo  (day la nguyen nhan PowerShell khong mo duoc)
echo ================================================================
echo.

reg delete "HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Environment" /v APPDOMAIN_MANAGER_ASM /f
reg delete "HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Environment" /v APPDOMAIN_MANAGER_TYPE /f
reg delete "HKCU\Environment" /v APPDOMAIN_MANAGER_ASM /f
reg delete "HKCU\Environment" /v APPDOMAIN_MANAGER_TYPE /f

echo.
echo --- kiem tra lai (bao "not found" la dung) ---
reg query "HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Environment" /v APPDOMAIN_MANAGER_ASM
reg query "HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Environment" /v APPDOMAIN_MANAGER_TYPE
reg query "HKCU\Environment" /v APPDOMAIN_MANAGER_ASM
reg query "HKCU\Environment" /v APPDOMAIN_MANAGER_TYPE

echo.
echo --- khoi dong lai explorer de moi truong duoc cap nhat ---
taskkill /f /im explorer.exe >nul 2>&1
start "" explorer.exe

echo.
echo XONG. Thu mo PowerShell lai (Win+R -> powershell).
echo Neu van loi: dang xuat / dang nhap lai, hoac khoi dong lai may.
echo.
pause
