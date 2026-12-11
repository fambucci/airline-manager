using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace AirlineManager.Globe;

/// <summary>
/// Map data for the globe, independent of Godot: elevation, historical country shapes (CShapes 2.0 TopoJSON),
/// lakes, rivers, and the naming and colour rules in data/map/names.json.
/// </summary>
public sealed class WorldMap
{
    public int ElevW, ElevH;
    public short[] Elevation; // metres, rows north to south

    // TopoJSON arcs decoded to lon/lat
    public List<double[]> ArcLon = new(), ArcLat = new();
    public sealed class Shape
    {
        public string RawName, BaseName;
        public double Start, End;
        public List<List<int[]>> Polygons = new(); // polygon -> rings -> arc refs (negative = reversed, ~i)
        public HashSet<int> Arcs = new();
        // territories from extra_shapes.json have their own outlines instead of shared arcs
        public List<List<(double lon, double lat)>> Rings;
        public List<(double until, string country)> Sov; // drawn in this country's colour
        public bool Border;                              // outline drawn (it has land borders)
    }
    public List<Shape> Shapes = new();
    public List<List<(double lon, double lat)>> Rivers = new();
    /// <summary>A lake or reservoir: outline rings (outer first, then islands), triangles over all ring points, and the years it exists.</summary>
    public sealed class LakeShape
    {
        public string Name; public int Rank; public double From = double.NegativeInfinity, To = double.PositiveInfinity;
        public List<List<(double lon, double lat)>> Rings = new();
        public (double lon, double lat)[] Pts; public int[] Tri;
        public bool ExistsIn(double yf) => yf >= From && yf < To;
    }
    public List<LakeShape> Lakes = new();

    // names and colours
    sealed class Rename { public string From, To; public double Until; }
    sealed class ColonyStep { public double Until; public string Name, Ruler; }
    readonly List<Rename> _renames = new();
    readonly Dictionary<string, List<ColonyStep>> _colonies = new();
    public readonly Dictionary<string, (string fill, string label)> Empires = new();
    readonly Dictionary<string, string> _metro = new();
    readonly Dictionary<string, string> _deps = new();
    double _metroUntil = 1976;
    public List<string> Palette = new();
    public string Neutral = "#c8c0ae", Lake = "#7fa3bb";

    public static WorldMap Load(string mapDir)
    {
        var m = new WorldMap();
        m.LoadElevation(Path.Combine(mapDir, "elevation.bin"));
        m.LoadBorders(Path.Combine(mapDir, "borders.json"));
        m.Lakes = LoadLakes(Path.Combine(mapDir, "lakes.json"));
        m.Rivers = LoadLines(Path.Combine(mapDir, "rivers.json"));
        m.LoadNames(Path.Combine(mapDir, "names.json"));
        m.LoadExtra(Path.Combine(mapDir, "extra_shapes.json"));
        return m;
    }

    void LoadElevation(string file)
    {
        using var z = new ZLibStream(File.OpenRead(file), CompressionMode.Decompress);
        var br = new BinaryReader(z);
        if (new string(br.ReadChars(4)) != "ELV1") throw new Exception("Bad elevation file");
        ElevW = br.ReadInt32(); ElevH = br.ReadInt32();
        var bytes = br.ReadBytes(ElevW * ElevH * 2);
        Elevation = new short[ElevW * ElevH];
        Buffer.BlockCopy(bytes, 0, Elevation, 0, bytes.Length);
    }

    void LoadBorders(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        var root = doc.RootElement;
        var tr = root.GetProperty("transform");
        double sx = tr.GetProperty("scale")[0].GetDouble(), sy = tr.GetProperty("scale")[1].GetDouble();
        double tx = tr.GetProperty("translate")[0].GetDouble(), ty = tr.GetProperty("translate")[1].GetDouble();
        foreach (var arc in root.GetProperty("arcs").EnumerateArray())
        {
            int n = arc.GetArrayLength(); var lo = new double[n]; var la = new double[n];
            long x = 0, y = 0; int i = 0;
            foreach (var p in arc.EnumerateArray()) { x += p[0].GetInt64(); y += p[1].GetInt64(); lo[i] = x * sx + tx; la[i] = y * sy + ty; i++; }
            ArcLon.Add(lo); ArcLat.Add(la);
        }
        foreach (var g in root.GetProperty("objects").GetProperty("c").GetProperty("geometries").EnumerateArray())
        {
            var pr = g.GetProperty("properties");
            var s = new Shape { RawName = pr.GetProperty("n").GetString(), Start = pr.GetProperty("s").GetDouble(), End = pr.GetProperty("e").GetDouble() + EndPad };
            int cut = s.RawName.IndexOf(" (", StringComparison.Ordinal);
            s.BaseName = cut > 0 ? s.RawName[..cut] : s.RawName;
            string type = g.GetProperty("type").GetString();
            var arcs = g.GetProperty("arcs");
            IEnumerable<JsonElement> polys = type == "Polygon" ? new[] { arcs } : type == "MultiPolygon" ? arcs.EnumerateArray() : Array.Empty<JsonElement>();
            foreach (var poly in polys)
            {
                var rings = new List<int[]>();
                foreach (var ring in poly.EnumerateArray())
                {
                    var r = ring.EnumerateArray().Select(a => a.GetInt32()).ToArray();
                    rings.Add(r);
                    foreach (var a in r) s.Arcs.Add(a < 0 ? ~a : a);
                }
                s.Polygons.Add(rings);
            }
            Shapes.Add(s);
        }
    }

