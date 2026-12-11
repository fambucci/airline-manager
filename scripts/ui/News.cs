using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AirlineManager.Sim;
using Engine = AirlineManager.Sim.Engine;
using Plane = AirlineManager.Sim.Plane;

namespace AirlineManager.UI;

/// <summary>Sorting news into groups, important items first.</summary>
public static class NewsSort
{
    static Game G => Game.Instance;
    static Engine E => G.Engine;

    public enum Group { Crisis, Aircraft, YourAirport, YourAirline, World, Rivals }
    public static readonly Dictionary<Group, string> Tag = new()
    {
        [Group.Crisis] = "CRISIS", [Group.Aircraft] = "NEW AIRCRAFT", [Group.YourAirport] = "YOUR AIRPORT", [Group.YourAirline] = "YOUR AIRLINE", [Group.World] = "WORLD", [Group.Rivals] = "RIVALS",
    };

    public static Group Of(NewsItem n, Airline me, HashSet<string> myCities)
    {
        if (n.Kind == "aircraft") return Group.Aircraft;
        if (n.Al == me.Id) return Group.YourAirline;
        if (n.Al != null) return Group.Rivals;
        if (n.Text.Contains(" airport "))
        {
            foreach (var id in myCities) if (n.Text.StartsWith(G.Data.CityById[id].Name + " airport")) return Group.YourAirport;
            return Group.World;
        }
        if (n.Kind == "bad") return Group.Crisis;
        if (n.Text.StartsWith("Lease") || n.Text.StartsWith("Delivered") || n.Text.StartsWith("Opened an office") || n.Text.StartsWith("Warning")) return Group.YourAirline;
        if (n.Text.Contains(" is now a ")) return Group.YourAirline;
        return Group.World;
    }
    public static bool Important(Group g, NewsItem n) => g is Group.Crisis or Group.YourAirport or Group.Aircraft || (g == Group.YourAirline && n.Kind == "bad");

    public static HashSet<string> MyCities(Airline me)
    {
        var s = new HashSet<string>(me.Offices);
        foreach (var r in me.Routes) { s.Add(r.A); s.Add(r.B); foreach (var x in r.Stops) s.Add(x); }
        return s;
    }

    /// <summary>One news item: a coloured tag for important items, first sentence in bold.</summary>
    public static Control Item(NewsItem n, Group g, bool important, bool showDate)
    {
        var col = Ui.Col(3);
        var head = Ui.Row(8);
        if (showDate) head.AddChild(Ui.L(Ui.Date(n.Turn), 11, Ui.Muted));
        if (important || g is Group.YourAirline)
        {
            var tagBg = g == Group.Crisis ? Ui.AlertTag : g == Group.YourAirport ? new Color("#2f6f8f") : g == Group.Aircraft ? new Color("#6a5a9a") : n.Kind == "bad" ? Ui.AlertTag : new Color("#3d5a46");
            var tag = Ui.Boxed(Ui.L(Tag[g], 10, Colors.White, Ui.Bold), tagBg, tagBg, 5, 2);
            ((StyleBoxFlat)tag.GetThemeStylebox("panel")).ContentMarginLeft = 7; ((StyleBoxFlat)tag.GetThemeStylebox("panel")).ContentMarginRight = 7;
            head.AddChild(tag);
        }
        if (head.GetChildCount() > 0) col.AddChild(head);
        string t = n.Text; int dot = t.IndexOf(". ");
        if (important && dot > 0 && dot < t.Length - 2)
        {
            col.AddChild(Ui.P(t[..(dot + 1)], 14, Ui.Text).With(l => l.AddThemeFontOverride("font", Ui.SemiBold)));
            col.AddChild(Ui.P(t[(dot + 2)..], 13, Ui.Text2));
        }
        else col.AddChild(Ui.P(t, 13, important ? Ui.Text : Ui.Text2).With(l => { if (important) l.AddThemeFontOverride("font", Ui.SemiBold); }));
        if (!important) return Ui.Pad(col, 0, 2, 0, 2);
        var box = Ui.Boxed(col, g == Group.Crisis ? Ui.AlertBg : Ui.Inset, g == Group.Crisis ? Ui.AlertEdge : Ui.Border, 10, 12);
        return box;
    }
}

