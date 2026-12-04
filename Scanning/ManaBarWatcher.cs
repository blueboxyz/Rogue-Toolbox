using System.Windows;

namespace RogueToolbox;

/// <summary>Looks for the mana bar now and then. It doesn't move, so once a second is plenty.</summary>
internal class ManaBarWatcher(GameCapture capture)
{
    private readonly FrameLimiter _looks = new(1);
    private bool _looking;

    /// <summary>Where the bar was last seen, relative to the top left of the game area.</summary>
    public ManaBar? Bar { get; private set; }

    public async void Refresh(TimeSpan now)
    {
        if (_looking || !_looks.IsDue(now)) return;
        _looking = true;
        try
        {
            var area = GameWindow.Area();
            var left = new Int32Rect(0, 0, (int)(area.Width * 0.4), area.Height);
            // A miss keeps the last position: the bar may just be covered or tinted for a moment.
            if (await Task.Run(() =>
                {
                    using var image = capture.Capture(area, left);
                    return image is null ? null : ManaBarFinder.Find(image, area.Height);
                }) is { } found)
                Bar = found;
        }
        catch (Exception ex)
        {
            // Windows refused this capture, or reading it failed: the next look tries again.
            DiagnosticLog.Problem($"ManaBarWatcher: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _looking = false;
        }
    }
}