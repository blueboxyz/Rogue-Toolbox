namespace RogueToolbox;

/// <summary>
/// Who is on each running Roblox: the account from its log, and the character from the name over its health bar,
/// looked at in its own window whether that is in front or not.
/// </summary>
internal sealed class ClientNames
{
    private static readonly TimeSpan LookAgain = TimeSpan.FromSeconds(30);   // a new character gets a new name
    private const int Tries = 10, BetweenTriesMs = 100;                      // a new capture takes a moment

    private readonly Dictionary<int, string> _characters = [];
    private readonly Dictionary<int, long> _lookedAt = [];
    private bool _looking;

    /// <summary>"account : character", with what isn't known yet said plainly.</summary>
    public string Label(RobloxWindow window, RobloxSession session) =>
        $"{session.UserName ?? $"Roblox {window.ProcessId}"} : {_characters.GetValueOrDefault(window.ProcessId, "character not seen")}";

    /// <summary>Reads the characters not read lately. A menu or a minimized window keeps the last name.</summary>
    public async Task RefreshAsync(IReadOnlyList<RobloxWindow> windows)
    {
        if (_looking) return;
        _looking = true;
        try
        {
            foreach (var gone in _lookedAt.Keys.Where(id => windows.All(w => w.ProcessId != id)).ToList())
            {
                _lookedAt.Remove(gone);
                _characters.Remove(gone);
            }
            foreach (var window in windows)
            {
                var now = Environment.TickCount64;
                if (_lookedAt.TryGetValue(window.ProcessId, out var at) && now - at < LookAgain.TotalMilliseconds) continue;
                _lookedAt[window.ProcessId] = now;
                if (await ReadAsync(window) is { } name) _characters[window.ProcessId] = name;
            }
        }
        finally
        {
            _looking = false;
        }
    }

    private static async Task<string?> ReadAsync(RobloxWindow window)
    {
        if (GameWindow.AreaOf(window.Handle) is not { } area) return null;
        var part = HealthBarFinder.SearchArea(area.Width, area.Height);
        // Let go again at once: a capture left running costs the graphics card all the while.
        using var capture = new GameCapture(window.Handle);
        try
        {
            for (var i = 0; i < Tries; i++)
            {
                using var image = await Task.Run(() => capture.Capture(area, part));
                if (image is not null)
                    return HealthBarFinder.Find(image) is { } bar ? await CharacterNameReader.ReadAsync(image, bar) : null;
                await Task.Delay(BetweenTriesMs);
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Problem($"reading a character's name: {ex.GetType().Name}: {ex.Message}");
        }
        return null;
    }
}
