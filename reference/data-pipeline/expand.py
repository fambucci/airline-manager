# Pick ~226 more cities to bring the list to 600, then write extra.py for build.py.
# 1) capitals of countries not yet in the list, 2) hand-picked tourism/religious/strategic airports,
# 3) the largest remaining metros by population x wealth, with a cap per country, skipping any metro
#    whose nearest airport is within 80 km of an airport already in the list (same catchment).
import math, sys, unicodedata, re, json
import pandas as pd
sys.path.insert(0, "/home/claude/cities"); sys.path.insert(0, "/home/claude/data")
from cities import R
TARGET = 600

def norm(s):
    s = unicodedata.normalize("NFKD", str(s)).encode("ascii", "ignore").decode().lower()
    return re.sub(r"[^a-z0-9 ]", " ", s).strip()
def km(a, b, c, d):
    p = math.pi / 180
    h = math.sin((c - a) * p / 2) ** 2 + math.cos(a * p) * math.cos(c * p) * math.sin((d - b) * p / 2) ** 2
    return 12742 * math.asin(math.sqrt(h))

ap = pd.read_csv("airports.csv", usecols=["type", "name", "latitude_deg", "longitude_deg", "iso_country", "municipality", "scheduled_service", "iata_code"])
ALLAP = ap[ap.iata_code.notna()].drop_duplicates("iata_code").set_index("iata_code")
ap = ap[ap.iata_code.notna() & (ap.scheduled_service == "yes") & ap.type.isin(["large_airport", "medium_airport"])].copy()
ap["rank"] = ap.type.map({"large_airport": 0, "medium_airport": 1})
APX = ap.set_index("iata_code")
cn = pd.read_csv("countries.csv", usecols=["code", "name", "continent"], keep_default_na=False).set_index("code")

# existing airports and their country names
existing = []
iso2name = {}
for region, country, city, codes, *_ in R:
    cs = [c for c in codes.split("/") if c in ALLAP.index]
    if cs:
        r = ALLAP.loc[cs[-1]]
        existing.append((r.latitude_deg, r.longitude_deg))
        if country not in ("United Kingdom", "France", "Netherlands", "United States") or r.iso_country in ("GB", "FR", "NL", "US"):
            iso2name.setdefault(r.iso_country, (country, region))
used_codes = {c for r in R for c in r[3].split("/")}
FIXNAME = {"CZ": "Czech Republic", "CD": "DR Congo", "CI": "Côte d'Ivoire", "MK": "North Macedonia", "XK": "Kosovo",
           "PS": "Palestine", "LA": "Laos", "MD": "Moldova", "SY": "Syria", "TZ": "Tanzania", "VE": "Venezuela", "BO": "Bolivia",
           "KR": "South Korea", "KP": "North Korea", "RU": "Russia", "IR": "Iran", "VN": "Vietnam", "TW": "Taiwan", "CG": "Republic of the Congo",
           "SZ": "Eswatini", "CV": "Cape Verde", "FM": "Micronesia", "TL": "Timor-Leste", "BN": "Brunei", "GM": "Gambia", "BS": "Bahamas"}
MIDEAST = {"SA", "AE", "QA", "BH", "KW", "OM", "IL", "JO", "LB", "SY", "IQ", "IR", "EG", "YE", "PS"}
SASIA = {"IN", "PK", "BD", "LK", "NP", "MV", "AF", "BT"}
EASIA = {"JP", "KR", "KP", "CN", "HK", "MO", "TW", "MN"}
SEASIA = {"SG", "TH", "MY", "ID", "PH", "VN", "KH", "LA", "MM", "BN", "TL"}
CENTRAL = {"KZ", "UZ", "KG", "TJ", "TM", "GE", "AM", "AZ", "TR", "RU", "UA", "BY", "MD"}
EAST_EU = {"PL", "CZ", "SK", "HU", "RO", "BG", "RS", "HR", "SI", "BA", "ME", "MK", "AL", "XK", "LV", "LT", "EE"}
def country_region(iso):
    if iso in iso2name: return iso2name[iso]
    name = FIXNAME.get(iso, cn.loc[iso, "name"] if iso in cn.index else iso)
    cont = cn.loc[iso, "continent"] if iso in cn.index else ""
    if iso == "CC": reg = "Oceania & Pacific"
    elif iso in MIDEAST: reg = "Middle East"
    elif iso in SASIA: reg = "South Asia"
    elif iso in EASIA: reg = "East Asia"
    elif iso in SEASIA: reg = "Southeast Asia"
    elif iso in CENTRAL or iso in EAST_EU: reg = "Eastern Europe & Central Asia"
    elif cont == "EU": reg = "Western Europe"
    elif cont == "AF": reg = "Africa"
    elif cont == "SA": reg = "South America"
    elif cont == "OC": reg = "Oceania & Pacific"
    elif cont == "NA": reg = "North America" if iso in ("US", "CA", "MX") else "Central America & Caribbean"
    else: reg = "Other"
    return name, reg

