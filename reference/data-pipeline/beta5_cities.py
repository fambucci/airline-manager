# Beta 5 city changes: cut weak low-traffic cities, add busy real-world airports worldwide.
REMOVE = "BGF MSU SHO TMS BJL BJM OXB RAI HIR VLI APW JUB NDJ NIM ASM DIL SVD GND STT SPN CAY BZE GIB JER LFW COO LLW MPH PPS LGK SPC LDE ZTH KGS VFA PUQ AQJ USH RVN NKC BKO OUA SSG MGA TGU".split()

# (city, country, codes, draws, note, opens)
ADD = [
 # United States
 ("San Jose", "United States", "SJC", "B", "Silicon Valley", 1945), ("Boise", "United States", "BOI", "", "", 1945),
 ("Reno", "United States", "RNO", "T", "Casinos and Lake Tahoe", 1945), ("Albany", "United States", "ALB", "", "", 1945),
 ("Providence", "United States", "PVD", "", "", 1945), ("Savannah", "United States", "SAV", "T", "", 1945),
 ("Greenville-Spartanburg", "United States", "GSP", "", "", 1962), ("Birmingham (Alabama)", "United States", "BHM", "", "", 1945),
 ("Little Rock", "United States", "LIT", "", "", 1945), ("Des Moines", "United States", "DSM", "", "", 1945),
 ("Grand Rapids", "United States", "GRR", "", "", 1945), ("Wichita", "United States", "ICT", "", "", 1945),
 ("Lexington", "United States", "LEX", "", "", 1945), ("Sarasota", "United States", "SRQ", "T", "", 1945),
 ("Pensacola", "United States", "PNS", "T", "", 1945), ("Colorado Springs", "United States", "COS", "", "", 1945),
 ("Lihue (Kauai)", "United States", "LIH", "T", "", 1950), ("Hilo", "United States", "ITO", "T", "", 1945),
 ("Fairbanks", "United States", "FAI", "", "", 1945), ("Juneau", "United States", "JNU", "C T", "Alaska's capital", 1945),
 ("Greensboro", "United States", "GSO", "", "", 1945), ("Huntsville", "United States", "HSV", "", "", 1945),
 ("Chattanooga", "United States", "CHA", "", "", 1945), ("Myrtle Beach", "United States", "MYR", "T", "", 1975),
 ("Key West", "United States", "EYW", "T", "", 1945), ("Bozeman", "United States", "BZN", "T", "Yellowstone and skiing", 1945),
 ("Northwest Arkansas", "United States", "XNA", "B", "Walmart headquarters", 1998), ("Tallahassee", "United States", "TLH", "", "", 1945),
 ("Santa Barbara", "United States", "SBA", "T", "", 1945),
 # Russia
 ("Rostov-on-Don", "Russia", "ROV", "", "", 1945), ("Krasnodar", "Russia", "KRR", "T", "", 1945), ("Volgograd", "Russia", "VOG", "", "", 1945),
 ("Perm", "Russia", "PEE", "", "", 1945), ("Tyumen", "Russia", "TJM", "", "Oil region", 1945), ("Irkutsk", "Russia", "IKT", "T H", "Lake Baikal", 1945),
 ("Khabarovsk", "Russia", "KHV", "H", "", 1945), ("Yakutsk", "Russia", "YKS", "", "", 1945), ("Magadan", "Russia", "GDX", "", "", 1945),
 ("Petropavlovsk-Kamchatsky", "Russia", "PKC", "H", "", 1945), ("Murmansk", "Russia", "MMK", "", "", 1945), ("Arkhangelsk", "Russia", "ARH", "", "", 1945),
 ("Mineralnye Vody", "Russia", "MRV", "T", "Caucasus spa towns", 1945), ("Makhachkala", "Russia", "MCX", "", "", 1945), ("Surgut", "Russia", "SGC", "", "Oil town", 1965),
 ("Norilsk", "Russia", "NSK", "", "Nickel town", 1960), ("Yuzhno-Sakhalinsk", "Russia", "UUS", "", "", 1945), ("Barnaul", "Russia", "BAX", "", "", 1945),
 ("Orenburg", "Russia", "REN", "", "", 1945), ("Astrakhan", "Russia", "ASF", "", "", 1945), ("Kemerovo", "Russia", "KEJ", "", "", 1945),
 # China
 ("Tianjin", "China", "TSN", "B", "", 1945), ("Haikou", "China", "HAK", "T", "", 1945), ("Lanzhou", "China", "LHW", "", "", 1945),
 ("Guilin", "China", "KWL", "T", "", 1945), ("Zhuhai", "China", "ZUH", "", "", 1995), ("Lijiang", "China", "LJG", "T", "", 1995),
 ("Xining", "China", "XNN", "", "", 1945), ("Quanzhou", "China", "JJN", "", "", 1955),
 # Canada and Mexico
 ("Saskatoon", "Canada", "YXE", "", "", 1945), ("Regina", "Canada", "YQR", "", "", 1945), ("Victoria", "Canada", "YYJ", "C T", "British Columbia's capital", 1945),
 ("St. John's", "Canada", "YYT", "H", "", 1945), ("London (Ontario)", "Canada", "YXU", "", "", 1945),
 ("Mérida", "Mexico", "MID", "T", "", 1945), ("Hermosillo", "Mexico", "HMO", "", "", 1945), ("Ciudad Juárez", "Mexico", "CJS", "", "", 1945),
 ("Mazatlán", "Mexico", "MZT", "T", "", 1945),
 # Europe
 ("Bari", "Italy", "BRI", "", "", 1945), ("Nuremberg", "Germany", "NUE", "", "", 1955), ("Gdańsk", "Poland", "GDN", "", "", 1945),
 ("Wrocław", "Poland", "WRO", "", "", 1945), ("Cluj-Napoca", "Romania", "CLJ", "", "", 1945), ("Trondheim", "Norway", "TRD", "", "", 1945),
 ("Stavanger", "Norway", "SVG", "B", "North Sea oil", 1945), ("Aberdeen", "United Kingdom", "ABZ", "B", "North Sea oil", 1945),
 ("East Midlands", "United Kingdom", "EMA", "", "", 1965), ("Basel/Mulhouse", "Switzerland", "BSL/MLH", "B", "", 1946),
 ("Eindhoven", "Netherlands", "EIN", "", "", 1945), ("Rotterdam", "Netherlands", "RTM", "", "", 1956), ("Katowice", "Poland", "KTW", "", "", 1966),
 ("Poznań", "Poland", "POZ", "", "", 1945), ("Dortmund", "Germany", "DTM", "", "", 1960), ("Graz", "Austria", "GRZ", "", "", 1945),
 ("Malmö", "Sweden", "MMX", "", "", 1945), ("Aarhus", "Denmark", "AAR", "", "", 1945), ("Santiago de Compostela", "Spain", "SCQ", "R T", "Pilgrimage city", 1945),
 ("Asturias", "Spain", "OVD", "", "", 1968), ("Lamezia Terme (Calabria)", "Italy", "SUF", "T", "", 1976), ("Verona", "Italy", "VRN", "T", "", 1945),
 ("Lviv", "Ukraine", "LWO", "", "", 1945), ("Kharkiv", "Ukraine", "HRK", "", "", 1945), ("Dnipro", "Ukraine", "DNK", "", "", 1945),
 ("Timișoara", "Romania", "TSR", "", "", 1945),
 # Middle East and Turkey
 ("Erbil", "Iraq", "EBL", "", "", 2005), ("Salalah", "Oman", "SLL", "T", "", 1945),
 # South Asia
 ("Patna", "India", "PAT", "", "", 1945), ("Guwahati", "India", "GAU", "", "", 1945), ("Chandigarh", "India", "IXC", "", "", 1955),
 ("Srinagar", "India", "SXR", "T", "Kashmir", 1945), ("Bhubaneswar", "India", "BBI", "", "", 1950), ("Bagdogra (Darjeeling)", "India", "IXB", "T", "", 1945),
 ("Visakhapatnam", "India", "VTZ", "", "", 1945), ("Peshawar", "Pakistan", "PEW", "", "", 1945),
 # Southeast and East Asia
 ("Davao", "Philippines", "DVO", "", "", 1945), ("Clark", "Philippines", "CRK", "", "Former US air base", 1993), ("Nha Trang", "Vietnam", "CXR", "T", "", 1945),
 ("Phu Quoc", "Vietnam", "PQC", "T", "", 1990), ("Hat Yai", "Thailand", "HDY", "", "", 1945), ("Kuching", "Malaysia", "KCH", "", "", 1945),
 ("Johor Bahru", "Malaysia", "JHB", "", "", 1974), ("Makassar", "Indonesia", "UPG", "", "", 1945), ("Balikpapan", "Indonesia", "BPN", "", "Oil town", 1945),
 ("Yogyakarta", "Indonesia", "JOG", "T", "Borobudur temples", 1945), ("Batam", "Indonesia", "BTH", "", "", 1980), ("Hai Phong", "Vietnam", "HPH", "", "", 1945),
 ("Mandalay", "Myanmar", "MDL", "T", "", 1945), ("Kagoshima", "Japan", "KOJ", "", "", 1945),
 # Central Asia
 ("Samarkand", "Uzbekistan", "SKD", "T", "Silk Road city", 1945),
 # Africa
 ("Port Harcourt", "Nigeria", "PHC", "B", "Oil city", 1945), ("Lubumbashi", "DR Congo", "FBM", "B", "Copper belt", 1945),
 ("Port Elizabeth", "South Africa", "PLZ", "", "", 1945), ("Oran", "Algeria", "ORN", "", "", 1945), ("Fes", "Morocco", "FEZ", "T", "", 1945),
 ("Benghazi", "Libya", "BEN", "", "", 1945),
 # Latin America and the Caribbean
 ("Salta", "Argentina", "SLA", "T", "", 1945), ("Florianópolis", "Brazil", "FLN", "T", "", 1945),
 ("Cuiabá", "Brazil", "CGB", "", "", 1945), ("Maceió", "Brazil", "MCZ", "T", "", 1945), ("Aracaju", "Brazil", "AJU", "", "", 1945),
 ("João Pessoa", "Brazil", "JPA", "", "", 1945), ("Teresina", "Brazil", "THE", "", "", 1945), ("São Luís", "Brazil", "SLZ", "", "", 1945),
 ("Foz do Iguaçu", "Brazil", "IGU", "T", "Iguazú Falls", 1945), ("Bucaramanga", "Colombia", "BGA", "", "", 1945), ("Arequipa", "Peru", "AQP", "T", "", 1945),
 ("Iquitos", "Peru", "IQT", "T", "Amazon", 1945), ("Trujillo", "Peru", "TRU", "", "", 1945), ("Concepción", "Chile", "CCP", "", "", 1945),
 ("Galápagos", "Ecuador", "GPS", "T", "", 1960), ("San Pedro Sula", "Honduras", "SAP", "B", "Honduras' main airport", 1945),
 ("Roatán", "Honduras", "RTB", "T", "", 1985), ("Santiago de los Caballeros", "Dominican Republic", "STI", "D", "", 1945),
 ("Puerto Plata", "Dominican Republic", "POP", "T", "", 1980), ("Holguín", "Cuba", "HOG", "T", "", 1960), ("Varadero", "Cuba", "VRA", "T", "", 1989),
 # Oceania
 ("Hobart", "Australia", "HBA", "T", "", 1945), ("Townsville", "Australia", "TSV", "", "", 1945),
]
assert len(set(a[2].split("/")[0] for a in ADD)) == len(ADD)

