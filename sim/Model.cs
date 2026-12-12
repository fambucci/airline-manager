using System.Collections.Generic;

namespace AirlineManager.Sim;

// The game state. Mirrors the objects in the Beta 6 JS engine (st, airline, route, plane...).
// Numbers are doubles throughout, like JS, so arithmetic matches.

public sealed class GameState
{
    public int V = 4;
    public int Turn;
    public double Seed;
    public List<Airline> Airlines = new();
    public int NextAl = 1, NextId = 1;
    public Dictionary<string, Airport> Airports = new();
    public List<NewsItem> News = new();
    public HashSet<string> Announced = new();
    public GameOver Over;
    public List<UsedListing> Used = new();
    public int UsedTurn = -1;
    public HashSet<string> Spawned = new();
    public List<UsedListing> Liquidated;
    public List<int> LeaseDue;
    /// <summary>Aircraft news already given ("test:TYPE", "orders:TYPE", "first:TYPE").</summary>
    public HashSet<string> TypeNews;
    public bool Debug;

    // caches (not saved)
    internal OrderedMap<string, List<Offer>> PairIdx;
    internal ReviewCache RevCache;
}

public sealed class GameOver { public string Kind; public int Turn; }
public sealed class NewsItem { public int Turn; public string Text, Kind; public int? Al; }
public sealed class Airport
{
    public double Level, Up, Hi;
    /// <summary>Runway added by extensions (feet), and one being built: feet, finished on turn, paid by airline.</summary>
    public double RwyExtra, WorksFeet; public int WorksDone = -1, WorksBy = -1;
}
public sealed class Offer { public Airline Al; public Route R; }
internal sealed class ReviewCache { public Dictionary<string, short[]> Use; }

public sealed class Cfg
{
    public double F, J, Y;
    public Cfg() { }
    public Cfg(double f, double j, double y) { F = f; J = j; Y = y; }
    public Cfg Clone() => new(F, J, Y);
    public double this[string k] { get => k == "F" ? F : k == "J" ? J : Y; set { if (k == "F") F = value; else if (k == "J") J = value; else Y = value; } }
}

public sealed class Cab
{
    public double Pitch = 1, Seat, Ife;
    public Cab Clone() => new() { Pitch = Pitch, Seat = Seat, Ife = Ife };
}

public sealed class ServiceLevels { public int Meal, Drink, Extra; public ServiceLevels Clone() => new() { Meal = Meal, Drink = Drink, Extra = Extra }; }

public sealed class Livery
{
    public string Fuselage = "#ffffff", Tail = "#d6127e", Stripe = "#13242e", Engine = "#c3ced4", Style = "classic", Logo = "star", LogoColor = "#ffffff", Initials = "";
}

public sealed class Lease { public double PerTurn, Deposit; public int End; public bool Due; public int Warned; }

public sealed class Plane
{
    public int Id;
    public string Name, Type, Base;
    public Cfg Cfg;
    public Cab Cab;
    public double Built, Value, Cond = 100;
    public bool Owned;
    public Lease Lease;
}

public sealed class Flight
{
    public int Plane;
    public double T;
    public double? Rt;
    public int[] Days = new int[7];
    public int? Svc;
    public Flight Clone() => new() { Plane = Plane, T = T, Rt = Rt, Days = (int[])Days.Clone(), Svc = Svc };
}

/// <summary>A timetable entry: departure time from A (local), optional return time from B, days, and the pool of aircraft.</summary>
public sealed class SchedSlot
{
    public double T;
    public double? Rt;
    public int[] Days = new int[7];
    public List<int> Planes = new();
    public SchedSlot Clone() => new() { T = T, Rt = Rt, Days = (int[])Days.Clone(), Planes = new List<int>(Planes) };
}

public sealed class Fares
{
    public double F, J, Y;
    public double this[string k] => k == "F" ? F : k == "J" ? J : Y;
    public Fares Clone() => new() { F = F, J = J, Y = Y };
}

public sealed class Route
{
    public int Id;
    public string A, B;
    public List<string> Stops = new();
    public Fares Fares = new();
    public List<Flight> Flights = new();
    public List<SchedSlot> Sched;
    public ServiceLevels Svc;
    public int? Opened;
    public string Suspended;
    public double? Ema, Lfm;
    public bool Keep;

    // caches
    internal string LegsKey;
    internal List<(string a, string b, double d)> LegsCache;
    internal string TripSig;
    internal List<Trip> TripCache;

