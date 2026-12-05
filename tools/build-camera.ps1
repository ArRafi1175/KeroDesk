param([switch]$SkipChecks)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

$work = 'builds/camera'
$assemblyPackage = "$work/python-3.13.17-embed-amd64.zip"
$model = "$work/gesture_recognizer.task"
$faceModel = "$work/face_landmarker.task"
if (!(Test-Path $faceModel) -or (Get-FileHash $faceModel -Algorithm SHA256).Hash -ine "64184E229B263107BC2B804C6625DB1341FF2BB731874B0BCC2FE6544E0BC9FF") { throw "The pinned face model is missing or differs." }
if (!(Test-Path $assemblyPackage) -or (Get-FileHash $assemblyPackage -Algorithm SHA256).Hash -ine
    '9e35319bffedab8b36ad44d8f377cb4f1733bcec257a0b6d04d94f01486ddb38') {
    throw 'The pinned CPython embeddable runtime is missing or the checksum differs.'
}
if (!(Test-Path $model) -or (Get-FileHash $model -Algorithm SHA256).Hash -ine
    '97952348cf6a6a4915c2ea1496b4b37ebabc50cbbf80571435643c455f2b0482') {
    throw 'The pinned Google Gesture Recognizer model is missing or the checksum differs.'
}

$package = Join-Path $work ('stage-' + [Guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $assemblyPackage -DestinationPath $package
$packages = "$package/Lib/site-packages"
New-Item -ItemType Directory -Path $packages, "$package/notices" -Force | Out-Null
Set-Content "$package/python313._pth" -Encoding ascii -Value @('python313.zip', '.', 'Lib/site-packages')
Copy-Item camera/worker.py, $model, $faceModel -Destination $package
Copy-Item "$package/LICENSE.txt" "$package/notices/CPython-LICENSE.txt"
Copy-Item "$work/upstream/MediaPipe-LICENSE.txt", "$work/upstream/MediaPipe-gesture-model-card.pdf" "$package/notices"
Copy-Item THIRD_PARTY_LICENSES.md "$package/notices"

$installed = '.venv/Lib/site-packages'
$modules = @(
    'absl','certifi','cffi','contourpy','cycler','dateutil','flatbuffers','fontTools','kiwisolver','matplotlib','mediapipe',
    'mpl_toolkits','numpy','numpy.libs','packaging','PIL','pycparser','pyparsing','tzdata','cv2',
    'sounddevice.py','_sounddevice.py','_sounddevice_data','_cffi_backend.cp313-win_amd64.pyd','six.py'
)
foreach ($module in $modules) {
    $source = Join-Path $installed $module
    if (Test-Path $source) { Copy-Item -LiteralPath $source -Destination $packages -Recurse }
}
Get-ChildItem "$packages/cv2" -Filter 'opencv_videoio_ffmpeg*.dll' -File |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName }
Get-ChildItem "$packages/_sounddevice_data" -Filter '*-asio.dll' -File -Recurse |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName }

$locked = Get-Content camera/requirements.txt
foreach ($entry in $locked) {
    $name,$version = $entry -split '==',2
    $metadata = Join-Path $installed (($name -replace '-', '_') + "-$version.dist-info")
    if (!(Test-Path $metadata)) { throw "Install the pinned build dependencies from camera/requirements.txt ($entry missing)." }
    $files = Get-ChildItem $metadata -File -Recurse | Where-Object { $_.Name -match 'COPYING|COPYRIGHT|LICENSE|LICENCE|NOTICE' }
    foreach ($file in $files) {
        $relative = $file.FullName.Substring((Resolve-Path $metadata).Path.Length + 1)
        $destination = Join-Path "$package/notices/$name-$version" $relative
        New-Item -ItemType Directory -Force (Split-Path $destination) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination
    }
}
$probeScript = "from pathlib import Path; dlls=list(Path(r'$packages/mediapipe').rglob('*.dll')); tokens=(b'portable_clearcut_uploader', b'play.googleapis.com', b'ClearcutClient'); assert dlls and all(not any(token in data for token in tokens) for data in (dll.read_bytes() for dll in dlls)), 'Unexpected MediaPipe uploader markers'"
& "$package/python.exe" -I -B -c $probeScript
if ($LASTEXITCODE) { throw 'MediaPipe camera privacy fingerprint failed.' }
$env:MPLCONFIGDIR = (Resolve-Path $package).Path
if (!$SkipChecks) {
& "$package/python.exe" -I -B "$package/worker.py" --probe-model --fixtures "$work/fixtures" 2> "$work/model-probe-stderr.txt"
if ($LASTEXITCODE -or (Select-String -Path "$work/model-probe-stderr.txt" -Pattern "clearcut|play.googleapis.com" -Quiet)) { throw 'Embedded camera model probe failed.' }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$runtime = [IO.Path]::GetFullPath("$work/runtime.zip")
$notices = [IO.Path]::GetFullPath("$work/THIRD-PARTY-NOTICES.zip")
if (Test-Path $runtime) { Remove-Item -LiteralPath $runtime }
if (Test-Path $notices) { Remove-Item -LiteralPath $notices }
& "$package/python.exe" -I -B camera/pack_runtime.py $package $runtime
if ($LASTEXITCODE) { throw 'Could not archive the bundled camera runtime.' }
[IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path "$package/notices").Path, $notices)
Write-Output "Camera bundle and notices built in $work."
