namespace RogueToolbox;

/// <summary>The places to click when looking for the NPC: round the character in widening rings, each ring a little turned.</summary>
public static class QuizSearch
{
    private const double Spacing = 30, Rings = 8, CentreY = 575, GoldenAngle = 2.399963;   // at 1080 high

    /// <summary>From the middle outwards. Every place is at least about one spacing from every other, so none is clicked twice.</summary>
    public static List<(int X, int Y)> Spiral(QuizLayout layout)
    {
        var (cx, cy) = (layout.FromMiddleX(960), layout.FromMiddleY(CentreY));
        var places = new List<(int, int)> { ((int)Math.Round(cx), (int)Math.Round(cy)) };
        for (var ring = 1; ring <= Rings; ring++)
        {
            var radius = Spacing * ring * layout.Scale;
            var count = (int)Math.Round(2 * Math.PI * ring);   // keeps the gap along a ring near one spacing
            for (var i = 0; i < count; i++)
            {
                var angle = ring * GoldenAngle + 2 * Math.PI * i / count;
                places.Add(((int)Math.Round(cx + radius * Math.Cos(angle)), (int)Math.Round(cy + radius * Math.Sin(angle))));
            }
        }
        return places;
    }
}
