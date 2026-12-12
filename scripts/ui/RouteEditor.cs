using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>
/// The route planner. Without a destination: every destination from the chosen hub with its market and competition.
/// With one, three columns: the market (demand by traveller type, competition, slots), aircraft and timetable
/// (pick a type, then an airframe that has room in its week, then departures), and fares, on-board service and the forecast.
/// </summary>
public partial class RouteEditor : Screen
{
    public override string Key => "routes";
    public override float PanelWidth => 1760;
    readonly Route _r; readonly bool _isNew;
    string _q = "", _stopQ = "";
    LineEdit _search, _stopSearch;
    string _type; int? _plane;
    int _dSort = 3; bool _dDesc = true;
    /// <summary>Open with this aircraft chosen (from the fleet screen).</summary>
    public int? StartPlane { set { _plane = value; var me = Game.Instance.Engine.Me(Game.Instance.State); _type = me.Fleet.FirstOrDefault(p => p.Id == value)?.Type ?? _type; } }
    /// <summary>Departures in the timetable (for the click test).</summary>
    public int Departures => _r.Sched?.Count ?? 0;

    /// <param name="existing">route to edit, or null for a new one</param>
    /// <param name="from">origin for a new route (one of your hubs)</param>
    /// <param name="to">destination for a new route, if already chosen</param>
    public RouteEditor(Route existing, string from, string to = null)
    {
        var me = Game.Instance.Engine.Me(Game.Instance.State);
        if (existing != null) { _r = existing.JsonCopy(); _isNew = false; }
        else
        {
            _isNew = true;
            from ??= me.Hubs.ContainsKey(me.Home) ? me.Home : me.Hubs.KeyList().FirstOrDefault() ?? me.Home;
            _r = new Route { Id = 0, A = from, B = to, Stops = new(), Flights = new() };
            ResetFares();
        }
    }

    void ResetFares()
    {
        if (_r.B == null) return;
        var f = E.DefaultFares(E.Dist(_r.A, _r.B), Ui.Yf);
        _r.Fares = new Fares { F = f.F, J = f.J, Y = f.Y };
    }

    public override void _ExitTree() { if (H != null) { H.Draft = null; if (H.Scene != null) H.Scene.PickCity = null; } }

    static readonly Color Amber = new("#e8b25a");
    static string Code(string id) => (Ui.City(id).Codes ?? id).Split('/')[0];

