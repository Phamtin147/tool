@echo off
rem Khoi dong lai service SEB de xoa trang thai session cu (service dang giu session cua lan chay truoc).
rem Dung khi mo SEB ma khong thay gi / bao "service is mandatory but no connection could be established".
cd /d "%~dp0"
cscript //nologo "%~dp0sua-service.vbs"
