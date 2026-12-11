using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>A menu screen shown in the big panel on the left. Rebuilt from the game state whenever something changes.</summary>
public abstract partial class Screen : PanelContainer
{
    protected static Game G => Game.Instance;
    protected static Engine E => G.Engine;
    protected static GameState St => G.State;
    protected static Airline Me => G.Engine.Me(G.State);
    protected static Hud H => Hud.I;
    /// <summary>Which rail button lights up.</summary>
    public virtual string Key => GetType().Name;
    public virtual float PanelWidth => 760;
    /// <summary>Message shown at the top after an action ("Route saved.", or what went wrong).</summary>
    public (string text, bool ok)? Msg;

    public void Refresh()
    {
        Ui.Clear(this);
        var root = Ui.Col(0); root.SizeFlagsVertical = SizeFlags.ExpandFill;
        AddChild(root);
        try { Build(root); }
        catch (Exception e) { root.AddChild(Ui.Pad(Ui.P("Something went wrong drawing this panel: " + e.Message, 13, Ui.Bad), 20, 20, 20, 20)); GD.PrintErr(e); }
    }
    protected abstract void Build(VBoxContainer root);

    /// <summary>Do something in the game: show its error or an OK message, then redraw everything.</summary>
    protected void Act(string err, string ok = null)
    {
        Msg = err != null ? (err, false) : ok != null ? (ok, true) : null;
        H.Refresh();
    }

    /// <summary>Standard heading row: title, then extra controls, then a close button.</summary>
    protected HBoxContainer Header(VBoxContainer root, string title, string kicker = null, params Control[] extra)
    {
        var h = Ui.Row(12);
        if (kicker != null) h.AddChild(Ui.Col(2, Ui.L(kicker, 12, Ui.Muted), Ui.L(title, 26, Ui.Text, Ui.SemiBold)));
        else h.AddChild(Ui.H1(title));
        h.AddChild(Ui.Spacer());
        foreach (var c in extra) h.AddChild(c);
        var x = Ui.Btn("×", () => H.CloseScreen(), "Flat", 22); x.TooltipText = "Close"; x.CustomMinimumSize = new Vector2(36, 36);
        h.AddChild(x);
        root.AddChild(Ui.Pad(h, 20, 14, 12, 10));
        MsgLine(root);
        return h;
    }
    protected void MsgLine(VBoxContainer root)
    {
        if (Msg == null) return;
        var (t, ok) = Msg.Value;
        root.AddChild(Ui.Pad(Ui.Boxed(Ui.P(t, 13, ok ? Ui.Good : Ui.Bad), ok ? new Color("#16261c") : Ui.AlertBg, ok ? new Color("#2f5a3a") : Ui.AlertEdge, 8, 10), 20, 0, 20, 10));
    }

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 12, 1, 0));
        ClipContents = true;
    }
}

/// <summary>The game's interface over the globe: top bar, menu rail, map options, the open menu and pop-ups.</summary>
public partial class Hud : Control
{
    public static Hud I { get; private set; }
    static Game G => Game.Instance;
    static Engine E => G.Engine;
    static GameState St => G.State;

    /// <summary>The globe scene: redraws routes and turns to places.</summary>
    public Globe.GlobeScene Scene;

    Label _name, _date, _cash; Button _next; ColorRect _logo;
    VBoxContainer _rail; readonly Dictionary<string, Button> _railBtns = new();
    Control _host, _modal; PanelContainer _chip; Label _chipText;
    public Screen Current { get; private set; }
    PanelContainer _top, _mapOpts;

    // map options
    public bool ShowMyRoutes = true, ShowAllRoutes = true, ShowCityNames = true, ShowCountryNames = true;
    /// <summary>Map focus: only these routes, until the × on the chip is pressed.</summary>
    public string FocusCity; public int? FocusAirline;
    public string SelectedRouteKey; // highlighted route on the map: "airlineId:routeId"
    /// <summary>A route being planned, drawn on the map: city ids in order.</summary>
    public List<string> Draft;
    public string DraftKey => Draft == null ? "" : string.Join(",", Draft);