POP = {"Greenville-Spartanburg": 1500000, "Birmingham (Alabama)": 1150000, "Lihue (Kauai)": 72000, "Hilo": 200000, "Fairbanks": 100000,
 "Juneau": 32000, "Key West": 75000, "Bozeman": 120000, "Northwest Arkansas": 550000, "Tallahassee": 380000, "Santa Barbara": 450000,
 "Magadan": 140000, "Petropavlovsk-Kamchatsky": 250000, "Murmansk": 300000, "Mineralnye Vody": 900000, "Norilsk": 180000,
 "Yuzhno-Sakhalinsk": 200000, "Lijiang": 1250000, "Regina": 240000, "St. John's": 210000, "London (Ontario)": 500000,
 "Nuremberg": 1300000, "Trondheim": 280000, "Stavanger": 340000, "Aberdeen": 470000, "East Midlands": 2500000,
 "Basel/Mulhouse": 800000, "Katowice": 2500000, "Graz": 450000, "Aarhus": 350000, "Santiago de Compostela": 400000,
 "Asturias": 1000000, "Lamezia Terme (Calabria)": 1000000, "Bagdogra (Darjeeling)": 1000000, "Clark": 2500000, "Phu Quoc": 180000,
 "Hat Yai": 800000, "Benghazi": 800000, "Foz do Iguaçu": 260000, "Galápagos": 30000, "Roatán": 70000,
 "Santiago de los Caballeros": 1000000, "Puerto Plata": 330000, "Holguín": 350000, "Varadero": 80000, "Hobart": 230000, "Townsville": 190000}

