@echo off
rem Her starter, DesktopNeon.exe: native C++, static runtime, /Brepro for the same bytes each build, and CFG.
rem No /GL or /LTCG. Details moved to external AV file.
rem Not /CETCOMPAT: .NET Framework faults under a shadow stack. Built into out\starter when its source changes.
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
cl /nologo /O1 /MT /W4 /EHsc /DUNICODE /D_UNICODE /Brepro /guard:cf /Fo"%OUT%\\" starter.cpp /link /Brepro /SUBSYSTEM:WINDOWS /MANIFEST:NO /guard:cf /OUT:"%OUT%\DesktopNeon.exe" "%OUT%\starter.res" user32.lib ole32.lib || exit /b 1
popd
