# Rebuild the city list with real population and wealth data.
# Sources: UN World Urbanization Prospects 2018 (agglomeration population 1950-2035),
# Maddison Project Database via Our World in Data (GDP per person, 2011 intl $),
# GeoNames cities15000 (small cities), OurAirports (coordinates, longest runway).
import csv, math, re, sys, unicodedata
import pandas as pd
sys.path.insert(0, "/home/claude/cities")
from cities import R  # region, country, city, codes, old45, old30, draws, note
sys.path.insert(0, "/home/claude/data")
from extra import EXTRA, WUPCODE, MANUALPOP
R = R + [tuple(e) for e in EXTRA]
from beta5_cities import REMOVE, ADD, POP
MANUALPOP.update({k: v / 1.15 for k, v in POP.items()})
_reg = {}
for e in R: _reg.setdefault(e[1], e[0])
_reg.update({"Kyrgyzstan": "Eastern Europe & Central Asia"})
R = [e for e in R if e[3].split("/")[0] not in REMOVE]
R = R + [(_reg[c], c, n, codes, 1 if op <= 1945 else 0, 1, dr, note) for n, c, codes, dr, note, op in ADD]

def norm(s):
    s = unicodedata.normalize("NFKD", str(s)).encode("ascii", "ignore").decode().lower()
    return re.sub(r"[^a-z0-9 ]", " ", s).strip()

# ---------- GDP per person ----------
g = pd.read_csv("gdp.csv")
G = {e: s.set_index("year").gdp_per_capita for e, s in g.groupby("entity")}
OWID_NAME = {"Czech Republic": "Czechia", "DR Congo": "Democratic Republic of Congo", "Côte d'Ivoire": "Cote d'Ivoire",
             "Cape Verde": "Cape Verde", "Sudan": "Sudan (former)", "Sint Maarten (Netherlands)": "Trinidad and Tobago"}
# territories / places with no Maddison series: (proxy entity, factor)
PROXY = {"Bahamas": ("Barbados", 1.5), "Bermuda": ("United States", 1.0), "Aruba": ("Trinidad and Tobago", 1.2),
         "Curaçao": ("Trinidad and Tobago", 1.2), "Philipsburg": ("Trinidad and Tobago", 1.2), "Guam": ("Puerto Rico", 1.0),
         "Maldives": ("Sri Lanka", 1.5), "Brunei": ("Malaysia", 2.0), "Fiji": ("Mauritius", 0.6),
         "Papua New Guinea": ("Indonesia", 0.6), "Guyana": ("Jamaica", 1.0), "Suriname": ("Jamaica", 1.0),
         "FR_OVERSEAS": ("France", 0.6), "Macau": ("Hong Kong", 1.0), "Wake Island": ("United States", 1.0),
         "San Juan (Puerto Rico)": ("Puerto Rico", 1.0), "Hong Kong": ("Hong Kong", 1.0)}
SPLIT_PARENT = {"Armenia": "USSR", "Azerbaijan": "USSR", "Belarus": "USSR", "Estonia": "USSR", "Georgia": "USSR",
                "Kazakhstan": "USSR", "Latvia": "USSR", "Lithuania": "USSR", "Ukraine": "USSR", "Uzbekistan": "USSR",
                "Bosnia and Herzegovina": "Yugoslavia", "Croatia": "Yugoslavia", "Serbia": "Yugoslavia", "Slovenia": "Yugoslavia",
                "Czechia": "Czechoslovakia", "Slovakia": "Czechoslovakia"}
OVERRIDE_1950 = {"United Arab Emirates": 1500, "Qatar": 1500, "Kuwait": 3000}  # oil wealth had barely started in 1945
CAP = 80000  # cap GDP per person so oil micro-states don't dominate

REGION_PROXY = {"Central America & Caribbean": ("Barbados", 1.2), "Oceania & Pacific": ("Mauritius", 0.5), "Africa": ("Ghana", 0.8),
                "Western Europe": ("United Kingdom", 1.1), "Eastern Europe & Central Asia": ("Uzbekistan", 1.0), "South America": ("Colombia", 1.0),
                "Southeast Asia": ("Philippines", 1.0), "Middle East": ("Jordan", 1.0), "South Asia": ("India", 1.0), "East Asia": ("China", 1.0),
                "North America": ("United States", 1.0)}
region_of = {}
def series(entity):
    return G[entity]

def gdp_1950(entity):
    if entity in OVERRIDE_1950: return OVERRIDE_1950[entity]
    s = series(entity)
    if 1950 in s.index: return float(s[1950])
    if entity not in SPLIT_PARENT:
        yr = min(s.index, key=lambda y: abs(y - 1950)); return float(s[yr])
    parent = SPLIT_PARENT[entity]
    p = series(parent)
    common = sorted(set(s.index) & set(p.index))
    first = 1990 if 1990 in common else common[0]
    return float(p[1950]) * float(s[first]) / float(p[first])

