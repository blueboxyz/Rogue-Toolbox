# The way to start the app: checks git for newer files, builds, then launches, behind a small window.
# Double-click RogueToolbox.cmd in the folder above.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
. (Join-Path $PSScriptRoot 'update.ps1')
$root = Split-Path $PSScriptRoot -Parent

[xml] $layout = @'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Rogue Toolbox" Width="380" SizeToContent="Height" WindowStartupLocation="CenterScreen"
        ResizeMode="NoResize" WindowStyle="ToolWindow">
    <StackPanel Margin="20">
        <TextBlock Text="Rogue Toolbox" FontSize="20" FontWeight="Bold"/>
        <TextBlock x:Name="Status" Margin="0,8,0,10" TextWrapping="Wrap"/>
        <ProgressBar x:Name="Bar" Height="6" IsIndeterminate="True"/>
        <Button x:Name="Close" Content="Close" Margin="0,14,0,0" Padding="16,3" HorizontalAlignment="Right" Visibility="Collapsed"/>
    </StackPanel>
</Window>
'@
$window = [Windows.Markup.XamlReader]::Load((New-Object Xml.XmlNodeReader $layout))
$status = $window.FindName('Status')
$bar = $window.FindName('Bar')
$closed = $false
$window.Add_Closed({ $script:closed = $true })

# Lets the window draw and respond while this script is busy.
$idle = { $window.Dispatcher.Invoke([Action] {}, [Windows.Threading.DispatcherPriority]::Background) }

function Show-Status([string] $text, [int] $milliseconds = 0) {
    $status.Text = $text
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do { & $idle; Start-Sleep -Milliseconds 30 } while ($watch.ElapsedMilliseconds -lt $milliseconds)
}

# Something went wrong with no app to fall back on: say so and wait to be closed.
function Stop-WithMessage([string] $text) {
    $bar.Visibility = 'Collapsed'
    $button = $window.FindName('Close')
    $button.Visibility = 'Visible'
    $button.Add_Click({ $window.Close() })
    $status.Text = $text
    while (-not $script:closed) { & $idle; Start-Sleep -Milliseconds 30 }
    exit 1
}

$window.Show()
try {
    if (Get-Process RogueToolbox, RogueHelper -ErrorAction SilentlyContinue) {
        Show-Status 'Rogue Toolbox is already running.' 1500
        exit 0
    }

    Show-Status 'Checking for updates...'
    $update = Update-FromGit $root $idle
    Show-Status $update.Text 900
    if ($closed) { exit 0 }

    Show-Status $(if ($update.Updated) { 'Building the new version...' } else { 'Starting...' })
    $build = Invoke-Quiet 'dotnet' 'build RogueToolbox.csproj -nologo -v quiet' $root 300 $idle
    $exe = Get-ChildItem (Join-Path $root 'bin\Debug') -Recurse -Filter RogueToolbox.exe -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 1
    if (-not $build.Ok) {
        $log = Join-Path $env:TEMP 'RogueToolbox-build.log'
        $build.Text | Out-File $log -Encoding utf8
        if (-not $exe) { Stop-WithMessage "The app could not be built. Is the .NET 10 SDK installed? Details: $log" }
        Show-Status "The build failed, so the last version is starting. Details: $log" 4000
    }
    if (-not $exe) { Stop-WithMessage 'The app was built but its program was not found.' }
    Start-Process $exe.FullName -WorkingDirectory $root
}
catch {
    Stop-WithMessage "Could not start: $($_.Exception.Message)"
}
finally {
    if (-not $closed) { $window.Close() }
}
