namespace RogueToolbox;

/// <summary>
/// The day farm. Joining the game gives a forcefield of 1:50, so at 1:30 it goes to the menu and joins again,
/// over and over, until it is stopped or something can't be done. Watches the day counter while in game.
/// </summary>
/// <param name="now">A clock in milliseconds.</param>
public class DayFarm(IFarmGame game, Func<long> now, Func<int, CancellationToken, Task> delay)
{
    public const int ForceFieldMs = 110_000, MenuAtMs = 90_000;

    private const int LookEveryMs = 500, DayEveryMs = 1000;
    private const int SpawnSettleMs = 1500;       // before the chair is taken out, and the counter is believed
    private const int MenuPatienceMs = 6000, PlayPatienceMs = 20_000;
    private const int Tries = 3;
    private const int MenuLooks = 5;              // without a health bar before it is taken to be the menu
    private const int BlindMs = 30_000;           // without any picture of the game
    private const int RestoreAfterMs = 3000;      // without one before the window is brought up to get it back
    private const int FocusAgainMs = 2000;
    private const int TakenMs = 300;              // for the game to take what was sent, before leaving it

    private readonly DayTracker _days = new();

    /// <summary>How long to stay in the menu before pressing Play.</summary>
    public int MenuWaitMs { get; set; } = 15_000;

    /// <summary>Take out a chair and click after joining, so that others can't push you about.</summary>
    public bool UseChair { get; set; }

    /// <summary>
    /// Something to do while in game: called over and over until it is time to go to the menu, with that time. It looks
    /// after its own waiting. Null goes on; <see cref="Done"/> ends the farm quietly; any other text ends it as a reason.
    /// </summary>
    public Func<long, CancellationToken, Task<string?>>? Activity { get; set; }

    public const string Done = "done";

    public event Action<string>? Said;
    public event Action<DayGain>? Gained;
    public event Action<FarmPlan>? Planned;

    /// <summary>The day on the counter, when it has been read.</summary>
    public int? Day => _days.Day;

    private sealed class Failed(string reason) : Exception(reason);

    private sealed class Finished : Exception;

