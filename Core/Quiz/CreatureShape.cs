namespace RogueToolbox;

/// <summary>
/// A cut-out as numbers to compare: its outline as a small picture of how full each cell is (turned to a square, so
/// the size does not matter), how wide against tall, how full its box is, and which way the edges run inside it
/// (stacked blocks, limbs, an eye). The mirror image is made too: the models face either way.
/// </summary>
public static class CreatureShape
{
    private const int W = CreatureCut.Width, H = CreatureCut.Height;
    private const int Grid = 20, HogCells = 4, HogBins = 6, HogLength = HogCells * HogCells * HogBins;
    private const float HogWeight = 16f;

    public const int Length = Grid * Grid + 2 + HogLength;

    public static (float[] Feature, float[] Mirrored) Describe(CreatureCut cut)
    {
        var (mask, gray) = (cut.Mask, cut.Gray);
        int top = H, bottom = -1, left = W, right = -1, count = 0;
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
                if (mask[y, x])
                {
                    count++;
                    top = Math.Min(top, y); bottom = Math.Max(bottom, y); left = Math.Min(left, x); right = Math.Max(right, x);
                }
        var feature = new float[Length];
        if (bottom < 0) return (feature, (float[])feature.Clone());
        int w = right - left + 1, h = bottom - top + 1, side = Math.Max(w, h);
        double offsetX = (side - w) / 2.0, offsetY = (side - h) / 2.0;
        var cells = new float[Grid, Grid];
        var counts = new float[Grid, Grid];
        for (var y = top; y <= bottom; y++)
            for (var x = left; x <= right; x++)
            {
                int gx = Math.Min(Grid - 1, (int)((x - left + offsetX) * Grid / side)), gy = Math.Min(Grid - 1, (int)((y - top + offsetY) * Grid / side));
                counts[gy, gx]++;
                if (mask[y, x]) cells[gy, gx]++;
            }
        var mirrored = new float[Length];
        Edges(mask, gray, left, top, side, offsetX, offsetY, feature, Grid * Grid + 2, mirror: false);
        Edges(mask, gray, left, top, side, offsetX, offsetY, mirrored, Grid * Grid + 2, mirror: true);
        for (var gy = 0; gy < Grid; gy++)
            for (var gx = 0; gx < Grid; gx++)
            {
                var v = counts[gy, gx] > 0 ? cells[gy, gx] / counts[gy, gx] : 0;
                feature[gy * Grid + gx] = v;
                mirrored[gy * Grid + Grid - 1 - gx] = v;
            }
        // Overall shape, weighted up so that it counts beside the many cells.
        var aspect = (float)Math.Log((double)w / h) * 3;
        feature[Grid * Grid] = mirrored[Grid * Grid] = aspect;
        var fill = (float)count / (w * h) * 6;
        feature[Grid * Grid + 1] = mirrored[Grid * Grid + 1] = fill;
        return (feature, mirrored);
    }

    public static double Distance(float[] a, float[] b)
    {
        double sum = 0;
        for (var i = 0; i < a.Length; i++)
        {
            var d = a[i] - b[i];
            sum += d * d;
        }
        return Math.Sqrt(sum);
    }

    private static void Edges(bool[,] mask, float[,] gray, int left, int top, int side, double offsetX, double offsetY, float[] into, int start, bool mirror)
    {
        for (var y = top + 3; y < top + side && y < H - 3; y++)
            for (var x = left + 3; x < left + side && x < W - 3; x++)
            {
                if (!mask[y, x] || !mask[y - 3, x] || !mask[y + 3, x] || !mask[y, x - 3] || !mask[y, x + 3]) continue;   // inside only
                float gx = gray[y, x + 1] - gray[y, x - 1], gy = gray[y + 1, x] - gray[y - 1, x];
                var magnitude = MathF.Sqrt(gx * gx + gy * gy);
                if (magnitude < 3) continue;
                if (mirror) gx = -gx;
                var angle = MathF.Atan2(gy, gx);
                if (angle < 0) angle += MathF.PI;
                var bin = Math.Min(HogBins - 1, (int)(angle / MathF.PI * HogBins));
                int cx = Math.Min(HogCells - 1, (int)((x - left + offsetX) * HogCells / side)), cy = Math.Min(HogCells - 1, (int)((y - top + offsetY) * HogCells / side));
                if (mirror) cx = HogCells - 1 - cx;
                into[start + (cy * HogCells + cx) * HogBins + bin] += magnitude;
            }
        double total = 0;
        for (var i = 0; i < HogLength; i++) total += into[start + i] * into[start + i];
        var norm = (float)Math.Sqrt(total);
        if (norm > 0) for (var i = 0; i < HogLength; i++) into[start + i] = into[start + i] / norm * HogWeight;
    }
}
