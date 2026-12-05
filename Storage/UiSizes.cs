namespace RogueToolbox;

/// <summary>How big you want each part of the app and its overlay, in percent. Each is set on its own.</summary>
public class UiSizes
{
    public static readonly int[] Overlay = [50, 75, 100, 125, 150, 175, 200, 250, 300];
    public static readonly int[] AppWindow = [80, 90, 100, 110, 125, 150];

    /// <summary>The "Clicker on", "Clicker off" and "Auto click" tag.</summary>
    public int Clicker { get; set; } = 100;

    /// <summary>The tags above the hotbar and the seconds on the slots.</summary>
    public int Timers { get; set; } = 100;

    /// <summary>The other players' health bars.</summary>
    public int Allies { get; set; } = 100;

    /// <summary>The day farm's countdown and the potion maker's banner.</summary>
    public int Banners { get; set; } = 100;

    public int Window { get; set; } = 100;

    /// <summary>Keeps a hand-edited file within what can be picked.</summary>
    public void Clamp()
    {
        static int Within(int value, int[] choices) => Math.Clamp(value, choices[0], choices[^1]);
        Clicker = Within(Clicker, Overlay);
        Timers = Within(Timers, Overlay);
        Allies = Within(Allies, Overlay);
        Banners = Within(Banners, Overlay);
        Window = Within(Window, AppWindow);
    }
}
