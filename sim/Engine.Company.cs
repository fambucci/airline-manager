using System;
using System.Collections.Generic;
using System.Linq;

namespace AirlineManager.Sim;

/// <summary>
/// Staff and advertising mechanics added after Beta 6 (rules in data/company.json):
///  - staff: market salaries, staffing level, and operations (punctuality, completed flights, service, staff leaving) driven by morale;
///  - advertising: budgets by channel for countries and cities, building awareness market by market.
/// With <see cref="Classic"/> set, none of this runs and the engine plays exactly like Beta 6 (used by the comparison test).
/// Rivals run the same operations rules; their advertising keeps the Beta 6 level system, which gives the same costs and brand.
/// </summary>
public sealed partial class Engine
{
    /// <summary>Beta 6 rules only: no staffing level, operations effects or market advertising.</summary>
    public bool Classic;
    CompanyRules Co => D.Company;

    // ---------- staff ----------
    /// <summary>Market salary for one person in a staff group, per year, in base dollars.</summary>
    public double Salary(Airline al, int k, double yf) => Co.Salaries[k] * WageFactor(al, yf);

    double Staffing(Airline al) => Classic ? 1 : al.Staffing;

    public sealed class OpsInfo { public double Punctuality, Completion, Service, Turnover, StrikeRisk; }

    /// <summary>How well the airline runs this turn. Cached per turn.</summary>
    public OpsInfo Ops(GameState st, Airline al, bool fresh = false)
    {
        if (!fresh && al.OpsCache != null && al.OpsTurn == st.Turn) return al.OpsCache;
        var o = Co.Ops; var m = al.Staff.Morale; double s = al.Staffing;
        double cond = al.Fleet.Count > 0 ? al.Fleet.Average(p => p.Cond) : 85;
        double avgM = m.Average();
        var r = new OpsInfo
        {
            Punctuality = Clamp(o.PunBase + o.PunGround * (m[Staff.Ground] - 60) + o.PunMech * (m[Staff.Mechanics] - 60) + o.PunCond * (cond - 75) + o.PunStaff * (s - 1) - 0.03 * al.StrikePenalty / 8, o.PunMin, o.PunMax),
            Completion = Clamp(o.ComBase + o.ComCond * (cond - 75) + o.ComMech * (m[Staff.Mechanics] - 60) + o.ComStaff * (s - 1), o.ComMin, o.ComMax),
            Service = Clamp(1 + o.SvcCabin * (m[Staff.CabinCrew] - 60) + o.SvcTraining * (al.Staff.Training - 1) + o.SvcStaff * (s - 1), o.SvcMin, o.SvcMax),
            Turnover = Clamp(o.TurnBase + o.TurnMorale * (60 - avgM) + o.TurnLean * Math.Max(0, 1 - s), o.TurnMin, o.TurnMax),
        };
        double union = UnionStrength(al, YearFrac(st.Turn)), risk = 0;
        for (int k = 0; k < 4; k++) if (m[k] < 35) risk = Math.Max(risk, (35 - m[k]) / 35 * 0.15 * union);
        r.StrikeRisk = risk;
        al.OpsCache = r; al.OpsTurn = st.Turn;
        return r;
    }

    /// <summary>Passenger choice: business travellers want punctuality; quality seekers and loyal travellers notice service.</summary>
    double OpsChoice(GameState st, Airline al, int paxType)
    {
        if (Classic) return 1;
        var o = Ops(st, al);
        double f = Math.Pow(o.Service, Co.Ops.ServiceWeight[paxType]);
        if (paxType == 3) f *= Math.Pow(o.Punctuality / Co.Ops.PunBase, Co.Ops.BusinessPunctuality);
        return f;
    }

    /// <summary>Cost of replacing staff who leave beyond the normal rate (base dollars a turn).</summary>
    public double TurnoverCost(GameState st, Airline al, double yf)
    {
        if (Classic) return 0;
        double extra = Ops(st, al).Turnover - Co.Ops.TurnBase;
        if (extra <= 0) return 0;
        var hc = Headcount(st, al); double s = 0;
        for (int k = 0; k < 5; k++) s += hc.GetValueOrDefault(Staff.Keys[k]) * Salary(al, k, yf);
        return extra * s * Co.Ops.HireCost / 26;
    }

    // ---------- advertising ----------
    public bool MarketAds(Airline al) => !Classic && al.Player;

    /// <summary>The country a city belongs to at this date (advertising markets follow history).</summary>
    public string CountryAt(string cityId, double yf) => NationalityOfHome(cityId, yf);

    public double CityPop(City c, double yf) => c.P50 <= 0 ? 0 : c.P50 * Pow(Math.Max(1, c.P30) / c.P50, Clamp((yf - 1950) / 80, -0.1, 1));

