using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>Company: staff pay and morale, maintenance and training; advertising and brand; service and loyalty; name and colours.</summary>
public partial class CompanyScreen : Screen
{
    public override string Key => "company";
    public override float PanelWidth => 1080;
    public int Tab;

    static readonly string[] StaffNames = { "Pilots", "Cabin crew", "Mechanics", "Ground staff", "Office staff" };
    static string MoraleWord(double v) => v < 30 ? "Angry" : v < 45 ? "Unhappy" : v < 60 ? "Okay" : v < 75 ? "Content" : "Happy";

    protected override void Build(VBoxContainer root)
    {
        Header(root, "Company");
        root.AddChild(Ui.Pad(Tabs.Make(new[] { "Staff and operations", "Advertising", "Service and loyalty", "Passengers", "Name and colours" }, Tab, i => { Tab = i; Msg = null; Refresh(); }), 20, 0, 20, 0));
        root.AddChild(Ui.HLine());
        var (scroll, body) = Ui.Scroll(0);
        root.AddChild(scroll);
        var col = Ui.Col(10); col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(Ui.Pad(col, 20, 14, 20, 16));
        switch (Tab)
        {
            case 1: Ads(col); break;
            case 2: Service(col); break;
            case 3: Passengers(col); break;
            case 4: Identity(col); break;
            default: Staff(col); break;
        }
    }

