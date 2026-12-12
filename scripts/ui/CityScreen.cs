using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>The city menu: country, population and demand, then tabs: Overview, My routes, Demand, and Hub for your hubs.</summary>
public partial class CityScreen : Screen
{
    public readonly string CityId;
    public int Tab;
    bool _unserviced;
    int _dSort = 2; bool _dDesc = true;
    public override string Key => "city";
    public override float PanelWidth => 780;

    public CityScreen(string id) { CityId = id; }

    public override void _Ready() { base._Ready(); H.FocusCity = CityId; }
    public override void _ExitTree() { if (H != null && H.FocusCity == CityId) H.FocusCity = null; }

    protected override void Build(VBoxContainer root)
    {
        var me = Me; var yf = Ui.Yf; var c = Ui.City(CityId);
        string hub = me.Hubs.Get(CityId);
        string kicker = hub == "hub" ? "YOUR HUB" : hub == "focus" ? "YOUR FOCUS CITY" : me.Offices.Contains(CityId) ? "YOUR OFFICE" : "CITY";
        var show = new CheckButton { Text = "Show its routes on the map", ButtonPressed = H.FocusCity == CityId, FocusMode = FocusModeEnum.None };
        show.AddThemeFontSizeOverride("font_size", 13);
        show.Toggled += v => { if (v) H.FocusOnCity(CityId); else H.ClearFocus(); };
        Header(root, Ui.ShortName(c.Name), kicker, show);

        // headline figures
        string sov = E.Sovereign(CityId, yf);
        double pop = Ui.Population(c, yf);
        double inc = E.IncomePerHead(CityId, yf);
        root.AddChild(Ui.Pad(Ui.Cards(
            Ui.Card("Country", sov, sov != c.Country ? "today " + c.Country : null),
            Ui.Card("Population", pop > 0 ? Ui.People(pop) : "–", "metro area"),
            Ui.Card("Income per head", inc > 0 ? Ui.Money(inc) : "–", "a year"),
            Ui.Card("Peak season", SeasonShort(c), c.SeasonAmp > 0 && c.Season != "none" ? $"−{Math.Round(c.SeasonAmp * 100)}% off-peak" : null)), 16, 0, 16, 8));

        var names = new List<string> { "Overview", $"My routes ({MyRoutes().Count})", "Demand" };
        if (hub != null) names.Add(hub == "hub" ? "Hub" : "Focus city");
        if (Tab >= names.Count) Tab = 0;
        root.AddChild(Ui.Pad(Tabs.Make(names, Tab, i => { Tab = i; Refresh(); }), 20, 0, 20, 0));
        root.AddChild(Ui.HLine());
        switch (Tab)
        {
            case 1: RoutesTab(root); break;
            case 2: DemandTab(root); break;
            case 3: HubTab(root); break;
            default: Overview(root); break;
        }
    }

    List<Route> MyRoutes() => Me.Routes.Where(r => r.A == CityId || r.B == CityId || r.Stops.Contains(CityId)).ToList();

    List<(string id, double q, double d, double[] mix, double tour)> _markets;
    /// <summary>Every market from this city: weekly passengers each way, distance, the four traveller types and the holiday share.</summary>
    List<(string id, double q, double d, double[] mix, double tour)> Markets()
    {
        if (_markets != null) return _markets;
        var yf = Ui.Yf; var list = new List<(string, double, double, double[], double)>();
        foreach (var x in G.Data.Cities)
        {
            if (x.Id == CityId || Engine.CityS(x, yf) <= 0) continue;
            var mk = E.MarketOf(CityId, x.Id, St.Turn);
            if (mk.Q > 0) list.Add((x.Id, mk.Q, mk.D, E.Mix(yf, mk.TourShare, mk.BizShare), mk.TourShare));
        }
        return _markets = list.OrderByDescending(m => m.Item2).ToList();
    }

