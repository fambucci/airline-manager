using System;
using System.Collections.Generic;
using System.Linq;

namespace AirlineManager.Sim;

public sealed partial class Engine
{
    // ---------- aircraft ----------
    public double UnitOf(string k) => k == "F" ? D.UnitF : k == "J" ? D.UnitJ : D.UnitY;
    public double CfgUnits(Cfg cfg) => cfg.F * D.UnitF + cfg.J * D.UnitJ + cfg.Y;
    public static double CfgSeats(Cfg cfg) => cfg.F + cfg.J + cfg.Y;
    public Cfg DefaultCfg(string type, double yf, string style = null)
    {
        var a = ACI[type];
        if (a.Seats < 60 || style == "lcc") return new Cfg(0, 0, style == "lcc" ? Math.Floor(a.SeatsMax * 0.97) : a.Seats);
        double F = 0, J = 0;
        if (HasBusiness(yf)) { J = Round(a.Seats * (a.Cat == "WB" ? 0.12 : 0.08)); F = a.Cat == "WB" ? Round(a.Seats * 0.03) : 0; }
        else F = Round(a.Seats * 0.08);
        double Y = Math.Max(0, Math.Min(a.Seats - F - J, Math.Floor(a.SeatsMax - F * D.UnitF - J * D.UnitJ)));
        return new Cfg(F, J, Y);
    }
    public double CabUnits(string type, Cab cab) => ACI[type].SeatsMax * D.CabinPitch[(int)(cab != null ? cab.Pitch : 1)].F;
    public string ValidCfg(string type, Cfg cfg, double yf, Cab cab)
    {
        if (cfg.F < 0 || cfg.J < 0 || cfg.Y < 0) return "Seat counts can't be negative";
        if (cfg.J > 0 && !HasBusiness(yf)) return "Business class doesn't exist yet (from 1978)";
        if (CfgUnits(cfg) > CabUnits(type, cab) + 0.01) return "Too many seats for the cabin";
        if (CfgSeats(cfg) < 1) return "At least one seat";
        return null;
    }
    public List<(string a, string b, double d)> Legs(Route r)
    {
        string key = r.A + (r.Stops.Count > 0 ? string.Concat(r.Stops) : "") + r.B;
        if (r.LegsKey == key) return r.LegsCache;
        var pts = new List<string> { r.A }; pts.AddRange(r.Stops); pts.Add(r.B);
        var outl = new List<(string, string, double)>();
        for (int i = 0; i < pts.Count - 1; i++) outl.Add((pts[i], pts[i + 1], Dist(pts[i], pts[i + 1])));
        r.LegsKey = key; r.LegsCache = outl;
        return outl;
    }
    public double RouteDist(Route r) { double s = 0; foreach (var l in Legs(r)) s += l.d; return s; }
    public double BlockMin(string type, Route r)
    {
        double s = 0, sp = ACI[type].Speed;
        foreach (var l in Legs(r)) s = s + 60 * l.d / sp + 25;
        return Round(s + r.Stops.Count * 40);
    }
    public double TurnMin(string type, Airline al, string city) =>
        Math.Max(20, ACI[type].Turn - (al != null && city != null && Amen(al, city).Get("ground") ? 10 : 0));
    public bool RangeOk(string type, Route r) => Legs(r).All(l => l.d <= ACI[type].Range);

    // ---------- cabin products, fixed when the aircraft is bought ----------
    List<CabinOption> CabinList(string k) => k == "pitch" ? D.CabinPitch : k == "seat" ? D.CabinSeat : D.CabinIfe;
    public int BestCab(string k, double yf)
    {
        var L = CabinList(k); int i = 0;
        for (int j = 0; j < L.Count; j++) if (L[j].From == null || L[j].From <= yf) i = j;
        return i;
    }
    public Cab DefaultCab(double yf, string kind) => new()
    {
        Pitch = kind == "lcc" ? 0 : 1, Seat = Math.Max(0, BestCab("seat", yf) - (kind == "flag" ? 0 : 1)), Ife = Math.Max(0, BestCab("ife", yf) - 1),
    };
    public double CabinCost(Cfg cfg, Cab cab)
    {
        if (cab == null) return 0;
        return (cfg.F + cfg.J) * D.CabinSeat[(int)cab.Seat].Cost + CfgSeats(cfg) * D.CabinIfe[(int)cab.Ife].Cost;
    }
    // how a cabin compares with what passengers expect in that year (0 = way behind, 1 = the best on offer)
    public double CabScore(string k, double lvl, double yf) { int b = BestCab(k, yf); return b != 0 ? Clamp(lvl / b, 0, 1.2) : 1; }
    double CabComfort(Plane p, double blk, double yf)
    {
        var cab = p?.Cab; if (cab == null) return 1;
        double w = Clamp(blk / 300, 0.25, 1);
        return 1 + D.CabinPitch[(int)cab.Pitch].C + 0.14 * (CabScore("ife", cab.Ife, yf) - 0.6) * w;
    }
    double SeatF(Plane p, double blk, double yf)
    {
        var cab = p?.Cab; if (cab == null) return 1;
        double w = Clamp(blk / 360, 0.2, 1);
        return 1 + 0.25 * (CabScore("seat", cab.Seat, yf) - 0.6) * w;
    }

