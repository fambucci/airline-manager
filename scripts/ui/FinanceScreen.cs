using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>Finance as company accounts: income statement, balance sheet, cash flow and loans, by turn, month, year or all time.</summary>
public partial class FinanceScreen : Screen
{
    public override string Key => "finance";
    public override float PanelWidth => 1120;
    public int Tab, Period = 2;
    static readonly string[] Periods = { "Turn", "Month", "Year", "All time" };

    /// <summary>Statement lines: engine cost keys grouped the way airline accounts usually show them.</summary>
    static readonly (string name, string[] keys)[] CostLines =
    {
        ("Fuel and oil", new[] { "fuel" }),
        ("Flight crew", new[] { "pilots" }),
        ("Cabin crew", new[] { "cabin" }),
        ("Maintenance and overhaul", new[] { "maintenance" }),
        ("Airport and navigation charges", new[] { "airport", "navigation" }),
        ("Passenger service and sales", new[] { "service", "sales", "insurance", "cargoHandling" }),
        ("Stations and hubs", new[] { "stations", "amenities" }),
        ("Advertising and programs", new[] { "advertising", "programs" }),
        ("General and administrative", new[] { "hq" }),
        ("Recruiting and training", new[] { "recruiting" }),
        ("Aircraft leases and insurance", new[] { "leases", "hullInsurance" }),
        ("Depreciation", new[] { "depreciation" }),
    };

    sealed class Sums
    {
        public string Label; public double Pax, Mail, Cargo, Rev, Profit; public int Turns;
        public Dictionary<string, double> Cost = new();
        public double C(string k) => Cost.GetValueOrDefault(k);
    }

    Sums Sum(IEnumerable<HistoryEntry> hs, string label)
    {
        var s = new Sums { Label = label };
        foreach (var h in hs)
        {
            double yf = E.YearFrac(h.Turn);
            double N(double v) => E.Nominal(v, yf);
            s.Turns++; s.Rev += N(h.Revenue); s.Pax += N(h.RevPax); s.Mail += N(h.RevMail); s.Cargo += N(h.RevCargo); s.Profit += N(h.Profit);
            if (h.Cost != null) foreach (var kv in h.Cost) s.Cost[kv.Key] = s.Cost.GetValueOrDefault(kv.Key) + N(kv.Value);
        }
        return s;
    }

    /// <summary>The current period and the one before it, as history entries.</summary>
    (Sums cur, Sums prev, string title) Columns()
    {
        var h = Me.History; int y = Ui.Year(St.Turn);
        int Yr(HistoryEntry x) => Ui.Year(x.Turn);
        int Mo(HistoryEntry x) => Ui.Month(x.Turn);
        switch (Period)
        {
            case 0:
                return (h.Count > 0 ? Sum(new[] { h[^1] }, "Last turn") : null, h.Count > 1 ? Sum(new[] { h[^2] }, "Turn before") : null,
                    h.Count > 0 ? $"for the two weeks to {Ui.Date(h[^1].Turn + 1)}" : "");
            case 1:
            {
                if (h.Count == 0) return (null, null, "");
                var last = h[^1]; int ly = Yr(last), lm = Mo(last);
                int py = lm == 1 ? ly - 1 : ly, pm = lm == 1 ? 12 : lm - 1;
                var names = System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat;
                return (Sum(h.Where(x => Yr(x) == ly && Mo(x) == lm), names.GetAbbreviatedMonthName(lm) + " " + ly), Sum(h.Where(x => Yr(x) == py && Mo(x) == pm), names.GetAbbreviatedMonthName(pm) + " " + py),
                    $"for {names.GetMonthName(lm)} {ly}" + (Ui.Month(St.Turn) == lm && Ui.Year(St.Turn) == ly ? " so far" : ""));
            }
            case 3:
            {
                int y0 = h.Count > 0 ? Yr(h[0]) : y;
                return (Sum(h, $"{y0}–{y}"), null, $"since the airline was founded, {y0} to {y}");
            }
            default:
            {
                var cur = h.Where(x => Yr(x) == y).ToList();
                return (cur.Count > 0 ? Sum(cur, $"{y}") : null, h.Any(x => Yr(x) == y - 1) ? Sum(h.Where(x => Yr(x) == y - 1), $"{y - 1}") : null,
                    $"for {y} so far");
            }
        }
    }

