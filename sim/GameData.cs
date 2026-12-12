using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AirlineManager.Sim;

public sealed class City
{
    public string Id, Codes, Name, Country, Region, Draws, Note, Season;
    public double Lat, Lon, D45, D30, Tour, Biz, Rel, G45, G30, P50, P30, Rwy, SeasonAmp, Opens, Closes, Boom;
    public bool IsCapital, IsTech;
    public int Index;
    internal Engine.Culture Cu;
    internal string CuKey;
    internal double? TzCache;
}

public sealed class AircraftType
{
    public string Id, Name, Maker, Market, Cat, Gen, Note;
    public double Entry, End, Built, Seats, SeatsMax, Range, Speed, Burn, Price, Rwy, Cockpit, Util, Turn, HoldKg;
    /// <summary>Year of the first flight, if given; otherwise news of flight testing comes 18 months before service.</summary>
    public double FirstFlight;
}

public sealed class WorldEvent
{
    public string Start, End, Type, Title, Text;
    public List<string> Cities, Countries, Regions, A, B, CityLimit;
    public bool World, Silent;
    public double Mult, From, To;
    public List<(string, string)> Pairs;
    public int T0, T1;
}

public sealed class ScheduledEvent { public string Title, Start, End; public List<string> Cities; public double Mult; public int T0, T1; }

public sealed class RealAirline
{
    public string Name, Code, Home, Kind, Color, Multi;
    public double Year;
    public int Size;
}

public sealed class AirlineKind { public double Fare, Pay, Ads, Maint, Catering, Reserve; }

public sealed class CabinOption { public string Name; public double F, C, Cost; public double? From; }
public sealed class ServiceOption { public double Cost; public double? From; }
public sealed class AmenityDef { public string Key, Name, Desc; public double From, Setup, Run; }

/// <summary>
/// All game data, loaded from data/*.json. A file of the same name in the mods folder replaces the original.
/// Plain .NET (no Godot), so the simulation also runs in the JS-vs-C# comparison tool.
/// </summary>
public sealed class GameData
{
    public List<City> Cities = new();
    public Dictionary<string, City> CityById = new();
    public List<AircraftType> Aircraft = new();
    public Dictionary<string, AircraftType> AircraftById = new();

    // history.json
    public YearTable Cpi, Fuel, Prime, UsGdp;
    public Dictionary<int, double> CpiByYear = new();
    public Dictionary<string, List<(double until, string sov)>> Sovereign = new(), CitySovereign = new();
    /// <summary>Aircraft registration styles by country: (until year, prefix, style), oldest first.</summary>
    public Dictionary<string, List<(double until, string prefix, string style)>> Registrations = new();
    public HashSet<string> NonAligned;
    public Dictionary<string, (double from, double until)> SovietBloc = new();
    public List<string> ArabLeague, EuEast, West2022;
    public Dictionary<string, double> MuslimShare = new(), Deregulation = new();

    // events.json
    public List<WorldEvent> Events = new();
    public List<ScheduledEvent> Scheduled = new();
    public List<(string a, string b, double from, double strength)> Diaspora = new();

    // calendar.json
    public Dictionary<string, double> Timezones = new(), ChineseNewYear = new(), Diwali = new();
    public HashSet<string> AsiaRegions;
    public double[] DayBusinessRaw, DayLeisureRaw;

