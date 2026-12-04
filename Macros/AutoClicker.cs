namespace RogueToolbox;

public class ClickerSettings
{
    public const int Slowest = 1, Fastest = 100, LongestHold = 2000;

    public bool Enabled { get; set; }
    public int ClicksPerSecond { get; set; } = 30;

    /// <summary>How long the button is held before it starts, so that a normal click stays one click.</summary>
    public int HoldMs { get; set; } = 200;

    /// <summary>Switches the auto clicker on and off from the game. Not set unless you want one.</summary>
    public MacroKey ToggleKey { get; set; }

    public bool Toggles(MacroKey key) => ToggleKey.IsSet && key == ToggleKey;
}

/// <summary>The left mouse button, as the auto clicker presses it.</summary>
public interface IClickInput
{
    void LeftDown();
    void LeftUp();
}

/// <summary>
/// While you hold the left mouse button, clicks it over and over. Told about your own presses and releases,
/// never about the clicks it makes. Clicking happens on its own thread, to keep the pace.
/// </summary>
/// <param name="mayGoOn">False ends it until the button is pressed again.</param>
/// <param name="mayClickNow">False skips a click but keeps going, as while the mouse is outside the game.</param>
public class AutoClicker(IClickInput input, ClickerSettings settings, Func<bool> mayGoOn, Func<bool> mayClickNow)
{
    private CancellationTokenSource? _held;
    private volatile bool _clicking;

    /// <summary>True while it is clicking, not merely waiting to see whether the button stays down.</summary>
    public bool Clicking => _clicking;

    /// <summary>You pressed the left button.</summary>
    public void Press()
    {
        Release();
        if (!settings.Enabled || !mayGoOn() || !mayClickNow()) return;
        var held = _held = new CancellationTokenSource();
        new Thread(() => Run(held)) { IsBackground = true, Name = "Auto clicker" }.Start();
    }

    /// <summary>You let go of it, or something else says to stop.</summary>
    public void Release()
    {
        var held = Interlocked.Exchange(ref _held, null);
        try { held?.Cancel(); }
        catch (ObjectDisposedException) { }   // its thread has already ended
        _clicking = false;
    }

    private void Run(CancellationTokenSource held)
    {
        try { Click(held); }
        // Its wait handle is a Windows event: freed here rather than whenever the finalizer gets to it.
        finally { held.Dispose(); }
    }

    private void Click(CancellationTokenSource held)
    {
        var token = held.Token;
        if (token.WaitHandle.WaitOne(Math.Clamp(settings.HoldMs, 0, ClickerSettings.LongestHold))) return;

        using var wait = new PreciseWait();
        var next = wait.Now;
        try
        {
            while (!token.IsCancellationRequested && settings.Enabled && mayGoOn())
            {
                var interval = 1000.0 / Math.Clamp(settings.ClicksPerSecond, ClickerSettings.Slowest, ClickerSettings.Fastest);
                // No burst of catching up after having fallen behind.
                next = Math.Max(next, wait.Now - interval);
                if (mayClickNow())
                {
                    _clicking = true;
                    // The button is down for the first half of each click and up for the second.
                    input.LeftUp();   // yours is still down: let go first, or the first press changes nothing
                    input.LeftDown();
                    try { wait.Until(next + interval / 2); }
                    finally { input.LeftUp(); }
                }
                next += interval;
                // Waited in pieces, so that letting go is noticed even at one click a second.
                while (!token.IsCancellationRequested && wait.Now < next) wait.Until(Math.Min(next, wait.Now + 20));
            }
        }
        finally
        {
            // A newer press may have a thread of its own by now.
            var current = _held;
            if (current is null || current == held) _clicking = false;
        }
    }
}
