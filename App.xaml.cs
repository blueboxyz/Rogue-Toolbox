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
        GuardAgainstCrashes();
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
        try
        {
            MainWindow = new MainWindow();
        }
        catch (SettingsFileBusyException ex)
        {
            // Starting with empty settings would save them over yours, so nothing is started.
            DiagnosticLog.Problem($"settings file busy at start: {ex.FilePath}: {ex.InnerException?.Message}");
            MessageBox.Show($"{ex.Message}\n\nNothing was changed. Start Rogue Toolbox again in a moment.",
                "Rogue Toolbox", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow.Show();
    }

    // An error nothing else caught must not leave a key held in the game, and must leave a trace.
    private void GuardAgainstCrashes()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var guard = new CrashGuard(DiagnosticLog.Problem, InputSender.ReleaseAll, () => clock.Elapsed);
        var closing = false;
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            if (closing) return;
            if (guard.Handle(args.Exception, "error", fatal: false))
            {
                (MainWindow as MainWindow)?.ShowProblem(args.Exception.Message);
                return;
            }
            closing = true;
            MessageBox.Show($"Rogue Toolbox keeps running into errors, so it will close.\n\n{args.Exception.Message}\n\n" +
                            $"Details are in {DiagnosticLog.FilePath}", "Rogue Toolbox", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        };
        // On another thread nothing can be saved: the app ends, but lets go of the keys first.
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            guard.Handle(args.ExceptionObject as Exception ?? new Exception(args.ExceptionObject?.ToString()), "fatal error", fatal: true);
        // Nobody waited for that task: only worth writing down.
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            DiagnosticLog.Problem($"unobserved task: {args.Exception.InnerException ?? args.Exception}");
            args.SetObserved();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => InputSender.ReleaseAll();
    }
}
