using System;
using System.Collections.Generic;
using System.Linq;

namespace AirlineManager.Sim;

/// <summary>
/// Airline groups (new rules): shares in other airlines, dividends, control above 50%, and subsidiaries the player starts.
/// A subsidiary is run by its own management (the same rules as the rival airlines); its owner can put money in or take it out,
/// give it spare aircraft, buy or sell shares, merge it or sell it.
/// </summary>
public sealed partial class Engine
{
    /// <summary>What the whole airline is worth to a buyer of shares (no premium, no distress discount).</summary>
    public double CompanyValue(GameState st, Airline al)
    {
        double assets = Math.Max(0, al.Cash) + OwnedValue(st, al) + OrderValue(al), debt = Debt(st, al) + Math.Max(0, -al.Cash);
        double freq = 0; foreach (var r in al.Routes) freq += RouteFreq(r);
        double network = freq * 20000 * WageFactor(al, YearFrac(st.Turn)) + al.Brand * 40000;
        return Math.Max(0.05 * assets + 250000, assets - debt + network);
    }

    public double Stake(Airline owner, Airline target) => owner.Stakes != null && owner.Stakes.TryGetValue(target.Id, out var f) ? f : 0;

    /// <summary>Whether shares can be bought: private airlines, and state airlines once privatisation starts (1987).</summary>
    public Check CanBuyShares(GameState st, Airline buyer, Airline target)
    {
        if (Classic) return Check.No("Not in classic mode");
        if (target.Player || target == buyer || target.Status != "active") return Check.No("Not for sale");
        if (target.Owner is int o && o != buyer.Id) return Check.No($"Controlled by {Al(st, o)?.Name ?? "another airline"}");
        if (target.Kind == "flag" && YearFrac(st.Turn) < 1987 && Stake(buyer, target) == 0 && target.Owner != buyer.Id) return Check.No("State-owned: shares are sold from 1987, when privatisation starts");
        if (Stake(buyer, target) >= 0.999) return Check.No("You own all of it");
        return Check.Yes;
    }

    /// <summary>Price of a block of shares. Gaining control (passing 50%) costs a premium.</summary>
    public double SharePrice(GameState st, Airline buyer, Airline target, double frac)
    {
        double have = Stake(buyer, target), after = Math.Min(1, have + frac), v = CompanyValue(st, target);
        double below = Math.Max(0, Math.Min(after, 0.5) - have), above = Math.Max(0, after - Math.Max(have, 0.5));
        return v * (below * 1.05 + above * 1.3);
    }

    public string BuyShares(GameState st, Airline buyer, Airline target, double frac)
    {
        var c = CanBuyShares(st, buyer, target); if (!c.Ok) return c.Why;
        frac = Math.Min(frac, 1 - Stake(buyer, target));
        double price = SharePrice(st, buyer, target, frac);
        if (buyer.Cash < price) return "Not enough cash";
        buyer.Cash -= price; Ledger(buyer, "acquisitions", -price);
        (buyer.Stakes ??= new())[target.Id] = Stake(buyer, target) + frac;
        if (Stake(buyer, target) > 0.5 && target.Owner != buyer.Id)
        {
            target.Owner = buyer.Id;
            AddNews(st, $"{buyer.Name} takes control of {target.Name} with {Math.Round(Stake(buyer, target) * 100)}% of its shares.", "info", buyer.Id);
        }
        else if (buyer.Player) AddNews(st, $"Bought {Math.Round(frac * 100)}% of {target.Name}; you now own {Math.Round(Stake(buyer, target) * 100)}%.", "info", buyer.Id);
        st.PairIdx = null;
        return null;
    }

    public string SellShares(GameState st, Airline owner, Airline target, double frac)
    {
        double have = Stake(owner, target); if (have <= 0) return "You own none of it";
        frac = Math.Min(frac, have);
        double v = CompanyValue(st, target) * frac * 0.95;
        owner.Cash += v; Ledger(owner, "acquisitions", v);
        if (have - frac < 0.001) owner.Stakes.Remove(target.Id); else owner.Stakes[target.Id] = have - frac;
        if (Stake(owner, target) <= 0.5 && target.Owner == owner.Id) { target.Owner = null; target.OwnerControlled = false; }
        if (owner.Player) AddNews(st, $"Sold {Math.Round(frac * 100)}% of {target.Name}.", "info", owner.Id);
        return null;
    }

