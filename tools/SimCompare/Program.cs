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
int seed = args.Length > 0 ? int.Parse(args[0]) : 12345;
int years = args.Length > 1 ? int.Parse(args[1]) : 20;
string outFile = args.Length > 2 ? args[2] : "cs.jsonl";
string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
if (!File.Exists(Path.Combine(root, "data", "cities.json"))) root = Directory.GetCurrentDirectory();

var data = GameData.Load(Path.Combine(root, "data"), null);
var E = new Engine(data, seed);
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