    /// <summary>People in a market, in millions: a city, or all cities of a country.</summary>
    public double MarketPop(string key, double yf)
    {
        if (key.StartsWith("C:")) { string n = key[2..]; double s = 0; foreach (var c in C) if (yf >= c.Opens && yf < c.Closes && CountryAt(c.Id, yf) == n) s += CityPop(c, yf); return Math.Max(0.2, s / 1e6); }
        if (key.StartsWith("R:")) { string n = key[2..]; double s = 0; foreach (var c in C) if (yf >= c.Opens && yf < c.Closes && c.Region == n) s += CityPop(c, yf); return Math.Max(0.5, s / 1e6); }
        return CI.TryGetValue(key, out var ci) ? Math.Max(0.05, CityPop(ci, yf) / 1e6) : 1;
    }

    string MarketCity(string key, double yf)
    {
        if (!key.StartsWith("C:") && !key.StartsWith("R:")) return key;
        string n = key[2..]; bool region = key[0] == 'R'; City best = null; double bp = -1;
        foreach (var c in C) if (yf >= c.Opens && yf < c.Closes && (region ? c.Region == n : CountryAt(c.Id, yf) == n)) { double p = CityPop(c, yf); if (p > bp) { bp = p; best = c; } }
        return best?.Id;
    }

    double MarketWage(string key, double yf)
    {
        var id = MarketCity(key, yf); if (id == null) return WageEra(yf);
        var c = CI[id]; double g = c.G45 * Pow(c.G30 / c.G45, Clamp((yf - 1945) / 85, 0, 1));
        return WageEra(yf) * Clamp(Pow(g / UsGdp(yf), 0.6), 0.25, 1.1);
    }

    public string MarketName(string key, double yf) => key.StartsWith("C:") || key.StartsWith("R:") ? key[2..] : CI.TryGetValue(key, out var c) ? c.Name : key;

    /// <summary>Channels that can be used in a market now.</summary>
    public IEnumerable<AdChannel> Channels(string key, double yf) => Co.Channels.Where(ch => ChannelEff(ch, key, yf) > 0);

    /// <summary>How much awareness a dollar on this channel buys in this market, against the base audience cost.</summary>
    public double ChannelEff(AdChannel ch, string key, double yf)
    {
        if (yf < ch.From) return 0;
        string country = key.StartsWith("C:") ? key[2..] : key.StartsWith("R:") ? (MarketCity(key, yf) is string mc ? CountryAt(mc, yf) : null) : CI.TryGetValue(key, out var c) ? CountryAt(c.Id, yf) : null;
        if (ch.Tv && yf < (country != null && Co.TvStart.TryGetValue(country, out var t) ? t : Co.TvDefault)) return 0;
        double e = ch.Efficiency.At(yf) * (key.StartsWith("C:") ? ch.Country : key.StartsWith("R:") ? ch.Country * Co.RegionEfficiency : ch.City);
        if (country != null && Co.NoAdsBefore.TryGetValue(country, out var until) && yf < until) e *= Co.NoAdsEfficiency;
        return e;
    }

    /// <summary>Base dollars a turn for one unit of awareness scale in a market (1 - 1/e of the audience).</summary>
    public double AudienceCost(string key, double yf) => Co.AudienceCost * MarketPop(key, yf) * MarketWage(key, yf);

    /// <summary>Where a market's awareness is heading with this spending (0-1).</summary>
    public double AwareTarget(string key, double yf, IEnumerable<AdBudget> budgets)
    {
        double eff = 0;
        foreach (var b in budgets) { var ch = Co.Channels.FirstOrDefault(x => x.Id == b.Ch); if (ch != null) eff += b.Amt * ChannelEff(ch, key, yf); }
        return 1 - Exp(-eff / AudienceCost(key, yf));
    }

    public double AdBudgetTotal(Airline al) { double s = 0; foreach (var b in al.Ads) s += b.Amt; return s; }

    /// <summary>Base dollars a turn for a campaign on this channel to hold a market at this awareness on its own.</summary>
    public double LevelCost(string key, AdChannel ch, double aware, double yf)
    {
        double eff = ch != null ? ChannelEff(ch, key, yf) : 0;
        if (eff <= 0 || aware <= 0) return 0;
        return -Math.Log(1 - Math.Min(aware, 0.98)) * AudienceCost(key, yf) / eff;
    }

    /// <summary>Campaigns set by level follow the market's size and wages: work out this turn's amounts.</summary>
    public void SetAdAmounts(Airline al, double yf)
    {
        foreach (var b in al.Ads)
        {
            if (b.Level < 0 || b.Level >= Co.Levels.Count) continue;
            b.Amt = LevelCost(b.Market, Co.Channels.FirstOrDefault(x => x.Id == b.Ch), Co.Levels[b.Level].aware, yf);
        }
    }

