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
        Nav.SelectedItem = HotbarNav;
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

    /// <summary>The pages with a button that may be waiting for a key.</summary>
    private IKeyPage[] KeyPages => [Macros, Clicker, MenuKeys, Bard, AppSettings];

    private bool CapturingKey => KeyPages.Any(page => page.Capturing);

    private void PagePicked(object sender, SelectionChangedEventArgs e)
    {
        if (Nav.SelectedItem is not ListBoxItem { Tag: string name } || FindName(name) is not FrameworkElement page) return;
        foreach (UIElement view in Pages.Children) view.Visibility = view == page.Parent ? Visibility.Visible : Visibility.Collapsed;
        if (_macros is null) return;   // still starting up
        Hotbar.CommitEdit();
        foreach (var keys in KeyPages) keys.Leave();
        if (page == ClassRace) ClassRace.Opened();
        if (page == Macros) Macros.Opened();
        if (page == Sharing || page == Farm || page == Potions || page == Anvil) RefreshInstances();
    }

    private void DarkChanged(object sender, RoutedEventArgs e)
    {
        _config.DarkTheme = DarkBox.IsChecked == true;
        Theme.Apply(this, _config.DarkTheme);
        SaveConfig();
    }
}
