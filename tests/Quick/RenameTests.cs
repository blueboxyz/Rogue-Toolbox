using System.IO;
using RogueToolbox;
using static Support;

/// <summary>Settings from before the rename are brought over, on made-up folders.</summary>
static class RenameTests
{
    public static void Run()
    {
        var roaming = Directory.CreateTempSubdirectory("RogueToolbox-rename-").FullName;
        try
        {
            string Old(string name) => Path.Combine(roaming, "RogueHelper", name);
            string New(string name) => Path.Combine(roaming, "RogueToolbox", name);

            AppFolder.BringOver(roaming);
            Check("nothing to bring over: no folder is made", !Directory.Exists(New("")));

            Directory.CreateDirectory(Old("macro-backups"));
            File.WriteAllText(Old("macros.json"), "mine");
            File.WriteAllText(Old(Path.Combine("macro-backups", "one.json")), "earlier");
            Directory.CreateDirectory(Path.Combine(roaming, "RogueToolbox.copying"));
            AppFolder.BringOver(roaming);
            Check("settings and backups are copied",
                File.ReadAllText(New("macros.json")) == "mine" && File.Exists(New(Path.Combine("macro-backups", "one.json"))));
            Check("the old folder is left alone", File.ReadAllText(Old("macros.json")) == "mine");

            File.WriteAllText(New("macros.json"), "newer");
            AppFolder.BringOver(roaming);
            Check("it happens once", File.ReadAllText(New("macros.json")) == "newer");
        }
        finally
        {
            Directory.Delete(roaming, recursive: true);
        }
    }
}
