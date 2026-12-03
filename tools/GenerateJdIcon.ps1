param(
    [string]$OutputIco = "",
    [string]$PreviewPng = ""
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
if ([string]::IsNullOrEmpty($OutputIco)) {
    $OutputIco = Join-Path $root "assets\jd.ico"
}

function New-RoundedRectPath {
    param([System.Drawing.RectangleF]$Rect, [float]$Radius)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $Radius * 2.0
    if ($d -gt $Rect.Width) { $d = $Rect.Width }
    if ($d -gt $Rect.Height) { $d = $Rect.Height }
    $path.AddArc($Rect.X, $Rect.Y, $d, $d, 180, 90)
    $path.AddArc($Rect.Right - $d, $Rect.Y, $d, $d, 270, 90)
    $path.AddArc($Rect.Right - $d, $Rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($Rect.X, $Rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-JdBitmap {
    param([int]$Size)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::Transparent)

    [float]$margin = [Math]::Max(1.0, $Size * 0.045)
    [float]$boxSize = [float]$Size - (2.0 * $margin)
    $boxRect = New-Object System.Drawing.RectangleF($margin, $margin, $boxSize, $boxSize)
    [float]$radius = [float]$Size * 0.22
    $bgPath = New-RoundedRectPath -Rect $boxRect -Radius $radius

    # Dark purple-slate gradient background matching Theme
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.PointF]::new(0, 0),
        [System.Drawing.PointF]::new($Size, $Size),
        [System.Drawing.Color]::FromArgb(255, 38, 31, 60),
        [System.Drawing.Color]::FromArgb(255, 16, 14, 24)
    )
    $g.FillPath($bgBrush, $bgPath)

    # Top subtle highlight sheen
    [float]$sheenH = $boxSize * 0.52
    $sheenRect = New-Object System.Drawing.RectangleF($margin, $margin, $boxSize, $sheenH)
    $sheenBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.PointF]::new(0, $margin),
        [System.Drawing.PointF]::new(0, $margin + $sheenRect.Height),
        [System.Drawing.Color]::FromArgb(36, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(0, 255, 255, 255)
    )
    $g.SetClip($bgPath)
    $g.FillRectangle($sheenBrush, $sheenRect)
    $g.ResetClip()

    # Vibrant orange accent border
    $borderWidth = [Math]::Max(1.3, $Size * 0.055)
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 255, 80, 25), $borderWidth)
    $g.DrawPath($borderPen, $bgPath)

    # Small orange accent bar at bottom
    if ($Size -ge 24) {
        $barW = $Size * 0.36
        $barH = [Math]::Max(2.0, $Size * 0.055)
        $barX = ($Size - $barW) / 2.0
        $barY = $Size - $margin - $Size * 0.13
        $barRect = New-Object System.Drawing.RectangleF($barX, $barY, $barW, $barH)
        $barPath = New-RoundedRectPath -Rect $barRect -Radius ($barH / 2.0)
        $barBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(225, 255, 80, 25))
        $g.FillPath($barBrush, $barPath)
        $barBrush.Dispose()
        $barPath.Dispose()
    }

    # Typography: crisp "J" (white) and "D" (orange)
    $fontSize = $Size * $(if ($Size -le 24) { 0.48 } else { 0.44 })
    $fontFamily = New-Object System.Drawing.FontFamily("Segoe UI")
    $font = New-Object System.Drawing.Font($fontFamily, $fontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)

    $sf = [System.Drawing.StringFormat]::GenericTypographic.Clone()
    $sf.FormatFlags = [System.Drawing.StringFormatFlags]::NoWrap

    $jSize = $g.MeasureString("J", $font, 1000, $sf)
    $dSize = $g.MeasureString("D", $font, 1000, $sf)
    $gap = $Size * 0.02
    $totalW = $jSize.Width + $gap + $dSize.Width
    $startX = ($Size - $totalW) / 2.0 - ($Size * 0.015)
    $yOffset = if ($Size -le 24) { ($Size - $jSize.Height) / 2.0 - ($Size * 0.02) } else { ($Size - $jSize.Height) / 2.0 - ($Size * 0.055) }

    $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(140, 0, 0, 0))
    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 245, 245, 250))
    $orangeBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 88, 30))

    $shadowOffset = [Math]::Max(1.0, $Size * 0.025)
    $g.DrawString("J", $font, $shadowBrush, $startX + $shadowOffset, $yOffset + $shadowOffset, $sf)
    $g.DrawString("D", $font, $shadowBrush, $startX + $jSize.Width + $gap + $shadowOffset, $yOffset + $shadowOffset, $sf)

    $g.DrawString("J", $font, $whiteBrush, $startX, $yOffset, $sf)
    $g.DrawString("D", $font, $orangeBrush, $startX + $jSize.Width + $gap, $yOffset, $sf)

    $shadowBrush.Dispose()
    $whiteBrush.Dispose()
    $orangeBrush.Dispose()
    $sf.Dispose()
    $font.Dispose()
    $fontFamily.Dispose()
    $borderPen.Dispose()
    $sheenBrush.Dispose()
    $bgBrush.Dispose()
    $bgPath.Dispose()
    $g.Dispose()

    return $bmp
}

$sizes = @(16, 24, 32, 48, 64, 256)
$pngStreams = @()
foreach ($sz in $sizes) {
    $bmp = Render-JdBitmap -Size $sz
    if ($sz -eq 256 -and -not [string]::IsNullOrEmpty($PreviewPng)) {
        $previewDir = Split-Path -Parent $PreviewPng
        if (-not [string]::IsNullOrEmpty($previewDir) -and -not (Test-Path $previewDir)) {
            New-Item -ItemType Directory -Force -Path $previewDir | Out-Null
        }
        $bmp.Save($PreviewPng, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngStreams += ,($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$outDir = Split-Path -Parent $OutputIco
if (-not [string]::IsNullOrEmpty($outDir) -and -not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
}

$fs = New-Object System.IO.FileStream($OutputIco, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header (6 bytes)
$bw.Write([UInt16]0)             # Reserved
$bw.Write([UInt16]1)             # Type: 1 = ICO
$bw.Write([UInt16]$sizes.Count)  # Image count

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $data = $pngStreams[$i]
    $dimByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dimByte)              # bWidth
    $bw.Write($dimByte)              # bHeight
    $bw.Write([byte]0)               # bColorCount
    $bw.Write([byte]0)               # bReserved
    $bw.Write([UInt16]1)             # wPlanes
    $bw.Write([UInt16]32)            # wBitCount
    $bw.Write([UInt32]$data.Length)  # dwBytesInRes
    $bw.Write([UInt32]$offset)       # dwImageOffset
    $offset += $data.Length
}

for ($i = 0; $i -lt $sizes.Count; $i++) {
    $bw.Write($pngStreams[$i])
}

$bw.Flush()
$bw.Close()
$fs.Close()

Write-Host "Generated JD icon: $OutputIco ($((Get-Item $OutputIco).Length) bytes)"
