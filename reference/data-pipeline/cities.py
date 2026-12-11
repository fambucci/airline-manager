# City list draft for the airline game.
# Demand index: 0-100 on one shared scale (London 1945 = 100 reference ceiling).
# It reflects a city's draw (population x wealth + special pulls), NOT total air-travel volume,
# which grows separately over time with an era multiplier.
# Draw codes: B business/finance, C capital, T tourism, S strongly seasonal, R religious,
# D diaspora/expat, H hub/gateway or technical stop
import csv

R = []
def add(country, region, rows):
    for r in rows:
        city, code, a, b, draws = r[:5]
        note = r[5] if len(r) > 5 else ""
        R.append([region, country, city, code, a, b, draws, note])

NA, CA, SA, EU, EE, ME, AF, SAS, EA, SEA, OC = ("North America", "Central America & Caribbean", "South America", "Western Europe", "Eastern Europe & Central Asia", "Middle East", "Africa", "South Asia", "East Asia", "Southeast Asia", "Oceania & Pacific")

add("United States", NA, [
 ("New York", "LGA/JFK/EWR", 95, 100, "B T H", "Idlewild (JFK) opens 1948"),
 ("Los Angeles", "LAX", 55, 90, "B T"),
 ("Chicago", "MDW/ORD", 75, 85, "B H", "O'Hare takes over from Midway ~1962"),
 ("San Francisco", "SFO", 50, 80, "B T"),
 ("Washington DC", "DCA/IAD", 55, 80, "C B", "Dulles opens 1962"),
 ("Boston", "BOS", 50, 70, "B"),
 ("Philadelphia", "PHL", 50, 55, "B"),
 ("Miami", "MIA", 35, 80, "T D H", "Gateway to Latin America"),
 ("Atlanta", "ATL", 25, 65, "B H"),
 ("Dallas", "DAL/DFW", 30, 75, "B H", "DFW opens 1974"),
 ("Houston", "HOU/IAH", 30, 70, "B", "IAH opens 1969"),
 ("Detroit", "DTW", 50, 45, "B"),
 ("Seattle", "SEA", 25, 70, "B"),
 ("Denver", "DEN", 20, 60, "B T", "Stapleton replaced by DEN 1995"),
 ("Minneapolis", "MSP", 30, 50, "B"),
 ("St. Louis", "STL", 40, 35, "B"),
 ("Cleveland", "CLE", 40, 30, "B"),
 ("Pittsburgh", "PIT", 35, 30, "B"),
 ("Baltimore", "BWI", 35, 40, "B"),
 ("Kansas City", "MCI", 30, 30, ""),
 ("Cincinnati", "CVG", 30, 30, ""),
 ("Milwaukee", "MKE", 30, 25, ""),
 ("Buffalo", "BUF", 30, 20, ""),
 ("New Orleans", "MSY", 30, 35, "T"),
 ("Portland", "PDX", 18, 40, ""),
 ("Salt Lake City", "SLC", 12, 40, "T H"),
 ("Phoenix", "PHX", 8, 60, "T"),
 ("San Diego", "SAN", 20, 50, "T"),
 ("Las Vegas", "LAS", 5, 65, "T"),
 ("Orlando", "MCO", 3, 70, "T", "Disney World opens 1971"),
 ("Tampa", "TPA", 10, 45, "T"),
 ("Charlotte", "CLT", 8, 45, "H"),
 ("Nashville", "BNA", 10, 40, "T"),
 ("Austin", "AUS", 5, 40, "B"),
 ("Honolulu", "HNL", 15, 55, "T H", "Key Pacific stop"),
 ("Anchorage", "ANC", 3, 15, "H", "Polar-route tech stop 1960s-90s"),
 ("San Juan (Puerto Rico)", "SJU", 10, 35, "T D"),
 ("Guam", "GUM", 3, 15, "T H"),
 ("Wake Island", "AWK", 1, 0, "H", "Pacific tech stop; no passengers of its own"),
])
add("Canada", NA, [
 ("Toronto", "YYZ", 40, 75, "B D"),
 ("Montreal", "YUL", 50, 60, "B"),
 ("Vancouver", "YVR", 25, 60, "B T D"),
 ("Calgary", "YYC", 8, 40, "B T"),
 ("Edmonton", "YEG", 8, 30, ""),
 ("Ottawa", "YOW", 20, 30, "C"),
 ("Winnipeg", "YWG", 20, 20, ""),
 ("Quebec City", "YQB", 12, 15, "T"),
 ("Halifax", "YHZ", 12, 18, ""),
 ("Gander", "YQX", 2, 2, "H", "Transatlantic refuelling stop 1940s-50s"),
])
add("Mexico", NA, [
 ("Mexico City", "MEX", 30, 80, "C B"),
 ("Guadalajara", "GDL", 10, 40, "D"),
 ("Monterrey", "MTY", 8, 45, "B"),
 ("Tijuana", "TIJ", 5, 30, "D"),
 ("Cancún", "CUN", 0, 65, "T", "Resort built from 1970"),
 ("Puerto Vallarta", "PVR", 2, 30, "T"),
 ("Acapulco", "ACA", 10, 20, "T", "1950s-60s jet-set resort, later declines"),
])
add("Cuba", CA, [("Havana", "HAV", 30, 25, "T D")])
add("Jamaica", CA, [("Kingston", "KIN", 10, 20, "D"), ("Montego Bay", "MBJ", 3, 25, "T")])
add("Bahamas", CA, [("Nassau", "NAS", 10, 25, "T")])
add("Dominican Republic", CA, [("Santo Domingo", "SDQ", 8, 30, "D"), ("Punta Cana", "PUJ", 0, 45, "T", "Airport opens 1984")])
add("Haiti", CA, [("Port-au-Prince", "PAP", 8, 10, "D")])
add("Trinidad and Tobago", CA, [("Port of Spain", "POS", 12, 15, "D")])
add("Barbados", CA, [("Bridgetown", "BGI", 6, 15, "T")])
add("Netherlands", CA, [("Aruba", "AUA", 4, 20, "T"), ("Curaçao", "CUR", 8, 12, "T")])
add("France", CA, [("Pointe-à-Pitre (Guadeloupe)", "PTP", 5, 12, "T D"), ("Fort-de-France (Martinique)", "FDF", 5, 12, "T D")])
add("Sint Maarten (Netherlands)", CA, [("Philipsburg", "SXM", 2, 15, "T")])
add("United Kingdom", CA, [("Bermuda", "BDA", 8, 12, "T H")])
add("Guatemala", CA, [("Guatemala City", "GUA", 8, 20, "")])
add("El Salvador", CA, [("San Salvador", "SAL", 6, 18, "D")])
add("Honduras", CA, [("Tegucigalpa", "TGU", 4, 10, "")])
add("Nicaragua", CA, [("Managua", "MGA", 5, 10, "")])
add("Costa Rica", CA, [("San José", "SJO", 6, 30, "T")])
add("Panama", CA, [("Panama City", "PTY", 12, 40, "H B")])

