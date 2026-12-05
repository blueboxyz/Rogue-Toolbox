using System.Windows;

namespace RogueToolbox;

/// <summary>Auto bard's mouse: moves and clicks through the app's one input sender, in order.</summary>
internal sealed class BardMouse(InputSender sender) : IBardMouse
{
    public Point Cursor => sender.Cursor;

    // One line a click in the delay log, not one for every step of a glide.
    public void MoveTo(Point screen) => sender.GlideTo(screen);

    public void Click(int holdMs)
    {
        sender.Sent().Wait();   // the move goes first
        InputDelayLog.Note($"auto bard clicked at {Cursor.X:0},{Cursor.Y:0}");
        sender.ClickAsync(false, holdMs).Wait();
    }
}
