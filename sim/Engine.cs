using System;
using System.Collections.Generic;
using System.Linq;

namespace AirlineManager.Sim;

/// <summary>
/// The simulation engine: a faithful C# port of the Beta 6 engine.js (demand, passenger choice, connections,
/// cargo and mail, shared aircraft time, costs, finance, events). All money is in 2025 US dollars ("base dollars").
/// Comments name the JS function each method comes from.
/// </summary>
public sealed partial class Engine
{
    public readonly GameData D;
    public readonly List<City> C;
    public readonly Dictionary<string, City> CI;
    public readonly List<AircraftType> AC;
    public readonly Dictionary<string, AircraftType> ACI;
    /// <summary>Math.random in the JS. Seed it to replay a game exactly.</summary>
    public JsRandom Rand;
    public readonly Rivals Rivals;
    public bool RivalsEnabled = true;

    public const double DAY = 86400000;
    public const int TURN_DAYS = 14;
    public static readonly double T0 = JsDate.Utc(1945, 0, 1);
    public static readonly int END_TURN = (int)Math.Floor((JsDate.Utc(2031, 0, 1) - T0) / DAY / TURN_DAYS);
    public const double WEEK = 10080;

    public Engine(GameData data, int randomSeed)
    {
        D = data;
        C = data.Cities; CI = data.CityById; AC = data.Aircraft; ACI = data.AircraftById;
        Rand = new JsRandom(randomSeed);
        _dist = new double[C.Count * C.Count];
        Array.Fill(_dist, double.NaN);
        foreach (var (a, b, y, s) in D.Diaspora)
        {
            AddDiaspora(a, b, y, s); AddDiaspora(b, a, y, s);
        }
        foreach (var e in D.Events) { e.T0 = TurnOfDate(e.Start); e.T1 = TurnOfDate(e.End); }
        foreach (var s in D.Scheduled) { s.T0 = TurnOfDate(s.Start); s.T1 = TurnOfDate(s.End); }
        _dayBiz = Norm7(D.DayBusinessRaw); _dayLeis = Norm7(D.DayLeisureRaw);
        Rivals = new Rivals(this);
    }

    void AddDiaspora(string a, string b, double y, double s)
    {
        if (!_diaspora.TryGetValue(a, out var l)) _diaspora[a] = l = new List<(string, double, double)>();
        l.Add((b, y, s));
    }

    // ---------- helpers ----------
    public static double Clamp(double x, double a, double b) => Math.Max(a, Math.Min(b, x));
    static double Pow(double x, double y) => JsMath.Pow(x, y);
    static double Exp(double x) => JsMath.Exp(x);
    static double Round(double x) => JsMath.Round(x);
    static bool Truthy(string s) => !string.IsNullOrEmpty(s);

    // ---------- time ----------
    public double DateOf(int turn) => T0 + (double)turn * TURN_DAYS * DAY;
    public double YearFrac(int turn)
    {
        double d = DateOf(turn); int y = JsDate.Year(d);
        return y + (d - JsDate.Utc(y, 0, 1)) / (365.25 * DAY);
    }
    public int TurnOfDate(string s) => (int)Math.Floor((JsDate.Parse(s) - T0) / DAY / TURN_DAYS);

    // ---------- money ----------
    double CpiYear(double y) => D.CpiByYear[(int)y];
    double Cpi(double yf)
    {
        double y = Math.Floor(yf);
        double a = CpiYear(Clamp(y, 1945, 2031)), b = CpiYear(Clamp(y + 1, 1945, 2031));
        return a + (b - a) * (yf - y);
    }
    public double Cpi2025 => D.CpiByYear[2025];
    public double Nominal(double bas, double yf) => bas * Cpi(yf) / Cpi2025;
    public double ToBase(double nom, double yf) => nom * Cpi2025 / Cpi(yf);
    public double Inflation(double yf) { double y = Clamp(Math.Floor(yf), 1946, 2031); return CpiYear(y) / CpiYear(y - 1) - 1; }
    public double FuelBase(double yf)
    {
        double nomYf = Math.Min(yf, 2026.99);
        double nom = D.Fuel.At(nomYf);
        return nom * Cpi2025 / Cpi(nomYf);
    }
    double UsGdp(double yf) => D.UsGdp.At(yf);
    double WageEra(double yf) => Pow(UsGdp(yf) / D.UsGdp.Exact(2025), 0.4);

