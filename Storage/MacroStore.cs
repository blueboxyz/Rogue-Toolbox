using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RogueHelper;

/// <summary>Your macros and their settings, in their own file.</summary>
public class MacroStore
{
    /// <summary>Off until you turn it on: this is the only part of the app that presses anything.</summary>
    public bool Enabled { get; set; }

    public MacroKey InventoryKey { get; set; } = new(MacroKeys.Backquote, false);
    public MacroKey ShiftLockKey { get; set; } = new(MacroKeys.LeftShift, false);
    public int StepDelayMs { get; set; } = 40;
    public List<Macro> Macros { get; set; } = [];

    /// <summary>Has its own switch: it works with the macros off.</summary>
    public ClickerSettings Clicker { get; set; } = new();

    /// <summary>Running in any direction and while blocking: their own switches too.</summary>
    public RunSettings Running { get; set; } = new();

    public ShieldSettings Shield { get; set; } = new();

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RogueHelper", "macros.json");
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Loads the macros. An unreadable file is kept aside, never silently overwritten.</summary>
    public static MacroStore Load(out string? warning)
    {
        warning = null;
        MacroStore? store = null;
        if (File.Exists(FilePath))
        {
            try
            {
                store = JsonSerializer.Deserialize<MacroStore>(File.ReadAllText(FilePath), Options);
            }
            catch (JsonException)
            {
                var backup = FilePath + $".broken-{DateTime.Now:yyyyMMdd-HHmmss}";
                File.Move(FilePath, backup);
                warning = $"The macros file could not be read. It was saved as {Path.GetFileName(backup)}.";
            }
        }

        store ??= new MacroStore();
        store.Macros ??= [];
        store.Clicker ??= new ClickerSettings();
        store.Running ??= new RunSettings();
        store.Shield ??= new ShieldSettings();
        store.Shield.DelayMs = Math.Clamp(store.Shield.DelayMs, 0, 2000);
        store.Shield.HoldMs = Math.Clamp(store.Shield.HoldMs, 50, 3000);
        store.Running.ChargeEveryMs = Math.Clamp(store.Running.ChargeEveryMs, 40, 1000);
        store.Running.DoubleTapMs = Math.Clamp(store.Running.DoubleTapMs, 80, 600);
        store.Clicker.ClicksPerSecond = Math.Clamp(store.Clicker.ClicksPerSecond, ClickerSettings.Slowest, ClickerSettings.Fastest);
        store.Clicker.HoldMs = Math.Clamp(store.Clicker.HoldMs, 0, ClickerSettings.LongestHold);
        store.StepDelayMs = Math.Clamp(store.StepDelayMs, 10, 500);
        foreach (var macro in store.Macros)
        {
            macro.Steps ??= [];
            foreach (var step in macro.Steps) step.Value ??= "";
        }
        return store;
    }

    private const int BackupsKept = 20;
    private bool _backedUp;

    // A copy of the file as it was: before this run first changes it, and before any save that drops a macro.
    private void BackUp()
    {
        if (!File.Exists(FilePath)) return;
        int before;
        try { before = JsonSerializer.Deserialize<MacroStore>(File.ReadAllText(FilePath), Options)?.Macros?.Count ?? 0; }
        catch (JsonException) { before = int.MaxValue; }
        if (_backedUp && before <= Macros.Count) return;

        var folder = Path.Combine(Path.GetDirectoryName(FilePath)!, "macro-backups");
        Directory.CreateDirectory(folder);
        File.Copy(FilePath, Path.Combine(folder, $"macros-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json"), overwrite: true);
        _backedUp = true;
        foreach (var old in Directory.GetFiles(folder, "macros-*.json").OrderDescending().Skip(BackupsKept)) File.Delete(old);
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        BackUp();
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Options));
        File.Move(temp, FilePath, overwrite: true);
    }
}