add("Brazil", SA, [
 ("São Paulo", "CGH/GRU", 30, 85, "B", "Guarulhos opens 1985"),
 ("Rio de Janeiro", "SDU/GIG", 45, 60, "T C", "Capital until 1960"),
 ("Brasília", "BSB", 0, 40, "C", "City founded 1960"),
 ("Belo Horizonte", "CNF", 10, 40, ""),
 ("Salvador", "SSA", 10, 30, "T"),
 ("Recife", "REC", 12, 30, "T H"),
 ("Fortaleza", "FOR", 6, 30, "T"),
 ("Porto Alegre", "POA", 12, 30, ""),
 ("Manaus", "MAO", 5, 20, ""),
 ("Belém", "BEL", 8, 15, ""),
 ("Natal", "NAT", 5, 15, "T H", "WWII South Atlantic crossing point"),
])
add("Argentina", SA, [
 ("Buenos Aires", "EZE/AEP", 60, 60, "C B T"),
 ("Córdoba", "COR", 12, 20, ""),
 ("Mendoza", "MDZ", 6, 15, "T"),
 ("Bariloche", "BRC", 2, 15, "T S"),
 ("Ushuaia", "USH", 0, 8, "T S"),
])
add("Chile", SA, [("Santiago", "SCL", 20, 50, "C B"), ("Punta Arenas", "PUQ", 3, 5, "")])
add("Peru", SA, [("Lima", "LIM", 15, 45, "C H"), ("Cusco", "CUZ", 2, 25, "T")])
add("Colombia", SA, [("Bogotá", "BOG", 12, 50, "C B"), ("Medellín", "MDE", 8, 35, ""), ("Cali", "CLO", 6, 20, ""), ("Cartagena", "CTG", 4, 25, "T"), ("Barranquilla", "BAQ", 8, 15, "")])
add("Venezuela", SA, [("Caracas", "CCS", 20, 25, "C B", "Oil boom 1950s-70s, decline after 2014"), ("Maracaibo", "MAR", 8, 10, "")])
add("Ecuador", SA, [("Quito", "UIO", 6, 20, "C"), ("Guayaquil", "GYE", 6, 20, "")])
add("Bolivia", SA, [("La Paz", "LPB", 6, 12, "C", "High-altitude airport: performance limits"), ("Santa Cruz", "VVI", 2, 15, "")])
add("Paraguay", SA, [("Asunción", "ASU", 5, 12, "C")])
add("Uruguay", SA, [("Montevideo", "MVD", 15, 18, "C")])
add("Guyana", SA, [("Georgetown", "GEO", 3, 5, "D")])
add("Suriname", SA, [("Paramaribo", "PBM", 3, 5, "D")])

