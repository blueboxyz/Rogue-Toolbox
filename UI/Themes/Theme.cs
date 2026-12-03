using System.Windows;
using System.Windows.Interop;

namespace RogueToolbox;

/// <summary>The app windows' two looks. The overlay on the game has its own: <see cref="OverlayTheme"/>.</summary>
public static class Theme
{
    private static bool _dark;

    /// <summary>Puts the plain or dark colours, and the controls drawn with them, on a window.</summary>
    public static void Apply(Window window, bool dark)
    {
        _dark = dark;
        var merged = window.Resources.MergedDictionaries;
        merged.Clear();
        merged.Add(Load(dark ? "Dark" : "Plain"));
        merged.Add(Load("Controls"));
        window.SetResourceReference(Window.BackgroundProperty, "Bg");
        window.SetResourceReference(Window.ForegroundProperty, "Fg");
        TitleBar(window, dark);
    }

    private static ResourceDictionary Load(string name) =>
        (ResourceDictionary)Application.LoadComponent(new Uri($"/RogueToolbox;component/UI/Themes/{name}.xaml", UriKind.Relative));

    // The title bar is Windows' own and has to be told separately. Older Windows 10 just ignores it.
    private static void TitleBar(Window window, bool dark)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            window.SourceInitialized += (_, _) => TitleBar(window, _dark);
            return;
        }
        var on = dark ? 1 : 0;
        Native.DwmSetWindowAttribute(handle, Native.DarkTitleBar, ref on, sizeof(int));
    }
}
