namespace RogueToolbox;

/// <summary>Finds the bard song's notes in a picture of the game. Works at any window size: nothing is fixed in pixels.</summary>
public static class BardNoteFinder
{
    private const int Directions = 24;
    private const int DarkMost = 75;   // none of the three colours of the rim is brighter
    private static readonly (double Cos, double Sin)[] Rays =
        [.. Enumerable.Range(0, Directions).Select(i => (Math.Cos(i * 2 * Math.PI / Directions), Math.Sin(i * 2 * Math.PI / Directions)))];

    /// <summary>At most this many starting points are tried in one picture, so a bright scene can't make a look slow.</summary>
    private const int MostTries = 1500;

    public static List<BardNote> Find(Picture picture)
    {
        var found = new List<BardNote>();
        var step = Math.Max(4, picture.Height / 160);
        var tries = 0;
        for (var y = step; y < picture.Height - step; y += step)
            for (var x = step; x < picture.Width - step; x += step)
            {
                // Asked for tens of thousands of points a look, 60 times a second: nothing here makes new memory.
                if (!Light(picture, x, y) || NearAny(found, x, y) || !RimBothSides(picture, x, y)) continue;
                if (++tries > MostTries) return found;
                if (TryNote(picture, x, y) is { } note && !NearAny(found, note.X, note.Y)) found.Add(note);
            }
        return found;
    }

    // Cheap first test: a dark rim to the left and the right along the row, not too far off.
    private static bool RimBothSides(Picture picture, int x, int y)
    {
        var most = picture.Height * 0.25;
        var run = Math.Max(3, (int)(picture.Height * 0.004));
        return DarkAlongRow(picture, x, y, 1, most, run) && DarkAlongRow(picture, x, y, -1, most, run);
    }

    // WalkToDark straight left or right, without the arithmetic: this is most of what a look costs.
    private static bool DarkAlongRow(Picture picture, int x, int y, int towards, double most, int run)
    {
        var bytes = picture.Bytes;
        int row = y * picture.Stride, width = picture.Width;
        var count = 0;
        for (var d = 0; d < most; d++)
        {
            var column = x + towards * d;
            if ((uint)column >= (uint)width) return false;   // nothing outside the picture is dark
            var at = row + column * 4;
            if (bytes[at] <= DarkMost && bytes[at + 1] <= DarkMost && bytes[at + 2] <= DarkMost)
            {
                if (++count >= run) return true;
            }
            else count = 0;
        }
        return false;
    }

    // Notes may overlap a lot, so only the middle of one already found is passed over.
    private static bool NearAny(List<BardNote> found, double x, double y)
    {
        foreach (var note in found)
        {
            double dx = x - note.X, dy = y - note.Y;
            if (dx * dx + dy * dy < note.Inner * note.Inner * 0.36) return true;
        }
        return false;
    }

    private static BardNote? TryNote(Picture picture, int seedX, int seedY)
    {
        var smallest = picture.Height * 0.015;
        var largest = picture.Height * 0.12;
        var darkRun = Math.Max(3, (int)(picture.Height * 0.004));

        // Rays from a point inside the disk to the inner edge of the rim give its circle; once more from that centre.
        double cx = seedX, cy = seedY, inner = 0;
        Span<(double X, double Y)> edges = stackalloc (double, double)[Directions];
        Span<(double X, double Y)> near = stackalloc (double, double)[Directions];
        for (var round = 0; round < 3; round++)
        {
            var count = 0;
            foreach (var (cos, sin) in Rays)
                if (WalkToDark(picture, cx, cy, cos, sin, largest * 2, darkRun) is { } d)
                    edges[count++] = (cx + cos * d, cy + sin * d);
            if (count < Directions / 3) return null;
            if (FitCircle(edges[..count]) is not { } circle) return null;
            // Rays that hit something else (the number, another note) are left out, then fitted again.
            var kept = 0;
            foreach (var e in edges[..count])
                if (Math.Abs(Distance(e, circle.X, circle.Y) - circle.R) < circle.R * 0.1) near[kept++] = e;
            if (kept < Directions / 3 || FitCircle(near[..kept]) is not { } better) return null;
            (cx, cy, inner) = better;
        }
        if (inner < smallest || inner > largest) return null;

        // The rim all round (other notes may cover some of it), the disk light inside it.
        var rims = new List<double>();
        var lightInside = 0;
        foreach (var (cos, sin) in Rays)
        {
            if (Light(picture, (int)(cx + cos * inner * 0.8), (int)(cy + sin * inner * 0.8))) lightInside++;
            var start = inner * 0.92;
            if (WalkToDark(picture, cx + cos * start, cy + sin * start, cos, sin, inner * 0.2, darkRun) is not { } toRim) continue;
            var d = start + toRim;
            while (d < inner * 1.6 && Dark(picture, cx + cos * d, cy + sin * d)) d++;
            // The edge can be soft: a little of the rim is left out where it fades out.
            if (d > inner) rims.Add(d);
        }
        if (rims.Count < Directions / 3 || lightInside < Directions / 3) return null;
        rims.Sort();
        var outer = rims[rims.Count / 2];
        if ((outer - inner) / inner is < 0.08 or > 0.45) return null;

        return new BardNote(cx, cy, inner, outer, Approach(picture, cx, cy, outer));
    }

