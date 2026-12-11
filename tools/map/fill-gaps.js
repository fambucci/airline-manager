// Adds shapes to data/map/extra_shapes.json for places the border data leaves empty for a while:
//  - Kuwait and Bahrain before independence (British protectorates; CShapes starts them at independence)
//  - short gaps during the breakups of the Soviet Union and Yugoslavia, filled by the country that held the land before.
// Run after extract-extra.js. Usage: node tools/map/fill-gaps.js
"use strict";
const fs = require("fs"), path = require("path");
const dir = path.join(__dirname, "..", "..", "data", "map");
const t = JSON.parse(fs.readFileSync(path.join(dir, "borders.json")));
const extraFile = path.join(dir, "extra_shapes.json");
const extra = JSON.parse(fs.readFileSync(extraFile));
extra.shapes = extra.shapes.filter(s => !s.gen); // drop what this script made last time

const [sx, sy] = t.transform.scale, [tx, ty] = t.transform.translate;
const arcs = t.arcs.map(a => { let x = 0, y = 0; return a.map(p => { x += p[0]; y += p[1]; return [x * sx + tx, y * sy + ty]; }); });
const ring = r => { const o = []; for (const a of r) { const pts = a < 0 ? arcs[~a].slice().reverse() : arcs[a]; o.push(...(o.length ? pts.slice(1) : pts)); } return o; };
const pip = (x, y, r) => { let c = false; for (let i = 0, j = r.length - 1; i < r.length; j = i++) { const [xi, yi] = r[i], [xj, yj] = r[j]; if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) c = !c; } return c; };
const area = r => { let s = 0; for (let i = 0, j = r.length - 1; i < r.length; j = i++) s += (r[j][0] - r[i][0]) * (r[j][1] + r[i][1]); return Math.abs(s / 2); };
function inner(r) { // a point inside the ring, in the middle of its widest span
  const ys = r.map(p => p[1]); const y = (Math.min(...ys) + Math.max(...ys)) / 2 + 1e-7; const xs = [];
  for (let i = 0, j = r.length - 1; i < r.length; j = i++) { const [xi, yi] = r[i], [xj, yj] = r[j]; if ((yi > y) != (yj > y)) xs.push((xj - xi) * (y - yi) / (yj - yi) + xi); }
  xs.sort((a, b) => a - b); let best = null, w = 0; for (let i = 0; i + 1 < xs.length; i += 2) if (xs[i + 1] - xs[i] > w) { w = xs[i + 1] - xs[i]; best = [(xs[i] + xs[i + 1]) / 2, y]; } return best;
}
// CShapes end dates are the last day a shape existed, so it lasts until the day after (WorldMap does the same)
const DAY = 1 / 365.25 + 0.0015; // plus half a day for rounding in the dates
const G = t.objects.c.geometries.map(g => { const P = g.type == "Polygon" ? [g.arcs] : g.type == "MultiPolygon" ? g.arcs : []; return { p: { ...g.properties, e: g.properties.e + DAY }, rings: P.map(p => ring(p[0])) }; });
const r4 = x => Math.round(x * 1e4) / 1e4;
const rings = g => g.rings.map(r => r.map(([x, y]) => [r4(x), r4(y)]));
const covered = (pt, y, skip) => G.some(o => o !== skip && o.p.s <= y && o.p.e > y && o.rings.some(r => pip(pt[0], pt[1], r)))
  || extra.shapes.some(e => e.start <= y && e.end > y && e.rings.some(r => pip(pt[0], pt[1], r)));

const PROTECTORATES = { "Kuwait": "UK", "Bahrain": "UK" };
let added = 0;
for (const g of G) {
  if (g.p.s <= 1945.01 || g.p.s > 2019.9) continue;
  const big = g.rings.slice().sort((a, b) => area(b) - area(a))[0]; if (!big) continue;
  const pt = inner(big); if (!pt || covered(pt, g.p.s - 0.001, g)) continue;
  if (PROTECTORATES[g.p.n]) {
    extra.shapes.push({ gen: true, name: g.p.n, start: 1945, end: g.p.s, rings: rings(g), border: true, steps: [{ until: g.p.s, name: g.p.n, ruler: PROTECTORATES[g.p.n] }] });
    added++; continue;
  }
  // the shape that held this land last, if it ended shortly before
  const prev = G.filter(o => o !== g && o.p.e <= g.p.s + 1e-9 && o.rings.some(r => pip(pt[0], pt[1], r))).sort((a, b) => b.p.e - a.p.e)[0];
  if (prev && g.p.s - prev.p.e < 0.004) continue; // rounding in the dates, a few hours: WorldMap bridges these
  if (!prev || g.p.s - prev.p.e > 0.25) { console.log("unfilled gap before", g.p.n, g.p.s.toFixed(3)); continue; }
  extra.shapes.push({ gen: true, name: prev.p.n, start: prev.p.e, end: g.p.s, rings: rings(g) });
  added++;
}
fs.writeFileSync(extraFile, JSON.stringify(extra));
console.log(`added ${added} gap shapes`);
