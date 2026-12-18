$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcDir = Join-Path $Root "src"
$AssetsDir = Join-Path $Root "assets"
$OutExe = Join-Path $Root "InternetSpeedMeter.exe"
$IconPath = Join-Path $AssetsDir "app.ico"
$ManifestPath = Join-Path $SrcDir "app.manifest"

if (!(Test-Path $AssetsDir)) {
    New-Item -ItemType Directory -Path $AssetsDir | Out-Null
}

# Generate a crisp 32x32 32-bit ARGB Windows .ico file
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap(32, 32, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

$bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 24, 24, 27))
$borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 70, 70, 80), 1.5)
$g.FillRectangle($bgBrush, 2, 2, 28, 28)
$g.DrawRectangle($borderPen, 2, 2, 28, 28)

$downPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 74, 222, 128), 3.0)
$downPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$downPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$g.DrawLine($downPen, 10, 7, 10, 24)
$g.DrawLine($downPen, 6, 19, 10, 24)
$g.DrawLine($downPen, 14, 19, 10, 24)

$upPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 56, 189, 248), 3.0)
$upPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$upPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$g.DrawLine($upPen, 22, 25, 22, 8)
$g.DrawLine($upPen, 18, 13, 22, 8)
$g.DrawLine($upPen, 26, 13, 22, 8)

$g.Dispose()

# Save as PNG-encoded 32x32 ICO (supported by Windows Vista+ and csc.exe)
$pngStream = New-Object System.IO.MemoryStream
$bmp.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $pngStream.ToArray()
$pngStream.Dispose()
$bmp.Dispose()

$fs = [System.IO.File]::Create($IconPath)
$bw = New-Object System.IO.BinaryWriter($fs)
# ICONDIR
$bw.Write([UInt16]0)      # Reserved
$bw.Write([UInt16]1)      # Type: 1 = Icon
$bw.Write([UInt16]1)      # Count: 1 image
# ICONDIRENTRY
$bw.Write([Byte]32)       # Width
$bw.Write([Byte]32)       # Height
$bw.Write([Byte]0)        # ColorCount
$bw.Write([Byte]0)        # Reserved
$bw.Write([UInt16]1)      # Planes
$bw.Write([UInt16]32)     # BitCount
$bw.Write([UInt32]$pngBytes.Length)
$bw.Write([UInt32]22)     # Offset (6 + 16)
$bw.Write($pngBytes)
$bw.Close()
$fs.Close()

# Locate built-in .NET Framework C# compiler
$csc = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) {
    $csc = "$env:SystemRoot\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (!(Test-Path $csc)) {
    throw "Could not find csc.exe in .NET Framework v4.0.30319."
}

$sources = Get-ChildItem -Path $SrcDir -Filter "*.cs" | ForEach-Object { $_.FullName }

$args = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/out:$OutExe",
    "/win32icon:$IconPath",
    "/win32manifest:$ManifestPath",
    "/reference:System.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll"
) + $sources

Write-Host "Building InternetSpeedMeter.exe..."
& $csc @args
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Build succeeded: $OutExe"
