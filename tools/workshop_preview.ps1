# Workshop preview images: three layouts (A, B, C) of a mod's name, tagline and in-game screenshot(s), 1024 x 1024
# PNG, plus a review sheet with the three side by side. Uses .NET System.Drawing (no Python packages needed).
#
#   powershell -ExecutionPolicy Bypass -File tools\workshop_preview.ps1 -Mod RealisticHolds -Title "REALISTIC HOLDS" `
#       -Tagline "..." -Shots screenshot_2.png [-Out <dir>]      (several shots: -Shots "a.png,b.png")
#
# Shots are file names in plugins\<Mod>\workshop\ (several are placed side by side). Output: the same folder,
# preview_A.png, preview_B.png, preview_C.png and preview_board.png. Copy the chosen one to preview.png.
param(
    [Parameter(Mandatory = $true)][string]$Mod,
    [Parameter(Mandatory = $true)][string]$Title,
    [string]$Tagline = "",
    [Parameter(Mandatory = $true)][string[]]$Shots,
    [string]$Out = ""
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$root = (Resolve-Path "$PSScriptRoot\..").Path
$dir = "$root\plugins\$Mod\workshop"
if (-not $Out) { $Out = $dir }
$Shots = @($Shots | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })   # "a.png,b.png" from -File
$S = 1024

$teal = [System.Drawing.Color]::FromArgb(255, 51, 173, 158)
$grey = [System.Drawing.Color]::FromArgb(255, 168, 176, 184)
$fontName = "Bahnschrift"

function New-Canvas([int]$w, [int]$h) {
    $b = New-Object System.Drawing.Bitmap $w, $h, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'
    $g.TextRenderingHint = 'AntiAliasGridFit'; $g.PixelOffsetMode = 'HighQuality'
    return @($b, $g)
}

# The screenshots side by side (top-aligned, 16 px apart) on a transparent strip.
function Join-Shots {
    $imgs = @($Shots | ForEach-Object { [System.Drawing.Image]::FromFile("$dir\$_") })
    $gap = 16; $w = 0; $h = 0
    foreach ($i in $imgs) { $w += $i.Width; if ($i.Height -gt $h) { $h = $i.Height } }
    $w += $gap * ($imgs.Count - 1)
    $c = New-Canvas $w $h; $x = 0
    foreach ($i in $imgs) { $c[1].DrawImage($i, $x, 0, $i.Width, $i.Height); $x += $i.Width + $gap; $i.Dispose() }
    $c[1].Dispose()
    return $c[0]
}

# Largest rectangle of the image's aspect inside (x, y, w, h), centred.
function Fit($img, [double]$x, [double]$y, [double]$w, [double]$h) {
    $k = [Math]::Min($w / $img.Width, $h / $img.Height)
    $iw = $img.Width * $k; $ih = $img.Height * $k
    return New-Object System.Drawing.RectangleF ([single]($x + ($w - $iw) / 2)), ([single]($y + ($h - $ih) / 2)), ([single]$iw), ([single]$ih)
}

# Letter-spaced caps, as the game writes titles; centred on cx.
function Draw-Spaced($g, [string]$text, $font, $color, [double]$cx, [double]$y, [double]$spacing) {
    $brush = New-Object System.Drawing.SolidBrush $color
    $fmt = [System.Drawing.StringFormat]::GenericTypographic
    $widths = @(); $total = 0
    foreach ($ch in $text.ToCharArray()) {
        $w = if ($ch -eq ' ') { $font.Size * 0.32 } else { $g.MeasureString([string]$ch, $font, 1000, $fmt).Width }
        $widths += $w; $total += $w
    }
    $total += $spacing * ($text.Length - 1)
    $x = $cx - $total / 2; $n = 0
    foreach ($ch in $text.ToCharArray()) {
        if ($ch -ne ' ') { $g.DrawString([string]$ch, $font, $brush, [single]$x, [single]$y, $fmt) }
        $x += $widths[$n] + $spacing; $n++
    }
    $brush.Dispose()
    return $total
}

function Draw-Centered($g, [string]$text, $font, $color, [double]$x, [double]$y, [double]$w, [double]$h) {
    $brush = New-Object System.Drawing.SolidBrush $color
    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment = 'Center'; $fmt.LineAlignment = 'Center'
    $g.DrawString($text, $font, $brush, (New-Object System.Drawing.RectangleF ([single]$x), ([single]$y), ([single]$w), ([single]$h)), $fmt)
    $brush.Dispose()
}

function Fill-Gradient($g, [int]$x, [int]$y, [int]$w, [int]$h, $c1, $c2) {
    $r = New-Object System.Drawing.Rectangle $x, $y, $w, $h
    $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush $r, $c1, $c2, 90.0
    $g.FillRectangle($br, $r); $br.Dispose()
}

function Draw-Frame($g, $rect, $color, [single]$width) {
    $p = New-Object System.Drawing.Pen $color, $width
    $g.DrawRectangle($p, $rect.X - $width / 2, $rect.Y - $width / 2, $rect.Width + $width, $rect.Height + $width); $p.Dispose()
}

function Draw-Shadow($g, $rect) {
    for ($i = 1; $i -le 12; $i++) {
        $b = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(10, 0, 0, 0))
        $g.FillRectangle($b, $rect.X - $i + 6, $rect.Y - $i + 10, $rect.Width + 2 * $i, $rect.Height + 2 * $i); $b.Dispose()
    }
}

$shot = Join-Shots
$titleFont = New-Object System.Drawing.Font $fontName, 74, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
$tagFont = New-Object System.Drawing.Font $fontName, 34, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)

