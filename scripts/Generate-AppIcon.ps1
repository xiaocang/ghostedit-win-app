$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$assetDir = Join-Path $repoRoot 'src\GhostEdit.App\assets'
New-Item -ItemType Directory -Path $assetDir -Force | Out-Null
$ghostPath = 'M50 6 C78 6 90 18 90 40 L90 70 C90 86 84 94 74 94 C66 94 64 76 62 76 C58 76 56 94 50 94 C44 94 42 76 38 76 C34 76 32 94 26 94 C16 94 10 86 10 70 L10 40 C10 18 22 6 50 6Z'
$bodyBrush = [System.Windows.Media.SolidColorBrush]::new([System.Windows.Media.Color]::FromRgb(56, 59, 68))
$cutoutBrush = [System.Windows.Media.SolidColorBrush]::new([System.Windows.Media.Color]::FromRgb(250, 248, 242))
$mouthPen = [System.Windows.Media.Pen]::new($cutoutBrush, 7)
$mouthPen.StartLineCap = [System.Windows.Media.PenLineCap]::Round
$mouthPen.EndLineCap = [System.Windows.Media.PenLineCap]::Round
$bodyGeometry = [System.Windows.Media.Geometry]::Parse($ghostPath)
$mouthGeometry = [System.Windows.Media.Geometry]::Parse('M40 56 C46 70 54 70 60 56')

function New-GhostPng([int]$size) {
    $visual = [System.Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    $context.PushTransform([System.Windows.Media.ScaleTransform]::new($size / 100.0, $size / 100.0))
    $context.DrawGeometry($bodyBrush, $null, $bodyGeometry)
    $context.DrawEllipse($cutoutBrush, $null, [System.Windows.Point]::new(34, 40), 9, 14)
    $context.DrawEllipse($cutoutBrush, $null, [System.Windows.Point]::new(66, 40), 9, 14)
    $context.DrawGeometry($null, $mouthPen, $mouthGeometry)
    $context.Pop()
    $context.Close()

    $bitmap = [System.Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [System.Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [System.IO.MemoryStream]::new()
    try { $encoder.Save($stream); return ,$stream.ToArray() }
    finally { $stream.Dispose() }
}

$png = New-GhostPng 256
[System.IO.File]::WriteAllBytes((Join-Path $assetDir 'ghostedit.png'), $png)

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$images = @($sizes | ForEach-Object { [pscustomobject]@{ Size = $_; Bytes = (New-GhostPng $_) } })
$stream = [System.IO.MemoryStream]::new()
$writer = [System.IO.BinaryWriter]::new($stream)
try {
    $writer.Write([UInt16]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]$images.Count)
    $offset = 6 + (16 * $images.Count)
    foreach ($image in $images) {
        $dimension = if ($image.Size -eq 256) { [byte]0 } else { [byte]$image.Size }
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([UInt16]1)
        $writer.Write([UInt16]32)
        $writer.Write([UInt32]$image.Bytes.Length)
        $writer.Write([UInt32]$offset)
        $offset += $image.Bytes.Length
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image.Bytes) }
    [System.IO.File]::WriteAllBytes((Join-Path $assetDir 'ghostedit.ico'), $stream.ToArray())
}
finally {
    $writer.Dispose()
    $stream.Dispose()
}

Write-Output "Generated GhostEdit app icon assets in $assetDir"
