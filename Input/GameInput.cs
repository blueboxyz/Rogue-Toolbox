using System.Windows;

namespace RogueToolbox;

/// <summary>Turns raw keys and clicks into game actions, ignoring chat typing and other windows.</summary>
internal sealed class GameInput(Func<bool> listening, Func<Int32Rect[]> screenSlots,
    Func<int, int, bool, bool> inventoryClick) : IDisposable
{
    private const int Enter = 0x0D, F2 = 0x71, F4 = 0x73;
    // Scan codes: the QWERTY places, which is how Roblox reads keys.
    private const int RKey = 0x13, QKey = 0x10, FKey = 0x21, SpaceKey = 0x39, SKey = 0x1F;

    private InputHooks? _hooks;
    // The same keys followed twice: in order with the other key events, and the moment they happen, for the
    // questions the hook thread answers itself.
    private readonly ChatTyping _chat = new(), _chatNow = new();

    private const int WKey = 0x11, AKey = 0x1E, DKey = 0x20;

    private readonly HashSet<int> _walking = [];   // which of W A S D are held

    /// <summary>
    /// True while S is the only walking key held. With another one as well, the game does a normal dash.
    /// </summary>
    public bool MovingBackwards => _walking.Count == 1 && _walking.Contains(SKey);

    /// <summary>True while F is held. Nothing can be used then, so only the perfect block is reported.</summary>
    private bool _blocking;

    public bool Blocking => _blocking;

    /// <summary>True after the chat key, until the message is sent or abandoned.</summary>
    public bool TypingInChat => _chat.Typing;

    /// <summary>
    /// The same, as of the latest key, even one the UI thread hasn't got to yet. For questions answered on the
    /// hook thread.
    /// </summary>
    public bool TypingInChatNow => _chatNow.Typing;

    /// <summary>Every key you press yourself, in any window. For macro keys.</summary>
    public event Action<MacroKey>? OwnKeyPressed;

    /// <summary>The left button going down (true) or up under your own finger, in any window.</summary>
    public event Action<bool>? OwnLeftButton;

    /// <summary>Whether a macro key is to be kept from the game. Asked the moment it goes down.</summary>
    public Func<MacroKey, bool>? ShouldBlock;

    /// <summary>See <see cref="InputHooks.MayBlock"/>: called on the hook thread.</summary>
    public Func<MacroKey, bool>? MayBlock;

    /// <summary>See <see cref="InputHooks.Intercept"/>: called on the hook thread.</summary>
    public Func<int, bool, bool, bool>? Intercept;
    public Func<bool, bool>? InterceptLeft;

    /// <summary>See <see cref="InputHooks.KeepKey"/>: called on the hook thread.</summary>
    public Func<int, bool, bool, bool>? KeepKey;

    public event Action<int>? SlotPressed;
    public event Action? LeftClick, RightClick, RightRelease, ScanRequested, ResetRequested, Confirmed, Dash, PerfectBlock, Jump, ChargePressed;

    public void Start()
    {
        _hooks = new InputHooks();
        _hooks.KeyPressed += OnKey;
        _hooks.ShouldBlock = key => ShouldBlock?.Invoke(key) == true;
        _hooks.MayBlock = key => MayBlock?.Invoke(key) != false;
        _hooks.KeyDownNow = (virtualKey, scanCode, extended) =>
        {
            if (listening()) _chatNow.Key(virtualKey, scanCode, extended);
        };
        _hooks.ClickNow = () =>
        {
            if (listening()) _chatNow.Forget();
        };
        _hooks.Intercept = (scan, extended, down) => Intercept?.Invoke(scan, extended, down) == true;
        _hooks.InterceptLeft = down => InterceptLeft?.Invoke(down) == true;
        _hooks.KeepKey = (scan, extended, down) => KeepKey?.Invoke(scan, extended, down) == true;
        _hooks.OwnKeyPressed += key => OwnKeyPressed?.Invoke(key);
        _hooks.OwnLeftButton += down => OwnLeftButton?.Invoke(down);
        _hooks.Clicked += OnClick;
        // Letting go counts even if the game lost focus in the meantime, or the snap would never stop.
        _hooks.RightReleased += () => RightRelease?.Invoke();
        _hooks.KeyReleased += OnKeyReleased;
    }

    private void OnKeyReleased(int scanCode)
    {
        if (scanCode == RKey) RightRelease?.Invoke();
        else if (scanCode == FKey) _blocking = false;
        _walking.Remove(scanCode);
    }

    public void ForgetChat()
    {
        _chat.Forget();
        _chatNow.Forget();
    }

    private void OnKey(int virtualKey, int scanCode, bool extended)
    {
        if (scanCode is WKey or AKey or SKey or DKey && !extended) _walking.Add(scanCode);
        if (!listening()) return;
        if (virtualKey == Enter) Confirmed?.Invoke();   // Gate starts its cooldown on Enter
        if (_chat.Key(virtualKey, scanCode, extended)) return;
        if (virtualKey == F2) ScanRequested?.Invoke();
        else if (virtualKey == F4) ResetRequested?.Invoke();
        // The game treats R as a right click. Read by its place on the keyboard (QWERTY R), as Roblox does.
        else if (scanCode == FKey && !extended)
        {
            _blocking = true;
            PerfectBlock?.Invoke();
        }
        else if (scanCode == RKey && !extended) Use(RightClick);
        else if (scanCode == QKey && !extended) Use(Dash);
        else if (scanCode == 0x22 && !extended) ChargePressed?.Invoke();   // G
        else if (scanCode == SpaceKey && !extended) Use(Jump);
        // Scan codes 0x02-0x0D are the number row from 1 to "=", whatever the keyboard layout types there.
        else if (scanCode is >= 0x02 and <= 0x0D && !extended) SlotPressed?.Invoke(scanCode - 0x02);
    }

    private void OnClick(int x, int y, bool right)
    {
        if (!listening()) return;
        if (_chat.Typing)
        {
            _chat.Forget();   // clicking away closes the chat box; that click uses no move
            return;
        }

        // Clicks in an open inventory equip or arrange things; they never cast.
        if (inventoryClick(x, y, right)) return;

        // Clicking a hotbar slot equips it, the same as pressing its key.
        var slot = Array.FindIndex(screenSlots(), r => x >= r.X && x < r.X + r.Width && y >= r.Y && y < r.Y + r.Height);
        if (slot >= 0)
        {
            if (!right) SlotPressed?.Invoke(slot);
        }
        else Use(right ? RightClick : LeftClick);
    }

    // Something that would start a cooldown. Equipping is not one: slot keys work as usual while blocking.
    private void Use(Action? action)
    {
        if (!_blocking) action?.Invoke();
    }

    public void Dispose() => _hooks?.Dispose();
}