    protected override void Build(VBoxContainer root)
    {
        if (_r.B == null) { ChooseDestination(root); return; }
        H.Draft = Engine.RoutePoints(_r);
        var me = Me;
        _r.Sched ??= E.SchedOf(_r).Select(s => s.Clone()).ToList();
        var comp = E.CompileSched(St, me, _r);
        _r.Flights = comp.Flights;
        var est = E.EstimateRoute(St, me, _r);

        var tools = new List<Control>();
        if (_isNew)
        {
            // any hub or focus city can be the origin
            var hubs = me.Hubs.KeyList().Where(h => h != _r.B).ToList();
            if (!hubs.Contains(_r.A)) hubs.Insert(0, _r.A);
            var ob = new OptionButton(); ob.AddThemeFontSizeOverride("font_size", 12);
            foreach (var h in hubs) ob.AddItem($"From {Ui.CityName(h)}{(me.Hubs.Get(h) == "focus" ? " (focus)" : "")} · {Ui.Miles(E.Dist(h, _r.B))}");
            ob.Selected = Math.Max(0, hubs.IndexOf(_r.A));
            ob.ItemSelected += i => { _r.A = hubs[(int)i]; _r.Sched = new(); _r.Flights = new(); _r.Stops.Clear(); _plane = null; ResetFares(); Msg = null; Refresh(); };
            tools.Add(ob);
            tools.Add(Ui.Btn("Change destination", () => { _r.B = null; _r.Sched = new(); _r.Flights = new(); _r.Stops.Clear(); Msg = null; Refresh(); }, null, 12));
        }
        Header(root, Ui.RouteName(_r), _isNew ? "NEW ROUTE" : "ROUTE", tools.ToArray());

        var cols = Ui.Row(0); cols.SizeFlagsVertical = SizeFlags.ExpandFill;
        root.AddChild(cols);
        Control Column(Control content, float ratio, bool line = true)
        {
            var (sc, body) = Ui.Scroll(0);
            body.AddChild(Ui.Pad(content, 16, 4, 14, 14));
            sc.SizeFlagsStretchRatio = ratio;
            if (line && cols.GetChildCount() > 0) cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });
            cols.AddChild(sc);
            return sc;
        }
        Column(MarketColumn(est), 0.95f);
        Column(AircraftColumn(comp), 1.3f);
        Column(MoneyColumn(est), 0.95f);

        var save = Ui.Btn(_isNew ? "Open route" : "Save changes", Save, "Primary");
        var acts = Ui.Row(8, save, Ui.Btn("Cancel", () => H.Open(new RoutesScreen { Selected = _isNew ? null : _r.Id })));
        if (!_isNew) acts.AddChild(Ui.Btn("Close route", () => Confirm.Ask($"Close {Ui.RouteName(_r)}? Its aircraft become free.", "Close route", () => { E.CloseRoute(St, Me, _r.Id); H.Open(new RoutesScreen { Msg = ("Route closed.", true) }); })));
        int deps = _r.Flights.Sum(f => f.Days.Sum());
        acts.AddChild(Ui.Spacer());
        acts.AddChild(Ui.L($"{deps} round trips a week", 12, deps == 0 ? Ui.Bad : Ui.Text2));
        var need = E.NeedOffices(me, _r);
        if (need.Count > 0) acts.AddChild(Ui.L($"New office{(need.Count > 1 ? "s" : "")}: {string.Join(", ", need.Select(Ui.CityName))} · {Ui.Money(need.Sum(i => E.OfficeCost(St, me, i)))}", 12, Ui.Accent));
        root.AddChild(Ui.HLine());
        root.AddChild(Ui.Pad(acts, 16, 8, 16, 10));
    }

    void Save()
    {
        var me = Me; var need = E.NeedOffices(me, _r);
        var err = E.SaveRoute(St, me, _r, openOffices: true);
        if (err != null) { Msg = (err, false); Refresh(); return; }
        H.Draft = null;
        var saved = me.Routes.FirstOrDefault(x => x.A == _r.A && x.B == _r.B && string.Join(",", x.Stops) == string.Join(",", _r.Stops));
        string msg = need.Count > 0 ? $"Route saved; opened {string.Join(", ", need.Select(Ui.CityName))} office{(need.Count > 1 ? "s" : "")}." : "Route saved.";
        H.Open(new RoutesScreen { Selected = saved?.Id, Msg = (msg, true) });
    }

    // =====================================================================
    // no destination yet: every market from the hub
    // =====================================================================
    void ChooseDestination(VBoxContainer root)
    {
        var me = Me; var yf = Ui.Yf;
        H.Draft = null;
        Header(root, "New route");
        var hubs = me.Hubs.KeyList(); if (hubs.Count == 0) hubs.Add(me.Home);
        var ob = new OptionButton();
        foreach (var h in hubs) ob.AddItem(Ui.CityName(h) + (me.Hubs.Get(h) == "focus" ? " (focus)" : ""));
        ob.Selected = Math.Max(0, hubs.IndexOf(_r.A));
        ob.ItemSelected += i => { _r.A = hubs[(int)i]; Refresh(); };
        _search = new LineEdit { Text = _q, PlaceholderText = "Search cities", ClearButtonEnabled = true, CustomMinimumSize = new Vector2(280, 0) };
        _search.TextChanged += t => { _q = t; Refresh(); };
        var pick = Ui.Btn("Pick on the globe", () => { H.Scene.PickCity = id => { if (id != _r.A) { _r.B = id; ResetFares(); } Refresh(); }; Refresh(); });
        root.AddChild(Ui.Pad(Ui.Row(10, Ui.L("From", 12, Ui.Muted), ob, _search, pick), 16, 0, 16, 8));
        if (_q != "") CallDeferred(MethodName.FocusSearch);

        // who flies where from here
        var flown = new Dictionary<string, List<Airline>>();
        foreach (var a in E.ActiveAirlines(St))
            foreach (var r in a.Routes)
            {
                string other = r.A == _r.A ? r.B : r.B == _r.A ? r.A : null;
                if (other == null) continue;
                if (!flown.TryGetValue(other, out var l)) flown[other] = l = new List<Airline>();
                if (!l.Contains(a)) l.Add(a);
            }
        double maxRange = me.Fleet.Count > 0 ? me.Fleet.Max(p => E.ACI[p.Type].Range) : 0;
        var q = _q.Trim().ToLowerInvariant();
        var list = new List<(string id, double q, double d, double biz, double tour)>();
        foreach (var c in G.Data.Cities)
        {
            if (c.Id == _r.A || Engine.CityS(c, yf) <= 0) continue;
            if (q != "" && !(c.Name + " " + c.Country + " " + c.Codes).ToLowerInvariant().Contains(q)) continue;
            var mk = E.MarketOf(_r.A, c.Id, St.Turn);
            if (mk.Q <= 0 && q == "") continue;
            var mix = E.Mix(yf, mk.TourShare, mk.BizShare);
            list.Add((c.Id, mk.Q, mk.D, mix[3], mk.TourShare));
        }
        Func<(string id, double q, double d, double biz, double tour), IComparable> key = _dSort switch
        {
            0 => m => Ui.CityName(m.id), 1 => m => Ui.City(m.id).Country, 2 => m => m.d, 4 => m => m.biz, 5 => m => m.tour,
            6 => m => flown.GetValueOrDefault(m.id)?.Count ?? 0, _ => m => m.q,
        };
        var rows = (_dDesc ? list.OrderByDescending(key) : list.OrderBy(key)).Take(150).ToList();
        var t = new Table(new[] { new Table.Column("Destination", 1.3f), new Table.Column("Country", 1.1f), new Table.Column("Distance", 0.7f, true), new Table.Column("Passengers / wk", 0.9f, true),
                new Table.Column("Business", 0.6f, true), new Table.Column("Holiday", 0.6f, true), new Table.Column("Flown by", 1.4f), new Table.Column("", 0.6f, true, false) },
            _dSort, _dDesc, c => { if (c == _dSort) _dDesc = !_dDesc; else { _dSort = c; _dDesc = c is >= 2; } Refresh(); });
        foreach (var m in rows)
        {
            string did = m.id;
            var who = flown.GetValueOrDefault(m.id) ?? new List<Airline>();
            bool mine = who.Any(a => a.Player); int others = who.Count(a => !a.Player);
            string by = mine ? (others > 0 ? $"You + {others}" : "You") : others == 0 ? "–" : others == 1 ? who.First(a => !a.Player).Name : $"{others} airlines";
            var can = E.CanServe(me, m.id, St.Turn);
            var b = Ui.Btn("Plan", () => { _r.B = did; ResetFares(); Msg = null; Refresh(); }, "Soft"); b.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; b.Disabled = !can.Ok;
            if (!can.Ok) b.TooltipText = can.Why;
            t.AddRow(can.Ok ? () => { _r.B = did; ResetFares(); Msg = null; Refresh(); } : null, false,
                Ui.L(Ui.CityName(m.id), 13, can.Ok ? Ui.Text : Ui.Faint, Ui.SemiBold), Ui.L(Ui.City(m.id).Country, 12, Ui.Muted),
                Ui.L(Ui.Miles(m.d), 12, maxRange > 0 && m.d > maxRange ? Ui.Bad : Ui.Text2), Ui.L(Ui.Num(m.q), 12), Ui.L(Ui.Pct(m.biz), 12, Ui.Text2), Ui.L(Ui.Pct(m.tour), 12, Ui.Text2),
                Ui.L(by, 12, mine ? Ui.Good : Ui.Text2), b);
        }
        if (rows.Count == 0) t.AddNote("None.");
        root.AddChild(t);
    }
    void FocusSearch() { if (IsInstanceValid(_search)) { _search.GrabFocus(); _search.CaretColumn = _q.Length; } }

    // =====================================================================
    // column 1: the market
    // =====================================================================
    Control MarketColumn(Engine.Estimate est)
    {
        var me = Me; var yf = Ui.Yf; var col = Ui.Col(8);
        var mk = est.Mk; var pts = Engine.RoutePoints(_r); var legs = E.Legs(_r);

        // path, with fuel stops
        var path = new HFlowContainer(); path.AddThemeConstantOverride("h_separation", 6); path.AddThemeConstantOverride("v_separation", 2);
        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) path.AddChild(Ui.L($"— {Ui.Miles(legs[i - 1].d)} →", 11, Ui.Muted));
            path.AddChild(Ui.L(Ui.CityName(pts[i]), 13, Ui.Text, Ui.SemiBold));
            if (i > 0 && i < pts.Count - 1) { int k = i - 1; path.AddChild(Ui.Btn("×", () => { _r.Stops.RemoveAt(k); Refresh(); }, "Flat", 12)); }
        }
        col.AddChild(path);
        if (_r.Stops.Count < 4)
        {
            _stopSearch = new LineEdit { Text = _stopQ, PlaceholderText = "Fuel stop", ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _stopSearch.TextChanged += t => { _stopQ = t; Refresh(); };
            var sug = Ui.Btn("Suggest stops", () =>
            {
                var type = _type ?? me.Fleet.OrderByDescending(p => E.ACI[p.Type].Range).FirstOrDefault()?.Type;
                if (type == null) { Msg = ("No aircraft.", false); Refresh(); return; }
                var s = E.SuggestStops(St, me, new Route { A = _r.A, B = _r.B }, type);
                if (s == null) Msg = ($"No chain of stops works for the {Ui.AcName(type)}.", false);
                else { _r.Stops = s; Msg = null; }
                Refresh();
            }, null, 12);
            col.AddChild(Ui.Row(6, _stopSearch, sug));
            if (_stopQ != "")
            {
                CallDeferred(MethodName.FocusStop);
                foreach (var c in G.Data.Cities.Where(c => !pts.Contains(c.Id) && yf >= c.Opens && yf < c.Closes && (c.Name + " " + c.Codes).ToLowerInvariant().Contains(_stopQ.ToLowerInvariant())).Take(6))
                {
                    string cid = c.Id;
                    col.AddChild(Ui.Row(8, Ui.L(Ui.ShortName(c.Name), 12), Ui.L(c.Country, 11, Ui.Muted), Ui.Spacer(), Ui.Btn("Add", () => { _r.Stops.Add(cid); _stopQ = ""; Refresh(); }, "Soft")));
                }
            }
        }
        double tzA = E.Tz(_r.A), tzB = E.Tz(_r.B);
        string Tz(double z) => "UTC" + (z >= 0 ? "+" : "−") + Math.Abs(z).ToString(CultureInfo.InvariantCulture);
        col.AddChild(Ui.L($"{Code(_r.A)} {Tz(tzA)} · {Code(_r.B)} {Tz(tzB)}", 11, Ui.Muted));

        // demand
        var mix = E.Mix(yf, mk.TourShare, mk.BizShare);
        var ft = _type ?? me.Fleet.FirstOrDefault(p => E.RangeOk(p.Type, _r))?.Type;
        col.AddChild(Ui.Cards(Ui.Card("Passengers / wk", Ui.Num(mk.Q), "each way"), Ui.Card("Distance", Ui.Miles(est.D)), Ui.Card("Flight time", ft != null ? Ui.Hm(E.BlockMin(ft, _r)) : "–", ft != null ? Ui.AcName(ft).Split('/')[0].Trim() : null)));
        col.AddChild(Ui.Caps("Who travels"));
        var g = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("h_separation", 8); g.AddThemeConstantOverride("v_separation", 2);
        void Bar(string n, double v, double share, Color c)
        {
            g.AddChild(Ui.L(n, 12, Ui.Text2).With(l => l.CustomMinimumSize = new Vector2(104, 0)));
            g.AddChild(Ui.Meter(share, c, 7).With(x => { x.SizeFlagsHorizontal = SizeFlags.ExpandFill; x.SizeFlagsVertical = SizeFlags.ShrinkCenter; }));
            g.AddChild(Ui.L($"{Ui.Num(v)} · {Ui.Pct(share)}", 12, Ui.Text, null, HorizontalAlignment.Right).With(l => l.CustomMinimumSize = new Vector2(92, 0)));
        }
        for (int i = 0; i < 4; i++) Bar(Engine.TYPES[i], mk.Q * mix[i], mix[i], Ui.Series[i]);
        Bar("Holiday trips", mk.Qt, mk.TourShare, Ui.Series[4]);
        col.AddChild(g);
        string Season(City c) => c.Season switch { "summer_n" => "May–Sep", "summer_s" => "Nov–Mar", "winter" => "ski season", "tropical" => "northern winter", _ => "all year" };
        col.AddChild(Ui.L($"Peaks: {Ui.CityName(_r.A)} {Season(Ui.City(_r.A))} · {Ui.CityName(_r.B)} {Season(Ui.City(_r.B))}", 11, Ui.Muted));

        // competition
        var rivals = est.Rivals ?? new List<Offer>();
        double rivalSeats = 0;
        col.AddChild(Ui.Caps("Competition"));
        if (rivals.Count == 0) col.AddChild(Ui.L("None.", 12, Ui.Muted));
        else
        {
            var cg = new GridContainer { Columns = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cg.AddThemeConstantOverride("h_separation", 10); cg.AddThemeConstantOverride("v_separation", 2);
            foreach (var h in new[] { "", "Flights", "Seats / wk", "Aircraft", "Economy" }) cg.AddChild(Ui.L(h, 10, Ui.Muted));
            foreach (var o in rivals)
            {
                double seats = 0; var types = new HashSet<string>();
                foreach (var f in o.R.Flights) { var p = E.PlaneById(o.Al, f.Plane); if (p == null) continue; seats += Engine.CfgSeats(p.Cfg) * f.Days.Sum(); types.Add(p.Type); }
                rivalSeats += seats;
                cg.AddChild(Ui.Row(5, new ColorRect { Color = Ui.AirlineColour(o.Al), CustomMinimumSize = new Vector2(8, 8), SizeFlagsVertical = SizeFlags.ShrinkCenter },
                    Ui.L(o.Al.Name, 12).With(l => { l.ClipText = true; l.SizeFlagsHorizontal = SizeFlags.ExpandFill; l.CustomMinimumSize = new Vector2(60, 0); })).With(r => r.SizeFlagsHorizontal = SizeFlags.ExpandFill));
                cg.AddChild(Ui.L(Engine.RouteFreq(o.R).ToString(), 12, Ui.Text2, null, HorizontalAlignment.Right));
                cg.AddChild(Ui.L(Ui.Num(seats), 12, Ui.Text2, null, HorizontalAlignment.Right));
                cg.AddChild(Ui.L(string.Join(", ", types.Select(x => Ui.AcName(x).Split('/')[0].Trim().Split(' ').Last())), 11, Ui.Muted).With(l => { l.ClipText = true; l.CustomMinimumSize = new Vector2(50, 0); }));
                cg.AddChild(Ui.L(Ui.Money(o.R.Fares.Y), 12, Ui.Text2, null, HorizontalAlignment.Right));
            }
            col.AddChild(cg);
        }
        double mySeats = _r.Flights.Sum(f => (E.PlaneById(me, f.Plane) is Plane p ? Engine.CfgSeats(p.Cfg) : 0) * f.Days.Sum());
        col.AddChild(Ui.L($"Seats a week each way: others {Ui.Num(rivalSeats)} · you {Ui.Num(mySeats)} · passengers {Ui.Num(mk.Q)}", 11, rivalSeats + mySeats > mk.Q ? Ui.Accent : Ui.Muted));

        // when people want to fly, and free slots
        col.AddChild(Ui.Caps("Demand by hour · free slots"));
        var refType = _type ?? me.Fleet.FirstOrDefault(p => E.RangeOk(p.Type, _r))?.Type;
        double blk = refType != null ? E.BlockMin(refType, _r) : Math.Round(E.RouteDist(_r) / 400 * 60 + 25);
        double dtz = (tzB - tzA) * 60;
        var use = E.SlotUse(St, me.Routes.FirstOrDefault(x => x.Id == _r.Id));
        double[] Appeal(int dir) => Enumerable.Range(0, 24).Select(h =>
        {
            double arr = ((h * 60 + blk + (dir == 1 ? -dtz : dtz)) % 1440 + 1440) % 1440;
            return Enumerable.Range(0, 4).Sum(t => Engine.TimeAppeal(t, h * 60 + 30, arr, blk)) / 4 / 1.25;
        }).ToArray();
        double[] Free(string id) { double cap = E.SlotCap(St, me, id); var u = use.GetValueOrDefault(id) ?? new short[168]; return Enumerable.Range(0, 24).Select(h => Enumerable.Range(0, 7).Min(d => cap - u[d * 24 + h])).ToArray(); }
        col.AddChild(new HourStrip($"From {Code(_r.A)}", Appeal(0), false));
        col.AddChild(new HourStrip($"Slots {Code(_r.A)}", Free(_r.A), true));
        col.AddChild(new HourStrip($"From {Code(_r.B)}", Appeal(1), false));
        col.AddChild(new HourStrip($"Slots {Code(_r.B)}", Free(_r.B), true));
        return col;
    }
    void FocusStop() { if (IsInstanceValid(_stopSearch)) { _stopSearch.GrabFocus(); _stopSearch.CaretColumn = _stopQ.Length; } }

    // =====================================================================
    // column 2: aircraft type, airframes with room, departures
    // =====================================================================
    /// <summary>An airframe's week outside this route: busy intervals (UTC week minutes).</summary>
    List<(double a, double b)> Busy(Dictionary<int, List<Trip>> pt, Plane p) =>
        (pt.GetValueOrDefault(p.Id) ?? new List<Trip>()).Select(t => (t.Dep, t.End)).ToList();

    /// <summary>How many more round trips of this route fit in an airframe's week, whatever the departure time.</summary>
    static int FreeRoundTrips(List<(double a, double b)> busy, double len)
    {
        const double W = 7 * 1440;
        if (len <= 0) return 0;
        if (busy.Count == 0) return (int)(W / len);
        var iv = busy.Select(x => (a: ((x.a % W) + W) % W, len: x.b - x.a)).OrderBy(x => x.a).ToList();
        int n = 0;
        for (int i = 0; i < iv.Count; i++)
        {
            double end = iv[i].a + iv[i].len, next = i + 1 < iv.Count ? iv[i + 1].a : iv[0].a + W;
            double gap = next - end; if (gap > 0) n += (int)(gap / len);
        }
        return n;
    }

    Control AircraftColumn(Engine.CompiledSched comp)
    {
        var me = Me; var yf = Ui.Yf; var r = _r; var col = Ui.Col(8);
        var routes = me.Routes.Where(x => x.Id != r.Id).ToList();
        var draft = r.JsonCopy(); draft.Id = -1;
        var pt = E.PlaneTrips(me, routes.Append(draft).ToList());
        bool BaseOk(Plane p) => p.Base == null || p.Base == r.A;
        string TypeBlock(string type)
        {
            if (!E.RangeOk(type, r)) return $"range {Ui.Miles(E.ACI[type].Range)}";
            foreach (var id in Engine.RoutePoints(r)) { var u = E.CanUseAirport(St, id, type, E.MaxLeg(r)); if (!u.Ok) return u.Why; }
            return null;
        }
        double RoundTrip(string type) => 2 * E.BlockMin(type, r) + E.TurnMin(type, me, r.B) + E.TurnMin(type, me, r.A);

        // types in the fleet
        var types = me.Fleet.Select(p => p.Type).Distinct().OrderBy(t => E.ACI[t].Maker).ThenBy(t => E.ACI[t].Entry).ToList();
        var inUse = r.Sched.SelectMany(s => s.Planes).Select(id => E.PlaneById(me, id)?.Type).Where(t => t != null).ToList();
        if (_type == null || !types.Contains(_type)) _type = inUse.FirstOrDefault() ?? types.FirstOrDefault(t => TypeBlock(t) == null);
        col.AddChild(Ui.Caps("Aircraft type"));
        var flow = new HFlowContainer(); flow.AddThemeConstantOverride("h_separation", 6); flow.AddThemeConstantOverride("v_separation", 6);
        foreach (var ty in types)
        {
            string why = TypeBlock(ty); double len = RoundTrip(ty);
            var frames = me.Fleet.Where(p => p.Type == ty).ToList();
            int avail = why != null ? 0 : frames.Count(p => BaseOk(p) && FreeRoundTrips(Busy(pt, p), len) > 0);
            bool on = ty == _type; string tt = ty;
            var b = Ui.Btn($"{Ui.AcName(ty).Split('/')[0].Trim()}  {avail}/{frames.Count}", () => { _type = tt; _plane = null; Refresh(); }, on ? "Soft" : null, 12);
            if (why != null) { b.Disabled = true; b.TooltipText = why; }
            flow.AddChild(b);
        }
        if (types.Count == 0) flow.AddChild(Ui.L("No aircraft.", 12, Ui.Bad));
        flow.AddChild(Ui.Btn("Get aircraft…", () => H.Open(new FleetScreen { Tab = 2 }), "Flat", 12));
        col.AddChild(flow);

        // airframes of that type with room for at least one round trip
        if (_type != null && TypeBlock(_type) == null)
        {
            double len = RoundTrip(_type), blk = E.BlockMin(_type, r);
            var frames = me.Fleet.Where(p => p.Type == _type && BaseOk(p)).Select(p => (p, free: FreeRoundTrips(Busy(pt, p), len), busyH: Busy(pt, p).Sum(x => x.b - x.a) / 60))
                .Where(x => x.free > 0 || r.Sched.Any(s => s.Planes.Contains(x.p.Id))).OrderByDescending(x => x.free).ThenBy(x => x.p.Name).ToList();
            col.AddChild(Ui.Row(8, Ui.Caps($"{Ui.AcName(_type).Split('/')[0].Trim()} with room"), Ui.Spacer(), Ui.L($"{Ui.Hm(blk)} each way · round trip {Ui.Hm(len)}", 11, Ui.Muted)));
            var t = new Table(new[] { new Table.Column("Tail no.", 0.8f, false, false), new Table.Column("Seats", 0.5f, true, false), new Table.Column("Built", 0.5f, true, false),
                new Table.Column("Booked / wk", 0.8f, true, false), new Table.Column("Room for", 0.8f, true, false), new Table.Column("", 1.1f, true, false) }, padX: 4).NoScroll();
            _plane ??= frames.FirstOrDefault().p?.Id;
            foreach (var (p, free, busyH) in frames)
            {
                int pid = p.Id; bool onRoute = r.Sched.Any(s => s.Planes.Contains(pid));
                var add = Ui.Btn("+ Departure", () => { AddDeparture(pid); }, "Soft"); add.Disabled = free <= 0; add.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
                t.AddRow(() => { _plane = pid; Refresh(); }, _plane == pid, Ui.L(p.Name + (onRoute ? " ●" : ""), 12, onRoute ? Amber : Ui.Text, Ui.SemiBold), Ui.L(Engine.CfgSeats(p.Cfg).ToString(), 12, Ui.Text2),
                    Ui.L(Math.Floor(p.Built).ToString(), 12, Ui.Text2), Ui.L($"{Math.Round(busyH)} h", 12, Ui.Text2), Ui.L($"{free} trips", 12, free > 0 ? Ui.Good : Ui.Muted), add);
            }
            if (frames.Count == 0) t.AddNote("None free.");
            col.AddChild(t);
        }

        // departures
        col.AddChild(Ui.Gap(2));
        col.AddChild(Ui.Caps("Departures"));
        double dtz = (E.Tz(r.B) - E.Tz(r.A)) * 60;
        if (r.Sched.Count == 0) col.AddChild(Ui.L("None.", 12, Ui.Muted));
        for (int i = 0; i < r.Sched.Count; i++)
        {
            var s = r.Sched[i]; int si = i;
            var pool = s.Planes.Select(id => E.PlaneById(me, id)).Where(p => p != null).ToList();
            string ty = pool.FirstOrDefault()?.Type ?? _type;
            double b0 = ty != null ? E.BlockMin(ty, r) : Math.Round(E.RouteDist(r) / 400 * 60 + 25);
            double arrB = s.T + b0 + dtz, retT = s.Rt ?? (arrB + (ty != null ? E.TurnMin(ty, me, r.B) : 40)), arrA = retT + b0 - dtz;
            var c = Ui.Col(5);
            var top = Ui.Row(6, Ui.L(FlightNo(me, r, si), 13, Amber, Ui.SemiBold).With(l => l.CustomMinimumSize = new Vector2(62, 0)),
                Nudge(-15, () => { s.T = Wrap(s.T - 15); Refresh(); }), TimeBox(s.T, v => { s.T = v; Refresh(); }), Nudge(15, () => { s.T = Wrap(s.T + 15); Refresh(); }),
                Ui.L($"→ {Engine.FmtTime(arrB)}", 13, Ui.Text),
                Ui.L("   back", 12, Ui.Muted));
            var retMode = new OptionButton();
            retMode.AddItem($"when ready {Engine.FmtTime(retT)}"); retMode.AddItem("at");
            retMode.Selected = s.Rt == null ? 0 : 1;
            retMode.ItemSelected += v => { s.Rt = v == 0 ? null : Math.Ceiling(((s.T + b0 + dtz + 60) % 1440 + 1440) % 1440 / 15) * 15 % 1440; Refresh(); };
            top.AddChild(retMode);
            if (s.Rt != null) top.AddChild(TimeBox(s.Rt.Value, v => { s.Rt = v; Refresh(); }));
            top.AddChild(Ui.L($"→ {Engine.FmtTime(arrA)}", 13, Ui.Text));
            top.AddChild(Ui.Spacer());
            top.AddChild(Ui.Btn("×", () => { r.Sched.RemoveAt(si); Refresh(); }, "Flat", 15).With(b => b.TooltipText = "Remove"));
            c.AddChild(top);
            var days = Ui.Row(3);
            for (int d = 0; d < 7; d++)
            {
                int dd = d; bool on = s.Days[d] != 0;
                var b = Ui.Btn(Engine.DAYS[d][..2], () => { s.Days[dd] = s.Days[dd] != 0 ? 0 : 1; Refresh(); }, on ? "Soft" : "Flat", 11);
                b.CustomMinimumSize = new Vector2(32, 24);
                days.AddChild(b);
            }
            days.AddChild(Ui.Gap(0).With(x => x.CustomMinimumSize = new Vector2(8, 0)));
            foreach (var p in pool)
            {
                int pid = p.Id;
                var chip = Ui.Boxed(Ui.Row(3, Ui.L(p.Name, 12, Ui.Text, Ui.SemiBold), Ui.Btn("×", () => { s.Planes.Remove(pid); Refresh(); }, "Flat", 12)), Ui.Hover, Ui.Line2, 12, 0);
                ((StyleBoxFlat)chip.GetThemeStylebox("panel")).ContentMarginLeft = 8;
                days.AddChild(chip);
            }
            var addable = me.Fleet.Where(p => BaseOk(p) && E.RangeOk(p.Type, r) && !s.Planes.Contains(p.Id) && (ty == null || p.Type == ty)).ToList();
            if (addable.Count > 0)
            {
                var ob = new OptionButton(); ob.AddItem(pool.Count == 0 ? "Aircraft…" : "+");
                foreach (var p in addable) ob.AddItem($"{p.Name} · {Engine.CfgSeats(p.Cfg)} seats");
                ob.ItemSelected += v => { if (v > 0) { s.Planes.Add(addable[(int)v - 1].Id); Refresh(); } };
                days.AddChild(ob);
            }
            c.AddChild(days);
            var miss = comp.Missing.Where(x => x.svc == si).ToList();
            if (miss.Count > 0) c.AddChild(Ui.P($"Not flown: {string.Join(", ", miss.Select(x => Engine.DAYS[x.day]))} · {miss[0].why}", 11, Ui.Bad));
            col.AddChild(Ui.Boxed(c, Ui.Inset, Ui.Border, 8, 8));
        }

        // the chosen airframe's week, with this route in amber
        var sel = _plane != null ? E.PlaneById(me, _plane.Value) : null;
        if (sel != null)
        {
            col.AddChild(Ui.Gap(2));
            col.AddChild(Ui.Caps($"{sel.Name}'s week · {Ui.CityName(r.A)} time"));
            var chart = new WeekChart(E.Tz(r.A));
            var all = E.PlaneTrips(me, routes.Append(draft.With(d => d.Flights = comp.Flights)).ToList()).GetValueOrDefault(sel.Id) ?? new List<Trip>();
            chart.AddTrips(all.Where(t => t.Route != -1), new Color("#5d7a8c"));
            chart.AddTrips(all.Where(t => t.Route == -1), Amber);
            col.AddChild(chart);
        }
        return col;
    }

    static double Wrap(double m) => ((m % 1440) + 1440) % 1440;
    static Button Nudge(int by, Action a) { var b = Ui.Btn(by < 0 ? "−" : "+", a, "Flat", 14); b.CustomMinimumSize = new Vector2(20, 0); b.TooltipText = $"{(by < 0 ? "−" : "+")}{Math.Abs(by)} min"; return b; }

    static readonly int[] PrefTimes = { 420, 1050, 600, 780, 930, 360, 1200, 480, 1110, 690, 540, 840, 990, 1260, 300, 720, 900, 1140 };

    /// <summary>Add a departure for this airframe at the best time it can fly on the most days.</summary>
    void AddDeparture(int planeId)
    {
        var me = Me; var r = _r; var p = E.PlaneById(me, planeId); if (p == null) return;
        var routes = me.Routes.Where(x => x.Id != r.Id).ToList();
        var draft = r.JsonCopy(); draft.Id = -1; draft.Flights = E.CompileSched(St, me, r).Flights;
        var ctx = new Engine.FitCtx { Pt = E.PlaneTrips(me, routes.Append(draft).ToList()), Routes = routes.Append(draft).ToList(), Use = E.SlotUse(St, me.Routes.FirstOrDefault(x => x.Id == r.Id)) };
        var used = r.Sched.Select(x => x.T).ToHashSet();
        double bestT = -1; int[] bestDays = null; int bestN = 0;
        foreach (var t0 in PrefTimes)
            foreach (var shift in new[] { 0, 30, -30, 60, -60 })
            {
                double t = Wrap(t0 + shift); if (used.Contains(t)) continue;
                var days = new int[7]; int n = 0;
                for (int d = 0; d < 7; d++) if (E.Fits(St, me, p, draft, t, d, ctx) == null) { days[d] = 1; n++; }
                if (n > bestN) { bestN = n; bestT = t; bestDays = days; }
                if (bestN == 7) goto found;
            }
        found:
        if (bestN == 0) { Msg = ($"{p.Name} has no free time that fits.", false); Refresh(); return; }
        r.Sched.Add(new SchedSlot { T = bestT, Rt = null, Days = bestDays, Planes = new List<int> { planeId } });
        r.Sched = r.Sched.OrderBy(x => x.T).ToList();
        _plane = planeId; Msg = null; Refresh();
    }

    static LineEdit TimeBox(double minutes, Action<double> set)
    {
        var e = new LineEdit { Text = Engine.FmtTime(minutes), CustomMinimumSize = new Vector2(58, 0), MaxLength = 5, Alignment = HorizontalAlignment.Center };
        e.AddThemeFontSizeOverride("font_size", 13);
        void Apply()
        {
            var parts = e.Text.Replace('.', ':').Split(':');
            if (parts.Length >= 1 && int.TryParse(parts[0], out int h) && h is >= 0 and < 24)
            {
                int m = parts.Length > 1 && int.TryParse(parts[1], out int mm) ? Math.Clamp(mm, 0, 59) : 0;
                double v = h * 60 + Math.Round(m / 5.0) * 5;
                if (v != minutes) set(v % 1440);
            }
            else e.Text = Engine.FmtTime(minutes);
        }
        e.TextSubmitted += _ => Apply();
        e.FocusExited += Apply;
        return e;
    }

    // =====================================================================
    // column 3: fares, on-board service, forecast
    // =====================================================================
    Control MoneyColumn(Engine.Estimate est)
    {
        var me = Me; var yf = Ui.Yf; var col = Ui.Col(8);
        var mix = E.Mix(yf, est.Mk.TourShare, est.Mk.BizShare);

        // fares
        col.AddChild(Ui.Row(8, Ui.Caps("Fares, one way"), Ui.Spacer(), Ui.Btn("Market fares", () => { ResetFares(); Refresh(); }, "Flat", 11)));
        var fg = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fg.AddThemeConstantOverride("h_separation", 8); fg.AddThemeConstantOverride("v_separation", 4);
        foreach (var h in new[] { "", "Fare", "Market", "" }) fg.AddChild(Ui.L(h, 10, Ui.Muted));
        foreach (var k in new[] { "F", "J", "Y" })
        {
            if (k == "J" && !Engine.HasBusiness(yf)) continue;
            double def = est.Def[k], val = _r.Fares[k], rel = def > 0 ? val / def : 1;
            var spin = new SpinBox { MinValue = 1, MaxValue = 1e6, Step = 1, Value = Math.Round(E.Nominal(val, yf)), Prefix = "$", CustomMinimumSize = new Vector2(100, 0), SelectAllOnFocus = true };
            string kk = k;
            spin.ValueChanged += v => { double b = E.ToBase(Math.Max(1, v), Ui.Yf); if (kk == "F") _r.Fares.F = b; else if (kk == "J") _r.Fares.J = b; else _r.Fares.Y = b; Refresh(); };
            fg.AddChild(Ui.L(k == "F" ? "First" : k == "J" ? "Business" : "Economy", 12, Ui.Text, Ui.SemiBold));
            fg.AddChild(spin);
            fg.AddChild(Ui.L(Ui.Money(def, yf, true), 12, Ui.Text2));
            fg.AddChild(Ui.L((rel >= 1 ? "+" : "−") + Ui.Pct(Math.Abs(rel - 1)), 12, rel > 1.15 ? Ui.Bad : rel < 0.85 ? Amber : Ui.Muted));
        }
        col.AddChild(fg);

        // on board: each choice with its cost a passenger and how it changes passengers' choice of airline
        var p0 = _r.Flights.Count > 0 ? E.PlaneById(me, _r.Flights[0].Plane) : null;
        double blk = p0 != null ? E.BlockMin(p0.Type, _r) : _type != null ? E.BlockMin(_type, _r) : Math.Round(E.RouteDist(_r) / 420 * 60 + 25);
        _r.Svc ??= E.DefaultSvc(blk, yf);
        double Attraction(ServiceLevels sv) { double v = E.SvcValue(sv, blk, yf); double a = 0; for (int t = 0; t < 4; t++) a += mix[t] * v * SvcW[t]; return a; }
        double now = Attraction(_r.Svc);
        col.AddChild(Ui.Gap(2));
        col.AddChild(Ui.Row(8, Ui.Caps("On board"), Ui.Spacer(), Ui.L($"{Ui.Hm(blk)} flight", 11, Ui.Muted), Ui.L((now >= 0 ? "+" : "−") + (Math.Abs(now) * 100).ToString("0.0") + "%", 13, now > 0.001 ? Ui.Good : now < -0.001 ? Ui.Bad : Ui.Text2, Ui.SemiBold)));
        foreach (var (k, label, opts) in new[] { ("meal", "Food", G.Data.ServiceMeal), ("drink", "Drinks", G.Data.ServiceDrink), ("extra", "Comfort", G.Data.ServiceExtra) })
        {
            col.AddChild(Ui.L(label, 11, Ui.Muted));
            var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", 8); grid.AddThemeConstantOverride("v_separation", 1);
            int cur = k == "meal" ? _r.Svc.Meal : k == "drink" ? _r.Svc.Drink : _r.Svc.Extra;
            for (int i = 0; i < opts.Count; i++)
            {
                if (opts[i].From != null && opts[i].From > yf) continue;
                var test = _r.Svc.Clone(); if (k == "meal") test.Meal = i; else if (k == "drink") test.Drink = i; else test.Extra = i;
                double att = Attraction(test) - now, per = opts[i].Cost * (k == "extra" ? 1 : Math.Clamp(blk / 120, 0.5, 2.5));
                int ii = i; string kk = k; bool on = i == cur;
                var b = Ui.Btn((on ? "● " : "○ ") + E.SvcName(k, i, yf), () => { if (kk == "meal") _r.Svc.Meal = ii; else if (kk == "drink") _r.Svc.Drink = ii; else _r.Svc.Extra = ii; Refresh(); }, "Flat", 12);
                b.Alignment = HorizontalAlignment.Left; b.SizeFlagsHorizontal = SizeFlags.ExpandFill; b.ClipText = true; b.CustomMinimumSize = new Vector2(60, 22);
                if (on) b.AddThemeColorOverride("font_color", Amber);
                grid.AddChild(b);
                grid.AddChild(Ui.L(per > 0 ? Ui.MoneySmall(per, yf) : "–", 11, Ui.Text2, null, HorizontalAlignment.Right).With(l => l.CustomMinimumSize = new Vector2(50, 0)));
                grid.AddChild(Ui.L(on ? "" : (att >= 0 ? "+" : "−") + (Math.Abs(att) * 100).ToString("0.0") + "%", 11, att > 0.0005 ? Ui.Good : att < -0.0005 ? Ui.Bad : Ui.Muted, null, HorizontalAlignment.Right)
                    .With(l => l.CustomMinimumSize = new Vector2(46, 0)));
            }
            col.AddChild(grid);
        }

        // forecast
        col.AddChild(Ui.Gap(2));
        col.AddChild(Ui.Caps("Forecast a turn"));
        if (est.Empty) col.AddChild(Ui.L("No departures.", 12, Ui.Muted));
        else
        {
            col.AddChild(Ui.Cards(Ui.Card("Passengers", Ui.Num(est.Pax * 2), est.Conn > 0.5 ? $"{Ui.Num(est.Conn * 2)} connecting" : null), Ui.Card("Occupancy", Ui.Pct(est.Lf)),
                Ui.Card("Share", Ui.Pct(est.Share))));
            var g = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            g.AddThemeConstantOverride("v_separation", 2);
            void Line(string a, string b, Color? c = null, Font f = null) { g.AddChild(Ui.L(a, 12, c ?? Ui.Text2, f).With(l => l.SizeFlagsHorizontal = SizeFlags.ExpandFill)); g.AddChild(Ui.L(b, 12, c ?? Ui.Text, f, HorizontalAlignment.Right)); }
            Line("Revenue", Ui.Money(est.Rev * 2), Ui.Text, Ui.SemiBold);
            var groups = new Dictionary<string, double>();
            foreach (var kv in est.Costs ?? new Dictionary<string, double>()) { string n = RoutesScreen.RouteCostNames.GetValueOrDefault(kv.Key, kv.Key); groups[n] = groups.GetValueOrDefault(n) + kv.Value; }
            if (est.Mail + est.Cargo > 0) groups["Mail and freight handling"] = groups.GetValueOrDefault("Mail and freight handling") + (est.Mail + est.Cargo) * 170;
            foreach (var kv in groups.Where(x => x.Value > 0.5).OrderByDescending(x => x.Value)) Line(kv.Key, "−" + Ui.Money(kv.Value * 2));
            Line("Profit", Ui.MoneySigned(est.Profit * 2), est.Profit < 0 ? Ui.Bad : Ui.Good, Ui.Bold);
            col.AddChild(g);
            if (est.Mat < 0.99) col.AddChild(Ui.L($"Building up: {Ui.Pct(est.Mat)} of full demand", 11, Amber));
            for (int D = 0; D < 2; D++)
            {
                var dg = new GridContainer { Columns = 8 }; dg.AddThemeConstantOverride("h_separation", 6); dg.AddThemeConstantOverride("v_separation", 0);
                dg.AddChild(Ui.L($"{Code(D == 1 ? _r.B : _r.A)} →", 11, Ui.Muted).With(l => l.CustomMinimumSize = new Vector2(56, 0)));
                foreach (var d in Engine.DAYS) dg.AddChild(Ui.L(d[..2], 10, Ui.Muted, null, HorizontalAlignment.Right).With(l => l.CustomMinimumSize = new Vector2(30, 0)));
                dg.AddChild(Ui.L("Full", 11, Ui.Text2));
                foreach (var x in est.Days[D]) dg.AddChild(Ui.L(x.Seats > 0 ? Ui.Pct(x.Pax / x.Seats) : "", 11, x.Seats > 0 && x.Pax / x.Seats > 0.95 ? Amber : Ui.Text, null, HorizontalAlignment.Right));
                col.AddChild(dg);
            }
        }
        var last = !_isNew ? me.Last?.Routes.GetValueOrDefault(_r.Id) : null;
        if (last != null && !double.IsNaN(last.Profit))
        {
            col.AddChild(Ui.Caps("Last turn"));
            col.AddChild(Ui.L($"{Ui.Num(last.Pax)} passengers · {Ui.Pct(last.Lf)} full · {Ui.MoneySigned(last.Profit)}", 12, last.Profit < 0 ? Ui.Bad : Ui.Text));
        }
        return col;
    }

    /// <summary>How much each passenger type cares about on-board service (as in the engine's choice model).</summary>
    static readonly double[] SvcW = { 0.4, 0.8, 1.6, 1.2 };

    /// <summary>Flight numbers for display: your code, then a number per route and departure (outbound odd, return even).</summary>
    public static string FlightNo(Airline me, Route r, int dep, bool back = false)
    {
        string code = Ui.FlightCode(me);
        int idx = me.Routes.FindIndex(x => x.Id == r.Id); if (idx < 0) idx = me.Routes.Count;
        int n = 100 + idx * 10 + dep * 2 + 1 + (back ? 1 : 0);
        return $"{code.ToUpperInvariant()} {n}";
    }
}

