using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AirlineManager.Sim;

/// <summary>
/// Rival airlines: real airlines founded when they really were, random startups, and how every AI airline
/// runs itself. A faithful port of the Beta 6 rivals.js.
/// </summary>
public sealed class Rivals
{
    readonly Engine E;
    /// <summary>Debug hook for the JS comparison: receives trace lines when set.</summary>
    public Action<string> Trace;
    void T(string msg) => Trace?.Invoke(msg);
    static string JsNum(double x) => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    public Rivals(Engine engine) { E = engine; }

    GameData D => E.D;
    double Rand() => E.Rand.Next();
    T Pick<T>(IList<T> arr) => arr[(int)Math.Floor(Rand() * arr.Count)];
    static double Clamp(double x, double a, double b) => Math.Max(a, Math.Min(b, x));
    static bool Truthy(string s) => !string.IsNullOrEmpty(s);
    AirlineKind KindOf(Airline al) => D.Kinds.TryGetValue(al.Kind, out var k) ? k : D.Kinds["legacy"];
    static double SumLast(List<HistoryEntry> h, int n, Func<HistoryEntry, double> f) { double s = 0; for (int i = Math.Max(0, h.Count - n); i < h.Count; i++) s += f(h[i]); return s; }

    // ---------- creating airlines ----------
    List<AircraftType> TypesFor(GameState st, Airline al, string kind, double yf, double maxSeats = 0) =>
        E.AC.Where(a => yf >= a.Entry - 0.01 && yf <= Math.Min(a.End, 2026) + 15 && E.BlocAllows(al, a.Id, st.Turn).Ok && (maxSeats == 0 || a.Seats <= maxSeats))
            .Where(a => kind == "regional" ? a.Seats <= 110 : kind == "lcc" ? a.Cat == "NB" || a.Cat == "P" || a.Cat == "TP" : true).ToList();

    // pick a sensible aircraft type for an airline at this time
    AircraftType ChooseType(GameState st, Airline al, double wantRange, bool newOnly = false)
    {
        double yf = E.YearFrac(st.Turn); string kind = al.Kind;
        var list = TypesFor(st, al, kind, yf).Where(a => a.Range >= wantRange * 0.9).ToList();
        if (newOnly) list = list.Where(a => E.Orderable(al, a.Id, st.Turn).Ok || E.LeaseOffer(st, al, a.Id) != null).ToList();
        if (list.Count == 0) return null;
        // favour modern, widely built types; flag carriers like bigger, regionals smaller, LCCs one narrowbody family
        double Score(AircraftType a)
        {
            double s = JsMath.Log(a.Built + 10) + 0.08 * (a.Entry - yf) + (yf - a.Entry < 0 ? -5 : 0);
            if (kind == "flag") s += a.Seats / 120; if (kind == "regional") s -= a.Seats / 60; if (kind == "lcc") s += a.Cat == "NB" ? 2 : 0;
            if (al.Fleet.Any(p => p.Type == a.Id)) s += 1.5; // stick with what you fly
            return s + Rand() * 1.2;
        }
        T("choose " + list.Count + " " + string.Join("|", list.Select(a => a.Id)));
        JsSort.Sort(list, (x, y) => Score(y) - Score(x)); T("chose " + list[0].Id);
        return list[0];
    }

    void GiveAircraft(GameState st, Airline al, int n, bool startOfGame)
    {
        double yf = E.YearFrac(st.Turn);
        for (int i = 0; i < n; i++)
        {
            double need = al.Kind == "flag" && i % 3 == 0 ? 3500 : al.Kind == "regional" ? 600 : 1500;
            AircraftType a = null;
            if (startOfGame && yf < 1950)
            {
                var sur = E.AC.Where(x => (x.Market == "X" || x.Id.Contains("C-54")) && E.BlocAllows(al, x.Id, st.Turn).Ok).ToList();
                a = (al.Kind == "flag" && i % 3 == 0 ? sur.FirstOrDefault(x => x.Id.Contains("C-54")) : null) ?? sur.FirstOrDefault(x => x.Id.Contains("DC-3")) ?? sur.FirstOrDefault();
            }
            a ??= ChooseType(st, al, need) ?? ChooseType(st, al, 0);
            if (a == null) return;
            double age = startOfGame ? (yf < 1950 ? 1 + Math.Floor(Rand() * 4) : Math.Floor(Rand() * 10)) : 0;
            E.AddPlane(st, al, new Plane
            {
                Type = a.Id, Cfg = E.DefaultCfg(a.Id, Math.Max(a.Entry, yf - age), al.Kind == "lcc" ? "lcc" : null), Built = yf - age, Owned = true,
                Value = E.NewPrice(a.Id), Cond = 95 - age * 2,
            });
        }
    }

