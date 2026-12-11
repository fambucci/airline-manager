// Runs the Beta 6 JS simulation on a fixed scenario with a seeded Math.random and writes one JSON line per turn.
// Usage: node run-js.js <seed> <years> <out.jsonl>
"use strict";
const fs = require("fs"), path = require("path"), vm = require("vm");
const seed = +(process.argv[2] || 12345), years = +(process.argv[3] || 20), outFile = process.argv[4] || "js.jsonl";
const REF = path.join(__dirname, "..", "..", "reference", "web-beta6");

function mulberry32(s) {
  return function () { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
}
const rnd = mulberry32(seed); let nRand = 0;
Math.random = () => { nRand++; return rnd(); };
const traceTurn = +(process.env.TRACE_TURN || -1), traceLines = [];
globalThis.__T = msg => { if (globalThis.__st && globalThis.__st.turn === traceTurn) traceLines.push(msg + " #" + nRand); };
// optional trace points, injected at load time (the reference files themselves are not changed)
const INJECT = {
  "rivals.js": [
    ["function review(st, al, shared) {", "function review(st, al, shared) { __T('review ' + al.name);"],
    ["function openRoute(st, al, cache = {}) {", "function openRoute(st, al, cache = {}) { __T('open ' + al.name);"],
    ["const [dest, , mk] = choice;", "const [dest, , mk] = choice; __T('choice ' + dest + ' of ' + cands.length);"],
    ["    E.autoSchedule(st, al, r, perDay, planes, days, cache);\n    if (!r.flights.length) return false;", "    E.autoSchedule(st, al, r, perDay, planes, days, cache); __T('sched ' + r.flights.length + ' planes ' + planes.length + ' perDay ' + perDay);\n    if (!r.flights.length) return false;"],
    ["    list.sort((x, y) => score(y) - score(x));\n    return list[0];", "    __T('choose ' + list.length + ' ' + list.map(a => a.id).join('|'));\n    list.sort((x, y) => score(y) - score(x)); __T('chose ' + list[0].id);\n    return list[0];"],
    ["  function acquire(st, al, n, renew = false) {", "  function acquire(st, al, n, renew = false) { __T('acquire ' + n + ' ' + renew);"],
    ["    const oldies = al.fleet.filter(", "    __T('fleetcheck cash ' + al.cash + ' reserve ' + reserve + ' idle ' + idle.length + ' lf ' + avgLF + ' p ' + profitYr);\n    const oldies = al.fleet.filter("],
  ],
};
for (const f of ["world.js", "engine.js", "rivals.js"]) {
  let src = fs.readFileSync(path.join(REF, f), "utf8");
  for (const [a, b] of INJECT[f] || []) { if (!src.includes(a)) throw new Error("inject point not found: " + a); src = src.replace(a, b); }
  vm.runInThisContext(src, { filename: f });
}
const E = globalThis.Engine;
E.init({ cities: JSON.parse(fs.readFileSync(path.join(REF, "data/cities.json"))), aircraft: JSON.parse(fs.readFileSync(path.join(REF, "data/aircraft.json"))) });

const log = [];
const st = E.newGame({ name: "Test Air", home: "LHR", preset: "normal", livery: null });
const me = E.me(st); globalThis.__st = st;

function buyAndOpen(dest, nPlanes, perDay) {
  const d = E.dist("LHR", dest);
  const yf = E.yearFrac(st.turn);
  const bought = [];
  for (const L of st.used.slice()) {
    if (bought.length >= nPlanes) break;
    const a = E.ACI[L.type];
    if (a.range < d * 1.1 || a.seats < 20 || L.price > me.cash * 0.4) continue;
    const before = me.fleet.length;
    const err = E.act.buyUsed(st, me, L.id);
    if (!err && me.fleet.length > before) bought.push(me.fleet[me.fleet.length - 1]);
  }
  if (!bought.length) { log.push(`t${st.turn} no aircraft for ${dest}`); return; }
  const r = { a: "LHR", b: dest, stops: [], fares: E.defaultFares(d, yf), flights: [] };
  E.autoSchedule(st, me, r, perDay, bought);
  const err = E.act.saveRoute(st, me, r, { openOffices: true });
  log.push(`t${st.turn} ${dest}: bought ${bought.map(p => p.type).join(",")}, flights ${r.flights.length}, ${err || "ok"}`);
}

function dump() {
  const rows = [];
  for (const a of st.airlines) {
    rows.push([a.id, a.name, a.status, a.cash, a.brand, a.hubs ? Object.keys(a.hubs).join(",") : "", (a.offices || []).join(",")]);
    for (const r of a.routes) { const L = a.last && a.last.routes && a.last.routes[r.id]; rows.push([" r", r.id, r.a, r.b, (r.stops || []).join(","), r.suspended || "", r.flights.length, r.flights.map(f => f.plane + "@" + f.t + ":" + f.days.join("")).join(" "), r.fares.Y, L ? L.pax : -1, L ? L.rev : -1]); }
    for (const p of a.fleet) rows.push([" p", p.id, p.type, p.base || "", p.cond, p.built]);
  }
  return rows;
}
const out = fs.createWriteStream(outFile);
const t0 = Date.now();
buyAndOpen("LBG", 2, 3);
const endTurn = years * 26;
while (st.turn < endTurn && !st.over) {
  if (st.turn === 130) buyAndOpen("AMS", 1, 2);
  if (st.turn === 390) buyAndOpen("CIA", 2, 1);
  const dumpTurn = +(process.env.DUMP_TURN || -1);
  if (st.turn === dumpTurn) fs.writeFileSync(outFile + ".pre.json", JSON.stringify(dump(), null, 0).replace(/\],\[/g, "],\n["));
  E.endTurn(st);
  if (st.turn === dumpTurn + 1) fs.writeFileSync(outFile + ".dump.json", JSON.stringify(dump(), null, 0).replace(/\],\[/g, "],\n["));
  const al = st.airlines.map(a => [a.id, a.name, a.status, a.cash, a.fleet.length, a.routes.length, ...(h => h ? [h.revenue, h.costs, h.profit, h.pax] : [0, 0, 0, 0])(a.history[a.history.length - 1]), a.brand]);
  out.write(JSON.stringify({ t: st.turn, seed: st.seed, nextId: st.nextId, used: st.used.length, news: st.news.length, al }) + "\n");
  if (st.turn % 26 === 0) process.stderr.write(`year ${E.dateOf(st.turn).getUTCFullYear()} airlines ${st.airlines.filter(a => a.status === "active").length} ${((Date.now() - t0) / 1000).toFixed(0)}s\n`);
}
out.end();
if (traceLines.length) fs.writeFileSync(outFile + ".trace", traceLines.join("\n") + "\n");
fs.writeFileSync(outFile + ".log", log.join("\n") + "\n");
console.log(log.join("\n"));
