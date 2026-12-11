using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>Your whole timetable: every departure with its flight number, local times, days and aircraft.</summary>
public partial class TimetableScreen : Screen
{
    public override string Key => "timetable";
    public override float PanelWidth => 1000;
    string _city = "";
    int _sort = 2; bool _desc;

    protected override void Build(VBoxContainer root)
    {
        var me = Me;
        Header(root, "Timetable");
        var rows = new List<(string fn, Route r, string from, string to, double dep, double arr, int[] days, string ac, int nfn)>();
        foreach (var r in me.Routes)
        {
            var sched = E.SchedOf(r);
            var trips = E.Trips(me, r);
            int Dep(double tLocal) { int k = sched.FindIndex(s => Math.Abs(Mod(s.T) - Mod(tLocal)) < 0.5); return k < 0 ? 0 : k; }
            foreach (var g in trips.GroupBy(t => (Math.Round(t.TLocal), t.Plane)).GroupBy(x => x.Key.Item1))
            {
                var ts = g.SelectMany(x => x).ToList(); var t0 = ts[0];
                string ac = string.Join(", ", ts.Select(t => t.Plane).Distinct().Select(id => E.PlaneById(me, id)?.Name).Where(n => n != null));
                var od = new int[7]; foreach (var tr in ts) od[tr.Day] = 1;
                string fo = RouteEditor.FlightNo(me, r, Dep(t0.TLocal));
                rows.Add((fo, r, r.A, r.B, Mod(t0.TLocal), t0.ArrLocal, od, ac, int.Parse(fo.Split(' ')[1])));
                var bd = new int[7]; foreach (var tr in ts) bd[tr.RetDay % 7] = 1;
                string fb = RouteEditor.FlightNo(me, r, Dep(t0.TLocal), true);
                rows.Add((fb, r, r.B, r.A, t0.RetLocal, t0.ArrALocal, bd, ac, int.Parse(fb.Split(' ')[1])));
            }
        }
        var flying = me.Fleet.Count(p => E.PlaneHours(me).GetValueOrDefault(p.Id) > 0);
        var hrs = E.PlaneHours(me);
        double avg = flying > 0 ? hrs.Values.Where(v => v > 0).Average() : 0;
        root.AddChild(Ui.Pad(Ui.Cards(Ui.Card("Departures a week", Ui.Num(rows.Sum(x => x.days.Sum()))), Ui.Card("Aircraft flying", $"{flying} of {me.Fleet.Count}"),
            Ui.Card("Hours a week", Math.Round(avg).ToString(), "average aircraft"), Ui.Card("Routes", me.Routes.Count.ToString())), 20, 0, 20, 10));

        var cities = rows.Select(x => x.from).Distinct().OrderBy(Ui.CityName).ToList();
        var ob = new OptionButton(); ob.AddItem("All airports");
        foreach (var c in cities) ob.AddItem($"Leaving {Ui.CityName(c)} ({rows.Count(x => x.from == c)})");
        ob.Selected = _city == "" ? 0 : cities.IndexOf(_city) + 1;
        ob.ItemSelected += i => { _city = i == 0 ? "" : cities[(int)i - 1]; Refresh(); };
        root.AddChild(Ui.Pad(Ui.Row(8, ob, Ui.Spacer(), Ui.L("Local times at each airport", 12, Ui.Muted)), 20, 0, 20, 6));

        var list = rows.Where(x => _city == "" || x.from == _city).ToList();
        Func<(string fn, Route r, string from, string to, double dep, double arr, int[] days, string ac, int nfn), IComparable> key = _sort switch
        {
            0 => x => x.nfn, 1 => x => Ui.CityName(x.from) + Ui.CityName(x.to), 3 => x => x.ac, _ => x => x.dep,
        };
        list = (_desc ? list.OrderByDescending(key) : list.OrderBy(key)).ToList();
        var t = new Table(new[] { new Table.Column("Flight", 0.6f), new Table.Column("From – to", 1.6f), new Table.Column("Departs", 0.6f), new Table.Column("Arrives", 0.6f, false, false), new Table.Column("Days", 1.2f, false, false), new Table.Column("Aircraft", 1f) },
            _sort == 3 ? 5 : _sort, _desc, c => { int k = c == 5 ? 3 : c; if (k == _sort) _desc = !_desc; else { _sort = k; _desc = false; } Refresh(); });
        foreach (var x in list)
        {
            var r = x.r;
            var days = Ui.Row(3);
            for (int d = 0; d < 7; d++) days.AddChild(Ui.L(Engine.DAYS[d][..1], 12, x.days[d] != 0 ? Ui.Text : new Color("#3a4a58"), x.days[d] != 0 ? Ui.SemiBold : null).With(l => l.CustomMinimumSize = new Vector2(12, 0)));
            t.AddRow(() => H.Open(new RouteEditor(r, null)), false, Ui.L(x.fn, 14, Ui.Accent, Ui.SemiBold), Ui.L($"{Ui.CityName(x.from)} – {Ui.CityName(x.to)}", 14),
                Ui.L(Engine.FmtTime(x.dep), 14, Ui.Text, Ui.SemiBold), Ui.L(Engine.FmtTime(x.arr) + (x.arr < x.dep ? " +1" : ""), 14, Ui.Text2), days, Ui.L(x.ac, 13, Ui.Text2));
        }
        if (list.Count == 0) t.AddNote("No flights yet. Open a route and add departures to it.");
        else t.AddNote("Click a flight to change its route's timetable.");
        root.AddChild(t);
    }

    static double Mod(double m) => ((m % 1440) + 1440) % 1440;
}
