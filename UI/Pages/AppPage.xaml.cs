using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The game being played, the overlay's position and the processor use.</summary>
public partial class AppPage : UserControl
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

    /// <summary>Line-up outlines are wanted on all slots.</summary>
    public bool AlignOutlines => AlignBox.IsChecked == true;

    public void ShowGame(string text) => GameText.Text = text;

    public void ShowCpu(string text) => CpuText.Text = text;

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
