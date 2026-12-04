<#
.SYNOPSIS
    Draws the LilCalendar app icon and writes a multi-size .ico file.

.DESCRIPTION
    The icon is a calendar page with a short agenda on an accent-colored tile. Each size is drawn
    separately (not scaled down from the largest) so that the small sizes stay crisp, and each frame
    is stored as a PNG inside the .ico container.

.EXAMPLE
    ./tools/New-AppIcon.ps1
#>
[CmdletBinding()]
param(
    [string] $OutputPath = (Join-Path $PSScriptRoot '..\src\LilCalendar\Assets\LilCalendar.ico'),
    [int[]] $Sizes = @(16, 20, 24, 32, 40, 48, 64, 96, 256)
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundedRectanglePath([System.Drawing.RectangleF] $Rect, [single] $Radius) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $d = [single] [Math]::Min($Radius * 2, [Math]::Min($Rect.Width, $Rect.Height))
    if ($d -le 0) {
        $path.AddRectangle($Rect)
        return , $path
    }
    $path.AddArc($Rect.X, $Rect.Y, $d, $d, 180, 90)
    $path.AddArc($Rect.Right - $d, $Rect.Y, $d, $d, 270, 90)
    $path.AddArc($Rect.Right - $d, $Rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($Rect.X, $Rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return , $path
}

function New-Rect([double] $X, [double] $Y, [double] $Width, [double] $Height) {
    return [System.Drawing.RectangleF]::new([single] $X, [single] $Y, [single] $Width, [single] $Height)
}

function New-IconFrame([int] $Size) {
    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $disposables = [System.Collections.Generic.List[System.IDisposable]]::new()
    try {
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        $s = [double] $Size
        $accent = [System.Drawing.Color]::FromArgb(255, 0x0F, 0x6C, 0xBD)
        $accentDark = [System.Drawing.Color]::FromArgb(255, 0x0A, 0x4F, 0x8C)
        $eventColor = [System.Drawing.Color]::FromArgb(255, 0xC7, 0xE0, 0xF4)

        $whiteBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::White)
        $bandBrush = [System.Drawing.SolidBrush]::new($accentDark)
        $eventBrush = [System.Drawing.SolidBrush]::new($eventColor)
        $accentBrush = [System.Drawing.SolidBrush]::new($accent)
        $disposables.AddRange([System.IDisposable[]] @($whiteBrush, $bandBrush, $eventBrush, $accentBrush))

        # Tile
        $tile = New-Rect 0 0 $s $s
        $tilePath = New-RoundedRectanglePath $tile ($s * 0.22)
        $tileBrush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($tile, $accent, $accentDark, [single] 90.0)
        $disposables.AddRange([System.IDisposable[]] @($tilePath, $tileBrush))
        $g.FillPath($tileBrush, $tilePath)

        # Page
        $inset = [Math]::Max(2.0, [Math]::Round($s * 0.16))
        $pageTop = [Math]::Max(3.0, [Math]::Round($s * 0.22))
        $page = New-Rect $inset $pageTop ($s - ($inset * 2)) ($s - $pageTop - $inset)
        $pagePath = New-RoundedRectanglePath $page ([Math]::Max(1.0, $s * 0.07))
        $disposables.Add($pagePath)
        $g.FillPath($whiteBrush, $pagePath)

        # Header band
        $bandHeight = [Math]::Max(2.0, [Math]::Round($page.Height * 0.24))
        $g.SetClip($pagePath)
        $g.FillRectangle($bandBrush, (New-Rect $page.X $page.Y $page.Width $bandHeight))
        $g.ResetClip()

        # Agenda: three events of different lengths, like a day at a glance
        $padX = [Math]::Max(1.0, [Math]::Round($page.Width * 0.14))
        $areaTop = $page.Y + $bandHeight + [Math]::Max(1.0, [Math]::Round($page.Height * 0.1))
        $areaBottom = $page.Bottom - [Math]::Max(1.0, [Math]::Round($page.Height * 0.1))
        $rows = 3
        $gap = [Math]::Max(1.0, [Math]::Round(($areaBottom - $areaTop) * 0.12))
        $barHeight = [Math]::Max(1.0, [Math]::Floor((($areaBottom - $areaTop) - ($gap * ($rows - 1))) / $rows))
        $widths = @(1.0, 0.6, 0.82)
        $full = $page.Width - ($padX * 2)
        for ($i = 0; $i -lt $rows; $i++) {
            $y = [Math]::Round($areaTop + ($i * ($barHeight + $gap)))
            $w = [Math]::Max(2.0, [Math]::Round($full * $widths[$i]))
            $bar = New-Rect ($page.X + $padX) $y $w $barHeight
            if ($Size -ge 32) {
                $barPath = New-RoundedRectanglePath $bar ([Math]::Min($barHeight / 2, $s * 0.02))
                $g.FillPath($eventBrush, $barPath)
                $barPath.Dispose()
                $g.FillRectangle($accentBrush, (New-Rect $bar.X $bar.Y ([Math]::Max(1.0, [Math]::Round($s * 0.03))) $bar.Height))
            }
            else {
                $g.FillRectangle($accentBrush, $bar)
            }
        }

        # Binder rings
        if ($Size -ge 24) {
            $ringWidth = [Math]::Max(2.0, [Math]::Round($s * 0.07))
            $ringHeight = [Math]::Max(3.0, [Math]::Round($s * 0.14))
            $ringTop = $page.Y - [Math]::Round($ringHeight / 2)
            foreach ($fraction in 0.3, 0.7) {
                $x = [Math]::Round($page.X + ($page.Width * $fraction) - ($ringWidth / 2))
                $ringPath = New-RoundedRectanglePath (New-Rect $x $ringTop $ringWidth $ringHeight) ($ringWidth / 2)
                $g.FillPath($whiteBrush, $ringPath)
                $ringPath.Dispose()
            }
        }
    }
    finally {
        foreach ($item in $disposables) { $item.Dispose() }
        $g.Dispose()
    }

    $stream = [System.IO.MemoryStream]::new()
    try {
        $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
        return , $stream.ToArray()
    }
    finally {
        $stream.Dispose()
        $bitmap.Dispose()
    }
}

$frames = @(foreach ($size in ($Sizes | Sort-Object -Unique)) {
        [pscustomobject]@{ Size = $size; Bytes = [byte[]] (New-IconFrame $size) }
    })

$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
$directory = Split-Path -Parent $OutputPath
if (-not (Test-Path $directory)) {
    New-Item -ItemType Directory -Path $directory | Out-Null
}

$file = [System.IO.File]::Create($OutputPath)
$writer = [System.IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16] 0)
    $writer.Write([uint16] 1)
    $writer.Write([uint16] $frames.Count)
    $offset = 6 + (16 * $frames.Count)
    foreach ($frame in $frames) {
        $dimension = if ($frame.Size -ge 256) { 0 } else { $frame.Size }
        $writer.Write([byte] $dimension)
        $writer.Write([byte] $dimension)
        $writer.Write([byte] 0)
        $writer.Write([byte] 0)
        $writer.Write([uint16] 1)
        $writer.Write([uint16] 32)
        $writer.Write([uint32] $frame.Bytes.Length)
        $writer.Write([uint32] $offset)
        $offset += $frame.Bytes.Length
    }
    foreach ($frame in $frames) {
        $writer.Write($frame.Bytes)
    }
}
finally {
    $writer.Dispose()
}

Write-Host "Wrote $OutputPath with sizes $($frames.Size -join ', ')."