def gdp_2030(entity):
    s = series(entity)
    v22 = float(s[2022]); v12 = float(s[2012]) if 2012 in s.index else v22
    cagr = min(max((v22 / v12) ** 0.1 - 1, -0.02), 0.05)
    return v22 * (1 + cagr) ** 8

def gdp(country, city, year):
    key = None
    if city in PROXY: key = PROXY[city]
    elif country in PROXY: key = PROXY[country]
    elif country == "France" and any(t in city for t in ("Guadeloupe", "Martinique", "Réunion", "Tahiti", "New Caledonia")): key = PROXY["FR_OVERSEAS"]
    elif country == "United Kingdom" and city == "Bermuda": key = PROXY["Bermuda"]
    elif country == "Netherlands" and city in ("Aruba", "Curaçao"): key = PROXY[city]
    if key: ent, f = key
    else: ent, f = OWID_NAME.get(country, country), 1.0
    if ent not in G and ent not in SPLIT_PARENT:
        ent, f = REGION_PROXY.get(region_of.get(country, ""), ("Ghana", 1.0))
    v = gdp_1950(ent) if year == 1945 else gdp_2030(ent)
    return min(v * f, CAP), ent

# ---------- City population ----------
w = pd.read_excel("WUP2018-F12-Cities_Over_300K.xls", header=16)
w["n"] = w["Urban Agglomeration"].map(norm)
w["cn"] = w["Country or area"].map(norm)
# WUP agglomeration names that differ from ours: our city -> (WUP name substring, WUP country substring)
ALIAS = {
 "New York": ("new york", "united states"), "Los Angeles": ("los angeles", "united states"), "San Francisco": ("san francisco", "united states"),
 "Washington DC": ("washington", "united states"), "Dallas": ("dallas", "united states"), "Houston": ("houston", "united states"),
 "Detroit": ("detroit", "united states"), "Seattle": ("seattle", "united states"), "Minneapolis": ("minneapolis", "united states"),
 "St. Louis": ("st  louis", "united states"), "Baltimore": ("baltimore", "united states"), "Kansas City": ("kansas city", "united states"),
 "Cincinnati": ("cincinnati", "united states"), "Portland": ("portland", "united states"), "Salt Lake City": ("salt lake", "united states"),
 "Phoenix": ("phoenix", "united states"), "Tampa": ("tampa", "united states"), "Honolulu": ("honolulu", "united states"),
 "San Juan (Puerto Rico)": ("san juan", "puerto rico"), "Miami": ("miami", "united states"), "Philadelphia": ("philadelphia", "united states"),
 "Montreal": ("montr", "canada"), "Quebec City": ("quebec", "canada"), "Mexico City": ("ciudad de mexico", "mexico"),
 "Guadalajara": ("guadalajara", "mexico"), "Monterrey": ("monterrey", "mexico"), "Tijuana": ("tijuana", "mexico"),
 "Cancún": ("cancun", "mexico"), "Puerto Vallarta": ("puerto vallarta", "mexico"), "Acapulco": ("acapulco", "mexico"),
 "Havana": ("havana", "cuba"), "Port-au-Prince": ("port au prince", "haiti"), "Panama City": ("panam", "panama"),
 "São Paulo": ("sao paulo", "brazil"), "Rio de Janeiro": ("rio de janeiro", "brazil"), "Brasília": ("brasilia", "brazil"),
 "Belém": ("belem", "brazil"), "Bogotá": ("bogot", "colombia"), "Medellín": ("medell", "colombia"),
 "Asunción": ("asunci", "paraguay"), "Lima": ("lima", "peru"), "Córdoba": ("cordoba", "argentina"),
 "Kyiv": ("kyiv", "ukraine"), "Odesa": ("odesa", "ukraine"), "St. Petersburg": ("st  petersburg", "russia"),
 "Novosibirsk": ("novosibirsk", "russia"), "Yekaterinburg": ("yekaterinburg", "russia"),
 "Jeddah": ("jiddah", "saudi"), "Medina": ("al madinah", "saudi"), "Riyadh": ("riyadh", "saudi"), "Dammam/Dhahran": ("dammam", "saudi"),
 "Dubai": ("dubai", "united arab"), "Abu Dhabi": ("abu dhabi", "united arab"), "Sharjah": ("sharjah", "united arab"),
 "Doha": ("doha", "qatar"), "Manama": ("manama", "bahrain"), "Kuwait City": ("kuwait", "kuwait"), "Muscat": ("muscat", "oman"),
 "Tel Aviv": ("tel aviv", "israel"), "Amman": ("amman", "jordan"), "Beirut": ("beirut", "lebanon"), "Damascus": ("damascus", "syria"),
 "Baghdad": ("baghdad", "iraq"), "Basra": ("basra", "iraq"), "Tehran": ("tehran", "iran"), "Mashhad": ("mashhad", "iran"),
 "Cairo": ("cairo", "egypt"), "Alexandria": ("alexandria", "egypt"), "Aden": ("aden", "yemen"),
 "Casablanca": ("casablanca", "morocco"), "Marrakech": ("marrakech", "morocco"), "Tangier": ("tanger", "morocco"),
 "Algiers": ("algiers", "algeria"), "Tripoli": ("tripoli", "libya"), "Dakar": ("dakar", "senegal"),
 "Lagos": ("lagos", "nigeria"), "Abuja": ("abuja", "nigeria"), "Kano": ("kano", "nigeria"), "Accra": ("accra", "ghana"),
 "Abidjan": ("abidjan", "cote"), "Douala": ("douala", "cameroon"), "Kinshasa": ("kinshasa", "congo"), "Luanda": ("luanda", "angola"),
 "Nairobi": ("nairobi", "kenya"), "Dar es Salaam": ("dar es salaam", "tanzania"), "Entebbe/Kampala": ("kampala", "uganda"),
 "Kigali": ("kigali", "rwanda"), "Addis Ababa": ("addis ababa", "ethiopia"), "Khartoum": ("khartoum", "sudan"),
 "Johannesburg": ("johannesburg", "south africa"), "Cape Town": ("cape town", "south africa"), "Durban": ("durban", "south africa"),
 "Harare": ("harare", "zimbabwe"), "Lusaka": ("lusaka", "zambia"), "Maputo": ("maputo", "mozambique"),
 "Antananarivo": ("antananarivo", "madagascar"), "Mumbai": ("mumbai", "india"), "Delhi": ("delhi", "india"),
 "Kolkata": ("kolkata", "india"), "Chennai": ("chennai", "india"), "Bengaluru": ("bengaluru", "india"),
 "Hyderabad": ("hyderabad", "india"), "Ahmedabad": ("ahmadabad", "india"), "Kochi": ("kochi", "india"),
 "Thiruvananthapuram": ("thiruvananthapuram", "india"), "Amritsar": ("amritsar", "india"),
 "Karachi": ("karachi", "pakistan"), "Lahore": ("lahore", "pakistan"), "Islamabad": ("islamabad", "pakistan"),
 "Dhaka": ("dhaka", "bangladesh"), "Colombo": ("colombo", "sri lanka"), "Kathmandu": ("kathmandu", "nepal"), "Kabul": ("kabul", "afghanistan"),
 "Tokyo": ("tokyo", "japan"), "Osaka": ("osaka", "japan"), "Nagoya": ("nagoya", "japan"), "Fukuoka": ("fukuoka", "japan"),
 "Sapporo": ("sapporo", "japan"), "Okinawa": ("naha", "japan"), "Seoul": ("seoul", "korea"), "Busan": ("busan", "korea"),
 "Pyongyang": ("p yongyang", "korea"), "Beijing": ("beijing", "china"), "Shanghai": ("shanghai", "china"),
 "Guangzhou": ("guangzhou", "china"), "Shenzhen": ("shenzhen", "china"), "Chengdu": ("chengdu", "china"),
 "Chongqing": ("chongqing", "china"), "Hangzhou": ("hangzhou", "china"), "Xi'an": ("xi an", "china"), "Wuhan": ("wuhan", "china"),
 "Kunming": ("kunming", "china"), "Xiamen": ("xiamen", "china"), "Sanya": ("sanya", "china"), "Harbin": ("harbin", "china"),
 "Urumqi": ("rumqi", "china"), "Hong Kong": ("hong kong", "china"), "Macau": ("macao", "china"),
 "Taipei": ("taipei", "china"), "Kaohsiung": ("kaohsiung", "china"), "Ulaanbaatar": ("ulaanbaatar", "mongolia"),
 "Singapore": ("singapore", "singapore"), "Bangkok": ("bangkok", "thailand"), "Chiang Mai": ("chiang mai", "thailand"),
 "Kuala Lumpur": ("kuala lumpur", "malaysia"), "Penang": ("george town", "malaysia"), "Kota Kinabalu": ("kota kinabalu", "malaysia"),
 "Jakarta": ("jakarta", "indonesia"), "Bali (Denpasar)": ("denpasar", "indonesia"), "Surabaya": ("surabaya", "indonesia"),
 "Medan": ("medan", "indonesia"), "Manila": ("manila", "philippines"), "Cebu": ("cebu", "philippines"),
 "Ho Chi Minh City": ("ho chi minh", "viet"), "Hanoi": ("ha noi", "viet"), "Da Nang": ("da nang", "viet"),
 "Phnom Penh": ("phnom penh", "cambodia"), "Vientiane": ("vientiane", "lao"), "Yangon": ("yangon", "myanmar"),
 "Sydney": ("sydney", "australia"), "Melbourne": ("melbourne", "australia"), "Brisbane": ("brisbane", "australia"),
 "Perth": ("perth", "australia"), "Adelaide": ("adelaide", "australia"), "Gold Coast": ("gold coast", "australia"),
 "Auckland": ("auckland", "zealand"), "Wellington": ("wellington", "zealand"), "Christchurch": ("christchurch", "zealand"),
 "Port Moresby": ("port moresby", "papua"), "London": ("london", "united kingdom"), "Paris": ("paris", "france"),
 "Rome": ("rome", "italy"), "Milan": ("milano", "italy"), "Naples": ("napoli", "italy"), "Turin": ("torino", "italy"),
 "Florence": ("firenze", "italy"), "Venice": ("venezia", "italy"), "Bologna": ("bologna", "italy"), "Palermo": ("palermo", "italy"),
 "Catania": ("catania", "italy"), "Munich": ("munchen", "germany"), "Cologne": ("koln", "germany"), "Frankfurt": ("frankfurt", "germany"),
 "Düsseldorf": ("dusseldorf", "germany"), "Vienna": ("wien", "austria"), "Prague": ("praha", "czech"), "Warsaw": ("warszawa", "poland"),
 "Kraków": ("krakow", "poland"), "Bucharest": ("bucure", "romania"), "Belgrade": ("beograd", "serbia"), "Copenhagen": ("kobenhavn", "denmark"),
 "Lisbon": ("lisboa", "portugal"), "Porto": ("porto", "portugal"), "Athens": ("athinai", "greece"), "Thessaloniki": ("thessal", "greece"),
 "Brussels": ("brussel", "belgium"), "Zürich": ("zurich", "switzerland"), "Geneva": ("geneve", "switzerland"),
 "Seville": ("sevilla", "spain"), "Málaga": ("malaga", "spain"), "Palma de Mallorca": ("palma", "spain"), "Gran Canaria": ("las palmas", "spain"),
 "Tenerife": ("santa cruz de tenerife", "spain"), "Valencia": ("valencia", "spain"), "Alicante": ("alicante", "spain"), "Bilbao": ("bilbao", "spain"),
 "Moscow": ("moskva", "russia"), "Sochi": ("sochi", "russia"), "Vladivostok": ("vladivostok", "russia"), "Kaliningrad": ("kaliningrad", "russia"),
 "Istanbul": ("istanbul", "turkey"), "Ankara": ("ankara", "turkey"), "Antalya": ("antalya", "turkey"), "Izmir": ("izmir", "turkey"),
 "Tbilisi": ("tbilisi", "georgia"), "Yerevan": ("yerevan", "armenia"), "Baku": ("baku", "azerbaijan"), "Almaty": ("almaty", "kazakhstan"),
 "Astana": ("astana", "kazakhstan"), "Tashkent": ("tashkent", "uzbekistan"), "Minsk": ("minsk", "belarus"), "Riga": ("riga", "latvia"),
 "Tallinn": ("tallinn", "estonia"), "Vilnius": ("vilnius", "lithuania"), "Sofia": ("sofia", "bulgaria"), "Zagreb": ("zagreb", "croatia"),
 "Sarajevo": ("sarajevo", "bosnia"), "Bratislava": ("bratislava", "slovakia"), "Ljubljana": ("ljubljana", "slovenia"),
 "Budapest": ("budapest", "hungary"), "Helsinki": ("helsinki", "finland"), "Oslo": ("oslo", "norway"), "Stockholm": ("stockholm", "sweden"),
 "Gothenburg": ("goteborg", "sweden"), "Dublin": ("dublin", "ireland"), "Amsterdam": ("amsterdam", "netherlands"),
 "Marseille": ("marseille", "france"), "Lyon": ("lyon", "france"), "Nice": ("nice", "france"), "Toulouse": ("toulouse", "france"),
 "Bordeaux": ("bordeaux", "france"), "Strasbourg": ("strasbourg", "france"), "Manchester": ("manchester", "united kingdom"),
 "Birmingham": ("birmingham", "united kingdom"), "Glasgow": ("glasgow", "united kingdom"), "Edinburgh": ("edinburgh", "united kingdom"),
 "Belfast": ("belfast", "united kingdom"), "Newcastle": ("newcastle", "united kingdom"), "Liverpool": ("liverpool", "united kingdom"),
 "Bristol": ("bristol", "united kingdom"), "Berlin": ("berlin", "germany"), "Hamburg": ("hamburg", "germany"), "Stuttgart": ("stuttgart", "germany"),
 "Madrid": ("madrid", "spain"), "Barcelona": ("barcelona", "spain"), "Santiago": ("santiago", "chile"), "Caracas": ("caracas", "venezuela"),
 "Maracaibo": ("maracaibo", "venezuela"), "Quito": ("quito", "ecuador"), "Guayaquil": ("guayaquil", "ecuador"), "La Paz": ("la paz", "bolivia"),
 "Santa Cruz": ("santa cruz", "bolivia"), "Montevideo": ("montevideo", "uruguay"), "Buenos Aires": ("buenos aires", "argentina"),
 "Mendoza": ("mendoza", "argentina"), "Cali": ("cali", "colombia"), "Cartagena": ("cartagena", "colombia"), "Barranquilla": ("barranquilla", "colombia"),
 "Salvador": ("salvador", "brazil"), "Recife": ("recife", "brazil"), "Fortaleza": ("fortaleza", "brazil"), "Porto Alegre": ("porto alegre", "brazil"),
 "Manaus": ("manaus", "brazil"), "Natal": ("natal", "brazil"), "Belo Horizonte": ("belo horizonte", "brazil"),
 "Santo Domingo": ("santo domingo", "dominican"), "Kingston": ("kingston", "jamaica"), "Guatemala City": ("guatemala", "guatemala"),
 "San Salvador": ("san salvador", "el salvador"), "Tegucigalpa": ("tegucigalpa", "honduras"), "Managua": ("managua", "nicaragua"),
 "San José": ("san jos", "costa rica"), "Toronto": ("toronto", "canada"), "Vancouver": ("vancouver", "canada"), "Calgary": ("calgary", "canada"),
 "Edmonton": ("edmonton", "canada"), "Ottawa": ("ottawa", "canada"), "Winnipeg": ("winnipeg", "canada"), "Halifax": ("halifax", "canada"),
 "Tunis": ("tunis", "tunisia"), "Port Louis": ("port louis", "mauritius"),
}
CN_W = {"United States": "united states", "United Kingdom": "united kingdom", "Taiwan": "taiwan", "Russia": "russia",
        "South Korea": "republic of korea", "Vietnam": "viet", "Czech Republic": "czech", "DR Congo": "democratic republic of the congo",
        "Iran": "iran", "Syria": "syria", "Laos": "lao", "Tanzania": "tanzania", "Bolivia": "bolivia", "Venezuela": "venezuela"}
