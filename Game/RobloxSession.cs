using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace RogueToolbox;

/// <summary>
/// Follows Roblox's own log file to know which place the player is in. The log is not an official
/// interface, so when nothing can be read from it the player is allowed through.
/// </summary>
/// <param name="startedUtc">When given, the log of the Roblox started then is followed, not the newest one.</param>
public partial class RobloxSession(string logFolder, DateTime? startedUtc = null)
{
    private string? _file;
    private long _position;

    /// <summary>Null: unknown. 0: left the game. Otherwise the place id.</summary>
    public long? Place => Chosen ?? Detected;

    /// <summary>The place you ticked yourself. It overrules the log, in case the detection stops working.</summary>
    public long? Chosen { get; set; }

    /// <summary>The place as read from the log.</summary>
    public long? Detected { get; private set; }

    /// <summary>The id of the game server (job id) while in a game, otherwise null.</summary>
    public string? Server { get; private set; }

    public static RobloxSession ForThisUser(DateTime? startedUtc = null) => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs"), startedUtc);

    public bool Allows => Place is not { } place || RogueLineage.IsPlayable(place);

    public string Description => Chosen is { } chosen ? RogueLineage.Describe(chosen) + " (ticked by you)" : Place switch
    {
        null => "unknown (tracking anyway)",
        0 => "not in a game",
        { } place => RogueLineage.Describe(place),
    };

    /// <summary>Reads whatever Roblox has logged since the last call.</summary>
    public void Refresh()
    {
        try
        {
            var logs = new DirectoryInfo(logFolder).EnumerateFiles("*_Player_*.log")
                .Where(f => !f.Name.Contains("CrashHandler")).ToList();
            var newest = startedUtc is not { } started
                ? logs.MaxBy(f => f.CreationTimeUtc)
                : InstanceLogs.Pick(logs.Select(f => f.Name), started) is { } name ? logs.First(f => f.Name == name) : null;
            if (newest is null) return;
            if (newest.FullName != _file) (_file, _position, Detected, Server) = (newest.FullName, 0, null, null);
            ReadNewLines(_file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            (Detected, Server) = (null, null);
        }
    }

    private void ReadNewLines(string file)
    {
        // Roblox keeps the file open for writing.
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length <= _position) return;
        stream.Position = _position;
        var bytes = new byte[stream.Length - _position];
        stream.ReadExactly(bytes);

        // Only whole lines: a half-written one is read again next time.
        var end = Array.LastIndexOf(bytes, (byte)'\n') + 1;
        if (end == 0) return;
        _position += end;
        foreach (var line in Encoding.UTF8.GetString(bytes, 0, end).Split('\n')) Apply(line);
    }

    private void Apply(string line)
    {
        if (JoinLine().Match(line) is { Success: true } join) (Server, Detected) = (join.Groups[1].Value, long.Parse(join.Groups[2].Value));
        else if (line.Contains("leaveUGCGameInternal")) (Server, Detected) = (null, 0);
    }

    [GeneratedRegex(@"! Joining game '([^']*)' place (\d+)")]
    private static partial Regex JoinLine();
}
