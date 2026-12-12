using System;
using System.Collections.Generic;
using System.Linq;

namespace AirlineManager.Sim;

public sealed partial class Engine
{
    // ---------- state ----------
    public sealed class NewGameOptions
    {
        public string Name = "New Airline", Home = "LHR", Preset = "normal";
        public Livery Livery;
        public int Turn;
        public bool Rivals = true;
    }
    public GameState NewGame(NewGameOptions opts)
    {
        var st = new GameState { V = 4, Turn = opts.Turn, Seed = JsMath.ToInt32(Rand.Next() * 1e9) };
        var me = NewAirline(st, a => { a.Name = opts.Name; a.Livery = opts.Livery; a.Home = opts.Home; a.Player = true; a.Preset = opts.Preset; a.Cash = D.StartingFunds[opts.Preset]; a.Kind = "player"; });
        Airport(st, opts.Home);
        RefreshUsed(st);
        if (RivalsEnabled && opts.Rivals) Rivals.Start(st);
        AddNews(st, $"{opts.Name} is founded at {CI[opts.Home].Name}.", "good");
        return st;
    }

    // ---------- staff and company ----------
    public Dictionary<string, double> Headcount(GameState st, Airline al)
    {
        var dep = Departures(al); double flying = al.Fleet.Count;
        double pilots = 0, cabin = 0, mech = 0;
        foreach (var p in al.Fleet) { var a = ACI[p.Type]; pilots += a.Cockpit * 5; cabin += Math.Ceiling(a.SeatsMax / 45) * 5; mech += 6 + a.SeatsMax / 25; }
        double ground = 0; foreach (var kv in dep) ground = ground + 6 + 0.5 * kv.Value; ground += al.Offices.Count * 4;
        double office = 25 + 3 * flying + 4 * al.Offices.Count;
        return new Dictionary<string, double> { ["pilots"] = Round(pilots), ["cabin"] = Round(cabin), ["mechanics"] = Round(mech), ["ground"] = Round(ground), ["office"] = Round(office) };
    }
    static readonly Dictionary<string, double> UnionBase = new() { ["United States"] = 0.6, ["United Kingdom"] = 0.8, ["France"] = 0.9, ["Italy"] = 0.9, ["Germany"] = 0.7, ["Spain"] = 0.7, ["Australia"] = 0.7, ["Canada"] = 0.6, ["Japan"] = 0.4 };
    public double UnionStrength(Airline al, double yf)
    {
        var nat = Nationality(al, yf); if (D.SovietBloc.ContainsKey(nat) && yf < 1991) return 0.1;
        return UnionBase.TryGetValue(nat, out var b) ? b : 0.5;
    }
    public double MoraleTarget(Airline al, int k, bool profitable) => Clamp(55 + 70 * (al.Staff.Pay[k] - 1) + 8 * (al.Staff.Training - 1) + (profitable ? 5 : -8) + (Classic ? 0 : D.Company.StaffMorale * (al.Staffing - 1)), 0, 100);
    static double PayOf(Airline al, int k) => al.Staff.Pay[k];
    static double MoraleOf(Airline al, int k) => al.Staff.Morale[k];

    // ---------- banks and loans ----------
    public double PrimeRate(double yf) => D.Prime.At(yf) / 100;
    static double Annuity(double P, double rate, double n) { double i = rate / 26; return i <= 0 ? P / n : P * i / (1 - Pow(1 + i, -n)); }
    public double Debt(GameState st, Airline al) { double s = 0, yf = YearFrac(st.Turn); foreach (var l in al.Loans) s += ToBase(l.Prin, yf); return s; }
    public double OwnedValue(GameState st, Airline al)
    {
        double yf = YearFrac(st.Turn), s = 0;
        foreach (var p in al.Fleet) if (p.Owned) s += AircraftValue(p.Type, yf - p.Built, yf, p.Cond);
        return s;
    }
    public static double OrderValue(Airline al) { double s = 0; foreach (var o in al.Orders) s += o.Paid; return s; }
    public double NetWorth(GameState st, Airline al) => al.Cash + OwnedValue(st, al) + OrderValue(al) - Debt(st, al);
    static double SumLast(List<HistoryEntry> h, int n, Func<HistoryEntry, double> f) { double s = 0; for (int i = Math.Max(0, h.Count - n); i < h.Count; i++) s += f(h[i]); return s; }

    public sealed class Bank { public string Name, Need; public double Spread, Years, Cap, Rate, CapNom, OwedNom, AvailNom; }
    public List<Bank> Banks(GameState st, Airline al)
    {
        double yf = YearFrac(st.Turn), owned = OwnedValue(st, al), debt = Debt(st, al);
        double profit = SumLast(al.History, 26, h => h.Profit), rev = SumLast(al.History, 26, h => h.Revenue);
        double U = Math.Max(3e6, al.Cash + owned - debt); bool rated = al.History.Count >= 13;
        var list = new List<Bank>
        {
            new() { Name = "Atlas Commercial Bank", Spread = 0.015, Years = 5, Cap = rated && profit > 0 ? 0.4 * U + 0.8 * profit : 0, Need = "Six months of trading and a profit over the last year" },
            new() { Name = "Meridian Aircraft Finance", Spread = 0.01, Years = 12, Cap = 0.7 * owned, Need = "Secured on aircraft you own, up to 70% of value" },
            new() { Name = "Harbour & Co. Merchant Bank", Spread = 0.04, Years = 3, Cap = 0.5 * U + 0.1 * rev, Need = "Lends to anyone, at a price" },
            new() { Name = "Crown Trust Bank", Spread = 0.022, Years = 8, Cap = al.Brand >= 35 ? 0.6 * U + 0.15 * rev : 0, Need = "A well-known brand (35+)" },
        };
        // new rules: lenders look at all the airline owes, not just their own share: total debt stays within what the airline is worth and earns
        double room = double.MaxValue;
        if (!Classic) room = Math.Max(0, 1.2 * Math.Max(0, al.Cash + owned - debt) + 2 * Math.Max(0, profit) + 2e6 - debt);
        foreach (var b in list)
        {
            if (al.Cash < 0) b.Cap *= 0.5;
            b.Rate = PrimeRate(yf) + b.Spread;
            b.CapNom = Math.Max(0, Nominal(b.Cap, yf));
            double owed = 0; foreach (var l in al.Loans) if (l.Bank == b.Name) owed += l.Prin;
            b.OwedNom = owed;
            b.AvailNom = Math.Max(0, Math.Min(b.CapNom - b.OwedNom, room == double.MaxValue ? double.MaxValue : Nominal(room, yf)));
        }
        return list;
    }
    public string Borrow(GameState st, Airline al, string bankName, double nominalAmt)
    {
        double yf = YearFrac(st.Turn); var b = Banks(st, al).FirstOrDefault(x => x.Name == bankName); if (b == null) return "No such bank";
        nominalAmt = Math.Floor(nominalAmt);
        if (!(nominalAmt > 0)) return "Enter an amount";
        if (nominalAmt > b.AvailNom + 1) return $"{bankName} will lend at most {Math.Floor(b.AvailNom):N0} more";
        double n = b.Years * 26;
        al.Loans.Add(new Loan { Id = Nid(st), Bank = b.Name, Prin = nominalAmt, Rate = b.Rate, Left = n, Pay = Annuity(nominalAmt, b.Rate, n), Start = st.Turn });
        double bas = ToBase(nominalAmt, yf); al.Cash += bas; Ledger(al, "loansIn", bas);
        return null;
    }
    public string Payoff(GameState st, Airline al, int loanId)
    {
        var l = al.Loans.FirstOrDefault(x => x.Id == loanId); if (l == null) return "Not found";
        double cost = ToBase(l.Prin, YearFrac(st.Turn)); if (al.Cash < cost) return "Not enough cash to repay it";
        al.Cash -= cost; Ledger(al, "loansOut", -cost); al.Loans = al.Loans.Where(x => x != l).ToList(); return null;
    }
    public double OverdraftRate(double yf) => PrimeRate(yf) + 0.07;
    public double BankruptFloor(GameState st, Airline al) => -(0.35 * OwnedValue(st, al) + 0.1 * SumLast(al.History, 26, h => h.Revenue) + 1.5e6);