    // ---------- on-board service, chosen per route ----------
    public string SvcName(string k, int i, double yf) => k switch
    {
        "meal" => new[] { "No food", yf < 1975 ? "Sandwiches and biscuits" : "Snack box", yf < 1965 ? "Hot meal from the galley" : yf < 1990 ? "Hot meal on a tray" : "Hot meal",
            yf < 1970 ? "Silver service, carved at the seat" : yf < 1995 ? "Multi-course dining" : "Chef-designed menus" }[i],
        "drink" => new[] { yf < 1980 ? "Water only" : "Drinks to buy", "Free soft drinks, tea and coffee", yf < 1970 ? "Free cocktails, wine and champagne" : "Free bar" }[i],
        _ => new[] { "None", "Blankets and pillows", yf < 1985 ? "Amenity kits and newspapers" : "Amenity kits and headphones", "Pyjamas, turndown and lounge access" }[i],
    };
    // what passengers expect on a flight of this length in this era
    public (double meal, double drink, double extra) SvcExpect(double blk, double yf)
    {
        double reg = yf < 1979 ? 0.5 : yf > 2002 && blk < 180 ? -0.6 : 0;
        return (Clamp((blk < 75 ? 0.3 : blk < 180 ? 1.1 : blk < 420 ? 2 : 2.4) + reg, 0, 3), Clamp((blk < 90 ? 0.8 : 1.2) + reg, 0, 2), Clamp(blk < 240 ? 0.3 : blk < 480 ? 1 : 1.6, 0, 3));
    }
    public double SvcValue(ServiceLevels svc, double blk, double yf)
    {
        if (svc == null) return 0;
        var e = SvcExpect(blk, yf);
        return Clamp(0.06 * (svc.Meal - e.meal) + 0.045 * (svc.Drink - e.drink) + 0.03 * (svc.Extra - e.extra), -0.18, 0.12);
    }
    public ServiceLevels DefaultSvc(double blk, double yf)
    {
        var e = SvcExpect(blk, yf);
        return new ServiceLevels { Meal = (int)Round(e.meal - 0.2), Drink = (int)Round(e.drink - 0.2), Extra = (int)Math.Min(Round(e.extra), yf < 1965 ? 1 : yf < 1995 ? 2 : 3) };
    }
    static readonly HashSet<string> OldTypes = new() { "Douglas DC-3/C-47", "Curtiss C-46 Commando", "Douglas DC-4/C-54", "Vickers Viking", "Ilyushin Il-12", "Ilyushin Il-14", "de Havilland Heron" };
    public double Comfort(string type, double yf, double cond = 85)
    {
        var a = ACI[type];
        double c = 1 - 0.022 * Math.Max(0, yf - a.Entry - 8);
        if (OldTypes.Contains(type)) c *= 0.85;
        if (a.Cat == "WB") c *= 1.05;
        c *= 0.8 + 0.2 * cond / 100;
        return Clamp(c, 0.5, 1.1);
    }
    public double NewPrice(string type) { var a = ACI[type]; return a.Price * Cpi2025 / CpiYear(Clamp(a.Entry, 1945, 2025)); }
    public double AircraftValue(string type, double age, double yf, double cond = 85)
    {
        var a = ACI[type];
        double v = NewPrice(type) * Pow(0.93, age) * (0.55 + 0.45 * cond / 100) / 0.95;
        if (yf > a.End + 3) v *= Pow(0.88, yf - a.End - 3);
        if (a.Market == "X") v *= 0.9;
        return Math.Max(v, NewPrice(type) * 0.03);
    }
    public Check Orderable(Airline al, string type, int turn)
    {
        double yf = YearFrac(turn); var a = ACI[type];
        if (a.Market == "X") return Check.No("Only available used (war surplus)");
        if (yf < a.Entry - 1) return Check.No($"Orders open in {a.Entry - 1}");
        if (yf >= a.End + 1) return Check.No("Out of production");
        return BlocAllows(al, type, turn);
    }
    public Check BlocAllows(Airline al, string type, int turn) => BlocAllowsHome(al.Home, type, turn);
    public Check BlocAllowsHome(string home, string type, int turn)
    {
        double yf = YearFrac(turn); var a = ACI[type]; string b = HomeBloc(home, yf), nat = NationalityOfHome(home, yf);
        bool west = a.Market == "W" || a.Market == "X";
        if (west && nat == "Iran" && yf >= 1979.1) return Check.No("Sanctions: Iran can't buy Western aircraft");
        if (west && (nat == "Russia" || nat == "Belarus") && yf >= 2022.15) return Check.No("Sanctions: no Western aircraft for Russian airlines");
        if (yf >= 1991) return Check.Yes;
        if (b == "W" && !west) return Check.No("Western-bloc airlines can't buy Soviet or Chinese aircraft until 1991");
        if (b == "S" && west && !(a.Market == "X" && yf < 1950)) return Check.No("Soviet-bloc airlines can only buy Soviet aircraft until 1991");
        if (b == "C" && west && yf < 1971) return Check.No("China buys Soviet aircraft until the early 1970s");
        return Check.Yes;
    }
    public static double BulkDiscount(double q) => q < 10 ? 0 : Math.Min(0.3, 0.04 + 0.065 * JsMath.Log(q / 10 + 1) / JsMath.Log(2) - 0.065);
    public double ProdPerTurn(string type) { var a = ACI[type]; double yrs = Math.Max(1, Math.Min(a.End, 2026) - a.Entry + 1); return a.Built / yrs / 26; }

    public sealed class DeliveryPlan { public int First, Last; public double PerTurn, BacklogYears; public List<(int t, int n)> Sched; }
    public DeliveryPlan DeliveryPlanOf(string type, double qty, int turn, GameState st)
    {
        var a = ACI[type]; double yf = YearFrac(turn), R = ProdPerTurn(type);
        double backlogYears = 0.8;
        if (a.End - yf < 2) backlogYears = 0.25;
        else if (a.Entry >= 2010 && a.End > 2026) backlogYears = 3;
        else if (yf - a.Entry < 3) backlogYears = 1.5;
        if (a.Cat == "WB" && a.Entry >= 2005) backlogYears += 0.5;
        // other airlines' orders for the same type lengthen the queue
        if (st != null)
        {
            double queued = 0;
            foreach (var al in st.Airlines) { double x = 0; foreach (var o in al.Orders) if (o.Type == type) x = x + o.Qty - o.Delivered; queued += x; }
            backlogYears += queued / Math.Max(1, R * 26) * 0.5;
        }
        bool pre = yf < a.Entry;
        int first = pre ? Math.Max(TurnOfDate($"{a.Entry}-03-01"), turn + 2) : turn + 8 + (int)Round(26 * backlogYears);
        double rate = Math.Max(0.15, R * Clamp(0.04 + qty / (qty + R * 40), 0.04, 0.5));
        var sched = new List<(int, int)>(); double acc = 0, left = qty; int t = first;
        while (left > 0)
        {
            acc += rate;
            double n = Math.Min(left, Math.Floor(acc + 1e-9));
            if (n > 0 || t == first) { double k = Math.Max(n, t == first ? 1 : 0); sched.Add((t, (int)k)); left -= k; acc -= k; }
            t++;
        }
        return new DeliveryPlan { First = first, Last = sched[^1].Item1, PerTurn = rate, Sched = sched, BacklogYears = backlogYears };
    }

    // ---------- airlines ----------
    public Airline NewAirline(GameState st, Action<Airline> init)
    {
        var al = new Airline { Id = st.NextAl++, Founded = st.Turn, Since = YearFrac(st.Turn) };
        init?.Invoke(al);
        if (al.Home != null)
        {
            if (!Truthy(al.Hubs.Get(al.Home))) al.Hubs[al.Home] = "hub";
            if (!al.Offices.Contains(al.Home)) al.Offices.Add(al.Home);
        }
        st.Airlines.Add(al);
        return al;
    }
    public Airline Me(GameState st) => st.Airlines.FirstOrDefault(a => a.Player);
    public Airline Al(GameState st, int id) => st.Airlines.FirstOrDefault(a => a.Id == id);
    public List<Airline> ActiveAirlines(GameState st) => st.Airlines.Where(a => a.Status == "active").ToList();
    public static void Ledger(Airline al, string k, double v) => al.Flow[k] = al.Flow.Get(k) + v;
    public OrderedMap<string, bool> Amen(Airline al, string city)
    {
        var m = al.Amenities.Get(city);
        if (m == null) { m = new OrderedMap<string, bool>(); al.Amenities[city] = m; }
        return m;
    }

    public void AddNews(GameState st, string text, string kind = "info", int? alId = null)
    {
        st.News.Insert(0, new NewsItem { Turn = st.Turn, Text = text, Kind = kind, Al = alId });
        if (st.News.Count > 500) st.News.RemoveRange(500, st.News.Count - 500);
    }
    public int Nid(GameState st) => st.NextId++;
    public Plane AddPlane(GameState st, Airline al, Plane p)
    {
        p.Id = Nid(st);
        p.Name = Registration(st, al, p.Id); al.ShipNo++;
        if (p.Cab == null) p.Cab = DefaultCab(Math.Min(YearFrac(st.Turn), p.Built + 1), al.Kind);
        al.Fleet.Add(p);
        return p;
    }