    /// <summary>An airline the player starts as a subsidiary: its own management runs it with the money and aircraft it was given.</summary>
    public Airline FoundSubsidiary(GameState st, Airline owner, string name, string home, string kind, double cash, List<int> planeIds, string color)
    {
        double yf = E.YearFrac(st.Turn);
        string code = Regex.Replace(name.ToUpperInvariant(), "[^A-Z]", ""); code = code.Length > 2 ? code[..2] : code; if (code == "") code = "XX";
        var al = E.NewAirline(st, a =>
        {
            a.Cash = 0; a.Ai = new AiState { Next = st.Turn + 1, FareF = 1, Multi = null, Ambition = 1 };
            a.Name = name; a.Code = code; a.Home = home; a.Kind = kind; a.Color = color ?? owner.Livery?.Tail ?? "#335577"; a.Capital = cash;
        });
        var K = KindOf(al);
        var lv = owner.Livery;
        al.Livery = new Livery { Fuselage = lv?.Fuselage ?? "#f4f4f0", Tail = al.Color, Stripe = al.Color, Engine = lv?.Engine ?? "#c3ced4", Style = lv?.Style ?? "classic", Logo = lv?.Logo ?? "star", LogoColor = "#ffffff", Initials = code };
        for (int k = 0; k < 5; k++) al.Staff.Pay[k] = K.Pay;
        al.Maint = K.Maint; al.AdLevel = K.Ads; al.Prog.Catering = K.Catering; al.Ai.FareF = K.Fare;
        al.Brand = Math.Max(3, owner.Brand * 0.3);
        al.History = new List<HistoryEntry>();
        al.Owner = owner.Id; (owner.Stakes ??= new())[al.Id] = 1;
        E.Airport(st, home);
        owner.Cash -= cash; Engine.Ledger(owner, "subsidiaries", -cash); al.Cash = cash;
        foreach (var id in planeIds) E.GivePlane(st, owner, al, id);
        // money but no aircraft: its management buys or leases what it can afford to start with
        if (al.Fleet.Count == 0) Acquire(st, al, Math.Clamp((int)(cash / Math.Max(1, 2.5e6 * E.WageFactor(al, yf))), 1, 4));
        var cache = new ReviewCache();
        int nRoutes = Math.Max(1, (int)JsMath.Round(al.Fleet.Count * 1.2));
        if (al.Fleet.Count > 0) for (int i = 0; i < nRoutes; i++) OpenRoute(st, al, cache);
        E.AddNews(st, $"{owner.Name} starts {name}, a new airline based at {E.CI[home].Name}.", "good", owner.Id);
        return al;
    }

    sealed class Spec { public string Name, Code, Home, Kind, Color; public int Size; public bool Real; public double Year, Capital; }

    static readonly string[] Styles = { "classic", "bands", "swoosh", "plain" }, Logos = { "star", "bird", "globe", "wings", "initials" };

    Airline Spawn(GameState st, Spec spec, bool real)
    {
        double yf = E.YearFrac(st.Turn);
        int next = st.Turn + 2 + (int)Math.Floor(Rand() * 6);
        double ambition = 0.7 + Rand() * 0.6;
        var al = E.NewAirline(st, a =>
        {
            a.Cash = 0; a.Ai = new AiState { Next = next, FareF = 1, Multi = null, Ambition = ambition };
            a.Name = spec.Name; a.Code = spec.Code; a.Home = spec.Home; a.Kind = spec.Kind; a.Color = spec.Color;
            if (spec.Real) { a.Real = true; a.Size = spec.Size; a.Year = spec.Year; }
            else a.Capital = spec.Capital;
        });
        var K = KindOf(al);
        if (al.Livery == null)
        {
            var lv = new Livery { Fuselage = "#f4f4f0", Tail = spec.Color ?? "#335577", Stripe = spec.Color ?? "#335577", Engine = "#c3ced4" };
            lv.Style = Pick(Styles); lv.Logo = Pick(Logos); lv.LogoColor = "#ffffff"; lv.Initials = al.Code.Length > 2 ? al.Code[..2] : al.Code;
            al.Livery = lv;
        }
        for (int k = 0; k < 5; k++) al.Staff.Pay[k] = K.Pay;
        al.Maint = K.Maint; al.AdLevel = K.Ads; al.Prog.Catering = K.Catering; al.Ai.FareF = K.Fare * (0.97 + Rand() * 0.06);
        al.Brand = real ? Clamp(8 + (spec.Size != 0 ? spec.Size : 1) * 6 + (st.Turn == 0 ? 10 : 0), 5, 50) : 3;
        al.History = new List<HistoryEntry>();
        al.Since = real && spec.Year > 1900 ? Math.Min(spec.Year, yf) : yf;
        E.Airport(st, al.Home);
        int size = spec.Size != 0 ? spec.Size : 1;
        int nPlanes = real ? new[] { 0, 3, 6, 12, 22, 34 }[size] : 2 + (int)Math.Floor(Rand() * 4);
        al.Cash = (real ? new double[] { 0, 7, 16, 36, 72, 125 }[size] * 1e6 : spec.Capital) * E.WageFactor(al, yf) / 0.55;
        // new rules: small and new airlines start with enough money to get through their first lean years
        if (!E.Classic) al.Cash *= real ? new[] { 1, 1.8, 1.5, 1.2, 1, 1 }[size] : 1.6;
        GiveAircraft(st, al, nPlanes, st.Turn <= 1 || !real || yf < 1950);
        var cache = new ReviewCache();
        int nRoutes = (int)Math.Max(1, JsMath.Round(nPlanes * (al.Kind == "flag" ? 0.9 : 1.2)));
        for (int i = 0; i < nRoutes; i++) OpenRoute(st, al, cache);
        if (real && spec.Year < E.YearFrac(st.Turn) - 1) foreach (var r in al.Routes) r.Opened = st.Turn - 40; // established before the game
        E.AddNews(st, $"{al.Name} {(st.Turn <= 1 && real ? "is flying from" : "starts flying from")} {E.CI[al.Home].Name}.", "info", al.Id);
        return al;
    }

