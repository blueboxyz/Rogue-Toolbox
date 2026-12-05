namespace RogueToolbox;

/// <summary>
/// Reads the key written on the cream tab above a slot by comparing its shape with known digits.
/// Shapes and method follow the MIT licensed Rogue Lineage Assist Tool.
/// </summary>
internal static class TabReader
{
    // In hotbar order: 1 2 3 4 5 6 7 8 9 0 - =    ('#' = ink, '/' = next row)
    private static readonly string[] Digits =
    [
        ".##../###../.##../.##../.##../.##../.##../#####",
        ".####./.#.##./....##/...##./...##./..##../.###../######",
        "####./#.##./...##/..##./.###./...##/#..##/####.",
        "...##./..###./.####./.####./##.##./######/...##./...##.",
        "#####/##.../##.../####./...##/...##/#..##/####.",
        "..####/.##.../.#..../#####./###.##/##..##/.##.##/..###.",
        "######/....##/...##./...##./..##../..##../..##../..##..",
        ".####./.##.##/.##.##/.####./.####./##..##/.#..##/.####.",
        ".####./.#..#./##..##/##..##/.#####/....##/...##./.###..",
        "..###./.##.#./##..##/##..##/##..##/.#..##/.##.#./..###.",
        "####",
        "######/....../######",
    ];

    private static readonly string[][] DigitRows = Digits.Select(d => d.Split('/')).ToArray();

    /// <summary>
    /// The slot number (0-11) for each tab, given left to right; null where it can't be told.
    /// Slots never swap places, so the numbers must increase.
    /// </summary>
    public static int?[] Read(IReadOnlyList<string> glyphs)
    {
        var slots = Exact(glyphs);
        return slots.Any(s => s is null) ? Fuzzy(glyphs) ?? slots : slots;
    }

    // The same digits as the thinner "x2" tabs under a stack draw them. Only these have been seen in the game.
    private static readonly (int Value, string Shape)[] Thin =
    [
        (1, ".##./###./..#./..#./..#./..#./..#./####"),
        (2, "####./#..#./...#./...#./..##./.##../##.../#####"),
        (3, ".####/.#..#/....#/..##./....#/....#/##..#/.###."),
        (8, ".####./.#..#./.#...#./.###./.#.##./.##.##/.#..#./.####."),
    ];

    /// <summary>The digit (0-9) a stack tab's shape looks most like, or null when none does clearly.</summary>
    public static int? Digit(string glyph)
    {
        var ranked = Thin.Concat(Digits.Take(10).Select((shape, i) => (Value: (i + 1) % 10, shape)))
            .GroupBy(t => t.Item1)
            .Select(same => (Value: same.Key, Distance: same.Min(t => Roughly(glyph, t.Item2))))
            .OrderBy(r => r.Distance).ToArray();
        return ranked[0].Distance <= 10 && ranked[1].Distance > ranked[0].Distance ? ranked[0].Value : null;
    }

    private static int?[] Exact(IReadOnlyList<string> glyphs)
    {
        var slots = new int?[glyphs.Count];
        for (var i = 0; i < glyphs.Count; i++)
        {
            var rows = glyphs[i].Split('/');
            var ranked = DigitRows.Select((digit, slot) => (Distance: Difference(rows, digit), slot)).OrderBy(r => r.Distance).ToArray();
            if (ranked[0].Distance <= 2 && ranked[1].Distance > ranked[0].Distance) slots[i] = ranked[0].slot;
        }

        var known = slots.OfType<int>().ToList();
        if (!known.SequenceEqual(known.Distinct().Order())) return new int?[glyphs.Count];   // out of order: trust nothing

        // Unread tabs between two read ones are certain when exactly that many numbers are free.
        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i] is not null) continue;
            var end = i;
            while (end < slots.Length && slots[end] is null) end++;
            var low = i > 0 ? slots[i - 1]!.Value + 1 : 0;
            var high = end < slots.Length ? slots[end]!.Value : Digits.Length;
            if (high - low == end - i)
                for (var t = i; t < end; t++) slots[t] = low + t - i;
            i = end;
        }
        return slots;
    }

    /// <summary>For blurred or tinted digits: the increasing numbering with the smallest total mismatch.</summary>
    private static int?[]? Fuzzy(IReadOnlyList<string> glyphs)
    {
        const int Worst = 12, Impossible = 1_000_000;
        int n = glyphs.Count, m = Digits.Length;
        if (n == 0 || n > m) return null;

        var cost = glyphs.Select(g => Digits.Select(d => Roughly(g, d)).ToArray()).ToArray();
        var best = new int[n + 1, m + 1];
        for (var i = 1; i <= n; i++)
        {
            best[i, 0] = Impossible;
            for (var j = 1; j <= m; j++)
                best[i, j] = Math.Min(best[i, j - 1], best[i - 1, j - 1] + cost[i - 1][j - 1]);
        }
        if (best[n, m] >= Impossible) return null;

        var slots = new int?[n];
        for (int i = n, j = m; i > 0; i--, j--)
        {
            while (best[i, j] == best[i, j - 1]) j--;
            if (cost[i - 1][j - 1] > Worst) return null;
            slots[i - 1] = j - 1;
        }
        return slots;
    }

    private static int Difference(string[] a, string[] b)
    {
        if (a.Length != b.Length || a[0].Length != b[0].Length) return 99;
        var different = 0;
        for (var row = 0; row < a.Length; row++)
        for (var column = 0; column < a[row].Length; column++)
            if (a[row][column] != b[row][column]) different++;
        return different;
    }

    /// <summary>Compares two shapes of any size by squeezing both onto an 8 by 6 grid.</summary>
    private static int Roughly(string a, string b)
    {
        string[] rowsA = a.Split('/'), rowsB = b.Split('/');
        // "-" and "=" are wide and low. Squeezing would otherwise make a solid blob look just like "-".
        static bool Flat(string[] rows) => rows.Length * 3 <= rows[0].Length * 2;
        if (Flat(rowsA) != Flat(rowsB)) return 99;
        var different = 0;
        for (var i = 0; i < 8; i++)
        for (var j = 0; j < 6; j++)
        {
            var x = rowsA[Math.Min(rowsA.Length - 1, i * rowsA.Length / 8)];
            var y = rowsB[Math.Min(rowsB.Length - 1, i * rowsB.Length / 8)];
            if ((x[Math.Min(x.Length - 1, j * x.Length / 6)] == '#') != (y[Math.Min(y.Length - 1, j * y.Length / 6)] == '#')) different++;
        }
        return different;
    }
}
