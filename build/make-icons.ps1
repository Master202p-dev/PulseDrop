$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-PulseDropBitmap([int]$size, [bool]$isSetup) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size
    $pad = $s * 0.06
    $rectSize = $s - ($pad * 2)
    $radius = $rectSize * 0.235

    $squircle = New-RoundedRectPath $pad $pad $rectSize $rectSize $radius

    # Base dark obsidian glass gradient
    $p0 = New-Object System.Drawing.PointF($pad, $pad)
    $p1 = New-Object System.Drawing.PointF(($pad + $rectSize), ($pad + $rectSize))
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $p0, $p1,
        [System.Drawing.Color]::FromArgb(255, 34, 21, 44),
        [System.Drawing.Color]::FromArgb(255, 13, 12, 19)
    )
    $g.FillPath($bgBrush, $squircle)

    # Clip inside squircle for ambient glows
    $state = $g.Save()
    $g.SetClip($squircle)

    # Rose-crimson center-bottom ambient glow
    $glow1 = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glow1.AddEllipse($s * 0.05, $s * 0.22, $s * 0.90, $s * 0.85)
    $pbg1 = New-Object System.Drawing.Drawing2D.PathGradientBrush($glow1)
    if ($isSetup) {
        $pbg1.CenterColor = [System.Drawing.Color]::FromArgb(165, 16, 185, 129)
    } else {
        $pbg1.CenterColor = [System.Drawing.Color]::FromArgb(175, 255, 45, 106)
    }
    $pbg1.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 255, 45, 106))
    $g.FillPath($pbg1, $glow1)

    # Soft violet upper-right glow
    $glow2 = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glow2.AddEllipse($s * 0.30, -$s * 0.12, $s * 0.82, $s * 0.72)
    $pbg2 = New-Object System.Drawing.Drawing2D.PathGradientBrush($glow2)
    if ($isSetup) {
        $pbg2.CenterColor = [System.Drawing.Color]::FromArgb(135, 10, 132, 255)
    } else {
        $pbg2.CenterColor = [System.Drawing.Color]::FromArgb(120, 191, 90, 242)
    }
    $pbg2.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 191, 90, 242))
    $g.FillPath($pbg2, $glow2)

    # Subtle top glass reflection highlight
    $glossH = [float]($rectSize * 0.45)
    $glossRect = New-Object System.Drawing.RectangleF([float]$pad, [float]$pad, [float]$rectSize, $glossH)
    $glossBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $glossRect,
        [System.Drawing.Color]::FromArgb(40, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(0, 255, 255, 255),
        [System.Drawing.Drawing2D.LinearGradientMode]::Vertical
    )
    $glossBrush.WrapMode = [System.Drawing.Drawing2D.WrapMode]::TileFlipXY
    $g.FillRectangle($glossBrush, [float]$pad, [float]$pad, [float]$rectSize, [float]($glossH - 1.5))

    # Glowing soft concentric pulse rings
    $cx = $s * 0.5
    $cy = $s * 0.5
    $ringPen1 = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(55, 255, 255, 255), [Math]::Max(1.0, $s * 0.010))
    $g.DrawEllipse($ringPen1, $cx - $s * 0.34, $cy - $s * 0.34, $s * 0.68, $s * 0.68)

    # Center vibrant circle/pill drop emblem
    $ew = $s * 0.54
    $eh = $s * 0.54
    $ex0 = $cx - $ew * 0.5
    $ey0 = $cy - $eh * 0.5
    $emblemPath = New-RoundedRectPath $ex0 $ey0 $ew $eh ($ew * 0.32)
    $ep0 = New-Object System.Drawing.PointF($ex0, $ey0)
    $ep1 = New-Object System.Drawing.PointF(($ex0 + $ew), ($ey0 + $eh))
    $ec1 = if ($isSetup) { [System.Drawing.Color]::FromArgb(255, 52, 211, 153) } else { [System.Drawing.Color]::FromArgb(255, 255, 59, 115) }
    $ec2 = if ($isSetup) { [System.Drawing.Color]::FromArgb(255, 10, 132, 255) } else { [System.Drawing.Color]::FromArgb(255, 217, 20, 88) }
    $emblemBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($ep0, $ep1, $ec1, $ec2)
    $g.FillPath($emblemBrush, $emblemPath)

    # Subtle inner gloss on emblem
    $embRim = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(120, 255, 255, 255), [Math]::Max(1.0, $s * 0.012))
    $g.DrawPath($embRim, $emblemPath)

    # Stylized white Play-to-Drop arrow glyph inside the emblem
    $arrowPen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, [Math]::Max(2.0, $s * 0.064))
    $arrowPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $arrowPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $arrowPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    # Vertical stem
    $g.DrawLine($arrowPen, [float]$cx, [float]($cy - $s * 0.145), [float]$cx, [float]($cy + $s * 0.085))
    # Chevron pointing down
    $cPt1 = New-Object System.Drawing.PointF(($cx - $s * 0.125), ($cy + $s * 0.005))
    $cPt2 = New-Object System.Drawing.PointF($cx, ($cy + $s * 0.125))
    $cPt3 = New-Object System.Drawing.PointF(($cx + $s * 0.125), ($cy + $s * 0.005))
    $chev = [System.Drawing.PointF[]]@($cPt1, $cPt2, $cPt3)
    $g.DrawLines($arrowPen, $chev)

    # Tiny glowing play bar at bottom
    $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(235, 255, 255, 255))
    $barW = $s * 0.24
    $barH = [Math]::Max(1.8, $s * 0.044)
    $barPath = New-RoundedRectPath ($cx - $barW * 0.5) ($cy + $s * 0.165) $barW $barH ($barH * 0.5)
    $g.FillPath($dotBrush, $barPath)

    # Subtle pulsing side spark dots (signature PulseDrop motif)
    $spBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(220, 255, 210, 228))
    $spR = $s * 0.024
    $g.FillEllipse($spBrush, $s * 0.19 - $spR, $s * 0.22 - $spR, $spR * 2, $spR * 2)
    $spBrush2 = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(190, 210, 175, 255))
    $spR2 = $s * 0.019
    $g.FillEllipse($spBrush2, $s * 0.81 - $spR2, $s * 0.24 - $spR2, $spR2 * 2, $spR2 * 2)

    $g.Restore($state)

    # Outer luminous rim border
    $rc1 = if ($isSetup) { [System.Drawing.Color]::FromArgb(200, 110, 231, 183) } else { [System.Drawing.Color]::FromArgb(200, 255, 108, 152) }
    $rc2 = if ($isSetup) { [System.Drawing.Color]::FromArgb(120, 56, 189, 248) } else { [System.Drawing.Color]::FromArgb(120, 191, 90, 242) }
    $rimBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($p0, $p1, $rc1, $rc2)
    $rimPen = New-Object System.Drawing.Pen($rimBrush, [Math]::Max(1.2, $s * 0.018))
    $g.DrawPath($rimPen, $squircle)

    $g.Dispose()
    return $bmp
}