    // engine.js rng(): the used-aircraft market's own seeded generator
    int _seed = 1;
    double Rng()
    {
        unchecked
        {
            _seed = _seed + 0x6D2B79F5;
            int t = _seed ^ (int)((uint)_seed >> 15);
            t = t * (1 | _seed);
            t = (t + (t ^ (int)((uint)t >> 7)) * (61 | t)) ^ t;
            return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
        }
    }

    // ---------- distance ----------
    const double R = 6371;
    readonly double[] _dist;
    public double Dist(string a, string b)
    {
        if (a == b) return 0;
        City A = CI[a], B = CI[b];
        int k = A.Index * C.Count + B.Index;
        double d = _dist[k];
        if (!double.IsNaN(d)) return d;
        // the JS caches by the pair, computed with the cities in key order
        if (string.CompareOrdinal(a, b) > 0) { var t = A; A = B; B = t; }
        double p = Math.PI / 180;
        double s1 = JsMath.Sin((B.Lat - A.Lat) * p / 2), s2 = JsMath.Sin((B.Lon - A.Lon) * p / 2);
        double h = s1 * s1 + JsMath.Cos(A.Lat * p) * JsMath.Cos(B.Lat * p) * (s2 * s2);
        d = 2 * R * JsMath.Asin(Math.Sqrt(h));
        _dist[k] = d; _dist[B.Index * C.Count + A.Index] = d;
        return d;
    }

    // ---------- geography and politics ----------
    public string Sovereign(string cityId, double yf)
    {
        var c = CI[cityId];
        if (!D.CitySovereign.TryGetValue(cityId, out var lst)) D.Sovereign.TryGetValue(c.Country, out lst);
        if (lst != null) foreach (var (until, s) in lst) if (yf < until) return s;
        return c.Country;
    }

    public string BlocOf(string sov, double yf)
    {
        if (sov == "Divided Berlin") return "B";
        if (D.SovietBloc.TryGetValue(sov, out var w) && yf >= w.from && yf < w.until) return "S";
        if (sov == "China" && yf >= 1949.75) return "C";
        if (sov == "Yugoslavia" && yf >= 1948.5) return "N";
        if (D.NonAligned.Contains(sov)) return "N";
        return "W";
    }
    public string CityBloc(string id, double yf) => BlocOf(Sovereign(id, yf), yf);
    public string NationalityOfHome(string home, double yf) { var s = Sovereign(home, yf); return s == "Divided Berlin" ? "West Germany" : s; }
    public string Nationality(Airline al, double yf) => NationalityOfHome(al.Home, yf);
    public string AirlineBloc(Airline al, double yf) => BlocOf(Nationality(al, yf), yf);
    public string HomeBloc(string home, double yf) => BlocOf(NationalityOfHome(home, yf), yf);

    static readonly string[] ArabLeft2020 = { "United Arab Emirates", "Bahrain", "Morocco" };
    List<string> ArabMembers(double yf) => D.ArabLeague.Where(c => !((c == "Egypt" && yf >= 1980) || (c == "Jordan" && yf >= 1994.8) ||
        (ArabLeft2020.Contains(c) && yf >= 2020.7))).ToList();
    static bool Active(WorldEvent e, int turn) => turn >= e.T0 && turn < e.T1;
    bool InList(WorldEvent e, string cityId, double yf)
    {
        var c = CI[cityId];
        if (e.World) return true;
        if (e.Cities != null && e.Cities.Contains(cityId)) return true;
        if (e.Countries != null && (e.Countries.Contains(c.Country) || e.Countries.Contains(Sovereign(cityId, yf)))) return true;
        if (e.Regions != null && e.Regions.Contains(c.Region)) return true;
        return false;
    }