    /// <summary>A registration mark in the style of the airline's country, e.g. G-AHJK, N123PA, PH-TBC.
    /// Made from the aircraft's unique id, so it never uses the random numbers and is unique within each country.</summary>
    public string Registration(GameState st, Airline al, int id)
    {
        double yf = YearFrac(st.Turn);
        string country = NationalityOfHome(al.Home, yf);
        if (!D.Registrations.TryGetValue(country, out var rows) && !D.Registrations.TryGetValue("default", out rows))
            return "Ship " + al.ShipNo;
        var (_, prefix, style) = rows.FirstOrDefault(r => yf < r.until);
        if (prefix == null) (_, prefix, style) = rows[^1];
        string Letters(int n) { int m = (int)Math.Pow(26, n); long v = (long)id * 7919 % m; var c = new char[n]; for (int i = n - 1; i >= 0; i--) { c[i] = (char)('A' + v % 26); v /= 26; } return new string(c); }
        string Digits(int n) { int m = (int)Math.Pow(10, n); long v = (long)id * 7919 % m; if (v < m / 10) v += m / 10; return v.ToString(); }
        if (style == "us")
        {
            string code = (Truthy(al.Code) ? al.Code : new string(al.Name.Where(char.IsLetter).Take(2).ToArray())).ToUpperInvariant();
            if (code.Length < 2) code = (code + "XX")[..2];
            return prefix + (100 + id % 900) + code[..2];
        }
        return style switch { "letters2" => prefix + Letters(2), "letters3" => prefix + Letters(3), "digits4" => prefix + Digits(4), "digits5" => prefix + Digits(5), _ => prefix + Letters(4) };
    }

    // ---------- flights and rotations ----------
    public static double RouteFreq(Route r) { double s = 0; foreach (var f in r.Flights) { double x = 0; foreach (var d in f.Days) x += d; s += x; } return s; }
    public Plane PlaneById(Airline al, int id)
    {
        if (al.PlaneMapList != al.Fleet || al.PlaneMapCount != al.Fleet.Count)
        {
            var m = new Dictionary<int, Plane>(); foreach (var p in al.Fleet) m[p.Id] = p;
            al.PlaneMap = m; al.PlaneMapList = al.Fleet; al.PlaneMapCount = al.Fleet.Count;
        }
        return al.PlaneMap.TryGetValue(id, out var pl) ? pl : null;
    }
    Trip TripOf(Airline al, Route r, double t, double? rt, int d, Plane p)
    {
        string type = p.Type; double blk = BlockMin(type, r), tnB = TurnMin(type, al, r.B), tnA = TurnMin(type, al, r.A);
        double dep = Wmod(d * 1440 + t - Tz(r.A) * 60), arrB = dep + blk;
        double retDep = arrB + tnB;
        if (rt != null) { double loc = Wmod(retDep + Tz(r.B) * 60) % 1440; retDep += ((rt.Value - loc) % 1440 + 1440) % 1440; } // wait for the chosen departure time
        double arrA = retDep + blk;
        return new Trip
        {
            Route = r.Id, A = r.A, B = r.B, Plane = p.Id, Type = type, Cfg = p.Cfg, Day = d, TLocal = t, Dep = dep, ArrB = arrB, RetDep = retDep, ArrA = arrA,
            End = arrA + tnA, Blk = blk, RetDay = (int)Math.Floor(Wmod(retDep + Tz(r.B) * 60) / 1440), RetLocal = Wmod(retDep + Tz(r.B) * 60) % 1440,
            ArrLocal = Wmod(arrB + Tz(r.B) * 60) % 1440, ArrALocal = Wmod(arrA + Tz(r.A) * 60) % 1440,
        };
    }
    // a route's week of trips, cached until its flights, stops, aircraft or ground handling change
    public List<Trip> Trips(Airline al, Route r)
    {
        var am = al.Amenities;
        var sb = new System.Text.StringBuilder();
        sb.Append(r.A).Append(r.B).Append(string.Concat(r.Stops));
        var amA = am.Get(r.A); if (amA != null && amA.Get("ground")) sb.Append('g');
        var amB = am.Get(r.B); if (amB != null && amB.Get("ground")) sb.Append('h');
        foreach (var f in r.Flights)
        {
            var p = PlaneById(al, f.Plane);
            sb.Append('|').Append(f.Plane).Append(p != null ? p.Type : "-").Append(f.T.ToString("R")).Append('r').Append(f.Rt?.ToString("R") ?? "");
            foreach (var x in f.Days) sb.Append(x);
        }
        string sig = sb.ToString();
        if (r.TripSig == sig) return r.TripCache;
        var outl = new List<Trip>();
        foreach (var f in r.Flights)
        {
            var p = PlaneById(al, f.Plane); if (p == null) continue;
            for (int d = 0; d < 7; d++) if (f.Days[d] != 0) outl.Add(TripOf(al, r, f.T, f.Rt, d, p));
        }
        r.TripCache = outl; r.TripSig = sig;
        return outl;
    }
    public Dictionary<int, List<Trip>> PlaneTrips(Airline al, List<Route> routes = null)
    {
        routes ??= al.Routes;
        var m = new Dictionary<int, List<Trip>>();
        foreach (var p in al.Fleet) m[p.Id] = new List<Trip>();
        foreach (var r in routes) foreach (var t in Trips(al, r)) { if (!m.TryGetValue(t.Plane, out var l)) m[t.Plane] = l = new List<Trip>(); l.Add(t); }
        return m;
    }
    static void PushTrip(Dictionary<int, List<Trip>> pt, int id, Trip tr) { if (!pt.TryGetValue(id, out var l)) pt[id] = l = new List<Trip>(); l.Add(tr); }
    static bool ClashIv(List<(double a, double b)> ivs, double s, double e)
    {
        foreach (var (a, b) in ivs) foreach (var k in new[] { -WEEK, 0, WEEK }) if (s < b + k && a + k < e) return true;
        return false;
    }
    // airport departures by hour of the week (local), all airlines
    public Dictionary<string, short[]> SlotUse(GameState st, Route skipRoute = null)
    {
        var use = new Dictionary<string, short[]>();
        void Add(string city, double utcMin) { double loc = Wmod(utcMin + Tz(city) * 60); int h = (int)Math.Floor(loc / 60); UseArr(use, city)[h]++; }
        foreach (var al in st.Airlines)
        {
            if (al.Status != "active") continue;
            foreach (var r in al.Routes) { if (skipRoute != null && r == skipRoute) continue; foreach (var t in Trips(al, r)) { Add(r.A, t.Dep); Add(r.B, t.RetDep); } }
        }
        return use;
    }
    static short[] UseArr(Dictionary<string, short[]> use, string city) { if (!use.TryGetValue(city, out var u)) use[city] = u = new short[168]; return u; }
    public double SlotCap(GameState st, Airline al, string city) => D.HourlyCapacity[(int)Airport(st, city).Level] + (al != null && Amen(al, city).Get("terminal") ? 3 : 0);

