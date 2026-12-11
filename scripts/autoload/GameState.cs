using Godot;
using AirlineManager.Sim;

namespace AirlineManager;

/// <summary>Global game state. Holds the loaded data; the simulation arrives in build stage 2.</summary>
public partial class GameState : Node
{
    public static GameState Instance { get; private set; }

    public GameData Data { get; private set; }

    public override void _Ready()
    {
        Instance = this;
        string dataDir = ProjectSettings.GlobalizePath("res://data");
        string modsDir = ProjectSettings.GlobalizePath("res://mods");
        Data = GameData.Load(dataDir, modsDir);
        GD.Print($"Loaded {Data.Cities.Count} cities and {Data.Aircraft.Count} aircraft types.");
    }
}
