// Builds data/map/extra_shapes.json: territories and small states that CShapes (data/map/borders.json) leaves
// out, taken from Natural Earth (public domain) admin-0 countries at 1:10m.
// Usage: node tools/map/extract-extra.js <ne_10m_admin_0_countries.geojson>
"use strict";
const fs = require("fs"), path = require("path");
const ne = JSON.parse(fs.readFileSync(process.argv[2], "utf8"));

const UK = "United Kingdom", US = "United States", FR = "France", NL = "Netherlands", DK = "Denmark", AU = "Australia", NZ = "New Zealand";
// sov: drawn in the colour of this country (a list of [until, country] when it changes); border: has land borders
// steps: colonial names and rulers before independence, as in names.json colonies
const EXTRA = {
  "Greenland": { sov: DK }, "Faroe Islands": { sov: DK },
  "Falkland Islands": { sov: UK }, "South Georgia and the Islands": { sov: UK, name: "South Georgia" }, "Saint Helena": { sov: UK },
  "Bermuda": { sov: UK }, "Cayman Islands": { sov: UK }, "Turks and Caicos Islands": { sov: UK }, "British Virgin Islands": { sov: UK },
  "Anguilla": { sov: UK }, "Montserrat": { sov: UK }, "Gibraltar": { sov: UK, border: true }, "Jersey": { sov: UK }, "Guernsey": { sov: UK },
  "Isle of Man": { sov: UK }, "Pitcairn Islands": { sov: UK }, "British Indian Ocean Territory": { sov: UK, name: "Chagos Islands" },
  "United States Virgin Islands": { sov: US, name: "US Virgin Islands" }, "Guam": { sov: US }, "Northern Mariana Islands": { sov: US },
  "American Samoa": { sov: US },
  "Saint Pierre and Miquelon": { sov: FR }, "Wallis and Futuna": { sov: FR }, "French Southern and Antarctic Lands": { sov: FR, name: "Kerguelen" },
  "Saint Martin": { sov: FR, border: true }, "Saint Barthelemy": { sov: FR, name: "St Barthélemy" },
  "Aruba": { sov: NL }, "Curaçao": { sov: NL }, "Sint Maarten": { sov: NL, border: true },
  "Cook Islands": { sov: NZ }, "Niue": { sov: NZ }, "Norfolk Island": { sov: AU },
  "Macao S.A.R": { name: "Macau", sov: [[1999.97, "Portugal"], [9999, "China"]], border: true },
  "Andorra": { border: true }, "Monaco": { border: true }, "Liechtenstein": { border: true },
  "Seychelles": { steps: [[1976.5, "Seychelles", "UK"]] },
  "Maldives": { steps: [[1965.57, "Maldive Islands", "UK"]] },
  "Trinidad and Tobago": { steps: [[1962.66, "Trinidad and Tobago", "UK"]] },
  "Grenada": { steps: [[1974.1, "Grenada", "UK"]] },
  "Saint Vincent and the Grenadines": { name: "St Vincent", steps: [[1979.82, "St Vincent", "UK"]] },
  "Saint Lucia": { name: "St Lucia", steps: [[1979.15, "St Lucia", "UK"]] },
  "Dominica": { steps: [[1978.84, "Dominica", "UK"]] },
  "Antigua and Barbuda": { name: "Antigua", steps: [[1981.84, "Antigua", "UK"]] },
  "Saint Kitts and Nevis": { name: "St Kitts and Nevis", steps: [[1983.72, "St Kitts and Nevis", "UK"]] },
  "São Tomé and Principe": { name: "São Tomé", steps: [[1975.53, "São Tomé", "PT"]] },
  "Kiribati": { steps: [[1979.53, "Gilbert Islands", "UK"]] },
  "Tuvalu": { steps: [[1978.75, "Ellice Islands", "UK"]] },
  "Tonga": { steps: [[1970.43, "Tonga", "UK"]] },
  "Samoa": { steps: [[1962.0, "Western Samoa (NZ trust)", null], [1997.5, "Western Samoa", null]] },
  "Nauru": { steps: [[1968.08, "Nauru", "AU"]] },
  "Vanuatu": { steps: [[1980.55, "New Hebrides", "UK"]] },
  "Marshall Islands": { steps: [[1986.8, "Marshall Islands", "US"]] },
  "Federated States of Micronesia": { name: "Micronesia", steps: [[1986.8, "Caroline Islands", "US"]] },
  "Palau": { steps: [[1994.75, "Palau", "US"]] },
};

// Douglas-Peucker, in degrees
function simplify(pts, tol) {
  if (pts.length < 5) return pts;
  const keep = new Uint8Array(pts.length); keep[0] = keep[pts.length - 1] = 1;
  const stack = [[0, pts.length - 1]];
  while (stack.length) {
    const [a, b] = stack.pop(); let best = -1, bd = tol;
    const [ax, ay] = pts[a], [bx, by] = pts[b], dx = bx - ax, dy = by - ay, L = Math.hypot(dx, dy) || 1e-12;
    const closed = Math.hypot(dx, dy) < 1e-12; // a closed ring: measure from the start point instead
    for (let i = a + 1; i < b; i++) {
      const d = closed ? Math.hypot(pts[i][0] - ax, pts[i][1] - ay) : Math.abs(dy * (pts[i][0] - ax) - dx * (pts[i][1] - ay)) / L;
      if (d > bd) { bd = d; best = i; }
    }
    if (best > 0) { keep[best] = 1; stack.push([a, best], [best, b]); }
  }
  return pts.filter((_, i) => keep[i]);
}
const area = r => { let s = 0; for (let i = 0, j = r.length - 1; i < r.length; j = i++) s += (r[j][0] - r[i][0]) * (r[j][1] + r[i][1]); return Math.abs(s / 2); };
const r4 = x => Math.round(x * 1e4) / 1e4;

const out = [];
for (const f of ne.features) {
  const admin = f.properties.ADMIN, cfg = EXTRA[admin];
  if (!cfg) continue;
  const g = f.geometry, polys = g.type === "Polygon" ? [g.coordinates] : g.coordinates;
  const rings = [];
  for (const p of polys) {
    const r = simplify(p[0], 0.005);
    if (r.length >= 4 && area(r) > 0.0002) rings.push(r.map(([x, y]) => [r4(x), r4(y)]));
  }
  if (!rings.length) { console.log("no usable rings:", admin); continue; }
  const e = { name: cfg.name || admin, start: 1945, end: 9999, rings };
  if (cfg.sov) e.sov = typeof cfg.sov === "string" ? [[9999, cfg.sov]] : cfg.sov;
  if (cfg.steps) e.steps = cfg.steps.map(([until, name, ruler]) => ({ until, name, ruler }));
  if (cfg.border) e.border = true;
  out.push(e);
}
const missing = Object.keys(EXTRA).filter(k => !ne.features.some(f => f.properties.ADMIN === k));
if (missing.length) console.log("not found in Natural Earth:", missing.join(", "));
const file = path.join(__dirname, "..", "..", "data", "map", "extra_shapes.json");
fs.writeFileSync(file, JSON.stringify({
  _note: "Territories and small states missing from CShapes, from Natural Earth 1:10m (public domain). sov: drawn in that country's colour ([until, country] pairs). steps: colonial name and ruler before independence. border: outline drawn because it has land borders. Built by tools/map/extract-extra.js.",
  shapes: out,
}));
console.log(`${out.length} shapes, ${out.reduce((s, e) => s + e.rings.reduce((t, r) => t + r.length, 0), 0)} points -> ${file}`);
