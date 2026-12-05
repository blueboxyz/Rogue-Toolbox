using System.Windows;

namespace RogueToolbox;

/// <summary>Auto bard's mouse: moves and clicks through the app's one input sender, in order.</summary>
internal sealed class BardMouse(InputSender sender) : IBardMouse
{
    public Point Cursor => sender.Cursor;

    public void MoveTo(Point screen) => sender.MoveTo(screen);

    public void Click(int holdMs)
    {
        sender.Sent().Wait();   // the move goes first
        sender.ClickAsync(false, holdMs).Wait();
    }
}
