# Brings a git copy of the app up to date. Only ever moves forward: your own changes and commits are never
# overwritten. Used by start.ps1; tests\launcher.ps1 tries it against made-up repositories.

# Runs a program without a window, calling $Idle while waiting so a window stays alive.
function Invoke-Quiet([string] $File, [string] $Arguments, [string] $Folder, [int] $Seconds, [scriptblock] $Idle) {
    $info = New-Object Diagnostics.ProcessStartInfo $File, $Arguments
    $info.WorkingDirectory = $Folder
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.EnvironmentVariables['GIT_TERMINAL_PROMPT'] = '0'   # never sit waiting for a password
    try { $process = [Diagnostics.Process]::Start($info) }
    catch { return @{ Ok = $false; Text = $_.Exception.Message } }
    $output = $process.StandardOutput.ReadToEndAsync()
    $errors = $process.StandardError.ReadToEndAsync()
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while (-not $process.HasExited) {
        if ($watch.Elapsed.TotalSeconds -gt $Seconds) {
            try { $process.Kill() } catch {}
            return @{ Ok = $false; Text = 'timed out' }
        }
        if ($Idle) { & $Idle }
        Start-Sleep -Milliseconds 30
    }
    return @{ Ok = $process.ExitCode -eq 0; Text = ($output.Result + $errors.Result).Trim() }
}

# Returns a line saying what happened, and whether new files arrived.
function Update-FromGit([string] $Root, [scriptblock] $Idle) {
    function Git([string] $arguments, [int] $seconds = 20) { Invoke-Quiet 'git' $arguments $Root $seconds $Idle }
    function Answer([string] $text, [bool] $updated = $false) { @{ Text = $text; Updated = $updated } }

    if (-not (Test-Path (Join-Path $Root '.git'))) { return Answer 'Not a git copy, so no update check.' }
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { return Answer 'Git is not installed, so no update check.' }
    if (-not (Git 'fetch --quiet').Ok) { return Answer 'Could not check for updates (offline?).' }

    $behind = Git 'rev-list --count HEAD..@{upstream}'
    if (-not $behind.Ok) { return Answer 'This branch has nothing to update from.' }
    if ([int] $behind.Text -eq 0) { return Answer 'Up to date.' }

    $mine = Git 'status --porcelain --untracked-files=no'
    if (-not $mine.Ok -or $mine.Text) { return Answer 'An update is waiting, but you have your own changes: not applied.' }
    if (-not (Git 'merge --ff-only --quiet @{upstream}').Ok) {
        return Answer 'An update is waiting, but could not be applied over your copy.'
    }
    return Answer "Updated ($($behind.Text) new)." $true
}