    public static readonly (string key, string label, Func<Screen> make)[] Menus =
    {
        ("routes", "Routes", () => new RoutesScreen()),
        ("timetable", "Timetable", () => new TimetableScreen()),
        ("fleet", "Fleet", () => new FleetScreen()),
        ("finance", "Finance", () => new FinanceScreen()),
        ("company", "Company", () => new CompanyScreen()),
        ("airlines", "Airlines", () => new AirlinesScreen()),
        ("news", "News", () => new NewsScreen()),
    };

    public override void _Ready()
    {
        I = this;
        Theme = Ui.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        // top bar
        _top = new PanelContainer();
        _top.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 12, 1, 8, 14));
        _top.AnchorLeft = 0; _top.AnchorRight = 1; _top.AnchorTop = 0; _top.AnchorBottom = 0;
        _top.OffsetLeft = 16; _top.OffsetRight = -16; _top.OffsetTop = 16; _top.OffsetBottom = 72;
        var bar = Ui.Row(14);
        _logo = new ColorRect { CustomMinimumSize = new Vector2(28, 28), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _name = Ui.L("", 16, Ui.Text, Ui.SemiBold);
        _date = Ui.L("", 16, Ui.Text, Ui.SemiBold);
        _cash = Ui.L("", 16, Ui.Text, Ui.SemiBold);
        var cashBox = Ui.Boxed(Ui.Row(6, Ui.L("$", 16, Ui.Accent, Ui.SemiBold), _cash), Ui.Inset, Ui.Line2, 8, 0);
        ((StyleBoxFlat)cashBox.GetThemeStylebox("panel")).ContentMarginLeft = 12; ((StyleBoxFlat)cashBox.GetThemeStylebox("panel")).ContentMarginRight = 12;
        cashBox.TooltipText = "Cash";
        _next = Ui.Btn("Next turn  ▸", NextTurn, "Primary", 15);
        _next.TooltipText = "Fly the next two weeks";
        bar.AddChild(_logo); bar.AddChild(_name); bar.AddChild(Ui.Spacer()); bar.AddChild(_date); bar.AddChild(cashBox); bar.AddChild(_next);
        _top.AddChild(bar);
        AddChild(_top);

        // menu rail
        var railPanel = new PanelContainer();
        railPanel.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 12, 1, 8, 6));
        railPanel.Position = new Vector2(16, 88);
        _rail = Ui.Col(2);
        foreach (var (key, label, make) in Menus)
        {
            var b = Ui.Btn(label, () => Toggle(key, make), "Flat", 13);
            b.CustomMinimumSize = new Vector2(92, 40); b.Alignment = HorizontalAlignment.Left;
            _railBtns[key] = b; _rail.AddChild(b);
        }
        railPanel.AddChild(_rail);
        AddChild(railPanel);

        // map options, bottom right
        _mapOpts = new PanelContainer();
        _mapOpts.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 12, 1, 10, 14));
        var mo = Ui.Col(2, Ui.Caps("Map"));
        mo.AddChild(Opt("My routes", ShowMyRoutes, v => { ShowMyRoutes = v; Scene?.RedrawRoutes(); }));
        mo.AddChild(Opt("All airlines' routes", ShowAllRoutes, v => { ShowAllRoutes = v; Scene?.RedrawRoutes(); }));
        mo.AddChild(Opt("City names", ShowCityNames, v => { ShowCityNames = v; Scene?.MapLabelsChanged(); }));
        mo.AddChild(Opt("Country names", ShowCountryNames, v => { ShowCountryNames = v; Scene?.MapLabelsChanged(); }));
        _mapOpts.AddChild(mo);
        _mapOpts.AnchorLeft = _mapOpts.AnchorRight = _mapOpts.AnchorTop = _mapOpts.AnchorBottom = 1;
        _mapOpts.GrowHorizontal = GrowDirection.Begin; _mapOpts.GrowVertical = GrowDirection.Begin;
        _mapOpts.OffsetLeft = _mapOpts.OffsetRight = -16; _mapOpts.OffsetTop = _mapOpts.OffsetBottom = -16;
        AddChild(_mapOpts);

        // map focus chip
        _chip = new PanelContainer { Visible = false };
        _chip.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 20, 1, 4, 12));
        _chipText = Ui.L("", 13);
        var dot = new ColorRect { Color = Ui.Accent, CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var x = Ui.Btn("×", ClearFocus, "Flat", 18); x.TooltipText = "Show all routes again";
        _chip.AddChild(Ui.Row(10, dot, _chipText, x));
        AddChild(_chip);

        _host = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _host.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_host);

        _modal = new Control { Visible = false };
        _modal.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_modal);

        Refresh();
    }

    CheckButton Opt(string text, bool on, Action<bool> set)
    {
        var c = new CheckButton { Text = text, ButtonPressed = on, FocusMode = FocusModeEnum.None };
        c.AddThemeFontSizeOverride("font_size", 13);
        c.Toggled += v => set(v);
        return c;
    }

    /// <summary>Screen areas covered by the interface, where the map puts no names.</summary>
    public IEnumerable<Rect2> CoveredRects()
    {
        yield return _top.GetGlobalRect();
        yield return _rail.GetParent<Control>().GetGlobalRect();
        yield return _mapOpts.GetGlobalRect();
        if (Current != null) yield return Current.GetGlobalRect();
        if (_chip.Visible) yield return _chip.GetGlobalRect();
    }

    // ---------- menus ----------
    void Toggle(string key, Func<Screen> make)
    {
        if (Current != null && Current.Key == key) { CloseScreen(); return; }
        Open(make());
    }

    public void Open(Screen s)
    {
        CloseScreen(false);
        Current = s;
        _host.AddChild(s);
        s.Position = new Vector2(124, 88);
        Layout();
        Refresh();
    }

    public void CloseScreen() => CloseScreen(true);
    void CloseScreen(bool refresh)
    {
        if (Current != null) { _host.RemoveChild(Current); Current.QueueFree(); Current = null; }
        SelectedRouteKey = null; Draft = null;
        if (Scene != null) Scene.PickCity = null;
        if (refresh) Refresh();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized && IsInsideTree()) Layout();
    }

    void Layout()
    {
        if (_chip == null) return;
        var vp = GetViewportRect().Size;
        if (Current != null)
        {
            // wide screens (the route editor) may cover the map options, which then hide
            float w = Math.Min(Current.PanelWidth, Current.PanelWidth > 1150 ? vp.X - 124 - 16 : vp.X - 124 - 250);
            Current.Position = new Vector2(124, 88);
            Current.Size = new Vector2(w, vp.Y - 88 - 16);
        }
        if (_mapOpts != null) _mapOpts.Visible = Current == null || Current.Position.X + Current.Size.X < vp.X - 240;
        float chipX = Current != null ? Current.Position.X + Current.Size.X + 24 : 124;
        // beside the open screen when there's room, otherwise centred in the top bar
        var cs = _chip.GetCombinedMinimumSize();
        _chip.Size = cs;
        _chip.Position = chipX + cs.X <= vp.X - 16 ? new Vector2(chipX, 88) : new Vector2((vp.X - cs.X) / 2, 16 + (56 - cs.Y) / 2);
    }

    // ---------- map focus ----------
    public void FocusOnCity(string id) { FocusCity = id; FocusAirline = null; Refresh(); }
    public void FocusOnAirline(int id) { FocusAirline = id; FocusCity = null; Refresh(); }
    public void ClearFocus() { FocusCity = null; FocusAirline = null; Refresh(); }

    // ---------- turns ----------
    bool _busy;
    public async void NextTurn()
    {
        if (_busy || St == null) return;
        if (St.Over != null) { ShowGameOver(); return; }
        _busy = true; _next.Disabled = true; _next.Text = "Flying…";
        var newsBefore = St.News.Count > 0 ? St.News[0] : null;
        double cashBefore = E.Me(St).Cash;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        TurnReport rep = null;
        try { rep = E.EndTurn(St); }
        catch (Exception e) { GD.PrintErr(e); }
        if (rep != null) G.AutoSave();
        _busy = false; _next.Disabled = false; _next.Text = "Next turn  ▸";
        Refresh();
        if (St.Over != null) ShowGameOver();
        else if (rep != null) ShowModal(new TurnPopup(rep, newsBefore, cashBefore));
    }

    void ShowGameOver()
    {
        var me = E.Me(St);
        var body = Ui.Col(12, Ui.H1(St.Over.Kind == "bankrupt" ? "Bankrupt" : "The end: 2030"),
            Ui.P(St.Over.Kind == "bankrupt" ? $"{me.Name} went bankrupt on {Ui.Date(St.Over.Turn)}." : $"{me.Name} flew from 1945 to the end of 2030."),
            Ui.Row(12, Ui.Btn("New airline", () => { CloseModal(); Scene.ShowStart(); }, "Primary")));
        var p = Ui.Boxed(body, Ui.Panel, Ui.Border, 12, 24); p.CustomMinimumSize = new Vector2(480, 0);
        ShowModal(p);
    }

    // ---------- pop-ups ----------
    public void ShowModal(Control content)
    {
        Ui.Clear(_modal);
        var dim = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.55f) };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _modal.AddChild(dim);
        var center = new CenterContainer(); center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        center.AddChild(content);
        _modal.AddChild(center);
        _modal.Visible = true;
    }
    public void CloseModal() { _modal.Visible = false; Ui.Clear(_modal); Refresh(); }
    public bool ModalOpen => _modal.Visible || IsInstanceValid(_menu);

    GameMenu _menu;
    public void OpenMenu()
    {
        if (IsInstanceValid(_menu)) return;
        _menu = new GameMenu { OnLoaded = () => Scene?.GameLoaded() };
        AddChild(_menu);
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey k && k.Pressed && k.Keycode == Key.Escape)
        {
            if (_modal.Visible) CloseModal(); else if (Current != null) CloseScreen(); else OpenMenu();
            GetViewport().SetInputAsHandled();
        }
    }

    // ---------- redraw ----------
    public void Refresh()
    {
        if (St == null) return;
        var me = E.Me(St);
        _name.Text = me.Name;
        _logo.Color = Ui.AirlineColour(me);
        _date.Text = Ui.Date(St.Turn);
        _cash.Text = Math.Round(E.Nominal(me.Cash, Ui.Yf)).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        _cash.AddThemeColorOverride("font_color", me.Cash < 0 ? Ui.Bad : Ui.Text);
        _next.Disabled = _busy || St.Over != null;
        foreach (var (k, b) in _railBtns)
        {
            bool on = Current != null && Current.Key == k;
            b.AddThemeColorOverride("font_color", on ? Ui.Accent : Ui.Text2);
            b.AddThemeFontOverride("font", on ? Ui.SemiBold : Ui.Medium);
            var sb = on ? Ui.Box(Ui.AccentDark, Ui.AccentDark, 8, 0, 6, 10) : new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), ContentMarginLeft = 10, ContentMarginRight = 10 };
            b.AddThemeStyleboxOverride("normal", sb); b.AddThemeStyleboxOverride("hover", on ? sb : Ui.Box(Ui.Hover, Ui.Hover, 8, 0, 6, 10)); b.AddThemeStyleboxOverride("pressed", sb);
        }
        Current?.Refresh();
        // chip
        string focus = FocusCity != null ? $"routes from {Ui.CityName(FocusCity)}" : FocusAirline != null ? $"routes of {E.Al(St, FocusAirline.Value)?.Name}" : null;
        _chip.Visible = focus != null;
        if (focus != null) { _chipText.Text = "Map shows: " + focus; Layout(); }
        Layout();
        Scene?.ShowGame();
    }
}
