using System.Windows;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>
/// One card of the open inventory, positioned relative to the top left of the game area. Name is what was
/// read; Move is null when that matched nothing.
/// </summary>
public record ItemCard(Int32Rect Rect, string Name, Move? Move, bool Selected);

/// <summary>Watches for the inventory, reads its cards and keeps a list of what is in the backpack.</summary>
internal class InventoryWatcher(GameCapture capture, MoveDatabase database)
{
    private readonly SlotTextCache _cache = new();
    private readonly FrameLimiter _looks = new(10);
    private readonly FrameLimiter _quickLooks = new(60);

    /// <summary>Goes up with every picture looked at.</summary>
    public int Looks { get; private set; }

    /// <summary>
    /// Look far more often, and believe the inventory opening or closing one picture sooner: set while a macro
    /// is waiting for it.
    /// </summary>
    public bool Hurry { get; set; }
    private bool _looking;
    private Task? _reading;
    private TimeSpan _seenAt;
    private List<ItemCard> _cards = [];
    private int _hits, _misses;
    private TimeSpan _missedAt, _glanceUntil;

    /// <summary>How long it has to be out of sight to count as closed: an odd frame or two must not.</summary>
    private static readonly TimeSpan GoneFor = TimeSpan.FromMilliseconds(80);

    /// <summary>You pressed the inventory key: look closely for a moment, so the timers leave with it.</summary>
    public void Glance(TimeSpan now) => _glanceUntil = now + TimeSpan.FromMilliseconds(600);

    // Matching 30 cards against the whole database is too slow to redo on every look.
    private readonly Dictionary<string, Move?> _matches = [];
    private (Profile?, int) _matchedFor;

    /// <summary>The cards on screen at the last look. Empty when the inventory is closed.</summary>
    public IReadOnlyList<ItemCard> Cards => _cards;

    public bool IsOpen => _cards.Count > 0;

    /// <summary>When the picture behind <see cref="Cards"/> was taken.</summary>
    public TimeSpan SeenAt => _seenAt;

    /// <summary>The names of everything last seen in the backpack, kept after it is closed.</summary>
    public IReadOnlyList<string> Backpack { get; private set; } = [];

    /// <summary>
    /// The whole panel, relative to the game area: clicks inside it are not casts. The game draws it half as
    /// wide and half as high as the window, centred, a fixed distance above the bottom (for the hotbar).
    /// </summary>
    public static Int32Rect Panel(int areaWidth, int areaHeight, double scale)
    {
        var width = areaWidth / 2;
        var bottom = Math.Max(0, areaHeight - (int)(80 * scale));
        var top = Math.Max(0, bottom - areaHeight / 2);
        return new Int32Rect((areaWidth - width) / 2, top, width, bottom - top);
    }

    /// <returns>True when moves were added to the profile.</returns>
    public async Task<bool> RefreshAsync(Profile profile, double scale, TimeSpan now)
    {
        // Also closely once it has been missed: closing should not take several slow looks.
        var glancing = now < _glanceUntil;
        if (_looking || !(Hurry || glancing || (_misses > 0 && _cards.Count > 0) ? _quickLooks : _looks).IsDue(now)) return false;
        _looking = true;
        try
        {
            var area = GameWindow.Area();
            var panel = Panel(area.Width, area.Height, scale);
            var (left, top, height) = (panel.X, panel.Y, panel.Height);
            if (height <= 0) return false;

            var (image, found) = await Task.Run(() =>
            {
                var picture = capture.Capture(area, new Int32Rect(left, top, panel.Width, height));
                return (picture, picture is null ? [] : InventoryFinder.Find(picture));
            });
            if (image is null) return false;
            using var _ = image;   // given back when this look ends
            using var step = InputDelayLog.Doing("using the inventory picture");   // nothing below waits
            _seenAt = now;
            Looks++;
            // One odd frame must neither open nor close the inventory: that showed up as flicker.
            if (found.Count == 0)
            {
                _hits = 0;
                if (_misses++ == 0) _missedAt = now;
                var soon = Hurry || glancing;
                if (_misses >= (soon ? 2 : 3) && (soon || now - _missedAt >= GoneFor)) _cards = [];
                return false;
            }
            _misses = 0;
            if (_cards.Count == 0 && ++_hits < (Hurry ? 1 : 2)) return false;

            if (_matchedFor != (profile, profile.Moves.Count))
            {
                _matches.Clear();
                _matchedFor = (profile, profile.Moves.Count);
            }
            List<Move>? candidates = null;
            List<Move> Candidates() => candidates ??= MoveMatcher.Candidates(profile, database);
            var cards = new List<ItemCard>();
            var unread = new List<Int32Rect>();
            var added = false;
            foreach (var (rect, selected) in found)
            {
                var onScreen = new Int32Rect(rect.X + left, rect.Y + top, rect.Width, rect.Height);
                if (!_cache.TryGet(image, rect, out var text))
                {
                    unread.Add(rect);
                    cards.Add(new ItemCard(onScreen, "", null, selected));
                    continue;
                }
                if (!_matches.TryGetValue(text, out var move)) _matches[text] = move = MoveMatcher.Match(text, Candidates());
                // Items the database knows join the profile, so their timers and your own values work.
                if (move is not null && !profile.Moves.Contains(move))
                {
                    profile.Moves.Add(move);
                    added = true;
                }
                cards.Add(new ItemCard(onScreen, move?.Name ?? text, move, selected));
            }
            _cards = cards;

            if (unread.Count == 0) Backpack = cards.Select(c => c.Name).Where(n => n.Length > 0).ToList();
            // OCR is slow: one batch at a time, while the cards already read keep working.
            else if (_reading is null || _reading.IsCompleted) _reading = ReadAsync(image.ToBitmap(), unread, Candidates());
            return added;
        }
        finally
        {
            _looking = false;
        }
    }

    /// <summary>Other words worth reading right, beside the moves: items with a sell price.</summary>
    public Func<string, bool>? AlsoKnown { get; set; }

    public void Close()
    {
        _cards = [];
        _hits = _misses = 0;
    }

    private Task ReadAsync(BitmapSource image, List<Int32Rect> rects, List<Move> candidates) =>
        _cache.ReadAllAsync(image, rects, t => MoveMatcher.Match(t, candidates) is not null || AlsoKnown?.Invoke(t) == true,
            "inventory");
}
