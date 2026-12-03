# Tries the updater against made-up repositories in the temp folder. Run: tests\launcher.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path $PSScriptRoot -Parent) 'Launcher\update.ps1')
$top = Join-Path $env:TEMP ('RogueToolbox-update-' + [guid]::NewGuid().ToString('N'))
$failed = 0

function Run([string] $folder, [string] $arguments) {
    $result = Invoke-Quiet 'git' "-c user.name=test -c user.email=test@example.invalid -c core.autocrlf=false $arguments" $folder 30
    if (-not $result.Ok) { throw "git $arguments : $($result.Text)" }
}
function Add-Commit([string] $folder, [string] $file, [string] $text) {
    Set-Content (Join-Path $folder $file) $text
    Run $folder "add $file"
    Run $folder "commit -qm $file"
}
function Check([string] $what, [bool] $ok, [string] $detail) {
    if ($ok) { return }
    $script:failed++
    Write-Host "  FAIL $what ($detail)"
}

try {
    $origin = Join-Path $top 'origin.git'; $author = Join-Path $top 'author'; $mine = Join-Path $top 'mine'
    New-Item -ItemType Directory $top | Out-Null
    Run $top 'init -q --bare -b main origin.git'
    Run $top 'clone -q origin.git author'
    Add-Commit $author 'a.txt' 'one'
    Run $author 'push -q origin HEAD:main'
    Run $top 'clone -q origin.git mine'

    $r = Update-FromGit $mine
    Check 'nothing new' ($r.Text -eq 'Up to date.' -and -not $r.Updated) $r.Text

    Add-Commit $author 'a.txt' 'two'
    Run $author 'push -q origin HEAD:main'
    Set-Content (Join-Path $mine 'a.txt') 'my own edit'
    $r = Update-FromGit $mine
    Check 'own changes are kept' (-not $r.Updated -and (Get-Content (Join-Path $mine 'a.txt')) -eq 'my own edit') $r.Text

    Run $mine 'checkout -q -- a.txt'
    $r = Update-FromGit $mine
    Check 'a clean copy is updated' ($r.Updated -and (Get-Content (Join-Path $mine 'a.txt')) -eq 'two') $r.Text

    Add-Commit $mine 'b.txt' 'mine'
    Add-Commit $author 'c.txt' 'theirs'
    Run $author 'push -q origin HEAD:main'
    $r = Update-FromGit $mine
    Check 'own commits are not merged over' (-not $r.Updated -and -not (Test-Path (Join-Path $mine 'c.txt'))) $r.Text

    Rename-Item $origin 'gone.git'
    $r = Update-FromGit $mine
    Check 'unreachable: says so and carries on' ($r.Text -like 'Could not check*') $r.Text

    $r = Update-FromGit $top
    Check 'not a git copy' ($r.Text -like 'Not a git copy*') $r.Text
}
finally {
    if (Test-Path $top) { Remove-Item -Recurse -Force $top }
}
if ($failed) { Write-Host "$failed failed"; exit 1 }
Write-Host 'updater: all passed'
