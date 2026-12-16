param(
    [string]$NeedsSheet = '',
    [string]$HomeSheet = '',
    [switch]$OnlyHome,
    [switch]$OnlyFun,
    [string[]]$Only = @(),
    [string]$Sheets = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$sourceRoot = Split-Path -Parent $PSScriptRoot
$projectRoot = Split-Path -Parent $sourceRoot
$check = if ([string]::IsNullOrWhiteSpace($Sheets)) { Join-Path $projectRoot '_Check' } else { $Sheets }
$into = Join-Path $sourceRoot 'assets\tool-icons'
if ([string]::IsNullOrWhiteSpace($NeedsSheet)) { $NeedsSheet = Join-Path $check '2289_Mainframe_cyberpunkTamagotchiActions_SMALL_TEXTURE_CONCEPT.png' }
if ([string]::IsNullOrWhiteSpace($HomeSheet)) { $HomeSheet = Join-Path $check '2290_Mainframe_cyberpunkNeoniDigitalHome_TEXTURE_CONCEPT.png' }
New-Item -ItemType Directory -Path $into -Force | Out-Null
$Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ })

# Recut by hand where a grid cell cut a drawing or took in a neighbour's: each the whole drawing with its glow, none of
# its neighbours' ink, centred as the others are. Store is the designer's file, made from its own master, never here.
$recut = @{
    'budget' = @(732, 42, 314, 323); 'workspace' = @(1046, 40, 353, 321); 'languages' = @(1382, 57, 392, 298)
    'plugin' = @(1391, 454, 379, 316); 'streaming' = @(1058, 452, 347, 325)
    'growth' = @(1043, 491, 390, 377)
}