def wup_lookup(city, country=""):
    if city in ALIAS: nm, cn = ALIAS[city]
    else: nm, cn = norm(city), CN_W.get(country, norm(country))
    hit = w[w.n.str.contains(nm, regex=False) & w.cn.str.contains(cn, regex=False)]
    if len(hit) == 0: return None
    hit = hit.sort_values(2030, ascending=False).iloc[0]
    return float(hit[1950]) * 1000, float(hit[2030]) * 1000, hit["Urban Agglomeration"]

# GeoNames fallback for small places (modern population only)
gn = pd.read_csv("cities15000.txt", sep="\t", header=None, usecols=[1, 2, 8, 14], names=["name", "ascii", "cc", "pop"], dtype=str)
gn["pop"] = gn["pop"].astype(int); gn["n"] = gn["ascii"].map(norm)
GN = {  # our city -> (geonames ascii name, ISO country code) for places too small for the UN list
 "Boston": ("Boston", "US"), "Atlanta": ("Atlanta", "US"), "Denver": ("Denver", "US"), "Cleveland": ("Cleveland", "US"),
 "Pittsburgh": ("Pittsburgh", "US"), "Milwaukee": ("Milwaukee", "US"), "Buffalo": ("Buffalo", "US"), "New Orleans": ("New Orleans", "US"),
 "San Diego": ("San Diego", "US"), "Las Vegas": ("Las Vegas", "US"), "Orlando": ("Orlando", "US"), "Charlotte": ("Charlotte", "US"),
 "Nashville": ("Nashville", "US"), "Austin": ("Austin", "US"), "Anchorage": ("Anchorage", "US"), "Guam": ("Dededo", "GU"),
 "Gander": ("Gander", "CA"), "Montego Bay": ("Montego Bay", "JM"), "Nassau": ("Nassau", "BS"), "Punta Cana": ("Punta Cana", "DO"),
 "Port of Spain": ("Chaguanas", "TT"), "Bridgetown": ("Bridgetown", "BB"), "Aruba": ("Oranjestad", "AW"), "Curaçao": ("Willemstad", "CW"),
 "Pointe-à-Pitre (Guadeloupe)": ("Les Abymes", "GP"), "Fort-de-France (Martinique)": ("Fort-de-France", "MQ"), "Philipsburg": ("Philipsburg", "SX"),
 "Bermuda": ("Hamilton", "BM"), "Bariloche": ("San Carlos de Bariloche", "AR"), "Ushuaia": ("Ushuaia", "AR"), "Punta Arenas": ("Punta Arenas", "CL"),
 "Cusco": ("Cusco", "PE"), "Georgetown": ("Georgetown", "GY"), "Paramaribo": ("Paramaribo", "SR"), "Cork": ("Cork", "IE"), "Shannon": ("Limerick", "IE"),
 "Luxembourg": ("Luxembourg", "LU"), "Ibiza": ("Ibiza", "ES"), "Faro": ("Faro", "PT"), "Funchal (Madeira)": ("Funchal", "PT"),
 "Santa Maria (Azores)": ("Ponta Delgada", "PT"), "Heraklion (Crete)": ("Heraklion", "GR"), "Rhodes": ("Rhodes", "GR"), "Corfu": ("Kerkyra", "GR"),
 "Santorini": ("Thira", "GR"), "Mykonos": ("Mykonos", "GR"), "Valletta": ("Birkirkara", "MT"), "Nicosia": ("Nicosia", "CY"), "Larnaca": ("Larnaca", "CY"),
 "Paphos": ("Paphos", "CY"), "Bergen": ("Bergen", "NO"), "Reykjavík (Keflavík)": ("Reykjavik", "IS"), "Varna/Burgas": ("Varna", "BG"),
 "Split": ("Split", "HR"), "Dubrovnik": ("Dubrovnik", "HR"), "Simferopol": ("Simferopol", "UA"), "Dalaman": ("Fethiye", "TR"), "Bodrum": ("Bodrum", "TR"),
 "Luxor": ("Luxor", "EG"), "Sharm el-Sheikh": ("Sharm el-Sheikh", "EG"), "Hurghada": ("Hurghada", "EG"), "Abadan": ("Abadan", "IR"),
 "Monastir/Djerba": ("Monastir", "TN"), "Sal": ("Espargos", "CV"), "Zanzibar": ("Zanzibar", "TZ"), "Kilimanjaro": ("Moshi", "TZ"),
 "Windhoek": ("Windhoek", "NA"), "Mahé": ("Victoria", "SC"), "Saint-Denis (Réunion)": ("Saint-Denis", "RE"), "Goa": ("Panaji", "IN"),
 "Malé": ("Male", "MV"), "Jeju": ("Jeju City", "KR"), "Phuket": ("Phuket", "TH"), "Siem Reap": ("Siem Reap", "KH"),
 "Bandar Seri Begawan": ("Bandar Seri Begawan", "BN"), "Darwin": ("Darwin", "AU"), "Cairns": ("Cairns", "AU"), "Queenstown": ("Queenstown", "NZ"),
 "Nadi": ("Nadi", "FJ"), "Papeete (Tahiti)": ("Papeete", "PF"), "Nouméa (New Caledonia)": ("Noumea", "NC"), "Wake Island": (None, None),
}
MANUAL = {  # 2030 catchment population for islands, resort regions and places too small for the datasets
 "Palma de Mallorca": 950000, "Tenerife": 950000, "Gran Canaria": 870000, "Ibiza": 155000, "Heraklion (Crete)": 630000, "Rhodes": 120000,
 "Corfu": 100000, "Santorini": 17000, "Mykonos": 11000, "Valletta": 540000, "Larnaca": 150000, "Paphos": 100000, "Bali (Denpasar)": 4500000,
 "Phuket": 430000, "Jeju": 700000, "Okinawa": 1470000, "Port Louis": 1270000, "Malé": 540000, "Nassau": 300000, "Aruba": 110000,
 "Curaçao": 155000, "Bridgetown": 285000, "Bermuda": 64000, "Guam": 170000, "Papeete (Tahiti)": 195000, "Nouméa (New Caledonia)": 185000,
 "Zanzibar": 1900000, "Funchal (Madeira)": 250000, "Saint-Denis (Réunion)": 900000, "Pointe-à-Pitre (Guadeloupe)": 380000,
 "Fort-de-France (Martinique)": 350000, "Philipsburg": 75000, "Mahé": 100000, "Nadi": 600000, "Sal": 40000, "Reykjavík (Keflavík)": 260000,
 "Gander": 12000, "Queenstown": 35000, "Goa": 1600000, "Penang": 2900000, "Windhoek": 480000, "Ljubljana": 300000, "Kaohsiung": 2750000,
 "Taipei": 7000000, "Harbin": 7000000, "Bengaluru": 16500000, "Abidjan": 6400000, "St. Petersburg": 5600000, "Copenhagen": 1450000,
 "Gothenburg": 1050000, "Kraków": 800000, "Athens": 3150000, "Munich": 1600000, "Düsseldorf": 1250000, "Cologne": 2000000,
 "Zürich": 1450000, "Geneva": 650000, "Málaga": 600000, "Córdoba": 1650000, "Belém": 2400000, "Brasília": 5000000, "Cancún": 1100000,
 "Quebec City": 850000, "Chicago": 9200000, "Mexico City": 24000000, "São Paulo": 24000000, "Algiers": 3200000, "Corfu ": 0,
}
popGN = {}
for c, (n, cc) in GN.items():
    if not n: continue
    h = gn[(gn.n == norm(n)) & (gn.cc == cc)]
    if len(h): popGN[c] = int(h["pop"].max())
