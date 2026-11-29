@echo off
rem Dung khi man hinh den / mat taskbar sau khi SEB thoat khong sach:
rem SEB kill explorer.exe va khong khoi phuc lai.
tasklist /fi "imagename eq explorer.exe" | find /i "explorer.exe" >nul
if errorlevel 1 (
  echo explorer.exe khong chay - dang khoi dong lai...
  start "" explorer.exe
) else (
  echo explorer.exe dang chay roi.
)
timeout /t 2 >nul
