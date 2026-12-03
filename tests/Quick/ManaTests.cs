using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RogueToolbox;
using static Support;

/// <summary>Finding the mana bar and marking casting ranges on it.</summary>
static class ManaTests
{
    public static void Run()
    {
    var db = Database();
    // Mana bar: a made-up frame where the original puts it, over a busy-ish background
    BitmapSource ManaShot(Color rail, bool draw = true)
    {
        var v = new DrawingVisual();
        using (var c = v.RenderOpen())
        {
            c.DrawRectangle(Brushes.DarkOliveGreen, null, new Rect(0, 0, 768, 1080));
            c.DrawRectangle(new SolidColorBrush(rail), null, new Rect(300, 100, 2, 40));   // a short bit of the same colour
            if (draw)
            {
                c.DrawRectangle(new SolidColorBrush(Color.FromRgb(82, 64, 73)), null, new Rect(21, 553, 30, 340));
                c.DrawRectangle(new SolidColorBrush(rail), null, new Rect(19, 553, 2, 340));
                c.DrawRectangle(new SolidColorBrush(rail), null, new Rect(51, 553, 2, 340));
            }
        }
        var r = new RenderTargetBitmap(768, 1080, 96, 96, PixelFormats.Pbgra32);
        r.Render(v); r.Freeze(); return r;
    }
    var orange = ManaBarFinder.Find(ManaShot(Color.FromRgb(230, 171, 113)), 1080);
    Check(orange?.Inside == new Int32Rect(21, 553, 30, 340), $"mana bar found: {orange?.Inside}");
    Check(ManaBarFinder.Find(ManaShot(Color.FromRgb(255, 255, 201)), 1080) is not null, "bright interface mana bar found");
    Check(ManaBarFinder.Find(ManaShot(Color.FromRgb(230, 171, 113), draw: false), 1080) is null, "no mana bar, none reported");
    Check(orange!.YAt(100) is >= 556 and <= 559 && orange.YAt(0) is >= 890 and <= 893 && Math.Abs(orange.YAt(50) - 724) <= 2,
        $"percent positions: 100% {orange.YAt(100)}, 50% {orange.YAt(50)}, 0% {orange.YAt(0)}");
    var ignis = ManaMarks.Build(orange, db.Find("Ignis")).Where(x => x.Style == BoxStyle.Mana).ToList();
    Check(ignis.Count == 2 && ignis.All(x => x.Rect.Width == 30) && ignis.Any(x => x.Rect.Y == orange.YAt(95) && x.Label == "CAST")
          && ignis.Any(x => x.Rect.Y == orange.YAt(60) && x.Label == "SNAP"), "Ignis: both ranges full width and named");
    var geli = ManaMarks.Build(orange, db.Find("Gelidus")).Where(x => x.Style == BoxStyle.Mana).ToList();
    Check(geli.Count(x => x.Rect.Width == 15) == 2 && geli.Count(x => x.Rect.Width == 30) == 1, "Gelidus: split only where they overlap");
    Check(ManaMarks.Build(orange, db.Find("Fulmineus")) is [{ Style: BoxStyle.ManaFrame }, { Rect.Width: 30 }], "one range: frame and one band");
    Check(ManaMarks.Build(orange, db.Find("Sword")).Count == 0 && ManaMarks.Build(orange, null).Count == 0, "not a spell: nothing drawn");
    var spellsWithRange = db.Names.Count(n => db.Find(n)!.CastMana is not null);
    Check(spellsWithRange == 30, $"{spellsWithRange} spells have casting ranges");
    }
}
