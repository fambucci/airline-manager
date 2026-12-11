using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>The "solid glass cockpit" look: colours, fonts, the shared theme, small building blocks and number formats.</summary>
public static class Ui
{
    // colours (see the mockups)
    public static readonly Color Bg = new("#1b2733"), Panel = new("#131e28"), Border = new("#243341"), Inset = new("#0e171f"),
        Line = new("#1c2833"), Line2 = new("#33475a"), Text = new("#e9eef2"), Text2 = new("#c5d1da"), Muted = new("#9fb0bd"), Faint = new("#7d8d99"),
        Accent = new("#e8b25a"), AccentDark = new("#2a2418"), AccentEdge = new("#5a4a2a"), Good = new("#8fd19e"), Bad = new("#f0a08a"),
        SelRow = new("#1f2a22"), Hover = new("#18242f"), AlertBg = new("#2c1d1a"), AlertEdge = new("#6b3a30"), AlertTag = new("#c25a45");
    /// <summary>Categorical chart colours, checked for colour-blind separation against the inset colour.</summary>
    public static readonly Color[] Series = { new("#338ced"), new("#e76624"), new("#00a888"), new("#d28e05"), new("#e24d8b"), new("#0aac23"), new("#9887ef"), new("#eb6263") };

    public static Font Regular, Medium, SemiBold, Bold;
    static Theme _theme;

    static Game G => Game.Instance;
    static Engine E => G.Engine;

