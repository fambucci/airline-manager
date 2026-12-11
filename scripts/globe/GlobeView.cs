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
    ImageTexture _idTex, _palTex;
    byte[] _ids;
    List<double>[] _rowBuf;
    Node3D _labelRoot;
    readonly List<(Label3D label, Vector3 dir, float showBelow)> _labels = new();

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

        _ids = new byte[W * H];
        _rowBuf = new List<double>[H];
        _idTex = ImageTexture.CreateFromImage(Image.CreateFromData(W, H, false, Image.Format.R8, _ids));
        _palTex = ImageTexture.CreateFromImage(Image.CreateEmpty(256, 1, false, Image.Format.Rgba8));

        _surfaceMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/globe.gdshader") };
        _surfaceMat.SetShaderParameter("elev_tex", elevTex);
        _surfaceMat.SetShaderParameter("id_tex", _idTex);
        _surfaceMat.SetShaderParameter("pal_tex", _palTex);
        _surfaceMat.SetShaderParameter("tex_size", new Vector2(W, H));
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 384, Rings = 192 }, MaterialOverride = _surfaceMat });

        var atmo = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/atmosphere.gdshader") };
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.045f, Height = 2.09f, RadialSegments = 128, Rings = 64 }, MaterialOverride = atmo });

        var lineShader = GD.Load<Shader>("res://shaders/lines.gdshader");
        _borderMat = new ShaderMaterial { Shader = lineShader };
        _riverMat = new ShaderMaterial { Shader = lineShader };
        _borders = new MeshInstance3D { MaterialOverride = _borderMat };
        _rivers = new MeshInstance3D { MaterialOverride = _riverMat };
        AddChild(_rivers); AddChild(_borders);

        var rivers = new LineBuilder();
        var riverCol = new Color(0.38f, 0.55f, 0.68f, 0.75f);
        foreach (var r in Map.Rivers) rivers.Add(r.Select(p => Pos(p.lon, p.lat, 1.0006)).ToList(), riverCol, 0.8f);
        _rivers.Mesh = rivers.Build();

        _labelRoot = new Node3D(); AddChild(_labelRoot);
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

    /// <summary>Redraw countries, borders and names for a date (fractional year).</summary>
    public void SetYear(double yf)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Year = yf;
        var active = Map.ActiveShapes(yf);
        int W = Map.ElevW, H = Map.ElevH;

        // names, empires, and neighbours (shapes sharing an arc)
        var info = active.Select(i => Map.NameAt(Map.Shapes[i], yf)).ToList();
        var owners = new Dictionary<int, List<int>>();
        for (int k = 0; k < active.Count; k++)
            foreach (var a in Map.Shapes[active[k]].Arcs) { if (!owners.TryGetValue(a, out var l)) owners[a] = l = new List<int>(); l.Add(k); }
        var nb = active.Select(_ => new HashSet<int>()).ToList();
        foreach (var l in owners.Values) foreach (var x in l) foreach (var y in l) if (x != y) nb[x].Add(y);

        // colours: empires share their colour; other countries keep a stable preferred colour unless a neighbour has it
        var colour = new Color[active.Count]; var slot = new int[active.Count];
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

        // rasterise
        Array.Clear(_ids);
        var palImg = Image.CreateEmpty(256, 1, false, Image.Format.Rgba8);
        palImg.SetPixel(0, 0, new Color(Map.Neutral));
        for (int k = 0; k < active.Count && k < 254; k++)
        {
            slot[k] = k + 1;
            palImg.SetPixel(k + 1, 0, colour[k]);
            var s = Map.Shapes[active[k]];
            foreach (var poly in s.Polygons) WorldMap.FillRings(_ids, W, H, poly.Select(Map.Ring), (byte)(k + 1), _rowBuf);
        }
        palImg.SetPixel(255, 0, new Color(Map.Lake));
        WorldMap.FillRings(_ids, W, H, Map.Lakes, 255, _rowBuf);
        _idTex.Update(Image.CreateFromData(W, H, false, Image.Format.R8, _ids));
        _palTex.Update(palImg);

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
        _borders.Mesh = lb.Build();

        // country names at the centre of each country's largest piece
        foreach (var c in _labelRoot.GetChildren()) c.QueueFree();
        _labels.Clear();
        var byName = new Dictionary<string, (Vector3 dir, double area)>();
        for (int k = 0; k < active.Count; k++)
        {
            var s = Map.Shapes[active[k]];
            foreach (var poly in s.Polygons)
            {
                var ring = Map.Ring(poly[0]);
                var (lon, lat, area) = Centroid(ring);
                string n = info[k].name;
                if (!byName.TryGetValue(n, out var cur) || area > cur.area) byName[n] = (Pos(lon, lat), area);
            }
        }
        foreach (var (name, (dir, area)) in byName)
        {
            if (area < 2) continue; // tiny islands: their names come with zoom later
            float size = (float)Math.Clamp(14 + 3.6 * Math.Log(area), 18, 44);
            var lab = new Label3D
            {
                Text = name.ToUpperInvariant(), FontSize = (int)size, PixelSize = 0.0005f, FixedSize = true,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true,
                Modulate = new Color(0.17f, 0.14f, 0.12f, 0.9f), OutlineModulate = new Color(0.93f, 0.90f, 0.84f, 0.35f), OutlineSize = 6,
                Position = dir * 1.002f, Width = 400, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            _labelRoot.AddChild(lab);
            // big countries show from far away, small ones as you zoom in (camera distance from the centre)
            _labels.Add((lab, dir, (float)Math.Clamp(1.6 + 0.6 * Math.Log10(area), 1.35, 4.0)));
        }
        GD.Print($"Map for {yf:0.00}: {active.Count} countries in {sw.ElapsedMilliseconds} ms");
    }

    /// <summary>Show or hide names for the current camera.</summary>
    public void UpdateLabels(Vector3 camPos)
    {
        float dist = camPos.Length(); var camDir = camPos / dist;
        foreach (var (lab, dir, showBelow) in _labels)
        {
            float facing = dir.Dot(camDir);
            // the visible cap shrinks as the camera gets closer; keep names well inside it
            float edge = 1f / dist + 0.12f;
            bool vis = dist < showBelow && facing > edge;
            lab.Visible = vis;
            if (vis) lab.Modulate = new Color(lab.Modulate, 0.9f * Mathf.Clamp((facing - edge) * 6f, 0, 1));
        }
        float zoomIn = Mathf.Clamp((3.0f - dist) / 2.0f, 0, 1);
        _borderMat.SetShaderParameter("width_scale", 0.8f + 0.8f * zoomIn);
        _riverMat.SetShaderParameter("opacity", Mathf.Clamp((2.6f - dist) / 1.2f, 0, 1));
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
        for (int i = 0; i + 1 < p.Count; i++)
        {
            Vector3 a = p[i], b = p[i + 1];
            if (a.IsEqualApprox(b)) continue;
            int b0 = _v.Count;
            Vert(a, b, -1, col, widthPx); Vert(a, b, 1, col, widthPx);
            Vert(b, a, 1, col, widthPx); Vert(b, a, -1, col, widthPx); // seen from b the line runs the other way
            _i.AddRange(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3 });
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
