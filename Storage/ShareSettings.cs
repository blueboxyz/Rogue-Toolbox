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

    /// <summary>How often each Roblox sends its health and hears the others', a second.</summary>
    public double UpdatesPerSecond { get; set; } = DefaultUpdates;

    public const double DefaultUpdates = 2.5, FewestUpdates = 1;

    /// <summary>What the server takes from one internet connection, a second (HpServer.RequestsPerTenSeconds / 10).</summary>
    public const double ServerTakes = 25;

    /// <summary>The most a second: still leaves room for one and a half Roblox windows on one connection.</summary>
    public const double MostUpdates = 16;

    /// <summary>How many Roblox windows on one internet connection can share at this pace.</summary>
    public static int WindowsAt(double updatesPerSecond) => (int)(ServerTakes / updatesPerSecond);

    public void Clamp() => UpdatesPerSecond = double.IsFinite(UpdatesPerSecond)
        ? Math.Clamp(UpdatesPerSecond, FewestUpdates, MostUpdates)
        : DefaultUpdates;
}