    // ---------- theme ----------
    public static Theme Theme
    {
        get
        {
            if (_theme != null) return _theme;
            var baseFont = GD.Load<FontFile>("res://assets/fonts/Inter.ttf");
            Font W(int w)
            {
                var v = new FontVariation { BaseFont = baseFont };
                v.VariationOpentype = new Godot.Collections.Dictionary { { TextServerManager.GetPrimaryInterface().NameToTag("wght"), w } };
                return v;
            }
            Regular = W(400); Medium = W(500); SemiBold = W(600); Bold = W(700);
            var t = new Theme { DefaultFont = Regular, DefaultFontSize = 13 };
            foreach (var type in new[] { "Label", "Button", "CheckBox", "CheckButton", "LineEdit", "OptionButton", "PopupMenu", "TooltipLabel", "RichTextLabel", "SpinBox", "ItemList" })
                t.SetColor("font_color", type, Text);
            t.SetColor("font_color", "TooltipLabel", Text);
            t.SetStylebox("panel", "TooltipPanel", Box(Inset, Line2, 6, 1, 8));

            // buttons: outlined by default; "Primary" and "Tab"/"Seg"/"Rail" variations
            var btn = Box(new Color(0, 0, 0, 0), Line2, 7, 1, 4, 11);
            t.SetStylebox("normal", "Button", btn);
            t.SetStylebox("hover", "Button", Box(Hover, new Color("#46607a"), 7, 1, 4, 11));
            t.SetStylebox("pressed", "Button", Box(AccentDark, AccentEdge, 7, 1, 4, 11));
            t.SetStylebox("disabled", "Button", Box(new Color(0, 0, 0, 0), Border, 7, 1, 4, 11));
            t.SetStylebox("focus", "Button", new StyleBoxEmpty());
            t.SetColor("font_color", "Button", Text);
            t.SetColor("font_hover_color", "Button", Text);
            t.SetColor("font_pressed_color", "Button", Accent);
            t.SetColor("font_disabled_color", "Button", Faint);
            t.SetFont("font", "Button", Medium);

            t.AddType("Primary"); t.SetTypeVariation("Primary", "Button");
            t.SetStylebox("normal", "Primary", Box(Accent, Accent, 7, 0, 5, 14));
            t.SetStylebox("hover", "Primary", Box(new Color("#f3c97f"), Accent, 7, 0, 5, 14));
            t.SetStylebox("pressed", "Primary", Box(new Color("#d29c45"), Accent, 7, 0, 5, 14));
            t.SetStylebox("disabled", "Primary", Box(new Color("#5d5240"), Accent, 7, 0, 5, 14));
            foreach (var s in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) t.SetColor(s, "Primary", new Color("#1a1408"));
            t.SetColor("font_disabled_color", "Primary", new Color("#2a2418"));
            t.SetFont("font", "Primary", SemiBold);

            t.AddType("Soft"); t.SetTypeVariation("Soft", "Button"); // amber outline, e.g. "Open route"
            t.SetStylebox("normal", "Soft", Box(AccentDark, AccentEdge, 7, 1, 4, 12));
            t.SetStylebox("hover", "Soft", Box(new Color("#3a3020"), Accent, 7, 1, 4, 12));
            t.SetColor("font_color", "Soft", Accent); t.SetColor("font_hover_color", "Soft", Accent);
            t.SetFont("font", "Soft", SemiBold); t.SetFontSize("font_size", "Soft", 12);

            t.AddType("Flat"); t.SetTypeVariation("Flat", "Button"); // text-only (tabs, rail, table headers)
            var empty = new StyleBoxEmpty();
            foreach (var s in new[] { "normal", "hover", "pressed", "disabled", "focus", "hover_pressed" }) t.SetStylebox(s, "Flat", empty);
            t.SetColor("font_color", "Flat", Text2); t.SetColor("font_hover_color", "Flat", Text); t.SetColor("font_pressed_color", "Flat", Accent);
            t.SetColor("font_hover_pressed_color", "Flat", Accent); t.SetColor("font_focus_color", "Flat", Text2);

            t.SetStylebox("normal", "LineEdit", Box(Inset, Line2, 7, 1, 4, 8));
            t.SetStylebox("focus", "LineEdit", Box(Inset, Accent, 7, 1, 4, 8));
            t.SetColor("caret_color", "LineEdit", Accent);
            t.SetColor("font_placeholder_color", "LineEdit", Faint);
            t.SetColor("selection_color", "LineEdit", new Color(0.91f, 0.70f, 0.35f, 0.35f));

            t.SetStylebox("normal", "OptionButton", Box(Inset, Line2, 7, 1, 4, 8));
            t.SetStylebox("hover", "OptionButton", Box(Hover, Line2, 7, 1, 4, 8));
            t.SetStylebox("pressed", "OptionButton", Box(Inset, Accent, 7, 1, 4, 8));
            t.SetStylebox("focus", "OptionButton", new StyleBoxEmpty());
            t.SetStylebox("panel", "PopupMenu", Box(Panel, Line2, 8, 1, 6));
            t.SetStylebox("hover", "PopupMenu", Box(Hover, Hover, 4, 0, 4));
            t.SetColor("font_hover_color", "PopupMenu", Accent);

            t.SetStylebox("panel", "PanelContainer", Box(Panel, Border, 12, 1));
            t.SetStylebox("panel", "Panel", Box(Panel, Border, 12, 1));
            t.SetStylebox("panel", "PopupPanel", Box(Panel, Border, 12, 1, 0));

            // sliders and scroll bars
            t.SetStylebox("slider", "HSlider", Box(Line2, Line2, 3, 0, 3));
            t.SetStylebox("grabber_area", "HSlider", Box(Accent, Accent, 3, 0, 3));
            t.SetStylebox("grabber_area_highlight", "HSlider", Box(Accent, Accent, 3, 0, 3));
            t.SetIcon("grabber", "HSlider", Dot(16, Accent));
            t.SetIcon("grabber_highlight", "HSlider", Dot(16, new Color("#f3c97f")));
            t.SetStylebox("scroll", "VScrollBar", Box(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), 4, 0, 0));
            t.SetStylebox("grabber", "VScrollBar", Box(Line2, Line2, 4, 0, 0));
            t.SetStylebox("grabber_highlight", "VScrollBar", Box(new Color("#46607a"), Line2, 4, 0, 0));
            t.SetStylebox("grabber_pressed", "VScrollBar", Box(new Color("#5d7a8c"), Line2, 4, 0, 0));
            t.SetConstant("separation", "VBoxContainer", 8);
            t.SetConstant("separation", "HBoxContainer", 8);
            t.SetColor("font_color", "CheckBox", Text); t.SetColor("font_hover_color", "CheckBox", Text); t.SetColor("font_pressed_color", "CheckBox", Text);
            t.SetColor("font_color", "CheckButton", Text); t.SetColor("font_hover_color", "CheckButton", Text); t.SetColor("font_pressed_color", "CheckButton", Text);
            t.SetColor("font_hover_pressed_color", "CheckButton", Text); t.SetColor("font_hover_pressed_color", "CheckBox", Text);
            foreach (var s in new[] { "normal", "hover", "pressed", "focus", "hover_pressed" }) { t.SetStylebox(s, "CheckButton", new StyleBoxEmpty()); t.SetStylebox(s, "CheckBox", new StyleBoxEmpty()); }
            t.SetIcon("checked", "CheckButton", Switch(true)); t.SetIcon("unchecked", "CheckButton", Switch(false));
            t.SetIcon("checked", "CheckBox", Tick(true)); t.SetIcon("unchecked", "CheckBox", Tick(false));
            return _theme = t;
        }
    }

    public static StyleBoxFlat Box(Color bg, Color border, int radius, int borderW = 1, int padV = 0, int padH = -1)
    {
        var b = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        b.SetBorderWidthAll(borderW); b.SetCornerRadiusAll(radius);
        if (padH < 0) padH = padV;
        b.ContentMarginTop = b.ContentMarginBottom = padV; b.ContentMarginLeft = b.ContentMarginRight = padH;
        b.AntiAliasing = true;
        return b;
    }

    static ImageTexture Dot(int size, Color c)
    {
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float r = size / 2f;
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            float d = new Vector2(x + 0.5f - r, y + 0.5f - r).Length();
            float a = Mathf.Clamp(r - d, 0, 1);
            img.SetPixel(x, y, new Color(c, a));
        }
        return ImageTexture.CreateFromImage(img);
    }
    static ImageTexture Switch(bool on)
    {
        int w = 34, h = 20; var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        var track = on ? Accent : Line2; var knob = on ? new Color("#1a1408") : Muted;
        float kx = on ? w - h / 2f : h / 2f;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float cx = Mathf.Clamp(x + 0.5f, h / 2f, w - h / 2f);
            float dt = new Vector2(x + 0.5f - cx, y + 0.5f - h / 2f).Length();
            var col = new Color(track, Mathf.Clamp(h / 2f - dt, 0, 1));
            float dk = new Vector2(x + 0.5f - kx, y + 0.5f - h / 2f).Length();
            float ka = Mathf.Clamp(h / 2f - 3 - dk, 0, 1);
            if (ka > 0) col = col.Lerp(new Color(knob, 1), ka);
            img.SetPixel(x, y, col);
        }
        return ImageTexture.CreateFromImage(img);
    }
    static ImageTexture Tick(bool on)
    {
        int s = 18; var img = Image.CreateEmpty(s, s, false, Image.Format.Rgba8);
        for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
        {
            bool edge = x < 2 || y < 2 || x >= s - 2 || y >= s - 2;
            Color c = on ? Accent : edge ? new Color("#5d7a8c") : Inset;
            if (on && ((x - 4 >= 0 && Math.Abs((y - 9) - (x - 4)) <= 1 && x <= 8) || (x >= 8 && x <= 14 && Math.Abs((y - 13) + (x - 8)) <= 1))) c = new Color("#1a1408");
            img.SetPixel(x, y, c);
        }
        return ImageTexture.CreateFromImage(img);
    }

    // ---------- building blocks ----------
    public static Label L(string text, int size = 14, Color? color = null, Font font = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var l = new Label { Text = text, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center };
        if (size != 14) l.AddThemeFontSizeOverride("font_size", size);
        if (color != null) l.AddThemeColorOverride("font_color", color.Value);
        if (font != null) l.AddThemeFontOverride("font", font);
        return l;
    }
    /// <summary>Wrapping paragraph text.</summary>
    public static Label P(string text, int size = 13, Color? color = null)
    {
        var l = L(text, size, color ?? Text2);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(10, 0);
        l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return l;
    }
    /// <summary>Small capitals heading such as "PAY AND MORALE".</summary>
    public static Label Caps(string text) { var l = L(text.ToUpperInvariant(), 11, Muted, SemiBold); return l; }
    public static Label H1(string text) => L(text, 18, Text, SemiBold);

    public static Button Btn(string text, Action onClick, string variation = null, int fontSize = 14)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        if (variation != null) b.ThemeTypeVariation = variation;
        if (fontSize != 14) b.AddThemeFontSizeOverride("font_size", fontSize);
        if (onClick != null) b.Pressed += onClick;
        return b;
    }

    public static HBoxContainer Row(int gap = 8, params Control[] kids)
    {
        var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", gap);
        foreach (var k in kids) h.AddChild(k);
        return h;
    }
    public static VBoxContainer Col(int gap = 8, params Control[] kids)
    {
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", gap);
        foreach (var k in kids) v.AddChild(k);
        return v;
    }
    public static Control Spacer(bool horizontal = true)
    {
        var c = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        if (horizontal) c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; else c.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        return c;
    }
    public static Control Gap(int h) => new Control { CustomMinimumSize = new Vector2(0, h), MouseFilter = Control.MouseFilterEnum.Ignore };
    public static ColorRect HLine() => new() { Color = Border, CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore };

    public static PanelContainer Boxed(Control content, Color? bg = null, Color? border = null, int radius = 10, int pad = 12)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Box(bg ?? Inset, border ?? Border, radius, 1, pad));
        p.AddChild(content);
        return p;
    }
    /// <summary>Stat card: small label, big value, optional note.</summary>
    public static PanelContainer Card(string label, string value, string sub = null, Color? valueColor = null)
    {
        var v = Col(0, L(label, 11, Muted), L(value, 17, valueColor ?? Text, SemiBold));
        if (sub != null) v.AddChild(L(sub, 11, Muted));
        var c = Boxed(v, null, null, 8, 9);
        c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return c;
    }
    public static HBoxContainer Cards(params Control[] cards) { var h = Row(8, cards); return h; }

    /// <summary>A horizontal bar meter (0-1).</summary>
    public static Control Meter(double v, Color col, int height = 8)
    {
        var back = new Panel { CustomMinimumSize = new Vector2(40, height), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        back.AddThemeStyleboxOverride("panel", Box(Border, Border, height / 2, 0));
        var fill = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
        fill.AddThemeStyleboxOverride("panel", Box(col, col, height / 2, 0));
        back.AddChild(fill);
        fill.AnchorBottom = 1; fill.AnchorRight = (float)Math.Clamp(v, 0, 1);
        return back;
    }

    /// <summary>A scrolling column that fills the space it's given.</summary>
    public static (ScrollContainer scroll, VBoxContainer body) Scroll(int gap = 0)
    {
        var s = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var v = Col(gap); v.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        s.AddChild(v);
        return (s, v);
    }

    public static MarginContainer Pad(Control c, int l, int t, int r, int b)
    {
        var m = new MarginContainer();
        m.AddThemeConstantOverride("margin_left", l); m.AddThemeConstantOverride("margin_top", t);
        m.AddThemeConstantOverride("margin_right", r); m.AddThemeConstantOverride("margin_bottom", b);
        m.AddChild(c);
        // a padded box takes the space its content asks for (a scroll list inside keeps its height)
        if ((c.SizeFlagsVertical & Control.SizeFlags.Expand) != 0) m.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        if ((c.SizeFlagsHorizontal & Control.SizeFlags.Expand) != 0) m.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return m;
    }

    // ---------- formats ----------
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static double Yf => E.YearFrac(G.State.Turn);
    /// <summary>Money held in base dollars, shown in that year's dollars, short form ($12.3k, $4.21M).</summary>
    public static string Money(double bas, double? yf = null, bool exact = false)
    {
        double v = E.Nominal(bas, yf ?? Yf), a = Math.Abs(v); string s = v < 0 ? "−$" : "$";
        if (exact || a < 10000) return s + Math.Round(a).ToString("#,0", Inv);
        if (a < 1e6) return s + (a / 1e3).ToString(a < 1e5 ? "0.0" : "0", Inv) + "k";
        if (a < 1e9) return s + (a / 1e6).ToString(a < 1e7 ? "0.00" : "0.0", Inv) + "M";
        return s + (a / 1e9).ToString("0.00", Inv) + "B";
    }
    /// <summary>The two-letter flight code: the airline's own, or its initials ("Albion Airways" → AA).</summary>
    public static string FlightCode(Sim.Airline al)
    {
        if ((al.Code ?? "").Length >= 2) return al.Code[..2].ToUpperInvariant();
        var words = (al.Name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetter(w[0])).ToList();
        string c = words.Count >= 2 ? $"{words[0][0]}{words[1][0]}" : words.Count == 1 ? words[0][..Math.Min(2, words[0].Length)] : "";
        return (c + "XX")[..2].ToUpperInvariant();
    }
    /// <summary>Small amounts with cents below $10, e.g. "$0.45".</summary>
    public static string MoneySmall(double bas, double? yf = null)
    {
        double v = E.Nominal(bas, yf ?? Yf);
        return Math.Abs(v) < 10 ? "$" + v.ToString("0.00", Inv) : Money(bas, yf, true);
    }
    /// <summary>Signed money for profits: "+$21.3k" / "−$2.4k".</summary>
    public static string MoneySigned(double bas, double? yf = null) => (E.Nominal(bas, yf ?? Yf) >= 0 ? "+" : "") + Money(bas, yf);
    /// <summary>Accounts style: whole dollars, costs in brackets.</summary>
    public static string Acct(double bas, double? yf = null, bool cost = false)
    {
        double v = Math.Round(E.Nominal(bas, yf ?? Yf));
        string s = Math.Abs(v).ToString("#,0", Inv);
        return (cost ? v > 0 : v < 0) ? "(" + s + ")" : s;
    }
    public static string Num(double n) => Math.Round(n).ToString("#,0", Inv);
    public static string Pct(double x) => Math.Round(x * 100).ToString(Inv) + "%";
    public static string Miles(double km) => Num(km * 0.621371) + " mi";
    public static string Date(int turn) => DateTime.Parse(JsDate.IsoDate(E.DateOf(turn)), Inv).ToString("d MMM yyyy", Inv);
    public static string MonthYear(int turn) => DateTime.Parse(JsDate.IsoDate(E.DateOf(turn)), Inv).ToString("MMM yyyy", Inv);
    public static int Year(int turn) => JsDate.Year(E.DateOf(turn));
    public static int Month(int turn) => DateTime.Parse(JsDate.IsoDate(E.DateOf(turn)), Inv).Month;
    public static string Hm(double m) => $"{(int)(m / 60)}h {(int)Math.Round(m % 60):00}m";

    public static City City(string id) => G.Data.CityById[id];
    public static string CityName(string id) => G.Data.CityById.TryGetValue(id, out var c) ? ShortName(c.Name) : id;
    public static string ShortName(string n)
    {
        int i = n.IndexOf(" ("); if (i > 0) n = n[..i];
        i = n.IndexOf('/'); if (i > 0) n = n[..i];
        return n.Trim();
    }
    public static string AcName(string type) => E.ACI.TryGetValue(type, out var a) ? a.Name : type;
    public static string RouteName(Route r) => CityName(r.A) + " – " + CityName(r.B);

    /// <summary>Metro population for a year: between the 1950 and 2030 figures (growth assumed steady).</summary>
    public static double Population(City c, double yf)
    {
        if (c.P50 <= 0) return 0;
        if (c.P30 <= 0 || yf <= 1950) return c.P50;
        double k = Math.Clamp((yf - 1950) / 80, 0, 1);
        return c.P50 * Math.Pow(c.P30 / c.P50, k);
    }
    public static string People(double n) => n >= 1e6 ? (n / 1e6).ToString(n < 1e7 ? "0.0" : "0", Inv) + " million" : n >= 1e3 ? Num(Math.Round(n / 1e3) * 1e3) : Num(n);

    public static Color AirlineColour(Airline al) => ParseColour(al.Player ? al.Livery?.Tail ?? "#d6127e" : al.Livery?.Tail ?? al.Color ?? "#6b7a88");
    /// <summary>Colours from the game data: "#rrggbb" or CSS "hsl(h,s%,l%)".</summary>
    public static Color ParseColour(string c)
    {
        if (c != null && c.StartsWith("hsl", StringComparison.OrdinalIgnoreCase))
        {
            var v = c[(c.IndexOf('(') + 1)..c.IndexOf(')')].Split(',').Select(x => double.Parse(x.Trim().TrimEnd('%'), Inv)).ToArray();
            double h = v[0] / 360, sat = v[1] / 100, l = v[2] / 100;
            double val = l + sat * Math.Min(l, 1 - l), sv = val == 0 ? 0 : 2 * (1 - l / val);
            return Color.FromHsv((float)(h - Math.Floor(h)), (float)sv, (float)val);
        }
        return Color.FromString(c ?? "", new Color(0.42f, 0.48f, 0.53f));
    }

    public static void Clear(Node n) { foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); } }
}
