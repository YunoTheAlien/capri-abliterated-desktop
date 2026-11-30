@echo off
rem Her starter, Capri.exe: native C++, static runtime, /Brepro so the same source gives the same bytes. Built into
rem out\starter only when its source changes; her own code is CapriCore.dll beside it.
setlocal
set "VCVARS=C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat"
if not exist "%VCVARS%" set "VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
rem Visual Studio's own setup can report a missing helper and still set the compiler up, so the compiler is what is checked.
call "%VCVARS%" >nul 2>&1
where cl >nul 2>&1 || exit /b 1
set "ROOT=%~dp0.."
set "OUT=%ROOT%\out\starter"
if not exist "%OUT%" mkdir "%OUT%"
pushd "%ROOT%\native\starter"
rc /nologo /fo "%OUT%\starter.res" starter.rc || exit /b 1
cl /nologo /O1 /MT /W4 /EHsc /DUNICODE /D_UNICODE /Brepro /Fo"%OUT%\\" starter.cpp /link /Brepro /SUBSYSTEM:WINDOWS /MANIFEST:NO /OUT:"%OUT%\Capri.exe" "%OUT%\starter.res" user32.lib ole32.lib || exit /b 1
popd
