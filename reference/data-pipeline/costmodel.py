# Simple, realistic operating cost model (draft). All money in 2025 US dollars ("base dollars");
# the game converts to the dollars of the year with the CPI table for display.
import math

# ---- tables ----
CPI = {1945: 18.0, 1946: 19.5, 1947: 22.3, 1948: 24.1, 1949: 23.8, 1950: 24.1, 1951: 26.0, 1952: 26.5, 1953: 26.7, 1954: 26.9,
       1955: 26.8, 1956: 27.2, 1957: 28.1, 1958: 28.9, 1959: 29.1, 1960: 29.6, 1961: 29.9, 1962: 30.2, 1963: 30.6, 1964: 31.0,
       1965: 31.5, 1966: 32.4, 1967: 33.4, 1968: 34.8, 1969: 36.7, 1970: 38.8, 1971: 40.5, 1972: 41.8, 1973: 44.4, 1974: 49.3,
       1975: 53.8, 1976: 56.9, 1977: 60.6, 1978: 65.2, 1979: 72.6, 1980: 82.4, 1981: 90.9, 1982: 96.5, 1983: 99.6, 1984: 103.9,
       1985: 107.6, 1986: 109.6, 1987: 113.6, 1988: 118.3, 1989: 124.0, 1990: 130.7, 1991: 136.2, 1992: 140.3, 1993: 144.5,
       1994: 148.2, 1995: 152.4, 1996: 156.9, 1997: 160.5, 1998: 163.0, 1999: 166.6, 2000: 172.2, 2001: 177.1, 2002: 179.9,
       2003: 184.0, 2004: 188.9, 2005: 195.3, 2006: 201.6, 2007: 207.3, 2008: 215.3, 2009: 214.5, 2010: 218.1, 2011: 224.9,
       2012: 229.6, 2013: 233.0, 2014: 236.7, 2015: 237.0, 2016: 240.0, 2017: 245.1, 2018: 251.1, 2019: 255.7, 2020: 258.8,
       2021: 271.0, 2022: 292.7, 2023: 304.7, 2024: 313.7, 2025: 322.0}
for y in range(2026, 2031): CPI[y] = CPI[y - 1] * 1.025
# Aviation fuel, nominal US$ per US gallon, yearly average (approximate)
FUEL_NOMINAL = {1945: 0.12, 1950: 0.13, 1955: 0.13, 1960: 0.11, 1965: 0.11, 1970: 0.11, 1972: 0.12, 1973: 0.15, 1974: 0.30,
                1975: 0.33, 1978: 0.40, 1979: 0.60, 1980: 0.89, 1981: 1.04, 1982: 0.97, 1983: 0.88, 1984: 0.83, 1985: 0.79,
                1986: 0.53, 1988: 0.51, 1989: 0.59, 1990: 0.77, 1991: 0.65, 1992: 0.61, 1994: 0.54, 1996: 0.65, 1997: 0.62,
                1998: 0.46, 1999: 0.52, 2000: 0.80, 2001: 0.75, 2002: 0.71, 2003: 0.85, 2004: 1.15, 2005: 1.65, 2006: 1.96,
                2007: 2.17, 2008: 3.05, 2009: 1.70, 2010: 2.20, 2011: 3.00, 2012: 3.05, 2013: 2.90, 2014: 2.70, 2015: 1.65,
                2016: 1.35, 2017: 1.60, 2018: 2.10, 2019: 1.95, 2020: 1.20, 2021: 1.80, 2022: 3.30, 2023: 2.75, 2024: 2.40,
                2025: 2.15, 2026: 2.60}
US_GDP_PC = {1945: 15000, 1950: 15240, 1960: 18060, 1970: 23960, 1980: 29610, 1990: 36980, 2000: 45890, 2010: 49270, 2020: 55620, 2025: 60500, 2030: 64000}

def interp(table, y):
    ks = sorted(table)
    if y <= ks[0]: return table[ks[0]]
    if y >= ks[-1]: return table[ks[-1]] * (CPI[y] / CPI[ks[-1]] if table is FUEL_NOMINAL else 1)
    for a, b in zip(ks, ks[1:]):
        if a <= y <= b: return table[a] + (table[b] - table[a]) * (y - a) / (b - a)

def real(nominal, y): return nominal * CPI[2025] / CPI[y]
def fuel_price(y): return real(interp(FUEL_NOMINAL, y), y)                    # base $/gal
def wage_era(y): return (interp(US_GDP_PC, y) / US_GDP_PC[2025]) ** 0.4        # real wages rise with wealth
def wage_country(gdp_home, y): return min(max((gdp_home / interp(US_GDP_PC, y)) ** 0.6, 0.25), 1.1)
def fare_era(y):  # real fare level vs 2025
    T = {1945: 3.6, 1955: 3.2, 1965: 2.8, 1975: 2.2, 1985: 1.8, 1995: 1.4, 2005: 1.1, 2015: 1.0, 2030: 1.0}
    return interp(T, y)
def longhaul(y):  # regulated-era long-haul fares were far higher per km (IATA fare-fixing)
    return interp({1945: 2.0, 1965: 1.8, 1975: 1.6, 1985: 1.4, 1995: 1.2, 2005: 1.0, 2030: 1.0}, y)
def overhead_share(y): return interp({1945: 0.20, 1975: 0.20, 2000: 0.12, 2025: 0.08, 2030: 0.08}, y)
def distribution_share(y): return interp({1945: 0.11, 1995: 0.11, 2000: 0.09, 2005: 0.05, 2010: 0.03, 2030: 0.03}, y)
GEN_MAINT = {"P": 1.6, "T1": 1.4, "J1": 2.2, "J2": 1.2, "T2": 1.0, "J3": 1.0, "J4": 0.85}
LEVEL_FEE = {1: 0.5, 2: 0.75, 3: 1.0, 4: 1.25, 5: 1.5}