    public sealed class FitCtx
    {
        public Dictionary<int, List<Trip>> Pt;
        public List<Route> Routes;
        public Dictionary<string, short[]> Use;
        public bool Slots = true;
        public double? Rt;
        public Func<Trip, bool> Ignore;
    }
    /// <summary>Can this aircraft fly this route at this time on this day? Returns why not, or null. E.fits</summary>
    public string Fits(GameState st, Airline al, Plane p, Route r, double t, int day, FitCtx ctx = null)
    {
        ctx ??= new FitCtx();
        if (!RangeOk(p.Type, r)) return $"Out of range ({Round(ACI[p.Type].Range)} km)";
        double leg = MaxLeg(r);
        foreach (var id in RoutePoints(r)) { var u = CanUseAirport(st, id, p.Type, leg); if (!u.Ok) return u.Why; }
        var pts = ctx.Pt ?? PlaneTrips(al, ctx.Routes ?? al.Routes);
        var mine = (pts.TryGetValue(p.Id, out var l) ? l : new List<Trip>()).Where(x => !(ctx.Ignore != null && ctx.Ignore(x))).ToList();
        var bases = new List<string>(); foreach (var x in mine) if (!bases.Contains(x.A)) bases.Add(x.A);
        if (Truthy(p.Base) && p.Base != r.A) return $"Based at {CI[p.Base].Name}";
        if (bases.Count > 0 && !bases.Contains(r.A)) return $"Based at {CI[bases[0]].Name}";
        var tr = TripOf(al, r, t, ctx.Rt, day, p);
        if (ClashIv(mine.Select(x => (x.Dep, x.End)).ToList(), tr.Dep, tr.End)) return "Aircraft busy";
        if (ctx.Slots)
        {
            var use = ctx.Use ?? SlotUse(st);
            int hA = (int)Math.Floor(Wmod(tr.Dep + Tz(r.A) * 60) / 60), hB = (int)Math.Floor(Wmod(tr.RetDep + Tz(r.B) * 60) / 60);
            if ((use.TryGetValue(r.A, out var ua) ? ua[hA] : 0) >= SlotCap(st, al, r.A)) return $"{CI[r.A].Name} is full at {hA % 24:D2}:00";
            if ((use.TryGetValue(r.B, out var ub) ? ub[hB] : 0) >= SlotCap(st, al, r.B)) return $"{CI[r.B].Name} is full at {hB % 24:D2}:00";
        }
        return null;
    }
    public static List<string> RoutePoints(Route r) { var l = new List<string> { r.A }; l.AddRange(r.Stops); l.Add(r.B); return l; }
    void CountSlots(Dictionary<string, short[]> use, Route r, Trip tr)
    {
        int a = (int)Math.Floor(Wmod(tr.Dep + Tz(r.A) * 60) / 60), b = (int)Math.Floor(Wmod(tr.RetDep + Tz(r.B) * 60) / 60);
        UseArr(use, r.A)[a]++; UseArr(use, r.B)[b]++;
    }

    public sealed class CompiledSched { public List<Flight> Flights; public List<(int svc, int day, string why)> Missing; }
    // Timetables: each departure is given to the first aircraft in the pool that can fly it. E.compileSched
    public CompiledSched CompileSched(GameState st, Airline al, Route r)
    {
        var routes = al.Routes.Where(x => x.Id != r.Id).ToList();
        var draft = r.JsonCopy(); draft.Id = r.Id != 0 ? r.Id : -1; draft.Flights = new List<Flight>();
        var pt = PlaneTrips(al, routes); var use = SlotUse(st, al.Routes.FirstOrDefault(x => x.Id == r.Id));
        var outm = new OrderedMap<string, Flight>(); var missing = new List<(int, int, string)>();
        var routes2 = routes.Concat(new[] { draft }).ToList();
        for (int si = 0; si < (r.Sched?.Count ?? 0); si++)
        {
            var sv = r.Sched[si];
            for (int d = 0; d < 7; d++)
            {
                if (sv.Days[d] == 0) continue;
                bool done = false; string why = "no aircraft chosen";
                foreach (var pid in sv.Planes)
                {
                    var p = PlaneById(al, pid); if (p == null) continue;
                    var w = Fits(st, al, p, draft, sv.T, d, new FitCtx { Pt = pt, Use = use, Routes = routes2, Rt = sv.Rt });
                    if (w != null) { why = $"{p.Name}: {w}"; continue; }
                    var tr = TripOf(al, draft, sv.T, sv.Rt, d, p); PushTrip(pt, p.Id, tr);
                    CountSlots(use, r, tr);
                    string key = pid + "|" + sv.T.ToString("R") + "|" + (sv.Rt?.ToString("R") ?? "");
                    if (!outm.ContainsKey(key)) outm[key] = new Flight { Plane = pid, T = sv.T, Rt = sv.Rt, Days = new int[7], Svc = si };
                    outm[key].Days[d] = 1; done = true; break;
                }
                if (!done) missing.Add((si, d, why));
            }
        }
        return new CompiledSched { Flights = outm.Values.ToList(), Missing = missing };
    }
    // turn an old route's flights back into services for the timetable editor
    public List<SchedSlot> SchedOf(Route r)
    {
        if (r.Sched != null) return r.Sched;
        var m = new OrderedMap<string, SchedSlot>();
        foreach (var f in r.Flights)
        {
            string k = f.T.ToString("R") + "|" + (f.Rt?.ToString("R") ?? "");
            if (!m.ContainsKey(k)) m[k] = new SchedSlot { T = f.T, Rt = f.Rt, Days = new int[7] };
            var s = m[k]; for (int i = 0; i < 7; i++) if (f.Days[i] != 0) s.Days[i] = 1;
            if (!s.Planes.Contains(f.Plane)) s.Planes.Add(f.Plane);
        }
        return JsSort.Sort(m.Values.ToList(), (a, b) => a.T - b.T);
    }
    // place flights automatically (rivals): times in order of preference. E.autoSchedule
    internal int AutoSchedule(GameState st, Airline al, Route r, double perDay, List<Plane> planes, int[] days, ReviewCache cache)
    {
        days ??= new[] { 1, 1, 1, 1, 1, 1, 1 };
        cache ??= new ReviewCache();
        var use = cache.Use ??= SlotUse(st);
        var routes = al.Routes.Contains(r) ? al.Routes : al.Routes.Concat(new[] { r }).ToList();
        var pt = PlaneTrips(al, routes);
        int placed = 0;
        var PT = D.PreferredTimes;
        double[] shifts = { 0, 30, -30, 60, -60, 90 };
        for (int k = 0; k < perDay; k++)
        {
            var tries = PT.Skip(k).Concat(PT.Take(k)).ToList();
            bool done = false;
            foreach (var p in planes)
            {
                foreach (var t0 in tries)
                {
                    foreach (var sh in shifts)
                    {
                        if (done) break;
                        double t = ((t0 + sh) % 1440 + 1440) % 1440;
                        bool ok = true;
                        for (int d = 0; d < 7; d++) if (days[d] != 0 && Fits(st, al, p, r, t, d, new FitCtx { Use = use, Pt = pt, Routes = routes }) != null) { ok = false; break; }
                        if (ok)
                        {
                            r.Flights.Add(new Flight { Plane = p.Id, T = t, Days = (int[])days.Clone() });
                            if (!Truthy(p.Base)) p.Base = r.A;
                            placed++; done = true;
                            for (int d = 0; d < 7; d++) if (days[d] != 0) { var tr = TripOf(al, r, t, null, d, p); PushTrip(pt, p.Id, tr); CountSlots(use, r, tr); }
                        }
                    }
                }
                if (done) break;
            }
        }
        return placed;
    }
    public Dictionary<int, double> PlaneHours(Airline al)
    {
        var pt = PlaneTrips(al); var h = new Dictionary<int, double>();
        foreach (var kv in pt) { double s = 0; foreach (var t in kv.Value) s = s + 2 * t.Blk / 60; h[kv.Key] = s; }
        return h;
    }

