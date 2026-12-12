using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using AirlineManager.UI;

namespace AirlineManager.Globe;

/// <summary>
/// The main screen: the globe with an orbit camera (drag to spin, wheel to zoom), and the game interface over it.
/// With no game running it shows the new-game screen.
/// Command line (after "--"):
///   --year 1960         map-only mode with a year slider (no game)
///   --look lon,lat,dist  camera position
///   --shot file.png      screenshot, then quit;  --clean hides the interface
///   --play HOME,TURNS,DEST...  start a test game, open routes, fly some turns
///   --open routes|fleet|finance|company|airlines|news|timetable|city:ID|news-popup   open a menu (for screenshots)
/// </summary>
public partial class GlobeScene : Node3D
{
    GlobeView _globe;
    Camera3D _cam;
    MapOverlay _overlay;
    CanvasLayer _ui;
    Hud _hud;
    StartScreen _start;
    double _citiesYear = double.NaN;
    static Game G => Game.Instance;
    double _lon = 10, _lat = 35, _dist = 3.0;            // where the camera wants to be
    double _cLon = 10, _cLat = 35, _cDist = 3.0;         // where it is now (smoothed)
    bool _dragging; Vector2 _pressAt; bool _moved;
    string _shotFile; int _shotFrames = -1;
    bool _clean, _looked;

    // map-only mode
    Label _yearLabel; HSlider _slider;
    double _pendingYear = double.NaN, _yearTimer;

    public override void _Ready()
    {
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("#1b2733") };
        AddChild(new WorldEnvironment { Environment = env });
        _cam = new Camera3D { Fov = 40, Near = 0.02f, Far = 50 };
        AddChild(_cam);
        _globe = new GlobeView();
        AddChild(_globe);
        _ui = new CanvasLayer(); AddChild(_ui);
        _overlay = new MapOverlay(); _ui.AddChild(_overlay);

        var args = OS.GetCmdlineUserArgs();
        double? atlasYear = null; string open = null;
        for (int i = 0; i < args.Length; i++)
        {
            string next = i + 1 < args.Length ? args[i + 1] : null;
            if (args[i] == "--year") atlasYear = double.Parse(next, CultureInfo.InvariantCulture);
            if (args[i] == "--look")
            {
                var v = next.Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                _lon = _cLon = v[0]; _lat = _cLat = v[1]; _dist = _cDist = v[2]; _looked = true;
            }
            if (args[i] == "--shot") { _shotFile = next; _shotFrames = 20; }
            if (args[i] == "--clean") _clean = true;
            if (args[i] == "--open") open = next;
            if (args[i] == "--uitest") CallDeferred(Node.MethodName.AddChild, new AirlineManager.Debug.UiTest());
            if (args[i] == "--play")
            {
                var v = next.Split(',');
                G.NewGame("Albion Airways", v[0], "normal", 1);
                foreach (var dest in v.Skip(2)) TestOpenRoute(v[0], dest);
                for (int t = int.Parse(v[1]); t > 0 && G.State.Over == null; t--) G.Engine.EndTurn(G.State);
            }
        }

