using RogueToolbox.Sharing;

namespace RogueToolbox;

/// <summary>An observed instance that is in a game, so can share.</summary>
public record SharingInstance(RobloxWindow Window, string GameServer);

/// <summary>
/// Shares the health of each observed instance as a player of its own, and remembers who each one can see.
/// Used from the UI thread; reading and sending are handed in so they can be tried without a game or server.
/// </summary>
public class HealthShare(Func<RobloxWindow, Task<int?>> readHealth, Func<ShareUpdate, Task<ShareResult>> send)
{
    /// <summary>Others are no longer shown when the server has not answered for this long.</summary>
    private static readonly TimeSpan Stale = TimeSpan.FromSeconds(3);

    private class State
    {
        public readonly string Member = Guid.NewGuid().ToString("N");
        public bool Busy;
        public int? Hp;
        public List<SharedPlayer> Others = [];
        public TimeSpan Heard;
        public string? Error;
    }

    private readonly Dictionary<int, State> _states = [];

    /// <summary>One round: read and send for each. An instance still waiting for the last round is skipped.</summary>
    public Task TickAsync(IReadOnlyList<SharingInstance> instances, string code, string name, Func<TimeSpan> now)
    {
        foreach (var gone in _states.Keys.Except(instances.Select(i => i.Window.ProcessId)).ToList()) _states.Remove(gone);
        return Task.WhenAll(instances.Select((instance, number) =>
            OneAsync(instance, code, number == 0 ? name : $"{name} {number + 1}", now)));
    }

    private async Task OneAsync(SharingInstance instance, string code, string name, Func<TimeSpan> now)
    {
        if (!_states.TryGetValue(instance.Window.ProcessId, out var state)) _states[instance.Window.ProcessId] = state = new State();
        if (state.Busy) return;
        state.Busy = true;
        try
        {
            state.Hp = await readHealth(instance.Window);
            var result = await send(new ShareUpdate(ShareKeys.Room(code, instance.GameServer), state.Member, name, state.Hp));
            state.Error = result.Error;
            if (result.Others is { } others) (state.Others, state.Heard) = (others, now());
            else if (now() - state.Heard > Stale) state.Others = [];
        }
        finally
        {
            state.Busy = false;
        }
    }

    /// <summary>Who one instance can see.</summary>
    public IReadOnlyList<SharedPlayer> OthersFor(int processId, TimeSpan now) =>
        _states.TryGetValue(processId, out var state) && now - state.Heard <= Stale ? state.Others : [];

    public string Describe(int processId, TimeSpan now) => !_states.TryGetValue(processId, out var state)
        ? "not sharing"
        : state.Error ?? $"your health {(state.Hp is { } hp ? hp + " %" : "not seen")}, others here: {OthersFor(processId, now).Count}";

    public void Clear() => _states.Clear();
}
