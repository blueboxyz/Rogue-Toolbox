namespace RogueToolbox;

/// <summary>Health sharing, kept with the other settings on this PC.</summary>
public class ShareSettings
{
    /// <summary>The public server, so that friends only need a name and a room code. Its address is no secret.</summary>
    public const string PublicServer = "https://server.bluelabs.store";

    public bool Enabled { get; set; }
    public string Server { get; set; } = PublicServer;
    public string Password { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}