        if (G?.State != null) { StartGameUi(); if (!_looked) { LookAtHome(); _cLon = _lon; _cLat = _lat; _cDist = _dist; } }
        else if (atlasYear != null) AtlasMode(atlasYear.Value);
        else ShowStart();
        if (_clean && _hud != null) _hud.Visible = false;
        if (open != null && _hud != null) CallDeferred(MethodName.OpenForTest, open);
        PlaceCamera();
    }

    // ---------- modes ----------
    public void ShowStart()
    {
        if (_hud != null) { _hud.QueueFree(); _hud = null; }
        G.ClearGame();
        SetYear(1945);
        _routesKey = null; _globe.SetRoutes(new List<GlobeView.RouteLine>());
        _start = new StartScreen();
        _start.OnStart = () => { _start.QueueFree(); _start = null; StartGameUi(); LookAtHome(); };
        _start.OnLoad = () => _ui.AddChild(new GameMenu(true) { OnLoaded = GameLoaded });
        _ui.AddChild(_start);
    }

    /// <summary>A saved game was loaded (from the Esc menu or the start screen).</summary>
    public void GameLoaded()
    {
        if (_hud != null) { _hud.QueueFree(); _hud = null; }
        if (_start != null) { _start.QueueFree(); _start = null; }
        _routesKey = null; _citiesYear = double.NaN;
        StartGameUi(); LookAtHome();
    }

    void StartGameUi()
    {
        _hud = new Hud { Scene = this };
        _ui.AddChild(_hud);
        _citiesYear = double.NaN;
        ShowGame();
    }

    /// <summary>Back out to the whole globe, centred on the home city.</summary>
    public void ShowWholeGlobe()
    {
        var home = G.Data.CityById[G.Engine.Me(G.State).Home];
        _lon = home.Lon; _lat = Math.Clamp(home.Lat - 10, -50, 50); _dist = 3.0;
    }

    void LookAtHome()
    {
        var home = G.Data.CityById[G.Engine.Me(G.State).Home];
        _lon = home.Lon + 12; _lat = Math.Clamp(home.Lat - 6, -60, 60); _dist = 2.2;
    }

    void OpenForTest(string what)
    {
        if (what.StartsWith("city:"))
        {
            var parts = what.Split(':');
            var cs = new CityScreen(parts[1]);
            if (parts.Length > 2) cs.Tab = int.Parse(parts[2]);
            _hud.Open(cs); return;
        }
        if (what.StartsWith("airline:")) { _hud.Open(new AirlinesScreen { Selected = int.Parse(what[8..]) }); return; }
        if (what.StartsWith("fleet:")) { _hud.Open(new FleetScreen { Tab = int.Parse(what[6..]) }); return; }
        if (what.StartsWith("company:")) { _hud.Open(new CompanyScreen { Tab = int.Parse(what[8..]) }); return; }
        if (what == "nextturn") { _hud.NextTurn(); return; }
        if (what == "week") { var me = G.Engine.Me(G.State); _hud.Open(new FleetScreen()); FleetScreen.ShowWeek(me, me.Fleet[0]); return; }
        if (what == "news-popup") { var me = G.Engine.Me(G.State); _hud.ShowModal(new TurnPopup(me.Last, null, me.Cash)); return; }
        if (what == "newroute") { _hud.Open(new RouteEditor(null, null)); return; }
        if (what == "bloc") { _hud.ColourByBloc = true; SetBlocMode(true); return; }
        if (what == "group" || what == "groupnew")
        {
            var E = G.Engine; var st = G.State; var me = E.Me(st); me.Cash += 5e7;
            var t = E.ActiveAirlines(st).Where(x => !x.Player && E.CanBuyShares(st, me, x).Ok).OrderBy(x => E.CompanyValue(st, x)).Skip(3).FirstOrDefault();
            if (t != null) E.BuyShares(st, me, t, 0.3);
            E.FoundSubsidiary(st, me, "Albion Regional", "MAN", "regional", 3e6, new System.Collections.Generic.List<int>(), null);
            var gs = new GroupScreen(); if (what == "groupnew") gs.StartNew();
            _hud.Open(gs); return;
        }
        if (what == "ads") { var me = G.Engine.Me(G.State); me.Ads.Add(new AirlineManager.Sim.AdBudget { Market = "C:United Kingdom", Ch = "press", Level = 2 }); me.Ads.Add(new AirlineManager.Sim.AdBudget { Market = "R:Western Europe", Ch = "radio", Level = 0 }); G.Engine.SetAdAmounts(me, G.Engine.YearFrac(G.State.Turn)); _hud.Open(new CompanyScreen { Tab = 1 }); return; }
        if (what.StartsWith("plan:")) { _hud.Open(new RouteEditor(null, null, what[5..])); return; }
        if (what == "editroute") { var me = G.Engine.Me(G.State); _hud.Open(new RouteEditor(me.Routes[0], null)); return; }
        var m = Hud.Menus.FirstOrDefault(x => x.key == what);
        if (m.make != null) _hud.Open(m.make());
    }

    void AtlasMode(double year)
    {
        var bar = new HBoxContainer { Position = new Vector2(20, 16) };
        bar.AddThemeConstantOverride("separation", 12);
        _ui.AddChild(bar);
        _yearLabel = new Label { CustomMinimumSize = new Vector2(70, 0), Text = ((int)year).ToString() };
        _yearLabel.AddThemeFontSizeOverride("font_size", 26);
        bar.AddChild(_yearLabel);
        _slider = new HSlider { MinValue = 1945, MaxValue = 2030, Step = 0.25, CustomMinimumSize = new Vector2(520, 30), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, Value = year };
        _slider.ValueChanged += v => { _yearLabel.Text = ((int)v).ToString(); _pendingYear = v; _yearTimer = 0.15; };
        bar.AddChild(_slider);
        if (_clean) bar.Visible = false; else _overlay.Reserved.Add(new Rect2(0, 0, 800, 70));
        SetYear(year);
    }

    // ---------- input ----------
    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb)
        {
            // a click or scroll on a window never reaches the globe
            if (mb.Pressed && GetViewport().GuiGetHoveredControl() != null) return;
            if (mb.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle)
            {
                bool wasDown = _dragging;
                _dragging = mb.Pressed;
                if (mb.Pressed) { _pressAt = mb.Position; _moved = false; }
                else if (wasDown && mb.ButtonIndex == MouseButton.Left && !_moved && _hud != null && !_hud.ModalOpen && GetViewport().GuiGetHoveredControl() == null)
                {
                    var id = _overlay.CityAt(mb.Position);
                    if (id != null) OpenCity(id);
                }
            }
            if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp) _dist = Math.Max(1.12, 1 + (_dist - 1) * 0.85);
            if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown) _dist = Math.Min(4.5, 1 + (_dist - 1) / 0.85);
        }
        if (e is InputEventMouseMotion hov && _hud != null && !_dragging)
            _hud.CityTip(GetViewport().GuiGetHoveredControl() == null && !_hud.ModalOpen ? _overlay.CityAt(hov.Position) : null, hov.Position);
        else if (e is InputEventMouseMotion mm && _dragging)
        {
            if ((mm.Position - _pressAt).Length() > 4) _moved = true;
            if (!_moved) return;
            double k = (_dist - 1) * 0.11; // degrees per pixel, slower when close
            _lon -= mm.Relative.X * k;
            _lat = Math.Clamp(_lat + mm.Relative.Y * k, -80, 80);
        }
    }

    /// <summary>Picking a city on the map: something else (the route editor) may be waiting for one.</summary>
    public Action<string> PickCity;

    public void OpenCity(string id)
    {
        if (_hud == null || !G.Data.CityById.ContainsKey(id)) return;
        if (PickCity != null) { var p = PickCity; PickCity = null; p(id); return; }
        _hud.Open(new CityScreen(id));
    }

    /// <summary>Turn the globe to a city.</summary>
    public void CentreOn(string id)
    {
        if (!G.Data.CityById.TryGetValue(id, out var c)) return;
        _lon = c.Lon + 10; _lat = Math.Clamp(c.Lat - 4, -70, 70);
    }

    public override void _Process(double delta)
    {
        if (_shotFrames > 0 && --_shotFrames == 0)
        {
            var img = GetViewport().GetTexture().GetImage();
            img.SavePng(_shotFile);
            GD.Print($"Saved {_shotFile}");
            GetTree().Quit();
        }
        double t = 1 - Math.Exp(-delta * 12);
        if (_start != null) _lon += delta * 1.5; // the globe turns slowly behind the new-game screen
        _cLon += (_lon - _cLon) * t; _cLat += (_lat - _cLat) * t; _cDist += (_dist - _cDist) * t;
        // move the globe out from behind big panels
        float hoff = _start != null ? -0.75f : 0f;
        _cam.HOffset += (hoff - _cam.HOffset) * (float)t;
        PlaceCamera();

        if (!double.IsNaN(_pendingYear)) { _yearTimer -= delta; if (_yearTimer <= 0) { SetYear(_pendingYear); _pendingYear = double.NaN; } }
    }

    void PlaceCamera()
    {
        _cam.Position = GlobeView.Pos(_cLon, _cLat, _cDist);
        _cam.LookAt(Vector3.Zero, Vector3.Up);
        _globe.UpdateLabels(_cam.Position);
        if (_hud != null && _hud.Visible) { _overlay.Reserved.Clear(); _overlay.Reserved.AddRange(_hud.CoveredRects()); }
        if (_start != null) { _overlay.Reserved.Clear(); _overlay.Reserved.Add(_start.CoveredRect()); }
        _overlay.UpdateView(_cam);
    }

    // ---------- drawing the game ----------
    /// <summary>A game is running: show its date's borders, the cities and routes.</summary>
    public void ShowGame()
    {
        var st = G.State; var E = G.Engine;
        if (st == null) return;
        double yf = E.YearFrac(st.Turn);
        if (_globe.SetYear(yf)) _overlay.SetCountries(_globe.Countries);
        if (double.IsNaN(_citiesYear) || Math.Abs(yf - _citiesYear) >= 0.5) { _citiesYear = yf; SetCities(yf); }
        _overlay.Highlight.Clear();
        if (_hud?.Current is CityScreen cs) _overlay.Highlight.Add(cs.CityId);
        var me = E.Me(st);
        _overlay.Served.Clear();
        foreach (var r in me.Routes) { _overlay.Served.Add(r.A); _overlay.Served.Add(r.B); foreach (var x in r.Stops) _overlay.Served.Add(x); }
        foreach (var o in me.Offices) _overlay.Served.Add(o);
        _overlay.ServedColour = Ui.AirlineColour(me);
        MapLabelsChanged();
        RedrawRoutes();
    }

    /// <summary>Countries coloured by Cold War bloc (map settings).</summary>
    public void SetBlocMode(bool on)
    {
        _globe.BlocOf = (name, yf) => G.Engine.BlocOf(name, yf);
        _globe.ByBloc = on; _globe.Recolour();
    }

    public void MapLabelsChanged()
    {
        if (_hud == null) return;
        _overlay.ShowCityNames = _hud.ShowCityNames; _overlay.ShowCountryNames = _hud.ShowCountryNames;
    }

    string _routesKey;
    /// <summary>Routes: yours bold in your livery colour, others thin and faint in theirs; a map focus shows only those.</summary>
    public void RedrawRoutes()
    {
        var st = G.State; if (st == null || _hud == null) return;
        string key = $"{st.Turn}|{_hud.ShowMyRoutes}|{_hud.ShowAllRoutes}|{_hud.FocusCity}|{_hud.FocusAirline}|{_hud.SelectedRouteKey}|{st.Airlines.Sum(a => a.Routes.Count)}|{st.Airlines.Sum(a => a.Routes.Sum(r => r.Flights.Count + r.Stops.Count * 1000))}|{_hud.DraftKey}";
        if (key == _routesKey) return;
        _routesKey = key;
        var lines = new List<GlobeView.RouteLine>();
        void Add(List<string> ids, Color col, float w)
        {
            if (!ids.All(G.Data.CityById.ContainsKey)) return;
            lines.Add(new GlobeView.RouteLine(ids.Select(id => { var c = G.Data.CityById[id]; return GlobeView.Pos(c.Lon, c.Lat); }).ToList(), col, w));
        }
        foreach (var al in st.Airlines.Where(a => a.Status == "active").OrderBy(a => a.Player))
        {
            bool focusAl = _hud.FocusAirline == al.Id;
            if (_hud.FocusAirline != null && !focusAl) continue;
            if (_hud.FocusAirline == null)
            {
                if (al.Player && !_hud.ShowMyRoutes) continue;
                if (!al.Player && !_hud.ShowAllRoutes) continue;
            }
            var col = Ui.AirlineColour(al);
            bool bold = al.Player || focusAl;
            if (!bold) col = new Color(col.Lerp(new Color(0.25f, 0.25f, 0.28f), 0.35f), 0.35f);
            foreach (var r in al.Routes)
            {
                var ids = new List<string> { r.A }; ids.AddRange(r.Stops); ids.Add(r.B);
                if (_hud.FocusCity != null && !ids.Contains(_hud.FocusCity)) continue;
                bool sel = _hud.SelectedRouteKey == $"{al.Id}:{r.Id}";
                Add(ids, sel ? new Color("#e8b25a") : col, sel ? 4f : bold ? (r.Suspended != null ? 1.5f : 2.6f) : 1.0f);
            }
        }
        if (_hud.Draft != null) Add(_hud.Draft, new Color("#e8b25a"), 3.5f);
        _globe.SetRoutes(lines);
    }

    // testing only: buy a used aircraft that can fly it and open the route twice a day
    static void TestOpenRoute(string from, string dest)
    {
        var st = G.State; var E = G.Engine; var me = st.Airlines.First(a => a.Player);
        double d = E.Dist(from, dest);
        var L = st.Used.FirstOrDefault(x => E.ACI[x.Type].Range >= d * 1.1 && E.ACI[x.Type].Seats >= 20 && x.Price <= me.Cash * 0.4);
        if (L == null || E.BuyUsed(st, me, L.Id) != null) { GD.Print($"No aircraft for {dest}"); return; }
        var r = new AirlineManager.Sim.Route { A = from, B = dest, Stops = new(), Fares = E.DefaultFares(d, E.YearFrac(st.Turn)), Flights = new() };
        E.AutoSchedule(st, me, r, 2, new List<AirlineManager.Sim.Plane> { me.Fleet[^1] }, null, null);
        GD.Print($"Route {from}-{dest}: {E.SaveRoute(st, me, r, openOffices: true) ?? "open"}");
    }

    void SetCities(double yf)
    {
        if (G?.Data != null)
            _overlay.SetCities(G.Data.Cities.Where(c => yf >= c.Opens && yf < c.Closes)
                .Select(c => (c.Id, c.Name, GlobeView.Pos(c.Lon, c.Lat), AirlineManager.Sim.Engine.CityS(c, yf), c.IsCapital)));
    }

    /// <summary>Redraw the map for a date: borders, country names and the cities that exist then.</summary>
    void SetYear(double yf)
    {
        if (_globe.SetYear(yf)) _overlay.SetCountries(_globe.Countries);
        SetCities(yf);
        _citiesYear = yf;
    }
}
