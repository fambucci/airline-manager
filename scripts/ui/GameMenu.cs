using System;
using Godot;
using AirlineManager.Sim;

namespace AirlineManager.UI;

/// <summary>The Esc menu: resume, save, load, settings, leave the game, quit. Also used alone for "Load game" on the start screen.</summary>
public partial class GameMenu : Control
{
    static Game G => Game.Instance;
    enum Page { Main, Save, Load, Settings }
    Page _page;
    readonly bool _loadOnly;
    PanelContainer _box;
    string _msg; bool _ok;
    /// <summary>Called after a game is loaded.</summary>
    public Action OnLoaded;
    public Action OnClosed;

    public GameMenu(bool loadOnly = false) { _loadOnly = loadOnly; _page = loadOnly ? Page.Load : Page.Main; }

    public override void _Ready()
    {
        Theme = Ui.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.6f) };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);
        var center = new CenterContainer(); center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        _box = new PanelContainer();
        _box.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 14, 1, 22, 26));
        center.AddChild(_box);
        Build();
    }

    public void Close() { OnClosed?.Invoke(); QueueFree(); }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey k && k.Pressed && !k.Echo && k.Keycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            if (_page == Page.Main || _loadOnly) Close(); else Go(Page.Main);
        }
    }

    void Go(Page p) { _page = p; _msg = null; Build(); }

    void Build()
    {
        Ui.Clear(_box);
        var col = Ui.Col(8);
        col.CustomMinimumSize = new Vector2(_page == Page.Main ? 300 : 460, 0);
        _box.AddChild(col);
        string title = _page switch { Page.Save => "Save game", Page.Load => "Load game", Page.Settings => "Settings", _ => "Menu" };
        col.AddChild(Ui.Row(8, Ui.L(title, 22, Ui.Text, Ui.SemiBold), Ui.Spacer(),
            Ui.Btn("×", () => { if (_page == Page.Main || _loadOnly) Close(); else Go(Page.Main); }, "Flat", 20)));
        if (_msg != null) col.AddChild(Ui.L(_msg, 13, _ok ? Ui.Good : Ui.Bad));
        col.AddChild(Ui.Gap(4));
        switch (_page)
        {
            case Page.Main: MainPage(col); break;
            case Page.Save: Slots(col, true); break;
            case Page.Load: Slots(col, false); break;
            case Page.Settings: SettingsPage(col); break;
        }
    }

    Button Big(string text, Action a, string v = null)
    {
        var b = Ui.Btn(text, a, v ?? "Soft", 15);
        b.CustomMinimumSize = new Vector2(0, 42);
        return b;
    }

    void MainPage(VBoxContainer col)
    {
        col.AddChild(Big("Resume", Close, "Primary"));
        col.AddChild(Big("Save game", () => Go(Page.Save)));
        col.AddChild(Big("Load game", () => Go(Page.Load)));
        col.AddChild(Big("Settings", () => Go(Page.Settings)));
        col.AddChild(Ui.Gap(6));
        col.AddChild(Big("Exit to main menu", () => Ask("Leave this game? Anything since your last save is lost.", "Leave", () => { QueueFree(); Hud.I?.Scene?.ShowStart(); })));
        col.AddChild(Big("Quit to desktop", () => Ask("Quit the game? Anything since your last save is lost.", "Quit", () => GetTree().Quit())));
    }

    void Ask(string q, string yes, Action act)
    {
        Ui.Clear(_box);
        var col = Ui.Col(14); col.CustomMinimumSize = new Vector2(380, 0);
        col.AddChild(Ui.P(q, 15, Ui.Text));
        col.AddChild(Ui.Row(10, Ui.Spacer(), Ui.Btn("Cancel", Build), Ui.Btn(yes, act, "Primary")));
        _box.AddChild(col);
    }

    void Slots(VBoxContainer col, bool saving)
    {
        for (int slot = saving ? 1 : 0; slot <= Game.Slots; slot++)
        {
            int s = slot;
            var h = SaveGame.ReadHeader(Game.SlotPath(s));
            Control info = h == null ? Ui.L("Empty", 13, Ui.Faint)
                : Ui.Col(1, Ui.L($"{h.Airline} · {h.Date}", 14, Ui.Text, Ui.SemiBold), Ui.L($"Saved {h.Saved}", 12, Ui.Muted));
            Button act;
            if (saving)
                act = Ui.Btn(h == null ? "Save" : "Overwrite", () =>
                {
                    if (h != null) { Ask($"Overwrite {Game.SlotName(s)} ({h.Airline}, {h.Date})?", "Overwrite", () => DoSave(s)); return; }
                    DoSave(s);
                }, "Primary");
            else
            {
                act = Ui.Btn("Load", () =>
                {
                    if (G.State != null && !_loadOnly) Ask("Load this game? Anything since your last save is lost.", "Load", () => DoLoad(s));
                    else DoLoad(s);
                }, "Primary");
                act.Disabled = h == null;
            }
            var row = Ui.Row(12, Ui.L(Game.SlotName(s), 13, Ui.Muted).With(l => l.CustomMinimumSize = new Vector2(80, 0)), info, Ui.Spacer(), act);
            col.AddChild(Ui.Boxed(row, Ui.Inset, Ui.Border, 8, 10));
        }
        if (!_loadOnly) col.AddChild(Ui.Btn("Back", () => Go(Page.Main), "Flat").With(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin));
    }

    void DoSave(int s)
    {
        var err = G.Save(s);
        _msg = err ?? $"Saved to {Game.SlotName(s)}."; _ok = err == null;
        _page = Page.Save; Build();
    }

    void DoLoad(int s)
    {
        var err = G.Load(s);
        if (err != null) { _msg = err; _ok = false; _page = Page.Load; Build(); return; }
        QueueFree();
        OnLoaded?.Invoke();
    }

    void SettingsPage(VBoxContainer col)
    {
        var g = new GridContainer { Columns = 2 };
        g.AddThemeConstantOverride("h_separation", 20); g.AddThemeConstantOverride("v_separation", 12);
        col.AddChild(g);

        var fs = new OptionButton(); fs.AddItem("Window"); fs.AddItem("Full screen");
        fs.Selected = Settings.Fullscreen ? 1 : 0;
        fs.ItemSelected += v => { Settings.Fullscreen = v == 1; Changed(); };
        g.AddChild(Ui.L("Display", 14, Ui.Text2)); g.AddChild(fs);

        var scales = new[] { 0.8, 0.9, 1.0, 1.1, 1.25, 1.5 };
        var sc = new OptionButton();
        foreach (var x in scales) sc.AddItem($"{Math.Round(x * 100)}%");
        sc.Selected = Math.Max(0, Array.FindIndex(scales, x => Math.Abs(x - Settings.UiScale) < 0.01));
        sc.ItemSelected += v => { Settings.UiScale = scales[v]; Changed(); };
        g.AddChild(Ui.L("Interface size", 14, Ui.Text2)); g.AddChild(sc);

        var vs = new OptionButton(); vs.AddItem("On"); vs.AddItem("Off");
        vs.Selected = Settings.VSync ? 0 : 1;
        vs.ItemSelected += v => { Settings.VSync = v == 0; Changed(); };
        g.AddChild(Ui.L("V-sync", 14, Ui.Text2)); g.AddChild(vs);

        var keys = new[] { "turn", "year", "off" };
        var au = new OptionButton(); au.AddItem("Every turn"); au.AddItem("Every year"); au.AddItem("Off");
        au.Selected = Math.Max(0, Array.IndexOf(keys, Settings.Autosave));
        au.ItemSelected += v => { Settings.Autosave = keys[v]; Changed(); };
        g.AddChild(Ui.L("Autosave", 14, Ui.Text2)); g.AddChild(au);

        col.AddChild(Ui.Gap(6));
        col.AddChild(Ui.Btn("Back", () => Go(Page.Main), "Flat").With(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin));
    }

    void Changed() { Settings.Save(); Settings.Apply(GetTree()); }
}