    // ---------- brand, advertising, maintenance ----------
    public double AdSpend(Airline al, double level, double yf)
    {
        if (level == 0) return 0;
        double rev = SumLast(al.History, 6, h => h.Revenue) / Math.Max(1, Math.Min(6, al.History.Count));
        double floor = 15000 * Clamp(al.Fleet.Count / 10.0, 0.2, 1) * (yf != 0 ? Clamp(WageFactor(al, yf) / 0.6, 0.3, 1.5) : 1);
        return Math.Max(floor, 0.008 * rev) * Pow(level, 1.6);
    }
    static double Presence(Airline al) { double f = 0; foreach (var r in al.Routes) f += RouteFreq(r); return Clamp(JsMath.Log10(1 + f) / 3.3, 0.08, 1); }
    public static double AdPoints(Airline al, double level) => 16 * (1 - Exp(-0.22 * level)) * (0.35 + 0.65 * Presence(al));
    static readonly double[] SponsorBase = { 0, 80000, 250000, 700000 };
    public double SponsorCost(GameState st, Airline al, double lv) => lv != 0 ? SponsorBase[(int)lv] * WageFactor(al, YearFrac(st.Turn)) : 0;
    public sealed class BrandInfo { public OrderedMap<string, double> Parts; public double Target, PerTurn; }
    public BrandInfo BrandParts(GameState st, Airline al, double? adLevel = null, double? maint = null)
    {
        double ad = adLevel ?? al.AdLevel, mt = maint ?? al.Maint;
        double yf = YearFrac(st.Turn);
        double flightsW = 0; foreach (var r in al.Routes) flightsW += RouteFreq(r);
        double fleetComfort, cond;
        if (al.Fleet.Count > 0)
        {
            double sc = 0, sd = 0;
            foreach (var p in al.Fleet) sc += Comfort(p.Type, yf, p.Cond);
            foreach (var p in al.Fleet) sd += p.Cond;
            fleetComfort = sc / al.Fleet.Count; cond = sd / al.Fleet.Count;
        }
        else { fleetComfort = 0.75; cond = 85; }
        // new rules: an airline's age counts from its founding (Iberia, 1927, is no newcomer in 1946)
        double years = !Classic && al.Since > 0 ? Math.Max(al.History.Count / 26.0, yf - al.Since) : al.History.Count / 26.0, cab = MoraleOf(al, Staff.CabinCrew), grd = MoraleOf(al, Staff.Ground);
        var parts = new OrderedMap<string, double>();
        parts["age"] = 10 * (1 - Exp(-years / 8));
        double adPts = MarketAds(al) ? Co.BrandPoints * NetAware(st, al) : AdPoints(al, ad);
        // new rules: rivals are known the same way, by being seen where they fly and by their advertising at its level
        if (!Classic && !MarketAds(al)) adPts = Math.Max(adPts, Co.BrandPoints * (1 - (1 - NetAware(st, al)) * (1 - 0.6 * (1 - Exp(-0.3 * ad)))));
        parts["ads"] = adPts + 3 * al.Prog.Sponsor;
        parts["size"] = 30 * Math.Min(1, JsMath.Log10(1 + flightsW) / 3.6);
        parts["service"] = 22 * Clamp((fleetComfort - 0.55) / 0.5, 0, 1) * Clamp(0.8 + 0.2 * mt, 0.85, 1.1) * (0.85 + 0.15 * (al.Prog.Catering != 0 ? al.Prog.Catering : 1) / 2) * (0.85 + 0.3 * cab / 100);
        parts["reliability"] = 12 * Clamp((cond - 40) / 55, 0, 1) * (0.85 + 0.3 * grd / 100) - al.StrikePenalty;
        double sum = 0; foreach (var v in parts.Values) sum += v;
        double target = Math.Max(0, sum);
        double rate = target > al.Brand ? D.BrandUp : D.BrandDown;
        return new BrandInfo { Parts = parts, Target = target, PerTurn = (target - al.Brand) * rate };
    }
    public static double CondDelta(Airline al, Plane p, double yf, double maint, double usage, bool maintBase) =>
        -(0.5 + 0.04 * (yf - p.Built)) * (0.4 + 0.6 * usage) + 1.3 * (maint - 0.6) + (maintBase ? 0.4 : 0) + (MoraleOf(al, Staff.Mechanics) - 60) / 150;
    public static string BrandLabel(double b) => b < 12 ? "Unknown" : b < 25 ? "Local name" : b < 40 ? "Known" : b < 55 ? "Respected" : b < 70 ? "Household name" : "Iconic";
    public static double MaintAgeFactor(double age) => 1 + 0.025 * age + 0.0022 * age * age;

    // ---------- costs ----------
    double HomeGdp(Airline al, double yf) { var c = CI[al.Home]; return c.G45 * Pow(c.G30 / c.G45, Clamp((yf - 1945) / 85, 0, 1)); }
    public double WageFactor(Airline al, double yf) => WageEra(yf) * Clamp(Pow(HomeGdp(al, yf) / UsGdp(yf), 0.6), 0.25, 1.1);
    static readonly string[] CostKeys = { "fuel", "pilots", "cabin", "maintenance", "airport", "navigation", "service", "sales", "insurance" };
    static readonly double[] CateringF = { 0, 0.7, 1, 1.5 };
    double[] TripCost(GameState st, Airline al, string type, Route r, double yf, double pax, double revenue, double age, double wf, string bas)
    {
        var a = ACI[type];
        double fuel = 0, pilots = 0, cabin = 0, maintenance = 0, airport = 0, navigation = 0, service = 0;
        double mb = Truthy(bas) && Amen(al, bas).Get("maintBase") ? 0.85 : 1;
        double rate = 21 * Pow(a.SeatsMax, 0.7) * D.GenerationMaintenance[a.Gen] * MaintAgeFactor(Math.Min(age, 40)) * al.Maint * mb * (0.6 + 0.4 * PayOf(al, Staff.Mechanics));
        double cat = CateringF[(int)(al.Prog.Catering != 0 ? al.Prog.Catering : 1)] * (Amen(al, r.A).Get("catering") ? 0.8 : 1);
        foreach (var (x, y, d) in Legs(r))
        {
            double bh = d / a.Speed + 0.42;
            fuel += bh * a.Burn / 3.03 * FuelBase(yf);
            pilots += bh * a.Cockpit * 200 * wf * PayOf(al, Staff.Pilots) * Staffing(al);
            cabin += bh * Math.Ceiling(a.SeatsMax / 45) * 60 * wf * PayOf(al, Staff.CabinCrew) * Staffing(al);
            maintenance += (bh + 0.6) * rate;
            airport += (4.5 * a.SeatsMax * D.LevelFee[(int)Airport(st, y).Level] + 1.8 * a.SeatsMax) * (Amen(al, y).Get("ground") ? 0.9 : 1) * (0.8 + 0.2 * PayOf(al, Staff.Ground));
            navigation += 0.65 * d * Math.Sqrt(a.SeatsMax / 150);
            if (r.Svc != null)
            {
                double h = Clamp(bh / 2, 0.5, 2.5);
                service += pax * (2.5 + (D.ServiceMeal[r.Svc.Meal].Cost * h + D.ServiceDrink[r.Svc.Drink].Cost * h + D.ServiceExtra[r.Svc.Extra].Cost) * (Amen(al, r.A).Get("catering") ? 0.8 : 1));
            }
            else service += pax * (2.5 + 1.6 * bh) * cat;
        }
        airport += pax * (6 + (yf >= 2002 ? 5 : 0)) * D.LevelFee[(int)Airport(st, r.A).Level];
        double sales = revenue * D.DistributionEra.At(yf);
        double insurance = pax * 1.2;
        return new[] { fuel, pilots, cabin, maintenance, airport, navigation, service, sales, insurance };
    }
    public double MailRate(double yf) => D.MailRateEra.At(yf);
    public double CargoRate(double yf) => D.CargoRateEra.At(yf);

