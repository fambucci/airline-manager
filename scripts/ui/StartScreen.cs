using System;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>New game: airline name, home city, colours and starting money. The globe turns slowly behind it.</summary>
public partial class StartScreen : Control
{
    public Action OnStart, OnLoad;
    static Game G => Game.Instance;

    string _home = "LHR", _preset = "normal";
    readonly Livery _livery = new();
    LineEdit _name, _search;
    VBoxContainer _list, _funds;
    Label _info, _msg;
    LogoView _swatch; LogoPicker _logos;
    PanelContainer _panel;

    public Rect2 CoveredRect() => _panel?.GetGlobalRect() ?? new Rect2();

    public override void _Ready()
    {
        Theme = Ui.Theme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _panel = new PanelContainer();
        _panel.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 14, 1, 24, 28));
        AddChild(_panel);
        var col = Ui.Col(10);
        _panel.AddChild(col);

        col.AddChild(Ui.L("AIRLINE MANAGER", 12, Ui.Accent, Ui.SemiBold));
        col.AddChild(Ui.L("Found your airline", 28, Ui.Text, Ui.SemiBold));
        col.AddChild(Ui.P("1 January 1946", 14, Ui.Muted));
        col.AddChild(Ui.Gap(6));
        var two = Ui.Row(28); two.SizeFlagsVertical = SizeFlags.ExpandFill;
        col.AddChild(two);
        var a = Ui.Col(10); a.CustomMinimumSize = new Vector2(400, 0);
        var b = Ui.Col(10); b.CustomMinimumSize = new Vector2(400, 0);
        two.AddChild(a); two.AddChild(b);

        a.AddChild(Ui.Caps("Name"));
        _name = new LineEdit { Text = "Albion Airways", MaxLength = 40, CustomMinimumSize = new Vector2(0, 40) };
        a.AddChild(_name);
        a.AddChild(Ui.Gap(4));
        a.AddChild(Ui.Caps("Home city"));
        _search = new LineEdit { PlaceholderText = "Search cities or countries", ClearButtonEnabled = true, CustomMinimumSize = new Vector2(0, 40) };
        _search.TextChanged += _ => ShowList();
        a.AddChild(_search);
        var (scroll, list) = Ui.Scroll(0);
        _list = list;
        var listBox = Ui.Boxed(scroll, Ui.Inset, Ui.Border, 8, 4); listBox.SizeFlagsVertical = SizeFlags.ExpandFill;
        a.AddChild(listBox);
        _info = Ui.P("", 13, Ui.Text2);
        _info.CustomMinimumSize = new Vector2(10, 54);
        a.AddChild(_info);

        b.AddChild(Ui.Caps("Starting money"));
        _funds = Ui.Col(4);
        b.AddChild(_funds);
        b.AddChild(Ui.Gap(10));
        b.AddChild(Ui.Caps("Colours"));
        _swatch = new LogoView(_livery.Logo, Ui.ParseColour(_livery.Tail), 34) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        b.AddChild(Ui.Row(14, _swatch, Picker("Primary", () => _livery.Tail, v => _livery.Tail = v), Picker("Body", () => _livery.Fuselage, v => _livery.Fuselage = v), Picker("Stripe", () => _livery.Stripe, v => _livery.Stripe = v)));
        b.AddChild(Ui.Gap(4));
        b.AddChild(Ui.Caps("Logo"));
        _logos = new LogoPicker(() => _livery.Logo, () => Ui.ParseColour(_livery.Tail), n => { _livery.Logo = n; _swatch.Set(n, Ui.ParseColour(_livery.Tail)); }, 10, 38);
        b.AddChild(_logos);
        b.AddChild(Ui.Spacer(false));
        _msg = Ui.L("", 13, Ui.Muted);
        var go = Ui.Btn("Start  ▸", Start, "Primary", 16);
        go.CustomMinimumSize = new Vector2(180, 48);
        var load = Ui.Btn("Load game", () => OnLoad?.Invoke(), "Soft", 15);
        load.CustomMinimumSize = new Vector2(140, 48);
        b.AddChild(Ui.Row(14, go, load, _msg));
        _panel.CustomMinimumSize = new Vector2(0, 0);
        _panel.AnchorLeft = 0; _panel.AnchorRight = 0; _panel.AnchorTop = 0; _panel.AnchorBottom = 1;
        _panel.OffsetLeft = 40; _panel.OffsetTop = 40; _panel.OffsetBottom = -40;

        ShowList(); ShowFunds(); Info();
    }

    Control Picker(string label, Func<string> get, Action<string> set)
    {
        var p = new ColorPickerButton { Color = Ui.ParseColour(get()), CustomMinimumSize = new Vector2(44, 28), EditAlpha = false };
        p.ColorChanged += c => { set("#" + c.ToHtml(false)); _swatch.Set(_livery.Logo, Ui.ParseColour(_livery.Tail)); _logos.Rebuild(); };
        return Ui.Row(6, Ui.L(label, 13, Ui.Text2), p);
    }

    void ShowList()
    {
        Ui.Clear(_list);
        string q = _search.Text.Trim().ToLowerInvariant();
        var cities = G.Data.Cities.Where(c => c.Opens <= 1946 && c.Closes > 1946)
            .Where(c => q == "" || (c.Name + " " + c.Country + " " + c.Codes).ToLowerInvariant().Contains(q))
            .OrderByDescending(c => c.D45).Take(60);
        foreach (var c in cities)
        {
            bool on = c.Id == _home;
            var b = Ui.Btn("", () => { _home = c.Id; ShowList(); Info(); }, "Flat");
            b.CustomMinimumSize = new Vector2(0, 34);
            var row = Ui.Row(8, Ui.L(Ui.ShortName(c.Name), 14, on ? Ui.Accent : Ui.Text, on ? Ui.SemiBold : Ui.Medium), Ui.L(c.Country, 13, Ui.Muted), Ui.Spacer(), Ui.L(Ui.People(Ui.Population(c, 1950)), 12, Ui.Muted));
            row.MouseFilter = MouseFilterEnum.Ignore;
            foreach (var ch in row.GetChildren()) ((Control)ch).MouseFilter = MouseFilterEnum.Ignore;
            row.SetAnchorsPreset(LayoutPreset.FullRect); row.OffsetLeft = 10; row.OffsetRight = -10;
            b.AddChild(row);
            if (on) b.AddThemeStyleboxOverride("normal", Ui.Box(Ui.SelRow, Ui.SelRow, 6, 0));
            _list.AddChild(b);
        }
        if (_list.GetChildCount() == 0) _list.AddChild(Ui.Pad(Ui.L("No match", 13, Ui.Muted), 10, 8, 10, 8));
    }

    void Info()
    {
        var E = G.Engine;
        var c = G.Data.CityById[_home];
        string sov = E.Sovereign(_home, 1946.1), bloc = E.BlocOf(sov, 1946);
        string bl = bloc switch { "W" => "Western bloc", "S" => "Soviet bloc", "N" => "non-aligned", "C" => "China", "B" => "divided Berlin", _ => bloc };
        _info.Text = $"{Ui.ShortName(c.Name)} · {sov} · {bl} · {Ui.People(Ui.Population(c, 1950))}. {c.Note}".Trim().TrimEnd('.') + ".";
        _livery.Initials = string.Concat(_name.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0])).ToUpperInvariant();
    }

    void ShowFunds()
    {
        Ui.Clear(_funds);
        var E = G.Engine;
        foreach (var (k, label) in new[] { ("easy", "Easy"), ("normal", "Normal"), ("hard", "Hard"), ("veryhard", "Very hard") })
        {
            bool on = k == _preset;
            double bas = G.Data.StartingFunds[k];
            string money = "$" + Math.Round(E.Nominal(bas, 1946)).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
            string today = "$" + Math.Round(E.Nominal(bas, 2025) / 1e6, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " million in today's money";
            var b = Ui.Btn("", () => { _preset = k; ShowFunds(); }, "Flat");
            b.CustomMinimumSize = new Vector2(0, 36);
            var row = Ui.Row(10, Ui.L(on ? "●" : "○", 14, on ? Ui.Accent : Ui.Muted), Ui.L(label, 14, on ? Ui.Text : Ui.Text2, on ? Ui.SemiBold : Ui.Medium), Ui.Spacer(), Ui.L(money, 14, Ui.Text), Ui.L(today, 12, Ui.Muted));
            foreach (var ch in row.GetChildren()) ((Control)ch).MouseFilter = MouseFilterEnum.Ignore;
            row.MouseFilter = MouseFilterEnum.Ignore;
            row.SetAnchorsPreset(LayoutPreset.FullRect); row.OffsetLeft = 10; row.OffsetRight = -10;
            b.AddChild(row);
            if (on) b.AddThemeStyleboxOverride("normal", Ui.Box(Ui.SelRow, Ui.SelRow, 6, 0));
            _funds.AddChild(b);
        }
    }

    async void Start()
    {
        string name = _name.Text.Trim();
        if (name == "") { _msg.Text = "Give your airline a name"; return; }
        _msg.Text = "Founding the world's airlines…";
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_livery.Logo == "initials" || string.IsNullOrEmpty(_livery.Initials))
            _livery.Initials = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0])).ToUpperInvariant();
        G.NewGame(name, _home, _preset, 0, _livery);
        OnStart?.Invoke();
    }
}