    // ---------- route choice ----------
    double FleetRange(Airline al) { double m = 0; foreach (var p in al.Fleet) m = Math.Max(m, E.ACI[p.Type].Range); return m; }
    List<Plane> FreePlanes(Airline al, string bas, Dictionary<int, List<Trip>> pt)
    {
        var outl = new List<(Plane p, double hrs)>();
        foreach (var p in al.Fleet)
        {
            if (Truthy(p.Base) && p.Base != bas) continue;
            double hrs = 0; if (pt.TryGetValue(p.Id, out var tl)) foreach (var t in tl) hrs = hrs + 2 * t.Blk / 60;
            if (hrs < 70) outl.Add((p, hrs));
        }
        return JsSort.Sort(outl, (x, y) => x.hrs - y.hrs).Select(x => x.p).ToList();
    }

    bool OpenRoute(GameState st, Airline al, ReviewCache cache)
    {
        T("open " + al.Name);
        double yf = E.YearFrac(st.Turn); int turn = st.Turn; var idx = E.PairIndex(st);
        var bases = al.Hubs.KeyList(); if (bases.Count == 0) return false;
        string h = Rand() < 0.7 ? al.Home : Pick(bases);
        var pt = E.PlaneTrips(al); var free = FreePlanes(al, h, pt);
        if (free.Count == 0) return false;
        double R = free.Max(p => E.ACI[p.Type].Range);
        var have = new HashSet<string>(al.Routes.Select(r => Engine.PairKey(r.A, r.B)));
        string nat = E.Nationality(al, yf);
        var cands = new List<(string id, double s, Engine.Market mk)>();
        foreach (var c in E.C)
        {
            if (c.Id == h || have.Contains(Engine.PairKey(h, c.Id))) continue;
            double d = E.Dist(h, c.Id); if (d < 150 || d > R) continue;
            if (E.CityS(c.Id, yf) <= 0 || !E.CanServe(al, c.Id, turn).Ok) continue;
            var mk = E.MarketOf(h, c.Id, turn); if (mk.Q < (al.Routes.Count < 3 ? 0.8 : 3)) continue;
            bool domestic = E.Sovereign(c.Id, yf) == nat;
            double s = mk.Q;
            if (al.Kind == "regional") s *= (domestic ? 1.5 : 0.3) * (d < 1200 ? 1.3 : 0.3);
            if (al.Kind == "lcc") s *= (d < 2500 ? 1.3 : 0.2) * (1 + mk.TourShare);
            if (al.Kind == "leisure") s *= 0.4 + 2.5 * mk.TourShare;
            if (al.Kind == "flag") s *= domestic ? 0.7 : 1.5;
            double comp0 = idx.Get(Engine.PairKey(h, c.Id))?.Count ?? 0;
            s /= 1 + 0.7 * comp0;
            if (!al.Offices.Contains(c.Id)) s *= 0.85;
            cands.Add((c.Id, s, mk));
        }
        if (cands.Count == 0) return false;
        JsSort.Sort(cands, (a, b) => b.s - a.s);
        var top = cands.Take(8).ToList(); double tot = 0; foreach (var x in top) tot += x.s;
        double r0 = Rand() * tot; var choice = top[0];
        foreach (var x in top) { r0 -= x.s; if (r0 <= 0) { choice = x; break; } }
        var (dest, _, mkc) = choice; T("choice " + dest + " of " + cands.Count);
        if (!al.Offices.Contains(dest)) { double cost = E.OfficeCost(st, al, dest); if (al.Cash < cost * 2) return false; }
        double dd = E.Dist(h, dest);
        var planes = free.Where(p => E.ACI[p.Type].Range >= dd && E.CanUseAirport(st, h, p.Type, dd).Ok && E.CanUseAirport(st, dest, p.Type, dd).Ok).ToList();
        if (planes.Count == 0) return false;
        JsSort.Sort(planes, (x, y) => Engine.CfgSeats(x.Cfg) - Engine.CfgSeats(y.Cfg)); // thin markets get the smallest aircraft
        double seats = Engine.CfgSeats(planes[0].Cfg);
        // aim for a fair share of what's left once the airlines already there are counted
        double comp = E.PairIndex(st).Get(Engine.PairKey(h, dest))?.Count ?? 0;
        double want = mkc.Q / 7 * (al.Kind == "lcc" ? 0.3 : 0.22) * al.Ai.Ambition / seats / (1 + 0.8 * comp);
        double perDay = Clamp(JsMath.Round(want), 1, 3);
        var def = E.DefaultFares(dd, yf); double f = al.Ai.FareF;
        var r = new Route { A = h, B = dest, Stops = new List<string>(), Fares = new Fares { F = def.F * f, J = def.J * f, Y = def.Y * f }, Flights = new List<Flight>() };
        int[] days = want < 0.12 ? new[] { 1, 0, 0, 1, 0, 0, 0 } : want < 0.35 ? new[] { 1, 0, 0, 1, 0, 1, 0 } : want < 0.7 ? new[] { 1, 0, 1, 0, 1, 0, 1 } : new[] { 1, 1, 1, 1, 1, 1, 1 };
        if (al.Routes.Count >= 3 && want < 0.15) return false;
        E.AutoSchedule(st, al, r, perDay, planes, days, cache); T("sched " + r.Flights.Count + " planes " + planes.Count + " perDay " + perDay);
        if (r.Flights.Count == 0) return false;
        var err = E.SaveRoute(st, al, r, openOffices: true, trusted: true);
        if (err != null) cache.Use = null; // autoSchedule already counted these departures
        return err == null;
    }

