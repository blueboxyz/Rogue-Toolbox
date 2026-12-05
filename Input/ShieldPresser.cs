namespace RogueToolbox;

/// <summary>Raises a mana shield: waits a moment, taps G if wanted, then holds F.</summary>
/// <param name="mayRun">The game still has the keyboard.</param>
/// <param name="blocking">You are holding F yourself. Never true for the F sent from here.</param>
/// <param name="send">Presses (true) or lets go of the key with this scan code.</param>
public sealed class ShieldPresser(ShieldSettings settings, Func<bool> mayRun, Func<bool> blocking, Action<int, bool> send)
{
    public const int FKey = 0x21;
    private const int GKey = 0x22, TapMs = 50;

    private bool _raising;

    public async Task RaiseAsync()
    {
        if (_raising) return;
        _raising = true;
        try
        {
            await PreciseDelay.For(settings.DelayMs);   // the game gets the snap first
            if (!mayRun() || blocking()) return;        // already blocking yourself: leave it
            if (settings.TapG)
            {
                send(GKey, true);
                try { await PreciseDelay.For(TapMs); }
                finally { send(GKey, false); }
            }
            send(FKey, true);
            try { await PreciseDelay.For(settings.HoldMs); }
            finally
            {
                if (!blocking()) send(FKey, false);   // taken over by your own finger meanwhile
            }
        }
        finally
        {
            _raising = false;
        }
    }
}
