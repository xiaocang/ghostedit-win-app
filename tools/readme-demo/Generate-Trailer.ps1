param(
    [string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$width = 960
$height = 540
$frameRate = 12
$frameCount = 96
$mediaDirectory = Join-Path $RepositoryRoot 'docs/media'
$iconPath = Join-Path $RepositoryRoot 'src/GhostEdit.App/assets/ghostedit.png'
$resultPath = Join-Path $mediaDirectory 'result.png'
$outputPath = Join-Path $mediaDirectory 'correction-walkthrough.gif'
$framesDirectory = Join-Path $env:TEMP ("ghostedit-readme-trailer-" + [guid]::NewGuid().ToString('N'))

if (-not (Test-Path -LiteralPath $iconPath)) {
    throw "GhostEdit icon not found: $iconPath"
}
if (-not (Test-Path -LiteralPath $resultPath)) {
    throw "Correction result capture not found: $resultPath"
}

[System.IO.Directory]::CreateDirectory($framesDirectory) | Out-Null
$icon = [System.Drawing.Image]::FromFile($iconPath)
$result = [System.Drawing.Image]::FromFile($resultPath)

function New-Font([float]$size, [System.Drawing.FontStyle]$style = [System.Drawing.FontStyle]::Regular) {
    return [System.Drawing.Font]::new('Segoe UI', $size, $style, [System.Drawing.GraphicsUnit]::Pixel)
}

function New-Brush([string]$hex) {
    return [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml($hex))
}

function Draw-RoundedRectangle(
    [System.Drawing.Graphics]$Graphics,
    [System.Drawing.RectangleF]$Rectangle,
    [float]$Radius,
    [System.Drawing.Brush]$Brush,
    [System.Drawing.Pen]$Pen = $null
) {
    $diameter = $Radius * 2
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc($Rectangle.X, $Rectangle.Y, $diameter, $diameter, 180, 90)
    $path.AddArc($Rectangle.Right - $diameter, $Rectangle.Y, $diameter, $diameter, 270, 90)
    $path.AddArc($Rectangle.Right - $diameter, $Rectangle.Bottom - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($Rectangle.X, $Rectangle.Bottom - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    if ($null -ne $Brush) {
        $Graphics.FillPath($Brush, $path)
    }
    if ($null -ne $Pen) {
        $Graphics.DrawPath($Pen, $path)
    }
    $path.Dispose()
}

function Draw-CenteredText(
    [System.Drawing.Graphics]$Graphics,
    [string]$Text,
    [System.Drawing.Font]$Font,
    [System.Drawing.Brush]$Brush,
    [float]$X,
    [float]$Y,
    [float]$Width,
    [float]$Height
) {
    $format = [System.Drawing.StringFormat]::new()
    $format.Alignment = [System.Drawing.StringAlignment]::Center
    $format.LineAlignment = [System.Drawing.StringAlignment]::Center
    $Graphics.DrawString($Text, $Font, $Brush, [System.Drawing.RectangleF]::new($X, $Y, $Width, $Height), $format)
    $format.Dispose()
}

function Get-Ease([double]$Value) {
    $clamped = [Math]::Max(0, [Math]::Min(1, $Value))
    return 1 - [Math]::Pow(1 - $clamped, 3)
}

function Draw-Background([System.Drawing.Graphics]$Graphics, [int]$Frame) {
    $top = [System.Drawing.Color]::FromArgb(255, 250, 251, 255)
    $bottom = [System.Drawing.Color]::FromArgb(255, 238, 243, 252)
    $background = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.Rectangle]::new(0, 0, $width, $height),
        $top,
        $bottom,
        90
    )
    $Graphics.FillRectangle($background, 0, 0, $width, $height)
    $background.Dispose()

    $glowAlpha = [int](12 + 5 * [Math]::Sin($Frame / 13))
    $glow = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb($glowAlpha, 113, 145, 240))
    $Graphics.FillEllipse($glow, 650, -175, 500, 420)
    $glow.Dispose()
}

function Draw-Header([System.Drawing.Graphics]$Graphics) {
    $Graphics.DrawImage($icon, [System.Drawing.Rectangle]::new(34, 28, 38, 38))
    $nameFont = New-Font 22 ([System.Drawing.FontStyle]::Bold)
    $nameBrush = New-Brush '#262A35'
    $Graphics.DrawString('GhostEdit', $nameFont, $nameBrush, 82, 32)
    $nameFont.Dispose()
    $nameBrush.Dispose()

    $tagBrush = New-Brush '#EEF1F8'
    $tagTextBrush = New-Brush '#687184'
    $tagFont = New-Font 12 ([System.Drawing.FontStyle]::Bold)
    Draw-RoundedRectangle $Graphics ([System.Drawing.RectangleF]::new(807, 32, 119, 28)) 14 $tagBrush
    Draw-CenteredText $Graphics 'FOR WINDOWS' $tagFont $tagTextBrush 807 32 119 28
    $tagBrush.Dispose()
    $tagTextBrush.Dispose()
    $tagFont.Dispose()
}

function Draw-Step([System.Drawing.Graphics]$Graphics, [int]$Frame) {
    $stepFont = New-Font 15 ([System.Drawing.FontStyle]::Bold)
    $mutedBrush = New-Brush '#788195'
    $activeBrush = New-Brush '#526FE8'
    $linePen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 205, 213, 229), 2)

    $labels = @('Select text', 'Press shortcut', 'Review changes')
    $centers = @(208, 480, 752)
    $activeIndex = if ($Frame -lt 39) { 0 } elseif ($Frame -lt 61) { 1 } else { 2 }

    for ($index = 0; $index -lt 2; $index++) {
        $Graphics.DrawLine($linePen, $centers[$index] + 12, 492, $centers[$index + 1] - 12, 492)
    }

    for ($index = 0; $index -lt $labels.Count; $index++) {
        $fillBrush = if ($index -le $activeIndex) { $activeBrush } else { $mutedBrush }
        $Graphics.FillEllipse($fillBrush, $centers[$index] - 10, 482, 20, 20)
        $numberBrush = New-Brush '#FFFFFF'
        $numberFont = New-Font 12 ([System.Drawing.FontStyle]::Bold)
        Draw-CenteredText $Graphics ([string]($index + 1)) $numberFont $numberBrush ($centers[$index] - 10) 482 20 20
        $numberFont.Dispose()
        $numberBrush.Dispose()
        Draw-CenteredText $Graphics $labels[$index] $stepFont $fillBrush ($centers[$index] - 90) 503 180 28
    }

    $stepFont.Dispose()
    $mutedBrush.Dispose()
    $activeBrush.Dispose()
    $linePen.Dispose()
}

