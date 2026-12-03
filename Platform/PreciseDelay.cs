namespace RogueToolbox;

/// <summary>
/// <see cref="PreciseWait"/> for code that must not block. Task.Delay(10) takes some 17ms, which adds up in a
/// macro that waits several times.
/// </summary>
internal static class PreciseDelay
{
    public static Task For(int milliseconds) => Task.Run(() =>
    {
        using var wait = new PreciseWait();
        wait.Until(milliseconds);   // its clock starts at 0
    });
}
