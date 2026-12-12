$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$assetsDir = Join-Path $root "assets"
if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }

function Draw-PROTechBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size
    $pad = $s * 0.05

    # Rounded dark-tech squircle background with rich gradient
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, ($s - 2*$pad), ($s - 2*$pad))
    $radius = $s * 0.22
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)),
        (New-Object System.Drawing.PointF($s, $s)),
        [System.Drawing.Color]::FromArgb(255, 11, 22, 44),
        [System.Drawing.Color]::FromArgb(255, 15, 42, 74)
    )
    $g.FillPath($bgBrush, $path)

    # Outer cyan/blue neon ring border
    $borderBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)),
        (New-Object System.Drawing.PointF($s, $s)),
        [System.Drawing.Color]::FromArgb(255, 56, 189, 248),
        [System.Drawing.Color]::FromArgb(255, 37, 99, 235)
    )
    $borderPen = New-Object System.Drawing.Pen($borderBrush, [Math]::Max(1.5, $s * 0.035))
    $g.DrawPath($borderPen, $path)

    # Inner hexagonal tech emblem
    $cx = $s * 0.5
    $cy = $s * 0.44
    $r = $s * 0.30
    $hexPts = New-Object System.Drawing.PointF[] 6
    for ($i = 0; $i -lt 6; $i++) {
        $angle = ([Math]::PI / 180.0) * (60 * $i - 90)
        $hexPts[$i] = New-Object System.Drawing.PointF(($cx + $r * [Math]::Cos($angle)), ($cy + $r * [Math]::Sin($angle)))
    }
    $p1 = New-Object System.Drawing.PointF([float]($cx - $r), [float]($cy - $r))
    $p2 = New-Object System.Drawing.PointF([float]($cx + $r), [float]($cy + $r))
    $hexBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $p1,
        $p2,
        [System.Drawing.Color]::FromArgb(45, 56, 189, 248),
        [System.Drawing.Color]::FromArgb(15, 14, 165, 233)
    )
    $g.FillPolygon($hexBrush, $hexPts)
    $hexPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(210, 56, 189, 248), [Math]::Max(1.2, $s * 0.025))
    $g.DrawPolygon($hexPen, $hexPts)

    # Stylized "PT" monogram + lightning accent inside hexagon
    $fontSize = [Math]::Max(7.0, $s * 0.27)
    $font = New-Object System.Drawing.Font("Segoe UI", $fontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center

    $tp1 = New-Object System.Drawing.PointF([float]$cx, [float]($cy - $r))
    $tp2 = New-Object System.Drawing.PointF([float]$cx, [float]($cy + $r))
    $textBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $tp1,
        $tp2,
        [System.Drawing.Color]::FromArgb(255, 248, 250, 252),
        [System.Drawing.Color]::FromArgb(255, 125, 211, 252)
    )
    $textRect = New-Object System.Drawing.RectangleF(0, ($cy - $s*0.18), $s, ($s*0.38))
    $g.DrawString("PT", $font, $textBrush, $textRect, $sf)

    # Bottom accent bar + "PROTech" wordmark for larger sizes (>= 64px)
    if ($size -ge 64) {
        $subFontSize = [Math]::Max(8.0, $s * 0.135)
        $subFont = New-Object System.Drawing.Font("Segoe UI", $subFontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $subRect = New-Object System.Drawing.RectangleF(0, ($s * 0.72), $s, ($s * 0.19))
        $subBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 56, 189, 248))
        $g.DrawString("PROTech", $subFont, $subBrush, $subRect, $sf)
        $subFont.Dispose()
        $subBrush.Dispose()
    } else {
        # Small glowing speed bar under hex for 16/32/48px crispness
        $barW = $s * 0.44
        $barH = [Math]::Max(2.0, $s * 0.07)
        $barBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 56, 189, 248))
        $g.FillRectangle($barBrush, ($cx - $barW/2), ($s * 0.79), $barW, $barH)
        $barBrush.Dispose()
    }

    # Circuit node accents on corners for high-res
    if ($size -ge 128) {
        $dotR = $s * 0.022
        $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(180, 56, 189, 248))
        $g.FillEllipse($dotBrush, ($s*0.15 - $dotR), ($s*0.16 - $dotR), $dotR*2, $dotR*2)
        $g.FillEllipse($dotBrush, ($s*0.85 - $dotR), ($s*0.16 - $dotR), $dotR*2, $dotR*2)
        $dotBrush.Dispose()
    }

    $font.Dispose()
    $sf.Dispose()
    $textBrush.Dispose()
    $hexBrush.Dispose()
    $hexPen.Dispose()
    $borderPen.Dispose()
    $borderBrush.Dispose()
    $bgBrush.Dispose()
    $path.Dispose()
    $g.Dispose()
    return $bmp
}

# Save 512x512 PNG logo
$pngPath = Join-Path $assetsDir "PROTech.png"
$bmp512 = Draw-PROTechBitmap 512
$bmp512.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp512.Dispose()

# Build true multi-size ICO (PNG-encoded entries: 16, 32, 48, 64, 128, 256)
$sizes = @(16, 32, 48, 64, 128, 256)
$pngStreams = @()
foreach ($sz in $sizes) {
    $b = Draw-PROTechBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngStreams += ,($ms.ToArray())
    $ms.Dispose()
    $b.Dispose()
}

$icoPath = Join-Path $assetsDir "PROTech.ico"
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header
$bw.Write([uint16]0)                 # Reserved
$bw.Write([uint16]1)                 # Type = ICO
$bw.Write([uint16]$sizes.Count)      # Image count

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $data = $pngStreams[$i]
    $wByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $hByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($wByte)                # Width
    $bw.Write($hByte)                # Height
    $bw.Write([byte]0)               # ColorCount
    $bw.Write([byte]0)               # Reserved
    $bw.Write([uint16]1)             # Planes
    $bw.Write([uint16]32)            # BitCount
    $bw.Write([uint32]$data.Length)  # BytesInRes
    $bw.Write([uint32]$offset)       # ImageOffset
    $offset += $data.Length
}
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $bw.Write($pngStreams[$i])
}
$bw.Flush()
$bw.Close()
$fs.Close()

Write-Host "Gerados com sucesso:" -ForegroundColor Green
Write-Host " - $pngPath"
Write-Host " - $icoPath"