    // balance.json
    public YearTable HajjEra, ForeignDemandEra, ChinaWestEra, MailDemandEra, CargoDemandEra, HullInsuranceEra, TourismEra, AirTravelEra,
        FareEra, LongHaulEra, EraRunway, OverheadEra, DistributionEra, MailRateEra, CargoRateEra, CompetitionEra, SeatsEra;
    public YearTable[] PassengerMix = new YearTable[4];
    public double[] Elasticity, BrandWeight, FreqWeight, TimeWeight, ComfortWeight, BusinessFraction, FreqAlpha,
        PreferredTimes, HourlyCapacity, LevelRunway, LevelFee, LevelRunwayFactor, LevelRunwayFactorNew;
    /// <summary>Mail and freight on passenger flights, new rules (balance.json "mailCargo"); null keeps Beta 6.</summary>
    public YearTable MailDemandNew, CargoDemandNew, MailContract, CabinMail; public double MailAbroad = 0.3, PayloadFrom = 0.6, PayloadMin = 0.35;
    public double RunwayLoad = 1, RunwayWorksFeet = 1500, RunwayWorksCost = 3e7; public int RunwayWorksTurns = 52;
    public double UnitF, UnitJ, UnitY;
    public Dictionary<string, double> GenerationMaintenance = new(), StartingFunds = new();
    public double BankruptTurns, CostFactor, CashDiscount, Deposit, BrandUp, BrandDown;
    public List<string> UsedBrokers, SurplusSellers;

    // cabin.json
    public List<CabinOption> CabinPitch, CabinSeat, CabinIfe;
    public List<ServiceOption> ServiceMeal, ServiceDrink, ServiceExtra;
    public List<AmenityDef> Amenities = new();
    public Dictionary<string, AmenityDef> AmenityByKey = new();

    // airlines.json
    public List<RealAirline> RealAirlines = new();
    public Dictionary<string, AirlineKind> Kinds = new();
    public Dictionary<string, List<string>> MultiRegion = new();
    public int MaxActive;
    public List<string> StartupWords, StartupSuffixes;

    public static GameData Load(string dataDir, string modsDir = null)
    {
        var d = new GameData();
        JsonNode J(string name) => ReadJson(dataDir, modsDir, name);
        d.LoadCities(J("cities.json").AsArray());
        d.LoadAircraft(J("aircraft.json").AsArray());
        d.LoadHistory(J("history.json"));
        d.LoadEvents(J("events.json"));
        d.LoadCalendar(J("calendar.json"));
        d.LoadBalance(J("balance.json"));
        d.LoadCabin(J("cabin.json"));
        d.LoadAirlines(J("airlines.json"));
        if (File.Exists(Path.Combine(dataDir, "registrations.json"))) d.LoadRegistrations(J("registrations.json"));
        d.LoadCompany(J("company.json"));
        if (File.Exists(Path.Combine(dataDir, "ties.json"))) d.LoadTies(J("ties.json"));
        return d;
    }

    /// <summary>Lasting ties between countries (empires and colonies, language, migration): data/ties.json.</summary>
    public sealed class Tie { public string Name; public HashSet<string> A, B; public double Strength, From, To; }
    public List<Tie> Ties = new();
    void LoadTies(JsonNode n)
    {
        foreach (var t in n["ties"].AsArray())
            Ties.Add(new Tie { Name = Str(t["name"]), A = Strs(t["a"]).ToHashSet(), B = Strs(t["b"]).ToHashSet(), Strength = Num(t["strength"]), From = t["from"] != null ? Num(t["from"]) : 0, To = t["to"] != null ? Num(t["to"]) : 9999 });
    }

    public static JsonNode ReadJson(string dataDir, string modsDir, string name)
    {
        string path = Path.Combine(dataDir, name);
        if (modsDir != null)
        {
            string modPath = Path.Combine(modsDir, name);
            if (File.Exists(modPath)) path = modPath;
        }
        return JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
    }

    // ---------- helpers ----------
    static double Num(JsonNode n) => n == null ? 0 : n.GetValue<double>();
    static string Str(JsonNode n) => n?.GetValue<string>();
    static List<string> Strs(JsonNode n) => n == null ? null : n.AsArray().Select(x => x.GetValue<string>()).ToList();
    static double[] Nums(JsonNode n) => n.AsArray().Select(x => x.GetValue<double>()).ToArray();
    static YearTable Table(JsonNode n) =>
        new(n.AsObject().Select(kv => new KeyValuePair<double, double>(double.Parse(kv.Key, System.Globalization.CultureInfo.InvariantCulture), kv.Value.GetValue<double>())));
    static Dictionary<string, double> NumMap(JsonNode n) => n.AsObject().ToDictionary(kv => kv.Key, kv => kv.Value.GetValue<double>());

