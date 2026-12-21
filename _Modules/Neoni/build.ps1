[CmdletBinding()]
param([switch]$InstallTest, [switch]$Verify)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$work = Join-Path $root 'appBuildOutput\NeoniNative'
$artifacts = Join-Path $work 'build'
$folder = Join-Path $work 'Neoni'
$files = @('Neoni.Scene.dll')
New-Item -ItemType Directory -Path $folder -Force | Out-Null
foreach ($name in 'Town','House') {
    $app = "Neoni$name"
    $project = Join-Path $PSScriptRoot "$name\$app.csproj"
    & dotnet build $project --configuration Release --artifacts-path $artifacts -p:NuGetAudit=false -v:q
    if ($LASTEXITCODE) { throw "$app build failed." }
    $bin = Join-Path $artifacts "bin\$app\release"
    $scene = Join-Path $bin 'Neoni.Scene.dll'
    if ($name -eq 'Town') { Copy-Item -LiteralPath $scene -Destination $folder -Force }
    elseif ((Get-FileHash -LiteralPath $scene).Hash -ne (Get-FileHash -LiteralPath (Join-Path $folder 'Neoni.Scene.dll')).Hash) {
        throw 'Scene changed during build. Build both again.'
    }
    foreach ($ext in '.exe','.dll','.deps.json','.runtimeconfig.json') {
        $file = "$app$ext"
        Copy-Item -LiteralPath (Join-Path $bin $file) -Destination $folder -Force
        $files += $file
    }
    if (Select-String -LiteralPath (Join-Path $folder "$app.deps.json") -Pattern 'BlockPlacer' -Quiet) {
        throw "$app depends on a game binary."
    }
}
if ($Verify) {
    & python -I (Join-Path $PSScriptRoot 'verify.py') $folder
    if ($LASTEXITCODE) { throw 'Neoni verification failed.' }
}
if ($InstallTest) {
    $target = Join-Path $root 'appTest\Neoni'
    if (Get-Process -Name 'NeoniTown','NeoniHouse' -ErrorAction SilentlyContinue) {
        throw 'Close Neoni Town and House before updating.'
    }
    New-Item -ItemType Directory -Path $target -Force | Out-Null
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
