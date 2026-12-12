using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>Other airlines: the list, rankings, and each airline's public information with its routes on the map.</summary>
public partial class AirlinesScreen : Screen
{
    public override string Key => "airlines";
    public override float PanelWidth => 1120;
    public int? Selected;
    int _tab, _sort = 2; bool _desc = true;
    string _q = ""; LineEdit _search;
    void FocusSearch() { if (IsInstanceValid(_search)) { _search.GrabFocus(); _search.CaretColumn = _search.Text.Length; } }

    public override void _Ready() { base._Ready(); if (Selected != null) H.FocusAirline = Selected; }
    public override void _ExitTree() { if (H != null && H.FocusAirline != null && H.FocusAirline == Selected) H.FocusAirline = null; }

    protected override void Build(VBoxContainer root)
    {
        Header(root, "Airlines");
        root.AddChild(Ui.Pad(Tabs.Make(new[] { "All airlines", "Rankings" }, _tab, i => { _tab = i; Refresh(); }), 20, 0, 20, 0));
        root.AddChild(Ui.HLine());
        if (_tab == 1) { Rankings(root); return; }

        var cols = Ui.Row(0); cols.SizeFlagsVertical = SizeFlags.ExpandFill;
        var me = Me;
        var q = _q.Trim().ToLowerInvariant();
        var list = E.ActiveAirlines(St).Where(a => q == "" || a.Name.ToLowerInvariant().Contains(q) || Ui.CityName(a.Home).ToLowerInvariant().Contains(q) || (E.Nationality(a, Ui.Yf) ?? "").ToLowerInvariant().Contains(q)).ToList();
        _search = new LineEdit { Text = _q, PlaceholderText = "Search airlines, cities, countries", ClearButtonEnabled = true, CustomMinimumSize = new Vector2(300, 0) };
        _search.TextChanged += x => { _q = x; Refresh(); };
        if (_q != "") CallDeferred(MethodName.FocusSearch);
        root.AddChild(Ui.Pad(_search, 20, 8, 20, 4));
        root.AddChild(cols);
        Func<Airline, double> key = _sort switch { 2 => a => a.Fleet.Count, 3 => a => a.Routes.Count, 4 => a => a.Last?.Pax ?? 0, _ => a => 0 };
        IEnumerable<Airline> sorted = _sort switch
        {
            0 => _desc ? list.OrderByDescending(a => a.Name) : list.OrderBy(a => a.Name),
            1 => _desc ? list.OrderByDescending(a => Ui.CityName(a.Home)) : list.OrderBy(a => Ui.CityName(a.Home)),
            _ => _desc ? list.OrderByDescending(key) : list.OrderBy(key),
        };
        var t = new Table(new[] { new Table.Column("Airline", 1.9f), new Table.Column("Home", 1f), new Table.Column("Fleet", 0.75f, true), new Table.Column("Routes", 0.65f, true), new Table.Column("Passengers", 0.95f, true) },
            _sort, _desc, c => { if (c == _sort) _desc = !_desc; else { _sort = c; _desc = c >= 2; } Refresh(); });
        t.SizeFlagsStretchRatio = 1.45f;
        foreach (var a in sorted)
        {
            int id = a.Id;
            bool sale = E.Distressed(St, a) || a.BankruptUntil != null;
            var name = Ui.Row(8, new ColorRect { Color = Ui.AirlineColour(a), CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter },
                Ui.L(a.Name, 14, Ui.Text, Ui.SemiBold).With(l => { l.ClipText = true; l.SizeFlagsHorizontal = SizeFlags.ExpandFill; }));
            if (sale) name.AddChild(Ui.L("for sale", 11, Ui.Accent));
            if (a.Owner == me.Id) name.AddChild(Ui.L("yours", 11, Ui.Good));
            if (a.Player) name.AddChild(Ui.L("you", 11, Ui.Accent, Ui.SemiBold));
            t.AddRow(() => { Selected = Selected == id ? null : id; H.FocusAirline = Selected; H.Refresh(); }, Selected == a.Id,
                name, Ui.L(Ui.CityName(a.Home), 13, Ui.Text2), Ui.L(a.Fleet.Count.ToString()), Ui.L(a.Routes.Count.ToString()), Ui.L(Ui.Num(a.Last?.Pax ?? 0)));
        }
        if (list.Count == 0) t.AddNote("None."); else t.AddNote($"{list.Count} airlines");
        cols.AddChild(t);
        var sel = Selected != null ? E.Al(St, Selected.Value) : null;
        if (sel != null)
        {
            cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });
            var (scroll, body) = Ui.Scroll(0); scroll.SizeFlagsStretchRatio = 1f;
            cols.AddChild(scroll);
            body.AddChild(Ui.Pad(Detail(sel), 18, 14, 18, 16));
        }
    }

    Control Detail(Airline a)
    {
        var me = Me; var yf = Ui.Yf;
        var col = Ui.Col(10); col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        string kind = a.Kind switch { "flag" => "National airline", "legacy" => "Network airline", "regional" => "Regional airline", "lcc" => "Low-cost airline", "leisure" => "Holiday airline", _ => a.Kind };
        col.AddChild(Ui.Row(10, new ColorRect { Color = Ui.AirlineColour(a), CustomMinimumSize = new Vector2(14, 34) }, Ui.Col(1, Ui.L(a.Name, 20, Ui.Text, Ui.SemiBold),
            Ui.L($"{kind} · {E.Nationality(a, yf)} · founded {(a.Founded > 0 ? Ui.MonthYear(a.Founded) : "before 1945")}", 12, Ui.Muted))));

        var h = a.History.TakeLast(26).ToList();
        double rev = h.Sum(x => x.Revenue), prof = h.Sum(x => x.Profit);
        string health = a.Status != "active" ? a.Status : a.BankruptUntil != null ? "Bankrupt, for sale" : a.Cash < 0 ? "Overdrawn" : prof < 0 ? "Losing money" : prof / Math.Max(1, rev) > 0.08 ? "Doing well" : "Getting by";
        string Band(double v) => v > 1e9 ? "over $1B" : v > 1e8 ? "$100M–1B" : v > 1e7 ? "$10–100M" : v > 1e6 ? "$1–10M" : "under $1M";
        col.AddChild(Ui.Cards(Ui.Card("Aircraft", a.Fleet.Count.ToString()), Ui.Card("Routes", a.Routes.Count.ToString()), Ui.Card("Passengers", Ui.Num(a.Last?.Pax ?? 0), "last turn")));
        col.AddChild(Ui.Cards(Ui.Card("Revenue a year", Band(E.Nominal(rev * 26.0 / Math.Max(1, h.Count), yf)), "estimate"), Ui.Card("Health", health, null, prof < 0 ? Ui.Bad : null), Ui.Card("Brand", Math.Round(a.Brand).ToString(), Engine.BrandLabel(a.Brand))));

        var hubs = a.Hubs.Where(kv => kv.Value == "hub").Select(kv => Ui.CityName(kv.Key)).ToList();
        var focus = a.Hubs.Where(kv => kv.Value == "focus").Select(kv => Ui.CityName(kv.Key)).ToList();
        var hf = Ui.Row(20, Ui.Col(4, Ui.Caps("Hubs"), Ui.P(hubs.Count > 0 ? string.Join("\n", hubs) : "–", 14, Ui.Text)), Ui.Col(4, Ui.Caps("Focus cities"), Ui.P(focus.Count > 0 ? string.Join(" · ", focus) : "–", 14, Ui.Text)));
        foreach (Control c in hf.GetChildren()) c.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.AddChild(hf);

        col.AddChild(Ui.Caps("Fleet"));
        var types = a.Fleet.GroupBy(p => p.Type).OrderByDescending(g => g.Count());
        col.AddChild(Ui.P(string.Join(", ", types.Select(g => $"{g.Count()}× {Ui.AcName(g.Key).Split('/')[0].Trim()}")) is var f && f != "" ? f : "–", 13, Ui.Text2));

        // routes you both fly
        var shared = new List<(string name, double them, double you)>();
        foreach (var r in a.Routes)
        {
            var mine = me.Routes.FirstOrDefault(x => (x.A == r.A && x.B == r.B) || (x.A == r.B && x.B == r.A));
            if (mine == null) continue;
            double you = me.Last?.Routes.GetValueOrDefault(mine.Id)?.Share ?? double.NaN, them = a.Last?.Routes.GetValueOrDefault(r.Id)?.Share ?? double.NaN;
            shared.Add((Ui.RouteName(r), them, you));
        }
        if (shared.Count > 0 && !a.Player)
        {
            col.AddChild(Ui.Caps("Shared routes · share of passengers"));
            var g = new GridContainer { Columns = 3 }; g.AddThemeConstantOverride("h_separation", 18); g.AddThemeConstantOverride("v_separation", 4);
            g.AddChild(Ui.L("", 12)); g.AddChild(Ui.L(a.Name.Length > 14 ? a.Name[..14] : a.Name, 12, Ui.Muted, null, HorizontalAlignment.Right)); g.AddChild(Ui.L("You", 12, Ui.Muted, null, HorizontalAlignment.Right));
            foreach (var (n, th, you) in shared.Take(12))
            {
                g.AddChild(Ui.L(n, 13).With(l => l.SizeFlagsHorizontal = SizeFlags.ExpandFill));
                g.AddChild(Ui.L(double.IsNaN(th) ? "–" : Ui.Pct(th), 13, Ui.Text, null, HorizontalAlignment.Right));
                g.AddChild(Ui.L(double.IsNaN(you) ? "–" : Ui.Pct(you), 13, Ui.Accent, null, HorizontalAlignment.Right));
            }
            col.AddChild(g);
        }

        var acts = Ui.Row(8);
        bool forSale = !a.Player && a.Status == "active" && (E.Distressed(St, a) || a.BankruptUntil != null) && a.Owner == null;
        if (forSale)
        {
            double price = E.Price(St, a);
            col.AddChild(Ui.Boxed(Ui.P($"For sale: {Ui.Money(price)} plus its debts ({Ui.Money(E.Debt(St, a) + Math.Max(0, -a.Cash))}).", 13, Ui.Accent), Ui.AccentDark, Ui.AccentEdge, 8, 10));
            acts.AddChild(Ui.Btn("Buy and merge", () => Act(E.BuyAirline(St, me, a, "merge"), $"{a.Name} merged into {me.Name}."), "Primary"));
            acts.AddChild(Ui.Btn("Buy as subsidiary", () => Act(E.BuyAirline(St, me, a, "sub"), $"{a.Name} is now yours.")));
        }
        if (a.Owner == me.Id)
        {
            acts.AddChild(Ui.Btn($"Merge into {me.Name}", () => { E.Merge(St, me, a); Selected = null; Act(null, $"{a.Name} merged."); }));
            acts.AddChild(Ui.Btn("Sell it", () => Act(E.SellSub(St, me, a), "Sold.")));
        }
        if (!a.Player && !E.Classic)
        {
            double stake = E.Stake(me, a); var can = E.CanBuyShares(St, me, a);
            if (stake > 0 || a.Owner == me.Id) col.AddChild(Ui.L($"You own {Ui.Pct(stake)}.", 13, Ui.Good));
            if (can.Ok || stake > 0)
            {
                var b = Ui.Btn($"Buy 10% · {Ui.Money(E.SharePrice(St, me, a, Math.Min(0.1, 1 - stake)))}", () => { var e = E.BuyShares(St, me, a, 0.1); Act(e, null); }, "Soft");
                b.Disabled = !can.Ok; if (!can.Ok) b.TooltipText = can.Why;
                acts.AddChild(b);
                if (stake > 0) acts.AddChild(Ui.Btn("Group", () => H.Open(new GroupScreen { Selected = a.Id })));
            }
            else col.AddChild(Ui.L(can.Why, 12, Ui.Muted));
        }
        acts.AddChild(Ui.Btn("Go to its home", () => H.Scene?.CentreOn(a.Home)));
        col.AddChild(acts);
        return col;
    }

    void Rankings(VBoxContainer root)
    {
        var me = Me; var all = E.ActiveAirlines(St);
        double Sum(Airline a, Func<HistoryEntry, double> f) => a.History.TakeLast(26).Sum(f);
        int Served(Airline a) => a.Routes.SelectMany(r => r.Stops.Append(r.A).Append(r.B)).Distinct().Count();
        var metrics = new (string, Func<Airline, double>, Func<double, string>)[]
        {
            ("Aircraft", a => a.Fleet.Count, v => Ui.Num(v)), ("Routes", a => a.Routes.Count, v => Ui.Num(v)), ("Cities served", a => Served(a), v => Ui.Num(v)),
            ("Flights a week", a => a.Routes.Sum(Engine.RouteFreq), v => Ui.Num(v)), ("Passengers last turn", a => a.Last?.Pax ?? 0, v => Ui.Num(v)),
            ("Passengers, last 12 months", a => Sum(a, x => x.Pax), v => Ui.Num(v)), ("Revenue, last 12 months", a => Sum(a, x => x.Revenue), v => Ui.Money(v)),
            ("Profit, last 12 months", a => Sum(a, x => x.Profit), v => Ui.Money(v)),
            ("Profit margin", a => { double r = Sum(a, x => x.Revenue); return r > 0 ? Sum(a, x => x.Profit) / r : -1; }, v => v > -1 ? Ui.Pct(v) : "–"),
            ("Brand", a => a.Brand, v => Math.Round(v).ToString()),
            ("Occupancy", a => a.Last != null && a.Last.Ask > 0 ? a.Last.Rpk / a.Last.Ask : a.Last?.Lf ?? 0, Ui.Pct),
        };
        var t = new Table(new[] { new Table.Column("Measure", 1.4f, false, false), new Table.Column("You", 0.8f, true, false), new Table.Column("Rank", 0.8f, true, false), new Table.Column("Leader", 1.4f, false, false) });
        foreach (var (label, f, fmt) in metrics)
        {
            var sorted = all.Select(a => (a, v: f(a))).OrderByDescending(x => x.v).ToList();
            int rank = sorted.FindIndex(x => x.a == me) + 1;
            t.AddRow(null, false, Ui.L(label, 14), Ui.L(fmt(f(me)), 14, Ui.Text, Ui.SemiBold), Ui.L($"#{rank} of {all.Count}", 13, rank <= 3 ? Ui.Good : Ui.Text2), Ui.L(sorted[0].a == me ? "You lead" : sorted[0].a.Name, 13, Ui.Text2));
        }
        root.AddChild(t);
    }
}
