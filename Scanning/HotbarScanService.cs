using System.Diagnostics;
using System.Windows;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

public record ScanResult(string[] Texts, int Visible, int Matched, bool Changed)
{
    public static ScanResult Nothing => new(Enumerable.Repeat("", Profile.SlotCount).ToArray(), 0, 0, false);
}

/// <summary>
/// Looks at the hotbar, remembers where its slots are and assigns the moves on them. It runs many times a
/// second, so positions are updated first and anything slow only happens when something changed.
/// </summary>
internal class HotbarScanService(MoveDatabase database, GameCapture? capture = null)
{
    /// <summary>How much of the bottom of the game is searched while the hotbar's size is unknown.</summary>
    public static int StripHeight(int gameHeight) => Math.Min(gameHeight, Math.Max(180, gameHeight / 4));

    private int _neededHeight;   // once found, only this much needs looking at

    /// <summary>A slot is only emptied once it has been gone this long.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(150);

    private readonly GameCapture _capture = capture ?? new GameCapture();
    private readonly SlotTextCache _cache = new();
    private readonly SlotSteadier _steadier = new();
    private readonly BoxSizer _sizer = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Dictionary<int, TimeSpan> _lastSeen = [];
    private readonly Dictionary<int, Int32Rect> _moving = [];   // new places not yet confirmed
    private readonly Dictionary<int, Int32Rect> _slots = [];
    private readonly Stopwatch _sameSlotsFor = Stopwatch.StartNew();
    private string _visible = "", _assigned = "";
    private Task? _reading;
    private readonly EquipDetector _equipDetector = new();
    private readonly Stopwatch _sinceFound = new();   // not running until the hotbar is first found

    /// <summary>A few missed looks are forgiven, so one bad frame doesn't make the boxes flicker.</summary>
    private static readonly TimeSpan GoneAfter = TimeSpan.FromMilliseconds(600);

    /// <summary>False in menus, loading screens and anywhere else the hotbar isn't on screen.</summary>
    public bool HotbarVisible => _sinceFound.IsRunning && _sinceFound.Elapsed < GoneAfter;

    /// <summary>How often the hotbar came back after counting as gone. Shown to help track down flicker.</summary>
    public int TimesLost { get; private set; }

    /// <summary>What the last look came back with, for the diagnostic log.</summary>
    public string LastLook { get; private set; } = "not looked yet";

    /// <summary>The words last read on each slot that could be seen.</summary>
    public IReadOnlyDictionary<int, string> Texts { get; private set; } = new Dictionary<int, string>();

    /// <summary>Which slot the latest look showed as equipped.</summary>
    public Equip Equipped { get; private set; } = Equip.Unknown;

    /// <summary>
    /// Where each visible slot was last seen, relative to the top left of the game area.
    /// Empty until the hotbar has been found.
    /// </summary>
    public IReadOnlyDictionary<int, Int32Rect> Slots => _slots;

    /// <summary>Other words worth reading right, beside the moves: items with a sell price.</summary>
    public Func<string, bool>? AlsoKnown { get; set; }

    public void Forget()
    {
        _cache.Clear();
        _steadier.Forget();
        _sizer.Forget();
        _lastSeen.Clear();
        _moving.Clear();
        _slots.Clear();
        Texts = new Dictionary<int, string>();
        _visible = _assigned = "";
    }

    /// <param name="waitForText">Wait for slots that still need reading, instead of picking them up later.</param>
    public async Task<ScanResult> ScanAsync(Profile profile, bool waitForText)
    {
        var area = GameWindow.Area();
        var height = _neededHeight > 0 ? Math.Min(_neededHeight, area.Height) : StripHeight(area.Height);
        var top = area.Height - height;

        // Capturing and searching take a few milliseconds: keep them off the thread that handles input.
        var (strip, seenNow) = await Task.Run(() =>
        {
            var image = _capture.Capture(area, new Int32Rect(0, top, area.Width, height));
            return (image, image is null ? Located.Nothing : SlotLocator.Find(image));
        });
        if (strip is null)
        {
            LastLook = "no picture of the game";
            return ScanResult.Nothing;
        }
        using (strip)
        {
            // Back on the UI thread: named up to its first wait, for the input delay log.
            Task<ScanResult> rest;
            using (InputDelayLog.Doing("using the hotbar picture")) rest = ScanAsync(profile, waitForText, strip, seenNow, area, height);
            return await rest;
        }
    }