    public CompanyRules Company;
    void LoadCompany(JsonNode n)
    {
        var c = new CompanyRules();
        var sal = n["salaries"];
        c.Salaries = Staff.Keys.Select(k => Num(sal[k])).ToArray();
        c.StaffMin = Num(n["staffing"]["min"]); c.StaffMax = Num(n["staffing"]["max"]); c.StaffMorale = Num(n["staffing"]["morale"]);
        var o = n["ops"]; var p = o["punctuality"]; var cm = o["completion"]; var sv = o["service"]; var tu = o["turnover"];
        c.Ops = new OpsRules
        {
            PunBase = Num(p["base"]), PunGround = Num(p["ground"]), PunMech = Num(p["mechanics"]), PunCond = Num(p["condition"]), PunStaff = Num(p["staffing"]), PunMin = Num(p["min"]), PunMax = Num(p["max"]),
            ComBase = Num(cm["base"]), ComCond = Num(cm["condition"]), ComMech = Num(cm["mechanics"]), ComStaff = Num(cm["staffing"]), ComMin = Num(cm["min"]), ComMax = Num(cm["max"]),
            SvcCabin = Num(sv["cabin"]), SvcTraining = Num(sv["training"]), SvcStaff = Num(sv["staffing"]), SvcMin = Num(sv["min"]), SvcMax = Num(sv["max"]),
            TurnBase = Num(tu["base"]), TurnMorale = Num(tu["morale"]), TurnLean = Num(tu["lean"]), TurnMin = Num(tu["min"]), TurnMax = Num(tu["max"]), HireCost = Num(tu["hireCost"]),
            BusinessPunctuality = Num(o["businessPunctuality"]), ServiceWeight = Nums(o["serviceWeight"]),
        };
        var a = n["advertising"];
        c.AudienceCost = Num(a["audienceCost"]); c.Grow = Num(a["grow"]); c.Fade = Num(a["fade"]); c.BrandPoints = Num(a["brandPoints"]);
        c.MaxStep = a["maxStep"] != null ? Num(a["maxStep"]) : 1; c.RegionEfficiency = a["regionEfficiency"] != null ? Num(a["regionEfficiency"]) : 0.85;
        if (a["levels"] != null) foreach (var lv in a["levels"].AsArray()) c.Levels.Add((Str(lv["name"]), Num(lv["aware"])));
        c.PresenceMax = Num(a["presence"]["max"]); c.PresenceFlights = Num(a["presence"]["flights"]);
        c.NoAdsBefore = NumMap(a["noAdsBefore"]); c.NoAdsEfficiency = Num(a["noAdsEfficiency"]);
        c.TvDefault = Num(a["tvDefault"]); c.TvStart = NumMap(a["tvStart"]);
        foreach (var ch in a["channels"].AsArray())
            c.Channels.Add(new AdChannel { Id = Str(ch["id"]), Name = Str(ch["name"]), From = Num(ch["from"]), City = Num(ch["city"]), Country = Num(ch["country"]), Tv = ch["tv"] != null && ch["tv"].GetValue<bool>(), Efficiency = Table(ch["efficiency"]) });
        Company = c;
    }

    void LoadCities(JsonArray arr)
    {
        foreach (var n in arr)
        {
            var c = new City
            {
                Id = Str(n["id"]), Codes = Str(n["codes"]), Name = Str(n["name"]), Country = Str(n["country"]), Region = Str(n["region"]),
                Lat = Num(n["lat"]), Lon = Num(n["lon"]), D45 = Num(n["d45"]), D30 = Num(n["d30"]), Tour = Num(n["tour"]), Biz = Num(n["biz"]),
                Rel = Num(n["rel"]), Draws = Str(n["draws"]) ?? "", G45 = Num(n["g45"]), G30 = Num(n["g30"]), P50 = Num(n["p50"]), P30 = Num(n["p30"]),
                Rwy = Num(n["rwy"]), Note = Str(n["note"]) ?? "", Season = Str(n["season"]) ?? "none", SeasonAmp = Num(n["seasonAmp"]),
                Opens = Num(n["opens"]), Closes = Num(n["closes"]), Boom = Num(n["boom"]),
            };
            c.IsCapital = System.Text.RegularExpressions.Regex.IsMatch(c.Draws, @"\bC\b");
            c.IsTech = System.Text.RegularExpressions.Regex.IsMatch(c.Draws, @"\bH\b");
            c.Index = Cities.Count;
            Cities.Add(c);
            CityById[c.Id] = c;
        }
    }

