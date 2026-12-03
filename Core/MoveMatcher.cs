namespace RogueToolbox;

/// <summary>Finds the move that OCR text most likely means.</summary>
public static class MoveMatcher
{
    /// <summary>The profile's own moves, plus every database move the profile doesn't have yet.</summary>
    public static List<Move> Candidates(Profile profile, MoveDatabase database)
    {
        var known = profile.Moves.Select(m => Normalize(m.Name)).ToHashSet();
        return [.. profile.Moves, .. database.Names.Where(n => !known.Contains(Normalize(n))).Select(n => new Move { Name = n })];
    }

    public static Move? Match(string text, IEnumerable<Move> moves)
    {
        var read = Normalize(text);
        if (read.Length == 0) return null;

        Move? best = null;
        int bestDistance = int.MaxValue, runnerUp = int.MaxValue;
        foreach (var move in moves)
        {
            var name = Normalize(move.Name);
            if (name.Length == 0) continue;
            var distance = Distance(read, name);
            // Short names must be exact; longer ones may be off by about one letter in five.
            var allowed = name.Length < 4 ? 0 : Math.Max(1, (name.Length + 1) / 5);
            if (distance > allowed) continue;

            if (distance < bestDistance) (best, runnerUp, bestDistance) = (move, bestDistance, distance);
            else if (distance < runnerUp) runnerUp = distance;
        }
        // Two equally good candidates: better to say "unknown" than to guess.
        return bestDistance < runnerUp ? best : null;
    }

    // OCR adds and drops spaces freely, so only letters and digits count.
    public static string Normalize(string text) =>
        new(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>Levenshtein distance: the number of single-letter edits between two strings.</summary>
    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(above + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }
        return row[b.Length];
    }
}