    /// <summary>When a country's airline market was deregulated (fare wars and open entry from then on). E.dereg</summary>
    public bool Dereg(Airline al, double yf)
    {
        var n = Nationality(al, yf);
        if (D.Deregulation.TryGetValue(n, out double y)) return yf >= y;
        var reg = CI.TryGetValue(al.Home, out var hc) ? hc.Region ?? "" : "";
        return yf >= (reg == "Western Europe" ? 1997.3 : reg == "Southeast Asia" ? 2002 : 1995);
    }

    public readonly record struct Check(bool Ok, string Why)
    {
        public static readonly Check Yes = new(true, null);
        public static Check No(string why) => new(false, why);
    }

    /// <summary>Can this airline serve this city right now? E.canServe</summary>
    public Check CanServe(Airline al, string cityId, int turn)
    {
        double yf = YearFrac(turn); var c = CI[cityId];
        if (yf < c.Opens) return Check.No($"{c.Name} airport opens around {c.Opens}");
        if (yf >= c.Closes) return Check.No($"{c.Name} is closed to airline service");
        foreach (var e in D.Events)
        {
            if (!Active(e, turn)) continue;
            if (e.Type == "closed" && InList(e, cityId, yf)) return Check.No($"{e.Title}: {c.Name} is closed");
            if (e.Type == "westclosed" && e.Cities.Contains(cityId) && AirlineBloc(al, yf) == "W") return Check.No($"{e.Title}: closed to Western airlines");
            if (e.Type == "china" && Sovereign(cityId, yf) == "China" && AirlineBloc(al, yf) == "W") return Check.No("Mainland China is closed to Western-aligned airlines");
            if (e.Type == "ban")
            {
                string nat = Nationality(al, yf), sov = Sovereign(cityId, yf);
                if (e.CityLimit != null && !e.CityLimit.Contains(cityId)) continue;
                if ((e.A.Contains(nat) && e.B.Contains(sov)) || (e.B.Contains(nat) && e.A.Contains(sov))) return Check.No($"{e.Title}: banned for {nat} airlines");
            }
            if (e.Type == "arabban")
            {
                string nat = Nationality(al, yf), sov = Sovereign(cityId, yf); var arab = ArabMembers(yf);
                if ((arab.Contains(nat) && sov == "Israel") || (nat == "Israel" && arab.Contains(sov))) return Check.No("Arab boycott of Israel");
            }
        }
        // Cold War access
        string ab = AirlineBloc(al, yf), cb = CityBloc(cityId, yf), natl = Nationality(al, yf);
        if (cityId == al.Home) return Check.Yes;
        if (cb == "B")
        {
            if (!(natl == "United States" || natl == "United Kingdom" || natl == "France") && ab != "S")
                return Check.No("Divided Berlin: only US, British and French airlines (and Soviet-bloc airlines) may fly here");
        }
        if (yf >= 1948 && yf < 1990)
        {
            if ((ab == "W" && cb == "S") || (ab == "S" && cb == "W"))
                if (!(c.IsCapital && yf >= 1958)) return Check.No("Iron Curtain: only capitals are open across the blocs, from 1958");
        }
        return Check.Yes;
    }

    // ---------- city demand ----------
    public static double CityS(City c, double yf)
    {
        if (yf < c.Opens || yf >= c.Closes) return 0;
        // city data is on a 0-300 scale (Beta 6); the demand model works on a third of that
        double d45 = c.D45 / 3, d30 = c.D30 / 3;
        if (d45 > 0 && d30 > 0) return d45 * Pow(d30 / d45, Clamp((yf - 1945) / 85, 0, 1));
        if (d45 > 0) return d45;
        double s0 = Math.Max(1, 0.12 * d30), t = Clamp((yf - c.Opens) / (2030 - c.Opens), 0, 1);
        return s0 * Pow(d30 / s0, t);
    }
    public static double Score(double S) => Round(S * 3);
    public double CityS(string id, double yf) => CityS(CI[id], yf);

