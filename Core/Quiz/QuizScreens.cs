namespace RogueToolbox;

/// <summary>The five names as read, top to bottom.</summary>
public sealed record QuizSight(NameReading[] Rows)
{
    public const double MinScore = 0.55;

    /// <summary>All five names found, each a different one: nothing else on screen looks like that.</summary>
    public bool Complete => Rows.Length == QuizLayout.NameRows && Rows.All(r => r.Score >= MinScore) && Rows.Select(r => r.Kind).Distinct().Count() == Rows.Length;
}

/// <summary>How the dialogue box at the bottom looks: how dark each button bar is, and how much text is on them.</summary>
public readonly record struct DialogueSight(double LeftDark, double GapDark, double RightDark, int LeftText, int RightText, int CentreText)
{
    private const double Bar = 0.22, NoBar = 0.05, BarAcross = 0.07;
    private const int Words = 18;

    /// <summary>Two buttons side by side, each with text.</summary>
    public bool TwoButtons => LeftDark >= Bar && RightDark >= Bar && GapDark <= NoBar && LeftText >= Words && RightText >= Words;

    /// <summary>One button across the box: only "Bye".</summary>
    public bool OneButton => LeftDark >= Bar && RightDark >= Bar && GapDark >= BarAcross && CentreText >= Words && LeftText < Words && RightText < Words;
}

/// <summary>Recognising the quiz's screens in a picture of the game.</summary>
public static class QuizScreens
{
    /// <param name="before">The same place from before the quiz came up, so that only new text counts.</param>
    public static QuizSight ReadQuiz(QuizFrame frame, QuizFrame? before, QuizData data)
    {
        var rows = new NameReading[QuizLayout.NameRows];
        for (var row = 0; row < rows.Length; row++)
            rows[row] = QuizNames.Read(QuizNames.TextOf(frame, before, row), data.Names);
        return new QuizSight(rows);
    }

    /// <summary>
    /// The failure message over the head (":( You failed a Captcha. Please wait up to 5 minutes and try again."): several
    /// lines of new white text one under the other, where the model was.
    /// </summary>
    public static bool HasFailureText(QuizFrame frame, QuizFrame before)
    {
        var (left, top, width, height) = frame.Layout.FailureText;
        var scale = frame.Layout.Scale;
        var lineHeight = Math.Max(2, (int)Math.Round(10 * scale));
        var lines = new int[height / lineHeight + 1];
        for (var y = top; y < top + height; y++)
            for (var x = left; x < left + width; x++)
            {
                var (b, g, r) = frame.At(x, y);
                var white = Math.Min(b, Math.Min(g, r));
                if (white < 225) continue;
                var (b0, g0, r0) = before.At(x, y);
                if (white - Math.Min(b0, Math.Min(g0, r0)) >= 50) lines[(y - top) / lineHeight]++;
            }
        // The message is about ten of these bands tall, each with plenty of text; sparkles and aura are not.
        int run = 0, longest = 0;
        foreach (var n in lines)
        {
            run = n >= 25 * scale * scale ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }
        return longest >= 7;
    }

    public static DialogueSight ReadDialogue(QuizFrame frame)
    {
        var layout = frame.Layout;
        var left = Bar(frame, layout.ButtonRect(layout.LeftButton));
        var right = Bar(frame, layout.ButtonRect(layout.RightButton));
        var gapRect = layout.ButtonRect(layout.CentreButton, halfWidth: 8);
        var gap = Bar(frame, gapRect);
        var centre = Bar(frame, layout.ButtonRect(layout.CentreButton, halfWidth: 40));
        return new DialogueSight(left.Dark, gap.Dark, right.Dark, left.Text, right.Text, centre.Text);
    }

    /// <summary>
    /// How much darker a button's area is than the strips just above and below it (the bars are dark and see-through),
    /// and how many bright text pixels it has.
    /// </summary>
    private static (double Dark, int Text) Bar(QuizFrame frame, (int Left, int Top, int Width, int Height) rect)
    {
        double inside = 0, outside = 0;
        int insideCount = 0, outsideCount = 0, text = 0;
        var strip = Math.Max(2, rect.Height / 4);
        for (var y = rect.Top - 2 * strip; y < rect.Top + rect.Height + 2 * strip; y += 1)
        {
            var within = y >= rect.Top && y < rect.Top + rect.Height;
            var near = y < rect.Top - strip / 2 && y >= rect.Top - 2 * strip || y >= rect.Top + rect.Height + strip / 2 && y < rect.Top + rect.Height + 2 * strip;
            if (!within && !near) continue;
            for (var x = rect.Left; x < rect.Left + rect.Width; x += 2)
            {
                var (b, g, r) = frame.At(x, y);
                var lum = 0.114 * b + 0.587 * g + 0.299 * r;
                if (within)
                {
                    inside += lum;
                    insideCount++;
                    if (Math.Min(b, Math.Min(g, r)) >= 150) text++;
                }
                else
                {
                    outside += lum;
                    outsideCount++;
                }
            }
        }
        if (insideCount == 0 || outsideCount == 0 || outside < 1) return (0, 0);
        return (1 - inside / insideCount / (outside / outsideCount), text);
    }
}
