using System.Diagnostics;
using System.IO;

namespace RogueToolbox;

/// <summary>Connecting the quiz bot: starting and stopping it, and showing what it is doing.</summary>
public partial class MainWindow
{
    private static readonly Lazy<QuizData> QuizKnowledge = new(QuizData.Embedded);
    private CancellationTokenSource? _quizStop;   // set while the bot runs
    private InputSender _quizSender = null!;
    private QuizKeeper _quizKeeper = null!;

    private void SetUpQuiz(InputSender sender)
    {
        _quizSender = sender;
        _quizKeeper = new QuizKeeper(AppFolder.File("quiz"), () => _macros.Quiz.KeepCorrect);
        Quiz.Setup(_macros, SaveMacros);
        Quiz.TestRequested += address => _ = TestQuizWebhookAsync(address);
        Quiz.Toggled += () =>
        {
            if (_quizStop is null) _ = RunQuizAsync();
            else StopQuiz();
        };
        Quiz.FolderRequested += () =>
        {
            Directory.CreateDirectory(_quizKeeper.Folder);
            Process.Start(new ProcessStartInfo(_quizKeeper.Folder) { UseShellExecute = true });
        };
    }

    private void StopQuiz()
    {
        if (_quizStop is null) return;
        _quizStop.Cancel();
        _runner.Stop();
    }

    private async Task RunQuizAsync()
    {
        if (_farmStop is not null || _potionStop is not null)
        {
            Quiz.ShowState("Stop the day farm and the potion maker first.");
            return;
        }
        var roblox = ClientFor(Quiz.Client);
        if (roblox is null)
        {
            Quiz.ShowState("That Roblox is not running.");
            return;
        }
        using var stop = _quizStop = new CancellationTokenSource();
        _clicker.Release();
        _running.Stop();
        _charging.Stop();
        Quiz.ShowRunning(true);
        ShowSwitches();
        var backpack = new QuizBackpack(_inventory, _runner, _macros);
        using var game = new LiveQuizGame(roblox, _quizSender, Uncover, backpack.ReadAsync);
        var bot = new QuizBot(game, QuizKnowledge.Value, () => (long)_clock.Elapsed.TotalMilliseconds, Task.Delay, _quizKeeper)
        {
            StopAfterCorrect = _macros.Quiz.Rounds,
            OneBuyPerDay = true,
            GiveUpAfterMisses = 0,   // a failed search is tried again after the next trip to the menu, never a stop
        };
        bot.Said += QuizSays;
        bot.Planned += plan => Quiz.ShowState(QuizPlanText(plan));
        bot.ScrollFound += scroll =>
        {
            if (scroll.Tier > 1 || _macros.Quiz.AlertOrdinary)
                _ = QuizAlertAsync($"Rogue Lineage: got Scroll of {scroll.Name} ({scroll.TierName})!", game, withPicture: true);
        };
        // Like the day farm: to the menu and back every 90 s to keep the forcefield, the chair out after each join.
        var sitter = new FarmSitter(_scanner, _inventory, _runner, _quizSender, _macros,
            () => GameWindow.FocusedInstance() == roblox.ProcessId && Listening && _scanner.HotbarVisible)
        { Unequip = true };
        sitter.Said += QuizSays;
        using var farmGame = new LiveFarmGame(roblox, _quizSender, _runner, sitter, _macros, Uncover);
        var farm = new DayFarm(farmGame, () => (long)_clock.Elapsed.TotalMilliseconds, Task.Delay)
        {
            MenuWaitMs = _macros.Farm.MenuWaitSeconds * 1000,
            UseChair = _macros.Farm.Chair,
            Activity = bot.ActivityAsync,
        };
        farm.Said += QuizSays;
        farm.Gained += _ => bot.DayGained();
        try
        {
            if (await farm.RunAsync(stop.Token) is { } why)
            {
                QuizSays("Quiz bot gave up: " + why);
                await QuizAlertAsync("Rogue Lineage: the quiz bot stopped: " + why, game, withPicture: false);
            }
            else QuizSays("Quiz bot stopped.");
        }
        catch (Exception ex)
        {
            QuizSays("Quiz bot failed: " + ex.Message);
            _lastError = $"{ex.GetType().Name}: {ex.Message}";
            await QuizAlertAsync("Rogue Lineage: the quiz bot stopped with an error.", game, withPicture: false);
        }
        finally
        {
            _quizStop = null;
            Quiz.ShowStats(bot.Stats.Summary());
            Quiz.ShowRunning(false);
            ShowSwitches();
        }
    }

    // To the quiz's own webhook, or the day farm's when it has none. Silver and a picture of the game go with it.
    private async Task QuizAlertAsync(string message, LiveQuizGame game, bool withPicture)
    {
        var address = _macros.Quiz.Webhook.Length > 0 ? _macros.Quiz.Webhook : _macros.Farm.Webhook;
        if (address.Length == 0) return;
        byte[]? png = null;
        try
        {
            var (picture, silver) = await game.SnapshotAsync();
            if (silver is { } left) message += $" Silver left: {left:N0}.";
            if (withPicture) png = picture;
        }
        catch (Exception ex)
        {
            _log.Write("quiz alert: no picture: " + ex.Message);
        }
        if (await _webhook.SendAsync(address, message, png) is { } why)
        {
            Quiz.ShowWebhookResult(why);
            _log.Write("quiz alert not sent: " + why);
        }
    }

    private async Task TestQuizWebhookAsync(string address)
    {
        Quiz.ShowWebhookResult("Sending...");
        Quiz.ShowWebhookResult(await _webhook.SendAsync(address, "Rogue Toolbox: test alert. Scrolls from the quiz will show up here.")
                               ?? "Sent. Check the channel.");
    }

    private string QuizPlanText(QuizPlan plan)
    {
        if (plan.UntilMs is not { } until) return plan.Detail;
        var left = TimeSpan.FromMilliseconds(Math.Max(0, until - (long)_clock.Elapsed.TotalMilliseconds));
        return $"{plan.Detail}: {left:m\\:ss} left.";
    }

    private void QuizSays(string text)
    {
        Status.Text = text;
        _log.Write("quiz bot: " + text);
        if (_quizStop is not null) Quiz.ShowStats(text);
    }
}
