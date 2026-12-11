using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace AirlineManager.UI;

/// <summary>A table with column headers you click to sort, and rows you click to select.</summary>
public partial class Table : VBoxContainer
{
    public sealed class Column
    {
        public string Title; public float Ratio = 1; public bool Right; public bool Sortable = true; public float MinWidth;
        public Column(string title, float ratio = 1, bool right = false, bool sortable = true) { Title = title; Ratio = ratio; Right = right; Sortable = sortable; }
    }
    readonly Column[] _cols;
    readonly VBoxContainer _rows;
    public int PadX = 16;

    /// <param name="sortCol">column sorted by, or -1</param>
    /// <param name="onSort">called with the clicked column index</param>
    public Table(Column[] cols, int sortCol = -1, bool desc = true, Action<int> onSort = null, int padX = 16)
    {
        _cols = cols; PadX = padX;
        AddThemeConstantOverride("separation", 0);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var head = Cells(-1);
        for (int i = 0; i < cols.Length; i++)
        {
            int k = i; var c = cols[i];
            string t = c.Title.ToUpperInvariant() + (i == sortCol ? (desc ? " ▼" : " ▲") : "");
            var b = Ui.Btn(t, c.Sortable && onSort != null ? () => onSort(k) : null, "Flat", 11);
            b.AddThemeFontOverride("font", Ui.SemiBold);
            b.AddThemeColorOverride("font_color", i == sortCol ? Ui.Accent : Ui.Muted);
            b.Alignment = c.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            b.CustomMinimumSize = new Vector2(c.MinWidth, 28);
            b.ClipText = true;
            if (!c.Sortable || onSort == null) { b.MouseDefaultCursorShape = CursorShape.Arrow; b.MouseFilter = MouseFilterEnum.Ignore; }
            Place(head, b, i);
        }
        var hp = RowPanel(false, false); hp.AddChild(head); AddChild(hp);
        AddChild(Ui.HLine());
        var (scroll, body) = Ui.Scroll();
        _rows = body;
        AddChild(scroll);
        SizeFlagsVertical = SizeFlags.ExpandFill;
    }

    /// <summary>Don't scroll inside the table (for short tables inside a scrolling page).</summary>
    public Table NoScroll()
    {
        var scroll = _rows.GetParent<ScrollContainer>();
        scroll.VerticalScrollMode = ScrollContainer.ScrollMode.Disabled;
        scroll.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
        return this;
    }

    HBoxContainer Cells(int _) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 12); return h; }

    void Place(HBoxContainer row, Control c, int i)
    {
        c.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        c.SizeFlagsStretchRatio = _cols[i].Ratio;
        if (c is Label l) { l.ClipText = true; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; if (_cols[i].Right) l.HorizontalAlignment = HorizontalAlignment.Right; }
        if (c.CustomMinimumSize.X < _cols[i].MinWidth) c.CustomMinimumSize = new Vector2(_cols[i].MinWidth, c.CustomMinimumSize.Y);
        row.AddChild(c);
    }

    PanelContainer RowPanel(bool selected, bool clickable, int padY = 0)
    {
        var p = new PanelContainer();
        var sb = Ui.Box(selected ? Ui.SelRow : new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), 0, 0, padY, PadX);
        if (selected) { sb.BorderColor = Ui.Accent; sb.BorderWidthLeft = 3; sb.ContentMarginLeft = PadX - 3; }
        p.AddThemeStyleboxOverride("panel", sb);
        if (clickable)
        {
            p.MouseDefaultCursorShape = CursorShape.PointingHand;
            var hover = (StyleBoxFlat)sb.Duplicate(); if (!selected) hover.BgColor = Ui.Hover;
            p.MouseEntered += () => p.AddThemeStyleboxOverride("panel", hover);
            p.MouseExited += () => p.AddThemeStyleboxOverride("panel", sb);
        }
        else p.MouseFilter = MouseFilterEnum.Pass;
        return p;
    }

    /// <summary>Add a row. Cells may be Controls or strings.</summary>
    public PanelContainer AddRow(Action onClick, bool selected, params object[] cells)
    {
        var p = RowPanel(selected, onClick != null, 6);
        var h = Cells(0);
        for (int i = 0; i < cells.Length && i < _cols.Length; i++)
        {
            var c = cells[i] as Control ?? Ui.L(cells[i]?.ToString() ?? "");
            if (c is not Button) c.MouseFilter = MouseFilterEnum.Pass;
            Place(h, c, i);
        }
        p.AddChild(h);
        if (onClick != null)
            p.GuiInput += e => { if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) onClick(); };
        _rows.AddChild(p);
        var line = new ColorRect { Color = Ui.Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore };
        _rows.AddChild(line);
        return p;
    }

    public void AddNote(string text) => _rows.AddChild(Ui.Pad(Ui.P(text, 12, Ui.Faint), PadX, 10, PadX, 10));
    public void AddControl(Control c) => _rows.AddChild(c);
    public int RowCount => _rows.GetChildCount() / 2;
}