    // ---------- airports ----------
    double StartLevel(City c, double yf)
    {
        double S = CityS(c, Math.Max(yf, c.Opens));
        double L = S >= 30 ? 4 : S >= 15 ? 3 : S >= 6 ? 2 : 1;
        if (c.IsTech) L = Math.Max(L, 3);
        return L;
    }
    public Airport Airport(GameState st, string id)
    {
        if (!st.Airports.TryGetValue(id, out var ap)) st.Airports[id] = ap = new Airport { Level = StartLevel(CI[id], YearFrac(st.Turn)), Up = 0, Hi = 0 };
        return ap;
    }
    // runways were lengthened through the jet age; big airports first, small strips lag behind; never longer than the real runway today
    public double Runway(GameState st, string id)
    {
        var ap = Airport(st, id); double real = CI[id].Rwy != 0 ? CI[id].Rwy : 9000;
        var factor = Classic ? D.LevelRunwayFactor : D.LevelRunwayFactorNew;
        return Round(Math.Max(Math.Min(real, 5000), Math.Min(real + 1500, D.EraRunway.At(YearFrac(st.Turn)) * factor[(int)ap.Level] * (ap.Level >= 3 ? 1.08 : 1))) / 100) * 100 + ap.RwyExtra;
    }
    /// <summary>Runway an aircraft needs: all of it at full range; on a shorter stage it is lighter and needs less (new rules).</summary>
    public double RunwayNeed(string type, double stageKm = -1)
    {
        var a = ACI[type];
        if (Classic || stageKm < 0) return a.Rwy;
        return Round(a.Rwy * (D.RunwayLoad + (1 - D.RunwayLoad) * Clamp(stageKm / Math.Max(1, a.Range), 0, 1)) / 100) * 100;
    }
    /// <summary>The longest leg of a route (km).</summary>
    public double MaxLeg(Route r) { var p = RoutePoints(r); double m = 0; for (int i = 0; i + 1 < p.Count; i++) m = Math.Max(m, Dist(p[i], p[i + 1])); return m; }
    public Check CanUseAirport(GameState st, string id, string type, double stageKm = -1)
    {
        var ap = Airport(st, id); var a = ACI[type];
        if (type.StartsWith("Airbus A380") && ap.Level < 4) return Check.No($"{CI[id].Name} needs level 4 for the A380");
        double need = RunwayNeed(type, stageKm);
        if (need > Runway(st, id)) return Check.No($"{CI[id].Name}'s runway ({Runway(st, id):N0} ft) is too short for the {a.Name} ({need:N0} ft needed)");
        return Check.Yes;
    }

    // ---------- runway extensions (paid by the player, new rules) ----------
    public double RunwayWorksCost(GameState st, Airline al, string id)
        => D.RunwayWorksCost * D.RunwayWorksFeet / 1000 * Clamp(Pow(CityGdp(CI[id], YearFrac(st.Turn)) / UsGdp(YearFrac(st.Turn)), 0.5), 0.3, 1.1);
    double CityGdp(City c, double yf) => c.G45 * Pow(c.G30 / c.G45, Clamp((yf - 1945) / 85, 0, 1));
    public string StartRunwayWorks(GameState st, Airline al, string id)
    {
        var ap = Airport(st, id);
        if (ap.WorksDone >= 0) return "A runway extension is already being built there";
        var c = CanServe(al, id, st.Turn); if (!c.Ok) return c.Why;
        double cost = RunwayWorksCost(st, al, id); if (al.Cash < cost) return "Not enough cash";
        al.Cash -= cost; Ledger(al, "runways", -cost);
        ap.WorksFeet = D.RunwayWorksFeet; ap.WorksDone = st.Turn + D.RunwayWorksTurns; ap.WorksBy = al.Id;
        if (al.Player) AddNews(st, $"Work begins on a longer runway at {CI[id].Name}: {D.RunwayWorksFeet:N0} ft more, ready in about {Math.Round(D.RunwayWorksTurns / 26.0 * 12)} months.", "info", al.Id);
        return null;
    }
    void FinishRunwayWorks(GameState st)
    {
        foreach (var (id, ap) in st.Airports)
            if (ap.WorksDone >= 0 && st.Turn >= ap.WorksDone)
            {
                ap.RwyExtra += ap.WorksFeet; ap.WorksDone = -1;
                AddNews(st, $"{CI[id].Name}'s longer runway opens: {Runway(st, id):N0} ft.", "good", ap.WorksBy >= 0 && Al(st, ap.WorksBy)?.Player == true ? ap.WorksBy : null);
                ap.WorksBy = -1; ap.WorksFeet = 0;
            }
    }

    // ---------- used market ----------
    public void RefreshUsed(GameState st)
    {
        double yf = YearFrac(st.Turn); _seed = JsMath.ToInt32(st.Seed + st.Turn * 7919.0);
        var meAl = Me(st); string meHome = meAl?.Home ?? "LHR";
        var pool = AC.Where(a => (yf >= a.Entry + 5 || a.Market == "X" || a.Id.Contains("C-54")) && yf <= Math.Min(a.End, 2026) + 25 && BlocAllowsHome(meHome, a.Id, st.Turn).Ok).ToList();
        int n = 18 + (int)Math.Floor(Rng() * 10);
        var list = new List<UsedListing>(); var flyers = new Dictionary<string, List<string>>();
        foreach (var al in ActiveAirlines(st))
            if (!al.Player) foreach (var t in al.Fleet.Select(p => p.Type).Distinct()) { if (!flyers.TryGetValue(t, out var fl)) flyers[t] = fl = new List<string>(); fl.Add(al.Name); }
        double Weight(AircraftType a) => Math.Sqrt(a.Built) * ((a.Market == "X" || a.Id.Contains("C-54")) && yf < 1952 ? 6 : 1);
        double tot = 0; foreach (var a in pool) tot += Weight(a);
        for (int i = 0; i < n && pool.Count > 0; i++)
        {
            double r = Rng() * tot; var a = pool[0];
            foreach (var x in pool) { r -= Weight(x); if (r <= 0) { a = x; break; } }
            bool surplus = a.Market == "X" || (a.Id.Contains("C-54") && yf < 1950);
            double maxAge = Math.Max(2, Math.Min(32, yf - a.Entry)), minAge = surplus ? 1 : Math.Min(maxAge, 6 + Rng() * 4);
            double age = Round(surplus ? 1 + Rng() * Math.Min(6, Math.Max(1, yf - 1941)) : minAge + Pow(Rng(), 0.6) * (maxAge - minAge));
            double cond = Round(Clamp(92 - age * 2 - Rng() * 25, 25, 95));
            double value = AircraftValue(a.Id, age, yf, cond) * (0.85 + Rng() * 0.25) * (surplus ? 1.4 : 1);
            flyers.TryGetValue(a.Id, out var ops);
            string seller;
            if (surplus && yf < 1952) seller = D.SurplusSellers[(int)Math.Floor(Rng() * D.SurplusSellers.Count)];
            else if (ops != null && Rng() < 0.65) seller = ops[(int)Math.Floor(Rng() * ops.Count)];
            else seller = D.UsedBrokers[(int)Math.Floor(Rng() * D.UsedBrokers.Count)];
            list.Add(new UsedListing { Id = Nid(st), Type = a.Id, Age = age, Cond = cond, Cfg = DefaultCfg(a.Id, Math.Max(a.Entry, yf - age)), Price = value, Seller = seller });
        }
        // aircraft from airlines that went bust
        if (st.Liquidated != null) list.AddRange(st.Liquidated);
        st.Liquidated = new List<UsedListing>();
        st.Used = JsSort.Sort(list, (x, y) => ACI[x.Type].Entry - ACI[y.Type].Entry); st.UsedTurn = st.Turn;
        st.Seed = JsMath.ToUint32(st.Seed * 1103515245.0 + 12345.0);
    }

