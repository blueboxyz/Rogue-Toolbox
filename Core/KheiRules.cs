namespace RogueToolbox;

/// <summary>The "khei" block of a moves.json entry.</summary>
public class KheiRules
{
    public double? Cooldown { get; set; }
    public double? SnapCooldown { get; set; }
    public bool? SnapEndsOnRelease { get; set; }
}