taken = list(existing)
def free(lat, lon, dist=80):
    return all(km(lat, lon, a, b) > dist for a, b in taken)
def nearest_airport(lat, lon, maxkm=60):
    best = None
    for code, r in APX.iterrows():
        if abs(r.latitude_deg - lat) > 1 or abs(r.longitude_deg - lon) > 1.5: continue
        d = km(lat, lon, r.latitude_deg, r.longitude_deg)
        if d <= maxkm and (best is None or (r["rank"], d) < (best[1], best[2])): best = (code, r["rank"], d)
    return best[0] if best else None

EXTRA, WUPCODE, MANUALPOP = [], {}, {}
def add(code, city, draws, note="", wupcode=None, pop=None, old45=1, old30=1):
    r = APX.loc[code]
    if isinstance(r, pd.DataFrame): r = r.iloc[0]
    country, region = country_region(r.iso_country)
    EXTRA.append([region, country, city, code, old45, old30, draws, note])
    taken.append((r.latitude_deg, r.longitude_deg)); used_codes.add(code)
    if wupcode: WUPCODE[city] = int(wupcode)
    if pop: MANUALPOP[city] = int(pop)

# 2) hand-picked tourism / religious / strategic places (2030 catchment population)
HAND = [
 ("ANU", "Antigua", "T", "", 100000), ("UVF", "St. Lucia", "T", "", 185000), ("GCM", "Grand Cayman", "T B", "Offshore finance", 80000),
 ("PLS", "Turks and Caicos", "T", "", 50000), ("SJD", "Los Cabos", "T", "Resort growth from the 1970s", 450000),
 ("CZM", "Cozumel", "T", "Cruise and dive island", 100000), ("LIR", "Liberia (Guanacaste)", "T", "", 400000),
 ("OGG", "Maui", "T", "", 170000), ("KOA", "Kona (Big Island)", "T", "", 210000), ("PSP", "Palm Springs", "T S", "", 480000),
 ("ASE", "Aspen", "T S", "Ski resort", 40000), ("EGE", "Vail", "T S", "Ski resort", 60000), ("JAC", "Jackson Hole", "T S", "Ski resort, national parks", 40000),
 ("ACE", "Lanzarote", "T", "", 160000), ("FUE", "Fuerteventura", "T", "", 125000), ("MAH", "Menorca", "T S", "", 100000),
 ("OLB", "Olbia (Sardinia)", "T S", "", 300000), ("CAG", "Cagliari (Sardinia)", "T", "", 420000), ("PSA", "Pisa", "T", "Gateway to Tuscany", 900000),
 ("ZTH", "Zakynthos", "T S", "", 41000), ("KGS", "Kos", "T S", "", 34000), ("CHQ", "Chania (Crete)", "T S", "", 160000),
 ("PDL", "Ponta Delgada (Azores)", "T", "", 140000), ("AGA", "Agadir", "T", "", 1000000), ("INN", "Innsbruck", "T S", "Ski gateway", 300000),
 ("SZG", "Salzburg", "T", "", 350000), ("TOS", "Tromsø", "T S", "Northern lights", 80000), ("RVN", "Rovaniemi (Lapland)", "T S", "", 65000),
 ("LGK", "Langkawi", "T", "", 100000), ("KBV", "Krabi", "T", "", 480000), ("USM", "Koh Samui", "T", "", 70000),
 ("MPH", "Boracay", "T", "", 60000), ("PPS", "Puerto Princesa (Palawan)", "T", "", 300000), ("LOP", "Lombok", "T", "", 3900000),
 ("VFA", "Victoria Falls", "T", "", 40000), ("MBA", "Mombasa", "T", "", 1600000), ("AQJ", "Aqaba (Petra)", "T", "", 200000),
 ("ASW", "Aswan", "T", "", 380000), ("LDE", "Lourdes", "R T", "Catholic pilgrimage", 50000), ("VNS", "Varanasi", "R T", "Hindu pilgrimage", 1900000),
 ("NJF", "Najaf (Karbala)", "R", "Shia pilgrimage (Najaf and Karbala)", 1600000), ("LXA", "Lhasa", "T R", "", 600000),
 ("TIF", "Taif", "R", "Overflow airport for Mecca", 750000), ("PIK", "Prestwick", "H", "Transatlantic gateway 1940s-60s", 0),
 ("YYR", "Goose Bay", "H", "Transatlantic refuelling stop", 0), ("CCK", "Cocos Islands", "H", "Indian Ocean refuelling stop (Australia-South Africa)", 0),
 ("SPC", "La Palma", "T", "", 85000), ("DJE", "Djerba", "T S", "", 170000), ("SSG", "Malabo", "C", "", 300000),
 ("BOJ", "Burgas", "T S", "Black Sea coast", 400000), ("TIV", "Tivat (Montenegro coast)", "T S", "", 120000), ("ETM", "Eilat", "T", "", 55000),
 ("ZQN", "Queenstown", "T", "", 0),
]
for code, city, draws, note, pop in HAND:
    if code in used_codes or code not in APX.index: continue
    add(code, city, draws, note, pop=max(pop, 1000), old45=0 if note.startswith("Resort growth") else 1, old30=0 if code in ("YYR",) else 1)

