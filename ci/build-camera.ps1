param([string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $root 'out\camera' }
$out = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $out -Force | Out-Null
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere)) { Write-Warning 'DesktopNeon Camera skipped: no Visual Studio C++ tools.'; return $false }
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ([string]::IsNullOrWhiteSpace($vs)) { Write-Warning 'DesktopNeon Camera skipped: no Visual Studio C++ tools.'; return $false }
# vcvarsall.bat looks for vswhere.exe on PATH, and a shell started from a script may not have its folder there.
if (($env:PATH -split ';') -notcontains (Split-Path $vswhere)) { $env:PATH = (Split-Path $vswhere) + ';' + $env:PATH }
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvarsall.bat'
$src = Join-Path $root 'native\softcam'
$cpp = @(Get-ChildItem -LiteralPath (Join-Path $src 'baseclasses') -Filter *.cpp) + @(Get-ChildItem -LiteralPath (Join-Path $src 'softcamcore') -Filter *.cpp) + @(Get-ChildItem -LiteralPath (Join-Path $src 'softcam') -Filter *.cpp)
$files = ($cpp | ForEach-Object { '"' + $_.FullName + '"' }) -join ' '
foreach ($arch in @(@{ Name = 'x64'; File = 'DesktopNeonCamera64.dll' }, @{ Name = 'x86'; File = 'DesktopNeonCamera32.dll' }))
{
    $work = Join-Path $out ('obj-' + $arch.Name)
    New-Item -ItemType Directory -Path $work -Force | Out-Null
    $dll = Join-Path $out $arch.File
    # MSVC names anonymous namespaces from the source's full path, so the folder is mapped away or another one builds other bytes.
    $flags = '/nologo /c /Brepro /experimental:deterministic /pathmap:"' + $root + '"=. /O2 /MT /EHsc /std:c++17 /W3 /DWIN32 /DNDEBUG /D_CRT_SECURE_NO_WARNINGS /DUNICODE /D_UNICODE'
    $include = '/I"' + $src + '" /I"' + (Join-Path $src 'baseclasses') + '" /I"' + (Join-Path $src 'softcamcore') + '"'
    $link = 'link /nologo /Brepro /DLL /OUT:"' + $dll + '" /DEF:"' + (Join-Path $src 'softcam\softcam.def') + '" "' + $work + '\*.obj" strmiids.lib winmm.lib kernel32.lib user32.lib gdi32.lib advapi32.lib ole32.lib oleaut32.lib uuid.lib'
    $script = Join-Path $work 'build.cmd'
    Set-Content -LiteralPath $script -Encoding ASCII -Value @(
        '@echo off',
        ('call "' + $vcvars + '" ' + $arch.Name + ' >nul || exit /b 1'),
        ('cd /d "' + $work + '" || exit /b 1'),
        ('cl ' + $flags + ' ' + $include + ' ' + $files + ' || exit /b 1'),
        ($link + ' || exit /b 1'))
    & cmd.exe /c ('"' + $script + '"') | Out-Host
    # The camera is optional: a failed build leaves her without it rather than stopping her own build.
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $dll)) { Write-Warning ('DesktopNeon Camera ' + $arch.Name + ' build failed; she is built without it.'); return $false }
}
return $true
