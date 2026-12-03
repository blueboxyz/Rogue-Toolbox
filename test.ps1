# Runs the tests. Builds into the temp folder, so it works while the app is running.
#   .\test.ps1             quick checks: no screen, pictures or video needed
#   .\test.ps1 pictures    reading the screenshots in tests\data (slower)
#   .\test.ps1 all
param(
    [ValidateSet('quick', 'pictures', 'all')] [string] $Set = 'quick',
    [int] $LimitSeconds = 300
)
$ErrorActionPreference = 'Stop'
$out = Join-Path $env:TEMP 'RogueToolbox-tests'

# Kills the program and everything it started if it takes too long.
function Invoke-Limited([string] $File, [string] $Arguments, [int] $Seconds) {
    $process = Start-Process $File -ArgumentList $Arguments -NoNewWindow -PassThru
    $null = $process.Handle   # without this the exit code is lost
    if (-not $process.WaitForExit($Seconds * 1000)) {
        taskkill /T /F /PID $process.Id | Out-Null
        Write-Host "TIMEOUT after $Seconds s: $File"
        exit 2
    }
    if ($process.ExitCode -ne 0) { exit $process.ExitCode }
}

$timer = [Diagnostics.Stopwatch]::StartNew()
Invoke-Limited 'dotnet' "build `"$PSScriptRoot\tests\Tests.csproj`" --artifacts-path `"$out`" -nologo -v quiet -nodeReuse:false" 180
Invoke-Limited "$out\bin\Tests\debug\Tests.exe" "$Set `"$PSScriptRoot`"" $LimitSeconds
Write-Host ("took {0:n0} s" -f $timer.Elapsed.TotalSeconds)
