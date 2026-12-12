using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>Fleet: your aircraft by tail number, your orders, and buying used, ordering new or leasing.</summary>
public partial class FleetScreen : Screen
{
    public override string Key => "fleet";
    public override float PanelWidth => 1320;
    public int Tab;
    int? _ship, _order;
    int _sort = 0; bool _desc;
    string _maker, _pick, _usedType;
    Cfg _cfg; Cab _cab; int _qty = 1, _years = 5; string _plan = "pdp";
    string _base = null; bool _baseAll = true;

    static string CfgLabel(Cfg c) => string.Join(" · ", new[] { c.F > 0 ? $"{c.F} first" : null, c.J > 0 ? $"{c.J} business" : null, c.Y > 0 ? $"{c.Y} economy" : null }.Where(x => x != null));
    static string Short(string type) => Ui.AcName(type).Split('/')[0].Trim();

    protected override void Build(VBoxContainer root)
    {
        var me = Me;
        int onOrder = me.Orders.Sum(o => (int)(o.Qty - o.Delivered));
        Header(root, "Fleet");
        root.AddChild(Ui.Pad(Tabs.Make(new[] { $"Aircraft ({me.Fleet.Count})", $"Orders ({onOrder})", "Buy used", "Order new", "Lease" }, Tab, i => { Tab = i; Msg = null; Refresh(); }), 20, 0, 20, 0));
        root.AddChild(Ui.HLine());
        switch (Tab)
        {
            case 1: Orders(root); break;
            case 2: Used(root); break;
            case 3: case 4: NewOrLease(root, Tab == 3); break;
            default: Aircraft(root); break;
        }
    }

    Dictionary<int, double> _hrs;
    double Hrs(int id) => (_hrs ??= E.PlaneHours(Me)).GetValueOrDefault(id);
    /// <summary>Hours flown a week against what the type typically flies (its daily utilisation × 7).</summary>
    double Use(Plane p) => Hrs(p.Id) / Math.Max(1, E.ACI[p.Type].Util * 7);
    static Control UseCell(double hrs, double use)
    {
        var col = use >= 0.85 ? Ui.Good : use >= 0.5 ? Ui.Accent : Ui.Bad;
        var m = Ui.Meter(Math.Min(1, use), col, 6); m.CustomMinimumSize = new Vector2(44, 6); m.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return Ui.Row(6, Ui.L($"{Math.Round(hrs)} h", 12, hrs > 0 ? Ui.Text2 : Ui.Muted).With(l => l.CustomMinimumSize = new Vector2(38, 0)), m);
    }