add("United Kingdom", EU, [
 ("London", "LHR/LGW/STN", 100, 100, "B C T H"),
 ("Manchester", "MAN", 30, 50, "B"),
 ("Birmingham", "BHX", 25, 35, ""),
 ("Glasgow", "GLA", 25, 30, ""),
 ("Edinburgh", "EDI", 15, 35, "T C"),
 ("Belfast", "BFS", 12, 20, ""),
 ("Newcastle", "NCL", 12, 20, ""),
 ("Liverpool", "LPL", 15, 18, ""),
 ("Bristol", "BRS", 10, 20, ""),
])
add("Ireland", EU, [("Dublin", "DUB", 15, 50, "C B D"), ("Shannon", "SNN", 5, 8, "H", "Transatlantic refuelling stop"), ("Cork", "ORK", 4, 12, "")])
add("France", EU, [
 ("Paris", "LBG/ORY/CDG", 85, 90, "B C T"),
 ("Nice", "NCE", 15, 45, "T S"),
 ("Marseille", "MRS", 15, 30, "D"),
 ("Lyon", "LYS", 15, 30, "B"),
 ("Toulouse", "TLS", 6, 25, "B"),
 ("Bordeaux", "BOD", 8, 20, ""),
 ("Strasbourg", "SXB", 6, 12, "C"),
])
add("Germany", EU, [
 ("Frankfurt", "FRA", 20, 70, "B H"),
 ("Berlin", "THF/TXL/BER", 40, 60, "C T", "Divided 1945-1990"),
 ("Munich", "MUC", 15, 60, "B T"),
 ("Hamburg", "HAM", 20, 45, "B"),
 ("Düsseldorf", "DUS", 12, 45, "B"),
 ("Cologne", "CGN", 10, 30, "C", "Bonn was West German capital 1949-1990"),
 ("Stuttgart", "STR", 10, 35, "B"),
])
add("Netherlands", EU, [("Amsterdam", "AMS", 40, 70, "B T H")])
add("Belgium", EU, [("Brussels", "BRU", 35, 50, "C B")])
add("Luxembourg", EU, [("Luxembourg", "LUX", 4, 12, "B")])
add("Switzerland", EU, [("Zürich", "ZRH", 25, 50, "B"), ("Geneva", "GVA", 20, 40, "B C T", "UN/international organisations")])
add("Austria", EU, [("Vienna", "VIE", 25, 45, "C T")])
add("Italy", EU, [
 ("Rome", "CIA/FCO", 45, 65, "C T R", "Fiumicino opens 1961"),
 ("Milan", "LIN/MXP", 40, 60, "B"),
 ("Venice", "VCE", 15, 40, "T"),
 ("Naples", "NAP", 15, 30, "T"),
 ("Florence", "FLR", 8, 30, "T"),
 ("Bologna", "BLQ", 6, 20, ""),
 ("Turin", "TRN", 12, 18, "B"),
 ("Palermo", "PMO", 8, 20, "T"),
 ("Catania", "CTA", 5, 20, "T"),
])
add("Spain", EU, [
 ("Madrid", "MAD", 30, 70, "C B H"),
 ("Barcelona", "BCN", 25, 65, "B T"),
 ("Palma de Mallorca", "PMI", 3, 55, "T S", "Package-holiday boom from the 1960s"),
 ("Málaga", "AGP", 3, 45, "T S"),
 ("Alicante", "ALC", 2, 35, "T S"),
 ("Ibiza", "IBZ", 0, 25, "T S", "Airport opens 1958"),
 ("Tenerife", "TFS", 2, 35, "T"),
 ("Gran Canaria", "LPA", 3, 35, "T"),
 ("Valencia", "VLC", 6, 25, ""),
 ("Seville", "SVQ", 8, 25, "T"),
 ("Bilbao", "BIO", 6, 15, ""),
])
add("Portugal", EU, [
 ("Lisbon", "LIS", 20, 50, "C T H", "Neutral wartime gateway; colonial links to Africa/Brazil"),
 ("Porto", "OPO", 6, 30, "T"),
 ("Faro", "FAO", 1, 30, "T S", "Airport opens 1965"),
 ("Funchal (Madeira)", "FNC", 3, 15, "T"),
 ("Santa Maria (Azores)", "SMA", 4, 2, "H", "Transatlantic refuelling stop"),
])
add("Greece", EU, [
 ("Athens", "ATH", 20, 50, "C T"),
 ("Thessaloniki", "SKG", 8, 20, ""),
 ("Heraklion (Crete)", "HER", 2, 30, "T S"),
 ("Rhodes", "RHO", 2, 25, "T S"),
 ("Corfu", "CFU", 1, 20, "T S"),
 ("Santorini", "JTR", 0, 20, "T S"),
 ("Mykonos", "JMK", 0, 15, "T S"),
])
add("Malta", EU, [("Valletta", "MLA", 6, 30, "T")])
add("Cyprus", EU, [("Nicosia", "NIC", 8, 0, "C", "Closed permanently 1974"), ("Larnaca", "LCA", 0, 30, "T", "Opens 1975"), ("Paphos", "PFO", 0, 20, "T S")])
add("Denmark", EU, [("Copenhagen", "CPH", 30, 50, "C H")])
add("Sweden", EU, [("Stockholm", "ARN", 25, 50, "C B"), ("Gothenburg", "GOT", 10, 20, "")])
add("Norway", EU, [("Oslo", "OSL", 15, 40, "C"), ("Bergen", "BGO", 6, 15, "")])
add("Finland", EU, [("Helsinki", "HEL", 10, 35, "C H")])
add("Iceland", EU, [("Reykjavík (Keflavík)", "KEF", 4, 20, "T H", "Transatlantic stop")])

