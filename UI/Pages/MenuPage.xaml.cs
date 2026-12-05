using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>Auto menu, and the Roblox key menuing uses.</summary>
public partial class MenuPage : UserControl, IKeyPage
{
    private MacroStore? _store;   // null while the page is being filled in
    private Action _save = null!;
    private KeyPicker _menuKey = null!, _uiKey = null!;

    public MenuPage() => InitializeComponent();

    public void Setup(MacroStore store, Action save)
    {
        _save = save;
        MenuBox.IsChecked = store.Menu.Enabled;
        MenuBlockBox.IsChecked = store.Menu.BlockKey;
        _menuKey = new KeyPicker(MenuKeyButton, MenuRemoveButton, MenuNote, () => store.Menu.Key,
            key => MacroKeys.WhyNotATrigger(key, store.InventoryKey, store.ShiftLockKey) ?? store.UsedBy(key, store.Menu),
            key =>
            {
                store.Menu.Key = key;
                _save();
            });
        _uiKey = new KeyPicker(UiKeyButton, UiKeyResetButton, UiKeyNote, () => store.UiKey,
            key => key == new MacroKey(MacroKeys.Enter, false) ? "Enter is the press itself." : store.UsedBy(key, nameof(store.UiKey)),
            key =>
            {
                store.UiKey = key.IsSet ? key : new MacroKey(MacroKeys.Backslash, false);
                _save();
            });
        _store = store;
    }

    public bool Capturing => _menuKey.Capturing || _uiKey.Capturing;

    public void Offer(MacroKey key)
    {
        _menuKey.Offer(key);
        _uiKey.Offer(key);
    }

    public void Leave()
    {
        _menuKey.Leave();
        _uiKey.Leave();
    }

    private void MenuChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Menu.Enabled = MenuBox.IsChecked == true;
        _store.Menu.BlockKey = MenuBlockBox.IsChecked == true;
        _save();
    }
}
