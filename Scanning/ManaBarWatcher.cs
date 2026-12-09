using System.Windows;

namespace RogueToolbox;

/// <summary>Looks for the mana bar now and then. It doesn't move, so once a second is plenty.</summary>
internal class ManaBarWatcher(GameCapture capture)
{
    private readonly FrameLimiter _looks = new(1);
    private bool _looking;

    /// <summary>Where the bar was last seen, relative to the top left of the game area.</summary>
    public ManaBar? Bar { get; private set; }

    private int _areaWidth, _areaHeight;
    private ManaBar? _candidate;

    private static bool Near(ManaBar a, ManaBar b) =>
        Math.Abs(a.Inside.X - b.Inside.X) <= 2 && Math.Abs(a.Inside.Y - b.Inside.Y) <= 2 &&
        Math.Abs(a.Inside.Width - b.Inside.Width) <= 2 && Math.Abs(a.Inside.Height - b.Inside.Height) <= 2;

    /// <summary>
    /// One odd look (a spell effect, a covered rail, some other orange stripe) must not move the marks: a different
    /// bar only replaces the current one when two looks in a row agree on it. Small jitter is ignored.
    /// </summary>
    private void Accept(ManaBar found)
    {
        if (Bar is null) { Bar = found; return; }
        if (Near(found, Bar)) { _candidate = null; return; }
        if (_candidate is not null && Near(found, _candidate)) { Bar = found; _candidate = null; }
        else _candidate = found;
    }

    public async void Refresh(TimeSpan now)
    {
        if (_looking || !_looks.IsDue(now)) return;
        _looking = true;
        try
        {
            var area = GameWindow.Area();
            // A resized window moves the bar, so the old position means nothing any more.
            if (area.Width != _areaWidth || area.Height != _areaHeight)
            {
                (_areaWidth, _areaHeight) = (area.Width, area.Height);
                Bar = null;
                _candidate = null;
            }
            var left = new Int32Rect(0, 0, (int)(area.Width * 0.4), area.Height);
            // A miss keeps the last position: the bar may just be covered or tinted for a moment.
            if (await Task.Run(() =>
                {
                    using var image = capture.Capture(area, left);
                    return image is null ? null : ManaBarFinder.Find(image, area.Height);
                }) is { } found)
                Accept(found);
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