    static List<LakeShape> LoadLakes(string file)
    {
        var outl = new List<LakeShape>();
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        double q = doc.RootElement.GetProperty("scale").GetDouble();
        foreach (var e in doc.RootElement.GetProperty("lakes").EnumerateArray())
        {
            var l = new LakeShape { Name = e.GetProperty("n").GetString(), Rank = e.GetProperty("r").GetInt32() };
            if (e.TryGetProperty("f", out var f)) l.From = f.GetDouble();
            if (e.TryGetProperty("t", out var t)) l.To = t.GetDouble();
            var pts = new List<(double, double)>();
            foreach (var r in e.GetProperty("rings").EnumerateArray())
            {
                var ring = new List<(double, double)>();
                var a = r.EnumerateArray().Select(x => x.GetInt32()).ToArray();
                for (int i = 0; i + 1 < a.Length; i += 2) ring.Add((a[i] / q, a[i + 1] / q));
                l.Rings.Add(ring); pts.AddRange(ring);
            }
            l.Pts = pts.ToArray();
            l.Tri = e.GetProperty("tri").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            outl.Add(l);
        }
        return outl;
    }

    static List<List<(double, double)>> LoadLines(string file)
    {
        var outl = new List<List<(double, double)>>();
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        foreach (var f in doc.RootElement.GetProperty("features").EnumerateArray())
        {
            if (!f.TryGetProperty("geometry", out var g) || g.ValueKind != JsonValueKind.Object) continue;
            string t = g.GetProperty("type").GetString(); var c = g.GetProperty("coordinates");
            void Line(JsonElement l) => outl.Add(l.EnumerateArray().Select(p => (p[0].GetDouble(), p[1].GetDouble())).ToList());
            switch (t)
            {
                case "LineString": Line(c); break;
                case "MultiLineString": foreach (var l in c.EnumerateArray()) Line(l); break;
                case "Polygon": foreach (var l in c.EnumerateArray()) Line(l); break; // rings; holes handled by even-odd fill
                case "MultiPolygon": foreach (var p in c.EnumerateArray()) foreach (var l in p.EnumerateArray()) Line(l); break;
            }
        }
        return outl;
    }

    // CShapes end dates are the last day a shape existed; it lasts until the next day (plus half a day for rounding)
    const double EndPad = 1 / 365.25 + 0.0015;

    void LoadExtra(string file)
    {
        if (!File.Exists(file)) return;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        foreach (var e in doc.RootElement.GetProperty("shapes").EnumerateArray())
        {
            string name = e.GetProperty("name").GetString();
            int cut = name.IndexOf(" (", StringComparison.Ordinal);
            var s = new Shape { RawName = name, BaseName = cut > 0 ? name[..cut] : name, Start = e.GetProperty("start").GetDouble(), End = e.GetProperty("end").GetDouble(), Rings = new() };
            foreach (var r in e.GetProperty("rings").EnumerateArray())
                s.Rings.Add(r.EnumerateArray().Select(p => (p[0].GetDouble(), p[1].GetDouble())).ToList());
            if (e.TryGetProperty("sov", out var sov))
                s.Sov = sov.EnumerateArray().Select(x => (x[0].GetDouble(), x[1].GetString())).ToList();
            if (e.TryGetProperty("border", out var b)) s.Border = b.GetBoolean();
            if (e.TryGetProperty("steps", out var steps))
                _colonies[name] = steps.EnumerateArray().Select(x => new ColonyStep
                {
                    Until = x.GetProperty("until").GetDouble(), Name = x.GetProperty("name").GetString(),
                    Ruler = x.GetProperty("ruler").ValueKind == JsonValueKind.Null ? null : x.GetProperty("ruler").GetString(),
                }).ToList();
            Shapes.Add(s);
        }
    }

    /// <summary>The outer outline of each piece of a shape.</summary>
    public IEnumerable<List<(double lon, double lat)>> OuterRings(Shape s) => s.Rings ?? s.Polygons.Select(p => Ring(p[0]));

    /// <summary>For a dependency, the country whose colour it takes at this date (or null).</summary>
    public string SovAt(Shape s, double yf)
    {
        if (s.Sov == null) return _deps.TryGetValue(s.BaseName, out var d) ? d : null;
        foreach (var (until, c) in s.Sov) if (yf < until) return c;
        return null;
    }