/// <summary>Underlined tabs ("Income statement | Balance sheet ...").</summary>
public static class Tabs
{
    public static HBoxContainer Make(IList<string> names, int active, Action<int> onPick, int fontSize = 13)
    {
        var h = Ui.Row(4);
        for (int i = 0; i < names.Count; i++)
        {
            int k = i; bool on = i == active;
            var b = Ui.Btn(names[i], () => onPick(k), "Flat", fontSize);
            b.CustomMinimumSize = new Vector2(0, 32);
            if (on)
            {
                b.AddThemeColorOverride("font_color", Ui.Accent); b.AddThemeColorOverride("font_hover_color", Ui.Accent);
                b.AddThemeFontOverride("font", Ui.SemiBold);
                var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), BorderColor = Ui.Accent, BorderWidthBottom = 2, ContentMarginLeft = 10, ContentMarginRight = 10 };
                b.AddThemeStyleboxOverride("normal", sb); b.AddThemeStyleboxOverride("hover", sb); b.AddThemeStyleboxOverride("pressed", sb);
            }
            else
            {
                var sb = new StyleBoxEmpty { ContentMarginLeft = 10, ContentMarginRight = 10 };
                b.AddThemeStyleboxOverride("normal", sb); b.AddThemeStyleboxOverride("hover", sb); b.AddThemeStyleboxOverride("pressed", sb);
            }
            h.AddChild(b);
        }
        return h;
    }

    /// <summary>Segmented buttons ("Turn | Month | Year | All time").</summary>
    public static PanelContainer Segmented(IList<string> names, int active, Action<int> onPick)
    {
        var h = Ui.Row(0);
        for (int i = 0; i < names.Count; i++)
        {
            int k = i; bool on = i == active;
            var b = Ui.Btn(names[i], () => onPick(k), "Flat", 12);
            var sb = Ui.Box(on ? new Color("#3a3020") : new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), 0, 0, 4, 10);
            b.AddThemeStyleboxOverride("normal", sb); b.AddThemeStyleboxOverride("hover", sb); b.AddThemeStyleboxOverride("pressed", sb);
            if (on) { b.AddThemeColorOverride("font_color", Ui.Accent); b.AddThemeColorOverride("font_hover_color", Ui.Accent); b.AddThemeFontOverride("font", Ui.SemiBold); }
            h.AddChild(b);
        }
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Ui.Box(new Color(0, 0, 0, 0), Ui.Line2, 8, 1, 0));
        p.AddChild(h);
        p.ClipContents = true;
        return p;
    }
}

