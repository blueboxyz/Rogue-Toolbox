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
            var level = await Task.Run(() =>
            {
                using var image = capture.Capture(area, found.Inside);
                return image is null ? (double?)null : ManaLevelReader.Read(image);
            });
            lock (Detector) Detector.Mana(now.TotalSeconds, level);   // Space comes from the hook thread
        }
        catch (Exception ex)
        {
            // Windows refused this capture, or reading it failed: the next look tries again.
            DiagnosticLog.Problem($"ClimbWatcher: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _looking = false;
        }
    }
}