    void LoadAircraft(JsonArray arr)
    {
        foreach (var n in arr)
        {
            var endNode = n["end"];
            double end = endNode is JsonValue v && v.TryGetValue(out string s) ? (s == "In production" ? 2031 : double.Parse(s)) : Num(endNode);
            var a = new AircraftType
            {
                Id = Str(n["id"]), Name = Str(n["name"]), Maker = Str(n["maker"]), Market = Str(n["market"]), Cat = Str(n["cat"]), Gen = Str(n["gen"]),
                Note = Str(n["note"]) ?? "", Entry = Num(n["entry"]), End = end, Built = Num(n["built"]), Seats = Num(n["seats"]),
                SeatsMax = Num(n["seatsMax"]), Range = Num(n["range"]), Speed = Num(n["speed"]), Burn = Num(n["burn"]), Price = Num(n["price"]),
                Rwy = Num(n["rwy"]), Cockpit = Num(n["cockpit"]), Util = Num(n["util"]), Turn = Num(n["turn"]), HoldKg = Num(n["holdKg"]), FirstFlight = n["firstFlight"] != null ? Num(n["firstFlight"]) : 0,
            };
            Aircraft.Add(a);
            AircraftById[a.Id] = a;
        }
    }

    static List<(double, string)> SovList(JsonNode n) =>
        n.AsArray().Select(p => (p[0].GetValue<double>(), p[1].GetValue<string>())).ToList();

    void LoadHistory(JsonNode h)
    {
        Cpi = Table(h["cpi"]);
        foreach (var kv in h["cpi"].AsObject()) CpiByYear[int.Parse(kv.Key)] = kv.Value.GetValue<double>();
        Fuel = Table(h["fuel"]); Prime = Table(h["prime"]); UsGdp = Table(h["usGdpPerCapita"]);
        foreach (var kv in h["sovereign"].AsObject()) Sovereign[kv.Key] = SovList(kv.Value);
        foreach (var kv in h["citySovereign"].AsObject()) CitySovereign[kv.Key] = SovList(kv.Value);
        NonAligned = new HashSet<string>(Strs(h["nonAligned"]));
        foreach (var kv in h["sovietBloc"].AsObject()) SovietBloc[kv.Key] = (kv.Value[0].GetValue<double>(), kv.Value[1].GetValue<double>());
        ArabLeague = Strs(h["arabLeague"]); EuEast = Strs(h["euEast"]); West2022 = Strs(h["west2022"]);
        MuslimShare = NumMap(h["muslimShare"]); Deregulation = NumMap(h["deregulation"]);
    }