public static class ControlExt
{
    public static T With<T>(this T c, Action<T> f) where T : Control { f(c); return c; }
}

/// <summary>The pop-up after each turn: how it went, then the news with the important items at the top.</summary>
public partial class TurnPopup : PanelContainer
{
    static Game G => Game.Instance;
    static Engine E => G.Engine;
    readonly TurnReport _rep; readonly NewsItem _newsBefore; readonly double _cashBefore; readonly int _turns;

    public TurnPopup(TurnReport rep, NewsItem newsBefore, double cashBefore, int turns = 1) { _rep = rep; _newsBefore = newsBefore; _cashBefore = cashBefore; _turns = turns; }

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 14, 1, 0));
        CustomMinimumSize = new Vector2(780, 0);
        Build();
    }

    void Build()
    {
        Ui.Clear(this);
        var st = G.State; var me = E.Me(st); var rep = _rep;
        var root = Ui.Col(0); AddChild(root);
        var top = Ui.Row(12, Ui.Col(2, Ui.L((_turns > 1 ? $"{_turns} TURNS TO " : "TURN TO ") + Ui.Date(st.Turn).ToUpperInvariant(), 11, Ui.Muted, Ui.SemiBold), Ui.L("News", 22, Ui.Text, Ui.SemiBold)), Ui.Spacer());
        if (rep != null)
        {
            double yf = E.YearFrac(rep.Turn);
            top.AddChild(Ui.Col(0, Ui.L("Your profit", 12, Ui.Muted, null, HorizontalAlignment.Right), Ui.L(Ui.MoneySigned(rep.Profit, yf), 22, rep.Profit < 0 ? Ui.Bad : Ui.Good, Ui.SemiBold, HorizontalAlignment.Right)));
        }
        root.AddChild(Ui.Pad(top, 24, 18, 24, 12));

        var (scroll, body) = Ui.Scroll(10);
        scroll.CustomMinimumSize = new Vector2(0, Math.Min(560, GetViewportRect().Size.Y - 260));
        root.AddChild(Ui.Pad(scroll, 24, 0, 16, 0));
        var inner = Ui.Col(10); inner.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(Ui.Pad(inner, 0, 0, 10, 0));

        if (rep != null)
        {
            double yf = E.YearFrac(rep.Turn);
            var h = me.History; var prev = h.Count >= 2 ? h[^2] : null;
            double lf = rep.Ask > 0 ? rep.Rpk / rep.Ask : 0;
            inner.AddChild(Ui.Cards(Ui.Card("Revenue", Ui.Money(rep.Revenue, yf)), Ui.Card("Costs", Ui.Money(rep.Costs, yf)),
                Ui.Card("Passengers", Ui.Num(rep.Pax), _turns == 1 && prev != null && prev.Pax > 0 ? $"{(rep.Pax >= prev.Pax ? "+" : "−")}{Math.Abs(Math.Round((rep.Pax / prev.Pax - 1) * 100))}% on last turn" : null),
                Ui.Card("Occupancy", Ui.Pct(lf)), Ui.Card("Cash", Ui.Money(me.Cash), (me.Cash - _cashBefore >= 0 ? "+" : "") + Ui.Money(me.Cash - _cashBefore))));
            if (rep.Strike != null)
                inner.AddChild(Ui.Boxed(Ui.P($"Strike: {Staff.Keys[Array.IndexOf(Staff.Keys, rep.Strike.K) is var i && i >= 0 ? i : 0]} walked out; {Ui.Pct(rep.Strike.Cut)} of flights cancelled.", 14, Ui.Bad), Ui.AlertBg, Ui.AlertEdge, 10, 12));
        }

        // leases due
        var due = (st.LeaseDue ?? new List<int>()).Select(id => E.PlaneById(me, id)).Where(p => p != null && !p.Owned && p.Lease.Due).ToList();
        if (due.Count > 0)
        {
            var lc = Ui.Col(6, Ui.L("Leases ending next turn", 14, Ui.Text, Ui.SemiBold));
            foreach (var p in due)
            {
                var row = Ui.Row(8, Ui.L($"{p.Name}", 14, Ui.Text, Ui.SemiBold), Ui.L($"{Ui.AcName(p.Type)} · {Math.Floor(Ui.Yf - p.Built)} yrs · {Ui.Money(E.ExtendOffer(st, me, p))} a turn", 12, Ui.Muted), Ui.Spacer());
                foreach (var y in new[] { 1, 2, 5 }) { int yy = y; row.AddChild(Ui.Btn($"+{y} yr", () => { E.ExtendLease(st, me, p.Id, yy); st.LeaseDue?.Remove(p.Id); Build(); Hud.I.Refresh(); }, null, 12)); }
                row.AddChild(Ui.Btn("Return", () => { E.Sell(st, me, p.Id); st.LeaseDue?.Remove(p.Id); Build(); Hud.I.Refresh(); }, null, 12));
                lc.AddChild(row);
            }
            inner.AddChild(Ui.Boxed(lc));
        }

        // news since the turn began
        var news = new List<NewsItem>();
        foreach (var x in st.News) { if (_newsBefore != null && ReferenceEquals(x, _newsBefore)) break; if (_newsBefore == null && x.Turn < st.Turn - 1) break; news.Add(x); }
        var mine = NewsSort.MyCities(me);
        var sorted = news.Select(n => (n, g: NewsSort.Of(n, me, mine))).Select(x => (x.n, x.g, imp: NewsSort.Important(x.g, x.n))).ToList();
        foreach (var x in sorted.Where(x => x.imp).OrderBy(x => x.g)) inner.AddChild(NewsSort.Item(x.n, x.g, true, false));
        foreach (var grp in sorted.Where(x => !x.imp).GroupBy(x => x.g).OrderBy(g => g.Key))
        {
            inner.AddChild(Ui.Gap(2));
            inner.AddChild(Ui.Caps(grp.Key == NewsSort.Group.Rivals ? "Rivals and the industry" : grp.Key == NewsSort.Group.YourAirline ? "Your airline" : "The world"));
            foreach (var x in grp.Take(25)) inner.AddChild(NewsSort.Item(x.n, x.g, false, false));
        }
        if (news.Count == 0) inner.AddChild(Ui.P("A quiet turn.", 13, Ui.Muted));

        var go = Ui.Btn("Continue", () => Hud.I.CloseModal(), "Primary", 15); go.CustomMinimumSize = new Vector2(140, 42);
        var all = Ui.Btn("All news", () => { Hud.I.CloseModal(); Hud.I.Open(new NewsScreen()); });
        root.AddChild(Ui.Pad(Ui.Row(10, Ui.Spacer(), all, go), 24, 14, 24, 18));
    }
}