add("Poland", EE, [("Warsaw", "WAW", 20, 45, "C D"), ("Kraków", "KRK", 6, 25, "T D")])
add("Czech Republic", EE, [("Prague", "PRG", 25, 40, "C T")])
add("Hungary", EE, [("Budapest", "BUD", 20, 35, "C T")])
add("Romania", EE, [("Bucharest", "OTP", 15, 30, "C D")])
add("Bulgaria", EE, [("Sofia", "SOF", 8, 20, "C"), ("Varna/Burgas", "VAR", 1, 15, "T S")])
add("Serbia", EE, [("Belgrade", "BEG", 15, 25, "C")])
add("Croatia", EE, [("Zagreb", "ZAG", 8, 20, "C"), ("Split", "SPU", 2, 30, "T S"), ("Dubrovnik", "DBV", 2, 25, "T S")])
add("Slovenia", EE, [("Ljubljana", "LJU", 3, 8, "C")])
add("Bosnia and Herzegovina", EE, [("Sarajevo", "SJJ", 4, 8, "C")])
add("Slovakia", EE, [("Bratislava", "BTS", 4, 10, "C")])
add("Latvia", EE, [("Riga", "RIX", 6, 15, "C H")])
add("Estonia", EE, [("Tallinn", "TLL", 4, 15, "C T")])
add("Lithuania", EE, [("Vilnius", "VNO", 4, 12, "C")])
add("Ukraine", EE, [("Kyiv", "KBP", 15, 15, "C", "Closed from 2022"), ("Odesa", "ODS", 8, 5, "T", "Closed from 2022"), ("Simferopol", "SIP", 3, 0, "T S", "Closed to international flights from 2014")])
add("Belarus", EE, [("Minsk", "MSQ", 8, 10, "C")])
add("Russia", EE, [
 ("Moscow", "VKO/SVO/DME", 40, 60, "C B"),
 ("St. Petersburg", "LED", 20, 40, "T"),
 ("Sochi", "AER", 2, 20, "T S"),
 ("Novosibirsk", "OVB", 4, 20, ""),
 ("Yekaterinburg", "SVX", 5, 20, ""),
 ("Vladivostok", "VVO", 3, 12, ""),
 ("Kaliningrad", "KGD", 2, 8, ""),
])
add("Turkey", EE, [
 ("Istanbul", "IST/SAW", 20, 90, "B T H", "New Istanbul Airport replaces Atatürk 2019"),
 ("Ankara", "ESB", 8, 30, "C"),
 ("Antalya", "AYT", 0, 60, "T S"),
 ("Izmir", "ADB", 6, 25, "T"),
 ("Dalaman", "DLM", 0, 20, "T S"),
 ("Bodrum", "BJV", 0, 15, "T S"),
])
add("Georgia", EE, [("Tbilisi", "TBS", 4, 15, "C T")])
add("Armenia", EE, [("Yerevan", "EVN", 4, 12, "C D")])
add("Azerbaijan", EE, [("Baku", "GYD", 6, 20, "C B")])
add("Kazakhstan", EE, [("Almaty", "ALA", 3, 20, "B"), ("Astana", "NQZ", 0, 15, "C", "Capital from 1997")])
add("Uzbekistan", EE, [("Tashkent", "TAS", 6, 20, "C")])

