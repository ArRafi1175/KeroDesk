param(
    [string]$Source = 'assets/characters/kero-cel.png',
    [string]$Output = 'assets/characters/kero-articulated.ora'
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationCore, WindowsBase, System.IO.Compression, System.IO.Compression.FileSystem

$imagePath = (Resolve-Path $Source).Path
$image = [Windows.Media.Imaging.BitmapFrame]::Create([Uri]::new($imagePath))
$rig = (Get-Content -Raw src/Character.cs) + (Get-Content -Raw src/ArticulatedRig.cs)
$parts = [ordered]@{
    'Hood shell' = 'Hood'
    'Bangs' = 'Bangs'
    'Left hair' = 'LooseHair'
    'Right hair' = 'RightHair'
    'Face and hair base' = 'FaceAndHair'
    'Left drawstring' = 'StrapL'
    'Right drawstring' = 'StrapR'
    'Torso' = 'Torso'
    'Waist and shorts' = 'Waist'
    'Left upper sleeve' = 'LeftUpper'
    'Left forearm sleeve' = 'LeftLower'
    'Left hand' = 'LeftHand'
    'Right upper sleeve' = 'RightUpper'
    'Right forearm sleeve' = 'RightLower'
    'Right hand' = 'RightHand'
    'Left thigh' = 'LeftThigh'
    'Left shin' = 'LeftShin'
    'Left shoe' = 'LeftFoot'
    'Right thigh' = 'RightThigh'
    'Right shin' = 'RightShin'
    'Right shoe' = 'RightFoot'
}
$absolute = [IO.Path]::GetFullPath($Output)
if (Test-Path $absolute) { throw "Output already exists: $absolute" }
$archive = [IO.Compression.ZipFile]::Open($absolute,[IO.Compression.ZipArchiveMode]::Create)
try {
    $mimetype = $archive.CreateEntry('mimetype',[IO.Compression.CompressionLevel]::NoCompression).Open()
    try {
        $bytes = [Text.Encoding]::ASCII.GetBytes('image/openraster')
        $mimetype.Write($bytes,0,$bytes.Length)
    } finally { $mimetype.Dispose() }
    $index = 0
    $layers = foreach ($part in $parts.GetEnumerator()) {
        $index++
        $asset = "data/layer$index.png"
        $match = [regex]::Match($rig, 'Geometry ' + $part.Value + ' = Shape\("([^"]+)"\)')
        if (!$match.Success) { throw "Rig mask not found: $($part.Value)" }
        $mask = [Windows.Media.Geometry]::Parse($match.Groups[1].Value)
        $visual = [Windows.Media.DrawingVisual]::new()
        $drawing = $visual.RenderOpen()
        try {
            $drawing.PushClip($mask)
            $drawing.DrawImage($image,[Windows.Rect]::new(0,0,$image.PixelWidth,$image.PixelHeight))
            $drawing.Pop()
        } finally { $drawing.Close() }
        $render = [Windows.Media.Imaging.RenderTargetBitmap]::new($image.PixelWidth,$image.PixelHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
        $render.Render($visual)
        $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($render))
        $stream = $archive.CreateEntry($asset).Open()
        $png = [IO.MemoryStream]::new()
        try {
            $encoder.Save($png)
            $png.Position = 0
            $png.CopyTo($stream)
        } finally { $stream.Dispose(); $png.Dispose() }
        "<layer name='$($part.Key)' src='$asset' opacity='1.0' visibility='visible' composite-op='svg:src-over' x='0' y='0'/>"
    }
    $xml = "<image version='0.0.3' w='$($image.PixelWidth)' h='$($image.PixelHeight)' name='Kero-chan cel rig'><stack>$layers</stack></image>"
    $writer = [IO.StreamWriter]::new($archive.CreateEntry('stack.xml').Open())
    try { $writer.Write($xml) } finally { $writer.Dispose() }
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$imagePath,'mergedimage.png') | Out-Null
} finally { $archive.Dispose() }
