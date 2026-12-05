using System.Windows;
using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>Appraising your net worth: the green "+436" beside the game's silver counter.</summary>
public partial class MainWindow
{
    private readonly OverlayWindow _worthOverlay = new();   // far from the hotbar's boxes: its own window
    private readonly DispatcherTimer _worthTick = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private PriceList _prices = null!;
    private WorthWatcher _worth = null!;
    private int _worthTotal;
    private bool _appraising;

    private void SetUpWorth()
    {
        _worth = new WorthWatcher(_gameCapture, _scanner, _inventory);
        // So that an item's name is read as carefully as a move's.
        _scanner.AlsoKnown = _inventory.AlsoKnown = text => _config.Appraise && _prices.Find(text) is not null;
        Timers.SetupWorth(_config, () =>
        {
            _prices = new PriceList(_config.OwnPrices);
            SaveConfig();
        });
        _prices = new PriceList(_config.OwnPrices);
        _worthTick.Tick += async (_, _) => await AppraiseAsync();
        _worthTick.Start();
    }

    private async Task AppraiseAsync()
    {
        if (!_config.Appraise || _appraising || !GameWindow.IsFocused() || !Listening || !_scanner.HotbarVisible) return;
        _appraising = true;
        try
        {
            using var step = InputDelayLog.Doing("appraising your things");
            await _worth.LookAsync(_prices);
            var items = Appraisal.Of(_worth.Hotbar, _worth.Inventory, _prices, _config.Smith);
            _worthTotal = items.Sum(item => item.Silver);
            Timers.ShowWorth(items.Count == 0
                ? "Nothing to sell seen yet."
                : string.Join("\n", items.Select(i => $"{i.Count} × {i.Name}: {i.Silver}")) + $"\nTotal: {_worthTotal} silver");
        }
        catch (Exception ex)
        {
            _lastError = $"{ex.GetType().Name}: {ex.Message}";
            DiagnosticLog.Problem($"appraising: {_lastError}");
        }
        finally
        {
            _appraising = false;
        }
    }

    private void UpdateWorthOverlay()
    {
        if (!_config.Appraise || !GameWindow.IsFocused() || !Listening || !_scanner.HotbarVisible
            || _worth.Counter is not { } counter || _worthTotal <= 0)
        {
            _worthOverlay.Conceal();
            return;
        }
        if (_gameCapture.CopiesScreen) _worthOverlay.HideFromCapture();
        var area = GameWindow.Area();
        var canvas = new Int32Rect(area.X, area.Y + (int)counter.Y - 12, 260, 24);
        var box = new SlotBox(new Int32Rect(area.X + (int)counter.X + 6, canvas.Y, 90, canvas.Height),
            $"+{_worthTotal}", BoxStyle.Worth);
        _worthOverlay.Display([box], canvas);
    }
}
