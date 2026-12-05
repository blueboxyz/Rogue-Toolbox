using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>Anti backfire and the mana shield. They work with the macros off.</summary>
public partial class CastingPage : UserControl
{
    private MacroStore? _store;   // null while the page is being filled in
    private Action _save = null!;

    public CastingPage() => InitializeComponent();

    public void Setup(MacroStore store, Action save)
    {
        _save = save;
        BackfireBox.IsChecked = store.Backfire.Enabled;
        BackfireSnapsBox.IsChecked = store.Backfire.Snaps;
        ShieldBox.IsChecked = store.Shield.Enabled;
        ShieldGBox.IsChecked = store.Shield.TapG;
        ShieldDelayBox.Text = store.Shield.DelayMs.ToString();
        ShieldHoldBox.Text = store.Shield.HoldMs.ToString();
        _store = store;
    }

    /// <summary>Asked to install (true) or uninstall the click blocking driver.</summary>
    public Action<bool>? DriverRequested;

    /// <summary>Whether clicks can be held back on this PC, or only R, and which driver button applies.</summary>
    public void ShowClickBlocking(string text, bool installed, bool canInstall)
    {
        ClickBlockingNote.Text = text;
        InstallDriverButton.Visibility = !installed && canInstall ? Visibility.Visible : Visibility.Collapsed;
        UninstallDriverButton.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
    }

    private const string Gap = "\n\n";

    private void InstallDriver(object sender, RoutedEventArgs e)
    {
        var sure = MessageBox.Show(Window.GetWindow(this)!,
            "This installs the Interception driver, which lets the app hold back clicks from the game." + Gap
            + "Windows will ask you to allow it, and it starts after a restart. It stays installed until you uninstall it here." + Gap
            + "Roblox's anti-cheat can see that it is installed. Whether it minds is not known.",
            "Install click blocking", MessageBoxButton.OKCancel, MessageBoxImage.Information);
        if (sure == MessageBoxResult.OK) DriverRequested?.Invoke(true);
    }

    private void UninstallDriver(object sender, RoutedEventArgs e)
    {
        var sure = MessageBox.Show(Window.GetWindow(this)!,
            "This uninstalls the Interception driver. Windows will ask you to allow it, and it is gone after a restart." + Gap
            + "Other programs that use Interception stop working too.",
            "Uninstall click blocking", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (sure == MessageBoxResult.OK) DriverRequested?.Invoke(false);
    }

    private void BackfireChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Backfire.Enabled = BackfireBox.IsChecked == true;
        _store.Backfire.Snaps = BackfireSnapsBox.IsChecked == true;
        _save();
    }

    private void ShieldChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Shield.Enabled = ShieldBox.IsChecked == true;
        _store.Shield.TapG = ShieldGBox.IsChecked == true;
        _save();
    }

    private void ShieldTimeChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null) return;
        if (int.TryParse(ShieldDelayBox.Text, out var delay) && delay is >= 0 and <= 2000) _store.Shield.DelayMs = delay;
        if (int.TryParse(ShieldHoldBox.Text, out var hold) && hold is >= 50 and <= 3000) _store.Shield.HoldMs = hold;
        _save();
    }
}