public static class RouteExt
{
    public static Route With(this Route r, Action<Route> f) { f(r); return r; }
}

/// <summary>A 24-hour strip of coloured cells: how much passengers like each hour, or free airport slots.</summary>
public partial class HourStrip : HBoxContainer
{
    public HourStrip(string label, double[] vals, bool slots)
    {
        AddThemeConstantOverride("separation", 8);
        AddChild(Ui.L(label, 11, Ui.Text2).With(l => { l.CustomMinimumSize = new Vector2(76, 0); l.ClipText = true; }));
        var cells = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; cells.AddThemeConstantOverride("separation", 1);
        for (int h = 0; h < 24; h++)
        {
            double v = vals[h];
            Color c = slots ? (v <= 0 ? new Color("#c25a45") : v <= 1 ? new Color("#d28e05") : new Color("#3d7a4f")) : new Color(0.91f, 0.70f, 0.35f, (float)(0.08 + 0.85 * Math.Clamp(v, 0, 1)));
            var cell = new ColorRect { Color = c, CustomMinimumSize = new Vector2(6, 14), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cell.TooltipText = $"{h:00}:00 " + (slots ? (v <= 0 ? "full" : $"{v} free") : $"{Math.Round(v * 100)}%");
            cells.AddChild(cell);
        }
        AddChild(cells);
    }
}
