using System;
using Godot;

namespace AirlineManager.UI;

/// <summary>A square button that draws a simple line icon (globe, gear, calendar, chevron).</summary>
public partial class IconButton : Button
{
    public string Icon;
    public float IconSize;
    public Color Tint = Ui.Text2;

    public IconButton(string icon, float size, Action onClick, string tip = null)
    {
        Icon = icon; IconSize = size;
        CustomMinimumSize = new Vector2(size, size);
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = tip ?? "";
        var sb = Ui.Box(Ui.Panel, Ui.Border, (int)(size / 2), 1, 0);
        var hv = Ui.Box(Ui.Hover, new Color("#46607a"), (int)(size / 2), 1, 0);
        AddThemeStyleboxOverride("normal", sb); AddThemeStyleboxOverride("hover", hv); AddThemeStyleboxOverride("pressed", hv);
        AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        if (onClick != null) Pressed += onClick;
        MouseEntered += () => { Tint = Ui.Accent; QueueRedraw(); };
        MouseExited += () => { Tint = Ui.Text2; QueueRedraw(); };
    }

    public override void _Draw() => Draw(this, Icon, Size / 2, Mathf.Min(Size.X, Size.Y) * 0.3f, Tint);

    /// <summary>Draw an icon of radius r centred at c.</summary>
    public static void Draw(CanvasItem ci, string icon, Vector2 c, float r, Color col)
    {
        float w = Mathf.Max(1.4f, r * 0.13f);
        switch (icon)
        {
            case "globe":
                ci.DrawArc(c, r, 0, Mathf.Tau, 48, col, w, true);
                ci.DrawLine(c + new Vector2(-r, 0), c + new Vector2(r, 0), col, w, true);
                DrawEllipse(ci, c, r * 0.45f, r, col, w);
                foreach (float y in new[] { -0.55f, 0.55f })
                {
                    float hw = r * Mathf.Sqrt(1 - y * y);
                    ci.DrawLine(c + new Vector2(-hw, y * r), c + new Vector2(hw, y * r), col, w, true);
                }
                break;
            case "gear":
                {
                    int teeth = 8;
                    var pts = new Vector2[teeth * 4 + 1];
                    for (int i = 0; i < teeth * 4; i++)
                    {
                        float a = i / (float)(teeth * 4) * Mathf.Tau - Mathf.Pi / (teeth * 2);
                        float rr = (i % 4 == 1 || i % 4 == 2) ? r : r * 0.74f;
                        pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                    }
                    pts[^1] = pts[0];
                    ci.DrawPolyline(pts, col, w, true);
                    ci.DrawArc(c, r * 0.32f, 0, Mathf.Tau, 24, col, w, true);
                    break;
                }
            case "down":
                ci.DrawPolyline(new[] { c + new Vector2(-r * 0.6f, -r * 0.25f), c + new Vector2(0, r * 0.35f), c + new Vector2(r * 0.6f, -r * 0.25f) }, col, w * 1.2f, true);
                break;
            case "calendar":
                ci.DrawRect(new Rect2(c - new Vector2(r, r * 0.8f), new Vector2(r * 2, r * 1.7f)), col, false, w);
                ci.DrawLine(c + new Vector2(-r, -r * 0.35f), c + new Vector2(r, -r * 0.35f), col, w);
                break;
        }
    }

    static void DrawEllipse(CanvasItem ci, Vector2 c, float rx, float ry, Color col, float w)
    {
        var pts = new Vector2[41];
        for (int i = 0; i <= 40; i++) { float a = i / 40f * Mathf.Tau; pts[i] = c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry); }
        ci.DrawPolyline(pts, col, w, true);
    }
}
