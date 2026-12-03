using System.Net.Http;
using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The small "checking for updates" window shown before the downloaded exe starts.</summary>
internal sealed class UpdateWindow : Window
{
    private readonly TextBlock _status = new() { Margin = new Thickness(0, 8, 0, 10), TextWrapping = TextWrapping.Wrap };
    private readonly ProgressBar _bar = new() { Height = 6, IsIndeterminate = true, Maximum = 1 };

    private UpdateWindow()
    {
        Title = "Rogue Toolbox";
        Width = 380;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.ToolWindow;
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = "Rogue Toolbox", FontSize = 20, FontWeight = FontWeights.Bold });
        panel.Children.Add(_status);
        panel.Children.Add(_bar);
        Content = panel;
    }

    /// <summary>Checks and installs, showing how it goes.</summary>
    /// <returns>True when a new exe is in place and should be started instead of carrying on.</returns>
    public static async Task<bool> RunAsync(string exe, Version current)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var updater = new SelfUpdater(http, exe, current);
        updater.CleanUp();

        var window = new UpdateWindow();
        // Closing it skips the update and carries on.
        using var skip = new CancellationTokenSource();
        window.Closed += (_, _) => skip.Cancel();
        window._status.Text = "Checking for updates...";
        window.Show();
        try
        {
            Release? found;
            using (var quick = CancellationTokenSource.CreateLinkedTokenSource(skip.Token))
            {
                quick.CancelAfter(TimeSpan.FromSeconds(6));   // offline must not hold the app up
                found = await updater.CheckAsync(quick.Token);
            }
            if (found is null)
            {
                window._status.Text = "Starting...";
                await Task.Delay(500);
                return false;
            }

            window._status.Text = $"Downloading version {found.Version}...";
            window._bar.IsIndeterminate = false;
            if (await updater.InstallAsync(found, part => window._bar.Value = part, skip.Token)) return true;
            window._status.Text = "The update did not work. Starting the version you have.";
            await Task.Delay(2500);
            return false;
        }
        finally
        {
            window.Close();
        }
    }
}
