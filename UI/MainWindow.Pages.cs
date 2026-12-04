using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The pages, the list that picks one, and the plain or dark look.</summary>
public partial class MainWindow
{
    // Macros, helpers, the clicker and sharing are set up with the parts they belong to.
    private void SetUpPages(MoveDatabase database)
    {
        Hotbar.Setup(_config, database, SaveConfig, _tracker.Reset, text => Status.Text = text);
        Timers.Setup(_config, ApplyTimerOptions, SaveConfig);
        AppSettings.Setup(_config, SaveConfig, RefreshSession, () => _input.ForgetChat());
        DarkBox.IsChecked = _config.DarkTheme;
        Nav.SelectedIndex = 0;
    }

    // A small or scaled screen can be less than the window's usual size.
    private void FitScreen()
    {
        var screen = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, screen.Width);
        MinHeight = Math.Min(MinHeight, screen.Height);
        Width = Math.Min(Width, screen.Width);
        Height = Math.Min(Height, screen.Height);
    }

    private void PagePicked(object sender, SelectionChangedEventArgs e)
    {
        for (var i = 0; i < Pages.Children.Count; i++)
            Pages.Children[i].Visibility = i == Nav.SelectedIndex ? Visibility.Visible : Visibility.Collapsed;
        if (_macros is null) return;   // still starting up
        Hotbar.CommitEdit();
        Macros.Leave();
        Clicker.Leave();
        Helpers.Leave();
        AppSettings.Leave();
        if (ClassRace.Parent == Pages.Children[Nav.SelectedIndex]) ClassRace.Opened();
        if (Macros.Parent == Pages.Children[Nav.SelectedIndex]) Macros.Opened();
        if (Sharing.Parent == Pages.Children[Nav.SelectedIndex]) RefreshInstances();
    }

    private void DarkChanged(object sender, RoutedEventArgs e)
    {
        _config.DarkTheme = DarkBox.IsChecked == true;
        Theme.Apply(this, _config.DarkTheme);
        SaveConfig();
    }
}
