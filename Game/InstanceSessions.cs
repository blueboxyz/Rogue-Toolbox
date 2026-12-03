namespace RogueToolbox;

/// <summary>Follows the place and server of each running Roblox by itself.</summary>
public class InstanceSessions
{
    private readonly Dictionary<int, RobloxSession> _sessions = [];

    /// <summary>The session of one instance, read up to now.</summary>
    public RobloxSession For(RobloxWindow window)
    {
        if (!_sessions.TryGetValue(window.ProcessId, out var session))
            _sessions[window.ProcessId] = session = RobloxSession.ForThisUser(window.StartedUtc);
        session.Refresh();
        return session;
    }
}