    public readonly record struct OI(double S, double O, double I, double T, double BizShare);
    OI CityOI(City c, double yf)
    {
        double S = CityS(c, yf);
        double boom = c.Boom > 1945 ? Clamp(0.1 + 0.9 * (yf - (c.Boom - 10)) / 22, 0.1, 1) : 1;
        // religious draw is part of the visitor (tourism) layer
        double vis = c.Tour * boom + 0.6 * c.Rel, tour = vis * D.TourismEra.At(yf);
        return new OI(S, Math.Max(0.3, S - tour), Math.Max(0.3, S - tour), vis * (yf >= c.Opens ? 1 : 0), S > 0 ? Clamp(c.Biz / Math.Max(S, 1), 0, 0.6) : 0);
    }
    public OI CityOIOf(string id, double yf) => CityOI(CI[id], yf);
    /// <summary>Income per head in a city (Maddison GDP per person, 2011 dollars), in base dollars.</summary>
    public double IncomePerHead(string id, double yf)
    {
        var c = CI[id]; if (c.G45 <= 0) return 0;
        return c.G45 * Pow(c.G30 / c.G45, Clamp((yf - 1945) / 85, 0, 1)) * Cpi2025 / CpiYear(2011);
    }
    static double G(double x) => Pow(Math.Max(x, 0), 1.5);
    static double FDist(double d) => (1 - Exp(-Pow(d / 350, 2))) * Pow(1000 / (d + 1000), 1.1);
    static double FCargo(double d) => (1 - Exp(-Pow(d / 600, 2))) * Pow(1000 / (d + 1000), 0.6);

    double Seasonal(City c, int turn)
    {
        if (c.Season == "none") return 1;
        double d = DateOf(turn), doy = (d - JsDate.Utc(JsDate.Year(d), 0, 1)) / DAY + 7;
        double peak = c.Season == "summer_n" ? 196 : c.Season == "summer_s" ? 15 : 35;
        double amp = c.SeasonAmp * (c.Season == "tropical" ? 0.6 : 1);
        return 1 + amp * JsMath.Cos((doy - peak) / 365.25 * 2 * Math.PI);
    }
    static double HajjDoy(double y) { double d = 166 - 10.875 * (y - 2024); d = ((d % 365.25) + 365.25) % 365.25; return d; }
    public double HajjDate(int y) => JsDate.Utc(y, 0, 1) + HajjDoy(y) * DAY;
    static readonly string[] Holy = { "JED", "MED", "TIF" };
    double HajjMult(string a, string b, int turn, double yf)
    {
        string other;
        if (Holy.Contains(a)) other = b; else if (Holy.Contains(b)) other = a; else return 1;
        if (Holy.Contains(other)) return 1;
        double m = D.MuslimShare.TryGetValue(CI[other].Country, out var mm) ? mm : 0;
        if (m == 0) return 1;
        double dd = DateOf(turn); int y = JsDate.Year(dd); double doy = (dd - JsDate.Utc(y, 0, 1)) / DAY;
        double diff = doy - HajjDoy(y); if (diff > 180) diff -= 365.25; if (diff < -180) diff += 365.25;
        bool inHajj = diff > -24 && diff < 14;
        double scale = D.HajjEra.At(yf);
        return 1 + m * scale * (inHajj ? 9 : 0.6);
    }
    public bool IsHajj(int turn)
    {
        double dd = DateOf(turn); int y = JsDate.Year(dd); double doy = (dd - JsDate.Utc(y, 0, 1)) / DAY;
        double diff = doy - HajjDoy(y); if (diff > 180) diff -= 365.25; if (diff < -180) diff += 365.25;
        return diff > -24 && diff < 14;
    }

    readonly Dictionary<string, List<(string other, double y0, double s)>> _diaspora = new();

