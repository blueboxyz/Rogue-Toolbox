namespace RogueToolbox;

/// <summary>
/// Cuts the creature's model out of a quiz picture by comparing it with a picture of the same place from before the
/// quiz came up. The game darkens a soft area round the model, which hides the model's edge from a plain
/// difference. Behind the model the quiz picture is the old one times a smooth factor; on the model it is not. So
/// the cut-out is where that factor stops being smooth: an outline, which is then filled in.
/// </summary>
public static class CreatureCutter
{
    private const int W = CreatureCut.Width, H = CreatureCut.Height;
    private const double Roughness = 0.09;   // how uneven the factor must be, as a share of its size

    /// <param name="before">The same place before the quiz: same camera, no names yet.</param>
    public static CreatureCut Cut(QuizFrame quiz, QuizFrame before)
    {
        var (q, b) = (Region(quiz), Region(before));
        var cut = new CreatureCut();
        var changed = Changed(q, b);
        Fill(Pieces(changed), cut.Mask);
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
            {
                var at = (y * W + x) * 4;
                cut.Gray[y, x] = 0.114f * q[at] + 0.587f * q[at + 1] + 0.299f * q[at + 2];
            }
        return cut;
    }

    /// <summary>The area round the head at a fixed size, whatever the window's, so the rest does not care.</summary>
    private static byte[] Region(QuizFrame frame)
    {
        var layout = frame.Layout;
        var (left, top) = layout.ModelOrigin;
        var bytes = new byte[W * H * 4];
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
            {
                var (b, g, r) = frame.At((int)Math.Round(left + x * layout.Scale), (int)Math.Round(top + y * layout.Scale));
                var at = (y * W + x) * 4;
                (bytes[at], bytes[at + 1], bytes[at + 2]) = ((byte)b, (byte)g, (byte)r);
            }
        return bytes;
    }

    private static bool[,] Changed(byte[] quiz, byte[] before)
    {
        var ratio = new double[H, W];
        var moved = new bool[H, W];
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
            {
                var at = (y * W + x) * 4;
                int p = quiz[at] + quiz[at + 1] + quiz[at + 2], q = before[at] + before[at + 1] + before[at + 2];
                ratio[y, x] = (p + 30.0) / (q + 30.0);
                moved[y, x] = Math.Max(Math.Abs(quiz[at] - before[at]),
                    Math.Max(Math.Abs(quiz[at + 1] - before[at + 1]), Math.Abs(quiz[at + 2] - before[at + 2]))) > 10;
            }
        var changed = new bool[H, W];
        const int R = 2, N = (2 * R + 1) * (2 * R + 1);
        for (var y = R; y < H - R; y++)
            for (var x = R; x < W - R; x++)
            {
                if (!moved[y, x]) continue;
                double sum = 0, sum2 = 0;
                for (var dy = -R; dy <= R; dy++)
                    for (var dx = -R; dx <= R; dx++) { var v = ratio[y + dy, x + dx]; sum += v; sum2 += v * v; }
                var mean = sum / N;
                changed[y, x] = Math.Sqrt(Math.Max(0, sum2 / N - mean * mean)) / Math.Max(0.2, mean) > Roughness;
            }
        return changed;
    }

    /// <summary>Lone specks (sparkles, noise) go; the rest is joined into pieces and only the big pieces stay.</summary>
    private static bool[,] Pieces(bool[,] changed)
    {
        var kept = new bool[H, W];
        for (var y = 1; y < H - 1; y++)
            for (var x = 1; x < W - 1; x++)
                if (changed[y, x] && Neighbours(changed, y, x) >= 2) kept[y, x] = true;
        var label = new int[H, W];
        var sizes = new List<int> { 0 };
        var stack = new Stack<(int, int)>();
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
            {
                if (!kept[y, x] || label[y, x] != 0) continue;
                var id = sizes.Count;
                stack.Push((y, x));
                label[y, x] = id;
                var size = 0;
                while (stack.Count > 0)
                {
                    var (cy, cx) = stack.Pop();
                    size++;
                    for (var dy = -2; dy <= 2; dy++)
                        for (var dx = -2; dx <= 2; dx++)
                        {
                            int ny = cy + dy, nx = cx + dx;
                            if (ny >= 0 && ny < H && nx >= 0 && nx < W && kept[ny, nx] && label[ny, nx] == 0)
                            {
                                label[ny, nx] = id;
                                stack.Push((ny, nx));
                            }
                        }
                }
                sizes.Add(size);
            }
        var biggest = sizes.Max();
        var pieces = new bool[H, W];
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
                pieces[y, x] = label[y, x] > 0 && sizes[label[y, x]] >= Math.Max(60, biggest * 0.15);
        return pieces;
    }

    /// <summary>Closes small gaps in an outline and fills what it encloses, so the model is a solid shape.</summary>
    private static void Fill(bool[,] outline, bool[,] into)
    {
        const int Grow = 4;
        var thick = new bool[H, W];
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
                if (outline[y, x])
                    for (var dy = -Grow; dy <= Grow; dy++)
                        for (var dx = -Grow; dx <= Grow; dx++)
                        {
                            int ny = y + dy, nx = x + dx;
                            if (ny >= 0 && ny < H && nx >= 0 && nx < W) thick[ny, nx] = true;
                        }
        // What can be reached from the edge of the picture without crossing the outline is outside.
        var outside = new bool[H, W];
        var stack = new Stack<(int, int)>();
        void Push(int y, int x)
        {
            if (y < 0 || y >= H || x < 0 || x >= W || outside[y, x] || thick[y, x]) return;
            outside[y, x] = true;
            stack.Push((y, x));
        }
        for (var x = 0; x < W; x++) { Push(0, x); Push(H - 1, x); }
        for (var y = 0; y < H; y++) { Push(y, 0); Push(y, W - 1); }
        while (stack.Count > 0)
        {
            var (y, x) = stack.Pop();
            Push(y + 1, x); Push(y - 1, x); Push(y, x + 1); Push(y, x - 1);
        }
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
                into[y, x] = !outside[y, x];
    }

    private static int Neighbours(bool[,] m, int y, int x)
    {
        var n = 0;
        for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
                if ((dy != 0 || dx != 0) && m[y + dy, x + dx]) n++;
        return n;
    }
}
