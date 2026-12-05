using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>Connecting the potion maker: starting and stopping it, and its banner over the game.</summary>
public partial class MainWindow
{
    private static readonly TimeSpan BannerStays = TimeSpan.FromSeconds(8);

    private CancellationTokenSource? _potionStop;   // set while potions are being made
    private InputSender _potionSender = null!;
    private LivePotionGame? _potionGame;
    private PotionBannerWindow? _potionBanner;
    private readonly DispatcherTimer _bannerTimer = new() { Interval = BannerStays };

    /// <summary>The farm or the potion maker has the keyboard and mouse: nothing else of the app presses.</summary>
    private bool Automating => _farmStop is not null || _potionStop is not null;

    private void SetUpPotions(InputSender sender)
    {
        _potionSender = sender;
        Potions.Setup(_macros, SaveMacros);
        Potions.Toggled += () =>
        {
            if (_potionStop is null) _ = RunPotionsAsync();
            else StopPotions();
        };
        _input.OwnLeftButton += down =>
        {
            if (down) _potionGame?.Clicked();
        };
        _bannerTimer.Tick += (_, _) => ClosePotionBanner();
    }

    private void StopPotions()
    {
        if (_potionStop is null) return;
        _potionStop.Cancel();
        _runner.Stop();
    }

    private async Task RunPotionsAsync()
    {
        if (Potions.Chosen is not { } recipe) return;
        if (_farmStop is not null)
        {
            Potions.ShowState("Stop the day farm first.");
            return;
        }
        var roblox = RobloxWindows.List().FirstOrDefault(w => ObservedInstances.Includes(w.ProcessId));
        if (roblox is null)
        {
            Potions.ShowState("Roblox is not running.");
            return;
        }
        var amount = _macros.Potions.Amount;
        using var stop = _potionStop = new CancellationTokenSource();
        _clicker.Release();
        _running.Stop();
        _charging.Stop();
        Potions.ShowRunning(true);
        ShowSwitches();
        Uncover(true);   // nothing of the app's may be over the cauldron

        bool CanAct() => GameWindow.FocusedInstance() == roblox.ProcessId && Listening && _scanner.HotbarVisible;
        var pack = new LivePotionPack(_scanner, _inventory, _runner, _potionSender, _macros, CanAct);
        var hands = new PotionHands(pack, Task.Delay);
        var game = _potionGame = new LivePotionGame(roblox, hands, _potionSender, CanAct,
            prompt => ShowPotionPrompt(roblox, prompt));
        var maker = new PotionMaker(game, Task.Delay) { PauseMs = _macros.Potions.ClickPauseMs };
        string Made() => $"{maker.Made} of {amount} made";
        PotionPrompt ended;
        try
        {
            if (!await ForegroundTaker.RobloxAsync(roblox, _potionSender))
                ended = new PotionPrompt("Potion maker", "Roblox could not be brought to the front", "", true);
            else if (await maker.RunAsync(recipe, amount, stop.Token) is { } why)
                ended = new PotionPrompt($"Potion maker stopped  ·  {Made()}", why, "", true);
            else ended = new PotionPrompt("Potion maker", $"Done: {amount} × {recipe.Name}");
        }
        catch (OperationCanceledException)
        {
            ended = new PotionPrompt("Potion maker", $"Stopped  ·  {Made()}");
        }
        catch (Exception ex)
        {
            ended = new PotionPrompt("Potion maker failed", ex.Message, "", true);
            _lastError = $"{ex.GetType().Name}: {ex.Message}";
        }
        _potionGame = null;
        _potionStop = null;
        Uncover(false);
        var line = $"{ended.Title}: {ended.Text}";
        Potions.ShowState(line);
        Status.Text = line;
        _log.Write("potion maker: " + line);
        Potions.ShowRunning(false);
        ShowSwitches();
        ShowPotionPrompt(roblox, ended);
        _bannerTimer.Start();
    }

    private void ShowPotionPrompt(RobloxWindow roblox, PotionPrompt prompt)
    {
        _bannerTimer.Stop();
        if (_potionBanner is null)
        {
            _potionBanner = new PotionBannerWindow();
            _potionBanner.Closed += (_, _) => _potionBanner = null;
            _potionBanner.Show();
        }
        _potionBanner.Resize(_config.Sizes.Banners / 100.0);
        _potionBanner.Say(prompt);
        if (GameWindow.AreaOf(roblox.Handle) is { } area) _potionBanner.PlaceOver(area);
        if (_potionStop is not null) Potions.ShowState($"{prompt.Title}: {prompt.Text}");
    }

    private void ClosePotionBanner()
    {
        _bannerTimer.Stop();
        _potionBanner?.Close();
    }
}
