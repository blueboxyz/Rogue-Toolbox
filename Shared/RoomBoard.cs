namespace RogueToolbox.Sharing;

/// <summary>Who is in which room right now. Kept in memory only; whoever falls silent is forgotten.</summary>
public class RoomBoard
{
    public static readonly TimeSpan Forgotten = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan TidyEvery = TimeSpan.FromSeconds(1);
    public const int MostMembers = 20, MostRooms = 2000, LongestName = 24, LongestId = 64;

    /// <summary>Players one address may have at once: a household with several Roblox windows fits.</summary>
    public const int MostPerCaller = 8;

    private record Entry(SharedPlayer Player, TimeSpan Seen, string Caller);

    private readonly Dictionary<string, Dictionary<string, Entry>> _rooms = [];
    private readonly Dictionary<string, int> _callers = [];   // how many entries each address has
    private readonly object _lock = new();
    private TimeSpan _tidied;

    /// <summary>Notes where one player is and returns the others there. Null when the update is not acceptable.</summary>
    /// <param name="caller">The address it came from.</param>
    public ShareReply? Update(ShareUpdate update, TimeSpan now, string caller = "")
    {
        if (update.Room is not { Length: > 0 and <= LongestId } || update.Member is not { Length: > 0 and <= LongestId }) return null;
        if (update.Hp is < 0 or > 100) return null;
        var name = new string((update.Name ?? "").Where(c => !char.IsControl(c)).Take(LongestName).ToArray()).Trim();
        if (name.Length == 0) name = "Player";

        lock (_lock)
        {
            if (now - _tidied >= TidyEvery) Tidy(now);
            var known = _rooms.GetValueOrDefault(update.Room);
            if (known?.GetValueOrDefault(update.Member) is not { } old)
            {
                if (known is null ? _rooms.Count >= MostRooms : known.Count >= MostMembers) return null;
                if (_callers.GetValueOrDefault(caller) >= MostPerCaller) return null;
                _callers[caller] = _callers.GetValueOrDefault(caller) + 1;
            }
            else caller = old.Caller;   // stays counted where it was first counted
            if (known is null) _rooms[update.Room] = known = [];
            known[update.Member] = new Entry(new SharedPlayer(update.Member, name, update.Hp), now, caller);
            return new ShareReply(known.Values.Where(e => now - e.Seen <= Forgotten && e.Player.Member != update.Member)
                .Select(e => e.Player)
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Member).ToList());
        }
    }

    private void Tidy(TimeSpan now)
    {
        _tidied = now;
        foreach (var (key, room) in _rooms.ToList())
        {
            foreach (var (member, entry) in room.Where(m => now - m.Value.Seen > Forgotten).ToList())
            {
                room.Remove(member);
                if (--_callers[entry.Caller] == 0) _callers.Remove(entry.Caller);
            }
            if (room.Count == 0) _rooms.Remove(key);
        }
    }
}