    protected override void Build(VBoxContainer root)
    {
        var head = Header(root, "Finance");
        var tabs = Tabs.Make(new[] { "Income statement", "Balance sheet", "Cash flow", "Loans" }, Tab, i => { Tab = i; Msg = null; Refresh(); });
        var seg = Tabs.Segmented(Periods, Period, i => { Period = i; Refresh(); });
        var row = Ui.Row(12, tabs, Ui.Spacer());
        if (Tab == 0 || Tab == 2) row.AddChild(seg);
        root.AddChild(Ui.Pad(row, 20, 0, 20, 0));
        root.AddChild(Ui.HLine());
        var me = Me;
        if (me.Cash < 0)
            root.AddChild(Ui.Pad(Ui.Boxed(Ui.P($"Overdrawn at {E.OverdraftRate(Ui.Yf) * 100:0.0}% interest. {(me.NegRun > 0 ? $"{me.NegRun} of {G.Data.BankruptTurns} loss-making turns overdrawn. " : "")}Bankrupt below {Ui.Money(E.BankruptFloor(St, me))}.", 13, Ui.Bad), Ui.AlertBg, Ui.AlertEdge, 8, 10), 20, 10, 20, 0));

        var cols = Ui.Row(0); cols.SizeFlagsVertical = SizeFlags.ExpandFill; root.AddChild(cols);
        var (ls, left) = Ui.Scroll(0);
        cols.AddChild(ls); ls.SizeFlagsStretchRatio = 1.6f;
        var body = Ui.Col(6); body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        left.AddChild(Ui.Pad(body, 20, 14, 20, 16));
        switch (Tab)
        {
            case 1: Balance(body); break;
            case 2: CashFlow(body); break;
            case 3: Loans(body); break;
            default: Income(body); break;
        }
        cols.AddChild(new ColorRect { Color = Ui.Border, CustomMinimumSize = new Vector2(1, 0) });
        var (rs, right) = Ui.Scroll(0); rs.SizeFlagsStretchRatio = 1f;
        cols.AddChild(rs);
        var side = Ui.Col(14); side.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        right.AddChild(Ui.Pad(side, 18, 14, 18, 16));
        Side(side);
    }

    // ---------- statement grid ----------
    GridContainer _g; int _ncol;
    void Grid(VBoxContainer body, params string[] heads)
    {
        _ncol = heads.Length + 1;
        _g = new GridContainer { Columns = _ncol, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _g.AddThemeConstantOverride("h_separation", 14); _g.AddThemeConstantOverride("v_separation", 4);
        _g.AddChild(Ui.L("").With(l => l.SizeFlagsHorizontal = SizeFlags.ExpandFill));
        for (int i = 0; i < heads.Length; i++) _g.AddChild(Ui.L(heads[i], 13, i == 0 ? Ui.Text : Ui.Muted, Ui.SemiBold, HorizontalAlignment.Right).With(l => l.CustomMinimumSize = new Vector2(i == heads.Length - 1 && heads.Length == 3 ? 60 : 104, 0)));
        AddRule(1);
        body.AddChild(_g);
    }
    void AddRule(int px, Color? c = null) { for (int i = 0; i < _ncol; i++) _g.AddChild(new ColorRect { Color = c ?? Ui.Line2, CustomMinimumSize = new Vector2(0, px) }); }
    void Section(string t) { _g.AddChild(Ui.Gap(6)); for (int i = 1; i < _ncol; i++) _g.AddChild(new Control()); _g.AddChild(Ui.Caps(t)); for (int i = 1; i < _ncol; i++) _g.AddChild(new Control()); }
    static string Fmt(double v, bool cost) { string s = Math.Abs(Math.Round(v)).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture); return (cost ? v > 0.5 : v < -0.5) ? "(" + s + ")" : s; }
    void Line(string name, double? a, double? b, bool cost = false, int weight = 0, bool indent = true, Color? col = null)
    {
        var f = weight == 2 ? Ui.Bold : weight == 1 ? Ui.SemiBold : null;
        _g.AddChild(Ui.L((indent && weight == 0 ? "    " : "") + name, 13, weight > 0 ? Ui.Text : Ui.Text2, f));
        _g.AddChild(Ui.L(a == null ? "–" : Fmt(a.Value, cost), 13, col ?? Ui.Text, f, HorizontalAlignment.Right));
        if (_ncol > 2) _g.AddChild(Ui.L(b == null ? "–" : Fmt(b.Value, cost), 13, Ui.Muted, f, HorizontalAlignment.Right));
        if (_ncol > 3)
        {
            string ch = a != null && b != null && Math.Abs(b.Value) > 0.5 ? $"{((a.Value - b.Value) / Math.Abs(b.Value) >= 0 ? "+" : "−")}{Math.Abs(Math.Round((a.Value - b.Value) / Math.Abs(b.Value) * 100))}%" : "";
            _g.AddChild(Ui.L(ch, 12, Ui.Muted, null, HorizontalAlignment.Right));
        }
    }

