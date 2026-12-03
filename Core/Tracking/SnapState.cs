namespace RogueToolbox;

/// <summary>
/// The one cooldown every snap spell shares. Its length is that of the snap that was used,
/// whichever snap you want to use next.
/// </summary>
public class SnapState
{
    private TimeSpan _readyAt;
    private double _runningCooldown;
    private bool _endsOnRelease;
    private double _waitingCooldown;
    private TimeSpan _deadline;
    private double _length, _waitLength;

    /// <summary>True when the running cooldown's length was only assumed.</summary>
    public bool Guessed { get; private set; }

    /// <summary>Id of a snap that is still running (its cooldown has not started), or null.</summary>
    public string? Running { get; private set; }

    /// <summary>Id of a snap that was cast and waits for Enter (Gate), or null.</summary>
    public string? Waiting { get; private set; }

    public TimeSpan Left(TimeSpan now) => _readyAt > now ? _readyAt - now : TimeSpan.Zero;

    public TimeSpan WaitLeft(TimeSpan now) => Waiting is not null && _deadline > now ? _deadline - now : TimeSpan.Zero;

    /// <summary>How much of the shared cooldown, or of the wait for Enter, is still to go (1 to 0).</summary>
    public double Part(TimeSpan now) => _length > 0 ? Math.Clamp(Left(now).TotalSeconds / _length, 0, 1) : 0;

    public double WaitPart(TimeSpan now) => _waitLength > 0 ? Math.Clamp(WaitLeft(now).TotalSeconds / _waitLength, 0, 1) : 0;

    public bool CanCast(TimeSpan now) => Running is null && Left(now) <= Timers.Grace;

    /// <summary>Puts all snaps on cooldown. A shorter lock never cuts a longer one short.</summary>
    public void Lock(double seconds, TimeSpan now, bool guessed = false)
    {
        var readyAt = now + TimeSpan.FromSeconds(seconds);
        if (readyAt > _readyAt) (_readyAt, _length, Guessed) = (readyAt, seconds, guessed);
    }

    public void Run(string moveId, double cooldownAfter, bool endsOnRelease) =>
        (Running, _runningCooldown, _endsOnRelease) = (moveId, cooldownAfter, endsOnRelease);

    /// <summary>
    /// Stops a running snap, if this is the action that ends it, and starts its cooldown.
    /// False when nothing was stopped.
    /// </summary>
    public bool Stop(TimeSpan now, bool released)
    {
        if (Running is null || _endsOnRelease != released) return false;
        Running = null;
        Lock(_runningCooldown, now);
        return true;
    }

    public void Wait(string moveId, double cooldownAfter, double atMost, TimeSpan now) =>
        (Waiting, _waitingCooldown, _deadline, _waitLength) = (moveId, cooldownAfter, now + TimeSpan.FromSeconds(atMost), atMost);

    /// <summary>Enter was pressed: a waiting snap starts its cooldown now.</summary>
    public void Confirm(TimeSpan now)
    {
        Advance(now);
        if (Waiting is null) return;
        Waiting = null;
        Lock(_waitingCooldown, now);
    }

    /// <summary>Starts the cooldown of a snap whose wait ran out.</summary>
    public void Advance(TimeSpan now)
    {
        if (Waiting is null || now < _deadline) return;
        Waiting = null;
        Lock(_waitingCooldown, _deadline);
    }

    public void Clear() => (Running, Waiting, _readyAt) = (null, null, TimeSpan.Zero);
}
