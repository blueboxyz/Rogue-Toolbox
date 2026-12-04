using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>Which timers are tracked and drawn.</summary>
public partial class TimersPage : UserControl
{
    private Config? _config;   // null while the page is being filled in
    private Action _apply = null!, _save = null!;

    public TimersPage() => InitializeComponent();

    /// <param name="apply">Hands the choices to the tracker.</param>
    public void Setup(Config config, Action apply, Action save)
    {
        (_apply, _save) = (apply, save);
        DodgeTimersBox.IsChecked = config.DodgeTimers;
        M2TimersBox.IsChecked = config.M2Timers;
        PerfectBlockBox.IsChecked = config.PerfectBlockTimer;
        SecondsBox.IsChecked = config.ShowSeconds;
        ManaMarksBox.IsChecked = config.ManaMarks;
        CooldownTimersBox.IsChecked = config.CooldownTimers;
        SnapTimersBox.IsChecked = config.SnapTimers;
        OneSnapBox.IsChecked = config.OneSnapTimer;
        AssumeSnapBox.IsChecked = config.AssumeSnapCooldown;
        AssumedSnapSecondsBox.Text = config.AssumedSnapSeconds.ToString(CultureInfo.InvariantCulture);
        _config = config;
        _apply();
    }

    private void OptionChanged(object sender, RoutedEventArgs e)
    {
        if (_config is null) return;
        _config.DodgeTimers = DodgeTimersBox.IsChecked == true;
        _config.M2Timers = M2TimersBox.IsChecked == true;
        _config.PerfectBlockTimer = PerfectBlockBox.IsChecked == true;
        _config.ShowSeconds = SecondsBox.IsChecked == true;
        _config.ManaMarks = ManaMarksBox.IsChecked == true;
        _config.CooldownTimers = CooldownTimersBox.IsChecked == true;
        _config.SnapTimers = SnapTimersBox.IsChecked == true;
        _config.OneSnapTimer = OneSnapBox.IsChecked == true;
        _config.AssumeSnapCooldown = AssumeSnapBox.IsChecked == true;
        _apply();
        _save();
    }

    // Saved with the rest when the app closes, not on every digit.
    private void SecondsChanged(object sender, TextChangedEventArgs e)
    {
        if (_config is null) return;
        var text = AssumedSnapSecondsBox.Text.Replace(',', '.');
        if (!double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds)
            || seconds is <= 0 or > 600) return;
        _config.AssumedSnapSeconds = seconds;
        _apply();
    }
}