upop = pd.read_csv("pop.csv")
def country_growth(country):  # country population 1950 -> 2030 ratio, to back-cast small cities
    e = OWID_NAME.get(country, country)
    s = upop[upop.entity == e]
    if not len(s): return 2.5
    p50 = s[s.year == 1950].iloc[0, 3]
    r = s[s.year == 2030]
    p30 = r.iloc[0, 4] if pd.isna(r.iloc[0, 3]) else r.iloc[0, 3]
    return float(p30) / float(p50)

# ---------- Airports: coordinates and longest runway ----------
ap = pd.read_csv("airports.csv", usecols=["ident", "iata_code", "latitude_deg", "longitude_deg"], dtype=str)
rw = pd.read_csv("runways.csv", usecols=["airport_ident", "length_ft"], dtype={"airport_ident": str})
longest = rw.groupby("airport_ident").length_ft.max()
apI = ap.dropna(subset=["iata_code"]).set_index("iata_code")
def airport(codes):
    best = None
    for c in codes.split("/"):
        if c in apI.index:
            r = apI.loc[c]
            if isinstance(r, pd.DataFrame): r = r.iloc[0]
            L = longest.get(r.ident, float("nan"))
            if best is None: best = [float(r.latitude_deg), float(r.longitude_deg), L]
            elif L == L: best[2] = max(best[2] if best[2] == best[2] else 0, L)
    return best or [None, None, None]

