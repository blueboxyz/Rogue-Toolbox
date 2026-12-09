namespace RogueToolbox;

/// <summary>
/// Follows whether you are typing a chat message, from the keys you press: the chat key opens it, Enter or
/// Escape ends it. Safe to read from any thread.
/// </summary>
public sealed class ChatTyping
{
    private const int Enter = 0x0D, Escape = 0x1B, NumpadSlash = 0x6F;
    private const int SlashScan = 0x35;   // the QWERTY "/" place, which is how Roblox reads it

    private volatile bool _typing;

    public bool Typing => _typing;

    public void Forget() => _typing = false;

    /// <returns>True when the key belongs to the chat: part of a message, or the key that opened it.</returns>
    public bool Key(int virtualKey, int scanCode, bool extended)
    {
        if (_typing)
        {
            if (virtualKey is Enter or Escape) _typing = false;
            return true;
        }
        if ((scanCode == SlashScan && !extended) || virtualKey == NumpadSlash)
        {
            _typing = true;
            return true;
        }
        return false;
    }
}