    void Title(VBoxContainer body, string what)
    {
        body.AddChild(Ui.L(Me.Name + (Me.Name.EndsWith("Ltd") ? "" : " Ltd"), 15, Ui.Text, Ui.SemiBold));
        body.AddChild(Ui.L(what + $" · {Ui.Year(St.Turn)} dollars", 12, Ui.Muted));
        body.AddChild(Ui.Gap(4));
    }

    // ---------- income statement ----------
    void Income(VBoxContainer body)
    {
        var (cur, prev, title) = Columns();
        Title(body, "Statement of income " + title);
        if (cur == null) { body.AddChild(Ui.P("No figures yet. Fly a turn first.", 13, Ui.Muted)); return; }
        bool two = prev != null;
        if (two) Grid(body, cur.Label, prev.Label, "Change"); else Grid(body, cur.Label);
        double? P(Func<Sums, double> f) => prev == null ? null : f(prev);
        Section("Operating revenue");
        Line("Passenger tickets", cur.Pax, P(s => s.Pax));
        if (cur.Mail + (prev?.Mail ?? 0) > 0.5) Line("Mail", cur.Mail, P(s => s.Mail));
        if (cur.Cargo + (prev?.Cargo ?? 0) > 0.5) Line("Freight", cur.Cargo, P(s => s.Cargo));
        double Other(Sums s) => s.Rev - s.Pax - s.Mail - s.Cargo;
        if (Math.Abs(Other(cur)) > 1) Line("Other", Other(cur), P(Other));
        AddRule(1);
        Line("Total operating revenue", cur.Rev, P(s => s.Rev), false, 1);
        Section("Operating expenses");
        double Ex(Sums s) => CostLines.Sum(l => l.keys.Sum(s.C));
        foreach (var (name, keys) in CostLines)
        {
            double a = keys.Sum(cur.C), b = prev != null ? keys.Sum(prev.C) : 0;
            if (a + b < 0.5) continue;
            Line(name, a, P(s => keys.Sum(s.C)), true);
        }
        AddRule(1);
        Line("Total operating expenses", Ex(cur), P(Ex), true, 1);
        double Op(Sums s) => s.Rev - Ex(s);
        Line("Operating profit", Op(cur), P(Op), false, 1, true, Op(cur) < 0 ? Ui.Bad : null);
        Line("Interest on loans and overdraft", cur.C("interest"), P(s => s.C("interest")), true);
        AddRule(1);
        Line("Net profit", cur.Profit, P(s => s.Profit), false, 2, true, cur.Profit < 0 ? Ui.Bad : Ui.Good);
        AddRule(3, new Color("#5d7a8c"));
        body.AddChild(Ui.Gap(6));
        string margin = cur.Rev > 0 ? $"Net margin {Ui.Pct(cur.Profit / cur.Rev)}. " : "";
        body.AddChild(Ui.L(margin + "Figures in brackets are costs.", 12, Ui.Faint));
        body.AddChild(Ui.L($"Fuel ${E.Nominal(E.FuelBase(Ui.Yf), Ui.Yf):0.00} a gallon.", 12, Ui.Faint));
    }