    /// <summary>Political and event multipliers between two cities. E.pairMult</summary>
    public double PairMult(string a, string b, int turn, double yf, bool withSeason = true)
    {
        string sa = Sovereign(a, yf), sb = Sovereign(b, yf);
        // domestic travel is much stronger than foreign, and smaller cities lean on their own country's hubs
        double m;
        if (sa == sb) { double small = Math.Min(CityS(CI[a], yf), CityS(CI[b], yf)); m = 1.2 * (1 + 0.6 * Clamp((12 - small) / 12, 0, 1)); }
        else m = D.ForeignDemandEra.At(yf);
        string ba = BlocOf(sa, yf), bb = BlocOf(sb, yf);
        if (yf >= 1948 && yf < 1990)
        {
            string pair = string.CompareOrdinal(ba, bb) <= 0 ? ba + bb : bb + ba;
            if (pair == "SW" || pair == "BS") m *= 0.15; else if (pair == "NS") m *= 0.4;
        }
        if ((ba == "C" && bb == "W") || (ba == "W" && bb == "C")) m *= yf < 1979 ? 0.05 : D.ChinaWestEra.At(yf);
        foreach (var e in D.Events)
        {
            if (!Active(e, turn)) continue;
            switch (e.Type)
            {
                case "ban":
                    if (e.CityLimit != null && !(e.CityLimit.Contains(a) || e.CityLimit.Contains(b))) break;
                    if ((e.A.Contains(sa) && e.B.Contains(sb)) || (e.A.Contains(sb) && e.B.Contains(sa))) m = 0;
                    break;
                case "ban2":
                    if ((e.A.Contains(sa) && e.B.Contains(sb)) || (e.A.Contains(sb) && e.B.Contains(sa))) m *= e.Mult;
                    break;
                case "arabban":
                    { var ar = ArabMembers(yf); if ((sa == "Israel" && ar.Contains(sb)) || (sb == "Israel" && ar.Contains(sa))) m = 0; break; }
                case "pair":
                    foreach (var (x, y) in e.Pairs) if ((x == a && y == b) || (x == b && y == a)) m *= e.Mult;
                    break;
                case "demand":
                    { bool ia = InList(e, a, yf), ib = InList(e, b, yf); if (e.World) m *= e.Mult; else if (ia || ib) m *= e.Mult; break; }
                case "ramp":
                    {
                        double r = e.From + (e.To - e.From) * Clamp((double)(turn - e.T0) / (e.T1 - e.T0), 0, 1);
                        if (InList(e, a, yf)) m *= r; if (InList(e, b, yf)) m *= r; break;
                    }
                case "closed":
                    if (InList(e, a, yf) || InList(e, b, yf)) m = 0;
                    break;
            }
        }
        if (_diaspora.TryGetValue(a, out var ds)) foreach (var (o, y0, s) in ds) if (o == b && yf > y0) m *= 1 + s * Clamp((yf - y0) / 15, 0, 1);
        if (!Classic && sa != sb) m *= TieMult(a, b, yf);
        foreach (var s in D.Scheduled) if (turn >= s.T0 && turn <= s.T1 && (s.Cities.Contains(a) || s.Cities.Contains(b))) m *= s.Mult;
        m *= HajjMult(a, b, turn, yf);
        if (withSeason) m *= (Seasonal(CI[a], turn) + Seasonal(CI[b], turn)) / 2;
        return m;
    }

    // ties between countries (data/ties.json), worked out once per city pair
    readonly Dictionary<long, GameData.Tie[]> _ties = new();
    public GameData.Tie[] TiesOf(string a, string b)
    {
        var ca = CI[a]; var cb = CI[b];
        long key = (long)Math.Min(ca.Index, cb.Index) * 100000 + Math.Max(ca.Index, cb.Index);
        if (_ties.TryGetValue(key, out var l)) return l;
        bool In(HashSet<string> set, City c) => set.Contains(c.Id) || set.Contains(c.Country);
        l = D.Ties.Where(t => ca.Country != cb.Country && ((In(t.A, ca) && In(t.B, cb)) || (In(t.A, cb) && In(t.B, ca)))).ToArray();
        _ties[key] = l;
        return l;
    }
    public double TieMult(string a, string b, double yf)
    {
        double m = 1;
        foreach (var t in TiesOf(a, b)) if (yf >= t.From && yf < t.To) m *= 1 + t.Strength;
        return m;
    }

