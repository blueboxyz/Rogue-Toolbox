namespace RogueToolbox;

/// <summary>One entry of moves.json.</summary>
public class MoveInfo
{
    public string Name { get; set; } = "";

    /// <summary>Left-click cooldown in seconds, or null when there is none.</summary>
    public double? Cooldown { get; set; }

    /// <summary>Right-click cooldown of a normal move or weapon.</summary>
    public double? M2 { get; set; }

    /// <summary>The right click is tracked even with the optional M2 timers off.</summary>
    public bool M2Always { get; set; }

    /// <summary>True when M1 and M2 have their own timers. Normally using either puts both on cooldown.</summary>
    public bool Split { get; set; }

    /// <summary>Seconds between using the move and its effect beginning.</summary>
    public double Startup { get; set; }

    /// <summary>Putting it away during <see cref="Startup"/> cancels it, with no cooldown: drinking a potion.</summary>
    public bool CancelOnUnequip { get; set; }

    /// <summary>Seconds the effect lasts before the cooldown starts counting.</summary>
    public double Lasts { get; set; }

    /// <summary>Above zero: how long it lasts with mana dashes on, instead of <see cref="Lasts"/>.</summary>
    public double ManaDashLasts { get; set; }

    /// <summary>A spell that is snap cast with right click. All snaps share one cooldown.</summary>
    public bool Snap { get; set; }

    /// <summary>A spell. In Khei, normal casting any spell puts all of them on a short shared cooldown.</summary>
    public bool Spell { get; set; }
    public double? SnapCooldown { get; set; }

    /// <summary>This snap has its own cooldown: it neither starts nor waits for the shared one.</summary>
    public bool SnapSeparate { get; set; }

    /// <summary>The snap keeps running until a left click, and only then does the cooldown start.</summary>
    public bool SnapRuns { get; set; }

    /// <summary>A running snap stops when right click is let go, not on the next left click.</summary>
    public bool SnapEndsOnRelease { get; set; }

    /// <summary>The snap's cooldown starts when Enter is pressed, or after this many seconds.</summary>
    public double SnapWaitsForEnter { get; set; }

    /// <summary>The snap is cast, then sends this many orbs with further right clicks before cooling down.</summary>
    public int SnapOrbs { get; set; }
    public double OrbDelay { get; set; }

    /// <summary>Above zero: a stance of at most this many seconds. The cooldown starts when it ends.</summary>
    public double StanceMax { get; set; }
    public double StanceLock { get; set; }
    public double CooldownDelay { get; set; }

    /// <summary>Moves with the same group share one left-click cooldown.</summary>
    public string? Group { get; set; }

    /// <summary>Seconds the right-click effect lasts before its cooldown starts.</summary>
    public double M2Lasts { get; set; }

    /// <summary>Azure Ignition turns Azure on for this long; the other moves have a cooldown while it is on.</summary>
    public double AzureLasts { get; set; }
    public double AzureCooldown { get; set; }

    /// <summary>Above zero: left click switches a state on and off, and cannot switch off this soon.</summary>
    public double ToggleLock { get; set; }
    public bool M2NeedsToggle { get; set; }

    /// <summary>While this move lasts, axes have no right-click cooldown.</summary>
    public bool FreesAxeM2 { get; set; }

    /// <summary>Left clicking this move puts every snap on cooldown for this long.</summary>
    public double LocksSnaps { get; set; }

    /// <summary>Set on charge moves: the charge that using it puts on.</summary>
    public string? Charge { get; set; }
    public double ChargeLasts { get; set; }

    /// <summary>Set on moves that use the active charge: one cooldown per charge.</summary>
    public Dictionary<string, double>? ChargeCooldowns { get; set; }

    /// <summary>False when the value comes from an unchecked source.</summary>
    public bool Verified { get; set; }

    /// <summary>The mana percentages (lowest, highest) a spell can be normal cast and snap cast at.</summary>
    public double[]? CastMana { get; set; }
    public double[]? SnapMana { get; set; }

    /// <summary>What is different in Khei. Only the fields set here replace the ones above.</summary>
    public KheiRules? Khei { get; set; }

    /// <summary>This entry as it behaves in Khei.</summary>
    public MoveInfo InKhei()
    {
        if (Khei is null) return this;
        var copy = (MoveInfo)MemberwiseClone();
        copy.Cooldown = Khei.Cooldown ?? Cooldown;
        copy.SnapCooldown = Khei.SnapCooldown ?? SnapCooldown;
        copy.SnapEndsOnRelease = Khei.SnapEndsOnRelease ?? SnapEndsOnRelease;
        return copy;
    }

    public string Describe()
    {
        if (ChargeCooldowns is { Count: > 0 } byCharge) return $"{byCharge.Values.Min()}-{byCharge.Values.Max()} by charge";

        var parts = new List<string>();
        if (Cooldown is not null) parts.Add(Lasts > 0 ? $"{Lasts} on + {Cooldown}" : $"{Cooldown}");
        if (M2 is not null) parts.Add($"M2 {M2}");
        if (Snap) parts.Add($"snap {SnapCooldown?.ToString() ?? "?"}");
        if (parts.Count == 0) return "none known";
        return string.Join(", ", parts) + (Verified ? "" : " (unverified)");
    }
}