function Draw-Editor([System.Drawing.Graphics]$Graphics, [int]$Frame) {
    $progress = Get-Ease (($Frame - 12) / 15)
    $offset = [float](24 * (1 - $progress))
    $shadowBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(22, 28, 45, 75))
    $cardBrush = New-Brush '#FFFFFF'
    $borderPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 220, 225, 235), 1)
    Draw-RoundedRectangle $Graphics ([System.Drawing.RectangleF]::new(58, 136 + $offset, 844, 280)) 20 $shadowBrush
    Draw-RoundedRectangle $Graphics ([System.Drawing.RectangleF]::new(58, 130 + $offset, 844, 280)) 20 $cardBrush $borderPen

    $titleBrush = New-Brush '#F4F6FA'
    Draw-RoundedRectangle $Graphics ([System.Drawing.RectangleF]::new(60, 132 + $offset, 840, 48)) 18 $titleBrush
    $trafficBrush = New-Brush '#CBD2DF'
    foreach ($x in @(84, 102, 120)) {
        $Graphics.FillEllipse($trafficBrush, $x, 151 + $offset, 8, 8)
    }

    $windowFont = New-Font 15 ([System.Drawing.FontStyle]::Bold)
    $windowBrush = New-Brush '#697286'
    Draw-CenteredText $Graphics 'Email draft' $windowFont $windowBrush 345 (141 + $offset) 270 30

    $bodyFont = New-Font 27
    $bodyBrush = New-Brush '#303542'
    $selectionBrush = New-Brush '#DCE7FF'
    $lineOne = 'I has recieve the report yesterday,'
    $lineTwo = "and it don't include the final number."
    $selectionProgress = Get-Ease (($Frame - 23) / 11)
    if ($Frame -ge 23) {
        $Graphics.FillRectangle($selectionBrush, 93, 244 + $offset, [float](470 * $selectionProgress), 39)
        $Graphics.FillRectangle($selectionBrush, 93, 288 + $offset, [float](530 * $selectionProgress), 39)
    }
    $Graphics.DrawString($lineOne, $bodyFont, $bodyBrush, 94, 239 + $offset)
    $Graphics.DrawString($lineTwo, $bodyFont, $bodyBrush, 94, 283 + $offset)

    $bodyFont.Dispose()
    $bodyBrush.Dispose()
    $selectionBrush.Dispose()
    $windowFont.Dispose()
    $windowBrush.Dispose()
    $trafficBrush.Dispose()
    $titleBrush.Dispose()
    $shadowBrush.Dispose()
    $cardBrush.Dispose()
    $borderPen.Dispose()
}