    // ---------- passenger choice between airlines, flight by flight ----------
    static double BrandF(double b) => 0.4 + 1.2 * b / 100;
    public double IncumbentFreq(double Q, double yf) => Math.Max(1, Q / (D.SeatsEra.At(yf) * 0.7));
    public static double Maturity(Route r, int turn) => r.Opened == null ? 0.3 : Clamp(0.3 + 0.7 * (1 - Exp(-(turn - r.Opened.Value) / 15.0)), 0.3, 1);
    // how much each passenger type likes a departure time (local) and arrival time
    public static double TimeAppeal(int t, double depLocal, double arrLocal, double blkMin)
    {
        double h = depLocal / 60, ha = arrLocal / 60; bool lng = blkMin > 360;
        double dep;
        if (t == 3) dep = h < 5 ? 0.08 : h < 6 ? 0.35 : h < 9.5 ? 1.35 : h < 16 ? 0.75 : h < 20 ? 1.2 : h < 22.5 ? 0.45 : 0.08;
        else if (t == 0) dep = h < 5 ? 0.3 : h < 7 ? 0.75 : h < 21 ? 1 : h < 23 ? 0.8 : 0.4;
        else dep = h < 5 ? 0.12 : h < 7 ? 0.55 : h < 20 ? 1 : h < 23 ? 0.65 : 0.2;
        if (lng && (h >= 18 || h < 1)) dep = Math.Max(dep, 1);
        double arr = !lng && (ha < 5.5 || ha >= 23.5) ? 0.55 : 1;
        return dep * arr;
    }
    public static string PairKey(string a, string b) => string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
    public OrderedMap<string, List<Offer>> PairIndex(GameState st)
    {
        if (st.PairIdx != null) return st.PairIdx;
        var idx = new OrderedMap<string, List<Offer>>();
        foreach (var al in st.Airlines)
        {
            if (al.Status != "active") continue;
            foreach (var r in al.Routes)
            {
                if (r.Flights.Count == 0 || Truthy(r.Suspended)) continue;
                var k = PairKey(r.A, r.B);
                var l = idx.Get(k); if (l == null) { l = new List<Offer>(); idx[k] = l; }
                l.Add(new Offer { Al = al, R = r });
            }
        }
        return st.PairIdx = idx;
    }

    sealed class Fl { public int Day; public double[] Ap = new double[4]; public Cfg Cap; public double CarF, CarJ, CarY; public double Comfort, Seat, Hold; }
    sealed class Off { public Airline Al; public Route R; public List<Fl>[] Dirs; public double[] A; public double SeatsW; public string Prem; public bool Out; }
    public sealed class PairResult
    {
        public double Pax, ClsF, ClsJ, ClsY, Dem, Seats, Rev, Share, Mail, Cargo, Market, Rivals, Lf, MailPay;
        /// <summary>Demand won, by traveller type (for the player's passenger breakdown).</summary>
        public double[] DemT = new double[4];
        public DayStats[][] Dirs = new DayStats[2][];
    }
    string NatOf(GameState st, Airline al, double yf)
    {
        if (al.NatTurn != st.Turn) { al.NatTurn = st.Turn; al.NatCache = Nationality(al, yf); }
        return al.NatCache;
    }
    static double Car(Fl f, string k) => k == "F" ? f.CarF : k == "J" ? f.CarJ : f.CarY;
    static void AddCar(Fl f, string k, double v) { if (k == "F") f.CarF += v; else if (k == "J") f.CarJ += v; else f.CarY += v; }
    static readonly double[] SvcW = { 0.4, 0.8, 1.6, 1.2 }, CatW = { 1, 0.93, 1, 1.08 }, HomeW = { 1.25, 1.7, 1.35, 1.6 };

