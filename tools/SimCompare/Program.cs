// Runs the C# simulation on the same fixed scenario as tools/compare/run-js.js and writes one JSON line per turn.
// Usage: dotnet run -c Release -- <seed> <years> <out.jsonl>
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using AirlineManager.Sim;

if (args.Length > 0 && args[0] == "sorttest")
{
    var r = new JsRandom(777); var lines = new List<string>();
    for (int k = 0; k < 3000; k++)
    {
        int n = 1 + (int)Math.Floor(r.Next() * (k % 3 == 0 ? 400 : 30));
        var a = new List<double>(); for (int i = 0; i < n; i++) a.Add(Math.Floor(r.Next() * 50));
        int mode = k % 3; var idx = a.Select((v, i) => (v, i)).ToList();
        JsSort.Sort(idx, (x, y) => mode == 0 ? x.v - y.v : mode == 1 ? (x.v + r.Next() * 20) - (y.v + r.Next() * 20) : y.v - x.v);
        lines.Add(string.Join(",", idx.Select(x => x.i)));
    }
    Console.WriteLine(string.Join("\n", lines));
    return;
}
if (args.Length > 0 && args[0] == "adtest")
{
    string rootA = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    var dataA = GameData.Load(Path.Combine(rootA, "data"), null);
    foreach (var (label, ads, staffing, pay) in new[] { ("no ads", 0.0, 1.0, 1.0), ("London posters $15k", 15000.0, 1.0, 1.0), ("London posters $40k", 40000.0, 1.0, 1.0), ("pay +10%", 0.0, 1.0, 1.1), ("staffing +15%", 0.0, 1.15, 1.0), ("staffing -15%", 0.0, 0.85, 1.0), ("pay -10%", 0.0, 1.0, 0.9) })
    {
        int seedA = int.TryParse(Environment.GetEnvironmentVariable("AD_SEED"), out var sa) ? sa : 7;
        var e = new Engine(dataA, seedA) { RivalsEnabled = true, Classic = Environment.GetEnvironmentVariable("CLASSIC") == "1" };
        var s = e.NewGame(new Engine.NewGameOptions { Name = "Ad Air", Home = "LHR", Preset = "normal" });
        var m = e.Me(s);
        foreach (var dest in new[] { "LBG", "AMS", "DUB" })
        {
            var L = s.Used.First(x => e.ACI[x.Type].Range >= 700 && x.Price < m.Cash * 0.3); e.BuyUsed(s, m, L.Id);
            var r = new Route { A = "LHR", B = dest, Stops = new(), Fares = e.DefaultFares(e.Dist("LHR", dest), 1945), Flights = new() };
            e.AutoSchedule(s, m, r, 2, new List<Plane> { m.Fleet[^1] }, null, null); e.SaveRoute(s, m, r, openOffices: true);
        }
        if (ads > 0) m.Ads.Add(new AdBudget { Market = "LHR", Ch = "posters", Amt = ads });
        m.Staffing = staffing; for (int k = 0; k < 5; k++) m.Staff.Pay[k] = pay;
        double pax = 0, profit = 0;
        int yrs = int.TryParse(Environment.GetEnvironmentVariable("AD_YEARS"), out var yy) ? yy : 3; for (int i = 0; i < 26 * yrs; i++) { var rep = e.EndTurn(s); if (i >= 26 * (yrs - 1)) { pax += rep.Pax; profit += rep.Profit; } }
        var o = e.Ops(s, m, true);
        Console.WriteLine($"{label,-22} London known {e.CityAware(s, m, "LHR"):P0} network {e.NetAware(s, m):P0} brand {m.Brand:0.0} | on time {o.Punctuality:P0} flown {o.Completion:P1} service {o.Service:0.00} leaving {o.Turnover:P0} morale {m.Staff.Morale.Average():0} | 3rd year pax {pax:0} profit {profit / 1e3:0}k");
    }
    return;
}
if (args.Length > 0 && args[0] == "newstest")
{
    string rootN = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    var en = new Engine(GameData.Load(Path.Combine(rootN, "data"), null), 5);
    var sn = en.NewGame(new Engine.NewGameOptions { Name = "News Air", Home = "LHR", Preset = "normal", Turn = 26 });
    int nYears = args.Length > 1 ? int.Parse(args[1]) : 15;
    for (int i = 0; i < 26 * nYears; i++) en.EndTurn(sn);
    foreach (var n in Enumerable.Reverse(sn.News).Where(n => n.Kind == "aircraft")) Console.WriteLine($"{en.YearFrac(n.Turn):0.00}  {n.Text}");
    return;
}
if (args.Length > 0 && args[0] == "savetest")
{
    string root0 = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    var data0 = GameData.Load(Path.Combine(root0, "data"), null);
    var e1 = new Engine(data0, 99);
    var s1 = e1.NewGame(new Engine.NewGameOptions { Name = "Save Air", Home = "LHR", Preset = "normal" });
    var m1 = e1.Me(s1);
    var L0 = s1.Used.First(x => e1.ACI[x.Type].Range >= 400 && x.Price < m1.Cash * 0.4); e1.BuyUsed(s1, m1, L0.Id);
    var r0 = new Route { A = "LHR", B = "LBG", Stops = new(), Fares = e1.DefaultFares(e1.Dist("LHR", "LBG"), 1945), Flights = new() };
    e1.AutoSchedule(s1, m1, r0, 2, new List<Plane> { m1.Fleet[^1] }, null, null); e1.SaveRoute(s1, m1, r0, openOffices: true);
    for (int i = 0; i < 26 * 10; i++) e1.EndTurn(s1);
    string file = Path.Combine(Path.GetTempPath(), "airline-savetest.sav");
    var sw0 = Stopwatch.StartNew();
    SaveGame.Write(file, e1, s1, "test");
    Console.WriteLine($"saved {new FileInfo(file).Length / 1024} KB in {sw0.ElapsedMilliseconds} ms");
    var e2 = new Engine(data0, 1); sw0.Restart();
    var s2 = SaveGame.Read(file, e2);
    Console.WriteLine($"loaded in {sw0.ElapsedMilliseconds} ms; header {SaveGame.ReadHeader(file).Airline}");
    bool same = true;
    for (int i = 0; i < 26 * 5; i++)
    {
        e1.EndTurn(s1); e2.EndTurn(s2);
        foreach (var a in s1.Airlines)
        {
            var b = s2.Airlines.FirstOrDefault(x => x.Id == a.Id);
            if (b == null || Math.Abs(a.Cash - b.Cash) > 1e-6 * Math.Max(1, Math.Abs(a.Cash))) { Console.WriteLine($"DIFF turn {s1.Turn} {a.Name}: {a.Cash} vs {b?.Cash}"); same = false; break; }
        }
        if (!same) break;
    }
    Console.WriteLine(same ? $"SAVE TEST PASS: identical for 5 more years ({s1.Airlines.Count} airlines)" : "SAVE TEST FAIL");
    return;
}
int seed = args.Length > 0 ? int.Parse(args[0]) : 12345;
int years = args.Length > 1 ? int.Parse(args[1]) : 20;
string outFile = args.Length > 2 ? args[2] : "cs.jsonl";
string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
if (!File.Exists(Path.Combine(root, "data", "cities.json"))) root = Directory.GetCurrentDirectory();

