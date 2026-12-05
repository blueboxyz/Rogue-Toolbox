using System.IO;
using System.Windows.Media.Imaging;
using RogueToolbox;
using static Support;

/// <summary>Bard notes in frames of a real song (1920x1072 window).</summary>
static class BardPictureTests
{
    public static void Run()
    {
        Expect("bard-two-apart.png", [(484, 457), (1071, 511)], ring: 75);
        Expect("bard-three.png", [(578, 321), (771, 372), (732, 545)], ring: null);
        // Two notes over each other: the one underneath is always found, the other only in some frames.
        Expect("bard-two.png", [(559, 489)], ring: null, more: true);
    }

    private static void Expect(string name, (int X, int Y)[] places, double? ring, bool more = false)
    {
        using var picture = RogueToolbox.Picture.From(new PngBitmapDecoder(new Uri(Path.GetFullPath(Support.Picture(name))),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0]);
        var notes = BardNoteFinder.Find(picture);
        var ok = (more ? notes.Count >= places.Length : notes.Count == places.Length)
                 && places.All(p => notes.Any(n => Math.Abs(n.X - p.X) < 4 && Math.Abs(n.Y - p.Y) < 4 && n.Approach is not null))
                 && (ring is not { } r || notes.Any(n => n.Approach is { } a && Math.Abs(a - r) < 4));
        Check(ok, $"bard: notes in {name} ({string.Join(", ", notes)})");
    }
}
