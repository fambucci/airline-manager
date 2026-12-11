using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>Your routes: a sortable list; the selected route shows its money for the last turn.</summary>
public partial class RoutesScreen : Screen
{
    public override string Key => "routes";
    public override float PanelWidth => 900;
    int _sort = 5; bool _desc = true;
    public int? Selected;
    string _hub = "";
    bool _fareTool; double _lo = 0, _hi = 100, _pct = 100;

    /// <summary>Route cost lines grouped for display.</summary>
    public static readonly Dictionary<string, string> RouteCostNames = new()
    {
        ["fuel"] = "Fuel", ["pilots"] = "Crew", ["cabin"] = "Crew", ["maintenance"] = "Maintenance", ["airport"] = "Airport and navigation",
        ["navigation"] = "Airport and navigation", ["service"] = "Passenger service", ["sales"] = "Sales and booking", ["insurance"] = "Passenger service",
        ["cargoHandling"] = "Mail and freight handling",
    };

    protected override void Build(VBoxContainer root)
    {
        var me = Me; var yf = Ui.Yf;
        var L = me.Last?.Routes ?? new Dictionary<int, RouteReport>();
        Header(root, "Routes", null, Ui.Btn("New route", () => H.Open(new RouteEditor(null, null)), "Primary"));

        // filters
        var hubs = me.Hubs.KeyList();
        var tools = Ui.Row(10);
        if (hubs.Count > 1)
        {
            var ob = new OptionButton();
            ob.AddItem($"All hubs ({me.Routes.Count})");
            foreach (var h in hubs) ob.AddItem($"{Ui.CityName(h)} ({me.Routes.Count(r => r.A == h || r.B == h)})");
            ob.Selected = _hub == "" ? 0 : hubs.IndexOf(_hub) + 1;
            ob.ItemSelected += i => { _hub = i == 0 ? "" : hubs[(int)i - 1]; Refresh(); };
            tools.AddChild(ob);
        }
        tools.AddChild(Ui.Btn(_fareTool ? "Close fare tool" : "Set fares by occupancy", () => { _fareTool = !_fareTool; Refresh(); }, null, 13));
        root.AddChild(Ui.Pad(tools, 20, 0, 20, 8));

        var list = me.Routes.Where(r => _hub == "" || r.A == _hub || r.B == _hub).ToList();
        bool InBand(RouteReport x) => x != null && !double.IsNaN(x.Lf) && x.Lf * 100 >= _lo && x.Lf * 100 <= _hi;
        if (_fareTool) root.AddChild(Ui.Pad(FareTool(list.Where(r => InBand(L.GetValueOrDefault(r.Id))).ToList()), 20, 0, 20, 10));

        // the list
        double Val(Route r, int col)
        {
            var x = L.GetValueOrDefault(r.Id);
            return col switch
            {
                1 => E.RouteDist(r), 2 => Engine.RouteFreq(r), 3 => x != null && !double.IsNaN(x.Pax) ? x.Pax : -1,
                4 => x != null && !double.IsNaN(x.Lf) ? x.Lf : -1, 5 => x != null && !double.IsNaN(x.Profit) ? x.Profit : double.NegativeInfinity, _ => 0,
            };
        }
        var rows = _sort == 0 ? (_desc ? list.OrderByDescending(Ui.RouteName) : list.OrderBy(Ui.RouteName)).ToList()
            : (_desc ? list.OrderByDescending(r => Val(r, _sort)) : list.OrderBy(r => Val(r, _sort))).ToList();

        var t = new Table(new[] { new Table.Column("Route", 2.4f), new Table.Column("Distance", 0.8f, true), new Table.Column("Flights / wk", 0.8f, true), new Table.Column("Pax / turn", 0.8f, true),
                new Table.Column("Occupancy", 0.8f, true), new Table.Column("Profit / turn", 1f, true) },
            _sort, _desc, c => { if (c == _sort) _desc = !_desc; else { _sort = c; _desc = c != 0; } Refresh(); });
        if (Selected != null && !list.Any(r => r.Id == Selected)) Selected = null;
        foreach (var r in rows)
        {
            var x = L.GetValueOrDefault(r.Id);
            bool match = _fareTool && InBand(x);
            string sub = (r.Stops.Count > 0 ? "via " + string.Join(", ", r.Stops.Select(Ui.CityName)) + " · " : "") + AircraftOn(me, r);
            if (r.Suspended != null) sub = "Suspended: " + r.Suspended;
            var name = Ui.Col(0, Ui.L(Ui.RouteName(r), 13, Ui.Text, Ui.SemiBold), Ui.L(sub, 11, r.Suspended != null ? Ui.Bad : Ui.Muted));
            foreach (Control c in name.GetChildren()) { ((Label)c).ClipText = true; ((Label)c).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; }
            bool has = x != null && !double.IsNaN(x.Profit);
            var profit = Ui.L(has ? Ui.MoneySigned(x.Profit) : "–", 13, !has ? Ui.Muted : x.Profit < 0 ? Ui.Bad : Ui.Good, null, HorizontalAlignment.Right);
            int id = r.Id;
            t.AddRow(() => { Selected = Selected == id ? null : id; H.SelectedRouteKey = Selected != null ? $"{Me.Id}:{Selected}" : null; Refresh(); H.Scene?.RedrawRoutes(); },
                Selected == r.Id || match, name, Ui.L(Ui.Miles(E.RouteDist(r))), Ui.L(Engine.RouteFreq(r).ToString()), Ui.L(has ? Ui.Num(x.Pax) : "–"), Ui.L(has ? Ui.Pct(x.Lf) : "–"), profit);
        }
        if (list.Count == 0) t.AddNote("No routes.");

        if (Selected != null)
        {
            var r = me.Routes.First(x => x.Id == Selected);
            t.SizeFlagsVertical = SizeFlags.ExpandFill;
            root.AddChild(t);
            root.AddChild(Ui.Pad(Detail(r, L.GetValueOrDefault(r.Id)), 20, 10, 20, 16));
        }
        else root.AddChild(t);
    }

