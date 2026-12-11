/* Rival airlines: real airlines founded when they really were, random startups, and how every AI airline runs itself. */
(function (root) {
  "use strict";
  // [name, two-letter code, year operations start (or earlier), home city id, kind, size 1-5, colour, options]
  // kind: flag (national carrier), legacy (big private network airline), regional, lcc (low-cost), leisure (holiday/charter)
  const REAL = [
    // flying in 1945
    ["Pan American World Airways", "PA", 1927, "LGA", "flag", 5, "#1f6fb7"],
    ["American Airlines", "AA", 1930, "LGA", "legacy", 5, "#b8bec4"],
    ["United Air Lines", "UA", 1931, "MDW", "legacy", 5, "#0b3d91"],
    ["Transcontinental & Western Air", "TW", 1930, "MCI", "legacy", 4, "#b22234"],
    ["Eastern Air Lines", "EA", 1930, "MIA", "legacy", 4, "#2b6cb0"],
    ["Delta Air Lines", "DL", 1929, "ATL", "legacy", 3, "#c01933"],
    ["Northwest Airlines", "NW", 1926, "MSP", "legacy", 3, "#d0202f"],
    ["Braniff Airways", "BN", 1930, "DAL", "legacy", 2, "#1c7fbf"],
    ["Capital Airlines", "CA", 1936, "DCA", "legacy", 2, "#355e3b"],
    ["National Airlines", "NA", 1934, "MIA", "legacy", 2, "#e3a21a"],
    ["Western Air Lines", "WA", 1926, "LAX", "legacy", 2, "#a4161a"],
    ["Continental Airlines", "CO", 1934, "DEN", "legacy", 2, "#b8860b"],
    ["Alaska Airlines", "AS", 1932, "ANC", "regional", 1, "#004b87"],
    ["Hawaiian Airlines", "HA", 1929, "HNL", "regional", 1, "#5b2c86"],
    ["Trans-Canada Air Lines", "TC", 1937, "YUL", "flag", 3, "#d52b1e"],
    ["Canadian Pacific Air Lines", "CP", 1942, "YVR", "legacy", 2, "#e65c00"],
    ["Aeronaves de México", "AM", 1934, "MEX", "legacy", 1, "#0b2343"],
    ["Mexicana", "MX", 1921, "MEX", "flag", 2, "#00843d"],
    ["Cubana", "CU", 1929, "HAV", "flag", 1, "#002a8f"],
    ["Avianca", "AV", 1919, "BOG", "flag", 2, "#d71920"],
    ["Faucett", "CF", 1928, "LIM", "flag", 1, "#1b5e20"],
    ["Varig", "RG", 1927, "POA", "flag", 2, "#003da5"],
    ["Panair do Brasil", "PB", 1930, "SDU", "flag", 2, "#2e7d32"],
    ["LAN Chile", "LA", 1929, "SCL", "flag", 1, "#002d72"],
    ["Pluna", "PU", 1936, "MVD", "flag", 1, "#1565c0"],
    ["British Overseas Airways Corporation", "BO", 1939, "LHR", "flag", 5, "#003a70"],
    ["KLM", "KL", 1919, "AMS", "flag", 4, "#00a1de"],
    ["Air France", "AF", 1933, "LBG", "flag", 4, "#002157"],
    ["Sabena", "SN", 1923, "BRU", "flag", 3, "#1d4f91"],
    ["Swissair", "SR", 1931, "ZRH", "flag", 3, "#e30613"],
    ["Aer Lingus", "EI", 1936, "DUB", "flag", 1, "#00843d"],
    ["Iberia", "IB", 1927, "MAD", "flag", 2, "#d7192d"],
    ["TAP", "TP", 1945, "LIS", "flag", 1, "#c8102e"],
    ["Aero O/Y", "AY", 1923, "HEL", "flag", 1, "#0b1560"],
    ["Flugfélag Íslands", "FI", 1937, "KEF", "flag", 1, "#002f6c"],
    ["LOT Polish Airlines", "LO", 1929, "WAW", "flag", 1, "#11397e"],
    ["Czechoslovak Airlines", "OK", 1923, "PRG", "flag", 1, "#d7141a"],
    ["Aeroflot", "SU", 1932, "VKO", "flag", 5, "#0d3b8c"],
    ["Turkish State Airlines", "TK", 1933, "IST", "flag", 1, "#c8102e"],
    ["Misr Airwork", "MS", 1932, "CAI", "flag", 1, "#00205b"],
    ["Middle East Airlines", "ME", 1945, "BEY", "flag", 1, "#00843d"],
    ["Iraqi Airways", "IA", 1945, "BGW", "flag", 1, "#006747"],
    ["Ethiopian Air Lines", "ET", 1945.9, "ADD", "flag", 1, "#078930"],
    ["South African Airways", "SA", 1934, "JNB", "flag", 2, "#f37021"],
    ["Air India", "AI", 1932, "BOM", "flag", 2, "#c8102e"],
    ["China National Aviation Corporation", "CN", 1929, "SHA", "flag", 2, "#c8102e"],
    ["Philippine Air Lines", "PR", 1941, "MNL", "flag", 1, "#0038a8"],
    ["Qantas Empire Airways", "QF", 1920, "SYD", "flag", 3, "#e40000"],
    ["Australian National Airways", "AN", 1936, "MEL", "legacy", 2, "#13294b"],
    ["Tasman Empire Airways", "TE", 1940, "AKL", "flag", 1, "#00247d"],
    ["LACSA", "LR", 1945.9, "SJO", "flag", 1, "#009639"],
    // founded later
    ["British European Airways", "BE", 1946.0, "LHR", "flag", 3, "#c8102e"],
    ["Cathay Pacific", "CX", 1946.2, "HKG", "legacy", 1, "#006564"],
    ["Maszovlet", "MA", 1946.3, "BUD", "flag", 1, "#d71920"],
    ["Trans Australia Airlines", "TN", 1946.6, "MEL", "flag", 2, "#e57200"],
    ["Scandinavian Airlines System", "SK", 1946.6, "CPH", "flag", 3, "#000f9f"],
    ["Alitalia", "AZ", 1946.7, "CIA", "flag", 2, "#006643"],
    ["Saudi Arabian Airlines", "SV", 1946.8, "JED", "flag", 1, "#00684a"],
    ["East African Airways", "EC", 1946.1, "NBO", "flag", 1, "#b71c1c"],
    ["Air Algérie", "AH", 1947.0, "ALG", "flag", 1, "#d7192d"],
    ["Air Ceylon", "AE", 1947.8, "CMB", "flag", 1, "#00205b"],
    ["JAT Yugoslav Airlines", "JU", 1947.4, "BEG", "flag", 1, "#00205b"],
    ["TABSO", "LZ", 1947.5, "SOF", "flag", 1, "#00966e"],
    ["Malayan Airways", "ML", 1947.4, "SIN", "flag", 1, "#1a5fb4"],
    ["Copa", "CM", 1947.5, "PTY", "flag", 1, "#00335b"],
    ["Piedmont Airlines", "PI", 1948.2, "CLT", "regional", 1, "#1d3f73"],
    ["El Al", "LY", 1948.9, "TLV", "flag", 1, "#003da5"],
    ["Korean National Airlines", "KN", 1948.8, "GMP", "flag", 1, "#00256c"],
    ["Pacific Southwest Airlines", "PS", 1949.4, "SAN", "lcc", 1, "#ff5a1f"],
    ["Allegheny Airlines", "AL", 1949.0, "PIT", "regional", 1, "#14315f"],
    ["Garuda Indonesian Airways", "GA", 1949.9, "CGK", "flag", 1, "#00598e"],
    ["CAAC", "CJ", 1949.9, "PEK", "flag", 2, "#c8102e"],
    ["Aerolíneas Argentinas", "AR", 1950.4, "EZE", "flag", 2, "#1b75bb"],
    ["Gulf Aviation", "GF", 1950.3, "BAH", "flag", 1, "#a6192e"],
    ["Ozark Air Lines", "OZ", 1950.7, "STL", "regional", 1, "#0e7c3a"],
    ["Frontier Airlines", "FL", 1950.5, "DEN", "regional", 1, "#00563f"],
    ["Japan Air Lines", "JL", 1951.6, "HND", "flag", 2, "#c8102e"],
    ["All Nippon Airways", "NH", 1952.9, "HND", "legacy", 1, "#13448f"],
    ["Indian Airlines", "IC", 1953.6, "DEL", "flag", 2, "#e35205"],
    ["Dan-Air", "DA", 1953.5, "LHR", "leisure", 1, "#1f3c88"],
    ["Kuwait Airways", "KU", 1954.3, "KWI", "flag", 1, "#004c97"],
    ["Pakistan International Airlines", "PK", 1955.2, "KHI", "flag", 2, "#006a4e"],
    ["Lufthansa", "LH", 1955.3, "FRA", "flag", 3, "#05164d"],
    ["Condor", "DF", 1955.9, "FRA", "leisure", 1, "#f2a900"],
    ["LTU", "LT", 1955.6, "DUS", "leisure", 1, "#c8102e"],
    ["Austrian Airlines", "OS", 1957.4, "VIE", "flag", 1, "#d71920"],
    ["Royal Air Maroc", "AT", 1957.5, "CMN", "flag", 1, "#c8102e"],
    ["Olympic Airways", "OA", 1957.1, "ATH", "flag", 2, "#003f87"],
    ["Ghana Airways", "GH", 1958.6, "ACC", "flag", 1, "#e8112d"],
    ["Air Inter", "IT", 1958.5, "LBG", "legacy", 2, "#1e3f8a"],
    ["Nigeria Airways", "WT", 1958.8, "LOS", "flag", 1, "#008751"],
    ["Interflug", "IF", 1958.9, "LEJ", "flag", 1, "#00508f"],
    ["China Airlines", "CI", 1959.9, "TSA", "flag", 1, "#c8102e"],
    ["Thai Airways", "TG", 1960.3, "DMK", "flag", 2, "#5c2d91"],
    ["VIASA", "VA", 1960.9, "CCS", "flag", 1, "#f47920"],
    ["Air Afrique", "RK", 1961.3, "ABJ", "flag", 1, "#00843d"],
    ["Britannia Airways", "BY", 1962.0, "LHR", "leisure", 1, "#003a70"],
    ["Iran Air", "IR", 1962.2, "THR", "flag", 1, "#0059a6"],
    ["Royal Jordanian", "RJ", 1963.8, "AMM", "flag", 1, "#a77f2d"],
    ["Laker Airways", "GK", 1966.2, "LHR", "leisure", 1, "#c8102e"],
    ["Korean Air", "KE", 1969.2, "GMP", "flag", 2, "#00a9e0"],
    ["British Caledonian", "BR", 1970.9, "LHR", "legacy", 2, "#0b2a5b"],
    ["Southwest Airlines", "WN", 1971.5, "DAL", "lcc", 1, "#304cb2"],
    ["Singapore Airlines", "SQ", 1972.8, "SIN", "flag", 3, "#f0aa00"],
    ["Malaysian Airline System", "MH", 1972.8, "KUL", "flag", 2, "#c8102e"],
    ["TAM", "JJ", 1976.0, "CGH", "regional", 1, "#d71920"],
    ["Kenya Airways", "KQ", 1977.1, "NBO", "flag", 1, "#b71c1c"],
    ["Air Florida", "QH", 1977.0, "MIA", "lcc", 1, "#00a3e0"],
    ["Midway Airlines", "ML", 1979.8, "MDW", "lcc", 1, "#d62828"],
    ["People Express", "PE", 1981.3, "LGA", "lcc", 1, "#6a1b9a"],
    ["America West Airlines", "HP", 1983.6, "PHX", "legacy", 1, "#1e5aa8"],
    ["Virgin Atlantic", "VS", 1984.5, "LHR", "legacy", 1, "#da0530"],
    ["Ryanair", "FR", 1985.5, "DUB", "lcc", 1, "#073590", { multi: "EU" }],
    ["Emirates", "EK", 1985.8, "DXB", "flag", 1, "#d71921"],
    ["Air China", "CA", 1988.7, "PEK", "flag", 3, "#e60012"],
    ["China Eastern Airlines", "MU", 1988.6, "SHA", "legacy", 2, "#003a8c"],
    ["China Southern Airlines", "CZ", 1988.9, "CAN", "legacy", 2, "#008ccf"],
    ["Asiana Airlines", "OZ", 1988.9, "GMP", "legacy", 1, "#a2a9ad"],
    ["EVA Air", "BR", 1991.6, "TSA", "legacy", 1, "#1f6f3d"],
    ["Transaero", "UN", 1991.1, "VKO", "legacy", 1, "#002f6c"],
    ["Spirit Airlines", "NK", 1992.3, "DTW", "lcc", 1, "#ffec00"],
    ["Jet Airways", "9W", 1993.4, "BOM", "legacy", 1, "#002f6c"],
    ["Hainan Airlines", "HU", 1993.5, "SYX", "legacy", 1, "#c8102e"],
    ["ValuJet", "J7", 1993.9, "ATL", "lcc", 1, "#2e7d32"],
    ["Qatar Airways", "QR", 1994.1, "DOH", "flag", 1, "#5c0632"],
    ["easyJet", "U2", 1995.9, "LHR", "lcc", 1, "#ff6600", { multi: "EU" }],
    ["WestJet", "WS", 1996.1, "YYC", "lcc", 1, "#00a1af"],
    ["Cebu Pacific", "5J", 1996.2, "MNL", "lcc", 1, "#ffc20e"],
    ["JetBlue Airways", "B6", 2000.1, "LGA", "lcc", 1, "#003876"],
    ["Virgin Blue", "DJ", 2000.7, "BNE", "lcc", 1, "#cc0000"],
    ["Gol", "G3", 2001.1, "CGH", "lcc", 1, "#ff6600"],
    ["AirAsia", "AK", 2001.9, "KUL", "lcc", 1, "#e31f26", { multi: "SEA" }],
    ["Norwegian Air Shuttle", "DY", 2002.7, "OSL", "lcc", 1, "#d81939", { multi: "EU" }],
    ["Air Berlin", "AB", 2002.0, "THF", "lcc", 1, "#d71920"],
    ["Air Arabia", "G9", 2003.8, "SHJ", "lcc", 1, "#e0001b"],
    ["Etihad Airways", "EY", 2003.9, "AUH", "flag", 1, "#bd8b13"],
    ["Wizz Air", "W6", 2004.3, "BUD", "lcc", 1, "#c6007e", { multi: "EU" }],
    ["Jetstar", "JQ", 2004.4, "MEL", "lcc", 1, "#ff5115"],
    ["Vueling", "VY", 2004.5, "BCN", "lcc", 1, "#ffcc00"],
    ["Pegasus Airlines", "PC", 2005.0, "IST", "lcc", 1, "#fdc300"],
    ["Spring Airlines", "9C", 2005.6, "SHA", "lcc", 1, "#00a650"],
    ["IndiGo", "6E", 2006.6, "DEL", "lcc", 1, "#001b94"],
    ["Azul", "AD", 2008.9, "VCP", "lcc", 1, "#003399"],
    ["flydubai", "FZ", 2009.5, "DXB", "lcc", 1, "#f26522"],
  ];
  const MULTI_REGION = { EU: ["Western Europe", "Northern Europe", "Southern Europe", "Eastern Europe", "Europe"], SEA: ["Southeast Asia"] };
  const MAX_ACTIVE = 150;
  let E = null;
  const rand = () => Math.random();
  const pick = arr => arr[Math.floor(rand() * arr.length)];
  const clamp = (x, a, b) => Math.max(a, Math.min(b, x));

  // ---------- creating airlines ----------
  const KIND = {
    flag: { fare: 1.08, pay: 1.05, ads: 3, maint: 1.05, catering: 2, reserve: 0.25 },
    legacy: { fare: 1.0, pay: 1.0, ads: 3, maint: 1.0, catering: 2, reserve: 0.2 },
    regional: { fare: 1.02, pay: 0.95, ads: 1, maint: 1.0, catering: 1, reserve: 0.2 },
    lcc: { fare: 0.74, pay: 0.9, ads: 2, maint: 0.95, catering: 1, reserve: 0.15 },
    leisure: { fare: 0.82, pay: 0.92, ads: 1, maint: 0.95, catering: 1, reserve: 0.15 },
  };
  function typesFor(st, al, kind, yf, maxSeats) {
    return E.aircraft.filter(a => yf >= a.entry - 0.01 && yf <= Math.min(a.end, 2026) + 15 && E.blocAllows(al, a.id, st.turn).ok && (!maxSeats || a.seats <= maxSeats))
      .filter(a => kind === "regional" ? a.seats <= 110 : kind === "lcc" ? a.cat === "NB" || a.cat === "P" || a.cat === "TP" : true);
  }
  // pick a sensible aircraft type for an airline at this time
  function chooseType(st, al, wantRange, newOnly) {
    const yf = E.yearFrac(st.turn), kind = al.kind;
    let list = typesFor(st, al, kind, yf).filter(a => a.range >= wantRange * 0.9);
    if (newOnly) list = list.filter(a => E.orderable(al, a.id, st.turn).ok || E.leaseOffer(st, al, a.id));
    if (!list.length) return null;
    // favour modern, widely built types; flag carriers like bigger, regionals smaller, LCCs one narrowbody family
    const score = a => {
      let s = Math.log(a.built + 10) + 0.08 * (a.entry - yf) + (yf - a.entry < 0 ? -5 : 0);
      if (kind === "flag") s += a.seats / 120; if (kind === "regional") s -= a.seats / 60; if (kind === "lcc") s += a.cat === "NB" ? 2 : 0;
      if (al.fleet.some(p => p.type === a.id)) s += 1.5; // stick with what you fly
      return s + rand() * 1.2;
    };
    list.sort((x, y) => score(y) - score(x));
    return list[0];
  }
  function giveAircraft(st, al, n, startOfGame) {
    const yf = E.yearFrac(st.turn);
    for (let i = 0; i < n; i++) {
      const need = al.kind === "flag" && i % 3 === 0 ? 3500 : al.kind === "regional" ? 600 : 1500;
      let a = null;
      if (startOfGame && yf < 1950) {
        const sur = E.aircraft.filter(x => (x.market === "X" || x.id.includes("C-54")) && E.blocAllows(al, x.id, st.turn).ok);
        a = (al.kind === "flag" && i % 3 === 0 && sur.find(x => x.id.includes("C-54"))) || sur.find(x => x.id.includes("DC-3")) || sur[0];
      }
      a = a || chooseType(st, al, need) || chooseType(st, al, 0);
      if (!a) return;
      const age = startOfGame ? (yf < 1950 ? 1 + Math.floor(rand() * 4) : Math.floor(rand() * 10)) : 0;
      E.addPlane(st, al, { type: a.id, cfg: E.defaultCfg(a.id, Math.max(a.entry, yf - age), al.kind === "lcc" ? "lcc" : null), built: yf - age, owned: true, value: E.newPrice(a.id), cond: 95 - age * 2 });
    }
  }
  function spawn(st, spec, real) {
    const yf = E.yearFrac(st.turn);
    const al = E.newAirline(st, Object.assign({ cash: 0, ai: { next: st.turn + 2 + Math.floor(rand() * 6), fareF: 1, multi: null, ambition: 0.7 + rand() * 0.6 } }, spec));
    const K = KIND[al.kind] || KIND.legacy;
    al.livery = al.livery || { fuselage: "#f4f4f0", tail: spec.color || "#335577", stripe: spec.color || "#335577", engine: "#c3ced4", style: pick(["classic", "bands", "swoosh", "plain"]), logo: pick(["star", "bird", "globe", "wings", "initials"]), logoColor: "#ffffff", initials: (al.code || "").slice(0, 2) };
    al.staff.pay = { pilots: K.pay, cabin: K.pay, mechanics: K.pay, ground: K.pay, office: K.pay };
    al.maint = K.maint; al.adLevel = K.ads; al.prog.catering = K.catering; al.ai.fareF = K.fare * (0.97 + rand() * 0.06);
    al.brand = real ? clamp(8 + (spec.size || 1) * 6 + (st.turn === 0 ? 10 : 0), 5, 50) : 3;
    al.history = [];
    E.airport(st, al.home);
    const size = spec.size || 1;
    const nPlanes = real ? [0, 3, 6, 12, 22, 34][size] : 2 + Math.floor(rand() * 4);
    al.cash = (real ? [0, 7, 16, 36, 72, 125][size] * 1e6 : spec.capital) * E.wageFactor(al, yf) / 0.55;
    giveAircraft(st, al, nPlanes, st.turn <= 1 || !real || yf < 1950);
    const cache = {};
    const nRoutes = Math.max(1, Math.round(nPlanes * (al.kind === "flag" ? 0.9 : 1.2)));
    for (let i = 0; i < nRoutes; i++) openRoute(st, al, cache);
    if (real && spec.year < E.yearFrac(st.turn) - 1) al.routes.forEach(r => r.opened = st.turn - 40); // established before the game
    E.addNews(st, `${al.name} ${st.turn <= 1 && real ? "is flying from" : "starts flying from"} ${E.CI[al.home].name}.`, real ? "info" : "info", al.id);
    return al;
  }

  // ---------- route choice ----------
  function fleetRange(al) { return Math.max(0, ...al.fleet.map(p => E.ACI[p.type].range)); }
  function freePlanes(st, al, base, pt) {
    const out = [];
    for (const p of al.fleet) {
      if (p.base && p.base !== base) continue;
      const hrs = (pt[p.id] || []).reduce((s, t) => s + 2 * t.blk / 60, 0);
      if (hrs < 70) out.push([p, hrs]);
    }
    return out.sort((x, y) => x[1] - y[1]).map(x => x[0]);
  }
  function openRoute(st, al, cache = {}) {
    const yf = E.yearFrac(st.turn), turn = st.turn, idx = E.pairIndex(st);
    const bases = Object.keys(al.hubs); if (!bases.length) return false;
    const h = rand() < 0.7 ? al.home : pick(bases);
    const pt = E.planeTrips(st, al), free = freePlanes(st, al, h, pt);
    if (!free.length) return false;
    const R = Math.max(...free.map(p => E.ACI[p.type].range));
    const have = new Set(al.routes.map(r => E.pairKey(r.a, r.b)));
    const hc = E.CI[h], nat = E.nationality(al, yf);
    const cands = [];
    for (const c of E.cities) {
      if (c.id === h || have.has(E.pairKey(h, c.id))) continue;
      const d = E.dist(h, c.id); if (d < 150 || d > R) continue;
      if (E.cityS(c.id, yf) <= 0 || !E.canServe(al, c.id, turn).ok) continue;
      const mk = E.market(h, c.id, turn); if (mk.Q < (al.routes.length < 3 ? 0.8 : 3)) continue;
      const domestic = E.sovereign(c.id, yf) === nat;
      let s = mk.Q;
      if (al.kind === "regional") s *= (domestic ? 1.5 : 0.3) * (d < 1200 ? 1.3 : 0.3);
      if (al.kind === "lcc") s *= (d < 2500 ? 1.3 : 0.2) * (1 + (mk.tourShare || 0));
      if (al.kind === "leisure") s *= 0.4 + 2.5 * (mk.tourShare || 0);
      if (al.kind === "flag") s *= domestic ? 0.7 : 1.5;
      const comp = (idx.get(E.pairKey(h, c.id)) || []).length;
      s /= 1 + 0.7 * comp;
      if (!al.offices.includes(c.id)) s *= 0.85;
      cands.push([c.id, s, mk]);
    }
    if (!cands.length) return false;
    cands.sort((a, b) => b[1] - a[1]);
    const top = cands.slice(0, 8), tot = top.reduce((s, x) => s + x[1], 0);
    let r0 = rand() * tot, choice = top[0];
    for (const x of top) { r0 -= x[1]; if (r0 <= 0) { choice = x; break; } }
    const [dest, , mk] = choice;
    if (!al.offices.includes(dest)) { const cost = E.officeCost(st, al, dest); if (al.cash < cost * 2) return false; }
    const d = E.dist(h, dest);
    const planes = free.filter(p => E.ACI[p.type].range >= d && E.canUseAirport(st, h, p.type).ok && E.canUseAirport(st, dest, p.type).ok);
    if (!planes.length) return false;
    planes.sort((x, y) => E.cfgSeats(x.cfg) - E.cfgSeats(y.cfg)); // thin markets get the smallest aircraft
    const seats = E.cfgSeats(planes[0].cfg);
    // aim for a fair share of what's left once the airlines already there are counted
    const comp = (E.pairIndex(st).get(E.pairKey(h, dest)) || []).length;
    const want = mk.Q / 7 * (al.kind === "lcc" ? 0.3 : 0.22) * al.ai.ambition / seats / (1 + 0.8 * comp);
    const perDay = clamp(Math.round(want), 1, 3);
    const def = E.defaultFares(d, yf), f = al.ai.fareF;
    const r = { a: h, b: dest, stops: [], fares: { F: def.F * f, J: def.J * f, Y: def.Y * f }, flights: [] };
    const days = want < 0.12 ? [1, 0, 0, 1, 0, 0, 0] : want < 0.35 ? [1, 0, 0, 1, 0, 1, 0] : want < 0.7 ? [1, 0, 1, 0, 1, 0, 1] : [1, 1, 1, 1, 1, 1, 1];
    if (al.routes.length >= 3 && want < 0.15) return false;
    E.autoSchedule(st, al, r, perDay, planes, days, cache);
    if (!r.flights.length) return false;
    const err = E.act.saveRoute(st, al, r, { openOffices: true, trusted: true });
    if (err) cache.use = null; // autoSchedule already counted these departures
    return !err;
  }

  // ---------- the regular review ----------
  function review(st, al, shared) {
    const yf = E.yearFrac(st.turn), last = al.last || { routes: {} }, K = KIND[al.kind] || KIND.legacy;
    // route performance memory
    for (const r of al.routes) { const x = last.routes[r.id]; if (!x || x.suspended) continue; r.ema = r.ema === undefined ? x.profit : 0.6 * r.ema + 0.4 * x.profit; r.lfm = r.lfm === undefined ? x.lf : 0.6 * r.lfm + 0.4 * x.lf; }
    // close losers that have had time to grow
    for (const r of [...al.routes]) {
      const age = st.turn - (r.opened || 0);
      if ((age > 22 && r.ema < 0 && r.lfm < 0.5 && rand() < 0.7) || (age > 10 && r.lfm < 0.25)) { E.act.closeRoute(st, al, r.id); continue; }
      if (r.lfm < 0.38 && r.flights.length > 1 && age > 12) { r.flights.pop(); continue; }
      // fares: follow the load factor, and answer undercutting
      if (r.lfm > 0.92 && rand() < 0.5) for (const k of ["F", "J", "Y"]) r.fares[k] *= 1.03;
      else if (r.lfm < 0.55 && age > 10) for (const k of ["F", "J", "Y"]) r.fares[k] *= 0.96;
      const others = (E.pairIndex(st).get(E.pairKey(r.a, r.b)) || []).filter(o => o.al !== al);
      if (others.length && rand() < 0.5) { const low = Math.min(...others.map(o => o.r.fares.Y)); if (low < r.fares.Y * 0.88 && r.lfm < 0.7) r.fares.Y = Math.max(low * 1.02, r.fares.Y * 0.92); }
      const def = E.defaultFares(E.dist(r.a, r.b), yf);
      // before deregulation fares were set by governments and IATA, so nobody started a price war
      const dereg = E.dereg(al, yf);
      for (const k of ["F", "J", "Y"]) r.fares[k] = clamp(r.fares[k], def[k] * (dereg ? 0.55 : 0.9), def[k] * 1.5);
    }
    // routes that politics has closed just tie up aircraft
    for (const r of al.routes.filter(x => x.suspended)) E.act.closeRoute(st, al, r.id);
    // losing money: cut the worst routes harder and stop growing for a while
    const lossYr = al.history.slice(-13).reduce((s, h) => s + h.profit, 0) < 0 && al.history.length >= 13;
    if (lossYr && al.fleet.length >= 10 && (al.cash < 0 || (al.ai.shrink && st.turn < al.ai.shrink))) {
      const L = al.last && al.last.routes || {};
      const worst = al.routes.filter(r => L[r.id] && L[r.id].profit < 0).sort((a, b) => L[a.id].profit - L[b.id].profit).slice(0, Math.max(1, Math.round(al.routes.length * 0.15)));
      for (const r of worst) E.act.closeRoute(st, al, r.id);
    }
    // grow busy routes
    const cache = shared || {};
    for (const r of al.routes) if (r.lfm > 0.85 && rand() < 0.6) { const pt = E.planeTrips(st, al), free = freePlanes(st, al, r.a, pt).filter(p => E.ACI[p.type].range >= E.routeDist(r)); if (free.length) E.autoSchedule(st, al, r, 1, free, [1, 1, 1, 1, 1, 1, 1], cache); }
    // aircraft that sit around most of the week fly more often on routes that are filling up
    {
      const pt = E.planeTrips(st, al), L = al.last && al.last.routes || {};
      for (const p of al.fleet) {
        const hrs = (pt[p.id] || []).reduce((s, t) => s + 2 * t.blk / 60, 0); if (!hrs || hrs > 30) continue;
        const mine = al.routes.filter(r => r.flights.some(f => f.plane === p.id) && L[r.id] && L[r.id].lf > 0.72);
        for (const r of mine.slice(0, 1)) E.autoSchedule(st, al, r, 1, [p], [1, 1, 1, 1, 1, 1, 1], cache);
      }
    }
    // newly delivered aircraft take over the schedules of the oldest ones, which are sold
    {
      const fresh = E.idlePlanes(st, al).filter(p => yf - p.built < 4).sort((a, b) => b.built - a.built);
      let n = 0;
      for (const nw of fresh) {
        if (n >= 3) break;
        const busy = al.fleet.filter(p => !E.idlePlanes(st, al).includes(p) && (yf - p.built > 15 || yf - E.ACI[p.type].entry > 20) && E.ACI[nw.type].range >= E.ACI[p.type].range * 0.8).sort((a, b) => a.built - b.built);
        for (const old of busy.slice(0, 4)) { if (!E.act.replacePlane(st, al, old.id, nw.id, true)) { n++; break; } }
      }
    }
    // use idle aircraft
    let idle = al.fleet.filter(p => !al.routes.some(r => r.flights.some(f => f.plane === p.id)));
    for (let i = 0; i < Math.min(3, idle.length); i++) openRoute(st, al, cache);
    // fleet: grow if things go well, retire old aircraft
    const profitYr = al.history.slice(-13).reduce((s, h) => s + h.profit, 0), avgLF = al.last && al.last.lf || 0;
    idle = al.fleet.filter(p => !al.routes.some(r => r.flights.some(f => f.plane === p.id)));
    const rev = al.history.slice(-13).reduce((s, h) => s + h.revenue, 0) * 2;
    const reserve = Math.max(2e6, rev * K.reserve);
    const small = al.fleet.length < 8;
    if (!idle.length && al.cash > reserve * (small ? 0.5 : 1) && (profitYr > 0 || al.history.length < 13 || small) && avgLF > (small ? 0.55 : 0.6) && al.orders.length < 3) acquire(st, al, Math.max(small ? 2 : 1, Math.round(al.fleet.length * 0.12 * al.ai.ambition)));
    // modernise: rich airlines replace old types with new ones (deliveries then take over the old aircraft's flights)
    const oldies = al.fleet.filter(p => yf - p.built > 15 || yf - E.ACI[p.type].entry > 20).length;
    if (al.cash > 4 * reserve && al.orders.length < 2 && al.fleet.length >= 6 && oldies > al.fleet.length * 0.2 && rand() < 0.6) acquire(st, al, Math.ceil(Math.min(oldies, al.fleet.length * 0.15)), true);
    for (const p of al.fleet) { const age = yf - p.built, a = E.ACI[p.type]; if ((age > 26 || (yf > a.end + 10 && age > 16)) && al.cash > reserve && rand() < 0.3) { acquire(st, al, 1); E.act.sell(st, al, p.id); break; } }
    if (idle.length > 2 && al.cash < reserve && al.fleet.length >= 6) for (const p of idle.slice(0, idle.length - 1)) E.act.sell(st, al, p.id);
    // money
    if (al.cash < reserve * 0.5) { const b = E.banks(st, al).filter(x => x.availNom > 1).sort((x, y) => x.rate - y.rate)[0]; if (b) E.act.borrow(st, al, b.name, b.availNom * 0.5); }
    // staff: keep people roughly happy
    for (const k of E.PAY_KEYS) { if (al.staff.morale[k] < 40) al.staff.pay[k] = Math.min(1.4, al.staff.pay[k] + 0.05); else if (al.staff.morale[k] > 80 && profitYr < 0) al.staff.pay[k] = Math.max(0.8, al.staff.pay[k] - 0.03); }
    al.adLevel = al.fleet.length < 8 ? Math.min(K.ads, 2) : al.cash > reserve ? K.ads : Math.max(0, K.ads - 2);
    if (yf >= 1981 && (al.kind === "flag" || al.kind === "legacy") && !al.prog.ffp && rand() < 0.2) al.prog.ffp = true;
    // a second hub or a base abroad for multi-country low-cost airlines
    const fromHome = al.routes.filter(r => r.a === al.home).length;
    if (fromHome > 18 && Object.keys(al.hubs).length < 4 && al.cash > reserve * 2 && rand() < 0.3) {
      const counts = {}; al.routes.forEach(r => counts[r.b] = (counts[r.b] || 0) + 1);
      let c = Object.entries(counts).filter(([id]) => !al.hubs[id]).sort((a, b) => E.cityS(b[0], yf) - E.cityS(a[0], yf))[0];
      if (al.ai.multi && (yf >= 1997 || al.ai.multi === "SEA")) {
        const reg = MULTI_REGION[al.ai.multi];
        const abroad = E.cities.filter(x => reg.includes(x.region) && !al.hubs[x.id] && E.canServe(al, x.id, st.turn).ok && E.sovereign(x.id, yf) !== E.nationality(al, yf)).sort((a, b) => E.cityS(b.id, yf) - E.cityS(a.id, yf)).slice(0, 25);
        if (abroad.length) c = [pick(abroad).id];
      }
      if (c) E.act.setHub(st, al, c[0], "focus");
    }
    // buy a struggling airline from home now and then
    if (al.cash > 3 * reserve && rand() < 0.05) {
      const t = st.airlines.find(x => x !== al && !x.player && x.status === "active" && E.distressed(st, x) && E.nationality(x, yf) === E.nationality(al, yf) && !x.owner);
      if (t && al.cash > 1.5 * E.price(st, t)) E.act.buyAirline(st, al, t, "merge");
    }
  }
  function acquire(st, al, n, renew = false) {
    const yf = E.yearFrac(st.turn), range = fleetRange(al) || 1500;
    if (renew) { const t = chooseType(st, al, Math.min(range, al.kind === "flag" ? 6000 : 3000), true); if (!t || !E.orderable(al, t.id, st.turn).ok) return; }
    const a = chooseType(st, al, Math.min(range, al.kind === "flag" ? 6000 : 3000), true); if (!a) return;
    const cfg = E.defaultCfg(a.id, yf, al.kind === "lcc" ? "lcc" : null);
    if ((al.kind === "lcc" || al.kind === "leisure" || !al.real) && E.leaseOffer(st, al, a.id)) { E.act.lease(st, al, a.id, cfg, 8, n); return; }
    if (E.orderable(al, a.id, st.turn).ok && al.cash > E.newPrice(a.id) * n * 0.3) { E.act.order(st, al, a.id, cfg, n, "pdp"); return; }
    // otherwise used
    for (const L of st.used.filter(x => E.blocAllows(al, x.type, st.turn).ok && E.ACI[x.type].range >= 800).slice(0, n)) E.act.buyUsed(st, al, L.id);
  }

  // ---------- startups ----------
  const WORDS = ["Atlantic", "Pacific", "Continental", "Coastal", "Sky", "Blue", "Star", "Sun", "Northern", "Southern", "Eastern", "Western", "Global", "Royal", "Air", "Jet", "Trans", "Inter", "Metro", "Horizon", "Summit", "Orion", "Falcon", "Eagle", "Comet", "Crown", "Silver", "Golden"];
  const SUFFIX = ["Airways", "Airlines", "Air", "Express", "Aviation", "Air Lines", "Jet"];
  function startupName(city) {
    const r = rand();
    if (r < 0.45) return `${city.name.split(/[ (\/]/)[0]} ${pick(SUFFIX)}`;
    if (r < 0.8) return `${pick(WORDS)} ${pick(SUFFIX)}`;
    return `${pick(WORDS)}${pick(["air", "jet", "link", "wings"])}`;
  }
  function startupRate(yf) {
    if (yf < 1950) return 0.08; if (yf < 1978) return 0.035; if (yf < 1990) return 0.16; if (yf < 1997) return 0.1; if (yf < 2012) return 0.2; return 0.1;
  }
  function spawnStartup(st) {
    const yf = E.yearFrac(st.turn);
    const pool = E.cities.filter(c => E.cityS(c.id, yf) > 4);
    const weight = c => { let w = E.cityS(c.id, yf); const reg = c.region || "";
      if (yf >= 1978 && yf < 1992 && c.country === "United States") w *= 3;
      if (yf >= 1997 && yf < 2012 && /Europe/.test(reg)) w *= 2.5;
      if (yf >= 2001 && yf < 2016 && /Asia/.test(reg)) w *= 2.5;
      return w; };
    const tot = pool.reduce((s, c) => s + weight(c), 0); let r = rand() * tot, home = pool[0];
    for (const c of pool) { r -= weight(c); if (r <= 0) { home = c; break; } }
    const probe = { home: home.id };
    const bloc = E.airlineBloc(probe, yf);
    if ((bloc === "S" || bloc === "C") && yf < 1991) return; // no private airlines in planned economies
    const kind = yf >= 1978 ? pick(["lcc", "lcc", "regional", "leisure", "legacy"]) : pick(["regional", "regional", "leisure", "legacy"]);
    const capital = clamp(Math.exp(Math.log(13e6) + (rand() - 0.5) * 2.2), 2.5e6, 120e6);
    const name = startupName(home);
    if (st.airlines.some(a => a.name === name)) return;
    spawn(st, { name, code: name.replace(/[^A-Z]/g, "").slice(0, 2) || "XX", home: home.id, kind, color: `hsl(${Math.floor(rand() * 360)},55%,38%)`, capital }, false);
  }

  // ---------- public ----------
  const Rivals = {
    REAL,
    start(st, engine) {
      E = engine;
      const yf = E.yearFrac(st.turn);
      for (const s of REAL) if (s[2] <= yf + 0.01) this.found(st, s);
      for (const al of st.airlines) if (!al.player) al.ai.next = st.turn + 1 + Math.floor(rand() * 6);
    },
    found(st, s) {
      const [name, code, year, home, kind, size, color, opt = {}] = s;
      st.spawned = st.spawned || {};
      if (st.spawned[name] || !E.CI[home]) { st.spawned[name] = 1; return; }
      st.spawned[name] = 1;
      const al = spawn(st, { name, code, home, kind, size, color, real: true, year }, true);
      if (opt.multi) al.ai.multi = opt.multi;
    },
    tick(st, engine) {
      st._revCache = null;
      E = engine;
      const yf = E.yearFrac(st.turn);
      for (const s of REAL) if (!st.spawned[s[0]] && s[2] <= yf) this.found(st, s);
      const active = st.airlines.filter(a => !a.player && a.status === "active");
      if (active.length < MAX_ACTIVE && rand() < startupRate(yf)) spawnStartup(st);
      for (const al of active) {
        if (al.ai && al.ai.next <= st.turn && !al.ownerControlled) { try { review(st, al, st._revCache || (st._revCache = {})); } catch (e) { if (typeof console !== "undefined") console.error("rival", al.name, e); } al.ai.next = st.turn + 5 + Math.floor(rand() * 4); }
        if (al.bankruptUntil && st.turn >= al.bankruptUntil) { if (al.cash < 0) { E.addNews(st, `${al.name} has shut down. Its aircraft are being sold off.`, "bad", al.id); E.liquidate(st, al); } else { al.bankruptUntil = null; al.negRun = 0; } }
      }
      // old leftovers out of memory
      for (const al of st.airlines) if ((al.status === "gone" || al.status === "merged") && st.turn - (al.ended || 0) > 260) { al.history = []; al.last = null; }
    },
    failing(st, engine, al) {
      E = engine;
      if (al.bankruptUntil) return;
      const yf = E.yearFrac(st.turn);
      // pre-deregulation: a failing private airline is usually folded into a healthy one from the same country
      if (!E.dereg(al, yf) && al.kind !== "flag" && rand() < 0.6) {
        const nat = E.nationality(al, yf);
        const buyer = E.active(st).filter(x => x !== al && !x.player && !x.owner && x.kind !== "lcc" && E.nationality(x, yf) === nat && x.cash > Math.max(0, E.price(st, al)) && x.history.slice(-13).reduce((s, h) => s + h.profit, 0) > 0).sort((a, b) => b.fleet.length - a.fleet.length)[0];
        if (buyer) { buyer.cash -= Math.max(0, E.price(st, al)); E.ledger(buyer, "acquisitions", -Math.max(0, E.price(st, al))); E.merge(st, buyer, al); E.addNews(st, `${al.name}, deep in debt, merges into ${buyer.name}.`, "info", buyer.id); return; }
      }
      if (al.kind === "flag" && (yf < 1990 || al.bailouts < 3)) {
        const rev = al.history.slice(-26).reduce((s, h) => s + h.revenue, 0);
        const aid = Math.max(5e6 * E.wageFactor(al, yf), 0.3 * rev) - Math.min(0, al.cash);
        al.cash += aid; E.ledger(al, "bailout", aid); al.bailouts++; al.negRun = 0; al.brand = Math.max(0, al.brand - 3);
        E.addNews(st, `The government rescues ${al.name} with fresh money.`, "bad", al.id);
        return;
      }
      // private airlines can go back to their investors before they go under
      const recapMax = al.real ? 2 : 1;
      if ((al.recaps || 0) < recapMax && rand() < (al.real ? 0.8 : 0.45)) {
        const rev = al.history.slice(-26).reduce((s, h) => s + h.revenue, 0);
        const aid = Math.max(4e6 * E.wageFactor(al, yf), 0.25 * rev) - Math.min(0, al.cash);
        al.cash += aid; E.ledger(al, "bailout", aid); al.recaps = (al.recaps || 0) + 1; al.negRun = 0;
        al.ai.shrink = st.turn + 26;
        E.addNews(st, `${al.name} raises new money from its investors after heavy losses.`, "bad", al.id);
        return;
      }
      al.bankruptUntil = st.turn + 8; al.negRun = 0;
      E.addNews(st, `${al.name} is bankrupt and up for sale. It shuts down in about four months unless someone buys it.`, "bad", al.id);
    },
  };
  root.Rivals = Rivals;
})(typeof window !== "undefined" ? window : globalThis);
