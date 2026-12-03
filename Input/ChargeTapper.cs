using System.Diagnostics;

namespace RogueToolbox;

/// <summary>
/// Taps G again and again between your M1s: from a press of the left button until a moment after the last one.
/// Made for classes that charge between attacks. Runs on the thread that tells it about the button.
/// </summary>
/// <param name="mayTap">Asked before every tap: in game, and nothing a G would get in the way of.</param>
/// <param name="send">Presses (true) or lets go of G.</param>
public sealed class ChargeTapper(RunSettings settings, Func<bool> mayTap, Action<bool> send)
{
    private const int TapMs = 30;

    /// <summary>How long after letting go the next M1 still counts as the same string of attacks.</summary>
    public const int LingerMs = 600;

    private readonly Stopwatch _sinceRelease = new();
    private bool _down, _stopped;
    private Task _tapping = Task.CompletedTask;

    /// <summary>You pressed or let go of the left button.</summary>
    /// <returns>The tapping, which ends by itself.</returns>
    public Task Left(bool down)
    {
        _down = down;
        if (!down) _sinceRelease.Restart();
        else if (settings.ChargeSpam)
        {
            _stopped = false;
            if (_tapping.IsCompleted) _tapping = TapAsync();
        }
        return _tapping;
    }

    public void Stop() => _stopped = true;

    private bool GoingOn => !_stopped && settings.ChargeSpam && (_down || _sinceRelease.ElapsedMilliseconds < LingerMs);

    private async Task TapAsync()
    {
        while (true)
        {
            await PreciseDelay.For(settings.ChargeEveryMs);   // the attack comes first
            if (!GoingOn) return;
            if (!mayTap()) continue;
            send(true);
            try { await PreciseDelay.For(TapMs); }
            finally { send(false); }
        }
    }
}
