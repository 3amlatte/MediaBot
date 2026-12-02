param(
    [string]$Png = "D:\Documents\Projects\MediaRenamer\assets\logo-v4.png",
    [string]$Ico = "D:\Documents\Projects\MediaRenamer\assets\MediaBot.ico",
    [string]$Preview = "C:\Users\Admin\AppData\Local\Temp\opencode\icon-final-preview.png",
    [switch]$NoIco
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# MediaBot icon: orange tile, white monitor, cyan screen, white play glyph.
# Drawn as vectors per size so 16-32 px stay sharp. The stand appears from 32 px up.

function New-RoundedPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function Fill-Round($g, $brush, [float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-RoundedPath $x $y $w $h $r
    $g.FillPath($brush, $p)
    $p.Dispose()
}

function Draw-Icon($g, [int]$s) {
    $f = [float]$s
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $tile = New-RoundedPath 0 0 $f $f ($f * 0.22)
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF 0, 0),
        (New-Object System.Drawing.PointF $f, $f),
        [System.Drawing.Color]::FromArgb(255, 248, 166, 26),
        [System.Drawing.Color]::FromArgb(255, 238, 116, 0))
    $g.FillPath($bg, $tile)
    $bg.Dispose(); $tile.Dispose()

    $white = [System.Drawing.Brushes]::White
    $cyan = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 0, 178, 226))

    # antenna nub
    Fill-Round $g $white ($f * 0.466) ($f * 0.15) ($f * 0.068) ($f * 0.115) ($f * 0.034)

    # monitor body and screen
    Fill-Round $g $white ($f * 0.075) ($f * 0.245) ($f * 0.85) ($f * 0.56) ($f * 0.09)
    Fill-Round $g $cyan ($f * 0.165) ($f * 0.335) ($f * 0.67) ($f * 0.385) ($f * 0.045)

    # play glyph (slightly larger on the smallest sizes)
    $tx = 0.445; $ty = 0.435; $tw = 0.145; $th = 0.18
    if ($s -le 24) { $tx = 0.425; $ty = 0.41; $tw = 0.17; $th = 0.20 }
    $tri = New-Object System.Drawing.Drawing2D.GraphicsPath
    $tri.AddPolygon([System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF ([float]($f * $tx)), ([float]($f * $ty))),
        (New-Object System.Drawing.PointF ([float]($f * $tx)), ([float]($f * ($ty + $th)))),
        (New-Object System.Drawing.PointF ([float]($f * ($tx + $tw))), ([float]($f * ($ty + $th / 2))))
    ))
    $g.FillPath($white, $tri); $tri.Dispose()

    # stand, omitted when it would turn into noise
    if ($s -ge 32) {
        Fill-Round $g $white ($f * 0.455) ($f * 0.795) ($f * 0.09) ($f * 0.06) ($f * 0.02)
        Fill-Round $g $white ($f * 0.35) ($f * 0.85) ($f * 0.30) ($f * 0.045) ($f * 0.02)
    }

    $cyan.Dispose()
}

function New-IconBitmap([int]$s) {
    $bmp = New-Object -TypeName System.Drawing.Bitmap -ArgumentList @($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    Draw-Icon $g $s
    $g.Dispose()
    return $bmp
}

# 1024 source PNG
$big = New-IconBitmap 1024
$big.Save($Png, [System.Drawing.Imaging.ImageFormat]::Png)
$big.Dispose()

# Multi-size ICO (PNG-compressed frames)
if (-not $NoIco) {
    $sizes = 16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 96, 128, 256
    $frames = New-Object System.Collections.Generic.List[byte[]]
    foreach ($size in $sizes) {
        $bmp = New-IconBitmap $size
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $frames.Add($ms.ToArray())
        $ms.Dispose()
        $bmp.Dispose()
    }

    $out = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter $out
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)

    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $size = $sizes[$i]
        $dim = 0
        if ($size -lt 256) { $dim = $size }
        $writer.Write([byte]$dim)
        $writer.Write([byte]$dim)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frames[$i].Length)
        $writer.Write([uint32]$offset)
        $offset += $frames[$i].Length
    }
    foreach ($data in $frames) { $writer.Write($data) }
    $writer.Flush()
    [System.IO.File]::WriteAllBytes($Ico, $out.ToArray())
    $writer.Dispose(); $out.Dispose()
}

# Preview sheet: 1:1 strip on a dark background, plus a magnified row
$sizes = 16, 24, 32, 48, 64, 128, 256
$gap = 24
$row1W = 20 + (($sizes | Measure-Object -Sum).Sum + $gap * ($sizes.Count - 1)) + 20
$zoomSizes = 16, 24, 32, 48
$zoom = 6
$row2W = 20 + (($zoomSizes | Measure-Object -Sum).Sum * $zoom + 24 * ($zoomSizes.Count - 1)) + 20
$width = [int][Math]::Max($row1W, $row2W)
$row1H = 256 + 30
$row2H = 48 * $zoom + 30
$height = [int](30 + $row1H + 34 + $row2H)

$sheet = New-Object -TypeName System.Drawing.Bitmap -ArgumentList @($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($sheet)
$g.Clear([System.Drawing.Color]::FromArgb(255, 28, 28, 28))
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$font = New-Object System.Drawing.Font "Segoe UI", 8
$headFont = New-Object System.Drawing.Font "Segoe UI", 9, ([System.Drawing.FontStyle]::Bold)
$gray = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 190, 190, 190))
$g.DrawString("1:1 (actual pixels, dark taskbar)", $headFont, $gray, 10, 6)

$x = 20
foreach ($s in $sizes) {
    $b = New-IconBitmap $s
    $g.DrawImage($b, [float]$x, [float](30), [float]$s, [float]$s)
    $g.DrawString("$s", $font, $gray, [float]($x + $s / 2 - 6), [float](30 + $s + 4))
    $b.Dispose()
    $x += $s + $gap
}

$y2 = 30 + $row1H + 28
$g.DrawString("magnified x6", $headFont, $gray, 10, ($y2 - 18))
$x = 20
foreach ($s in $zoomSizes) {
    $b = New-IconBitmap $s
    $g.DrawImage($b, [float]$x, [float]$y2, [float]($s * $zoom), [float]($s * $zoom))
    $g.DrawString("$s", $font, $gray, [float]($x + $s * $zoom / 2 - 6), [float]($y2 + $s * $zoom + 4))
    $b.Dispose()
    $x += $s * $zoom + 24
}

$g.Dispose()
$sheet.Save($Preview, [System.Drawing.Imaging.ImageFormat]::Png)
$sheet.Dispose()

Write-Host "Wrote $Png"
if (-not $NoIco) { Write-Host "Wrote $Ico" }
Write-Host "Wrote $Preview"
