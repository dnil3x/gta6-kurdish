@echo off
set "VSW=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq delims=" %%i in (`"%VSW%" -latest -products * -property installationPath`) do set "VS=%%i"
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
cd /d "%~dp0"
cl /nologo /O2 /MT /EHsc /W3 /utf-8 /LD rpf_sigoff.cpp /Fe:000-rpf-sigoff.asi /link /DLL || exit /b 1
cl /nologo /O2 /MT /EHsc /utf-8 test_sigoff.cpp || exit /b 1
copy /y 000-rpf-sigoff.asi 000-rpf-sigoff.dll >nul
del *.obj *.exp *.lib 2>nul