var data = GameData.Load(Path.Combine(root, "data"), null);
var E = new Engine(data, seed) { Classic = Environment.GetEnvironmentVariable("NEW_RULES") != "1" };
var log = new List<string>();
var st = E.NewGame(new Engine.NewGameOptions { Name = "Test Air", Home = "LHR", Preset = "normal" });
var me = E.Me(st);
int traceTurn = int.TryParse(Environment.GetEnvironmentVariable("TRACE_TURN"), out var tt0) ? tt0 : -1;
var traceLines = new List<string>();
E.Rivals.Trace = msg => { if (st.Turn == traceTurn) traceLines.Add(msg + " #" + E.Rand.Count); };

void BuyAndOpen(string dest, int nPlanes, double perDay)
{
    double d = E.Dist("LHR", dest), yf = E.YearFrac(st.Turn);
    var bought = new List<Plane>();
    foreach (var L in st.Used.ToList())
    {
        if (bought.Count >= nPlanes) break;
        var a = E.ACI[L.Type];
        if (a.Range < d * 1.1 || a.Seats < 20 || L.Price > me.Cash * 0.4) continue;
        int before = me.Fleet.Count;
        var err = E.BuyUsed(st, me, L.Id);
        if (err == null && me.Fleet.Count > before) bought.Add(me.Fleet[^1]);
    }
    if (bought.Count == 0) { log.Add($"t{st.Turn} no aircraft for {dest}"); return; }
    var r = new Route { A = "LHR", B = dest, Stops = new List<string>(), Fares = E.DefaultFares(d, yf), Flights = new List<Flight>() };
    E.AutoSchedule(st, me, r, perDay, bought, null, null);
    var e2 = E.SaveRoute(st, me, r, openOffices: true);
    log.Add($"t{st.Turn} {dest}: bought {string.Join(",", bought.Select(p => p.Type))}, flights {r.Flights.Count}, {e2 ?? "ok"}");
}

