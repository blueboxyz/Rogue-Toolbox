using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>Auto bard's settings.</summary>
public partial class BardPage : UserControl, IKeyPage
{
    private MacroStore? _store;   // null while the page is being filled in
    private Action _save = null!;
    private KeyPicker _holdKey = null!;

    public BardPage() => InitializeComponent();

    public void Setup(MacroStore store, Action save)
    {
        _save = save;
        BardBox.IsChecked = store.Bard.Enabled;
        BardOffsetBox.Text = store.Bard.OffsetMs.ToString();
        BardHumanBox.IsChecked = store.Bard.Humanise;
        _holdKey = new KeyPicker(BardKeyButton, BardRemoveButton, BardKeyNote, () => store.Bard.HoldKey,
            key => MacroKeys.WhyNotATrigger(key, store.InventoryKey, store.ShiftLockKey) ?? store.UsedBy(key, store.Bard),
            key =>
            {
                store.Bard.HoldKey = key;
                _save();
            });
        _store = store;
    }

    public bool Capturing => _holdKey.Capturing;

    public void Offer(MacroKey key) => _holdKey.Offer(key);

    public void Leave() => _holdKey.Leave();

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
}