    /// <summary>Evaluate one city pair for every airline flying it; returns per-route weekly results. E.evalPair</summary>
    public (Dictionary<Route, PairResult> res, Market mk) EvalPair(GameState st, string key, int turn, List<Offer> offers)
    {
        int bar = key.IndexOf('|'); string x = key[..bar], y = key[(bar + 1)..];
        double yf = YearFrac(turn); var mk = MarketOf(x, y, turn); double d0 = Dist(x, y);
        var def = DefaultFares(d0, yf); var mixv = Mix(yf, mk.TourShare, mk.BizShare); var cal = Calendar(x, y, turn);
        double comp = D.CompetitionEra.At(yf), Finc = IncumbentFreq(mk.Q, yf) / 7;
        string homeX = Sovereign(x, yf), homeY = Sovereign(y, yf);
        var res = new Dictionary<Route, PairResult>();
        var O = new List<Off>(offers.Count);
        foreach (var of in offers)
        {
            Airline al = of.Al; Route r = of.R;
            var trips = Trips(al, r); bool outb = r.A == x;
            double leg = Classic ? 0 : MaxLeg(r);
            var dirs = new List<Fl>[2];
            for (int dir = 0; dir < 2; dir++)
            {
                var fl = new List<Fl>();
                foreach (var t in trips)
                {
                    bool fwd = (dir == 0) == outb; // dir 0 is x->y
                    int day = fwd ? t.Day : t.RetDay; double dl = fwd ? t.TLocal : t.RetLocal, aL = fwd ? t.ArrLocal : t.ArrALocal;
                    var p = PlaneById(al, t.Plane);
                    var f = new Fl { Day = day, Cap = t.Cfg };
                    for (int k = 0; k < 4; k++) f.Ap[k] = TimeAppeal(k, dl, aL, t.Blk);
                    f.Comfort = Comfort(t.Type, yf, p != null ? p.Cond : 85) * (0.85 + 0.3 * MoraleOf(al, Staff.CabinCrew) / 100) * CabComfort(p, t.Blk, yf);
                    f.Seat = SeatF(p, t.Blk, yf);
                    if (!Classic) f.Hold = HoldTonnes(t.Type, leg);
                    fl.Add(f);
                }
                dirs[dir] = fl;
            }
            int nf = dirs[0].Count != 0 ? dirs[0].Count : 1;
            double cfs = 0; foreach (var f in dirs[0]) cfs += f.Comfort;
            double cf = cfs / nf; if (cf == 0 || double.IsNaN(cf)) cf = 1;
            double stops = r.Stops.Count, dflown = RouteDist(r), tF = 1 / (1 + 0.35 * stops) * Math.Min(1, d0 * 1.08 / dflown);
            double seatsW = 0; foreach (var f in dirs[0]) seatsW = seatsW + f.Cap.F + f.Cap.J + f.Cap.Y;
            string prem = dirs[0].Any(f => f.Cap.J > 0) ? "J" : dirs[0].Any(f => f.Cap.F > 0) ? "F" : null;
            bool lounge = Amen(al, x).Get("lounge") || Amen(al, y).Get("lounge");
            double sf; if (dirs[0].Count > 0) { double s = 0; foreach (var f in dirs[0]) s += f.Seat; sf = s / dirs[0].Count; } else sf = 1;
            double blk0 = trips.Count > 0 ? trips[0].Blk : 120, sv = SvcValue(r.Svc, blk0, yf);
            var A = new double[4];
            double brand = RouteBrand(st, al, x, y);
            for (int t = 0; t < 4; t++)
            {
                string cls = t == 3 && prem != null ? prem : "Y";
                double ratio = def[cls] > 0 && r.Fares[cls] > 0 ? def[cls] / r.Fares[cls] : 1;
                double a = Pow(ratio, D.Elasticity[t]) * Pow(BrandF(brand), D.BrandWeight[t]) * Pow(tF, D.TimeWeight[t]) * Pow(cf, D.ComfortWeight[t]) * Maturity(r, turn);
                if (!Classic) a *= OpsChoice(st, al, t);
                if (al.Prog.Ffp && (t == 1 || t == 3)) a *= 1.12;
                if (r.Svc != null) a *= 1 + sv * SvcW[t]; else if (t == 2) a *= CatW[(int)(al.Prog.Catering != 0 ? al.Prog.Catering : 1)];
                if (t == 3 && prem != null) a *= sf;
                if (lounge && t == 3) a *= 1.1;
                if (al.Hubs.Get(x) == "hub" || al.Hubs.Get(y) == "hub") a *= 1.05;
                if (homeX == NatOf(st, al, yf) || homeY == NatOf(st, al, yf)) a *= HomeW[t]; // travellers favour their own country's airline
                A[t] = a;
            }
            O.Add(new Off { Al = al, R = r, Dirs = dirs, A = A, SeatsW = seatsW, Prem = prem, Out = outb });
        }
        double simSeats = 0; foreach (var o in O) simSeats += o.SeatsW;
        double fade = Clamp(1 - simSeats / (mk.Q * 1.3 + 1), 0.22, 1);
        foreach (var o in O) res[o.R] = new PairResult();
        var W = new double[O.Count];
        for (int dir = 0; dir < 2; dir++)
        {
            for (int d = 0; d < 7; d++)
            {
                for (int t = 0; t < 4; t++)
                {
                    double bf = D.BusinessFraction[t];
                    double Dm = mk.Q * mixv[t] * DayProfile(t)[d] / 7 * (bf * cal.biz + (1 - bf) * cal.leis);
                    if (Dm <= 0) continue;
                    double fa = D.FreqAlpha[t];
                    for (int i = 0; i < O.Count; i++)
                    {
                        double S = 0; foreach (var f in O[i].Dirs[dir]) S += f.Day == d ? f.Ap[t] : 0;
                        W[i] = S > 0 ? O[i].A[t] * Pow(S, fa) : 0;
                    }
                    double Rr = comp * fade * Pow(Finc, fa);
                    double tot = 0; for (int i = 0; i < O.Count; i++) tot += W[i];
                    tot += Rr;
                    for (int i = 0; i < O.Count; i++)
                    {
                        if (W[i] == 0) continue;
                        var o = O[i];
                        double want = Dm * W[i] / tot; var R0 = res[o.R];
                        R0.Dem += want; R0.DemT[t] += want;
                        var flsDir = o.Dirs[dir];
                        // split between cabins: keys in JS insertion order
                        string k1 = null, k2 = null; double s1 = 0, s2 = 0;
                        if (t == 3 && o.Prem != null)
                        {
                            bool hasF = flsDir.Any(f => f.Cap.F > 0), hasJ = flsDir.Any(f => f.Cap.J > 0);
                            if (hasF && hasJ) { k1 = "F"; s1 = 0.2; k2 = "J"; s2 = 0.8; } else { k1 = o.Prem; s1 = 1; }
                        }
                        else if (t == 2 && o.Prem == "J") { k1 = "Y"; s1 = 0.95; k2 = "J"; s2 = 0.05; }
                        else { k1 = "Y"; s1 = 1; }
                        var fls = flsDir.Where(f => f.Day == d).ToList();
                        double apTot = 0; foreach (var f in fls) apTot += f.Ap[t];
                        for (int kk = 0; kk < 2; kk++)
                        {
                            string k = kk == 0 ? k1 : k2; if (k == null) continue;
                            double wk = want * (kk == 0 ? s1 : s2), got = 0;
                            // first choice by time appeal; half of those who miss out take another of this airline's flights that day
                            foreach (var f in fls) { double take = Math.Min(wk * f.Ap[t] / apTot, f.Cap[k] - Car(f, k)); if (take > 0) { AddCar(f, k, take); got += take; } }
                            double spill = (wk - got) * 0.5;
                            foreach (var f in fls) { if (spill <= 0) break; double take = Math.Min(spill, f.Cap[k] - Car(f, k)); if (take > 0) { AddCar(f, k, take); spill -= take; } }
                        }
                    }
                }
            }
        }
        // tally
        foreach (var o in O)
        {
            var R0 = res[o.R]; double seats = 0;
            for (int dir = 0; dir < 2; dir++)
            {
                var byDay = new DayStats[7]; for (int i = 0; i < 7; i++) byDay[i] = new DayStats();
                foreach (var f in o.Dirs[dir])
                {
                    double s = f.Cap.F + f.Cap.J + f.Cap.Y, p = f.CarF + f.CarJ + f.CarY; seats += s;
                    R0.ClsF += f.CarF; R0.ClsJ += f.CarJ; R0.ClsY += f.CarY;
                    byDay[f.Day].Seats += s; byDay[f.Day].Pax += p; byDay[f.Day].N++;
                }
                R0.Dirs[dir] = byDay;
            }
            R0.Seats = seats; R0.Pax = R0.ClsF + R0.ClsJ + R0.ClsY;
            R0.Rev = R0.ClsF * o.R.Fares.F + R0.ClsJ * o.R.Fares.J + R0.ClsY * o.R.Fares.Y;
            R0.Share = R0.Dem / Math.Max(1e-9, mk.Q * 2);
            string ptype = "Douglas DC-3/C-47";
            if (o.R.Flights.Count > 0) { var pp = PlaneById(o.Al, o.R.Flights[0].Plane); if (pp != null && Truthy(pp.Type)) ptype = pp.Type; }
            if (Classic || D.MailContract == null)
            {
                R0.Mail = Math.Min(mk.Mail * 2 * R0.Share * 1.5, o.Dirs[0].Count * 2 * ACI[ptype].HoldKg / 1000 * 0.6);
                R0.Cargo = Math.Min(mk.Cargo * 2 * R0.Share, Math.Max(0, o.Dirs[0].Count * 2 * 2 - R0.Mail));
            }
            else MailAndFreight(st, o, R0, mk, yf);
            R0.Market = mk.Q; R0.Rivals = O.Count - 1; R0.Lf = seats != 0 ? R0.Pax / seats : 0;
        }
        return (res, mk);
    }
    /// <summary>Hold space for mail and freight on one flight (tonnes), less on legs near the aircraft's range, where fuel takes the payload.</summary>
    double HoldTonnes(string type, double leg)
    {
        if (!ACI.TryGetValue(type, out var a)) return 0;
        double x = a.Range > 0 ? leg / a.Range : 0, f = 1;
        if (x > D.PayloadFrom) f = 1 - (1 - D.PayloadMin) * Math.Min(1, (x - D.PayloadFrom) / Math.Max(0.05, 1 - D.PayloadFrom));
        return a.HoldKg / 1000 * f;
    }

    /// <summary>
    /// Mail and freight on a passenger route (new rules): the airline's share of the market's mail and freight, carried in the
    /// hold (and, in early years, mail in empty cabin space); mail goes first. Governments pay their own airlines for mail on top
    /// of the rate, mostly on routes touching home (and colonies), fading out by the 1990s.
    /// </summary>
    void MailAndFreight(GameState st, Off o, PairResult R0, Market mk, double yf)
    {
        double hold = 0, cabin = 0, perSeat = D.CabinMail?.At(yf) ?? 0;
        for (int dir = 0; dir < 2; dir++) foreach (var f in o.Dirs[dir])
            {
                hold += f.Hold;
                cabin += Math.Max(0, f.Cap.F + f.Cap.J + f.Cap.Y - f.CarF - f.CarJ - f.CarY) * perSeat;
            }
        double mailW = mk.Mail * 2 * R0.Share * 1.5 * (D.MailDemandNew?.At(yf) ?? 1);
        double cargoW = mk.Cargo * 2 * R0.Share * (D.CargoDemandNew?.At(yf) ?? 1);
        R0.Mail = Math.Min(mailW, hold * 0.8 + cabin);
        double mailHold = Math.Max(0, R0.Mail - cabin);
        R0.Cargo = Math.Min(cargoW, Math.Max(0, hold - mailHold));
        double pay = D.MailContract?.At(yf) ?? 0;
        if (pay > 0 && R0.Mail > 0)
        {
            string nat = NatOf(st, o.Al, yf);
            bool home = Sovereign(o.R.A, yf) == nat || Sovereign(o.R.B, yf) == nat;
            R0.MailPay = R0.Mail * MailRate(yf) * Dist(o.R.A, o.R.B) * pay * (home ? 1 : D.MailAbroad);
        }
    }

    OrderedMap<string, double> RouteCosts(GameState st, Airline al, Route r, double paxW, double revW, double yf, double wf)
    {
        var rc = new OrderedMap<string, double>(); var trips = Trips(al, r);
        double seatsAll = 0; foreach (var t in trips) seatsAll += CfgSeats(t.Cfg);
        seatsAll *= 2; if (seatsAll == 0) seatsAll = 1;
        foreach (var t in trips)
        {
            var p = PlaneById(al, t.Plane); double sh = CfgSeats(t.Cfg) / seatsAll;
            var c = TripCost(st, al, t.Type, r, yf, paxW * sh, revW * sh, p != null ? yf - p.Built : 5, wf, p?.Base);
            for (int i = 0; i < CostKeys.Length; i++) { string k = CostKeys[i]; rc[k] = rc.Get(k) + c[i] * 2 * (k == "sales" ? 1 : D.CostFactor); }
        }
        return rc;
    }

