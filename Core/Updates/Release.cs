using System.Text.Json;

namespace RogueToolbox;

/// <summary>A published version of the app: where its exe is and what its contents must hash to.</summary>
public record Release(Version Version, string Url, string Sha256)
{
    public const string FileName = "RogueToolbox.exe";

    /// <summary>Only this repository's own releases are installed.</summary>
    public const string Downloads = "https://github.com/blueboxyz/Rogue-Toolbox/releases/download/";

    /// <summary>
    /// Reads GitHub's answer about the latest release. Null when it is not something to install: no exe, no
    /// checksum, a download that isn't from this repository's releases, or a version that isn't a number.
    /// </summary>
    public static Release? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (Number(root.GetProperty("tag_name").GetString()) is not { } version) return null;
            foreach (var asset in root.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != FileName) continue;
                var url = asset.GetProperty("browser_download_url").GetString() ?? "";
                var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
                if (!url.StartsWith(Downloads, StringComparison.Ordinal) || !digest.StartsWith("sha256:")) return null;
                return new Release(version, url, digest["sha256:".Length..]);
            }
            return null;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>"v1.2.0" or "1.2" as a version with three parts.</summary>
    public static Version? Number(string? tag) =>
        Version.TryParse(tag?.TrimStart('v', 'V'), out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null;
}
