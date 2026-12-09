using System.IO;

namespace RogueToolbox;

public enum QuizState { Starting, Searching, Reading, Answering, Dialogue, Cooldown }

/// <summary>What the bot is doing, and for the waiting kind until when (on the bot's clock, in milliseconds).</summary>
public sealed record QuizPlan(QuizState State, string Detail, long? UntilMs = null);

/// <summary>
/// Does the NPC's creature quiz by itself, round after round: finds the NPC by clicking round the character, reads the
/// quiz, answers it, and takes the left choice in the dialogue that follows. A wrong answer costs a 5 minute wait
/// (the game's), which it sits out before looking for the NPC again.
/// Each step looks at the screen to see that it worked, and has a time limit; none of them goes by a fixed delay alone.
/// </summary>
/// <param name="now">A clock in milliseconds.</param>
public class QuizBot(IQuizGame game, QuizData data, Func<long> now, Func<int, CancellationToken, Task> delay, IQuizSink? sink = null)
{
    /// <summary>The game's wait after a wrong answer, and a little over.</summary>
    public const int CooldownMs = 5 * 60_000 + 15_000;

    private const int LookEveryMs = 50, QuizAppearMs = 650, ReadLooks = 3, ExtraLooks = 3, ReadGapMs = 100;
    private const double SureEnough = 0.04;           // how much closer one name must be before looking no more
    private const int ClickNotTakenMs = 1500, AnswerPatienceMs = 6000, NoDialogueMs = 4000;
    private const int DialoguePatienceMs = 3000, DialogueClicks = 3, SettleMs = 800;
    private const int BlindMs = 15_000, FocusTries = 2;
    private const int AfterByeMs = 1500, DialogueLookEveryMs = 3000;
    private const int StillCoolingMs = 60_000;        // when the NPC says the wait is not over

    private readonly CreatureRecogniser _recogniser = new(data);

    /// <summary>Stops after paying (the left choice after a right answer) this many times; 0 goes on until stopped.</summary>
    public int StopAfterCorrect { get; set; }

    /// <summary>Times in a row no quiz came up (a camera round, or the time in game, ran out) before it gives up.</summary>
    public int GiveUpAfterMisses { get; set; } = 3;

    /// <summary>Do not begin a search with less than this long left in game.</summary>
    public const int LeastTimeMs = 30_000;

    /// <summary>Camera passes round the character before giving up, and how far each one turns it (pixels dragged).</summary>
    public int MaxPasses { get; set; } = 8;
    public int TurnPixels { get; set; } = 300;

    public QuizStats Stats { get; } = new();

    public event Action<string>? Said;
    public event Action<QuizPlan>? Planned;

    /// <summary>A listed scroll turned up in the backpack after paying.</summary>
    public event Action<Scroll>? ScrollFound;

    private long _cooldownUntil;
    private bool _awaitingDay;
    private long _nextDialogueLook;

    /// <summary>The game lets a scroll be bought once a day: after paying, wait for <see cref="DayGained"/> before the next quiz.</summary>
    public bool OneBuyPerDay { get; set; }

    /// <summary>Say Bye to a dialogue found open while looking for the NPC or waiting. Off only in tests with such a picture.</summary>
    public bool CloseOpenDialogues { get; set; } = true;

    /// <summary>A new day began (the day farm saw the counter go up).</summary>
    public void DayGained() => _awaitingDay = false;
    private int _misses;
    private Dictionary<Scroll, int>? _backpack;

    private sealed class Failed(string reason) : Exception(reason);

    /// <summary>The quiz as first seen: the picture, the one before it, and the names.</summary>
    private sealed record Seen(QuizFrame Frame, QuizFrame Before, QuizSight Sight);