    /// <summary>The thin white ring outside the rim: the distance most rays agree on.</summary>
    private static double? Approach(Picture picture, double cx, double cy, double outer)
    {
        var hits = new List<double>();
        foreach (var (cos, sin) in Rays)
            for (var d = outer + 2; d < outer * 3.5; d++)
            {
                var (x, y) = ((int)(cx + cos * d), (int)(cy + sin * d));
                if (x < 0 || y < 0 || x >= picture.Width || y >= picture.Height) break;
                if (White(picture, x, y))
                {
                    hits.Add(d);
                    break;
                }
            }
        if (hits.Count < Directions / 3) return null;
        hits.Sort();
        // The densest group of distances: another note's ring or a bright spot behind is only a few rays.
        var best = (Count: 0, From: 0, To: 0);
        for (int from = 0, to = 0; from < hits.Count; from++)
        {
            while (to < hits.Count && hits[to] - hits[from] <= Math.Max(3, hits[from] * 0.05)) to++;
            if (to - from > best.Count) best = (to - from, from, to);
        }
        return best.Count < Directions / 3 ? null : hits[(best.From + best.To) / 2];
    }

    private static double Distance((double X, double Y) p, double cx, double cy) => Math.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy));

    /// <summary>How far along the ray a dark stretch at least <paramref name="run"/> long starts.</summary>
    private static double? WalkToDark(Picture picture, double x, double y, double cos, double sin, double most, int run)
    {
        var bytes = picture.Bytes;
        int width = picture.Width, height = picture.Height, stride = picture.Stride;
        var count = 0;
        for (var d = 0; d < most; d++)
        {
            // Dark(), written out: the rays of every circle tried come through here.
            int px = (int)(x + cos * d), py = (int)(y + sin * d), at = py * stride + px * 4;
            if ((uint)px < (uint)width && (uint)py < (uint)height
                && bytes[at] <= DarkMost && bytes[at + 1] <= DarkMost && bytes[at + 2] <= DarkMost)
            {
                if (++count >= run) return d - run + 1;
            }
            else count = 0;
        }
        return null;
    }

    /// <summary>The circle closest to the points (Kåsa's least squares fit).</summary>
    private static (double X, double Y, double R)? FitCircle(ReadOnlySpan<(double X, double Y)> points)
    {
        double mx = 0, my = 0;
        foreach (var (px, py) in points)
        {
            mx += px;
            my += py;
        }
        mx /= points.Length;
        my /= points.Length;
        double suu = 0, svv = 0, suv = 0, suuu = 0, svvv = 0, suvv = 0, svuu = 0;
        foreach (var (px, py) in points)
        {
            double u = px - mx, v = py - my;
            suu += u * u; svv += v * v; suv += u * v;
            suuu += u * u * u; svvv += v * v * v; suvv += u * v * v; svuu += v * u * u;
        }
        var det = suu * svv - suv * suv;
        if (Math.Abs(det) < 1e-9) return null;
        double a = (suuu + suvv) / 2, b = (svvv + svuu) / 2;
        double uc = (a * svv - b * suv) / det, vc = (b * suu - a * suv) / det;
        return (uc + mx, vc + my, Math.Sqrt(uc * uc + vc * vc + (suu + svv) / points.Length));
    }

    // The disk is near white with a slight warm tint; the ground behind is green, with little blue.
    private static bool Light(Picture p, int x, int y)
    {
        if (x < 0 || y < 0 || x >= p.Width || y >= p.Height) return false;
        var (r, g, b) = Rgb(p, x, y);
        int low = Math.Min(r, Math.Min(g, b)), high = Math.Max(r, Math.Max(g, b));
        return low >= 160 && high <= 246 && high - low <= 50;
    }

    private static bool Dark(Picture p, double fx, double fy)
    {
        var (x, y) = ((int)fx, (int)fy);
        if (x < 0 || y < 0 || x >= p.Width || y >= p.Height) return false;
        var (r, g, b) = Rgb(p, x, y);
        return r <= DarkMost && g <= DarkMost && b <= DarkMost;
    }

    private static bool White(Picture p, int x, int y)
    {
        var (r, g, b) = Rgb(p, x, y);
        return Math.Min(r, Math.Min(g, b)) >= 232;
    }

    private static (int R, int G, int B) Rgb(Picture p, int x, int y)
    {
        var at = y * p.Stride + x * 4;
        var bytes = p.Bytes;
        return (bytes[at + 2], bytes[at + 1], bytes[at]);
    }
}
