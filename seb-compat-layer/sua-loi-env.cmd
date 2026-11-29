@echo off
rem Khoi phuc PowerShell: go 2 bien APPDOMAIN_MANAGER_* da lam moi ung dung .NET chet luc khoi dong.
rem File nay chi goi VBScript de xin quyen admin, KHONG dung PowerShell (PowerShell dang hong).
cd /d "%~dp0"
cscript //nologo "%~dp0sua-loi-env.vbs"