    /// <returns>Null when you stopped it or it did what it was asked, otherwise why it gave up.</returns>
    public async Task<string?> RunAsync(CancellationToken stop)
    {
        try
        {
            Plan(QuizState.Starting, "Looking at the game");
            await FrontAsync();
            while (true)
            {
                var why = await ActivityAsync(long.MaxValue, stop);
                if (why is not null) return why == DayFarm.Done ? null : why;
            }
        }
        catch (Failed failed)
        {
            return failed.Message;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        finally
        {
            await game.ReleaseAsync();
        }
    }

    /// <summary>
    /// One go at doing the quiz, for the day farm to call again and again while it is in game. It waits out the game's
    /// 5 minutes after a wrong answer by doing nothing, so the farm can keep going to the menu and back meanwhile.
    /// </summary>
    /// <param name="until">When there is no more time in game on the bot's clock; no new search is begun near it.</param>
    /// <returns>Null to be called again, <see cref="DayFarm.Done"/> when finished, otherwise why it gave up.</returns>
    public async Task<string?> ActivityAsync(long until, CancellationToken stop)
    {
        try
        {
            // A dialogue left open (the NPC saying the wait is not over) stops the menu from opening: say Bye first.
            if (await CloseDialogueAsync(stop, force: false)) return null;
            if (_awaitingDay)
            {
                // Nothing to click, but the farm's menu trips go on, which keep the game from kicking for idling.
                Plan(QuizState.Cooldown, "Waiting for the next day before buying again");
                await delay(1000, stop);
                return null;
            }
            if (now() < _cooldownUntil)
            {
                Plan(QuizState.Cooldown, "Waiting after a wrong answer", _cooldownUntil);
                await delay((int)Math.Clamp(_cooldownUntil - now(), 1, 1000), stop);
                return null;
            }
            if (until != long.MaxValue && until - now() < LeastTimeMs)
            {
                Plan(QuizState.Cooldown, "Not enough time left in game for a quiz", until);
                await delay((int)Math.Clamp(until - now(), 1, 1000), stop);
                return null;
            }
            await FrontAsync();
            if (_backpack is null) await BaselineAsync(stop);
            var seen = await FindAsync(until, stop);
            if (seen is null)
            {
                if (GiveUpAfterMisses > 0 && ++_misses >= GiveUpAfterMisses)
                    throw new Failed($"the NPC was not found {_misses} times: no quiz came up in any of the clicks");
                Say("No quiz came up this time.");
                return null;
            }
            _misses = 0;
            if (await ReadAsync(seen, stop) is not { } choice) return null;
            var correct = await AnswerAsync(seen, choice, stop);
            Keep(seen, choice, correct);
            Stats.Answer(choice.Guessed, choice.Clearness, correct);
            if (!correct)
            {
                Say($"Wrong: it was not {choice.Guessed.Title()} (confidence {choice.Clearness:P0}). Waiting out the 5 minutes.");
                _cooldownUntil = now() + CooldownMs;
                return null;
            }
            Say($"Right ({choice.Guessed.Title()}). {Stats.Correct} so far.");
            await DialogueAsync(stop);
            return StopAfterCorrect > 0 && Stats.Paid >= StopAfterCorrect ? DayFarm.Done : null;
        }
        catch (Failed failed)
        {
            return failed.Message;
        }
        finally
        {
            await game.ReleaseAsync();
        }
    }

    // ---- finding the NPC

    /// <returns>Null when the time in game or the camera rounds ran out without a quiz.</returns>
    private async Task<Seen?> FindAsync(long until, CancellationToken stop)
    {
        var started = now();
        QuizFrame? earlier = null;   // the picture before the last click, for a quiz that came up late
        for (var pass = 0; ; pass++)
        {
            if (now() >= until) return null;
            Plan(QuizState.Searching, $"Looking for the NPC, round {pass + 1} of {MaxPasses}");
            await game.ZoomOutAsync(stop);
            var layout = (await LookAsync(stop)).Layout;
            foreach (var (x, y) in QuizSearch.Spiral(layout))
            {
                stop.ThrowIfCancellationRequested();
                if (now() >= until) return null;
                var before = await LookAsync(stop);
                if (QuizScreens.ReadDialogue(before) is { OneButton: true } or { TwoButtons: true } && await CloseDialogueAsync(stop, force: true))
                {
                    _cooldownUntil = now() + StillCoolingMs;
                    return null;
                }
                // A quiz that took longer than the wait to come up is already there: the last click found it.
                if (earlier is not null && QuizScreens.ReadQuiz(before, null, data).Complete)
                {
                    var late = await ConfirmAsync(earlier, stop, alreadyUp: before);
                    if (late is not null)
                    {
                        Stats.Find(now() - started);
                        return late;
                    }
                }
                await ClickAsync(x, y, stop);
                Stats.Click();
                switch (await WatchAsync(before, stop))
                {
                    case { } seen:
                        Stats.Find(now() - started);
                        Say($"Found the quiz after {Stats.SearchClicks} clicks.");
                        return seen;
                }
                earlier = before;
            }
            if (pass + 1 >= MaxPasses) return null;
            await game.TurnCameraAsync(TurnPixels, stop);
        }
    }

    /// <summary>
    /// Watches for a moment after a click. A quiz seen twice in a row, with the same five names, is one. The NPC
    /// saying the wait is not over, or an old dialogue still open, is dealt with here too.
    /// </summary>
    private async Task<Seen?> WatchAsync(QuizFrame before, CancellationToken stop)
    {
        var started = now();
        string? last = null;
        int bye = 0;
        while (now() - started < QuizAppearMs)
        {
            await delay(LookEveryMs, stop);
            var frame = await LookAsync(stop);
            var sight = QuizScreens.ReadQuiz(frame, before, data);
            if (sight.Complete)
            {
                var key = string.Join(",", sight.Rows.Select(r => r.Kind));
                if (key == last) return new Seen(frame, before, sight);
                last = key;
                continue;
            }
            last = null;
            var dialogue = QuizScreens.ReadDialogue(frame);
            if ((dialogue.OneButton || dialogue.TwoButtons) && ++bye >= 2)
            {
                // Only Bye: the NPC will not do it yet. Two choices: left over from before. Bye closes either, and costs nothing.
                var layout = frame.Layout;
                var (bx, by) = dialogue.OneButton ? layout.CentreButton : layout.RightButton;
                await ClickAsync(bx, by, stop);
                if (dialogue.OneButton)
                {
                    Say("The NPC says the wait is not over. Trying again in a minute.");
                    _cooldownUntil = now() + StillCoolingMs;   // waited out by the caller, so the farm goes on to the menu meanwhile
                }
                return null;
            }
            if (!dialogue.OneButton && !dialogue.TwoButtons) bye = 0;
        }
        return null;
    }

    /// <summary>A quiz found late: it must show the same names in the picture too.</summary>
    private async Task<Seen?> ConfirmAsync(QuizFrame baseline, CancellationToken stop, QuizFrame alreadyUp)
    {
        await delay(LookEveryMs, stop);
        var again = await LookAsync(stop);
        var (a, b) = (QuizScreens.ReadQuiz(alreadyUp, null, data), QuizScreens.ReadQuiz(again, null, data));
        return b.Complete && a.Rows.Select(r => r.Kind).SequenceEqual(b.Rows.Select(r => r.Kind)) ? new Seen(again, baseline, b) : null;
    }

    // ---- reading and answering

    private sealed record Choice(CreatureKind Guessed, double Clearness, int Row, CreatureKind[] Offered);

    /// <summary>Looks at the model a few times and takes the nearer of the first two names. Null if the quiz was not one after all.</summary>
    private async Task<Choice?> ReadAsync(Seen seen, CancellationToken stop)
    {
        Plan(QuizState.Reading, "Reading the quiz");
        var offered = new[] { seen.Sight.Rows[0].Kind, seen.Sight.Rows[1].Kind };
        var kinds = CreatureKinds.All.ToArray();
        var sums = new double[kinds.Length];
        var looks = 0;
        var frame = seen.Frame;
        for (var i = 0; i < ReadLooks + ExtraLooks; i++)
        {
            if (i > 0)
            {
                await delay(ReadGapMs, stop);
                frame = await LookAsync(stop);
                var sight = QuizScreens.ReadQuiz(frame, seen.Before, data);
                // The names changing or going means this was not the quiz, or it has been closed.
                if (!sight.Complete || !sight.Rows.Take(2).Select(r => r.Kind).SequenceEqual(offered))
                {
                    Stats.FalseFind();
                    Say("The quiz went away while it was being read.");
                    return null;
                }
            }
            var guess = _recogniser.Guess(CreatureCutter.Cut(frame, seen.Before));
            foreach (var kind in kinds) sums[(int)kind] += guess.Distance(kind);
            looks++;
            var (_, clearness) = new CreatureGuess([.. sums.Select(s => s / looks)]).Between(offered[0], offered[1]);
            if (looks >= ReadLooks && clearness >= SureEnough) break;
        }
        var average = new CreatureGuess([.. sums.Select(s => s / looks)]);
        var (pick, sure) = average.Between(offered[0], offered[1]);
        Say($"Offered {offered[0].Title()} or {offered[1].Title()}; the model looks like {average.Best.Title()}. Answering {pick.Title()} ({sure:P0} clear, {looks} looks).");
        return new Choice(pick, sure, pick == offered[0] ? 0 : 1, offered);
    }

    /// <returns>True when the game accepted it (the dialogue came up), false when it was wrong.</returns>
    private async Task<bool> AnswerAsync(Seen seen, Choice choice, CancellationToken stop)
    {
        Plan(QuizState.Answering, $"Answering {choice.Guessed.Title()}");
        var layout = seen.Frame.Layout;
        var (x, y) = layout.Name(choice.Row);
        await ClickAsync(x, y, stop);
        var started = now();
        var lastClick = started;
        var lastQuiz = started;
        int clicks = 1, dialogues = 0, failures = 0;
        while (now() - started < AnswerPatienceMs)
        {
            await delay(LookEveryMs, stop);
            var frame = await LookAsync(stop);
            dialogues = QuizScreens.ReadDialogue(frame).TwoButtons ? dialogues + 1 : 0;
            if (dialogues >= 2) return true;
            failures = QuizScreens.HasFailureText(frame, seen.Before) ? failures + 1 : 0;
            if (failures >= 2) return false;
            if (QuizScreens.ReadQuiz(frame, null, data).Complete)
            {
                lastQuiz = now();
                // Still there a moment later: the click did not take.
                if (now() - lastClick > ClickNotTakenMs && clicks < 3)
                {
                    await ClickAsync(x, y, stop);
                    clicks++;
                    lastClick = now();
                }
            }
            else if (now() - lastQuiz > NoDialogueMs) break;   // the quiz is gone and nothing came: it was wrong
        }
        return false;
    }

    /// <summary>The left choice, and a look to see that the box closed.</summary>
    private async Task DialogueAsync(CancellationToken stop)
    {
        Plan(QuizState.Dialogue, "Taking the left choice");
        Stats.Pay();
        _awaitingDay = OneBuyPerDay;
        for (var click = 0; click < DialogueClicks; click++)
        {
            var frame = await LookAsync(stop);
            if (!QuizScreens.ReadDialogue(frame).TwoButtons) break;   // it has closed by itself, or was never open
            var (x, y) = frame.Layout.LeftButton;
            await ClickAsync(x, y, stop);
            var started = now();
            var gone = 0;
            while (now() - started < DialoguePatienceMs / DialogueClicks + 400)
            {
                await delay(LookEveryMs, stop);
                gone = QuizScreens.ReadDialogue(await LookAsync(stop)).TwoButtons ? 0 : gone + 1;
                if (gone >= 2)
                {
                    await delay(SettleMs, stop);
                    await ScrollsAsync(stop);
                    return;
                }
            }
        }
        var last = await LookAsync(stop);
        if (QuizScreens.ReadDialogue(last).TwoButtons) throw new Failed("the dialogue would not close");
        await delay(SettleMs, stop);
        await ScrollsAsync(stop);
    }

    /// <summary>What scrolls the backpack held before any payment, to tell later what a payment brought.</summary>
    private async Task BaselineAsync(CancellationToken stop)
    {
        if (await game.ReadBackpackAsync(stop) is { } names) _backpack = ScrollList.Count(names);
        else Say("Could not read the inventory: new scrolls cannot be told until it can.");
    }

    /// <summary>Looks in the inventory after a payment, and says which listed scrolls there are more of.</summary>
    private async Task ScrollsAsync(CancellationToken stop)
    {
        Plan(QuizState.Dialogue, "Looking in the inventory");
        var names = await game.ReadBackpackAsync(stop);
        if (names is null)
        {
            Say("Could not read the inventory after paying.");
            return;
        }
        var current = ScrollList.Count(names);
        if (_backpack is not null)
            foreach (var scroll in ScrollList.Gained(_backpack, current))
            {
                Stats.Scroll();
                Say($"Got {scroll.Name} ({scroll.TierName}).");
                ScrollFound?.Invoke(scroll);
            }
        _backpack = current;
    }

    // ---- helpers

    private void Keep(Seen seen, Choice choice, bool correct)
    {
        try
        {
            sink?.Answered(new QuizAttempt(seen.Frame, seen.Before, choice.Guessed, choice.Clearness, choice.Offered, choice.Row, correct, DateTime.Now));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say("Could not keep the picture: " + ex.Message);
        }
    }

    /// <summary>Says Bye if a dialogue is open (seen twice, to be sure). Needs no dialogue to be there: it just looks.</summary>
    /// <returns>True when there was one.</returns>
    private async Task<bool> CloseDialogueAsync(CancellationToken stop, bool force)
    {
        // Looked for every few seconds when only waiting: one look is a whole picture of the game.
        if (!CloseOpenDialogues || (!force && now() < _nextDialogueLook)) return false;
        _nextDialogueLook = now() + DialogueLookEveryMs;
        static bool Open(QuizFrame frame) => QuizScreens.ReadDialogue(frame) is { OneButton: true } or { TwoButtons: true };
        if (!Open(await LookAsync(stop))) return false;
        await delay(LookEveryMs, stop);
        var frame = await LookAsync(stop);
        if (!Open(frame)) return false;
        for (var tries = 0; tries < 3 && Open(frame); tries++)
        {
            await FrontAsync();
            var (x, y) = QuizScreens.ReadDialogue(frame).OneButton ? frame.Layout.CentreButton : frame.Layout.RightButton;
            await ClickAsync(x, y, stop);
            await delay(400, stop);
            frame = await LookAsync(stop);
        }
        if (Open(frame)) throw new Failed("the dialogue would not close with Bye");
        Say("Said Bye to close the dialogue.");
        await delay(AfterByeMs, stop);   // for the box to be gone and the game to take keys again
        return true;
    }

    private async Task ClickAsync(int x, int y, CancellationToken stop)
    {
        for (var tries = 0; ; tries++)
        {
            if (await game.ClickAsync(x, y, stop)) return;
            if (tries >= FocusTries || !await game.FocusAsync()) throw new Failed("the game is not in front and could not be brought there");
        }
    }

    private async Task FrontAsync()
    {
        if (!await game.FocusAsync()) throw new Failed("Roblox could not be brought to the front");
    }

    private async Task<QuizFrame> LookAsync(CancellationToken stop)
    {
        var started = now();
        while (true)
        {
            if (await game.LookAsync() is { } frame) return frame;
            if (now() - started > BlindMs) throw new Failed("there is no picture of the game");
            await delay(200, stop);
        }
    }

    private void Say(string text) => Said?.Invoke(text);
    private void Plan(QuizState state, string detail, long? until = null) => Planned?.Invoke(new QuizPlan(state, detail, until));
}