    // ---------- the regular review ----------
    static readonly string[] FJY = { "F", "J", "Y" };
    static void MulFares(Fares fr, double m) { fr.F *= m; fr.J *= m; fr.Y *= m; }

    void Review(GameState st, Airline al, ReviewCache shared)
    {
        T("review " + al.Name);
        double yf = E.YearFrac(st.Turn); var lastRoutes = al.Last?.Routes ?? new Dictionary<int, RouteReport>(); var K = KindOf(al);
        // route performance memory
        foreach (var r in al.Routes)
        {
            if (!lastRoutes.TryGetValue(r.Id, out var x) || Truthy(x.Suspended)) continue;
            r.Ema = r.Ema == null ? x.Profit : 0.6 * r.Ema + 0.4 * x.Profit;
            r.Lfm = r.Lfm == null ? x.Lf : 0.6 * r.Lfm + 0.4 * x.Lf;
        }
        // close losers that have had time to grow
        foreach (var r in al.Routes.ToList())
        {
            int age = st.Turn - (r.Opened ?? 0);
            if ((age > 22 && r.Ema < 0 && r.Lfm < 0.5 && Rand() < 0.7) || (age > 10 && r.Lfm < 0.25)) { E.CloseRoute(st, al, r.Id); continue; }
            if (r.Lfm < 0.38 && r.Flights.Count > 1 && age > 12) { r.Flights.RemoveAt(r.Flights.Count - 1); continue; }
            // fares: follow the load factor, and answer undercutting
            if (r.Lfm > 0.92 && Rand() < 0.5) MulFares(r.Fares, 1.03);
            else if (r.Lfm < 0.55 && age > 10) MulFares(r.Fares, 0.96);
            var others = (E.PairIndex(st).Get(Engine.PairKey(r.A, r.B)) ?? new List<Offer>()).Where(o => o.Al != al).ToList();
            if (others.Count > 0 && Rand() < 0.5)
            {
                double low = others.Min(o => o.R.Fares.Y);
                if (low < r.Fares.Y * 0.88 && r.Lfm < 0.7) r.Fares.Y = Math.Max(low * 1.02, r.Fares.Y * 0.92);
            }
            var def = E.DefaultFares(E.Dist(r.A, r.B), yf);
            // before deregulation fares were set by governments and IATA, so nobody started a price war
            bool dereg = E.Dereg(al, yf);
            r.Fares.F = Clamp(r.Fares.F, def.F * (dereg ? 0.55 : 0.9), def.F * 1.5);
            r.Fares.J = Clamp(r.Fares.J, def.J * (dereg ? 0.55 : 0.9), def.J * 1.5);
            r.Fares.Y = Clamp(r.Fares.Y, def.Y * (dereg ? 0.55 : 0.9), def.Y * 1.5);
        }
        // routes that politics has closed just tie up aircraft
        foreach (var r in al.Routes.Where(x => Truthy(x.Suspended)).ToList()) E.CloseRoute(st, al, r.Id);
        // losing money: cut the worst routes harder and stop growing for a while
        bool lossYr = SumLast(al.History, 13, h => h.Profit) < 0 && al.History.Count >= 13;
        if (lossYr && al.Fleet.Count >= 10 && (al.Cash < 0 || (al.Ai.Shrink is > 0 && st.Turn < al.Ai.Shrink)))
        {
            var L = al.Last?.Routes ?? new Dictionary<int, RouteReport>();
            var worst = JsSort.Sort(al.Routes.Where(r => L.ContainsKey(r.Id) && L[r.Id].Profit < 0).ToList(), (a, b) => L[a.Id].Profit - L[b.Id].Profit)
                .Take((int)Math.Max(1, JsMath.Round(al.Routes.Count * 0.15))).ToList();
            foreach (var r in worst) E.CloseRoute(st, al, r.Id);
        }
        // grow busy routes
        var cache = shared ?? new ReviewCache();
        foreach (var r in al.Routes.ToList())
            if (r.Lfm > 0.85 && Rand() < 0.6)
            {
                var pt0 = E.PlaneTrips(al); var rd = E.RouteDist(r);
                var free = FreePlanes(al, r.A, pt0).Where(p => E.ACI[p.Type].Range >= rd).ToList();
                if (free.Count > 0) E.AutoSchedule(st, al, r, 1, free, new[] { 1, 1, 1, 1, 1, 1, 1 }, cache);
            }
        // aircraft that sit around most of the week fly more often on routes that are filling up
        {
            var pt = E.PlaneTrips(al); var L = al.Last?.Routes ?? new Dictionary<int, RouteReport>();
            foreach (var p in al.Fleet.ToList())
            {
                double hrs = 0; if (pt.TryGetValue(p.Id, out var tl)) foreach (var t in tl) hrs = hrs + 2 * t.Blk / 60;
                if (hrs == 0 || hrs > 30) continue;
                var mine = al.Routes.Where(r => r.Flights.Any(f => f.Plane == p.Id) && L.ContainsKey(r.Id) && L[r.Id].Lf > 0.72).ToList();
                foreach (var r in mine.Take(1)) E.AutoSchedule(st, al, r, 1, new List<Plane> { p }, new[] { 1, 1, 1, 1, 1, 1, 1 }, cache);
            }
        }
        // newly delivered aircraft take over the schedules of the oldest ones, which are sold
        {
            var fresh = JsSort.Sort(E.IdlePlanes(al).Where(p => yf - p.Built < 4).ToList(), (a, b) => b.Built - a.Built);
            int n = 0;
            foreach (var nw in fresh)
            {
                if (n >= 3) break;
                var busy = JsSort.Sort(al.Fleet.Where(p => !E.IdlePlanes(al).Contains(p) && (yf - p.Built > 15 || yf - E.ACI[p.Type].Entry > 20) && E.ACI[nw.Type].Range >= E.ACI[p.Type].Range * 0.8).ToList(),
                    (a, b) => a.Built - b.Built);
                foreach (var old in busy.Take(4)) { if (E.ReplacePlane(st, al, old.Id, nw.Id, true) == null) { n++; break; } }
            }
        }
        // use idle aircraft
        var idle = al.Fleet.Where(p => !al.Routes.Any(r => r.Flights.Any(f => f.Plane == p.Id))).ToList();
        for (int i = 0; i < Math.Min(3, idle.Count); i++) OpenRoute(st, al, cache);
        // fleet: grow if things go well, retire old aircraft
        double profitYr = SumLast(al.History, 13, h => h.Profit), avgLF = al.Last != null ? al.Last.Lf : 0;
        idle = al.Fleet.Where(p => !al.Routes.Any(r => r.Flights.Any(f => f.Plane == p.Id))).ToList();
        double rev = SumLast(al.History, 13, h => h.Revenue) * 2;
        double reserve = Math.Max(2e6, rev * K.Reserve);
        bool small = al.Fleet.Count < 8;
        if (idle.Count == 0 && al.Cash > reserve * (small ? 0.5 : 1) && (profitYr > 0 || al.History.Count < 13 || small) && avgLF > (small ? 0.55 : 0.6) && al.Orders.Count < 3)
            Acquire(st, al, (int)Math.Max(small ? 2 : 1, JsMath.Round(al.Fleet.Count * 0.12 * al.Ai.Ambition)));
        // modernise: rich airlines replace old types with new ones (deliveries then take over the old aircraft's flights)
        T("fleetcheck cash " + JsNum(al.Cash) + " reserve " + JsNum(reserve) + " idle " + idle.Count + " lf " + JsNum(avgLF) + " p " + JsNum(profitYr));
        int oldies = al.Fleet.Count(p => yf - p.Built > 15 || yf - E.ACI[p.Type].Entry > 20);
        if (al.Cash > 4 * reserve && al.Orders.Count < 2 && al.Fleet.Count >= 6 && oldies > al.Fleet.Count * 0.2 && Rand() < 0.6)
            Acquire(st, al, (int)Math.Ceiling(Math.Min(oldies, al.Fleet.Count * 0.15)), true);
        foreach (var p in al.Fleet.ToList())
        {
            double age = yf - p.Built; var a = E.ACI[p.Type];
            if ((age > 26 || (yf > a.End + 10 && age > 16)) && al.Cash > reserve && Rand() < 0.3) { Acquire(st, al, 1); E.Sell(st, al, p.Id); break; }
        }
        if (idle.Count > 2 && al.Cash < reserve && al.Fleet.Count >= 6) foreach (var p in idle.Take(idle.Count - 1).ToList()) E.Sell(st, al, p.Id);
        // money
        if (al.Cash < reserve * 0.5)
        {
            var b = JsSort.Sort(E.Banks(st, al).Where(x => x.AvailNom > 1).ToList(), (x, y) => x.Rate - y.Rate).FirstOrDefault();
            if (b != null) E.Borrow(st, al, b.Name, b.AvailNom * 0.5);
        }
        // staff: keep people roughly happy
        for (int k = 0; k < 5; k++)
        {
            if (al.Staff.Morale[k] < 40) al.Staff.Pay[k] = Math.Min(1.4, al.Staff.Pay[k] + 0.05);
            else if (al.Staff.Morale[k] > 80 && profitYr < 0) al.Staff.Pay[k] = Math.Max(0.8, al.Staff.Pay[k] - 0.03);
        }
        al.AdLevel = al.Fleet.Count < 8 ? Math.Min(K.Ads, 2) : al.Cash > reserve ? K.Ads : Math.Max(0, K.Ads - 2);
        if (yf >= 1981 && (al.Kind == "flag" || al.Kind == "legacy") && !al.Prog.Ffp && Rand() < 0.2) al.Prog.Ffp = true;
        // a second hub or a base abroad for multi-country low-cost airlines
        int fromHome = al.Routes.Count(r => r.A == al.Home);
        if (fromHome > 18 && al.Hubs.Count < 4 && al.Cash > reserve * 2 && Rand() < 0.3)
        {
            var counts = new OrderedMap<string, double>(); foreach (var r in al.Routes) counts[r.B] = counts.Get(r.B) + 1;
            string c = JsSort.Sort(counts.Keys.Where(id => !Truthy(al.Hubs.Get(id))).ToList(), (a, b) => E.CityS(b, yf) - E.CityS(a, yf)).FirstOrDefault();
            if (al.Ai.Multi != null && (yf >= 1997 || al.Ai.Multi == "SEA"))
            {
                var reg = D.MultiRegion[al.Ai.Multi];
                var abroad = JsSort.Sort(E.C.Where(x => reg.Contains(x.Region) && !Truthy(al.Hubs.Get(x.Id)) && E.CanServe(al, x.Id, st.Turn).Ok && E.Sovereign(x.Id, yf) != E.Nationality(al, yf)).ToList(),
                    (a, b) => E.CityS(b.Id, yf) - E.CityS(a.Id, yf)).Take(25).ToList();
                if (abroad.Count > 0) c = Pick(abroad).Id;
            }
            if (c != null) E.SetHub(st, al, c, "focus");
        }
        // buy a struggling airline from home now and then
        if (al.Cash > 3 * reserve && Rand() < 0.05)
        {
            var t = st.Airlines.FirstOrDefault(x => x != al && !x.Player && x.Status == "active" && E.Distressed(st, x) && E.Nationality(x, yf) == E.Nationality(al, yf) && !(x.Owner is > 0));
            if (t != null && al.Cash > 1.5 * E.Price(st, t)) E.BuyAirline(st, al, t, "merge");
        }
    }

