using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The day farm: start and stop, the chair, and the Discord alert.</summary>
public partial class FarmPage : UserControl
{
    private MacroStore? _store;   // null while the page is being filled in
    private Action _save = null!;

    public FarmPage() => InitializeComponent();

    /// <summary>Start or Stop was pressed.</summary>
    public event Action? Toggled;

    /// <summary>Send a test message to this address.</summary>
    public event Action<string>? TestRequested;

    public void Setup(MacroStore store, Action save)
    {
        _save = save;
        ChairBox.IsChecked = store.Farm.Chair;
        TimerBox.IsChecked = store.Farm.ShowTimer;
        MenuWaitBox.Text = store.Farm.MenuWaitSeconds.ToString();
        WebhookBox.Password = store.Farm.Webhook;
        _store = store;
        ShowWebhook();
    }

    /// <summary>Which Roblox to farm on.</summary>
    public ClientPicker Client => ClientBox;

    public void ShowRunning(bool running)
    {
        StartButton.Content = running ? "Stop" : "Start";
        ClientBox.IsEnabled = !running;
    }

    public void ShowState(string text) => StateText.Text = text;

    public void ShowWebhookResult(string text) => WebhookNote.Text = text;

    private void StartClicked(object sender, RoutedEventArgs e) => Toggled?.Invoke();

    private void ChairChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Farm.Chair = ChairBox.IsChecked == true;
        _save();
    }

    private void TimerChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Farm.ShowTimer = TimerBox.IsChecked == true;
        _save();
    }

    // A half typed number is left alone until it is in range.
    private void MenuWaitChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null || !int.TryParse(MenuWaitBox.Text, out var seconds)
            || seconds is < FarmSettings.ShortestWait or > FarmSettings.LongestWait) return;
        _store.Farm.MenuWaitSeconds = seconds;
        _save();
    }

    private void WebhookChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Farm.Webhook = WebhookBox.Password.Trim();
        ShowWebhook();
        _save();
    }

    private void ShowWebhook()
    {
        var address = _store!.Farm.Webhook;
        TestButton.IsEnabled = DiscordWebhook.IsValid(address);
        WebhookNote.Text = address.Length == 0 ? "No alerts."
            : DiscordWebhook.IsValid(address) ? "Alerts on." : "That is not a Discord webhook address.";
    }

    private void TestClicked(object sender, RoutedEventArgs e) => TestRequested?.Invoke(_store!.Farm.Webhook);
}
