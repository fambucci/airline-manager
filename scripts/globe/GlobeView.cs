using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace AirlineManager.Globe;

/// <summary>
/// The 3D globe: terrain and sea from the elevation map, countries coloured for a given date, borders,
/// rivers, lakes and country names. Radius 1, centred on the origin. Longitude 0 faces +Z, north is +Y.
/// </summary>
public partial class GlobeView : Node3D
{
    public WorldMap Map { get; private set; }
    public double Year { get; private set; } = double.NaN;

    ShaderMaterial _surfaceMat, _borderMat, _riverMat;
    MeshInstance3D _borders, _rivers;
    MeshInstance3D _land, _lakes, _lakesSmall, _shore, _shoreSmall;
    ShaderMaterial _shoreMat;
    string _lakeKey;
    /// <summary>Lakes below this size rank (Natural Earth scalerank) always show; smaller ones only when zoomed in.</summary>
    const int SmallLakeRank = 7;
    StandardMaterial3D _landMat;
    // each country shape triangulated once, on the sphere, and reused for every year it exists
    readonly Dictionary<int, Vector3[]> _shapeTris = new();
    public int TriangulationFailures { get; private set; }
    /// <summary>Country names for the current date: name, position, area (for the map overlay).</summary>
    public List<(string name, Vector3 dir, double area)> Countries = new();

    public static Vector3 Pos(double lon, double lat, double r = 1)
    {
        double la = Mathf.DegToRad(lat), lo = Mathf.DegToRad(lon);
        return new Vector3((float)(r * Math.Cos(la) * Math.Sin(lo)), (float)(r * Math.Sin(la)), (float)(r * Math.Cos(la) * Math.Cos(lo)));
    }

    public override void _Ready()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Map = WorldMap.Load(ProjectSettings.GlobalizePath("res://data/map"));
        int W = Map.ElevW, H = Map.ElevH;

        // elevation (km) plus a blurred land mask for the coastal glow
        var mask = new float[W * H];
        for (int i = 0; i < mask.Length; i++) mask[i] = Map.Elevation[i] > 0 ? 1f : 0f;
        for (int pass = 0; pass < 3; pass++) BoxBlur(mask, W, H, 4);
        var rg = new float[W * H * 2];
        for (int i = 0; i < W * H; i++) { rg[2 * i] = Map.Elevation[i] / 1000f; rg[2 * i + 1] = mask[i]; }
        var bytes = new byte[rg.Length * 4];
        Buffer.BlockCopy(rg, 0, bytes, 0, bytes.Length);
        var elevImg = Image.CreateFromData(W, H, false, Image.Format.Rgf, bytes);
        elevImg.GenerateMipmaps();
        var elevTex = ImageTexture.CreateFromImage(elevImg);