    // ---------- overview ----------
    void Overview(VBoxContainer root)
    {
        var me = Me; var yf = Ui.Yf; var c = Ui.City(CityId);
        var (scroll, body) = Ui.Scroll(14);
        root.AddChild(Ui.Pad(scroll, 20, 14, 12, 0).With(m => m.SizeFlagsVertical = SizeFlags.ExpandFill));
        var inner = Ui.Col(14); inner.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(Ui.Pad(inner, 0, 0, 8, 10));

        var can = E.CanServe(me, CityId, St.Turn);
        double tz = E.Tz(CityId);
        inner.AddChild(Ui.L($"{c.Region} · airports {c.Codes} · UTC{(tz >= 0 ? "+" : "")}{tz}", 12, Ui.Muted));
        if (!can.Ok) inner.AddChild(Ui.Boxed(Ui.P(can.Why, 13, Ui.Bad), Ui.AlertBg, Ui.AlertEdge, 8, 10));

        var left = Ui.Col(6); var right = Ui.Col(6);
        left.SizeFlagsHorizontal = right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // who wants to fly from here, and where to
        left.AddChild(Ui.Caps("Passengers a week, each way"));
        var mk = Markets(); var types = new double[4]; double tour = 0, total = 0;
        foreach (var m in mk) { for (int i = 0; i < 4; i++) types[i] += m.q * m.mix[i]; tour += m.q * m.tour; total += m.q; }
        var tg = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tg.AddThemeConstantOverride("h_separation", 10); tg.AddThemeConstantOverride("v_separation", 3);
        void Bar(string name, double v, Color col)
        {
            tg.AddChild(Ui.L(name, 12, Ui.Text2).With(l => l.CustomMinimumSize = new Vector2(110, 0)));
            tg.AddChild(Ui.Meter(total > 0 ? v / total : 0, col, 7).With(x => { x.SizeFlagsHorizontal = SizeFlags.ExpandFill; x.SizeFlagsVertical = SizeFlags.ShrinkCenter; }));
            tg.AddChild(Ui.L(Ui.Num(v), 12, Ui.Text, null, HorizontalAlignment.Right).With(l => l.CustomMinimumSize = new Vector2(56, 0)));
        }
        for (int i = 0; i < 4; i++) Bar(Engine.TYPES[i], types[i], Ui.Series[i]);
        Bar("Holiday trips", tour, Ui.Series[4]);
        tg.AddChild(Ui.L("All", 12, Ui.Text, Ui.SemiBold)); tg.AddChild(new Control()); tg.AddChild(Ui.L(Ui.Num(total), 12, Ui.Text, Ui.SemiBold, HorizontalAlignment.Right));
        left.AddChild(tg);
        left.AddChild(Ui.Gap(4));
        left.AddChild(Ui.Caps("Top destinations"));
        var dg = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        dg.AddThemeConstantOverride("h_separation", 12); dg.AddThemeConstantOverride("v_separation", 2);
        foreach (var h in new[] { "", "Distance", "A week", "Business · holiday" }) dg.AddChild(Ui.L(h, 11, Ui.Muted));
        foreach (var m in mk.Take(10))
        {
            dg.AddChild(Ui.L(Ui.CityName(m.id), 12, Ui.Text).With(l => { l.SizeFlagsHorizontal = SizeFlags.ExpandFill; l.ClipText = true; }));
            dg.AddChild(Ui.L(Ui.Miles(m.d), 12, Ui.Text2, null, HorizontalAlignment.Right));
            dg.AddChild(Ui.L(Ui.Num(m.q), 12, Ui.Text, null, HorizontalAlignment.Right));
            dg.AddChild(Ui.L($"{Ui.Pct(m.mix[3])} · {Ui.Pct(m.tour)}", 12, Ui.Text2, null, HorizontalAlignment.Right));
        }
        left.AddChild(dg);
        if (!string.IsNullOrEmpty(c.Note)) left.AddChild(Ui.P(c.Note, 12, Ui.Text2));

        var ap = E.Airport(St, CityId);
        right.AddChild(Ui.Caps("Airport"));
        var kv = new GridContainer { Columns = 2 }; kv.AddThemeConstantOverride("h_separation", 16); kv.AddThemeConstantOverride("v_separation", 4);
        void KV(string k, string v) { kv.AddChild(Ui.L(k, 13, Ui.Text2)); kv.AddChild(Ui.L(v, 13, Ui.Text)); }
        KV("Level", $"{ap.Level}{(ap.Up > 0 ? $", level {ap.Level + 1} being built" : "")}");
        KV("Departures an hour", Ui.Num(E.SlotCap(St, me, CityId)));
        KV("Longest runway", Ui.Num(E.Runway(St, CityId)) + " ft" + (ap.WorksDone >= 0 ? $" · +{Ui.Num(ap.WorksFeet)} ft from {Ui.MonthYear(ap.WorksDone)}" : ""));
        var use = E.SlotUse(St).GetValueOrDefault(CityId) ?? new short[168];
        double cap = E.SlotCap(St, me, CityId);
        int fullHours = Enumerable.Range(0, 24).Count(h => Enumerable.Range(0, 7).Min(d => cap - use[d * 24 + h]) <= 0);
        KV("Full hours (busiest day)", fullHours == 0 ? "none" : fullHours.ToString());
        right.AddChild(kv);
        if (ap.WorksDone < 0 && !E.Classic && E.CanServe(me, CityId, St.Turn).Ok)
        {
            var ext = Ui.Btn($"Extend runway +{Ui.Num(G.Data.RunwayWorksFeet)} ft · {Ui.Money(E.RunwayWorksCost(St, me, CityId))} · {Math.Round(G.Data.RunwayWorksTurns / 26.0 * 12)} months",
                () => Confirm.Ask($"Extend {Ui.CityName(CityId)}'s runway by {Ui.Num(G.Data.RunwayWorksFeet)} ft for {Ui.Money(E.RunwayWorksCost(St, me, CityId))}?", "Extend runway",
                    () => Act(E.StartRunwayWorks(St, me, CityId), "Runway works started.")), "Flat", 12);
            ext.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            right.AddChild(ext);
        }
        right.AddChild(Ui.Gap(4));
        right.AddChild(Ui.Caps("Airlines here"));
        var here = E.ActiveAirlines(St).Where(a => a.Offices.Contains(CityId) || a.Routes.Any(r => r.A == CityId || r.B == CityId))
            .Select(a => (a, n: a.Routes.Count(r => r.A == CityId || r.B == CityId))).OrderByDescending(x => x.a.Player).ThenByDescending(x => x.n).ToList();
        var ag = new GridContainer { Columns = 2 }; ag.AddThemeConstantOverride("h_separation", 16); ag.AddThemeConstantOverride("v_separation", 4);
        foreach (var (a, n) in here.Take(8))
        {
            string role = a.Hubs.Get(CityId) == "hub" ? " · hub" : a.Hubs.Get(CityId) == "focus" ? " · focus city" : "";
            var nm = Ui.Btn(a.Name + (a.Player ? " (you)" : "") + role, a.Player ? null : () => H.Open(new AirlinesScreen { Selected = a.Id }), "Flat", 13);
            nm.Alignment = HorizontalAlignment.Left; nm.AddThemeColorOverride("font_color", a.Player ? Ui.Accent : Ui.Text);
            nm.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            ag.AddChild(nm); ag.AddChild(Ui.L($"{n} route{(n == 1 ? "" : "s")}", 13, Ui.Text2));
        }
        if (here.Count > 8) { ag.AddChild(Ui.L($"and {here.Count - 8} more", 12, Ui.Muted)); ag.AddChild(new Control()); }
        if (here.Count == 0) right.AddChild(Ui.L("No airline flies here yet.", 13, Ui.Muted)); else right.AddChild(ag);
        inner.AddChild(Ui.Row(20, left, right));

        // actions
        var acts = Ui.Row(8);
        bool office = me.Offices.Contains(CityId); string hub = me.Hubs.Get(CityId);
        if (can.Ok)
        {
            if (hub != null) acts.AddChild(Ui.Btn($"New route from {Ui.ShortName(c.Name)}", () => H.Open(new RouteEditor(null, CityId)), "Primary"));
            else acts.AddChild(Ui.Btn($"Plan a route to {Ui.ShortName(c.Name)}", () => H.Open(new RouteEditor(null, HomeHub(), CityId)), "Primary"));
            if (!office) acts.AddChild(Ui.Btn($"Open office · {Ui.Money(E.OfficeCost(St, me, CityId))} + {Ui.Money(OfficeRun(me))} a turn", () => Act(E.OpenOffice(St, me, CityId), "Office opened.")));
            else if (hub == null)
            {
                acts.AddChild(Ui.Btn($"Make focus city ({Ui.Money(E.HubCost(St, me, "focus", CityId))})", () => Act(E.SetHub(St, me, CityId, "focus"), "Done.")));
                acts.AddChild(Ui.Btn($"Make hub ({Ui.Money(E.HubCost(St, me, "hub", CityId))})", () => Act(E.SetHub(St, me, CityId, "hub"), "Done.")));
            }
            if (office && CityId != me.Home && hub == null) acts.AddChild(Ui.Btn("Close office", () => Act(E.CloseOffice(St, me, CityId), "Office closed.")));
        }
        root.AddChild(Ui.HLine());
        root.AddChild(Ui.Pad(acts, 20, 12, 20, 14));
    }

