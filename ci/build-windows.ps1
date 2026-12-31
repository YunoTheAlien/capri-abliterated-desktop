param([string]$OutputDirectory, [switch]$SmokeTest, [int]$SmokeSeconds = 60, [switch]$Store, [switch]$Checks, [switch]$Split, [switch]$Carry, [switch]$GameTrial, [ValidateSet('A1','A2','A3')][string]$AgentSlot)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
# The project folder: her tree's parent, or the one above when her tree is _Modules\_Mainframe.
$projectTop = Split-Path -Parent $root
if ((Split-Path -Leaf $projectTop) -eq '_Modules') { $projectTop = Split-Path -Parent $projectTop }
# Private agent builds share the main checkout's fixed output paths, including from linked worktrees.
if ($AgentSlot) {
    if ($OutputDirectory -or $SmokeTest -or $Store -or $Split -or $Carry -or $GameTrial) {
        throw 'AgentSlot is for local builds only. Use it alone or with -Checks.'
    }
    $slot = & python -I (Join-Path $projectTop 'checkout\agent-slot.py') $AgentSlot
    if ($LASTEXITCODE -ne 0 -or !$slot) { throw 'Cannot locate agent workspace.' }
    $OutputDirectory = Join-Path $slot $(if ($Checks) { 'checks' } else { 'production' })
}
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
# Which compiler, and why it matters beyond speed.
#
# Windows' own csc (C# 5) has no /deterministic and stamps a time and a GUID, so the same source gave a different
# exe each build; the stamps are fixed after compiling so a build can be checked against its source.
#
# Roslyn, from Visual Studio or the dotnet SDK, takes /deterministic and gives byte-identical output. It is
# asked for C# 5 so the language is exactly what the old compiler allowed and nothing new creeps in, and
# /pathmap keeps this machine's folder names out of the binary.
#
# When no Roslyn is here the build still works on the old compiler and says plainly that the exe will not be
# reproducible, because a quietly unreproducible build is worse than a loud one.
$deterministic = $true
$candidates = @(
    'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\Roslyn\csc.exe',
    (Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe'),
    (Join-Path ${env:ProgramFiles} 'Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'MSBuild\14.0\Bin\csc.exe')
)
$compiler = $null
foreach ($guess in $candidates) { if ($guess -and (Test-Path -LiteralPath $guess)) { $compiler = $guess; break } }
if (-not $compiler) {
    $compiler = Join-Path $framework 'csc.exe'
    $deterministic = $false
    Write-Warning 'No Roslyn compiler found, so this build is not reproducible: the same source will give a different exe every time. Install the Visual Studio build tools to get a stable hash.'
}
$wpf = Join-Path $framework 'WPF'
$winmd = Get-ChildItem -LiteralPath (Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\UnionMetadata') -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^\d+(\.\d+)+$' } | Sort-Object { [version]$_.Name } -Descending | ForEach-Object { Join-Path $_.FullName 'Windows.winmd' } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not (Test-Path -LiteralPath $compiler)) { throw 'csc.exe not found. Capri needs the .NET Framework 4.8 that comes with Windows 10 and 11.' }
if (-not $winmd) { throw 'Windows.winmd not found. Install the Windows 10 or 11 SDK.' }
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $root 'out\windows' }
$out = [IO.Path]::GetFullPath($OutputDirectory)
if ($GameTrial) {
    $trials = [IO.Path]::GetFullPath((Join-Path $projectTop '_smoke')) + '\'
    if (!$Checks -or $SmokeTest -or $Store -or $Carry -or $Split -or !$out.StartsWith($trials,[StringComparison]::OrdinalIgnoreCase)) {
        throw 'GameTrial requires -Checks and a separate output directory under _smoke.'
    }
}
New-Item -ItemType Directory -Path $out -Force | Out-Null
$app = Join-Path $out 'DesktopNeon.exe'
$setup = Join-Path $out 'DesktopNeon-Setup.exe'
$icon = Join-Path $root 'assets\chip.ico'
$shared = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output', '/warn:4', ('/win32manifest:' + (Join-Path $root 'app\app.manifest')), ('/win32icon:' + $icon), '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll')
# Her checks are in the test build only (-Checks); the build that ships carries none of them. A smoke run after the
# build needs them, so -SmokeTest makes the test build.
if ($SmokeTest) { $Checks = $true }
if ($Checks) { $shared += '/define:CHECKS' }
$references = @('/reference:System.Runtime.Serialization.dll', '/reference:System.IO.Compression.dll', '/reference:System.IO.Compression.FileSystem.dll', '/reference:System.Security.dll', '/reference:System.Management.dll', ('/reference:' + (Join-Path $wpf 'UIAutomationClient.dll')), ('/reference:' + (Join-Path $wpf 'UIAutomationTypes.dll')), ('/reference:' + (Join-Path $wpf 'WindowsBase.dll')), ('/reference:' + (Join-Path $wpf 'PresentationCore.dll')), ('/reference:' + (Join-Path $wpf 'System.Speech.dll')), ('/reference:' + $winmd), ('/reference:' + (Join-Path $framework 'System.Runtime.dll')), ('/reference:' + (Join-Path $framework 'System.Runtime.WindowsRuntime.dll')), ('/reference:' + (Join-Path $framework 'System.Runtime.InteropServices.WindowsRuntime.dll')))
# The private game trial also compiles the shared choices source.
# Each module's own source: _Modules inside her tree in the public copy, else beside it.
$modules = @((Join-Path $root '_Modules'), (Join-Path $projectTop '_Modules')) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1 | ForEach-Object { (Resolve-Path -LiteralPath $_).Path }
if (-not $modules) { $modules = Join-Path $root '_Modules' }
if ($GameTrial) {
    # The private CLI never starts the shell or uses the bundled artwork and installer.
    $shared += '/define:GAME_TRIAL'
    $resources = @()
} else {
$resources = @(
    ('/resource:' + $icon + ',Neon.Chip.ico'),
    ('/resource:' + (Join-Path $root 'assets\chip.png') + ',Neon.Chip.png'),
    ('/resource:' + (Join-Path $root 'assets\fonts\ShareTechMono-Regular.ttf') + ',Neon.Font.Mono.ttf')
)
$resources += ('/resource:' + (Join-Path $root 'assets\fonts\CapriMainframe-Bold.ttf') + ',Neon.Font.Title.ttf')
$resources += ('/resource:' + (Join-Path $root 'assets\cursor.png') + ',Neon.Cursor.png')
$resources += ('/resource:' + (Join-Path $root 'assets\words\common-words.txt') + ',Neon.CommonWords.txt')
$resources += ('/resource:' + (Join-Path $root 'assets\mod-fixes.json') + ',Neon.ModFixes.json')
$resources += ('/resource:' + (Join-Path $root 'assets\game-controls.json') + ',Neon.GameControls.json')
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\tool-icons') -Filter '*.png' | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.ToolIcon.' + $_.Name }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\armour') -Filter '*.png' | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Armour.' + $_.Name }
# Her own art's anchors for wearables, once they are made.
$ownAnchors = Join-Path $root 'assets\anchors.json'
if (Test-Path -LiteralPath $ownAnchors) { $resources += ('/resource:' + $ownAnchors + ',Neon.Anchors.json') }
# The newer personalities' lines, a library read only for the one she is (Personalities.Library).
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\lines') -Filter '*.md' | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Lines.' + $_.Name }
# The shipped Skills nodes, read-only in the exe (SkillsScreen.Shipped).
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\skills') -Filter '*.node.json' | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.SkillsNodes.' + $_.Name }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\blueprints') -Filter '*.graph.json' | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Blueprints.' + $_.Name }
# The Blueprinting conformance cases ride in the test build only, for SmokeSkills to run through the core.
$graphTests = Join-Path $projectTop '_Modules\_Shared\graph-tests'
if ($Checks -and (Test-Path -LiteralPath $graphTests)) { $resources += Get-ChildItem -LiteralPath $graphTests -Filter '*.json' | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.GraphTests.' + $_.Name } }
# The defaults lock's list rides in the test build only, for SmokeDefaultsLock to hold a new install's settings to.
# DragonStory and its page zipped as the mods directory serves them, in the test build only, for SmokeDragonStory.
$dragon = Join-Path $modules 'DragonStory\src\dragon-story.neon-code'
if ($Checks -and (Test-Path -LiteralPath $dragon)) {
    $dragonZip = if ($AgentSlot) { Join-Path $out 'dragon-story-web.zip' } else { Join-Path ([IO.Path]::GetTempPath()) ('capri-dragon-story-web-' + [Guid]::NewGuid().ToString('N') + '.zip') }
    & python -I (Join-Path $root 'ci\pack-web.py') (Join-Path $modules 'DragonStory\src\dragon-story-web') $dragonZip | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not build dragon-story-web.zip.' }
    $resources += ('/resource:' + $dragon + ',Neon.CheckMod.dragon-story.neon-code')
    if (Test-Path -LiteralPath $dragonZip) { $resources += ('/resource:' + $dragonZip + ',Neon.CheckMod.dragon-story-web.zip') }
}
# MapMaker and its page zipped as the mods directory serves them, in the test build only, for SmokeMapMaker.
$mapMod = Join-Path $modules 'MapMaker\src\mapmaker.neon-code'
if ($Checks -and (Test-Path -LiteralPath $mapMod)) {
    $mapZip = if ($AgentSlot) { Join-Path $out 'mapmaker-web.zip' } else { Join-Path ([IO.Path]::GetTempPath()) ('capri-mapmaker-web-' + [Guid]::NewGuid().ToString('N') + '.zip') }
    & python -I (Join-Path $root 'ci\pack-web.py') (Join-Path $modules 'MapMaker\src\mapmaker-web') $mapZip | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not build mapmaker-web.zip.' }
    if (Test-Path -LiteralPath $mapZip) { $resources += @(('/resource:' + $mapMod + ',Neon.CheckMod.mapmaker.neon-code'), ('/resource:' + $mapZip + ',Neon.CheckMod.mapmaker-web.zip')) }
}
$defaultsList = Join-Path $root 'ci\defaults.txt'
if ($Checks -and (Test-Path -LiteralPath $defaultsList)) { $resources += ('/resource:' + $defaultsList + ',Neon.Defaults.txt') }
# DesktopNeon Camera, her own camera device (Lachu), built with Visual Studio's C++ tools when they are here.
# Built once into out\camera and again only when its sources change, so most builds skip the C++ step.
$camera = Join-Path $root 'out\camera'
$cameraDlls = @('64', '32') | ForEach-Object { Join-Path $camera ('DesktopNeonCamera' + $_ + '.dll') }
$cameraNewest = (Get-ChildItem -LiteralPath (Join-Path $root 'native\softcam') -Recurse -File | Measure-Object -Property LastWriteTimeUtc -Maximum).Maximum
$cameraFresh = -not ($cameraDlls | Where-Object { -not (Test-Path -LiteralPath $_) -or (Get-Item -LiteralPath $_).LastWriteTimeUtc -lt $cameraNewest })
if ($cameraFresh -or (& (Join-Path $PSScriptRoot 'build-camera.ps1') -OutputDirectory $camera)) { foreach ($bits in @('64', '32')) { $resources += ('/resource:' + (Join-Path $camera ('DesktopNeonCamera' + $bits + '.dll')) + ',Capri.Camera' + $bits + '.dll') } }
# The brain hub's page, laid in its own folder when its window opens.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\brainhub') -File | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.BrainHub.' + $_.Name }
# House and the first door travel with every Windows build. Other starters can come from the store.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'mods\door-intro') -Filter 'door-intro.neon-code'  | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Mod.' + $_.Name }
# Checks and local full deployments carry the other starters too.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'mods') -File | Where-Object { $_.Name -eq 'neoni.neon-code' -or (($Checks -or $Carry) -and $_.Name -in @('screensaver.neon-code','tamagotchi.neon-code')) }  | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Mod.' + $_.Name }
# Legacy Names, the translating mod, laid before her mods are read.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'mods') -File | Where-Object { $_.Name -eq 'legacy-names.neon-mod' } | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Legacy.' + $_.Name }
# And both doors' sounds and pop-up pictures, which live in the same folder as the doors and are laid into its own
# folder the first time the door is stocked.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'mods\door-intro') -File | Where-Object { $_.Extension -ne '.neon-code' }  | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.DoorArt.' + $_.Name }
# Startup Intros and Grammar to be checked against, in the test build only; the public build reads our signed list for them.
if ($Checks -or $Carry) { $resources += Get-ChildItem -LiteralPath (Join-Path $root 'mods') -File | Where-Object { $_.Name -eq 'startup-intros.capri-code' -or $_.Name -eq 'grammar.neon-code' }  | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Checked.' + $_.Name } }
# Neoni's pictures (her dishes), carried for offline first run and still packaged for the store.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'mods\neoni-art') -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -notmatch 'REJECTED|^FixTail_|^dive-|^ui-craft-dive\.' } | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.NeoniArt.' + $_.Name }
# Her food pictures from the block placer's item sheets (ci/pack-neoni-items.py), with her pictures zipped beside them in
# out\neoni-items\neoni-art.zip for the mods directory; carried like her other pictures.
$neoniItems = Join-Path $root 'out\neoni-items'
if (Test-Path -LiteralPath (Join-Path $modules 'BlockPlacer\item-packs\neoni-provisioning.json')) {
    & python -I (Join-Path $root 'ci\pack-neoni-items.py') (Join-Path $modules 'BlockPlacer') (Join-Path $root 'mods\neoni-art') (Join-Path $root 'mods\neoni.neon-code') $neoniItems | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Neoni food pictures did not pack.' }
    $resources += Get-Content -LiteralPath (Join-Path $neoniItems 'house-items.txt') | ForEach-Object { Get-Item -LiteralPath (Join-Path $neoniItems ('items/' + $_)) } | ForEach-Object { '/resource:' + $_.FullName + ',Neon.NeoniArt.' + $_.Name }
} else { throw 'House starter needs its item manifest.' }
# Spout2's SpoutLibrary (BSD 2-Clause), for Transparent through OBS's Spout2 plugin; laid in her folder when used.
$spout = Join-Path $root 'native\spout\SpoutLibrary.dll'
if (Test-Path -LiteralPath $spout) { $resources += ('/resource:' + $spout + ',Neon.Spout.SpoutLibrary.dll') }
# libwebp 1.6.0's decoder (BSD-3, Google), built by ci/build-webp.cmd, for AI Horde's pictures; laid in her folder when used.
$webp = Join-Path $root 'native\webp\webpdecoder.dll'
if (Test-Path -LiteralPath $webp) { $resources += ('/resource:' + $webp + ',Neon.Webp.webpdecoder.dll') }
# Skills she carries with her tools, read from inside her, never laid into her mods folder or the Mods list.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'mods') -File | Where-Object { $_.Name -eq 'planner-planning.capri-skill' -or $_.Name -eq 'drawing-practice.capri-skill' -or $_.Name -eq '3d-modelling.capri-skill' -or $_.Name -eq 'news-articles.capri-skill' } | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Skill.' + $_.Name }
# The modding guide, laid into her mods folder for Make a mod.
$resources += ('/resource:' + (Join-Path $root 'mods\MODDING.md') + ',Neon.Modding.md')
# Mod templates, laid as loose files into her mods\templates, never read as mods.
$templates = Join-Path $root 'mods\templates'
$resources += Get-ChildItem -LiteralPath $templates -File -Recurse | Sort-Object FullName | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Template.' + $_.FullName.Substring($templates.Length + 1).Replace('\', '/') }
# Mainframe updates carry only the starter artwork and manifest. lore.md and
# personality.md belong to separately installed model packs. Keep both out
# of builds and direct checks. Check only the archive's entry names.
$herPack = @((Join-Path $projectTop '_Modules\model-packs\Capri'), (Join-Path $projectTop 'model-packs\Capri')) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $herPack) { $herPack = Join-Path $projectTop '_Modules\model-packs\Capri' }
if (Test-Path -LiteralPath (Split-Path -Parent $herPack)) {
    $packFiles = @('skin.json', 'house_her.png')
    foreach ($need in $packFiles) {
        if (-not (Test-Path -LiteralPath (Join-Path $herPack $need))) { throw "Her pack has no $need in model-packs\Capri." }
    }
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $herZip = Join-Path $out 'starter.neon-skin'
    $archive = [IO.Compression.ZipArchive]::new([IO.File]::Create($herZip), [IO.Compression.ZipArchiveMode]::Create)
    foreach ($need in $packFiles) {
        $entry = $archive.CreateEntry($need, [IO.Compression.CompressionLevel]::Optimal)
        $entry.LastWriteTime = New-Object DateTimeOffset 2026, 1, 1, 0, 0, 0, ([TimeSpan]::Zero)
        $bytes = [IO.File]::ReadAllBytes((Join-Path $herPack $need))
        $into = $entry.Open(); $into.Write($bytes, 0, $bytes.Length); $into.Dispose()
    }
    $archive.Dispose()
    $starterZip = [IO.Compression.ZipFile]::OpenRead($herZip)
    try {
        if (($starterZip.Entries.FullName -join '|') -cne 'skin.json|house_her.png') { throw 'Unexpected file in starter artwork.' }
    } finally { $starterZip.Dispose() }
    $resources += ('/resource:' + $herZip + ',Neon.Skin.starter.neon-skin')
}
# Pool text from app\pools, gzipped like her stories and read at start by PoolText.cs. A *.local.txt is on this
# machine only, as the *.local.cs files are: the export leaves it out, so no public build carries one.
$poolFolder = Join-Path $root 'app\pools'
if (Test-Path -LiteralPath $poolFolder) {
    foreach ($poolFile in (Get-ChildItem -LiteralPath $poolFolder -Filter '*.txt' -File | Sort-Object Name)) {
        $poolGz = Join-Path $out ('pool-' + $poolFile.Name + '.gz')
        $poolPlain = [IO.File]::ReadAllBytes($poolFile.FullName)
        $poolPacked = [IO.File]::Create($poolGz)
        $poolZip = New-Object IO.Compression.GZipStream($poolPacked, [IO.Compression.CompressionLevel]::Optimal)
        $poolZip.Write($poolPlain, 0, $poolPlain.Length); $poolZip.Dispose(); $poolPacked.Dispose()
        $resources += ('/resource:' + $poolGz + ',Neon.Pool.' + $poolFile.Name + '.gz')
    }
}
# The topics and hobbies list she writes into topics.md.
$resources += ('/resource:' + (Join-Path $root 'assets\topics.md') + ',Neon.Topics.md')
# Her menus and labels in other languages, plain files of English and translation, built in as the defaults.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'languages') -Filter 'gui-*.txt' -File -ErrorAction SilentlyContinue  | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Gui.' + $_.Name.Substring(4) }
# And her prank sounds, laid beside her in sounds\pranks.
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\pranks') -File  | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.PrankSound.' + $_.Name }
# The Store copy carries no driver: policy 10.1.5 leaves non-Microsoft drivers out of what an app may bring in.
if (-not $Store) { $resources += ('/resource:' + (Join-Path $root 'assets\vbcable\VBCABLE_Driver_Pack45.zip') + ',Neon.VBCABLE.zip') }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\sprites') -Filter *.png  | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Sprite.' + $_.Name }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\emotes') -Filter *.zip  | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Emote.' + $_.Name }
$resources += Get-ChildItem -LiteralPath (Join-Path $root 'assets\voice') -Filter *.wav  | Sort-Object Name | ForEach-Object { '/resource:' + $_.FullName + ',Neon.Voice.' + $_.Name }
# The Planner's editor, StoryBoard (planner\, under its own licence), and WebView2's SDK (lib\webview2\,
# Microsoft's licence beside it), carried inside her and laid in her Planner folder.
$webview = Join-Path $root 'lib\webview2'
$webviewCore = Join-Path $webview 'Microsoft.Web.WebView2.Core.dll'
$webviewForms = Join-Path $webview 'Microsoft.Web.WebView2.WinForms.dll'
if ((Test-Path -LiteralPath $webviewCore) -and (Test-Path -LiteralPath $webviewForms)) {
    $shared += '/define:WEBVIEW2'
    $references += @(('/reference:' + $webviewCore), ('/reference:' + $webviewForms))
    $resources += @(('/resource:' + $webviewCore + ',Capri.WebView2.Core.dll'), ('/resource:' + $webviewForms + ',Capri.WebView2.WinForms.dll'))
    foreach ($bits in @('x64', 'x86')) {
        $loader = Join-Path $webview ('win-' + $bits + '\WebView2Loader.dll')
        if (Test-Path -LiteralPath $loader) { $resources += ('/resource:' + $loader + ',Capri.WebView2.Loader.' + $bits + '.dll') }
    }
}
# Her eyes' detector, NanoDet-Plus 416 re-exported at opset 9 for the Windows ML in Windows (lib\nanodet\, its
# Apache-2.0 licence and notice beside it), carried inside her and loaded from memory.
$resources += ('/resource:' + (Join-Path $root 'lib\nanodet\nanodet-plus-m-1.5x_416-op9.onnx') + ',Neon.Eyes.NanoDet416.onnx')
# The planner's parts from their modules: the shared frame, the Project planner, StoryBoard's, the animation editor.
$plannerParts = @('_Shared', 'ProjectPlanner', 'VisualNovelPlanner') | ForEach-Object { Join-Path $modules ($_ + '\src') }
$plannerShared = $plannerParts[0]
if (Test-Path -LiteralPath (Join-Path $plannerShared 'app\index.html')) {
    # One zip of the editor (app\, its licence beside it) and its starter project (project\), in a fixed order.
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $plannerZip = Join-Path $out 'planner.zip'
    $to = [IO.Compression.ZipArchive]::new([IO.File]::Create($plannerZip), [IO.Compression.ZipArchiveMode]::Create)
    try {
        $files = foreach ($part in $plannerParts) {
            foreach ($top in @('app', 'project')) {
                $from = Join-Path $part $top
                if (Test-Path -LiteralPath $from) {
                    Get-ChildItem -LiteralPath $from -Recurse -File | ForEach-Object { [pscustomobject]@{ Inside = $_.FullName.Substring($part.Length + 1); Path = $_.FullName } }
                }
            }
        }
        foreach ($file in ($files | Sort-Object Inside)) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($to, $file.Path, $file.Inside.Replace([IO.Path]::DirectorySeparatorChar, '/'), [IO.Compression.CompressionLevel]::Optimal)
        }
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($to, (Join-Path $plannerShared 'LICENSE'), 'app/LICENSE', [IO.Compression.CompressionLevel]::Optimal)
        # The animation editor's page, from its own module, as app/anim/.
        $animSource = Join-Path $modules 'AnimationEditor\src'
        if (Test-Path -LiteralPath $animSource) {
            foreach ($file in (Get-ChildItem -LiteralPath $animSource -Recurse -File | Sort-Object FullName)) {
                $inside = 'app/anim/' + $file.FullName.Substring($animSource.Length + 1).Replace([IO.Path]::DirectorySeparatorChar, '/')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($to, $file.FullName, $inside, [IO.Compression.CompressionLevel]::Optimal)
            }
        }
    }
    finally { $to.Dispose() }
    $resources += ('/resource:' + $plannerZip + ',Neon.Planner.zip')
}
}
# One file a line, sorted, so branches that add files touch different lines.
if ($Checks) { $references += ('/reference:' + (Join-Path $wpf 'PresentationFramework.dll')) }
$sources = @(
    'ActChecks',
    'Acts',
    'AddonColours',
    'Agent',
    'AlertScreen',
    'AnimApi',
    'AnimWear',
    'Aloud',
    'Angles',
    'AreaShots',
    'Arrange',
    'ArtColors',
    'Asides',
    'AssemblyInfo',
    'Away',
    'Banter',
    'Blends',
    'BodyGpu',
    'BodyFrames',
    'BodyWatch',
    'Bolts',
    'Bookmarks',
    'BoxSizes',
    'Brain',
    'LongWriting',
    'CableSetup',
    'CallEars',
    'CallMode',
    'CallPanel',
    'DesktopNeon',
    'NeonCamera',
    'Care',
    'ChaosScreen',
    'ChatOrder',
    'Chatters',
    'Chess',
    'ChessBoard',
    'ChessTalk',
    'Chimes',
    'ChimeSettings',
    'ClearFrame',
    'ClipChecks',
    'Clips',
    'ClipSettings',
    'Clock',
    'Clones',
    'CodeMods',
    'Codex',
    'CodexSum',
    'ColourChecks',
    'Commands',
    'Commentary',
    'Computer',
    'DesktopActions',
    'Conversation',
    'ConvoBrain',
    'DefaultsLock',
    'Dictation',
    'Doomscroll',
    'DoomscrollSettings',
    'Dynamics',
    'Ears',
    'EditorFonts',
    'Emotes',
    'Engine',
    'EngineTune',
    'EntryShim',
    'ErrorChecks',
    'EverydayJobs',
    'Extended',
    'Favourites',
    'Fields',
    'Dpi',
    'DragPace',
    'FileChecks',
    'FileEditor',
    'FileFinder',
    'FileKeeper',
    'FileKeeperChecks',
    'DpiChecks',
    'Files',
    'FileSlots',
    'FirstRun',
    'FirstGreetings',
    'FirstRunChecks',
    'FitChecks',
    'Fits',
    'FolderHold',
    'FollowUps',
    'ReplyQueue',
    'Fonts',
    'Frames',
    'FreeKeyChecks',
    'FreshStarts',
    'FullScreenChecks',
    'Gallery',
    'GameClicks',
    'GameEars',
    'GameHud',
    'GameInput',
    'GameKeys',
    'GameNotes',
    'GameSense',
    'GameWatch',
    'GifChecks',
    'Gifs',
    'GithubShots',
    'Glow',
    'Glyphs',
    'Grammar',
    'Growth',
    'Gui',
    'Hands',
    'ActionHistory',
    'UsageMeter',
    'HearingStatus',
    'Hours',
    'Budget',
    'BudgetChecks',
    'HordePictures',
    'FreeOnline',
    'Husk',
    'ICal',
    'Icons',
    'IdleChecks',
    'IdleCpu',
    'Ink',
    'Interests',
    'KeyChecks',
    'Keyless',
    'LangCopies',
    'LanguagePair',
    'Layout',
    'LeakChecks',
    'LeakProbe',
    'Leaks',
    'Learn',
    'LearnCards',
    'LearnDictionary',
    'LearnDrill',
    'Ledges',
    'Legacy',
    'Library',
    'LineFile',
    'LinePools',
    'Lint',
    'ListenThrough',
    'LoadFit',
    'LoadFitChecks',
    'LogChecks',
    'Logs',
    'Lookout',
    'Lore',
    'LoveLanguages',
    'MachineSeal',
    'MailBox',
    'MailChecks',
    'MailMime',
    'MailSmtp',
    'MailTools',
    'Mainframe',
    'GameBlueprints',
    'MainframeColours',
    'MainframeColumns',
    'MainframeConflicts',
    'MainframeGifs',
    'MainframeGrowth',
    'MainframeKeys',
    'MainframeLearn',
    'MainframeLog',
    'MainframeMail',
    'MainframeMemory',
    'MainframeModHelper',
    'MainframeDrawers',
    'MainframeModParts',
    'MainframeMods',
    'MainframeModsWindow',
    'MainframeOwnTrees',
    'MainframePerf',
    'MainframePersonalities',
    'MainframePet',
    'MainframePlugins',
    'MainframeRemote',
    'MainframeRingStrip',
    'MainframeLoading',
    'MainframeSpacing',
    'MainframeSwitchTips',
    'Boot',
    'MainframeSearch',
    'MainframeSections',
    'MainframeSizes',
    'MainframeSlide',
    'MainframeStreaming',
    'StreamDouble',
    'WindowShots',
    'WindowKeyChecks',
    'MainframeSwipe',
    'MainframeSystem',
    'MainframeTips',
    'MainframeToggles',
    'MainframeModOptions',
    'MainframeTools',
    'Armour',
    'SettingsGroups',
    'MainframeBudget',
    'MainframeBorder',
    'MainframeWearables',
    'Mcp',
    'McpOnline',
    'McpSignIn',
    'MdSettings',
    'MediumChecks',
    'MenuLayout',
    'MenuPlacement',
    'MicMeter',
    'MicMix',
    'Minis',
    'Mixer',
    'ModActHooks',
    'ModBudgetHooks',
    'ModApi',
    'ModCollections',
    'ModConflicts',
    'ModDirectory',
    'SkillsChecks',
    'SkillsCore',
    'SkillsCoreCatalog',
    'SkillsEyes',
    'SkillsCard',
    'SkillsRunner',
    'SkillsLists',
    'SkillsPilotReader',
    'SkillsPilotHistory',
    'SkillsPlaces',
    'SkillsExamples',
    'SkillsScreen',
    'SkillsTool',
    'SkillsLessons',
    'SkillsRoutes',
    'OfflineGame',
    'OfflineSurvey',
    'OfflineGoals',
    'OfflineWatch',
    'LearnFromMe',
    'OfflineMap',
    'OfflineProduction',
    'OfflineBuild',
    'OfflineData',
    'OfflineVision',
    'OfflineCraft',
    'OfflineSmelt',
    'OfflineMissions',
    'OfflinePower',
    'OfflineOrders',
    'OfflineRoutes',
    'OfflinePractice',
    'OfflineCombat',
    'OfflineDemonstration',
    'OfflineBlueprints',
    'OfflineFortify',
    'OfflineMcp',
    'OfflineDetail',
    'GameLinkProfiles',
    'GameControlDiscovery',
    'SkillsHands',
    'SkillsSides',
    'SkillsAsk',
    'StarterPack',
    'BrainHub',
    'BrainHubWindow',
    'ModFixes',
    'ModFolders',
    'ModGuide',
    'ModHooks',
    'ModModelHooks',
    'ActLines',
    'Answers',
    'AnswerLines',
    'Anon',
    'ModBookHooks',
    'ModWeb',
    'MapMakerChecks',
    'GameTileChecks',
    'NeoniHouseArt',
    'MainframeAnchors',
    'OwnTouchLines',
    'WearFit',
    'SkillsCardChecks',
    'GameControlsPicture',
    'GameNotesOrganiseChecks',
    'DragonStoryChecks',
    'LinesInCode',
    'LessonVideos',
    'ModImportRun',
    'ModMusic',
    'ModPetHooks', 'PageSizes', 'PageGripChecks', 'NoticeHushChecks', 'CraftCornerChecks', 'NeoniHouseChecks', 'WornNameChecks', 'LoreModelChecks', 'HelpersGrowChecks',
    'ModReadout',
    'Mods',
    'ModsOff',
    'ModTemplates',
    'ModTryRun',
    'Moments',
    'Mood',
    'NameLines',
    'Neon',
    'Network',
    'NoForcedIntro',
    'Notes',
    'Notice',
    'Ocr',
    'Onboarding',
    'Opening',
    'MusicContinuation',
    'MusicRestart',
    'SeedStorage',
    'CampaignOffer',
    'GameCompanion',
    'OwnFiles',
    'OwnSet',
    'PackPersonality',
    'ModelPick',
    'IntroApproval',
    'DayWithYou',
    'HeartMark',
    'Packaged',
    'InstallData',
    'PanelFolds',
    'PanelRows',
    'Panels',
    'PanelSpot',
    'PanelsSide',
    'PanelTree',
    'PanelTreeBuild',
    'PanelTreeEntry',
    'PanelTreePieces',
    'PatTrace',
    'Personalities',
    'PersonalitySettings',
    'PersonalitySettingsList',
    'PetMode',
    'PetRates',
    'PetStats',
    'PetStatsChecks',
    'PlanBrain',
    'PlannerChecks',
    'PlannerHost',
    'PlannerWindow',
    'Play',
    'Player',
    'Playlist',
    'PluginFloor',
    'PluginJson',
    'PluginMods',
    'Plugins',
    'PluginSettings',
    'PoolText',
    'Presence',
    'ProbeMods',
    'Probes',
    'Proof',
    'QuietRow',
    'Reactions',
    'RemindMe',
    'Reminders',
    'Remote',
    'RemoteBrainKeys',
    'RemoteBrains',
    'RemoteCall',
    'RemoteChat',
    'RemoteCrypto',
    'RemoteLink',
    'RemoteLive',
    'RemoteQr',
    'RemoteScreen',
    'RemoteVectors',
    'Renew',
    'RepeatSurvey',
    'ResourceChecks',
    'Ribbons',
    'Room',
    'RoomHost',
    'RouteTest',
    'Sayings',
    'ScanWave',
    'Scenes',
    'Screensaver',
    'ScrollForMe',
    'SelfKnow',
    'SettingsFile',
    'SettingsTransfer',
    'Setup',
    'SimTime',
    'SkillMods',
    'SkinBands',
    'SkinMods',
    'SkinMoves',
    'SlimBar',
    'Slots',
    'SmokeRun',
    'Smooth',
    'SoundsLike',
    'SpacingSurvey',
    'SpoutSender',
    'Stamps',
    'StarterPlugins',
    'Startup',
    'Streak',
    'StreamArea',
    'StreamRoom',
    'StreamSafe',
    'StreamWords',
    'SysLines',
    'SystemUse',
    'Talk',
    'Tamagotchi',
    'TarWriter',
    'Teasing',
    'Them',
    'Tilt',
    'TipChecks',
    'ToolChecks',
    'ToolSections',
    'Topics',
    'Touch',
    'TreeEyes',
    'TreeEyesChecks',
    'TreeMods',
    'TreeSpeed',
    'Tucked',
    'Twitch',
    'TwitchPace',
    'TwitchViewers',
    'UninstallSelf',
    'Usage',
    'Viewers',
    'VirtualCamera',
    'Voice',
    'VoicePack',
    'VoiceProfiles',
    'VoiceTree',
    'WatchAlong',
    'Weather',
    'WeatherSettings',
    'Wearables',
    'Websites',
    'Switchover',
    'ScreenTopics',
    'AppKnown',
    'UseApp',
    'WindowLines',
    'WindowWatch',
    'WorkApps',
    'Working',
    'Workspace',
    'WorkspaceLook',
    'WorkspaceParts',
    'WorkspaceWindow',
    'WorkspaceWords',
    'Zones'
) | ForEach-Object { Join-Path $root ('app\' + $_ + '.cs') }
$campaignChecks = Join-Path $root 'tests\CampaignChecks.cs'
if ($Checks -and (Test-Path -LiteralPath $campaignChecks)) {
    $shared += '/define:CAMPAIGN_CHECKS'
    $sources += $campaignChecks
    $sources += (Join-Path $modules '_Shared\src\choices\SeedRanking.cs')
    $sources += (Join-Path $modules '_Shared\choice-tests\FactoryLine.cs')
}
# AniCraft's crates as ported to C# (app\AniCraft) go into the test build with their tests; nothing in the
# release uses them yet.
if ($Checks) { $sources += @(Get-ChildItem -LiteralPath (Join-Path $root 'app\AniCraft') -Filter '*.cs' -File -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName }) }
# The flat source export leaves out private trials. Its ordinary Banter checks still run.
$musicTrial = Join-Path $root 'tests\MusicCommands.cs'
if ($Checks -and (Test-Path -LiteralPath $musicTrial)) {
    $shared += '/define:MUSIC_TRIAL'
    $sources += $musicTrial
    $sources += (Join-Path $root 'tests\MusicRestartChecks.cs')
}
$banterTrial = Join-Path $root 'tests\BanterChoices.cs'
$sources += (Join-Path $modules '_Shared\src\choices\Choice.cs')
if ($Checks -and (Test-Path -LiteralPath $banterTrial)) {
    $shared += '/define:BANTER_TRIAL'
    $sources += $banterTrial
    $sources += (Join-Path $root 'tests\SeedChecks.cs')
    $sources += (Join-Path $root 'tests\LabelPractice.cs')
}
# Any *.local.cs in app\ is compiled in when present; none are named here. A build without them is the ordinary one.
$local = @(Get-ChildItem -LiteralPath (Join-Path $root 'app') -Filter '*.local.cs' -File -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { $_.FullName })
# Silent when there is nothing to compile in: an ordinary build says nothing about what it does not have.
$stable = @()
if ($deterministic) { $stable = @('/deterministic', '/langversion:5', ('/pathmap:' + $root + '=.')) }
# An unstamped direct build takes the number after version.txt without adding a label. build-capri.ps1 stamps release
# builds first, so only a direct build gets this temporary source copy; the program and its files keep one version form.
$info = Join-Path $root 'app\AssemblyInfo.cs'
$counter = Join-Path $projectTop 'version.txt'
$finish = Join-Path $projectTop 'office\finish-item.ps1'
$recordTest = $false
$infoText = [IO.File]::ReadAllText($info)
if ($infoText -match 'AssemblyFileVersion\("0\.9\.1"\)' -and (Test-Path -LiteralPath $counter)) {
    $last = [regex]::Match([IO.File]::ReadAllText($counter), '(\d+)\.(\d+)\.(\d+)')
    if ($last.Success) {
        $patch = [int]$last.Groups[3].Value + 1
        $minor = [int]$last.Groups[2].Value
        if ($patch -ge 1000) { $patch = 0; $minor++ }
        $buildVersion = '{0}.{1}.{2:000}' -f $last.Groups[1].Value,$minor,$patch
        # Only a private checkout has the office ledger. A public export is already stamped.
        if (Test-Path -LiteralPath $finish) {
            $buildVersion = & $finish -NextBuild
            $recordTest = $true
        }
        $stampedInfo = Join-Path $out 'AssemblyInfo.build.cs'
        [IO.File]::WriteAllText($stampedInfo, ($infoText -replace 'AssemblyFileVersion\("0\.9\.1"\)', ('AssemblyFileVersion("' + $buildVersion + '")')), (New-Object Text.UTF8Encoding $false))
        $sources = @($sources | ForEach-Object { if ($_ -eq $info) { $stampedInfo } else { $_ } })
        Write-Output "Version  $buildVersion"
    }
}
# Handed over in a response file: the sources and resources alone come near Windows' 32,767 character limit for a
# command line, and a build from a longer folder went past it.
# Outside a check build the one program is the old installs' bridge, built without what it never uses.
$oneProgram = if ($Checks) { @() } else { @('/define:ONEPROGRAM') }
$arguments = @($shared + $oneProgram + $stable + $references + $resources + @('/unsafe+', ('/out:' + $app)) + $sources + $local)
$response = Join-Path $out 'csc-args.rsp'
[IO.File]::WriteAllLines($response, [string[]]($arguments | ForEach-Object { '"' + $_ + '"' }), (New-Object Text.UTF8Encoding $false))
& $compiler ('@' + $response)
$failed = $LASTEXITCODE -ne 0
if (!$GameTrial -and !$AgentSlot) { Remove-Item -LiteralPath $response -Force -ErrorAction SilentlyContinue }
if ($failed) { throw 'Capri compilation failed.' }
if ($GameTrial) {
    if ($recordTest) { & $finish -TestBuild $app }
    Write-Output ("Built game trial " + $app + " (" + (Get-Item -LiteralPath $app).Length + " bytes)")
    return
}
if ($Store) {
    # The Store copy gets its number too. It is a different exe from the ordinary one on purpose, with
    # no driver in it, so the two hashes are meant to differ and each is meant to repeat.
    Write-Output "Built $app for the Microsoft Store"
    Write-Output ("Hash     " + (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash.ToLowerInvariant())
    return
}
# The working tree and the toGithub export share the published launcher outside both build directories.
# A different linker can change the EXE even when its source is identical.
if ($Split) {
    $splitOut = Join-Path $out 'split'
    New-Item -ItemType Directory -Path $splitOut -Force | Out-Null
    # The pinned launcher sits in her tree; a staged copy of the tree goes without it, so it is found in the project's.
    $starter = @((Join-Path $root 'launcher\0.10.128\DesktopNeon.exe'), (Join-Path $projectTop '_Modules\_Mainframe\launcher\0.10.128\DesktopNeon.exe'), (Join-Path $projectTop 'launcher\0.10.128\DesktopNeon.exe')) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $starter) { $starter = Join-Path $root 'launcher\0.10.128\DesktopNeon.exe' }
    $starterHash = 'ec863d6af9fa4d82aa3b71b3b272c089d451180aab2619203f7a29780d22041e'
    if (-not (Test-Path -LiteralPath $starter -PathType Leaf)) {
        throw "Place DesktopNeon.exe from the v0.10.128 GitHub release at $starter before building with -Split."
    }
    if ((Get-FileHash -LiteralPath $starter -Algorithm SHA256).Hash -ne $starterHash) {
        throw "The launcher at $starter does not match the published v0.10.128 SHA-256."
    }
    $core = Join-Path $splitOut 'DesktopNeonCore.dll'
    $library = @($shared | ForEach-Object { if ($_ -eq '/target:winexe') { '/target:library' } else { $_ } })
    $coreArguments = @($library + $stable + $references + $resources + @('/unsafe+', ('/out:' + $core)) + $sources + $local)
    [IO.File]::WriteAllLines($response, [string[]]($coreArguments | ForEach-Object { '"' + $_ + '"' }), (New-Object Text.UTF8Encoding $false))
    & $compiler ('@' + $response)
    $coreFailed = $LASTEXITCODE -ne 0
    Remove-Item -LiteralPath $response -Force -ErrorAction SilentlyContinue
    if ($coreFailed) { throw 'DesktopNeonCore.dll compilation failed.' }
    $splitStarter = Join-Path $splitOut 'DesktopNeon.exe'
    Copy-Item -LiteralPath $starter -Destination $splitStarter -Force
    if ((Get-FileHash -LiteralPath $splitStarter -Algorithm SHA256).Hash -ne $starterHash) {
        throw 'The packaged DesktopNeon.exe failed verification.'
    }
    # DesktopNeon-Setup.exe beside them: native too, it fetches the starter and her core from her release and runs her own
    # installer from them. Built only when its source changes, so its hash holds as the starter's does.
    $installer = Join-Path $root 'out\setup\DesktopNeon-Setup.exe'
    $setupNewest = (Get-ChildItem -LiteralPath (Join-Path $root 'native\setup') -File | Measure-Object -Property LastWriteTimeUtc -Maximum).Maximum
    if (-not (Test-Path -LiteralPath $installer) -or (Get-Item -LiteralPath $installer).LastWriteTimeUtc -lt $setupNewest) {
        & cmd.exe /c ('"' + (Join-Path $root 'ci\build-setup.cmd') + '"') | Out-Null
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $installer)) { throw 'Her installer could not be built; it needs Visual Studio''s C++ tools.' }
    }
    Copy-Item -LiteralPath $installer -Destination (Join-Path $splitOut 'DesktopNeon-Setup.exe') -Force
    Write-Output ("Split    " + $splitOut + ": DesktopNeon.exe " + (Get-FileHash -LiteralPath $starter -Algorithm SHA256).Hash.Substring(0, 16).ToLowerInvariant() + ", DesktopNeonCore.dll " + (Get-FileHash -LiteralPath $core -Algorithm SHA256).Hash.Substring(0, 16).ToLowerInvariant())
}
# A private check needs one runtime. Only packaging and normal builds need the installer copy.
if (!$AgentSlot) { Copy-Item -LiteralPath $app -Destination $setup -Force }
# What was built, so the thing on disk can be told apart from the thing that was built. The same source and
# the same version give the same number every time now, which is the whole point of it.
$stamp = (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash.ToLowerInvariant()
if ($AgentSlot) { Write-Output "Built $app" } else { Write-Output "Built $app and $setup" }
Write-Output "Hash     $stamp"

if ($recordTest) { & $finish -TestBuild $app }
if (-not $SmokeTest) { return }
$runtime = Join-Path $out 'smoke\runtime'
$package = Join-Path $out 'smoke\package'
$check = Start-Process -FilePath $app -ArgumentList @('--smoke-test', ('"' + $runtime + '"')) -PassThru -WindowStyle Hidden
if (-not $check.WaitForExit($SmokeSeconds * 1000)) { $check.Kill(); throw 'Runtime smoke test timed out.' }
if (Test-Path -LiteralPath (Join-Path $runtime 'smoke-test.txt')) { Get-Content -LiteralPath (Join-Path $runtime 'smoke-test.txt') }
elseif ($check.ExitCode -eq 0) { throw 'Runtime smoke test wrote no results. Another smoke test probably held the lock; rerun it when that one ends.' }
if ($check.ExitCode -ne 0) {
    if (Test-Path -LiteralPath (Join-Path $runtime 'failure.txt')) { Get-Content -LiteralPath (Join-Path $runtime 'failure.txt') }
    throw 'Runtime smoke test failed.'
}
$verify = Start-Process -FilePath $setup -ArgumentList @('--verify', ('"' + $package + '"')) -PassThru -WindowStyle Hidden
if (-not $verify.WaitForExit($SmokeSeconds * 1000)) { $verify.Kill(); throw 'Installer check timed out.' }
if ($verify.ExitCode -ne 0) {
    if (Test-Path -LiteralPath (Join-Path $package 'failure.txt')) { Get-Content -LiteralPath (Join-Path $package 'failure.txt') }
    throw 'Installer check failed.'
}
if ((Get-FileHash -LiteralPath (Join-Path $package 'DesktopNeon.exe')).Hash -ne (Get-FileHash -LiteralPath $app).Hash) { throw 'Installer payload differs from the app executable.' }
Get-Content -LiteralPath (Join-Path $package 'packaging-test.txt')
Write-Output 'PASS installer payload matches the app'
