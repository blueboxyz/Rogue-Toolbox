using System.Windows;
using RogueToolbox;

// A pretend game, keyboard and mouse button.
class Fake : IMacroGame, IMacroInput
{
    private readonly List<string> _log = [];
    private Point _cursor = new(900, 100);
    public string Log => string.Join(" ", _log);
    public MacroRunner? Runner;
    public bool CanRun { get; set; } = true;
    public bool InventoryOpen { get; set; }
    public bool InventoryDead, ShiftLock, LoseFocusAfterKey, StopAfterKey;
    public Int32Rect Area => new(0, 0, 1000, 600);
    /// <summary>Where the helmet's card is at each look; the last one stays.</summary>
    public int[] CardX = [100];
    /// <summary>As a card does under the mouse: it can't be read, or it is gone altogether.</summary>
    public bool UnreadUnderMouse, GoneUnderMouse;
    private int _looks;
    private bool Hovered => _log.Count > 0 && _log[^1].StartsWith("move");
    private Int32Rect Card => new(CardX[Math.Clamp(_looks - 1, 0, CardX.Length - 1)], 200, 50, 50);
    public int InventoryLooks => ++_looks;
    public bool CardAt(Point p) => InventoryOpen && !(GoneUnderMouse && Hovered)
        && p.X >= Card.X && p.X < Card.X + Card.Width && p.Y >= Card.Y && p.Y < Card.Y + Card.Height;
    public Int32Rect? FindItem(string name) =>
        InventoryOpen && !((UnreadUnderMouse || GoneUnderMouse) && Hovered)
        && name.Equals("Sigil Helmet", StringComparison.OrdinalIgnoreCase) ? Card : null;
    public Point Cursor => _cursor;
    public bool NoMenu;
    public Task<Int32Rect?> FindMenuButtonAsync() => Task.FromResult<Int32Rect?>(NoMenu ? null : new Int32Rect(900, 40, 40, 20));
    public void MoveTo(Point p)
    {
        _log.Add($"move{p.X},{p.Y}");
        _cursor = ShiftLock ? new Point(500, 300) : p;
    }
    public void MoveBy(int right) => _log.Add($"turn{right}{(ShiftLock ? "" : " unlocked")}{(Held ? "" : " loose")}");
    /// <summary>The Shiftlock key does nothing.</summary>
    public bool ShiftDead;
    public Task PressKeyAsync(MacroKey key, int holdMs)
    {
        _log.Add($"key{key.ScanCode}");
        if (key.ScanCode == 41 && !InventoryDead) InventoryOpen = !InventoryOpen;
        if (key.ScanCode == 42 && !ShiftDead) ShiftLock = !ShiftLock;
        if (LoseFocusAfterKey) CanRun = false;
        if (StopAfterKey) Runner!.Stop();
        return Task.CompletedTask;
    }
    public bool Held;
    /// <summary>Whether the mouse was held at each click.</summary>
    public List<bool> HeldAtClick = [];
    public void HoldMouse(bool hold) => Held = hold;
    public Task ClickAsync(bool right, int holdMs)
    {
        HeldAtClick.Add(Held);
        _log.Add(right ? "right" : "left");
        return Task.CompletedTask;
    }
}

class Button : IClickInput
{
    private int _downs;
    public volatile bool IsDown;
    public int Downs => Volatile.Read(ref _downs);
    public void LeftDown() { Interlocked.Increment(ref _downs); IsDown = true; }
    public void LeftUp() => IsDown = false;
}