    double OfficeRun(Airline me) => 16000 * E.WageFactor(me, Ui.Yf) * (E.Foreign(St, me, CityId) ? 1.5 : 1);

    string HomeHub() { var me = Me; return me.Hubs.ContainsKey(me.Home) ? me.Home : me.Hubs.KeyList().FirstOrDefault() ?? me.Home; }

    static string SeasonShort(City c) => c.Season switch
    {
        "summer_n" => "May–Sep", "summer_s" => "Nov–Mar", "winter" => "Winter (ski)", "tropical" => "Northern winter", _ => "All year",
    };

    static string Season(City c) => c.Season switch
    {
        "summer_n" => "Summer, May to September" + (c.SeasonAmp > 0 ? $". Demand is about {Math.Round(c.SeasonAmp * 100)}% lower in winter." : "."),
        "summer_s" => "Southern summer, November to March" + (c.SeasonAmp > 0 ? $". Demand is about {Math.Round(c.SeasonAmp * 100)}% lower in winter." : "."),
        "winter" => "Winter, for skiing.",
        "tropical" => "Winter sun: busiest when it's cold up north.",
        _ => "Busy all year.",
    };

    // ---------- my routes ----------
    void RoutesTab(VBoxContainer root)
    {
        var me = Me; var L = me.Last?.Routes ?? new Dictionary<int, RouteReport>();
        var t = new Table(new[] { new Table.Column("Route", 2f), new Table.Column("Flights / wk", 0.9f), new Table.Column("Occupancy", 0.9f), new Table.Column("Profit", 1f, true) });
        foreach (var r in MyRoutes().OrderByDescending(r => L.GetValueOrDefault(r.Id)?.Profit ?? double.NegativeInfinity))
        {
            var x = L.GetValueOrDefault(r.Id); bool has = x != null && !double.IsNaN(x.Profit);
            var rr = r;
            t.AddRow(() => H.Open(new RoutesScreen { Selected = rr.Id }), false,
                Ui.Col(1, Ui.L(Ui.RouteName(r), 14, Ui.Text, Ui.SemiBold), Ui.L(r.Stops.Count > 0 ? "via " + string.Join(", ", r.Stops.Select(Ui.CityName)) : Ui.Miles(E.RouteDist(r)), 12, Ui.Muted)),
                Ui.L(Engine.RouteFreq(r).ToString()), Ui.L(has ? Ui.Pct(x.Lf) : "–"),
                Ui.L(has ? Ui.MoneySigned(x.Profit) : "–", 14, !has ? Ui.Muted : x.Profit < 0 ? Ui.Bad : Ui.Good, null, HorizontalAlignment.Right));
        }
        if (t.RowCount == 0) t.AddNote("None.");
        root.AddChild(t);
    }

