Add-Type -AssemblyName System.Drawing

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $size

    # === Outer rounded rectangle (app background) ===
    $bgColor = [System.Drawing.Color]::FromArgb(255, 22, 24, 30)  # very dark blue-gray
    $bgBrush = New-Object System.Drawing.SolidBrush $bgColor
    $radius = [int]($s * 0.20)
    $pad = [math]::Max(0, [int]($s * 0.02))
    $rect = New-Object System.Drawing.Rectangle $pad, $pad, ($s - 2*$pad), ($s - 2*$pad)
    $bgPath = New-RoundedRectPath $rect $radius
    $g.FillPath($bgBrush, $bgPath)

    # === Keycap shape (centered, slightly raised look) ===
    $keyPad = [int]($s * 0.16)
    $keyRect = New-Object System.Drawing.Rectangle $keyPad, ([int]($s * 0.18)), ($s - 2*$keyPad), ([int]($s * 0.62))
    $keyRadius = [int]($s * 0.10)

    # Keycap shadow/base (slightly offset down for 3D effect)
    $shadowOffset = [math]::Max(1, [int]($s * 0.04))
    $shadowRect = New-Object System.Drawing.Rectangle $keyRect.X, ($keyRect.Y + $shadowOffset), $keyRect.Width, $keyRect.Height
    $shadowColor = [System.Drawing.Color]::FromArgb(255, 12, 13, 17)
    $shadowBrush = New-Object System.Drawing.SolidBrush $shadowColor
    $shadowPath = New-RoundedRectPath $shadowRect $keyRadius
    $g.FillPath($shadowBrush, $shadowPath)

    # Keycap face
    $keyColor = [System.Drawing.Color]::FromArgb(255, 42, 46, 56)
    $keyBrush = New-Object System.Drawing.SolidBrush $keyColor
    $keyPath = New-RoundedRectPath $keyRect $keyRadius
    $g.FillPath($keyBrush, $keyPath)

    # Subtle top highlight on keycap
    $highlightRect = New-Object System.Drawing.Rectangle ($keyRect.X + [int]($s*0.04)), $keyRect.Y, ($keyRect.Width - [int]($s*0.08)), ([int]($s * 0.06))
    if ($highlightRect.Width -gt 2 -and $highlightRect.Height -gt 0) {
        $highlightColor = [System.Drawing.Color]::FromArgb(40, 255, 255, 255)
        $highlightBrush = New-Object System.Drawing.SolidBrush $highlightColor
        $hlRadius = [math]::Max(1, [int]($s * 0.04))
        $hlPath = New-RoundedRectPath $highlightRect $hlRadius
        $g.FillPath($highlightBrush, $hlPath)
        $highlightBrush.Dispose()
        $hlPath.Dispose()
    }

    # === Orange music note on the keycap ===
    $orange = [System.Drawing.Color]::FromArgb(255, 242, 148, 54)  # warm amber-orange
    $orangeBrush = New-Object System.Drawing.SolidBrush $orange

    # Note positioning - centered on keycap
    $noteCenterX = [int]($s * 0.50)
    $noteCenterY = [int]($s * 0.46)
    $noteScale = $s * 0.0038  # scale factor

    # Note head (tilted ellipse)
    $headW = [int]([math]::Max(2, 52 * $noteScale))
    $headH = [int]([math]::Max(2, 40 * $noteScale))
    $headX = $noteCenterX - [int]($headW * 0.7)
    $headY = $noteCenterY + [int](42 * $noteScale)

    # Save state, rotate for tilted note head
    $oldTransform = $g.Transform.Clone()
    $matrix = New-Object System.Drawing.Drawing2D.Matrix
    $matrix.RotateAt(-20, (New-Object System.Drawing.PointF ($headX + $headW/2), ($headY + $headH/2)))
    $g.MultiplyTransform($matrix)
    $g.FillEllipse($orangeBrush, $headX, $headY, $headW, $headH)
    $g.Transform = $oldTransform

    # Stem
    $stemW = [math]::Max(1, [int](8 * $noteScale))
    $stemX = $headX + $headW - [int]($stemW * 0.6)
    $stemTop = $noteCenterY - [int](30 * $noteScale)
    $stemBottom = $headY + [int]($headH * 0.5)
    $g.FillRectangle($orangeBrush, $stemX, $stemTop, $stemW, ($stemBottom - $stemTop))

    # Flag (curved)
    $flagPenW = [math]::Max(1, [int](7 * $noteScale))
    $flagPen = New-Object System.Drawing.Pen($orange, $flagPenW)
    $flagPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $flagPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $fsx = $stemX + $stemW
    $fsy = $stemTop
    $fex = $fsx + [int](28 * $noteScale)
    $fey = $fsy + [int](40 * $noteScale)
    $flagCurvePath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $flagCurvePath.AddBezier(
        $fsx, $fsy,
        ($fsx + [int](32 * $noteScale)), ($fsy + [int](8 * $noteScale)),
        ($fex + [int](8 * $noteScale)), ($fey - [int](18 * $noteScale)),
        $fex, $fey
    )
    $g.DrawPath($flagPen, $flagCurvePath)

    # Cleanup
    $g.Dispose()
    foreach ($obj in @($bgBrush, $bgPath, $shadowBrush, $shadowPath, $keyBrush, $keyPath,
                       $orangeBrush, $flagPen, $flagCurvePath, $matrix, $oldTransform)) {
        if ($obj) { try { $obj.Dispose() } catch {} }
    }

    return $bmp
}

function New-RoundedRectPath([System.Drawing.Rectangle]$rect, [int]$radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [math]::Min($radius * 2, [math]::Min($rect.Width, $rect.Height))
    if ($d -lt 2) {
        $path.AddRectangle($rect)
        return $path
    }
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

# Generate bitmaps at multiple sizes
$sizes = @(16, 32, 48, 256)
$bitmaps = @()
foreach ($sz in $sizes) {
    $bitmaps += New-IconBitmap $sz
}

# Save as ICO file
$icoPath = Join-Path $PSScriptRoot "CiderKeybinder\Resources\app.ico"
$resDir = Split-Path $icoPath
if (-not (Test-Path $resDir)) { New-Item -ItemType Directory -Path $resDir -Force | Out-Null }

$ms = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ms

# Collect PNG data for each size
$pngDatas = @()
foreach ($bmp in $bitmaps) {
    $pngMs = New-Object System.IO.MemoryStream
    $bmp.Save($pngMs, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngDatas += ,($pngMs.ToArray())
    $pngMs.Dispose()
}

# ICO Header
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)

$dataOffset = 6 + ($sizes.Count * 16)

# Directory entries
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $pngData = $pngDatas[$i]
    $bw.Write([byte]$(if ($sz -ge 256) { 0 } else { $sz }))
    $bw.Write([byte]$(if ($sz -ge 256) { 0 } else { $sz }))
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$pngData.Length)
    $bw.Write([uint32]$dataOffset)
    $dataOffset += $pngData.Length
}

# Image data
foreach ($pngData in $pngDatas) {
    $bw.Write($pngData)
}

[System.IO.File]::WriteAllBytes($icoPath, $ms.ToArray())
$bw.Dispose()
$ms.Dispose()

foreach ($bmp in $bitmaps) { $bmp.Dispose() }

Write-Host "Icon generated at: $icoPath"

# Also save a 256px PNG for reference
$previewBmp = New-IconBitmap 256
$pngPath = Join-Path $PSScriptRoot "CiderKeybinder\Resources\app-preview.png"
$previewBmp.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
$previewBmp.Dispose()
Write-Host "Preview saved at: $pngPath"