function Draw-Shortcut([System.Drawing.Graphics]$Graphics, [int]$Frame) {
    $progress = Get-Ease (($Frame - 32) / 10)
    if ($Frame -lt 32) {
        return
    }

    $alpha = [int](255 * $progress)
    $labelBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb($alpha, 77, 88, 113))
    $keyBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb($alpha, 255, 255, 255))
    $keyBorder = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb($alpha, 211, 219, 235), 1)
    $keyText = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb($alpha, 42, 49, 66))
    $labelFont = New-Font 16 ([System.Drawing.FontStyle]::Bold)
    $keyFont = New-Font 18 ([System.Drawing.FontStyle]::Bold)

    Draw-CenteredText $Graphics 'Press your shortcut' $labelFont $labelBrush 320 409 320 24
    $keys = @(
        @{ Text = 'Ctrl'; X = 350; W = 72 },
        @{ Text = 'Shift'; X = 435; W = 78 },
        @{ Text = 'G'; X = 526; W = 56 }
    )
    foreach ($key in $keys) {
        Draw-RoundedRectangle $Graphics ([System.Drawing.RectangleF]::new($key.X, 437, $key.W, 36)) 9 $keyBrush $keyBorder
        Draw-CenteredText $Graphics $key.Text $keyFont $keyText $key.X 437 $key.W 36
    }

    $labelBrush.Dispose()
    $keyBrush.Dispose()
    $keyBorder.Dispose()
    $keyText.Dispose()
    $labelFont.Dispose()
    $keyFont.Dispose()
}

function Draw-Result([System.Drawing.Graphics]$Graphics, [int]$Frame) {
    if ($Frame -lt 52) {
        return
    }

    $progress = Get-Ease (($Frame - 52) / 10)
    $labelFont = New-Font 18 ([System.Drawing.FontStyle]::Bold)
    $labelBrush = New-Brush '#30384B'
    Draw-CenteredText $Graphics 'Review the changes' $labelFont $labelBrush 260 140 440 32

    $imageWidth = [float](920 * $progress)
    $imageHeight = [float]($result.Height * ($imageWidth / $result.Width))
    $imageX = [float](($width - $imageWidth) / 2)
    $imageY = [float](214 + (1 - $progress) * 22)
    if ($progress -gt 0) {
        $shadow = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb([int](20 * $progress), 24, 36, 58))
        Draw-RoundedRectangle $Graphics ([System.Drawing.RectangleF]::new($imageX, $imageY + 4, $imageWidth, $imageHeight + 2)) 12 $shadow
        $Graphics.DrawImage($result, [System.Drawing.RectangleF]::new($imageX, $imageY, $imageWidth, $imageHeight))
        $shadow.Dispose()
    }

    $labelFont.Dispose()
    $labelBrush.Dispose()
}

