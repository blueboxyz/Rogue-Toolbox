namespace RogueToolbox;

/// <summary>Part of a version's changes, such as "Fixed". No heading for lines outside any part.</summary>
public record ChangeGroup(string Heading, List<string> Items);

public record VersionNotes(string Version, List<ChangeGroup> Groups);

/// <summary>
/// Reads CHANGELOG.md: "## version", "### part", "- change", with a change's further lines indented.
/// </summary>
public static class ChangeLog
{
    public static List<VersionNotes> Parse(string text)
    {
        var versions = new List<VersionNotes>();
        var open = false;   // whether the next indented line belongs to the last change
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd().Replace("`", "");
            if (line.StartsWith("## "))
            {
                versions.Add(new VersionNotes(line[3..].Trim(), []));
                open = false;
                continue;
            }
            if (versions.Count == 0) continue;   // the file's title
            var groups = versions[^1].Groups;
            if (line.StartsWith("### "))
            {
                groups.Add(new ChangeGroup(line[4..].Trim(), []));
                open = false;
            }
            else if (line.Length == 0) open = false;
            else if (open && char.IsWhiteSpace(line[0])) groups[^1].Items[^1] += " " + line.Trim();
            else
            {
                if (groups.Count == 0) groups.Add(new ChangeGroup("", []));
                groups[^1].Items.Add(line.StartsWith("- ") ? line[2..] : line.Trim());
                open = true;
            }
        }
        return versions;
    }
}
