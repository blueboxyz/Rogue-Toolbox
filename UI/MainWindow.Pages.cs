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
        Nav.SelectedItem = OverlayNav;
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

    private ListBox[] TabStrips => [OverlayTabs, MacroTabs, BotTabs, AppTabs];

    // A group in the list on the left shows its row of tabs (if it has one) and the view the tab names.
    private void PagePicked(object sender, SelectionChangedEventArgs e)
    {
        e.Handled = true;
        if (Nav.SelectedItem is not ListBoxItem { Tag: string group }) return;
        var strip = TabStrips.FirstOrDefault(tabs => tabs.Name == group);
        foreach (var tabs in TabStrips) tabs.Visibility = tabs == strip ? Visibility.Visible : Visibility.Collapsed;
        if (strip is not null && strip.SelectedIndex < 0) { strip.SelectedIndex = 0; return; }   // selects again
        var name = strip is null ? group : (strip.SelectedItem as ListBoxItem)?.Tag as string;
        if (name is null || FindName(name) is not FrameworkElement view) return;
        foreach (UIElement child in Pages.Children) child.Visibility = child == view ? Visibility.Visible : Visibility.Collapsed;
        if (_macros is null) return;   // still starting up
        Hotbar.CommitEdit();
        foreach (var keys in KeyPages) keys.Leave();
        if (name == "ViewTimers") ClassRace.Opened();
        if (name == "ViewMacros") Macros.Opened();
        if (name is "ViewSharing" or "ViewFarm" or "ViewQuiz" or "ViewPotions" or "ViewAnvil") RefreshInstances();
    }

    private void DarkChanged(object sender, RoutedEventArgs e)
    {
        _config.DarkTheme = DarkBox.IsChecked == true;
        Theme.Apply(this, _config.DarkTheme);
        SaveConfig();
    }
}
