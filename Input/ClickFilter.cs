namespace RogueToolbox;

/// <summary>
/// Holds back left and right clicks below every program, through the optional Interception driver: a click a
/// hook keeps still reaches games, which read the mouse directly, but one held back here never happened for them.
/// Only button presses come through here, never mouse movement, and only while <see cref="Active"/>.
/// Fail safe: an error, or the app closing or crashing, lets clicks through as usual.
/// </summary>
public sealed class ClickFilter : IDisposable
{
    public enum State { NoLibrary, NoDriver, Ready }

    /// <summary>Whether it can work on this PC, as found at the start.</summary>
    public State Status { get; }

    /// <summary>
    /// Asked about each press and release (right, down), on the filter's own thread: true holds it back. It must be
    /// quick: every click waits for it.
    /// </summary>
    public Func<bool, bool, bool>? Keep;

    /// <summary>While false, the driver passes clicks straight on without asking.</summary>
    public bool Active { get; set; }

    private const ushort Buttons = Interception.LeftDown | Interception.LeftUp | Interception.RightDown | Interception.RightUp;
    private readonly IntPtr _context;
    private readonly Thread? _thread;
    private volatile bool _stop;
    // Kept in a field so the garbage collector doesn't free it while the library may still call it.
    private readonly Interception.Predicate _isMouse = device => Interception.IsMouse(device) ? 1 : 0;

    public ClickFilter()
    {
        if (!Interception.LibraryPresent())
        {
            Status = State.NoLibrary;
            return;
        }
        try
        {
            _context = Interception.CreateContext();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            DiagnosticLog.Problem($"click filter: {ex.GetType().Name}: {ex.Message}");
            Status = State.NoLibrary;
            return;
        }
        // The library can't reach the driver: not installed, or the PC not restarted since.
        if (_context == IntPtr.Zero)
        {
            Status = State.NoDriver;
            return;
        }
        Status = State.Ready;
        _thread = new Thread(Run) { IsBackground = true, Name = "click filter", Priority = ThreadPriority.Highest };
        _thread.Start();
    }

    private void Run()
    {
        var applied = false;
        try
        {
            while (!_stop)
            {
                var active = Active && Keep is not null;
                if (active != applied)
                {
                    Interception.SetFilter(_context, _isMouse, active ? Buttons : Interception.NoFilter);
                    applied = active;
                }
                // A short wait, so a change of Active or Dispose is seen soon.
                var device = Interception.WaitWithTimeout(_context, 100);
                if (device == 0) continue;
                var stroke = default(Interception.MouseStroke);
                if (Interception.Receive(_context, device, ref stroke, 1) <= 0) continue;
                if (Interception.IsMouse(device)) stroke.State = Pass(stroke.State, out _);
                // Movement or a wheel turn in the same stroke always goes on.
                if (stroke.State != 0 || stroke.X != 0 || stroke.Y != 0 || stroke.Rolling != 0)
                    Interception.Send(_context, device, ref stroke, 1);
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Problem($"click filter: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            // Back to the driver passing everything on by itself.
            try { Interception.SetFilter(_context, _isMouse, Interception.NoFilter); } catch { }
        }
    }

    /// <summary>The stroke's button states without those held back; never throws, an error lets them all through.</summary>
    private ushort Pass(ushort state, out ushort kept)
    {
        try
        {
            return Split(state, Keep ?? ((_, _) => false), out kept);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Problem($"click filter: {ex.GetType().Name}: {ex.Message}");
            kept = 0;
            return state;
        }
    }

    /// <summary>Splits a stroke's button states into those that go on and those <paramref name="keep"/> holds back.</summary>
    public static ushort Split(ushort state, Func<bool, bool, bool> keep, out ushort kept)
    {
        kept = 0;
        foreach (var (bit, right, down) in new[]
                 {
                     (Interception.LeftDown, false, true), (Interception.LeftUp, false, false),
                     (Interception.RightDown, true, true), (Interception.RightUp, true, false),
                 })
            if ((state & bit) != 0 && keep(right, down))
                kept |= bit;
        return (ushort)(state & ~kept);
    }

    public void Dispose()
    {
        _stop = true;
        _thread?.Join(1000);
        if (_context != IntPtr.Zero) Interception.DestroyContext(_context);
    }
}
