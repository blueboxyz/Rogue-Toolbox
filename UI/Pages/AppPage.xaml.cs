using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The game being played, this window, and the overlay's position.</summary>
public partial class AppPage : UserControl, IKeyPage
{
    private Config _config = null!;
    private Action _save = null!, _placeChosen = null!, _robloxOnlyChanged = null!;

    public AppPage() => InitializeComponent();

    public void Setup(Config config, Action save, Action placeChosen, Action robloxOnlyChanged)
    {
        (_config, _save, _placeChosen, _robloxOnlyChanged) = (config, save, placeChosen, robloxOnlyChanged);
        LayoutInputs.Build(LayoutPanel, config.Bar);
        RobloxOnly.IsChecked = config.OnlyInRoblox;
        ShowChosenPlace();
    }

    public void SetupSizes(UiSizes sizes, Action save, Action windowChanged)
    {
        TimerSize.Setup("Cooldown timers", UiSizes.Overlay, sizes.Timers, percent => { sizes.Timers = percent; save(); });
        AllySize.Setup("Health sharing bars", UiSizes.Overlay, sizes.Allies, percent => { sizes.Allies = percent; save(); });
        BannerSize.Setup("Countdown and potion banner", UiSizes.Overlay, sizes.Banners, percent => { sizes.Banners = percent; save(); });
        WindowSize.Setup("This window", UiSizes.AppWindow, sizes.Window, percent =>
        {
            sizes.Window = percent;
            windowChanged();
            save();
        });
    }

    private KeyPicker? _frontKey;
    private Action<bool> _onTop = _ => { };
    private Action _saveWindow = () => { };

    /// <summary>The app window's own settings: on top, and the key that brings it forward.</summary>
    public void SetupWindow(Config config, MacroStore store, Action saveConfig, Action saveMacros, Action<bool> onTop)
    {
        (_config, _saveWindow, _onTop) = (config, saveConfig, onTop);
        OnTopBox.IsChecked = config.KeepOnTop;
        _frontKey = new KeyPicker(FrontKeyButton, FrontRemoveButton, FrontNote, () => store.FrontKey,
            key => MacroKeys.WhyNotATrigger(key, store.InventoryKey, store.ShiftLockKey) ?? store.UsedBy(key, nameof(store.FrontKey)),
            key =>
            {
                store.FrontKey = key;
                saveMacros();
            });
    }

    /// <summary>True while the key button is waiting.</summary>
    public bool Capturing => _frontKey?.Capturing == true;

    public void Offer(MacroKey key) => _frontKey?.Offer(key);

    /// <summary>The page is being left: stops waiting for a key.</summary>
    public void Leave() => _frontKey?.Leave();

    private void OnTopChanged(object sender, RoutedEventArgs e)
    {
        _config.KeepOnTop = OnTopBox.IsChecked == true;
        _onTop(_config.KeepOnTop);
        _saveWindow();
    }

    /// <summary>Line-up outlines are wanted on all slots.</summary>
    public bool AlignOutlines => AlignBox.IsChecked == true;

    public void ShowGame(string text) => GameText.Text = text;

    private void PlaceChosen(object sender, RoutedEventArgs e)
    {
        // At most one of the two: ticking one takes the other's tick away.
        var box = (CheckBox)sender;
        _config.ChosenPlace = box.IsChecked != true ? null : box == KheiBox ? RogueLineage.Khei : RogueLineage.Gaia;
        ShowChosenPlace();
        _placeChosen();
        _save();
    }

    private void ShowChosenPlace()
    {
        GaiaBox.IsChecked = _config.ChosenPlace == RogueLineage.Gaia;
        KheiBox.IsChecked = _config.ChosenPlace == RogueLineage.Khei;
    }

    private void RobloxOnlyChanged(object sender, RoutedEventArgs e)
    {
        _config.OnlyInRoblox = RobloxOnly.IsChecked == true;
        _robloxOnlyChanged();
        _save();
    }
}
