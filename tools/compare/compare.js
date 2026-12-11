// Compares the per-turn outputs of the JS and C# runs. Usage: node compare.js js.jsonl cs.jsonl [tolerance]
"use strict";
const fs = require("fs");
const [fa, fb, tolArg] = process.argv.slice(2);
const tol = +(tolArg || 1e-6);
const read = f => fs.readFileSync(f, "utf8").trim().split("\n").filter(Boolean).map(l => JSON.parse(l));
const A = read(fa), B = read(fb);
const FIELDS = ["id", "name", "status", "cash", "fleet", "routes", "revenue", "costs", "profit", "pax", "brand"];
const close = (x, y) => typeof x === "number" ? Math.abs(x - y) <= tol * Math.max(1, Math.abs(x), Math.abs(y)) : x === y;
let shown = 0, firstBad = null, maxRel = 0;
const n = Math.min(A.length, B.length);
for (let i = 0; i < n; i++) {
  const a = A[i], b = B[i], diffs = [];
  for (const k of ["t", "seed", "nextId", "used", "news"]) if (!close(a[k], b[k])) diffs.push(`${k}: js ${a[k]} cs ${b[k]}`);
  if (a.al.length !== b.al.length) diffs.push(`airline count: js ${a.al.length} cs ${b.al.length}`);
  for (let j = 0; j < Math.min(a.al.length, b.al.length); j++)
    for (let f = 0; f < FIELDS.length; f++) {
      const x = a.al[j][f], y = b.al[j][f];
      if (typeof x === "number" && x !== 0) maxRel = Math.max(maxRel, Math.abs(x - y) / Math.abs(x));
      if (!close(x, y)) diffs.push(`${a.al[j][1]} ${FIELDS[f]}: js ${x} cs ${y}`);
    }
  if (diffs.length) {
    if (firstBad === null) firstBad = a.t;
    if (shown < 3) { console.log(`turn ${a.t}:`); diffs.slice(0, 15).forEach(d => console.log("  " + d)); if (diffs.length > 15) console.log(`  ... ${diffs.length - 15} more`); shown++; }
  }
}
console.log(`${n} turns compared (js ${A.length}, cs ${B.length}); first difference: ${firstBad === null ? "none" : "turn " + firstBad}; largest relative gap ${maxRel.toExponential(2)}`);
