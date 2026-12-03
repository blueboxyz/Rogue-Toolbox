namespace RogueToolbox;

/// <summary>Which charge is on, if any.</summary>
public class ChargeState
{
    private string? _charge;
    private TimeSpan _endsAt;

    public string? Active(TimeSpan now) => now < _endsAt ? _charge : null;

    public void Set(string charge, double lasts, TimeSpan now) => (_charge, _endsAt) = (charge, now + TimeSpan.FromSeconds(lasts));

    public void Clear() => (_charge, _endsAt) = (null, TimeSpan.Zero);
}
