// Builds data/map/lakes.json from Natural Earth 1:10m lakes (public domain), triangulated ahead of time
// so islands in lakes stay land. Each lake gets the years it exists:
//  - reservoirs appear in the year their dam was finished (unknown years: 1960)
//  - the old Aral Sea and Lake Chad (Natural Earth "historic lakes") give way to today's shapes
//    in 1985 and 1974.
// Usage: node tools/map/build-lakes.js <ne_10m_lakes.geojson> <ne_10m_lakes_historic.geojson> <path to earcut module>
"use strict";
const fs = require("fs"), path = require("path");
const [lakesFile, histFile, earcutPath] = process.argv.slice(2);
const earcut = require(earcutPath);
const out = path.join(__dirname, "..", "..", "data", "map", "lakes.json");

const Q = 500;                 // coordinates stored as integers of 1/500 degree (about 200 m)
const TOL = [0.004, 0.006, 0.01]; // simplification by size: big, medium, small lakes (degrees)

function simplify(pts, tol) { // Douglas-Peucker on a closed ring
  if (pts.length < 8) return pts;
  const keep = new Uint8Array(pts.length); keep[0] = keep[pts.length - 1] = 1;
  const st = [[0, pts.length - 1]];
  while (st.length) {
    const [a, b] = st.pop(); let md = 0, mi = -1;
    const [ax, ay] = pts[a], [bx, by] = pts[b], dx = bx - ax, dy = by - ay, L = Math.hypot(dx, dy) || 1e-12;
    for (let i = a + 1; i < b; i++) { const d = Math.abs(dy * pts[i][0] - dx * pts[i][1] + bx * ay - by * ax) / L; if (d > md) { md = d; mi = i; } }
    if (md > tol) { keep[mi] = 1; st.push([a, mi], [mi, b]); }
  }
  const r = pts.filter((_, i) => keep[i]);
  return r.length >= 4 ? r : pts;
}
const area = r => { let s = 0; for (let i = 0, j = r.length - 1; i < r.length; j = i++) s += (r[j][0] - r[i][0]) * (r[j][1] + r[i][1]); return Math.abs(s / 2); };

const lakes = [];
function add(name, rank, from, to, polys) {
  for (const poly of polys) {
    const a = area(poly[0]);
    if (a < 0.0004) continue; // under ~4 km²: invisible anyway
    const tol = rank <= 3 ? TOL[0] : rank <= 6 ? TOL[1] : TOL[2];
    const rings = [];
    for (const ring of poly) {
      if (rings.length && area(ring) < 0.0003) continue; // tiny islands
      let r = simplify(ring, tol).map(([x, y]) => [Math.round(x * Q), Math.round(y * Q)]);
      r = r.filter((p, i) => i === 0 || p[0] !== r[i - 1][0] || p[1] !== r[i - 1][1]);
      if (r.length > 1 && r[0][0] === r[r.length - 1][0] && r[0][1] === r[r.length - 1][1]) r.pop();
      if (r.length >= 3) rings.push(r);
      else if (!rings.length) break;
    }
    if (!rings.length) continue;
    const flat = [], holes = [];
    for (const r of rings) { if (flat.length) holes.push(flat.length / 2); for (const p of r) flat.push(p[0], p[1]); }
    const tri = earcut(flat, holes);
    if (!tri.length) { console.warn("no triangles:", name); continue; }
    const e = { n: name || "", r: rank, rings: rings.map(r => r.flat()), tri };
    if (from) e.f = from;
    if (to) e.t = to;
    lakes.push(e);
  }
}

const polysOf = g => g.type === "Polygon" ? [g.coordinates] : g.type === "MultiPolygon" ? g.coordinates : [];
const ne = JSON.parse(fs.readFileSync(lakesFile));
for (const f of ne.features) {
  const p = f.properties; let from = null, to = null;
  if (p.featurecla === "Reservoir") from = p.year > 1945 ? p.year : p.year > 0 ? null : 1960;
  if (/Aral Sea/.test(p.name || "")) from = 1985;
  if (p.name === "Lake Chad") from = 1974;
  add(p.name, p.scalerank, from, to, polysOf(f.geometry));
}
const hist = JSON.parse(fs.readFileSync(histFile));
for (const f of hist.features) {
  const n = f.properties.name;
  if (n === "Aral Sea") add(n, 0, null, 1985, polysOf(f.geometry));
  if (n === "Lake Chad") add(n, 1, null, 1974, polysOf(f.geometry));
}
lakes.sort((a, b) => a.r - b.r);
fs.writeFileSync(out, JSON.stringify({ source: "Natural Earth 1:10m lakes and historic lakes (public domain)", scale: Q, lakes }));
const pts = lakes.reduce((s, l) => s + l.rings.reduce((t, r) => t + r.length / 2, 0), 0);
console.log(`${lakes.length} lakes, ${pts} points, ${(fs.statSync(out).size / 1e6).toFixed(1)} MB -> ${out}`);
