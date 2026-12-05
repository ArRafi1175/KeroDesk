param([switch]$WithCamera, [string]$Output = 'builds/KeroDesk.exe')
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$references = @(
    'WPF/PresentationCore.dll', 'WPF/PresentationFramework.dll', 'WPF/WindowsBase.dll',
    'System.Xaml.dll', 'System.Security.dll', 'System.Data.dll', 'System.Net.Http.dll', 'System.Web.Extensions.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll'
) | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
$speech = Join-Path $env:WINDIR 'Microsoft.NET/assembly/GAC_MSIL/System.Speech/v4.0_4.0.0.0__31bf3856ad364e35/System.Speech.dll'
$references += "/reference:$speech"
$sources = (Get-ChildItem src -Filter *.cs).FullName
New-Item -ItemType Directory -Force (Split-Path $Output) | Out-Null
$camera = @()
if ($WithCamera) {
    if (!(Test-Path builds/camera/runtime.zip)) { throw 'Run tools/build-camera.ps1 first.' }
    $camera = @('/resource:builds/camera/runtime.zip,KeroDesk.Camera.zip', '/resource:builds/camera/THIRD-PARTY-NOTICES.zip,KeroDesk.Licenses.zip')
}
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:x64 /optimize+ "/out:$Output" /win32manifest:src/KeroDesk.manifest /win32icon:assets/branding/pond.ico /resource:assets/characters/kero-cel.png,KeroDesk.Character.png /resource:assets/characters/kero-watch-rear.png,KeroDesk.WatchRear.png /resource:assets/branding/pond.ico,KeroDesk.Icon.ico @references @sources @camera
if ($LASTEXITCODE) { throw "Compilation failed ($LASTEXITCODE)." }