    // ---------- balance sheet ----------
    void Balance(VBoxContainer body)
    {
        var me = Me;
        Title(body, $"Balance sheet at {Ui.Date(St.Turn)}");
        double N(double v) => E.Nominal(v, Ui.Yf);
        double owned = E.OwnedValue(St, me), debt = E.Debt(St, me), deps = Engine.OrderValue(me), leaseDep = me.Fleet.Where(p => !p.Owned && p.Lease != null).Sum(p => p.Lease.Deposit);
        double assets = Math.Max(0, me.Cash) + owned + deps + leaseDep, liab = debt + Math.Max(0, -me.Cash);
        Grid(body, "Now");
        Section("Assets");
        Line("Cash", N(Math.Max(0, me.Cash)), null);
        Line($"Aircraft owned ({me.Fleet.Count(p => p.Owned)})", N(owned), null);
        Line("Paid towards aircraft on order", N(deps), null);
        Line("Lease deposits", N(leaseDep), null);
        AddRule(1);
        Line("Total assets", N(assets), null, false, 1);
        Section("Liabilities");
        Line("Bank loans", N(debt), null, true);
        if (me.Cash < 0) Line("Overdraft", N(-me.Cash), null, true);
        AddRule(1);
        Line("Total liabilities", N(liab), null, true, 1);
        AddRule(1);
        Line("Shareholders' equity", N(assets - liab), null, false, 2, true, assets - liab < 0 ? Ui.Bad : Ui.Good);
        AddRule(3, new Color("#5d7a8c"));
    }

    // ---------- cash flow ----------
    void CashFlow(VBoxContainer body)
    {
        var me = Me; var reps = me.Reps ?? new List<TurnReport>();
        int y = Ui.Year(St.Turn);
        IEnumerable<TurnReport> sel = Period switch
        {
            0 => reps.TakeLast(1),
            1 => reps.Where(r => Ui.Year(r.Turn) == Ui.Year(reps.LastOrDefault()?.Turn ?? 0) && Ui.Month(r.Turn) == Ui.Month(reps.LastOrDefault()?.Turn ?? 0)),
            3 => reps,
            _ => reps.Where(r => Ui.Year(r.Turn) == y),
        };
        var list = sel.ToList();
        Title(body, "Statement of cash flows " + (Period == 3 ? "for the last " + list.Count + " turns" : Columns().title));
        if (list.Count == 0) { body.AddChild(Ui.P("No figures yet.", 13, Ui.Muted)); return; }
        double N(TurnReport r, double v) => E.Nominal(v, E.YearFrac(r.Turn));
        double F(string k) => list.Sum(r => N(r, r.Flow?.Get(k) ?? 0));
        double profit = list.Sum(r => N(r, r.Profit)), dep = list.Sum(r => N(r, r.Depreciation));
        Grid(body, Columns().cur?.Label ?? "");
        Section("From flying");
        Line("Net profit", profit, null);
        Line("Add back depreciation", dep, null);
        if (Math.Abs(F("bailout")) > 0.5) Line("Government support", F("bailout"), null);
        AddRule(1);
        double op = profit + dep + F("bailout");
        Line("Cash from flying", op, null, false, 1);
        Section("Investment");
        double inv = 0;
        foreach (var k in new[] { "buyAircraft", "sellAircraft", "aircraftPayments", "delivered", "leaseDeposits", "leasePenalty", "offices", "hubs", "amenities", "acquisitions" })
        {
            double v = F(k); if (Math.Abs(v) < 0.5) continue; inv += v;
            Line(Engine.FLOW_NAMES.GetValueOrDefault(k, k), v, null);
        }
        AddRule(1);
        Line("Cash used in investment", inv, null, false, 1);
        Section("Financing");
        double fin = F("loansIn") + F("loansOut");
        Line("Loans drawn", F("loansIn"), null); Line("Loans repaid", F("loansOut"), null);
        AddRule(1);
        Line("Cash from financing", fin, null, false, 1);
        AddRule(1);
        Line("Net change in cash", op + inv + fin, null, false, 2, true, op + inv + fin < 0 ? Ui.Bad : Ui.Good);
        AddRule(3, new Color("#5d7a8c"));
        if (Period == 3) body.AddChild(Ui.L("Cash flow is kept for the last 60 turns.", 12, Ui.Faint));
    }

