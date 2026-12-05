param([string]$Source = 'assets/characters/kero-master.png', [string]$Output = 'assets/characters/kero-source.ora')
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem
$bitmap = [Drawing.Bitmap]::new((Resolve-Path $Source).Path)
$archive = [IO.Compression.ZipFile]::Open([IO.Path]::GetFullPath($Output), [IO.Compression.ZipArchiveMode]::Create)
try {
    $mimetype = $archive.CreateEntry('mimetype',[IO.Compression.CompressionLevel]::NoCompression).Open()
    try {
        $bytes = [Text.Encoding]::ASCII.GetBytes('image/openraster')
        $mimetype.Write($bytes,0,$bytes.Length)
    } finally { $mimetype.Dispose() }
    $bands = @(
        @{ Name = 'Hood, face and hair'; Y = 0; Bottom = 574 },
        @{ Name = 'Hoodie, arms and hands'; Y = 574; Bottom = 1050 },
        @{ Name = 'Shorts, socks and shoes'; Y = 1050; Bottom = $bitmap.Height }
    )
    $index = 0
    $stack = foreach ($band in $bands) {
        $index++
        $asset = "data/layer$index.png"
        $region = [Drawing.Rectangle]::new(0,$band.Y,$bitmap.Width,($band.Bottom - $band.Y))
        $layer = $bitmap.Clone($region,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $png = [IO.MemoryStream]::new()
        $stream = $archive.CreateEntry($asset).Open()
        try {
            $layer.Save($png,[Drawing.Imaging.ImageFormat]::Png)
            $png.Position = 0
            $png.CopyTo($stream)
        } finally { $stream.Dispose(); $png.Dispose(); $layer.Dispose() }
        "<layer name='$($band.Name)' src='$asset' opacity='1.0' visibility='visible' composite-op='svg:src-over' x='0' y='$($band.Y)'/>"
    }
    $xml = "<image version='0.0.3' w='$($bitmap.Width)' h='$($bitmap.Height)' name='Kero-chan'><stack>$stack</stack></image>"
    $writer = [IO.StreamWriter]::new($archive.CreateEntry('stack.xml').Open())
    try { $writer.Write($xml) } finally { $writer.Dispose() }
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Resolve-Path $Source).Path,'mergedimage.png') | Out-Null
} finally { $archive.Dispose(); $bitmap.Dispose() }
