param(
    [Parameter(Mandatory)][ValidateSet('10','11')][string]$Windows,
    [Parameter(Mandatory)][string]$Executable,
    [Parameter(Mandatory)][string]$ReportFolder,
    [switch]$FreshImage,
    [string]$Fixture
)
$ErrorActionPreference = 'Stop'
if (!$FreshImage) { throw 'Run this on a fresh Windows installation or reverted clean VM, then pass -FreshImage.' }
$os = Get-ItemProperty 'HKLM:/SOFTWARE/Microsoft/Windows NT/CurrentVersion'
$build = [int]$os.CurrentBuildNumber
if ($build -lt 10240) { throw "Unsupported Windows build: $build" }
$actual = if ($build -ge 22000) { '11' } else { '10' }
if ($actual -ne $Windows) { throw "This host reports Windows $actual (build $build), not Windows $Windows." }
if (![Environment]::Is64BitOperatingSystem) { throw 'This distribution targets Windows x64.' }

$app = (Resolve-Path -LiteralPath $Executable).Path
$fixturePath = if ($Fixture) { (Resolve-Path -LiteralPath $Fixture).Path } else { $null }
New-Item -ItemType Directory -Force $ReportFolder | Out-Null
$report = (Resolve-Path -LiteralPath $ReportFolder).Path
$suite = Join-Path $PSScriptRoot 'test-release.ps1'
& $suite -Executable $app -Fixture $fixturePath -ReportFolder $report
if (!$?) { throw 'The executable did not pass the release checks.' }
@{
    windows = $actual
    build = $build
    revision = $os.UBR
    edition = $os.EditionID
    architecture = $env:PROCESSOR_ARCHITECTURE
    cleanImageConfirmedByOperator = $true
    executableSha256 = (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash
    prerecordedCameraFixturePassed = [bool]$fixturePath
    recordedUtc = [DateTime]::UtcNow.ToString('o')
} | ConvertTo-Json | Set-Content -Encoding UTF8 (Join-Path $report "windows-$actual-evidence.json")