    /// <summary>A slider that previews while dragging and applies when let go.</summary>
    static HSlider Slider(double min, double max, double step, double value, Action<double> preview, Action<double> commit)
    {
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(120, 22), FocusMode = FocusModeEnum.None };
        bool dragging = false;
        s.DragStarted += () => dragging = true;
        s.DragEnded += _ => { dragging = false; commit(s.Value); };
        s.ValueChanged += v => { preview?.Invoke(v); if (!dragging) commit(v); };
        return s;
    }

    // ---------- staff ----------
    void Staff(VBoxContainer col)
    {
        var me = Me; var yf = Ui.Yf; var L = me.Last;
        var hc = E.Headcount(St, me);
        var ops = E.Ops(St, me, true);
        double payroll = L == null ? 0 : L.Cost.Get("pilots") + L.Cost.Get("cabin") + L.Cost.Get("hq") + L.Cost.Get("stations");
        col.AddChild(Ui.Cards(Ui.Card("Staff", Ui.Num(hc.Values.Sum())), Ui.Card("Staff costs", L != null ? Ui.Money(payroll) : "–", "last turn"),
            Ui.Card("On time", Ui.Pct(ops.Punctuality), null, ops.Punctuality < 0.75 ? Ui.Bad : null),
            Ui.Card("Flights flown", (ops.Completion * 100).ToString("0.0") + "%", null, ops.Completion < 0.975 ? Ui.Bad : null),
            Ui.Card("Service", ServiceWord(ops.Service)),
            Ui.Card("Leaving a year", Ui.Pct(ops.Turnover), null, ops.Turnover > 0.12 ? Ui.Bad : null)));
        if (ops.StrikeRisk > 0.005)
        {
            int worst = Enumerable.Range(0, 4).OrderBy(k => me.Staff.Morale[k]).First();
            col.AddChild(Ui.Boxed(Ui.Row(10, Ui.Boxed(Ui.L("STRIKE RISK", 10, Colors.White, Ui.Bold), Ui.AlertTag, Ui.AlertTag, 5, 3),
                Ui.L($"{Ui.Pct(ops.StrikeRisk)} a turn · {StaffNames[worst].ToLowerInvariant()}", 13, Ui.Text)), Ui.AlertBg, Ui.AlertEdge, 10, 10));
        }
        col.AddChild(Ui.Gap(4));
        var g = new GridContainer { Columns = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("h_separation", 18); g.AddThemeConstantOverride("v_separation", 10);
        foreach (var h in new[] { "", "People", "Salary a year", "Against market", "Morale" }) g.AddChild(Ui.L(h.ToUpperInvariant(), 11, Ui.Muted, Ui.SemiBold));
        for (int k = 0; k < 5; k++)
        {
            int kk = k; double m = me.Staff.Morale[k], market = E.Salary(me, k, yf);
            g.AddChild(Ui.L(StaffNames[k], 14, Ui.Text, Ui.SemiBold));
            g.AddChild(Ui.L(Ui.Num(hc.GetValueOrDefault(Sim.Staff.Keys[k])), 14));
            var sal = Ui.L(Ui.Money(market * me.Staff.Pay[k]), 14).With(l => l.CustomMinimumSize = new Vector2(100, 0));
            g.AddChild(Ui.Col(0, sal, Ui.L("market " + Ui.Money(market), 11, Ui.Muted)));
            var pct = Ui.L(PayText(me.Staff.Pay[k]), 13, me.Staff.Pay[k] > 1.001 ? Ui.Good : me.Staff.Pay[k] < 0.999 ? Ui.Bad : Ui.Text2);
            pct.CustomMinimumSize = new Vector2(70, 0);
            var sl = Slider(0.7, 1.5, 0.05, me.Staff.Pay[k], v => { pct.Text = PayText(v); sal.Text = Ui.Money(market * v); }, v => { me.Staff.Pay[kk] = v; Refresh(); });
            g.AddChild(Ui.Row(8, sl, pct).With(r => r.CustomMinimumSize = new Vector2(240, 0)));
            var mc = m < 40 ? new Color("#d9694f") : m < 60 ? new Color("#d28e05") : new Color("#5fae6e");
            double target = E.MoraleTarget(me, k, (L?.Profit ?? 0) > 0);
            string arrow = target > m + 2 ? " ↑" : target < m - 2 ? " ↓" : "";
            g.AddChild(Ui.Col(3, Ui.L($"{MoraleWord(m)} · {Math.Round(m)}{arrow}", 12), Ui.Meter(m / 100, mc)).With(c => c.CustomMinimumSize = new Vector2(130, 0)));
        }
        col.AddChild(Ui.Boxed(g));
        col.AddChild(Ui.Gap(4));

        var co = G.Data.Company;
        var st = Ui.L(StaffText(me.Staffing), 12, Ui.Text2);
        var sBox = Ui.Col(6, Ui.L("Staffing", 14, Ui.Text, Ui.SemiBold),
            Slider(co.StaffMin, co.StaffMax, 0.05, me.Staffing, v => st.Text = StaffText(v), v => { me.Staffing = v; Refresh(); }), st);
        var mt = Ui.L(MtText(me.Maint), 12, Ui.Text2);
        var mBox = Ui.Col(6, Ui.L("Maintenance", 14, Ui.Text, Ui.SemiBold), Slider(0.5, 1.5, 0.05, me.Maint, v => mt.Text = MtText(v), v => { me.Maint = v; Refresh(); }), mt);
        var tr = Ui.L(TrText(me.Staff.Training), 12, Ui.Text2);
        var tBox = Ui.Col(6, Ui.L("Training", 14, Ui.Text, Ui.SemiBold), Slider(1, 2, 0.25, me.Staff.Training, v => tr.Text = TrText(v), v => { me.Staff.Training = v; Refresh(); }), tr);
        var boxes = new[] { Ui.Boxed(sBox), Ui.Boxed(mBox), Ui.Boxed(tBox) };
        foreach (var b in boxes) b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.AddChild(Ui.Row(12, boxes));
    }
    static string ServiceWord(double s) => s < 0.88 ? "Poor" : s < 0.97 ? "Below par" : s < 1.04 ? "Normal" : s < 1.12 ? "Good" : "Excellent";
    static string PayText(double v) => v > 1.001 ? $"+{Math.Round((v - 1) * 100)}%" : v < 0.999 ? $"−{Math.Round((1 - v) * 100)}%" : "market";
    static string TrText(double v) => v <= 1.001 ? "Standard" : $"+{(v - 1):0.0#}% of revenue · morale +{Math.Round(8 * (v - 1))}";
    static string StaffText(double v) => Math.Abs(v - 1) < 0.001 ? "Normal" : $"{(v < 1 ? "Lean" : "Generous")} {(v > 1 ? "+" : "−")}{Math.Round(Math.Abs(v - 1) * 100)}% · morale {(v > 1 ? "+" : "−")}{Math.Round(Math.Abs(v - 1) * G.Data.Company.StaffMorale)}";
    string MtText(double x)
    {
        var me = Me; var yf = Ui.Yf; var L = me.Last;
        double? cost = L != null && L.Cost.Get("maintenance") > 0 ? L.Cost.Get("maintenance") / me.Maint * x : null;
        double? dc = me.Fleet.Count > 0 ? me.Fleet.Average(p => Engine.CondDelta(me, p, yf, x, 0.75, p.Base != null && E.Amen(me, p.Base).Get("maintBase"))) : null;
        return $"{Math.Round(x * 100)}% · {(cost != null ? Ui.Money(cost.Value) + " a turn" : "–")} · condition {(dc == null ? "–" : (dc >= 0 ? "+" : "") + dc.Value.ToString("0.0"))} a turn";
    }

    // ---------- advertising ----------
    string _newMarket, _newCh = "press";

    void Ads(VBoxContainer col)
    {
        var me = Me; var yf = Ui.Yf;
        double spend = E.AdBudgetTotal(me);
        col.AddChild(Ui.Cards(Ui.Card("Brand", Math.Round(me.Brand).ToString(), Engine.BrandLabel(me.Brand)),
            Ui.Card("Advertising", Ui.Money(spend), "a turn"), Ui.Card("Awareness", Ui.Pct(E.NetAware(St, me)), "in the cities you fly to")));

        // markets: your countries and regions, then your cities by flights
        var dep = E.Departures(me);
        var cities = dep.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).ToList();
        if (!cities.Contains(me.Home)) cities.Insert(0, me.Home);
        var countries = cities.Select(c => "C:" + E.CountryAt(c, yf)).Distinct().ToList();
        var regions = cities.Select(c => "R:" + Ui.City(c).Region).Distinct().ToList();
        var markets = countries.Concat(regions).Concat(cities).Concat(me.Ads.Select(b => b.Market)).Distinct().ToList();
        var co = G.Data.Company;

        col.AddChild(Ui.Gap(4));
        col.AddChild(Ui.Caps("Campaigns"));
        foreach (var b in me.Ads.OrderBy(b => markets.IndexOf(b.Market)).ToList())
        {
            var ch = co.Channels.FirstOrDefault(c => c.Id == b.Ch);
            var bb = b;
            double now = me.Aware.GetValueOrDefault(b.Market), target = E.AwareTarget(b.Market, yf, me.Ads.Where(x => x.Market == b.Market));
            bool off = ch != null && E.ChannelEff(ch, b.Market, yf) <= 0;
            var name = Ui.Col(0, Ui.L(E.MarketName(b.Market, yf), 13, Ui.Text, Ui.SemiBold), Ui.L((ch?.Name ?? b.Ch) + (off ? " · not available" : ""), 11, off ? Ui.Bad : Ui.Muted));
            name.CustomMinimumSize = new Vector2(210, 0);
            var seg = Ui.Row(2);
            for (int lv = 0; lv < co.Levels.Count; lv++)
            {
                int l = lv; bool on = b.Level == lv;
                double cost = E.LevelCost(b.Market, ch, co.Levels[lv].aware, yf);
                var btn = new Button { CustomMinimumSize = new Vector2(84, 40), FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
                btn.AddThemeStyleboxOverride("normal", Ui.Box(on ? Ui.AccentDark : Ui.Inset, on ? Ui.Accent : Ui.Border, 6, 1, 0));
                btn.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Hover, Ui.Accent, 6, 1, 0));
                btn.AddThemeStyleboxOverride("pressed", Ui.Box(Ui.AccentDark, Ui.Accent, 6, 1, 0));
                var inner = Ui.Col(0, Ui.L($"{co.Levels[lv].name} · {Ui.Pct(co.Levels[lv].aware)}", 11, on ? Ui.Accent : Ui.Text, on ? Ui.SemiBold : null, HorizontalAlignment.Center),
                    Ui.L(cost > 0 ? Ui.Money(cost) : "–", 11, Ui.Muted, null, HorizontalAlignment.Center));
                inner.MouseFilter = MouseFilterEnum.Ignore; foreach (var c in inner.GetChildren()) ((Control)c).MouseFilter = MouseFilterEnum.Ignore;
                inner.SetAnchorsPreset(LayoutPreset.FullRect); inner.Alignment = BoxContainer.AlignmentMode.Center;
                btn.AddChild(inner);
                btn.Pressed += () => { bb.Level = l; E.SetAdAmounts(me, Ui.Yf); Refresh(); };
                seg.AddChild(btn);
            }
            var known = Ui.Col(0, Ui.L($"{Ui.Pct(now)} → {Ui.Pct(target)}", 13, Ui.Text, null, HorizontalAlignment.Right), Ui.L(Ui.Money(b.Amt) + " a turn", 11, Ui.Muted, null, HorizontalAlignment.Right));
            known.CustomMinimumSize = new Vector2(110, 0);
            var row = Ui.Row(10, name, seg, Ui.Spacer(), known, Ui.Btn("×", () => { me.Ads.Remove(bb); Refresh(); }, "Flat", 15));
            col.AddChild(Ui.Boxed(row, Ui.Inset, Ui.Border, 8, 6));
        }
        if (me.Ads.Count == 0) col.AddChild(Ui.L("None.", 12, Ui.Muted));

        // add a campaign
        _newMarket ??= countries.FirstOrDefault();
        if (!markets.Contains(_newMarket)) _newMarket = markets.FirstOrDefault();
        var mk = new OptionButton { CustomMinimumSize = new Vector2(220, 0) };
        foreach (var m in markets) mk.AddItem(m.StartsWith("C:") ? E.MarketName(m, yf) : m.StartsWith("R:") ? E.MarketName(m, yf) + " (region)" : "   " + E.MarketName(m, yf));
        mk.Selected = Math.Max(0, markets.IndexOf(_newMarket));
        mk.ItemSelected += v => { _newMarket = markets[(int)v]; Refresh(); };
        var chans = E.Channels(_newMarket, yf).ToList();
        if (!chans.Any(c => c.Id == _newCh)) _newCh = chans.FirstOrDefault()?.Id;
        var cb = new OptionButton { CustomMinimumSize = new Vector2(200, 0) };
        foreach (var c in chans) cb.AddItem(c.Name);
        cb.Selected = Math.Max(0, chans.FindIndex(c => c.Id == _newCh));
        cb.ItemSelected += v => { _newCh = chans[(int)v].Id; Refresh(); };
        var add = Ui.Btn("Add", () =>
        {
            if (_newMarket == null || _newCh == null) return;
            if (!me.Ads.Any(b => b.Market == _newMarket && b.Ch == _newCh)) me.Ads.Add(new AdBudget { Market = _newMarket, Ch = _newCh, Level = 0 });
            E.SetAdAmounts(me, Ui.Yf);
            Refresh();
        }, "Primary");
        col.AddChild(Ui.Row(8, mk, cb, add));

        // awareness by city
        col.AddChild(Ui.Gap(6));
        col.AddChild(Ui.Caps("Where people know you"));
        var g = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("h_separation", 16); g.AddThemeConstantOverride("v_separation", 5);
        foreach (var c in cities.Take(24))
        {
            double a = E.CityAware(St, me, c);
            g.AddChild(Ui.L(Ui.CityName(c), 13, Ui.Text).With(l => l.CustomMinimumSize = new Vector2(150, 0)));
            g.AddChild(Ui.L($"{Ui.Num(dep.Get(c))} flights a week", 12, Ui.Muted).With(l => l.CustomMinimumSize = new Vector2(130, 0)));
            g.AddChild(Ui.Meter(a, Ui.Series[0]).With(m => m.SizeFlagsHorizontal = SizeFlags.ExpandFill));
            g.AddChild(Ui.L(Ui.Pct(a), 13, Ui.Text, null, HorizontalAlignment.Right).With(l => l.CustomMinimumSize = new Vector2(44, 0)));
        }
        col.AddChild(g);

        col.AddChild(Ui.Gap(6));
        var sp = new OptionButton();
        var levels = new[] { "None", "Local sports and arts", "National events", "Major international events" };
        for (int v = 0; v < 4; v++) sp.AddItem(levels[v] + (v > 0 ? $" · {Ui.Money(E.SponsorCost(St, me, v))} a turn" : ""));
        sp.Selected = (int)me.Prog.Sponsor; sp.ItemSelected += v => { me.Prog.Sponsor = v; Refresh(); };
        col.AddChild(Ui.Row(12, Ui.L("Sponsorship", 14, Ui.Text, Ui.SemiBold), sp));
    }

    // ---------- service and loyalty ----------
    void Service(VBoxContainer col)
    {
        var me = Me; var yf = Ui.Yf; var L = me.Last;
        var ops = E.Ops(St, me, true); var w = G.Data.Company.Ops.ServiceWeight;
        // the traveller mix across your routes
        var mix = new double[4]; double tot = 0;
        foreach (var r in me.Routes)
        {
            var mk = E.MarketOf(r.A, r.B, St.Turn); var m = E.Mix(yf, mk.TourShare, mk.BizShare);
            double pax = L?.Routes.GetValueOrDefault(r.Id)?.Pax is double x && !double.IsNaN(x) ? x : mk.Q;
            for (int t = 0; t < 4; t++) mix[t] += pax * m[t]; tot += pax;
        }
        for (int t = 0; t < 4; t++) mix[t] = tot > 0 ? mix[t] / tot : 0.25;
        string Sg(double v) => (v >= 0 ? "+" : "−") + (Math.Abs(v) * 100).ToString("0.0") + "%";
        Color Cl(double v) => v > 0.0005 ? Ui.Good : v < -0.0005 ? Ui.Bad : Ui.Text2;

        // service on board and on the ground (from cabin crew morale, training and staffing)
        var sg = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sg.AddThemeConstantOverride("h_separation", 16); sg.AddThemeConstantOverride("v_separation", 4);
        foreach (var h in new[] { "", "Your passengers", "Service", "On time" }) sg.AddChild(Ui.L(h, 11, Ui.Muted));
        double avg = 0;
        for (int t = 0; t < 4; t++)
        {
            double sv = Math.Pow(ops.Service, w[t]) - 1, pun = t == 3 ? Math.Pow(ops.Punctuality / G.Data.Company.Ops.PunBase, G.Data.Company.Ops.BusinessPunctuality) - 1 : 0;
            avg += mix[t] * ((1 + sv) * (1 + pun) - 1);
            sg.AddChild(Ui.L(Engine.TYPES[t], 13, Ui.Text));
            sg.AddChild(Ui.L(Ui.Pct(mix[t]), 13, Ui.Text2, null, HorizontalAlignment.Right));
            sg.AddChild(Ui.L(Sg(sv), 13, Cl(sv), null, HorizontalAlignment.Right));
            sg.AddChild(Ui.L(t == 3 ? Sg(pun) : "–", 13, Cl(pun), null, HorizontalAlignment.Right));
        }
        var sBox = Ui.Col(8, Ui.Row(8, Ui.L("Service and punctuality", 14, Ui.Text, Ui.SemiBold), Ui.Spacer(), Ui.L(Sg(avg), 16, Cl(avg), Ui.SemiBold)),
            Ui.L($"Service {ServiceWord(ops.Service).ToLowerInvariant()} · cabin crew morale {Math.Round(me.Staff.Morale[Sim.Staff.CabinCrew])} · training {TrText(me.Staff.Training)} · {StaffText(me.Staffing).ToLowerInvariant()} staffing · on time {Ui.Pct(ops.Punctuality)}", 11, Ui.Muted),
            sg, Ui.Btn("Staff and operations", () => { Tab = 0; Refresh(); }, "Flat", 12).With(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin));
        col.AddChild(Ui.Boxed(sBox, Ui.Inset, Ui.Border, 10, 14));

        // frequent flyer program
        double rev = L?.Revenue ?? 0, cost = 0.015 * rev, pull = 0.12;
        double gain = tot * (mix[1] + mix[3]) * pull * 2;
        var fg = new GridContainer { Columns = 2 }; fg.AddThemeConstantOverride("h_separation", 16); fg.AddThemeConstantOverride("v_separation", 4);
        void KV(string a, string b, Color? c = null) { fg.AddChild(Ui.L(a, 13, Ui.Text2)); fg.AddChild(Ui.L(b, 13, c ?? Ui.Text)); }
        KV("Cost", $"1.5% of revenue · {(rev > 0 ? Ui.Money(cost) : "–")} a turn", Ui.Bad);
        KV("Brand loyal", $"+{Math.Round(pull * 100)}% · {Ui.Pct(mix[1])} of your passengers", Ui.Good);
        KV("Business", $"+{Math.Round(pull * 100)}% · {Ui.Pct(mix[3])} of your passengers", Ui.Good);
        KV("Up to", $"+{Ui.Num(gain)} passengers a turn", Ui.Good);
        Control act = yf >= 1981
            ? Ui.Btn(me.Prog.Ffp ? "Close it" : "Start", () => { me.Prog.Ffp = !me.Prog.Ffp; Act(null, me.Prog.Ffp ? "Frequent flyer program started." : "Program closed."); }, me.Prog.Ffp ? null : "Primary")
            : Ui.L("From 1981", 12, Ui.Muted);
        var fBox = Ui.Col(8, Ui.Row(8, Ui.L("Frequent flyer program", 14, Ui.Text, Ui.SemiBold), Ui.L(me.Prog.Ffp ? "RUNNING" : "", 10, Ui.Good, Ui.Bold), Ui.Spacer(), act), fg);
        col.AddChild(Ui.Boxed(fBox, Ui.Inset, Ui.Border, 10, 14));
    }

    // ---------- passengers ----------
    void Passengers(VBoxContainer col)
    {
        var me = Me; var L = me.Last; var yf = Ui.Yf;
        var h = me.History;
        double year = h.TakeLast(26).Sum(x => x.Pax), before = h.Count >= 52 ? h.Skip(h.Count - 52).Take(26).Sum(x => x.Pax) : double.NaN;
        double occ = L != null && L.Ask > 0 ? L.Rpk / L.Ask : 0;
        var reps = L?.Routes.Where(kv => me.Routes.Any(r => r.Id == kv.Key) && kv.Value.Suspended == null).ToList() ?? new();
        double local = reps.Sum(kv => kv.Value.PaxLocal), conn = reps.Sum(kv => kv.Value.PaxConn);
        col.AddChild(Ui.Cards(Ui.Card("Last turn", Ui.Num(L?.Pax ?? 0)), Ui.Card("Last 12 months", Ui.Num(year), double.IsNaN(before) || before <= 0 ? null : $"{(year >= before ? "+" : "−")}{Math.Abs(Math.Round((year / before - 1) * 100))}% on the year before"),
            Ui.Card("Occupancy", Ui.Pct(occ)), Ui.Card("Connecting", local + conn > 0 ? Ui.Pct(conn / (local + conn)) : "–", "through your hubs")));

        // passengers each turn, last two years
        var bars = h.TakeLast(52).Select(x => (Ui.Year(x.Turn) != Ui.Year(x.Turn - 1) ? Ui.Year(x.Turn).ToString() : "", $"{Ui.Date(x.Turn)}: {Ui.Num(x.Pax)}", x.Pax)).ToList();
        if (bars.Count > 1) { col.AddChild(Ui.Caps("Passengers a turn")); col.AddChild(new BarChart(bars, 110)); }

        var left = Ui.Col(6); var right = Ui.Col(6);
        left.SizeFlagsHorizontal = right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.AddChild(Ui.Row(28, left, right));
        void Bars(VBoxContainer into, string title, IList<(string name, double v, Color c)> rows)
        {
            into.AddChild(Ui.Caps(title));
            double tot = rows.Sum(r => r.v);
            var g = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill }; g.AddThemeConstantOverride("h_separation", 12); g.AddThemeConstantOverride("v_separation", 5);
            foreach (var (name, v, c) in rows)
            {
                g.AddChild(Ui.L(name, 12, Ui.Text).With(l => l.CustomMinimumSize = new Vector2(130, 0)));
                var m = Ui.Meter(tot > 0 ? v / tot : 0, c, 7); m.SizeFlagsVertical = SizeFlags.ShrinkCenter; g.AddChild(m);
                g.AddChild(Ui.L($"{Ui.Num(v)} · {(tot > 0 ? Ui.Pct(v / tot) : "–")}", 12, Ui.Text2, null, HorizontalAlignment.Right).With(l => l.CustomMinimumSize = new Vector2(110, 0)));
            }
            into.AddChild(g);
        }
        var typeCols = new[] { new Color("#4a90d9"), new Color("#e07a3f"), new Color("#2bb39a"), new Color("#e0a92e") };
        var types = new double[4]; var cabins = new double[3];
        foreach (var (_, rr) in reps) { if (rr.Types != null) for (int t = 0; t < 4; t++) types[t] += rr.Types[t]; if (rr.Cabins != null) for (int k = 0; k < 3; k++) cabins[k] += rr.Cabins[k]; }
        if (types.Sum() > 0) Bars(left, "Who flies with you", Enumerable.Range(0, 4).Select(t => (Engine.TYPES[t], types[t], typeCols[t])).ToList());
        if (cabins.Sum() > 0) Bars(left, "By cabin", new[] { ("First", cabins[0], new Color("#c9a24a")), ("Business", cabins[1], new Color("#8a6fc4")), ("Economy", cabins[2], new Color("#5d7a8c")) }.Where(x => x.Item2 > 0).ToList());
        Bars(left, "Local and connecting", new[] { ("Local", local, new Color("#5d7a8c")), ("Connecting", conn, Ui.Accent) });

        // domestic and international, by region
        double dom = 0, intl = 0; var byRegion = new Dictionary<string, double>();
        foreach (var (id, rr) in reps)
        {
            var r = me.Routes.First(x => x.Id == id);
            bool d = E.CountryAt(r.A, yf) == E.CountryAt(r.B, yf);
            if (d) dom += rr.Pax; else intl += rr.Pax;
            string reg = Ui.City(r.B).Region == Ui.City(r.A).Region ? Ui.City(r.A).Region : $"{Ui.City(r.A).Region} – {Ui.City(r.B).Region}";
            byRegion[reg] = byRegion.GetValueOrDefault(reg) + rr.Pax;
        }
        Bars(right, "Domestic and international", new[] { ("Domestic", dom, new Color("#5d7a8c")), ("International", intl, new Color("#4a90d9")) });
        if (byRegion.Count > 1) Bars(right, "By region", byRegion.OrderByDescending(kv => kv.Value).Take(8).Select(kv => (kv.Key, kv.Value, new Color("#5d7a8c"))).ToList());
        right.AddChild(Ui.Caps("Busiest routes"));
        var tb = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill }; tb.AddThemeConstantOverride("h_separation", 14); tb.AddThemeConstantOverride("v_separation", 4);
        foreach (var (id, rr) in reps.OrderByDescending(kv => kv.Value.Pax).Take(10))
        {
            var r = me.Routes.First(x => x.Id == id);
            tb.AddChild(Ui.L(Ui.RouteName(r), 12, Ui.Text).With(l => { l.SizeFlagsHorizontal = SizeFlags.ExpandFill; l.ClipText = true; }));
            tb.AddChild(Ui.L(Ui.Num(rr.Pax), 12, Ui.Text2, null, HorizontalAlignment.Right));
            tb.AddChild(Ui.L(Ui.Pct(rr.Lf), 12, Ui.Muted, null, HorizontalAlignment.Right));
        }
        if (reps.Count == 0) right.AddChild(Ui.L("None.", 12, Ui.Muted)); else right.AddChild(tb);
    }

    // ---------- name and colours ----------
    void Identity(VBoxContainer col)
    {
        var me = Me; var yf = Ui.Yf;
        var name = new LineEdit { Text = me.Name, MaxLength = 40, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddChild(Ui.Caps("Name"));
        col.AddChild(Ui.Row(8, name, Ui.Btn("Rename", () => { var n = name.Text.Trim(); if (n != "") me.Name = n; Act(null, "Renamed."); })));
        var code = new LineEdit { Text = Ui.FlightCode(me), MaxLength = 2, CustomMinimumSize = new Vector2(60, 0) };
        col.AddChild(Ui.Row(8, Ui.L("Flight code", 13, Ui.Text2), code, Ui.Btn("Set", () =>
        {
            var c = code.Text.Trim().ToUpperInvariant();
            if (c.Length != 2 || !c.All(char.IsLetterOrDigit)) { Act("The code needs two letters or digits.", null); return; }
            me.Code = c; Act(null, $"Your flights are now numbered {c} 101, {c} 102…");
        })));
        col.AddChild(Ui.L($"Home base {Ui.CityName(me.Home)} · {E.Nationality(me, yf)} · {me.Preset} starting money · founded {Ui.Date(me.Founded)}", 12, Ui.Muted));
        col.AddChild(Ui.Gap(6));
        col.AddChild(Ui.Caps("Colours"));
        me.Livery ??= new Livery();
        LogoPicker picker = null;
        Control Pick(string label, Func<string> get, Action<string> set)
        {
            var p = new ColorPickerButton { Color = Ui.ParseColour(get()), CustomMinimumSize = new Vector2(48, 28), EditAlpha = false };
            p.ColorChanged += c => { set("#" + c.ToHtml(false)); picker?.Rebuild(); };
            p.PopupClosed += () => H.Refresh();
            return Ui.Row(6, Ui.L(label, 12, Ui.Text2), p);
        }
        col.AddChild(Ui.Row(16, Pick("Primary", () => me.Livery.Tail, v => me.Livery.Tail = v), Pick("Body", () => me.Livery.Fuselage, v => me.Livery.Fuselage = v),
            Pick("Stripe", () => me.Livery.Stripe, v => me.Livery.Stripe = v), Pick("Engines", () => me.Livery.Engine, v => me.Livery.Engine = v)));
        col.AddChild(Ui.Gap(4));
        col.AddChild(Ui.Caps("Logo"));
        picker = new LogoPicker(() => me.Livery.Logo, () => Ui.AirlineColour(me), n => { me.Livery.Logo = n; H.Refresh(); }, 14, 40);
        col.AddChild(picker);

        var subs = E.ActiveAirlines(St).Where(a => a.Owner == me.Id).ToList();
        if (!E.Classic) { col.AddChild(Ui.Gap(6)); col.AddChild(Ui.Btn("Start a subsidiary airline", () => H.Open(new GroupScreen().With(gs => gs.StartNew()))).With(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin)); }
        if (subs.Count > 0)
        {
            col.AddChild(Ui.Gap(6));
            col.AddChild(Ui.Caps("Subsidiaries"));
            foreach (var s in subs) col.AddChild(Ui.Row(8, Ui.Btn(s.Name, () => H.Open(new AirlinesScreen { Selected = s.Id }), "Flat"), Ui.Spacer(), Ui.L($"{s.Fleet.Count} aircraft · {Ui.Money(s.Cash)} cash", 13, Ui.Text2)));
        }
    }
}
