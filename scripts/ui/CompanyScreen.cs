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
        root.AddChild(Ui.Pad(Tabs.Make(new[] { "Staff and operations", "Advertising", "Service and loyalty", "Name and colours" }, Tab, i => { Tab = i; Msg = null; Refresh(); }), 20, 0, 20, 0));
        root.AddChild(Ui.HLine());
        var (scroll, body) = Ui.Scroll(0);
        root.AddChild(scroll);
        var col = Ui.Col(10); col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(Ui.Pad(col, 20, 14, 20, 16));
        switch (Tab)
        {
            case 1: Ads(col); break;
            case 2: Service(col); break;
            case 3: Identity(col); break;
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
    string _newMarket, _newCh = "press"; double _newAmt = -1;

    void Ads(VBoxContainer col)
    {
        var me = Me; var yf = Ui.Yf;
        var bp = E.BrandParts(St, me);
        double spend = E.AdBudgetTotal(me);
        col.AddChild(Ui.Cards(Ui.Card("Brand", Math.Round(me.Brand).ToString(), Engine.BrandLabel(me.Brand)), Ui.Card("Heading towards", Math.Round(bp.Target).ToString()),
            Ui.Card("Advertising", Ui.Money(spend), "a turn"), Ui.Card("Known across your network", Ui.Pct(E.NetAware(St, me)))));

        // markets: your countries, then your cities by flights
        var dep = E.Departures(me);
        var cities = dep.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).ToList();
        if (!cities.Contains(me.Home)) cities.Insert(0, me.Home);
        var countries = cities.Select(c => "C:" + E.CountryAt(c, yf)).Distinct().ToList();
        var markets = countries.Concat(cities).Concat(me.Ads.Select(b => b.Market)).Distinct().ToList();

        col.AddChild(Ui.Gap(4));
        col.AddChild(Ui.Caps("Campaigns"));
        var t = new Table(new[] { new Table.Column("Market", 1.4f, false, false), new Table.Column("Channel", 1.3f, false, false), new Table.Column("A turn", 1f, false, false),
            new Table.Column("Known", 1.1f, false, false), new Table.Column("", 0.3f, true, false) }, padX: 0).NoScroll();
        foreach (var b in me.Ads.OrderBy(b => markets.IndexOf(b.Market)).ToList())
        {
            var ch = G.Data.Company.Channels.FirstOrDefault(c => c.Id == b.Ch);
            var bb = b;
            var spin = Budget(b.Amt, v => { bb.Amt = v; Refresh(); });
            double now = me.Aware.GetValueOrDefault(b.Market), target = E.AwareTarget(b.Market, yf, me.Ads.Where(x => x.Market == b.Market));
            bool off = ch != null && E.ChannelEff(ch, b.Market, yf) <= 0;
            t.AddRow(null, false, Ui.L(E.MarketName(b.Market, yf), 14, Ui.Text, Ui.SemiBold), Ui.L((ch?.Name ?? b.Ch) + (off ? " (not available)" : ""), 13, off ? Ui.Bad : Ui.Text2), spin,
                Ui.L($"{Ui.Pct(now)} → {Ui.Pct(target)}", 13, Ui.Text2), Ui.Btn("×", () => { me.Ads.Remove(bb); Refresh(); }, "Flat", 15));
        }
        if (me.Ads.Count == 0) t.AddNote("None.");
        col.AddChild(t);

        // add a campaign
        _newMarket ??= countries.FirstOrDefault();
        if (!markets.Contains(_newMarket)) _newMarket = markets.FirstOrDefault();
        var mk = new OptionButton { CustomMinimumSize = new Vector2(200, 0) };
        foreach (var m in markets) mk.AddItem((m.StartsWith("C:") ? "" : "   ") + E.MarketName(m, yf));
        mk.Selected = Math.Max(0, markets.IndexOf(_newMarket));
        mk.ItemSelected += v => { _newMarket = markets[(int)v]; Refresh(); };
        var chans = E.Channels(_newMarket, yf).ToList();
        if (!chans.Any(c => c.Id == _newCh)) _newCh = chans.FirstOrDefault()?.Id;
        var cb = new OptionButton { CustomMinimumSize = new Vector2(190, 0) };
        foreach (var c in chans) cb.AddItem(c.Name);
        cb.Selected = Math.Max(0, chans.FindIndex(c => c.Id == _newCh));
        cb.ItemSelected += v => { _newCh = chans[(int)v].Id; Refresh(); };
        var chNow = chans.FirstOrDefault(c => c.Id == _newCh);
        double half = chNow == null ? 0 : E.AudienceCost(_newMarket, yf) * Math.Log(2) / E.ChannelEff(chNow, _newMarket, yf);
        if (_newAmt < 0) _newAmt = Math.Round(half / 2);
        var amt = Budget(_newAmt, v => _newAmt = v);
        var add = Ui.Btn("Add", () =>
        {
            if (_newMarket == null || _newCh == null || _newAmt <= 0) return;
            var ex = me.Ads.FirstOrDefault(b => b.Market == _newMarket && b.Ch == _newCh);
            if (ex != null) ex.Amt += _newAmt; else me.Ads.Add(new AdBudget { Market = _newMarket, Ch = _newCh, Amt = _newAmt });
            Refresh();
        }, "Primary");
        col.AddChild(Ui.Row(8, mk, cb, amt, add, Ui.L(chNow != null ? $"50% known: {Ui.Money(half)} a turn" : "", 12, Ui.Muted)));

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

    /// <summary>Budget box in this year's dollars (stored in base dollars).</summary>
    static SpinBox Budget(double baseAmt, Action<double> set)
    {
        var yf = Ui.Yf;
        var sb = new SpinBox { MinValue = 0, MaxValue = 1e9, Step = 100, Value = Math.Round(E.Nominal(baseAmt, yf)), Prefix = "$", CustomMinimumSize = new Vector2(130, 0), SelectAllOnFocus = true };
        sb.ValueChanged += v => set(E.ToBase(v, Ui.Yf));
        return sb;
    }

    // ---------- service and loyalty ----------
    void Service(VBoxContainer col)
    {
        var me = Me; var yf = Ui.Yf;
        var cat = new OptionButton();
        foreach (var n in new[] { "Basic", "Standard", "Premium" }) cat.AddItem(n);
        cat.Selected = Math.Clamp((int)me.Prog.Catering - 1, 0, 2); cat.ItemSelected += v => { me.Prog.Catering = v + 1; Refresh(); };
        var cBox = Ui.Col(6, Ui.L("Catering quality", 14, Ui.Text, Ui.SemiBold), cat);
        Control ffp = yf >= 1981
            ? Ui.Btn(me.Prog.Ffp ? "Running · close it" : "Start one", () => { me.Prog.Ffp = !me.Prog.Ffp; Act(null, me.Prog.Ffp ? "Frequent flyer program started." : "Program closed."); }, me.Prog.Ffp ? null : "Primary")
            : Ui.L("Frequent flyer programs start in 1981.", 13, Ui.Muted);
        var fBox = Ui.Col(6, Ui.L("Frequent flyer program", 14, Ui.Text, Ui.SemiBold), ffp, Ui.L("About 1.5% of revenue", 12, Ui.Muted));
        var a = Ui.Boxed(cBox); var b = Ui.Boxed(fBox); a.SizeFlagsHorizontal = b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.AddChild(Ui.Row(12, a, b));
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
        if (subs.Count > 0)
        {
            col.AddChild(Ui.Gap(6));
            col.AddChild(Ui.Caps("Subsidiaries"));
            foreach (var s in subs) col.AddChild(Ui.Row(8, Ui.Btn(s.Name, () => H.Open(new AirlinesScreen { Selected = s.Id }), "Flat"), Ui.Spacer(), Ui.L($"{s.Fleet.Count} aircraft · {Ui.Money(s.Cash)} cash", 13, Ui.Text2)));
        }
    }
}
