param(
    [string]$Executable = 'builds/KeroDesk.exe',
    [string]$Fixture,
    [string]$ReportFolder = 'builds/verification'
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$source = (Resolve-Path -LiteralPath $Executable).Path
New-Item -ItemType Directory -Force $ReportFolder | Out-Null
$report = (Resolve-Path -LiteralPath $ReportFolder).Path
$isolated = Join-Path $report ('standalone-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $isolated | Out-Null
Copy-Item -LiteralPath $source -Destination "$isolated/KeroDesk.exe"
$copy = Join-Path $isolated 'KeroDesk.exe'
function Invoke-Check([string]$Label, [string]$Arguments, [int]$Timeout) {
    $process = Start-Process -FilePath $copy -ArgumentList $Arguments -WorkingDirectory $isolated -PassThru -WindowStyle Hidden
    if (!$process.WaitForExit($Timeout * 1000)) {
        Stop-Process -Id $process.Id
        throw "$Label timed out."
    }
    if ($process.ExitCode) { throw "$Label failed with exit code $($process.ExitCode). Inspect $report." }
    "$Label passed."
}

Invoke-Check 'Core self-test' '--self-test' 12
Invoke-Check 'WPF smoke test' ('--smoke-test "' + $report + '"') 18
if (!(Test-Path "$report/smoke-result.txt")) { throw 'The smoke test produced no report.' }
if ($Fixture) {
    $imagePath = (Resolve-Path -LiteralPath $Fixture).Path
    Invoke-Check 'Packaged camera fixture round' ('--camera-smoke "' + $imagePath + '" "' + "$report/camera-smoke.txt" + '"') 42
    if (!(Test-Path "$report/camera-smoke.txt")) { throw 'The camera test produced no report.' }
}
Invoke-Check 'Idle benchmark' ('--benchmark "' + "$report/benchmark.txt" + '"') 22
if (!(Test-Path "$report/benchmark.txt")) { throw 'The benchmark produced no report.' }
if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $copy).Hash) {
    throw 'Standalone copy checksum verification failed.'
}
Get-Content "$report/benchmark.txt"
