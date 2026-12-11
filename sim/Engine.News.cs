using System;
using System.Collections.Generic;
using System.Linq;

namespace AirlineManager.Sim;

/// <summary>
/// News of new aircraft types: flight testing begins (a year and a half before service, or the type's "firstFlight" year in
/// data/aircraft.json), orders open (a year before service), and the first delivery, naming the airline that took it (the launch customer).
/// Items have kind "aircraft". Not in Classic mode.
/// </summary>
public sealed partial class Engine
{
    void AircraftNews(GameState st)
    {
        if (Classic) return;
        double yf = YearFrac(st.Turn);
        if (StartTypeNews(st, yf)) return;
        foreach (var a in D.Aircraft)
        {
            if (a.Market == "X") continue;
            double test = a.FirstFlight > 0 ? a.FirstFlight : a.Entry - 1.5, orders = a.Entry - 1;
            if (yf >= test && st.TypeNews.Add("test:" + a.Id) && yf < a.Entry)
                AddNews(st, $"The {a.Name} begins flight testing. {a.Maker}; {a.Seats} seats, {Round(a.Range * 0.621371 / 10) * 10:N0} mi range; in service from {a.Entry}.", "aircraft");
            if (yf >= orders && st.TypeNews.Add("orders:" + a.Id) && yf < a.Entry + 0.5)
                AddNews(st, $"Orders open for the {a.Name}: ${Round(Nominal(NewPrice(a.Id), yf) / 1000) * 1000:N0} each, first deliveries in {a.Entry}.", "aircraft");
            // in service for a while with no delivery news (no airline ordered it): don't announce it late
            if (yf >= a.Entry + 2) st.TypeNews.Add("first:" + a.Id);
        }
    }

    /// <summary>At the start of a game, what has already happened isn't news: types already flying or in service are marked as told.</summary>
    bool StartTypeNews(GameState st, double yf)
    {
        st.TypeNews ??= new HashSet<string>();
        if (!st.TypeNews.Add("start")) return false;
        var flying = st.Airlines.SelectMany(al => al.Fleet).Select(p => p.Type).ToHashSet();
        foreach (var a in D.Aircraft)
        {
            double test = a.FirstFlight > 0 ? a.FirstFlight : a.Entry - 1.5;
            if (yf >= test) st.TypeNews.Add("test:" + a.Id);
            if (yf >= a.Entry - 1) st.TypeNews.Add("orders:" + a.Id);
            if (yf >= a.Entry || flying.Contains(a.Id)) st.TypeNews.Add("first:" + a.Id);
        }
        return true;
    }

    /// <summary>A new aircraft was delivered: the first of its type makes the news.</summary>
    void FirstDelivery(GameState st, Airline al, string type)
    {
        if (Classic) return;
        StartTypeNews(st, YearFrac(st.Turn));
        if (!st.TypeNews.Add("first:" + type)) return;
        var a = ACI[type];
        AddNews(st, $"First {a.Name} delivered, to {al.Name}, the launch customer.", "aircraft", al.Player ? al.Id : null);
    }
}
