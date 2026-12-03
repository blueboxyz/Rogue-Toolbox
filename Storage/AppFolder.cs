using System.IO;

namespace RogueToolbox;

/// <summary>Where your settings, macros and log are kept.</summary>
public static class AppFolder
{
    private const string Name = "RogueToolbox", NameBefore = "RogueHelper";

    public static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    public static string File(string name) => Path.Combine(Roaming, Name, name);

    /// <summary>
    /// The first start under the new name copies the old folder. The old one is left as it was, and a copy that
    /// stops half way is started over next time.
    /// </summary>
    public static void BringOver(string roaming)
    {
        string folder = Path.Combine(roaming, Name), before = Path.Combine(roaming, NameBefore);
        if (Directory.Exists(folder) || !Directory.Exists(before)) return;
        var half = folder + ".copying";
        if (Directory.Exists(half)) Directory.Delete(half, recursive: true);
        Directory.CreateDirectory(half);
        foreach (var source in Directory.GetFiles(before, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(half, Path.GetRelativePath(before, source));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            System.IO.File.Copy(source, target);
        }
        Directory.Move(half, folder);
    }
}