    /// <summary>Spend this turn's budgets and move awareness in every market (player).</summary>
    void UpdateAwareness(GameState st, Airline al, double yf)
    {
        var keys = new HashSet<string>(al.Aware.Keys);
        foreach (var b in al.Ads) keys.Add(b.Market);
        foreach (var k in keys)
        {
            double target = AwareTarget(k, yf, al.Ads.Where(b => b.Market == k));
            double cur = al.Aware.GetValueOrDefault(k);
            cur += target > cur ? Math.Min((target - cur) * Co.Grow, Co.MaxStep) : (target - cur) * Co.Fade;
            if (cur < 0.002 && target == 0) al.Aware.Remove(k); else al.Aware[k] = cur;
        }
        al.AwareTurn = -1;
    }

    /// <summary>Awareness of the airline among people in a city (0-1): city and country campaigns, plus seeing its flights there.</summary>
    public double CityAware(GameState st, Airline al, string cityId)
    {
        if (al.AwareTurn != st.Turn || al.AwareCity == null)
        {
            al.AwareCity = new Dictionary<string, double>(); al.AwareTurn = st.Turn;
            double yf = YearFrac(st.Turn); var dep = Departures(al);
            double sw = 0, sa = 0;
            foreach (var kv in dep)
            {
                double a = CityAware0(al, kv.Key, yf, kv.Value);
                al.AwareCity[kv.Key] = a; sw += kv.Value; sa += a * kv.Value;
            }
            al.NetAware = sw > 0 ? sa / sw : 0;
        }
        if (al.AwareCity.TryGetValue(cityId, out var v)) return v;
        return al.AwareCity[cityId] = CityAware0(al, cityId, YearFrac(st.Turn), 0);
    }

    double CityAware0(Airline al, string id, double yf, double flights)
    {
        double city = al.Aware.GetValueOrDefault(id), country = al.Aware.GetValueOrDefault("C:" + CountryAt(id, yf));
        double region = CI.TryGetValue(id, out var c) ? al.Aware.GetValueOrDefault("R:" + c.Region) : 0;
        double seen = Co.PresenceMax * (1 - Exp(-flights / Co.PresenceFlights));
        return 1 - (1 - city) * (1 - country) * (1 - region) * (1 - seen);
    }

    /// <summary>Awareness across the network, weighted by flights (0-1).</summary>
    public double NetAware(GameState st, Airline al) { if (al.AwareTurn != st.Turn) CityAware(st, al, al.Home); return al.NetAware; }

    /// <summary>Brand on a route: the airline's brand, raised or lowered by how well known it is at both ends compared with its network.</summary>
    double RouteBrand(GameState st, Airline al, string x, string y)
    {
        if (!MarketAds(al)) return al.Brand;
        double local = (CityAware(st, al, x) + CityAware(st, al, y)) / 2;
        return Clamp(al.Brand + Co.BrandPoints * (local - NetAware(st, al)), 0, 100);
    }
}

public sealed class AdBudget
{
    /// <summary>"C:Country" or a city id.</summary>
    public string Market;
    /// <summary>Channel id (press, radio, posters, tv, online).</summary>
    public string Ch;
    /// <summary>Base dollars a turn.</summary>
    public double Amt;
    /// <summary>Campaign level (index into the levels in data/company.json); the amount follows it each turn. -1: a fixed amount.</summary>
    public int Level = -1;
}

public sealed class AdChannel
{
    public string Id, Name;
    public double From, City, Country;
    public bool Tv;
    public YearTable Efficiency;
}

public sealed class CompanyRules
{
    public double[] Salaries;
    public double StaffMin = 0.85, StaffMax = 1.15, StaffMorale = 50;
    public OpsRules Ops = new();
    public double AudienceCost, Grow, Fade, BrandPoints, PresenceMax, PresenceFlights, NoAdsEfficiency, TvDefault, MaxStep = 1, RegionEfficiency = 0.85;
    public List<(string name, double aware)> Levels = new();
    public Dictionary<string, double> NoAdsBefore = new(), TvStart = new();
    public List<AdChannel> Channels = new();
}

public sealed class OpsRules
{
    public double PunBase, PunGround, PunMech, PunCond, PunStaff, PunMin, PunMax;
    public double ComBase, ComCond, ComMech, ComStaff, ComMin, ComMax;
    public double SvcCabin, SvcTraining, SvcStaff, SvcMin, SvcMax;
    public double TurnBase, TurnMorale, TurnLean, TurnMin, TurnMax, HireCost;
    public double BusinessPunctuality;
    public double[] ServiceWeight;
}
