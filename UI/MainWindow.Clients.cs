namespace RogueToolbox;

/// <summary>The running Roblox clients by name, and picking one for the farm or the potion maker.</summary>
public partial class MainWindow
{
    private readonly ClientNames _clientNames = new();

    private string ClientLabel(RobloxWindow window) => _clientNames.Label(window, _instanceSessions.For(window));

    private async void ShowClients()
    {
        try
        {
            ShowClientList();
            // Names are only looked up while you are in the app, where they are shown.
            if (!IsActive) return;
            await _clientNames.RefreshAsync(_instances);
            ShowClientList();
        }
        catch (Exception ex)
        {
            DiagnosticLog.Problem($"showing the Roblox clients: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private void ShowClientList()
    {
        var clients = _instances.Select(i => (i.ProcessId, ClientLabel(i))).ToList();
        Farm.Client.Show(clients);
        Quiz.Client.Show(clients);
        Potions.Client.Show(clients);
        Anvil.Client.Show(clients);
        Sharing.ShowInstances(_instances.Select(i => (i, ClientLabel(i), _instanceSessions.For(i).Description)).ToList());
    }

    /// <summary>
    /// The Roblox to run on: the picked one, or the first observed one. A picked one that was not ticked is
    /// ticked, as only ticked ones are watched.
    /// </summary>
    private RobloxWindow? ClientFor(ClientPicker picker)
    {
        var windows = RobloxWindows.List();
        if (picker.Chosen is not { } id) return windows.FirstOrDefault(w => ObservedInstances.Includes(w.ProcessId));
        var chosen = windows.FirstOrDefault(w => w.ProcessId == id);
        if (chosen is not null && !ObservedInstances.Includes(id)) ObservedInstances.Pick(ObservedInstances.Picked.Append(id));
        return chosen;
    }
}