    // ---------- actions (al = the acting airline); each returns an error message, or null when done ----------
    public string BuyUsed(GameState st, Airline al, int listingId)
    {
        var L = st.Used.FirstOrDefault(x => x.Id == listingId); if (L == null) return "That aircraft is no longer for sale";
        var chk = BlocAllows(al, L.Type, st.Turn); if (!chk.Ok) return chk.Why;
        if (al.Cash < L.Price) return "Not enough cash";
        al.Cash -= L.Price; Ledger(al, "buyAircraft", -L.Price);
        AddPlane(st, al, new Plane { Type = L.Type, Cfg = L.Cfg, Built = YearFrac(st.Turn) - L.Age, Owned = true, Value = L.Price, Cond = L.Cond });
        st.Used = st.Used.Where(x => x != L).ToList();
        return null;
    }
    public sealed class Quote { public double Unit, Now, PerTurnFirst, Total; public DeliveryPlan Dp; public List<OrderItem> Items; }
    public Quote OrderQuote(GameState st, Airline al, string type, double qty, string plan, Cfg cfg, Cab cab)
    {
        double yf = YearFrac(st.Turn); bool pre = yf < ACI[type].Entry;
        double unit = NewPrice(type) * (1 - BulkDiscount(qty)) * (pre ? 0.95 : 1) * (plan == "cash" ? 1 - D.CashDiscount : 1) + (cfg != null && cab != null ? CabinCost(cfg, cab) * (1 - BulkDiscount(qty)) : 0);
        var dp = DeliveryPlanOf(type, qty, st.Turn, st);
        double now = plan == "cash" ? unit * qty : unit * qty * D.Deposit;
        var items = new List<OrderItem>();
        foreach (var (t, n) in dp.Sched) for (int i = 0; i < n; i++) items.Add(new OrderItem { T = t, Left = plan == "cash" ? 0 : unit * (1 - D.Deposit) });
        double first = 0; foreach (var it in items) first += it.Left / Math.Max(1, it.T - st.Turn);
        return new Quote { Unit = unit, Now = now, PerTurnFirst = first, Dp = dp, Items = items, Total = unit * qty };
    }
    public string OrderAircraft(GameState st, Airline al, string type, Cfg cfg, double qty, string plan = "pdp", Cab cab = null)
    {
        var chk = Orderable(al, type, st.Turn); if (!chk.Ok) return chk.Why;
        double yf = YearFrac(st.Turn); var bad = ValidCfg(type, cfg, Math.Max(yf, ACI[type].Entry), cab); if (bad != null) return bad;
        qty = Math.Max(1, Math.Floor(qty));
        var q = OrderQuote(st, al, type, qty, plan, cfg, cab);
        if (al.Cash < q.Now) return plan == "cash" ? "Not enough cash to pay in full" : "Not enough cash for the deposit";
        al.Cash -= q.Now; Ledger(al, "aircraftPayments", -q.Now);
        al.Orders.Add(new Order { Id = Nid(st), Type = type, Cfg = cfg, Cab = cab, Qty = qty, Delivered = 0, Unit = q.Unit, Plan = plan, Items = q.Items, Paid = q.Now });
        (al.CfgPref ??= new())[type] = new CfgPref { Cfg = cfg.Clone(), Cab = cab?.Clone() };
        if (al.Player || al.Real) AddNews(st, $"{al.Name} ordered {qty} × {ACI[type].Name}.", "info", al.Id);
        return null;
    }
    public string CancelOrder(GameState st, Airline al, int id) { al.Orders = al.Orders.Where(o => o.Id != id).ToList(); return null; }
    /// <summary>Rent a turn. Classic: 0.9% of value a month (0.75% widebodies). New rules: lessors charge interest (prime rate plus a margin)
    /// and the aircraft's loss of value, which is faster for old aircraft; never less than the classic rate.</summary>
    public double LeaseRate(string type, double value, double age = 0, double yf = -1)
    {
        double classic = (ACI[type].Cat == "WB" ? 0.0075 : 0.009) * 12;
        if (Classic || yf < 0) return value * classic / 26;
        double year = PrimeRate(yf) + 0.025 + Math.Min(0.12, 0.045 + 0.0035 * age);
        if (ACI[type].Cat == "WB") year *= 0.9;
        return value * Math.Max(classic, year) / 26;
    }
    double LeaseDepositTurns => Classic ? 2 : 6.5;
    public sealed class LeaseOfferInfo { public string Type; public double Age, Value, PerTurn; }
    public LeaseOfferInfo LeaseOffer(GameState st, Airline al, string type)
    {
        double yf = YearFrac(st.Turn); var a = ACI[type];
        if (a.Market == "X") return null;
        if (yf < a.Entry || yf > Math.Min(a.End, 2026) + 12) return null;
        double age = yf <= a.End ? 0 : Round((yf - a.End) + 2);
        double value = AircraftValue(type, age, yf, age != 0 ? 80 : 100);
        return new LeaseOfferInfo { Type = type, Age = age, Value = value, PerTurn = LeaseRate(type, value, age, yf) };
    }
    public string LeaseAircraft(GameState st, Airline al, string type, Cfg cfg, double years, int qty = 1, Cab cab = null)
    {
        var chk = BlocAllows(al, type, st.Turn); if (!chk.Ok) return chk.Why;
        var off = LeaseOffer(st, al, type); if (off == null) return "No lessor offers this type now";
        var bad = ValidCfg(type, cfg, YearFrac(st.Turn), cab); if (bad != null) return bad;
        off.PerTurn += LeaseRate(type, CabinCost(cfg, cab), 0, YearFrac(st.Turn));
        (al.CfgPref ??= new())[type] = new CfgPref { Cfg = cfg.Clone(), Cab = cab?.Clone() };
        double dep = off.PerTurn * LeaseDepositTurns * qty; if (al.Cash < dep) return "Not enough cash for the security deposit";
        al.Cash -= dep; Ledger(al, "leaseDeposits", -dep);
        for (int i = 0; i < qty; i++)
            AddPlane(st, al, new Plane
            {
                Type = type, Cfg = cfg, Built = YearFrac(st.Turn) - off.Age, Owned = false, Value = off.Value, Cond = off.Age != 0 ? 80 : 100,
                Lease = new Lease { PerTurn = off.PerTurn, End = st.Turn + (int)(years * 26), Deposit = off.PerTurn * LeaseDepositTurns }, Cab = cab?.Clone(),
            });
        return null;
    }
    // extend a lease: the lessor charges today's rate for an aircraft of that age, a little below a fresh lease
    public double ExtendOffer(GameState st, Airline al, Plane p) { double yf = YearFrac(st.Turn); return LeaseRate(p.Type, AircraftValue(p.Type, yf - p.Built, yf, p.Cond) + CabinCost(p.Cfg, p.Cab), yf - p.Built, Classic ? -1 : yf) * 0.92; }
    public string ExtendLease(GameState st, Airline al, int planeId, double years)
    {
        var p = PlaneById(al, planeId); if (p == null || p.Owned) return "Not a leased aircraft";
        p.Lease.PerTurn = ExtendOffer(st, al, p); p.Lease.End = Math.Max(p.Lease.End, st.Turn) + (int)(years * 26); p.Lease.Due = false; p.Lease.Warned = 0;
        return null;
    }
    public void DropPlaneFlights(Airline al, int planeId)
    {
        foreach (var r in al.Routes)
        {
            r.Flights = r.Flights.Where(f => f.Plane != planeId).ToList();
            if (r.Sched != null) foreach (var sv in r.Sched) sv.Planes = sv.Planes.Where(x => x != planeId).ToList();
        }
        al.Routes = al.Routes.Where(r => r.Flights.Count > 0 || r.Keep).ToList();
    }
    public string Sell(GameState st, Airline al, int planeId)
    {
        var p = PlaneById(al, planeId); if (p == null) return "Not found";
        double yf = YearFrac(st.Turn);
        if (p.Owned)
        {
            double v = AircraftValue(p.Type, yf - p.Built, yf, p.Cond) * 0.88; al.Cash += v; Ledger(al, "sellAircraft", v);
            // other airlines' cast-offs show up on the used market, with the seller's name
            if (!al.Player && (st.Liquidated ??= new List<UsedListing>()).Count < 60)
                st.Liquidated.Add(new UsedListing { Id = Nid(st), Type = p.Type, Age = Round(yf - p.Built), Cond = Round(p.Cond), Cfg = p.Cfg, Price = v * 1.12, Seller = al.Name });
        }
        else { double left = Math.Max(0, p.Lease.End - st.Turn), pen = p.Lease.PerTurn * Math.Min(left, 6.5); al.Cash -= pen; Ledger(al, "leasePenalty", -pen); }
        al.Fleet = al.Fleet.Where(x => x != p).ToList();
        DropPlaneFlights(al, planeId);
        return null;
    }
    // put an unused aircraft on every flight an old one flies, at the same times
    public List<Plane> IdlePlanes(Airline al)
    {
        var busy = new HashSet<int>(); foreach (var r in al.Routes) foreach (var f in r.Flights) busy.Add(f.Plane);
        return al.Fleet.Where(p => !busy.Contains(p.Id)).ToList();
    }
    public string ReplacePlane(GameState st, Airline al, int oldId, int newId, bool sellOld = false)
    {
        Plane old = PlaneById(al, oldId), nw = PlaneById(al, newId);
        if (old == null || nw == null) return "Aircraft not found";
        if (!IdlePlanes(al).Contains(nw)) return $"{nw.Name} already flies other routes";
        var flown = al.Routes.Where(r => r.Flights.Any(f => f.Plane == oldId)).ToList();
        if (flown.Count == 0) return $"{old.Name} has no flights to hand over";
        foreach (var r in flown)
        {
            if (!RangeOk(nw.Type, r)) return $"{nw.Name} can't reach {CI[r.B].Name}: out of range";
            foreach (var id in RoutePoints(r)) { var u = CanUseAirport(st, id, nw.Type, MaxLeg(r)); if (!u.Ok) return u.Why; }
        }
        void Swap(int from, int to)
        {
            foreach (var r in flown)
            {
                foreach (var f in r.Flights) if (f.Plane == from) f.Plane = to;
                if (r.Sched != null) foreach (var sv in r.Sched) sv.Planes = sv.Planes.Select(x => x == from ? to : x).ToList();
            }
        }
        Swap(oldId, newId);
        var trips = JsSort.Sort((PlaneTrips(al).TryGetValue(newId, out var tl) ? tl : new List<Trip>()).Select(t => (dep: t.Dep, end: t.End)).ToList(), (a, b) => a.dep - b.dep);
        bool clash = false;
        for (int i = 1; i < trips.Count; i++) if (trips[i].dep < trips[i - 1].end) { clash = true; break; }
        if (!clash && trips.Count > 1 && trips[^1].end - WEEK > trips[0].dep) clash = true;
        if (clash) { Swap(newId, oldId); return $"{nw.Name} is slower, so these times would overlap. Move a flight first."; }
        nw.Base = old.Base; old.Base = null;
        if (sellOld) return Sell(st, al, oldId);
        return null;
    }
    public string Rename(GameState st, Airline al, int planeId, string name)
    {
        var p = PlaneById(al, planeId); if (p != null && !string.IsNullOrEmpty(name)) p.Name = name.Length > 24 ? name[..24] : name; return null;
    }
    public bool Foreign(GameState st, Airline al, string id) => Sovereign(id, YearFrac(st.Turn)) != Nationality(al, YearFrac(st.Turn));
    public double OfficeCost(GameState st, Airline al, string id) => 250000 * WageFactor(al, YearFrac(st.Turn)) * (Foreign(st, al, id) ? 1.8 : 1);
    public double HubCost(GameState st, Airline al, string kind, string id) => (kind == "hub" ? 4e6 : 1e6) * WageFactor(al, YearFrac(st.Turn)) * (id != null && Foreign(st, al, id) ? 1.6 : 1);
    public string OpenOffice(GameState st, Airline al, string id)
    {
        if (al.Offices.Contains(id)) return null;
        var c = CanServe(al, id, st.Turn); if (!c.Ok) return c.Why;
        double cost = OfficeCost(st, al, id); if (al.Cash < cost) return "Not enough cash";
        al.Cash -= cost; Ledger(al, "offices", -cost); al.Offices.Add(id); Airport(st, id);
        if (al.Player) AddNews(st, $"Opened an office at {CI[id].Name}.", "info", al.Id);
        return null;
    }
    public string CloseOffice(GameState st, Airline al, string id)
    {
        if (id == al.Home) return "You can't close your home base";
        if (al.Routes.Any(r => RoutePoints(r).Contains(id))) return "Close the routes that use it first";
        al.Offices = al.Offices.Where(x => x != id).ToList(); al.Hubs.Remove(id); return null;
    }
    public string SetHub(GameState st, Airline al, string id, string kind)
    {
        if (kind == null)
        {
            if (id == al.Home) return "Your home base is always a hub";
            if (al.Routes.Any(r => r.A == id)) return "Close or move the routes that start here first";
            al.Hubs.Remove(id); return null;
        }
        if (!al.Offices.Contains(id)) { var e = OpenOffice(st, al, id); if (e != null) return e; }
        if (al.Hubs.Get(id) == kind) return null;
        double cost = HubCost(st, al, kind, id);
        if (al.Cash < cost) return "Not enough cash";
        al.Cash -= cost; Ledger(al, "hubs", -cost); al.Hubs[id] = kind;
        if (al.Player) AddNews(st, $"{CI[id].Name} is now a {(kind == "hub" ? "hub" : "focus city")}.", "good", al.Id);
        return null;
    }
    public (double setup, double run) AmenCost(GameState st, Airline al, string k, string city)
    {
        var A = D.AmenityByKey[k]; double f = WageFactor(al, YearFrac(st.Turn)) * (Foreign(st, al, city) ? 1.4 : 1);
        return (A.Setup * f, A.Run * f);
    }
    public string SetAmenity(GameState st, Airline al, string city, string k, bool on)
    {
        if (!Truthy(al.Hubs.Get(city))) return "Only at hubs and focus cities";
        if (!D.AmenityByKey.TryGetValue(k, out var A)) return "Unknown";
        if (YearFrac(st.Turn) < A.From) return $"Available from {A.From}";
        var am = Amen(al, city);
        if (!on) { am[k] = false; return null; }
        if (am.Get(k)) return null;
        var c = AmenCost(st, al, k, city); if (al.Cash < c.setup) return "Not enough cash";
        al.Cash -= c.setup; Ledger(al, "amenities", -c.setup); am[k] = true; return null;
    }
    public List<string> SuggestStops(GameState st, Airline al, Route r, string type)
    {
        double R = ACI[type].Range; var outl = new List<string>();
        string cur = r.A;
        for (int i = 0; i < 4; i++)
        {
            if (Dist(cur, r.B) <= R) return outl;
            string best = null; double bd = double.PositiveInfinity;
            foreach (var c in C)
            {
                if (c.Id == cur || c.Id == r.B || outl.Contains(c.Id)) continue;
                double d1 = Dist(cur, c.Id); if (d1 > R || d1 < 200) continue;
                if (!CanServe(al, c.Id, st.Turn).Ok || !CanUseAirport(st, c.Id, type).Ok) continue;
                double score = Dist(c.Id, r.B) + 0.25 * d1 - (c.IsTech ? 300 : 0);
                if (score < bd) { bd = score; best = c.Id; }
            }
            if (best == null) return null;
            outl.Add(best); cur = best;
        }
        return Dist(cur, r.B) <= R ? outl : null;
    }
    public string CheckRoute(GameState st, Airline al, Route r)
    {
        if (!Truthy(al.Hubs.Get(r.A))) return "Routes must start at a hub or focus city";
        if (r.A == r.B) return "Pick two different cities";
        if (r.Stops.Count > 4) return "At most 4 fuel stops";
        foreach (var id in RoutePoints(r)) { var c = CanServe(al, id, st.Turn); if (!c.Ok) return c.Why; }
        if (Dist(r.A, r.B) < 120) return "Too close for air service";
        return null;
    }
    public List<string> NeedOffices(Airline al, Route r) => RoutePoints(r).Distinct().Where(id => !al.Offices.Contains(id)).ToList();

