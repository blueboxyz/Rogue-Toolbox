using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The quiz bot: start and stop, how many rounds, what is kept, and how it has done.</summary>
public partial class QuizPage : UserControl
{
    private MacroStore? _store;   // null while the page is being filled in
    private Action _save = null!;

    public QuizPage() => InitializeComponent();

    /// <summary>Start or Stop was pressed.</summary>
    public event Action? Toggled;

    /// <summary>A test message was asked for, to this address.</summary>
    public event Action<string>? TestRequested;

    /// <summary>The folder of kept pictures was asked for.</summary>
    public event Action? FolderRequested;

    public void Setup(MacroStore store, Action save)
    {
        _save = save;
        RoundsBox.Text = store.Quiz.Rounds.ToString();
        KeepBox.IsChecked = store.Quiz.KeepCorrect;
        OrdinaryBox.IsChecked = store.Quiz.AlertOrdinary;
        WebhookBox.Password = store.Quiz.Webhook;
        _store = store;
        ShowWebhook();
    }

    /// <summary>Which Roblox to run on.</summary>
    public ClientPicker Client => ClientBox;

    public void ShowRunning(bool running)
    {
        StartButton.Content = running ? "Stop" : "Start";
        ClientBox.IsEnabled = !running;
        RoundsBox.IsEnabled = !running;
    }

    public void ShowState(string text) => StateText.Text = text;

    public void ShowStats(string text) => StatsText.Text = text;

    private void StartClicked(object sender, RoutedEventArgs e) => Toggled?.Invoke();

    private void OrdinaryChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Quiz.AlertOrdinary = OrdinaryBox.IsChecked == true;
        _save();
    }

    public void ShowWebhookResult(string text) => WebhookNote.Text = text;

    private void WebhookChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Quiz.Webhook = WebhookBox.Password.Trim();
        ShowWebhook();
        _save();
    }

    private void ShowWebhook()
    {
        var address = _store!.Quiz.Webhook;
        TestButton.IsEnabled = DiscordWebhook.IsValid(address);
        WebhookNote.Text = address.Length == 0 ? "Using the Day farm page's webhook."
            : DiscordWebhook.IsValid(address) ? "Alerts on." : "That is not a Discord webhook address.";
    }

    private void TestClicked(object sender, RoutedEventArgs e) => TestRequested?.Invoke(_store!.Quiz.Webhook);

    private void FolderClicked(object sender, RoutedEventArgs e) => FolderRequested?.Invoke();

    private void KeepChanged(object sender, RoutedEventArgs e)
    {
        if (_store is null) return;
        _store.Quiz.KeepCorrect = KeepBox.IsChecked == true;
        _save();
    }

    // A half typed number is left alone until it is in range.
    private void RoundsChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null || !int.TryParse(RoundsBox.Text, out var rounds)
            || rounds is < QuizSettings.FewestRounds or > QuizSettings.MostRounds) return;
        _store.Quiz.Rounds = rounds;
        _save();
    }
}