    public sealed class Estimate
    {
        public double MarketQ, D, D0, Local, Conn, Pax, Seats, Lf, Rev, Cost, Profit, Dem, Mail, Cargo, Mat, Share;
        public Fares Def; public bool Empty; public Market Mk; public List<Offer> Rivals; public DayStats[][] Days;
        /// <summary>Route costs by kind for the estimate (base dollars a week).</summary>
        public Dictionary<string, double> Costs;
    }
    /// <summary>Estimate for a route being edited (it replaces the airline's current version). E.estimate</summary>
    public Estimate EstimateRoute(GameState st, Airline al, Route r)
    {
        int turn = st.Turn; double yf = YearFrac(turn), d0 = Dist(r.A, r.B);
        var mk = MarketOf(r.A, r.B, turn);
        var key = PairKey(r.A, r.B);
        var existing = PairIndex(st).Get(key) ?? new List<Offer>();
        if (r.Flights.Count == 0) return new Estimate { MarketQ = mk.Q, D = RouteDist(r), D0 = d0, Def = DefaultFares(d0, yf), Empty = true, Mk = mk, Rivals = existing.Where(o => o.Al != al).ToList() };
        var rr = r.JsonCopy(); rr.Opened = r.Opened ?? turn; rr.Id = r.Id != 0 ? r.Id : -1;
        var offers = existing.Where(o => !(o.Al == al && o.R.Id == r.Id)).Concat(new[] { new Offer { Al = al, R = rr } }).ToList();
        var (res, _) = EvalPair(st, key, turn, offers);
        var R0 = res[rr]; var rc = RouteCosts(st, al, rr, R0.Pax, R0.Rev, yf, WageFactor(al, yf));
        double revW = R0.Rev + (R0.Mail * MailRate(yf) + R0.Cargo * CargoRate(yf)) * d0 + R0.MailPay;
        double cost = 0; foreach (var v in rc.Values) cost += v; cost += (R0.Mail + R0.Cargo) * 170;
        bool outb = r.A == key[..key.IndexOf('|')];
        // passengers connecting through your hubs: assume about the same as last turn, if there's room
        RouteReport L = null; if (r.Id != 0 && al.Last != null) al.Last.Routes.TryGetValue(r.Id, out L);
        double cw0 = L != null && L.PaxConn > 0 ? L.PaxConn / 2 : 0;
        double conn = Math.Min(cw0, Math.Max(0, R0.Seats - R0.Pax)), connRev = cw0 != 0 ? L.ConnRev / 2 * conn / cw0 : 0;
        return new Estimate
        {
            MarketQ = mk.Q, D = RouteDist(r), D0 = d0, Def = DefaultFares(d0, yf), Mk = mk, Local = R0.Pax, Conn = conn, Pax = R0.Pax + conn, Seats = R0.Seats,
            Lf = R0.Seats != 0 ? (R0.Pax + conn) / R0.Seats : 0, Rev = revW + connRev, Cost = cost, Profit = revW + connRev - cost, Dem = R0.Dem, Mail = R0.Mail, Cargo = R0.Cargo,
            Days = outb ? R0.Dirs : new[] { R0.Dirs[1], R0.Dirs[0] }, Mat = Maturity(rr, turn), Rivals = offers.Where(o => o.Al != al).ToList(), Share = R0.Share,
            Costs = rc.ToDictionary(kv => kv.Key, kv => kv.Value),
        };
    }

    // ---------- acquisitions ----------
    // state-owned flag carriers are only sold when they are actually bankrupt, or once privatisation starts (late 1980s)
    public bool Distressed(GameState st, Airline al) => al.Status == "active" && !al.Player && (al.BankruptUntil is > 0 ||
        ((al.Kind != "flag" || YearFrac(st.Turn) >= 1987) && (al.Cash < 0 || al.NegRun > 2 || (al.History.Count >= 13 && SumLast(al.History, 13, h => h.Profit) < 0))));
    public double Price(GameState st, Airline al)
    {
        double assets = Math.Max(0, al.Cash) + OwnedValue(st, al) + OrderValue(al), debt = Debt(st, al) + Math.Max(0, -al.Cash);
        double freq = 0; foreach (var r in al.Routes) freq += RouteFreq(r);
        double network = freq * 20000 * WageFactor(al, YearFrac(st.Turn)) + al.Brand * 40000;
        return Math.Max(0.05 * assets + 250000, (assets - debt + network) * (al.Status == "bankrupt" ? 0.5 : Distressed(st, al) ? 0.75 : 1.2));
    }
    // buyer takes over target: mode "merge" folds it in; "sub" keeps it running under its own name
    public string BuyAirline(GameState st, Airline buyer, Airline target, string mode = "merge")
    {
        if (!Distressed(st, target) && target.Status != "bankrupt") return $"{target.Name} isn't for sale";
        double price = Price(st, target); if (buyer.Cash < price) return "Not enough cash";
        buyer.Cash -= price; Ledger(buyer, "acquisitions", -price);
        if (mode == "sub")
        {
            target.Owner = buyer.Id; target.Status = "active"; target.NegRun = 0; (buyer.Stakes ??= new())[target.Id] = 1;
            if (target.Cash < 0) { buyer.Cash += target.Cash; Ledger(buyer, "acquisitions", target.Cash); target.Cash = 0; }
            AddNews(st, $"{buyer.Name} bought {target.Name}; it keeps flying under its own name.", "info", buyer.Id); st.PairIdx = null; return null;
        }
        Merge(st, buyer, target);
        AddNews(st, $"{buyer.Name} bought {target.Name} and merged it into its own airline.", "info", buyer.Id);
        return null;
    }
    public void Merge(GameState st, Airline buyer, Airline target)
    {
        double yf = YearFrac(st.Turn);
        buyer.Cash += target.Cash; Ledger(buyer, "acquisitions", target.Cash);
        buyer.Loans.AddRange(target.Loans);
        double integration = 0.04 * OwnedValue(st, target) + 300000 * WageFactor(buyer, yf); buyer.Cash -= integration; Ledger(buyer, "acquisitions", -integration);
        foreach (var p in target.Fleet) { p.Name = Registration(st, buyer, p.Id); buyer.ShipNo++; buyer.Fleet.Add(p); }
        buyer.Orders.AddRange(target.Orders);
        foreach (var r in target.Routes)
        {
            if (buyer.Routes.Any(x => PairKey(x.A, x.B) == PairKey(r.A, r.B))) continue;
            r.Id = Nid(st); buyer.Routes.Add(r);
        }
        foreach (var c in target.Offices) if (!buyer.Offices.Contains(c)) buyer.Offices.Add(c);
        foreach (var kv in target.Hubs) if (!Truthy(buyer.Hubs.Get(kv.Key))) buyer.Hubs[kv.Key] = kv.Value == "hub" ? "focus" : kv.Value;
        buyer.Brand = Math.Max(buyer.Brand, buyer.Brand * 0.8 + target.Brand * 0.2);
        buyer.Stakes?.Remove(target.Id);
        target.Status = "merged"; target.Fleet = new(); target.Routes = new(); target.Loans = new(); target.Orders = new(); target.MergedInto = buyer.Id; target.Ended = st.Turn;
        st.PairIdx = null;
    }
    public string SellSub(GameState st, Airline owner, Airline sub)
    {
        if (sub.Owner != owner.Id) return "Not yours";
        double v = Math.Max(0, NetWorth(st, sub)) * 0.9 + sub.Brand * 30000; owner.Cash += v; Ledger(owner, "acquisitions", v); sub.Owner = null; owner.Stakes?.Remove(sub.Id);
        AddNews(st, $"{owner.Name} sold {sub.Name}.", "info", owner.Id); return null;
    }
    public void Liquidate(GameState st, Airline al)
    {
        double yf = YearFrac(st.Turn);
        foreach (var p in al.Fleet)
            if (p.Owned) (st.Liquidated ??= new()).Add(new UsedListing { Id = Nid(st), Type = p.Type, Age = Round(yf - p.Built), Cond = Round(p.Cond), Cfg = p.Cfg, Price = AircraftValue(p.Type, yf - p.Built, yf, p.Cond) * 0.75, Seller = $"{al.Name} (liquidators)" });
        al.Status = "gone"; al.Fleet = new(); al.Routes = new(); al.Orders = new(); al.Ended = st.Turn; st.PairIdx = null;
    }