        _surfaceMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/globe.gdshader") };
        _surfaceMat.SetShaderParameter("elev_tex", elevTex);
        _surfaceMat.SetShaderParameter("neutral_land", new Color(Map.Neutral));
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 384, Rings = 192 }, MaterialOverride = _surfaceMat });

        var atmo = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/atmosphere.gdshader") };
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.045f, Height = 2.09f, RadialSegments = 128, Rings = 64 }, MaterialOverride = atmo });

        var lineShader = GD.Load<Shader>("res://shaders/lines.gdshader");
        _borderMat = new ShaderMaterial { Shader = lineShader };
        _riverMat = new ShaderMaterial { Shader = lineShader };
        _borders = new MeshInstance3D { MaterialOverride = _borderMat };
        _rivers = new MeshInstance3D { MaterialOverride = _riverMat };
        _routes = new MeshInstance3D { MaterialOverride = new ShaderMaterial { Shader = lineShader } };
        AddChild(_routes);
        _landMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _land = new MeshInstance3D { MaterialOverride = _landMat };
        _lakes = new MeshInstance3D { MaterialOverride = _landMat };
        _lakesSmall = new MeshInstance3D { MaterialOverride = _landMat };
        _shoreMat = new ShaderMaterial { Shader = lineShader };
        _shore = new MeshInstance3D { MaterialOverride = _shoreMat };
        _shoreSmall = new MeshInstance3D { MaterialOverride = _shoreMat };
        AddChild(_land); AddChild(_rivers); AddChild(_borders); AddChild(_lakes); AddChild(_lakesSmall); AddChild(_shore); AddChild(_shoreSmall);

        var rivers = new LineBuilder();
        var riverCol = new Color(0.38f, 0.55f, 0.68f, 0.75f);
        foreach (var r in Map.Rivers) rivers.Add(r.Select(p => Pos(p.lon, p.lat, 1.0006)).ToList(), riverCol, 0.8f);
        _rivers.Mesh = rivers.Build();

        GD.Print($"Globe data ready in {sw.ElapsedMilliseconds} ms");
    }

    static void BoxBlur(float[] a, int W, int H, int r)
    {
        var tmp = new float[Math.Max(W, H)];
        for (int y = 0; y < H; y++)
        {
            int row = y * W; float s = 0;
            for (int k = -r; k <= r; k++) s += a[row + ((k % W) + W) % W];
            for (int x = 0; x < W; x++)
            {
                tmp[x] = s / (2 * r + 1);
                s += a[row + (x + r + 1) % W] - a[row + ((x - r) % W + W) % W];
            }
            Array.Copy(tmp, 0, a, row, W);
        }
        for (int x = 0; x < W; x++)
        {
            float s = 0;
            for (int k = -r; k <= r; k++) s += a[Math.Clamp(k, 0, H - 1) * W + x];
            for (int y = 0; y < H; y++)
            {
                tmp[y] = s / (2 * r + 1);
                s += a[Math.Min(H - 1, y + r + 1) * W + x] - a[Math.Max(0, y - r) * W + x];
            }
            for (int y = 0; y < H; y++) a[y * W + x] = tmp[y];
        }
    }

    MeshInstance3D _routes;

    /// <summary>A route to draw: its stops in order, colour (sRGB) and width in pixels.</summary>
    public record struct RouteLine(List<Vector3> Stops, Color Colour, float Width);

    /// <summary>Draw routes as arcs that rise above the globe, higher for longer flights.</summary>
    public void SetRoutes(IEnumerable<RouteLine> routes)
    {
        var lb = new LineBuilder();
        foreach (var r in routes)
        {
            var col = r.Colour.SrgbToLinear();
            for (int i = 0; i + 1 < r.Stops.Count; i++) lb.Add(Arc(r.Stops[i], r.Stops[i + 1]), col, r.Width);
        }
        _routes.Mesh = lb.Build();
    }

    /// <summary>A route follows the great circle, lying flat just above the surface.</summary>
    static List<Vector3> Arc(Vector3 a, Vector3 b)
    {
        a = a.Normalized(); b = b.Normalized();
        float ang = a.AngleTo(b);
        int n = Math.Max(2, (int)(ang / 0.012f));
        var pts = new List<Vector3>(n + 1);
        for (int i = 0; i <= n; i++) pts.Add(a.Slerp(b, i / (float)n) * 1.0015f);
        return pts;
    }

    string _mapKey;

    /// <summary>Redraw countries, borders and names for a date (fractional year). Returns false when nothing changed.</summary>
    /// <summary>Map mode: countries coloured by Cold War bloc instead of each its own colour (bloc of a country name and year).</summary>
    public Func<string, double, string> BlocOf;
    public bool ByBloc;
    static readonly Dictionary<string, Color> BlocColours = new()
    {
        ["W"] = new Color("#8fa9c4"), ["S"] = new Color("#c98f86"), ["C"] = new Color("#b5767a"), ["N"] = new Color("#c9b98d"), ["B"] = new Color("#a4a4a4"),
    };
    public void Recolour() { _mapKey = null; SetYear(Year); }

    public bool SetYear(double yf)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Year = yf;
        var active = Map.ActiveShapes(yf);
        int W = Map.ElevW, H = Map.ElevH;

        // names, empires, and neighbours (shapes sharing an arc)
        SetLakes(yf);
        var info = active.Select(i => Map.NameAt(Map.Shapes[i], yf)).ToList();
        string key = (ByBloc ? $"bloc{Math.Floor(yf * 4)}|" : "") + string.Join("|", active.Select((i, k) => $"{i}:{info[k].name}:{info[k].empire}:{Map.SovAt(Map.Shapes[i], yf)}"));
        if (key == _mapKey) return false;
        _mapKey = key;
        var owners = new Dictionary<int, List<int>>();
        for (int k = 0; k < active.Count; k++)
            foreach (var a in Map.Shapes[active[k]].Arcs) { if (!owners.TryGetValue(a, out var l)) owners[a] = l = new List<int>(); l.Add(k); }
        var nb = active.Select(_ => new HashSet<int>()).ToList();
        foreach (var l in owners.Values) foreach (var x in l) foreach (var y in l) if (x != y) nb[x].Add(y);

        // colours: empires share their colour; other countries keep a stable preferred colour unless a neighbour has it
        var colour = new Color[active.Count];
        var pal = Map.Palette.Select(h => new Color(h)).ToList();
        var pick = Enumerable.Repeat(-1, active.Count).ToArray();
        for (int k = 0; k < active.Count; k++) if (info[k].empire != null && Map.Empires.TryGetValue(info[k].empire, out var e)) colour[k] = new Color(e.fill);
        foreach (int k in Enumerable.Range(0, active.Count).Where(k => info[k].empire == null).OrderByDescending(k => nb[k].Count).ThenBy(k => info[k].name, StringComparer.Ordinal))
        {
            int pref = (int)(StableHash(info[k].name) % (uint)pal.Count);
            for (int t = 0; t < pal.Count; t++)
            {
                int c = (pref + t) % pal.Count;
                if (!nb[k].Any(j => pick[j] == c)) { pick[k] = c; break; }
            }
            if (pick[k] < 0) pick[k] = pref;
            colour[k] = pal[pick[k]];
        }
        // dependencies (Greenland, the Falklands, Guam...) take the colour of the country that holds them
        for (int k = 0; k < active.Count; k++)
        {
            string sov = Map.SovAt(Map.Shapes[active[k]], yf);
            if (sov == null) continue;
            int owner = info.FindIndex(x => x.name == sov);
            if (owner >= 0) colour[k] = colour[owner];
        }

        if (ByBloc && BlocOf != null)
            for (int k = 0; k < active.Count; k++)
            {
                string who = Map.SovAt(Map.Shapes[active[k]], yf) ?? info[k].name;
                // colonies belong to their empire's side (all the colonial powers were in the West)
                string bloc = info[k].empire != null ? "W" : BlocOf(who, yf);
                if (BlocColours.TryGetValue(bloc, out var bc)) colour[k] = bc;
            }

        // country shapes, as triangles on the sphere
        var tris = new List<Vector3>(); var cols = new List<(int end, Color c)>();
        for (int k = 0; k < active.Count; k++)
        {
            tris.AddRange(ShapeTriangles(active[k]));
            cols.Add((tris.Count, colour[k]));
        }
        int ci = 0;
        _land.Mesh = TriangleMesh(tris, i => { while (i >= cols[ci].end) ci++; return cols[ci].c; }, tris.Count);

        // borders: arcs shared by two shapes in force; lighter between parts of one empire
        var lb = new LineBuilder();
        var borderCol = new Color(0.24f, 0.20f, 0.17f, 0.8f); var empireCol = new Color(0.24f, 0.20f, 0.17f, 0.35f);
        foreach (var (arc, l) in owners)
        {
            if (l.Count < 2) continue;
            bool sameEmpire = info[l[0]].empire != null && info[l[0]].empire == info[l[1]].empire;
            var pts = Map.ArcPoints(arc).Select(p => Pos(p.lon, p.lat, 1.0008)).ToList();
            lb.Add(pts, sameEmpire ? empireCol : borderCol, sameEmpire ? 0.9f : 1.3f);
        }
        // small territories with land borders (Andorra, Gibraltar, Macau...) get an outline
        foreach (int k in Enumerable.Range(0, active.Count).Where(k => Map.Shapes[active[k]].Border))
            foreach (var ring in Map.OuterRings(Map.Shapes[active[k]]))
                lb.Add(ring.Append(ring[0]).Select(p => Pos(p.lon, p.lat, 1.0008)).ToList(), borderCol, 1.1f);
        _borders.Mesh = lb.Build();

        // country names at the centre of each country's largest piece
        var byName = new Dictionary<string, (Vector3 dir, double area)>();
        for (int k = 0; k < active.Count; k++)
        {
            var s = Map.Shapes[active[k]];
            foreach (var ring in Map.OuterRings(s))
            {
                var (lon, lat, area) = Centroid(ring);
                string n = info[k].name;
                if (!byName.TryGetValue(n, out var cur) || area > cur.area) byName[n] = (Pos(lon, lat), area);
            }
        }
        Countries = byName.Select(kv => (kv.Key, kv.Value.dir, kv.Value.area)).ToList();
        GD.Print($"Map for {yf:0.00}: {active.Count} countries in {sw.ElapsedMilliseconds} ms");
        return true;
    }

    /// <summary>Lakes that exist this year (reservoirs fill when their dam is finished; the Aral Sea and Lake Chad shrink),
    /// drawn above countries and borders with a soft shoreline.</summary>
    void SetLakes(double yf)
    {
        var on = Map.Lakes.Where(l => l.ExistsIn(yf)).ToList();
        string key = string.Join(",", on.Select(l => l.GetHashCode()));
        if (key == _lakeKey) return;
        _lakeKey = key;
        var col = new Color(Map.Lake);
        var shoreCol = new Color(0.27f, 0.37f, 0.46f, 0.7f).SrgbToLinear();
        foreach (bool small in new[] { false, true })
        {
            var tris = new List<Vector3>(); var lb = new LineBuilder();
            foreach (var l in on.Where(l => (l.Rank >= SmallLakeRank) == small))
            {
                for (int i = 0; i + 2 < l.Tri.Length; i += 3)
                {
                    var a = l.Pts[l.Tri[i]]; var b = l.Pts[l.Tri[i + 1]]; var c = l.Pts[l.Tri[i + 2]];
                    Subdivide(new Vector2((float)a.lon, (float)a.lat), new Vector2((float)b.lon, (float)b.lat), new Vector2((float)c.lon, (float)c.lat), 1.0010, tris);
                }
                foreach (var ring in l.Rings) lb.Add(ring.Append(ring[0]).Select(p => Pos(p.lon, p.lat, 1.0011)).ToList(), shoreCol, 0.9f);
            }
            (small ? _lakesSmall : _lakes).Mesh = TriangleMesh(tris, _ => col, tris.Count);
            (small ? _shoreSmall : _shore).Mesh = lb.Build();
        }
    }

    Vector3[] ShapeTriangles(int shapeIndex)
    {
        if (_shapeTris.TryGetValue(shapeIndex, out var t)) return t;
        var s = Map.Shapes[shapeIndex];
        // enclaves (Lesotho inside South Africa) sit inside a hole of a bigger shape: draw small shapes a little higher
        double area = Map.OuterRings(s).Sum(r => Centroid(r).area);
        double r = area < 8 ? 1.0004 : 1.0002;
        var l = new List<Vector3>();
        foreach (var ring in Map.OuterRings(s)) l.AddRange(TriangulateRing(ring, r));
        return _shapeTris[shapeIndex] = l.ToArray();
    }

    /// <summary>Triangulates a lon/lat ring and lays it on the sphere, splitting big triangles so they follow the curve.</summary>
    List<Vector3> TriangulateRing(List<(double lon, double lat)> ring, double r)
    {
        var outl = new List<Vector3>();
        var pts = new List<Vector2>();
        foreach (var (lon, lat) in ring)
        {
            var q = new Vector2((float)lon, (float)lat);
            if (pts.Count == 0 || !pts[^1].IsEqualApprox(q)) pts.Add(q);
        }
        if (pts.Count > 1 && pts[0].IsEqualApprox(pts[^1])) pts.RemoveAt(pts.Count - 1);
        if (pts.Count < 3) return outl;
        var arr = pts.ToArray();
        var idx = Geometry2D.TriangulatePolygon(arr);
        if (idx.Length == 0)
        {
            TriangulationFailures++;
            foreach (var part in Geometry2D.DecomposePolygonInConvex(arr))
                for (int i = 1; i + 1 < part.Length; i++) Subdivide(part[0], part[i], part[i + 1], r, outl);
            return outl;
        }
        for (int i = 0; i + 2 < idx.Length; i += 3) Subdivide(arr[idx[i]], arr[idx[i + 1]], arr[idx[i + 2]], r, outl);
        return outl;
    }

    static void Subdivide(Vector2 a, Vector2 b, Vector2 c, double r, List<Vector3> outl, int depth = 0)
    {
        float m = Math.Max(a.DistanceTo(b), Math.Max(b.DistanceTo(c), c.DistanceTo(a)));
        if (m > 1.5f && depth < 8)
        {
            Vector2 ab = (a + b) / 2, bc = (b + c) / 2, ca = (c + a) / 2;
            Subdivide(a, ab, ca, r, outl, depth + 1); Subdivide(ab, b, bc, r, outl, depth + 1);
            Subdivide(ca, bc, c, r, outl, depth + 1); Subdivide(ab, bc, ca, r, outl, depth + 1);
            return;
        }
        outl.Add(Pos(a.X, a.Y, r)); outl.Add(Pos(b.X, b.Y, r)); outl.Add(Pos(c.X, c.Y, r));
    }

    static ArrayMesh TriangleMesh(List<Vector3> v, Func<int, Color> colourOf, int n)
    {
        var mesh = new ArrayMesh();
        if (n == 0) return mesh;
        var c = new Color[n];
        for (int i = 0; i < n; i++) c[i] = colourOf(i);
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arr[(int)Mesh.ArrayType.Color] = c;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        return mesh;
    }

    /// <summary>Adjust line widths for the current camera distance.</summary>
    public void UpdateLabels(Vector3 camPos)
    {
        float dist = camPos.Length();
        float zoomIn = Mathf.Clamp((3.0f - dist) / 2.0f, 0, 1);
        _borderMat.SetShaderParameter("width_scale", 0.8f + 0.8f * zoomIn);
        _riverMat.SetShaderParameter("opacity", Mathf.Clamp((2.6f - dist) / 1.2f, 0, 1));
        _lakesSmall.Visible = _shoreSmall.Visible = dist < 1.9f;
        _shoreMat.SetShaderParameter("opacity", Mathf.Clamp((3.2f - dist) / 1.4f, 0.25f, 1));
    }

    // area-weighted centroid of a lon/lat ring (area in square degrees, scaled by cos(lat))
    static (double lon, double lat, double area) Centroid(List<(double lon, double lat)> ring)
    {
        double a = 0, cx = 0, cy = 0; int n = ring.Count;
        double k = Math.Cos(Mathf.DegToRad(ring.Average(p => p.lat)));
        for (int i = 0; i < n; i++)
        {
            var (x0, y0) = ring[i]; var (x1, y1) = ring[(i + 1) % n];
            x0 *= k; x1 *= k;
            double c = x0 * y1 - x1 * y0; a += c; cx += (x0 + x1) * c; cy += (y0 + y1) * c;
        }
        if (Math.Abs(a) < 1e-12) return (ring[0].lon, ring[0].lat, 0);
        return (cx / (3 * a) / k, cy / (3 * a), Math.Abs(a / 2));
    }


    static uint StableHash(string s) { uint h = 2166136261; foreach (char ch in s) { h ^= ch; h *= 16777619; } return h; }
}

