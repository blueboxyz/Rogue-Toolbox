using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>Running and G tapping. They work with the macros off.</summary>
public partial class MovementPage : UserControl
{
    private MacroStore? _store;   // null while the page is being filled in
    private Action _save = null!;

    public MovementPage() => InitializeComponent();

    public void Setup(MacroStore store, Action save)
    {
        _save = save;
        RunDirectionsBox.IsChecked = store.Running.Directions;
        TapABox.IsChecked = store.Running.TapA;
        TapSBox.IsChecked = store.Running.TapS;
        TapDBox.IsChecked = store.Running.TapD;
        BlockRunBox.IsChecked = store.Running.BlockRun;
        CastRunBox.IsChecked = store.Running.CastRun;
        WhenWalkingBox.IsChecked = store.Running.WhenWalking;
        PauseClimbingBox.IsChecked = store.Running.PauseClimbing;
        MoveStackBox.IsChecked = store.Running.MoveStack;
        ChargeSpamBox.IsChecked = store.Running.ChargeSpam;
        ChargeEveryBox.Text = store.Running.ChargeEveryMs.ToString();
        DoubleTapBox.Text = store.Running.DoubleTapMs.ToString();
        _store = store;
    }

    private void RunningChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Running.Directions = RunDirectionsBox.IsChecked == true;
        _store.Running.TapA = TapABox.IsChecked == true;
        _store.Running.TapS = TapSBox.IsChecked == true;
        _store.Running.TapD = TapDBox.IsChecked == true;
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
}
