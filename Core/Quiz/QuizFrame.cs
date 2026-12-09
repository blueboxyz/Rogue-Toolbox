namespace RogueToolbox;

/// <summary>
/// A picture of the whole game window as plain pixels (blue, green, red, unused). Core has no picture type of
/// its own, so this stands in for the one the scanners use.
/// </summary>
public sealed class QuizFrame(byte[] bytes, int width, int height)
{
    public byte[] Bytes { get; } = bytes;
    public int Width { get; } = width;
    public int Height { get; } = height;
    public int Stride => Width * 4;
    public QuizLayout Layout => new(Width, Height);

    /// <summary>The colour at a pixel, clamped to the picture.</summary>
    public (int B, int G, int R) At(int x, int y)
    {
        var at = Math.Clamp(y, 0, Height - 1) * Stride + Math.Clamp(x, 0, Width - 1) * 4;
        return (Bytes[at], Bytes[at + 1], Bytes[at + 2]);
    }
}
