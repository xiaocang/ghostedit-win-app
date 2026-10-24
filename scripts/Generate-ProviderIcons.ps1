param(
    [Parameter(Mandatory = $true)]
    [string]$MagpieIconDirectory,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\src\GhostEdit.App\assets\provider-icons')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase

$icons = @(
    @{ Name = 'openai'; File = 'openai.svg'; Color = '#16866F' },
    @{ Name = 'deepseek'; File = 'deepseek-color.svg'; Color = '#4D6BFE' },
    @{ Name = 'groq'; File = 'groq.svg'; Color = '#F55036' },
    @{ Name = 'zhipu'; File = 'zhipu-color.svg'; Color = '#306EFF' },
    @{ Name = 'kimi'; File = 'kimi.svg'; Color = '#1479FF' },
    @{ Name = 'github'; File = 'github.svg'; Color = '#24292F' },
    @{ Name = 'gemini'; File = 'gemini-color.svg'; Color = '#8B5CF6' },
    @{ Name = 'openrouter'; File = 'openrouter.svg'; Color = '#6366F1' },
    @{ Name = 'claude'; File = 'claude-color.svg'; Color = '#D97757' },
    @{ Name = 'codex'; File = 'codex-color.svg'; Color = '#596DFF' },
    @{ Name = 'ollama'; File = 'ollama.svg'; Color = '#1D4ED8' }
)

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$size = 48
foreach ($item in $icons) {
    $source = Join-Path $MagpieIconDirectory $item.File
    if (-not (Test-Path -LiteralPath $source)) { throw "Missing Magpie icon: $source" }
    [xml]$svg = Get-Content -LiteralPath $source -Raw
    $root = $svg.DocumentElement
    $view = ($root.GetAttribute('viewBox') -split '\s+') | ForEach-Object { [double]$_ }
    if ($view.Count -ne 4 -or $view[2] -le 0 -or $view[3] -le 0) { throw "Unsupported SVG viewBox: $source" }

    $visual = [System.Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $scale = [System.Windows.Media.ScaleTransform]::new($size / $view[2], $size / $view[3])
    $dc.PushTransform($scale)
    $paths = @($root.SelectNodes("//*[local-name()='path']"))
    foreach ($path in $paths) {
        $data = $path.GetAttribute('d')
        if ([string]::IsNullOrWhiteSpace($data)) { continue }
        try { $geometry = [System.Windows.Media.Geometry]::Parse($data) }
        catch { continue }

        $fill = $path.GetAttribute('fill')
        if ([string]::IsNullOrWhiteSpace($fill)) { $fill = $root.GetAttribute('fill') }
        if ([string]::IsNullOrWhiteSpace($fill) -or $fill -eq 'currentColor' -or $fill.StartsWith('url(')) { $fill = $item.Color }
        if ($fill -match '^#fff(?:fff)?$' -and $paths.Count -gt 1) { continue }
        try { $color = [System.Windows.Media.ColorConverter]::ConvertFromString($fill) }
        catch { $color = [System.Windows.Media.ColorConverter]::ConvertFromString($item.Color) }
        $dc.DrawGeometry([System.Windows.Media.SolidColorBrush]::new($color), $null, $geometry)
    }
    $dc.Pop()
    $dc.Close()

    $bitmap = [System.Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [System.Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $destination = Join-Path $OutputDirectory ($item.Name + '.png')
    $stream = [System.IO.File]::Create($destination)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