add("Saudi Arabia", ME, [
 ("Jeddah", "JED", 6, 70, "R H B", "Hajj and Umrah gateway"),
 ("Medina", "MED", 1, 35, "R"),
 ("Riyadh", "RUH", 2, 55, "C B"),
 ("Dammam/Dhahran", "DHA/DMM", 3, 30, "B H", "Dhahran an early oil-company stop"),
])
add("United Arab Emirates", ME, [("Dubai", "DXB", 1, 90, "H B T"), ("Abu Dhabi", "AUH", 0, 55, "C H"), ("Sharjah", "SHJ", 2, 20, "H", "RAF stop in the 1940s")])
add("Qatar", ME, [("Doha", "DOH", 0, 70, "H C")])
add("Bahrain", ME, [("Manama", "BAH", 4, 20, "H", "Early Gulf stop on Europe-Asia routes")])
add("Kuwait", ME, [("Kuwait City", "KWI", 2, 30, "C B")])
add("Oman", ME, [("Muscat", "MCT", 1, 25, "C T")])
add("Israel", ME, [("Tel Aviv", "TLV", 10, 45, "B T R D")])
add("Jordan", ME, [("Amman", "AMM", 3, 25, "C")])
add("Lebanon", ME, [("Beirut", "BEY", 15, 20, "B T H D", "Major hub until 1975 civil war")])
add("Syria", ME, [("Damascus", "DAM", 8, 5, "C")])
add("Iraq", ME, [("Baghdad", "BGW", 10, 15, "C"), ("Basra", "BSR", 5, 8, "H", "Early Imperial Airways stop")])
add("Iran", ME, [("Tehran", "THR/IKA", 12, 25, "C"), ("Mashhad", "MHD", 2, 15, "R"), ("Abadan", "ABD", 3, 3, "H", "Oil town and early stop")])
add("Egypt", ME, [
 ("Cairo", "CAI", 30, 50, "C T H", "Key stop on early Europe-Asia/Africa routes"),
 ("Alexandria", "HBE", 10, 12, ""),
 ("Luxor", "LXR", 3, 10, "T"),
 ("Sharm el-Sheikh", "SSH", 0, 30, "T"),
 ("Hurghada", "HRG", 0, 30, "T"),
])
add("Yemen", ME, [("Aden", "ADE", 6, 3, "H", "British base and stop until 1967")])

