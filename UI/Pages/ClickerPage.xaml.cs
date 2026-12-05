using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The hold-to-click auto clicker's settings.</summary>
public partial class ClickerPage : UserControl, IKeyPage
{
    private MacroStore? _store;   // null while the page is being filled in
    private Action _save = null!;
    private KeyPicker _toggleKey = null!;

    public ClickerPage() => InitializeComponent();

    public void Setup(MacroStore store, Action save)
    {
        _save = save;
        ClickerBox.IsChecked = store.Clicker.Enabled;
        ClickerRateBox.Text = store.Clicker.ClicksPerSecond.ToString();
        ClickerHoldBox.Text = store.Clicker.HoldMs.ToString();
        _toggleKey = new KeyPicker(ToggleKeyButton, RemoveKeyButton, KeyNote, () => store.Clicker.ToggleKey,
            key => MacroKeys.WhyNotATrigger(key, store.InventoryKey, store.ShiftLockKey) ?? store.UsedBy(key, store.Clicker),
            key =>
            {
                store.Clicker.ToggleKey = key;
                _save();
            });
        _store = store;
    }

    public void SetupSize(UiSizes sizes, Action save) =>
        TagSize.Setup("Size of its tag in game", UiSizes.Overlay, sizes.Clicker, percent =>
        {
            sizes.Clicker = percent;
            save();
        });

    /// <summary>True while the key button is waiting.</summary>
    public bool Capturing => _toggleKey.Capturing;

    /// <summary>The on/off key switched it: show the new state.</summary>
    public void ShowEnabled() => ClickerBox.IsChecked = _store?.Clicker.Enabled == true;

    public void Offer(MacroKey key) => _toggleKey.Offer(key);

    /// <summary>The page is being left: stops waiting for a key.</summary>
    public void Leave() => _toggleKey.Leave();

    private void ClickerChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Clicker.Enabled = ClickerBox.IsChecked == true;
        _save();
    }

    private void NumberChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null) return;
        if (int.TryParse(ClickerRateBox.Text, out var rate) && rate is >= ClickerSettings.Slowest and <= ClickerSettings.Fastest)
            _store.Clicker.ClicksPerSecond = rate;
        if (int.TryParse(ClickerHoldBox.Text, out var hold) && hold is >= 0 and <= ClickerSettings.LongestHold)
            _store.Clicker.HoldMs = hold;
        _save();
    }
}
