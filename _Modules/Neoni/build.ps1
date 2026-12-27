[CmdletBinding()]
param([switch]$InstallTest, [switch]$Verify)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$work = Join-Path $root 'appBuildOutput\NeoniNative'
$artifacts = Join-Path $work 'build'
$folder = Join-Path $work 'Neoni'
$files = @('Neoni.Scene.dll','NeoniHouse.exe','NeoniHouse.dll','NeoniHouse.deps.json','NeoniHouse.runtimeconfig.json')
function Move-RetiredNeoniLauncher([string]$Package) {
    # Keep the old launcher with its matching Scene API. Leave all saved days alone.
    $legacy = @('NeoniTown.exe','NeoniTown.deps.json','NeoniTown.runtimeconfig.json','NeoniTown.dll')
    $present = @($legacy | Where-Object { Test-Path -LiteralPath (Join-Path $Package $_) -PathType Leaf })
    if (!$present.Count) { return }
    if (Get-Process -Name 'NeoniTown' -ErrorAction SilentlyContinue) { throw 'Close the retired Neoni Town before updating.' }
    $archive = Join-Path $work ('_retired\Town-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $archive | Out-Null
    $scene = Join-Path $Package 'Neoni.Scene.dll'
    if (Test-Path -LiteralPath $scene -PathType Leaf) { Copy-Item -LiteralPath $scene -Destination $archive }
    foreach ($name in $present) {
        Move-Item -LiteralPath (Join-Path $Package $name) -Destination $archive
    }
    Write-Output "Archived the old Town launcher in $archive"
}
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$project = Join-Path $PSScriptRoot 'House\NeoniHouse.csproj'
& dotnet build $project --configuration Release --artifacts-path $artifacts -p:NuGetAudit=false -v:q
if ($LASTEXITCODE) { throw 'NeoniHouse build failed.' }
$bin = Join-Path $artifacts 'bin\NeoniHouse\release'
Move-RetiredNeoniLauncher $folder
foreach ($file in $files) {
    Copy-Item -LiteralPath (Join-Path $bin $file) -Destination $folder -Force
}
if (Select-String -LiteralPath (Join-Path $folder 'NeoniHouse.deps.json') -Pattern 'BlockPlacer' -Quiet) {
    throw 'NeoniHouse depends on a game binary.'
}
if ($Verify) {
    & python -I (Join-Path $PSScriptRoot 'verify.py') $folder
    if ($LASTEXITCODE) { throw 'Neoni verification failed.' }
}
if ($InstallTest) {
    $target = Join-Path $root 'appTest\Neoni'
    if (Get-Process -Name 'NeoniHouse' -ErrorAction SilentlyContinue) {
        throw 'Close Neoni House before updating.'
    }
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    Move-RetiredNeoniLauncher $target
    foreach ($file in $files) {
        $from = Join-Path $folder $file
        $to = Join-Path $target $file
        Copy-Item -LiteralPath $from -Destination $to -Force
        if ((Get-FileHash -LiteralPath $to).Hash -ne (Get-FileHash -LiteralPath $from).Hash) {
            throw "Unexpected installed file $file"
        }
    }
    Write-Output "Verified $target"
}
Write-Output $folder