string Dump()
{
    var rows = new List<string>();
    string J(params object[] x) => JsonSerializer.Serialize(x);
    foreach (var a in st.Airlines)
    {
        rows.Add(J(a.Id, a.Name, a.Status, a.Cash, a.Brand, string.Join(",", a.Hubs.Keys), string.Join(",", a.Offices)));
        foreach (var r in a.Routes)
        {
            RouteReport L = null; a.Last?.Routes?.TryGetValue(r.Id, out L);
            rows.Add(J(" r", r.Id, r.A, r.B, string.Join(",", r.Stops), r.Suspended ?? "", r.Flights.Count, string.Join(" ", r.Flights.Select(f => f.Plane + "@" + f.T + ":" + string.Join("", f.Days))), r.Fares.Y, L != null ? L.Pax : -1, L != null ? L.Rev : -1));
        }
        foreach (var p in a.Fleet) rows.Add(J(" p", p.Id, p.Type, p.Base ?? "", p.Cond, p.Built));
    }
    return "[" + string.Join(",\n", rows) + "]";
}
using var w = new StreamWriter(outFile);
var sw = Stopwatch.StartNew();
BuyAndOpen("LBG", 2, 3);
int endTurn = years * 26;
while (st.Turn < endTurn && st.Over == null)
{
    if (st.Turn == 130) BuyAndOpen("AMS", 1, 2);
    if (st.Turn == 390) BuyAndOpen("CIA", 2, 1);
    int dumpTurn = int.TryParse(Environment.GetEnvironmentVariable("DUMP_TURN"), out var dt) ? dt : -1;
    if (st.Turn == dumpTurn) File.WriteAllText(outFile + ".pre.json", Dump());
    E.EndTurn(st);
    if (st.Turn == dumpTurn + 1) File.WriteAllText(outFile + ".dump.json", Dump());
    var al = st.Airlines.Select(a => { var h = a.History.Count > 0 ? a.History[^1] : null; return new object[] { a.Id, a.Name, a.Status, a.Cash, a.Fleet.Count, a.Routes.Count, h?.Revenue ?? 0, h?.Costs ?? 0, h?.Profit ?? 0, h?.Pax ?? 0, a.Brand }; }).ToList();
    w.WriteLine(JsonSerializer.Serialize(new { t = st.Turn, seed = st.Seed, nextId = st.NextId, used = st.Used.Count, news = st.News.Count, al }));
    if (st.Turn % 26 == 0) Console.Error.WriteLine($"year {JsDate.Year(E.DateOf(st.Turn))} airlines {st.Airlines.Count(a => a.Status == "active")} {sw.Elapsed.TotalSeconds:F0}s");
}
if (traceLines.Count > 0) File.WriteAllText(outFile + ".trace", string.Join("\n", traceLines) + "\n");
File.WriteAllText(outFile + ".log", string.Join("\n", log) + "\n");
Console.WriteLine(string.Join("\n", log));
foreach (var e in E.Rivals.ReviewErrors.Take(10)) Console.WriteLine("review error: " + e);
