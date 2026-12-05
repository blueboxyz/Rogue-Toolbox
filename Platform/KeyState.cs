using System.Runtime.InteropServices;

namespace RogueToolbox;

/// <summary>Whether a key or mouse button is down right now, on the physical keyboard by scan code.</summary>
internal static class KeyState
{
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int virtualKey);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);

    private const uint ScanToVirtualEx = 3;
    private const int MiddleButton = 0x04, SideButton1 = 0x05, SideButton2 = 0x06;

    public static bool IsDown(MacroKey key)
    {
        var virtualKey = key.ScanCode switch
        {
            MacroKeys.MiddleButton => MiddleButton,
            MacroKeys.SideButton1 => SideButton1,
            MacroKeys.SideButton2 => SideButton2,
            _ => (int)MapVirtualKey((uint)key.ScanCode | (key.Extended ? 0xE000u : 0), ScanToVirtualEx),
        };
        return virtualKey != 0 && (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }
}