function Draw-Frame([int]$Frame, [string]$Path) {
    $bitmap = [System.Drawing.Bitmap]::new($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $graphics.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

    Draw-Background $graphics $Frame

    if ($Frame -lt 16) {
        $introProgress = Get-Ease ($Frame / 12)
        $logoSize = [int](58 + 25 * $introProgress)
        $logoX = [int](($width - $logoSize) / 2)
        $logoOpacity = [int](255 * $introProgress)
        $imageAttributes = [System.Drawing.Imaging.ImageAttributes]::new()
        $matrix = [System.Drawing.Imaging.ColorMatrix]::new()
        $matrix.Matrix33 = [single]($logoOpacity / 255)
        $imageAttributes.SetColorMatrix($matrix)
        $graphics.DrawImage(
            $icon,
            [System.Drawing.Rectangle]::new($logoX, 106, $logoSize, $logoSize),
            0,
            0,
            $icon.Width,
            $icon.Height,
            [System.Drawing.GraphicsUnit]::Pixel,
            $imageAttributes
        )
        $imageAttributes.Dispose()

        $titleFont = New-Font 39 ([System.Drawing.FontStyle]::Bold)
        $titleBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb($logoOpacity, 37, 43, 58))
        Draw-CenteredText $graphics 'Proofreading, right where you write.' $titleFont $titleBrush 85 206 790 66
        $subtitleFont = New-Font 19
        $subtitleBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb($logoOpacity, 98, 108, 128))
        Draw-CenteredText $graphics 'One shortcut. A clear view of every change.' $subtitleFont $subtitleBrush 140 280 680 40
        $titleFont.Dispose()
        $titleBrush.Dispose()
        $subtitleFont.Dispose()
        $subtitleBrush.Dispose()
    } else {
        Draw-Header $graphics

        if ($Frame -lt 52) {
            $titleFont = New-Font 30 ([System.Drawing.FontStyle]::Bold)
            $titleBrush = New-Brush '#30384B'
            Draw-CenteredText $graphics 'Select. Shortcut. Review.' $titleFont $titleBrush 170 78 620 46
            $titleFont.Dispose()
            $titleBrush.Dispose()
            Draw-Editor $graphics $Frame
            Draw-Shortcut $graphics $Frame
        } else {
            Draw-Result $graphics $Frame
            $closingFont = New-Font 22 ([System.Drawing.FontStyle]::Bold)
            $closingBrush = New-Brush '#30384B'
            Draw-CenteredText $graphics "Copy when you're ready." $closingFont $closingBrush 230 365 500 42
            $closingFont.Dispose()
            $closingBrush.Dispose()
        }

        Draw-Step $graphics $Frame
    }

    $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $bitmap.Dispose()
}

try {
    for ($frame = 0; $frame -lt $frameCount; $frame++) {
        $path = Join-Path $framesDirectory ('frame-{0:D3}.png' -f $frame)
        Draw-Frame $frame $path
    }

    $filter = 'fps=12,scale=960:-1:flags=lanczos,split[s0][s1];[s0]palettegen=max_colors=128:stats_mode=full[p];[s1][p]paletteuse=dither=bayer:bayer_scale=3'
    & ffmpeg -hide_banner -loglevel error -y -framerate $frameRate -i (Join-Path $framesDirectory 'frame-%03d.png') -vf $filter -loop 0 $outputPath
    if ($LASTEXITCODE -ne 0) {
        throw "ffmpeg failed with exit code $LASTEXITCODE"
    }
}
finally {
    $icon.Dispose()
    $result.Dispose()
    $resolvedFramesDirectory = [System.IO.Path]::GetFullPath($framesDirectory)
    $resolvedTempDirectory = [System.IO.Path]::GetFullPath($env:TEMP).TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
    if ($resolvedFramesDirectory.StartsWith($resolvedTempDirectory, [System.StringComparison]::OrdinalIgnoreCase)) {
        Remove-Item -LiteralPath $resolvedFramesDirectory -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Output "Generated $outputPath"