function Save-MultiSizeIco([string]$icoPath, [bool]$isSetup) {
    $sizes = @(16, 24, 32, 48, 64, 128, 256)
    $master = Render-PulseDropBitmap 512 $isSetup
    $pngList = New-Object System.Collections.Generic.List[byte[]]

    foreach ($sz in $sizes) {
        $resized = New-Object System.Drawing.Bitmap($sz, $sz, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($resized)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.DrawImage($master, 0, 0, $sz, $sz)
        $g.Dispose()

        $ms = New-Object System.IO.MemoryStream
        $resized.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngList.Add($ms.ToArray())
        $ms.Dispose()
        $resized.Dispose()
    }
    $master.Dispose()

    $fs = [System.IO.File]::Create($icoPath)
    $bw = New-Object System.IO.BinaryWriter($fs)
    # ICONDIR
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$sizes.Count)

    $offset = 6 + (16 * $sizes.Count)
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $sz = $sizes[$i]
        $data = $pngList[$i]
        $bw.Write([byte]$(if ($sz -ge 256) { 0 } else { $sz }))
        $bw.Write([byte]$(if ($sz -ge 256) { 0 } else { $sz }))
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]32)
        $bw.Write([uint32]$data.Length)
        $bw.Write([uint32]$offset)
        $offset += $data.Length
    }
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $bw.Write($pngList[$i])
    }
    $bw.Flush()
    $fs.Close()
}

$root = Split-Path -Parent $PSScriptRoot
$iconPng = Join-Path $root "docs\assets\icon.png"
$setupPng = Join-Path $root "docs\assets\setup-icon.png"
$iconIco = Join-Path $root "build\icon.ico"
$setupIco = Join-Path $root "build\setup.ico"

New-Item -ItemType Directory -Force -Path (Join-Path $root "docs\assets") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $root "build") | Out-Null

$mainBmp = Render-PulseDropBitmap 512 $false
$mainBmp.Save($iconPng, [System.Drawing.Imaging.ImageFormat]::Png)
$mainBmp.Dispose()

$setupBmp = Render-PulseDropBitmap 256 $true
$setupBmp.Save($setupPng, [System.Drawing.Imaging.ImageFormat]::Png)
$setupBmp.Dispose()

Save-MultiSizeIco $iconIco $false
Save-MultiSizeIco $setupIco $true

Write-Host "Generated icons: $iconIco, $setupIco, $iconPng"
