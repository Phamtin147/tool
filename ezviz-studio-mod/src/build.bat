@echo off
setlocal
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars32.bat"
if errorlevel 1 exit /b 1
cd /d "%~dp0"
python generate_winmm_proxy.py
if errorlevel 1 exit /b 1
cl /nologo /O2 /MT /EHsc /LD ezviz_enhancer.cpp /link /DEF:winmm.def /OUT:winmm.dll user32.lib kernel32.lib
if errorlevel 1 exit /b 1
echo BUILD SUCCESS: %~dp0winmm.dll