    public static string AircraftOn(Airline me, Route r)
    {
        var c = new Dictionary<string, int>();
        foreach (var id in r.Flights.Select(f => f.Plane).Distinct())
        {
            var p = Game.Instance.Engine.PlaneById(me, id); if (p == null) continue;
            c[p.Type] = c.GetValueOrDefault(p.Type) + 1;
        }
        return c.Count == 0 ? "no aircraft" : string.Join(", ", c.Select(kv => $"{kv.Value}× {Ui.AcName(kv.Key).Split('/')[0].Trim()}"));
    }

    Control Detail(Route r, RouteReport x)
    {
        var me = Me;
        var col = Ui.Col(10);
        var est = E.EstimateRoute(St, me, r);
        var rivals = est.Rivals ?? new List<Offer>();
        string riv = rivals.Count == 0 ? "No other airline flies it" : $"{rivals.Count} other airline{(rivals.Count > 1 ? "s" : "")}" + (x != null && !double.IsNaN(x.Share) ? $" · your share {Ui.Pct(x.Share)}" : "");
        col.AddChild(Ui.Row(8, Ui.L(Ui.RouteName(r).ToUpperInvariant() + " · LAST TURN", 12, Ui.Muted, Ui.SemiBold), Ui.Spacer(), Ui.L(riv, 12, Ui.Muted)));
        if (x == null || double.IsNaN(x.Profit) || x.Costs == null)
            col.AddChild(Ui.P(r.Suspended != null ? "Suspended: " + r.Suspended : "No figures yet.", 13, Ui.Muted));
        else
        {
            var g = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            g.AddThemeConstantOverride("v_separation", 3); g.AddThemeConstantOverride("h_separation", 10);
            void Line(string label, string val, Color? c = null, Font f = null, bool rule = false)
            {
                var l = Ui.L(label, 13, c ?? Ui.Text2, f); l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                var v = Ui.L(val, 13, c ?? Ui.Text, f, HorizontalAlignment.Right);
                g.AddChild(l); g.AddChild(v);
            }
            double fareY = E.Nominal(r.Fares.Y, Ui.Yf);
            Line($"Tickets ({Ui.Num(x.Pax)} passengers{(x.PaxConn > 0.5 ? $", {Ui.Num(x.PaxConn)} connecting" : "")} · ${Math.Round(fareY)} economy)", Ui.Acct(x.RevTickets));
            if (x.Rev - x.RevTickets > 0.5) Line("Mail and freight", Ui.Acct(x.Rev - x.RevTickets));
            Line("Revenue", Ui.Acct(x.Rev), Ui.Text, Ui.SemiBold);
            var groups = new List<(string, double)>();
            foreach (var kv in x.Costs)
            {
                string n = RouteCostNames.GetValueOrDefault(kv.Key, kv.Key);
                int i = groups.FindIndex(q => q.Item1 == n);
                if (i < 0) groups.Add((n, kv.Value)); else groups[i] = (n, groups[i].Item2 + kv.Value);
            }
            groups = groups.Where(q => q.Item2 > 0.5).OrderByDescending(q => q.Item2).ToList();
            foreach (var (n, v) in groups) Line(n, Ui.Acct(v, null, true), Ui.Text2);
            Line("Profit", Ui.Acct(x.Profit), x.Profit < 0 ? Ui.Bad : Ui.Good, Ui.Bold);
            var pie = new DonutRing { Parts = groups.Select(q => q.Item2).ToArray(), CustomMinimumSize = new Vector2(96, 96), SizeFlagsVertical = SizeFlags.ShrinkBegin };
            pie.TooltipText = string.Join("\n", groups.Select(q => $"{q.Item1}: {Ui.Pct(q.Item2 / groups.Sum(z => z.Item2))}"));
            var legend = Ui.Col(3);
            for (int i = 0; i < groups.Count; i++)
                legend.AddChild(Ui.Row(6, new ColorRect { Color = Ui.Series[i % Ui.Series.Length], CustomMinimumSize = new Vector2(9, 9), SizeFlagsVertical = SizeFlags.ShrinkCenter }, Ui.L(groups[i].Item1, 11, Ui.Muted)));
            col.AddChild(Ui.Row(18, Ui.Col(8, pie, legend), g));
            col.AddChild(Ui.L($"Occupancy {Ui.Pct(x.Lf)} · {Ui.Num(x.Flights)} flights · market {Ui.Num(est.MarketQ)} passengers a week each way" + (x.Maturity < 0.99 ? $" · still building up ({Ui.Pct(x.Maturity)})" : ""), 12, Ui.Muted));
        }
        var tt = Ui.Btn("Timetable and fares", () => H.Open(new RouteEditor(r, null)));
        var show = Ui.Btn("Show on map", () => { H.Scene?.CentreOn(r.A); });
        var close = Ui.Btn("Close route", () => Confirm.Ask($"Close {Ui.RouteName(r)}? Its aircraft become free.", "Close route", () => { E.CloseRoute(St, Me, r.Id); Selected = null; Act(null, "Route closed."); }));
        foreach (var b in new[] { tt, show, close }) b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.AddChild(Ui.Row(8, tt, show, close));
        return Ui.Boxed(col, Ui.Inset, Ui.Border, 10, 16);
    }