    // The rest of a look, once there is a picture.
    private async Task<ScanResult> ScanAsync(Profile profile, bool waitForText, Picture strip, Located seenNow, Int32Rect area, int height)
    {
        var top = area.Height - height;
        LastLook = $"{seenNow.Slots.Count} slots";
        var located = _steadier.Steady(seenNow);
        Equipped = _equipDetector.Observe(located);
        // Nothing found usually means a menu or loading screen: keep what we had.
        if (located.Slots.Count == 0)
        {
            // It may have moved or changed size: search the whole depth next time.
            _neededHeight = 0;
            return ScanResult.Nothing;
        }
        // From the highest slot down, plus room above for its tab and for growing when selected.
        var slotHeight = located.Slots.Max(s => s.Rect.Height);
        _neededHeight = Math.Min(StripHeight(area.Height), height - located.Slots.Min(s => s.Rect.Y) + slotHeight);

        if (_sinceFound.IsRunning && !HotbarVisible) TimesLost++;
        _sinceFound.Restart();
        // At another interface size the standard size means nothing until enough slots have been measured.
        var usual = _equipDetector.Usual;
        var sizeKnown = Math.Abs(located.Slots.Min(s => s.Rect.Width) - usual.Width) <= 6;
        var ordinary = located.Slots.Where(s => s.Rect.Width - usual.Width <= 2 && s.Measured)
            .Select(s => s.Rect.Y + s.Rect.Height / 2).Order().ToList();
        int? rowCentre = ordinary.Count > 0 ? ordinary[(ordinary.Count - 1) / 2] : null;
        var seen = located.Slots.ToDictionary(s => s.Slot, s =>
        {
            var rect = sizeKnown ? _sizer.Fit(s.Slot, s.Rect, usual.Width, usual.Height, rowCentre) : s.Rect;
            return new Int32Rect(rect.X, rect.Y + top, rect.Width, rect.Height);
        });
        // A slot missed for a moment keeps its box, unless another slot now stands where it was.
        var now = _clock.Elapsed;
        foreach (var slot in seen.Keys) _lastSeen[slot] = now;
        foreach (var gone in _slots.Keys.Except(seen.Keys).ToList())
            if (now - _lastSeen.GetValueOrDefault(gone) > GoneAfter || seen.Values.Any(r => Overlaps(r, _slots[gone])))
                _slots.Remove(gone);
        // A few pixels of wobble is not movement: keeping the old box stops it shimmering.
        foreach (var (slot, rect) in seen)
        {
            if (!_slots.TryGetValue(slot, out var old)) _slots[slot] = rect;
            else if (!Moved(old, rect)) _moving.Remove(slot);
            // A real move is still there on the next look; bright scenery fooling one look is not.
            else if (_moving.TryGetValue(slot, out var next) && !Moved(next, rect))
            {
                _slots[slot] = rect;
                _moving.Remove(slot);
            }
            else _moving[slot] = rect;
        }

        var texts = new Dictionary<int, string>();
        var unread = new List<Int32Rect>();
        foreach (var (slot, rect, _) in located.Slots)
        {
            if (_cache.TryGet(strip, rect, out var text)) texts[slot] = text;
            else unread.Add(rect);
        }
        if (unread.Count > 0)
        {
            // OCR is slow. One batch runs at a time while the boxes keep following the slots.
            // Text is read from a WPF copy: the picture itself is given back when this look ends.
            if (_reading is null || _reading.IsCompleted) _reading = ReadAsync(strip.ToBitmap(), unread, MoveMatcher.Candidates(profile, database));
            if (!waitForText) return ScanResult.Nothing;
            await _reading;
            foreach (var (slot, rect, _) in located.Slots)
                if (_cache.TryGet(strip, rect, out var text)) texts[slot] = text;
        }

        Texts = texts;
        var visible = string.Join(",", texts.Keys.Order());
        if (visible != _visible)
        {
            _visible = visible;
            _sameSlotsFor.Restart();
        }
        var certain = located.Complete && _sameSlotsFor.Elapsed >= Settle;

        // Matching names against the whole database is only worth doing when something differs.
        var state = $"{profile.GetHashCode()}|{certain}|{string.Join(";", texts.OrderBy(t => t.Key))}|{string.Join(",", profile.Slots)}";
        var shown = Enumerable.Range(0, Profile.SlotCount).Select(i => texts.GetValueOrDefault(i, "")).ToArray();
        if (state == _assigned && !waitForText) return new ScanResult(shown, texts.Count, 0, false);

        var candidates = MoveMatcher.Candidates(profile, database);
        var changed = HotbarAssigner.Apply(profile, texts, candidates, certain);
        _assigned = changed ? "" : state;
        var matched = texts.Values.Count(t => MoveMatcher.Match(t, candidates) is not null);
        return new ScanResult(shown, texts.Count, matched, changed);
    }

    private static bool Moved(Int32Rect a, Int32Rect b) =>
        Math.Abs(a.X + a.Width / 2 - (b.X + b.Width / 2)) > 5 || Math.Abs(a.Y + a.Height / 2 - (b.Y + b.Height / 2)) > 5 ||
        Math.Abs(a.Width - b.Width) > 3 || Math.Abs(a.Height - b.Height) > 3;

    private static bool Overlaps(Int32Rect a, Int32Rect b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    private Task ReadAsync(BitmapSource strip, List<Int32Rect> rects, List<Move> candidates) =>
        _cache.ReadAllAsync(strip, rects, t => MoveMatcher.Match(t, candidates) is not null || AlsoKnown?.Invoke(t) == true,
            "hotbar");
}
