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
/// Planning or editing a route: destination, fuel stops, fares, on-board service and the timetable
/// (departures with their days and aircraft), with an estimate of how it will do.
/// </summary>
public partial class RouteEditor : Screen
{
    public override string Key => "routes";
    public override float PanelWidth => 1180;
    readonly Route _r; readonly bool _isNew;
    string _q = "", _stopQ = "";
    LineEdit _search, _stopSearch;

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

    protected override void Build(VBoxContainer root)
    {
        if (_r.B == null) { ChooseDestination(root); return; }
        H.Draft = new List<string> { _r.A }.Concat(_r.Stops).Append(_r.B).ToList();
        var me = Me; var yf = Ui.Yf;
        _r.Sched ??= E.SchedOf(_r).Select(s => s.Clone()).ToList();
        var comp = E.CompileSched(St, me, _r);
        _r.Flights = comp.Flights;

        Header(root, _isNew ? $"New route: {Ui.RouteName(_r)}" : Ui.RouteName(_r), _isNew ? null : "ROUTE");
        var cols = Ui.Row(0);
        cols.SizeFlagsVertical = SizeFlags.ExpandFill;
        root.AddChild(cols);
        var (ls, left) = Ui.Scroll(12); ls.SizeFlagsStretchRatio = 1f;
        var (rs, right) = Ui.Scroll(12); rs.SizeFlagsStretchRatio = 1.15f;
        cols.AddChild(Ui.Pad(ls, 20, 0, 8, 0).With(m => { m.SizeFlagsHorizontal = SizeFlags.ExpandFill; m.SizeFlagsStretchRatio = 1f; }));
        cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });
        cols.AddChild(Ui.Pad(rs, 16, 0, 8, 0).With(m => { m.SizeFlagsHorizontal = SizeFlags.ExpandFill; m.SizeFlagsStretchRatio = 1.15f; }));
        left.AddChild(Ui.Pad(LeftSide(comp), 0, 0, 10, 12));
        right.AddChild(Ui.Pad(Timetable(comp), 0, 0, 10, 12));

        var save = Ui.Btn(_isNew ? "Open route" : "Save changes", Save, "Primary");
        var acts = Ui.Row(8, save, Ui.Btn("Cancel", () => H.Open(new RoutesScreen { Selected = _isNew ? null : _r.Id })));
        if (!_isNew) acts.AddChild(Ui.Btn("Close route", () => Confirm.Ask($"Close {Ui.RouteName(_r)}? Its aircraft become free.", "Close route", () => { E.CloseRoute(St, Me, _r.Id); H.Open(new RoutesScreen { Msg = ("Route closed.", true) }); })));
        var need = E.NeedOffices(me, _r);
        if (need.Count > 0) acts.AddChild(Ui.L($"Opens offices at {string.Join(", ", need.Select(Ui.CityName))} ({Ui.Money(need.Sum(i => E.OfficeCost(St, me, i)))})", 12, Ui.Muted));
        root.AddChild(Ui.HLine());
        root.AddChild(Ui.Pad(acts, 20, 12, 20, 14));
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

    // ---------- step 1: where to ----------
    void ChooseDestination(VBoxContainer root)
    {
        var me = Me; var yf = Ui.Yf;
        H.Draft = null;
        Header(root, "New route");
        var hubs = me.Hubs.KeyList(); if (hubs.Count == 0) hubs.Add(me.Home);
        var ob = new OptionButton();
        foreach (var h in hubs) ob.AddItem(Ui.CityName(h));
        ob.Selected = Math.Max(0, hubs.IndexOf(_r.A));
        ob.ItemSelected += i => { _r.A = hubs[(int)i]; Refresh(); };
        _search = new LineEdit { Text = _q, PlaceholderText = "Search cities", ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _search.TextChanged += t => { _q = t; Refresh(); _search.GrabFocus(); _search.CaretColumn = _q.Length; };
        var pick = Ui.Btn("Pick on the globe", () => { H.Scene.PickCity = id => { if (id != _r.A) { _r.B = id; ResetFares(); } Refresh(); }; Msg = ("Click a city on the globe.", true); Refresh(); });
        root.AddChild(Ui.Pad(Ui.Row(10, Ui.L("From", 13, Ui.Muted), ob, _search, pick), 20, 0, 20, 10));
        if (_q != "") CallDeferred(MethodName.FocusSearch);

        var q = _q.Trim().ToLowerInvariant();
        List<(string id, double qq, double d)> list;
        if (q != "")
            list = G.Data.Cities.Where(c => c.Id != _r.A && yf >= c.Opens && yf < c.Closes && (c.Name + " " + c.Country + " " + c.Codes).ToLowerInvariant().Contains(q)).Take(30)
                .Select(c => (c.Id, E.MarketOf(_r.A, c.Id, St.Turn).Q, E.Dist(_r.A, c.Id))).ToList();
        else
        {
            list = new();
            foreach (var x in G.Data.Cities)
            {
                if (x.Id == _r.A || Engine.CityS(x, yf) <= 0) continue;
                var mk = E.MarketOf(_r.A, x.Id, St.Turn); if (mk.Q > 0) list.Add((x.Id, mk.Q, mk.D));
            }
            list = list.OrderByDescending(m => m.qq).Take(40).ToList();
        }
        double maxRange = me.Fleet.Count > 0 ? me.Fleet.Max(p => E.ACI[p.Type].Range) : 0;
        var t = new Table(new[] { new Table.Column("Destination", 1.6f, false, false), new Table.Column("Distance", 0.8f, false, false), new Table.Column("Demand / wk", 0.9f, false, false), new Table.Column("", 0.8f, true, false) });
        foreach (var (id, qq, d) in list)
        {
            string did = id;
            var b = Ui.Btn("Choose", () => { _r.B = did; ResetFares(); Refresh(); }, "Soft"); b.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            t.AddRow(() => { _r.B = did; ResetFares(); Refresh(); }, false,
                Ui.Col(1, Ui.L(Ui.CityName(id), 14, Ui.Text, Ui.SemiBold), Ui.L(Ui.City(id).Country, 12, Ui.Muted)),
                Ui.L(Ui.Miles(d), 13, maxRange > 0 && d > maxRange ? Ui.Bad : Ui.Text2), Ui.L(Ui.Num(qq)), b);
        }
        t.AddNote(q == "" ? $"The biggest travel markets from {Ui.CityName(_r.A)}. Demand counts all airlines and other transport. Red distances are beyond the range of your aircraft (add fuel stops later)." : "Search by city, country or airport code.");
        root.AddChild(t);
    }
    void FocusSearch() { if (IsInstanceValid(_search)) { _search.GrabFocus(); _search.CaretColumn = _q.Length; } }

    // ---------- left side: path, fares, service, estimate ----------
    Control LeftSide(Engine.CompiledSched comp)
    {
        var me = Me; var yf = Ui.Yf;
        var col = Ui.Col(12);
        // path with stops
        var pts = new List<string> { _r.A }.Concat(_r.Stops).Append(_r.B).ToList();
        var legs = E.Legs(_r);
        var path = new HFlowContainer(); path.AddThemeConstantOverride("h_separation", 6); path.AddThemeConstantOverride("v_separation", 4);
        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) path.AddChild(Ui.L($"— {Ui.Miles(legs[i - 1].d)} →", 12, Ui.Muted));
            path.AddChild(Ui.L(Ui.CityName(pts[i]), 14, Ui.Text, Ui.SemiBold));
            if (i > 0 && i < pts.Count - 1) { int k = i - 1; path.AddChild(Ui.Btn("×", () => { _r.Stops.RemoveAt(k); Refresh(); }, "Flat", 13).With(b => b.TooltipText = "Remove this stop")); }
        }
        col.AddChild(path);
        if (_isNew) col.AddChild(Ui.Btn("Change destination", () => { _r.B = null; _r.Sched = new(); _r.Flights = new(); _r.Stops.Clear(); Refresh(); }, "Flat", 12).With(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin));
        if (_r.Stops.Count < 4)
        {
            _stopSearch = new LineEdit { Text = _stopQ, PlaceholderText = "Add a fuel stop", ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _stopSearch.TextChanged += t => { _stopQ = t; Refresh(); };
            var sug = Ui.Btn("Suggest stops", () =>
            {
                var plane = _r.Sched.SelectMany(s => s.Planes).Select(id => E.PlaneById(me, id)).FirstOrDefault(p => p != null) ?? me.Fleet.OrderByDescending(p => E.ACI[p.Type].Range).FirstOrDefault();
                if (plane == null) { Msg = ("You need an aircraft first.", false); Refresh(); return; }
                var s = E.SuggestStops(St, me, new Route { A = _r.A, B = _r.B }, plane.Type);
                if (s == null) Msg = ($"No chain of stops works for the {Ui.AcName(plane.Type)}.", false);
                else { _r.Stops = s; Msg = (s.Count > 0 ? "Via " + string.Join(", ", s.Select(Ui.CityName)) : "Nonstop is in range.", true); }
                Refresh();
            }, null, 13);
            col.AddChild(Ui.Row(8, _stopSearch, sug));
            if (_stopQ != "")
            {
                CallDeferred(MethodName.FocusStop);
                foreach (var c in G.Data.Cities.Where(c => !pts.Contains(c.Id) && yf >= c.Opens && yf < c.Closes && (c.Name + " " + c.Codes).ToLowerInvariant().Contains(_stopQ.ToLowerInvariant())).Take(6))
                {
                    string cid = c.Id;
                    col.AddChild(Ui.Row(8, Ui.L(Ui.ShortName(c.Name), 13), Ui.L(c.Country, 12, Ui.Muted), Ui.Spacer(), Ui.Btn("Add", () => { _r.Stops.Add(cid); _stopQ = ""; Refresh(); }, "Soft")));
                }
            }
        }

        var est = E.EstimateRoute(St, me, _r);
        double tzA = E.Tz(_r.A), tzB = E.Tz(_r.B);
        col.AddChild(Ui.L($"Market: {Ui.Num(est.MarketQ)} passengers a week each way, all airlines · local times UTC{(tzA >= 0 ? "+" : "")}{tzA} → UTC{(tzB >= 0 ? "+" : "")}{tzB}", 12, Ui.Muted));

        // fares
        col.AddChild(Ui.Caps("Fares, one way"));
        foreach (var k in new[] { "F", "J", "Y" })
        {
            if (k == "J" && !Engine.HasBusiness(yf)) continue;
            double def = est.Def[k], val = _r.Fares[k];
            var spin = new SpinBox { MinValue = 1, MaxValue = 1e6, Step = 1, Value = Math.Round(E.Nominal(val, yf)), Prefix = "$", CustomMinimumSize = new Vector2(110, 0) };
            string kk = k;
            spin.ValueChanged += v => { double b = E.ToBase(Math.Max(1, v), Ui.Yf); if (kk == "F") _r.Fares.F = b; else if (kk == "J") _r.Fares.J = b; else _r.Fares.Y = b; Refresh(); };
            string name = k == "F" ? "First" : k == "J" ? "Business" : "Economy";
            double rel = def > 0 ? val / def : 1;
            col.AddChild(Ui.Row(10, Ui.L(name, 13, Ui.Text, Ui.SemiBold).With(l => l.CustomMinimumSize = new Vector2(80, 0)), spin,
                Ui.L($"market {Ui.Money(def * 0.85, yf, true)}–{Ui.Money(def * 1.15, yf, true)} · you're at {Ui.Pct(rel)}", 12, rel > 1.15 ? Ui.Bad : rel < 0.85 ? Ui.Accent : Ui.Muted)));
        }
        col.AddChild(Ui.Btn("Reset to market fares", () => { ResetFares(); Refresh(); }, "Flat", 12).With(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin));

        // on board
        var p0 = _r.Flights.Count > 0 ? E.PlaneById(me, _r.Flights[0].Plane) : null;
        double blk = p0 != null ? E.BlockMin(p0.Type, _r) : Math.Round(E.RouteDist(_r) / 420 * 60 + 25);
        _r.Svc ??= E.DefaultSvc(blk, yf);
        col.AddChild(Ui.Caps("On board"));
        var svcRow = Ui.Row(10);
        foreach (var (k, label, opts) in new[] { ("meal", "Food", G.Data.ServiceMeal), ("drink", "Drinks", G.Data.ServiceDrink), ("extra", "Comfort extras", G.Data.ServiceExtra) })
        {
            var ob = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, FitToLongestItem = false, CustomMinimumSize = new Vector2(60, 0) };
            var idx = new List<int>();
            for (int i = 0; i < opts.Count; i++)
            {
                if (opts[i].From != null && opts[i].From > yf) continue;
                double per = opts[i].Cost * (k == "extra" ? 1 : Math.Clamp(blk / 120, 0.5, 2.5));
                ob.AddItem(E.SvcName(k, i, yf) + (opts[i].Cost > 0 ? $" (~{Ui.MoneySmall(per, yf)} a passenger)" : ""));
                idx.Add(i);
            }
            int cur = k == "meal" ? _r.Svc.Meal : k == "drink" ? _r.Svc.Drink : _r.Svc.Extra;
            ob.Selected = Math.Max(0, idx.IndexOf(cur));
            string kk = k;
            ob.ItemSelected += sel => { int v = idx[(int)sel]; if (kk == "meal") _r.Svc.Meal = v; else if (kk == "drink") _r.Svc.Drink = v; else _r.Svc.Extra = v; Refresh(); };
            svcRow.AddChild(Ui.Col(3, Ui.L(label, 12, Ui.Muted), ob).With(c => c.SizeFlagsHorizontal = SizeFlags.ExpandFill));
        }
        col.AddChild(svcRow);
        var ex = E.SvcExpect(blk, yf); double sv = E.SvcValue(_r.Svc, blk, yf);
        col.AddChild(Ui.P($"On a {Ui.Hm(blk)} flight in {(int)yf} passengers expect about: {E.SvcName("meal", (int)Math.Round(ex.meal - 0.2), yf).ToLowerInvariant()}, {E.SvcName("drink", (int)Math.Round(ex.drink - 0.2), yf).ToLowerInvariant()}. " +
            (sv < -0.02 ? "You're offering less, which costs passengers." : sv > 0.02 ? "You're offering more, which wins passengers who care about comfort." : "You're about level with that."), 12, sv < -0.02 ? Ui.Bad : sv > 0.02 ? Ui.Good : Ui.Muted));

        // competition
        col.AddChild(Ui.Caps("Competition"));
        var rivals = est.Rivals ?? new List<Offer>();
        if (rivals.Count == 0) col.AddChild(Ui.L("Nobody else flies it.", 13, Ui.Muted));
        foreach (var o in rivals)
            col.AddChild(Ui.Row(8, new ColorRect { Color = Ui.AirlineColour(o.Al), CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter }, Ui.L(o.Al.Name, 13), Ui.Spacer(),
                Ui.L($"{Engine.RouteFreq(o.R)} flights a week · economy {Ui.Money(o.R.Fares.Y)}", 12, Ui.Text2)));

        // last turn and the estimate
        var last = !_isNew ? me.Last?.Routes.GetValueOrDefault(_r.Id) : null;
        if (last != null && !double.IsNaN(last.Profit))
        {
            col.AddChild(Ui.Caps("Last turn"));
            col.AddChild(Ui.L($"{Ui.Num(last.Pax)} passengers{(last.PaxConn > 0.5 ? $" ({Ui.Num(last.PaxConn)} connecting)" : "")} · occupancy {Ui.Pct(last.Lf)} · profit {Ui.MoneySigned(last.Profit)}", 13, last.Profit < 0 ? Ui.Bad : Ui.Text));
        }
        if (!est.Empty)
        {
            col.AddChild(Ui.Caps("This timetable, estimate a turn"));
            col.AddChild(Ui.Cards(Ui.Card("Passengers", Ui.Num(est.Pax * 2), est.Conn > 0.5 ? $"{Ui.Num(est.Conn * 2)} connecting" : null), Ui.Card("Occupancy", Ui.Pct(est.Lf)),
                Ui.Card("Revenue", Ui.Money(est.Rev * 2)), Ui.Card("Profit", Ui.MoneySigned(est.Profit * 2), est.Mat < 1 ? $"route building up ({Ui.Pct(est.Mat)})" : null, est.Profit < 0 ? Ui.Bad : Ui.Good)));
            for (int D = 0; D < 2; D++)
            {
                var g = new GridContainer { Columns = 8 }; g.AddThemeConstantOverride("h_separation", 10); g.AddThemeConstantOverride("v_separation", 2);
                g.AddChild(Ui.L($"{Ui.CityName(D == 1 ? _r.B : _r.A)} →", 12, Ui.Muted));
                foreach (var d in Engine.DAYS) g.AddChild(Ui.L(d, 11, Ui.Muted, null, HorizontalAlignment.Right).With(l => l.CustomMinimumSize = new Vector2(34, 0)));
                g.AddChild(Ui.L("Occupancy", 12, Ui.Text2));
                foreach (var x in est.Days[D]) g.AddChild(Ui.L(x.Seats > 0 ? Ui.Pct(x.Pax / x.Seats) : "", 12, Ui.Text, null, HorizontalAlignment.Right));
                g.AddChild(Ui.L("Passengers", 12, Ui.Text2));
                foreach (var x in est.Days[D]) g.AddChild(Ui.L(x.Seats > 0 ? Ui.Num(x.Pax) : "", 12, Ui.Text2, null, HorizontalAlignment.Right));
                col.AddChild(g);
            }
        }
        return col;
    }
    void FocusStop() { if (IsInstanceValid(_stopSearch)) { _stopSearch.GrabFocus(); _stopSearch.CaretColumn = _stopQ.Length; } }

    // ---------- right side: the timetable ----------
    static readonly int[] PrefTimes = { 420, 1050, 600, 780, 930, 360, 1200, 480, 1110, 690 };

    Control Timetable(Engine.CompiledSched comp)
    {
        var me = Me; var yf = Ui.Yf; var r = _r;
        var col = Ui.Col(10);
        col.AddChild(Ui.Row(8, Ui.Caps("Timetable"), Ui.Spacer(), Ui.Btn("+ Add a departure", AddDeparture, "Soft")));
        col.AddChild(Ui.P("Set when flights leave each end, in local time. Put more than one aircraft on a departure when one can't make every day: each day goes to the first aircraft in the list that's free.", 12, Ui.Muted));
        var elig = me.Fleet.Where(p => E.RangeOk(p.Type, r) && (p.Base == null || p.Base == r.A) && Engine.RoutePoints(r).All(id => E.CanUseAirport(St, id, p.Type).Ok)).ToList();
        double dtz = (E.Tz(r.B) - E.Tz(r.A)) * 60;
        var others = me.Routes.Where(x => x.Id != r.Id).ToList();
        var draft = r.JsonCopy(); if (draft.Id == 0) draft.Id = -1;
        var pt = E.PlaneTrips(me, others.Append(draft).ToList());
        double Hrs(int id) => pt.TryGetValue(id, out var l) ? l.Sum(t => 2 * t.Blk / 60) : 0;

        for (int i = 0; i < r.Sched.Count; i++)
        {
            var s = r.Sched[i]; int si = i;
            var pool = s.Planes.Select(id => E.PlaneById(me, id)).Where(p => p != null).ToList();
            double b0 = pool.Count > 0 ? E.BlockMin(pool[0].Type, r) : (elig.Count > 0 ? E.BlockMin(elig[0].Type, r) : Math.Round(E.RouteDist(r) / 400 * 60 + 25));
            double arrB = s.T + b0 + dtz, retT = s.Rt ?? (arrB + (pool.Count > 0 ? E.TurnMin(pool[0].Type, me, r.B) : 40)), arrA = retT + b0 - dtz;
            var c = Ui.Col(8);
            string fn = FlightNo(me, r, si);
            c.AddChild(Ui.Row(8, Ui.L(fn, 14, Ui.Accent, Ui.SemiBold), Ui.L($"Departure {i + 1} · {Ui.Hm(b0)} each way", 12, Ui.Muted), Ui.Spacer(),
                Ui.Btn("Remove", () => { r.Sched.RemoveAt(si); Refresh(); }, "Flat", 12)));
            // times
            var tOut = TimeBox(s.T, v => { s.T = v; Refresh(); });
            var retMode = new OptionButton();
            retMode.AddItem($"As soon as ready ({Engine.FmtTime(retT)})"); retMode.AddItem("At a set time");
            retMode.Selected = s.Rt == null ? 0 : 1;
            retMode.ItemSelected += v =>
            {
                if (v == 0) s.Rt = null;
                else s.Rt = Math.Ceiling(((s.T + b0 + dtz + 60) % 1440 + 1440) % 1440 / 15) * 15 % 1440;
                Refresh();
            };
            var g = new GridContainer { Columns = 4 }; g.AddThemeConstantOverride("h_separation", 12); g.AddThemeConstantOverride("v_separation", 4);
            g.AddChild(Ui.L($"Leaves {Ui.CityName(r.A)}", 12, Ui.Muted)); g.AddChild(Ui.L($"Arrives {Ui.CityName(r.B)}", 12, Ui.Muted));
            g.AddChild(Ui.L($"Leaves {Ui.CityName(r.B)}", 12, Ui.Muted)); g.AddChild(Ui.L($"Back at {Ui.CityName(r.A)}", 12, Ui.Muted));
            g.AddChild(tOut); g.AddChild(Ui.L(Engine.FmtTime(arrB), 15, Ui.Text, Ui.SemiBold));
            var retBox = Ui.Row(6, retMode); if (s.Rt != null) retBox.AddChild(TimeBox(s.Rt.Value, v => { s.Rt = v; Refresh(); }));
            g.AddChild(retBox); g.AddChild(Ui.L(Engine.FmtTime(arrA), 15, Ui.Text, Ui.SemiBold));
            c.AddChild(g);
            // days
            var days = Ui.Row(4, Ui.L("Days", 12, Ui.Muted));
            for (int d = 0; d < 7; d++)
            {
                int dd = d; bool on = s.Days[d] != 0;
                var b = Ui.Btn(Engine.DAYS[d][..2], () => { s.Days[dd] = s.Days[dd] != 0 ? 0 : 1; Refresh(); }, on ? "Soft" : null, 12);
                b.CustomMinimumSize = new Vector2(40, 30);
                days.AddChild(b);
            }
            c.AddChild(days);
            // aircraft
            var ac = new HFlowContainer(); ac.AddThemeConstantOverride("h_separation", 6); ac.AddThemeConstantOverride("v_separation", 6);
            foreach (var p in pool)
            {
                int pid = p.Id;
                var chip = Ui.Boxed(Ui.Row(4, Ui.L(p.Name, 13, Ui.Text, Ui.SemiBold), Ui.L(Ui.AcName(p.Type).Split('/')[0].Trim(), 12, Ui.Muted),
                    Ui.Btn("×", () => { s.Planes.Remove(pid); Refresh(); }, "Flat", 13)), Ui.Hover, Ui.Line2, 14, 2);
                ((StyleBoxFlat)chip.GetThemeStylebox("panel")).ContentMarginLeft = 10;
                ac.AddChild(chip);
            }
            var addable = elig.Where(p => !s.Planes.Contains(p.Id)).OrderBy(p => Hrs(p.Id)).ToList();
            if (addable.Count > 0)
            {
                var ob = new OptionButton(); ob.AddItem(pool.Count == 0 ? "Choose an aircraft…" : "Add another aircraft…");
                foreach (var p in addable) ob.AddItem($"{p.Name} · {Ui.AcName(p.Type).Split('/')[0].Trim()} · {Engine.CfgSeats(p.Cfg)} seats · {Math.Round(Hrs(p.Id))} h a week{(p.Base == null ? " · not based" : "")}");
                ob.ItemSelected += v => { if (v > 0) { s.Planes.Add(addable[(int)v - 1].Id); Refresh(); } };
                ac.AddChild(ob);
            }
            else if (pool.Count == 0) ac.AddChild(Ui.L("No free aircraft can fly this route.", 12, Ui.Bad));
            c.AddChild(ac);
            var miss = comp.Missing.Where(x => x.svc == si).ToList();
            if (miss.Count > 0) c.AddChild(Ui.P($"Not covered: {string.Join(", ", miss.Select(x => Engine.DAYS[x.day]))}. {miss[0].why}. Add another aircraft or change the times.", 12, Ui.Bad));
            else if (s.Planes.Count > 0) c.AddChild(Ui.L($"All {s.Days.Sum()} departures covered.", 12, Ui.Good));
            col.AddChild(Ui.Boxed(c, Ui.Inset, Ui.Border, 10, 12));
        }
        if (r.Sched.Count == 0) col.AddChild(Ui.P("No departures yet. Add one to put aircraft on this route.", 13, Ui.Muted));
        if (elig.Count == 0) col.AddChild(Ui.P("None of your aircraft can fly this route (range, runways, or based elsewhere). Buy or lease one in Fleet, or add a fuel stop.", 12, Ui.Bad));

        // when people want to fly, and free slots
        col.AddChild(Ui.Caps("When people want to fly"));
        var refP = elig.FirstOrDefault() ?? me.Fleet.FirstOrDefault();
        double blk = refP != null ? E.BlockMin(refP.Type, r) : Math.Round(E.RouteDist(r) / 400 * 60 + 25);
        var use = E.SlotUse(St, me.Routes.FirstOrDefault(x => x.Id == r.Id));
        double[] Appeal(int dir) => Enumerable.Range(0, 24).Select(h =>
        {
            double arr = ((h * 60 + blk + (dir == 1 ? -dtz : dtz)) % 1440 + 1440) % 1440;
            return Enumerable.Range(0, 4).Sum(t => Engine.TimeAppeal(t, h * 60 + 30, arr, blk)) / 4 / 1.25;
        }).ToArray();
        double[] Free(string id) { double cap = E.SlotCap(St, me, id); var u = use.GetValueOrDefault(id) ?? new short[168]; return Enumerable.Range(0, 24).Select(h => Enumerable.Range(0, 7).Min(d => cap - u[d * 24 + h])).ToArray(); }
        col.AddChild(new HourStrip($"Leaving {Ui.CityName(r.A)}", Appeal(0), false));
        col.AddChild(new HourStrip($"Free slots at {Ui.CityName(r.A)}", Free(r.A), true));
        col.AddChild(new HourStrip($"Leaving {Ui.CityName(r.B)}", Appeal(1), false));
        col.AddChild(new HourStrip($"Free slots at {Ui.CityName(r.B)}", Free(r.B), true));
        col.AddChild(Ui.L("Brighter: more passengers like that hour. Red: the airport is full then.", 11, Ui.Faint));
        return col;
    }

    void AddDeparture()
    {
        var me = Me; var r = _r;
        var used = r.Sched.Select(x => x.T).ToList();
        double t = PrefTimes.Select(x => (double)x).FirstOrDefault(x => !used.Contains(x), 600);
        var elig = E.IdlePlanes(me).Where(p => E.RangeOk(p.Type, r) && (p.Base == null || p.Base == r.A)).ToList();
        r.Sched.Add(new SchedSlot { T = t, Rt = null, Days = new[] { 1, 1, 1, 1, 1, 1, 1 }, Planes = elig.Count > 0 ? new List<int> { elig[0].Id } : new List<int>() });
        Msg = null; Refresh();
    }

    static LineEdit TimeBox(double minutes, Action<double> set)
    {
        var e = new LineEdit { Text = Engine.FmtTime(minutes), CustomMinimumSize = new Vector2(72, 0), MaxLength = 5, Alignment = HorizontalAlignment.Center };
        e.AddThemeFontSizeOverride("font_size", 15);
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

    /// <summary>Flight numbers for display: your initials, then a number per route and departure (outbound odd, return even).</summary>
    public static string FlightNo(Airline me, Route r, int dep, bool back = false)
    {
        string code = Ui.FlightCode(me);
        int idx = me.Routes.FindIndex(x => x.Id == r.Id); if (idx < 0) idx = me.Routes.Count;
        int n = 100 + idx * 10 + dep * 2 + 1 + (back ? 1 : 0);
        return $"{code.ToUpperInvariant()} {n}";
    }
}

/// <summary>A 24-hour strip of coloured cells: how much passengers like each hour, or free airport slots.</summary>
public partial class HourStrip : HBoxContainer
{
    public HourStrip(string label, double[] vals, bool slots)
    {
        AddThemeConstantOverride("separation", 10);
        AddChild(Ui.L(label, 12, Ui.Text2).With(l => { l.CustomMinimumSize = new Vector2(170, 0); l.ClipText = true; }));
        var cells = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; cells.AddThemeConstantOverride("separation", 2);
        for (int h = 0; h < 24; h++)
        {
            double v = vals[h];
            Color c = slots ? (v <= 0 ? new Color("#c25a45") : v <= 1 ? new Color("#d28e05") : new Color("#3d7a4f")) : new Color(0.91f, 0.70f, 0.35f, (float)(0.08 + 0.85 * Math.Clamp(v, 0, 1)));
            var cell = new ColorRect { Color = c, CustomMinimumSize = new Vector2(8, 18), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cell.TooltipText = $"{h:00}:00 " + (slots ? (v <= 0 ? "full" : $"{v} free") : $"{Math.Round(v * 100)}%");
            cells.AddChild(cell);
        }
        AddChild(cells);
    }
}
