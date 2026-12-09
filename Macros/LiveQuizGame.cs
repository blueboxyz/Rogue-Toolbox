using System.Windows;

namespace RogueToolbox;

/// <summary>
/// The quiz bot's view of one Roblox window. It is looked at whether it is in front or not; clicks are only made once it
/// is. The mouse is the bot's while it runs, and is not put back after each click.
/// </summary>
internal sealed class LiveQuizGame(RobloxWindow roblox, InputSender sender, Action<bool> uncover,
    Func<CancellationToken, Task<IReadOnlyList<string>?>> backpack) : IQuizGame, IDisposable
{
    private const int ZoomNotches = 40, ZoomGapMs = 12, TurnSteps = 12, TurnGapMs = 10, AimMs = 25, HoldMs = 25;

    private readonly GameCapture _capture = new(roblox.Handle);
    private IntPtr _back;   // what had the front before it was taken
    private Point _mouseWas;
    private bool _started;

    private bool InFront => GameWindow.FocusedInstance() == roblox.ProcessId;

    public async Task<bool> FocusAsync()
    {
        if (!_started)
        {
            _started = true;
            _mouseWas = sender.Cursor;
            uncover(true);   // nothing of the app's may be over the game where it clicks
        }
        if (InFront) return true;
        _back = Native.GetForegroundWindow();
        return await ForegroundTaker.RobloxAsync(roblox, sender);
    }

    public async Task ReleaseAsync()
    {
        if (_started)
        {
            _started = false;
            sender.MoveTo(_mouseWas);
            await sender.Sent();
            uncover(false);
        }
        var back = _back;
        _back = IntPtr.Zero;
        // Only when Roblox still has the front: if you have gone somewhere else meanwhile, you stay there.
        if (back == IntPtr.Zero || back == roblox.Handle || !InFront) return;
        await ForegroundTaker.TakeAsync(back, sender, insist: false);
    }

    public async Task<QuizFrame?> LookAsync()
    {
        if (GameWindow.AreaOf(roblox.Handle) is not { } area) return null;
        return await Task.Run(() =>
        {
            try
            {
                using var picture = _capture.Capture(area, new Int32Rect(0, 0, area.Width, area.Height));
                if (picture is null) return null;
                var bytes = new byte[picture.Width * picture.Height * 4];
                Buffer.BlockCopy(picture.Bytes, 0, bytes, 0, bytes.Length);
                return new QuizFrame(bytes, picture.Width, picture.Height);
            }
            catch (InvalidOperationException)
            {
                return null;   // Windows refused this picture
            }
        });
    }

    public async Task<bool> ClickAsync(int x, int y, CancellationToken stop)
    {
        if (GameWindow.AreaOf(roblox.Handle) is not { } area) return false;
        return await GameClick.AtAsync(sender, new Point(area.X + x, area.Y + y), () => InFront, exact: false, putBack: false, stop,
            AimMs, HoldMs) is null;
    }

    /// <summary>A PNG of the game now, and the silver on its counter. On the UI thread.</summary>
    public async Task<(byte[]? Png, long? Silver)> SnapshotAsync()
    {
        if (await LookAsync() is not { } frame) return (null, null);
        var image = System.Windows.Media.Imaging.BitmapSource.Create(frame.Width, frame.Height, 96, 96,
            System.Windows.Media.PixelFormats.Bgr32, null, frame.Bytes, frame.Stride);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using var stream = new System.IO.MemoryStream();
        encoder.Save(stream);
        using var picture = new Picture(frame.Width, frame.Height);
        Buffer.BlockCopy(frame.Bytes, 0, picture.Bytes, 0, frame.Width * frame.Height * 4);
        long? silver = null;
        try { silver = await SilverReader.ReadAsync(picture); }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { }
        return (stream.ToArray(), silver);
    }

    public Task<IReadOnlyList<string>?> ReadBackpackAsync(CancellationToken stop) => backpack(stop);

    public async Task ZoomOutAsync(CancellationToken stop)
    {
        if (!await MiddleAsync(stop)) return;
        for (var i = 0; i < ZoomNotches; i++)
        {
            if (!InFront) return;
            await sender.Wheel(-1);
            await Task.Delay(ZoomGapMs, stop);
        }
    }

    public async Task TurnCameraAsync(int pixels, CancellationToken stop)
    {
        if (!await MiddleAsync(stop)) return;
        sender.HoldMouse(true);
        try
        {
            sender.RightButtonDown();
            await Task.Delay(40, stop);
            for (var i = 0; i < TurnSteps && InFront; i++)
            {
                sender.MoveBy(pixels / TurnSteps);
                sender.HoldMouse(true);   // the hold runs out after a few seconds; this is a short drag
                await Task.Delay(TurnGapMs, stop);
            }
        }
        finally
        {
            sender.RightButtonUp();
            await sender.Sent();
            sender.HoldMouse(false);
        }
        await Task.Delay(150, stop);
    }

    /// <summary>The mouse over the middle of the game, where the wheel and the drag are taken.</summary>
    private async Task<bool> MiddleAsync(CancellationToken stop)
    {
        if (!InFront || GameWindow.AreaOf(roblox.Handle) is not { } area) return false;
        sender.MoveTo(new Point(area.X + area.Width / 2, area.Y + area.Height / 2));
        await sender.Sent();
        await Task.Delay(AimMs, stop);
        return true;
    }

    public void Dispose() => _capture.Dispose();
}