# 1) capitals not yet in the list
caps = pd.read_excel("WUP2018-F13-Capital_Cities.xls", header=16)
caps = caps[caps["Capital Type"].astype(str).str.contains("Capital")]
have_names = {norm(r[2]) for r in R} | {norm(e[2]) for e in EXTRA}
DROPCAP = {"Pago Pago", "Andorra la Vella", "Rarotonga", "Tarawa", "Vaduz", "Majuro", "Mamoudzou", "Palikir", "Nauru", "Alofi", "Koror",
           "Jamestown", "Saint-Pierre", "San Marino", "Funafuti", "Matu-Utu", "El Aaiún", "Bloemfontein", "Sucre", "Cockburn Town", "Dodoma",
           "Bern", "Tórshavn", "Godthåb", "Douglas", "Nuku'alofa", "Moroni", "Thimphu"}
for _, c in caps.iterrows():
    nm = re.sub(r".*\((.*)\).*", r"\1", str(c["Capital City"])).strip()
    if nm in DROPCAP or float(c["Population (thousands)"]) < 20: continue
    if norm(nm) in have_names: continue
    if not free(c.Latitude, c.Longitude, 60): continue
    code = nearest_airport(c.Latitude, c.Longitude, 60)
    if not code or code in used_codes: continue
    add(code, nm, "C", "", wupcode=c["City code"], pop=float(c["Population (thousands)"]) * 1000)
print("after capitals+hand:", len(R) + len(EXTRA))