    // ---------- demand ----------
    void DemandTab(VBoxContainer root)
    {
        var me = Me; var yf = Ui.Yf;
        var flown = new Dictionary<string, List<Airline>>();
        foreach (var a in E.ActiveAirlines(St))
            foreach (var r in a.Routes)
            {
                string other = r.A == CityId ? r.B : r.B == CityId ? r.A : null;
                if (other == null) continue;
                if (!flown.TryGetValue(other, out var l)) flown[other] = l = new List<Airline>();
                if (!l.Contains(a)) l.Add(a);
            }
        var uns = new CheckBox { Text = "Unserviced", ButtonPressed = _unserviced, FocusMode = FocusModeEnum.None };
        uns.AddThemeFontSizeOverride("font_size", 13);
        uns.Toggled += v => { _unserviced = v; Refresh(); };
        root.AddChild(Ui.Pad(Ui.Row(10, Ui.Spacer(), uns), 20, 8, 20, 0));

        bool hubHere = me.Hubs.ContainsKey(CityId);
        var rows = Markets().Where(m => !_unserviced || !flown.ContainsKey(m.id)).ToList();
        Func<(string id, double q, double d, double[] mix, double tour), double> key = _dSort switch { 1 => m => m.d, _ => m => m.q };
        rows = _dSort == 0 ? (_dDesc ? rows.OrderByDescending(m => Ui.CityName(m.id)) : rows.OrderBy(m => Ui.CityName(m.id))).ToList()
            : (_dDesc ? rows.OrderByDescending(key) : rows.OrderBy(key)).ToList();
        var t = new Table(new[] { new Table.Column("Destination", 1.3f), new Table.Column("Distance", 0.8f), new Table.Column("Demand", 0.9f), new Table.Column("Flown by", 1.3f), new Table.Column("", 0.9f, true, false) },
            _dSort, _dDesc, c => { if (c == _dSort) _dDesc = !_dDesc; else { _dSort = c; _dDesc = c != 0; } Refresh(); });
        foreach (var (id, q, d, _, _) in rows.Take(80))
        {
            var who = flown.GetValueOrDefault(id) ?? new List<Airline>();
            bool mine = who.Any(a => a.Player);
            int others = who.Count(a => !a.Player);
            string by = mine ? (others > 0 ? $"You + {others} other{(others > 1 ? "s" : "")}" : "Only you") : others == 0 ? "Nobody" : others == 1 ? who.First(a => !a.Player).Name : $"{others} airlines";
            Control act;
            if (mine) act = Ui.L("You fly it", 13, Ui.Good, null, HorizontalAlignment.Right);
            else
            {
                string from = hubHere ? CityId : me.Hubs.ContainsKey(id) ? id : null;
                string to = from == CityId ? id : CityId;
                if (from == null) { from = HomeHub(); to = id; }
                var b = Ui.Btn("Open route", () => H.Open(new RouteEditor(null, from, to)), "Soft");
                b.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
                act = b;
            }
            string did = id;
            t.AddRow(null, false, Ui.L(Ui.CityName(id), 14, Ui.Text, Ui.SemiBold), Ui.L(Ui.Miles(d), 13, Ui.Text2), Ui.L(Ui.Num(q)), Ui.L(by, 13, Ui.Text2), act);
        }
        root.AddChild(t);
    }

