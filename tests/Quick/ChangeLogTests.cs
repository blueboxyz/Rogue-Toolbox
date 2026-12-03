using RogueToolbox;
using static Support;

/// <summary>Reading the change list, and the one built into the app.</summary>
static class ChangeLogTests
{
    public static void Run()
    {
        var read = ChangeLog.Parse("# Changelog\r\n\r\n## 2.0\r\n\r\n### Fixed\r\n- A `thing` that\r\n  broke.\r\n- Another.\r\n\r\n## 1.0\r\n\r\nNothing new.\r\n");
        Check("versions are read newest first", read.Select(v => v.Version).SequenceEqual(["2.0", "1.0"]));
        Check("a change over two lines is one, without the code marks",
            read[0].Groups is [{ Heading: "Fixed", Items: ["A thing that broke.", "Another."] }]);
        Check("a line outside any part is kept", read[1].Groups is [{ Heading: "", Items: ["Nothing new."] }]);

        var built = ChangeLog.Parse(ChangesPage.BuiltIn());
        Check("the app carries its change list", built.Count > 3 && built.All(v => v.Groups.Any(g => g.Items.Count > 0)));
    }
}