# 3) largest remaining metros by population x wealth
w = pd.read_excel("WUP2018-F12-Cities_Over_300K.xls", header=16)
g = pd.read_csv("gdp.csv"); last = g[g.year == 2022].set_index("entity").gdp_per_capita
def wealth(country):
    for k in (country, country.split(",")[0], {"United States of America": "United States", "China, Taiwan Province of China": "Taiwan",
              "Republic of Korea": "South Korea", "Russian Federation": "Russia", "Viet Nam": "Vietnam", "Iran (Islamic Republic of)": "Iran",
              "Türkiye": "Turkey", "Turkey": "Turkey", "Venezuela (Bolivarian Republic of)": "Venezuela", "Bolivia (Plurinational State of)": "Bolivia",
              "United Republic of Tanzania": "Tanzania", "Democratic Republic of the Congo": "Democratic Republic of Congo",
              "Syrian Arab Republic": "Syria", "Czechia": "Czechia", "China, Hong Kong SAR": "Hong Kong"}.get(country, "")):
        if k in last.index: return float(last[k])
    return 5000.0
w["score"] = w[2030] * w["Country or area"].map(wealth)
w = w.sort_values("score", ascending=False)
CAP = {"China": 30, "India": 22, "United States of America": 30, "Brazil": 10, "Japan": 6, "Mexico": 6, "Russian Federation": 8,
       "Indonesia": 6, "Nigeria": 5, "Pakistan": 4, "Iran (Islamic Republic of)": 4, "Turkey": 5, "Türkiye": 5, "Germany": 4}
count = {}
for _, c in w.iterrows():
    if len(R) + len(EXTRA) >= TARGET: break
    ctry = c["Country or area"]
    if count.get(ctry, 0) >= CAP.get(ctry, 4): continue
    if not free(c.Latitude, c.Longitude, 80): continue
    code = nearest_airport(c.Latitude, c.Longitude, 50)
    if not code or code in used_codes: continue
    nm = re.sub(r"\s*\(.*\)", "", str(c["Urban Agglomeration"])).split(",")[0].strip()
    if "-" in nm and len(nm.split("-")[0]) > 3: nm = nm.split("-")[0]
    m = re.search(r"\((.*)\)", str(c["Urban Agglomeration"]))
    if m and len(m.group(1)) < 25: nm = m.group(1)
    if nm in ("La Laguna", "Bern") or norm(nm) in have_names: continue
    add(code, nm, "", "", wupcode=c["City Code"])
    count[ctry] = count.get(ctry, 0) + 1
print("total:", len(R) + len(EXTRA))
REN = {"Poona": "Pune", "Daejon": "Daejeon", "South Hampshire": "Southampton", "Grande Vitória": "Vitória", "León de los Aldamas": "León",
       "Shimkent": "Shymkent", "Esfahan": "Isfahan", "Sana'a'": "Sana'a", "Cape Coral": "Fort Myers", "Virginia Beach": "Norfolk",
       "Riverside": "Riverside/Ontario", "Godthåb": "Nuuk", "St.George's": "St. George's (Grenada)", "Kingstown": "Kingstown (St. Vincent)",
       "Basseterre": "Basseterre (St. Kitts)", "Roseau": "Roseau (Dominica)", "Road Town": "Road Town (BVI)", "Kralendijk": "Kralendijk (Bonaire)",
       "St. Helier": "St. Helier (Jersey)", "Belmopan": "Belize City", "Nay Pyi Taw": "Naypyidaw", "Chişinău": "Chisinau", "Al": "Al-Khobar", "Taizhong": "Taichung"}
allnames = {r[2] for r in R}
for e in EXTRA:
    old = e[2]; new = REN.get(old, old)
    if new in allnames: new = f"{new} ({e[1]})"
    allnames.add(new)
    if new != old:
        e[2] = new
        if old in WUPCODE: WUPCODE[new] = WUPCODE.pop(old)
        if old in MANUALPOP: MANUALPOP[new] = MANUALPOP.pop(old)
with open("extra.py", "w", encoding="utf-8") as f:
    f.write("EXTRA = " + json.dumps(EXTRA, ensure_ascii=False, indent=0) + "\n")
    f.write("WUPCODE = " + json.dumps(WUPCODE) + "\n")
    f.write("MANUALPOP = " + json.dumps(MANUALPOP, ensure_ascii=False) + "\n")
from collections import Counter
print(Counter(e[1] for e in EXTRA).most_common(15))
print([e[2] for e in EXTRA][:400])
