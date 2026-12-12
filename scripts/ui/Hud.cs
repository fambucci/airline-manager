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
        // keep every list where it was scrolled to
        var keep = Scrolls(this).Select(sc => (sc.ScrollVertical, sc.ScrollHorizontal)).ToList();
        Ui.Clear(this);
        var root = Ui.Col(0); root.SizeFlagsVertical = SizeFlags.ExpandFill;
        AddChild(root);
        try { Build(root); }
        catch (Exception e) { root.AddChild(Ui.Pad(Ui.P("Something went wrong drawing this panel: " + e.Message, 13, Ui.Bad), 20, 20, 20, 20)); GD.PrintErr(e); }
        if (keep.Count == 0 || keep.All(k => k.Item1 == 0 && k.Item2 == 0)) return;
        void Restore()
        {
            var now = Scrolls(this);
            for (int i = 0; i < now.Count && i < keep.Count; i++) { now[i].ScrollVertical = keep[i].Item1; now[i].ScrollHorizontal = keep[i].Item2; }
        }
        Restore();
        // the lists only know their full height once laid out
        GetTree().ProcessFrame += Once;
        void Once() { GetTree().ProcessFrame -= Once; if (IsInstanceValid(this)) Restore(); }
    }

    static List<ScrollContainer> Scrolls(Node n)
    {
        var list = new List<ScrollContainer>();
        void Walk(Node x) { foreach (var c in x.GetChildren()) { if (c.IsQueuedForDeletion()) continue; if (c is ScrollContainer sc) list.Add(sc); Walk(c); } }
        Walk(n);
        return list;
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
        if (kicker != null) h.AddChild(Ui.Col(0, Ui.L(kicker, 11, Ui.Muted), Ui.L(title, 21, Ui.Text, Ui.SemiBold)));
        else h.AddChild(Ui.H1(title));
        h.AddChild(Ui.Spacer());
        foreach (var c in extra) h.AddChild(c);
        var x = Ui.Btn("×", () => H.CloseScreen(), "Flat", 20); x.TooltipText = "Close"; x.CustomMinimumSize = new Vector2(30, 30);
        h.AddChild(x);
        root.AddChild(Ui.Pad(h, 16, 10, 10, 6));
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

    Label _name, _date, _cash; Button _next, _more; LogoView _logo; PopupMenu _skipMenu;
    static readonly (int n, string label)[] Skips = { (2, "1 month"), (6, "3 months"), (13, "6 months"), (26, "1 year") };
    VBoxContainer _rail; readonly Dictionary<string, Button> _railBtns = new();
    Control _host, _modal; PanelContainer _chip; Label _chipText;
    public Screen Current { get; private set; }
    PanelContainer _top, _mapOpts; VBoxContainer _mapBtns;

    // map options
    public bool ShowMyRoutes = true, ShowAllRoutes = true, ShowCityNames = true, ShowCountryNames = true, ColourByBloc;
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
        ("group", "Group", () => new GroupScreen()),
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
        _top.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 10, 1, 5, 12));
        _top.AnchorLeft = 0; _top.AnchorRight = 1; _top.AnchorTop = 0; _top.AnchorBottom = 0;
        _top.OffsetLeft = 12; _top.OffsetRight = -12; _top.OffsetTop = 12; _top.OffsetBottom = 58;
        var bar = Ui.Row(14);
        _logo = new LogoView { CustomMinimumSize = new Vector2(30, 30), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _name = Ui.L("", 15, Ui.Text, Ui.SemiBold);
        _date = Ui.L("", 15, Ui.Text, Ui.SemiBold);
        _cash = Ui.L("", 15, Ui.Text, Ui.SemiBold);
        var cashBox = Ui.Boxed(Ui.Row(6, Ui.L("$", 15, Ui.Accent, Ui.SemiBold), _cash), Ui.Inset, Ui.Line2, 8, 0);
        ((StyleBoxFlat)cashBox.GetThemeStylebox("panel")).ContentMarginLeft = 12; ((StyleBoxFlat)cashBox.GetThemeStylebox("panel")).ContentMarginRight = 12;
        _next = Ui.Btn("Next turn  ▸", NextTurn, "Primary", 14);
        _more = Ui.Btn("▾", ShowSkipMenu, "Primary", 14); _more.TooltipText = "Several turns";
        _skipMenu = new PopupMenu();
        foreach (var (n, label) in Skips) _skipMenu.AddItem(label);
        _skipMenu.IndexPressed += i => NextTurns(Skips[(int)i].n);
        AddChild(_skipMenu);
        bar.AddChild(_logo); bar.AddChild(_name); bar.AddChild(Ui.Spacer()); bar.AddChild(_date); bar.AddChild(cashBox); bar.AddChild(Ui.Row(2, _next, _more));
        _top.AddChild(bar);
        AddChild(_top);

        // menu rail
        var railPanel = new PanelContainer();
        railPanel.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 10, 1, 6, 5));
        railPanel.Position = new Vector2(12, TopY);
        _rail = Ui.Col(2);
        foreach (var (key, label, make) in Menus)
        {
            var b = Ui.Btn(label, () => Toggle(key, make), "Flat", 13);
            b.CustomMinimumSize = new Vector2(88, 32); b.Alignment = HorizontalAlignment.Left;
            _railBtns[key] = b; _rail.AddChild(b);
        }
        railPanel.AddChild(_rail);
        AddChild(railPanel);

        // bottom right: back to the globe, and a small gear for the map settings
        _mapOpts = new PanelContainer { Visible = false };
        _mapOpts.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 10, 1, 6, 10));
        var mo = Ui.Col(0);
        mo.AddChild(Opt("My routes", ShowMyRoutes, v => { ShowMyRoutes = v; Scene?.RedrawRoutes(); }));
        mo.AddChild(Opt("Other airlines' routes", ShowAllRoutes, v => { ShowAllRoutes = v; Scene?.RedrawRoutes(); }));
        mo.AddChild(Opt("City names", ShowCityNames, v => { ShowCityNames = v; Scene?.MapLabelsChanged(); }));
        mo.AddChild(Opt("Country names", ShowCountryNames, v => { ShowCountryNames = v; Scene?.MapLabelsChanged(); }));
        mo.AddChild(Opt("Colour by bloc", ColourByBloc, v => { ColourByBloc = v; Scene?.SetBlocMode(v); }));
        _mapOpts.AddChild(mo);
        _mapOpts.AnchorLeft = _mapOpts.AnchorRight = _mapOpts.AnchorTop = _mapOpts.AnchorBottom = 1;
        _mapOpts.GrowHorizontal = GrowDirection.Begin; _mapOpts.GrowVertical = GrowDirection.Begin;
        _mapOpts.OffsetLeft = _mapOpts.OffsetRight = -70; _mapOpts.OffsetTop = _mapOpts.OffsetBottom = -12;
        AddChild(_mapOpts);
        _mapBtns = Ui.Col(8);
        var globeBtn = new IconButton("globe", 46, ShowGlobe, "Globe view");
        var gear = new IconButton("gear", 30, () => { _mapOpts.Visible = !_mapOpts.Visible; }, "Map settings");
        gear.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _mapBtns.AddChild(globeBtn); _mapBtns.AddChild(gear);
        _mapBtns.AnchorLeft = _mapBtns.AnchorRight = _mapBtns.AnchorTop = _mapBtns.AnchorBottom = 1;
        _mapBtns.GrowHorizontal = GrowDirection.Begin; _mapBtns.GrowVertical = GrowDirection.Begin;
        _mapBtns.OffsetLeft = _mapBtns.OffsetRight = -14; _mapBtns.OffsetTop = _mapBtns.OffsetBottom = -14;
        AddChild(_mapBtns);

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

    CheckBox Opt(string text, bool on, Action<bool> set)
    {
        var c = new CheckBox { Text = text, ButtonPressed = on, FocusMode = FocusModeEnum.None };
        c.AddThemeFontSizeOverride("font_size", 12);
        c.Toggled += v => set(v);
        return c;
    }

    /// <summary>Screen areas covered by the interface, where the map puts no names.</summary>
    public IEnumerable<Rect2> CoveredRects()
    {
        yield return _top.GetGlobalRect();
        yield return _rail.GetParent<Control>().GetGlobalRect();
        yield return _mapBtns.GetGlobalRect();
        if (_mapOpts.Visible) yield return _mapOpts.GetGlobalRect();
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
        s.Position = new Vector2(LeftX, TopY);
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

    /// <summary>Where menus start: right of the rail, under the top bar.</summary>
    public const float LeftX = 112, TopY = 70;

    void Layout()
    {
        if (_chip == null) return;
        var vp = GetViewportRect().Size;
        if (Current != null)
        {
            float w = Math.Min(Current.PanelWidth, vp.X - LeftX - 80);
            Current.Position = new Vector2(LeftX, TopY);
            Current.Size = new Vector2(w, vp.Y - TopY - 12);
        }
        float chipX = Current != null ? Current.Position.X + Current.Size.X + 16 : LeftX;
        // beside the open screen when there's room, otherwise centred in the top bar
        var cs = _chip.GetCombinedMinimumSize();
        _chip.Size = cs;
        _chip.Position = chipX + cs.X <= vp.X - 12 ? new Vector2(chipX, TopY) : new Vector2((vp.X - cs.X) / 2, 12 + (46 - cs.Y) / 2);
    }

    /// <summary>Close any menu and back out to see the whole globe.</summary>
    public void ShowGlobe()
    {
        _mapOpts.Visible = false;
        FocusCity = null; FocusAirline = null;
        CloseScreen();
        Scene?.ShowWholeGlobe();
    }

    // ---------- map focus ----------
    public void FocusOnCity(string id) { FocusCity = id; FocusAirline = null; Refresh(); }
    public void FocusOnAirline(int id) { FocusAirline = id; FocusCity = null; Refresh(); }
    public void ClearFocus() { FocusCity = null; FocusAirline = null; Refresh(); }

    // ---------- turns ----------
    bool _busy;
    bool _multi, _stop;
    /// <summary>The button flies a turn, or stops a run of several turns after the current one.</summary>
    public void NextTurn() { if (_busy) { if (_multi) { _stop = true; _next.Text = "Stopping…"; _next.Disabled = true; } return; } NextTurns(1); }

    void ShowSkipMenu()
    {
        var r = _more.GetGlobalRect();
        _skipMenu.Position = (Vector2I)(GetViewport().GetScreenTransform() * GetGlobalTransformWithCanvas() * new Vector2(r.End.X - 140, r.End.Y + 4));
        _skipMenu.Popup();
    }

    /// <summary>Fly several turns, stopping early when something needs a decision (a lease ending, the end of the game).</summary>
    public async void NextTurns(int n)
    {
        if (_busy || St == null) return;
        if (St.Over != null) { ShowGameOver(); return; }
        _busy = true; _multi = n > 1; _stop = false; _next.Disabled = !_multi; _more.Disabled = true;
        var newsBefore = St.News.Count > 0 ? St.News[0] : null;
        double cashBefore = E.Me(St).Cash;
        TurnReport sum = null; int done = 0;
        for (int i = 0; i < n; i++)
        {
            if (_stop) break;
            _next.Text = n > 1 ? $"Flying {i + 1}/{n} · stop ■" : "Flying…";
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            TurnReport rep = null;
            try { rep = E.EndTurn(St); }
            catch (Exception e) { GD.PrintErr(e); }
            if (rep == null) break;
            done++;
            sum = sum == null ? Copy(rep) : Add(sum, rep);
            if (St.Over != null || (St.LeaseDue?.Count ?? 0) > 0) break;
            if (n > 1) { Refresh(); }
        }
        if (sum != null) G.AutoSave();
        _busy = false; _multi = false; _stop = false; _next.Disabled = false; _more.Disabled = false; _next.Text = "Next turn  ▸";
        Refresh();
        if (St.Over != null) ShowGameOver();
        else if (sum != null) ShowModal(new TurnPopup(sum, newsBefore, cashBefore, done));
    }

    static TurnReport Copy(TurnReport r) => new()
    {
        Turn = r.Turn, Revenue = r.Revenue, Costs = r.Costs, Profit = r.Profit, Pax = r.Pax, Rpk = r.Rpk, Ask = r.Ask, Strike = r.Strike, Routes = r.Routes, Cost = r.Cost,
    };
    static TurnReport Add(TurnReport s, TurnReport r)
    {
        s.Turn = r.Turn; s.Revenue += r.Revenue; s.Costs += r.Costs; s.Profit += r.Profit; s.Pax += r.Pax; s.Rpk += r.Rpk; s.Ask += r.Ask;
        s.Strike ??= r.Strike;
        return s;
    }

    void ShowGameOver()
    {
        var me = E.Me(St);
        var body = Ui.Col(12, Ui.H1(St.Over.Kind == "bankrupt" ? "Bankrupt" : "The end: 2030"),
            Ui.P(St.Over.Kind == "bankrupt" ? $"{me.Name} went bankrupt on {Ui.Date(St.Over.Turn)}." : $"{me.Name} flew from 1946 to the end of 2030."),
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

    // ---------- city under the mouse ----------
    PanelContainer _tip; string _tipCity;
    public void CityTip(string id, Vector2 at)
    {
        if (id == null || St == null) { if (_tip != null) _tip.Visible = false; _tipCity = null; return; }
        if (_tip == null)
        {
            _tip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 50 };
            _tip.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 6, 1, 6, 10));
            AddChild(_tip);
        }
        if (id != _tipCity)
        {
            _tipCity = id; Ui.Clear(_tip);
            var c = Ui.City(id); var me = E.Me(St); double yf = Ui.Yf;
            var col = Ui.Col(1); col.MouseFilter = MouseFilterEnum.Ignore;
            col.AddChild(Ui.L(c.Name, 13, Ui.Text, Ui.SemiBold));
            col.AddChild(Ui.L($"{E.CountryAt(id, yf)} · {Ui.Num(E.CityPop(c, yf) / 1e6 >= 1 ? Math.Round(E.CityPop(c, yf) / 1e5) / 10 : Math.Round(E.CityPop(c, yf) / 1e3))}{(E.CityPop(c, yf) >= 1e6 ? "M" : "k")} people", 11, Ui.Muted));
            var bits = new List<string>();
            if (me.Hubs.Get(id) is string h) bits.Add(h == "hub" ? "Your hub" : "Your focus city");
            else if (me.Offices.Contains(id)) bits.Add("Your office");
            double f = E.Departures(me).Get(id); if (f > 0) bits.Add($"{Math.Round(f)} of your flights a week");
            int airlines = E.ActiveAirlines(St).Count(a => a.Routes.Any(r => r.A == id || r.B == id || r.Stops.Contains(id)));
            bits.Add(airlines == 0 ? "No airline" : $"{airlines} airline{(airlines > 1 ? "s" : "")}");
            col.AddChild(Ui.L(string.Join(" · ", bits), 11, Ui.Text2));
            foreach (var l in col.GetChildren()) ((Control)l).MouseFilter = MouseFilterEnum.Ignore;
            _tip.AddChild(col);
            _tip.ResetSize();
        }
        _tip.Visible = true;
        _tip.Position = at + new Vector2(16, 14);
    }

    // ---------- redraw ----------
    public void Refresh()
    {
        if (St == null) return;
        var me = E.Me(St);
        _name.Text = me.Name;
        _logo.Set(me.Livery?.Logo, Ui.AirlineColour(me));
        _date.Text = Ui.Date(St.Turn);
        _cash.Text = Math.Round(E.Nominal(me.Cash, Ui.Yf)).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        _cash.AddThemeColorOverride("font_color", me.Cash < 0 ? Ui.Bad : Ui.Text);
        _next.Disabled = (_busy && (!_multi || _stop)) || St.Over != null; _more.Disabled = _busy || St.Over != null;
        if (_railBtns.TryGetValue("group", out var gb)) gb.Visible = GroupScreen.HasGroup(E, St, me) || Current is GroupScreen;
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