    /// <returns>Null when you stopped it, otherwise why it gave up.</returns>
    public async Task<string?> RunAsync(CancellationToken stop)
    {
        try
        {
            Plan("Looking at the game");
            // How old a forcefield is can't be seen, so one already in game starts with a fresh one.
            var inGame = await StartingInGameAsync(stop);
            while (true)
            {
                if (inGame)
                {
                    await MenuAsync(stop);
                    Say($"In the menu. Joining again in {MenuWaitMs / 1000} s.");
                    Plan("Joining", now() + MenuWaitMs);
                    await delay(MenuWaitMs, stop);
                }
                var joined = await PlayAsync(stop);
                if (UseChair) await SitAsync(stop);
                Say(Counter("In game."));
                Plan("Menu", joined + MenuAtMs);
                inGame = await StayAsync(joined + MenuAtMs, stop);
                if (!inGame) Say("The health bar is gone: taken to be in the menu.");
            }
        }
        catch (Failed failed)
        {
            return failed.Message;
        }
        catch (Finished)
        {
            return null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<bool> StartingInGameAsync(CancellationToken stop)
    {
        var started = now();
        var without = 0;
        while (true)
        {
            var look = await LookAsync(stop);
            if (look is { InGame: true }) return true;
            if (look is not null && ++without >= MenuLooks) return false;
            if (now() - started > BlindMs) throw new Failed("the game can't be seen.");
            await delay(LookEveryMs, stop);
        }
    }

    private async Task MenuAsync(CancellationToken stop)
    {
        Say("Going to the menu.");
        Plan("Going to the menu");
        if (await PressUntilAsync(false, MenuPatienceMs, stop) is null)
            throw new Failed("could not get to the menu. Check the UI navigation key and Roblox's UI navigation setting.");
    }

    /// <returns>When the health bar showed up.</returns>
    private async Task<long> PlayAsync(CancellationToken stop)
    {
        Say("Joining.");
        Plan("Joining");
        return await PressUntilAsync(true, PlayPatienceMs, stop)
               ?? throw new Failed("could not get back into the game from the menu.");
    }

    /// <summary>Presses the keys, and again if it did not work, until the game is as wanted.</summary>
    /// <returns>When it was first seen so, or null.</returns>
    private async Task<long?> PressUntilAsync(bool inGame, int patience, CancellationToken stop)
    {
        var focused = false;
        for (var attempt = 0; attempt < Tries; attempt++)
        {
            stop.ThrowIfCancellationRequested();
            if (!await game.FocusAsync())
            {
                await delay(FocusAgainMs, stop);
                continue;
            }
            focused = true;
            try
            {
                // Never pressed once it is already as wanted: the same keys would undo it.
                if (await SeenAsync(inGame, 0, stop) is { } already) return already;
                if (!await game.PressMenuAsync(stop))
                {
                    await delay(LookEveryMs, stop);
                    continue;
                }
                await delay(TakenMs, stop);
            }
            finally
            {
                await game.ReleaseAsync();   // the wait for it to happen needs no focus
            }
            if (await SeenAsync(inGame, patience, stop) is { } seen) return seen;
        }
        if (!focused) throw new Failed("Roblox could not be brought to the front.");
        return null;
    }

    // One health bar is proof of being in game; its absence has to last, as one bad picture proves nothing.
    private async Task<long?> SeenAsync(bool inGame, int patience, CancellationToken stop)
    {
        var started = now();
        long since = 0;
        var inRow = 0;
        var wanted = inGame ? 1 : MenuLooks;
        while (true)
        {
            var look = await LookAsync(stop);
            if (look?.InGame == inGame)
            {
                if (inRow++ == 0) since = now();
                if (inRow >= wanted) return since;
            }
            else inRow = 0;
            // A run of the wanted answer is finished even when the time is up.
            // Without a picture yet there is no answer, so a little longer is given.
            if (inRow == 0 && now() - started >= patience + (look is null ? RestoreAfterMs : 0)) return null;
            await delay(LookEveryMs, stop);
        }
    }

    private async Task SitAsync(CancellationToken stop)
    {
        Plan("Taking the chair");
        await delay(SpawnSettleMs, stop);
        string? why;
        try
        {
            why = !await game.FocusAsync() ? "Roblox could not be brought to the front" : await game.SitAsync(stop);
            await delay(TakenMs, stop);
        }
        finally
        {
            await game.ReleaseAsync();
        }
        if (why is not null) await GiveUpSittingAsync(why, stop);
    }

    // Without the chair the character can be pushed away, so it is better off in the menu.
    private async Task GiveUpSittingAsync(string why, CancellationToken stop)
    {
        var menued = await PressUntilAsync(false, MenuPatienceMs, stop) is not null;
        throw new Failed($"the chair did not work ({why.TrimEnd('.')}). " +
                         (menued ? "Went to the menu." : "Could not get to the menu either!"));
    }

    /// <returns>False when the health bar went away before it was time.</returns>
    private async Task<bool> StayAsync(long until, CancellationToken stop)
    {
        var started = now();
        var without = 0;
        long lastDay = started, lastSeen = started;
        while (now() < until)
        {
            var look = await LookAsync(stop);
            if (look is not null) lastSeen = now();
            // No picture at all, as when minimized: bring it back, and never miss the time to menu.
            else if (now() - lastSeen > BlindMs) throw new Failed("the game can't be seen.");
            else if (now() - lastSeen > RestoreAfterMs)
            {
                await game.FocusAsync();
                await game.ReleaseAsync();
            }

            if (look is { InGame: false })
            {
                if (++without >= MenuLooks) return false;
            }
            else if (look is not null) without = 0;

            if (look?.Day is { } day && now() - lastDay >= DayEveryMs)
            {
                lastDay = now();
                if (await _days.FeedAsync(day) is { } gain)
                {
                    Gained?.Invoke(gain);
                    Say(gain.Day is { } number ? $"Day gained: now day {number}." : "Day gained.");
                }
            }
            if (Activity is not null && now() < until)
            {
                var why = await Activity(until, stop);
                if (why == Done) throw new Finished();
                if (why is not null) throw new Failed(why);
            }
            await delay((int)Math.Clamp(until - now(), 1, LookEveryMs), stop);
        }
        return true;
    }

    private async Task<FarmLook?> LookAsync(CancellationToken stop)
    {
        var look = await game.LookAsync();
        stop.ThrowIfCancellationRequested();
        return look;
    }

    private string Counter(string text) =>
        _days.Day is { } day ? $"{text} Day {day}." : _days.Watching ? $"{text} Watching the day counter." : text;

    private void Say(string text) => Said?.Invoke(text);

    private void Plan(string what, long? at = null) => Planned?.Invoke(new FarmPlan(what, at));
}
