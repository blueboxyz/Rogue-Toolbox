using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>Connecting the day farm: starting and stopping it, and telling Discord.</summary>
public partial class MainWindow
{
    private readonly DiscordWebhook _webhook = new();
    private CancellationTokenSource? _farmStop;   // set while the farm runs
    private InputSender _farmSender = null!;
    private FarmTimerWindow? _farmTimer;
    private FarmPlan _farmPlan = new("Starting");
    private readonly DispatcherTimer _farmTick = new() { Interval = TimeSpan.FromMilliseconds(200) };

    private void SetUpFarm(InputSender sender)
    {
        _farmSender = sender;
        Farm.Setup(_macros, SaveMacros);
        Farm.Toggled += () =>
        {
            if (_farmStop is null) _ = RunFarmAsync();
            else StopFarm();
        };
        Farm.TestRequested += address => _ = TestWebhookAsync(address);
        _farmTick.Tick += (_, _) => ShowFarmTimer();
    }

    private void StopFarm()
    {
        if (_farmStop is null) return;
        _farmStop.Cancel();
        _runner.Stop();
    }

    private async Task RunFarmAsync()
    {
        if (_potionStop is not null)
        {
            Farm.ShowState("Stop the potion maker first.");
            return;
        }
        var roblox = RobloxWindows.List().FirstOrDefault(w => ObservedInstances.Includes(w.ProcessId));
        if (roblox is null)
        {
            Farm.ShowState("Roblox is not running.");
            return;
        }
        using var stop = _farmStop = new CancellationTokenSource();
        _clicker.Release();
        _running.Stop();
        _charging.Stop();
        Farm.ShowRunning(true);
        ShowSwitches();
        var sitter = new FarmSitter(_scanner, _inventory, _runner, _farmSender, _macros,
            () => GameWindow.FocusedInstance() == roblox.ProcessId && Listening && _scanner.HotbarVisible);
        using var game = new LiveFarmGame(roblox, _farmSender, _runner, sitter, _macros, Uncover);
        var farm = new DayFarm(game, () => (long)_clock.Elapsed.TotalMilliseconds, Task.Delay)
        {
            MenuWaitMs = _macros.Farm.MenuWaitSeconds * 1000,
            UseChair = _macros.Farm.Chair,
        };
        farm.Said += FarmSays;
        farm.Planned += plan =>
        {
            _farmPlan = plan;
            ShowFarmTimer();
        };
        _farmPlan = new FarmPlan("Starting");
        _farmDay = () => farm.Day;
        _farmTick.Start();
        farm.Gained += gain => _ = AlertAsync(gain.Day is { } day
            ? $"Rogue Lineage: you gained a day! Now on day {day}."
            : "Rogue Lineage: you gained a day!");
        string? ended = null;   // left on the timer when it gave up
        try
        {
            if (await farm.RunAsync(stop.Token) is not { } why) FarmSays("Day farm stopped.");
            else
            {
                ended = why;
                FarmSays("Day farm gave up: " + why);
                await AlertAsync("Rogue Lineage: the day farm stopped: " + why);
            }
        }
        catch (Exception ex)
        {
            ended = ex.Message;
            FarmSays("Day farm failed: " + ex.Message);
            _lastError = $"{ex.GetType().Name}: {ex.Message}";
            await AlertAsync("Rogue Lineage: the day farm stopped with an error.");
        }
        finally
        {
            _farmStop = null;
            _farmTick.Stop();
            if (ended is null) CloseFarmTimer();
            else _farmTimer?.ShowStopped(ended);
            Farm.ShowRunning(false);
            ShowSwitches();
        }
    }

    private Func<int?> _farmDay = () => null;

    private void ShowFarmTimer()
    {
        if (_farmStop is null) return;
        if (!_macros.Farm.ShowTimer)
        {
            CloseFarmTimer();
            return;
        }
        if (_farmTimer is null)
        {
            _farmTimer = new FarmTimerWindow(_macros.Farm, SaveMacros);
            _farmTimer.Closed += (_, _) => _farmTimer = null;
            _farmTimer.Resize(_config.Sizes.Banners / 100.0);
            _farmTimer.Show();
        }
        var now = (long)_clock.Elapsed.TotalMilliseconds;
        _farmTimer.Resize(_config.Sizes.Banners / 100.0);
        _farmTimer.ShowPlan(_farmDay() is { } day ? $"Day farm  ·  day {day}" : "Day farm",
            _farmPlan.Text(now), _farmPlan.Soon(now));
    }

    private void CloseFarmTimer() => _farmTimer?.Close();

    private bool _wasOnTop;

    // For the chair's click: nothing of the app's may be over the game just then.
    private void Uncover(bool uncover)
    {
        if (uncover)
        {
            _wasOnTop = Topmost;
            Topmost = false;
        }
        else Topmost = _wasOnTop;
        _farmTimer?.ClickThrough(uncover);
    }

    private void FarmSays(string text)
    {
        Farm.ShowState(text);
        Status.Text = text;
        _log.Write("day farm: " + text);
    }

    private async Task AlertAsync(string message)
    {
        if (_macros.Farm.Webhook.Length == 0) return;
        if (await _webhook.SendAsync(_macros.Farm.Webhook, message) is not { } why) return;
        Farm.ShowWebhookResult(why);
        _log.Write("day farm alert not sent: " + why);
    }

    private async Task TestWebhookAsync(string address)
    {
        Farm.ShowWebhookResult("Sending...");
        Farm.ShowWebhookResult(await _webhook.SendAsync(address, "Rogue Toolbox: test alert. Day gains will show up here.")
                               ?? "Sent. Check the channel.");
    }
}
