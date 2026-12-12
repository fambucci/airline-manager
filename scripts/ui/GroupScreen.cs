using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;

namespace AirlineManager.UI;

/// <summary>
/// Your group: subsidiaries and shares in other airlines, each with its figures, and the money, aircraft and share
/// moves between them; and starting a new subsidiary.
/// </summary>
public partial class GroupScreen : Screen
{
    public override string Key => "group";
    public override float PanelWidth => 1320;
    public int? Selected;
    bool _new;
    // the new-subsidiary form
    string _name = "", _home, _kind = "regional", _q = "";
    double _cash; readonly HashSet<int> _give = new();
    LineEdit _nameBox, _homeSearch;
    string _amount = "";

    public void StartNew() { _new = true; Selected = null; }

    /// <summary>Whether the airline owns any part of another (the rail shows the Group menu then).</summary>
    public static bool HasGroup(Engine E, GameState st, Airline me) =>
        (me.Stakes?.Count ?? 0) > 0 || E.ActiveAirlines(st).Any(a => a.Owner == me.Id);

    List<Airline> Holdings()
    {
        var me = Me;
        var ids = (me.Stakes?.Keys ?? Enumerable.Empty<int>()).ToHashSet();
        foreach (var a in E.ActiveAirlines(St)) if (a.Owner == me.Id) ids.Add(a.Id);
        return ids.Select(id => E.Al(St, id)).Where(a => a != null && a.Status == "active").OrderByDescending(a => E.Stake(me, a)).ThenBy(a => a.Name).ToList();
    }