    /// <summary>A deep copy of the saved fields (what JSON.parse(JSON.stringify(r)) does in the JS).</summary>
    public Route JsonCopy() => new()
    {
        Id = Id, A = A, B = B, Stops = new List<string>(Stops), Fares = Fares.Clone(),
        Flights = Flights.ConvertAll(f => f.Clone()), Sched = Sched?.ConvertAll(s => s.Clone()), Svc = Svc?.Clone(),
        Opened = Opened, Suspended = Suspended, Ema = Ema, Lfm = Lfm, Keep = Keep,
    };
}

public sealed class Trip
{
    public int Route, Plane, Day, RetDay;
    public string A, B, Type;
    public Cfg Cfg;
    public double TLocal, Dep, ArrB, RetDep, ArrA, End, Blk, RetLocal, ArrLocal, ArrALocal;
}

public sealed class OrderItem { public int T; public double Left; public bool Done; }

public sealed class Order
{
    public int Id, Delivered;
    public string Type, Plan;
    public Cfg Cfg;
    public Cab Cab;
    public double Qty, Unit, Paid;
    public List<OrderItem> Items = new();
}

public sealed class Loan { public int Id, Start; public string Bank; public double Prin, Rate, Left, Pay; }

public sealed class UsedListing { public int Id; public string Type, Seller; public double Age, Cond, Price; public Cfg Cfg; }

public sealed class Staff
{
    public static readonly string[] Keys = { "pilots", "cabin", "mechanics", "ground", "office" };
    public const int Pilots = 0, CabinCrew = 1, Mechanics = 2, Ground = 3, Office = 4;
    public double[] Pay = { 1, 1, 1, 1, 1 };
    public double[] Morale = { 65, 65, 65, 65, 65 };
    public double Training = 1;
}

public sealed class Programs { public bool Ffp; public double Catering = 1, Sponsor; }

public sealed class AiState { public int Next; public double FareF = 1, Ambition; public string Multi; public int? Shrink; }

public sealed class CfgPref { public Cfg Cfg; public Cab Cab; }

public sealed class HistoryEntry
{
    public int Turn, Fleet, Routes;
    public string Date;
    public double Revenue, Costs, Profit, Cash, Debt, Pax, Brand, Rpk, Ask, Capex;
    public double RevPax, RevMail, RevCargo; // player only, for the income statement
    public OrderedMap<string, double> Cost;
}

public sealed class RouteReport
{
    public string Suspended;
    public double D, PaxLocal, PaxConn, ConnRev, Pax, Seats, Lf, Demand, Mail, Cargo, Rev, Cost, Profit, Market, Share, Rivals, Flights, Maturity, MailPay;
    public DayStats[][] Days;
    /// <summary>The player's routes only: ticket revenue and each cost line (for the route money breakdown).</summary>
    public double RevTickets;
    public OrderedMap<string, double> Costs;
    /// <summary>The player's routes only: local passengers by traveller type, and by cabin (first, business, economy).</summary>
    public double[] Types, Cabins;

    public static RouteReport ForSuspended(string why) => new()
    {
        Suspended = why, D = double.NaN, PaxLocal = double.NaN, PaxConn = double.NaN, ConnRev = double.NaN, Pax = double.NaN, Seats = double.NaN,
        Lf = double.NaN, Demand = double.NaN, Mail = double.NaN, Cargo = double.NaN, Rev = double.NaN, Cost = double.NaN, Profit = double.NaN,
        Market = double.NaN, Share = double.NaN, Rivals = double.NaN, Flights = double.NaN, Maturity = double.NaN,
    };
}

public sealed class DayStats { public double Seats, Pax, N; }

public sealed class StrikeInfo { public string K; public double Cut; }

/// <summary>An airline's report for one turn.</summary>
public sealed class TurnReport
{
    public int Turn;
    public string Date;
    public double RevPax, RevMail, RevCargo;
    public double RevF, RevJ, RevY, RevConn;
    public OrderedMap<string, double> Cost = new();
    public Dictionary<int, RouteReport> Routes = new();
    public double Pax, Rpk, Ask;
    public List<string> Holidays;
    public StrikeInfo Strike;
    public double Revenue, Costs, Profit, Principal, Capex, Depreciation, CashFlow, BrandTarget;
    public OrderedMap<string, double> Flow;
    public double Lf; // for rivals' summary: rpk / ask
}