    // ---------- loans ----------
    void Loans(VBoxContainer body)
    {
        var me = Me; var yf = Ui.Yf;
        body.AddChild(Ui.Cards(Ui.Card("Cash", Ui.Money(me.Cash), null, me.Cash < 0 ? Ui.Bad : null), Ui.Card("Loans", Ui.Money(E.Debt(St, me))), Ui.Card("Net worth", Ui.Money(E.NetWorth(St, me)))));
        body.AddChild(Ui.Gap(8));
        body.AddChild(Ui.Caps("Banks"));
        var banks = E.Banks(St, me);
        var t = new Table(new[] { new Table.Column("Bank", 1.6f, false, false), new Table.Column("Rate", 0.5f, true, false), new Table.Column("Years", 0.5f, true, false), new Table.Column("Will lend", 0.8f, true, false), new Table.Column("", 1.5f, true, false) }, padX: 0).NoScroll();
        for (int i = 0; i < banks.Count; i++)
        {
            var b = banks[i];
            Control act;
            if (b.AvailNom > 1)
            {
                var amt = new SpinBox { MinValue = 0, MaxValue = Math.Floor(b.AvailNom), Step = 1000, Value = Math.Floor(b.AvailNom), Prefix = "$", CustomMinimumSize = new Vector2(130, 0) };
                string bn = b.Name;
                act = Ui.Row(6, amt, Ui.Btn("Borrow", () => Act(E.Borrow(St, me, bn, amt.Value), "Loan drawn."), "Soft"));
                act.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            }
            else act = Ui.L("–", 13, Ui.Muted, null, HorizontalAlignment.Right);
            t.AddRow(null, false, Ui.Col(1, Ui.L(b.Name, 14, Ui.Text, Ui.SemiBold), Ui.P(b.Need, 11, Ui.Muted)), Ui.L($"{b.Rate * 100:0.0}%"), Ui.L(b.Years.ToString()),
                Ui.L(Ui.Money(E.ToBase(b.AvailNom, yf))), act);
        }
        body.AddChild(t);
        body.AddChild(Ui.Gap(8));
        body.AddChild(Ui.Caps("Your loans"));
        if (me.Loans.Count == 0) { body.AddChild(Ui.L("None.", 13, Ui.Muted)); return; }
        var lt = new Table(new[] { new Table.Column("Bank", 1.4f, false, false), new Table.Column("Owed", 0.8f, true, false), new Table.Column("Rate", 0.5f, true, false), new Table.Column("Payment", 0.8f, true, false), new Table.Column("Turns left", 0.6f, true, false), new Table.Column("", 0.8f, true, false) }, padX: 0).NoScroll();
        foreach (var l in me.Loans)
        {
            int id = l.Id;
            lt.AddRow(null, false, Ui.L(l.Bank), Ui.L(Ui.Money(E.ToBase(l.Prin, yf))), Ui.L($"{l.Rate * 100:0.0}%"), Ui.L(Ui.Money(E.ToBase(l.Pay, yf))), Ui.L(l.Left.ToString()),
                Ui.Btn("Pay off", () => Act(E.Payoff(St, me, id), "Loan repaid."), null, 12).With(b => b.SizeFlagsHorizontal = SizeFlags.ShrinkEnd));
        }
        body.AddChild(lt);
    }

