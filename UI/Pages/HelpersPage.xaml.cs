using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>Auto menu, running, G tapping, anti backfire and the mana shield. They work with the macros off.</summary>
public partial class HelpersPage : UserControl
{
    private MacroStore? _store;   // null while the page is being filled in
    private Action _save = null!;
    private KeyPicker _menuKey = null!, _bardKey = null!;

    public HelpersPage() => InitializeComponent();

    public void Setup(MacroStore store, Action save)
    {
        _save = save;
        RunDirectionsBox.IsChecked = store.Running.Directions;
        BlockRunBox.IsChecked = store.Running.BlockRun;
        CastRunBox.IsChecked = store.Running.CastRun;
        WhenWalkingBox.IsChecked = store.Running.WhenWalking;
        PauseClimbingBox.IsChecked = store.Running.PauseClimbing;
        MoveStackBox.IsChecked = store.Running.MoveStack;
        ChargeSpamBox.IsChecked = store.Running.ChargeSpam;
        ChargeEveryBox.Text = store.Running.ChargeEveryMs.ToString();
        DoubleTapBox.Text = store.Running.DoubleTapMs.ToString();
        BackfireBox.IsChecked = store.Backfire.Enabled;
        BackfireSnapsBox.IsChecked = store.Backfire.Snaps;
        ShieldBox.IsChecked = store.Shield.Enabled;
        ShieldGBox.IsChecked = store.Shield.TapG;
        ShieldDelayBox.Text = store.Shield.DelayMs.ToString();
        ShieldHoldBox.Text = store.Shield.HoldMs.ToString();
        BardBox.IsChecked = store.Bard.Enabled;
        BardOffsetBox.Text = store.Bard.OffsetMs.ToString();
        BardHumanBox.IsChecked = store.Bard.Humanise;
        _bardKey = new KeyPicker(BardKeyButton, BardRemoveButton, BardKeyNote, () => store.Bard.HoldKey,
            key => MacroKeys.WhyNotATrigger(key, store.InventoryKey, store.ShiftLockKey) ?? store.UsedBy(key, store.Bard),
            key =>
            {
                store.Bard.HoldKey = key;
                _save();
            });
        MenuBox.IsChecked = store.Menu.Enabled;
        MenuBlockBox.IsChecked = store.Menu.BlockKey;
        _menuKey = new KeyPicker(MenuKeyButton, MenuRemoveButton, MenuNote, () => store.Menu.Key,
            key => MacroKeys.WhyNotATrigger(key, store.InventoryKey, store.ShiftLockKey) ?? store.UsedBy(key, store.Menu),
            key =>
            {
                store.Menu.Key = key;
                _save();
            });
        _store = store;
    }

    /// <summary>True while the key button is waiting.</summary>
    public bool Capturing => _menuKey.Capturing || _bardKey.Capturing;

    public void Offer(MacroKey key)
    {
        _menuKey.Offer(key);
        _bardKey.Offer(key);
    }

    /// <summary>The page is being left: stops waiting for a key.</summary>
    public void Leave()
    {
        _menuKey.Leave();
        _bardKey.Leave();
    }

    private void MenuChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Menu.Enabled = MenuBox.IsChecked == true;
        _store.Menu.BlockKey = MenuBlockBox.IsChecked == true;
        _save();
    }

    private void RunningChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Running.Directions = RunDirectionsBox.IsChecked == true;
        _store.Running.BlockRun = BlockRunBox.IsChecked == true;
        _store.Running.CastRun = CastRunBox.IsChecked == true;
        _store.Running.WhenWalking = WhenWalkingBox.IsChecked == true;
        _store.Running.PauseClimbing = PauseClimbingBox.IsChecked == true;
        _store.Running.MoveStack = MoveStackBox.IsChecked == true;
        _store.Running.ChargeSpam = ChargeSpamBox.IsChecked == true;
        _save();
    }

    // A half typed number is left alone until it is in range.
    private void ChargeEveryChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null || !int.TryParse(ChargeEveryBox.Text, out var ms) || ms is < 40 or > 1000) return;
        _store.Running.ChargeEveryMs = ms;
        _save();
    }

    private void DoubleTapChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null || !int.TryParse(DoubleTapBox.Text, out var ms) || ms is < 80 or > 600) return;
        _store.Running.DoubleTapMs = ms;
        _save();
    }

    private void ShieldChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Shield.Enabled = ShieldBox.IsChecked == true;
        _store.Shield.TapG = ShieldGBox.IsChecked == true;
        _save();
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

    private void BardChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Bard.Enabled = BardBox.IsChecked == true;
        _store.Bard.Humanise = BardHumanBox.IsChecked == true;
        _save();
    }

    private void BardOffsetChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null || !int.TryParse(BardOffsetBox.Text, out var ms) || ms is < -300 or > 300) return;
        _store.Bard.OffsetMs = ms;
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
