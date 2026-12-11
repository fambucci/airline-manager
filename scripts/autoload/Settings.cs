using Godot;

namespace AirlineManager;

/// <summary>Player settings, kept in user://settings.cfg.</summary>
public static class Settings
{
    const string File = "user://settings.cfg";
    public static bool Fullscreen;
    public static double UiScale = 1.0;
    /// <summary>"turn", "year" or "off".</summary>
    public static string Autosave = "turn";
    public static bool VSync = true;

    public static void Load()
    {
        var c = new ConfigFile();
        if (c.Load(File) != Error.Ok) return;
        Fullscreen = (bool)c.GetValue("display", "fullscreen", Fullscreen);
        UiScale = (double)c.GetValue("display", "ui_scale", UiScale);
        VSync = (bool)c.GetValue("display", "vsync", VSync);
        Autosave = (string)c.GetValue("game", "autosave", Autosave);
    }

    public static void Save()
    {
        var c = new ConfigFile();
        c.SetValue("display", "fullscreen", Fullscreen);
        c.SetValue("display", "ui_scale", UiScale);
        c.SetValue("display", "vsync", VSync);
        c.SetValue("game", "autosave", Autosave);
        c.Save(File);
    }

    public static void Apply(SceneTree tree)
    {
        if (DisplayServer.GetName() == "headless") return;
        DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        tree.Root.ContentScaleFactor = (float)UiScale;
    }
}
