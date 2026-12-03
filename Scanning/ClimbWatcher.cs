using System.Windows;

namespace RogueToolbox;

/// <summary>Reads the mana level several times a second for <see cref="ClimbDetector"/>.</summary>
internal sealed class ClimbWatcher(GameCapture capture, Func<ManaBar?> bar)
{
    private readonly FrameLimiter _looks = new(8);
    private bool _looking;

    public ClimbDetector Detector { get; } = new();

    public async void Refresh(TimeSpan now)
    {
        if (_looking || !_looks.IsDue(now) || bar() is not { } found) return;
        _looking = true;
        try
        {
            var area = GameWindow.Area();
            var level = await Task.Run(() => capture.Capture(area, found.Inside) is { } image ? ManaLevelReader.Read(image) : (double?)null);
            Detector.Mana(now.TotalSeconds, level);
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
