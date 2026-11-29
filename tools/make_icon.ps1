$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$icoPath = Join-Path (Split-Path -Parent $root) 'app.ico'

Add-Type -AssemblyName System.Drawing

$size = 64
$bmp = New-Object System.Drawing.Bitmap($size, $size)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

$blue = [System.Drawing.Color]::FromArgb(255, 31, 42, 68)
$light = [System.Drawing.Color]::FromArgb(255, 150, 184, 235)
$red = [System.Drawing.Color]::FromArgb(255, 224, 76, 76)

$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$r = 14
$path.AddArc(0, 0, $r, $r, 180, 90)
$path.AddArc($size - $r - 1, 0, $r, $r, 270, 90)
$path.AddArc($size - $r - 1, $size - $r - 1, $r, $r, 0, 90)
$path.AddArc(0, $size - $r - 1, $r, $r, 90, 90)
$path.CloseFigure()
$brush = New-Object System.Drawing.SolidBrush($blue)
$g.FillPath($brush, $path)

$pen = New-Object System.Drawing.Pen($light, 4)
$g.DrawEllipse($pen, 17, 17, 30, 30)
$pen2 = New-Object System.Drawing.Pen($light, 3)
$g.DrawLine($pen2, 32, 10, 32, 22)
$g.DrawLine($pen2, 32, 42, 32, 54)
$g.DrawLine($pen2, 10, 32, 22, 32)
$g.DrawLine($pen2, 42, 32, 54, 32)
$dot = New-Object System.Drawing.SolidBrush($red)
$g.FillEllipse($dot, 26, 26, 12, 12)

$g.Dispose()
$hIcon = $bmp.GetHicon()
$icon = [System.Drawing.Icon]::FromHandle($hIcon)
$fs = [System.IO.File]::Create($icoPath)
$icon.Save($fs)
$fs.Close()
$icon.Dispose()
$bmp.Dispose()
Write-Host "OK -> $icoPath"