    void Acquire(GameState st, Airline al, int n, bool renew = false)
    {
        T("acquire " + n + " " + (renew ? "true" : "false"));
        double yf = E.YearFrac(st.Turn), range = FleetRange(al); if (range == 0) range = 1500;
        if (renew) { var t = ChooseType(st, al, Math.Min(range, al.Kind == "flag" ? 6000 : 3000), true); if (t == null || !E.Orderable(al, t.Id, st.Turn).Ok) return; }
        var a = ChooseType(st, al, Math.Min(range, al.Kind == "flag" ? 6000 : 3000), true); if (a == null) return;
        var cfg = E.DefaultCfg(a.Id, yf, al.Kind == "lcc" ? "lcc" : null);
        if ((al.Kind == "lcc" || al.Kind == "leisure" || !al.Real) && E.LeaseOffer(st, al, a.Id) != null) { E.LeaseAircraft(st, al, a.Id, cfg, 8, n); return; }
        if (E.Orderable(al, a.Id, st.Turn).Ok && al.Cash > E.NewPrice(a.Id) * n * 0.3) { E.OrderAircraft(st, al, a.Id, cfg, n, "pdp"); return; }
        // otherwise used
        foreach (var L in st.Used.Where(x => E.BlocAllows(al, x.Type, st.Turn).Ok && E.ACI[x.Type].Range >= 800).Take(n).ToList()) E.BuyUsed(st, al, L.Id);
    }

