# Creates assets\MicNap.ico (green microphone on a dark tile) in 16, 24, 32, 48, 64 and 256 px.
# Same drawing as src\TrayIcons.cs. Run it only if you change the icon:
#   powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1

Add-Type -AssemblyName System.Drawing

$sizes = 16, 24, 32, 48, 64, 256
$out = Join-Path $PSScriptRoot '..\assets\MicNap.ico'

function New-RoundedPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $d = [Math]::Min($r * 2, [Math]::Min($w, $h))
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

$bg = [System.Drawing.Color]::FromArgb(0x1E, 0x22, 0x28)
$green = [System.Drawing.Color]::FromArgb(0x34, 0xD3, 0x6B)
$pngs = @()

foreach ($size in $sizes) {
    $s = [float]$size
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)

    $tile = New-RoundedPath 0 0 $s $s ($s * 0.22)
    $g.FillPath((New-Object System.Drawing.SolidBrush $bg), $tile)

    $stroke = [Math]::Max(1.5, $s * 0.085)
    $pen = New-Object System.Drawing.Pen $green, $stroke
    $pen.StartCap = 'Round'
    $pen.EndCap = 'Round'
    $brush = New-Object System.Drawing.SolidBrush $green

    $capW = $s * 0.26
    $capH = $s * 0.40
    $g.FillPath($brush, (New-RoundedPath (($s - $capW) / 2) ($s * 0.14) $capW $capH ($capW / 2)))
    $g.DrawArc($pen, $s * 0.29, $s * 0.26, $s * 0.42, $s * 0.40, 0, 180)
    $g.DrawLine($pen, $s * 0.5, $s * 0.66, $s * 0.5, $s * 0.80)
    $g.DrawLine($pen, $s * 0.37, $s * 0.80, $s * 0.63, $s * 0.80)
    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $pngs += , $ms.ToArray()
}

# ICO file: 6-byte header, one 16-byte entry per size, then the PNG images.
$fs = [System.IO.File]::Create($out)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $w.Write([Byte]$dim); $w.Write([Byte]$dim); $w.Write([Byte]0); $w.Write([Byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$pngs[$i].Length); $w.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($png in $pngs) { $w.Write($png) }
$w.Close()
Write-Output "Creato: $out"
