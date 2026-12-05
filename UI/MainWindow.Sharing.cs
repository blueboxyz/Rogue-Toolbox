using System.Windows;
using System.Windows.Threading;
using RogueToolbox.Sharing;

namespace RogueToolbox;

/// <summary>Which Roblox instances are observed, and sharing health with other players.</summary>
public partial class MainWindow
{
    private readonly InstanceSessions _instanceSessions = new();
    private readonly OverlayWindow _allyOverlay = new();
    private readonly HealthReader _healthReader = new();
    private readonly DispatcherTimer _shareTimer = new();
    private readonly DispatcherTimer _instanceTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private HealthShare _share = null!;
    private ShareClient? _shareClient;
    private List<RobloxWindow> _instances = [];
    private int _playing;          // the observed instance last in front
    private string _shareProblem = "";
    private bool _listingInstances;

    private void SetUpSharing()
    {
        Sharing.Setup(_config.Share, () =>
        {
            SaveConfig();
            ApplySharing();
        }, () =>
        {
            SetShareInterval();
            SaveConfig();
        });
        SetShareInterval();
        _share = new HealthShare(_healthReader.ReadAsync,
            update => _shareClient?.SendAsync(update) ?? Task.FromResult(new ShareResult(null, "off")));
        _shareTimer.Tick += (_, _) =>
        {
            using (InputDelayLog.Doing("sharing health")) _ = ShareTickAsync();
        };
        _instanceTimer.Tick += (_, _) => RefreshInstances();
        Loaded += (_, _) =>
        {
            RefreshInstances();
            _instanceTimer.Start();
            ApplySharing();
        };
        Closed += (_, _) =>
        {
            _shareTimer.Stop();
            _instanceTimer.Stop();
            _shareClient?.Dispose();
            _healthReader.Dispose();
            _allyOverlay.Close();
        };
    }

    private void SetShareInterval() => _shareTimer.Interval = TimeSpan.FromSeconds(1 / _config.Share.UpdatesPerSecond);

    private async void RefreshInstances()
    {
        if (_listingInstances) return;
        _listingInstances = true;
        try
        {
            // Asking Windows for the processes and their windows takes a while: not on the window's thread.
            _instances = await Task.Run(RobloxWindows.List);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            DiagnosticLog.Problem($"listing Roblox windows: {ex.GetType().Name}: {ex.Message}");
            return;
        }
        finally
        {
            _listingInstances = false;
        }
        using var step = InputDelayLog.Doing("showing the Roblox windows");
        // A picked instance that has closed is forgotten; with none left, all are observed again.
        var picked = ObservedInstances.Picked;
        if (picked.Count > 0) ObservedInstances.Pick(picked.Where(id => _instances.Any(i => i.ProcessId == id)));
        _instanceSessions.KeepOnly(_instances.Select(i => i.ProcessId));
        ShowClients();
    }

    /// <summary>With more than one Roblox open, the newest log may be another one's: follow the one in front.</summary>
    private void ChooseSession()
    {
        var focused = GameWindow.FocusedInstance();
        if (focused != 0) _playing = focused;
        _newestSession.Refresh();
        _session = _instances.Count > 1 && _instances.FirstOrDefault(i => i.ProcessId == _playing) is { } window
            ? _instanceSessions.For(window)
            : _newestSession;
    }

    /// <summary>Starts or stops sharing to match the settings.</summary>
    private void ApplySharing()
    {
        _shareTimer.Stop();
        _shareClient?.Dispose();
        _shareClient = null;
        _share.Clear();
        _healthReader.Keep([]);
        var settings = _config.Share;
        if (!settings.Enabled) _shareProblem = "Sharing is off.";
        else if (!ShareClient.TryAddress(settings.Server, out var address)) _shareProblem = "Give the server's https address.";
        else if (settings.Code.Trim().Length < ShareKeys.ShortestCode)
            _shareProblem = $"Give a room code of at least {ShareKeys.ShortestCode} characters, the same as your friends'.";
        else
        {
            _shareProblem = "";
            _shareClient = new ShareClient(address, settings.Password);
            _shareTimer.Start();
        }
        Sharing.ShowStatus(_shareProblem.Length > 0 ? _shareProblem : "Connecting...");
        if (_macros is not null) ShowSwitches();
    }

    private async Task ShareTickAsync()
    {
        try
        {
            var sharing = new List<SharingInstance>();
            foreach (var window in _instances.Where(i => ObservedInstances.Includes(i.ProcessId)))
            {
                var session = _instanceSessions.For(window);
                // With one Roblox open its log is the newest, should matching by start time ever fail.
                if (session.Server is null && _instances.Count == 1) session = _newestSession;
                session.Chosen = _config.ChosenPlace;
                if (session.Server is { } server && session.Place is { } place && RogueLineage.IsPlayable(place))
                    sharing.Add(new SharingInstance(window, server));
            }
            _healthReader.Keep(sharing.Select(s => s.Window.Handle));
            var name = _config.Share.Name.Trim() is { Length: > 0 } own ? own : "Player";
            await _share.TickAsync(sharing, _config.Share.Code, name, () => _clock.Elapsed);
            if (_shareClient is null) return;   // switched off while waiting
            Sharing.ShowStatus(sharing.Count == 0
                ? "No observed Roblox is in Gaia or Khei."
                : string.Join("\n", sharing.Select(s => $"{ClientLabel(s.Window)}: {_share.Describe(s.Window.ProcessId, _clock.Elapsed)}")));
        }
        catch (Exception ex)
        {
            Sharing.ShowStatus("Sharing failed: " + ex.Message);
            _lastError = $"{ex.GetType().Name}: {ex.Message}";
        }
    }

    private void UpdateAllyOverlay()
    {
        var focused = GameWindow.FocusedInstance();
        if (focused != 0) _playing = focused;
        if (_shareClient is null || focused == 0 || !Listening)
        {
            _allyOverlay.Conceal();
            return;
        }
        if (_gameCapture.CopiesScreen) _allyOverlay.HideFromCapture();
        var area = GameWindow.Area();
        var scale = UiScale * _config.Sizes.Allies / 100.0;
        var boxes = AllyBoxes.Build(_share.OthersFor(focused, _clock.Elapsed), area, scale);
        _allyOverlay.Display(boxes, AllyBoxes.Canvas(area, scale));
    }
}