    // ---------- your aircraft: maker and model, then the airframes of that model ----------
    string _type;
    void Aircraft(VBoxContainer root)
    {
        var me = Me; _hrs = null; var yf = Ui.Yf;
        var pt = E.PlaneTrips(me);
        string RouteOf(Plane p)
        {
            if (!pt.TryGetValue(p.Id, out var trips) || trips.Count == 0) return null;
            var ids = trips.Select(t => t.Route).Distinct().ToList();
            var r = me.Routes.FirstOrDefault(x => x.Id == ids[0]);
            return r == null ? null : Ui.RouteName(r) + (ids.Count > 1 ? $" +{ids.Count - 1}" : "");
        }
        string Status(Plane p) => !p.Owned && p.Lease.Due ? "Lease due" : Hrs(p.Id) > 0 ? "Flying" : "Spare";

        var cols = Ui.Row(0); cols.SizeFlagsVertical = SizeFlags.ExpandFill; root.AddChild(cols);
        // models, grouped by maker
        var types = me.Fleet.GroupBy(p => p.Type).Select(g => (type: g.Key, n: g.Count(), a: E.ACI[g.Key])).OrderBy(x => x.a.Maker).ThenBy(x => x.a.Entry).ToList();
        if (_type == null || !types.Any(x => x.type == _type)) _type = types.FirstOrDefault().type;
        var (ls, lb) = Ui.Scroll(0); ls.CustomMinimumSize = new Vector2(240, 0); ls.SizeFlagsHorizontal = SizeFlags.Fill;
        cols.AddChild(ls);
        foreach (var mk in types.GroupBy(x => x.a.Maker))
        {
            lb.AddChild(Ui.Pad(Ui.L(mk.Key.ToUpperInvariant(), 10, Ui.Muted, Ui.SemiBold), 14, 8, 8, 2));
            foreach (var x in mk)
            {
                string ty = x.type; bool on = ty == _type;
                int spare = me.Fleet.Count(p => p.Type == ty && Hrs(p.Id) <= 0);
                double avgUse = me.Fleet.Where(p => p.Type == ty).Average(Use);
                var b = Ui.Btn("", () => { _type = ty; _ship = null; Refresh(); }, "Flat", 12);
                b.CustomMinimumSize = new Vector2(0, 26);
                var row = Ui.Row(6, Ui.L(Short(ty).Replace(mk.Key, "").Trim() is var nm && nm != "" ? nm : Short(ty), 12, on ? Ui.Accent : Ui.Text, on ? Ui.SemiBold : null), Ui.Spacer(),
                    Ui.L(spare > 0 ? $"{x.n} · {spare} spare" : x.n.ToString(), 11, Ui.Muted), Ui.L(Ui.Pct(avgUse), 11, avgUse >= 0.85 ? Ui.Good : avgUse >= 0.5 ? Ui.Accent : Ui.Bad).With(l => { l.CustomMinimumSize = new Vector2(34, 0); l.HorizontalAlignment = HorizontalAlignment.Right; }));
                row.MouseFilter = MouseFilterEnum.Ignore; foreach (var c in row.GetChildren()) ((Control)c).MouseFilter = MouseFilterEnum.Ignore;
                row.SetAnchorsPreset(LayoutPreset.FullRect); row.OffsetLeft = 14; row.OffsetRight = -10;
                b.AddChild(row);
                if (on) b.AddThemeStyleboxOverride("normal", Ui.Box(Ui.SelRow, Ui.SelRow, 0, 0));
                lb.AddChild(b);
            }
        }
        if (types.Count == 0) lb.AddChild(Ui.Pad(Ui.L("None.", 12, Ui.Muted), 14, 10, 8, 0));
        cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });

        // the airframes of the chosen model
        var mid = Ui.Col(0); mid.SizeFlagsHorizontal = SizeFlags.ExpandFill; mid.SizeFlagsStretchRatio = 1.25f;
        cols.AddChild(mid);
        var F = me.Fleet.Where(p => p.Type == _type).ToList();
        var bases = F.Select(p => p.Base ?? "").Distinct().ToList();
        if (bases.Count > 1)
        {
            var ob = new OptionButton(); ob.AddItem("All bases");
            foreach (var b in bases) ob.AddItem($"{(b == "" ? "Not based yet" : Ui.CityName(b))} ({F.Count(p => (p.Base ?? "") == b)})");
            ob.Selected = _baseAll ? 0 : Math.Max(0, bases.IndexOf(_base ?? "") + 1);
            ob.ItemSelected += i => { _baseAll = i == 0; _base = i == 0 ? null : bases[(int)i - 1]; Refresh(); };
            mid.AddChild(Ui.Pad(Ui.Row(8, Ui.L("Base", 12, Ui.Muted), ob), 14, 8, 14, 4));
            F = F.Where(p => _baseAll || (p.Base ?? "") == (_base ?? "")).ToList();
        }
        Func<Plane, IComparable> key = _sort switch { 1 => p => p.Built, 2 => p => p.Cond, 3 => p => RouteOf(p) ?? "~", 4 => Status, 5 => p => Hrs(p.Id), 6 => p => p.Owned, _ => p => p.Name };
        var rows = (_desc ? F.OrderByDescending(key) : F.OrderBy(key)).ToList();
        var t = new Table(new[] { new Table.Column("Tail no.", 0.8f), new Table.Column("Built", 0.55f, true), new Table.Column("Cond.", 0.6f, true), new Table.Column("Route", 1.5f),
            new Table.Column("Status", 0.6f), new Table.Column("Hours/wk", 0.9f), new Table.Column("", 0.55f) },
            _sort, _desc, c => { if (c == _sort) _desc = !_desc; else { _sort = c; _desc = c is 1 or 2 or 5; } Refresh(); }, 12);
        if (_ship != null && !F.Any(p => p.Id == _ship)) _ship = null;
        _ship ??= rows.FirstOrDefault()?.Id;
        foreach (var p in rows)
        {
            string st = Status(p); int id = p.Id;
            Control lease = p.Owned ? Ui.L("") : Ui.Boxed(Ui.L("LEASED", 9, Ui.Accent, Ui.Bold), Ui.AccentDark, Ui.AccentEdge, 4, 1).With(x => { ((StyleBoxFlat)x.GetThemeStylebox("panel")).ContentMarginLeft = 5; ((StyleBoxFlat)x.GetThemeStylebox("panel")).ContentMarginRight = 5; x.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; });
            t.AddRow(() => { _ship = id; Refresh(); }, _ship == p.Id, Ui.L(p.Name, 12, Ui.Text, Ui.SemiBold), Ui.L(Math.Floor(p.Built).ToString(), 12, Ui.Text2),
                Ui.L(Ui.Pct(p.Cond / 100), 12, p.Cond < 50 ? Ui.Bad : p.Cond < 70 ? Ui.Accent : Ui.Text2), Ui.L(RouteOf(p) ?? "–", 12, Ui.Text2),
                Ui.L(st, 12, st == "Flying" ? Ui.Good : st == "Lease due" ? Ui.Bad : Ui.Accent), UseCell(Hrs(p.Id), Use(p)), lease);
        }
        if (F.Count == 0) t.AddNote("None.");
        mid.AddChild(t);
        var right = Ui.Col(0); right.SizeFlagsHorizontal = SizeFlags.ExpandFill; right.SizeFlagsStretchRatio = 1f;
        cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });
        cols.AddChild(right);
        var ship = me.Fleet.FirstOrDefault(p => p.Id == _ship);
        if (ship != null) right.AddChild(ShipDetail(ship, pt.GetValueOrDefault(ship.Id)));
    }

    /// <summary>Pop-up: one aircraft's week, in its base's local time.</summary>
    public static void ShowWeek(Airline me, Plane p)
    {
        var E = Game.Instance.Engine; var trips = E.PlaneTrips(me).GetValueOrDefault(p.Id) ?? new List<Trip>();
        string tzCity = p.Base ?? me.Home; double tz = E.Tz(tzCity);
        var chart = new WeekChart(tz) { CustomMinimumSize = new Vector2(860, 0) };
        chart.AddTrips(trips, Ui.AirlineColour(me));
        double hrs = trips.Sum(t => 2 * t.Blk / 60);
        var head = Ui.Row(10, Ui.Col(0, Ui.L($"{p.Name} · {Short(p.Type)}", 17, Ui.Text, Ui.SemiBold), Ui.L($"{Math.Round(hrs)} h flying a week · {trips.Count} round trips · {Ui.CityName(tzCity)} time", 11, Ui.Muted)), Ui.Spacer(),
            Ui.Btn("×", () => Hud.I.CloseModal(), "Flat", 20));
        var list = Ui.Col(2);
        foreach (var g in trips.GroupBy(t => (t.Route, t.TLocal)).OrderBy(g => g.Key.TLocal))
        {
            var r = me.Routes.FirstOrDefault(x => x.Id == g.Key.Route); if (r == null) continue;
            var days = new int[7]; foreach (var t in g) days[t.Day] = 1;
            string dayStr = days.All(d => d == 1) ? "daily" : string.Join(" ", Enumerable.Range(0, 7).Where(d => days[d] == 1).Select(d => Engine.DAYS[d][..2]));
            var t0 = g.First();
            var rr = r;
            list.AddChild(Ui.Row(10, Ui.L(Ui.RouteName(r), 12, Ui.Text).With(l => l.CustomMinimumSize = new Vector2(240, 0)),
                Ui.L($"{Engine.FmtTime(t0.TLocal)} → {Engine.FmtTime(t0.ArrLocal)}  ·  back {Engine.FmtTime(t0.RetLocal)} → {Engine.FmtTime(t0.ArrALocal)}", 12, Ui.Text2), Ui.Spacer(), Ui.L(dayStr, 11, Ui.Muted),
                Ui.Btn("Edit route", () => { Hud.I.CloseModal(); Hud.I.Open(new RouteEditor(rr, null) { StartPlane = p.Id }); }, "Soft", 11)));
        }
        var p2 = Ui.Boxed(Ui.Col(10, head, chart, list), Ui.Panel, Ui.Border, 12, 18);
        Hud.I.ShowModal(p2);
    }

    Control ShipDetail(Plane p, List<Trip> trips)
    {
        var me = Me; var yf = Ui.Yf; var a = E.ACI[p.Type];
        var (scroll, body) = Ui.Scroll(10);
        var col = Ui.Col(10); col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(Ui.Pad(col, 18, 14, 18, 14));
        col.AddChild(Ui.Row(8, Ui.Col(0, Ui.L(p.Name, 19, Ui.Text, Ui.SemiBold), Ui.L(a.Name, 12, Ui.Muted)), Ui.Spacer(),
            Ui.Btn("Weekly schedule", () => ShowWeek(me, p), "Soft")));
        var g = new GridContainer { Columns = 2 }; g.AddThemeConstantOverride("h_separation", 16); g.AddThemeConstantOverride("v_separation", 5);
        void KV(string k, string v, Color? c = null) { g.AddChild(Ui.L(k, 12, Ui.Muted)); g.AddChild(Ui.L(v, 12, c ?? Ui.Text).With(l => { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.SizeFlagsHorizontal = SizeFlags.ExpandFill; })); }
        KV("Seats", $"{Engine.CfgSeats(p.Cfg)} ({CfgLabel(p.Cfg)})");
        if (p.Cab != null) KV("Cabin", G.Data.CabinPitch[(int)p.Cab.Pitch].Name + (p.Cfg.F + p.Cfg.J > 0 ? " · " + G.Data.CabinSeat[(int)p.Cab.Seat].Name : "") + " · " + G.Data.CabinIfe[(int)p.Cab.Ife].Name);
        KV("Built", $"{Math.Floor(p.Built)} ({Math.Floor(yf - p.Built)} years old)");
        KV("Condition", Ui.Pct(p.Cond / 100), p.Cond < 50 ? Ui.Bad : p.Cond < 70 ? Ui.Accent : null);
        if (p.Owned) KV("Owned · value", Ui.Money(E.AircraftValue(p.Type, yf - p.Built, yf, p.Cond)));
        else KV("Leased", $"{Ui.Money(p.Lease.PerTurn)} a turn, to {Ui.Date(p.Lease.End)}", p.Lease.Due ? Ui.Bad : null);
        KV("Based at", p.Base != null ? Ui.CityName(p.Base) : "not based yet");
        KV("Range", Ui.Miles(a.Range));
        KV("Cruise", Ui.Num(a.Speed * 0.621371) + " mph");
        KV("Flying", $"{Math.Round(Hrs(p.Id))} hours a week");
        KV("Upkeep", $"×{Engine.MaintAgeFactor(Math.Min(yf - p.Built, 40)):0.0} of a new aircraft");
        col.AddChild(g);

        if (trips != null && trips.Count > 0)
        {
            col.AddChild(Ui.Caps("Flights"));
            var routes = trips.GroupBy(t => t.Route);
            foreach (var grp in routes)
            {
                var r = me.Routes.FirstOrDefault(x => x.Id == grp.Key); if (r == null) continue;
                var sched = E.SchedOf(r); int dep = sched.FindIndex(s => s.Planes.Contains(p.Id));
                string fn = RouteEditor.FlightNo(me, r, Math.Max(0, dep));
                var days = new int[7]; foreach (var t in grp) days[t.Day] = 1;
                string dayStr = days.All(d => d == 1) ? "daily" : string.Join(" ", Enumerable.Range(0, 7).Where(d => days[d] == 1).Select(d => Engine.DAYS[d][..2]));
                var rr = r;
                col.AddChild(Ui.Row(8, Ui.L(fn, 13, Ui.Accent, Ui.SemiBold), Ui.L(Ui.RouteName(r), 13), Ui.Spacer(), Ui.L(dayStr, 12, Ui.Muted),
                    Ui.Btn("Edit", () => H.Open(new RouteEditor(rr, null) { StartPlane = p.Id }), "Soft", 12)));
            }
        }

        // lease due: extend
        if (!p.Owned)
        {
            var ex = Ui.Row(6, Ui.L($"Extend at {Ui.Money(E.ExtendOffer(St, me, p))} a turn:", 12, Ui.Text2));
            foreach (var y in new[] { 1, 2, 5 }) { int yy = y; ex.AddChild(Ui.Btn($"{y} yr", () => { var e = E.ExtendLease(St, me, p.Id, yy); St.LeaseDue?.Remove(p.Id); Act(e, $"{p.Name}'s lease extended by {yy} year{(yy > 1 ? "s" : "")}."); }, null, 12)); }
            col.AddChild(ex);
        }
        // replace
        if (trips != null && trips.Count > 0)
        {
            var idle = E.IdlePlanes(me).Where(x => x.Id != p.Id).OrderByDescending(x => x.Type == p.Type).ThenByDescending(x => x.Built).ToList();
            if (idle.Count > 0)
            {
                var ob = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
                foreach (var x in idle) ob.AddItem($"{x.Name} · {Short(x.Type)} · {Math.Floor(yf - x.Built)} yrs · {Engine.CfgSeats(x.Cfg)} seats");
                var sell = new CheckBox { Text = p.Owned ? "Sell this one" : "Return this one", ButtonPressed = p.Owned };
                sell.AddThemeFontSizeOverride("font_size", 12);
                col.AddChild(Ui.Caps("Replace with a spare aircraft"));
                col.AddChild(Ui.Row(6, ob, sell, Ui.Btn("Replace", () =>
                {
                    var nw = idle[ob.Selected]; string nm = p.Name; bool s = sell.ButtonPressed;
                    var e = E.ReplacePlane(St, me, p.Id, nw.Id, s);
                    if (e == null) _ship = s ? nw.Id : _ship;
                    Act(e, $"{nw.Name} now flies {nm}'s schedule{(s ? $"; {nm} is gone" : "")}.");
                }, "Soft")));
            }
        }
        var name = new LineEdit { Text = p.Name, MaxLength = 24, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddChild(Ui.Row(6, name, Ui.Btn("Rename", () => Act(E.Rename(St, me, p.Id, name.Text.Trim()), "Renamed."), null, 13),
            Ui.Btn(p.Owned ? $"Sell ({Ui.Money(E.AircraftValue(p.Type, yf - p.Built, yf, p.Cond))})" : "Return", () => Confirm.Ask(p.Owned ? $"Sell {p.Name}? Its flights stop." : $"Return {p.Name} to the lessor? Its flights stop.", p.Owned ? "Sell" : "Return", () => { _ship = null; Act(E.Sell(St, me, p.Id), "Done."); }), null, 13)));
        return scroll;
    }

    // ---------- orders ----------
    void Orders(VBoxContainer root)
    {
        var me = Me;
        double left(Order o) => o.Items.Where(i => !i.Done).Sum(i => i.Left);
        int n = me.Orders.Sum(o => (int)(o.Qty - o.Delivered));
        double total = me.Orders.Sum(o => o.Paid + left(o)), paid = me.Orders.Sum(o => o.Paid);
        double due12 = me.Orders.Sum(o => o.Items.Where(i => !i.Done && i.T <= St.Turn + 26).Sum(i => i.Left));
        root.AddChild(Ui.Pad(Ui.Cards(Ui.Card("Aircraft on order", n.ToString()), Ui.Card("Total price", Ui.Money(total)), Ui.Card("Paid so far", Ui.Money(paid)), Ui.Card("Due in the next 12 months", Ui.Money(due12))), 20, 14, 20, 10));
        var cols = Ui.Row(0); cols.SizeFlagsVertical = SizeFlags.ExpandFill; root.AddChild(cols);
        var t = new Table(new[] { new Table.Column("Order", 0.5f, false, false), new Table.Column("Aircraft", 1.6f, false, false), new Table.Column("Next delivery", 1f, false, false), new Table.Column("Still to pay", 0.9f, true, false) });
        t.SizeFlagsStretchRatio = 1.5f;
        cols.AddChild(t);
        if (_order != null && !me.Orders.Any(o => o.Id == _order)) _order = null;
        _order ??= me.Orders.FirstOrDefault()?.Id;
        int k = 0;
        foreach (var o in me.Orders)
        {
            k++; var nx = o.Items.Where(i => !i.Done).Select(i => (int?)i.T).Min(); int id = o.Id;
            t.AddRow(() => { _order = id; Refresh(); }, _order == o.Id, Ui.L($"#{k}", 13, Ui.Muted), Ui.Col(1, Ui.L($"{o.Qty - o.Delivered}× {Short(o.Type)}", 14, Ui.Text, Ui.SemiBold), Ui.L(CfgLabel(o.Cfg), 12, Ui.Muted)),
                Ui.L(nx != null ? Ui.MonthYear(nx.Value) : "–"), Ui.L(Ui.Money(left(o))));
        }
        if (me.Orders.Count == 0) t.AddNote("None.");
        cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });
        var right = Ui.Col(0); right.SizeFlagsHorizontal = SizeFlags.ExpandFill; cols.AddChild(right);
        var sel = me.Orders.FirstOrDefault(o => o.Id == _order);
        if (sel == null) return;
        var (scroll, body) = Ui.Scroll(8); right.AddChild(scroll);
        var col = Ui.Col(8); col.SizeFlagsHorizontal = SizeFlags.ExpandFill; body.AddChild(Ui.Pad(col, 18, 14, 18, 14));
        col.AddChild(Ui.L($"{sel.Qty}× {Ui.AcName(sel.Type)}", 18, Ui.Text, Ui.SemiBold));
        col.AddChild(Ui.L($"{CfgLabel(sel.Cfg)} · {(sel.Plan == "cash" ? "paid in full" : "deposit, then payments until delivery")}", 12, Ui.Muted));
        var g = new GridContainer { Columns = 2 }; g.AddThemeConstantOverride("h_separation", 16); g.AddThemeConstantOverride("v_separation", 5);
        void KV(string a, string b) { g.AddChild(Ui.L(a, 13, Ui.Muted)); g.AddChild(Ui.L(b, 13)); }
        KV("Price each", Ui.Money(sel.Unit)); KV("Paid so far", Ui.Money(sel.Paid)); KV("Still to pay", Ui.Money(left(sel))); KV("Delivered", $"{sel.Delivered} of {sel.Qty}");
        col.AddChild(g);
        col.AddChild(Ui.Caps("Deliveries"));
        int ship = me.ShipNo;
        foreach (var it in sel.Items)
            col.AddChild(Ui.Row(8, Ui.L(it.Done ? "Delivered" : Ui.MonthYear(it.T), 13, it.Done ? Ui.Good : Ui.Text), Ui.Spacer(), Ui.L(it.Done ? "" : Ui.Money(it.Left) + " due", 12, Ui.Muted)));
        col.AddChild(Ui.Gap(6));
        col.AddChild(Ui.Btn("Cancel order (what's been paid is lost)", () => Confirm.Ask($"Cancel the order for {sel.Qty - sel.Delivered}× {Short(sel.Type)}? You lose the {Ui.Money(sel.Paid)} already paid.", "Cancel order", () => Act(E.CancelOrder(St, me, sel.Id), "Order cancelled.")), null, 13));
    }

    // ---------- used aircraft ----------
    void Used(VBoxContainer root)
    {
        var me = Me; var yf = Ui.Yf;
        var ok = St.Used.Where(L => E.BlocAllows(me, L.Type, St.Turn).Ok).ToList();
        var types = ok.Select(L => L.Type).Distinct().OrderBy(Ui.AcName).ToList();
        if (_usedType == null || !types.Contains(_usedType)) _usedType = types.FirstOrDefault();
        var cols = Ui.Row(0); cols.SizeFlagsVertical = SizeFlags.ExpandFill; root.AddChild(cols);
        var t = new Table(new[] { new Table.Column("Type", 1.4f, false, false), new Table.Column("For sale", 0.9f, true, false) });
        foreach (var ty in types)
        {
            var ls = ok.Where(L => L.Type == ty).ToList(); string tt = ty;
            t.AddRow(() => { _usedType = tt; Refresh(); }, ty == _usedType, Ui.L(Short(ty), 13, Ui.Text, Ui.SemiBold), Ui.L($"{ls.Count} · from {Ui.Money(ls.Min(L => L.Price))}", 12, Ui.Text2));
        }
        if (types.Count == 0) t.AddNote("Nothing for sale.");
        t.SizeFlagsStretchRatio = 0.7f;
        cols.AddChild(t);
        cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });
        var right = Ui.Col(0); right.SizeFlagsHorizontal = SizeFlags.ExpandFill; right.SizeFlagsStretchRatio = 1.6f; cols.AddChild(right);
        if (_usedType == null) return;
        var a = E.ACI[_usedType];
        right.AddChild(Ui.Pad(Ui.Col(6, Ui.L(a.Name, 18, Ui.Text, Ui.SemiBold), Spec(a)), 18, 14, 18, 6));
        var lt = new Table(new[] { new Table.Column("Seller", 1.3f, false, false), new Table.Column("Built", 0.5f, false, false), new Table.Column("Condition", 0.7f, false, false), new Table.Column("Seats", 0.5f, false, false), new Table.Column("Upkeep", 0.6f, false, false), new Table.Column("Price", 0.8f, true, false), new Table.Column("", 0.6f, true, false) }, padX: 18);
        foreach (var L in ok.Where(L => L.Type == _usedType).OrderBy(L => L.Price))
        {
            var b = Ui.Btn("Buy", () => Act(E.BuyUsed(St, me, L.Id), $"Bought a {Short(L.Type)}."), "Soft"); b.Disabled = me.Cash < L.Price; b.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            lt.AddRow(null, false, Ui.L(L.Seller ?? "Aircraft broker", 13), Ui.L(Math.Floor(yf - L.Age).ToString(), 13), Ui.L($"{L.Cond}%", 13), Ui.L(Engine.CfgSeats(L.Cfg).ToString(), 13),
                Ui.L($"×{Engine.MaintAgeFactor(L.Age):0.0}", 13, Ui.Text2).With(l => l.TooltipText = "Maintenance cost compared with a new aircraft"), Ui.L(Ui.Money(L.Price), 13), b);
        }
        right.AddChild(lt);
    }

    Control Spec(AircraftType a)
    {
        var g = new GridContainer { Columns = 4 }; g.AddThemeConstantOverride("h_separation", 14); g.AddThemeConstantOverride("v_separation", 3);
        void KV(string k, string v) { g.AddChild(Ui.L(k, 12, Ui.Muted)); g.AddChild(Ui.L(v, 12)); }
        KV("Range", Ui.Miles(a.Range)); KV("Cruise", Ui.Num(a.Speed * 0.621371) + " mph");
        KV("Seats", $"{a.Seats} (up to {a.SeatsMax})"); KV("Fuel burn", Ui.Num(a.Burn / 3.03) + " gal/h");
        KV("Runway needed", Ui.Num(a.Rwy) + " ft"); KV("Turnaround", $"{E.TurnMin(a.Id, null, null)} min");
        KV("Cockpit crew", a.Cockpit.ToString()); KV("Maker", $"{a.Maker} · {a.Entry}{(a.End < 2031 ? "–" + a.End : "")}");
        return g;
    }

    // ---------- order new / lease ----------
    void NewOrLease(VBoxContainer root, bool isNew)
    {
        var me = Me; var yf = Ui.Yf;
        var list = G.Data.Aircraft.Where(a => isNew ? E.Orderable(me, a.Id, St.Turn).Ok : (E.LeaseOffer(St, me, a.Id) != null && E.BlocAllows(me, a.Id, St.Turn).Ok)).ToList();
        var sel = list.FirstOrDefault(a => a.Id == _pick);
        var makers = list.Select(a => a.Maker).Distinct().OrderBy(x => x).ToList();
        string mk = sel?.Maker ?? (_maker != null && makers.Contains(_maker) ? _maker : null);
        var cols = Ui.Row(0); cols.SizeFlagsVertical = SizeFlags.ExpandFill; root.AddChild(cols);
        var t = new Table(new[] { new Table.Column(mk == null ? "Manufacturer" : mk, 1.4f, false, false), new Table.Column("", 1f, true, false) });
        t.SizeFlagsStretchRatio = 0.8f;
        if (mk == null)
            foreach (var x in makers) { var ms = list.Where(a => a.Maker == x).ToList(); string xx = x; t.AddRow(() => { _maker = xx; _pick = null; Refresh(); }, false, Ui.L(x, 14, Ui.Text, Ui.SemiBold), Ui.L($"{ms.Count} model{(ms.Count > 1 ? "s" : "")}", 12, Ui.Muted)); }
        else
        {
            t.AddRow(() => { _maker = null; _pick = null; Refresh(); }, false, Ui.L("‹ All manufacturers", 13, Ui.Accent), Ui.L(""));
            foreach (var a in list.Where(a => a.Maker == mk))
            {
                string id = a.Id;
                string price = isNew ? Ui.Money(E.NewPrice(a.Id)) : Ui.Money(E.LeaseOffer(St, me, a.Id).PerTurn) + " a turn";
                t.AddRow(() => { _pick = id; _cfg = null; Refresh(); }, sel?.Id == a.Id, Ui.Col(1, Ui.L(a.Name.Replace(mk, "").Trim() is var nm && nm != "" ? nm : a.Name, 14, Ui.Text, Ui.SemiBold), Ui.L($"{a.Seats} seats · {Ui.Miles(a.Range)}", 12, Ui.Muted)), Ui.L(price, 12, Ui.Text2));
            }
        }
        if (list.Count == 0) t.AddNote("Nothing available.");
        cols.AddChild(t);
        cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });
        var right = Ui.Col(0); right.SizeFlagsHorizontal = SizeFlags.ExpandFill; right.SizeFlagsStretchRatio = 1.4f; cols.AddChild(right);
        if (sel == null) { right.AddChild(Ui.Pad(Ui.P(mk == null ? "Pick a manufacturer." : "Pick a model.", 14, Ui.Muted), 18, 16, 18, 0)); return; }

        double y0 = Math.Max(yf, sel.Entry);
        if (_cfg == null)
        {
            var pref = me.CfgPref?.GetValueOrDefault(sel.Id);
            _cfg = pref?.Cfg?.Clone() ?? E.DefaultCfg(sel.Id, yf);
            _cab = pref?.Cab?.Clone() ?? E.DefaultCab(y0, "flag");
            _cab.Seat = Math.Min(_cab.Seat, E.BestCab("seat", y0)); _cab.Ife = Math.Min(_cab.Ife, E.BestCab("ife", y0));
            _qty = 1; _years = 5; _plan = "pdp";
        }
        var (scroll, body) = Ui.Scroll(10); right.AddChild(scroll);
        var col = Ui.Col(10); col.SizeFlagsHorizontal = SizeFlags.ExpandFill; body.AddChild(Ui.Pad(col, 18, 14, 18, 14));
        col.AddChild(Ui.L(sel.Name, 20, Ui.Text, Ui.SemiBold));
        if (!string.IsNullOrEmpty(sel.Note)) col.AddChild(Ui.P(sel.Note, 12, Ui.Muted));
        col.AddChild(Spec(sel));
        col.AddChild(Ui.Caps("Cabin"));
        SpinBox Seats(string k, double v)
        {
            var s = new SpinBox { MinValue = 0, MaxValue = 900, Value = v, Step = 1, CustomMinimumSize = new Vector2(90, 0) };
            s.ValueChanged += nv => { _cfg[k] = Math.Max(0, (int)nv); Refresh(); };
            return s;
        }
        var seatRow = Ui.Row(10, Ui.L("First", 13, Ui.Text2), Seats("F", _cfg.F));
        if (Engine.HasBusiness(yf)) { seatRow.AddChild(Ui.L("Business", 13, Ui.Text2)); seatRow.AddChild(Seats("J", _cfg.J)); }
        seatRow.AddChild(Ui.L("Economy", 13, Ui.Text2)); seatRow.AddChild(Seats("Y", _cfg.Y));
        col.AddChild(seatRow);
        double cmax = E.CabUnits(sel.Id, _cab), units = E.CfgUnits(_cfg);
        col.AddChild(Ui.Meter(units / cmax, units > cmax ? new Color("#c25a45") : Ui.Accent));
        col.AddChild(Ui.L($"Cabin space used: {Math.Round(units)} of {Math.Round(cmax)}. A first class seat takes 2.5 economy seats, business 1.8. Fixed for the aircraft's life.", 12, Ui.Muted));
        var cabRow = Ui.Row(10);
        void CabSel(string k, string label, List<CabinOption> opts, bool show = true)
        {
            if (!show) return;
            var ob = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, CustomMinimumSize = new Vector2(40, 0) };
            var idx = new List<int>();
            for (int i = 0; i < opts.Count; i++) { if (opts[i].From != null && opts[i].From > y0) continue; ob.AddItem(opts[i].Name + (opts[i].Cost > 0 ? $" (+{Ui.Money(opts[i].Cost)} a seat)" : "")); idx.Add(i); }
            double cur = k == "pitch" ? _cab.Pitch : k == "seat" ? _cab.Seat : _cab.Ife;
            ob.Selected = Math.Max(0, idx.IndexOf((int)cur));
            ob.ItemSelected += s => { int v = idx[(int)s]; if (k == "pitch") _cab.Pitch = v; else if (k == "seat") _cab.Seat = v; else _cab.Ife = v; Refresh(); };
            cabRow.AddChild(Ui.Col(3, Ui.L(label, 12, Ui.Muted), ob).With(c => c.SizeFlagsHorizontal = SizeFlags.ExpandFill));
        }
        CabSel("pitch", "Legroom", G.Data.CabinPitch); CabSel("seat", "Premium seats", G.Data.CabinSeat, _cfg.F + _cfg.J > 0); CabSel("ife", "Entertainment", G.Data.CabinIfe);
        col.AddChild(cabRow);
        col.AddChild(Ui.L($"Cabin: +{Ui.Money(E.CabinCost(_cfg, _cab))} an aircraft", 12, Ui.Muted));
        string bad = E.ValidCfg(sel.Id, _cfg, y0, _cab);

        var qty = new SpinBox { MinValue = 1, MaxValue = isNew ? 300 : 50, Value = _qty, Step = 1, CustomMinimumSize = new Vector2(90, 0) };
        qty.ValueChanged += v => { _qty = (int)v; Refresh(); };
        var g = new GridContainer { Columns = 2 }; g.AddThemeConstantOverride("h_separation", 16); g.AddThemeConstantOverride("v_separation", 5);
        void KV(string a, string b, bool bold = false) { g.AddChild(Ui.L(a, 13, Ui.Muted)); g.AddChild(Ui.L(b, 13, Ui.Text, bold ? Ui.SemiBold : null)); }
        if (isNew)
        {
            var plan = new OptionButton(); plan.AddItem("Deposit, then payments until delivery"); plan.AddItem($"Pay in full now (−{Ui.Pct(G.Data.CashDiscount)})");
            plan.Selected = _plan == "cash" ? 1 : 0; plan.ItemSelected += i => { _plan = i == 1 ? "cash" : "pdp"; Refresh(); };
            col.AddChild(Ui.Row(10, Ui.L("Quantity", 13, Ui.Text2), qty, Ui.L("Payment", 13, Ui.Text2), plan));
            var q = E.OrderQuote(St, me, sel.Id, _qty, _plan, _cfg, _cab);
            double bd = Engine.BulkDiscount(_qty);
            KV("Price each", Ui.Money(q.Unit) + (bd > 0 ? $" (−{bd * 100:0.0}% for {_qty})" : ""));
            KV("Total", Ui.Money(q.Total)); KV("Pay now", Ui.Money(q.Now), true);
            if (_plan == "pdp") KV("Then each turn, to start", Ui.Money(q.PerTurnFirst));
            KV("Deliveries", $"{Ui.MonthYear(q.Dp.First)} to {Ui.MonthYear(q.Dp.Last)}");
            col.AddChild(g);
            if (bad != null) col.AddChild(Ui.P(bad, 13, Ui.Bad));
            col.AddChild(Ui.Btn("Place order", () => { var e = E.OrderAircraft(St, me, sel.Id, _cfg.Clone(), _qty, _plan, _cab.Clone()); if (e == null) { Tab = 1; _order = me.Orders.LastOrDefault()?.Id; } Act(e, "Order placed. This cabin layout is saved for your next order of this type."); }, "Primary").With(b => { b.Disabled = bad != null; b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; }));
        }
        else
        {
            var yrs = new OptionButton(); foreach (var y in new[] { 2, 5, 10 }) yrs.AddItem($"{y} years");
            yrs.Selected = _years == 2 ? 0 : _years == 10 ? 2 : 1; yrs.ItemSelected += i => { _years = new[] { 2, 5, 10 }[i]; Refresh(); };
            col.AddChild(Ui.Row(10, Ui.L("Quantity", 13, Ui.Text2), qty, Ui.L("For", 13, Ui.Text2), yrs));
            var off = E.LeaseOffer(St, me, sel.Id); double per = off.PerTurn + E.LeaseRate(sel.Id, E.CabinCost(_cfg, _cab), 0, E.Classic ? -1 : Ui.Yf);
            KV("Each, a turn", Ui.Money(per), true); KV("Rent a year", $"{Ui.Pct(per * 26 / Math.Max(1, off.Value + E.CabinCost(_cfg, _cab)))} of its value"); KV("Security deposit", Ui.Money(per * (E.Classic ? 2 : 6.5) * _qty)); KV("Age", off.Age > 0 ? $"{off.Age} years" : "New");
            col.AddChild(g);
            if (bad != null) col.AddChild(Ui.P(bad, 13, Ui.Bad));
            col.AddChild(Ui.Btn("Sign lease", () => { var e = E.LeaseAircraft(St, me, sel.Id, _cfg.Clone(), _years, _qty, _cab.Clone()); if (e == null) Tab = 0; Act(e, "Leased. This cabin layout is saved for next time."); }, "Primary").With(b => { b.Disabled = bad != null; b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; }));
        }
    }
}