    // ---------- turn processing ----------
    public static readonly Dictionary<string, string> COST_GROUPS = new()
    {
        ["fuel"] = "Fuel", ["pilots"] = "Pilots", ["cabin"] = "Cabin crew", ["maintenance"] = "Maintenance", ["airport"] = "Airports and air traffic control",
        ["navigation"] = "Airports and air traffic control", ["service"] = "Passenger service and sales", ["sales"] = "Passenger service and sales",
        ["insurance"] = "Passenger service and sales", ["cargoHandling"] = "Passenger service and sales", ["hullInsurance"] = "Aircraft ownership",
        ["leases"] = "Aircraft ownership", ["depreciation"] = "Aircraft ownership", ["stations"] = "Stations, hubs and amenities",
        ["amenities"] = "Stations, hubs and amenities", ["hq"] = "Head office and staff", ["programs"] = "Marketing and programs",
        ["advertising"] = "Marketing and programs", ["recruiting"] = "Head office and staff", ["interest"] = "Interest",
    };
    public static readonly Dictionary<string, string> FLOW_NAMES = new()
    {
        ["buyAircraft"] = "Used aircraft bought", ["sellAircraft"] = "Aircraft sold", ["aircraftPayments"] = "Payments on new aircraft", ["leaseDeposits"] = "Lease deposits",
        ["leasePenalty"] = "Lease returns", ["offices"] = "New offices", ["runways"] = "Runway extensions", ["hubs"] = "New hubs", ["amenities"] = "Hub amenities built", ["loansIn"] = "Loans drawn",
        ["loansOut"] = "Loan repayments", ["subsidiaries"] = "Money to and from subsidiaries", ["dividends"] = "Dividends received", ["dividendsOut"] = "Dividends paid", ["acquisitions"] = "Airlines bought and sold", ["bailout"] = "Government support", ["delivered"] = "Paid on delivery",
    };
    sealed class ConnAcc { public double Pax, Rev; }

