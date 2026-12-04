@echo off
rem Her WebP decoder, webpdecoder.dll: libwebp 1.6.0's decoder alone (BSD-3, Google; COPYING, PATENTS and AUTHORS beside
rem it in native\webp), built with our MSVC, static runtime, /Brepro for the same bytes each build. For AI Horde's pictures.
setlocal
set "VCVARS=C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat"
if not exist "%VCVARS%" set "VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
call "%VCVARS%" >nul 2>&1
where cl >nul 2>&1 || exit /b 1
set "ROOT=%~dp0.."
set "WEBP=%ROOT%\native\webp"
set "OBJ=%ROOT%\out\webp"
if not exist "%OBJ%" mkdir "%OBJ%"
pushd "%WEBP%"
cl /nologo /O2 /MT /W3 /Brepro /DWEBP_DLL /DWEBP_USE_THREAD /DWIN32 /D_CRT_SECURE_NO_WARNINGS /DWIN32_LEAN_AND_MEAN /I. /Isrc /Fo"%OBJ%\\" src\dec\*.c src\dsp\*.c src\utils\*.c /LD /link /Brepro /OUT:"%WEBP%\webpdecoder.dll" /IMPLIB:"%OBJ%\webpdecoder.lib" || (popd & exit /b 1)
popd
