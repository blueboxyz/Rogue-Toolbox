using RogueToolbox.Server;

/// <summary>Reads the settings from the environment and runs the server until stopped.</summary>
internal static class ServerMain
{
    private static int Main()
    {
        var password = Setting("PASSWORD") ?? "";
        if (password.Length is > 0 and < 8)
        {
            Console.Error.WriteLine("ROGUETOOLBOX_PASSWORD must have at least 8 characters, or be left out for an open server.");
            return 1;
        }
        var listen = Setting("LISTEN") ?? "http://127.0.0.1:5230";
        Console.WriteLine($"Listening on {listen}, {(password.Length > 0 ? "with a password" : "open to anyone")}");
        HpServer.Build(password, listen).Run();
        return 0;
    }

    // The old names still count: a private server must not turn open because it was updated.
    private static string? Setting(string name) =>
        Environment.GetEnvironmentVariable("ROGUETOOLBOX_" + name) ?? Environment.GetEnvironmentVariable("ROGUEHELPER_" + name);
}
