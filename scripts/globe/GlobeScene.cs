using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace AirlineManager.Globe;

/// <summary>
/// Stage 3 globe screen: the globe, an orbit camera (drag to spin, wheel to zoom) and a year slider.
/// Command line (after "--"): --year 1960  --look lon,lat,distance  --shot file.png  (screenshot, then quit)
/// </summary>
public partial class GlobeScene : Node3D
{
    GlobeView _globe;
    Camera3D _cam;
    MapOverlay _overlay;
    double _year;
    Label _yearLabel;
    Button _nextBtn; CheckButton _rivalsBtn;
    double _citiesYear = double.NaN;
    static Game G => Game.Instance;
    HSlider _slider;
    double _lon = 10, _lat = 35, _dist = 3.0;            // where the camera wants to be
    double _cLon = 10, _cLat = 35, _cDist = 3.0;         // where it is now (smoothed)
    bool _dragging;
    double _pendingYear = double.NaN, _yearTimer;
    string _shotFile; int _shotFrames = -1;

    public override void _Ready()
    {
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("#1b2733") };
        AddChild(new WorldEnvironment { Environment = env });
        _cam = new Camera3D { Fov = 40, Near = 0.02f, Far = 50 };
        AddChild(_cam);
        _globe = new GlobeView();
        AddChild(_globe);