    void ProcessAirline(GameState st, Airline al, TurnReport rep, Dictionary<Route, PairResult> results, Dictionary<Route, ConnAcc> conn, double yf, double wf)
    {
        int turn = st.Turn; const double K = 2;
        void AddCost(string k, double v) => rep.Cost[k] = rep.Cost.Get(k) + v;
        var pt = PlaneTrips(al);
        foreach (var r in al.Routes)
        {
            if (Truthy(r.Suspended)) { rep.Routes[r.Id] = RouteReport.ForSuspended(r.Suspended); continue; }
            if (!results.TryGetValue(r, out var R0)) continue;
            var c0 = conn.TryGetValue(r, out var cc) ? cc : new ConnAcc();
            double room = Math.Max(0, R0.Seats - R0.Pax), cfac = c0.Pax > room ? room / c0.Pax : 1;
            double cPax = c0.Pax * cfac, cRev = c0.Rev * cfac;
            double d0 = Dist(r.A, r.B), revPax = R0.Rev + cRev, revMail = R0.Mail * MailRate(yf) * d0 + R0.MailPay, revCargo = R0.Cargo * CargoRate(yf) * d0;
            double pax = R0.Pax + cPax, rev = revPax + revMail + revCargo;
            var rc = RouteCosts(st, al, r, pax, rev, yf, wf); rc["cargoHandling"] = (R0.Mail + R0.Cargo) * 170;
            double cost = 0; foreach (var v in rc.Values) cost += v;
            foreach (var kv in rc) AddCost(kv.Key, kv.Value * K);
            rep.RevPax += revPax * K; rep.RevMail += revMail * K; rep.RevCargo += revCargo * K;
            rep.RevF += R0.ClsF * r.Fares.F * K; rep.RevJ += R0.ClsJ * r.Fares.J * K; rep.RevY += R0.ClsY * r.Fares.Y * K;
            rep.RevConn += cRev * K;
            double rd = RouteDist(r);
            rep.Pax += pax * K; rep.Rpk += pax * rd * K; rep.Ask += R0.Seats * rd * K;
            rep.Routes[r.Id] = new RouteReport
            {
                D = rd, PaxLocal = R0.Pax * K, PaxConn = cPax * K, ConnRev = cRev * K, Pax = pax * K, Seats = R0.Seats * K, Lf = R0.Seats != 0 ? pax / R0.Seats : 0,
                Demand = R0.Dem * K, Mail = R0.Mail * K, Cargo = R0.Cargo * K, MailPay = R0.MailPay * K, Rev = rev * K, Cost = cost * K, Profit = (rev - cost) * K, Market = R0.Market * 2 * K,
                Share = R0.Share, Rivals = R0.Rivals, Flights = RouteFreq(r) * K, Maturity = Maturity(r, turn), Days = R0.Dirs,
            };
            if (al.Player)
            {
                var rr = rep.Routes[r.Id]; rr.RevTickets = revPax * K; rr.Costs = new(); foreach (var kv in rc) rr.Costs[kv.Key] = kv.Value * K;
                rr.Types = new double[4]; for (int t = 0; t < 4; t++) rr.Types[t] = R0.Dem > 0 ? R0.Pax * K * R0.DemT[t] / R0.Dem : 0;
                rr.Cabins = new[] { R0.ClsF * K, R0.ClsJ * K, R0.ClsY * K };
            }
        }
        double depreciation = 0;
        foreach (var p in al.Fleet)
        {
            double age = yf - p.Built, value = AircraftValue(p.Type, age, yf, p.Cond);
            AddCost("hullInsurance", value * 0.01 * D.HullInsuranceEra.At(yf) / 26);
            if (!p.Owned) AddCost("leases", p.Lease.PerTurn);
            double hrs = 0; if (pt.TryGetValue(p.Id, out var tl)) foreach (var t in tl) hrs = hrs + 2 * t.Blk / 60;
            double usage = Math.Min(1, hrs / 100);
            if (hrs == 0) p.Base = al.Routes.Any(r => r.Flights.Any(f => f.Plane == p.Id)) ? p.Base : null;
            p.Cond = Clamp(p.Cond + CondDelta(al, p, yf, al.Maint, usage, Truthy(p.Base) && Amen(al, p.Base).Get("maintBase")), 15, 100);
            AddCost("maintenance", 0.006 * NewPrice(p.Type) / 26 * MaintAgeFactor(Math.Min(age, 40)) * al.Maint * (usage != 0 ? 1 : 1.3) * (0.6 + 0.4 * PayOf(al, Staff.Mechanics)));
            if (p.Owned) depreciation += Math.Max(0, value - AircraftValue(p.Type, age + 1.0 / 26, yf + 1.0 / 26, p.Cond));
        }
        AddCost("depreciation", depreciation);
        var dep = Departures(al);
        double stations = 0;
        foreach (var id in al.Offices) stations += (16000 + 450 * dep.Get(id)) * wf * (Foreign(st, al, id) ? 1.5 : 1) * (0.8 + 0.2 * PayOf(al, Staff.Ground));
        foreach (var kv in al.Hubs) stations += (kv.Value == "hub" ? 25000 + 260 * dep.Get(kv.Key) : 8000 + 130 * dep.Get(kv.Key)) * wf;
        AddCost("stations", stations * (0.5 + 0.5 * Staffing(al)));
        double amen = 0;
        foreach (var ckv in al.Amenities)
            foreach (var k in ckv.Value.KeyList())
            {
                bool on = ckv.Value.Get(k), hub = Truthy(al.Hubs.Get(ckv.Key));
                if (on && hub) amen += AmenCost(st, al, k, ckv.Key).run; else if (on && !hub) ckv.Value[k] = false;
            }
        AddCost("amenities", amen);
        double revenue = rep.RevPax + rep.RevMail + rep.RevCargo;
        AddCost("hq", ((45000 + 3500 * Pow(al.Fleet.Count, 1.2) + 6000 * Pow(al.Offices.Count, 1.15)) * wf + D.OverheadEra.At(yf) * revenue) * PayOf(al, Staff.Office) * (0.95 + 0.05 * (al.Staff.Training != 0 ? al.Staff.Training : 1)) * (Classic ? 1 : 0.6 + 0.4 * al.Staffing));
        if (MarketAds(al)) { SetAdAmounts(al, yf); AddCost("advertising", AdBudgetTotal(al)); UpdateAwareness(st, al, yf); }
        else AddCost("advertising", AdSpend(al, al.AdLevel, yf));
        if (!Classic) AddCost("recruiting", TurnoverCost(st, al, yf));
        AddCost("programs", (al.Prog.Ffp ? 0.015 * revenue : 0) + SponsorCost(st, al, al.Prog.Sponsor) + Math.Max(0, al.Staff.Training - 1) * 0.01 * revenue);
        double principal = 0;
        foreach (var l in al.Loans)
        {
            double interest = l.Prin * l.Rate / 26, pay = Math.Min(l.Pay, l.Prin + interest);
            AddCost("interest", ToBase(interest, yf)); principal += ToBase(pay - interest, yf);
            l.Prin = Math.Max(0, l.Prin - (pay - interest)); l.Left--;
        }
        if (al.Cash < 0) AddCost("interest", -al.Cash * OverdraftRate(yf) / 26);
        al.Loans = al.Loans.Where(l => l.Left > 0 && l.Prin > 0.5).ToList();
        double capex = 0;
        foreach (var o in al.Orders) foreach (var it in o.Items) if (it.Left > 0 && it.T > turn) { double pay = it.Left / (it.T - turn); it.Left -= pay; capex += pay; o.Paid += pay; }
        // strikes
        rep.Strike = null; al.StrikePenalty = Math.Max(0, al.StrikePenalty - 0.5);
        double union = UnionStrength(al, yf);
        for (int k = 0; k < 4; k++)
        {
            double m = al.Staff.Morale[k];
            if (m < 35 && Rand.Next() < (35 - m) / 35 * 0.15 * union)
            {
                double cut = 0.3 + Rand.Next() * 0.4; rep.Strike = new StrikeInfo { K = Staff.Keys[k], Cut = cut };
                rep.RevPax *= 1 - cut; rep.RevMail *= 1 - cut; rep.RevCargo *= 1 - cut;
                rep.RevF *= 1 - cut; rep.RevJ *= 1 - cut; rep.RevY *= 1 - cut; rep.RevConn *= 1 - cut; rep.Pax *= 1 - cut;
                al.StrikePenalty = 8; al.Staff.Morale[k] = Math.Min(100, m + 15);
                AddNews(st, $"{al.Name}: {(k == Staff.CabinCrew ? "cabin crew" : Staff.Keys[k])} strike cancels {Round(cut * 100)}% of flights.", "bad", al.Id);
                break;
            }
        }
        if (!Classic)
        {
            // flights cancelled or completed against the normal rate
            double cf = Ops(st, al).Completion / Co.Ops.ComBase;
            rep.RevPax *= cf; rep.RevMail *= cf; rep.RevCargo *= cf; rep.RevF *= cf; rep.RevJ *= cf; rep.RevY *= cf; rep.RevConn *= cf; rep.Pax *= cf;
        }
        double rev2 = rep.RevPax + rep.RevMail + rep.RevCargo;
        double costs = 0; foreach (var v in rep.Cost.Values) costs += v;
        rep.Revenue = rev2; rep.Costs = costs; rep.Profit = rev2 - costs; rep.Principal = principal; rep.Capex = capex; rep.Depreciation = depreciation;
        // state support: governments cover much of a flag carrier's losses (less so after privatisation waves)
        if (al.Kind == "flag" && !al.Player && rep.Profit < 0) { double cover = Math.Min(-rep.Profit * (yf < 1990 ? 0.8 : 0.4), 0.3 * rep.Revenue + 80000 * wf); al.Cash += cover; Ledger(al, "bailout", cover); }
        al.Cash += rep.Profit + depreciation - principal - capex;
        Ledger(al, "aircraftPayments", -capex); Ledger(al, "loansOut", -principal);
        rep.Flow = al.Flow; al.Flow = new OrderedMap<string, double>();
        double fsum = 0; foreach (var v in rep.Flow.Values) fsum += v;
        rep.CashFlow = rep.Profit + depreciation + fsum;
        // staff morale drifts toward what pay and results justify
        for (int k = 0; k < 5; k++) al.Staff.Morale[k] += (MoraleTarget(al, k, rep.Profit > 0) - al.Staff.Morale[k]) * 0.12;
        var bp = BrandParts(st, al);
        al.Brand = Clamp(al.Brand + bp.PerTurn, 0, 100);
        rep.BrandTarget = bp.Target;
        al.History.Add(new HistoryEntry
        {
            Turn = turn, Date = rep.Date, Revenue = rev2, Costs = costs, Profit = rep.Profit, Cash = al.Cash, Debt = Debt(st, al), Pax = rep.Pax, Brand = al.Brand,
            Rpk = rep.Rpk, Ask = rep.Ask, Cost = al.Player ? rep.Cost : null, Capex = capex, Fleet = al.Fleet.Count, Routes = al.Routes.Count,
            RevPax = al.Player ? rep.RevPax : 0, RevMail = al.Player ? rep.RevMail : 0, RevCargo = al.Player ? rep.RevCargo : 0,
        });
        if (al.History.Count > (al.Player ? 3000 : 120)) al.History.RemoveAt(0);
        if (al.Player && al.History.Count > 80) for (int i = 0; i < al.History.Count - 80; i++) al.History[i].Cost = null;
        if (al.Player) { (al.Reps ??= new()).Add(rep); if (al.Reps.Count > 60) al.Reps.RemoveAt(0); }
        rep.Lf = rep.Ask != 0 ? rep.Rpk / rep.Ask : 0;
        al.Last = rep;
    }