/// <summary>Every news item, newest first, with filters.</summary>
public partial class NewsScreen : Screen
{
    public override string Key => "news";
    int _filter;
    static readonly string[] Filters = { "All", "Important", "Your airline", "Rivals", "Aircraft", "World" };

    protected override void Build(VBoxContainer root)
    {
        Header(root, "News");
        root.AddChild(Ui.Pad(Tabs.Segmented(Filters, _filter, i => { _filter = i; Refresh(); }), 20, 0, 20, 10).With(m => m.SizeFlagsHorizontal = SizeFlags.ShrinkBegin));
        var (scroll, body) = Ui.Scroll(10);
        root.AddChild(Ui.Pad(scroll, 20, 0, 12, 16).With(m => m.SizeFlagsVertical = SizeFlags.ExpandFill));
        var inner = Ui.Col(10); inner.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(Ui.Pad(inner, 0, 0, 8, 0));
        var me = Me; var mine = NewsSort.MyCities(me);
        int n = 0;
        foreach (var x in St.News)
        {
            var g = NewsSort.Of(x, me, mine); bool imp = NewsSort.Important(g, x);
            bool show = _filter switch { 1 => imp, 2 => g == NewsSort.Group.YourAirline, 3 => g == NewsSort.Group.Rivals, 4 => g == NewsSort.Group.Aircraft, 5 => g is NewsSort.Group.World or NewsSort.Group.Crisis or NewsSort.Group.YourAirport, _ => true };
            if (!show) continue;
            inner.AddChild(NewsSort.Item(x, g, imp, true));
            if (++n >= 200) break;
        }
        if (n == 0) inner.AddChild(Ui.P("Nothing here yet.", 13, Ui.Muted));
    }
}