public sealed class Airline
{
    public int Id;
    public string Name = "Airline", Code = "", Home, Kind = "legacy", Status = "active", Preset, Color;
    public Livery Livery;
    public bool Real, Player, OwnerControlled;
    public int Founded, ShipNo = 1, Bailouts, NegRun, Recaps;
    /// <summary>Turn of the last government rescue that made the news (new rules: later top-ups are quiet subsidies).</summary>
    public int LastRescue = -9999;
    /// <summary>Year the airline was really founded (real airlines may predate the game), for the brand's age.</summary>
    public double Since;
    /// <summary>Shares held in other airlines: airline id → fraction owned (new rules).</summary>
    public Dictionary<int, double> Stakes;
    public double Cash, Brand = 3, AdLevel, Maint = 1, Distress, StrikePenalty, Size, Year, Capital;
    /// <summary>Staff per flight against normal (player setting, 0.85-1.15).</summary>
    public double Staffing = 1;
    /// <summary>Advertising budgets by market and channel (player).</summary>
    public List<AdBudget> Ads = new();
    /// <summary>Awareness from advertising by market ("C:Country" or city id), 0-1.</summary>
    public Dictionary<string, double> Aware = new();
    public int? Owner, BankruptUntil, MergedInto, Ended;
    public List<Loan> Loans = new();
    public OrderedMap<string, string> Hubs = new();
    public List<string> Offices = new();
    public OrderedMap<string, OrderedMap<string, bool>> Amenities = new();
    public List<Plane> Fleet = new();
    public List<Order> Orders = new();
    public List<Route> Routes = new();
    public List<HistoryEntry> History = new();
    public TurnReport Last;
    public Staff Staff = new();
    public Programs Prog = new();
    public OrderedMap<string, double> Flow = new();
    public AiState Ai;
    public Dictionary<string, CfgPref> CfgPref;
    public List<TurnReport> Reps;

    // caches
    internal Dictionary<int, Plane> PlaneMap;
    internal List<Plane> PlaneMapList;
    internal int PlaneMapCount;
    internal int NatTurn = int.MinValue;
    internal string NatCache;
    internal Engine.OpsInfo OpsCache; internal int OpsTurn = int.MinValue;
    internal Dictionary<string, double> AwareCity; internal int AwareTurn = int.MinValue; internal double NetAware;
}

/// <summary>A dictionary that remembers insertion order, like a JS object with string keys.</summary>
public sealed class OrderedMap<TK, TV> : System.Collections.Generic.IEnumerable<KeyValuePair<TK, TV>>
{
    readonly Dictionary<TK, int> _idx = new();
    readonly List<TK> _keys = new();
    readonly List<TV> _vals = new();
    readonly List<bool> _live = new();
    int _count;

    public int Count => _count;
    public bool ContainsKey(TK k) => _idx.ContainsKey(k);
    public bool TryGetValue(TK k, out TV v)
    {
        if (_idx.TryGetValue(k, out int i)) { v = _vals[i]; return true; }
        v = default; return false;
    }
    public TV Get(TK k) => _idx.TryGetValue(k, out int i) ? _vals[i] : default;
    public TV this[TK k]
    {
        get => Get(k);
        set
        {
            if (_idx.TryGetValue(k, out int i)) _vals[i] = value;
            else { _idx[k] = _keys.Count; _keys.Add(k); _vals.Add(value); _live.Add(true); _count++; }
        }
    }
    public bool Remove(TK k)
    {
        if (!_idx.TryGetValue(k, out int i)) return false;
        _idx.Remove(k); _live[i] = false; _vals[i] = default; _count--;
        return true;
    }
    public IEnumerable<TK> Keys { get { for (int i = 0; i < _keys.Count; i++) if (_live[i]) yield return _keys[i]; } }
    public IEnumerable<TV> Values { get { for (int i = 0; i < _keys.Count; i++) if (_live[i]) yield return _vals[i]; } }
    public IEnumerator<KeyValuePair<TK, TV>> GetEnumerator()
    {
        for (int i = 0; i < _keys.Count; i++) if (_live[i]) yield return new KeyValuePair<TK, TV>(_keys[i], _vals[i]);
    }
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    public List<TK> KeyList() { var l = new List<TK>(_count); foreach (var k in Keys) l.Add(k); return l; }
}
