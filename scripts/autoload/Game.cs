using System;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;

namespace AirlineManager;

/// <summary>Global game holder (autoload "Game"): the loaded data, the simulation engine and the running game.</summary>
public partial class Game : Node
{
    public static Game Instance { get; private set; }

    public GameData Data { get; private set; }
    public Engine Engine { get; private set; }
    public GameState State { get; private set; }

    public override void _Ready()
    {
        Instance = this;
        string dataDir = ProjectSettings.GlobalizePath("res://data");
        string modsDir = ProjectSettings.GlobalizePath("res://mods");
        Data = GameData.Load(dataDir, modsDir);
        GD.Print($"Loaded {Data.Cities.Count} cities and {Data.Aircraft.Count} aircraft types.");
        Engine = new Engine(Data, 1); // for menus before a game starts
    }

    /// <summary>Leave the running game (back to the new-game screen).</summary>
    public void ClearGame() { State = null; }

    /// <summary>Start a new game. The engine is rebuilt so every game gets a fresh random sequence.</summary>
    public void NewGame(string name, string home, string preset, int seed = 0, Livery livery = null)
    {
        if (seed == 0) seed = (int)(DateTime.UtcNow.Ticks & 0x7fffffff);
        Data = GameData.Load(ProjectSettings.GlobalizePath("res://data"), ProjectSettings.GlobalizePath("res://mods"));
        Engine = new Engine(Data, seed);
        State = Engine.NewGame(new Engine.NewGameOptions { Name = name, Home = home, Preset = preset, Livery = livery ?? new Livery() });
    }
}