add("Morocco", AF, [("Casablanca", "CMN", 12, 35, "B H"), ("Marrakech", "RAK", 2, 30, "T"), ("Tangier", "TNG", 6, 12, "T")])
add("Algeria", AF, [("Algiers", "ALG", 15, 25, "C D")])
add("Tunisia", AF, [("Tunis", "TUN", 8, 20, "C D"), ("Monastir/Djerba", "MIR/DJE", 0, 15, "T S")])
add("Libya", AF, [("Tripoli", "TIP", 5, 8, "C")])
add("Senegal", AF, [("Dakar", "DKR", 10, 18, "C H", "Atlantic crossing point")])
add("Cape Verde", AF, [("Sal", "SID", 1, 8, "T H", "Tech stop for South African flights")])
add("Nigeria", AF, [("Lagos", "LOS", 8, 40, "B D"), ("Abuja", "ABV", 0, 20, "C", "Capital from 1991"), ("Kano", "KAN", 4, 10, "H", "Trans-Saharan stop")])
add("Ghana", AF, [("Accra", "ACC", 5, 22, "C D")])
add("Côte d'Ivoire", AF, [("Abidjan", "ABJ", 4, 22, "B")])
add("Cameroon", AF, [("Douala", "DLA", 3, 10, "")])
add("DR Congo", AF, [("Kinshasa", "FIH", 8, 15, "C")])
add("Angola", AF, [("Luanda", "LAD", 4, 18, "C")])
add("Kenya", AF, [("Nairobi", "NBO", 8, 35, "B T H")])
add("Tanzania", AF, [("Dar es Salaam", "DAR", 4, 15, ""), ("Zanzibar", "ZNZ", 1, 10, "T"), ("Kilimanjaro", "JRO", 0, 10, "T")])
add("Uganda", AF, [("Entebbe/Kampala", "EBB", 3, 12, "")])
add("Rwanda", AF, [("Kigali", "KGL", 0, 12, "C")])
add("Ethiopia", AF, [("Addis Ababa", "ADD", 4, 45, "C H")])
add("Sudan", AF, [("Khartoum", "KRT", 6, 6, "H", "Early stop on London-Johannesburg routes")])
add("South Africa", AF, [("Johannesburg", "JNB", 20, 45, "B H"), ("Cape Town", "CPT", 12, 40, "T"), ("Durban", "DUR", 10, 20, "T")])
add("Zimbabwe", AF, [("Harare", "HRE", 6, 10, "C")])
add("Zambia", AF, [("Lusaka", "LUN", 3, 8, "C")])
add("Mozambique", AF, [("Maputo", "MPM", 4, 8, "C")])
add("Namibia", AF, [("Windhoek", "WDH", 2, 8, "T")])
add("Madagascar", AF, [("Antananarivo", "TNR", 3, 6, "C")])
add("Mauritius", AF, [("Port Louis", "MRU", 3, 20, "T")])
add("Seychelles", AF, [("Mahé", "SEZ", 0, 10, "T", "International airport opens 1971")])
add("France", AF, [("Saint-Denis (Réunion)", "RUN", 3, 12, "T D")])

