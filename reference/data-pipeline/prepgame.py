# Build the game's data files from the approved city and aircraft lists.
import csv, json, sys
sys.path.insert(0, "/home/claude/data")
from aircraft import A, COLS

OUT = "/home/claude/game/data/"
OPENS = {"Lilongwe": 1975, "Nouakchott": 1960, "Abuja": 1985, "Kigali": 1965, "Mahé": 1971, "Kilimanjaro": 1971,
         "Monastir/Djerba": 1968, "Punta Cana": 1984, "Shenzhen": 1991, "Sanya": 1994, "Jeju": 1968, "Astana": 1965,
         "Antalya": 1960, "Dalaman": 1981, "Bodrum": 1997, "Hurghada": 1980, "Sharm el-Sheikh": 1968, "Doha": 1960,
         "Abu Dhabi": 1968, "Al-Ain": 1994, "Cancún": 1974, "Los Cabos": 1977, "Gold Coast": 1950, "Queenstown": 1960,
         "Ushuaia": 1960, "Brasília": 1960, "Malé": 1966, "Islamabad": 1961, "Siem Reap": 1968, "Phuket": 1970,
         "Larnaca": 1975, "Paphos": 1983, "Santorini": 1972, "Mykonos": 1971, "Ibiza": 1958}
from beta5_cities import ADD as _ADD, COORD as _COORD
OPENS.update({n: op for n, c, codes, dr, note, op in _ADD if op > 1945})
CLOSES = {"Nicosia": 1974, "Goose Bay": 1990, "Wake Island": 1975, "Prestwick": 2030}
SKI = {"Aspen", "Vail", "Jackson Hole", "Innsbruck", "Rovaniemi (Lapland)", "Tromsø", "Queenstown", "Bariloche", "Salzburg"}

BOOM = json.load(open("/home/claude/boom.json"))
cities = []
for r in csv.DictReader(open("/home/claude/data/cities_v2.csv", encoding="utf-8")):
    name = r["City"]; draws = r["Draws"]; lat = float(r["Latitude"] or 0); lon = float(r["Longitude"] or 0)
    if name in _COORD: lat, lon, _rw = _COORD[name]; r["Longest runway today (ft)"] = r["Longest runway today (ft)"] or _rw
    tour = int(r["Tourism pts"] or 0)
    if tour == 0: season = "none"
    elif name in SKI: season = "winter"
    elif abs(lat) < 26: season = "tropical"
    else: season = "summer_n" if lat > 0 else "summer_s"
    strong = "S" in draws.split()
    cities.append(dict(
        id=r["Airport(s)"].split("/")[0], codes=r["Airport(s)"], name=name, country=r["Country (modern)"], region=r["Region"],
        lat=round(lat, 3), lon=round(lon, 3), d45=int(r["Demand 1945"]), d30=int(r["Demand 2030"]),
        tour=tour, biz=int(r["Business pts"] or 0), rel=int(r["Religious pts"] or 0), draws=draws,
        g45=int(r["GDP/person 1950 ($)"]), g30=int(r["GDP/person 2030 ($)"]),
        p50=int(r["Metro pop 1950"]), p30=int(r["Metro pop 2030"]),
        rwy=int(r["Longest runway today (ft)"] or 0), note=r["Notes"], season=season, seasonAmp=0.6 if strong else 0.3,
        opens=OPENS.get(name, 1945), closes=CLOSES.get(name, 2031), boom=BOOM.get(r["Airport(s)"].split("/")[0], 1945)))
ids = [c["id"] for c in cities]; assert len(ids) == len(set(ids))
json.dump(cities, open(OUT + "cities.json", "w"), ensure_ascii=False, separators=(",", ":"))

HOLD = {"P": 15, "TP": 12, "RT": 10, "RJ": 8, "NB": 18, "WB": 60}
ac = []
for t in A:
    d = dict(zip(COLS, t))
    ac.append(dict(id=d["Type"].split(" (")[0].replace(" / ", "/"), name=d["Type"], maker=d["Maker"], market=d["Market"], cat=d["Category"],
                   gen=d["Gen"], entry=d["Entry"], end=d["Production ends"], built=d["Built"], seats=d["Seats (typical)"],
                   seatsMax=d["Seats (max)"], range=d["Range (km)"], speed=d["Cruise (km/h)"], burn=d["Fuel burn (kg/h)"],
                   price=d["Price at entry ($)"], rwy=d["Takeoff runway (ft)"], cockpit=d["Cockpit crew"],
                   util=d["Max utilization (h/day)"], turn=d["Turnaround (min)"], note=d["Notes"],
                   holdKg=d["Seats (typical)"] * HOLD[d["Category"]]))
json.dump(ac, open(OUT + "aircraft.json", "w"), ensure_ascii=False, separators=(",", ":"))
print(len(cities), "cities;", len(ac), "aircraft")