    /// <summary>Play one turn (two weeks) for every airline. Returns the player's report. E.endTurn</summary>
    public TurnReport EndTurn(GameState st)
    {
        if (st.Over != null) return null;
        int turn = st.Turn; double yf = YearFrac(turn);
        foreach (var e in D.Events) if (e.T0 == turn && !e.Silent && Truthy(e.Text)) AddNews(st, $"{e.Title}. {e.Text}", e.Type == "news" ? "info" : "bad");
        foreach (var s in D.Scheduled)
            if (!st.Announced.Contains(s.Title + s.Start) && s.T0 - turn <= 52 && s.T0 > turn)
            {
                st.Announced.Add(s.Title + s.Start);
                AddNews(st, $"Coming up: {s.Title} in {string.Join(", ", s.Cities.Select(i => CI[i].Name))} ({s.Start[..7]}).", "good");
            }
        if (IsHajj(turn) && !IsHajj(turn - 1)) AddNews(st, "Hajj season begins.", "good");
        AircraftNews(st);
        FinishRunwayWorks(st);
        PayDividends(st);
        // rivals decide first
        if (RivalsEnabled) Rivals.Tick(st);
        // suspend routes into places an airline can't serve
        foreach (var al in ActiveAirlines(st))
            foreach (var r in al.Routes)
            {
                string why = null;
                foreach (var id in RoutePoints(r)) { var c = CanServe(al, id, turn); if (!c.Ok) { why = c.Why; break; } }
                r.Suspended = why;
            }
        st.PairIdx = null;
        var idx = PairIndex(st); var results = new Dictionary<Route, PairResult>();
        foreach (var kv in idx) { var (res, _) = EvalPair(st, kv.Key, turn, kv.Value); foreach (var rv in res) results[rv.Key] = rv.Value; }
        // connections for each airline through its hubs (economy, 85% of the two fares)
        var conn = new Dictionary<Route, ConnAcc>(); var roomLeft = new Dictionary<Route, double>();
        foreach (var al in ActiveAirlines(st))
        {
            var byCity = new Dictionary<string, List<Route>>();
            foreach (var r in al.Routes)
                if (!Truthy(r.Suspended) && results.ContainsKey(r))
                {
                    if (!byCity.TryGetValue(r.A, out var la)) byCity[r.A] = la = new(); la.Add(r);
                    if (!byCity.TryGetValue(r.B, out var lb)) byCity[r.B] = lb = new(); lb.Add(r);
                }
            var direct = new HashSet<string>(al.Routes.Select(r => PairKey(r.A, r.B)));
            foreach (var hkv in al.Hubs)
            {
                string h = hkv.Key;
                if (!byCity.TryGetValue(h, out var rs) || rs.Count < 2) continue;
                double wh = hkv.Value == "hub" ? 1 : 0.35; int cap = rs.Count > 14 ? 14 : rs.Count;
                var top = JsSort.Sort(rs.ToList(), (p, q) => results[q].Seats - results[p].Seats).Take(cap).ToList();
                for (int i = 0; i < top.Count; i++)
                    for (int j = i + 1; j < top.Count; j++)
                    {
                        Route r1 = top[i], r2 = top[j]; string x = r1.A == h ? r1.B : r1.A, y = r2.A == h ? r2.B : r2.A;
                        if (x == y || direct.Contains(PairKey(x, y))) continue;
                        double d1 = Dist(x, h), d2 = Dist(h, y), dxy = Dist(x, y);
                        if (d1 + d2 > 1.6 * dxy + 300) continue;
                        var mk = MarketOf(x, y, turn); if (mk.Q <= 0) continue;
                        PairResult R1 = results[r1], R2 = results[r2];
                        // seats left for connecting passengers are shared by every pair through this hub
                        if (!roomLeft.ContainsKey(r1)) roomLeft[r1] = Math.Max(0, R1.Seats - R1.Pax) * 0.85;
                        if (!roomLeft.ContainsKey(r2)) roomLeft[r2] = Math.Max(0, R2.Seats - R2.Pax) * 0.85;
                        double room = Math.Min(roomLeft[r1], roomLeft[r2]);
                        if (room < 0.05) continue;
                        double fare = 0.85 * (r1.Fares.Y + r2.Fares.Y);
                        // a nonstop on the same pair (anyone's) takes most of the traffic
                        double nonstop = 0; var ns = idx.Get(PairKey(x, y)); if (ns != null) foreach (var o in ns) nonstop += RouteFreq(o.R);
                        double want = mk.Q * 2 * 0.045 * wh * BrandF(al.Brand) * Math.Min(Maturity(r1, turn), Maturity(r2, turn)) * Pow(DefaultFares(dxy, yf).Y / fare, 1.2) / (1 + nonstop / 5);
                        double pax = Math.Min(want, room); if (pax < 0.05) continue;
                        roomLeft[r1] -= pax; roomLeft[r2] -= pax;
                        foreach (var (r, dd) in new[] { (r1, d1), (r2, d2) })
                        {
                            if (!conn.TryGetValue(r, out var c)) conn[r] = c = new ConnAcc();
                            c.Pax += pax; c.Rev += fare * pax * dd / (d1 + d2);
                        }
                    }
            }
        }
        var reps = new Dictionary<int, TurnReport>();
        foreach (var al in ActiveAirlines(st))
        {
            double wf = WageFactor(al, yf);
            var rep = new TurnReport { Turn = turn, Date = JsDate.IsoDate(DateOf(turn)), Holidays = HolidayNote(turn) };
            ProcessAirline(st, al, rep, results, conn, yf, wf);
            reps[al.Id] = rep;
        }
        // airports grow with everyone's traffic
        var use = SlotUse(st);
        foreach (var kv in use)
        {
            string id = kv.Key; var ap = Airport(st, id); double cap = D.HourlyCapacity[(int)ap.Level]; var u = kv.Value;
            if (ap.Up > 0) { ap.Up--; if (ap.Up == 0) { ap.Level++; AddNews(st, $"{CI[id].Name} airport upgraded to level {ap.Level}.", "good"); } continue; }
            var sorted = u.Select(v => (double)v).OrderByDescending(v => v).Take(20).ToList();
            double peak = 0; foreach (var v in sorted) peak += v; peak /= 20;
            if (ap.Level < 5 && peak >= 0.6 * cap) { ap.Hi++; if (ap.Hi >= 3) { ap.Up = 10; ap.Hi = 0; AddNews(st, $"{CI[id].Name} airport is expanding. Level {ap.Level + 1} opens in about 6 months.", "info"); } }
            else ap.Hi = 0;
        }
        // advance time
        st.Turn++;
        int tt = st.Turn;
        foreach (var al in ActiveAirlines(st))
        {
            foreach (var o in al.Orders)
            {
                var due = o.Items.Where(it => it.T <= tt && !it.Done).ToList();
                if (due.Count == 0) continue;
                foreach (var it in due)
                {
                    it.Done = true; al.Cash -= it.Left; if (it.Left != 0) Ledger(al, "delivered", -it.Left); it.Left = 0;
                    AddPlane(st, al, new Plane { Type = o.Type, Cfg = o.Cfg, Cab = o.Cab?.Clone(), Built = YearFrac(tt), Owned = true, Value = o.Unit });
                    FirstDelivery(st, al, o.Type);
                }
                o.Delivered += due.Count;
                if (al.Player) AddNews(st, $"Delivered: {due.Count} × {ACI[o.Type].Name}{(o.Delivered < o.Qty ? $" ({o.Delivered} of {o.Qty})" : "")}.", "good", al.Id);
            }
            al.Orders = al.Orders.Where(o => o.Delivered < o.Qty).ToList();
            if (al.Player)
                foreach (var p in al.Fleet)
                    if (!p.Owned)
                    {
                        int left = p.Lease.End - tt;
                        if ((left == 26 || left == 6) && p.Lease.Warned != left) { p.Lease.Warned = left; AddNews(st, $"Lease warning: {p.Name} ({ACI[p.Type].Name}) goes back to the lessor in {(left == 26 ? "a year" : "3 months")}. Extend it from the Fleet window.", "bad", al.Id); }
                        if (left == 0 && !p.Lease.Due) { p.Lease.Due = true; p.Lease.End = tt + 1; AddNews(st, $"Lease due: {p.Name} goes back to the lessor next turn unless you extend it.", "bad", al.Id); (st.LeaseDue ??= new()).Add(p.Id); }
                    }
            var returning = al.Fleet.Where(p => !p.Owned && p.Lease.End <= tt).ToList();
            if (returning.Count > 0)
            {
                foreach (var p in returning) { al.Cash += p.Lease.Deposit; DropPlaneFlights(al, p.Id); }
                al.Fleet = al.Fleet.Where(p => !returning.Contains(p)).ToList();
                if (al.Player) AddNews(st, $"Lease ended: {returning.Count} aircraft returned.", "info", al.Id);
            }
            // money trouble
            var rep = reps[al.Id];
            if (al.Cash < 0 && rep.Profit < 0) al.NegRun++; else if (al.Cash >= 0 || rep.Profit > 0) al.NegRun = 0;
            bool sunk = al.Cash < BankruptFloor(st, al) || al.NegRun >= D.BankruptTurns;
            if (al.Player)
            {
                if (sunk) { st.Over = new GameOver { Kind = "bankrupt", Turn = tt }; AddNews(st, "Bankrupt: the airline couldn't go on.", "bad", al.Id); }
                else if (al.NegRun >= D.BankruptTurns - 3) AddNews(st, $"Warning: overdrawn and losing money for {al.NegRun} turns. {D.BankruptTurns - al.NegRun} more and the airline is finished.", "bad", al.Id);
            }
            else if (sunk)
            {
                if (al.Owner is > 0)
                {
                    var own = Al(st, al.Owner.Value);
                    if (own != null) { own.Cash += al.Cash; Ledger(own, "acquisitions", al.Cash); al.Cash = 0; al.NegRun = 0; AddNews(st, $"{own.Name} covered the losses of {al.Name}.", "bad", own.Id); continue; }
                }
                if (RivalsEnabled) Rivals.Failing(st, al); else Liquidate(st, al);
            }
        }
        RefreshUsed(st);
        st.PairIdx = null;
        if (tt >= END_TURN) st.Over ??= new GameOver { Kind = "end", Turn = tt };
        var me = Me(st);
        return me != null && reps.TryGetValue(me.Id, out var mr) ? mr : null;
    }
}