# ---------- Special draws (judgment, in score points at full strength) ----------
BIZ1 = {"London", "New York", "Hong Kong", "Singapore", "Paris", "Tokyo", "Dubai"}
BIZ2 = {"Frankfurt", "Zürich", "Chicago", "San Francisco", "Los Angeles", "Shanghai", "Beijing", "Sydney", "Amsterdam", "Toronto",
        "Seoul", "Mumbai", "Brussels", "Washington DC", "Milan", "Madrid", "Geneva", "Istanbul", "Doha"}
TOUR3 = {"Palma de Mallorca", "Antalya", "Cancún", "Orlando", "Las Vegas", "Bali (Denpasar)", "Phuket", "Punta Cana", "Málaga",
         "Tenerife", "Gran Canaria", "Heraklion (Crete)", "Honolulu", "Bangkok", "Paris", "London", "Rome", "Barcelona", "Dubai", "Istanbul"}
TOUR2 = {"Split", "Dubrovnik", "Faro", "Alicante", "Ibiza", "Rhodes", "Corfu", "Santorini", "Mykonos", "Sharm el-Sheikh", "Hurghada", "Goa",
         "Malé", "Cusco", "Marrakech", "Cairns", "Queenstown", "Montego Bay", "Nassau", "Aruba", "Larnaca", "Paphos", "Dalaman", "Bodrum",
         "Sanya", "Jeju", "Okinawa", "Cebu", "Da Nang", "Port Louis", "Zanzibar", "Siem Reap", "Chiang Mai", "Kraków", "Prague", "Venice",
         "Florence", "Nice", "Miami", "San Juan (Puerto Rico)", "Puerto Vallarta", "Cartagena", "Gold Coast", "Macau", "Sochi", "Varna/Burgas",
         "Monastir/Djerba", "Valletta", "Edinburgh", "Amsterdam", "Vienna", "Budapest", "Lisbon", "Athens", "Cape Town", "Seville", "Porto",
         "Kyoto", "Havana", "Acapulco", "New York", "Singapore", "Hong Kong", "Los Angeles", "Sydney", "Tokyo", "Funchal (Madeira)", "Bariloche"}