    // ---------- startups ----------
    static readonly Regex NameSplit = new(@"[ (/]");
    static readonly string[] Joined = { "air", "jet", "link", "wings" };
    string StartupName(City city)
    {
        double r = Rand();
        if (r < 0.45) return $"{NameSplit.Split(city.Name)[0]} {Pick(D.StartupSuffixes)}";
        if (r < 0.8) { var w = Pick(D.StartupWords); return $"{w} {Pick(D.StartupSuffixes)}"; }
        { var w = Pick(D.StartupWords); return $"{w}{Pick(Joined)}"; }
    }
    static double StartupRate(double yf)
    {
        if (yf < 1950) return 0.08; if (yf < 1978) return 0.035; if (yf < 1990) return 0.16; if (yf < 1997) return 0.1; if (yf < 2012) return 0.2; return 0.1;
    }
    static readonly string[] KindsAfter78 = { "lcc", "lcc", "regional", "leisure", "legacy" }, KindsBefore78 = { "regional", "regional", "leisure", "legacy" };
    void SpawnStartup(GameState st)
    {
        double yf = E.YearFrac(st.Turn);
        var pool = E.C.Where(c => E.CityS(c.Id, yf) > 4).ToList();
        double Weight(City c)
        {
            double w = E.CityS(c.Id, yf); string reg = c.Region ?? "";
            if (yf >= 1978 && yf < 1992 && c.Country == "United States") w *= 3;
            if (yf >= 1997 && yf < 2012 && reg.Contains("Europe")) w *= 2.5;
            if (yf >= 2001 && yf < 2016 && reg.Contains("Asia")) w *= 2.5;
            return w;
        }
        double tot = 0; foreach (var c in pool) tot += Weight(c);
        double r = Rand() * tot; var home = pool[0];
        foreach (var c in pool) { r -= Weight(c); if (r <= 0) { home = c; break; } }
        string bloc = E.HomeBloc(home.Id, yf);
        if ((bloc == "S" || bloc == "C") && yf < 1991) return; // no private airlines in planned economies
        string kind = yf >= 1978 ? Pick(KindsAfter78) : Pick(KindsBefore78);
        double capital = Clamp(JsMath.Exp(JsMath.Log(13e6) + (Rand() - 0.5) * 2.2), 2.5e6, 120e6);
        string name = StartupName(home);
        if (st.Airlines.Any(a => a.Name == name)) return;
        string code = Regex.Replace(name, "[^A-Z]", ""); code = code.Length > 2 ? code[..2] : code; if (code == "") code = "XX";
        string color = $"hsl({(int)Math.Floor(Rand() * 360)},55%,38%)";
        Spawn(st, new Spec { Name = name, Code = code, Home = home.Id, Kind = kind, Color = color, Capital = capital }, false);
    }

