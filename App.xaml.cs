using System.Windows;

namespace RogueHelper;

public partial class App : System.Windows.Application
{
    private Mutex? _only;

    // Two copies running would each save their own list over the other's, and run every macro twice.
    protected override async void OnStartup(StartupEventArgs e)
    {
        _only = new Mutex(initiallyOwned: true, @"Local\RogueHelper.Running", out var first);
        if (!first)
        {
            MessageBox.Show("RogueHelper is already running. Close that one first.", "RogueHelper",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Environment.Exit(0);
        }
        base.OnStartup(e);

#if SELFUPDATE
        // Only the downloaded exe replaces itself; from source, RogueHelper.cmd updates through git.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;   // the update window closing must not end the app
        if (Environment.ProcessPath is { } exe
            && await UpdateWindow.RunAsync(exe, Release.Number(GetType().Assembly.GetName().Version?.ToString())!))
        {
            _only.Dispose();   // or the new one would find us still running
            System.Diagnostics.Process.Start(exe);
            Shutdown();
            return;
        }
#else
        await Task.CompletedTask;
#endif
        MainWindow = new MainWindow();
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow.Show();
    }
}
