using System.Windows;
using System.Windows.Controls;
using RogueToolbox.Sharing;

namespace RogueToolbox;

/// <summary>Picking Roblox instances and setting up health sharing.</summary>
public partial class SharingPage : UserControl
{
    private ShareSettings _settings = null!;
    private Action _changed = null!;
    private Action? _rateChanged;
    private string _shown = "";

    public SharingPage() => InitializeComponent();

    /// <param name="changed">Called after Apply has written the settings.</param>
    /// <param name="rateChanged">Called when the update speed is moved: it takes effect at once, without Apply.</param>
    public void Setup(ShareSettings settings, Action changed, Action rateChanged)
    {
        _changed = changed;
        // Setting the range moves the slider: the setting is only listened to once it is in place.
        RateSlider.Minimum = ShareSettings.FewestUpdates;
        RateSlider.Maximum = ShareSettings.MostUpdates;
        RateSlider.Value = settings.UpdatesPerSecond;
        _settings = settings;
        ShowRate();
        _rateChanged = rateChanged;
        ServerBox.Text = settings.Server;
        PasswordInput.Password = settings.Password;
        CodeBox.Text = settings.Code;
        NameBox.Text = settings.Name;
        EnabledBox.IsChecked = settings.Enabled;
    }

    public void ShowStatus(string text) => StatusText.Text = text;

    /// <summary>Lists the running instances. Rebuilt only when they or their places change.</summary>
    public void ShowInstances(IReadOnlyList<(RobloxWindow Window, string Name, string Place)> instances)
    {
        var state = string.Join(";", instances.Select(i => $"{i.Window.ProcessId} {i.Name} {i.Place} {ObservedInstances.Picked.Contains(i.Window.ProcessId)}"));
        if (state == _shown && InstancePanel.Children.Count > 0) return;
        _shown = state;
        InstancePanel.Children.Clear();
        if (instances.Count == 0)
        {
            InstancePanel.Children.Add(new TextBlock { Text = "Roblox is not running." });
            return;
        }
        foreach (var (window, name, place) in instances)
        {
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
            var show = new Button { Content = "Show", Padding = new Thickness(10, 0, 10, 0) };
            show.Click += (_, _) => Native.SetForegroundWindow(window.Handle);
            DockPanel.SetDock(show, Dock.Right);
            row.Children.Add(show);
            var box = new CheckBox
            {
                Content = new TextBlock { Text = $"{name}  ·  {place}, started {window.StartedUtc.ToLocalTime():HH:mm}", TextWrapping = TextWrapping.Wrap },
                IsChecked = ObservedInstances.Picked.Contains(window.ProcessId),
                VerticalAlignment = VerticalAlignment.Center,
            };
            box.Click += (_, _) => ObservedInstances.Pick(box.IsChecked == true
                ? ObservedInstances.Picked.Append(window.ProcessId)
                : ObservedInstances.Picked.Where(id => id != window.ProcessId));
            row.Children.Add(box);
            InstancePanel.Children.Add(row);
        }
    }

    private void RateChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_settings is null) return;   // while it is being set up
        _settings.UpdatesPerSecond = e.NewValue;
        ShowRate();
        _rateChanged?.Invoke();
    }

    private void ShowRate()
    {
        var rate = _settings.UpdatesPerSecond;
        var windows = ShareSettings.WindowsAt(rate);
        RateText.Text = $"{rate:0.#} updates a second · "
                        + (windows == 1 ? "1 Roblox window" : $"up to {windows} Roblox windows") + " per internet connection";
    }

    private void NewCode(object sender, RoutedEventArgs e) => CodeBox.Text = ShareKeys.NewCode();

    private void Apply(object sender, RoutedEventArgs e)
    {
        _settings.Server = ServerBox.Text.Trim();
        _settings.Password = PasswordInput.Password;
        _settings.Code = CodeBox.Text.Trim();
        _settings.Name = NameBox.Text.Trim();
        _settings.Enabled = EnabledBox.IsChecked == true;
        _changed();
    }
}
