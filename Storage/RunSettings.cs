namespace RogueToolbox;

/// <summary>The running helpers. Off until you turn them on.</summary>
public class RunSettings
{
    /// <summary>Double tap A, S or D to run that way.</summary>
    public bool Directions { get; set; }

    /// <summary>Which double taps count, while <see cref="Directions"/> is on.</summary>
    public bool TapA { get; set; } = true;
    public bool TapS { get; set; } = true;
    public bool TapD { get; set; } = true;

    /// <summary>Pressing F while running blocks without stopping the run.</summary>
    public bool BlockRun { get; set; }

    /// <summary>Casting a spell while running doesn't stop the run.</summary>
    public bool CastRun { get; set; }

    /// <summary>Attacking (M1) while running doesn't stop the run: movestacking.</summary>
    public bool MoveStack { get; set; }

    /// <summary>Tap G again and again between your M1s, this often.</summary>
    public bool ChargeSpam { get; set; }
    public int ChargeEveryMs { get; set; } = 100;

    /// <summary>Block and cast runs happen whenever W is held, even when only walking.</summary>
    public bool WhenWalking { get; set; }

    /// <summary>Switch the helpers off while climbing, noticed from Space and the mana draining.</summary>
    public bool PauseClimbing { get; set; } = true;

    /// <summary>Two presses of A, S or D this close together start a run.</summary>
    public int DoubleTapMs { get; set; } = RunAssist.SideTapMs;
}
