namespace RogueToolbox;

/// <summary>What one of the five names on screen was read as.</summary>
/// <param name="Score">How well the name's picture matches its best template, 0 to 1.</param>
/// <param name="Margin">How far that is ahead of the next best template.</param>
public readonly record struct NameReading(CreatureKind Kind, double Score, double Margin);

/// <summary>
/// Reads the names in the quiz. They are white text in the game's own font, always the same five words, so each
/// row is matched against a picture of each word. Text is told from the scene by being nearly white and by being
/// new: it was not there in the picture from before the quiz.
/// </summary>
public static class QuizNames
{
    public const int Width = 120, Height = 19;

    private const int WhiteFrom = 195, NewBy = 40, Shift = 2;

    /// <summary>The text pixels of one name's row at a fixed size, 1 where there is text.</summary>
    public static float[] TextOf(QuizFrame frame, QuizFrame? before, int row)
    {
        var layout = frame.Layout;
        var (left, top, width, height) = layout.NameBand(row);
        var mask = new float[Width * Height];
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                int sx = (int)Math.Round(left + x * (double)width / Width), sy = (int)Math.Round(top + y * (double)height / Height);
                var (b, g, r) = frame.At(sx, sy);
                var white = Math.Min(b, Math.Min(g, r));
                if (white < WhiteFrom) continue;
                if (before is not null)
                {
                    var (b0, g0, r0) = before.At(sx, sy);
                    if (white - Math.Min(b0, Math.Min(g0, r0)) < NewBy) continue;
                }
                mask[y * Width + x] = 1;
            }
        return mask;
    }

    /// <summary>The picture of a word to match against: how often each pixel is text.</summary>
    public static float[] Average(IEnumerable<float[]> texts)
    {
        var sum = new float[Width * Height];
        var n = 0;
        foreach (var text in texts)
        {
            for (var i = 0; i < sum.Length; i++) sum[i] += text[i];
            n++;
        }
        for (var i = 0; i < sum.Length; i++) sum[i] /= Math.Max(1, n);
        return sum;
    }

    public static NameReading Read(float[] text, IReadOnlyDictionary<CreatureKind, float[]> templates)
    {
        var scores = new List<(CreatureKind Kind, double Score)>();
        foreach (var (kind, template) in templates)
            scores.Add((kind, Similarity(text, template)));
        scores.Sort((a, b) => b.Score.CompareTo(a.Score));
        return new NameReading(scores[0].Kind, scores[0].Score, scores[0].Score - (scores.Count > 1 ? scores[1].Score : 0));
    }

    /// <summary>How alike two pictures are, allowing for being a pixel or two out: 1 is the same.</summary>
    private static double Similarity(float[] text, float[] template)
    {
        double textNorm = 0, templateNorm = 0;
        foreach (var v in text) textNorm += v * v;
        foreach (var v in template) templateNorm += v * v;
        if (textNorm < 1 || templateNorm < 1) return 0;
        var best = 0.0;
        for (var dy = -Shift; dy <= Shift; dy++)
            for (var dx = -Shift; dx <= Shift; dx++)
            {
                double dot = 0;
                for (var y = Math.Max(0, -dy); y < Math.Min(Height, Height - dy); y++)
                    for (var x = Math.Max(0, -dx); x < Math.Min(Width, Width - dx); x++)
                        dot += text[y * Width + x] * template[(y + dy) * Width + x + dx];
                best = Math.Max(best, dot);
            }
        return best / Math.Sqrt(textNorm * templateNorm);
    }
}