add("India", SAS, [
 ("Mumbai", "BOM", 25, 75, "B D"),
 ("Delhi", "DEL", 20, 80, "C B"),
 ("Kolkata", "CCU", 25, 35, "B H", "Major stop on early Europe-Asia routes"),
 ("Chennai", "MAA", 12, 40, "B"),
 ("Bengaluru", "BLR", 6, 50, "B"),
 ("Hyderabad", "HYD", 8, 40, "B"),
 ("Ahmedabad", "AMD", 5, 25, "D"),
 ("Goa", "GOI", 1, 25, "T S"),
 ("Kochi", "COK", 3, 25, "D", "Large Gulf expat traffic"),
 ("Thiruvananthapuram", "TRV", 2, 20, "D", "Large Gulf expat traffic"),
 ("Amritsar", "ATQ", 3, 15, "R D", "Golden Temple; UK/Canada diaspora"),
])
add("Pakistan", SAS, [("Karachi", "KHI", 12, 35, "B H", "Major stop on early Europe-Asia routes"), ("Lahore", "LHE", 10, 30, "D"), ("Islamabad", "ISB", 0, 25, "C D", "Capital built in the 1960s")])
add("Bangladesh", SAS, [("Dhaka", "DAC", 4, 35, "C D")])
add("Sri Lanka", SAS, [("Colombo", "CMB", 6, 25, "C T")])
add("Nepal", SAS, [("Kathmandu", "KTM", 1, 12, "T")])
add("Maldives", SAS, [("Malé", "MLE", 0, 25, "T", "Resort tourism from 1972")])
add("Afghanistan", SAS, [("Kabul", "KBL", 2, 3, "C")])

add("Japan", EA, [
 ("Tokyo", "HND/NRT", 30, 95, "B C T", "Narita opens 1978"),
 ("Osaka", "ITM/KIX", 15, 60, "B T", "Kansai opens 1994"),
 ("Nagoya", "NGO", 8, 30, "B"),
 ("Fukuoka", "FUK", 6, 35, ""),
 ("Sapporo", "CTS", 3, 35, "T"),
 ("Okinawa", "OKA", 3, 30, "T"),
])
add("South Korea", EA, [("Seoul", "GMP/ICN", 6, 80, "C B H", "Incheon opens 2001"), ("Busan", "PUS", 3, 35, ""), ("Jeju", "CJU", 0, 35, "T")])
add("North Korea", EA, [("Pyongyang", "FNJ", 2, 1, "C")])
add("China", EA, [
 ("Beijing", "PEK/PKX", 15, 90, "C B"),
 ("Shanghai", "SHA/PVG", 30, 95, "B", "Pudong opens 1999"),
 ("Guangzhou", "CAN", 10, 75, "B"),
 ("Shenzhen", "SZX", 0, 70, "B", "Grows from a village after 1980"),
 ("Chengdu", "CTU", 4, 65, ""),
 ("Chongqing", "CKG", 3, 50, ""),
 ("Hangzhou", "HGH", 3, 50, "B T"),
 ("Xi'an", "XIY", 3, 45, "T"),
 ("Wuhan", "WUH", 6, 40, ""),
 ("Kunming", "KMG", 4, 40, "T"),
 ("Xiamen", "XMN", 2, 35, ""),
 ("Sanya", "SYX", 0, 30, "T"),
 ("Harbin", "HRB", 3, 20, ""),
 ("Urumqi", "URC", 1, 20, ""),
 ("Hong Kong", "HKG", 20, 80, "B T H", "Kai Tak replaced 1998; China from 1997"),
 ("Macau", "MFM", 2, 20, "T"),
])
add("Taiwan", EA, [("Taipei", "TSA/TPE", 6, 55, "B H"), ("Kaohsiung", "KHH", 3, 20, "")])
add("Mongolia", EA, [("Ulaanbaatar", "ULN", 1, 6, "C")])

