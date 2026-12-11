/* Simulation engine: demand, passenger choice, connections, cargo and mail, shared aircraft time, costs, finance, events.
   All money inside the engine is in 2025 US dollars ("base dollars"); the UI converts to the dollars of the year. */
(function (root) {
  "use strict";
  const W = root.WORLD;
  const E = {};
  let C = [], CI = {}, AC = [], ACI = {};
  const DAY = 86400000, T0 = Date.UTC(1945, 0, 1), TURN_DAYS = 14;
  const END_TURN = Math.floor((Date.UTC(2031, 0, 1) - T0) / DAY / TURN_DAYS);

  // ---------- helpers ----------
  const clamp = (x, a, b) => Math.max(a, Math.min(b, x));
  function interp(table, y) {
    if (table._ly === y) return table._lv;
    const v = interp0(table, y);
    if (!("_ly" in table)) { Object.defineProperty(table, "_ly", { value: y, writable: true }); Object.defineProperty(table, "_lv", { value: v, writable: true }); }
    else { table._ly = y; table._lv = v; }
    return v;
  }
  function interp0(table, y) {
    const ks = table._k || (Object.defineProperty(table, "_k", { value: Object.keys(table).map(Number).sort((a, b) => a - b) }), table._k);
    if (y <= ks[0]) return table[ks[0]];
    if (y >= ks[ks.length - 1]) return table[ks[ks.length - 1]];
    for (let i = 0; i < ks.length - 1; i++) {
      const a = ks[i], b = ks[i + 1];
      if (y >= a && y <= b) return table[a] + (table[b] - table[a]) * (y - a) / (b - a);
    }
  }
  E.interp = interp;
  // when a country's airline market was deregulated (fare wars and open entry from then on)
  const DEREG = { "United States": 1978.8, "Canada": 1988, "Australia": 1990.8, "United Kingdom": 1993, "New Zealand": 1983, "Chile": 1979, "Japan": 2000, "India": 1994, "Brazil": 2001, "China": 2005, "Mexico": 1991 };
  E.dereg = (al, yf) => { const n = E.nationality(al, yf); if (DEREG[n] !== undefined) return yf >= DEREG[n]; const reg = (CI[al.home] || {}).region || ""; return yf >= (reg === "Western Europe" ? 1997.3 : reg === "Southeast Asia" ? 2002 : 1995); };
  const TBL0 = { 1945: 0.3, 1970: 0.6, 1990: 1, 2030: 1 };
  const TBL1 = { 1945: 0.25, 1970: 0.45, 1990: 0.6, 2010: 0.7, 2030: 0.7 };
  const TBL2 = { 1979: 0.2, 1995: 0.7, 2005: 1, 2030: 1 };
  const TBL3 = { 1945: 1, 1955: 1.3, 1970: 1.6, 1990: 1, 2010: 0.5, 2025: 0.4, 2030: 0.4 };
  const TBL4 = { 1945: 0.05, 1960: 0.15, 1970: 0.35, 1980: 0.5, 1990: 0.7, 2000: 0.9, 2010: 1, 2030: 1 };
  const TBL5 = { 1945: 3, 1970: 1.5, 2000: 1, 2030: 0.6 };
  E.dateOf = turn => new Date(T0 + turn * TURN_DAYS * DAY);
  E.yearFrac = turn => { const d = E.dateOf(turn); const y = d.getUTCFullYear(); return y + (d - Date.UTC(y, 0, 1)) / (365.25 * DAY); };
  E.turnOfDate = s => Math.floor((Date.parse(s) - T0) / DAY / TURN_DAYS);
  E.END_TURN = END_TURN;
  const cpi = yf => { const y = Math.floor(yf); const a = W.CPI[clamp(y, 1945, 2031)], b = W.CPI[clamp(y + 1, 1945, 2031)]; return a + (b - a) * (yf - y); };
  E.nominal = (base, yf) => base * cpi(yf) / W.CPI[2025];
  E.toBase = (nom, yf) => nom * W.CPI[2025] / cpi(yf);
  E.inflation = yf => { const y = clamp(Math.floor(yf), 1946, 2031); return W.CPI[y] / W.CPI[y - 1] - 1; };
  function fuelBase(yf) { // base $ per gallon
    const nomYf = Math.min(yf, 2026.99);
    const nom = interp(W.FUEL, nomYf);
    return nom * W.CPI[2025] / cpi(nomYf);
  }
  E.fuelBase = fuelBase;
  const usGdp = yf => interp(W.US_GDP_PC, yf);
  const wageEra = yf => Math.pow(usGdp(yf) / W.US_GDP_PC[2025], 0.4);
  let seed = 1;
  function rng() { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }
  const R = 6371;
  const distCache = new Map();
  function dist(a, b) {
    if (a === b) return 0;
    const k = a < b ? a + b : b + a;
    let d = distCache.get(k);
    if (d !== undefined) return d;
    const A = CI[a], B = CI[b], p = Math.PI / 180;
    const h = Math.sin((B.lat - A.lat) * p / 2) ** 2 + Math.cos(A.lat * p) * Math.cos(B.lat * p) * Math.sin((B.lon - A.lon) * p / 2) ** 2;
    d = 2 * R * Math.asin(Math.sqrt(h));
    distCache.set(k, d);
    return d;
  }
  E.dist = dist;

  // ---------- init ----------
  E.init = function (data) {
    C = data.cities; AC = data.aircraft;
    C.forEach(c => { CI[c.id] = c; c.isCapital = /\bC\b/.test(c.draws); c.isTech = /\bH\b/.test(c.draws); });
    AC.forEach(a => { ACI[a.id] = a; if (a.end === "In production") a.end = 2031; });
    E.cities = C; E.CI = CI; E.aircraft = AC; E.ACI = ACI;
    E.diaspora = {};
    W.DIASPORA.forEach(([a, b, y, s]) => { (E.diaspora[a] = E.diaspora[a] || []).push([b, y, s]); (E.diaspora[b] = E.diaspora[b] || []).push([a, y, s]); });
    W.EVENTS.forEach(e => { e.t0 = E.turnOfDate(e.start); e.t1 = E.turnOfDate(e.end); if (e.b === "WEST_2022") e.b = W.WEST_2022; });
    E.scheduled = W.SCHEDULED.map(([title, s, e, cities, mult]) => ({ title, t0: E.turnOfDate(s), t1: E.turnOfDate(e), cities, mult, start: s }));
  };

  // ---------- geography and politics ----------
  function sovereign(cityId, yf) {
    const c = CI[cityId];
    const lst = W.CITY_SOVEREIGN[cityId] || W.SOVEREIGN[c.country];
    if (lst) for (const [until, s] of lst) if (yf < until) return s;
    return c.country;
  }
  E.sovereign = sovereign;
  function blocOf(sov, yf) {
    if (sov === "Divided Berlin") return "B";
    const w = W.SOVIET_BLOC[sov];
    if (w && yf >= w[0] && yf < w[1]) return "S";
    if (sov === "China" && yf >= 1949.75) return "C";
    if (sov === "Yugoslavia" && yf >= 1948.5) return "N";
    if (W.NONALIGNED.has(sov)) return "N";
    return "W";
  }
  E.blocOf = blocOf;
  E.cityBloc = (id, yf) => blocOf(sovereign(id, yf), yf);
  E.nationality = (al, yf) => { const s = sovereign(al.home, yf); return s === "Divided Berlin" ? "West Germany" : s; };
  E.airlineBloc = (al, yf) => blocOf(E.nationality(al, yf), yf);
  const arabMembers = yf => W.ARAB_LEAGUE.filter(c => !((c === "Egypt" && yf >= 1980) || (c === "Jordan" && yf >= 1994.8) ||
    (["United Arab Emirates", "Bahrain", "Morocco"].includes(c) && yf >= 2020.7)));
  const active = (e, turn) => turn >= e.t0 && turn < e.t1;
  function inList(e, cityId, yf) {
    const c = CI[cityId];
    if (e.world) return true;
    if (e.cities && e.cities.includes(cityId)) return true;
    if (e.countries && (e.countries.includes(c.country) || e.countries.includes(sovereign(cityId, yf)))) return true;
    if (e.regions && e.regions.includes(c.region)) return true;
    return false;
  }

  // can the player's airline serve this city right now?
  E.canServe = function (al, cityId, turn) {
    const yf = E.yearFrac(turn), c = CI[cityId];
    if (yf < c.opens) return { ok: false, why: `${c.name} airport opens around ${c.opens}` };
    if (yf >= c.closes) return { ok: false, why: `${c.name} is closed to airline service` };
    for (const e of W.EVENTS) {
      if (!active(e, turn)) continue;
      if (e.type === "closed" && inList(e, cityId, yf)) return { ok: false, why: `${e.title}: ${c.name} is closed` };
      if (e.type === "westclosed" && e.cities.includes(cityId) && E.airlineBloc(al, yf) === "W") return { ok: false, why: `${e.title}: closed to Western airlines` };
      if (e.type === "china" && sovereign(cityId, yf) === "China" && E.airlineBloc(al, yf) === "W") return { ok: false, why: "Mainland China is closed to Western-aligned airlines" };
      if (e.type === "ban") {
        const nat = E.nationality(al, yf), sov = sovereign(cityId, yf);
        if (e.cityLimit && !e.cityLimit.includes(cityId)) continue;
        if ((e.a.includes(nat) && e.b.includes(sov)) || (e.b.includes(nat) && e.a.includes(sov))) return { ok: false, why: `${e.title}: banned for ${nat} airlines` };
      }
      if (e.type === "arabban") {
        const nat = E.nationality(al, yf), sov = sovereign(cityId, yf), arab = arabMembers(yf);
        if ((arab.includes(nat) && sov === "Israel") || (nat === "Israel" && arab.includes(sov))) return { ok: false, why: "Arab boycott of Israel" };
      }
    }
    // Cold War access
    const ab = E.airlineBloc(al, yf), cb = E.cityBloc(cityId, yf), nat = E.nationality(al, yf);
    if (cityId === al.home) return { ok: true };
    if (cb === "B") {
      if (!["United States", "United Kingdom", "France"].includes(nat) && ab !== "S")
        return { ok: false, why: "Divided Berlin: only US, British and French airlines (and Soviet-bloc airlines) may fly here" };
    }
    if (yf >= 1948 && yf < 1990) {
      if ((ab === "W" && cb === "S") || (ab === "S" && cb === "W")) {
        if (!(c.isCapital && yf >= 1958)) return { ok: false, why: "Iron Curtain: only capitals are open across the blocs, from 1958" };
      }
    }
    return { ok: true };
  };

  // ---------- city demand ----------
  const TOUR_ERA = { 1945: 0.15, 1955: 0.25, 1965: 0.45, 1975: 0.6, 1985: 0.72, 1995: 0.85, 2005: 0.95, 2030: 1 };
  const AIR_ERA = { 1945: 0.38, 1950: 0.52, 1955: 0.72, 1960: 1.0, 1965: 1.35, 1970: 1.8, 1975: 2.1, 1980: 2.4, 1990: 2.85, 2000: 3.2, 2010: 3.5, 2030: 3.7 };
  function cityS(c, yf) {
    if (yf < c.opens || yf >= c.closes) return 0;
    // city data is on a 0-300 scale (Beta 6); the demand model works on a third of that
    const d45 = c.d45 / 3, d30 = c.d30 / 3;
    if (d45 > 0 && d30 > 0) return d45 * Math.pow(d30 / d45, clamp((yf - 1945) / 85, 0, 1));
    if (d45 > 0) return d45;
    const s0 = Math.max(1, 0.12 * d30), t = clamp((yf - c.opens) / (2030 - c.opens), 0, 1);
    return s0 * Math.pow(d30 / s0, t);
  }
  E.score = S => Math.round(S * 3); // demand score shown to the player, 0-300
  E.cityS = (id, yf) => cityS(CI[id], yf);
  function cityOI(c, yf) {
    const S = cityS(c, yf);
    const boom = c.boom > 1945 ? clamp(0.1 + 0.9 * (yf - (c.boom - 10)) / 22, 0.1, 1) : 1;
    // religious draw is part of the visitor (tourism) layer
    const vis = c.tour * boom + 0.6 * c.rel, tour = vis * interp(TOUR_ERA, yf);
    return { S, O: Math.max(0.3, S - tour), I: Math.max(0.3, S - tour), T: vis * (yf >= c.opens ? 1 : 0), bizShare: S > 0 ? clamp(c.biz / Math.max(S, 1), 0, 0.6) : 0 };
  }
  E.cityOI = (id, yf) => cityOI(CI[id], yf);
  const g = x => Math.pow(Math.max(x, 0), 1.5);
  const fDist = d => (1 - Math.exp(-Math.pow(d / 350, 2))) * Math.pow(1000 / (d + 1000), 1.1);
  const fCargo = d => (1 - Math.exp(-Math.pow(d / 600, 2))) * Math.pow(1000 / (d + 1000), 0.6);

  function seasonal(c, turn) {
    if (c.season === "none") return 1;
    const d = E.dateOf(turn), doy = (d - Date.UTC(d.getUTCFullYear(), 0, 1)) / DAY + 7;
    const peak = c.season === "summer_n" ? 196 : c.season === "summer_s" ? 15 : 35;
    const amp = c.seasonAmp * (c.season === "tropical" ? 0.6 : 1);
    return 1 + amp * Math.cos((doy - peak) / 365.25 * 2 * Math.PI);
  }
  function hajjDoy(y) { let d = 166 - 10.875 * (y - 2024); d = ((d % 365.25) + 365.25) % 365.25; return d; }
  E.hajjDate = y => new Date(Date.UTC(y, 0, 1) + hajjDoy(y) * DAY);
  function hajjMult(a, b, turn, yf) {
    const holy = ["JED", "MED", "TIF"];
    let other = null;
    if (holy.includes(a)) other = b; else if (holy.includes(b)) other = a; else return 1;
    if (holy.includes(other)) return 1;
    const m = W.MUSLIM[CI[other].country] || 0;
    if (!m) return 1;
    const d = E.dateOf(turn), y = d.getUTCFullYear(), doy = (d - Date.UTC(y, 0, 1)) / DAY;
    let diff = doy - hajjDoy(y); if (diff > 180) diff -= 365.25; if (diff < -180) diff += 365.25;
    const inHajj = diff > -24 && diff < 14;
    const scale = interp(TBL0, yf);
    return 1 + m * scale * (inHajj ? 9 : 0.6);
  }
  E.isHajj = turn => { const d = E.dateOf(turn), y = d.getUTCFullYear(), doy = (d - Date.UTC(y, 0, 1)) / DAY; let diff = doy - hajjDoy(y); if (diff > 180) diff -= 365.25; if (diff < -180) diff += 365.25; return diff > -24 && diff < 14; };

  // political and event multipliers between two cities
  function pairMult(a, b, turn, yf, withSeason = true) {
    const sa = sovereign(a, yf), sb = sovereign(b, yf);
    // domestic travel is much stronger than foreign, and smaller cities lean on their own country's hubs
    let m;
    if (sa === sb) { const small = Math.min(cityS(CI[a], yf), cityS(CI[b], yf)); m = 1.2 * (1 + 0.6 * clamp((12 - small) / 12, 0, 1)); }
    else m = interp(TBL1, yf);
    const ba = blocOf(sa, yf), bb = blocOf(sb, yf);
    if (yf >= 1948 && yf < 1990) {
      const pair = [ba, bb].sort().join("");
      if (pair === "SW" || pair === "BS") m *= 0.15; else if (pair === "NS") m *= 0.4;
    }
    if ((ba === "C" && bb === "W") || (ba === "W" && bb === "C")) m *= yf < 1979 ? 0.05 : interp(TBL2, yf);
    for (const e of W.EVENTS) {
      if (!active(e, turn)) continue;
      switch (e.type) {
        case "ban": {
          if (e.cityLimit && !(e.cityLimit.includes(a) || e.cityLimit.includes(b))) break;
          if ((e.a.includes(sa) && e.b.includes(sb)) || (e.a.includes(sb) && e.b.includes(sa))) m = 0;
          break;
        }
        case "ban2": if ((e.a.includes(sa) && e.b.includes(sb)) || (e.a.includes(sb) && e.b.includes(sa))) m *= e.mult; break;
        case "arabban": { const ar = arabMembers(yf); if ((sa === "Israel" && ar.includes(sb)) || (sb === "Israel" && ar.includes(sa))) m = 0; break; }
        case "pair": for (const [x, y] of e.pairs) if ((x === a && y === b) || (x === b && y === a)) m *= e.mult; break;
        case "demand": { const ia = inList(e, a, yf), ib = inList(e, b, yf); if (e.world) m *= e.mult; else if (ia || ib) m *= e.mult; break; }
        case "ramp": {
          const r = e.from + (e.to - e.from) * clamp((turn - e.t0) / (e.t1 - e.t0), 0, 1);
          if (inList(e, a, yf)) m *= r; if (inList(e, b, yf)) m *= r; break;
        }
        case "closed": if (inList(e, a, yf) || inList(e, b, yf)) m = 0; break;
      }
    }
    const ds = E.diaspora[a];
    if (ds) for (const [o, y0, s] of ds) if (o === b && yf > y0) m *= 1 + s * clamp((yf - y0) / 15, 0, 1);
    for (const s of E.scheduled) if (turn >= s.t0 && turn <= s.t1 && (s.cities.includes(a) || s.cities.includes(b))) m *= s.mult;
    m *= hajjMult(a, b, turn, yf);
    if (withSeason) m *= (seasonal(CI[a], turn) + seasonal(CI[b], turn)) / 2;
    return m;
  }
  E.pairMult = pairMult;

  // weekly one-way market passengers between two cities (all airlines and other modes)
  function market(a, b, turn) {
    const yf = E.yearFrac(turn), d = dist(a, b);
    if (d < 120) return { Q: 0, d, mail: 0, cargo: 0 };
    const A = cityOI(CI[a], yf), B = cityOI(CI[b], yf);
    const base = (g(A.O) * g(B.I) + g(B.O) * g(A.I)) / 2;
    const pm = pairMult(a, b, turn, yf, false);
    const Qb = 0.49 * interp(AIR_ERA, yf) * base * fDist(d) * pm;
    const season = (seasonal(CI[a], turn) + seasonal(CI[b], turn)) / 2;
    const Qt = 6.2 * interp(TOUR_ERA, yf) * (g(A.O) * B.T + g(B.O) * A.T) / 2 * (1000 / (d + 1000)) * (1 - Math.exp(-Math.pow(d / 300, 2))) * pm * season;
    const Q = Qb + Qt;
    const pmNoSeason = pm / hajjMult(a, b, turn, yf);
    const gc = g(A.S) * g(B.S);
    const mail = 0.00026 * interp(TBL3, yf) * gc * fCargo(d) * pmNoSeason;
    const cargo = 0.001 * interp(TBL4, yf) * gc * fCargo(d) * pmNoSeason;
    const tourShare = Q > 0 ? Qt / Q : 0, bizShare = (A.bizShare + B.bizShare) / 2;
    return { Q, Qb, Qt, d, mail, cargo, tourShare, bizShare, A, B };
  }
  E.market = market;

  // ---------- passengers ----------
  const MIX = { 1945: [0.10, 0.20, 0.30, 0.40], 1965: [0.25, 0.20, 0.25, 0.30], 1985: [0.35, 0.20, 0.20, 0.25], 2005: [0.50, 0.18, 0.17, 0.15], 2030: [0.48, 0.18, 0.22, 0.12] };
  function mix(yf, tourShare, bizShare) {
    const base = [0, 1, 2, 3].map(i => { const t = {}; for (const k in MIX) t[k] = MIX[k][i]; return interp(t, yf); });
    base[0] += 0.5 * tourShare - 0.2 * bizShare; base[3] += 0.4 * bizShare - 0.35 * tourShare; base[2] += 0.1 * tourShare;
    const m = base.map(x => Math.max(0.02, x)), s = m.reduce((a, b) => a + b, 0);
    return m.map(x => x / s);
  }
  E.mix = mix;
  E.TYPES = ["Price shoppers", "Brand loyal", "Quality seekers", "Business"];
  const ELAST = [2.6, 1.2, 1.0, 0.6], BRANDW = [0.3, 2.0, 0.8, 0.8], FREQW = [0.2, 0.3, 0.4, 1.0], TIMEW = [0.5, 0.7, 1.0, 2.0], COMFW = [0.2, 0.5, 1.5, 0.8];

  // ---------- fares ----------
  const FARE_ERA = { 1945: 3.6, 1955: 3.2, 1965: 2.8, 1975: 2.2, 1985: 1.8, 1995: 1.4, 2005: 1.1, 2015: 1.0, 2030: 1.0 };
  const LONGHAUL = { 1945: 2.0, 1965: 1.8, 1975: 1.6, 1985: 1.4, 1995: 1.2, 2005: 1.0, 2030: 1.0 };
  E.hasBusiness = yf => yf >= 1978;
  E.defaultFares = function (d, yf) {
    // about a quarter of a fare follows the price of fuel (surcharges after the oil shocks)
    const Y = interp(FARE_ERA, yf) * (60 + 0.13 * interp(LONGHAUL, yf) * Math.pow(d, 0.9)) * (0.75 + 0.25 * fuelBase(yf) / 1.8);
    let J = Y * (1.8 + 0.25 * Math.min(d / 1000, 8)), F = J * 1.6;
    if (!E.hasBusiness(yf)) { F = Y * (1.5 + 0.1 * Math.min(d / 1000, 8)); J = 0; }
    return { F, J, Y };
  };


  // ---------- calendar: day of week and holidays ----------
  // Daily demand profiles, Monday first (mean 1)
  const norm7 = a => { const s = a.reduce((x, y) => x + y, 0) / 7; return a.map(x => x / s); };
  const DAY_BIZ = norm7([1.3, 1.05, 1.0, 1.15, 1.25, 0.4, 0.85]), DAY_LEIS = norm7([0.9, 0.7, 0.75, 0.95, 1.35, 1.2, 1.15]);
  const BIZFRAC = [0, 0.4, 0.4, 1];
  E.DAYS = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
  const _dp = {};
  E.dayProfile = t => _dp[t] || (_dp[t] = DAY_BIZ.map((b, d) => BIZFRAC[t] * b + (1 - BIZFRAC[t]) * DAY_LEIS[d]));
  const SYNODIC = 29.530588853, NM_REF = Date.UTC(2000, 0, 6, 18, 14);
  const newMoonOnOrAfter = ms => { const k = Math.ceil((ms - NM_REF) / DAY / SYNODIC); return NM_REF + k * SYNODIC * DAY; };
  function easter(y) { const a = y % 19, b = Math.floor(y / 100), c = y % 100, d = Math.floor(b / 4), e = b % 4, f = Math.floor((b + 8) / 25), g = Math.floor((b - f + 1) / 3),
    h = (19 * a + b - d - g + 15) % 30, i = Math.floor(c / 4), k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = Math.floor((a + 11 * h + 22 * l) / 451),
    mo = Math.floor((h + l - 7 * m + 114) / 31), da = ((h + l - 7 * m + 114) % 31) + 1; return Date.UTC(y, mo - 1, da); }
  const yearCache = {};
  function holidays(y) {
    if (yearCache[y]) return yearCache[y];
    const nov1 = new Date(Date.UTC(y, 10, 1)).getUTCDay(); const thx = Date.UTC(y, 10, 1 + ((4 - nov1 + 7) % 7) + 21);
    const hajj = Date.UTC(y, 0, 1) + hajjDoy(y) * DAY;
    return yearCache[y] = { easter: easter(y), thx, cny: newMoonOnOrAfter(Date.UTC(y, 0, 21)), diwali: newMoonOnOrAfter(Date.UTC(y, 9, 17)),
      eidAdha: hajj + DAY, eidFitr: hajj - 69 * DAY };
  }
  const ASIA = new Set(["East Asia", "South Asia", "Southeast Asia"]);
  const CNY = { China: 1, Taiwan: 1, Singapore: 0.8, Malaysia: 0.5, Vietnam: 1, "South Korea": 0.7 };
  const DIWALI = { India: 1, Nepal: 0.8, Mauritius: 0.5, Fiji: 0.4 };
  function cultureOf(c) {
    const m = W.MUSLIM[c.country] || 0;
    return { christian: (!ASIA.has(c.region) && c.region !== "Middle East" && m < 0.3) || c.country === "Philippines" || c.country === "Lebanon",
      us: c.country === "United States", cny: CNY[c.country] || 0, diwali: DIWALI[c.country] || 0, muslim: m >= 0.5 ? 1 : m >= 0.3 ? 0.5 : 0,
      japan: c.country === "Japan", hemi: c.lat > 23 ? "N" : c.lat < -23 ? "S" : "T", china: c.country === "China" };
  }
  function dayMult(cu, ms) {
    const dt = new Date(ms), y = dt.getUTCFullYear(), mo = dt.getUTCMonth(), dd = dt.getUTCDate(), H = holidays(y), yf = y + mo / 12;
    let biz = 1, leis = 1;
    const near = (t, a, b) => ms >= t + a * DAY && ms <= t + b * DAY;
    if ((mo === 11 && dd >= 20) || (mo === 0 && dd <= 3)) { if (cu.christian) { leis *= 1.45; biz *= 0.45; } else { leis *= 1.05; biz *= 0.8; } }
    if (cu.christian && near(H.easter, -3, 1)) { leis *= 1.3; biz *= 0.7; }
    if (cu.us && near(H.thx, -1, 3)) { leis *= 1.5; biz *= 0.5; }
    if (cu.us && mo === 2 && dd >= 7 && dd <= 28) leis *= 1.1;
    if (cu.hemi === "N" && (mo === 6 || mo === 7)) { leis *= 1.12; biz *= 0.85; }
    if (cu.hemi === "S" && ((mo === 0 && dd > 3) || (mo === 1 && dd <= 15))) { leis *= 1.1; biz *= 0.9; }
    if (cu.cny && near(H.cny, -4, 7)) { const w = cu.cny * (cu.china && yf < 1980 ? 0.3 : 1); leis *= 1 + 0.8 * w; biz *= 1 - 0.6 * w; }
    if (cu.diwali && near(H.diwali, -3, 3)) leis *= 1 + 0.4 * cu.diwali;
    if (cu.muslim && (near(H.eidFitr, -2, 4) || near(H.eidAdha, -1, 4))) { leis *= 1 + 0.35 * cu.muslim; biz *= 1 - 0.4 * cu.muslim; }
    if (cu.japan && yf >= 1955 && mo === 3 && dd >= 29 || cu.japan && yf >= 1955 && mo === 4 && dd <= 5) { leis *= 1.6; biz *= 0.6; }
    return [biz, leis];
  }
  const calCache = new Map();
  function cityCalendar(id, turn) {
    const c = CI[id]; if (!c._cu) { c._cu = cultureOf(c); c._ck = JSON.stringify(c._cu); }
    const key = c._ck + "|" + turn; let v = calCache.get(key);
    if (!v) {
      let b = 0, l = 0; const t0 = T0 + turn * TURN_DAYS * DAY;
      for (let i = 0; i < 14; i++) { const [x, y] = dayMult(c._cu, t0 + i * DAY + DAY / 2); b += x; l += y; }
      v = { biz: b / 14, leis: l / 14 }; calCache.set(key, v); if (calCache.size > 20000) calCache.clear();
    }
    return v;
  }
  E.calendar = (a, b, turn) => { const x = cityCalendar(a, turn), y = cityCalendar(b, turn); return { biz: (x.biz + y.biz) / 2, leis: (x.leis + y.leis) / 2 }; };
  E.holidayNote = function (turn) {
    const t0 = T0 + turn * TURN_DAYS * DAY, t1 = t0 + 14 * DAY, y = new Date(t0).getUTCFullYear(), out = [];
    for (const yy of [y, y + 1]) { const H = holidays(yy);
      const chk = (t, name) => { if (t >= t0 - 3 * DAY && t <= t1 + 3 * DAY) out.push(name); };
      chk(Date.UTC(yy, 11, 25), "Christmas and New Year"); chk(H.easter, "Easter"); chk(H.thx, "US Thanksgiving"); chk(H.cny, "Chinese New Year");
      chk(H.diwali, "Diwali"); chk(H.eidFitr, "Eid al-Fitr"); chk(H.eidAdha, "Eid al-Adha"); chk(Date.UTC(yy, 4, 1), "Golden Week (Japan)"); }
    return [...new Set(out)];
  };

  // ======================================================================
  // v4: every airline (player and rivals) is the same kind of object
  // ======================================================================

  // ---------- aircraft ----------
  const UNIT = { F: 2.5, J: 1.8, Y: 1 };
  E.UNIT = UNIT;
  E.cfgUnits = cfg => cfg.F * UNIT.F + cfg.J * UNIT.J + cfg.Y;
  E.cfgSeats = cfg => cfg.F + cfg.J + cfg.Y;
  E.defaultCfg = function (type, yf, style) {
    const a = ACI[type];
    if (a.seats < 60 || style === "lcc") return { F: 0, J: 0, Y: style === "lcc" ? Math.floor(a.seatsMax * 0.97) : a.seats };
    let F = 0, J = 0;
    if (E.hasBusiness(yf)) { J = Math.round(a.seats * (a.cat === "WB" ? 0.12 : 0.08)); F = a.cat === "WB" ? Math.round(a.seats * 0.03) : 0; }
    else F = Math.round(a.seats * 0.08);
    const Y = Math.max(0, Math.min(a.seats - F - J, Math.floor(a.seatsMax - F * UNIT.F - J * UNIT.J)));
    return { F, J, Y };
  };
  E.cabUnits = (type, cab) => ACI[type].seatsMax * E.CABIN.pitch[cab ? cab.pitch ?? 1 : 1].f;
  E.validCfg = function (type, cfg, yf, cab) {
    const a = ACI[type];
    if (cfg.F < 0 || cfg.J < 0 || cfg.Y < 0) return "Seat counts can't be negative";
    if (cfg.J > 0 && !E.hasBusiness(yf)) return "Business class doesn't exist yet (from 1978)";
    if (E.cfgUnits(cfg) > E.cabUnits(type, cab) + 0.01) return `Too many seats for the cabin`;
    if (E.cfgSeats(cfg) < 1) return "At least one seat";
    return null;
  };
  E.legs = r => {
    const key = r.a + (r.stops && r.stops.length ? r.stops.join("") : "") + r.b;
    if (r._lgk === key) return r._lg;
    const pts = [r.a, ...(r.stops || []), r.b]; const out = []; for (let i = 0; i < pts.length - 1; i++) out.push([pts[i], pts[i + 1], dist(pts[i], pts[i + 1])]);
    try { Object.defineProperty(r, "_lg", { value: out, writable: true, configurable: true, enumerable: false }); Object.defineProperty(r, "_lgk", { value: key, writable: true, configurable: true, enumerable: false }); } catch (e) {}
    return out;
  };
  E.routeDist = r => E.legs(r).reduce((s, l) => s + l[2], 0);
  E.blockMin = (type, r) => Math.round(E.legs(r).reduce((s, l) => s + 60 * l[2] / ACI[type].speed + 25, 0) + (r.stops || []).length * 40);
  E.turnMin = (type, al, city) => Math.max(20, ACI[type].turn - (al && city && E.amen(al, city).ground ? 10 : 0));
  E.rangeOk = (type, r) => E.legs(r).every(l => l[2] <= ACI[type].range);
  // ---------- cabin products, fixed when the aircraft is bought ----------
  E.CABIN = {
    pitch: [{ name: "Tight (more seats)", f: 1.08, c: -0.07 }, { name: "Standard", f: 1, c: 0 }, { name: "Roomy", f: 0.92, c: 0.07 }],
    seat: [{ name: "Standard premium seat", from: 1945, cost: 0 }, { name: "Sleeperette recliner", from: 1950, cost: 15000 }, { name: "Angled sleeper", from: 1985, cost: 70000 },
      { name: "Lie-flat bed", from: 1998, cost: 160000 }, { name: "Private suite", from: 2007, cost: 400000 }],
    ife: [{ name: "None", from: 1945, cost: 0 }, { name: "Music and magazines", from: 1950, cost: 150 }, { name: "Projected movies", from: 1961, cost: 500 },
      { name: "Overhead screens", from: 1980, cost: 900 }, { name: "Seatback screens", from: 1991, cost: 2500 }, { name: "On-demand entertainment", from: 2002, cost: 4000 }, { name: "On-demand and Wi-Fi", from: 2010, cost: 5500 }],
  };
  E.bestCab = (k, yf) => { const L = E.CABIN[k]; let i = 0; L.forEach((x, j) => { if (x.from === undefined || x.from <= yf) i = j; }); return i; };
  E.defaultCab = (yf, kind) => ({ pitch: kind === "lcc" ? 0 : 1, seat: Math.max(0, E.bestCab("seat", yf) - (kind === "flag" ? 0 : 1)), ife: Math.max(0, E.bestCab("ife", yf) - 1) });
  E.cabinCost = (cfg, cab) => { if (!cab) return 0; return (cfg.F + cfg.J) * E.CABIN.seat[cab.seat || 0].cost + E.cfgSeats(cfg) * E.CABIN.ife[cab.ife || 0].cost; };
  // how a cabin compares with what passengers expect in that year (0 = way behind, 1 = the best on offer)
  E.cabScore = (k, lvl, yf) => { const b = E.bestCab(k, yf); return b ? clamp((lvl || 0) / b, 0, 1.2) : 1; };
  const cabComfort = (p, blk, yf) => { const cab = p && p.cab; if (!cab) return 1; const w = clamp(blk / 300, 0.25, 1); return 1 + E.CABIN.pitch[cab.pitch ?? 1].c + 0.14 * (E.cabScore("ife", cab.ife, yf) - 0.6) * w; };
  const seatF = (p, blk, yf) => { const cab = p && p.cab; if (!cab) return 1; const w = clamp(blk / 360, 0.2, 1); return 1 + 0.25 * (E.cabScore("seat", cab.seat, yf) - 0.6) * w; };

  // ---------- on-board service, chosen per route ----------
  E.SERVICE = {
    meal: [{ cost: 0 }, { cost: 3 }, { cost: 11 }, { cost: 28 }],
    drink: [{ cost: 0 }, { cost: 1.2 }, { cost: 5 }],
    extra: [{ cost: 0, from: 1945 }, { cost: 1, from: 1945 }, { cost: 4, from: 1965 }, { cost: 9, from: 1995 }],
  };
  E.svcName = (k, i, yf) => ({
    meal: [ "No food", yf < 1975 ? "Sandwiches and biscuits" : "Snack box", yf < 1965 ? "Hot meal from the galley" : yf < 1990 ? "Hot meal on a tray" : "Hot meal", yf < 1970 ? "Silver service, carved at the seat" : yf < 1995 ? "Multi-course dining" : "Chef-designed menus" ][i],
    drink: [ yf < 1980 ? "Water only" : "Drinks to buy", "Free soft drinks, tea and coffee", yf < 1970 ? "Free cocktails, wine and champagne" : "Free bar" ][i],
    extra: [ "None", "Blankets and pillows", yf < 1985 ? "Amenity kits and newspapers" : "Amenity kits and headphones", "Pyjamas, turndown and lounge access" ][i] })[k];
  // what passengers expect on a flight of this length in this era
  E.svcExpect = (blk, yf) => { const reg = yf < 1979 ? 0.5 : yf > 2002 && blk < 180 ? -0.6 : 0;
    return { meal: clamp((blk < 75 ? 0.3 : blk < 180 ? 1.1 : blk < 420 ? 2 : 2.4) + reg, 0, 3), drink: clamp((blk < 90 ? 0.8 : 1.2) + reg, 0, 2), extra: clamp(blk < 240 ? 0.3 : blk < 480 ? 1 : 1.6, 0, 3) }; };
  E.svcValue = (svc, blk, yf) => { if (!svc) return 0; const e = E.svcExpect(blk, yf); return clamp(0.06 * (svc.meal - e.meal) + 0.045 * (svc.drink - e.drink) + 0.03 * (svc.extra - e.extra), -0.18, 0.12); };
  E.defaultSvc = (blk, yf) => { const e = E.svcExpect(blk, yf); return { meal: Math.round(e.meal - 0.2), drink: Math.round(e.drink - 0.2), extra: Math.min(Math.round(e.extra), yf < 1965 ? 1 : yf < 1995 ? 2 : 3) }; };
  function comfort(type, yf, cond = 85) {
    const a = ACI[type];
    let c = 1 - 0.022 * Math.max(0, yf - a.entry - 8);
    if (["Douglas DC-3/C-47", "Curtiss C-46 Commando", "Douglas DC-4/C-54", "Vickers Viking", "Ilyushin Il-12", "Ilyushin Il-14", "de Havilland Heron"].includes(type)) c *= 0.85;
    if (a.cat === "WB") c *= 1.05;
    c *= 0.8 + 0.2 * cond / 100;
    return clamp(c, 0.5, 1.1);
  }
  E.comfort = comfort;
  E.newPrice = type => { const a = ACI[type]; return a.price * W.CPI[2025] / W.CPI[clamp(a.entry, 1945, 2025)]; };
  E.aircraftValue = function (type, age, yf, cond = 85) {
    const a = ACI[type];
    let v = E.newPrice(type) * Math.pow(0.93, age) * (0.55 + 0.45 * cond / 100) / 0.95;
    if (yf > a.end + 3) v *= Math.pow(0.88, yf - a.end - 3);
    if (a.market === "X") v *= 0.9;
    return Math.max(v, E.newPrice(type) * 0.03);
  };
  E.orderable = (al, type, turn) => {
    const yf = E.yearFrac(turn), a = ACI[type];
    if (a.market === "X") return { ok: false, why: "Only available used (war surplus)" };
    if (yf < a.entry - 1) return { ok: false, why: `Orders open in ${a.entry - 1}` };
    if (yf >= a.end + 1) return { ok: false, why: "Out of production" };
    return E.blocAllows(al, type, turn);
  };
  E.blocAllows = (al, type, turn) => {
    const yf = E.yearFrac(turn), a = ACI[type], b = E.airlineBloc(al, yf), nat = E.nationality(al, yf);
    const west = a.market === "W" || a.market === "X";
    if (west && nat === "Iran" && yf >= 1979.1) return { ok: false, why: "Sanctions: Iran can't buy Western aircraft" };
    if (west && ["Russia", "Belarus"].includes(nat) && yf >= 2022.15) return { ok: false, why: "Sanctions: no Western aircraft for Russian airlines" };
    if (yf >= 1991) return { ok: true };
    if (b === "W" && !west) return { ok: false, why: "Western-bloc airlines can't buy Soviet or Chinese aircraft until 1991" };
    if (b === "S" && west && !(a.market === "X" && yf < 1950)) return { ok: false, why: "Soviet-bloc airlines can only buy Soviet aircraft until 1991" };
    if (b === "C" && west && yf < 1971) return { ok: false, why: "China buys Soviet aircraft until the early 1970s" };
    return { ok: true };
  };
  E.bulkDiscount = q => q < 10 ? 0 : Math.min(0.3, 0.04 + 0.065 * Math.log(q / 10 + 1) / Math.log(2) - 0.065);
  E.CASH_DISCOUNT = 0.04; E.DEPOSIT = 0.1;
  E.prodPerTurn = type => { const a = ACI[type]; const yrs = Math.max(1, Math.min(a.end, 2026) - a.entry + 1); return a.built / yrs / 26; };
  E.deliveryPlan = function (type, qty, turn, st) {
    const a = ACI[type], yf = E.yearFrac(turn), R = E.prodPerTurn(type);
    let backlogYears = 0.8;
    if (a.end - yf < 2) backlogYears = 0.25;
    else if (a.entry >= 2010 && a.end > 2026) backlogYears = 3;
    else if (yf - a.entry < 3) backlogYears = 1.5;
    if (a.cat === "WB" && a.entry >= 2005) backlogYears += 0.5;
    // other airlines' orders for the same type lengthen the queue
    if (st) { const queued = st.airlines.reduce((s, al) => s + (al.orders || []).filter(o => o.type === type).reduce((x, o) => x + o.qty - o.delivered, 0), 0); backlogYears += queued / Math.max(1, R * 26) * 0.5; }
    const pre = yf < a.entry;
    const first = pre ? Math.max(E.turnOfDate(`${a.entry}-03-01`), turn + 2) : turn + 8 + Math.round(26 * backlogYears);
    const rate = Math.max(0.15, R * clamp(0.04 + qty / (qty + R * 40), 0.04, 0.5));
    const sched = []; let acc = 0, left = qty, t = first;
    while (left > 0) { acc += rate; const n = Math.min(left, Math.floor(acc + 1e-9)); if (n > 0 || t === first) { const k = Math.max(n, t === first ? 1 : 0); sched.push([t, k]); left -= k; acc -= k; } t++; }
    return { first, last: sched[sched.length - 1][0], perTurn: rate, sched, backlogYears };
  };

  // ---------- time zones ----------
  const TZ = { France: 1, Germany: 1, Spain: 1, Italy: 1, Netherlands: 1, Belgium: 1, Switzerland: 1, Austria: 1, Poland: 1, Czechia: 1, "Czech Republic": 1, Hungary: 1, Sweden: 1, Norway: 1, Denmark: 1,
    Croatia: 1, Serbia: 1, Slovenia: 1, Slovakia: 1, "Bosnia and Herzegovina": 1, Malta: 1, Albania: 1, "North Macedonia": 1, Montenegro: 1, Luxembourg: 1, Nigeria: 1, Algeria: 1, Tunisia: 1, Cameroon: 1, Angola: 1,
    Morocco: 0, Portugal: 0, "United Kingdom": 0, Ireland: 0, Iceland: 0, Senegal: 0, Ghana: 0,
    Greece: 2, Finland: 2, Romania: 2, Bulgaria: 2, Ukraine: 2, Egypt: 2, Israel: 2, Lebanon: 2, Jordan: 2, Syria: 2, Cyprus: 2, Libya: 2, Lithuania: 2, Latvia: 2, Estonia: 2,
    Turkey: 3, "Saudi Arabia": 3, Iraq: 3, Kuwait: 3, Qatar: 3, Bahrain: 3, Kenya: 3, Ethiopia: 3, Tanzania: 3, Yemen: 3, Belarus: 3,
    "United Arab Emirates": 4, Oman: 4, Iran: 3.5, Afghanistan: 4.5, Pakistan: 5, India: 5.5, "Sri Lanka": 5.5, Nepal: 5.75, Bangladesh: 6, Myanmar: 6.5, Thailand: 7, Vietnam: 7, Cambodia: 7, Laos: 7,
    China: 8, Taiwan: 8, "Hong Kong": 8, Macau: 8, Philippines: 8, Malaysia: 8, Singapore: 8, Japan: 9, "South Korea": 9, "North Korea": 9,
    Argentina: -3, Uruguay: -3, Chile: -4, Venezuela: -4, Bolivia: -4, Cuba: -5, Mexico: -6, Peru: -5, Colombia: -5, Ecuador: -5, Panama: -5, Jamaica: -5 };
  E.tz = id => { const c = CI[id]; if (c._tz === undefined) c._tz = TZ[c.country] !== undefined ? TZ[c.country] : Math.round(c.lon / 15); return c._tz; };
  const WEEK = 10080;
  const wmod = x => ((x % WEEK) + WEEK) % WEEK;
  E.WEEK = WEEK; E.wmod = wmod;
  E.fmtTime = m => { m = ((Math.round(m) % 1440) + 1440) % 1440; return String(Math.floor(m / 60)).padStart(2, "0") + ":" + String(m % 60).padStart(2, "0"); };

  // ---------- airlines ----------
  const PAY_KEYS = ["pilots", "cabin", "mechanics", "ground", "office"];
  E.PAY_KEYS = PAY_KEYS;
  E.newAirline = function (st, o) {
    const al = Object.assign({
      id: st.nextAl++, name: "Airline", code: "", home: null, livery: null, kind: "legacy", real: false, player: false,
      founded: st.turn, cash: 0, loans: [], brand: 3, adLevel: 0, maint: 1, negRun: 0, status: "active", owner: null,
      hubs: {}, offices: [], amenities: {}, fleet: [], orders: [], routes: [], history: [], last: null, shipNo: 1, bailouts: 0,
      staff: { pay: { pilots: 1, cabin: 1, mechanics: 1, ground: 1, office: 1 }, morale: { pilots: 65, cabin: 65, mechanics: 65, ground: 65, office: 65 }, training: 1 },
      prog: { ffp: false, catering: 1, sponsor: 0 }, flow: {}, ai: null, distress: 0,
    }, o);
    if (al.home) { al.hubs[al.home] = al.hubs[al.home] || "hub"; if (!al.offices.includes(al.home)) al.offices.push(al.home); }
    st.airlines.push(al);
    return al;
  };
  E.me = st => st.airlines.find(a => a.player);
  E.al = (st, id) => st.airlines.find(a => a.id === id);
  E.active = st => st.airlines.filter(a => a.status === "active");
  const ledger = (al, k, v) => { al.flow[k] = (al.flow[k] || 0) + v; };
  E.ledger = ledger;
  E.amen = (al, city) => al.amenities[city] || (al.amenities[city] = {});

  // ---------- state ----------
  E.FUNDS = { easy: 80e6, normal: 40e6, hard: 20e6, veryhard: 10e6 };
  E.BANKRUPT_TURNS = 10;
  E.newGame = function (opts) {
    const st = { v: 4, turn: opts.turn || 0, seed: (Math.random() * 1e9) | 0, airlines: [], nextAl: 1, nextId: 1, airports: {}, news: [], announced: {}, over: null, used: [], usedTurn: -1, spawned: {} };
    const me = E.newAirline(st, { name: opts.name, livery: opts.livery, home: opts.home, player: true, preset: opts.preset, cash: E.FUNDS[opts.preset], kind: "player" });
    E.airport(st, opts.home);
    E.refreshUsed(st);
    if (root.Rivals && opts.rivals !== false) root.Rivals.start(st, E);
    E.addNews(st, `${opts.name} is founded at ${CI[opts.home].name}.`, "good");
    return st;
  };
  E.addNews = (st, text, kind = "info", alId = null) => { st.news.unshift({ turn: st.turn, text, kind, al: alId }); if (st.news.length > 500) st.news.length = 500; };
  const nid = st => st.nextId++;
  E.nid = nid;
  E.addPlane = (st, al, o) => { const p = Object.assign({ id: nid(st), name: (al.code || "Ship") + " " + (al.shipNo++), cond: 100, base: null }, o); if (!p.cab) p.cab = E.defaultCab(Math.min(E.yearFrac(st.turn), p.built + 1), al.kind); al.fleet.push(p); return p; };

  // ---------- flights and rotations ----------
  // a route's flights: [{plane, t (local minutes at origin), days[7]}]; each is a round trip flown by that aircraft
  E.routeFreq = r => (r.flights || []).reduce((a, f) => a + f.days.reduce((x, y) => x + y, 0), 0);
  const hide = (o, k, v) => { try { Object.defineProperty(o, k, { value: v, writable: true, configurable: true, enumerable: false }); } catch (e) {} };
  E.planeById = (al, id) => {
    if (al._pma !== al.fleet || al._pml !== al.fleet.length) { const m = new Map(); for (const p of al.fleet) m.set(p.id, p); hide(al, "_pm", m); hide(al, "_pma", al.fleet); hide(al, "_pml", al.fleet.length); }
    return al._pm.get(id);
  };
  function tripOf(st, al, r, f, d, p) {
    const type = p.type, blk = E.blockMin(type, r), tnB = E.turnMin(type, al, r.b), tnA = E.turnMin(type, al, r.a);
    const dep = wmod(d * 1440 + f.t - E.tz(r.a) * 60), arrB = dep + blk;
    let retDep = arrB + tnB;
    if (f.rt !== undefined && f.rt !== null) { const loc = wmod(retDep + E.tz(r.b) * 60) % 1440; retDep += ((f.rt - loc) % 1440 + 1440) % 1440; } // wait for the chosen departure time
    const arrA = retDep + blk;
    return { route: r.id, a: r.a, b: r.b, plane: p.id, type, cfg: p.cfg, day: d, tLocal: f.t, dep, arrB, retDep, arrA, end: arrA + tnA, blk,
      retDay: Math.floor(wmod(retDep + E.tz(r.b) * 60) / 1440), retLocal: wmod(retDep + E.tz(r.b) * 60) % 1440,
      arrLocal: wmod(arrB + E.tz(r.b) * 60) % 1440, arrALocal: wmod(arrA + E.tz(r.a) * 60) % 1440 };
  }
  // a route's week of trips, cached until its flights, stops, aircraft or ground handling change
  E.trips = function (st, al, r) {
    const am = al.amenities || {}; let sig = r.a + r.b + (r.stops ? r.stops.join("") : "") + (am[r.a] && am[r.a].ground ? "g" : "") + (am[r.b] && am[r.b].ground ? "h" : "");
    for (const f of r.flights || []) { const p = E.planeById(al, f.plane); sig += "|" + f.plane + (p ? p.type : "-") + f.t + "r" + (f.rt ?? "") + f.days.join(""); }
    if (r._tsig === sig) return r._tc;
    const out = [];
    for (const f of r.flights || []) { const p = E.planeById(al, f.plane); if (!p) continue; for (let d = 0; d < 7; d++) if (f.days[d]) out.push(tripOf(st, al, r, f, d, p)); }
    try { Object.defineProperty(r, "_tc", { value: out, writable: true, configurable: true, enumerable: false }); Object.defineProperty(r, "_tsig", { value: sig, writable: true, configurable: true, enumerable: false }); } catch (e) {}
    return out;
  };
  E.planeTrips = function (st, al, routes = al.routes) {
    const m = {}; al.fleet.forEach(p => m[p.id] = []);
    for (const r of routes) for (const t of E.trips(st, al, r)) (m[t.plane] = m[t.plane] || []).push(t);
    return m;
  };
  const clashIv = (ivs, s, e) => { for (const [a, b] of ivs) for (const k of [-WEEK, 0, WEEK]) if (s < b + k && a + k < e) return true; return false; };
  // airport departures by hour of the week (local), all airlines
  E.HCAP = [0, 4, 8, 14, 24, 40];
  E.slotUse = function (st, skipRoute = null) {
    const use = {};
    const add = (city, utcMin) => { const loc = wmod(utcMin + E.tz(city) * 60), h = Math.floor(loc / 60); (use[city] = use[city] || new Int16Array(168))[h]++; };
    for (const al of st.airlines) { if (al.status !== "active") continue; for (const r of al.routes) { if (skipRoute && r === skipRoute) continue; for (const t of E.trips(st, al, r)) { add(r.a, t.dep); add(r.b, t.retDep); } } }
    return use;
  };
  E.slotCap = (st, al, city) => E.HCAP[E.airport(st, city).level] + (al && E.amen(al, city).terminal ? 3 : 0);
  // can this aircraft fly this route at this time on this day?
  E.fits = function (st, al, p, r, t, day, ctx = {}) {
    const yf = E.yearFrac(st.turn);
    if (!E.rangeOk(p.type, r)) return `Out of range (${Math.round(ACI[p.type].range)} km)`;
    for (const id of [r.a, ...(r.stops || []), r.b]) { const u = E.canUseAirport(st, id, p.type); if (!u.ok) return u.why; }
    const pts = ctx.pt || E.planeTrips(st, al, ctx.routes || al.routes);
    const mine = (pts[p.id] || []).filter(x => !(ctx.ignore && ctx.ignore(x)));
    const bases = new Set(mine.map(x => x.a));
    if (p.base && p.base !== r.a) return `Based at ${CI[p.base].name}`;
    if (bases.size && !bases.has(r.a)) return `Based at ${CI[[...bases][0]].name}`;
    const tr = tripOf(st, al, r, { t, rt: ctx.rt }, day, p);
    if (clashIv(mine.map(x => [x.dep, x.end]), tr.dep, tr.end)) return "Aircraft busy";
    if (ctx.slots !== false) {
      const use = ctx.use || E.slotUse(st);
      const hA = Math.floor(wmod(tr.dep + E.tz(r.a) * 60) / 60), hB = Math.floor(wmod(tr.retDep + E.tz(r.b) * 60) / 60);
      if ((use[r.a] ? use[r.a][hA] : 0) >= E.slotCap(st, al, r.a)) return `${CI[r.a].name} is full at ${String(hA % 24).padStart(2, "0")}:00`;
      if ((use[r.b] ? use[r.b][hB] : 0) >= E.slotCap(st, al, r.b)) return `${CI[r.b].name} is full at ${String(hB % 24).padStart(2, "0")}:00`;
    }
    return null;
  };
  E.tripOf = (st, al, r, t, day, p) => tripOf(st, al, r, { t }, day, p);
  // Timetables: a route's services are {t: departure from A (local), rt: departure back from B (local, or null for as soon as ready),
  // days[7], planes: [ids]}. Each departure is given to the first aircraft in the pool that can fly it, so a pool of
  // aircraft can keep one timetable (three widebodies for a daily LAX-LHR, say).
  E.compileSched = function (st, al, r) {
    const routes = al.routes.filter(x => x.id !== r.id), draft = Object.assign({}, r, { id: r.id || -1, flights: [] });
    const pt = E.planeTrips(st, al, routes), use = E.slotUse(st, al.routes.find(x => x.id === r.id)), out = new Map(), missing = [];
    for (const [si, sv] of (r.sched || []).entries()) {
      for (let d = 0; d < 7; d++) {
        if (!sv.days[d]) continue;
        let done = false, why = "no aircraft chosen";
        for (const pid of sv.planes) {
          const p = E.planeById(al, pid); if (!p) continue;
          const w = E.fits(st, al, p, draft, sv.t, d, { pt, use, routes: routes.concat([draft]), route: draft, rt: sv.rt });
          if (w) { why = `${p.name}: ${w}`; continue; }
          const tr = tripOf(st, al, draft, { t: sv.t, rt: sv.rt }, d, p); (pt[p.id] = pt[p.id] || []).push(tr);
          const hA = Math.floor(wmod(tr.dep + E.tz(r.a) * 60) / 60), hB = Math.floor(wmod(tr.retDep + E.tz(r.b) * 60) / 60);
          (use[r.a] = use[r.a] || new Int16Array(168))[hA]++; (use[r.b] = use[r.b] || new Int16Array(168))[hB]++;
          const key = pid + "|" + sv.t + "|" + (sv.rt ?? "");
          if (!out.has(key)) out.set(key, { plane: pid, t: sv.t, rt: sv.rt ?? null, days: [0, 0, 0, 0, 0, 0, 0], svc: si });
          out.get(key).days[d] = 1; done = true; break;
        }
        if (!done) missing.push({ svc: si, day: d, why });
      }
    }
    return { flights: [...out.values()], missing };
  };
  // turn an old route's flights back into services for the timetable editor
  E.schedOf = function (r) {
    if (r.sched) return r.sched;
    const m = new Map();
    for (const f of r.flights || []) { const k = f.t + "|" + (f.rt ?? ""); if (!m.has(k)) m.set(k, { t: f.t, rt: f.rt ?? null, days: [0, 0, 0, 0, 0, 0, 0], planes: [] }); const s = m.get(k); f.days.forEach((x, i) => { if (x) s.days[i] = 1; }); if (!s.planes.includes(f.plane)) s.planes.push(f.plane); }
    return [...m.values()].sort((a, b) => a.t - b.t);
  };
  // place flights automatically (rivals, and converting old saves): times in order of preference
  E.PREF_TIMES = [420, 1050, 600, 780, 930, 360, 1200, 480, 1110, 690];
  E.autoSchedule = function (st, al, r, perDay, planes, days = [1, 1, 1, 1, 1, 1, 1], cache = {}) {
    r.flights = r.flights || [];
    const use = cache.use || (cache.use = E.slotUse(st));
    const routes = al.routes.includes(r) ? al.routes : al.routes.concat([r]);
    const pt = E.planeTrips(st, al, routes);
    let placed = 0;
    for (let k = 0; k < perDay; k++) {
      const tries = E.PREF_TIMES.slice(k).concat(E.PREF_TIMES.slice(0, k));
      let done = false;
      for (const p of planes) {
        for (const t0 of tries) for (const sh of [0, 30, -30, 60, -60, 90]) {
          if (done) break;
          const t = ((t0 + sh) % 1440 + 1440) % 1440;
          const ok = days.every((on, d) => !on || !E.fits(st, al, p, r, t, d, { use, pt, routes, route: r }));
          if (ok) { r.flights.push({ plane: p.id, t, days: days.slice() }); if (!p.base) p.base = r.a; placed++; done = true; days.forEach((on, d) => { if (on) { const tr = tripOf(st, al, r, { t }, d, p); (pt[p.id] = pt[p.id] || []).push(tr); const a = Math.floor(wmod(tr.dep + E.tz(r.a) * 60) / 60), b = Math.floor(wmod(tr.retDep + E.tz(r.b) * 60) / 60); (use[r.a] = use[r.a] || new Int16Array(168))[a]++; (use[r.b] = use[r.b] || new Int16Array(168))[b]++; } }); }
        }
        if (done) break;
      }
    }
    return placed;
  };
  E.planeHours = (st, al) => { const pt = E.planeTrips(st, al), h = {}; for (const id in pt) h[id] = pt[id].reduce((s, t) => s + 2 * t.blk / 60, 0); return h; };

  // ---------- airports ----------
  E.LEVEL_RWY = [0, 4500, 7000, 11000, 12000, 14000];
  E.LEVEL_FEE = [0, 0.5, 0.75, 1.0, 1.25, 1.5];
  function startLevel(c, yf) {
    const S = cityS(c, Math.max(yf, c.opens));
    let L = S >= 30 ? 4 : S >= 15 ? 3 : S >= 6 ? 2 : 1;
    if (c.isTech) L = Math.max(L, 3);
    return L;
  }
  E.airport = (st, id) => { if (!st.airports[id]) st.airports[id] = { level: startLevel(CI[id], E.yearFrac(st.turn)), up: 0, hi: 0 }; return st.airports[id]; };
  // runways were lengthened through the jet age; big airports first, small strips lag behind; never longer than the real runway today
  const ERA_RWY = { 1945: 7000, 1950: 8000, 1955: 9000, 1958: 10500, 1962: 11500, 1970: 12500, 1980: 13000, 2030: 13000 };
  const LVL_RWY = [0, 0.62, 0.92, 1, 1, 1];
  E.runway = (st, id) => { const ap = E.airport(st, id), real = CI[id].rwy || 9000; return Math.round(Math.max(Math.min(real, 5000), Math.min(real + 1500, interp(ERA_RWY, E.yearFrac(st.turn)) * LVL_RWY[ap.level] * (ap.level >= 3 ? 1.08 : 1))) / 100) * 100; };
  E.canUseAirport = (st, id, type) => {
    const ap = E.airport(st, id), a = ACI[type];
    if (type.startsWith("Airbus A380") && ap.level < 4) return { ok: false, why: `${CI[id].name} needs level 4 for the A380` };
    if (a.rwy > E.runway(st, id)) return { ok: false, why: `${CI[id].name}'s runway (${E.runway(st, id).toLocaleString("en-US")} ft) is too short for the ${a.name}` };
    return { ok: true };
  };

  // ---------- used market ----------
  const BROKERS = ["Aerolease Brokers", "Skyline Aircraft Trading", "Atlantic Aircraft Exchange", "Pacific Aviation Sales", "Continental Air Finance", "Meridian Aircraft Finance", "Global Airframe Remarketing"];
  const SURPLUS = ["War Assets Administration (US surplus)", "Ministry of Supply (UK surplus)", "Aircraft Disposal Board"];
  E.refreshUsed = function (st) {
    const yf = E.yearFrac(st.turn); seed = st.seed + st.turn * 7919;
    const me = E.me(st) || { home: "LHR" };
    const pool = AC.filter(a => (yf >= a.entry + 5 || a.market === "X" || a.id.includes("C-54")) && yf <= Math.min(a.end, 2026) + 25 && E.blocAllows(me, a.id, st.turn).ok);
    const n = 18 + Math.floor(rng() * 10), list = [], flyers = {};
    for (const al of E.active(st)) if (!al.player) for (const t of new Set(al.fleet.map(p => p.type))) (flyers[t] = flyers[t] || []).push(al.name);
    const weight = a => Math.sqrt(a.built) * ((a.market === "X" || a.id.includes("C-54")) && yf < 1952 ? 6 : 1);
    const tot = pool.reduce((s, a) => s + weight(a), 0);
    for (let i = 0; i < n && pool.length; i++) {
      let r = rng() * tot, a = pool[0];
      for (const x of pool) { r -= weight(x); if (r <= 0) { a = x; break; } }
      const surplus = a.market === "X" || (a.id.includes("C-54") && yf < 1950);
      const maxAge = Math.max(2, Math.min(32, yf - a.entry)), minAge = surplus ? 1 : Math.min(maxAge, 6 + rng() * 4);
      const age = Math.round(surplus ? 1 + rng() * Math.min(6, Math.max(1, yf - 1941)) : minAge + Math.pow(rng(), 0.6) * (maxAge - minAge));
      const cond = Math.round(clamp(92 - age * 2 - rng() * 25, 25, 95));
      const value = E.aircraftValue(a.id, age, yf, cond) * (0.85 + rng() * 0.25) * (surplus ? 1.4 : 1);
      const ops = flyers[a.id], seller = surplus && yf < 1952 ? SURPLUS[Math.floor(rng() * SURPLUS.length)] : ops && rng() < 0.65 ? ops[Math.floor(rng() * ops.length)] : BROKERS[Math.floor(rng() * BROKERS.length)];
      list.push({ id: nid(st), type: a.id, age, cond, cfg: E.defaultCfg(a.id, Math.max(a.entry, yf - age)), price: value, seller });
    }
    // aircraft from airlines that went bust
    for (const x of st.liquidated || []) list.push(x);
    st.liquidated = [];
    st.used = list.sort((x, y) => ACI[x.type].entry - ACI[y.type].entry); st.usedTurn = st.turn;
    st.seed = (st.seed * 1103515245 + 12345) >>> 0;
  };

  // ---------- actions (al = the acting airline) ----------
  E.act = {};
  E.act.buyUsed = function (st, al, listingId) {
    const L = st.used.find(x => x.id === listingId); if (!L) return "That aircraft is no longer for sale";
    const chk = E.blocAllows(al, L.type, st.turn); if (!chk.ok) return chk.why;
    if (al.cash < L.price) return "Not enough cash";
    al.cash -= L.price; ledger(al, "buyAircraft", -L.price);
    E.addPlane(st, al, { type: L.type, cfg: L.cfg, built: E.yearFrac(st.turn) - L.age, owned: true, value: L.price, cond: L.cond });
    st.used = st.used.filter(x => x !== L);
    return null;
  };
  E.orderQuote = function (st, al, type, qty, plan, cfg, cab) {
    const yf = E.yearFrac(st.turn), pre = yf < ACI[type].entry;
    const unit = E.newPrice(type) * (1 - E.bulkDiscount(qty)) * (pre ? 0.95 : 1) * (plan === "cash" ? 1 - E.CASH_DISCOUNT : 1) + (cfg && cab ? E.cabinCost(cfg, cab) * (1 - E.bulkDiscount(qty)) : 0);
    const dp = E.deliveryPlan(type, qty, st.turn, st);
    const now = plan === "cash" ? unit * qty : unit * qty * E.DEPOSIT;
    const items = dp.sched.flatMap(([t, n]) => Array.from({ length: n }, () => ({ t, left: plan === "cash" ? 0 : unit * (1 - E.DEPOSIT) })));
    const first = items.reduce((s, it) => s + it.left / Math.max(1, it.t - st.turn), 0);
    return { unit, now, perTurnFirst: first, dp, items, total: unit * qty };
  };
  E.act.order = function (st, al, type, cfg, qty, plan = "pdp", cab) {
    const chk = E.orderable(al, type, st.turn); if (!chk.ok) return chk.why;
    const yf = E.yearFrac(st.turn), bad = E.validCfg(type, cfg, Math.max(yf, ACI[type].entry), cab); if (bad) return bad;
    qty = Math.max(1, Math.floor(qty));
    const q = E.orderQuote(st, al, type, qty, plan, cfg, cab);
    if (al.cash < q.now) return plan === "cash" ? "Not enough cash to pay in full" : "Not enough cash for the deposit";
    al.cash -= q.now; ledger(al, "aircraftPayments", -q.now);
    al.orders.push({ id: nid(st), type, cfg, cab, qty, delivered: 0, unit: q.unit, plan, items: q.items, paid: q.now });
    (al.cfgPref = al.cfgPref || {})[type] = { cfg: { ...cfg }, cab: cab ? { ...cab } : undefined };
    if (al.player || al.real) E.addNews(st, `${al.name} ordered ${qty} × ${ACI[type].name}.`, "info", al.id);
    return null;
  };
  E.act.cancelOrder = function (st, al, id) { al.orders = al.orders.filter(o => o.id !== id); return null; };
  E.leaseRate = (type, value) => value * (ACI[type].cat === "WB" ? 0.0075 : 0.009) * 12 / 26;
  E.leaseOffer = function (st, al, type) {
    const yf = E.yearFrac(st.turn), a = ACI[type];
    if (a.market === "X") return null;
    if (yf < a.entry || yf > Math.min(a.end, 2026) + 12) return null;
    const age = yf <= a.end ? 0 : Math.round((yf - a.end) + 2);
    const value = E.aircraftValue(type, age, yf, age ? 80 : 100);
    return { type, age, value, perTurn: E.leaseRate(type, value) };
  };
  E.act.lease = function (st, al, type, cfg, years, qty = 1, cab) {
    const chk = E.blocAllows(al, type, st.turn); if (!chk.ok) return chk.why;
    const off = E.leaseOffer(st, al, type); if (!off) return "No lessor offers this type now";
    const bad = E.validCfg(type, cfg, E.yearFrac(st.turn), cab); if (bad) return bad;
    off.perTurn += E.leaseRate(type, E.cabinCost(cfg, cab));
    (al.cfgPref = al.cfgPref || {})[type] = { cfg: { ...cfg }, cab: cab ? { ...cab } : undefined };
    const dep = off.perTurn * 2 * qty; if (al.cash < dep) return "Not enough cash for the security deposit";
    al.cash -= dep; ledger(al, "leaseDeposits", -dep);
    for (let i = 0; i < qty; i++) E.addPlane(st, al, { type, cfg, built: E.yearFrac(st.turn) - off.age, owned: false, value: off.value, cond: off.age ? 80 : 100, lease: { perTurn: off.perTurn, end: st.turn + years * 26, deposit: off.perTurn * 2 }, cab: cab ? { ...cab } : undefined });
    return null;
  };
  // extend a lease: the lessor charges today's rate for an aircraft of that age, a little below a fresh lease
  E.extendOffer = (st, al, p) => { const yf = E.yearFrac(st.turn); return E.leaseRate(p.type, E.aircraftValue(p.type, yf - p.built, yf, p.cond) + E.cabinCost(p.cfg, p.cab)) * 0.92; };
  E.act.extendLease = function (st, al, planeId, years) {
    const p = E.planeById(al, planeId); if (!p || p.owned) return "Not a leased aircraft";
    p.lease.perTurn = E.extendOffer(st, al, p); p.lease.end = Math.max(p.lease.end, st.turn) + years * 26; p.lease.due = false; p.lease.warned = 0;
    return null;
  };
  E.dropPlaneFlights = (al, planeId) => { for (const r of al.routes) { r.flights = (r.flights || []).filter(f => f.plane !== planeId); if (r.sched) for (const sv of r.sched) sv.planes = sv.planes.filter(x => x !== planeId); } al.routes = al.routes.filter(r => r.flights.length || r.keep); };
  E.act.sell = function (st, al, planeId) {
    const p = E.planeById(al, planeId); if (!p) return "Not found";
    const yf = E.yearFrac(st.turn);
    if (p.owned) { const v = E.aircraftValue(p.type, yf - p.built, yf, p.cond) * 0.88; al.cash += v; ledger(al, "sellAircraft", v);
      // other airlines' cast-offs show up on the used market, with the seller's name
      if (!al.player && (st.liquidated = st.liquidated || []).length < 60) st.liquidated.push({ id: nid(st), type: p.type, age: Math.round(yf - p.built), cond: Math.round(p.cond), cfg: p.cfg, price: v * 1.12, seller: al.name }); }
    else { const left = Math.max(0, p.lease.end - st.turn), pen = p.lease.perTurn * Math.min(left, 6.5); al.cash -= pen; ledger(al, "leasePenalty", -pen); }
    al.fleet = al.fleet.filter(x => x !== p);
    E.dropPlaneFlights(al, planeId);
    return null;
  };
  // put an unused aircraft on every flight an old one flies, at the same times
  E.idlePlanes = (st, al) => { const busy = new Set(); for (const r of al.routes) for (const f of r.flights || []) busy.add(f.plane); return al.fleet.filter(p => !busy.has(p.id)); };
  E.act.replacePlane = function (st, al, oldId, newId, sellOld = false) {
    const old = E.planeById(al, oldId), nw = E.planeById(al, newId);
    if (!old || !nw) return "Aircraft not found";
    if (!E.idlePlanes(st, al).includes(nw)) return `${nw.name} already flies other routes`;
    const flown = al.routes.filter(r => (r.flights || []).some(f => f.plane === oldId));
    if (!flown.length) return `${old.name} has no flights to hand over`;
    for (const r of flown) {
      if (!E.rangeOk(nw.type, r)) return `${nw.name} can't reach ${CI[r.b].name}: out of range`;
      for (const id of [r.a, ...(r.stops || []), r.b]) { const u = E.canUseAirport(st, id, nw.type); if (!u.ok) return u.why; }
    }
    const swap = (from, to) => { for (const r of flown) { for (const f of r.flights) if (f.plane === from) f.plane = to; if (r.sched) for (const sv of r.sched) sv.planes = sv.planes.map(x => x === from ? to : x); } };
    swap(oldId, newId);
    const trips = (E.planeTrips(st, al)[newId] || []).map(t => [t.dep, t.end]).sort((a, b) => a[0] - b[0]);
    let clash = trips.some((t, i) => i && t[0] < trips[i - 1][1]) || (trips.length > 1 && trips[trips.length - 1][1] - WEEK > trips[0][0]);
    if (clash) { swap(newId, oldId); return `${nw.name} is slower, so these times would overlap. Move a flight first.`; }
    nw.base = old.base; old.base = null;
    if (sellOld) return E.act.sell(st, al, oldId);
    return null;
  };
  E.act.rename = function (st, al, planeId, name) { const p = E.planeById(al, planeId); if (p && name) p.name = name.slice(0, 24); return null; };
  const foreign = (st, al, id) => sovereign(id, E.yearFrac(st.turn)) !== E.nationality(al, E.yearFrac(st.turn));
  E.foreign = foreign;
  E.officeCost = (st, al, id) => 250000 * wageCountryOf(al, E.yearFrac(st.turn)) * (foreign(st, al, id) ? 1.8 : 1);
  E.hubCost = (st, al, kind, id) => (kind === "hub" ? 4e6 : 1e6) * wageCountryOf(al, E.yearFrac(st.turn)) * (id && foreign(st, al, id) ? 1.6 : 1);
  E.act.openOffice = function (st, al, id) {
    if (al.offices.includes(id)) return null;
    const c = E.canServe(al, id, st.turn); if (!c.ok) return c.why;
    const cost = E.officeCost(st, al, id); if (al.cash < cost) return "Not enough cash";
    al.cash -= cost; ledger(al, "offices", -cost); al.offices.push(id); E.airport(st, id);
    if (al.player) E.addNews(st, `Opened an office at ${CI[id].name}.`, "info", al.id);
    return null;
  };
  E.act.closeOffice = function (st, al, id) {
    if (id === al.home) return "You can't close your home base";
    if (al.routes.some(r => [r.a, r.b, ...(r.stops || [])].includes(id))) return "Close the routes that use it first";
    al.offices = al.offices.filter(x => x !== id); delete al.hubs[id]; return null;
  };
  E.act.setHub = function (st, al, id, kind) {
    if (kind === null) { if (id === al.home) return "Your home base is always a hub"; if (al.routes.some(r => r.a === id)) return "Close or move the routes that start here first"; delete al.hubs[id]; return null; }
    if (!al.offices.includes(id)) { const e = E.act.openOffice(st, al, id); if (e) return e; }
    if (al.hubs[id] === kind) return null;
    const cost = E.hubCost(st, al, kind, id);
    if (al.cash < cost) return "Not enough cash";
    al.cash -= cost; ledger(al, "hubs", -cost); al.hubs[id] = kind;
    if (al.player) E.addNews(st, `${CI[id].name} is now a ${kind === "hub" ? "hub" : "focus city"}.`, "good", al.id);
    return null;
  };
  // hub amenities
  E.AMENITIES = {
    lounge: { name: "Premium lounge", from: 1950, setup: 600000, run: 40000, desc: "First and business travellers prefer your flights from here" },
    maintBase: { name: "Maintenance base", from: 1945, setup: 6000000, run: 180000, desc: "Maintenance 15% cheaper and slower wear for aircraft based here" },
    catering: { name: "Catering kitchen", from: 1945, setup: 1200000, run: 50000, desc: "Passenger service 20% cheaper on flights from here" },
    terminal: { name: "Own gates", from: 1945, setup: 3500000, run: 120000, desc: "3 more departures an hour for you here" },
    ground: { name: "Own ground handling", from: 1945, setup: 900000, run: 70000, desc: "Airport costs 10% lower here and 10 minutes faster turnarounds" },
  };
  E.amenCost = (st, al, k, city) => { const A = E.AMENITIES[k], f = wageCountryOf(al, E.yearFrac(st.turn)) * (foreign(st, al, city) ? 1.4 : 1); return { setup: A.setup * f, run: A.run * f }; };
  E.act.amenity = function (st, al, city, k, on) {
    if (!al.hubs[city]) return "Only at hubs and focus cities";
    const A = E.AMENITIES[k]; if (!A) return "Unknown";
    if (E.yearFrac(st.turn) < A.from) return `Available from ${A.from}`;
    const am = E.amen(al, city);
    if (!on) { am[k] = false; return null; }
    if (am[k]) return null;
    const c = E.amenCost(st, al, k, city); if (al.cash < c.setup) return "Not enough cash";
    al.cash -= c.setup; ledger(al, "amenities", -c.setup); am[k] = true; return null;
  };
  E.suggestStops = function (st, al, r, type) {
    const R = ACI[type].range, out = [];
    let cur = r.a;
    for (let i = 0; i < 4; i++) {
      if (dist(cur, r.b) <= R) return out;
      let best = null, bd = Infinity;
      for (const c of C) {
        if (c.id === cur || c.id === r.b || out.includes(c.id)) continue;
        const d1 = dist(cur, c.id); if (d1 > R || d1 < 200) continue;
        if (!E.canServe(al, c.id, st.turn).ok || !E.canUseAirport(st, c.id, type).ok) continue;
        const score = dist(c.id, r.b) + 0.25 * d1 - (c.isTech ? 300 : 0);
        if (score < bd) { bd = score; best = c.id; }
      }
      if (!best) return null;
      out.push(best); cur = best;
    }
    return dist(cur, r.b) <= R ? out : null;
  };
  E.checkRoute = function (st, al, r) {
    if (!al.hubs[r.a]) return "Routes must start at a hub or focus city";
    if (r.a === r.b) return "Pick two different cities";
    if ((r.stops || []).length > 4) return "At most 4 fuel stops";
    for (const id of [r.a, ...(r.stops || []), r.b]) { const c = E.canServe(al, id, st.turn); if (!c.ok) return c.why; }
    if (dist(r.a, r.b) < 120) return "Too close for air service";
    return null;
  };
  E.needOffices = (al, r) => [...new Set([r.a, ...(r.stops || []), r.b])].filter(id => !al.offices.includes(id));
  // save a route; flights must each fit their aircraft and the airports
  E.act.saveRoute = function (st, al, r, opts = {}) {
    if (r.sched) { const c = E.compileSched(st, al, r); if (c.missing.length) { const m = c.missing[0]; return `${E.DAYS[m.day]} ${E.fmtTime(r.sched[m.svc].t)}: ${m.why}. Add another aircraft to that departure or change its time.`; } r.flights = c.flights; }
    const err = E.checkRoute(st, al, r); if (err) return err;
    const other = al.routes.find(x => x.id !== r.id && ((x.a === r.a && x.b === r.b) || (x.a === r.b && x.b === r.a)) && (x.stops || []).join() === (r.stops || []).join());
    if (other && (other.stops || []).join() === (r.stops || []).join()) return "You already fly this route with these stops; edit it instead";
    const need = E.needOffices(al, r);
    if (need.length) {
      if (!opts.openOffices) return `Open an office at ${need.map(i => CI[i].name).join(", ")} first`;
      const cost = need.reduce((s, id) => s + E.officeCost(st, al, id), 0); if (al.cash < cost) return "Not enough cash for the new offices";
      for (const id of need) E.act.openOffice(st, al, id);
    }
    const copy = JSON.parse(JSON.stringify(r));
    copy.flights = (copy.flights || []).filter(f => f.days.some(Boolean));
    if (!copy.id) { copy.id = nid(st); copy.opened = st.turn; }
    const others = al.routes.filter(x => x.id !== r.id);
    // check every flight against the others
    // the AI's own scheduler has already checked airport slots, so skip recounting them
    const use = opts && opts.trusted ? null : E.slotUse(st, al.routes.find(x => x.id === r.id));
    const placed = []; const trial = others.concat([Object.assign({}, copy, { flights: placed })]);
    const pt = E.planeTrips(st, al, others);
    for (const f of copy.flights) {
      const p = E.planeById(al, f.plane); if (!p) return "An aircraft on this route is no longer in your fleet";
      for (let d = 0; d < 7; d++) if (f.days[d]) {
        const why = E.fits(st, al, p, copy, f.t, d, { use, pt, routes: trial, route: copy, slots: use ? undefined : false, rt: f.rt });
        if (why) return `${p.name}, ${E.DAYS[d]} ${E.fmtTime(f.t)}: ${why}`;
        const tr = tripOf(st, al, copy, f, d, p); (pt[p.id] = pt[p.id] || []).push(tr); const a = Math.floor(wmod(tr.dep + E.tz(copy.a) * 60) / 60), b = Math.floor(wmod(tr.retDep + E.tz(copy.b) * 60) / 60);
        if (use) { (use[copy.a] = use[copy.a] || new Int16Array(168))[a]++; (use[copy.b] = use[copy.b] || new Int16Array(168))[b]++; }
      }
      placed.push(f);
      if (!p.base) p.base = copy.a;
    }
    al.routes = others.concat([copy]).sort((x, y) => x.id - y.id);
    st._pairIdx = null;
    return null;
  };
  E.act.closeRoute = function (st, al, id) { al.routes = al.routes.filter(r => r.id !== id); al.fleet.forEach(p => { if (!al.routes.some(r => r.flights.some(f => f.plane === p.id))) p.base = null; }); st._pairIdx = null; return null; };
  E.departures = function (st, al) {
    const dep = {};
    for (const r of al.routes) { const f = E.routeFreq(r); for (const id of [r.a, ...(r.stops || []), r.b]) dep[id] = (dep[id] || 0) + f; }
    return dep;
  };

  // ---------- staff and company ----------
  E.headcount = function (st, al) {
    const dep = E.departures(st, al), flying = al.fleet.length;
    let pilots = 0, cabin = 0, mech = 0;
    for (const p of al.fleet) { const a = ACI[p.type]; pilots += a.cockpit * 5; cabin += Math.ceil(a.seatsMax / 45) * 5; mech += 6 + a.seatsMax / 25; }
    const ground = Object.keys(dep).reduce((s, id) => s + 6 + 0.5 * dep[id], 0) + al.offices.length * 4;
    const office = 25 + 3 * flying + 4 * al.offices.length;
    return { pilots: Math.round(pilots), cabin: Math.round(cabin), mechanics: Math.round(mech), ground: Math.round(ground), office: Math.round(office) };
  };
  E.unionStrength = (al, yf) => { const nat = E.nationality(al, yf); if (W.SOVIET_BLOC[nat] && yf < 1991) return 0.1; const base = { "United States": 0.6, "United Kingdom": 0.8, France: 0.9, Italy: 0.9, Germany: 0.7, Spain: 0.7, Australia: 0.7, Canada: 0.6, Japan: 0.4 }[nat]; return base !== undefined ? base : 0.5; };
  E.moraleTarget = (al, k, profitable) => clamp(55 + 70 * (al.staff.pay[k] - 1) + 8 * (al.staff.training - 1) + (profitable ? 5 : -8), 0, 100);
  const payOf = (al, k) => al.staff ? al.staff.pay[k] : 1;
  const morale = (al, k) => al.staff ? al.staff.morale[k] : 65;

  // ---------- banks and loans ----------
  E.prime = yf => interp(W.PRIME, yf) / 100;
  function annuity(P, rate, n) { const i = rate / 26; return i <= 0 ? P / n : P * i / (1 - Math.pow(1 + i, -n)); }
  E.debt = (st, al) => al.loans.reduce((s, l) => s + E.toBase(l.prin, E.yearFrac(st.turn)), 0);
  E.ownedValue = (st, al) => { const yf = E.yearFrac(st.turn); return al.fleet.filter(p => p.owned).reduce((s, p) => s + E.aircraftValue(p.type, yf - p.built, yf, p.cond), 0); };
  E.orderValue = al => al.orders.reduce((s, o) => s + o.paid, 0);
  E.netWorth = (st, al) => al.cash + E.ownedValue(st, al) + E.orderValue(al) - E.debt(st, al);
  E.banks = function (st, al) {
    const yf = E.yearFrac(st.turn), owned = E.ownedValue(st, al), debt = E.debt(st, al);
    const yr = al.history.slice(-26), profit = yr.reduce((s, h) => s + h.profit, 0), rev = yr.reduce((s, h) => s + h.revenue, 0);
    const U = Math.max(3e6, al.cash + owned - debt), rated = al.history.length >= 13;
    const list = [
      { name: "Atlas Commercial Bank", spread: 0.015, years: 5, cap: rated && profit > 0 ? 0.4 * U + 0.8 * profit : 0, need: "Six months of trading and a profit over the last year" },
      { name: "Meridian Aircraft Finance", spread: 0.01, years: 12, cap: 0.7 * owned, need: "Secured on aircraft you own, up to 70% of value" },
      { name: "Harbour & Co. Merchant Bank", spread: 0.04, years: 3, cap: 0.5 * U + 0.1 * rev, need: "Lends to anyone, at a price" },
      { name: "Crown Trust Bank", spread: 0.022, years: 8, cap: al.brand >= 35 ? 0.6 * U + 0.15 * rev : 0, need: "A well-known brand (35+)" },
    ];
    for (const b of list) {
      if (al.cash < 0) b.cap *= 0.5;
      b.rate = E.prime(yf) + b.spread;
      b.capNom = Math.max(0, E.nominal(b.cap, yf));
      b.owedNom = al.loans.filter(l => l.bank === b.name).reduce((s, l) => s + l.prin, 0);
      b.availNom = Math.max(0, b.capNom - b.owedNom);
    }
    return list;
  };
  E.act.borrow = function (st, al, bankName, nominalAmt) {
    const yf = E.yearFrac(st.turn), b = E.banks(st, al).find(x => x.name === bankName); if (!b) return "No such bank";
    nominalAmt = Math.floor(nominalAmt);
    if (!(nominalAmt > 0)) return "Enter an amount";
    if (nominalAmt > b.availNom + 1) return `${bankName} will lend at most ${Math.floor(b.availNom).toLocaleString("en-US")} more`;
    const n = b.years * 26;
    al.loans.push({ id: nid(st), bank: b.name, prin: nominalAmt, rate: b.rate, left: n, pay: annuity(nominalAmt, b.rate, n), start: st.turn });
    const base = E.toBase(nominalAmt, yf); al.cash += base; ledger(al, "loansIn", base);
    return null;
  };
  E.act.payoff = function (st, al, loanId) {
    const l = al.loans.find(x => x.id === loanId); if (!l) return "Not found";
    const cost = E.toBase(l.prin, E.yearFrac(st.turn)); if (al.cash < cost) return "Not enough cash to repay it";
    al.cash -= cost; ledger(al, "loansOut", -cost); al.loans = al.loans.filter(x => x !== l); return null;
  };
  E.overdraftRate = yf => E.prime(yf) + 0.07;
  E.bankruptFloor = (st, al) => -(0.35 * E.ownedValue(st, al) + 0.1 * al.history.slice(-26).reduce((s, h) => s + h.revenue, 0) + 1.5e6);

  // ---------- brand, advertising, maintenance ----------
  E.adSpend = (al, level, yf) => { if (!level) return 0; const rev = al.history.slice(-6).reduce((s, h) => s + h.revenue, 0) / Math.max(1, Math.min(6, al.history.length)); const floor = 15000 * clamp(al.fleet.length / 10, 0.2, 1) * (yf ? clamp(wageCountryOf(al, yf) / 0.6, 0.3, 1.5) : 1); return Math.max(floor, 0.008 * rev) * Math.pow(level, 1.6); };
  const presence = al => { const f = al.routes.reduce((s, r) => s + E.routeFreq(r), 0); return clamp(Math.log10(1 + f) / 3.3, 0.08, 1); };
  E.adPoints = (al, level) => 16 * (1 - Math.exp(-0.22 * level)) * (0.35 + 0.65 * presence(al));
  E.SPONSOR = [0, 1, 2, 3];
  E.sponsorCost = (st, al, lv) => lv ? [0, 80000, 250000, 700000][lv] * wageCountryOf(al, E.yearFrac(st.turn)) : 0;
  E.brandParts = function (st, al, adLevel = al.adLevel, maint = al.maint) {
    const yf = E.yearFrac(st.turn);
    const flightsW = al.routes.reduce((s, r) => s + E.routeFreq(r), 0);
    const fleetComfort = al.fleet.length ? al.fleet.reduce((s, p) => s + comfort(p.type, yf, p.cond), 0) / al.fleet.length : 0.75;
    const cond = al.fleet.length ? al.fleet.reduce((s, p) => s + p.cond, 0) / al.fleet.length : 85;
    const years = al.history.length / 26, cab = morale(al, "cabin"), grd = morale(al, "ground");
    const parts = { age: 10 * (1 - Math.exp(-years / 8)), ads: E.adPoints(al, adLevel) + 3 * (al.prog.sponsor || 0), size: 30 * Math.min(1, Math.log10(1 + flightsW) / 3.6),
      service: 22 * clamp((fleetComfort - 0.55) / 0.5, 0, 1) * clamp(0.8 + 0.2 * maint, 0.85, 1.1) * (0.85 + 0.15 * (al.prog.catering || 1) / 2) * (0.85 + 0.3 * cab / 100),
      reliability: 12 * clamp((cond - 40) / 55, 0, 1) * (0.85 + 0.3 * grd / 100) - (al.strikePenalty || 0) };
    const target = Math.max(0, Object.values(parts).reduce((a, b) => a + b, 0));
    const rate = target > al.brand ? BRAND_UP : BRAND_DOWN;
    return { parts, target, perTurn: (target - al.brand) * rate };
  };
  const BRAND_UP = 0.012, BRAND_DOWN = 0.03;
  E.condDelta = (al, p, yf, maint, usage, maintBase) => -(0.5 + 0.04 * (yf - p.built)) * (0.4 + 0.6 * usage) + 1.3 * (maint - 0.6) + (maintBase ? 0.4 : 0) + (morale(al, "mechanics") - 60) / 150;
  E.brandLabel = b => b < 12 ? "Unknown" : b < 25 ? "Local name" : b < 40 ? "Known" : b < 55 ? "Respected" : b < 70 ? "Household name" : "Iconic";
  E.maintAgeFactor = age => 1 + 0.025 * age + 0.0022 * age * age;

  // ---------- costs ----------
  const GEN_MAINT = { P: 1.15, T1: 1.4, J1: 2.2, J2: 1.2, T2: 1.0, J3: 1.0, J4: 0.85 };
  const OVERHEAD = { 1945: 0.11, 1975: 0.10, 2000: 0.07, 2025: 0.06, 2030: 0.06 };
  const DISTRIB = { 1945: 0.11, 1995: 0.11, 2000: 0.09, 2005: 0.05, 2010: 0.03, 2030: 0.03 };
  function homeGdp(al, yf) { const c = CI[al.home]; return c.g45 * Math.pow(c.g30 / c.g45, clamp((yf - 1945) / 85, 0, 1)); }
  function wageCountryOf(al, yf) { return wageEra(yf) * clamp(Math.pow(homeGdp(al, yf) / usGdp(yf), 0.6), 0.25, 1.1); }
  E.wageFactor = wageCountryOf;
  function tripCost(st, al, type, r, yf, pax, revenue, age, wf, base) {
    const a = ACI[type], c = { fuel: 0, pilots: 0, cabin: 0, maintenance: 0, airport: 0, navigation: 0, service: 0, sales: 0, insurance: 0 };
    const mb = base && E.amen(al, base).maintBase ? 0.85 : 1;
    const rate = 21 * Math.pow(a.seatsMax, 0.7) * GEN_MAINT[a.gen] * E.maintAgeFactor(Math.min(age, 40)) * al.maint * mb * (0.6 + 0.4 * payOf(al, "mechanics"));
    const cat = [0, 0.7, 1, 1.5][al.prog.catering || 1] * (E.amen(al, r.a).catering ? 0.8 : 1);
    for (const [x, y, d] of E.legs(r)) {
      const bh = d / a.speed + 0.42;
      c.fuel += bh * a.burn / 3.03 * fuelBase(yf);
      c.pilots += bh * a.cockpit * 200 * wf * payOf(al, "pilots");
      c.cabin += bh * Math.ceil(a.seatsMax / 45) * 60 * wf * payOf(al, "cabin");
      c.maintenance += (bh + 0.6) * rate;
      c.airport += (4.5 * a.seatsMax * E.LEVEL_FEE[E.airport(st, y).level] + 1.8 * a.seatsMax) * (E.amen(al, y).ground ? 0.9 : 1) * (0.8 + 0.2 * payOf(al, "ground"));
      c.navigation += 0.65 * d * Math.sqrt(a.seatsMax / 150);
      if (r.svc) { const S = E.SERVICE, h = clamp(bh / 2, 0.5, 2.5); c.service += pax * (2.5 + (S.meal[r.svc.meal].cost * h + S.drink[r.svc.drink].cost * h + S.extra[r.svc.extra].cost) * (E.amen(al, r.a).catering ? 0.8 : 1)); }
      else c.service += pax * (2.5 + 1.6 * bh) * cat;
    }
    c.airport += pax * (6 + (yf >= 2002 ? 5 : 0)) * E.LEVEL_FEE[E.airport(st, r.a).level];
    c.sales = revenue * interp(DISTRIB, yf);
    c.insurance = pax * 1.2;
    return c;
  }
  const MAIL_RATE = { 1945: 6.0, 1955: 4.5, 1970: 2.5, 1990: 1.4, 2010: 1.0, 2025: 0.9, 2030: 0.9 };
  const CARGO_RATE = { 1945: 2.5, 1960: 1.8, 1970: 1.2, 1990: 0.7, 2010: 0.5, 2025: 0.45, 2030: 0.45 };
  E.mailRate = yf => interp(MAIL_RATE, yf); E.cargoRate = yf => interp(CARGO_RATE, yf);

  // ---------- passenger choice between airlines, flight by flight ----------
  const brandF = b => 0.4 + 1.2 * b / 100;
  const COMP_ERA = { 1945: 1.2, 1955: 1.3, 1965: 1.4, 1980: 1.55, 2000: 1.8, 2030: 1.8 };
  const SEATS_ERA = { 1945: 25, 1955: 45, 1965: 80, 1975: 120, 1990: 140, 2010: 150, 2030: 160 };
  const FREQ_ALPHA = [0.8, 1.0, 1.0, 1.4];
  E.incumbentFreq = (Q, yf) => Math.max(1, Q / (interp(SEATS_ERA, yf) * 0.7));
  E.maturity = (r, turn) => r.opened === undefined ? 0.3 : clamp(0.3 + 0.7 * (1 - Math.exp(-(turn - r.opened) / 15)), 0.3, 1);
  // how much each passenger type likes a departure time (local) and arrival time
  function timeAppeal(t, depLocal, arrLocal, blkMin) {
    const h = depLocal / 60, ha = arrLocal / 60, long = blkMin > 360;
    let dep;
    if (t === 3) dep = h < 5 ? 0.08 : h < 6 ? 0.35 : h < 9.5 ? 1.35 : h < 16 ? 0.75 : h < 20 ? 1.2 : h < 22.5 ? 0.45 : 0.08;
    else if (t === 0) dep = h < 5 ? 0.3 : h < 7 ? 0.75 : h < 21 ? 1 : h < 23 ? 0.8 : 0.4;
    else dep = h < 5 ? 0.12 : h < 7 ? 0.55 : h < 20 ? 1 : h < 23 ? 0.65 : 0.2;
    if (long && (h >= 18 || h < 1)) dep = Math.max(dep, 1);
    const arr = !long && (ha < 5.5 || ha >= 23.5) ? 0.55 : 1;
    return dep * arr;
  }
  E.timeAppeal = timeAppeal;
  E.pairKey = (a, b) => a < b ? a + "|" + b : b + "|" + a;
  function pairIndex(st) {
    if (st._pairIdx) return st._pairIdx;
    const idx = new Map();
    for (const al of st.airlines) { if (al.status !== "active") continue; for (const r of al.routes) { if (!r.flights.length || r.suspended) continue; const k = E.pairKey(r.a, r.b); if (!idx.has(k)) idx.set(k, []); idx.get(k).push({ al, r }); } }
    return st._pairIdx = idx;
  }
  E.pairIndex = pairIndex;
  // evaluate one city pair for every airline flying it; returns per-route weekly results
  function evalPair(st, key, turn, offers) {
    const [x, y] = key.split("|"), yf = E.yearFrac(turn), mk = market(x, y, turn), d0 = dist(x, y);
    const def = E.defaultFares(d0, yf), mixv = mix(yf, mk.tourShare || 0, mk.bizShare || 0), cal = E.calendar(x, y, turn);
    const comp = interp(COMP_ERA, yf), Finc = E.incumbentFreq(mk.Q, yf) / 7;
    const homeX = sovereign(x, yf), homeY = sovereign(y, yf), natOf = al => { if (al._natT !== st.turn) { al._natT = st.turn; al._nat = E.nationality(al, yf); } return al._nat; };
    const res = new Map();
    const condOf = new Map();
    // pre-compute each offer's flights in both directions
    const O = offers.map(({ al, r }) => {
      const trips = E.trips(st, al, r), out = r.a === x;
      const dirs = [0, 1].map(dir => {
        const fl = [];
        for (const t of trips) {
          const fwd = (dir === 0) === out; // dir 0 is x->y
          const day = fwd ? t.day : t.retDay, dl = fwd ? t.tLocal : t.retLocal, aL = fwd ? t.arrLocal : t.arrALocal;
          const p = E.planeById(al, t.plane);
          fl.push({ day, ap: [0, 1, 2, 3].map(k => timeAppeal(k, dl, aL, t.blk)), cap: { F: t.cfg.F, J: t.cfg.J, Y: t.cfg.Y }, car: { F: 0, J: 0, Y: 0 }, comfort: comfort(t.type, yf, p ? p.cond : 85) * (0.85 + 0.3 * morale(al, "cabin") / 100) * cabComfort(p, t.blk, yf), seat: seatF(p, t.blk, yf) });
        }
        return fl;
      });
      const nf = dirs[0].length || 1, cf = (dirs[0].reduce((s, f) => s + f.comfort, 0) / nf) || 1;
      const stops = (r.stops || []).length, dflown = E.routeDist(r), tF = 1 / (1 + 0.35 * stops) * Math.min(1, d0 * 1.08 / dflown);
      const seatsW = dirs[0].reduce((s, f) => s + f.cap.F + f.cap.J + f.cap.Y, 0);
      const prem = dirs[0].some(f => f.cap.J > 0) ? "J" : dirs[0].some(f => f.cap.F > 0) ? "F" : null;
      const lounge = E.amen(al, x).lounge || E.amen(al, y).lounge;
      const sf = dirs[0].length ? dirs[0].reduce((s, f) => s + f.seat, 0) / dirs[0].length : 1, blk0 = trips.length ? trips[0].blk : 120, sv = E.svcValue(r.svc, blk0, yf);
      const A = [0, 1, 2, 3].map(t => {
        const cls = t === 3 && prem ? prem : "Y", ratio = def[cls] > 0 && r.fares[cls] > 0 ? def[cls] / r.fares[cls] : 1;
        let a = Math.pow(ratio, ELAST[t]) * Math.pow(brandF(al.brand), BRANDW[t]) * Math.pow(tF, TIMEW[t]) * Math.pow(cf, COMFW[t]) * E.maturity(r, turn);
        if (al.prog.ffp && (t === 1 || t === 3)) a *= 1.12;
        if (r.svc) a *= 1 + sv * [0.4, 0.8, 1.6, 1.2][t]; else if (t === 2) a *= [1, 0.93, 1, 1.08][al.prog.catering || 1];
        if (t === 3 && prem) a *= sf;
        if (lounge && t === 3) a *= 1.1;
        if (al.hubs[x] === "hub" || al.hubs[y] === "hub") a *= 1.05;
        if (homeX === natOf(al) || homeY === natOf(al)) a *= [1.25, 1.7, 1.35, 1.6][t]; // travellers favour their own country's airline
        return a;
      });
      return { al, r, dirs, A, seatsW, prem, out };
    });
    const simSeats = O.reduce((s, o) => s + o.seatsW, 0);
    const fade = clamp(1 - simSeats / (mk.Q * 1.3 + 1), 0.22, 1);
    for (const o of O) res.set(o.r, { pax: 0, cls: { F: 0, J: 0, Y: 0 }, dem: 0, seats: 0, rev: 0, share: 0, dirs: [null, null], o });
    for (let dir = 0; dir < 2; dir++) {
      for (let d = 0; d < 7; d++) {
        for (let t = 0; t < 4; t++) {
          const D = mk.Q * mixv[t] * E.dayProfile(t)[d] / 7 * (BIZFRAC[t] * cal.biz + (1 - BIZFRAC[t]) * cal.leis);
          if (D <= 0) continue;
          const W = O.map(o => { const S = o.dirs[dir].reduce((s, f) => s + (f.day === d ? f.ap[t] : 0), 0); return S > 0 ? o.A[t] * Math.pow(S, FREQ_ALPHA[t]) : 0; });
          const R = comp * fade * Math.pow(Finc, FREQ_ALPHA[t]);
          const tot = W.reduce((a, b) => a + b, 0) + R;
          O.forEach((o, i) => {
            if (!W[i]) return;
            const want = D * W[i] / tot, R0 = res.get(o.r);
            R0.dem += want;
            const split = {};
            if (t === 3 && o.prem) { const hasF = o.dirs[dir].some(f => f.cap.F > 0), hasJ = o.dirs[dir].some(f => f.cap.J > 0); if (hasF && hasJ) { split.F = 0.2; split.J = 0.8; } else split[o.prem] = 1; }
            else if (t === 2 && o.prem === "J") { split.Y = 0.95; split.J = 0.05; } else split.Y = 1;
            const fls = o.dirs[dir].filter(f => f.day === d), apTot = fls.reduce((s, f) => s + f.ap[t], 0);
            for (const k in split) {
              const wk = want * split[k]; let got = 0;
              // first choice by time appeal; half of those who miss out take another of this airline's flights that day
              for (const f of fls) { const take = Math.min(wk * f.ap[t] / apTot, f.cap[k] - f.car[k]); if (take > 0) { f.car[k] += take; got += take; } }
              let spill = (wk - got) * 0.5;
              for (const f of fls) { if (spill <= 0) break; const take = Math.min(spill, f.cap[k] - f.car[k]); if (take > 0) { f.car[k] += take; spill -= take; } }
            }
          });
        }
      }
    }
    // tally
    for (const o of O) {
      const R0 = res.get(o.r); let seats = 0;
      for (let dir = 0; dir < 2; dir++) {
        const byDay = [0, 1, 2, 3, 4, 5, 6].map(() => ({ seats: 0, pax: 0, n: 0 }));
        for (const f of o.dirs[dir]) { const s = f.cap.F + f.cap.J + f.cap.Y, p = f.car.F + f.car.J + f.car.Y; seats += s; R0.cls.F += f.car.F; R0.cls.J += f.car.J; R0.cls.Y += f.car.Y; byDay[f.day].seats += s; byDay[f.day].pax += p; byDay[f.day].n++; }
        R0.dirs[dir] = byDay;
      }
      R0.seats = seats; R0.pax = R0.cls.F + R0.cls.J + R0.cls.Y;
      R0.rev = R0.cls.F * o.r.fares.F + R0.cls.J * o.r.fares.J + R0.cls.Y * o.r.fares.Y;
      R0.share = R0.dem / Math.max(1e-9, mk.Q * 2);
      R0.mail = Math.min(mk.mail * 2 * R0.share * 1.5, o.dirs[0].length * 2 * ACI[(o.r.flights[0] && (E.planeById(o.al, o.r.flights[0].plane) || {}).type) || "Douglas DC-3/C-47"].holdKg / 1000 * 0.6);
      R0.cargo = Math.min(mk.cargo * 2 * R0.share, Math.max(0, o.dirs[0].length * 2 * 2 - R0.mail));
      R0.market = mk.Q; R0.rivals = O.length - 1; R0.lf = seats ? R0.pax / seats : 0;
    }
    return { res, mk, O };
  }
  E.evalPair = evalPair;
  function routeCosts(st, al, r, paxW, revW, yf, wf) {
    const rc = {}, trips = E.trips(st, al, r);
    const seatsAll = trips.reduce((s, t) => s + E.cfgSeats(t.cfg), 0) * 2 || 1;
    for (const t of trips) {
      const p = E.planeById(al, t.plane), sh = E.cfgSeats(t.cfg) / seatsAll;
      const c = tripCost(st, al, t.type, r, yf, paxW * sh, revW * sh, p ? yf - p.built : 5, wf, p && p.base);
      for (const k in c) rc[k] = (rc[k] || 0) + c[k] * 2 * (k === "sales" ? 1 : E.COSTF);
    }
    return rc;
  }
  E.COSTF = 1.15;
  // estimate for a route being edited (it replaces the airline's current version)
  E.estimate = function (st, al, r) {
    const turn = st.turn, yf = E.yearFrac(turn), d0 = dist(r.a, r.b);
    const mk = market(r.a, r.b, turn);
    if (!r.flights || !r.flights.length) return { market: mk.Q, d: E.routeDist(r), d0, def: E.defaultFares(d0, yf), empty: true, mk, rivals: (pairIndex(st).get(E.pairKey(r.a, r.b)) || []).filter(x => x.al !== al) };
    const rr = Object.assign({}, r, { opened: r.opened === undefined ? turn : r.opened, id: r.id || -1 });
    const offers = (pairIndex(st).get(E.pairKey(r.a, r.b)) || []).filter(x => !(x.al === al && x.r.id === r.id)).concat([{ al, r: rr }]);
    const { res } = evalPair(st, E.pairKey(r.a, r.b), turn, offers);
    const R0 = res.get(rr), rc = routeCosts(st, al, rr, R0.pax, R0.rev, yf, wageCountryOf(al, yf));
    const revW = R0.rev + (R0.mail * E.mailRate(yf) + R0.cargo * E.cargoRate(yf)) * d0;
    const cost = Object.values(rc).reduce((a, b) => a + b, 0) + (R0.mail + R0.cargo) * 170;
    const out = r.a === E.pairKey(r.a, r.b).split("|")[0];
    // passengers connecting through your hubs: assume about the same as last turn, if there's room
    const L = r.id && al.last && al.last.routes && al.last.routes[r.id], cw0 = L && L.paxConn ? L.paxConn / 2 : 0;
    const conn = Math.min(cw0, Math.max(0, R0.seats - R0.pax)), connRev = cw0 ? (L.connRev || 0) / 2 * conn / cw0 : 0;
    return { market: mk.Q, d: E.routeDist(r), d0, def: E.defaultFares(d0, yf), mk, local: R0.pax, conn, pax: R0.pax + conn, seats: R0.seats, lf: R0.seats ? (R0.pax + conn) / R0.seats : 0, rev: revW + connRev, cost, profit: revW + connRev - cost, dem: R0.dem, mail: R0.mail, cargo: R0.cargo,
      days: out ? R0.dirs : [R0.dirs[1], R0.dirs[0]], mat: E.maturity(rr, turn), rivals: offers.filter(x => x.al !== al), share: R0.share };
  };

  // ---------- acquisitions ----------
  // state-owned flag carriers are only sold when they are actually bankrupt, or once privatisation starts (late 1980s)
  E.distressed = (st, al) => al.status === "active" && !al.player && (al.bankruptUntil || ((al.kind !== "flag" || E.yearFrac(st.turn) >= 1987) && (al.cash < 0 || al.negRun > 2 || (al.history.length >= 13 && al.history.slice(-13).reduce((s, h) => s + h.profit, 0) < 0))));
  E.price = (st, al) => { const assets = Math.max(0, al.cash) + E.ownedValue(st, al) + E.orderValue(al), debt = E.debt(st, al) + Math.max(0, -al.cash);
    const network = al.routes.reduce((s, r) => s + E.routeFreq(r), 0) * 20000 * wageCountryOf(al, E.yearFrac(st.turn)) + al.brand * 40000;
    return Math.max(0.05 * assets + 250000, (assets - debt + network) * (al.status === "bankrupt" ? 0.5 : E.distressed(st, al) ? 0.75 : 1.2)); };
  // buyer takes over target: mode "merge" folds it in; "sub" keeps it running under its own name
  E.act.buyAirline = function (st, buyer, target, mode = "merge") {
    if (!E.distressed(st, target) && target.status !== "bankrupt") return `${target.name} isn't for sale`;
    const price = E.price(st, target); if (buyer.cash < price) return "Not enough cash";
    buyer.cash -= price; ledger(buyer, "acquisitions", -price);
    if (mode === "sub") { target.owner = buyer.id; target.status = "active"; target.negRun = 0; if (target.cash < 0) { buyer.cash += target.cash; ledger(buyer, "acquisitions", target.cash); target.cash = 0; } E.addNews(st, `${buyer.name} bought ${target.name}; it keeps flying under its own name.`, "info", buyer.id); st._pairIdx = null; return null; }
    E.merge(st, buyer, target);
    E.addNews(st, `${buyer.name} bought ${target.name} and merged it into its own airline.`, "info", buyer.id);
    return null;
  };
  E.merge = function (st, buyer, target) {
    const yf = E.yearFrac(st.turn);
    buyer.cash += target.cash; ledger(buyer, "acquisitions", target.cash);
    buyer.loans.push(...target.loans);
    const integration = 0.04 * E.ownedValue(st, target) + 300000 * wageCountryOf(buyer, yf); buyer.cash -= integration; ledger(buyer, "acquisitions", -integration);
    for (const p of target.fleet) { p.name = (buyer.code || "Ship") + " " + buyer.shipNo++; buyer.fleet.push(p); }
    buyer.orders.push(...target.orders);
    for (const r of target.routes) { if (buyer.routes.some(x => E.pairKey(x.a, x.b) === E.pairKey(r.a, r.b))) continue; r.id = nid(st); buyer.routes.push(r); }
    for (const c of target.offices) if (!buyer.offices.includes(c)) buyer.offices.push(c);
    for (const c in target.hubs) if (!buyer.hubs[c]) buyer.hubs[c] = target.hubs[c] === "hub" ? "focus" : target.hubs[c];
    buyer.brand = Math.max(buyer.brand, buyer.brand * 0.8 + target.brand * 0.2);
    target.status = "merged"; target.fleet = []; target.routes = []; target.loans = []; target.orders = []; target.mergedInto = buyer.id; target.ended = st.turn;
    st._pairIdx = null;
  };
  E.act.sellSub = function (st, owner, sub) {
    if (sub.owner !== owner.id) return "Not yours";
    const v = Math.max(0, E.netWorth(st, sub)) * 0.9 + sub.brand * 30000; owner.cash += v; ledger(owner, "acquisitions", v); sub.owner = null;
    E.addNews(st, `${owner.name} sold ${sub.name}.`, "info", owner.id); return null;
  };
  E.liquidate = function (st, al) {
    const yf = E.yearFrac(st.turn);
    for (const p of al.fleet) if (p.owned) (st.liquidated = st.liquidated || []).push({ id: nid(st), type: p.type, age: Math.round(yf - p.built), cond: Math.round(p.cond), cfg: p.cfg, price: E.aircraftValue(p.type, yf - p.built, yf, p.cond) * 0.75, seller: `${al.name} (liquidators)` });
    al.status = "gone"; al.fleet = []; al.routes = []; al.orders = []; al.ended = st.turn; st._pairIdx = null;
  };

  // ---------- turn processing ----------
  E.COST_GROUPS = { fuel: "Fuel", pilots: "Pilots", cabin: "Cabin crew", maintenance: "Maintenance", airport: "Airports and air traffic control", navigation: "Airports and air traffic control",
    service: "Passenger service and sales", sales: "Passenger service and sales", insurance: "Passenger service and sales", cargoHandling: "Passenger service and sales",
    hullInsurance: "Aircraft ownership", leases: "Aircraft ownership", depreciation: "Aircraft ownership",
    stations: "Stations, hubs and amenities", amenities: "Stations, hubs and amenities", hq: "Head office and staff", programs: "Marketing and programs", advertising: "Marketing and programs", interest: "Interest" };
  E.FLOW_NAMES = { buyAircraft: "Used aircraft bought", sellAircraft: "Aircraft sold", aircraftPayments: "Payments on new aircraft", leaseDeposits: "Lease deposits", leasePenalty: "Lease returns", offices: "New offices", hubs: "New hubs", amenities: "Hub amenities built", loansIn: "Loans drawn", loansOut: "Loan repayments", acquisitions: "Airlines bought and sold", bailout: "Government support", delivered: "Paid on delivery" };
  function processAirline(st, al, rep, results, conn, yf, wf) {
    const turn = st.turn, K = 2;
    const addCost = (k, v) => { rep.cost[k] = (rep.cost[k] || 0) + v; };
    const pt = E.planeTrips(st, al);
    for (const r of al.routes) {
      if (r.suspended) { rep.routes[r.id] = { suspended: r.suspended }; continue; }
      const R0 = results.get(r); if (!R0) continue;
      const c0 = conn.get(r) || { pax: 0, rev: 0 }, room = Math.max(0, R0.seats - R0.pax), cf = c0.pax > room ? room / c0.pax : 1;
      const c = { pax: c0.pax * cf, rev: c0.rev * cf };
      const d0 = dist(r.a, r.b), revPax = R0.rev + c.rev, revMail = R0.mail * E.mailRate(yf) * d0, revCargo = R0.cargo * E.cargoRate(yf) * d0;
      const pax = R0.pax + c.pax, rev = revPax + revMail + revCargo;
      const rc = routeCosts(st, al, r, pax, rev, yf, wf); rc.cargoHandling = (R0.mail + R0.cargo) * 170;
      const cost = Object.values(rc).reduce((a, b) => a + b, 0);
      for (const k in rc) addCost(k, rc[k] * K);
      rep.rev.pax += revPax * K; rep.rev.mail += revMail * K; rep.rev.cargo += revCargo * K;
      for (const k of ["F", "J", "Y"]) rep.revCls[k] += R0.cls[k] * r.fares[k] * K;
      rep.revCls.conn += c.rev * K;
      rep.pax += pax * K; rep.rpk += pax * E.routeDist(r) * K; rep.ask += R0.seats * E.routeDist(r) * K;
      rep.routes[r.id] = { d: E.routeDist(r), paxLocal: R0.pax * K, paxConn: c.pax * K, connRev: c.rev * K, pax: pax * K, seats: R0.seats * K, lf: R0.seats ? pax / R0.seats : 0, demand: R0.dem * K,
        mail: R0.mail * K, cargo: R0.cargo * K, rev: rev * K, cost: cost * K, profit: (rev - cost) * K, market: R0.market * 2 * K, share: R0.share, rivals: R0.rivals, flights: E.routeFreq(r) * K, maturity: E.maturity(r, turn), days: R0.dirs };
    }
    let depreciation = 0;
    for (const p of al.fleet) {
      const age = yf - p.built, value = E.aircraftValue(p.type, age, yf, p.cond);
      addCost("hullInsurance", value * 0.01 * interp(TBL5, yf) / 26);
      if (!p.owned) addCost("leases", p.lease.perTurn);
      const hrs = (pt[p.id] || []).reduce((s, t) => s + 2 * t.blk / 60, 0), usage = Math.min(1, hrs / 100);
      if (!hrs) p.base = (al.routes.some(r => r.flights.some(f => f.plane === p.id)) ? p.base : null);
      p.cond = clamp(p.cond + E.condDelta(al, p, yf, al.maint, usage, p.base && E.amen(al, p.base).maintBase), 15, 100);
      addCost("maintenance", 0.006 * E.newPrice(p.type) / 26 * E.maintAgeFactor(Math.min(age, 40)) * al.maint * (usage ? 1 : 1.3) * (0.6 + 0.4 * payOf(al, "mechanics")));
      if (p.owned) depreciation += Math.max(0, value - E.aircraftValue(p.type, age + 1 / 26, yf + 1 / 26, p.cond));
    }
    addCost("depreciation", depreciation);
    const dep = E.departures(st, al);
    let stations = 0;
    for (const id of al.offices) stations += (16000 + 450 * (dep[id] || 0)) * wf * (foreign(st, al, id) ? 1.5 : 1) * (0.8 + 0.2 * payOf(al, "ground"));
    for (const id in al.hubs) stations += (al.hubs[id] === "hub" ? 25000 + 260 * (dep[id] || 0) : 8000 + 130 * (dep[id] || 0)) * wf;
    addCost("stations", stations);
    let amen = 0; for (const c in al.amenities) for (const k in al.amenities[c]) if (al.amenities[c][k] && al.hubs[c]) amen += E.amenCost(st, al, k, c).run; else if (al.amenities[c][k] && !al.hubs[c]) al.amenities[c][k] = false;
    addCost("amenities", amen);
    const revenue = rep.rev.pax + rep.rev.mail + rep.rev.cargo;
    addCost("hq", ((45000 + 3500 * Math.pow(al.fleet.length, 1.2) + 6000 * Math.pow(al.offices.length, 1.15)) * wf + interp(OVERHEAD, yf) * revenue) * payOf(al, "office") * (0.95 + 0.05 * (al.staff.training || 1)));
    addCost("advertising", E.adSpend(al, al.adLevel, yf));
    addCost("programs", (al.prog.ffp ? 0.015 * revenue : 0) + E.sponsorCost(st, al, al.prog.sponsor || 0) + Math.max(0, (al.staff.training - 1)) * 0.01 * revenue);
    let principal = 0;
    for (const l of al.loans) {
      const interest = l.prin * l.rate / 26, pay = Math.min(l.pay, l.prin + interest);
      addCost("interest", E.toBase(interest, yf)); principal += E.toBase(pay - interest, yf);
      l.prin = Math.max(0, l.prin - (pay - interest)); l.left--;
    }
    if (al.cash < 0) addCost("interest", -al.cash * E.overdraftRate(yf) / 26);
    al.loans = al.loans.filter(l => l.left > 0 && l.prin > 0.5);
    let capex = 0;
    for (const o of al.orders) for (const it of o.items) if (it.left > 0 && it.t > turn) { const pay = it.left / (it.t - turn); it.left -= pay; capex += pay; o.paid += pay; }
    // strikes
    rep.strike = null; al.strikePenalty = Math.max(0, (al.strikePenalty || 0) - 0.5);
    const union = E.unionStrength(al, yf);
    for (const k of ["pilots", "cabin", "mechanics", "ground"]) {
      const m = al.staff.morale[k];
      if (m < 35 && Math.random() < (35 - m) / 35 * 0.15 * union) {
        const cut = 0.3 + Math.random() * 0.4; rep.strike = { k, cut };
        for (const kk in rep.rev) rep.rev[kk] *= 1 - cut; for (const kk in rep.revCls) rep.revCls[kk] *= 1 - cut; rep.pax *= 1 - cut;
        al.strikePenalty = 8; al.staff.morale[k] = Math.min(100, m + 15);
        E.addNews(st, `${al.name}: ${k === "cabin" ? "cabin crew" : k} strike cancels ${Math.round(cut * 100)}% of flights.`, "bad", al.id);
        break;
      }
    }
    const rev2 = rep.rev.pax + rep.rev.mail + rep.rev.cargo;
    const costs = Object.values(rep.cost).reduce((a, b) => a + b, 0);
    rep.revenue = rev2; rep.costs = costs; rep.profit = rev2 - costs; rep.principal = principal; rep.capex = capex; rep.depreciation = depreciation;
    // state support: governments cover much of a flag carrier's losses (less so after privatisation waves)
    if (al.kind === "flag" && !al.player && rep.profit < 0) { const cover = Math.min(-rep.profit * (yf < 1990 ? 0.8 : 0.4), (0.3 * rep.revenue + 80000 * wf)); al.cash += cover; ledger(al, "bailout", cover); }
    al.cash += rep.profit + depreciation - principal - capex;
    ledger(al, "aircraftPayments", -capex); ledger(al, "loansOut", -principal);
    rep.flow = al.flow; al.flow = {};
    rep.cashFlow = rep.profit + depreciation + Object.values(rep.flow).reduce((a, b) => a + b, 0);
    // staff morale drifts toward what pay and results justify
    for (const k of PAY_KEYS) al.staff.morale[k] += (E.moraleTarget(al, k, rep.profit > 0) - al.staff.morale[k]) * 0.12;
    const bp = E.brandParts(st, al);
    al.brand = clamp(al.brand + bp.perTurn, 0, 100);
    rep.brandTarget = bp.target;
    al.history.push({ turn, date: rep.date, revenue: rev2, costs, profit: rep.profit, cash: al.cash, debt: E.debt(st, al), pax: rep.pax, brand: al.brand, rpk: rep.rpk, ask: rep.ask, cost: al.player ? rep.cost : undefined, capex, fleet: al.fleet.length, routes: al.routes.length });
    if (al.history.length > (al.player ? 3000 : 120)) al.history.shift();
    if (al.player && al.history.length > 80) for (const h of al.history.slice(0, -80)) delete h.cost;
    if (al.player) { const copy = Object.assign({}, rep); delete copy.routes; (al.reps = al.reps || []).push(copy); if (al.reps.length > 60) al.reps.shift(); }
    al.last = al.player || st._debug ? rep : { revenue: rev2, profit: rep.profit, pax: rep.pax, lf: rep.ask ? rep.rpk / rep.ask : 0, routes: rep.routes };
  }
  E.endTurn = function (st) {
    if (st.over) return;
    const turn = st.turn, yf = E.yearFrac(turn);
    for (const e of W.EVENTS) if (e.t0 === turn && !e.silent && e.text) E.addNews(st, `${e.title}. ${e.text}`, e.type === "news" ? "info" : "bad");
    for (const s of E.scheduled) if (!st.announced[s.title + s.start] && s.t0 - turn <= 52 && s.t0 > turn) { st.announced[s.title + s.start] = 1; E.addNews(st, `Coming up: ${s.title} in ${s.cities.map(i => CI[i].name).join(", ")} (${s.start.slice(0, 7)}).`, "good"); }
    if (E.isHajj(turn) && !E.isHajj(turn - 1)) E.addNews(st, "Hajj season begins.", "good");
    // rivals decide first
    if (root.Rivals) root.Rivals.tick(st, E);
    // suspend routes into places an airline can't serve
    for (const al of E.active(st)) for (const r of al.routes) { let why = null; for (const id of [r.a, ...(r.stops || []), r.b]) { const c = E.canServe(al, id, turn); if (!c.ok) { why = c.why; break; } } r.suspended = why; }
    st._pairIdx = null;
    const idx = pairIndex(st), results = new Map();
    for (const [key, offers] of idx) { const { res } = evalPair(st, key, turn, offers); for (const [r, v] of res) results.set(r, v); }
    // connections for each airline through its hubs (economy, 85% of the two fares)
    const conn = new Map(), roomLeft = new Map();
    for (const al of E.active(st)) {
      const byCity = {}; for (const r of al.routes) if (!r.suspended && results.get(r)) { (byCity[r.a] = byCity[r.a] || []).push(r); (byCity[r.b] = byCity[r.b] || []).push(r); }
      const direct = new Set(al.routes.map(r => E.pairKey(r.a, r.b)));
      for (const h in al.hubs) {
        const rs = byCity[h]; if (!rs || rs.length < 2) continue;
        const wh = al.hubs[h] === "hub" ? 1 : 0.35, cap = rs.length > 14 ? 14 : rs.length;
        const top = rs.slice().sort((p, q) => results.get(q).seats - results.get(p).seats).slice(0, cap);
        for (let i = 0; i < top.length; i++) for (let j = i + 1; j < top.length; j++) {
          const r1 = top[i], r2 = top[j], x = r1.a === h ? r1.b : r1.a, y = r2.a === h ? r2.b : r2.a;
          if (x === y || direct.has(E.pairKey(x, y))) continue;
          const d1 = dist(x, h), d2 = dist(h, y), dxy = dist(x, y);
          if (d1 + d2 > 1.6 * dxy + 300) continue;
          const mk = market(x, y, turn); if (mk.Q <= 0) continue;
          const R1 = results.get(r1), R2 = results.get(r2);
          // seats left for connecting passengers are shared by every pair through this hub
          if (!roomLeft.has(r1)) roomLeft.set(r1, Math.max(0, R1.seats - R1.pax) * 0.85);
          if (!roomLeft.has(r2)) roomLeft.set(r2, Math.max(0, R2.seats - R2.pax) * 0.85);
          const room = Math.min(roomLeft.get(r1), roomLeft.get(r2));
          if (room < 0.05) continue;
          const fare = 0.85 * (r1.fares.Y + r2.fares.Y);
          // a nonstop on the same pair (anyone's) takes most of the traffic
          const nonstop = (idx.get(E.pairKey(x, y)) || []).reduce((n, o) => n + E.routeFreq(o.r || o), 0);
          const want = mk.Q * 2 * 0.045 * wh * brandF(al.brand) * Math.min(E.maturity(r1, turn), E.maturity(r2, turn)) * Math.pow(E.defaultFares(dxy, yf).Y / fare, 1.2) / (1 + nonstop / 5);
          const pax = Math.min(want, room); if (pax < 0.05) continue;
          roomLeft.set(r1, roomLeft.get(r1) - pax); roomLeft.set(r2, roomLeft.get(r2) - pax);
          for (const [r, dd] of [[r1, d1], [r2, d2]]) { const c = conn.get(r) || { pax: 0, rev: 0 }; c.pax += pax; c.rev += fare * pax * dd / (d1 + d2); conn.set(r, c); }
        }
      }
    }
    const reps = {};
    for (const al of E.active(st)) {
      const wf = wageCountryOf(al, yf);
      const rep = { turn, date: E.dateOf(turn).toISOString().slice(0, 10), rev: { pax: 0, mail: 0, cargo: 0 }, revCls: { F: 0, J: 0, Y: 0, conn: 0 }, cost: {}, routes: {}, pax: 0, rpk: 0, ask: 0, holidays: E.holidayNote(turn) };
      processAirline(st, al, rep, results, conn, yf, wf);
      reps[al.id] = rep;
    }
    // airports grow with everyone's traffic
    const use = E.slotUse(st);
    for (const id in use) {
      const ap = E.airport(st, id), cap = E.HCAP[ap.level], u = use[id];
      if (ap.up > 0) { ap.up--; if (ap.up === 0) { ap.level++; E.addNews(st, `${CI[id].name} airport upgraded to level ${ap.level}.`, "good"); } continue; }
      const peak = [...u].sort((a, b) => b - a).slice(0, 20).reduce((s, x) => s + x, 0) / 20;
      if (ap.level < 5 && peak >= 0.6 * cap) { ap.hi++; if (ap.hi >= 3) { ap.up = 10; ap.hi = 0; E.addNews(st, `${CI[id].name} airport is expanding. Level ${ap.level + 1} opens in about 6 months.`, "info"); } }
      else ap.hi = 0;
    }
    // advance time
    st.turn++;
    const t = st.turn;
    for (const al of E.active(st)) {
      for (const o of al.orders) {
        const due = o.items.filter(it => it.t <= t && !it.done);
        if (!due.length) continue;
        for (const it of due) { it.done = true; al.cash -= it.left; if (it.left) ledger(al, "delivered", -it.left); it.left = 0; E.addPlane(st, al, { type: o.type, cfg: o.cfg, cab: o.cab ? { ...o.cab } : undefined, built: E.yearFrac(t), owned: true, value: o.unit }); }
        o.delivered += due.length;
        if (al.player) E.addNews(st, `Delivered: ${due.length} × ${ACI[o.type].name}${o.delivered < o.qty ? ` (${o.delivered} of ${o.qty})` : ""}.`, "good", al.id);
      }
      al.orders = al.orders.filter(o => o.delivered < o.qty);
      if (al.player) for (const p of al.fleet) if (!p.owned) {
        const left = p.lease.end - t;
        if ((left === 26 || left === 6) && p.lease.warned !== left) { p.lease.warned = left; E.addNews(st, `Lease warning: ${p.name} (${ACI[p.type].name}) goes back to the lessor in ${left === 26 ? "a year" : "3 months"}. Extend it from the Fleet window.`, "bad", al.id); }
        if (left === 0 && !p.lease.due) { p.lease.due = true; p.lease.end = t + 1; E.addNews(st, `Lease due: ${p.name} goes back to the lessor next turn unless you extend it.`, "bad", al.id); (st.leaseDue = st.leaseDue || []).push(p.id); }
      }
      const returning = al.fleet.filter(p => !p.owned && p.lease.end <= t);
      if (returning.length) { returning.forEach(p => { al.cash += p.lease.deposit || 0; E.dropPlaneFlights(al, p.id); }); al.fleet = al.fleet.filter(p => !returning.includes(p)); if (al.player) E.addNews(st, `Lease ended: ${returning.length} aircraft returned.`, "info", al.id); }
      // money trouble
      const rep = reps[al.id];
      if (al.cash < 0 && rep.profit < 0) al.negRun++; else if (al.cash >= 0 || rep.profit > 0) al.negRun = 0;
      const sunk = al.cash < E.bankruptFloor(st, al) || al.negRun >= E.BANKRUPT_TURNS;
      if (al.player) {
        if (sunk) { st.over = { kind: "bankrupt", turn: t }; E.addNews(st, "Bankrupt: the airline couldn't go on.", "bad", al.id); }
        else if (al.negRun >= E.BANKRUPT_TURNS - 3) E.addNews(st, `Warning: overdrawn and losing money for ${al.negRun} turns. ${E.BANKRUPT_TURNS - al.negRun} more and the airline is finished.`, "bad", al.id);
      } else if (sunk) {
        if (al.owner) { const own = E.al(st, al.owner); if (own) { own.cash += al.cash; ledger(own, "acquisitions", al.cash); al.cash = 0; al.negRun = 0; E.addNews(st, `${own.name} covered the losses of ${al.name}.`, "bad", own.id); continue; } }
        if (root.Rivals) root.Rivals.failing(st, E, al); else E.liquidate(st, al);
      }
    }
    E.refreshUsed(st);
    st._pairIdx = null;
    if (t >= END_TURN) st.over = st.over || { kind: "end", turn: t };
    return reps[(E.me(st) || {}).id];
  };

  // ---------- old saves ----------
  // Beta 5 cut some cities: drop anything in a save that points at a city that no longer exists
  function sanitize(st) {
    const ok = id => !!CI[id];
    for (const al of st.airlines) {
      al.routes = al.routes.filter(r => ok(r.a) && ok(r.b) && (r.stops || []).every(ok));
      for (const h of Object.keys(al.hubs)) if (!ok(h)) delete al.hubs[h];
      al.offices = (al.offices || []).filter(ok);
      if (al.amenities) for (const h of Object.keys(al.amenities)) if (!ok(h)) delete al.amenities[h];
      for (const p of al.fleet) if (p.base && !ok(p.base)) p.base = null;
      if (!ok(al.home)) { const h = Object.keys(al.hubs)[0]; if (h) al.home = h; else if (!al.player) al.status = "gone"; }
    }
    for (const id of Object.keys(st.airports || {})) if (!ok(id)) delete st.airports[id];
    st._pairIdx = null; st.v = 5;
    return st;
  }
  E.migrate = function (s) {
    if (s.v >= 4) return sanitize(s);
    // v3 and older: the player's state sat at the top level; rebuild it as an airline
    const st = { v: 4, turn: s.turn, seed: s.seed || 1, airlines: [], nextAl: 1, nextId: (s.nextId || 1) + 10, airports: s.airports || {}, news: s.news || [], announced: s.announced || {}, over: s.over || null, used: s.used || [], usedTurn: -1, spawned: {} };
    const me = E.newAirline(st, { name: s.airline.name, livery: s.airline.livery, home: s.airline.home, player: true, preset: s.airline.preset, cash: s.cash, kind: "player", brand: s.brand || 10, adLevel: s.adLevel || 0, maint: s.maint || 1, hubs: s.hubs || {}, history: s.history || [], loans: s.loans || [], shipNo: s.shipNo || 1 });
    me.fleet = (s.fleet || []).map(p => Object.assign({ cond: 85, base: null, name: "Ship " + me.shipNo++ }, p));
    me.orders = (s.orders || []).map(o => Object.assign({ items: (o.sched || []).flatMap(([t, n]) => Array.from({ length: n }, () => ({ t, left: o.unit * 0.85 }))), plan: "pdp", paid: 0 }, o));
    const cities = new Set(Object.keys(me.hubs));
    for (const r0 of s.routes || []) {
      [r0.a, r0.b, ...(r0.stops || [])].forEach(c => cities.add(c));
      const r = { id: r0.id, a: r0.a, b: r0.b, stops: r0.stops || [], fares: r0.fares, opened: r0.opened, flights: [] };
      me.routes.push(r);
      for (const sv of r0.services || []) {
        const [type] = sv.group.split("|"), planes = me.fleet.filter(p => E.groupKey ? true : true).filter(p => p.type === type);
        const per = sv.flights ? Math.max(1, sv.flights.length) : Math.max(1, Math.round((sv.days || [1]).reduce((a, b) => a + b, 0) / 7));
        E.autoSchedule(st, me, r, per, planes);
      }
    }
    me.offices = [...cities];
    if (root.Rivals) root.Rivals.start(st, E);
    return sanitize(st);
  };
  E.groupKey = (type, cfg) => `${type}|${cfg.F}/${cfg.J}/${cfg.Y}`;

  root.Engine = E;
})(typeof window !== "undefined" ? window : globalThis);
