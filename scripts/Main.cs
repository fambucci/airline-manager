using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager;

/// <summary>
/// Stage 2 debug screen: start a game, run turns, and watch the world. Not the real UI (that comes in stage 4).
/// Builds its controls in code so the scene file stays trivial.
/// </summary>
public partial class Main : Control
{
    Label _date, _cash, _status;
    LineEdit _name, _home, _dest;
    OptionButton _preset;
    RichTextLabel _news, _airlines, _mine;
    int _turnsLeft;
    double _lastMs;

    Game G => Game.Instance;
    Engine E => G.Engine;
    GameState St => G.State;

    public override void _Ready()
    {
        GetNode("Box").QueueFree();
        var root = new VBoxContainer();
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 8);
        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 12);
        AddChild(margin);
        margin.AddChild(root);

        // new game row
        var row1 = Row(root);
        row1.AddChild(new Label { Text = "Airline:" });
        _name = new LineEdit { Text = "Test Air", CustomMinimumSize = new Vector2(180, 0) }; row1.AddChild(_name);
        row1.AddChild(new Label { Text = "Home city code:" });
        _home = new LineEdit { Text = "LHR", CustomMinimumSize = new Vector2(70, 0) }; row1.AddChild(_home);
        _preset = new OptionButton();
        foreach (var p in new[] { "easy", "normal", "hard", "veryhard" }) _preset.AddItem(p);
        _preset.Selected = 1; row1.AddChild(_preset);
        row1.AddChild(Btn("New game", StartGame));
        row1.AddChild(Btn("Back to the globe", () => GetTree().ChangeSceneToFile("res://scenes/globe.tscn")));

        // turn controls
        var row2 = Row(root);
        _date = new Label { CustomMinimumSize = new Vector2(150, 0) }; _date.AddThemeFontSizeOverride("font_size", 22); row2.AddChild(_date);
        row2.AddChild(Btn("Next turn", () => Run(1)));
        row2.AddChild(Btn("Run 1 year", () => Run(26)));
        row2.AddChild(Btn("Run 10 years", () => Run(260)));
        row2.AddChild(Btn("Stop", () => _turnsLeft = 0));
        _cash = new Label(); row2.AddChild(_cash);

        // a quick player action, enough to test with
        var row3 = Row(root);
        row3.AddChild(new Label { Text = "Open a route from home to city code:" });
        _dest = new LineEdit { Text = "LBG", CustomMinimumSize = new Vector2(70, 0) }; row3.AddChild(_dest);
        row3.AddChild(Btn("Buy a used aircraft and open it", OpenRoute));
        _status = new Label { Modulate = new Color(1, 0.85f, 0.5f) }; row3.AddChild(_status);

        // body: news | airlines | my airline
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 12);
        root.AddChild(body);
        _news = Panel(body, 1.0f);
        _airlines = Panel(body, 1.4f);
        _mine = Panel(body, 1.0f);

        if (G.State == null) StartGame(); else Refresh();

        // godot --headless -- --selftest : play two years with one route, print a summary, quit
        if (OS.GetCmdlineUserArgs().Contains("--selftest"))
        {
            OpenRoute();
            GD.Print(_status.Text);
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 52 && St.Over == null; i++) E.EndTurn(St);
            Refresh();
            GD.Print($"{_date.Text}: {_cash.Text}");
            GD.Print($"52 turns in {sw.Elapsed.TotalSeconds:0.0} s; {St.Airlines.Count(a => a.Status == "active")} airlines flying; {St.News.Count} news items");
            GetTree().Quit();
        }
    }

    static HBoxContainer Row(Container parent)
    {
        var r = new HBoxContainer(); r.AddThemeConstantOverride("separation", 8); parent.AddChild(r); return r;
    }
    static Button Btn(string text, Action onClick)
    {
        var b = new Button { Text = text }; b.Pressed += onClick; return b;
    }
    static RichTextLabel Panel(Container parent, float ratio)
    {
        var p = new RichTextLabel
        {
            BbcodeEnabled = true, ScrollFollowing = false, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio, SelectionEnabled = true,
        };
        p.AddThemeFontSizeOverride("normal_font_size", 13);
        p.AddThemeFontSizeOverride("bold_font_size", 13);
        parent.AddChild(p);
        return p;
    }

    void StartGame()
    {
        string home = _home.Text.Trim().ToUpperInvariant();
        if (!G.Data.CityById.ContainsKey(home)) { _status.Text = $"Unknown city code {home}"; return; }
        _turnsLeft = 0;
        G.NewGame(_name.Text.Trim() == "" ? "New Airline" : _name.Text.Trim(), home, _preset.GetItemText(_preset.Selected));
        _status.Text = "";
        Refresh();
    }

    void Run(int turns) { if (St != null && St.Over == null) _turnsLeft = turns; }

    public override void _Process(double delta)
    {
        if (_turnsLeft <= 0 || St == null) return;
        var sw = Stopwatch.StartNew();
        E.EndTurn(St);
        _lastMs = sw.Elapsed.TotalMilliseconds;
        _turnsLeft--;
        if (St.Over != null) _turnsLeft = 0;
        Refresh();
    }

    void OpenRoute()
    {
        if (St == null) return;
        var me = E.Me(St); string dest = _dest.Text.Trim().ToUpperInvariant();
        if (!E.CI.ContainsKey(dest)) { _status.Text = $"Unknown city code {dest}"; return; }
        double d = E.Dist(me.Home, dest), yf = E.YearFrac(St.Turn);
        var L = St.Used.FirstOrDefault(x => E.ACI[x.Type].Range >= d * 1.1 && x.Price <= me.Cash && E.BlocAllows(me, x.Type, St.Turn).Ok);
        if (L == null) { _status.Text = "No used aircraft for sale can fly that far, or none you can afford."; return; }
        var err = E.BuyUsed(St, me, L.Id);
        if (err != null) { _status.Text = err; return; }
        var plane = me.Fleet[^1];
        var r = new Route { A = me.Home, B = dest, Stops = new List<string>(), Fares = E.DefaultFares(d, yf), Flights = new List<Flight>() };
        E.AutoSchedule(St, me, r, 2, new List<Plane> { plane }, null, null);
        err = r.Flights.Count == 0 ? "Couldn't fit any flights (airport slots or runway?)" : E.SaveRoute(St, me, r, openOffices: true);
        _status.Text = err ?? $"Bought a {E.ACI[plane.Type].Name} ({plane.Name}) and opened {E.CI[me.Home].Name} to {E.CI[dest].Name}, {r.Flights.Count} daily departures.";
        Refresh();
    }

    string Money(double baseDollars)
    {
        double v = E.Nominal(baseDollars, E.YearFrac(St.Turn)), a = Math.Abs(v);
        string s = a >= 1e9 ? $"{a / 1e9:0.00}B" : a >= 1e6 ? $"{a / 1e6:0.0}M" : a >= 1e3 ? $"{a / 1e3:0}k" : $"{a:0}";
        return (v < 0 ? "-$" : "$") + s;
    }

    void Refresh()
    {
        if (St == null) return;
        var me = E.Me(St);
        _date.Text = JsDate.IsoDate(E.DateOf(St.Turn));
        var h = me.History.Count > 0 ? me.History[^1] : null;
        _cash.Text = $"Cash {Money(me.Cash)}   Last turn: revenue {Money(h?.Revenue ?? 0)}, profit {Money(h?.Profit ?? 0)}, {h?.Pax ?? 0:N0} passengers" +
                     $"   |   turn took {_lastMs:0} ms" + (St.Over != null ? $"   |   GAME OVER ({St.Over.Kind})" : "");

        var sb = new StringBuilder("[b]News[/b]\n");
        foreach (var n in St.News.Take(60))
        {
            string col = n.Kind == "bad" ? "#ff9a8a" : n.Kind == "good" ? "#9fe39f" : "#dddddd";
            sb.Append($"[color=#888]{JsDate.IsoDate(E.DateOf(n.Turn))}[/color] [color={col}]{Esc(n.Text)}[/color]\n");
        }
        _news.Text = sb.ToString();

        var active = St.Airlines.Where(a => a.Status == "active").OrderByDescending(a => a.Fleet.Count).ToList();
        sb.Clear().Append($"[b]Airlines flying: {active.Count}[/b]\n[table=6]");
        foreach (var t in new[] { "Airline", "Home", "Fleet", "Routes", "Cash", "Brand" }) sb.Append($"[cell][b]{t}[/b]   [/cell]");
        foreach (var a in active.Take(60))
        {
            string nm = a.Player ? $"[color=#ffd27a]{Esc(a.Name)}[/color]" : Esc(a.Name);
            sb.Append($"[cell]{nm}   [/cell][cell]{a.Home}  [/cell][cell]{a.Fleet.Count}  [/cell][cell]{a.Routes.Count}  [/cell][cell]{Money(a.Cash)}  [/cell][cell]{a.Brand:0}[/cell]");
        }
        sb.Append("[/table]");
        _airlines.Text = sb.ToString();

        sb.Clear().Append($"[b]{Esc(me.Name)}[/b] (home {E.CI[me.Home].Name}), brand {me.Brand:0}\n\n[b]Fleet[/b]\n");
        foreach (var p in me.Fleet) sb.Append($"{p.Name}: {E.ACI[p.Type].Name}, condition {p.Cond:0}%\n");
        sb.Append("\n[b]Routes[/b]\n");
        foreach (var r in me.Routes)
        {
            RouteReport rep = null; me.Last?.Routes?.TryGetValue(r.Id, out rep);
            sb.Append($"{E.CI[r.A].Name} - {E.CI[r.B].Name}: {Engine.RouteFreq(r)} flights a week");
            if (rep != null && !double.IsNaN(rep.Pax)) sb.Append($", {rep.Pax:N0} passengers, load {rep.Lf * 100:0}%, profit {Money(rep.Profit)}");
            sb.Append('\n');
        }
        _mine.Text = sb.ToString();
    }

    static string Esc(string s) => s?.Replace("[", "[lb]") ?? "";
}
