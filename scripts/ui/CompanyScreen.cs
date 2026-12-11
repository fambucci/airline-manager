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
    static readonly string[] Effects =
    {
        "Unhappy pilots can strike and ground the airline.",
        "Unhappy cabin crew hurt service, and passengers notice.",
        "Unhappy mechanics let aircraft wear faster.",
        "Unhappy ground staff hurt reliability.",
        "Office staff run everything else.",
    };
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
        double union = E.UnionStrength(me, yf);
        double payroll = L == null ? 0 : L.Cost.Get("pilots") + L.Cost.Get("cabin") + L.Cost.Get("hq") + L.Cost.Get("stations");
        double rel = me.History.Count > 0 ? me.History.TakeLast(13).Average(x => x.Brand) : me.Brand;
        col.AddChild(Ui.Cards(Ui.Card("Staff", Ui.Num(hc.Values.Sum()), "people"), Ui.Card("Pay and offices", L != null ? Ui.Money(payroll) : "–", "last turn"),
            Ui.Card("Unions", union > 0.7 ? "Strong" : union > 0.45 ? "Moderate" : "Weak", "in your country now"), Ui.Card("Average morale", Math.Round(me.Staff.Morale.Average()).ToString(), MoraleWord(me.Staff.Morale.Average()))));
        col.AddChild(Ui.Gap(4));
        col.AddChild(Ui.Caps("Pay and morale"));
        var g = new GridContainer { Columns = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("h_separation", 16); g.AddThemeConstantOverride("v_separation", 10);
        foreach (var h in new[] { "Group", "People", "Pay against the market", "Morale", "Effect" }) g.AddChild(Ui.L(h.ToUpperInvariant(), 11, Ui.Muted, Ui.SemiBold));
        var costOf = new[] { L?.Cost.Get("pilots"), L?.Cost.Get("cabin"), L?.Cost.Get("maintenance"), L?.Cost.Get("stations"), L?.Cost.Get("hq") };
        bool strikeRisk = false;
        for (int k = 0; k < 5; k++)
        {
            int kk = k; double m = me.Staff.Morale[k];
            g.AddChild(Ui.Col(0, Ui.L(StaffNames[k], 14, Ui.Text, Ui.SemiBold), Ui.L(costOf[k] is double c && c > 0 ? Ui.Money(c) + " last turn" : "", 11, Ui.Muted)));
            g.AddChild(Ui.L(Ui.Num(hc.GetValueOrDefault(Sim.Staff.Keys[k])), 14));
            var pct = Ui.L(PayText(me.Staff.Pay[k]), 13, me.Staff.Pay[k] > 1.001 ? Ui.Good : me.Staff.Pay[k] < 0.999 ? Ui.Bad : Ui.Text2);
            pct.CustomMinimumSize = new Vector2(92, 0);
            var sl = Slider(0.7, 1.5, 0.05, me.Staff.Pay[k], v => pct.Text = PayText(v), v => { me.Staff.Pay[kk] = v; Refresh(); });
            g.AddChild(Ui.Row(8, sl, pct).With(r => { r.CustomMinimumSize = new Vector2(260, 0); }));
            var mc = m < 40 ? new Color("#d9694f") : m < 60 ? new Color("#d28e05") : new Color("#5fae6e");
            g.AddChild(Ui.Col(3, Ui.L($"{MoraleWord(m)} · {Math.Round(m)}", 12), Ui.Meter(m / 100, mc)).With(c => c.CustomMinimumSize = new Vector2(120, 0)));
            g.AddChild(Ui.P(Effects[k], 12, Ui.Text2));
            if (m < 40 && union > 0.45) strikeRisk = true;
        }
        col.AddChild(g);
        col.AddChild(Ui.P("Pay moves morale over a few months. Profitable airlines keep staff happier.", 12, Ui.Muted));
        if (strikeRisk)
            col.AddChild(Ui.Boxed(Ui.Row(10, Ui.Boxed(Ui.L("STRIKE RISK", 10, Colors.White, Ui.Bold), Ui.AlertTag, Ui.AlertTag, 5, 3),
                Ui.P("Some of your staff are angry and their union is strong enough to strike. A strike cancels many flights. Raise their pay or train them.", 13, Ui.Text)), Ui.AlertBg, Ui.AlertEdge, 10, 12));

        col.AddChild(Ui.Gap(6));
        // maintenance and training
        var mt = Ui.L(MtText(me.Maint), 12, Ui.Text2); mt.AutowrapMode = TextServer.AutowrapMode.WordSmart; mt.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var mBox = Ui.Col(6, Ui.L("Maintenance standard", 14, Ui.Text, Ui.SemiBold), Slider(0.5, 1.5, 0.05, me.Maint, v => mt.Text = MtText(v), v => { me.Maint = v; Refresh(); }), mt,
            Ui.P("Higher keeps aircraft in better condition: fewer breakdowns, and they last longer.", 12, Ui.Muted));
        var tr = Ui.L(TrText(me.Staff.Training), 12, Ui.Text2);
        var tBox = Ui.Col(6, Ui.L("Training", 14, Ui.Text, Ui.SemiBold), Slider(1, 2, 0.25, me.Staff.Training, v => tr.Text = TrText(v), v => { me.Staff.Training = v; Refresh(); }), tr,
            Ui.P("Extra training lifts morale and service, at a share of revenue.", 12, Ui.Muted));
        var a = Ui.Boxed(mBox); var b = Ui.Boxed(tBox);
        a.SizeFlagsHorizontal = b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.AddChild(Ui.Row(12, a, b));
    }
    static string PayText(double v) => v > 1.001 ? $"+{Math.Round((v - 1) * 100)}%" : v < 0.999 ? $"−{Math.Round((1 - v) * 100)}%" : "market rate";
    static string TrText(double v) => v <= 1.001 ? "Standard training" : $"Extra training: about {(v - 1):0.0#}% of revenue; morale +{Math.Round(8 * (v - 1))}";
    string MtText(double x)
    {
        var me = Me; var yf = Ui.Yf; var L = me.Last;
        double? cost = L != null && L.Cost.Get("maintenance") > 0 ? L.Cost.Get("maintenance") / me.Maint * x : null;
        double? dc = me.Fleet.Count > 0 ? me.Fleet.Average(p => Engine.CondDelta(me, p, yf, x, 0.75, p.Base != null && E.Amen(me, p.Base).Get("maintBase"))) : null;
        return $"{Math.Round(x * 100)}% of standard · {(cost != null ? $"about {Ui.Money(cost.Value)} a turn" : "–")} · aircraft condition {(dc == null ? "–" : (dc >= 0 ? "+" : "") + dc.Value.ToString("0.0"))} a turn";
    }

    // ---------- advertising ----------
    void Ads(VBoxContainer col)
    {
        var me = Me; var yf = Ui.Yf;
        var bp = E.BrandParts(St, me);
        col.AddChild(Ui.Cards(Ui.Card("Brand", Math.Round(me.Brand).ToString(), Engine.BrandLabel(me.Brand)), Ui.Card("Heading towards", Math.Round(bp.Target).ToString(), "if nothing changes"),
            Ui.Card("Advertising", Ui.Money(E.AdSpend(me, me.AdLevel, yf)), "a turn"), Ui.Card("Sponsorship", me.Prog.Sponsor > 0 ? Ui.Money(E.SponsorCost(St, me, me.Prog.Sponsor)) : "None", me.Prog.Sponsor > 0 ? "a turn" : null)));
        col.AddChild(Ui.Gap(4));
        col.AddChild(Ui.Caps("What makes your brand"));
        var parts = new List<(string, double)> { ("Reputation over time", bp.Parts.Get("age")), ("Advertising and sponsorship", bp.Parts.Get("ads")), ("Size of network", bp.Parts.Get("size")), ("Service", bp.Parts.Get("service")), ("Reliability", bp.Parts.Get("reliability")) };
        var g = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill }; g.AddThemeConstantOverride("h_separation", 14); g.AddThemeConstantOverride("v_separation", 6);
        double mx = Math.Max(1, parts.Max(p => Math.Abs(p.Item2)));
        foreach (var (n, v) in parts)
        {
            g.AddChild(Ui.L(n, 13, Ui.Text2).With(l => l.CustomMinimumSize = new Vector2(220, 0)));
            g.AddChild(Ui.Meter(Math.Max(0, v) / mx, Ui.Series[0]));
            g.AddChild(Ui.L((v >= 0 ? "+" : "") + v.ToString("0.0"), 13, Ui.Text, null, HorizontalAlignment.Right).With(l => l.CustomMinimumSize = new Vector2(50, 0)));
        }
        col.AddChild(g);
        col.AddChild(Ui.Gap(6));
        var adInfo = Ui.L(AdText(me.AdLevel), 13, Ui.Text2);
        var adBox = Ui.Col(6, Ui.L("Advertising", 14, Ui.Text, Ui.SemiBold), Slider(0, 10, 1, me.AdLevel, v => adInfo.Text = AdText(v), v => { me.AdLevel = v; Refresh(); }), adInfo,
            Ui.P("Newspapers, radio, posters and later television, wherever you fly. Advertising works best when your network is big enough for people to use it.", 12, Ui.Muted));
        var sp = new OptionButton();
        var levels = new[] { "None", "Local sports and arts", "National events", "Major international events" };
        for (int v = 0; v < 4; v++) sp.AddItem(levels[v] + (v > 0 ? $" · {Ui.Money(E.SponsorCost(St, me, v))} a turn" : ""));
        sp.Selected = (int)me.Prog.Sponsor; sp.ItemSelected += v => { me.Prog.Sponsor = v; Refresh(); };
        var spBox = Ui.Col(6, Ui.L("Sponsorship", 14, Ui.Text, Ui.SemiBold), sp, Ui.P("Sponsorship raises your brand with everyone who sees the event.", 12, Ui.Muted));
        var a = Ui.Boxed(adBox); var b = Ui.Boxed(spBox); a.SizeFlagsHorizontal = b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.AddChild(Ui.Row(12, a, b));
        col.AddChild(Ui.P("Coming later: separate budgets for newspapers, radio, posters, television and sponsorships, set country by country and city by city.", 12, Ui.Faint));
    }
    string AdText(double lv) => $"Level {lv}: {Ui.Money(E.AdSpend(Me, lv, Ui.Yf))} a turn · +{Engine.AdPoints(Me, lv):0.0} to where your brand is heading";

    // ---------- service and loyalty ----------
    void Service(VBoxContainer col)
    {
        var me = Me; var yf = Ui.Yf;
        var cat = new OptionButton();
        foreach (var n in new[] { "Basic", "Standard", "Premium" }) cat.AddItem(n);
        cat.Selected = Math.Clamp((int)me.Prog.Catering - 1, 0, 2); cat.ItemSelected += v => { me.Prog.Catering = v + 1; Refresh(); };
        var cBox = Ui.Col(6, Ui.L("Catering quality", 14, Ui.Text, Ui.SemiBold), cat, Ui.P("Better catering costs more for every passenger and wins those who care about quality. What's served on each route (meals, drinks, extras) is set in the route's timetable and fares.", 12, Ui.Muted));
        Control ffp = yf >= 1981
            ? Ui.Btn(me.Prog.Ffp ? "Running · close it" : "Start one", () => { me.Prog.Ffp = !me.Prog.Ffp; Act(null, me.Prog.Ffp ? "Frequent flyer program started." : "Program closed."); }, me.Prog.Ffp ? null : "Primary")
            : Ui.L("Frequent flyer programs start in 1981.", 13, Ui.Muted);
        var fBox = Ui.Col(6, Ui.L("Frequent flyer program", 14, Ui.Text, Ui.SemiBold), ffp, Ui.P("Costs about 1.5% of revenue and wins loyal and business travellers.", 12, Ui.Muted));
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
        }), Ui.L("Used in your flight numbers", 12, Ui.Muted)));
        col.AddChild(Ui.L($"Home base {Ui.CityName(me.Home)} · {E.Nationality(me, yf)} · {me.Preset} starting money · founded {Ui.Date(me.Founded)}", 12, Ui.Muted));
        col.AddChild(Ui.Gap(6));
        col.AddChild(Ui.Caps("Colours"));
        me.Livery ??= new Livery();
        var band = new LiveryBand(me.Livery) { CustomMinimumSize = new Vector2(420, 70) };
        Control Pick(string label, Func<string> get, Action<string> set)
        {
            var p = new ColorPickerButton { Color = Ui.ParseColour(get()), CustomMinimumSize = new Vector2(48, 30), EditAlpha = false };
            p.ColorChanged += c => { set("#" + c.ToHtml(false)); band.QueueRedraw(); };
            p.PopupClosed += () => H.Refresh();
            return Ui.Row(6, Ui.L(label, 13, Ui.Text2), p);
        }
        col.AddChild(Ui.Row(16, Pick("Tail", () => me.Livery.Tail, v => me.Livery.Tail = v), Pick("Body", () => me.Livery.Fuselage, v => me.Livery.Fuselage = v),
            Pick("Stripe", () => me.Livery.Stripe, v => me.Livery.Stripe = v), Pick("Engines", () => me.Livery.Engine, v => me.Livery.Engine = v)));
        col.AddChild(band);
        col.AddChild(Ui.P("Your routes are drawn on the globe in the tail colour. Proper 3D aircraft in your colours come later.", 12, Ui.Muted));

        var subs = E.ActiveAirlines(St).Where(a => a.Owner == me.Id).ToList();
        if (subs.Count > 0)
        {
            col.AddChild(Ui.Gap(6));
            col.AddChild(Ui.Caps("Subsidiaries"));
            foreach (var s in subs) col.AddChild(Ui.Row(8, Ui.Btn(s.Name, () => H.Open(new AirlinesScreen { Selected = s.Id }), "Flat"), Ui.Spacer(), Ui.L($"{s.Fleet.Count} aircraft · {Ui.Money(s.Cash)} cash", 13, Ui.Text2)));
        }
    }
}