    // ---------- public ----------
    public void Start(GameState st)
    {
        double yf = E.YearFrac(st.Turn);
        foreach (var s in D.RealAirlines) if (s.Year <= yf + 0.01) Found(st, s);
        foreach (var al in st.Airlines) if (!al.Player) al.Ai.Next = st.Turn + 1 + (int)Math.Floor(Rand() * 6);
    }

    public void Found(GameState st, RealAirline s)
    {
        if (st.Spawned.Contains(s.Name) || !E.CI.ContainsKey(s.Home)) { st.Spawned.Add(s.Name); return; }
        st.Spawned.Add(s.Name);
        var al = Spawn(st, new Spec { Name = s.Name, Code = s.Code, Home = s.Home, Kind = s.Kind, Size = s.Size, Color = s.Color, Real = true, Year = s.Year }, true);
        if (s.Multi != null) al.Ai.Multi = s.Multi;
    }

    public void Tick(GameState st)
    {
        st.RevCache = null;
        double yf = E.YearFrac(st.Turn);
        foreach (var s in D.RealAirlines) if (!st.Spawned.Contains(s.Name) && s.Year <= yf) Found(st, s);
        var active = st.Airlines.Where(a => !a.Player && a.Status == "active").ToList();
        if (active.Count < D.MaxActive && Rand() < StartupRate(yf)) SpawnStartup(st);
        foreach (var al in active)
        {
            if (al.Ai != null && al.Ai.Next <= st.Turn && !al.OwnerControlled)
            {
                try { Review(st, al, st.RevCache ??= new ReviewCache()); }
                catch (Exception e) { ReviewErrors.Add($"{al.Name}: {e.Message}"); }
                al.Ai.Next = st.Turn + 5 + (int)Math.Floor(Rand() * 4);
            }
            if (al.BankruptUntil is > 0 && st.Turn >= al.BankruptUntil)
            {
                if (al.Cash < 0) { E.AddNews(st, $"{al.Name} has shut down. Its aircraft are being sold off.", "bad", al.Id); E.Liquidate(st, al); }
                else { al.BankruptUntil = null; al.NegRun = 0; }
            }
        }
        // old leftovers out of memory
        foreach (var al in st.Airlines) if ((al.Status == "gone" || al.Status == "merged") && st.Turn - (al.Ended ?? 0) > 260) { al.History = new(); al.Last = null; }
    }

