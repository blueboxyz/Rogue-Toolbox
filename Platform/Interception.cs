using System.Runtime.InteropServices;

namespace RogueToolbox;

/// <summary>
/// The Interception library (interception.dll, next to the exe), which talks to the Interception driver: a filter
/// on Windows' own mouse driver that can hold back a click before any program, games included, sees it.
/// Both are optional: without them, nothing here is used.
/// </summary>
internal static class Interception
{
    private const string Library = "interception.dll";

    /// <summary>Devices 11 to 20 are mice (1 to 10 are keyboards).</summary>
    public static bool IsMouse(int device) => device is >= 11 and <= 20;

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseStroke
    {
        public ushort State, Flags;
        public short Rolling;
        public int X, Y;
        public uint Information;
    }

    // Button states, which are also the filter's bits.
    public const ushort LeftDown = 0x001, LeftUp = 0x002, RightDown = 0x004, RightUp = 0x008;
    public const ushort NoFilter = 0;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int Predicate(int device);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "interception_create_context")]
    public static extern IntPtr CreateContext();

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "interception_destroy_context")]
    public static extern void DestroyContext(IntPtr context);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "interception_set_filter")]
    public static extern void SetFilter(IntPtr context, Predicate predicate, ushort filter);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "interception_wait_with_timeout")]
    public static extern int WaitWithTimeout(IntPtr context, uint milliseconds);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "interception_receive")]
    public static extern int Receive(IntPtr context, int device, ref MouseStroke stroke, uint count);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl, EntryPoint = "interception_send")]
    public static extern int Send(IntPtr context, int device, ref MouseStroke stroke, uint count);

    /// <summary>Whether the library is next to the exe, and exactly the one the app came with: it is loaded into the app.</summary>
    public static bool LibraryPresent() => DriverSetup.Genuine(Library, DriverSetup.LibrarySha256);
}
