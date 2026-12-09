namespace RogueToolbox;

/// <summary>The model over the character's head, cut out of a quiz picture: where it is, and the shading on it.</summary>
public sealed class CreatureCut
{
    public const int Width = 400, Height = 290;

    /// <summary>True where the model is, in a picture of <see cref="Width"/> by <see cref="Height"/>.</summary>
    public bool[,] Mask { get; } = new bool[Height, Width];

    /// <summary>Brightness of the quiz picture, in the same picture.</summary>
    public float[,] Gray { get; } = new float[Height, Width];

    public int Area
    {
        get
        {
            var n = 0;
            foreach (var on in Mask) if (on) n++;
            return n;
        }
    }
}
