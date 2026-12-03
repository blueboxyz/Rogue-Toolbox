namespace RogueToolbox;

/// <summary>Lets through at most a set number of frames per second, averaged on any screen refresh rate.</summary>
public class FrameLimiter(int perSecond)
{
    private readonly TimeSpan _interval = TimeSpan.FromSeconds(1.0 / perSecond);
    private TimeSpan _next;

    public bool IsDue(TimeSpan now)
    {
        // A frame arriving a hair early still counts, or a 60 Hz screen would skip every other one.
        if (now < _next - TimeSpan.FromMilliseconds(2)) return false;
        _next += _interval;
        // Make up a late frame, but after a pause don't catch up with a burst.
        if (_next < now - _interval) _next = now + _interval;
        return true;
    }
}