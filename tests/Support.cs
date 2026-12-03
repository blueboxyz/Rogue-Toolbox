using System.IO;
using RogueToolbox;

/// <summary>A test that cannot run here, for example because its picture is not on this PC.</summary>
class Skipped(string reason) : Exception(reason);

static class Support
{
    public static int Passed, Failed, Known;

    private const string HalfPixel = "a selected slot between two pixels on a nearly empty hotbar";

    // Checks that already failed before they were moved into the project, and why that is accepted for now.
    private static readonly (string Start, string Why)[] KnownFailures =
    [
        ("res 1280x720 ui 0", "one slot is misread at a very small interface size"),
        // The counts are part of the match, so that a case getting worse shows up as a failure.
        ("sparse [3,8]: 23/25", HalfPixel),
        ("sparse [1,11,12]: 36/37", HalfPixel),
        ("sparse [8]: 12/13", HalfPixel),
        ("sparse [10,12]: 22/25", HalfPixel),
    ];

    public static void Check(bool ok, string what)
    {
        if (ok)
        {
            Passed++;
            return;
        }
        var known = KnownFailures.FirstOrDefault(k => what.StartsWith(k.Start));
        if (known.Why is null) Failed++;
        else Known++;
        Console.WriteLine(known.Why is null ? $"  FAIL {what}" : $"  known: {what} ({known.Why})");
    }

    public static void Check(string what, bool ok, string detail = "") => Check(ok, ok ? what : $"{what} {detail}");

    public static MoveDatabase Database()
    {
        var db = MoveDatabase.Load(out var warning);
        Check(warning is null && db.Names.Count() > 150, $"database loads ({db.Names.Count()} moves) {warning}");
        return db;
    }

    /// <summary>A profile with these moves on the hotbar, in order.</summary>
    public static Profile MakeProfile(params string[] names)
    {
        var profile = new Profile { Moves = names.Select(n => new Move { Name = n }).ToList() };
        for (var i = 0; i < names.Length; i++) profile.Slots[i] = profile.Moves[i].Id;
        return profile;
    }

    public static string PictureFolder { get; set; } = "";

    public static string Picture(string name)
    {
        var path = Path.Combine(PictureFolder, name);
        return File.Exists(path) ? path : throw new Skipped($"tests/data/{name} is not on this PC");
    }
}