    /// <summary>Save a route; flights must each fit their aircraft and the airports. E.act.saveRoute</summary>
    public string SaveRoute(GameState st, Airline al, Route r, bool openOffices = false, bool trusted = false)
    {
        if (r.Sched != null)
        {
            var c = CompileSched(st, al, r);
            if (c.Missing.Count > 0) { var m = c.Missing[0]; return $"{DAYS[m.day]} {FmtTime(r.Sched[m.svc].T)}: {m.why}. Add another aircraft to that departure or change its time."; }
            r.Flights = c.Flights;
        }
        var err = CheckRoute(st, al, r); if (err != null) return err;
        string stopsKey = string.Join(",", r.Stops);
        var other = al.Routes.FirstOrDefault(x => x.Id != r.Id && ((x.A == r.A && x.B == r.B) || (x.A == r.B && x.B == r.A)) && string.Join(",", x.Stops) == stopsKey);
        if (other != null) return "You already fly this route with these stops; edit it instead";
        var need = NeedOffices(al, r);
        if (need.Count > 0)
        {
            if (!openOffices) return $"Open an office at {string.Join(", ", need.Select(i => CI[i].Name))} first";
            double cost = 0; foreach (var id in need) cost += OfficeCost(st, al, id);
            if (al.Cash < cost) return "Not enough cash for the new offices";
            foreach (var id in need) OpenOffice(st, al, id);
        }
        var copy = r.JsonCopy();
        copy.Flights = copy.Flights.Where(f => f.Days.Any(x => x != 0)).ToList();
        if (copy.Id == 0) { copy.Id = Nid(st); copy.Opened = st.Turn; }
        var others = al.Routes.Where(x => x.Id != r.Id).ToList();
        // the AI's own scheduler has already checked airport slots, so skip recounting them
        var use = trusted ? null : SlotUse(st, al.Routes.FirstOrDefault(x => x.Id == r.Id));
        var pt = PlaneTrips(al, others);
        foreach (var f in copy.Flights)
        {
            var p = PlaneById(al, f.Plane); if (p == null) return "An aircraft on this route is no longer in your fleet";
            for (int d = 0; d < 7; d++) if (f.Days[d] != 0)
                {
                    var why = Fits(st, al, p, copy, f.T, d, new FitCtx { Use = use, Pt = pt, Slots = use != null, Rt = f.Rt });
                    if (why != null) return $"{p.Name}, {DAYS[d]} {FmtTime(f.T)}: {why}";
                    var tr = TripOf(al, copy, f.T, f.Rt, d, p); PushTrip(pt, p.Id, tr);
                    if (use != null) CountSlots(use, copy, tr);
                }
            if (!Truthy(p.Base)) p.Base = copy.A;
        }
        al.Routes = JsSort.Sort(others.Concat(new[] { copy }).ToList(), (x, y) => x.Id - y.Id);
        st.PairIdx = null;
        return null;
    }
    public string CloseRoute(GameState st, Airline al, int id)
    {
        al.Routes = al.Routes.Where(r => r.Id != id).ToList();
        foreach (var p in al.Fleet) if (!al.Routes.Any(r => r.Flights.Any(f => f.Plane == p.Id))) p.Base = null;
        st.PairIdx = null; return null;
    }
    public OrderedMap<string, double> Departures(Airline al)
    {
        var dep = new OrderedMap<string, double>();
        foreach (var r in al.Routes) { double f = RouteFreq(r); foreach (var id in RoutePoints(r)) dep[id] = dep.Get(id) + f; }
        return dep;
    }
}