/// <summary>Builds a mesh of screen-width line quads for shaders/lines.gdshader.</summary>
public sealed class LineBuilder
{
    readonly List<Vector3> _v = new();
    readonly List<float> _other = new();
    readonly List<Vector2> _uv = new();
    readonly List<Color> _c = new();
    readonly List<int> _i = new();

    public void Add(List<Vector3> pts, Color col, float widthPx)
    {
        // follow the sphere on long segments
        var p = new List<Vector3>();
        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0)
            {
                float ang = pts[i - 1].AngleTo(pts[i]);
                int steps = (int)(ang / 0.01f);
                float r = pts[i].Length();
                for (int s = 1; s < steps; s++) p.Add(pts[i - 1].Normalized().Slerp(pts[i].Normalized(), s / (float)steps) * r);
            }
            p.Add(pts[i]);
        }
        // one continuous strip: neighbouring pieces share their corners, so a see-through line doesn't darken at every joint
        for (int i = p.Count - 1; i > 0; i--) if (p[i].IsEqualApprox(p[i - 1])) p.RemoveAt(i);
        if (p.Count < 2) return;
        int start = _v.Count;
        for (int i = 0; i < p.Count; i++)
        {
            // each corner points along the line ahead (the last one, along the line behind, carried on)
            Vector3 ahead = i + 1 < p.Count ? p[i + 1] : p[i] + (p[i] - p[i - 1]);
            Vert(p[i], ahead, -1, col, widthPx); Vert(p[i], ahead, 1, col, widthPx);
        }
        for (int i = 0; i + 1 < p.Count; i++)
        {
            int b0 = start + i * 2;
            _i.AddRange(new[] { b0, b0 + 1, b0 + 3, b0, b0 + 3, b0 + 2 });
        }
    }

    void Vert(Vector3 p, Vector3 other, float side, Color c, float w)
    {
        _v.Add(p); _other.AddRange(new[] { other.X, other.Y, other.Z, w }); _uv.Add(new Vector2(side, 0)); _c.Add(c);
    }

    public ArrayMesh Build()
    {
        var mesh = new ArrayMesh();
        if (_v.Count == 0) return mesh;
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
        arr[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
        arr[(int)Mesh.ArrayType.Color] = _c.ToArray();
        arr[(int)Mesh.ArrayType.Custom0] = _other.ToArray();
        arr[(int)Mesh.ArrayType.Index] = _i.ToArray();
        var flags = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, null, flags);
        return mesh;
    }
}