# A: title and tagline on top, the screenshot framed below.
$c = New-Canvas $S $S; $g = $c[1]
Fill-Gradient $g 0 0 $S $S ([System.Drawing.Color]::FromArgb(255, 16, 23, 31)) ([System.Drawing.Color]::FromArgb(255, 4, 6, 9))
$block = if ($Tagline) { 250 } else { 160 }   # title, teal line and tagline; without a tagline, title and line only
$r = Fit $shot 56 0 ($S - 112) ($S - 116 - $block)
$top = [Math]::Max(48, ($S - ($block + $r.Height)) / 2)   # title block and screenshot, centred together
$tw = Draw-Spaced $g $Title $titleFont ([System.Drawing.Color]::White) ($S / 2) $top 10
$line = New-Object System.Drawing.SolidBrush $teal
$g.FillRectangle($line, [single]($S / 2 - 150), [single]($top + 106), 300, 6); $line.Dispose()
if ($Tagline) { Draw-Centered $g $Tagline $tagFont $grey 60 ($top + 126) ($S - 120) 90 }
$r.Y = [single]($top + $block)
Draw-Shadow $g $r
$g.DrawImage($shot, $r)
Draw-Frame $g $r $teal 3
$g.Dispose(); $c[0].Save("$Out\preview_A.png", [System.Drawing.Imaging.ImageFormat]::Png); $optA = $c[0]

# B: the screenshot blurred as a backdrop, sharp on top, the title in a dark band at the bottom.
$c = New-Canvas $S $S; $g = $c[1]
$k = [Math]::Max($S / $shot.Width, $S / $shot.Height)
$small = New-Object System.Drawing.Bitmap ([int][Math]::Max(1, $shot.Width / 12)), ([int][Math]::Max(1, $shot.Height / 12))
$gs = [System.Drawing.Graphics]::FromImage($small); $gs.InterpolationMode = 'HighQualityBilinear'
$gs.DrawImage($shot, 0, 0, $small.Width, $small.Height); $gs.Dispose()
$bw = $shot.Width * $k; $bh = $shot.Height * $k
$g.InterpolationMode = 'HighQualityBilinear'
$g.DrawImage($small, [single](($S - $bw) / 2), [single](($S - $bh) / 2), [single]$bw, [single]$bh)
$g.InterpolationMode = 'HighQualityBicubic'
$dim = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(150, 0, 0, 0)); $g.FillRectangle($dim, 0, 0, $S, $S); $dim.Dispose()
$r = Fit $shot 48 48 ($S - 96) ($S - 330)
Draw-Shadow $g $r
$g.DrawImage($shot, $r)
Fill-Gradient $g 0 ($S - 260) $S 260 ([System.Drawing.Color]::FromArgb(0, 0, 0, 0)) ([System.Drawing.Color]::FromArgb(245, 2, 4, 6))
$tw = Draw-Spaced $g $Title $titleFont ([System.Drawing.Color]::White) ($S / 2) ($S - 210) 10
if ($Tagline) { Draw-Centered $g $Tagline $tagFont $teal 60 ($S - 112) ($S - 120) 80 }
$g.Dispose(); $c[0].Save("$Out\preview_B.png", [System.Drawing.Imaging.ImageFormat]::Png); $optB = $c[0]

# C: the game's tooltip look: the screenshot large on top, the title in a black panel with a teal outline.
$c = New-Canvas $S $S; $g = $c[1]
Fill-Gradient $g 0 0 $S $S ([System.Drawing.Color]::FromArgb(255, 8, 11, 15)) ([System.Drawing.Color]::FromArgb(255, 20, 28, 36))
$r = Fit $shot 24 24 ($S - 48) ($S - 330)
$g.DrawImage($shot, $r)
$panel = New-Object System.Drawing.RectangleF 36, ([single]($S - 270)), ([single]($S - 72)), 220
$pb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(250, 0, 0, 0)); $g.FillRectangle($pb, $panel); $pb.Dispose()
Draw-Frame $g $panel $teal 2
$star = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 255, 210, 90))
$g.FillEllipse($star, [single]($panel.Right - 20), [single]($panel.Y + 12), 7, 7); $star.Dispose()
$tw = Draw-Spaced $g $Title $titleFont ([System.Drawing.Color]::White) ($S / 2) ($panel.Y + 34) 10
$sep = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 60, 66, 72)); $g.FillRectangle($sep, [single]($panel.X), [single]($panel.Y + 128), [single]$panel.Width, 2); $sep.Dispose()
if ($Tagline) { Draw-Centered $g $Tagline $tagFont $grey ($panel.X + 20) ($panel.Y + 134) ($panel.Width - 40) 80 }
$g.Dispose(); $c[0].Save("$Out\preview_C.png", [System.Drawing.Imaging.ImageFormat]::Png); $optC = $c[0]

# Review sheet: A, B, C at 480 px with their letters.
$c = New-Canvas (3 * 480 + 4 * 24) (480 + 90); $g = $c[1]
$g.Clear([System.Drawing.Color]::FromArgb(255, 30, 30, 34))
$lf = New-Object System.Drawing.Font $fontName, 30, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
$n = 0
foreach ($p in @($optA, $optB, $optC)) {
    $x = 24 + $n * (480 + 24)
    $g.DrawImage($p, $x, 66, 480, 480)
    Draw-Centered $g ([string][char](65 + $n)) $lf ([System.Drawing.Color]::White) $x 14 480 44
    $n++
}
$g.Dispose(); $c[0].Save("$Out\preview_board.png", [System.Drawing.Imaging.ImageFormat]::Png)
foreach ($f in 'A', 'B', 'C') { $i = Get-Item "$Out\preview_$f.png"; "preview_$f.png  " + [Math]::Round($i.Length / 1KB) + " KB" }
"Board: $Out\preview_board.png"