    // ---------- hub ----------
    void HubTab(VBoxContainer root)
    {
        var me = Me; var yf = Ui.Yf; string kind = me.Hubs.Get(CityId);
        var am = E.Amen(me, CityId);
        var based = me.Fleet.Where(p => p.Base == CityId).ToList();
        int dep = (int)E.Departures(me).Get(CityId);
        var (scroll, body) = Ui.Scroll(10);
        root.AddChild(Ui.Pad(scroll, 20, 12, 12, 0).With(m => m.SizeFlagsVertical = SizeFlags.ExpandFill));
        var inner = Ui.Col(10); inner.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(Ui.Pad(inner, 0, 0, 8, 10));
        inner.AddChild(Ui.L($"{dep} of your flights a week · {based.Count} aircraft based here · {Ui.Num(E.SlotCap(St, me, CityId))} departures an hour for you", 13, Ui.Text2));
        inner.AddChild(Ui.Caps("Facilities"));
        var t = new Table(new[] { new Table.Column("Facility", 2.6f, false, false), new Table.Column("Build", 0.8f, true, false), new Table.Column("A turn", 0.8f, true, false), new Table.Column("", 1f, true, false) }, padX: 0).NoScroll();
        foreach (var A in G.Data.Amenities)
        {
            var c = E.AmenCost(St, me, A.Key, CityId); bool on = am.Get(A.Key), early = yf < A.From;
            Control act = early ? Ui.L($"from {A.From}", 12, Ui.Muted, null, HorizontalAlignment.Right)
                : on ? Ui.Btn("Close", () => Act(E.SetAmenity(St, me, CityId, A.Key, false), "Closed."), null, 12)
                : Ui.Btn("Build", () => Act(E.SetAmenity(St, me, CityId, A.Key, true), "Built."), "Soft");
            act.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            t.AddRow(null, false, Ui.Col(1, Ui.L(A.Name + (on ? "  ✓" : ""), 14, on ? Ui.Good : Ui.Text, Ui.SemiBold), Ui.P(A.Desc, 12, Ui.Muted)), Ui.L(Ui.Money(c.setup)), Ui.L(Ui.Money(c.run)), act);
        }
        inner.AddChild(t);
        inner.AddChild(Ui.Caps("Aircraft based here"));
        inner.AddChild(Ui.P(based.Count > 0 ? string.Join(", ", based.Select(p => $"{p.Name} ({Ui.AcName(p.Type)})")) : "None", 13, Ui.Text2));
        var acts = Ui.Row(8, Ui.Btn($"New route from {Ui.CityName(CityId)}", () => H.Open(new RouteEditor(null, CityId)), "Primary"));
        if (CityId != me.Home) acts.AddChild(Ui.Btn($"Stop being a {(kind == "hub" ? "hub" : "focus city")}", () => Act(E.SetHub(St, me, CityId, null), "Done.")));
        root.AddChild(Ui.HLine());
        root.AddChild(Ui.Pad(acts, 20, 12, 20, 14));
    }
}
