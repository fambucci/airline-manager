using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AirlineManager.Sim;

/// <summary>
/// Loads the game's data files. Plain .NET (no Godot), so the simulation can also
/// run outside the game, e.g. in the JS-vs-C# comparison tool.
/// A file in the mods folder with the same name replaces the one in data.
/// (Finer-grained mod merging comes in build stage 5.)
/// </summary>
public sealed class GameData
{
    public JsonArray Cities { get; private set; }
    public JsonArray Aircraft { get; private set; }

    public static GameData Load(string dataDir, string modsDir = null)
    {
        var d = new GameData();
        d.Cities = ReadJson(dataDir, modsDir, "cities.json").AsArray();
        d.Aircraft = ReadJson(dataDir, modsDir, "aircraft.json").AsArray();
        return d;
    }

    public static JsonNode ReadJson(string dataDir, string modsDir, string name)
    {
        string path = Path.Combine(dataDir, name);
        if (modsDir != null)
        {
            string modPath = Path.Combine(modsDir, name);
            if (File.Exists(modPath)) path = modPath;
        }
        return JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
    }
}