EARLY_RESORT = {"Nice", "Havana", "Miami", "Honolulu", "Acapulco", "Nassau", "Bermuda", "Venice", "Rome", "Paris", "London", "New York",
                "Rio de Janeiro", "Cairo", "Montego Bay", "Florence", "Athens", "Bariloche"}
RELIG = {"Jeddah": 25, "Medina": 20, "Rome": 5, "Amritsar": 4, "Mashhad": 6, "Tel Aviv": 4}
TECH_STOP = {"Gander", "Goose Bay", "Prestwick", "Cocos Islands", "Shannon", "Santa Maria (Azores)", "Wake Island", "Anchorage", "Sal", "Darwin", "Khartoum", "Kano", "Abadan",
             "Aden", "Basra", "Natal", "Nadi", "Manama", "Sharjah", "Reykjavík (Keflavík)", "Bermuda"}
BIZ1_45 = {"London", "New York", "Paris"}
BIZ2_45 = {"Chicago", "Washington DC", "Buenos Aires", "Amsterdam", "Brussels", "Zürich", "Geneva", "Montreal", "Toronto", "Sydney",
           "Mumbai", "Kolkata", "Cairo", "Rio de Janeiro", "Mexico City", "Los Angeles", "San Francisco", "Milan", "Rome", "Stockholm",
           "Copenhagen", "Madrid", "Lisbon", "Hong Kong", "Shanghai", "Singapore", "Johannesburg", "Havana", "Berlin", "Tokyo"}