    public sealed class Market { public double Q, Qb, Qt, D, Mail, Cargo, TourShare, BizShare; public OI A, B; }

    /// <summary>Weekly one-way market passengers between two cities (all airlines and other modes). E.market</summary>
    public Market MarketOf(string a, string b, int turn)
    {
        double yf = YearFrac(turn), d = Dist(a, b);
        if (d < 120) return new Market { Q = 0, D = d, Mail = 0, Cargo = 0 };
        OI A = CityOI(CI[a], yf), B = CityOI(CI[b], yf);
        double bas = (G(A.O) * G(B.I) + G(B.O) * G(A.I)) / 2;
        double pm = PairMult(a, b, turn, yf, false);
        double Qb = 0.49 * D.AirTravelEra.At(yf) * bas * FDist(d) * pm;
        double season = (Seasonal(CI[a], turn) + Seasonal(CI[b], turn)) / 2;
        double Qt = 6.2 * D.TourismEra.At(yf) * (G(A.O) * B.T + G(B.O) * A.T) / 2 * (1000 / (d + 1000)) * (1 - Exp(-Pow(d / 300, 2))) * pm * season;
        double Q = Qb + Qt;
        double pmNoSeason = pm / HajjMult(a, b, turn, yf);
        double gc = G(A.S) * G(B.S);
        double mail = 0.00026 * D.MailDemandEra.At(yf) * gc * FCargo(d) * pmNoSeason;
        double cargo = 0.001 * D.CargoDemandEra.At(yf) * gc * FCargo(d) * pmNoSeason;
        double tourShare = Q > 0 ? Qt / Q : 0, bizShare = (A.BizShare + B.BizShare) / 2;
        return new Market { Q = Q, Qb = Qb, Qt = Qt, D = d, Mail = mail, Cargo = cargo, TourShare = tourShare, BizShare = bizShare, A = A, B = B };
    }

    // ---------- passengers ----------
    public double[] Mix(double yf, double tourShare, double bizShare)
    {
        var bas = new double[4];
        for (int i = 0; i < 4; i++) bas[i] = D.PassengerMix[i].At(yf);
        bas[0] += 0.5 * tourShare - 0.2 * bizShare; bas[3] += 0.4 * bizShare - 0.35 * tourShare; bas[2] += 0.1 * tourShare;
        var m = new double[4]; double s = 0;
        for (int i = 0; i < 4; i++) { m[i] = Math.Max(0.02, bas[i]); }
        for (int i = 0; i < 4; i++) s += m[i];
        for (int i = 0; i < 4; i++) m[i] /= s;
        return m;
    }
    public static readonly string[] TYPES = { "Price shoppers", "Brand loyal", "Quality seekers", "Business" };

    // ---------- fares ----------
    public static bool HasBusiness(double yf) => yf >= 1978;
    public Fares DefaultFares(double d, double yf)
    {
        // about a quarter of a fare follows the price of fuel (surcharges after the oil shocks)
        double Y = D.FareEra.At(yf) * (60 + 0.13 * D.LongHaulEra.At(yf) * Pow(d, 0.9)) * (0.75 + 0.25 * FuelBase(yf) / 1.8);
        double J = Y * (1.8 + 0.25 * Math.Min(d / 1000, 8)), F = J * 1.6;
        if (!HasBusiness(yf)) { F = Y * (1.5 + 0.1 * Math.Min(d / 1000, 8)); J = 0; }
        return new Fares { F = F, J = J, Y = Y };
    }