COORD = {"Tripoli": (32.894, 13.276, 11076), "Siem Reap": (13.411, 103.813, 8366), "Nicosia": (35.155, 33.277, 8858)}

# ---------- Beta 6 additions: more US domestic, Brazil, Germany, Middle East, North Africa and Europe ----------
ADD6 = [
 ("Spokane", "United States", "GEG", "", "", 1945), ("Burlington (Vermont)", "United States", "BTV", "T", "Ski resorts", 1945), ("Portland (Maine)", "United States", "PWM", "T", "", 1945),
 ("Manchester (New Hampshire)", "United States", "MHT", "", "", 1945), ("Syracuse", "United States", "SYR", "", "", 1945), ("Harrisburg", "United States", "MDT", "", "", 1945),
 ("Asheville", "United States", "AVL", "T", "Blue Ridge Mountains", 1961), ("Charleston (West Virginia)", "United States", "CRW", "C", "", 1947), ("Roanoke", "United States", "ROA", "", "", 1945),
 ("West Palm Beach", "United States", "PBI", "T", "", 1945), ("Gainesville", "United States", "GNV", "", "University of Florida", 1945), ("Mobile", "United States", "MOB", "", "", 1945),
 ("Jackson (Mississippi)", "United States", "JAN", "C", "", 1945), ("Shreveport", "United States", "SHV", "", "", 1945), ("Corpus Christi", "United States", "CRP", "T", "", 1945),
 ("Lubbock", "United States", "LBB", "", "", 1945), ("Midland-Odessa", "United States", "MAF", "B", "Permian Basin oil", 1945), ("Amarillo", "United States", "AMA", "", "", 1945),
 ("Springfield (Missouri)", "United States", "SGF", "T", "Ozarks", 1945), ("Madison", "United States", "MSN", "C", "", 1945), ("Green Bay", "United States", "GRB", "", "", 1948),
 ("Fargo", "United States", "FAR", "", "", 1945), ("Sioux Falls", "United States", "FSD", "", "", 1945), ("Billings", "United States", "BIL", "", "", 1945),
 ("Missoula", "United States", "MSO", "T", "", 1945), ("Eugene", "United States", "EUG", "", "", 1945), ("Monterey", "United States", "MRY", "T", "", 1945),
 ("Cedar Rapids", "United States", "CID", "", "", 1945), ("Lincoln", "United States", "LNK", "C", "", 1945), ("Fort Wayne", "United States", "FWA", "", "", 1945),
 ("Akron-Canton", "United States", "CAK", "", "", 1946), ("Toledo", "United States", "TOL", "", "", 1955),
 ("Londrina", "Brazil", "LDB", "", "", 1945), ("Uberlândia", "Brazil", "UDI", "", "", 1945), ("Ribeirão Preto", "Brazil", "RAO", "", "", 1945),
 ("Porto Seguro", "Brazil", "BPS", "T", "", 1975), ("Navegantes (Itajaí)", "Brazil", "NVT", "", "", 1970), ("Joinville", "Brazil", "JOI", "", "", 1945),
 ("Campo Grande", "Brazil", "CGR", "", "", 1945), ("Porto Velho", "Brazil", "PVH", "", "", 1945), ("Macapá", "Brazil", "MCP", "", "", 1945), ("Santarém", "Brazil", "STM", "", "", 1945),
 ("Münster/Osnabrück", "Germany", "FMO", "", "", 1972), ("Paderborn", "Germany", "PAD", "", "", 1971), ("Karlsruhe/Baden-Baden", "Germany", "FKB", "", "", 1997),
 ("Saarbrücken", "Germany", "SCN", "", "", 1967), ("Friedrichshafen (Lake Constance)", "Germany", "FDH", "T", "", 1945), ("Erfurt", "Germany", "ERF", "", "", 1957),
 ("Rostock", "Germany", "RLG", "T", "Baltic coast", 1995), ("Memmingen (Allgäu)", "Germany", "FMM", "", "", 2007),
 ("Ras Al Khaimah", "United Arab Emirates", "RKT", "T", "", 1976), ("Kish Island", "Iran", "KIH", "T", "", 1975), ("Bandar Abbas", "Iran", "BND", "", "", 1945),
 ("Sulaymaniyah", "Iraq", "ISU", "", "", 2005), ("Mosul", "Iraq", "OSM", "", "", 1945), ("Aleppo", "Syria", "ALP", "", "", 1945),
 ("Yanbu", "Saudi Arabia", "YNB", "", "", 1945), ("Jazan", "Saudi Arabia", "GIZ", "", "", 1945), ("Hail", "Saudi Arabia", "HAS", "", "", 1945), ("Najran", "Saudi Arabia", "EAM", "", "", 1945),
 ("Constantine", "Algeria", "CZL", "", "", 1945), ("Annaba", "Algeria", "AAE", "", "", 1945), ("Tlemcen", "Algeria", "TLM", "", "", 1945),
 ("Oujda", "Morocco", "OUD", "", "", 1945), ("Ouarzazate", "Morocco", "OZZ", "T", "Gateway to the Sahara", 1945), ("Nador", "Morocco", "NDR", "D", "", 1970),
 ("Sfax", "Tunisia", "SFA", "", "", 1945), ("Misrata", "Libya", "MRA", "", "", 1945), ("Marsa Alam", "Egypt", "RMF", "T", "", 2001), ("Asyut", "Egypt", "ATZ", "", "", 1945),
 ("Brindisi (Salento)", "Italy", "BDS", "T", "", 1945), ("Trieste", "Italy", "TRS", "", "", 1961), ("Genoa", "Italy", "GOA", "", "", 1962),
 ("Santander", "Spain", "SDR", "", "", 1945), ("Granada", "Spain", "GRX", "T", "Alhambra", 1945), ("Almería", "Spain", "LEI", "T", "", 1968), ("Jerez", "Spain", "XRY", "T", "", 1945), ("Vigo", "Spain", "VGO", "", "", 1954),
 ("Montpellier", "France", "MPL", "T", "", 1945), ("Biarritz", "France", "BIQ", "T", "", 1945), ("Ajaccio (Corsica)", "France", "AJA", "T", "", 1945),
 ("Cardiff", "United Kingdom", "CWL", "", "", 1954), ("Leeds Bradford", "United Kingdom", "LBA", "", "", 1945), ("Linz", "Austria", "LNZ", "", "", 1955),
 ("Aalborg", "Denmark", "AAL", "", "", 1945), ("Bodø", "Norway", "BOO", "", "", 1952), ("Zadar", "Croatia", "ZAD", "T", "", 1969), ("Szczecin", "Poland", "SZZ", "", "", 1967),
]
ADD = ADD + ADD6
POP.update({"Burlington (Vermont)": 220000, "Portland (Maine)": 540000, "Manchester (New Hampshire)": 420000, "Harrisburg": 590000, "Asheville": 470000,
 "Charleston (West Virginia)": 260000, "Roanoke": 315000, "West Palm Beach": 1500000, "Gainesville": 340000, "Mobile": 430000, "Jackson (Mississippi)": 600000,
 "Shreveport": 400000, "Corpus Christi": 450000, "Lubbock": 320000, "Midland-Odessa": 340000, "Amarillo": 270000, "Springfield (Missouri)": 470000,
 "Green Bay": 320000, "Fargo": 250000, "Sioux Falls": 270000, "Billings": 180000, "Missoula": 120000, "Eugene": 380000, "Monterey": 435000,
 "Cedar Rapids": 275000, "Lincoln": 340000, "Fort Wayne": 420000, "Akron-Canton": 1100000, "Porto Seguro": 150000, "Navegantes (Itajaí)": 700000,
 "Macapá": 520000, "Santarém": 310000, "Münster/Osnabrück": 1500000, "Paderborn": 1000000, "Karlsruhe/Baden-Baden": 1200000, "Saarbrücken": 1000000,
 "Friedrichshafen (Lake Constance)": 600000, "Erfurt": 600000, "Rostock": 400000, "Memmingen (Allgäu)": 1200000, "Ras Al Khaimah": 400000,
 "Kish Island": 40000, "Bandar Abbas": 600000, "Yanbu": 300000, "Jazan": 500000, "Hail": 600000, "Najran": 500000, "Tlemcen": 500000, "Ouarzazate": 100000,
 "Nador": 700000, "Misrata": 500000, "Marsa Alam": 60000, "Brindisi (Salento)": 800000, "Trieste": 230000, "Genoa": 850000, "Santander": 580000,
 "Granada": 500000, "Almería": 700000, "Jerez": 400000, "Vigo": 500000, "Montpellier": 600000, "Biarritz": 300000, "Ajaccio (Corsica)": 340000,
 "Cardiff": 1100000, "Leeds Bradford": 2300000, "Linz": 400000, "Aalborg": 220000, "Bodø": 80000, "Zadar": 170000, "Szczecin": 400000})
COORD["West Palm Beach"] = (26.6832, -80.0956, 10000)
POP.update({"Ribeirão Preto": 720000, "Sulaymaniyah": 900000, "Constantine": 1000000, "Sfax": 950000})
