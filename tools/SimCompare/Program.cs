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
if (args.Length > 0 && args[0] == "grouptest")
{
    string rootG = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    var dg = GameData.Load(Path.Combine(rootG, "data"), null);
    var eg = new Engine(dg, 9);
    var sg = eg.NewGame(new Engine.NewGameOptions { Name = "Group Air", Home = "LHR", Preset = "easy", Turn = 26 });
    var gme = eg.Me(sg);
    for (int i = 0; i < 26 * 4; i++) eg.EndTurn(sg);
    var target = eg.ActiveAirlines(sg).Where(a => !a.Player && eg.CanBuyShares(sg, gme, a).Ok && eg.SharePrice(sg, gme, a, 0.2) < gme.Cash * 0.5).OrderByDescending(a => a.History.TakeLast(26).Sum(h => h.Profit)).First();
    Console.WriteLine($"{target.Name}: value {eg.CompanyValue(sg, target):N0}, 10% costs {eg.SharePrice(sg, gme, target, 0.1):N0}; cash {gme.Cash:N0}");
    Console.WriteLine("buy 20%: " + (eg.BuyShares(sg, gme, target, 0.2) ?? "ok") + $", stake {eg.Stake(gme, target)}");
    var used = sg.Used.Where(x => x.Price < gme.Cash * 0.2).Take(2).ToList();
    foreach (var u in used) eg.BuyUsed(sg, gme, u.Id);
    var spare = eg.IdlePlanes(gme).Select(p => p.Id).ToList();
    Console.WriteLine($"spare aircraft {spare.Count}");
    Console.WriteLine("found: " + (eg.FoundSubsidiary(sg, gme, "Albion Regional", "MAN", "regional", 3e6, spare, null) ?? "ok"));
    var sub = eg.ActiveAirlines(sg).First(a => a.Name == "Albion Regional");
    Console.WriteLine($"sub: {sub.Fleet.Count} aircraft, {sub.Routes.Count} routes, cash {sub.Cash:N0}, owner {sub.Owner}");
    double c0 = gme.Cash;
    double divs = 0;
    for (int i = 0; i < 52; i++) { eg.EndTurn(sg); divs += gme.Last?.Flow?.Get("dividends") ?? 0; }
    Console.WriteLine($"dividends over 2 years (sum of turn flows): {divs:N0}; {target.Name} profit 12m {target.History.TakeLast(26).Sum(h => h.Profit):N0}");
    Console.WriteLine($"after 2 years: sub {sub.Status}, {sub.Fleet.Count} aircraft, {sub.Routes.Count} routes, pax {sub.Last?.Pax:N0}, cash {sub.Cash:N0}; dividends received {gme.Flow.Get("dividends"):N0}; stake in {target.Name} {eg.Stake(gme, target)}");
    Console.WriteLine("found cash-only: " + (eg.FoundSubsidiary(sg, gme, "Albion Express", "GLA", "regional", 8e6, new List<int>(), null) ?? "ok"));
    var sub2 = eg.ActiveAirlines(sg).First(a => a.Name == "Albion Express");
    for (int i = 0; i < 26; i++) eg.EndTurn(sg);
    Console.WriteLine($"cash-only sub after a year: {sub2.Status}, {sub2.Fleet.Count} aircraft, {sub2.Routes.Count} routes, pax {sub2.Last?.Pax:N0}, cash {sub2.Cash:N0}");
    string f = Path.Combine(Path.GetTempPath(), "airline-grouptest.sav");
    SaveGame.Write(f, eg, sg, "t"); var e2 = new Engine(dg, 1); var s2 = SaveGame.Read(f, e2);
    Console.WriteLine($"after load: stakes {string.Join(",", e2.Me(s2).Stakes.Select(kv => $"{kv.Key}={kv.Value}"))}");
    Console.WriteLine("merge: " + (eg.SellShares(sg, gme, target, 0.1) ?? "ok") + $", stake {eg.Stake(gme, target)}");
    return;
}
if (args.Length > 0 && args[0] == "cargotest")
{
    // share of route revenue from mail (market rate), mail contracts and cargo, all airlines, every 5 years
    string rootC = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    int nY = args.Length > 1 ? int.Parse(args[1]) : 60;
    var dc = GameData.Load(Path.Combine(rootC, "data"), null);
    if (Environment.GetEnvironmentVariable("OLDMAIL") == "1") dc.MailContract = null;
    var ec = new Engine(dc, 5) { Classic = Environment.GetEnvironmentVariable("CLASSIC") == "1" };
    var sc = ec.NewGame(new Engine.NewGameOptions { Name = "Cargo Air", Home = "LHR", Preset = "normal", Turn = 26 });
    double rev = 0, mail = 0, cont = 0, cargo = 0, mt = 0, ct = 0, prof = 0, arev = 0;
    for (int i = 0; i < 26 * nY; i++)
    {
        ec.Me(sc).Cash = Math.Max(ec.Me(sc).Cash, 1e8); ec.EndTurn(sc); if (sc.Over != null) break; double yf = ec.YearFrac(sc.Turn);
        foreach (var al in ec.ActiveAirlines(sc)) foreach (var rr in (al.Last?.Routes ?? new()).Values)
        {
            if (rr.Suspended != null || double.IsNaN(rr.Rev)) continue;
            rev += rr.Rev; mail += rr.Mail * ec.MailRate(yf) * rr.D; cargo += rr.Cargo * ec.CargoRate(yf) * rr.D; cont += rr.MailPay; mt += rr.Mail; ct += rr.Cargo;
        }
        foreach (var al in ec.ActiveAirlines(sc)) if (!al.Player && al.Last != null) { prof += al.Last.Profit; arev += al.Last.Revenue; }
        if (i % 130 == 129)
        {
            Console.Write($"margin {prof / arev:P1}  "); prof = arev = 0;
            Console.WriteLine($"{yf:0}: mail {mail / rev:P1}, contracts {cont / rev:P1}, cargo {cargo / rev:P1}; tonnes a turn: mail {mt / 130:N0}, cargo {ct / 130:N0}");
            rev = mail = cont = cargo = mt = ct = 0;
        }
    }
    return;
}
if (args.Length > 0 && args[0] == "brandtest")
{
    string rootB = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    var eb = new Engine(GameData.Load(Path.Combine(rootB, "data"), null), 77) { Classic = Environment.GetEnvironmentVariable("CLASSIC") == "1" };
    var sb = eb.NewGame(new Engine.NewGameOptions { Name = "Brand Air", Home = "MAD", Preset = "hard", Turn = 26 });
    void Show() { Console.WriteLine($"{eb.YearFrac(sb.Turn):0}: " + string.Join(", ", eb.ActiveAirlines(sb).OrderByDescending(a => a.Brand).Take(8).Select(a => $"{a.Name} {a.Brand:0}"))); }
    Show();
    for (int i = 0; i < 26 * 20; i++) { eb.EndTurn(sb); if (i % 130 == 129) Show(); }
    return;
}
if (args.Length > 0 && args[0] == "failtest")
{
    // how often airlines fail: rescues, investor money, bankruptcies, and how old and big they were
    string rootF = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    int fYears = args.Length > 1 ? int.Parse(args[1]) : 20;
    var who = new Dictionary<string, int>();
    var tally = new Dictionary<string, int>(); var ages = new List<double>(); int founded = 0, seeds = args.Length > 2 ? int.Parse(args[2]) : 3;
    for (int sd = 1; sd <= seeds; sd++)
    {
        var ef = new Engine(GameData.Load(Path.Combine(rootF, "data"), null), sd * 101) { RivalsEnabled = true, Classic = Environment.GetEnvironmentVariable("CLASSIC") == "1" };
        var sf = ef.NewGame(new Engine.NewGameOptions { Name = "Fail Air", Home = "MAD", Preset = "normal", Turn = 26 });
        var start = sf.Airlines.Count; var seenNews = new HashSet<NewsItem>(sf.News);
        for (int i = 0; i < 26 * fYears; i++)
        {
            var sw1 = Stopwatch.StartNew();
            ef.EndTurn(sf);
            if (i % 26 == 25) Console.Error.Write($"{ef.YearFrac(sf.Turn):0} {sw1.ElapsedMilliseconds}ms {ef.ActiveAirlines(sf).Count()}al | ");
            foreach (var n in sf.News.TakeWhile(n => !seenNews.Contains(n)).ToList())
            {
                seenNews.Add(n);
                string k = n.Text.Contains("government rescues") ? "government rescue" : n.Text.Contains("from its investors") ? "investor money" : n.Text.Contains("is bankrupt and up for sale") ? "bankrupt, for sale" : n.Text.Contains("has shut down") ? "shut down" : n.Text.Contains("merges into") ? "merged when failing" : null;
                if (k == null) continue;
                tally[k] = tally.GetValueOrDefault(k) + 1;
                var al = n.Al is int id ? ef.Al(sf, id) : null;
                if (al != null && k != "government rescue") ages.Add(ef.YearFrac(sf.Turn) - (al.Founded > 0 ? ef.YearFrac(al.Founded) : 1945));
                if (al != null) { string key = $"{al.Name} ({ef.CI[al.Home].Country}, {al.Kind})"; who[key] = who.GetValueOrDefault(key) + 1; }
            }
        }
        founded += sf.Airlines.Count - start;
    }
    Console.WriteLine($"{seeds} games, {fYears} years from 1946; {founded / (double)seeds:0} airlines founded a game");
    foreach (var kv in tally.OrderByDescending(kv => kv.Value)) Console.WriteLine($"  {kv.Key}: {kv.Value / (double)seeds:0.0} a game ({kv.Value / (double)seeds / fYears:0.0} a year)");
    foreach (var kv in who.OrderByDescending(kv => kv.Value).Take(15)) Console.WriteLine($"    {kv.Key}: {kv.Value / (double)seeds:0.0}");
    if (ages.Count > 0) Console.WriteLine($"  age when in trouble: median {ages.OrderBy(x => x).ElementAt(ages.Count / 2):0.0} years; under 3 years: {ages.Count(x => x < 3) * 100 / ages.Count}%");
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
