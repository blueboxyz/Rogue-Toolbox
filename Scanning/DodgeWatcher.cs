using System.Windows;

namespace RogueToolbox;

/// <summary>Reads the "Dodges:" text, about 14 times a second, where it sits over the middle of the hotbar.</summary>
internal sealed class DodgeWatcher(GameCapture capture)
{
    private readonly FrameLimiter _looks = new(14);
    private bool _looking;

    /// <param name="slots">The hotbar slots found, relative to the game.</param>
    /// <param name="seen">Told what each look showed, on the caller's thread.</param>
    public async void Refresh(TimeSpan now, IReadOnlyCollection<Int32Rect> slots, double scale, Action<bool?, bool[,]?> seen)
    {
        if (_looking || slots.Count == 0 || !_looks.IsDue(now)) return;
        _looking = true;
        try
        {
            var area = GameWindow.Area();
            var middle = (slots.Min(s => s.X) + slots.Max(s => s.X + s.Width)) / 2;
            var top = slots.Max(s => s.Y);
            // The original tool's spot on a 1080p screen, with some room around it.
            var part = new Int32Rect(middle - (int)(75 * scale), top - (int)(156 * scale), (int)(145 * scale), (int)(46 * scale));
            if (part.X < 0 || part.Y < 0 || part.X + part.Width > area.Width || part.Y + part.Height > area.Height) return;
            var read = await Task.Run(() => capture.Capture(area, part) is { } image ? DodgeTextReader.Read(image, scale) : (null, null));
            seen(read.Item1, read.Item2);
        }
        catch (InvalidOperationException)
        {
            // Windows refused this capture; the next look will try again.
        }
        finally
        {
            _looking = false;
        }
    }
}
