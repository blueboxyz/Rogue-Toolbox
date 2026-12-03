namespace RogueToolbox;

/// <summary>Reads the health bar of each instance from its own window, whether it is in front or not.</summary>
internal sealed class HealthReader : IDisposable
{
    private readonly Dictionary<IntPtr, GameCapture> _captures = [];

    /// <returns>Null when there is no bar to see: minimized, a menu, or no picture yet.</returns>
    public Task<int?> ReadAsync(RobloxWindow window)
    {
        if (!_captures.TryGetValue(window.Handle, out var capture)) _captures[window.Handle] = capture = new GameCapture(window.Handle);
        if (GameWindow.AreaOf(window.Handle) is not { } area) return Task.FromResult<int?>(null);
        return Task.Run(() =>
        {
            try
            {
                return capture.Capture(area, HealthBarFinder.SearchArea(area.Width, area.Height)) is { } image
                    ? HealthBarFinder.Find(image)?.Percent : null;
            }
            catch (InvalidOperationException)
            {
                return null;   // Windows refused this picture; the next round tries again
            }
        });
    }

    /// <summary>Lets go of windows no longer being read.</summary>
    public void Keep(IEnumerable<IntPtr> windows)
    {
        foreach (var gone in _captures.Keys.Except(windows).ToList())
        {
            _captures[gone].Dispose();
            _captures.Remove(gone);
        }
    }

    public void Dispose() => Keep([]);
}
