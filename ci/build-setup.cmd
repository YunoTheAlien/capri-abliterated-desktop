@echo off
rem DesktopNeon-Setup.exe, the native installer that fetches her starter and DesktopNeonCore.dll from her latest release and runs
rem her own installer from them: native C++, static runtime, /Brepro. Built into out\setup only when its source changes.
setlocal
set "VCVARS=C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat"
if not exist "%VCVARS%" set "VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
rem Visual Studio's own setup can report a missing helper and still set the compiler up, so the compiler is what is checked.
call "%VCVARS%" >nul 2>&1
where cl >nul 2>&1 || exit /b 1
set "ROOT=%~dp0.."
set "OUT=%ROOT%\out\setup"
if not exist "%OUT%" mkdir "%OUT%"
pushd "%ROOT%\native\setup"
rc /nologo /fo "%OUT%\setup.res" setup.rc || exit /b 1
cl /nologo /O1 /MT /W4 /EHsc /DUNICODE /D_UNICODE /Brepro /Fo"%OUT%\\" setup.cpp /link /Brepro /SUBSYSTEM:WINDOWS /MANIFEST:NO /OUT:"%OUT%\DesktopNeon-Setup.exe" "%OUT%\setup.res" user32.lib winhttp.lib bcrypt.lib || exit /b 1
popd