    // ---------- calendar: day of week and holidays ----------
    static double[] Norm7(double[] a) { double s = 0; foreach (var x in a) s += x; s /= 7; return a.Select(x => x / s).ToArray(); }
    readonly double[] _dayBiz, _dayLeis;
    public static readonly string[] DAYS = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
    readonly double[][] _dp = new double[4][];
    public double[] DayProfile(int t)
    {
        if (_dp[t] != null) return _dp[t];
        var bf = D.BusinessFraction[t];
        return _dp[t] = _dayBiz.Select((b, d) => bf * b + (1 - bf) * _dayLeis[d]).ToArray();
    }
    const double SYNODIC = 29.530588853;
    static readonly double NM_REF = JsDate.Utc(2000, 0, 6) + (18 * 60 + 14) * 60000.0;
    static double NewMoonOnOrAfter(double ms) { double k = Math.Ceiling((ms - NM_REF) / DAY / SYNODIC); return NM_REF + k * SYNODIC * DAY; }
    static double Easter(int y)
    {
        int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3,
            h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451,
            mo = (h + l - 7 * m + 114) / 31, da = ((h + l - 7 * m + 114) % 31) + 1;
        return JsDate.Utc(y, mo - 1, da);
    }
    sealed class Holidays { public double Easter, Thx, Cny, Diwali, EidAdha, EidFitr; }
    readonly Dictionary<int, Holidays> _years = new();
    Holidays HolidaysOf(int y)
    {
        if (_years.TryGetValue(y, out var h)) return h;
        int nov1 = JsDate.Parts(JsDate.Utc(y, 10, 1)).wd;
        double thx = JsDate.Utc(y, 10, 1 + ((4 - nov1 + 7) % 7) + 21);
        double hajj = JsDate.Utc(y, 0, 1) + HajjDoy(y) * DAY;
        return _years[y] = new Holidays
        {
            Easter = Easter(y), Thx = thx, Cny = NewMoonOnOrAfter(JsDate.Utc(y, 0, 21)), Diwali = NewMoonOnOrAfter(JsDate.Utc(y, 9, 17)),
            EidAdha = hajj + DAY, EidFitr = hajj - 69 * DAY,
        };
    }
    internal sealed class Culture { public bool Christian, Us, Japan, China; public double Cny, Diwali, Muslim; public string Hemi; }
    Culture CultureOf(City c)
    {
        double m = D.MuslimShare.TryGetValue(c.Country, out var mm) ? mm : 0;
        return new Culture
        {
            Christian = (!D.AsiaRegions.Contains(c.Region) && c.Region != "Middle East" && m < 0.3) || c.Country == "Philippines" || c.Country == "Lebanon",
            Us = c.Country == "United States", Cny = D.ChineseNewYear.TryGetValue(c.Country, out var cn) ? cn : 0,
            Diwali = D.Diwali.TryGetValue(c.Country, out var dw) ? dw : 0, Muslim = m >= 0.5 ? 1 : m >= 0.3 ? 0.5 : 0,
            Japan = c.Country == "Japan", Hemi = c.Lat > 23 ? "N" : c.Lat < -23 ? "S" : "T", China = c.Country == "China",
        };
    }
    (double biz, double leis) DayMult(Culture cu, double ms)
    {
        var (y, mo, dd, _) = JsDate.Parts(ms); var H = HolidaysOf(y); double yf = y + mo / 12.0;
        double biz = 1, leis = 1;
        bool Near(double t, double a, double b) => ms >= t + a * DAY && ms <= t + b * DAY;
        if ((mo == 11 && dd >= 20) || (mo == 0 && dd <= 3)) { if (cu.Christian) { leis *= 1.45; biz *= 0.45; } else { leis *= 1.05; biz *= 0.8; } }
        if (cu.Christian && Near(H.Easter, -3, 1)) { leis *= 1.3; biz *= 0.7; }
        if (cu.Us && Near(H.Thx, -1, 3)) { leis *= 1.5; biz *= 0.5; }
        if (cu.Us && mo == 2 && dd >= 7 && dd <= 28) leis *= 1.1;
        if (cu.Hemi == "N" && (mo == 6 || mo == 7)) { leis *= 1.12; biz *= 0.85; }
        if (cu.Hemi == "S" && ((mo == 0 && dd > 3) || (mo == 1 && dd <= 15))) { leis *= 1.1; biz *= 0.9; }
        if (cu.Cny != 0 && Near(H.Cny, -4, 7)) { double w = cu.Cny * (cu.China && yf < 1980 ? 0.3 : 1); leis *= 1 + 0.8 * w; biz *= 1 - 0.6 * w; }
        if (cu.Diwali != 0 && Near(H.Diwali, -3, 3)) leis *= 1 + 0.4 * cu.Diwali;
        if (cu.Muslim != 0 && (Near(H.EidFitr, -2, 4) || Near(H.EidAdha, -1, 4))) { leis *= 1 + 0.35 * cu.Muslim; biz *= 1 - 0.4 * cu.Muslim; }
        if (cu.Japan && yf >= 1955 && mo == 3 && dd >= 29 || cu.Japan && yf >= 1955 && mo == 4 && dd <= 5) { leis *= 1.6; biz *= 0.6; }
        return (biz, leis);
    }
    readonly Dictionary<(string, int), (double biz, double leis)> _cal = new();
    (double biz, double leis) CityCalendar(string id, int turn)
    {
        var c = CI[id];
        if (c.Cu == null)
        {
            c.Cu = CultureOf(c);
            c.CuKey = $"{c.Cu.Christian}|{c.Cu.Us}|{c.Cu.Cny}|{c.Cu.Diwali}|{c.Cu.Muslim}|{c.Cu.Japan}|{c.Cu.Hemi}|{c.Cu.China}";
        }
        var key = (c.CuKey, turn);
        if (!_cal.TryGetValue(key, out var v))
        {
            double b = 0, l = 0, t0 = T0 + (double)turn * TURN_DAYS * DAY;
            for (int i = 0; i < 14; i++) { var (x, y) = DayMult(c.Cu, t0 + i * DAY + DAY / 2); b += x; l += y; }
            v = (b / 14, l / 14); _cal[key] = v; if (_cal.Count > 20000) _cal.Clear();
        }
        return v;
    }
    public (double biz, double leis) Calendar(string a, string b, int turn)
    {
        var x = CityCalendar(a, turn); var y = CityCalendar(b, turn);
        return ((x.biz + y.biz) / 2, (x.leis + y.leis) / 2);
    }
    public List<string> HolidayNote(int turn)
    {
        double t0 = T0 + (double)turn * TURN_DAYS * DAY, t1 = t0 + 14 * DAY; int y = JsDate.Year(t0);
        var outl = new List<string>();
        foreach (int yy in new[] { y, y + 1 })
        {
            var H = HolidaysOf(yy);
            void Chk(double t, string name) { if (t >= t0 - 3 * DAY && t <= t1 + 3 * DAY) outl.Add(name); }
            Chk(JsDate.Utc(yy, 11, 25), "Christmas and New Year"); Chk(H.Easter, "Easter"); Chk(H.Thx, "US Thanksgiving"); Chk(H.Cny, "Chinese New Year");
            Chk(H.Diwali, "Diwali"); Chk(H.EidFitr, "Eid al-Fitr"); Chk(H.EidAdha, "Eid al-Adha"); Chk(JsDate.Utc(yy, 4, 1), "Golden Week (Japan)");
        }
        return outl.Distinct().ToList();
    }

    // ---------- time zones ----------
    public double Tz(string id)
    {
        var c = CI[id];
        if (c.TzCache == null) c.TzCache = D.Timezones.TryGetValue(c.Country, out var tz) ? tz : Round(c.Lon / 15);
        return c.TzCache.Value;
    }
    public static double Wmod(double x) => ((x % WEEK) + WEEK) % WEEK;
    public static string FmtTime(double m)
    {
        double mm = ((Round(m) % 1440) + 1440) % 1440;
        return $"{(int)Math.Floor(mm / 60):D2}:{(int)(mm % 60):D2}";
    }
}
