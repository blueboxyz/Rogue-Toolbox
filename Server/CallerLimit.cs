namespace RogueToolbox.Server;

/// <summary>At most so many of something per address in a stretch of time.</summary>
internal class CallerLimit(int most, TimeSpan window)
{
    private const int MostAddresses = 10_000;   // so a flood from many addresses can't fill the memory

    private readonly Dictionary<string, (TimeSpan Since, int Count)> _counts = [];
    private readonly object _lock = new();

    public bool IsFull(string caller, TimeSpan now)
    {
        lock (_lock) return Current(caller, now).Count >= most;
    }

    public void Add(string caller, TimeSpan now)
    {
        lock (_lock)
        {
            if (_counts.Count >= MostAddresses && !_counts.ContainsKey(caller)) _counts.Clear();
            var (since, count) = Current(caller, now);
            _counts[caller] = (since, count + 1);
        }
    }

    private (TimeSpan Since, int Count) Current(string caller, TimeSpan now) =>
        _counts.TryGetValue(caller, out var kept) && now - kept.Since < window ? kept : (now, 0);
}
