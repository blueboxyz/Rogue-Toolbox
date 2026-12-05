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
    private long _listedAt = long.MinValue;   // Environment.TickCount64
    private Task<string?>? _listing;

    /// <summary>
    /// How often the log folder, which keeps hundreds of files, is listed to look for a newer log. The log of an
    /// instance (<c>startedUtc</c> given) never changes once found, so its folder is not listed again.
    /// </summary>
    public TimeSpan ListEvery { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// List the folder on another thread and take the answer at a later call: listing hundreds of files holds the
    /// caller for some 20ms. The very first listing is still done at once.
    /// </summary>
    public bool ListInBackground { get; init; }

    /// <summary>How many times the folder was listed.</summary>
    public int Listings { get; private set; }

    /// <summary>Null: unknown. 0: left the game. Otherwise the place id.</summary>
    public long? Place => Chosen ?? Detected;

    /// <summary>The place you ticked yourself. It overrules the log, in case the detection stops working.</summary>
    public long? Chosen { get; set; }

    /// <summary>The place as read from the log.</summary>
    public long? Detected { get; private set; }

    /// <summary>The id of the game server (job id) while in a game, otherwise null.</summary>
    public string? Server { get; private set; }

    /// <summary>The account's username, from the join ticket in the log. Nothing else of the ticket is kept.</summary>
    public string? UserName { get; private set; }

    public static RobloxSession ForThisUser(DateTime? startedUtc = null, bool listInBackground = false) => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs"), startedUtc)
    {
        ListInBackground = listInBackground,
    };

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
            if (_listing is { IsCompleted: true } listed)
            {
                _listing = null;
                Follow(listed.GetAwaiter().GetResult());
            }
            if (_listing is null && ShouldList())
            {
                Listings++;
                if (ListInBackground && Listings > 1) _listing = Task.Run(Newest);
                else Follow(Newest());
            }
            if (_file is not null) ReadNewLines(_file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            (_file, Detected, Server, UserName) = (null, null, null, null);   // looked for again next time
        }
    }

    private bool ShouldList()
    {
        if (_file is not null && startedUtc is not null) return false;
        var now = Environment.TickCount64;
        if (_listedAt != long.MinValue && now - _listedAt < ListEvery.TotalMilliseconds) return false;
        _listedAt = now;
        return true;
    }

    /// <summary>The log to follow, from what is in the folder now. Safe on any thread.</summary>
    private string? Newest()
    {
        var logs = new DirectoryInfo(logFolder).EnumerateFiles("*_Player_*.log")
            .Where(f => !f.Name.Contains("CrashHandler")).ToList();
        var newest = startedUtc is not { } started
            ? logs.MaxBy(f => f.CreationTimeUtc)
            : InstanceLogs.Pick(logs.Select(f => f.Name), started) is { } name ? logs.First(f => f.Name == name) : null;
        return newest?.FullName;
    }

    private void Follow(string? newest)
    {
        if (newest is not null && newest != _file) (_file, _position, Detected, Server, UserName) = (newest, 0, null, null, null);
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
        if (line.Contains("UserName") && TicketName().Match(line) is { Success: true } named) UserName = named.Groups[1].Value;
        // A place number too long to be one is a broken line, not a reason to stop reading.
        if (JoinLine().Match(line) is { Success: true } join && long.TryParse(join.Groups[2].Value, out var place))
            (Server, Detected) = (join.Groups[1].Value, place);
        else if (line.Contains("leaveUGCGameInternal")) (Server, Detected) = (null, 0);
    }

    // In the log the ticket is partly percent-encoded: "UserName"%3a"Name".
    [GeneratedRegex(@"(?:""|%22)UserName(?:""|%22)(?::|%3a)(?:""|%22)([A-Za-z0-9_]{3,20})(?:""|%22)", RegexOptions.IgnoreCase)]
    private static partial Regex TicketName();

    [GeneratedRegex(@"! Joining game '([^']*)' place (\d+)")]
    private static partial Regex JoinLine();
}
