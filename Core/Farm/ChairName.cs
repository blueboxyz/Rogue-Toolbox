namespace RogueToolbox;

/// <summary>Anything with "chair" in its name will do.</summary>
public static class ChairName
{
    public static bool Is(string name) => name.Contains("chair", StringComparison.OrdinalIgnoreCase);

    /// <summary>The hotbar slot (0 to 11) holding a chair, from the text read on each, or null.</summary>
    public static int? Slot(IReadOnlyDictionary<int, string> texts) =>
        texts.Where(t => Is(t.Value)).Select(t => (int?)t.Key).Order().FirstOrDefault();
}
