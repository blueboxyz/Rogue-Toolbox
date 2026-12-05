using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace RogueToolbox;

/// <summary>
/// Pictures of one window's own content (Windows Graphics Capture). Anything drawn on top of it, such as our
/// overlay, is not in them, so the overlay can stay visible to screen recorders.
/// </summary>
public sealed unsafe class WindowCapture : IDisposable
{
    private readonly IntPtr _window;
    private readonly object _lock = new();   // the graphics context may only be used by one thread at a time
    private IntPtr _device, _context;
    // One readable texture for each size asked for. The hotbar, the mana bar and the rest take turns many times
    // a second, and making a texture anew each time is work for the graphics driver.
    private readonly List<(int Width, int Height, IntPtr Texture)> _staging = [];   // the least recently used first
    private const int StagingKept = 8;
    private IDirect3DDevice? _winrtDevice;
    private Direct3D11CaptureFramePool? _pool;
    private GraphicsCaptureSession? _session;
    private Direct3D11CaptureFrame? _latest;
    private SizeInt32 _size;
    private bool _disposed;

    public IntPtr Window => _window;

    public WindowCapture(IntPtr window)
    {
        _window = window;
        try
        {
            Start();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Start()
    {
        const int Hardware = 1, BgraSupport = 0x20, SdkVersion = 7;
        Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero, Hardware, IntPtr.Zero, BgraSupport, IntPtr.Zero, 0, SdkVersion,
            out _device, out _, out _context));

        var dxgiId = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(_device, in dxgiId, out var dxgi));
        try
        {
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out var inspectable));
            _winrtDevice = MarshalInterface<IDirect3DDevice>.FromAbi(inspectable);
            Marshal.Release(inspectable);
        }
        finally
        {
            Marshal.Release(dxgi);
        }

        var itemId = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        var itemPointer = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>().CreateForWindow(_window, ref itemId);
        var item = GraphicsCaptureItem.FromAbi(itemPointer);
        Marshal.Release(itemPointer);

        _size = item.Size;
        _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(_winrtDevice, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _size);
        _session = _pool.CreateCaptureSession(item);
        _session.IsCursorCaptureEnabled = false;
        RemoveBorder(_session);
        _session.StartCapture();
    }

    /// <summary>Windows 11 draws a yellow border round a captured window unless asked not to.</summary>
    private static void RemoveBorder(GraphicsCaptureSession session)
    {
        // Called by position in the interface: .NET can't cast to this one directly.
        var id = new Guid("f2cdd966-22ae-5ea1-9596-3a289344c3be");   // IGraphicsCaptureSession3
        if (Marshal.QueryInterface(((IWinRTObject)session).NativeObject.ThisPtr, in id, out var pointer) < 0)
            return;   // older Windows: the border stays
        var setBorderRequired = (delegate* unmanaged[Stdcall]<IntPtr, byte, int>)Method(pointer, 7);
        _ = setBorderRequired(pointer, 0);
        Marshal.Release(pointer);
    }

    /// <summary>
    /// A part of the window's newest frame, in the window picture's own pixels. Null until a first frame
    /// has arrived.
    /// </summary>
    public Picture? Capture(Int32Rect part)
    {
        lock (_lock)
        {
            if (_disposed || _pool is null) return null;
            // Only the newest frame is of interest; a window that hasn't changed sends none.
            while (_pool.TryGetNextFrame() is { } frame)
            {
                _latest?.Dispose();
                _latest = frame;
            }
            if (_latest is null) return null;

            var content = _latest.ContentSize;
            if (content.Width != _size.Width || content.Height != _size.Height)
            {
                _size = content;
                _latest.Dispose();
                _latest = null;
                _pool.Recreate(_winrtDevice, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _size);
                return null;
            }

            var left = Math.Clamp(part.X, 0, content.Width);
            var top = Math.Clamp(part.Y, 0, content.Height);
            var width = Math.Min(part.Width, content.Width - left);
            var height = Math.Min(part.Height, content.Height - top);
            return width > 0 && height > 0 ? Read(left, top, width, height) : null;
        }
    }

    /// <summary>Copies just the wanted rectangle from the graphics card.</summary>
    private Picture Read(int left, int top, int width, int height)
    {
        var textureId = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        var source = _latest!.Surface.As<IDirect3DDxgiInterfaceAccess>().GetInterface(ref textureId);
        try
        {
            var staging = Staging(width, height);

            var box = new Box { Left = left, Top = top, Front = 0, Right = left + width, Bottom = top + height, Back = 1 };
            var copy = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, Box*, void>)Method(_context, 46);
            copy(_context, staging, 0, 0, 0, 0, source, 0, &box);

            Mapped mapped;
            var map = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, uint, Mapped*, int>)Method(_context, 14);
            const int ForReading = 1;
            Marshal.ThrowExceptionForHR(map(_context, staging, 0, ForReading, 0, &mapped));
            try
            {
                // Straight from the graphics card's rows into borrowed memory: one copy.
                var picture = new Picture(width, height);
                for (var row = 0; row < height; row++)
                    Marshal.Copy(mapped.Data + row * (int)mapped.RowPitch, picture.Bytes, row * picture.Stride, picture.Stride);
                return picture;
            }
            finally
            {
                var unmap = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)Method(_context, 15);
                unmap(_context, staging, 0);
            }
        }
        finally
        {
            Marshal.Release(source);
        }
    }

    /// <summary>The kept texture of this size, or a new one in place of the one unused longest.</summary>
    private IntPtr Staging(int width, int height)
    {
        var at = _staging.FindIndex(s => s.Width == width && s.Height == height);
        var found = at >= 0 ? _staging[at] : (Width: width, Height: height, Texture: MakeStaging(width, height));
        if (at >= 0) _staging.RemoveAt(at);
        else if (_staging.Count >= StagingKept)
        {
            Marshal.Release(_staging[0].Texture);
            _staging.RemoveAt(0);
        }
        _staging.Add(found);
        return found.Texture;
    }

    /// <summary>A texture the processor is allowed to read.</summary>
    private IntPtr MakeStaging(int width, int height)
    {
        var description = new TextureDescription
        {
            Width = width, Height = height, MipLevels = 1, ArraySize = 1,
            Format = 87 /* B8G8R8A8 */, SampleCount = 1, Usage = 3 /* staging */, CpuAccess = 0x20000 /* read */,
        };
        var create = (delegate* unmanaged[Stdcall]<IntPtr, TextureDescription*, IntPtr, IntPtr*, int>)Method(_device, 5);
        IntPtr texture;
        Marshal.ThrowExceptionForHR(create(_device, &description, IntPtr.Zero, &texture));
        return texture;
    }

    /// <summary>The address of a COM object's method, by its position in the interface.</summary>
    private static IntPtr Method(IntPtr instance, int index) => (*(IntPtr**)instance)[index];

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _session?.Dispose();
            _latest?.Dispose();
            _pool?.Dispose();
            _winrtDevice?.Dispose();
            foreach (var pointer in _staging.Select(s => s.Texture).Append(_context).Append(_device))
                if (pointer != IntPtr.Zero) Marshal.Release(pointer);
        }
    }

    // ---------------- Windows declarations ----------------

    [StructLayout(LayoutKind.Sequential)]
    private struct Box { public int Left, Top, Front, Right, Bottom, Back; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Mapped { public IntPtr Data; public uint RowPitch, DepthPitch; }

    [StructLayout(LayoutKind.Sequential)]
    private struct TextureDescription
    {
        public int Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CpuAccess, MiscFlags;
    }

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow(IntPtr window, ref Guid id);
        IntPtr CreateForMonitor(IntPtr monitor, ref Guid id);
    }

    [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDirect3DDxgiInterfaceAccess
    {
        IntPtr GetInterface(ref Guid id);
    }

    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, int flags, IntPtr levels, int levelCount,
        int sdkVersion, out IntPtr device, out int level, out IntPtr context);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);
}
