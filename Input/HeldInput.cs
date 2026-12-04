namespace RogueToolbox;

/// <summary>A key (by scan code) or mouse button the app has pressed and not yet let go.</summary>
public readonly record struct HeldItem(int ScanCode, bool Extended, bool IsMouse, bool Right);

/// <summary>
/// Remembers what the app is holding down, so that a crash can let go of it all instead of leaving a key stuck
/// in the game. Safe to use from any thread.
/// </summary>
public sealed class HeldInput
{
    private readonly HashSet<HeldItem> _held = [];
    private readonly object _lock = new();

    public void Key(int scanCode, bool extended, bool down) => Note(new HeldItem(scanCode, extended, false, false), down);

    public void Button(bool right, bool down) => Note(new HeldItem(0, false, true, right), down);

    private void Note(HeldItem item, bool down)
    {
        lock (_lock)
        {
            if (down) _held.Add(item);
            else _held.Remove(item);
        }
    }

    /// <summary>Everything still held, now forgotten: the caller lets go of it.</summary>
    public List<HeldItem> TakeAll()
    {
        lock (_lock)
        {
            var all = _held.ToList();
            _held.Clear();
            return all;
        }
    }
}