add("Singapore", SEA, [("Singapore", "SIN", 15, 85, "B H T")])
add("Thailand", SEA, [("Bangkok", "DMK/BKK", 10, 80, "T H C", "Suvarnabhumi opens 2006"), ("Phuket", "HKT", 0, 45, "T"), ("Chiang Mai", "CNX", 1, 25, "T")])
add("Malaysia", SEA, [("Kuala Lumpur", "KUL", 6, 60, "C B H"), ("Penang", "PEN", 4, 20, "T"), ("Kota Kinabalu", "BKI", 1, 15, "T")])
add("Indonesia", SEA, [("Jakarta", "CGK", 15, 65, "C B"), ("Bali (Denpasar)", "DPS", 1, 60, "T"), ("Surabaya", "SUB", 6, 25, ""), ("Medan", "KNO", 3, 15, "")])
add("Philippines", SEA, [("Manila", "MNL", 15, 55, "C D"), ("Cebu", "CEB", 3, 30, "T")])
add("Vietnam", SEA, [("Ho Chi Minh City", "SGN", 8, 55, "B D"), ("Hanoi", "HAN", 4, 45, "C"), ("Da Nang", "DAD", 1, 25, "T")])
add("Cambodia", SEA, [("Phnom Penh", "PNH", 3, 12, "C"), ("Siem Reap", "REP", 0, 10, "T")])
add("Laos", SEA, [("Vientiane", "VTE", 1, 5, "C")])
add("Myanmar", SEA, [("Yangon", "RGN", 8, 10, "H", "Early stop on Europe-Australia routes")])
add("Brunei", SEA, [("Bandar Seri Begawan", "BWN", 2, 6, "C")])

add("Australia", OC, [
 ("Sydney", "SYD", 25, 65, "B T"),
 ("Melbourne", "MEL", 20, 55, "B"),
 ("Brisbane", "BNE", 8, 40, "T"),
 ("Perth", "PER", 6, 35, "B"),
 ("Adelaide", "ADL", 8, 20, ""),
 ("Darwin", "DRW", 3, 10, "H", "First Australian stop on the Kangaroo Route"),
 ("Cairns", "CNS", 1, 20, "T"),
 ("Gold Coast", "OOL", 0, 25, "T"),
])
add("New Zealand", OC, [("Auckland", "AKL", 8, 35, "B T"), ("Wellington", "WLG", 6, 12, "C"), ("Christchurch", "CHC", 4, 15, "T"), ("Queenstown", "ZQN", 0, 12, "T S")])
add("Fiji", OC, [("Nadi", "NAN", 2, 12, "T H", "Early transpacific stop")])
add("France", OC, [("Papeete (Tahiti)", "PPT", 2, 10, "T"), ("Nouméa (New Caledonia)", "NOU", 2, 8, "T")])
add("Papua New Guinea", OC, [("Port Moresby", "POM", 2, 6, "C")])

if __name__ == "__main__":
    R.sort(key=lambda r: (r[0], r[1], -r[5]))
    with open("/home/claude/cities/cities.csv", "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["Region", "Country (modern)", "City", "Airport(s)", "Demand 1945", "Demand 2030", "Draws", "Notes"])
        w.writerows(R)
    print(len(R), "cities;", len({r[1] for r in R}), "countries")
