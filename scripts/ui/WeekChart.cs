using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;

namespace AirlineManager.UI;

/// <summary>
/// One aircraft's week: a row per day, 24 hours across, in one city's local time.
/// Flights are solid bars with the airport codes, time on the ground away is a thin line, and a proposed new trip is drawn in amber.
/// </summary>
public partial class WeekChart : Control
{
    public sealed class Bar { public double From, To; public string Label; public Color Col; public bool Ground; }
    readonly List<Bar> _bars = new();
    readonly double _tz;
    public int RowH = 22, LabelW = 40, HeaderH = 18;

    /// <param name="tzHours">time zone the chart is drawn in</param>
    public WeekChart(double tzHours) { _tz = tzHours; MouseFilter = MouseFilterEnum.Pass; }

    static string Code(string city) => Game.Instance.Data.CityById.TryGetValue(city, out var c) ? (c.Codes ?? city).Split('/')[0] : city;

    /// <summary>Add a week of trips (times in UTC minutes of the week).</summary>
    public void AddTrips(IEnumerable<Trip> trips, Color col)
    {
        foreach (var t in trips)
        {
            _bars.Add(new Bar { From = t.Dep, To = t.ArrB, Label = $"{Code(t.A)}–{Code(t.B)}", Col = col });
            _bars.Add(new Bar { From = t.ArrB, To = t.RetDep, Col = col, Ground = true });
            _bars.Add(new Bar { From = t.RetDep, To = t.ArrA, Label = $"{Code(t.B)}–{Code(t.A)}", Col = col });
        }
    }
    public void AddBar(double from, double to, string label, Color col, bool ground = false) => _bars.Add(new Bar { From = from, To = to, Label = label, Col = col, Ground = ground });

    public override Vector2 _GetMinimumSize() => new(300, HeaderH + RowH * 7 + 2);

    readonly List<(Rect2 r, Bar b)> _hits = new();

    /// <summary>Hovering a flight shows where it goes and when.</summary>
    public override string _GetTooltip(Vector2 at)
    {
        foreach (var (r, b) in _hits) if (r.Grow(2).HasPoint(at)) return $"{b.Label}  {T(b.From)}–{T(b.To)}";
        return "";
    }
    string T(double m) { double x = ((m + _tz * 60) % 1440 + 1440) % 1440; return $"{(int)(x / 60):00}:{(int)(x % 60):00}"; }

    public override void _Draw()
    {
        _hits.Clear(); TooltipText = " ";
        float w = Size.X - LabelW, hourW = w / 24f;
        var font = Ui.Regular; int fs = 10;
        // hour grid
        for (int h = 0; h <= 24; h += 3)
        {
            float x = LabelW + h * hourW;
            DrawLine(new Vector2(x, HeaderH - 2), new Vector2(x, HeaderH + RowH * 7), Ui.Line, 1);
            if (h < 24) DrawString(font, new Vector2(x + 2, HeaderH - 5), $"{h:00}", HorizontalAlignment.Left, -1, fs, Ui.Faint);
        }
        for (int d = 0; d < 7; d++)
        {
            float y = HeaderH + d * RowH;
            DrawString(font, new Vector2(0, y + RowH * 0.68f), Engine.DAYS[d], HorizontalAlignment.Left, -1, 11, Ui.Muted);
            DrawLine(new Vector2(LabelW, y + RowH), new Vector2(Size.X, y + RowH), Ui.Line, 1);
        }
        const double WEEK = 7 * 1440;
        foreach (var b in _bars)
        {
            double a = b.From + _tz * 60, e = b.To + _tz * 60;
            double len = e - a; if (len <= 0) continue;
            a = ((a % WEEK) + WEEK) % WEEK;
            double done = 0; bool first = true;
            while (done < len - 0.01)
            {
                double pos = (a + done) % WEEK; int day = (int)(pos / 1440); double inDay = pos - day * 1440;
                double seg = Math.Min(len - done, 1440 - inDay);
                float x0 = LabelW + (float)(inDay / 60) * hourW, x1 = LabelW + (float)((inDay + seg) / 60) * hourW;
                float y = HeaderH + day * RowH;
                if (b.Ground) DrawLine(new Vector2(x0, y + RowH / 2f), new Vector2(x1, y + RowH / 2f), new Color(b.Col, 0.45f), 2);
                else
                {
                    var r = new Rect2(x0, y + 3, Math.Max(2, x1 - x0 - 1), RowH - 6);
                    DrawRect(r, b.Col);
                    if (b.Label != null) _hits.Add((r, b));
                    if (first && b.Label != null)
                    {
                        // full label, or just where it lands, or nothing (the tooltip still has it)
                        string text = b.Label;
                        if (font.GetStringSize(text, HorizontalAlignment.Left, -1, fs).X + 6 >= r.Size.X) text = b.Label.Split('–').Last();
                        int f2 = fs; if (font.GetStringSize(text, HorizontalAlignment.Left, -1, f2).X + 4 >= r.Size.X) f2 = 9;
                        if (font.GetStringSize(text, HorizontalAlignment.Left, -1, f2).X + 4 < r.Size.X)
                            DrawString(font, new Vector2(r.Position.X + 2, r.Position.Y + r.Size.Y * 0.72f), text, HorizontalAlignment.Left, -1, f2, new Color("#0e171f"));
                    }
                }
                done += seg; first = false;
            }
        }
    }
}