    // ---------- the side: profit chart and costs pie ----------
    void Side(VBoxContainer side)
    {
        var h = Me.History; int y = Ui.Year(St.Turn);
        var names = System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat;
        double N(HistoryEntry x, double v) => E.Nominal(v, E.YearFrac(x.Turn));
        var bars = new List<(string, string, double)>();
        string sub;
        switch (Period)
        {
            case 0:
                foreach (var x in h.TakeLast(26)) bars.Add((Ui.MonthYear(x.Turn)[..1], $"Turn to {Ui.Date(x.Turn + 1)}: {MoneyN(N(x, x.Profit))}", N(x, x.Profit)));
                sub = "each turn, last 12 months"; break;
            case 1:
            {
                var months = h.GroupBy(x => (Ui.Year(x.Turn), Ui.Month(x.Turn))).TakeLast(12);
                foreach (var g in months) bars.Add((names.GetAbbreviatedMonthName(g.Key.Item2)[..1], $"{names.GetAbbreviatedMonthName(g.Key.Item2)} {g.Key.Item1}: {MoneyN(g.Sum(x => N(x, x.Profit)))}", g.Sum(x => N(x, x.Profit))));
                sub = "each month"; break;
            }
            case 3:
            {
                foreach (var g in h.GroupBy(x => Ui.Year(x.Turn))) bars.Add(((g.Key % 100).ToString("00"), $"{g.Key}{(g.Key == y ? " so far" : "")}: {MoneyN(g.Sum(x => N(x, x.Profit)))}", g.Sum(x => N(x, x.Profit))));
                sub = "each year"; break;
            }
            default:
            {
                for (int m = 1; m <= 12; m++)
                {
                    var g = h.Where(x => Ui.Year(x.Turn) == y && Ui.Month(x.Turn) == m).ToList();
                    double v = g.Sum(x => N(x, x.Profit));
                    bars.Add((names.GetAbbreviatedMonthName(m)[..1], g.Count > 0 ? $"{names.GetAbbreviatedMonthName(m)} {y}: {MoneyN(v)}" : $"{names.GetAbbreviatedMonthName(m)} {y}: not yet", v));
                }
                sub = $"each month of {y}"; break;
            }
        }
        side.AddChild(Ui.Row(6, Ui.L("Profit", 14, Ui.Text, Ui.SemiBold), Ui.L(sub, 12, Ui.Muted)));
        if (bars.Count == 0) side.AddChild(Ui.L("Nothing yet.", 13, Ui.Muted)); else side.AddChild(new BarChart(bars, 130));
        side.AddChild(Ui.HLine());

        // costs for the chosen period
        var (cur, _, _) = Columns();
        side.AddChild(Ui.L("Costs", 14, Ui.Text, Ui.SemiBold));
        if (cur == null) { side.AddChild(Ui.L("Nothing yet.", 13, Ui.Muted)); return; }
        var parts = new List<(string, double)>
        {
            ("Fuel", cur.C("fuel")), ("Crew", cur.C("pilots") + cur.C("cabin")), ("Maintenance", cur.C("maintenance")),
            ("Airports", cur.C("airport") + cur.C("navigation")), ("Service and sales", cur.C("service") + cur.C("sales") + cur.C("insurance") + cur.C("cargoHandling")),
            ("Aircraft", cur.C("leases") + cur.C("hullInsurance") + cur.C("depreciation")),
        };
        double other = cur.Cost.Values.Sum() - parts.Sum(p => p.Item2) - cur.C("interest");
        parts = parts.OrderByDescending(p => p.Item2).ToList();
        parts.Add(("Offices, ads and other", other));
        if (cur.C("interest") > 0.5) parts.Add(("Interest", cur.C("interest")));
        side.AddChild(new Donut(parts, 110, MoneyN));
        side.AddChild(Ui.HLine());
        side.AddChild(Ui.L("Revenue", 14, Ui.Text, Ui.SemiBold));
        var rev = new List<(string, double)> { ("Passenger tickets", cur.Pax) };
        if (cur.Mail > 0.5) rev.Add(("Mail", cur.Mail));
        if (cur.Cargo > 0.5) rev.Add(("Freight", cur.Cargo));
        side.AddChild(new Donut(rev, 110, MoneyN));
    }

    static string MoneyN(double nominal)
    {
        double a = Math.Abs(nominal); string s = nominal < 0 ? "−$" : "$";
        return a >= 1e6 ? s + (a / 1e6).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "M" : a >= 1e4 ? s + Math.Round(a / 1e3).ToString(System.Globalization.CultureInfo.InvariantCulture) + "k" : s + Math.Round(a).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