    /// <summary>Errors caught while an AI airline reviewed itself (the JS logs these to the console and carries on).</summary>
    public readonly List<string> ReviewErrors = new();

    public void Failing(GameState st, Airline al)
    {
        if (al.BankruptUntil is > 0) return;
        double yf = E.YearFrac(st.Turn);
        // pre-deregulation: a failing private airline is usually folded into a healthy one from the same country
        if (!E.Dereg(al, yf) && al.Kind != "flag" && Rand() < 0.6)
        {
            string nat = E.Nationality(al, yf);
            var buyer = JsSort.Sort(E.ActiveAirlines(st).Where(x => x != al && !x.Player && !(x.Owner is > 0) && x.Kind != "lcc" && E.Nationality(x, yf) == nat &&
                x.Cash > Math.Max(0, E.Price(st, al)) && SumLast(x.History, 13, h => h.Profit) > 0).ToList(), (a, b) => b.Fleet.Count - a.Fleet.Count).FirstOrDefault();
            if (buyer != null)
            {
                buyer.Cash -= Math.Max(0, E.Price(st, al)); Engine.Ledger(buyer, "acquisitions", -Math.Max(0, E.Price(st, al))); E.Merge(st, buyer, al);
                E.AddNews(st, $"{al.Name}, deep in debt, merges into {buyer.Name}.", "info", buyer.Id); return;
            }
        }
        if (al.Kind == "flag" && (yf < 1990 || al.Bailouts < 3))
        {
            double rev = SumLast(al.History, 26, h => h.Revenue);
            if (E.Classic)
            {
                double aid0 = Math.Max(5e6 * E.WageFactor(al, yf), 0.3 * rev) - Math.Min(0, al.Cash);
                al.Cash += aid0; Engine.Ledger(al, "bailout", aid0); al.Bailouts++; al.NegRun = 0; al.Brand = Math.Max(0, al.Brand - 3);
                E.AddNews(st, $"The government rescues {al.Name} with fresh money.", "bad", al.Id);
                return;
            }
            // new rules: the state clears the debt and pays for a year of running, and the airline must cut its losing routes;
            // the rescue makes the news once in a while, smaller top-ups in between are a quiet subsidy
            double cost = SumLast(al.History, 26, h => h.Costs);
            double aid = Math.Max(5e6 * E.WageFactor(al, yf), 0.5 * Math.Max(rev, cost)) - Math.Min(0, al.Cash);
            al.Cash += aid; Engine.Ledger(al, "bailout", aid); al.NegRun = 0;
            al.Ai.Shrink = st.Turn + 26;
            if (st.Turn - al.LastRescue >= 26 * 5)
            {
                al.Bailouts++; al.LastRescue = st.Turn; al.Brand = Math.Max(0, al.Brand - 3);
                E.AddNews(st, $"The government rescues {al.Name} with fresh money.", "bad", al.Id);
            }
            return;
        }
        // private airlines can go back to their investors before they go under
        int recapMax = al.Real ? 2 : 1;
        if (al.Recaps < recapMax && Rand() < (al.Real ? 0.8 : 0.45))
        {
            double rev = SumLast(al.History, 26, h => h.Revenue);
            double aid = Math.Max(4e6 * E.WageFactor(al, yf), 0.25 * rev) - Math.Min(0, al.Cash);
            al.Cash += aid; Engine.Ledger(al, "bailout", aid); al.Recaps++; al.NegRun = 0;
            al.Ai.Shrink = st.Turn + 26;
            E.AddNews(st, $"{al.Name} raises new money from its investors after heavy losses.", "bad", al.Id);
            return;
        }
        al.BankruptUntil = st.Turn + 8; al.NegRun = 0;
        E.AddNews(st, $"{al.Name} is bankrupt and up for sale. It shuts down in about four months unless someone buys it.", "bad", al.Id);
    }
}