function Export-ToolIcon {
    param(
        [string]$Sheet,
        [string]$Name,
        [int]$X,
        [int]$Y,
        [int]$Width,
        [int]$Height,
        [switch]$ClearBlackMatte
    )

    if ($Name -eq 'store' -or ($Only.Count -gt 0 -and $Only -notcontains $Name)) { return }
    $fit = 232.0
    if ($recut.ContainsKey($Name)) { $X, $Y, $Width, $Height = $recut[$Name][0..3] }

    $read = [System.Drawing.Bitmap]::FromFile($Sheet)
    try {
        $left = [Math]::Max(0, $X)
        $top = [Math]::Max(0, $Y)
        $wide = [Math]::Min($Width, $read.Width - $left)
        $high = [Math]::Min($Height, $read.Height - $top)
        if ($wide -lt 1 -or $high -lt 1) { throw "$Name has no source area in $Sheet" }

        $made = New-Object System.Drawing.Bitmap 256, 256, ([System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
        try {
            $draw = [System.Drawing.Graphics]::FromImage($made)
            try {
                $draw.Clear([System.Drawing.Color]::Transparent)
                $draw.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
                $draw.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
                $draw.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $draw.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $draw.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality

                $scale = [Math]::Min($fit / $wide, $fit / $high)
                $targetWide = [Math]::Max(1, [int][Math]::Round($wide * $scale))
                $targetHigh = [Math]::Max(1, [int][Math]::Round($high * $scale))
                $target = New-Object System.Drawing.Rectangle ([int]((256 - $targetWide) / 2)), ([int]((256 - $targetHigh) / 2)), $targetWide, $targetHigh
                $source = New-Object System.Drawing.Rectangle $left, $top, $wide, $high
                $draw.DrawImage($read, $target, $source, [System.Drawing.GraphicsUnit]::Pixel)
            }
            finally { $draw.Dispose() }

            if ($ClearBlackMatte) {
                $area = New-Object System.Drawing.Rectangle 0, 0, $made.Width, $made.Height
                $bits = $made.LockBits($area, [System.Drawing.Imaging.ImageLockMode]::ReadWrite, [System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
                try {
                    $bytes = [Math]::Abs($bits.Stride) * $made.Height
                    $pixels = New-Object byte[] $bytes
                    [Runtime.InteropServices.Marshal]::Copy($bits.Scan0, $pixels, 0, $bytes)
                    for ($y = 0; $y -lt $made.Height; $y++) {
                        $row = if ($bits.Stride -gt 0) { $y * $bits.Stride } else { ($made.Height - 1 - $y) * -$bits.Stride }
                        for ($x = 0; $x -lt $made.Width; $x++) {
                            $at = $row + $x * 4
                            $light = [Math]::Max($pixels[$at], [Math]::Max($pixels[$at + 1], $pixels[$at + 2]))
                            $pixels[$at + 3] = if ($light -le 3) { 0 } else { [byte]$light }
                        }
                    }
                    [Runtime.InteropServices.Marshal]::Copy($pixels, 0, $bits.Scan0, $bytes)
                }
                finally { $made.UnlockBits($bits) }
            }
            $made.Save((Join-Path $into ($Name + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally { $made.Dispose() }
    }
    finally { $read.Dispose() }
}

if ($OnlyHome) {
    $homeArt = [System.Drawing.Bitmap]::FromFile($HomeSheet)
    try { Export-ToolIcon $HomeSheet 'house' 0 0 $homeArt.Width $homeArt.Height }
    finally { $homeArt.Dispose() }
    Write-Host "Made the textured digital-home icon in $into"
    exit 0
}

if ($OnlyFun) {
    $funSheet = Join-Path $check '2284_Mainframe_cyberpunkFunHomeStore_FRESH_CONCEPT.png'
    $funOnlyNames = @('pet', 'music', 'chess', 'connect_four', 'tic_tac_toe', 'rock_paper_scissors', 'mail', 'house', 'store')
    $clearNames = @('pet', 'music', 'chess', 'connect_four', 'tic_tac_toe', 'rock_paper_scissors', 'mail')
    for ($i = 0; $i -lt $funOnlyNames.Count; $i++) {
        Export-ToolIcon $funSheet $funOnlyNames[$i] (($i % 3) * 418) ([int][Math]::Floor($i / 3) * 418) 418 300 -ClearBlackMatte:($clearNames -contains $funOnlyNames[$i])
    }
    Write-Host "Made the textured Fun icons in $into"
    exit 0
}

$capri = Join-Path $check '2282_Mainframe_cyberpunkCapriTools_FRESH_CONCEPT_APPROVED.png'
$other = Join-Path $check '2283_Mainframe_cyberpunkOtherTools_FRESH_CONCEPT.png'
$fun = Join-Path $check '2284_Mainframe_cyberpunkFunHomeStore_FRESH_CONCEPT.png'

# The concept labels stay on the source sheets. Only each art field is embedded in the app.
@(
    @('toggles', 0, 0, 384, 380), @('colours', 384, 0, 384, 380),
    @('personality', 768, 0, 384, 380), @('security', 1152, 0, 384, 380),
    @('md', 0, 500, 512, 380), @('memory', 512, 500, 512, 380), @('growth', 1024, 500, 512, 380)
) | ForEach-Object { Export-ToolIcon $capri $_[0] $_[1] $_[2] $_[3] $_[4] }

$otherNames = @('planner', 'project_planner', 'budget', 'workspace', 'languages', 'chip', 'code', 'modding', 'streaming', 'plugin')
for ($i = 0; $i -lt $otherNames.Count; $i++) {
    $column = $i % 5
    $row = [int][Math]::Floor($i / 5)
    $artHigh = if ($row -eq 0) { 350 } else { 335 }
    Export-ToolIcon $other $otherNames[$i] ($column * 355) ($row * 443) 355 $artHigh
}

$funNames = @('pet', 'music', 'chess', 'connect_four', 'tic_tac_toe', 'rock_paper_scissors', 'mail', 'house', 'store')
$clearNames = @('pet', 'music', 'chess', 'connect_four', 'tic_tac_toe', 'rock_paper_scissors', 'mail')
for ($i = 0; $i -lt $funNames.Count; $i++) {
    Export-ToolIcon $fun $funNames[$i] (($i % 3) * 418) ([int][Math]::Floor($i / 3) * 418) 418 300 -ClearBlackMatte:($clearNames -contains $funNames[$i])
}

# This sheet is authored for small circular controls: one obvious object per action and no repeated generic orb.
$needNames = @('feed', 'fullness', 'gift', 'pat', 'play', 'energy', 'stimulation', 'social', 'comfort', 'cleanliness', 'coop', 'books')
$needArt = [System.Drawing.Bitmap]::FromFile($NeedsSheet)
try {
    $needWide = [int]($needArt.Width / 4)
    $needHigh = [int]($needArt.Height / 3)
}
finally { $needArt.Dispose() }
for ($i = 0; $i -lt $needNames.Count; $i++) {
    Export-ToolIcon $NeedsSheet $needNames[$i] (($i % 4) * $needWide) ([int][Math]::Floor($i / 4) * $needHigh) $needWide $needHigh
}

$homeArt = [System.Drawing.Bitmap]::FromFile($HomeSheet)
try { Export-ToolIcon $HomeSheet 'house' 0 0 $homeArt.Width $homeArt.Height }
finally { $homeArt.Dispose() }

Write-Host ("Made {0} textured tool icons in {1}" -f (Get-ChildItem -LiteralPath $into -Filter '*.png').Count, $into)
