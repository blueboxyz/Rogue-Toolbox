namespace RogueHelper;

public enum MovementAction { Dash, PerfectBlock, Fist, DoubleJump }

// Cooldowns that belong to keys rather than hotbar slots. Values follow the Rogue Lineage Assist Tool.
public partial class CooldownTracker
{
    private static readonly Dictionary<MovementAction, double> MovementSeconds = new()
    {
        [MovementAction.Dash] = 1.5,
        [MovementAction.PerfectBlock] = 3,
        [MovementAction.Fist] = 2.8,
        [MovementAction.DoubleJump] = 4.1,
    };

    /// <summary>A backwards dash (only S held) takes longer.</summary>
    private const double BackDashSeconds = 2.5;

    private static readonly TimeSpan DoubleJumpWindow = TimeSpan.FromSeconds(0.5);

    // Moves only a Whisperer has: the only class with a double jump.
    private static readonly string[] WhispererMoves =
        ["Elegant Slash", "Needle's Eye", "Violent Slash", "Threading Needle", "The Soul", "The Shadow", "Double Jump"];

    private readonly Timers _movement = new();

    /// <summary>Dash and double jump timers.</summary>
    public bool TrackDodges { get; set; } = true;

    public bool TrackPerfectBlock { get; set; } = true;

    /// <summary>Right click timers of weapons, moves and the fist. Snap casts are not affected.</summary>
    public bool TrackM2 { get; set; } = true;
    private TimeSpan? _lastJump;

    public void Dash(TimeSpan now, bool backwards = false)
    {
        if (TrackDodges) Use(MovementAction.Dash, now, backwards ? BackDashSeconds : null);
    }

    public void PerfectBlock(TimeSpan now)
    {
        if (TrackPerfectBlock) Use(MovementAction.PerfectBlock, now);
    }

    /// <summary>A right click with empty hands is the fist's M2.</summary>
    public void Fist(TimeSpan now)
    {
        if (TrackM2 && EmptyHanded) Use(MovementAction.Fist, now);
    }

    /// <summary>Space: two presses close together are a double jump, for Whisperers.</summary>
    public void Jump(Profile profile, TimeSpan now)
    {
        var doubled = _lastJump is { } last && now - last <= DoubleJumpWindow;
        _lastJump = doubled ? null : now;
        if (TrackDodges && doubled && IsWhisperer(profile)) Use(MovementAction.DoubleJump, now);
    }

    public IEnumerable<(MovementAction Action, TimeSpan Left)> MovementTimers(TimeSpan now) =>
        MovementSeconds.Keys.Select(action => (action, _movement.Left(action.ToString(), now))).Where(t => t.Item2 > TimeSpan.Zero);

    /// <summary>Drops the running timers of whatever has just been switched off.</summary>
    public void ClearDisabled()
    {
        if (!TrackDodges)
            foreach (var action in new[] { MovementAction.Dash, MovementAction.DoubleJump })
                _movement.Remove(action.ToString());
        if (!TrackPerfectBlock) _movement.Remove(MovementAction.PerfectBlock.ToString());
        if (!TrackM2) _movement.Remove(MovementAction.Fist.ToString());
    }

    /// <summary>How much of a movement cooldown is still to go (1 to 0).</summary>
    public double MovementPart(MovementAction action, TimeSpan now) => _movement.Part(action.ToString(), now);

    private void Use(MovementAction action, TimeSpan now, double? seconds = null)
    {
        var key = action.ToString();
        if (!_movement.IsBusy(key, now)) _movement.Start(key, seconds ?? MovementSeconds[action], now);
    }

    private static bool IsWhisperer(Profile profile) =>
        Enumerable.Range(0, Profile.SlotCount).Any(i =>
            profile.MoveInSlot(i) is { } move && WhispererMoves.Contains(move.Name, StringComparer.OrdinalIgnoreCase));
}
