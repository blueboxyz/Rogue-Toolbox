using System.Windows;

namespace RogueToolbox;

/// <summary>One left click at a place in the game, with your own mouse held off while it happens.</summary>
internal static class GameClick
{
    /// <param name="exact">The place matters: not clicked if the game pulls the mouse elsewhere.</param>
    /// <param name="putBack">Return the mouse to where it was, as you may be using it elsewhere.</param>
    /// <param name="aimMs">For the game to see where the mouse is, before the click and again after it.</param>
    /// <returns>Null when clicked, otherwise why not.</returns>
    public static async Task<string?> AtAsync(InputSender sender, Point target, Func<bool> canAct, bool exact,
        bool putBack, CancellationToken stop, int aimMs = 100, int holdMs = 40)
    {
        if (!canAct()) return "the game is not in front";
        var was = sender.Cursor;
        sender.HoldMouse(true);
        try
        {
            sender.MoveTo(target);
            await sender.Sent();
            await Task.Delay(aimMs, stop);
            if (!canAct()) return "the game is not in front";
            if (exact && (sender.Cursor - target).Length > 8) return "the mouse is held elsewhere: switch Shiftlock off";
            if (!GameWindow.IsUnderMouse()) return "another window covers the game where it clicks";
            await sender.ClickAsync(false, holdMs);
            await Task.Delay(aimMs, stop);
            return null;
        }
        finally
        {
            if (putBack) sender.MoveTo(was);
            await sender.Sent();
            sender.HoldMouse(false);
        }
    }
}