    void LoadEvents(JsonNode e)
    {
        foreach (var n in e["events"].AsArray())
        {
            var ev = new WorldEvent
            {
                Start = Str(n["start"]), End = Str(n["end"]), Type = Str(n["type"]), Title = Str(n["title"]) ?? "", Text = Str(n["text"]) ?? "",
                Cities = Strs(n["cities"]), Countries = Strs(n["countries"]), Regions = Strs(n["regions"]), CityLimit = Strs(n["cityLimit"]),
                World = n["world"]?.GetValue<bool>() ?? false, Silent = n["silent"]?.GetValue<bool>() ?? false,
                Mult = Num(n["mult"]), From = Num(n["from"]), To = Num(n["to"]),
            };
            ev.A = Strs(n["a"]);
            var b = n["b"];
            if (b is JsonValue bv && bv.TryGetValue(out string bs)) ev.B = bs == "WEST_2022" ? West2022 : new List<string> { bs };
            else ev.B = Strs(b);
            if (n["pairs"] != null) ev.Pairs = n["pairs"].AsArray().Select(p => (p[0].GetValue<string>(), p[1].GetValue<string>())).ToList();
            Events.Add(ev);
        }
        foreach (var n in e["scheduled"].AsArray())
            Scheduled.Add(new ScheduledEvent { Title = Str(n["title"]), Start = Str(n["start"]), End = Str(n["end"]), Cities = Strs(n["cities"]), Mult = Num(n["mult"]) });
        foreach (var n in e["diaspora"].AsArray())
            Diaspora.Add((Str(n["a"]), Str(n["b"]), Num(n["from"]), Num(n["strength"])));
    }

    void LoadCalendar(JsonNode c)
    {
        Timezones = NumMap(c["timezones"]); ChineseNewYear = NumMap(c["chineseNewYear"]); Diwali = NumMap(c["diwali"]);
        AsiaRegions = new HashSet<string>(Strs(c["asiaRegions"]));
        DayBusinessRaw = Nums(c["dayBusiness"]); DayLeisureRaw = Nums(c["dayLeisure"]);
    }

    void LoadBalance(JsonNode b)
    {
        HajjEra = Table(b["hajjEra"]); ForeignDemandEra = Table(b["foreignDemandEra"]); ChinaWestEra = Table(b["chinaWestEra"]);
        MailDemandEra = Table(b["mailDemandEra"]); CargoDemandEra = Table(b["cargoDemandEra"]); HullInsuranceEra = Table(b["hullInsuranceEra"]);
        TourismEra = Table(b["tourismEra"]); AirTravelEra = Table(b["airTravelEra"]);
        var mix = b["passengerMix"].AsObject();
        for (int i = 0; i < 4; i++)
            PassengerMix[i] = new YearTable(mix.Select(kv => new KeyValuePair<double, double>(double.Parse(kv.Key), kv.Value[i].GetValue<double>())));
        Elasticity = Nums(b["elasticity"]); BrandWeight = Nums(b["brandWeight"]); FreqWeight = Nums(b["freqWeight"]);
        TimeWeight = Nums(b["timeWeight"]); ComfortWeight = Nums(b["comfortWeight"]);
        FareEra = Table(b["fareEra"]); LongHaulEra = Table(b["longHaulEra"]); BusinessFraction = Nums(b["businessFraction"]);
        UnitF = Num(b["seatUnits"]["F"]); UnitJ = Num(b["seatUnits"]["J"]); UnitY = Num(b["seatUnits"]["Y"]);
        PreferredTimes = Nums(b["preferredTimes"]); HourlyCapacity = Nums(b["hourlyCapacity"]); LevelRunway = Nums(b["levelRunway"]);
        LevelFee = Nums(b["levelFee"]); EraRunway = Table(b["eraRunway"]); LevelRunwayFactor = Nums(b["levelRunwayFactor"]);
        LevelRunwayFactorNew = b["levelRunwayFactorNew"] != null ? Nums(b["levelRunwayFactorNew"]) : LevelRunwayFactor;
        RunwayLoad = b["runwayLoad"] != null ? Num(b["runwayLoad"]) : 1;
        if (b["mailCargo"] is JsonObject mc)
        {
            MailDemandNew = Table(mc["mailDemand"]); CargoDemandNew = Table(mc["cargoDemand"]); MailContract = Table(mc["contract"]); CabinMail = Table(mc["cabinMail"]);
            MailAbroad = Num(mc["abroad"]); PayloadFrom = Num(mc["payloadFrom"]); PayloadMin = Num(mc["payloadMin"]);
        }
        if (b["runwayWorks"] is JsonNode rw) { RunwayWorksFeet = Num(rw["feet"]); RunwayWorksCost = Num(rw["costPer1000ft"]); RunwayWorksTurns = (int)Num(rw["turns"]); }
        GenerationMaintenance = NumMap(b["generationMaintenance"]); OverheadEra = Table(b["overheadEra"]); DistributionEra = Table(b["distributionEra"]);
        MailRateEra = Table(b["mailRateEra"]); CargoRateEra = Table(b["cargoRateEra"]); CompetitionEra = Table(b["competitionEra"]);
        SeatsEra = Table(b["seatsEra"]); FreqAlpha = Nums(b["freqAlpha"]); StartingFunds = NumMap(b["startingFunds"]);
        BankruptTurns = Num(b["bankruptTurns"]); CostFactor = Num(b["costFactor"]); CashDiscount = Num(b["cashDiscount"]);
        Deposit = Num(b["deposit"]); BrandUp = Num(b["brandUp"]); BrandDown = Num(b["brandDown"]);
        UsedBrokers = Strs(b["usedBrokers"]); SurplusSellers = Strs(b["surplusSellers"]);
    }

