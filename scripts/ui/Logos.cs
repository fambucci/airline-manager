using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace AirlineManager.UI;

/// <summary>The airline logo set: white SVG shapes in data/logos (and mods/logos), tinted with the airline's colour.</summary>
public static class Logos
{
    static Dictionary<string, string> _files;
    static readonly Dictionary<(string, int), ImageTexture> Cache = new();

    /// <summary>Logo names, in a stable order.</summary>
    public static List<string> Names => Files.Keys.OrderBy(k => k).ToList();

    static Dictionary<string, string> Files
    {
        get
        {
            if (_files != null) return _files;
            _files = new Dictionary<string, string>();
            foreach (var dir in new[] { ProjectSettings.GlobalizePath("res://data/logos"), ProjectSettings.GlobalizePath("res://mods/logos") })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "*.svg")) _files[Path.GetFileNameWithoutExtension(f)] = f;
            }
            return _files;
        }
    }

    /// <summary>The logo drawn at a pixel size (white; tint it with Modulate or a draw colour).</summary>
    public static ImageTexture Get(string name, int px)
    {
        if (name == null || !Files.TryGetValue(name, out var file)) name = Files.ContainsKey("star") ? "star" : Files.Keys.FirstOrDefault();
        if (name == null) return null;
        px = Math.Clamp(px, 8, 512);
        if (Cache.TryGetValue((name, px), out var t)) return t;
        var img = new Image();
        var err = img.LoadSvgFromString(File.ReadAllText(Files[name]), px / 100f);
        if (err != Error.Ok) return null;
        return Cache[(name, px)] = ImageTexture.CreateFromImage(img);
    }
}

/// <summary>A grid of every logo, in the airline's colour; the chosen one is outlined.</summary>
public partial class LogoPicker : GridContainer
{
    readonly Func<string> _get; readonly Func<Color> _col; readonly Action<string> _set; readonly int _cell;
    public LogoPicker(Func<string> get, Func<Color> col, Action<string> set, int columns = 10, int cell = 40)
    {
        _get = get; _col = col; _set = set; _cell = cell; Columns = columns;
        AddThemeConstantOverride("h_separation", 4); AddThemeConstantOverride("v_separation", 4);
        Rebuild();
    }
    public void Rebuild()
    {
        Ui.Clear(this);
        foreach (var n in Logos.Names)
        {
            string name = n; bool on = n == _get();
            var b = new Button { CustomMinimumSize = new Vector2(_cell, _cell), FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = n.Replace('-', ' ') };
            var sb = Ui.Box(on ? Ui.AccentDark : Ui.Inset, on ? Ui.Accent : Ui.Border, 6, on ? 2 : 1, 0);
            b.AddThemeStyleboxOverride("normal", sb); b.AddThemeStyleboxOverride("pressed", sb);
            b.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Hover, Ui.Accent, 6, 1, 0));
            var lv = new LogoView(n, _col(), _cell * 0.66f);
            lv.SetAnchorsPreset(LayoutPreset.FullRect); lv.OffsetLeft = lv.OffsetTop = _cell * 0.17f; lv.OffsetRight = lv.OffsetBottom = -_cell * 0.17f;
            b.AddChild(lv);
            b.Pressed += () => { _set(name); Rebuild(); };
            AddChild(b);
        }
    }
}

/// <summary>An airline's logo in its colour.</summary>
public partial class LogoView : Control
{
    string _name; Color _col = Colors.White;
    public LogoView() { MouseFilter = MouseFilterEnum.Ignore; }
    public LogoView(string name, Color col, float size) : this() { _name = name; _col = col; CustomMinimumSize = new Vector2(size, size); }
    public void Set(string name, Color col) { if (name == _name && col == _col) return; _name = name; _col = col; QueueRedraw(); }

    public override void _Draw()
    {
        float s = Mathf.Min(Size.X, Size.Y);
        int px = (int)Math.Ceiling(s * GetCanvasTransform().Scale.X * GetViewport().GetFinalTransform().Scale.X);
        var tex = Logos.Get(_name, Math.Max(16, px));
        if (tex == null) return;
        DrawTextureRect(tex, new Rect2((Size - new Vector2(s, s)) / 2, new Vector2(s, s)), false, _col);
    }
}
