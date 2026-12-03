namespace RogueToolbox;

/// <summary>Which Roblox instances the app looks at. None picked means all of them.</summary>
public static class ObservedInstances
{
    private static volatile IReadOnlySet<int> _picked = new HashSet<int>();   // replaced, never changed

    public static IReadOnlySet<int> Picked => _picked;

    public static void Pick(IEnumerable<int> processIds) => _picked = processIds.ToHashSet();

    public static bool Includes(int processId)
    {
        var picked = _picked;
        return picked.Count == 0 || picked.Contains(processId);
    }
}