    Control FareTool(List<Route> matched)
    {
        SpinBox Spin(double v, double min, double max, Action<double> set)
        {
            var s = new SpinBox { MinValue = min, MaxValue = max, Value = v, Step = 1, CustomMinimumSize = new Vector2(84, 0), Suffix = "%" };
            s.ValueChanged += nv => { set(nv); Refresh(); };
            return s;
        }
        var col = Ui.Col(8, Ui.L("Set fares by occupancy", 14, Ui.Text, Ui.SemiBold),
            Ui.Row(8, Ui.L("Routes with occupancy from", 13, Ui.Text2), Spin(_lo, 0, 100, v => _lo = v), Ui.L("to", 13, Ui.Text2), Spin(_hi, 0, 100, v => _hi = v),
                Ui.L("· set all fares to", 13, Ui.Text2), Spin(_pct, 30, 250, v => _pct = v), Ui.L("of market", 13, Ui.Text2)),
            Ui.Row(10, Ui.Btn($"Apply to {matched.Count} route{(matched.Count == 1 ? "" : "s")}", () =>
            {
                double yf = Ui.Yf;
                foreach (var r in matched) { var d = E.DefaultFares(E.Dist(r.A, r.B), yf); r.Fares = new Fares { F = d.F * _pct / 100, J = d.J * _pct / 100, Y = d.Y * _pct / 100 }; }
                Act(null, $"Fares set to {_pct}% of market on {matched.Count} route{(matched.Count == 1 ? "" : "s")}.");
            }, "Primary", 13).With(b => b.Disabled = matched.Count == 0), Ui.L("Matching routes are highlighted. Uses last turn's occupancy.", 12, Ui.Muted)));
        return Ui.Boxed(col, Ui.Inset, Ui.Border, 10, 14);
    }
}

/// <summary>A small "are you sure?" pop-up.</summary>
public static class Confirm
{
    public static void Ask(string question, string yes, Action onYes)
    {
        var p = Ui.Boxed(Ui.Col(16, Ui.P(question, 15, Ui.Text),
            Ui.Row(10, Ui.Spacer(), Ui.Btn("Cancel", () => Hud.I.CloseModal()), Ui.Btn(yes, () => { Hud.I.CloseModal(); onYes(); }, "Primary"))), Ui.Panel, Ui.Border, 14, 22);
        p.CustomMinimumSize = new Vector2(440, 0);
        Hud.I.ShowModal(p);
    }
}
