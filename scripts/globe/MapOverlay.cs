using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace AirlineManager.Globe;

/// <summary>
/// Flat overlay drawn over the globe: country names, city dots and city names. Names are placed in order of
/// importance and any name that would overlap one already placed is hidden, so the map never gets cluttered.
/// </summary>
public partial class MapOverlay : Control
{
    public sealed class Place
    {
        public string Text, Id;
        public Vector3 Dir;          // unit vector on the globe
        public float ShowBelow;      // visible when the camera is closer than this (distance from the centre)
        public float Priority;       // more important names win
        public bool IsCity;
        public float Size;           // city dot radius in pixels
        public Label Label;
        // per frame
        public bool Visible; public Vector2 Screen; public float Alpha;
    }

    /// <summary>Screen areas covered by other UI, where no names go.</summary>
    public List<Rect2> Reserved = new();
    public bool ShowCityNames = true, ShowCountryNames = true;
    /// <summary>Cities drawn with an amber ring (the one whose menu is open).</summary>
    public HashSet<string> Highlight = new();
    /// <summary>Cities the player serves: their dots always show, whatever the zoom.</summary>
    public HashSet<string> Served = new();
    public Color ServedColour = new("#e8b25a");
    static readonly Color Amber = new("#e8b25a");

    readonly List<Place> _countries = new(), _cities = new();
    LabelSettings _countryStyle, _cityStyle, _capitalStyle;
    static readonly Color DotFill = new(0.20f, 0.17f, 0.15f), DotRing = new(0.96f, 0.94f, 0.89f);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        var bold = new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.9f, SpacingGlyph = 1 };
        _countryStyle = new LabelSettings { Font = bold, FontSize = 13, FontColor = new Color(0.18f, 0.15f, 0.13f, 0.9f), OutlineSize = 4, OutlineColor = new Color(0.90f, 0.87f, 0.80f, 0.35f) };
        _cityStyle = new LabelSettings { FontSize = 12, FontColor = new Color(0.12f, 0.10f, 0.09f), OutlineSize = 5, OutlineColor = new Color(0.95f, 0.93f, 0.88f, 0.75f) };
        _capitalStyle = new LabelSettings { Font = bold, FontSize = 12, FontColor = new Color(0.10f, 0.08f, 0.07f), OutlineSize = 5, OutlineColor = new Color(0.95f, 0.93f, 0.88f, 0.75f) };
    }

    /// <summary>Replace the country names (called when the map date changes).</summary>
    public void SetCountries(IEnumerable<(string name, Vector3 dir, double area)> countries)
    {
        foreach (var p in _countries) p.Label.QueueFree();
        _countries.Clear();
        foreach (var (name, dir, area) in countries)
        {
            double lg = Math.Log10(Math.Max(area, 0.01));
            var p = new Place
            {
                Text = name.ToUpperInvariant(), Dir = dir, Priority = (float)(55 + 10 * lg),
                ShowBelow = (float)Math.Clamp(1.9 + 0.7 * lg, 1.25, 4.6),
            };
            var style = (LabelSettings)_countryStyle.Duplicate();
            style.FontSize = (int)Math.Clamp(9 + 1.2 * lg, 9, 12);
            p.Label = NewLabel(p.Text, style);
            _countries.Add(p);
        }
    }

    /// <summary>Replace the cities: name, position, importance (0-100 scale), capital or not.</summary>
    public void SetCities(IEnumerable<(string id, string name, Vector3 dir, double score, bool capital)> cities)
    {
        foreach (var p in _cities) p.Label.QueueFree();
        _cities.Clear();
        foreach (var (id, name, dir, score, capital) in cities)
        {
            if (score <= 0) continue;
            // the biggest cities show from far out, small ones only close in
            float showBelow = (float)(1.1 + 2.1 * Math.Pow(Math.Clamp(score / 55.0, 0, 1), 0.8));
            var p = new Place
            {
                Text = ShortName(name), Id = id, Dir = dir, IsCity = true, ShowBelow = showBelow, Priority = (float)(20 + 0.8 * score + (capital ? 4 : 0)),
                Size = (float)Math.Clamp(2.0 + score / 22.0, 2.2, 4.5),
            };
            p.Label = NewLabel(p.Text, capital ? _capitalStyle : _cityStyle);
            _cities.Add(p);
        }
    }

    // "Ajaccio (Corsica)" -> "Ajaccio", "Varna/Burgas" -> "Varna"
    static string ShortName(string n)
    {
        int i = n.IndexOf(" ("); if (i > 0) n = n[..i];
        i = n.IndexOf('/'); if (i > 0) n = n[..i];
        return n.Trim();
    }

    Label NewLabel(string text, LabelSettings style)
    {
        var l = new Label { Text = text, LabelSettings = style, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(l);
        l.Size = l.GetMinimumSize();
        return l;
    }

    /// <summary>Place everything for the current camera.</summary>
    public void UpdateView(Camera3D cam)
    {
        Vector3 camPos = cam.GlobalPosition; float dist = camPos.Length(); var camDir = camPos / dist;
        float edge = 1f / dist + 0.06f; // the visible cap shrinks as the camera gets closer
        var cands = new List<Place>();
        foreach (var p in _countries.Concat(_cities))
        {
            p.Visible = false; p.Label.Visible = false;
            if (!p.IsCity && !ShowCountryNames) continue;
            float facing = p.Dir.Dot(camDir);
            bool served = p.IsCity && Served.Contains(p.Id);
            if ((dist >= p.ShowBelow && !served) || facing <= edge) continue;
            p.Screen = cam.UnprojectPosition(p.Dir * 1.001f);
            float e = p.IsCity ? edge : edge + 0.08f; // country names stay further from the rim
            if (facing <= e) continue;
            p.Alpha = 1f; // names appear and disappear, no fading
            cands.Add(p);
        }
        // most important first; skip anything that would overlap what is already placed
        var taken = new List<Rect2>(Reserved);
        // the globe's outline on screen: names must fit inside it
        Vector2 centre = cam.UnprojectPosition(Vector3.Zero);
        // a point on the globe's silhouette, as seen from the camera
        var side = camDir.Cross(Vector3.Up).LengthSquared() > 1e-4f ? camDir.Cross(Vector3.Up).Normalized() : Vector3.Right;
        var limb = camDir / dist + side * Mathf.Sqrt(Mathf.Max(0, 1 - 1 / (dist * dist)));
        float discR = (cam.UnprojectPosition(limb) - centre).Length() + 4f;
        bool Inside(Rect2 r) => (r.Position - centre).Length() < discR && (r.End - centre).Length() < discR
            && (new Vector2(r.End.X, r.Position.Y) - centre).Length() < discR && (new Vector2(r.Position.X, r.End.Y) - centre).Length() < discR;
        foreach (var p in cands.OrderByDescending(c => c.Priority + (c.IsCity && Served.Contains(c.Id) ? 1000 : 0)))
        {
            var size = p.Label.Size;
            Rect2 r;
            if (p.IsCity)
            {
                var dot = new Rect2(p.Screen - new Vector2(p.Size, p.Size), new Vector2(p.Size * 2, p.Size * 2));
                bool served = Served.Contains(p.Id);
                if (Overlaps(taken, dot) && !served) continue;
                if (!ShowCityNames && !Highlight.Contains(p.Id))
                {
                    if (!Inside(dot)) continue;
                    taken.Add(dot.Grow(2)); p.Visible = true; continue;
                }
                // name to the right of the dot, or to the left if that is blocked; no room for a name: no dot either
                r = new Rect2(p.Screen + new Vector2(p.Size + 3, -size.Y / 2), size);
                if (Overlaps(taken, r) || !Inside(r)) r = new Rect2(p.Screen - new Vector2(p.Size + 3 + size.X, size.Y / 2), size);
                if (Overlaps(taken, r) || !Inside(r))
                {
                    // a city you fly to keeps its dot even when there's no room for its name
                    if (served && Inside(dot)) { taken.Add(dot.Grow(2)); p.Visible = true; }
                    continue;
                }
                taken.Add(dot.Grow(3)); taken.Add(r.Grow(3));
                p.Visible = true; p.Label.Position = r.Position; p.Label.Visible = true;
            }
            else
            {
                // centred on the country; near the rim, nudge it inward so it stays on the globe
                var inward = (centre - p.Screen).Normalized();
                bool ok = false; r = default;
                for (int step = 0; step <= 4 && !ok; step++)
                {
                    r = new Rect2(p.Screen + inward * step * 15f - size / 2, size);
                    ok = Inside(r) && !Overlaps(taken, r);
                }
                if (!ok) continue;
                taken.Add(r.Grow(3));
                p.Visible = true; p.Label.Position = r.Position; p.Label.Visible = true;
            }
            p.Label.Modulate = new Color(1, 1, 1, p.Alpha);
        }
        QueueRedraw();
    }

    /// <summary>The city whose dot or name is under this screen point, or null.</summary>
    public string CityAt(Vector2 at)
    {
        string best = null; float bestD = 14;
        foreach (var p in _cities)
        {
            if (!p.Visible) continue;
            float d = p.Screen.DistanceTo(at);
            if (p.Label.Visible && p.Label.GetRect().Grow(2).HasPoint(at)) d = Math.Min(d, 6);
            if (d < bestD) { bestD = d; best = p.Id; }
        }
        return best;
    }

    static bool Overlaps(List<Rect2> taken, Rect2 r)
    {
        foreach (var t in taken) if (t.Intersects(r)) return true;
        return false;
    }

    public override void _Draw()
    {
        foreach (var p in _cities)
        {
            if (!p.Visible) continue;
            bool served = Served.Contains(p.Id);
            DrawCircle(p.Screen, p.Size + 1.2f, new Color(DotRing, p.Alpha * 0.9f));
            DrawCircle(p.Screen, p.Size, served ? ServedColour : new Color(DotFill, p.Alpha));
            if (Highlight.Contains(p.Id)) DrawArc(p.Screen, p.Size + 4, 0, Mathf.Tau, 24, Amber, 2.5f, true);
        }
    }
}
