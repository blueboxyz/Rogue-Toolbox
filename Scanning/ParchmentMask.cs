using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace RogueToolbox;

/// <summary>
/// Which pixels of a picture are the parchment of a slot or card (and the near white of a highlighted one).
/// Looked up for every pixel up to 60 times a second, so eight are done at a time.
/// </summary>
public static class ParchmentMask
{
    private const int Red = 185, Green = 170, Blue = 150, Least = 4, Most = 52;   // Most and Least: red above blue

    // Eight yes or no answers, one bit each, as eight bytes that are 1 or 0.
    private static readonly ulong[] Spread = Enumerable.Range(0, 256)
        .Select(bits => Enumerable.Range(0, 8).Aggregate(0UL, (word, i) => word | (ulong)((bits >> i) & 1) << (8 * i))).ToArray();

    /// <param name="pixels">Blue, green, red, unused for each pixel.</param>
    /// <param name="perRow">When given, how many pixels of each row are parchment.</param>
    public static void Fill(byte[] pixels, bool[] mask, int width, int height, int[]? perRow = null)
    {
        if (pixels.Length < width * height * 4 || mask.Length < width * height) throw new ArgumentException("The picture is too small.");
        ref var source = ref Unsafe.As<byte, uint>(ref MemoryMarshal.GetArrayDataReference(pixels));
        ref var target = ref Unsafe.As<bool, byte>(ref MemoryMarshal.GetArrayDataReference(mask));
        var low = Vector256.Create(255);
        Vector256<int> red = Vector256.Create(Red - 1), green = Vector256.Create(Green - 1), blue = Vector256.Create(Blue - 1);
        Vector256<int> least = Vector256.Create(Least - 1), most = Vector256.Create(Most + 1);
        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            var count = 0;
            var x = 0;
            if (Vector256.IsHardwareAccelerated)
                for (; x <= width - 8; x += 8)
                {
                    var at = row + x;
                    var four = Vector256.LoadUnsafe(ref source, (nuint)at).AsInt32();
                    var b = four & low;
                    var g = Vector256.ShiftRightLogical(four, 8) & low;
                    var r = Vector256.ShiftRightLogical(four, 16) & low;
                    var above = r - b;
                    var like = Vector256.GreaterThan(r, red) & Vector256.GreaterThan(g, green) & Vector256.GreaterThan(b, blue)
                               & Vector256.GreaterThan(above, least) & Vector256.LessThan(above, most);
                    var bits = like.ExtractMostSignificantBits();
                    Unsafe.WriteUnaligned(ref Unsafe.Add(ref target, at), Spread[bits]);
                    count += BitOperations.PopCount(bits);
                }
            // What is left of the row, or all of it on a processor without the wide instructions.
            for (; x < width; x++)
            {
                var i = (row + x) * 4;
                int b = pixels[i], g = pixels[i + 1], r = pixels[i + 2];
                var like = r >= Red && g >= Green && b >= Blue && r - b >= Least && r - b <= Most;
                mask[row + x] = like;
                if (like) count++;
            }
            if (perRow is not null) perRow[y] = count;
        }
    }
}