ERA45 = {"biz": 0.5, "tour": 0.15, "tour_early": 0.5, "rel": 0.15}

def specials(city, draws, year):
    pts = 0.0
    T1, T2 = (BIZ1_45, BIZ2_45) if year == 1945 else (BIZ1, BIZ2)
    if city in T1: b = 20
    elif city in T2: b = 10
    elif "B" in draws: b = 4
    else: b = 0
    if "C" in draws and city not in T1 | T2: b += 4
    if "H" in draws and city not in TECH_STOP: b += 3
    if year == 1945 and city not in EARLY_RESORT: t_cap = 5
    else: t_cap = 99
    t = 30 if city in TOUR3 else 15 if city in TOUR2 else 5 if "T" in draws else 0
    r = RELIG.get(city, 0)
    if year == 1945:
        t = min(t, t_cap)
        return b * ERA45["biz"] + t * (ERA45["tour_early"] if city in EARLY_RESORT else 1.0) * (1 if city in EARLY_RESORT else 0.5) + r * ERA45["rel"], b, t, r
    return b + t + r, b, t, r

# ---------- Build ----------
REF = None
rows, missing = [], []
for region, country, city, codes, old45, old30, draws, note in R:
    region_of[country] = region
    hit = None
    if city in WUPCODE:
        h = w[w["City Code"] == WUPCODE[city]]
        if len(h): hit = (float(h.iloc[0][1950]) * 1000, float(h.iloc[0][2030]) * 1000, h.iloc[0]["Urban Agglomeration"])
    if hit is None and city not in MANUAL and city not in MANUALPOP: hit = wup_lookup(city, country)
    if hit: p50, p30, src = hit[0], hit[1], "UN WUP 2018: " + hit[2]
    elif city in MANUALPOP:
        p30 = MANUALPOP[city] * 1.15; p50 = p30 / max(country_growth(country), 1.2); src = "UN capital-city estimate 2018 or catchment estimate, projected; 1950 back-cast from national growth"
    elif city in MANUAL:
        p30 = MANUAL[city]; p50 = p30 / max(country_growth(country), 1.2); src = "Catchment estimate (island/region), 1950 back-cast from national growth"
    elif city in popGN:
        p30 = popGN[city] * 1.05; p50 = p30 / max(country_growth(country), 1.2); src = "GeoNames (1950 back-cast from national growth)"
    elif city == "Wake Island":
        p50 = p30 = 0; src = "No resident population"
    else:
        missing.append(city); continue
    g45, ent = gdp(country, city, 1945); g30, _ = gdp(country, city, 2030)
    lat, lon, rwy = airport(codes)
    rows.append(dict(region=region, country=country, city=city, codes=codes, p50=p50, p30=p30, g45=g45, g30=g30,
                     draws=draws, note=note, old45=old45, old30=old30, src=src, gdp_src=ent, lat=lat, lon=lon, rwy=rwy))
