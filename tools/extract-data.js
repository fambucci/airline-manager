// One-off tool: pulls the hard-coded tables out of the Beta 6 JS (reference/web-beta6) into data/*.json,
// so nothing is retyped by hand. Run from the project folder:  node tools/extract-data.js
const fs = require("fs"), path = require("path"), vm = require("vm");
const REF = path.join(__dirname, "..", "reference", "web-beta6");
const OUT = path.join(__dirname, "..", "data");
const src = f => fs.readFileSync(path.join(REF, f), "utf8");

// world.js and engine.js expose W and E on the global object
const ctx = { Math, Date, console, Object, JSON, Set, Map };
ctx.globalThis = ctx;
vm.createContext(ctx);
vm.runInContext(src("world.js"), ctx);
vm.runInContext(src("engine.js"), ctx);
const W = ctx.WORLD, E = ctx.Engine;

// private constants: find "NAME =" and evaluate the balanced {...} or [...] after it
function grab(text, name) {
  const m = new RegExp("\\b" + name + "\\s*=\\s*").exec(text);
  if (!m) throw new Error("not found: " + name);
  let i = m.index + m[0].length;
  while (text[i] !== "{" && text[i] !== "[") i++;
  const open = text[i], close = open === "{" ? "}" : "]";
  let depth = 0, j = i, inStr = null;
  for (; j < text.length; j++) {
    const ch = text[j];
    if (inStr) { if (ch === "\\") j++; else if (ch === inStr) inStr = null; continue; }
    if (ch === '"' || ch === "'") { inStr = ch; continue; }
    if (ch === open) depth++;
    else if (ch === close && --depth === 0) break;
  }
  return vm.runInNewContext("(" + text.slice(i, j + 1) + ")");
}
const eng = src("engine.js"), riv = src("rivals.js");
const g = n => grab(eng, n);

const write = (file, obj, note) => {
  const out = Object.assign({ _note: note }, obj);
  fs.writeFileSync(path.join(OUT, file), JSON.stringify(out, null, 1) + "\n");
  console.log("wrote", file);
};

write("history.json", {
  cpi: W.CPI, fuel: W.FUEL, prime: W.PRIME, usGdpPerCapita: W.US_GDP_PC,
  sovereign: W.SOVEREIGN, citySovereign: W.CITY_SOVEREIGN, nonAligned: [...W.NONALIGNED], sovietBloc: W.SOVIET_BLOC,
  arabLeague: W.ARAB_LEAGUE, euEast: W.EU_EAST, west2022: W.WEST_2022, muslimShare: W.MUSLIM, deregulation: g("DEREG"),
}, "Economic history (CPI, fuel $/gal nominal, US prime rate %, US GDP per head) and politics: who ruled each country when " +
   "(sovereign: [untilYear, ruler] pairs), Cold War blocs, the Arab League, sanctions lists, Muslim share of population, " +
   "and when each country deregulated its airlines.");

write("events.json", {
  events: W.EVENTS.map(e => { const o = {}; for (const k of Object.keys(e)) if (k !== "t0" && k !== "t1") o[k] = e[k]; return o; }),
  scheduled: W.SCHEDULED.map(([title, start, end, cities, mult]) => ({ title, start, end, cities, mult })),
  diaspora: W.DIASPORA.map(([a, b, from, strength]) => ({ a, b, from, strength })),
}, "World events. events: shocks and long-running conditions (types: demand, closed, westclosed, ban, ban2, arabban, china, " +
   "pair, ramp, news). scheduled: Olympics, World Cups, Expos (announced ahead). diaspora: city-pair links that raise demand.");

write("calendar.json", {
  timezones: g("TZ"), asiaRegions: [...vm.runInNewContext("(" + /ASIA = new Set\((\[[^\]]*\])\)/.exec(eng)[1] + ")")],
  chineseNewYear: g("CNY"), diwali: g("DIWALI"),
  dayBusiness: vm.runInNewContext("(" + /DAY_BIZ = norm7\((\[[^\]]*\])\)/.exec(eng)[1] + ")"),
  dayLeisure: vm.runInNewContext("(" + /DAY_LEIS = norm7\((\[[^\]]*\])\)/.exec(eng)[1] + ")"),
}, "Time zones (hours from UTC by country; others use longitude/15), holiday weights by country, and the demand profile " +
   "for each day of the week, Monday first (normalised to an average of 1 in the game).");

write("balance.json", {
  hajjEra: g("TBL0"), foreignDemandEra: g("TBL1"), chinaWestEra: g("TBL2"), mailDemandEra: g("TBL3"), cargoDemandEra: g("TBL4"),
  hullInsuranceEra: g("TBL5"), tourismEra: g("TOUR_ERA"), airTravelEra: g("AIR_ERA"), passengerMix: g("MIX"),
  elasticity: g("ELAST"), brandWeight: g("BRANDW"), freqWeight: g("FREQW"), timeWeight: g("TIMEW"), comfortWeight: g("COMFW"),
  fareEra: g("FARE_ERA"), longHaulEra: g("LONGHAUL"), businessFraction: g("BIZFRAC"),
  seatUnits: E.UNIT, preferredTimes: E.PREF_TIMES, hourlyCapacity: E.HCAP, levelRunway: E.LEVEL_RWY, levelFee: E.LEVEL_FEE,
  eraRunway: g("ERA_RWY"), levelRunwayFactor: g("LVL_RWY"),
  generationMaintenance: g("GEN_MAINT"), overheadEra: g("OVERHEAD"), distributionEra: g("DISTRIB"),
  mailRateEra: g("MAIL_RATE"), cargoRateEra: g("CARGO_RATE"), competitionEra: g("COMP_ERA"), seatsEra: g("SEATS_ERA"),
  freqAlpha: g("FREQ_ALPHA"), startingFunds: E.FUNDS, bankruptTurns: E.BANKRUPT_TURNS, costFactor: E.COSTF,
  cashDiscount: E.CASH_DISCOUNT, deposit: E.DEPOSIT, brandUp: 0.012, brandDown: 0.03,
  usedBrokers: g("BROKERS"), surplusSellers: g("SURPLUS"),
}, "Balance tables. Objects keyed by year are interpolated linearly between the years given. Passenger-type arrays are " +
   "[price shoppers, brand loyal, quality seekers, business].");

write("cabin.json", { cabin: E.CABIN, service: E.SERVICE, amenities: E.AMENITIES },
  "Cabin products fixed when an aircraft is bought (seat pitch, premium seat, entertainment; costs per seat in 2025 $), " +
  "on-board service levels chosen per route (cost per passenger-hour), and hub amenities (setup and per-turn running cost).");

const REAL = grab(riv, "REAL");
write("airlines.json", {
  real: REAL.map(([name, code, year, home, kind, size, color, opt]) => Object.assign({ name, code, year, home, kind, size, color }, opt || {})),
  kinds: grab(riv, "KIND"), multiRegion: grab(riv, "MULTI_REGION"), maxActive: 150,
  startupWords: grab(riv, "WORDS"), startupSuffixes: grab(riv, "SUFFIX"),
}, "Real airlines founded on their real dates (year = start of operations, size 1-5), how each kind of airline behaves " +
   "(fare and pay factors, ad level, maintenance, catering, cash reserve), and words for naming random startups.");