    protected override void Build(VBoxContainer root)
    {
        var me = Me;
        Header(root, "Group", null, Ui.Btn("Start a subsidiary", () => { _new = true; Selected = null; Msg = null; Refresh(); }, "Primary"));
        var cols = Ui.Row(0); cols.SizeFlagsVertical = SizeFlags.ExpandFill; root.AddChild(cols);
        var list = Holdings();
        if (!_new && Selected == null) Selected = list.FirstOrDefault()?.Id;

        var t = new Table(new[] { new Table.Column("Airline", 1.6f, false, false), new Table.Column("Owned", 0.6f, true, false), new Table.Column("Fleet", 0.5f, true, false),
            new Table.Column("Passengers", 0.8f, true, false), new Table.Column("Profit, 12 months", 0.9f, true, false) });
        t.SizeFlagsStretchRatio = 1.1f;
        foreach (var a in list)
        {
            int id = a.Id; double prof = a.History.TakeLast(26).Sum(h => h.Profit);
            var name = Ui.Row(8, new ColorRect { Color = Ui.AirlineColour(a), CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter },
                Ui.L(a.Name, 13, Ui.Text, Ui.SemiBold).With(l => { l.ClipText = true; l.SizeFlagsHorizontal = SizeFlags.ExpandFill; }));
            if (a.Owner == me.Id) name.AddChild(Ui.L("subsidiary", 10, Ui.Good));
            t.AddRow(() => { Selected = id; _new = false; Msg = null; Refresh(); }, !_new && Selected == id, name, Ui.L(Ui.Pct(E.Stake(me, a)), 12, Ui.Text2),
                Ui.L(a.Fleet.Count.ToString(), 12), Ui.L(Ui.Num(a.Last?.Pax ?? 0), 12), Ui.L(Ui.Money(prof), 12, prof < 0 ? Ui.Bad : Ui.Text2));
        }
        if (list.Count == 0) t.AddNote("None.");
        cols.AddChild(t);
        cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });
        var (scroll, body) = Ui.Scroll(0); scroll.SizeFlagsStretchRatio = 1f; cols.AddChild(scroll);
        var col = Ui.Col(10); col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(Ui.Pad(col, 18, 14, 18, 16));
        if (_new) NewForm(col);
        else if (Selected != null && E.Al(St, Selected.Value) is Airline sel) Detail(col, sel);
    }

    void Detail(VBoxContainer col, Airline a)
    {
        var me = Me; var yf = Ui.Yf;
        double stake = E.Stake(me, a); bool mine = a.Owner == me.Id;
        col.AddChild(Ui.Row(10, new ColorRect { Color = Ui.AirlineColour(a), CustomMinimumSize = new Vector2(14, 34) },
            Ui.Col(1, Ui.L(a.Name, 19, Ui.Text, Ui.SemiBold), Ui.L($"{(mine ? "Subsidiary" : "Shareholding")} · {Ui.CityName(a.Home)} · founded {Ui.MonthYear(a.Founded)}", 12, Ui.Muted))));
        var h = a.History.TakeLast(26).ToList();
        double rev = h.Sum(x => x.Revenue), prof = h.Sum(x => x.Profit);
        double value = E.CompanyValue(St, a);
        col.AddChild(Ui.Cards(Ui.Card("You own", Ui.Pct(stake), $"worth {Ui.Money(value * stake)}"), Ui.Card("Revenue, 12 months", Ui.Money(rev)), Ui.Card("Profit, 12 months", Ui.Money(prof), null, prof < 0 ? Ui.Bad : null)));
        col.AddChild(Ui.Cards(Ui.Card("Aircraft", a.Fleet.Count.ToString()), Ui.Card("Routes", a.Routes.Count.ToString()), Ui.Card("Passengers", Ui.Num(a.Last?.Pax ?? 0), "last turn"), Ui.Card("Cash", Ui.Money(a.Cash), null, a.Cash < 0 ? Ui.Bad : null)));
        var div = me.Flow?.Get("dividends") ?? 0;

        // shares
        col.AddChild(Ui.Caps("Shares"));
        var sh = Ui.Row(8);
        var can = E.CanBuyShares(St, me, a);
        foreach (var f in new[] { 0.1, 0.25 })
        {
            double ff = Math.Min(f, 1 - stake); if (ff <= 0.001) continue;
            var b = Ui.Btn($"Buy {Math.Round(ff * 100)}% · {Ui.Money(E.SharePrice(St, me, a, ff))}", () => Act(E.BuyShares(St, me, a, ff), null), "Soft", 12);
            b.Disabled = !can.Ok; if (!can.Ok) b.TooltipText = can.Why;
            sh.AddChild(b);
        }
        if (stake > 0) sh.AddChild(Ui.Btn($"Sell {Math.Round(Math.Min(0.1, stake) * 100)}% · {Ui.Money(value * Math.Min(0.1, stake) * 0.95)}", () => Act(E.SellShares(St, me, a, 0.1), null), null, 12));
        col.AddChild(sh);
        if (!mine) col.AddChild(Ui.L(stake > 0.5 ? "" : $"Control from 51%. Above 50% each share costs 30% more.", 11, Ui.Muted));

        if (mine)
        {
            // money
            col.AddChild(Ui.Caps("Money"));
            var amt = new LineEdit { Text = _amount, PlaceholderText = "Amount", CustomMinimumSize = new Vector2(140, 0) };
            amt.TextChanged += x => _amount = x;
            double Amount() => double.TryParse(_amount.Replace(",", "").Replace("$", ""), out var v) ? E.ToBase(v, Ui.Yf) : 0;
            col.AddChild(Ui.Row(8, amt,
                Ui.Btn("Put in", () => { var v = Amount(); Act(v > 0 ? E.MoveCash(St, me, a, v) : "Enter an amount", "Money moved."); }, "Soft", 12),
                Ui.Btn("Take out", () => { var v = Amount(); Act(v > 0 ? E.MoveCash(St, me, a, -v) : "Enter an amount", "Money moved."); }, null, 12)));

            // aircraft
            var idle = E.IdlePlanes(me).ToList();
            col.AddChild(Ui.Caps("Give a spare aircraft"));
            if (idle.Count == 0) col.AddChild(Ui.L("None.", 12, Ui.Muted));
            else
            {
                var ob = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                foreach (var p in idle) ob.AddItem($"{p.Name} · {Ui.AcName(p.Type)} · {Math.Floor(p.Built)}");
                col.AddChild(Ui.Row(8, ob, Ui.Btn("Give", () => Act(E.GivePlane(St, me, a, idle[ob.Selected].Id), "Aircraft handed over."), "Soft", 12)));
            }

            // its fleet and network
            col.AddChild(Ui.Caps("Fleet"));
            col.AddChild(Ui.P(string.Join(", ", a.Fleet.GroupBy(p => p.Type).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()}× {Ui.AcName(g.Key).Split('/')[0].Trim()}")) is var fl && fl != "" ? fl : "–", 12, Ui.Text2));
            col.AddChild(Ui.Caps("Busiest routes"));
            var g = new GridContainer { Columns = 3 }; g.AddThemeConstantOverride("h_separation", 14); g.AddThemeConstantOverride("v_separation", 3);
            foreach (var (id, rr) in (a.Last?.Routes ?? new()).Where(kv => kv.Value.Suspended == null).OrderByDescending(kv => kv.Value.Pax).Take(8))
            {
                var r = a.Routes.FirstOrDefault(x => x.Id == id); if (r == null) continue;
                g.AddChild(Ui.L(Ui.RouteName(r), 12).With(l => l.SizeFlagsHorizontal = SizeFlags.ExpandFill));
                g.AddChild(Ui.L(Ui.Num(rr.Pax), 12, Ui.Text2, null, HorizontalAlignment.Right));
                g.AddChild(Ui.L(Ui.Pct(rr.Lf), 12, Ui.Muted, null, HorizontalAlignment.Right));
            }
            col.AddChild(g);

            var acts = Ui.Row(8,
                Ui.Btn($"Merge into {me.Name}", () => Confirm.Ask($"Merge {a.Name} into {me.Name}? Its aircraft, routes and debts become yours.", "Merge", () => { E.Merge(St, me, a); Selected = null; Act(null, $"{a.Name} merged."); })),
                Ui.Btn("Sell it", () => Confirm.Ask($"Sell {a.Name}?", "Sell", () => { var e = E.SellSub(St, me, a); Selected = null; Act(e, "Sold."); })));
            col.AddChild(Ui.Gap(4));
            col.AddChild(acts);
        }
        col.AddChild(Ui.Btn("Show its routes", () => H.Open(new AirlinesScreen { Selected = a.Id }), "Flat", 12).With(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin));
    }

    static readonly (string id, string name, double from)[] Kinds =
    {
        ("regional", "Regional", 0), ("leisure", "Holiday", 0), ("legacy", "Network", 0), ("lcc", "Low-cost", 1978),
    };

    void NewForm(VBoxContainer col)
    {
        var me = Me; var yf = Ui.Yf;
        col.AddChild(Ui.L("New subsidiary", 19, Ui.Text, Ui.SemiBold));
        var g = new GridContainer { Columns = 2 }; g.AddThemeConstantOverride("h_separation", 14); g.AddThemeConstantOverride("v_separation", 8);
        col.AddChild(g);
        void Row(string k, Control v) { g.AddChild(Ui.L(k, 13, Ui.Text2)); v.SizeFlagsHorizontal = SizeFlags.ExpandFill; g.AddChild(v); }

        _nameBox = new LineEdit { Text = _name, PlaceholderText = "Name" };
        _nameBox.TextChanged += x => _name = x;
        Row("Name", _nameBox);

        var kinds = Kinds.Where(k => yf >= k.from).ToList();
        var kb = new OptionButton(); foreach (var k in kinds) kb.AddItem(k.name);
        kb.Selected = Math.Max(0, kinds.FindIndex(k => k.id == _kind)); kb.ItemSelected += i => _kind = kinds[(int)i].id;
        Row("Kind", kb);

        // home: search any city you may serve
        _homeSearch = new LineEdit { Text = _q, PlaceholderText = "Search cities", ClearButtonEnabled = true };
        _homeSearch.TextChanged += x => { _q = x; Refresh(); CallDeferred(MethodName.FocusHome); };
        Row("Home", _homeSearch);
        var q = _q.Trim().ToLowerInvariant();
        if (q.Length >= 2)
        {
            var hits = G.Data.Cities.Where(c => yf >= c.Opens && yf < c.Closes && (c.Name.ToLowerInvariant().Contains(q) || c.Country.ToLowerInvariant().Contains(q)) && E.CanServe(me, c.Id, St.Turn).Ok).Take(8).ToList();
            var hb = Ui.Row(6); hb.AddThemeConstantOverride("separation", 6);
            var flow = new HFlowContainer(); flow.AddThemeConstantOverride("h_separation", 6); flow.AddThemeConstantOverride("v_separation", 6);
            foreach (var c in hits) { string id = c.Id; flow.AddChild(Ui.Btn(c.Name, () => { _home = id; _q = ""; Refresh(); }, _home == id ? "Primary" : "Soft", 12)); }
            if (hits.Count == 0) flow.AddChild(Ui.L("None.", 12, Ui.Muted));
            g.AddChild(Ui.L("", 12)); g.AddChild(flow);
        }
        g.AddChild(Ui.L("", 12)); g.AddChild(Ui.L(_home != null ? $"{Ui.CityName(_home)}, {E.CountryAt(_home, yf)}" : "No city chosen", 13, _home != null ? Ui.Text : Ui.Muted));

        // money
        double maxCash = Math.Max(0, me.Cash);
        var sl = new HSlider { MinValue = 0, MaxValue = Math.Max(1, E.Nominal(maxCash, yf)), Step = Math.Max(1000, Math.Round(E.Nominal(maxCash, yf) / 200 / 1000) * 1000), Value = E.Nominal(_cash, yf), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var money = Ui.L(Ui.Money(_cash), 13, Ui.Text);
        sl.ValueChanged += v => { _cash = E.ToBase(v, yf); money.Text = Ui.Money(_cash); };
        Row("Money", Ui.Row(10, sl, money.With(l => l.CustomMinimumSize = new Vector2(90, 0))));

        // aircraft
        var idle = E.IdlePlanes(me).ToList();
        _give.RemoveWhere(id => !idle.Any(p => p.Id == id));
        var planes = Ui.Col(3);
        foreach (var p in idle)
        {
            int id = p.Id;
            var cb = new CheckBox { Text = $"{p.Name} · {Ui.AcName(p.Type)} · {Math.Floor(p.Built)}", ButtonPressed = _give.Contains(id), FocusMode = FocusModeEnum.None };
            cb.AddThemeFontSizeOverride("font_size", 12);
            cb.Toggled += on => { if (on) _give.Add(id); else _give.Remove(id); };
            planes.AddChild(cb);
        }
        if (idle.Count == 0) planes.AddChild(Ui.L("No spare aircraft.", 12, Ui.Muted));
        Row("Aircraft", planes);

        var start = Ui.Btn("Start it", () =>
        {
            var e = E.FoundSubsidiary(St, me, _name, _home, _kind, _cash, _give.ToList(), null);
            if (e != null) { Msg = (e, false); Refresh(); return; }
            var made = E.ActiveAirlines(St).FirstOrDefault(a => a.Owner == me.Id && a.Name == _name.Trim());
            _new = false; Selected = made?.Id; _name = ""; _home = null; _cash = 0; _give.Clear();
            Act(null, "Subsidiary started.");
        }, "Primary");
        col.AddChild(Ui.Row(8, start, Ui.Btn("Cancel", () => { _new = false; Msg = null; Refresh(); })));
    }

    void FocusHome() { if (IsInstanceValid(_homeSearch)) { _homeSearch.GrabFocus(); _homeSearch.CaretColumn = _homeSearch.Text.Length; } }
}
