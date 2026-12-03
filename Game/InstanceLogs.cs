using System.Globalization;
using System.Text.RegularExpressions;

namespace RogueToolbox;

/// <summary>
/// Which log belongs to which running Roblox. Each one writes its own, named after the moment it started.
/// </summary>
public static partial class InstanceLogs
{
    /// <summary>The log names its time within a few seconds of the process starting.</summary>
    private static readonly TimeSpan Slack = TimeSpan.FromSeconds(30);

    /// <returns>The name that fits the start time best, or null when none is close.</returns>
    public static string? Pick(IEnumerable<string> names, DateTime startedUtc) => names
        .Where(n => !n.Contains("CrashHandler"))
        .Select(n => (Name: n, Match: Stamp().Match(n)))
        .Where(n => n.Match.Success)
        .Select(n => (n.Name, Off: (DateTime.ParseExact(n.Match.Groups[1].Value, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture) - startedUtc).Duration()))
        .Where(n => n.Off <= Slack)
        .OrderBy(n => n.Off)
        .Select(n => n.Name)
        .FirstOrDefault();

    [GeneratedRegex(@"_(\d{8}T\d{6})Z_Player_")]
    private static partial Regex Stamp();
}