# ---- default fares (base dollars, one way) ----
def fare_economy(d_km, y): return fare_era(y) * (60 + 0.13 * longhaul(y) * d_km ** 0.9)
def fare_business(d_km, y): return fare_economy(d_km, y) * (1.8 + 0.25 * min(d_km / 1000, 8))
def fare_first(d_km, y): return fare_business(d_km, y) * 1.6

# ---- flight time ----
def block_hours(d_km, speed): return d_km / speed + 0.5 + 0.0  # +30 min taxi, climb, approach

# ---- one flight (one leg) ----
def flight_cost(ac, d_km, y, pax, revenue, gdp_home=60500, level_from=3, level_to=3, age=5, maint_budget=1.0):
    bh = block_hours(d_km, ac["speed"])
    w = wage_era(y) * wage_country(gdp_home, y)
    c = {}
    c["fuel"] = bh * ac["burn"] / 3.03 * fuel_price(y)
    c["crew"] = bh * (ac["cockpit"] * 180 + math.ceil(ac["seats_max"] / 50) * 55) * w
    rate = 28 * ac["seats_max"] ** 0.7 * GEN_MAINT[ac["gen"]] * (1 + 0.02 * min(age, 30)) / maint_budget ** 0.5
    c["maintenance"] = (bh + 0.5) * rate
    c["airport & handling"] = (4 * ac["seats_max"] * LEVEL_FEE[level_to] + 1.5 * ac["seats_max"]
                               + pax * (5 + (5 if y >= 2002 else 0)) * LEVEL_FEE[level_from])
    c["navigation"] = 0.6 * d_km * (ac["seats_max"] / 150) ** 0.5
    c["passenger service"] = pax * (2 + 3 * bh * 0.5)
    c["sales & distribution"] = revenue * distribution_share(y)
    c["insurance (liability)"] = pax * 1.0
    return bh, c

# ---- per aircraft, per two-week turn ----
def aircraft_turn_cost(value_base, y, leased, widebody=False):
    hull = value_base * 0.01 * interp({1945: 3, 1970: 1.5, 2000: 1.0, 2030: 0.6}, y) / 26
    lease = value_base * (0.0065 if widebody else 0.008) * 12 / 26 if leased else 0.0
    return {"hull insurance": hull, "lease": lease}

# ---- per turn, airline-wide ----
def overhead_turn(revenue_turn, hubs, focus, cities_served, y, gdp_home=60500):
    w = wage_era(y) * wage_country(gdp_home, y)
    return {"head office": 40000 * w, "hubs": 50000 * hubs * w, "focus cities": 15000 * focus * w,
            "stations": 6000 * cities_served * w, "general admin": 0.05 * revenue_turn}

if __name__ == "__main__":
    def show(title, ac, d, y, lf=0.70, gdp_home=60500, value=0, j=0):
        pax = round(ac["seats"] * lf); pj = round(j * lf)
        rev = (pax - pj) * fare_economy(d, y) + pj * fare_business(d, y)
        bh, c = flight_cost(ac, d, y, pax, rev, gdp_home)
        flights_per_turn = ac["util"] * 14 / (bh + ac["turn"] / 60)
        own = aircraft_turn_cost(value, y, leased=True, widebody=ac["seats"] > 230)
        own_flight = sum(own.values()) / flights_per_turn
        ovh = overhead_share(y) * rev  # overhead (head office, stations, admin, reservations)
        total = sum(c.values()) + own_flight + ovh
        ask = ac["seats"] * d
        k = CPI[y] / CPI[2025]
        print(f"\n{title}: {d} km, {y}, {pax}/{ac['seats']} pax, block {bh:.1f} h (amounts in {y} dollars)")
        for n, v in list(c.items()) + [("lease + hull insurance", own_flight), ("overhead (approx.)", ovh)]:
            print(f"  {n:24} ${v*k:>10,.0f}  {v/total*100:4.0f}%")
        print(f"  {'TOTAL COST':24} ${total*k:>10,.0f}   cost/seat-km {total/ask*100*k:.2f} cents")
        print(f"  {'REVENUE (economy fares)':24} ${rev*k:>10,.0f}   fare ${fare_economy(d, y)*k:,.0f}   margin {100*(rev-total)/rev:.0f}%")
        return bh, flights_per_turn
    a320neo = dict(seats=170, seats_max=194, speed=830, burn=2100, cockpit=2, gen="J4", util=11, turn=40)
    dc3 = dict(seats=21, seats_max=32, speed=265, burn=290, cockpit=2, gen="P", util=7, turn=30)
    b789 = dict(seats=290, seats_max=420, speed=900, burn=5400, cockpit=2, gen="J4", util=15, turn=100)
    b707 = dict(seats=140, seats_max=189, speed=900, burn=7000, cockpit=3, gen="J1", util=10, turn=60)
    show("A320neo ATL-MCO", a320neo, 650, 2025, value=60e6, lf=0.82)
    show("DC-3 Chicago-New York", dc3, 1150, 1948, value=real(25000, 1946))
    show("707-320 New York-London", b707, 5570, 1965, lf=0.62, value=real(6e6, 1959))
    show("787-9 New York-Sao Paulo (30 business seats)", b789, 7700, 2025, lf=0.82, value=150e6 * 322 / 237, j=30)