    /// <summary>Move money between an owner and an airline it controls (positive: into the subsidiary).</summary>
    public string MoveCash(GameState st, Airline owner, Airline sub, double amount)
    {
        if (sub.Owner != owner.Id) return "Not yours";
        if (amount > 0 && owner.Cash < amount) return "Not enough cash";
        if (amount < 0 && sub.Cash < -amount) return $"{sub.Name} has only {Math.Round(Math.Max(0, sub.Cash)):N0} to give";
        owner.Cash -= amount; sub.Cash += amount;
        Ledger(owner, "subsidiaries", -amount); Ledger(sub, "subsidiaries", amount);
        return null;
    }

    /// <summary>Give an idle aircraft to an airline you control.</summary>
    public string GivePlane(GameState st, Airline owner, Airline sub, int planeId)
    {
        if (sub.Owner != owner.Id) return "Not yours";
        var p = owner.Fleet.FirstOrDefault(x => x.Id == planeId); if (p == null) return "Not in your fleet";
        if (owner.Routes.Any(r => r.Flights.Any(f => f.Plane == planeId))) return $"{p.Name} is flying your routes; take it off them first";
        owner.Fleet.Remove(p); p.Base = null;
        p.Name = Registration(st, sub, p.Id); sub.ShipNo++;
        sub.Fleet.Add(p);
        return null;
    }

    /// <summary>Dividends: airlines pay a share of their profit to their shareholders each turn.</summary>
    void PayDividends(GameState st)
    {
        if (Classic) return;
        foreach (var owner in st.Airlines)
        {
            if (owner.Stakes == null || owner.Stakes.Count == 0) continue;
            foreach (var (id, frac) in owner.Stakes.ToList())
            {
                var t = Al(st, id);
                if (t == null || t.Status != "active") { owner.Stakes.Remove(id); continue; }
                double profit = t.History.Count > 0 ? t.History[^1].Profit : 0;
                if (profit <= 0 || t.Cash <= 0) continue;
                double div = Math.Min(t.Cash * 0.5, 0.3 * profit) * frac;
                t.Cash -= div; owner.Cash += div;
                Ledger(t, "dividendsOut", -div); Ledger(owner, "dividends", div);
            }
        }
    }

    /// <summary>Start a subsidiary airline: its name, home, kind, money and aircraft come from the owner. Its management runs it.</summary>
    public string FoundSubsidiary(GameState st, Airline owner, string name, string home, string kind, double cash, List<int> planeIds, string color)
    {
        if (Classic) return "Not in classic mode";
        name = (name ?? "").Trim();
        if (name.Length < 2) return "Give it a name";
        if (st.Airlines.Any(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && a.Status == "active")) return "An airline already has that name";
        if (!CI.ContainsKey(home ?? "")) return "Choose its home city";
        var ok = CanServe(owner, home, st.Turn); if (!ok.Ok) return ok.Why;
        if (cash < 0 || owner.Cash < cash) return "Not enough cash";
        if (cash < 1e6 * WageFactor(owner, YearFrac(st.Turn)) && (planeIds == null || planeIds.Count == 0)) return "Give it some money or aircraft to start with";
        foreach (var id in planeIds ?? new())
        {
            var p = owner.Fleet.FirstOrDefault(x => x.Id == id); if (p == null) return "An aircraft is no longer yours";
            if (owner.Routes.Any(r => r.Flights.Any(f => f.Plane == id))) return $"{p.Name} is flying your routes; take it off them first";
        }
        if (RivalsEnabled && Rivals != null) Rivals.FoundSubsidiary(st, owner, name, home, kind, cash, planeIds ?? new(), color);
        return null;
    }
}
