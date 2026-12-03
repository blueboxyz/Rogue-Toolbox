using System.IO;
using System.Windows;

namespace RogueToolbox;

public partial class App : System.Windows.Application
{
    private Mutex? _only, _beforeRename;

    // Two copies running would each save their own list over the other's, and run every macro twice.
    protected override async void OnStartup(StartupEventArgs e)
    {
        _only = new Mutex(initiallyOwned: true, @"Local\RogueToolbox.Running", out var first);
        // The name from before the rename, so an old copy and this one never run together.
        _beforeRename = new Mutex(initiallyOwned: true, @"Local\RogueHelper.Running", out var noOldCopy);
        if (!first || !noOldCopy)
        {
            MessageBox.Show("Rogue Toolbox is already running. Close that one first.", "Rogue Toolbox",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Environment.Exit(0);
        }
        base.OnStartup(e);

#if SELFUPDATE
        // Only the downloaded exe replaces itself; from source, RogueToolbox.cmd updates through git.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;   // the update window closing must not end the app
        if (Environment.ProcessPath is { } exe
            && await UpdateWindow.RunAsync(exe, Release.Number(GetType().Assembly.GetName().Version?.ToString())!))
        {
            _only.Dispose();   // or the new one would find us still running
            _beforeRename.Dispose();
            System.Diagnostics.Process.Start(exe);
            Shutdown();
            return;
        }
#else
        await Task.CompletedTask;
#endif
        try
        {
            AppFolder.BringOver(AppFolder.Roaming);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Carrying on would start from empty settings and never look for the old ones again.
            MessageBox.Show($"Your settings could not be copied from the old folder, so nothing was changed.\n\n{ex.Message}",
                "Rogue Toolbox", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }
        MainWindow = new MainWindow();
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow.Show();
    }
}