    void LoadRegistrations(JsonNode r)
    {
        foreach (var kv in r.AsObject())
        {
            if (kv.Key.StartsWith("_")) continue;
            var rows = kv.Value is JsonArray a ? a.Select(x => x).ToList() : new List<JsonNode> { kv.Value };
            Registrations[kv.Key] = rows.Select(x => (x["until"] != null ? (double)x["until"] : 9999.0, (string)x["prefix"], (string)x["style"])).ToList();
        }
    }

    void LoadCabin(JsonNode c)
    {
        List<CabinOption> Opts(JsonNode n) => n.AsArray().Select(o => new CabinOption
        {
            Name = Str(o["name"]), F = Num(o["f"]), C = Num(o["c"]), Cost = Num(o["cost"]), From = o["from"]?.GetValue<double>(),
        }).ToList();
        List<ServiceOption> Svc(JsonNode n) => n.AsArray().Select(o => new ServiceOption { Cost = Num(o["cost"]), From = o["from"]?.GetValue<double>() }).ToList();
        CabinPitch = Opts(c["cabin"]["pitch"]); CabinSeat = Opts(c["cabin"]["seat"]); CabinIfe = Opts(c["cabin"]["ife"]);
        ServiceMeal = Svc(c["service"]["meal"]); ServiceDrink = Svc(c["service"]["drink"]); ServiceExtra = Svc(c["service"]["extra"]);
        foreach (var kv in c["amenities"].AsObject())
        {
            var a = new AmenityDef { Key = kv.Key, Name = Str(kv.Value["name"]), Desc = Str(kv.Value["desc"]), From = Num(kv.Value["from"]), Setup = Num(kv.Value["setup"]), Run = Num(kv.Value["run"]) };
            Amenities.Add(a); AmenityByKey[a.Key] = a;
        }
    }

    void LoadAirlines(JsonNode a)
    {
        foreach (var n in a["real"].AsArray())
            RealAirlines.Add(new RealAirline
            {
                Name = Str(n["name"]), Code = Str(n["code"]), Year = Num(n["year"]), Home = Str(n["home"]), Kind = Str(n["kind"]),
                Size = (int)Num(n["size"]), Color = Str(n["color"]), Multi = Str(n["multi"]),
            });
        foreach (var kv in a["kinds"].AsObject())
            Kinds[kv.Key] = new AirlineKind
            {
                Fare = Num(kv.Value["fare"]), Pay = Num(kv.Value["pay"]), Ads = Num(kv.Value["ads"]), Maint = Num(kv.Value["maint"]),
                Catering = Num(kv.Value["catering"]), Reserve = Num(kv.Value["reserve"]),
            };
        foreach (var kv in a["multiRegion"].AsObject()) MultiRegion[kv.Key] = Strs(kv.Value);
        MaxActive = (int)Num(a["maxActive"]);
        StartupWords = Strs(a["startupWords"]); StartupSuffixes = Strs(a["startupSuffixes"]);
    }
}
