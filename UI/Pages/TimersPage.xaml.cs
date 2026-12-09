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
        RowXSlider.Value = config.TagRowX;
        RowYSlider.Value = config.TagRowY;
        _config = config;
        _apply();
    }

    // Takes effect at once: the overlay reads it every frame.
    private void RowMoved(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_config is null) return;   // while being filled in
        _config.TagRowX = Math.Round(RowXSlider.Value, 1);
        _config.TagRowY = Math.Round(RowYSlider.Value, 1);
        _save();
    }

    private void ResetRow(object sender, RoutedEventArgs e)
    {
        RowXSlider.Value = OverlayBoxes.UsualRowX;
        RowYSlider.Value = OverlayBoxes.UsualRowY;
    }

    private Config? _worth;   // null while it is being filled in
    private Action _worthChanged = null!;

    public void SetupWorth(Config config, Action changed)
    {
        _worthChanged = changed;
        AppraiseBox.IsChecked = config.Appraise;
        SmithBox.SelectedIndex = Math.Clamp((int)config.Smith, 0, 2);
        OwnPricesBox.Text = config.OwnPrices;
        ShowProblem(config.OwnPrices);
        _worth = config;
    }

    public void ShowWorth(string text) => WorthText.Text = text;

    private void WorthChanged(object sender, RoutedEventArgs e)
    {
        if (_worth is null) return;
        _worth.Appraise = AppraiseBox.IsChecked == true;
        _worthChanged();
    }

    private void SmithChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_worth is null) return;
        _worth.Smith = (SmithRank)SmithBox.SelectedIndex;
        _worthChanged();
    }

    private void PricesTyped(object sender, TextChangedEventArgs e)
    {
        if (_worth is null) return;
        _worth.OwnPrices = OwnPricesBox.Text;
        ShowProblem(OwnPricesBox.Text);
        _worthChanged();
    }

    private void ShowProblem(string own)
    {
        var line = PriceList.Problem(own);
        PriceProblem.Text = line is null ? "" : $"Can't read this line: {line}";
        PriceProblem.Visibility = line is null ? Visibility.Collapsed : Visibility.Visible;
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
