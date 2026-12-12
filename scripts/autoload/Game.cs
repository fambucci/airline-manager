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
        if (!System.IO.File.Exists(System.IO.Path.Combine(Folder("data"), "cities.json")))
        {
            // usually the .exe was started from inside the zip, or moved away from its folders
            OS.Alert("The game's \"data\" folder is missing.\n\nUnzip the whole folder first, then run AirlineManager.exe from inside it.", "Airline Manager");
            System.Environment.Exit(1);
        }
        string dataDir = Game.Folder("data");
        string modsDir = Game.Folder("mods");
        Data = GameData.Load(dataDir, modsDir);
        GD.Print($"Loaded {Data.Cities.Count} cities and {Data.Aircraft.Count} aircraft types.");
        Engine = new Engine(Data, 1); // for menus before a game starts
        Settings.Load();
        Settings.Apply(GetTree());
    }

    /// <summary>A game folder ("data", "mods/logos"): in the project when run from Godot, next to the .exe in the shared game.</summary>
    public static string Folder(string name) => OS.HasFeature("template")
        ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OS.GetExecutablePath()), name)
        : ProjectSettings.GlobalizePath("res://" + name);

    // ---------- saves ----------
    public const int Slots = 3;
    public static string SaveDirOverride;
    public static string SaveDir => SaveDirOverride ?? ProjectSettings.GlobalizePath("user://saves");
    /// <summary>Slot 0 is the autosave; 1-3 are the player's.</summary>
    public static string SlotPath(int slot) => System.IO.Path.Combine(SaveDir, slot == 0 ? "autosave.sav" : $"slot{slot}.sav");
    public static string SlotName(int slot) => slot == 0 ? "Autosave" : $"Slot {slot}";

    public string Save(int slot)
    {
        if (State == null) return "No game running";
        try { SaveGame.Write(SlotPath(slot), Engine, State, UI.Ui.Date(State.Turn)); return null; }
        catch (Exception e) { GD.PrintErr(e); return "Couldn't save: " + e.Message; }
    }

    public string Load(int slot)
    {
        var path = SlotPath(slot);
        if (!System.IO.File.Exists(path)) return "That slot is empty";
        try
        {
            var data = GameData.Load(Game.Folder("data"), Game.Folder("mods"));
            var eng = new Engine(data, 1);
            var st = SaveGame.Read(path, eng);
            Data = data; Engine = eng; State = st;
            return null;
        }
        catch (Exception e) { GD.PrintErr(e); return "Couldn't load: " + e.Message; }
    }

    /// <summary>After each turn, per the autosave setting.</summary>
    public void AutoSave()
    {
        var every = Settings.Autosave;
        if (State == null || every == "off") return;
        if (every == "year" && State.Turn % 26 != 0) return;
        Save(0);
    }

    /// <summary>Leave the running game (back to the new-game screen).</summary>
    public void ClearGame() { State = null; }

    /// <summary>New games start on 1 January 1946 (the calendar still counts from 1945).</summary>
    public const int StartTurn = 26;

    /// <summary>Start a new game. The engine is rebuilt so every game gets a fresh random sequence.</summary>
    public void NewGame(string name, string home, string preset, int seed = 0, Livery livery = null)
    {
        if (seed == 0) seed = (int)(DateTime.UtcNow.Ticks & 0x7fffffff);
        Data = GameData.Load(Game.Folder("data"), Game.Folder("mods"));
        Engine = new Engine(Data, seed);
        State = Engine.NewGame(new Engine.NewGameOptions { Name = name, Home = home, Preset = preset, Livery = livery ?? new Livery(), Turn = StartTurn });
        // on-board service is set route by route now; the old airline-wide catering level stays at standard
        Engine.Me(State).Prog.Catering = 2;
    }
}
