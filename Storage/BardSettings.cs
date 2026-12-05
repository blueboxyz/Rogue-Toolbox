namespace RogueToolbox;

/// <summary>Playing the bard song's notes.</summary>
public class BardSettings
{
    public bool Enabled { get; set; }

    /// <summary>Only plays while this is held. None: plays whenever a song is on screen.</summary>
    public MacroKey HoldKey { get; set; }

    /// <summary>Glide to the notes and vary where and when they are clicked, as a person would.</summary>
    public bool Humanise { get; set; }

    /// <summary>Added to each click: negative clicks earlier, positive later.</summary>
    public int OffsetMs { get; set; }
}
