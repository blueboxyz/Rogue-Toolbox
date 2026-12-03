using System.IO;
using System.Text.Json;

namespace RogueToolbox;

public class MoveDatabase
{
    private readonly Dictionary<string, MoveInfo> _byName;

    public MoveDatabase(IEnumerable<MoveInfo> moves) =>
        _byName = moves.ToDictionary(m => m.Name, StringComparer.OrdinalIgnoreCase);

    public IEnumerable<string> Names => _byName.Values.Select(m => m.Name);

    /// <summary>Set while the player is in Khei, where some moves behave differently.</summary>
    public bool Khei { get; set; }

    public MoveInfo? Find(string name)
    {
        var info = _byName.GetValueOrDefault(name.Trim());
        return Khei ? info?.InKhei() : info;
    }

    /// <summary>Reads moves.json next to the program. On failure the database is empty and says why.</summary>
    public static MoveDatabase Load(out string? warning)
    {
        warning = null;
        try
        {
            var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "moves.json"));
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip };
            return new MoveDatabase(JsonSerializer.Deserialize<List<MoveInfo>>(json, options) ?? []);
        }
        catch (Exception ex) when (ex is IOException or JsonException or ArgumentException)
        {
            warning = "The move database (moves.json) could not be read: " + ex.Message;
            return new MoveDatabase([]);
        }
    }
}