        // overlay
        var ui = new CanvasLayer(); AddChild(ui);
        _overlay = new MapOverlay(); ui.AddChild(_overlay);
        _overlay.Reserved.Add(new Rect2(0, 0, 800, 80)); // year bar and help text
        var bar = new HBoxContainer { Position = new Vector2(20, 16) };
        bar.AddThemeConstantOverride("separation", 12);
        ui.AddChild(bar);
        _yearLabel = new Label { CustomMinimumSize = new Vector2(70, 0) };
        _yearLabel.AddThemeFontSizeOverride("font_size", 26);
        _yearLabel.AddThemeColorOverride("font_color", new Color("#e9e3d6"));
        bar.AddChild(_yearLabel);
        _slider = new HSlider { MinValue = 1945, MaxValue = 2030, Step = 0.25, CustomMinimumSize = new Vector2(520, 30), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        bar.AddChild(_slider);
        _nextBtn = new Button { Text = "Next turn", Visible = false };
        _nextBtn.Pressed += () => { if (G?.State != null && G.State.Over == null) { G.Engine.EndTurn(G.State); ShowGame(); } };
        bar.AddChild(_nextBtn);
        _rivalsBtn = new CheckButton { Text = "Rivals' routes", ButtonPressed = true, Visible = false };
        _rivalsBtn.Toggled += _ => ShowGame();
        bar.AddChild(_rivalsBtn);
        var simBtn = new Button { Text = "Simulation (debug)" };
        simBtn.Pressed += () => GetTree().ChangeSceneToFile("res://scenes/debug.tscn");
        bar.AddChild(simBtn);
        var help = new Label { Text = "Drag to spin · mouse wheel to zoom", Position = new Vector2(20, 60), Modulate = new Color(1, 1, 1, 0.55f) };
        ui.AddChild(help);

        // command line
        var args = OS.GetCmdlineUserArgs();
        double year = 1950;
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--year") year = double.Parse(args[i + 1], CultureInfo.InvariantCulture);
            if (args[i] == "--look")
            {
                var v = args[i + 1].Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                _lon = _cLon = v[0]; _lat = _cLat = v[1]; _dist = _cDist = v[2];
            }
            if (args[i] == "--shot") { _shotFile = args[i + 1]; _shotFrames = 12; }
            if (args[i] == "--clean") { bar.Visible = false; help.Visible = false; _overlay.Reserved.Clear(); } // screenshots without controls
            // testing: start a game from a home city and play some turns, e.g. --play LHR,520
            if (args[i] == "--play")
            {
                var v = args[i + 1].Split(',');
                G.NewGame("Test Air", v[0], "normal", 1);
                foreach (var dest in v.Skip(2)) TestOpenRoute(v[0], dest);
                for (int t = int.Parse(v[1]); t > 0 && G.State.Over == null; t--) G.Engine.EndTurn(G.State);
            }
        }
        if (G?.State != null) { ShowGame(); PlaceCamera(); return; }
        _slider.Value = year;
        SetYear(year);
        _yearLabel.Text = ((int)year).ToString();
        _slider.ValueChanged += v => { _yearLabel.Text = ((int)v).ToString(); _pendingYear = v; _yearTimer = 0.15; };
        PlaceCamera();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle) _dragging = mb.Pressed;
            if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp) _dist = Math.Max(1.12, 1 + (_dist - 1) * 0.85);
            if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown) _dist = Math.Min(4.5, 1 + (_dist - 1) / 0.85);
        }
        else if (e is InputEventMouseMotion mm && _dragging)
        {
            double k = (_dist - 1) * 0.11; // degrees per pixel, slower when close
            _lon -= mm.Relative.X * k;
            _lat = Math.Clamp(_lat + mm.Relative.Y * k, -80, 80);
        }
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
        _cLon += (_lon - _cLon) * t; _cLat += (_lat - _cLat) * t; _cDist += (_dist - _cDist) * t;
        PlaceCamera();

        // rebuilding the map takes a moment, so wait until the slider rests
        if (!double.IsNaN(_pendingYear)) { _yearTimer -= delta; if (_yearTimer <= 0) { SetYear(_pendingYear); _pendingYear = double.NaN; } }
    }

    void PlaceCamera()
    {
        _cam.Position = GlobeView.Pos(_cLon, _cLat, _cDist);
        _cam.LookAt(Vector3.Zero, Vector3.Up);
        _globe.UpdateLabels(_cam.Position);
        _overlay.UpdateView(_cam);
    }

    /// <summary>A game is running: show its date, borders, cities and routes.</summary>
    void ShowGame()
    {
        var st = G.State; var E = G.Engine;
        double yf = E.YearFrac(st.Turn);
        _slider.Visible = false; _nextBtn.Visible = _rivalsBtn.Visible = true;
        _yearLabel.Text = DateTime.Parse(AirlineManager.Sim.JsDate.IsoDate(E.DateOf(st.Turn)), CultureInfo.InvariantCulture).ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        _yearLabel.CustomMinimumSize = new Vector2(150, 0);
        _year = yf;
        if (_globe.SetYear(yf)) _overlay.SetCountries(_globe.Countries);
        if (double.IsNaN(_citiesYear) || Math.Abs(yf - _citiesYear) >= 0.5) { _citiesYear = yf; SetCities(yf); }

        // routes: the player's bold in their livery colour, rivals' thin and faint in theirs
        var lines = new List<GlobeView.RouteLine>();
        foreach (var al in st.Airlines.Where(a => a.Status == "active").OrderBy(a => a.Player))
        {
            if (!al.Player && !_rivalsBtn.ButtonPressed) continue;
            var col = ParseColour(al.Player ? al.Livery?.Tail ?? "#d6127e" : al.Color ?? "#6b7a88");
            if (!al.Player) col = new Color(col.Lerp(new Color(0.25f, 0.25f, 0.28f), 0.35f), 0.35f);
            foreach (var r in al.Routes)
            {
                var ids = new List<string> { r.A }; ids.AddRange(r.Stops); ids.Add(r.B);
                if (!ids.All(G.Data.CityById.ContainsKey)) continue;
                var pts = ids.Select(id => { var c = G.Data.CityById[id]; return GlobeView.Pos(c.Lon, c.Lat); }).ToList();
                lines.Add(new GlobeView.RouteLine(pts, col, al.Player ? (r.Suspended != null ? 1.5f : 2.6f) : 1.0f));
            }
        }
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

    /// <summary>Colours from the game data: "#rrggbb" or CSS "hsl(h,s%,l%)".</summary>
    static Color ParseColour(string c)
    {
        if (c.StartsWith("hsl", StringComparison.OrdinalIgnoreCase))
        {
            var v = c[(c.IndexOf('(') + 1)..c.IndexOf(')')].Split(',').Select(x => double.Parse(x.Trim().TrimEnd('%'), CultureInfo.InvariantCulture)).ToArray();
            double h = v[0] / 360, sat = v[1] / 100, l = v[2] / 100;
            // HSL to HSV, which Godot understands
            double val = l + sat * Math.Min(l, 1 - l), sv = val == 0 ? 0 : 2 * (1 - l / val);
            return Color.FromHsv((float)(h - Math.Floor(h)), (float)sv, (float)val);
        }
        return Color.FromString(c, new Color(0.42f, 0.48f, 0.53f));
    }

    void SetCities(double yf)
    {
        if (G?.Data != null)
            _overlay.SetCities(G.Data.Cities.Select(c => (c.Name, GlobeView.Pos(c.Lon, c.Lat), AirlineManager.Sim.Engine.CityS(c, yf), c.IsCapital)));
    }

    /// <summary>Redraw the map for a date: borders, country names and the cities that exist then.</summary>
    void SetYear(double yf)
    {
        _year = yf;
        if (_globe.SetYear(yf)) _overlay.SetCountries(_globe.Countries);
        SetCities(yf);
    }
}