    void LoadNames(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        var r = doc.RootElement;
        foreach (var x in r.GetProperty("rename").EnumerateArray())
            _renames.Add(new Rename { From = x.GetProperty("from").GetString(), To = x.GetProperty("to").GetString(), Until = x.GetProperty("until").GetDouble() });
        foreach (var c in r.GetProperty("colonies").EnumerateObject())
            _colonies[c.Name] = c.Value.EnumerateArray().Select(x => new ColonyStep
            {
                Until = x.GetProperty("until").GetDouble(), Name = x.GetProperty("name").GetString(),
                Ruler = x.GetProperty("ruler").ValueKind == JsonValueKind.Null ? null : x.GetProperty("ruler").GetString(),
            }).ToList();
        foreach (var e in r.GetProperty("empires").EnumerateObject())
            Empires[e.Name] = (e.Value.GetProperty("fill").GetString(), e.Value.GetProperty("label").GetString());
        foreach (var e in r.GetProperty("metro").EnumerateObject()) _metro[e.Name] = e.Value.GetString();
        _metroUntil = r.GetProperty("metroUntil").GetDouble();
        if (r.TryGetProperty("dependencies", out var deps)) foreach (var e in deps.EnumerateObject()) _deps[e.Name] = e.Value.GetString();
        if (r.TryGetProperty("neutral", out var nu)) Neutral = nu.GetString();
        if (r.TryGetProperty("lake", out var lk)) Lake = lk.GetString();
        Palette = r.GetProperty("palette").EnumerateArray().Select(x => x.GetString()).ToList();
    }

    /// <summary>The name shown for a shape at a date, and the empire it belongs to (or null).</summary>
    public (string name, string empire) NameAt(Shape s, double yf)
    {
        string n = s.BaseName;
        foreach (var r in _renames) if (r.From == n && yf < r.Until) { n = r.To; break; }
        if (_colonies.TryGetValue(s.BaseName, out var steps) || _colonies.TryGetValue(n, out steps))
            foreach (var st in steps) if (yf < st.Until) return (st.Name, st.Ruler);
        if (_metro.TryGetValue(n, out var emp) && yf < _metroUntil) return (n, emp);
        return (n, null);
    }

    /// <summary>Shapes in force at a date. CShapes ends in 2019, so the last borders carry on after that.</summary>
    public List<int> ActiveShapes(double yf)
    {
        double y = Math.Min(yf, 2019.9);
        var l = new List<int>();
        for (int i = 0; i < Shapes.Count; i++) { var s = Shapes[i]; if (s.Start <= y && (s.End > y || s.End >= 2019.4)) l.Add(i); }
        return l;
    }

    public IEnumerable<(double lon, double lat)> ArcPoints(int arcRef)
    {
        int a = arcRef < 0 ? ~arcRef : arcRef; var lo = ArcLon[a]; var la = ArcLat[a];
        if (arcRef >= 0) for (int i = 0; i < lo.Length; i++) yield return (lo[i], la[i]);
        else for (int i = lo.Length - 1; i >= 0; i--) yield return (lo[i], la[i]);
    }

    public List<(double lon, double lat)> Ring(int[] arcRefs)
    {
        var pts = new List<(double, double)>();
        foreach (var a in arcRefs)
        {
            bool first = true;
            foreach (var p in ArcPoints(a)) { if (!first || pts.Count == 0) pts.Add(p); first = false; }
        }
        return pts;
    }

    /// <summary>
    /// Fills rings into an equirectangular byte map with the given value (even-odd rule, pixel centres).
    /// </summary>
    public static void FillRings(byte[] img, int W, int H, IEnumerable<List<(double lon, double lat)>> rings, byte value, List<double>[] rowBuf)
    {
        int yMin = H, yMax = -1;
        foreach (var ring in rings)
        {
            int n = ring.Count; if (n < 3) continue;
            for (int i = 0; i < n; i++)
            {
                var (lo0, la0) = ring[i]; var (lo1, la1) = ring[(i + 1) % n];
                double x0 = (lo0 + 180) / 360 * W, y0 = (90 - la0) / 180 * H, x1 = (lo1 + 180) / 360 * W, y1 = (90 - la1) / 180 * H;
                if (y0 == y1) continue;
                if (y0 > y1) { (x0, x1) = (x1, x0); (y0, y1) = (y1, y0); }
                int r0 = Math.Max(0, (int)Math.Ceiling(y0 - 0.5)), r1 = Math.Min(H - 1, (int)Math.Ceiling(y1 - 0.5) - 1);
                for (int r = r0; r <= r1; r++)
                {
                    double yc = r + 0.5, x = x0 + (x1 - x0) * (yc - y0) / (y1 - y0);
                    (rowBuf[r] ??= new List<double>()).Add(x);
                }
                if (r0 < yMin) yMin = r0; if (r1 > yMax) yMax = r1;
            }
        }
        for (int r = yMin; r <= yMax; r++)
        {
            var xs = rowBuf[r]; if (xs == null || xs.Count == 0) continue;
            xs.Sort();
            for (int k = 0; k + 1 < xs.Count; k += 2)
            {
                int a = Math.Max(0, (int)Math.Ceiling(xs[k] - 0.5)), b = Math.Min(W - 1, (int)Math.Ceiling(xs[k + 1] - 0.5) - 1);
                int row = r * W;
                for (int x = a; x <= b; x++) img[row + x] = value;
            }
            xs.Clear();
        }
    }
}