/// <summary>A doughnut chart with a legend beside it: name, share.</summary>
public partial class Donut : HBoxContainer
{
    public Donut(IList<(string name, double value)> parts, int size = 104, Func<double, string> fmt = null)
    {
        AddThemeConstantOverride("separation", 14);
        double tot = parts.Sum(p => Math.Max(0, p.value));
        var ring = new DonutRing { Parts = parts.Select(p => Math.Max(0, p.value)).ToArray(), CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        ring.TooltipText = string.Join("\n", parts.Select(p => $"{p.name}: {(fmt != null ? fmt(p.value) + " · " : "")}{(tot > 0 ? Math.Round(p.value / tot * 100) : 0)}%"));
        AddChild(ring);
        var g = new GridContainer { Columns = fmt != null ? 3 : 2, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        g.AddThemeConstantOverride("h_separation", 10); g.AddThemeConstantOverride("v_separation", 4);
        for (int i = 0; i < parts.Count; i++)
        {
            var sw = new ColorRect { Color = Ui.Series[i % Ui.Series.Length], CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            var name = Ui.Row(6, sw, Ui.L(parts[i].name, 12, Ui.Text2)); name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            g.AddChild(name);
            if (fmt != null) g.AddChild(Ui.L(fmt(parts[i].value), 12, Ui.Text2, null, HorizontalAlignment.Right));
            g.AddChild(Ui.L(tot > 0 ? Ui.Pct(parts[i].value / tot) : "–", 12, Ui.Text, null, HorizontalAlignment.Right));
        }
        AddChild(g);
    }
}

public partial class DonutRing : Control
{
    public double[] Parts;
    public override void _Draw()
    {
        float R = Mathf.Min(Size.X, Size.Y) / 2, r = R * 0.56f; var c = Size / 2;
        double tot = Parts.Sum();
        if (tot <= 0) { DrawArc(c, (R + r) / 2, 0, Mathf.Tau, 64, Ui.Border, R - r, true); return; }
        double a0 = -Math.PI / 2; float gap = Parts.Count(p => p > 0) > 1 ? 0.025f : 0;
        for (int i = 0; i < Parts.Length; i++)
        {
            if (Parts[i] <= 0) continue;
            double a1 = a0 + Parts[i] / tot * Math.PI * 2;
            float s = (float)a0 + gap / 2, e = (float)a1 - gap / 2;
            if (e > s) DrawArc(c, (R + r) / 2, s, e, Math.Max(4, (int)((e - s) * 40)), Ui.Series[i % Ui.Series.Length], R - r, true);
            a0 = a1;
        }
    }
}

/// <summary>Bars above and below a zero line (profit by month), with labels underneath and a tooltip per bar.</summary>
public partial class BarChart : VBoxContainer
{
    public BarChart(IList<(string label, string tip, double value)> bars, int height = 140)
    {
        AddThemeConstantOverride("separation", 4);
        var plot = new BarPlot { Bars = bars.Select(b => b.value).ToArray(), Tips = bars.Select(b => b.tip).ToArray(), CustomMinimumSize = new Vector2(100, height), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        AddChild(plot);
        // few labels (years on a long chart): show them all; otherwise thin them out
        int step = bars.Count(b => !string.IsNullOrEmpty(b.label)) <= 12 ? 1 : Math.Max(1, (int)Math.Ceiling(bars.Count / 12.0));
        AddChild(new LabelStrip { Labels = bars.Select((b, i) => i % step == 0 ? b.label : "").ToArray(), CustomMinimumSize = new Vector2(0, 15), SizeFlagsHorizontal = SizeFlags.ExpandFill });
    }
}

public partial class LabelStrip : Control
{
    public string[] Labels;
    public override void _Draw()
    {
        if (Labels.Length == 0) return;
        float w = Size.X / Labels.Length;
        for (int i = 0; i < Labels.Length; i++)
            if (!string.IsNullOrEmpty(Labels[i])) DrawString(Ui.Regular, new Vector2(i * w, 12), Labels[i], HorizontalAlignment.Center, Math.Max(w, 40), 11, Ui.Muted);
    }
}

public partial class BarPlot : Control
{
    public double[] Bars; public string[] Tips;
    static readonly Color Pos = new("#5d7a8c"), Neg = new("#d98c74");
    int _hover = -1;
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += () => { _hover = -1; QueueRedraw(); };
    }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm && Bars.Length > 0)
        {
            int i = Math.Clamp((int)(mm.Position.X / (Size.X / Bars.Length)), 0, Bars.Length - 1);
            if (i != _hover) { _hover = i; QueueRedraw(); }
        }
    }
    public override void _Draw()
    {
        if (Bars.Length == 0) return;
        double mx = Math.Max(0, Bars.Max()), mn = Math.Min(0, Bars.Min()); if (mx - mn <= 0) mx = 1;
        float H = Size.Y - 16, zero = (float)(16 + H * mx / (mx - mn)), w = Size.X / Bars.Length;
        for (int i = 0; i < Bars.Length; i++)
        {
            float h = (float)(Math.Abs(Bars[i]) / (mx - mn) * H), x = i * w + w * 0.12f, bw = w * 0.76f;
            var rect = Bars[i] >= 0 ? new Rect2(x, zero - h, bw, Math.Max(h, 1.5f)) : new Rect2(x, zero, bw, Math.Max(h, 1.5f));
            var c = Bars[i] >= 0 ? Pos : Neg;
            DrawRect(rect, i == _hover ? c.Lightened(0.35f) : c);
        }
        DrawLine(new Vector2(0, zero), new Vector2(Size.X, zero), Pos, 1);
        if (_hover >= 0 && _hover < Tips.Length && !string.IsNullOrEmpty(Tips[_hover]))
        {
            var font = Ui.Regular; int fs = 12;
            var ts = font.GetStringSize(Tips[_hover], HorizontalAlignment.Left, -1, fs);
            float cx = Math.Clamp(_hover * w + w / 2 - ts.X / 2, 0, Math.Max(0, Size.X - ts.X));
            DrawString(font, new Vector2(cx, 12), Tips[_hover], HorizontalAlignment.Left, -1, fs, Ui.Text);
        }
    }
}