print("missing:", missing)

def base(p, gd): return p * gd
ref = max(base(r["p30"], r["g30"]) for r in rows)
EXP = 0.4
for r in rows:
    b45 = 0 if r["p50"] == 0 else 70 * (base(r["p50"], r["g45"]) / ref) ** EXP
    b30 = 0 if r["p30"] == 0 else 70 * (base(r["p30"], r["g30"]) / ref) ** EXP
    s45, *_ = specials(r["city"], r["draws"], 1945)
    s45 *= min(1.0, r["p50"] / 500000) ** 0.5 if r["city"] not in EARLY_RESORT else 1.0
    s30, bz, tr, rl = specials(r["city"], r["draws"], 2030)
    d45, d30 = b45 + s45, b30 + s30
    if r["old45"] == 0: d45 = 0          # city/airport not open yet in 1945
    if r["old30"] == 0: d30 = 0          # closed by 2030 (Nicosia, Simferopol, Wake)
    if r["city"] in TECH_STOP: d45 = max(d45, 2)  # still on the 0-100 scale here
    r.update(base45=b45, base30=b30, d45=min(round(3 * d45), 300), d30=min(round(3 * d30), 300), tour=tr, rel=rl, biz=bz)  # 0-300 scale (Beta 6)

hdr = ["Region", "Country (modern)", "City", "Airport(s)", "Demand 1945", "Demand 2030", "Change", "Draws",
       "Metro pop 1950", "Metro pop 2030", "GDP/person 1950 ($)", "GDP/person 2030 ($)", "Tourism pts", "Business pts", "Religious pts",
       "Longest runway today (ft)", "Latitude", "Longitude", "Notes", "Population source"]
rows.sort(key=lambda r: (r["region"], r["country"], -r["d30"]))
with open("cities_v2.csv", "w", newline="", encoding="utf-8") as f:
    wr = csv.writer(f); wr.writerow(hdr)
    for r in rows:
        wr.writerow([r["region"], r["country"], r["city"], r["codes"], r["d45"], r["d30"], r["d30"] - r["d45"], r["draws"],
                     int(round(r["p50"], -3)), int(round(r["p30"], -3)), int(round(r["g45"], -1)), int(round(r["g30"], -1)),
                     r["tour"], r["biz"], r["rel"], "" if r["rwy"] is None or r["rwy"] != r["rwy"] else int(r["rwy"]),
                     "" if r["lat"] is None else round(r["lat"], 4), "" if r["lon"] is None else round(r["lon"], 4), r["note"], r["src"]])
print(len(rows), "rows written")
top = sorted(rows, key=lambda r: -r["d30"])[:25]
print([(r["city"], r["d45"], r["d30"]) for r in top])
print([(r["city"], r["d45"], r["d30"]) for r in rows if r["city"] in ("Palma de Mallorca", "Split", "Jeddah", "Dubai", "Lahore", "Detroit", "Beirut", "Gander", "Atlanta", "Valletta")])
