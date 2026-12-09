using System.IO;
using System.Text.Json;

namespace RogueToolbox;

public class Config
{
    public List<Profile> Profiles { get; set; } = [];
    public int SelectedProfile { get; set; }
    public BarLayout Bar { get; set; } = new();
    public bool OnlyInRoblox { get; set; } = true;

    /// <summary>Gaia or Khei ticked by hand, overruling the detection. Null: detect.</summary>
    public long? ChosenPlace { get; set; }

    // Optional and off to begin with: these are guesses from key presses and clicks.
    public bool DodgeTimers { get; set; }
    public bool M2Timers { get; set; }
    public bool PerfectBlockTimer { get; set; }

    /// <summary>The frame and the equipped spell's casting ranges drawn on the mana bar.</summary>
    public bool ManaMarks { get; set; } = true;

    /// <summary>Write the seconds left on the bars.</summary>
    public bool ShowSeconds { get; set; }

    // Which of the tracked timers are drawn.
    public bool CooldownTimers { get; set; } = true;
    public bool SnapTimers { get; set; } = true;
    public bool OneSnapTimer { get; set; }

    /// <summary>Where the row of movement and snap tags sits, in percent of the game window across and down.</summary>
    public double TagRowX { get; set; } = OverlayBoxes.UsualRowX;
    public double TagRowY { get; set; } = OverlayBoxes.UsualRowY;

    /// <summary>Guess a cooldown for snaps that have no known one.</summary>
    public bool AssumeSnapCooldown { get; set; }
    public double AssumedSnapSeconds { get; set; } = 5;

    /// <summary>The app window in dark instead of plain. The overlay on the game is not affected.</summary>
    public bool DarkTheme { get; set; }

    /// <summary>The app window stays above other windows, the game included.</summary>
    public bool KeepOnTop { get; set; } = true;

    public ShareSettings Share { get; set; } = new();

    public UiSizes Sizes { get; set; } = new();

    /// <summary>Show what your things would sell for beside the silver counter.</summary>
    public bool Appraise { get; set; }
    public SmithRank Smith { get; set; }

    /// <summary>Your own sell prices, one "Name: silver" to a line.</summary>
    public string OwnPrices { get; set; } = "";

    private static readonly string FilePath = AppFolder.File("config.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>Loads the config. An unreadable file is kept aside, never silently overwritten.</summary>
    public static Config Load(out string? warning)
    {
        warning = null;
        Config? config = null;
        if (File.Exists(FilePath))
        {
            try
            {
                config = JsonSerializer.Deserialize<Config>(SettingsFile.Read(FilePath), Options);
            }
            catch (JsonException)
            {
                var backup = FilePath + $".broken-{DateTime.Now:yyyyMMdd-HHmmss}";
                File.Move(FilePath, backup);
                warning = $"The settings file could not be read. It was saved as {Path.GetFileName(backup)}.";
            }
        }

        config ??= new Config();
        config.Bar ??= new BarLayout();
        config.Share ??= new ShareSettings();
        config.Share.Clamp();
        config.TagRowX = double.IsFinite(config.TagRowX) ? Math.Clamp(config.TagRowX, 0, 100) : OverlayBoxes.UsualRowX;
        config.TagRowY = double.IsFinite(config.TagRowY) ? Math.Clamp(config.TagRowY, 0, 100) : OverlayBoxes.UsualRowY;
        config.Sizes ??= new UiSizes();
        config.Sizes.Clamp();
        config.OwnPrices ??= "";
        if (string.IsNullOrWhiteSpace(config.Share.Server)) config.Share.Server = ShareSettings.PublicServer;
        config.Profiles ??= [];
        if (config.Profiles.Count == 0) config.Profiles.Add(new Profile());
        foreach (var profile in config.Profiles)
        {
            var slots = profile.Slots ?? [];
            Array.Resize(ref slots, Profile.SlotCount);
            profile.Slots = slots;
        }
        config.SelectedProfile = Math.Clamp(config.SelectedProfile, 0, config.Profiles.Count - 1);
        return config;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Options));
        File.Move(temp, FilePath, overwrite: true);
    }
}
