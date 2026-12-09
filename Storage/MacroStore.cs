using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RogueToolbox;

/// <summary>Your macros and their settings, in their own file.</summary>
public class MacroStore
{
    /// <summary>Off until you turn it on: this is the only part of the app that presses anything.</summary>
    public bool Enabled { get; set; }

    public MacroKey InventoryKey { get; set; } = new(MacroKeys.Backquote, false);
    public MacroKey ShiftLockKey { get; set; } = new(MacroKeys.LeftShift, false);

    /// <summary>Roblox's key for UI navigation, which menuing presses.</summary>
    public MacroKey UiKey { get; set; } = new(MacroKeys.Backslash, false);

    /// <summary>The day farm's settings.</summary>
    public FarmSettings Farm { get; set; } = new();
    public QuizSettings Quiz { get; set; } = new();

    /// <summary>The potion maker's recipes and choices.</summary>
    public PotionSettings Potions { get; set; } = new();

    /// <summary>The auto blacksmith's recipes and choices, kept the same way.</summary>
    public PotionSettings Smithing { get; set; } = new();

    public int StepDelayMs { get; set; } = 20;

    /// <summary>Which defaults the file has been brought up to, so that each change is made only once.</summary>
    public int Defaults { get; set; }
    public List<Macro> Macros { get; set; } = [];

    /// <summary>Has its own switch: it works with the macros off.</summary>
    public ClickerSettings Clicker { get; set; } = new();

    /// <summary>Running in any direction and while blocking: their own switches too.</summary>
    public RunSettings Running { get; set; } = new();

    public ShieldSettings Shield { get; set; } = new();

    public BackfireSettings Backfire { get; set; } = new();

    public BardSettings Bard { get; set; } = new();

    /// <summary>A key that presses the game's Menu button. It works with the macros off.</summary>
    public MenuSettings Menu { get; set; } = new();

    /// <summary>A key that brings the app's window to the front, from any program. F8 to begin with.</summary>
    public MacroKey FrontKey { get; set; } = new(0x42, false);

    public bool BringsToFront(MacroKey key) => FrontKey.IsSet && key == FrontKey;

    /// <summary>Why a key is taken by another of these, or null. <paramref name="except"/> is what is being set.</summary>
    public string? UsedBy(MacroKey key, object except)
    {
        if (except is not nameof(UiKey) && key == UiKey) return "That is the UI navigation key.";
        if (Macros.FirstOrDefault(m => m.Key == key && m != except) is { } macro) return $"\"{macro.Name}\" uses that key.";
        if (except is not nameof(FrontKey) && BringsToFront(key)) return "The key that brings the app forward uses that (Settings page).";
        if (except != Clicker && Clicker.Toggles(key)) return "The auto clicker's on/off key uses that.";
        if (except != Bard && Bard.HoldKey.IsSet && Bard.HoldKey == key) return "Auto bard's hold key uses that.";
        return except != Menu && Menu.Opens(key) ? "Auto menu uses that key." : null;
    }

    private static readonly string FilePath = AppFolder.File("macros.json");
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
                store = JsonSerializer.Deserialize<MacroStore>(SettingsFile.Read(FilePath), Options);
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
        store.Backfire ??= new BackfireSettings();
        store.Bard ??= new BardSettings();
        store.Bard.OffsetMs = Math.Clamp(store.Bard.OffsetMs, -300, 300);
        store.Menu ??= new MenuSettings();
        store.Farm ??= new FarmSettings();
        store.Quiz ??= new QuizSettings();
        store.Quiz.Rounds = Math.Clamp(store.Quiz.Rounds, QuizSettings.FewestRounds, QuizSettings.MostRounds);
        store.Quiz.Webhook ??= "";
        store.Farm.Webhook ??= "";
        store.Farm.MenuWaitSeconds = Math.Clamp(store.Farm.MenuWaitSeconds, FarmSettings.ShortestWait, FarmSettings.LongestWait);
        store.Potions ??= new PotionSettings();
        store.Smithing ??= new PotionSettings();
        foreach (var craft in new[] { store.Potions, store.Smithing })
        {
            craft.Recipes ??= "";
            craft.Chosen ??= "";
            craft.Amount = Math.Clamp(craft.Amount, 1, PotionSettings.MostPotions);
            craft.ClickPauseMs = Math.Clamp(craft.ClickPauseMs, PotionSettings.ShortestPause, PotionSettings.LongestPause);
        }
        if (!store.UiKey.IsSet) store.UiKey = new MacroKey(MacroKeys.Backslash, false);
        store.Shield.Upgrade();
        store.Upgrade();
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

    /// <summary>The old 40 ms pause between steps moves on to 20. A 40 you set afterwards stays.</summary>
    public void Upgrade()
    {
        if (Defaults < 1 && StepDelayMs == 40) StepDelayMs = 20;
        if (Defaults < 2) AdoptMenuMacro();
        // The new key must not take over one you already use for something else.
        if (Defaults < 3 && (UsedBy(FrontKey, nameof(FrontKey)) is not null || FrontKey == InventoryKey || FrontKey == ShiftLockKey))
            FrontKey = default;
        // The potion maker got faster: the old pause between ingredients moves on, one of your own stays.
        if (Defaults < 4 && Potions.ClickPauseMs == 250) Potions.ClickPauseMs = new PotionSettings().ClickPauseMs;
        Defaults = 4;
    }

    // A macro that only clicked Menu is now the Auto menu setting: it keeps its key and whether it was on.
    private void AdoptMenuMacro()
    {
        if (Menu.Key.IsSet || Macros.FirstOrDefault(m => m.Key.IsSet && m.Steps is [{ Action: MacroAction.ClickMenu }]) is not { } old)
            return;
        Menu = new MenuSettings { Enabled = Enabled && old.Enabled, Key = old.Key, BlockKey = old.BlockKey };
        Macros.Remove(old);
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
