/* Game interface v4: globe, side panel, and pop-up windows. */
{
  const E = window.Engine;
  let st = null;
  const ui = { tab: null, mgeo: {}, msg: null, modal: null, mapMode: "me", destQ: "", servable: null, servTurn: -1, rsort: { k: "profit", d: -1 } };
  const $ = s => document.querySelector(s);
  const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const yfNow = () => E.yearFrac(st ? st.turn : 0);
  const me = () => E.me(st);
  function money(base, yf = yfNow(), exact = false) {
    const v = E.nominal(base, yf), a = Math.abs(v), s = v < 0 ? "−$" : "$";
    if (exact || a < 10000) return s + Math.round(a).toLocaleString("en-US");
    if (a < 1e6) return s + (a / 1e3).toFixed(a < 1e5 ? 1 : 0) + "k";
    if (a < 1e9) return s + (a / 1e6).toFixed(a < 1e7 ? 2 : 1) + "M";
    return s + (a / 1e9).toFixed(2) + "B";
  }
  const moneyN = (nom, yf = yfNow()) => money(E.toBase(nom, yf), yf);
  const clamp = (x, a, b) => Math.max(a, Math.min(b, x));
  const num = n => Math.round(n).toLocaleString("en-US");
  const pct = x => Math.round(x * 100) + "%";
  const sgnPct = x => (x >= 0 ? "+" : "−") + Math.abs(Math.round(x * 100)) + "%";
  // US units everywhere
  const mi = km => num(km * 0.621371) + " mi";
  const mph = kmh => num(kmh * 0.621371) + " mph";
  const lb = kg => num(kg * 2.20462) + " lb";
  const galh = kgh => num(kgh / 3.03) + " gal/h";
  const dateStr = turn => E.dateOf(turn).toLocaleDateString("en-US", { month: "short", day: "numeric", year: "numeric", timeZone: "UTC" });
  const city = id => E.CI[id];
  const acName = t => E.ACI[t].name;
  const cfgLabel = c => [c.F && c.F + " first", c.J && c.J + " business", c.Y && c.Y + " economy"].filter(Boolean).join(" · ");
  const hm = m => `${Math.floor(m / 60)}h ${String(Math.round(m % 60)).padStart(2, "0")}m`;
  function toast(t) { const el = $("#toast"); el.textContent = t; el.style.display = "block"; clearTimeout(toast.h); toast.h = setTimeout(() => el.style.display = "none", 2600); }
  const alColor = al => (al.livery && al.livery.tail) || "#666";

  // ---------- livery ----------
  const DEF_LIVERY = { fuselage: "#ffffff", tail: "#d6127e", stripe: "#13242e", engine: "#c3ced4", style: "classic", logo: "star", logoColor: "#ffffff", initials: "TA" };
  function logoSVG(lv, cx, cy, r) {
    const c = esc(lv.logoColor || "#fff");
    switch (lv.logo) {
      case "star": { let p = ""; for (let i = 0; i < 10; i++) { const a = -Math.PI / 2 + i * Math.PI / 5, rr = i % 2 ? r * 0.42 : r; p += `${(cx + rr * Math.cos(a)).toFixed(2)},${(cy + rr * Math.sin(a)).toFixed(2)} `; } return `<polygon points="${p}" fill="${c}"/>`; }
      case "globe": return `<circle cx="${cx}" cy="${cy}" r="${r}" fill="none" stroke="${c}" stroke-width="${r * 0.16}"/><ellipse cx="${cx}" cy="${cy}" rx="${r * 0.45}" ry="${r}" fill="none" stroke="${c}" stroke-width="${r * 0.12}"/><line x1="${cx - r}" y1="${cy}" x2="${+cx + +r}" y2="${cy}" stroke="${c}" stroke-width="${r * 0.12}"/>`;
      case "bird": return `<path d="M${cx - r},${cy - r * 0.1} Q${cx - r * 0.4},${cy - r * 0.9} ${cx},${+cy + r * 0.2} Q${+cx + r * 0.4},${cy - r * 0.9} ${+cx + +r},${cy - r * 0.1} Q${+cx + r * 0.35},${cy - r * 0.2} ${cx},${+cy + r * 0.75} Q${cx - r * 0.35},${cy - r * 0.2} ${cx - r},${cy - r * 0.1}Z" fill="${c}"/>`;
      case "wings": return `<path d="M${cx},${+cy + r * 0.3} L${cx - r},${cy - r * 0.5} L${cx - r * 0.6},${cy - r * 0.05} L${cx - r * 0.9},${+cy + r * 0.05} L${cx},${+cy + r * 0.8} L${+cx + r * 0.9},${+cy + r * 0.05} L${+cx + r * 0.6},${cy - r * 0.05} L${+cx + +r},${cy - r * 0.5}Z" fill="${c}"/><circle cx="${cx}" cy="${cy}" r="${r * 0.28}" fill="${c}"/>`;
      case "cross": return `<path d="M${cx - r * 0.28},${cy - r} h${r * 0.56} v${r * 0.72} h${r * 0.72} v${r * 0.56} h${-r * 0.72} v${r * 0.72} h${-r * 0.56} v${-r * 0.72} h${-r * 0.72} v${-r * 0.56} h${r * 0.72}z" fill="${c}"/>`;
      case "initials": return `<text x="${cx}" y="${+cy + r * 0.42}" text-anchor="middle" font-family="Overpass,sans-serif" font-weight="800" font-size="${r * 1.25}" fill="${c}">${esc((lv.initials || "").slice(0, 3))}</text>`;
      default: return "";
    }
  }
  const DEFAULT_MODEL = "Douglas DC-3/C-47";
  const planeHTML = (lv, name, type) => { type = type && E.ACI[type] ? type : DEFAULT_MODEL; return Profiles.svg(type, lv, { name, ac: E.ACI[type], logo: logoSVG }); };
  const tailSVG = lv => `<path d="M10,36 L4,4 L18,4 L36,36Z" fill="${esc(lv.tail)}"/>${logoSVG(lv, 14, 14, 7)}`;
  function liveryControls(box, lv, onChange) {
    const sel = (k, opts) => `<select data-k="${k}">${opts.map(([v, l]) => `<option value="${v}"${lv[k] === v ? " selected" : ""}>${l}</option>`).join("")}</select>`;
    box.innerHTML = `<label>Fuselage<input type="color" data-k="fuselage" value="${lv.fuselage}"></label><label>Tail<input type="color" data-k="tail" value="${lv.tail}"></label>
      <label>Stripe<input type="color" data-k="stripe" value="${lv.stripe}"></label><label>Engines<input type="color" data-k="engine" value="${lv.engine}"></label>
      <label>Stripe style${sel("style", [["classic", "1950s window line"], ["bands", "1970s bold bands"], ["swoosh", "Modern swoosh"], ["plain", "Plain"]])}</label>
      <label>Tail logo${sel("logo", [["star", "Star"], ["bird", "Bird"], ["globe", "Globe"], ["wings", "Wings"], ["cross", "Cross"], ["initials", "Initials"], ["none", "None"]])}</label>
      <label>Logo color<input type="color" data-k="logoColor" value="${lv.logoColor}"></label><label>Initials<input type="text" data-k="initials" maxlength="3" value="${esc(lv.initials)}"></label>`;
    box.querySelectorAll("[data-k]").forEach(el => el.addEventListener("input", () => { lv[el.dataset.k] = el.value; onChange(); }));
  }

  // ---------- start screen ----------
  const sLivery = { ...DEF_LIVERY };
  let sHome = "LHR", sPreset = "normal";
  function renderStart() {
    $("#sModel").innerHTML = E.aircraft.map(a => `<option value="${esc(a.id)}"${a.id === DEFAULT_MODEL ? " selected" : ""}>${esc(a.name)} (${a.entry})</option>`).join("");
    const draw = () => { $("#plane").innerHTML = planeHTML(sLivery, $("#sName").value, $("#sModel").value); };
    $("#sModel").onchange = draw;
    liveryControls($("#lvctl"), sLivery, draw);
    $("#sName").addEventListener("input", () => { draw(); const w = $("#sName").value.split(/\s+/).filter(Boolean); if (sLivery.logo === "initials") return; sLivery.initials = w.map(x => x[0]).join("").slice(0, 3).toUpperCase(); });
    draw();
    const list = E.cities.filter(c => c.opens <= 1945 && c.closes > 1946).sort((a, b) => b.d45 - a.d45);
    const showList = () => {
      const q = $("#sCity").value.trim().toLowerCase();
      const res = (q ? list.filter(c => (c.name + " " + c.country + " " + c.codes).toLowerCase().includes(q)) : list).slice(0, 60);
      $("#cityres").innerHTML = res.map(c => `<button data-id="${c.id}" aria-pressed="${c.id === sHome}"><span><b>${esc(c.name)}</b> <span class="muted">${esc(c.country)}</span></span><span class="muted">${c.d45}</span></button>`).join("") || `<p class="muted" style="padding:8px">No match</p>`;
      $("#cityres").querySelectorAll("button").forEach(b => b.onclick = () => { sHome = b.dataset.id; showList(); info(); });
    };
    const info = () => {
      const c = city(sHome), sov = E.sovereign(sHome, 1945.1), bloc = E.blocOf(sov, 1946);
      const bl = { W: "Western bloc", S: "Soviet bloc", N: "Non-aligned", C: "China", B: "Divided Berlin" }[bloc];
      $("#cityinfo").innerHTML = `<b>${esc(c.name)}</b>: in 1945 part of <b>${esc(sov)}</b> (${bl}). Demand ${c.d45} in 1945, ${c.d30} by 2030. ${esc(c.note || "")}`;
    };
    $("#sCity").addEventListener("input", showList); showList(); info();
    const F = E.FUNDS;
    $("#funds").innerHTML = [["easy", "Easy"], ["normal", "Normal"], ["hard", "Hard"], ["veryhard", "Very hard"]].map(([k, l]) =>
      `<label><input type="radio" name="funds" value="${k}"${k === sPreset ? " checked" : ""}><span><b>${l}</b><br><span class="small muted">${money(F[k], 1945)} in 1945 dollars (${money(F[k], 2025)} today)</span></span></label>`).join("");
    $("#funds").querySelectorAll("input").forEach(i => i.onchange = () => sPreset = i.value);
    $("#startbtn").onclick = () => {
      const name = $("#sName").value.trim();
      if (!name) { $("#startmsg").textContent = "Give your airline a name"; return; }
      $("#startmsg").textContent = "Founding the world's airlines…";
      setTimeout(() => { st = E.newGame({ name, livery: { ...sLivery }, home: sHome, preset: sPreset }); enterGame(); }, 30);
    };
    renderLoadList();
  }
  // ---------- saving ----------
  const SLOT = n => "am_beta1_" + n; // kept so older saves still load
  function store() { try { return window.localStorage; } catch (e) { return null; } }
  function save(n) { const ls = store(); if (!ls) { toast("Saving isn't available in this browser"); return false; } try { const s = JSON.stringify(st, (k, v) => k.startsWith("_") ? undefined : v); ls.setItem(SLOT(n), s); return true; } catch (e) { toast("Couldn't save: browser storage is full"); return false; } }
  function load(n) { const ls = store(); if (!ls) return null; try { const s = ls.getItem(SLOT(n)); return s ? JSON.parse(s) : null; } catch (e) { return null; } }
  function slotInfo(n) { const s = load(n); if (!s) return null; const nm = s.airline ? s.airline.name : ((s.airlines || []).find(a => a.player) || {}).name; return `${esc(nm)}, ${dateStr(s.turn)}`; }
  function renderLoadList(target = $("#loadlist")) {
    const rows = ["auto", 1, 2, 3].map(n => { const i = slotInfo(n); return `<div class="row" style="justify-content:space-between;margin:6px 0"><span>${n === "auto" ? "Autosave" : "Slot " + n}: ${i || '<span class="muted">empty</span>'}</span>${i ? `<button class="btn small" data-load="${n}">Load</button>` : ""}</div>`; });
    target.innerHTML = rows.join("") + (store() ? "" : `<p class="muted">Saving isn't available in this browser view.</p>`);
    target.querySelectorAll("[data-load]").forEach(b => b.onclick = () => { const s = load(b.dataset.load); if (s) { st = E.migrate(s); closeModal(); enterGame(); toast("Game loaded"); } });
  }

  // ---------- globe ----------
  const cv = $("#map"), ctx = cv.getContext("2d");
  let proj, path, W0 = 0, H0 = 0, DPR = 1, R0 = 1, zoomK = 1, rot = [0, -20], xy = {};
  const probe = document.createElement("span"); probe.style.display = "none"; document.body.appendChild(probe);
  const colorCache = {};
  const dark = () => document.documentElement.dataset.theme === "dark" || (document.documentElement.dataset.theme !== "light" && matchMedia("(prefers-color-scheme: dark)").matches);
  const css = n => { const key = n + dark(); if (!colorCache[key]) { probe.style.color = `var(${n})`; colorCache[key] = getComputedStyle(probe).color; } return colorCache[key]; };
  const ATLAS_L = ["#e9dcb8", "#cfdfb0", "#efc9b4", "#c9d9e6", "#e2cfe6", "#efe2a2", "#bfd8c9"];
  const ATLAS_D = ["#4a4532", "#38472f", "#4d3a31", "#33424e", "#45394c", "#4d4729", "#2f4639"];
  const GEO = { topo: null, feats: null, sets: {}, rivers: null, lakes: null };
  function rewind(f) {
    const g = f.geometry; if (!g) return f;
    const fix = poly => d3.geoArea({ type: "Polygon", coordinates: poly }) > 2 * Math.PI ? poly.map(r => r.slice().reverse()) : poly;
    if (g.type === "Polygon") g.coordinates = fix(g.coordinates);
    else if (g.type === "MultiPolygon") g.coordinates = g.coordinates.map(fix);
    return f;
  }
  // borders for a given date: CShapes 2.0, every change with its real date
  function bordersAt(yf) {
    if (!GEO.topo) return null;
    const y = Math.min(yf, 2019.9);
    const live = GEO.feats.map((f, i) => [f, i]).filter(([f]) => f.properties.s <= y && (f.properties.e > y || f.properties.e >= 2019.4));
    const key = live.map(x => x[1]).join(",") + "|" + Math.floor(y * 2); // colonial names change without the borders changing
    if (GEO.sets[key]) return GEO.sets[key];
    const obj = GEO.topo.objects.c, ids = new Set(live.map(x => x[1]));
    const geoms = { type: "GeometryCollection", geometries: obj.geometries.filter((g, i) => ids.has(i)) };
    const nb = topojson.neighbors(geoms.geometries), fs = live.map(x => x[0]);
    const col = []; fs.map((f, i) => i).sort((a, b) => nb[b].length - nb[a].length).forEach(i => { const used = new Set(nb[i].map(j => col[j])); let c = 0; while (used.has(c)) c++; col[i] = c % ATLAS_L.length; });
    fs.forEach((f, i) => { f.col = col[i]; const cn = cleanName(f.properties.n), co = colonial(cn, y); f.emp = co ? co.ruler : null; f.cname = co ? co.name : cn;
      if (!f.emp && METRO[cn] && y < 1976) f.emp = METRO[cn]; });
    const inner = topojson.mesh(GEO.topo, geoms, (a, b) => a !== b), coast = topojson.mesh(GEO.topo, geoms, (a, b) => a === b);
    const labels = fs.map(f => { let big = null, ba = 0; const g = f.geometry; const polys = g.type === "Polygon" ? [g.coordinates] : g.type === "MultiPolygon" ? g.coordinates : []; for (const p of polys) { const a = d3.geoArea({ type: "Polygon", coordinates: p }); if (a > ba) { ba = a; big = p; } } return big ? { name: f.cname, c: d3.geoCentroid({ type: "Polygon", coordinates: big }), area: ba } : null; }).filter(Boolean);
    if (Object.keys(GEO.sets).length > 30) GEO.sets = {};
    return GEO.sets[key] = { fs, inner, coast, labels };
  }
  const cleanName = n => n.replace(/\s*\(.*\)$/, "").replace("Russia", "Soviet Union").replace(/^Italy\/Sardinia$/, "Italy").replace(/^Rumania$/, "Romania").replace("German Federal Republic", "West Germany").replace("German Democratic Republic", "East Germany").replace("United States of America", "United States").replace("Korea, People's Republic of", "North Korea").replace("Korea, Republic of", "South Korea");
  // colonial names and rulers before independence: [until, name, ruler] (ruler null = independent under that name)
  const COLONY = {
    "Algeria": [[1962.5, "French Algeria", "FR"]], "Angola": [[1975.9, "Portuguese Angola", "PT"]], "Benin": [[1960.6, "Dahomey", "FR"], [1975.9, "Dahomey", null]],
    "Botswana": [[1966.75, "Bechuanaland", "UK"]], "British Cameroons": [[2100, "British Cameroons", "UK"]], "British Somaliland": [[2100, "British Somaliland", "UK"]],
    "British Togoland": [[2100, "British Togoland", "UK"]], "Cameroon": [[1960, "French Cameroun", "FR"]], "Cape Verde": [[1975.5, "Cape Verde", "PT"]],
    "Central African Republic": [[1960.6, "Ubangi-Shari", "FR"]], "Chad": [[1960.6, "Chad", "FR"]], "Congo": [[1960.6, "Middle Congo", "FR"]],
    "Congo, Democratic Republic of": [[1960.5, "Belgian Congo", "BE"], [1971.8, "Congo-Léopoldville", null], [1997.4, "Zaire", null]],
    "Cote D'Ivoire": [[1960.6, "Ivory Coast", "FR"], [1986, "Ivory Coast", null]], "Djibouti": [[1967.2, "French Somaliland", "FR"], [1977.5, "Afars and Issas", "FR"]],
    "Equatorial Guinea": [[1968.8, "Spanish Guinea", "ES"]], "Eritrea": [[1952.7, "Eritrea (British administration)", "UK"]], "Gabon": [[1960.6, "Gabon", "FR"]],
    "Gambia": [[1965.1, "The Gambia", "UK"]], "Ghana": [[1957.2, "Gold Coast", "UK"]], "Guinea": [[1958.75, "French Guinea", "FR"]], "Guinea-Bissau": [[1974.7, "Portuguese Guinea", "PT"]],
    "Italian Somaliland": [[1950.25, "Somalia (British administration)", "UK"], [2100, "Somalia (Italian trust)", "IT"]], "Kenya": [[1963.95, "Kenya Colony", "UK"]],
    "Lesotho": [[1966.75, "Basutoland", "UK"]], "Libya": [[1951.98, "Libya (Allied administration)", "UK"]], "Madagascar": [[1960.5, "Madagascar", "FR"]],
    "Malawi": [[1964.5, "Nyasaland", "UK"]], "Mali": [[1960.7, "French Sudan", "FR"]], "Mauritania": [[1960.9, "Mauritania", "FR"]], "Mauritius": [[1968.2, "Mauritius", "UK"]],
    "Morocco": [[1956.2, "French Morocco", "FR"]], "Mozambique": [[1975.5, "Portuguese East Africa", "PT"]], "Namibia": [[1990.2, "South West Africa", "ZA"]],
    "Niger": [[1960.6, "Niger", "FR"]], "Nigeria": [[1960.75, "Nigeria", "UK"]], "Reunion": [[2100, "Réunion", "FR"]], "Rwanda-Urundi": [[2100, "Ruanda-Urundi", "BE"]],
    "Senegal": [[1960.6, "Senegal", "FR"]], "Sierra Leone": [[1961.3, "Sierra Leone", "UK"]], "Spanish Morocco": [[2100, "Spanish Morocco", "ES"]],
    "Spanish West Africa": [[2100, "Spanish Sahara", "ES"]], "Western Sahara": [[1976, "Spanish Sahara", "ES"]], "Sudan": [[1956, "Anglo-Egyptian Sudan", "UK"]],
    "Swaziland": [[1968.7, "Swaziland", "UK"]], "Tanzania": [[1961.9, "Tanganyika", "UK"]], "Togo": [[1960.3, "French Togoland", "FR"]], "Tunisia": [[1956.2, "Tunisia", "FR"]],
    "Uganda": [[1962.8, "Uganda", "UK"]], "Zambia": [[1964.8, "Northern Rhodesia", "UK"]], "Zanzibar": [[1963.95, "Zanzibar", "UK"]],
    "Zimbabwe": [[1965.9, "Southern Rhodesia", "UK"], [1980.3, "Rhodesia", null]], "Burkina Faso": [[1960.6, "Upper Volta", "FR"], [1984.6, "Upper Volta", null]],
    "South Africa": [[1961.4, "Union of South Africa", null]], "Comoros": [[1975.5, "Comoros", "FR"]], "Seychelles": [[1976.5, "Seychelles", "UK"]],
    "Somalia": [[1960.5, "Somalia (Italian trust)", "IT"]], "India": [[1947.6, "British India", "UK"]], "Pakistan": [[1947.6, "British India", "UK"]],
    "Myanmar": [[1948, "Burma", "UK"], [1989.5, "Burma", null]], "Burma": [[1948, "Burma", "UK"]], "Sri Lanka": [[1948.1, "Ceylon", "UK"], [1972.4, "Ceylon", null]],
    "Indonesia": [[1949.98, "Dutch East Indies", "NL"]], "Vietnam": [[1954.5, "French Indochina", "FR"]], "Laos": [[1953.8, "French Indochina", "FR"]], "Cambodia": [[1953.85, "French Indochina", "FR"]],
    "Malaysia": [[1957.7, "Malaya", "UK"]], "Philippines": [[1946.5, "Philippines (US)", "US"]], "Papua New Guinea": [[1975.7, "Papua and New Guinea", "AU"]],
    "Guyana": [[1966.4, "British Guiana", "UK"]], "Suriname": [[1975.9, "Dutch Guiana", "NL"]], "Belize": [[1981.7, "British Honduras", "UK"]],
  };
  const EMPIRE = { UK: ["#f3b7c7", "#6e3a4a"], FR: ["#a9c3ea", "#2f4a73"], PT: ["#a7d49a", "#2f5a2a"], BE: ["#f1d36a", "#6a5a1c"], ES: ["#f0b37e", "#6e4426"], IT: ["#cdb3ea", "#4b3a6a"], NL: ["#f7a65e", "#734216"], ZA: ["#d8c39a", "#5a4a2a"], US: ["#b9dcef", "#2b4f63"], AU: ["#c5e0b0", "#3c5530"] };
  const METRO = { "United Kingdom": "UK", "France": "FR", "Portugal": "PT", "Belgium": "BE", "Spain": "ES", "Italy": "IT", "Netherlands": "NL" };
  function colonial(n, yf) { for (const [until, name, ruler] of COLONY[n] || []) if (yf < until) return { name, ruler }; return null; }
  const graticule = d3.geoGraticule10();
  function layout() {
    const r = cv.getBoundingClientRect(); W0 = r.width; H0 = r.height; DPR = window.devicePixelRatio || 1;
    cv.width = Math.round(W0 * DPR); cv.height = Math.round(H0 * DPR);
    R0 = Math.min(W0, H0) / 2 - 14;
    proj = d3.geoOrthographic().clipAngle(90).precision(0.35);
    path = d3.geoPath(proj, ctx);
    setProj(); draw();
  }
  function setProj() { proj.scale(R0 * zoomK).translate([W0 / 2, H0 / 2]).rotate([rot[0], rot[1]]); xy = {}; }
  const visible = (lon, lat) => d3.geoDistance([lon, lat], [-rot[0], -rot[1]]) < Math.PI / 2 - 0.02;
  function pt(id) { if (xy[id] === undefined) { const c = city(id); xy[id] = visible(c.lon, c.lat) ? proj([c.lon, c.lat]) : null; } return xy[id]; }
  function servable(id) {
    if (!ui.servable || ui.servTurn !== st.turn) { ui.servable = {}; ui.servTurn = st.turn; const m = me(); E.cities.forEach(c => ui.servable[c.id] = E.canServe(m, c.id, st.turn).ok); }
    return ui.servable[id];
  }
  const routeGeo = r => ({ type: "LineString", coordinates: [r.a, ...(r.stops || []), r.b].map(id => [city(id).lon, city(id).lat]) });
  let pending = false;
  function draw() { if (!proj || !st || pending) return; pending = true; requestAnimationFrame(() => { pending = false; drawNow(); }); }
  function drawNow() {
    const yf = yfNow(), dk = dark(), G = bordersAt(yf), m = me();
    ctx.setTransform(DPR, 0, 0, DPR, 0, 0); ctx.clearRect(0, 0, W0, H0);
    const k = zoomK, sc = proj.scale(), [cx, cy] = proj.translate();
    const grd = ctx.createRadialGradient(cx - sc * 0.35, cy - sc * 0.4, sc * 0.1, cx, cy, sc * 1.05);
    grd.addColorStop(0, dk ? "#1d3a4a" : "#d6eef6"); grd.addColorStop(1, dk ? "#0a1820" : "#9fcbdc");
    ctx.beginPath(); path({ type: "Sphere" }); ctx.fillStyle = grd; ctx.fill();
    ctx.beginPath(); path(graticule); ctx.strokeStyle = dk ? "rgba(160,200,220,.08)" : "rgba(40,90,120,.12)"; ctx.lineWidth = 0.6; ctx.stroke();
    if (G) {
      const pal = dk ? ATLAS_D : ATLAS_L;
      for (const f of G.fs) { ctx.beginPath(); path(f); ctx.fillStyle = f.emp ? EMPIRE[f.emp][dk ? 1 : 0] : pal[f.col]; ctx.fill(); }
      if (GEO.lakes) { ctx.beginPath(); path(GEO.lakes); ctx.fillStyle = dk ? "#16303d" : "#a9d3e3"; ctx.fill(); }
      if (GEO.rivers && k > 1.2) { ctx.beginPath(); path(GEO.rivers); ctx.strokeStyle = dk ? "rgba(90,150,180,.55)" : "rgba(60,130,180,.6)"; ctx.lineWidth = Math.min(1.4, 0.4 + 0.15 * k); ctx.stroke(); }
      ctx.beginPath(); path(G.inner); ctx.strokeStyle = dk ? "rgba(230,220,200,.5)" : "rgba(80,55,40,.6)"; ctx.lineWidth = 0.8; ctx.stroke();
      ctx.beginPath(); path(G.coast); ctx.strokeStyle = dk ? "#5f8597" : "#6d9fb2"; ctx.lineWidth = 0.7; ctx.stroke();
    }
    ctx.beginPath(); path({ type: "Sphere" }); ctx.strokeStyle = dk ? "#3b6274" : "#6f9cad"; ctx.lineWidth = 1.2; ctx.stroke();
    // country names
    if (G) {
      ctx.textAlign = "center"; ctx.textBaseline = "middle";
      const occ = [];
      for (const L of G.labels.slice().sort((a, b) => b.area - a.area)) {
        const px = L.area * proj.scale() * proj.scale(); if (px < 900) continue;
        if (!visible(L.c[0], L.c[1])) continue;
        const p = proj(L.c); if (!p) continue;
        const size = Math.max(9, Math.min(15, 8 + Math.sqrt(px) / 40));
        ctx.font = `700 ${size}px Overpass, sans-serif`;
        const t = L.name.toUpperCase(), w = ctx.measureText(t).width * 1.1;
        const box = [p[0] - w / 2, p[1] - size / 2, w, size];
        if (occ.some(o => box[0] < o[0] + o[2] && box[0] + box[2] > o[0] && box[1] < o[1] + o[3] && box[1] + box[3] > o[1])) continue;
        occ.push(box);
        ctx.fillStyle = dk ? "rgba(230,220,200,.45)" : "rgba(70,50,35,.45)"; ctx.fillText(t, p[0], p[1]);
      }
      ctx.textAlign = "left";
    }
    // routes by map mode
    const mode = ui.mapMode;
    const drawRoute = (r, color, w, dash, alpha = 1) => { ctx.beginPath(); path(routeGeo(r)); ctx.globalAlpha = alpha; ctx.strokeStyle = color; ctx.lineWidth = w; ctx.setLineDash(dash || []); ctx.stroke(); ctx.globalAlpha = 1; ctx.setLineDash([]); };
    if (mode === "all") for (const al of E.active(st)) if (!al.player) for (const r of al.routes) drawRoute(r, alColor(al), 1, null, 0.45);
    if (mode !== "me" && mode !== "all") { const al = E.al(st, +mode); if (al) for (const r of al.routes) drawRoute(r, alColor(al), 2.2, null, 0.95); }
    const rc = m.livery.tail && m.livery.tail.toLowerCase() !== "#ffffff" ? m.livery.tail : css("--accent");
    const hubF = mode.startsWith("hub:") ? mode.slice(4) : null;
    for (const r of m.routes) { const off = hubF && r.a !== hubF && r.b !== hubF; drawRoute(r, r.suspended ? css("--muted") : rc, ui.modal && ui.modal.route && ui.modal.route.id === r.id ? 3.4 : (mode === "me" || hubF ? 2 : 2.4), r.suspended ? [4, 4] : null, off ? 0.12 : 1); }
    if (ui.modal && ui.modal.route && ui.modal.route.b && !m.routes.some(r => r.id === ui.modal.route.id)) drawRoute(ui.modal.route, css("--accent"), 2.6, [6, 4]);
    // cities
    const ink = css("--ink"), muted = css("--muted"), acc = css("--accent"), halo = dk ? "rgba(10,24,32,.85)" : "rgba(255,253,245,.9)";
    const focusAl = mode !== "me" && mode !== "all" ? E.al(st, +mode) : null;
    const labels = [], occ = [];
    for (const c of E.cities) {
      const S = E.cityS(c.id, yf); if (S <= 0) continue;
      const p = pt(c.id); if (!p) continue;
      const [x, y] = p;
      if (x < -20 || y < -20 || x > W0 + 20 || y > H0 + 20) continue;
      const rr = Math.max(1.5, (0.8 + Math.sqrt(S) * 0.38) * Math.min(1.8, 0.75 + 0.25 * Math.sqrt(k)));
      const ok = servable(c.id);
      ctx.beginPath(); ctx.arc(x, y, rr, 0, 7);
      ctx.fillStyle = ok ? ink : muted; ctx.globalAlpha = ok ? 0.85 : 0.35; ctx.fill(); ctx.globalAlpha = 1;
      const hub = m.hubs[c.id], fh = focusAl && focusAl.hubs[c.id];
      if (hub) { ctx.beginPath(); ctx.arc(x, y, rr + (hub === "hub" ? 5 : 3.5), 0, 7); ctx.strokeStyle = acc; ctx.lineWidth = hub === "hub" ? 2.6 : 1.6; ctx.setLineDash(hub === "hub" ? [] : [3, 2]); ctx.stroke(); ctx.setLineDash([]); }
      else if (m.offices.includes(c.id)) { ctx.beginPath(); ctx.rect(x - rr - 2.5, y - rr - 2.5, 2 * rr + 5, 2 * rr + 5); ctx.strokeStyle = acc; ctx.lineWidth = 1.2; ctx.stroke(); }
      if (fh) { ctx.beginPath(); ctx.arc(x, y, rr + 7, 0, 7); ctx.strokeStyle = alColor(focusAl); ctx.lineWidth = 2; ctx.stroke(); }
      const need = 30 / Math.pow(k, 1.3);
      if (S >= need || hub || fh) labels.push({ x, y, rr, t: c.name, w: S + (hub ? 100 : 0) });
    }
    labels.sort((a, b) => b.w - a.w);
    ctx.font = "600 12px Overpass, sans-serif"; ctx.textBaseline = "middle";
    for (const L of labels) {
      const w = ctx.measureText(L.t).width, bx = L.x + L.rr + 4, by = L.y - 8, bw = w + 4, bh = 16;
      if (occ.some(o => bx < o[0] + o[2] && bx + bw > o[0] && by < o[1] + o[3] && by + bh > o[1])) continue;
      occ.push([bx, by, bw, bh]);
      ctx.lineWidth = 3; ctx.strokeStyle = halo; ctx.strokeText(L.t, bx, L.y); ctx.fillStyle = ink; ctx.fillText(L.t, bx, L.y);
    }
  }
  function nearest(mx, my, max = 12) {
    let best = null, bd = max * max; const yf = yfNow();
    for (const c of E.cities) { const p = pt(c.id); if (!p) continue; const d = (p[0] - mx) ** 2 + (p[1] - my) ** 2; if (d < bd && E.cityS(c.id, yf) > 0) { bd = d; best = c.id; } }
    return best;
  }
  function centreOn(id) { const c = city(id); rot = [-c.lon, -Math.max(-60, Math.min(60, c.lat))]; if (proj) { setProj(); draw(); } }
  function setupMap() {
    let moved = 0;
    d3.select(cv).call(d3.drag()
      .on("start", () => { moved = 0; cv.style.cursor = "grabbing"; })
      .on("drag", e => { moved += Math.abs(e.dx) + Math.abs(e.dy); const s = 98 / (R0 * zoomK); rot = [rot[0] + e.dx * s, Math.max(-85, Math.min(85, rot[1] - e.dy * s))]; setProj(); draw(); })
      .on("end", () => { cv.style.cursor = "grab"; }));
    cv.addEventListener("wheel", e => { e.preventDefault(); zoomK = Math.max(0.9, Math.min(16, zoomK * Math.exp(-e.deltaY * 0.0015))); setProj(); draw(); }, { passive: false });
    cv.addEventListener("mousemove", e => {
      const r = cv.getBoundingClientRect(), id = nearest(e.clientX - r.left, e.clientY - r.top), tip = $("#tip");
      if (!id) { tip.style.display = "none"; cv.style.cursor = "grab"; return; }
      const c = city(id), yf = yfNow();
      tip.innerHTML = `<b>${esc(c.name)}</b> · ${esc(E.sovereign(id, yf))}<br>Demand ${E.score(E.cityS(id, yf))} · airport level ${E.airport(st, id).level}${servable(id) ? "" : ' · <span class="bad">closed to you</span>'}`;
      tip.style.display = "block"; tip.style.left = Math.min(e.clientX - r.left + 14, r.width - 220) + "px"; tip.style.top = (e.clientY - r.top + 12) + "px"; cv.style.cursor = "pointer";
    });
    cv.addEventListener("mouseleave", () => $("#tip").style.display = "none");
    cv.addEventListener("click", e => {
      if (moved > 4) return;
      const r = cv.getBoundingClientRect(), id = nearest(e.clientX - r.left, e.clientY - r.top); if (!id) return;
      if (ui.pick && ui.modal && ui.modal.route) { ui.modal.route.b = id; ui.modal.route.stops = []; ui.pick = null; resetFares(ui.modal.route); $("#mode").style.display = "none"; $("#modal").hidden = false; renderModal(); draw(); return; }
      openCity(id);
    });
    new ResizeObserver(() => layout()).observe(cv);
    Promise.all([fetch("data/rivers.json").then(r => r.json()), fetch("data/lakes.json").then(r => r.json())]).then(([rv, lk]) => { GEO.rivers = rv; lk.features = lk.features.map(rewind); GEO.lakes = lk; draw(); }).catch(() => {});
  }
  function renderMapModes() {
    const sel = $("#mapmode"); if (!sel) return;
    const list = E.active(st).filter(a => !a.player).sort((a, b) => b.fleet.length - a.fleet.length);
    const hubs = Object.keys(me().hubs);
    sel.innerHTML = `<option value="me">My network</option>${hubs.length > 1 ? `<optgroup label="My routes from one hub">${hubs.map(h => `<option value="hub:${h}">${esc(city(h).name)}</option>`).join("")}</optgroup>` : ""}<option value="all">All airlines</option><optgroup label="One airline">${list.map(a => `<option value="${a.id}"${String(a.id) === ui.mapMode ? " selected" : ""}>${esc(a.name)}</option>`).join("")}</optgroup>`;
    sel.value = ui.mapMode;
  }

  // ---------- game shell ----------
  function enterGame() {
    $("#start").style.display = "none"; $("#app").hidden = false;
    ui.tab = null; ui.modal = null; ui.servable = null; ui.mapMode = "me";
    if (!enterGame.done) { setupMap(); setupModalDrag(); enterGame.done = true; $("#endturn").onclick = () => endTurns(1); $("#b4").onclick = () => endTurns(4); $("#mapmode").onchange = e => { ui.mapMode = e.target.value; draw(); }; }
    centreOn(me().home); requestAnimationFrame(layout); render(); renderMapModes();
  }
  function endTurns(n) {
    if (st.over) { render(); return; }
    const before = { turn: st.turn, cash: me().cash, news: st.news.length ? st.news[0] : null };
    const busy = $("#endturn"); busy.disabled = true; busy.textContent = "Flying…";
    setTimeout(() => {
      let rep = null;
      for (let i = 0; i < n && !st.over; i++) rep = E.endTurn(st);
      save("auto"); ui.servable = null;
      busy.disabled = false; busy.textContent = "End turn ▸";
      render(); renderMapModes();
      if (rep) openReport(rep, before, n);
    }, 20);
  }
  const TABS = [["airline", "My airline"], ["routes", "Routes"], ["fleet", "Fleet"], ["finance", "Finance"], ["company", "Company"], ["airlines", "Other airlines"], ["news", "News"]];
  function render() {
    if (!st) return;
    const m = me();
    $("#barname").textContent = m.name; $("#barlogo").innerHTML = tailSVG(m.livery);
    $("#date").textContent = dateStr(st.turn); $("#cash").textContent = money(m.cash); $("#cash").className = m.cash < 0 ? "bad" : "";
    $("#debt").textContent = money(E.debt(st, m)); $("#brand").textContent = Math.round(m.brand) + " / 100";
    $("#endturn").disabled = !!st.over; $("#b4").disabled = !!st.over;
    $("#tabs").innerHTML = TABS.map(([k, l]) => `<button role="tab" aria-selected="${ui.tab === k}" data-act="tab" data-k="${k}">${l}</button>`).join("");
    const v = $("#view"), open = !!(st.over || ui.tab);
    $("#panel").hidden = !open;
    if (!open) { v.innerHTML = ""; draw(); return; }
    try { v.innerHTML = (st.over ? viewOver() : VIEWS[ui.tab]()) + (st.over ? "" : `<button class="btn small drawerx" data-act="closedrawer" aria-label="Close menu">✕</button>`); }
    catch (err) { v.innerHTML = `<div class="msg">Something went wrong drawing this panel: ${esc(err.message)}</div>`; console.error(err); }
    afterRender(v);
    draw();
  }
  const msgHTML = () => ui.msg ? `<div class="msg ${ui.msg.ok ? "ok" : ""}">${esc(ui.msg.t)}</div>` : "";
  function act(err, okText) { ui.msg = err ? { t: err } : okText ? { t: okText, ok: true } : null; ui.servable = null; render(); if (ui.modal) renderModal(); }
  function resetFares(r) { if (!r || !r.b) return; const f = E.defaultFares(E.dist(r.a, r.b), yfNow()); r.fares = { F: f.F, J: f.J, Y: f.Y }; }

  // ---------- modal windows ----------
  // each kind of pop-up remembers where you put it and how big you made it
  function placeModal(m) {
    const box = $("#modalbox"), g = ui.mgeo[m.kind], vw = innerWidth, vh = innerHeight;
    const w = Math.min(g ? g.w : m.size === "medium" ? 780 : 1240, vw - 20), h = Math.min(g ? g.h : m.size === "medium" ? Math.min(760, vh - 90) : vh - 80, vh - 20);
    const x = g ? Math.min(Math.max(0, g.x), vw - 120) : (vw - w) / 2, y = g ? Math.min(Math.max(0, g.y), vh - 60) : Math.max(10, (vh - h) / 2);
    Object.assign(box.style, { width: w + "px", height: h + "px", left: x + "px", top: y + "px" });
  }
  function setupModalDrag() {
    const box = $("#modalbox");
    const remember = () => { if (!ui.modal) return; const r = box.getBoundingClientRect(); ui.mgeo[ui.modal.kind] = { x: r.left, y: r.top, w: r.width, h: r.height }; };
    box.addEventListener("mousedown", e => {
      const head = e.target.closest(".mhead"); if (!head || e.target.closest("button,input,select")) return;
      e.preventDefault();
      const r = box.getBoundingClientRect(), dx = e.clientX - r.left, dy = e.clientY - r.top;
      const move = ev => { box.style.left = Math.min(Math.max(-r.width + 120, ev.clientX - dx), innerWidth - 80) + "px"; box.style.top = Math.min(Math.max(0, ev.clientY - dy), innerHeight - 50) + "px"; };
      const up = () => { removeEventListener("mousemove", move); removeEventListener("mouseup", up); remember(); };
      addEventListener("mousemove", move); addEventListener("mouseup", up);
    });
    new ResizeObserver(() => { if (ui.modal && box.offsetWidth) remember(); }).observe(box);
  }
  function openModal(m) { const was = ui.modal && ui.modal.kind; ui.modal = m; ui.mmsg = null; $("#modal").hidden = false; if (was !== m.kind || !$("#modalbox").style.width) placeModal(m); const mb = $("#modalbox .mbody"); if (mb) mb.scrollTop = 0; renderModal(); }
  function closeModal() { ui.modal = null; $("#modal").hidden = true; ui.pick = null; render(); }
  function renderModal() {
    if (!ui.modal) return;
    const box = $("#modalbox"), m = ui.modal;
    box.className = "mbox " + (m.size || "large");
    let html;
    try { html = MODALS[m.kind](m); } catch (err) { html = `<div class="msg">Something went wrong: ${esc(err.message)}</div>`; console.error(err); }
    const sc = box.querySelector(".mbody") ? box.querySelector(".mbody").scrollTop : 0;
    box.innerHTML = `<div class="mhead"><h2>${m.title ? esc(m.title) : ""}</h2><button class="btn small" data-act="closeModal" aria-label="Close">✕</button></div>${ui.mmsg ? `<div class="msg ${ui.mmsg.ok ? "ok" : ""}">${esc(ui.mmsg.t)}</div>` : ""}<div class="mbody">${html}</div>`;
    box.querySelector(".mbody").scrollTop = sc;
    afterRender(box);
    draw();
  }
  function mact(err, okText) { ui.mmsg = err ? { t: err } : okText ? { t: okText, ok: true } : null; ui.servable = null; render(); renderModal(); }

  // ---------- small charts ----------
  function lineChart(pts, fmt, label) {
    if (!pts.length) return `<p class="muted small">Nothing yet.</p>`;
    const W = 420, H = 150, l = 56, rr = 14, t = 10, b = 22, vals = pts.map(p => p.y);
    let lo = Math.min(0, ...vals), hi = Math.max(0, ...vals); if (hi === lo) hi = lo + 1;
    const pad = (hi - lo) * 0.08; hi += pad; if (lo < 0) lo -= pad;
    const X = i => pts.length === 1 ? l + (W - l - rr) / 2 : l + i * (W - l - rr) / (pts.length - 1), Y = v => t + (hi - v) / (hi - lo) * (H - t - b);
    const ticks = [...new Set([lo, (lo + hi) / 2, hi].map(v => Math.abs(v) < (hi - lo) * 0.05 ? 0 : v))];
    const step = Math.max(1, Math.ceil(pts.length / 5)), dots = pts.length <= 40;
    return `<svg class="lc" viewBox="0 0 ${W} ${H}" role="img" aria-label="${esc(label)}">
      ${ticks.map(v => `<line class="grid" x1="${l}" x2="${W - rr}" y1="${Y(v).toFixed(1)}" y2="${Y(v).toFixed(1)}"${v === 0 ? ' style="stroke:var(--muted)"' : ""}/><text class="ax" x="${l - 6}" y="${(Y(v) + 4).toFixed(1)}" text-anchor="end">${fmt(v)}</text>`).join("")}
      ${pts.map((p, i) => i % step === 0 || i === pts.length - 1 ? `<text class="ax" x="${X(i).toFixed(1)}" y="${H - 6}" text-anchor="middle">${p.x}${p.ytd ? " YTD" : ""}</text>` : "").join("")}
      <path class="ln" d="${pts.map((p, i) => (i ? "L" : "M") + X(i).toFixed(1) + "," + Y(p.y).toFixed(1)).join("")}"/>
      ${pts.map((p, i) => `<g><circle class="hit" cx="${X(i).toFixed(1)}" cy="${Y(p.y).toFixed(1)}" r="10"><title>${p.x}${p.ytd ? " (year to date)" : ""}: ${fmt(p.y, true)}</title></circle>${dots || p.ytd ? `<circle class="${p.ytd ? "ytd" : "pt"}" cx="${X(i).toFixed(1)}" cy="${Y(p.y).toFixed(1)}" r="${dots ? 4 : 3}" pointer-events="none"/>` : ""}</g>`).join("")}
    </svg>`;
  }
  const shortMoney = (v, exact) => { const a = Math.abs(v), s = v < 0 ? "−" : ""; if (exact) return s + "$" + Math.round(a).toLocaleString("en-US"); return a >= 1e9 ? s + "$" + (a / 1e9).toFixed(1) + "B" : a >= 1e6 ? s + "$" + (a / 1e6).toFixed(1) + "M" : a >= 1e3 ? s + "$" + Math.round(a / 1e3) + "k" : s + "$" + Math.round(a); };
  const SLICE = ["#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17", "#6a4ce2", "#ec4647"];
  const SLICE_D = ["#338ced", "#e76624", "#00a888", "#d28e05", "#e24d8b", "#0aac23", "#9887ef", "#eb6263"];
  function fold(obj) {
    let arr = Object.entries(obj).filter(([, v]) => v > 0.5).sort((a, b) => b[1] - a[1]);
    if (arr.length > 8) { const rest = arr.slice(7).reduce((s, x) => s + x[1], 0); arr = arr.slice(0, 7).concat([["Other", rest]]); }
    return arr;
  }
  function donut(arr, yf, label) {
    const tot = arr.reduce((s, x) => s + x[1], 0); if (!tot) return `<p class="muted small">Nothing yet.</p>`;
    const pal = dark() ? SLICE_D : SLICE, R = 70, r = 44, c = 80; let a0 = -Math.PI / 2;
    const arcs = arr.map(([n, v], i) => { const a1 = a0 + v / tot * Math.PI * 2, large = a1 - a0 > Math.PI ? 1 : 0, gap = arr.length > 1 ? 0.012 : 0;
      const s = a0 + gap, e = a1 - gap, P = (rad, a) => [c + rad * Math.cos(a), c + rad * Math.sin(a)].map(x => x.toFixed(2));
      const d = arr.length === 1 ? `M${c},${c - R}A${R},${R} 0 1 1 ${c - 0.01},${c - R}L${c - 0.01},${c - r}A${r},${r} 0 1 0 ${c},${c - r}Z` : `M${P(R, s)}A${R},${R} 0 ${large} 1 ${P(R, e)}L${P(r, e)}A${r},${r} 0 ${large} 0 ${P(r, s)}Z`;
      a0 = a1; return `<path d="${d}" fill="${pal[i]}"><title>${esc(n)}: ${money(v, yf)} (${pct(v / tot)})</title></path>`; }).join("");
    return `<div class="pie"><svg viewBox="0 0 160 160" role="img" aria-label="${esc(label)}">${arcs}<text x="80" y="76" text-anchor="middle" class="ax">${esc(label)}</text><text x="80" y="94" text-anchor="middle" class="pv">${shortMoney(E.nominal(tot, yf))}</text></svg>
      <table class="legend">${arr.map(([n, v], i) => `<tr><td><i style="background:${pal[i]}"></i>${esc(n)}</td><td class="n">${money(v, yf)}</td><td class="n muted">${pct(v / tot)}</td></tr>`).join("")}</table></div>`;
  }
  // a 24-hour strip of coloured cells (no bars): free airport slots or passenger appeal
  function hourStrip(vals, label, kind) {
    const cells = vals.map((v, h) => { const c = kind === "free" ? (v <= 0 ? "var(--bad)" : v === 1 ? "#e8a33a" : "var(--good)") : `rgba(214,18,126,${(0.08 + 0.85 * v).toFixed(2)})`;
      return `<i style="background:${c}" title="${String(h).padStart(2, "0")}:00 ${kind === "free" ? (v <= 0 ? "full" : v + " free") : Math.round(v * 100) + "%"}"></i>`; }).join("");
    return `<div class="strip"><span>${esc(label)}</span><div>${cells}</div></div>`;
  }

  // ---------- panel views ----------
  const VIEWS = {};
  function viewOver() {
    const m = me(), h = m.history, last = h[h.length - 1] || {};
    return `<h2>${st.over.kind === "bankrupt" ? "Bankrupt" : "The end: 2030"}</h2>
      <p>${st.over.kind === "bankrupt" ? `${esc(m.name)} went bankrupt on ${dateStr(st.over.turn)}.` : `${esc(m.name)} flew from 1945 to the end of 2030.`}</p>
      <div class="kv"><div>Aircraft</div><div>${m.fleet.length}</div><div>Routes</div><div>${m.routes.length}</div><div>Passengers last turn</div><div>${num(last.pax || 0)}</div><div>Brand</div><div>${Math.round(m.brand)}</div></div>
      <h3>Load or start again</h3><div id="slots"></div><button class="btn" data-act="newgame">New airline</button>`;
  }
  VIEWS.routes = () => {
    const m = me(), L = m.last ? m.last.routes : {}, sort = ui.rsort, yf = yfNow(), hub = ui.rhub && m.hubs[ui.rhub] ? ui.rhub : "";
    const mf = ui.mf = ui.mf || { lo: 0, hi: 100, pct: 100, open: false };
    const acOf = r => { const c = {}; for (const id of new Set((r.flights || []).map(f => f.plane))) { const p = E.planeById(m, id); if (p) c[p.type] = (c[p.type] || 0) + 1; } return Object.entries(c).map(([t, n]) => `${n}× ${esc(acName(t).replace(/\s*\/.*$/, ""))}`).join(", "); };
    const inBand = x => x.lf !== undefined && x.lf * 100 >= mf.lo && x.lf * 100 <= mf.hi;
    const list = m.routes.filter(r => !hub || r.a === hub || r.b === hub);
    const rows = list.map(r => { const x = L[r.id] || {}; return { r, x, name: city(r.a).name + " – " + city(r.b).name, dist: E.routeDist(r), pax: x.pax ?? -1, lf: x.lf ?? -1, profit: x.profit ?? -Infinity, flights: E.routeFreq(r), rivals: x.rivals ?? 0 }; });
    rows.sort((a, b) => (typeof a[sort.k] === "string" ? a[sort.k].localeCompare(b[sort.k]) : a[sort.k] - b[sort.k]) * sort.d);
    const matched = mf.open ? rows.filter(o => inBand(o.x)) : [];
    const th = (k, l, n) => `<th class="${n ? "n " : ""}sortable" data-act="rsort" data-k="${k}" aria-sort="${sort.k === k ? (sort.d > 0 ? "ascending" : "descending") : "none"}">${l}${sort.k === k ? (sort.d > 0 ? " ▲" : " ▼") : ""}</th>`;
    const hubs = Object.keys(m.hubs);
    return `<div class="row" style="justify-content:space-between"><h2>Routes</h2><button class="btn primary" data-act="newroute">New route</button></div>${msgHTML()}
      <div class="row" style="margin-bottom:8px">${hubs.length > 1 ? `<select data-in="rhub"><option value="">All hubs (${m.routes.length})</option>${hubs.map(h => `<option value="${h}"${h === hub ? " selected" : ""}>${esc(city(h).name)} (${m.routes.filter(r => r.a === h || r.b === h).length})</option>`).join("")}</select>` : ""}
        <button class="btn small" data-act="mftoggle" aria-pressed="${mf.open}">${mf.open ? "Close fare tool" : "Adjust fares by load"}</button></div>
      ${mf.open ? `<div class="card" style="margin-bottom:10px"><b>Adjust fares by load</b>
        <div class="row small" style="margin-top:6px"><label>Load from <input type="number" min="0" max="100" data-in="mf" data-k="lo" value="${mf.lo}" style="width:70px">%</label><label>to <input type="number" min="0" max="100" data-in="mf" data-k="hi" value="${mf.hi}" style="width:70px">%</label>
        <label>Set all fares to <input type="number" min="30" max="250" data-in="mf" data-k="pct" value="${mf.pct}" style="width:76px">% of market</label></div>
        <div class="row" style="margin-top:8px"><button class="btn primary small" data-act="massfare"${matched.length ? "" : " disabled"}>Apply to ${matched.length} route${matched.length === 1 ? "" : "s"}</button><span class="small muted">Matching routes are highlighted. Uses last turn's load.</span></div></div>` : ""}
      ${list.length ? `<table><tr>${th("name", "Route")}<th>Aircraft</th>${th("flights", "Flights/wk", 1)}${th("pax", "Pax", 1)}${th("lf", "Load", 1)}${th("profit", "Profit", 1)}</tr>
      ${rows.map(({ r, x, dist }) => { const fr = r.fares.Y / E.defaultFares(E.dist(r.a, r.b), yf).Y;
        return `<tr class="click${matched.some(o => o.r === r) ? " sel" : ""}" data-act="route" data-id="${r.id}"><td>${esc(city(r.a).name)} – ${esc(city(r.b).name)}<br><span class="small muted">${num(dist * 0.621371)} mi${(r.stops || []).length ? ` via ${r.stops.map(id => esc(city(id).name)).join(", ")}` : ""} · fares ${Math.round(fr * 100)}% of market${x.rivals ? ` · ${x.rivals} rival${x.rivals > 1 ? "s" : ""}` : ""}</span>${r.suspended ? `<br><span class="small bad">${esc(r.suspended)}</span>` : ""}</td>
        <td class="small">${acOf(r) || "-"}</td><td class="n">${E.routeFreq(r)}</td><td class="n">${x.pax !== undefined ? num(x.pax) : "-"}</td><td class="n">${x.lf !== undefined ? pct(x.lf) : "-"}</td><td class="n ${x.profit < 0 ? "bad" : ""}">${x.profit !== undefined ? money(x.profit) : "-"}</td></tr>`; }).join("")}</table>` : `<p class="muted">No routes${hub ? " from this hub" : ""} yet.</p>`}
      <p class="small muted">Last turn, both directions.</p>`;
  };
  VIEWS.fleet = () => { setTimeout(() => openFleet(), 0); return `<p class="muted">Opening fleet…</p>`; };
  function periodHist(m, period) {
    const cur = E.dateOf(st.turn).getUTCFullYear();
    return period === "turn" ? (m.history.length ? [m.history[m.history.length - 1]] : []) : m.history.filter(h => E.dateOf(h.turn).getUTCFullYear() === (period === "ytd" ? cur : cur - 1));
  }
  VIEWS.finance = () => {
    const m = me(), yf = yfNow(), banks = E.banks(st, m), period = ui.fper || "turn", cur = E.dateOf(st.turn).getUTCFullYear();
    const reps = (m.reps || []).filter(r => period === "turn" ? r.turn === st.turn - 1 : E.dateOf(r.turn).getUTCFullYear() === (period === "ytd" ? cur : cur - 1));
    const inc = {}, out = {}, flow = {}; let rev = 0, cost = 0, dep = 0;
    for (const r of reps) {
      rev += r.revenue; cost += r.costs; dep += r.depreciation || 0;
      const add = (o, k, v) => { if (v) o[k] = (o[k] || 0) + v; };
      add(inc, "Economy tickets", r.revCls.Y); add(inc, "Business tickets", r.revCls.J); add(inc, "First class tickets", r.revCls.F); add(inc, "Connecting passengers", r.revCls.conn); add(inc, "Mail", r.rev.mail); add(inc, "Cargo", r.rev.cargo);
      for (const k in r.cost) if (k !== "depreciation") add(out, E.COST_GROUPS[k] || k, r.cost[k]);
      for (const k in r.flow || {}) { const v = r.flow[k]; flow[k] = (flow[k] || 0) + v; if (v > 0 && k !== "loansIn") add(inc, E.FLOW_NAMES[k] || k, v); if (v < 0) add(out, E.FLOW_NAMES[k] || k, -v); }
    }
    const per = [["turn", "Last turn"], ["ytd", `${cur} so far`], ["last", `${cur - 1}`]].map(([k, l]) => `<button aria-pressed="${period === k}" data-act="fper" data-k="${k}">${l}</button>`).join("");
    const profit = rev - cost, owned = E.ownedValue(st, m), debt = E.debt(st, m), deps = E.orderValue(m), leaseDep = m.fleet.reduce((s, p) => s + (!p.owned && p.lease ? p.lease.deposit || 0 : 0), 0);
    const assets = Math.max(0, m.cash) + owned + deps + leaseDep, liab = debt + Math.max(0, -m.cash);
    const opCash = profit + dep, invest = (flow.buyAircraft || 0) + (flow.sellAircraft || 0) + (flow.aircraftPayments || 0) + (flow.delivered || 0) + (flow.leaseDeposits || 0) + (flow.offices || 0) + (flow.hubs || 0) + (flow.amenities || 0) + (flow.acquisitions || 0) + (flow.leasePenalty || 0);
    const fin = (flow.loansIn || 0) + (flow.loansOut || 0) + (flow.bailout || 0);
    const line = (l, v, b) => `<tr><td>${b ? "<b>" + l + "</b>" : l}</td><td class="n ${v < 0 ? "bad" : ""}">${b ? "<b>" + money(v) + "</b>" : money(v)}</td></tr>`;
    return `<h2>Finance</h2>${msgHTML()}
      <div class="cards"><div class="card"><b class="${m.cash < 0 ? "bad" : ""}">${money(m.cash)}</b><span>Cash</span></div><div class="card"><b>${money(debt)}</b><span>Loans</span></div><div class="card"><b>${money(E.netWorth(st, m))}</b><span>Net worth</span></div></div>
      ${m.cash < 0 ? `<div class="msg">Overdrawn at ${(E.overdraftRate(yf) * 100).toFixed(1)}%. ${m.negRun ? `${m.negRun} of ${E.BANKRUPT_TURNS} loss-making turns overdrawn.` : ""} Bankrupt below ${money(E.bankruptFloor(st, m))}.</div>` : ""}
      ${(() => { const by = yearStats(m), years = Object.keys(by).map(Number).sort((a, b) => a - b), ytd = by[cur] || { profit: 0, rev: 0 }, prev = by[cur - 1], L = m.last;
        return `<div class="cards" style="margin-top:8px"><div class="card"><b class="${L && L.profit < 0 ? "bad" : "good"}">${L ? money(L.profit) : "-"}</b><span>Profit last turn</span></div><div class="card"><b class="${ytd.profit < 0 ? "bad" : "good"}">${shortMoney(ytd.profit)}</b><span>Profit ${cur} so far</span></div><div class="card"><b class="${prev && prev.profit < 0 ? "bad" : "good"}">${prev ? shortMoney(prev.profit) : "-"}</b><span>Profit ${cur - 1}</span></div></div>
        <h3>Profit per turn</h3>${lineChart(m.history.slice(-52).map(h => ({ x: dateStr(h.turn).slice(0, 3) + " " + dateStr(h.turn).slice(-2), y: E.nominal(h.profit, E.yearFrac(h.turn)) })), shortMoney, "Profit per turn")}
        <h3>Profit by year</h3>${lineChart(years.map(y => ({ x: y, y: by[y].profit, ytd: y === cur })), shortMoney, "Profit by year")}
        <p class="small muted">Fuel $${E.nominal(E.fuelBase(yf), yf).toFixed(2)} a gallon · money shown in ${Math.floor(yf)} dollars</p>`; })()}
      <h3>Income and spending</h3><div class="sub">${per}</div>
      <div class="pies">${donut(fold(inc), yf, "Money in")}${donut(fold(out), yf, "Money out")}</div>
      <h3>Income statement</h3><table>${line("Revenue", rev)}${line("Operating costs", -(cost - dep))}${line("Depreciation", -dep)}${line("Profit", profit, 1)}${rev ? `<tr><td>Margin</td><td class="n">${pct(profit / rev)}</td></tr>` : ""}</table>
      <h3>Cash flow</h3><table>${line("From flying (profit + depreciation)", opCash)}${line("Aircraft, offices and investments", invest)}${line("Loans and government support", fin)}${line("Net change in cash", opCash + invest + fin, 1)}</table>
      <h3>Balance sheet (now)</h3><table>${line("Cash", Math.max(0, m.cash))}${line("Aircraft owned", owned)}${line("Paid towards aircraft on order", deps)}${line("Lease deposits", leaseDep)}${line("Total assets", assets, 1)}${line("Bank loans", -debt)}${m.cash < 0 ? line("Overdraft", m.cash) : ""}${line("Equity", assets - liab, 1)}</table>
      <h3>Banks</h3>
      <table><tr><th>Bank</th><th class="n">Rate</th><th class="n">Term</th><th class="n">Limit</th><th class="n">Owed</th><th class="n">Available</th></tr>
      ${banks.map((b, i) => `<tr><td>${esc(b.name)}<br><span class="small muted">${esc(b.need)}</span></td><td class="n">${(b.rate * 100).toFixed(1)}%</td><td class="n">${b.years} yrs</td><td class="n">${moneyN(b.capNom)}</td><td class="n">${moneyN(b.owedNom)}</td><td class="n">${b.availNom > 1 ? `<b>${moneyN(b.availNom)}</b><br><span class="row" style="gap:4px;justify-content:flex-end"><input type="number" min="0" id="bank${i}" placeholder="Amount" style="width:110px"><button class="btn small" data-act="borrow" data-i="${i}">Borrow</button></span>` : '<span class="muted">-</span>'}</td></tr>`).join("")}</table>
      ${m.loans.length ? `<h3>Loans</h3><table><tr><th>Bank</th><th class="n">Balance</th><th class="n">Rate</th><th class="n">Payment</th><th class="n">Turns left</th><th></th></tr>${m.loans.map(l => `<tr><td>${esc(l.bank)}</td><td class="n">${moneyN(l.prin)}</td><td class="n">${(l.rate * 100).toFixed(1)}%</td><td class="n">${moneyN(l.pay)}</td><td class="n">${l.left}</td><td class="n"><button class="btn small" data-act="payoff" data-id="${l.id}">Pay off</button></td></tr>`).join("")}</table>` : ""}
      <h3>Advertising</h3><input type="range" min="0" max="10" step="1" data-in="ad" value="${m.adLevel}" aria-label="Advertising level"><p class="small" id="adinfo">${adText(m.adLevel)}</p>
      <h3>Maintenance</h3><input type="range" min="0.5" max="1.5" step="0.05" data-in="maint" value="${m.maint}" aria-label="Maintenance spending"><p class="small" id="mtinfo">${mtText(m.maint)}</p>`;
  };
  function adText(lv) { const m = me(); return `Level ${lv}: ${money(E.adSpend(m, lv, yfNow()))} a turn · +${E.adPoints(m, lv).toFixed(1)} to brand target`; }
  function mtText(x) {
    const m = me(), yf = yfNow(), L = m.last, base = L && L.cost.maintenance ? L.cost.maintenance / m.maint : null;
    const dc = m.fleet.length ? m.fleet.reduce((s, p) => s + E.condDelta(m, p, yf, x, 0.75, p.base && E.amen(m, p.base).maintBase), 0) / m.fleet.length : null;
    return `${Math.round(x * 100)}%: maintenance ${base ? `about ${money(base * x)} a turn` : "-"} · aircraft condition ${dc === null ? "-" : (dc >= 0 ? "+" : "") + dc.toFixed(1)} a turn`;
  }
  const STAFF = { pilots: "Pilots", cabin: "Cabin crew", mechanics: "Mechanics", ground: "Ground staff", office: "Office staff" };
  VIEWS.company = () => {
    const m = me(), yf = yfNow(), hc = E.headcount(st, m), union = E.unionStrength(m, yf), L = m.last;
    const costOf = { pilots: L && L.cost.pilots, cabin: L && L.cost.cabin, mechanics: L && L.cost.maintenance, ground: L && (L.cost.stations || 0), office: L && L.cost.hq };
    const moraleWord = v => v < 30 ? "angry" : v < 45 ? "unhappy" : v < 60 ? "okay" : v < 75 ? "content" : "happy";
    return `<h2>Company</h2>${msgHTML()}
      <h3>Employees</h3>
      <table><tr><th>Group</th><th class="n">People</th><th>Pay vs market</th><th>Morale</th></tr>
      ${E.PAY_KEYS.map(k => `<tr><td>${STAFF[k]}${costOf[k] ? `<br><span class="small muted">${money(costOf[k])} last turn</span>` : ""}</td><td class="n">${num(hc[k])}</td>
        <td><input type="range" min="0.7" max="1.5" step="0.05" value="${m.staff.pay[k]}" data-in="pay" data-k="${k}" aria-label="${STAFF[k]} pay"><span class="small">${pct(m.staff.pay[k])}</span></td>
        <td><div class="meter"><i style="width:${m.staff.morale[k]}%;${m.staff.morale[k] < 40 ? "background:var(--bad)" : ""}"></i></div><span class="small">${Math.round(m.staff.morale[k])} · ${moraleWord(m.staff.morale[k])}</span></td></tr>`).join("")}</table>
      <p class="small muted">Pay moves morale over a few months. Pilots and cabin crew pay is part of flight costs; mechanics' pay is part of maintenance. Unhappy cabin crew hurt service; unhappy mechanics let aircraft wear faster; unhappy ground staff hurt reliability. Unions here are ${union > 0.7 ? "strong" : union > 0.45 ? "moderate" : "weak"}: very low morale can lead to strikes.</p>
      <h3>Training</h3><input type="range" min="1" max="2" step="0.25" value="${m.staff.training}" data-in="training" aria-label="Training budget"><p class="small">${m.staff.training === 1 ? "Standard training" : `Extra training: about ${pct((m.staff.training - 1) * 0.01)} of revenue; morale +${Math.round(8 * (m.staff.training - 1))}`}</p>
      <h3>Passenger programs</h3>
      <div class="kv"><div>Frequent flyer program</div><div>${yf >= 1981 ? `<button class="btn small" data-act="prog" data-k="ffp">${m.prog.ffp ? "On: turn off" : "Start one"}</button>` : `<span class="muted">from 1981</span>`}</div>
        <div>Onboard catering</div><div><select data-in="catering">${[[1, "Basic"], [2, "Standard"], [3, "Premium"]].map(([v, l]) => `<option value="${v}"${m.prog.catering == v ? " selected" : ""}>${l}</option>`).join("")}</select></div>
        <div>Sponsorship</div><div><select data-in="sponsor">${[0, 1, 2, 3].map(v => `<option value="${v}"${m.prog.sponsor == v ? " selected" : ""}>${["None", "Local sports and arts", "National events", "Major international events"][v]}${v ? " · " + money(E.sponsorCost(st, m, v)) + "/turn" : ""}</option>`).join("")}</select></div></div>
      <p class="small muted">A frequent flyer program costs about 1.5% of revenue and wins brand-loyal and business travellers. Better catering costs more per passenger and wins quality seekers. Sponsorship raises your brand.</p>
      ${E.active(st).some(a => a.owner === m.id) ? `<h3>Subsidiaries</h3><table>${E.active(st).filter(a => a.owner === m.id).map(a => `<tr class="click" data-act="airline" data-id="${a.id}"><td>${esc(a.name)}</td><td class="n">${a.fleet.length} aircraft</td><td class="n">${money(a.cash)}</td></tr>`).join("")}</table>` : ""}`;
  };
  VIEWS.airlines = () => {
    const list = E.active(st).filter(a => !a.player), s = ui.asort || { k: "fleet", d: -1 };
    const rows = list.map(a => ({ a, name: a.name, home: city(a.home).name, fleet: a.fleet.length, routes: a.routes.length, brand: a.brand, pax: a.last ? a.last.pax : 0, sale: E.distressed(st, a) || !!a.bankruptUntil }));
    rows.sort((x, y) => (typeof x[s.k] === "string" ? x[s.k].localeCompare(y[s.k]) : x[s.k] - y[s.k]) * s.d);
    const th = (k, l, n) => `<th class="${n ? "n " : ""}sortable" data-act="asort" data-k="${k}">${l}${s.k === k ? (s.d > 0 ? " ▲" : " ▼") : ""}</th>`;
    const all = E.active(st), m = me(), yr = a => a.history.slice(-26), sum = (a, k) => yr(a).reduce((t, h) => t + h[k], 0);
    const served = a => new Set(a.routes.flatMap(r => [r.a, r.b, ...(r.stops || [])])).size;
    const METRICS = [["Aircraft", a => a.fleet.length, num], ["Routes", a => a.routes.length, num], ["Cities served", served, num], ["Flights a week", a => a.routes.reduce((t, r) => t + E.routeFreq(r), 0), num],
      ["Passengers last turn", a => a.last ? a.last.pax : 0, num], ["Passengers, last 12 months", a => sum(a, "pax"), num], ["Revenue, last 12 months", a => sum(a, "revenue"), v => money(v)],
      ["Profit, last 12 months", a => sum(a, "profit"), v => money(v)], ["Profit margin", a => { const r = sum(a, "revenue"); return r ? sum(a, "profit") / r : -1; }, v => v > -1 ? pct(v) : "-"],
      ["Brand", a => a.brand, v => Math.round(v)], ["Load factor", a => a.last && a.last.ask ? a.last.rpk / a.last.ask : (a.last && a.last.lf) || 0, pct]];
    const stand = METRICS.map(([label, f, fmt]) => { const sorted = all.map(a => [a, f(a)]).sort((x, y) => y[1] - x[1]), rank = sorted.findIndex(x => x[0] === m) + 1, lead = sorted[0];
      return `<tr><td>${label}</td><td class="n"><b>${fmt(f(m))}</b></td><td class="n ${rank <= 3 ? "good" : ""}">#${rank} of ${all.length}</td><td class="small">${lead[0] === m ? "You lead" : esc(lead[0].name)}</td></tr>`; }).join("");
    return `<h2>Other airlines</h2>
      <h3>Your standing</h3><table><tr><th>Measure</th><th class="n">You</th><th class="n">Rank</th><th>Leader</th></tr>${stand}</table>
      <h3>All airlines</h3><p class="small muted">${list.length} rival airlines flying.</p>
      <table><tr>${th("name", "Airline")}${th("home", "Home")}${th("fleet", "Aircraft", 1)}${th("routes", "Routes", 1)}${th("pax", "Pax/turn", 1)}${th("brand", "Brand", 1)}</tr>
      ${rows.map(x => `<tr class="click" data-act="airline" data-id="${x.a.id}"><td><i class="sw" style="background:${alColor(x.a)}"></i>${esc(x.name)}${x.sale ? ' <span class="pill">for sale</span>' : ""}${x.a.owner === me().id ? ' <span class="pill">yours</span>' : ""}</td><td>${esc(x.home)}</td><td class="n">${x.fleet}</td><td class="n">${x.routes}</td><td class="n">${num(x.pax)}</td><td class="n">${Math.round(x.brand)}</td></tr>`).join("")}</table>`;
  };
  VIEWS.news = () => `<h2>News</h2>${st.news.slice(0, 150).map(n => `<div class="news ${n.kind}"><div class="d">${dateStr(n.turn)}</div>${esc(n.text)}</div>`).join("")}`;
  function yearStats(m) {
    const by = {};
    for (const h of m.history) { const y = E.dateOf(h.turn).getUTCFullYear(), o = by[y] || (by[y] = { y, profit: 0, pax: 0, rev: 0 }); const yf = E.yearFrac(h.turn); o.profit += E.nominal(h.profit, yf); o.rev += E.nominal(h.revenue, yf); o.pax += h.pax; }
    return by;
  }
  VIEWS.airline = () => {
    const m = me(), yf = yfNow(), by = yearStats(m), cur = E.dateOf(st.turn).getUTCFullYear(), years = Object.keys(by).map(Number).sort((a, b) => a - b);
    const ytd = by[cur] || { pax: 0 }, prev = by[cur - 1], L = m.last, bp = E.brandParts(st, m), lf = L && L.ask ? L.rpk / L.ask : 0;
    const pshort = (v, exact) => exact ? num(v) : v >= 1e6 ? (v / 1e6).toFixed(1) + "M" : v >= 1e3 ? Math.round(v / 1e3) + "k" : num(v);
    const types = [...new Set(m.fleet.map(p => p.type))], show = ui.showType && E.ACI[ui.showType] ? ui.showType : types[0] || DEFAULT_MODEL;
    const modelOpts = (types.length ? `<optgroup label="Your fleet">${types.map(t => `<option value="${esc(t)}"${t === show ? " selected" : ""}>${esc(acName(t))}</option>`).join("")}</optgroup>` : "") + `<optgroup label="All aircraft">${E.aircraft.map(a => `<option value="${esc(a.id)}"${a.id === show && !types.includes(a.id) ? " selected" : ""}>${esc(a.name)} (${a.entry})</option>`).join("")}</optgroup>`;
    const rivalsHere = E.active(st).filter(a => !a.player && a.routes.some(r => r.a === m.home || r.b === m.home));
    return `<h2>${esc(m.name)}</h2>
      ${m.negRun ? `<div class="msg">Overdrawn and losing money: ${m.negRun} of ${E.BANKRUPT_TURNS} turns before bankruptcy. See Finance.</div>` : ""}
      <div class="cards"><div class="card"><b>${L ? num(L.pax) : "-"}</b><span>Passengers last turn</span></div><div class="card"><b>${num(ytd.pax)}</b><span>Passengers ${cur} so far</span></div><div class="card"><b>${prev ? num(prev.pax) : "-"}</b><span>Passengers ${cur - 1}</span></div>
      <div class="card"><b>${L ? pct(lf) : "-"}</b><span>Load factor</span></div><div class="card"><b>${m.fleet.length}</b><span>Aircraft</span></div><div class="card"><b>${m.routes.length}</b><span>Routes</span></div></div>
      <h3>Passengers by year</h3>${lineChart(years.map(y => ({ x: y, y: by[y].pax, ytd: y === cur })), pshort, "Passengers by year")}
      <h3>Brand: ${Math.round(m.brand)} · ${E.brandLabel(m.brand)}</h3><div class="meter"><i style="width:${m.brand}%"></i></div>
      <p class="small">Target ${Math.round(bp.target)}: reputation over time ${bp.parts.age.toFixed(1)} · advertising and sponsorship ${bp.parts.ads.toFixed(1)} · network ${bp.parts.size.toFixed(1)} · service ${bp.parts.service.toFixed(1)} · reliability ${bp.parts.reliability.toFixed(1)}</p>
      <h3>Hubs and offices</h3>
      <table><tr><th>City</th><th>Type</th><th class="n">Routes</th><th class="n">Airport</th></tr>${m.offices.map(id => `<tr class="click" data-act="city" data-id="${id}"><td>${esc(city(id).name)}</td><td>${m.hubs[id] === "hub" ? "Hub" : m.hubs[id] === "focus" ? "Focus city" : "Office"}</td><td class="n">${m.routes.filter(r => r.a === id || r.b === id).length}</td><td class="n">L${E.airport(st, id).level}</td></tr>`).join("")}</table>
      <h3>Other airlines at ${esc(city(m.home).name)}</h3><p class="small">${rivalsHere.map(a => `<a href="#" data-act="airline" data-id="${a.id}">${esc(a.name)}</a>`).join(", ") || "None yet."}</p>
      ${E.holidayNote(st.turn).length ? `<p class="small">This turn: ${E.holidayNote(st.turn).join(", ")}.</p>` : ""}
      <h3>Name and livery</h3><label class="small muted">Name<br><input type="text" id="aname" value="${esc(m.name)}" maxlength="40" style="width:100%"></label>
      <div class="planebox" id="plane2" style="margin:10px 0">${planeHTML(m.livery, m.name, show)}</div>
      <label class="small muted">Show aircraft <select data-in="amodel">${modelOpts}</select></label>
      <div class="lv" id="lv2" style="grid-template-columns:repeat(2,minmax(0,1fr));margin-top:8px"></div><button class="btn primary" data-act="savename" style="margin-top:10px">Apply name</button>
      <p class="small muted">Home base ${esc(city(m.home).name)} · ${esc(E.nationality(m, yf))} · ${esc(m.preset || "")} funds</p>
      <h3>Save game</h3><div class="row">${[1, 2, 3].map(n => `<button class="btn" data-act="save" data-k="${n}">Save to slot ${n}</button>`).join("")}</div>
      <h3>Load</h3><div id="slots"></div><h3>New game</h3><button class="btn" data-act="newgame">Start a new airline</button>`;
  };

  // ---------- pop-up windows ----------
  const MODALS = {};
  // turn report
  function openReport(rep, before, n) { openModal({ kind: "report", title: `${n > 1 ? n + " turns flown" : "Turn report"} · ${dateStr(rep.turn)}`, rep, before, size: "medium" }); }
  MODALS.report = mo => {
    const m = me(), rep = mo.rep, yf = E.yearFrac(rep.turn), h = m.history, prev = h[h.length - 2], yearAgo = h[h.length - 27];
    const avg = h.slice(-14, -1), avgPax = avg.length ? avg.reduce((s, x) => s + x.pax, 0) / avg.length : 0;
    const cmp = (v, base) => base ? `<span class="${v >= base ? "good" : "bad"}">${sgnPct(v / base - 1)}</span>` : "<span class='muted'>-</span>";
    const news = []; for (const x of st.news) { if (mo.before.news && x === mo.before.news) break; news.push(x); }
    const lf = rep.ask ? rep.rpk / rep.ask : 0;
    const groups = {}; for (const k in rep.cost) groups[E.COST_GROUPS[k] || k] = (groups[E.COST_GROUPS[k] || k] || 0) + rep.cost[k];
    return `<div class="cards"><div class="card"><b>${money(rep.revenue, yf)}</b><span>Revenue</span></div><div class="card"><b>${money(rep.costs, yf)}</b><span>Expenses</span></div><div class="card"><b class="${rep.profit < 0 ? "bad" : "good"}">${money(rep.profit, yf)}</b><span>Profit</span></div>
      <div class="card"><b>${money(m.cash)}</b><span>Cash now</span></div><div class="card"><b class="${m.cash - mo.before.cash < 0 ? "bad" : "good"}">${money(m.cash - mo.before.cash)}</b><span>Cash change</span></div><div class="card"><b>${pct(lf)}</b><span>Load factor</span></div></div>
      ${(() => { const due = (st.leaseDue || []).map(id => E.planeById(m, id)).filter(p => p && !p.owned && p.lease.due); if (!due.length) return "";
        return `<div class="card" style="margin:10px 0"><b>Leases due</b><p class="small muted" style="margin:4px 0">These aircraft go back to the lessor at the end of next turn unless you extend them.</p><table>${due.map(p => `<tr><td>${esc(p.name)} <span class="muted small">${esc(acName(p.type))} · ${Math.floor(yfNow() - p.built)} yrs old</span></td><td class="n small">${money(E.extendOffer(st, m, p))}/turn</td><td class="n">${[1, 2, 5].map(y => `<button class="btn small" data-act="extend" data-id="${p.id}" data-k="${y}">+${y} yr</button>`).join(" ")} <button class="btn small" data-act="returnlease" data-id="${p.id}">Return now</button></td></tr>`).join("")}</table></div>`; })()}
      <h3>Passengers</h3>
      <table><tr><td>This turn</td><td class="n"><b>${num(rep.pax)}</b></td><td></td></tr><tr><td>Turn before</td><td class="n">${prev ? num(prev.pax) : "-"}</td><td class="n">${prev ? cmp(rep.pax, prev.pax) : ""}</td></tr>
      <tr><td>Normal (last 6 months)</td><td class="n">${avgPax ? num(avgPax) : "-"}</td><td class="n">${avgPax ? cmp(rep.pax, avgPax) : ""}</td></tr><tr><td>Same time last year</td><td class="n">${yearAgo ? num(yearAgo.pax) : "-"}</td><td class="n">${yearAgo ? cmp(rep.pax, yearAgo.pax) : ""}</td></tr></table>
      ${rep.strike ? `<div class="msg">Strike: ${STAFF[rep.strike.k]} walked out; ${pct(rep.strike.cut)} of flights cancelled.</div>` : ""}
      <h3>Where the money went</h3><table>${Object.entries(groups).filter(([, v]) => v > 0.5).sort((a, b) => b[1] - a[1]).map(([k, v]) => `<tr><td>${esc(k)}</td><td class="n">${money(v, yf)}</td></tr>`).join("")}</table>
      <h3>News</h3>${news.length ? news.slice(0, 30).map(x => `<div class="news ${x.kind}"><div class="d">${dateStr(x.turn)}</div>${esc(x.text)}</div>`).join("") : `<p class="muted small">Quiet fortnight.</p>`}
      <div class="row" style="margin-top:12px"><button class="btn primary" data-act="closeModal">Continue</button></div>`;
  };

  // city menu
  function openCity(id) { openModal({ kind: "city", id, title: city(id).name, size: "medium" }); }
  MODALS.city = mo => {
    const m = me(), id = mo.id, c = city(id), yf = yfNow(), oi = E.cityOI(id, yf), ap = E.airport(st, id), can = E.canServe(m, id, st.turn);
    const sov = E.sovereign(id, yf), bl = { W: "Western bloc", S: "Soviet bloc", N: "Non-aligned", C: "China", B: "Divided city" }[E.cityBloc(id, yf)];
    const use = E.slotUse(st)[id] || new Int16Array(168), cap = E.slotCap(st, m, id), tz = E.tz(id);
    const freeDay = [...Array(24)].map((_, h) => Math.min(...[0, 1, 2, 3, 4, 5, 6].map(d => cap - use[d * 24 + h])));
    const here = E.active(st).filter(a => a.offices.includes(id) || a.routes.some(r => r.a === id || r.b === id));
    const office = m.offices.includes(id), hub = m.hubs[id];
    const markets = []; for (const x of E.cities) { if (x.id === id || E.cityS(x.id, yf) <= 0) continue; const mk = E.market(id, x.id, st.turn); if (mk.Q > 0) markets.push([x.id, mk.Q, mk.d]); }
    markets.sort((a, b) => b[1] - a[1]);
    const vis = c.tour + c.rel;
    let actions = "";
    if (!can.ok) actions = `<div class="msg">${esc(can.why)}</div>`;
    else if (!office) actions = `<p>You have no presence here. An office (check-in, ticketing, ground staff) costs <b>${money(E.officeCost(st, m, id))}</b> to open${E.foreign(st, m, id) ? " (abroad: dearer to set up and run)" : ""}, then about ${money(16000 * E.wageFactor(m, yf) * (E.foreign(st, m, id) ? 1.5 : 1))} a turn plus more for every flight.</p><div class="row"><button class="btn primary" data-act="office" data-id="${id}">Open office</button><button class="btn" data-act="routeTo" data-id="${id}">Plan a route here</button></div>`;
    else actions = `<div class="row">${hub ? `<button class="btn primary" data-act="hubMenu" data-id="${id}">Manage ${hub === "hub" ? "hub" : "focus city"}</button>` : `<button class="btn" data-act="sethub" data-id="${id}" data-k="focus">Make focus city (${money(E.hubCost(st, m, "focus", id))})</button><button class="btn" data-act="sethub" data-id="${id}" data-k="hub">Make hub (${money(E.hubCost(st, m, "hub", id))})</button>`}
      ${!hub ? `<button class="btn" data-act="routeTo" data-id="${id}">Plan a route here</button>` : `<button class="btn" data-act="newrouteFrom" data-id="${id}">New route from here</button>`}${id !== m.home ? `<button class="btn small" data-act="closeOffice" data-id="${id}">Close office</button>` : ""}</div>`;
    return `<p class="small muted">${esc(sov)}${sov !== c.country ? ` (today ${esc(c.country)})` : ""} · ${bl} · ${esc(c.region)} · ${esc(c.codes)} · UTC${tz >= 0 ? "+" : ""}${tz}</p>
      ${actions}
      <div class="cards" style="margin-top:10px"><div class="card"><b>${E.score(oi.S)}</b><span>Demand score (of 300)</span></div><div class="card"><b>${c.biz || "-"}</b><span>Business draw</span></div><div class="card"><b>${vis || "-"}</b><span>Tourism draw</span></div>
        <div class="card"><b>L${ap.level}${ap.up ? "→" + (ap.level + 1) : ""}</b><span>Airport level</span></div><div class="card"><b>${cap}</b><span>Departures an hour</span></div><div class="card"><b>${num(E.runway(st, id))} ft</b><span>Longest runway</span></div></div>
      <p class="small">${c.tour ? `Tourist season: ${c.season === "summer_n" ? "northern summer" : c.season === "summer_s" ? "southern summer" : c.season === "winter" ? "winter (skiing)" : c.season === "tropical" ? "winter sun" : "all year"}. ` : ""}${c.note ? esc(c.note) : ""}</p>
      <h3>Airport: free departure slots (busiest day)</h3>${hourStrip(freeDay, "Local time 00–23", "free")}
      ${(() => { const mine = m.routes.filter(r => r.a === id || r.b === id || (r.stops || []).includes(id)), L = m.last ? m.last.routes : {}; if (!mine.length) return "";
        return `<h3>Your routes here</h3><table><tr><th>Route</th><th class="n">Flights/wk</th><th class="n">Load</th><th class="n">Profit</th></tr>${mine.map(r => { const x = L[r.id] || {}; return `<tr class="click" data-act="route" data-id="${r.id}"><td>${esc(city(r.a).name)} – ${esc(city(r.b).name)}${(r.stops || []).length ? ` <span class="small muted">via ${r.stops.map(c => esc(city(c).name)).join(", ")}</span>` : ""}</td><td class="n">${E.routeFreq(r)}</td><td class="n">${x.lf !== undefined ? pct(x.lf) : "-"}</td><td class="n ${x.profit < 0 ? "bad" : ""}">${x.profit !== undefined ? money(x.profit) : "-"}</td></tr>`; }).join("")}</table><p class="small muted">Click a route to change its timetable, fares or service.</p>`; })()}
      <h3>Airlines here</h3>${here.length ? `<table>${here.map(a => `<tr class="click" data-act="airline" data-id="${a.id}"><td><i class="sw" style="background:${alColor(a)}"></i>${esc(a.name)}${a.player ? " (you)" : ""}</td><td>${a.hubs[id] === "hub" ? "Hub" : a.hubs[id] === "focus" ? "Focus city" : "Station"}</td><td class="n">${a.routes.filter(r => r.a === id || r.b === id).reduce((s, r) => s + E.routeFreq(r), 0)} flights/wk</td></tr>`).join("")}</table>` : `<p class="muted small">No airline flies here yet.</p>`}
      <h3>Biggest travel markets</h3><table><tr><th>To</th><th class="n">Miles</th><th class="n">Travellers/wk</th><th></th></tr>${markets.slice(0, 10).map(([x, q, d]) => `<tr><td>${esc(city(x).name)}</td><td class="n">${num(d * 0.621371)}</td><td class="n">${num(q)}</td><td class="n">${m.hubs[id] ? `<button class="btn small" data-act="routePair" data-a="${id}" data-b="${x}">Route</button>` : m.hubs[x] ? `<button class="btn small" data-act="routePair" data-a="${x}" data-b="${id}">Route</button>` : ""}</td></tr>`).join("")}</table>`;
  };

  // hub menu
  MODALS.hub = mo => {
    const m = me(), id = mo.id, yf = yfNow(), am = E.amen(m, id), kind = m.hubs[id];
    const based = m.fleet.filter(p => p.base === id), dep = E.departures(st, m)[id] || 0;
    const use = E.slotUse(st)[id] || new Int16Array(168), cap = E.slotCap(st, m, id);
    const mine = new Int16Array(168); for (const r of m.routes) for (const t of E.trips(st, m, r)) { if (r.a === id) mine[Math.floor(E.wmod(t.dep + E.tz(id) * 60) / 60)]++; if (r.b === id) mine[Math.floor(E.wmod(t.retDep + E.tz(id) * 60) / 60)]++; }
    const peak = [...Array(24)].map((_, h) => Math.max(...[0, 1, 2, 3, 4, 5, 6].map(d => mine[d * 24 + h])) / Math.max(1, cap));
    return `<p class="small muted">${kind === "hub" ? "Hub" : "Focus city"} · ${dep} of your flights a week · ${based.length} aircraft based here · airport level ${E.airport(st, id).level}, ${cap} departures an hour for you</p>
      <h3>Facilities</h3>
      <table><tr><th>Facility</th><th>What it does</th><th class="n">Build</th><th class="n">Per turn</th><th></th></tr>
      ${Object.entries(E.AMENITIES).map(([k, A]) => { const c = E.amenCost(st, m, k, id), on = !!am[k], early = yf < A.from;
        return `<tr><td><b>${A.name}</b></td><td class="small">${A.desc}</td><td class="n">${money(c.setup)}</td><td class="n">${money(c.run)}</td><td class="n">${early ? `<span class="muted small">from ${A.from}</span>` : on ? `<span class="pill">Built</span> <button class="btn small" data-act="amen" data-id="${id}" data-k="${k}" data-on="0">Close</button>` : `<button class="btn small" data-act="amen" data-id="${id}" data-k="${k}" data-on="1">Build</button>`}</td></tr>`; }).join("")}</table>
      <h3>Your departures by hour (busiest day)</h3>${hourStrip(peak, "Share of your slots used", "appeal")}
      <h3>Routes from here</h3><table>${m.routes.filter(r => r.a === id).map(r => `<tr class="click" data-act="route" data-id="${r.id}"><td>${esc(city(r.b).name)}</td><td class="n">${E.routeFreq(r)}/wk</td></tr>`).join("") || `<tr><td class="muted">None</td></tr>`}</table>
      <h3>Aircraft based here</h3><p class="small">${based.map(p => esc(p.name) + " (" + esc(acName(p.type)) + ")").join(", ") || "None yet. Aircraft take the base of the first route they fly."}</p>
      <div class="row" style="margin-top:12px"><button class="btn" data-act="newrouteFrom" data-id="${id}">New route from here</button>${id !== m.home ? `<button class="btn small" data-act="unhub" data-id="${id}">Stop being a ${kind === "hub" ? "hub" : "focus city"}</button>` : ""}</div>`;
  };

  // route window with the scheduler
  function openRoute(r, isNew) { openModal({ kind: "route", route: JSON.parse(JSON.stringify(r)), isNew, title: isNew ? "New route" : `${city(r.a).name} – ${city(r.b).name}`, plane: null, days: [1, 1, 1, 1, 1, 1, 1], q: "", stopQ: "" }); }
  function newRouteDraft(a, b) { const m = me(); a = a || (m.hubs[m.home] ? m.home : Object.keys(m.hubs)[0]); const r = { id: null, a, b: b || null, stops: [], flights: [], fares: { F: 0, J: 0, Y: 0 } }; resetFares(r); return r; }
  MODALS.route = mo => {
    const m = me(), r = mo.route, yf = yfNow();
    const origins = Object.keys(m.hubs).map(id => `<option value="${id}"${id === r.a ? " selected" : ""}>${esc(city(id).name)}</option>`).join("");
    if (!r.b) {
      const q = mo.q.toLowerCase(), res = q ? E.cities.filter(c => c.id !== r.a && (c.name + " " + c.country + " " + c.codes).toLowerCase().includes(q)).slice(0, 12) : [];
      const markets = []; for (const x of E.cities) { if (x.id === r.a || E.cityS(x.id, yf) <= 0) continue; const mk = E.market(r.a, x.id, st.turn); if (mk.Q > 0) markets.push([x.id, mk.Q, mk.d]); } markets.sort((a, b) => b[1] - a[1]);
      return `<div class="row"><label class="small muted">From</label><select data-in="orig">${origins}</select></div>
        <h3>Destination</h3><div class="row"><input type="search" id="destq" data-in="destq" value="${esc(mo.q)}" placeholder="Search cities" style="flex:1"><button class="btn" data-act="pickmap">Pick on globe</button></div>
        <table>${(res.length ? res.map(c => [c.id, E.market(r.a, c.id, st.turn).Q, E.dist(r.a, c.id)]) : markets.slice(0, 12)).map(([x, qq, d]) => `<tr><td>${esc(city(x).name)} <span class="muted small">${esc(city(x).country)}</span></td><td class="n">${num(d * 0.621371)} mi</td><td class="n">${num(qq)}/wk</td><td class="n"><button class="btn small" data-act="dest" data-id="${x}">Choose</button></td></tr>`).join("")}</table>`;
    }
    r.sched = r.sched || E.schedOf(r);
    mo.comp = E.compileSched(st, m, r); r.flights = mo.comp.flights;
    const blkS = (() => { const p0 = r.flights[0] && E.planeById(m, r.flights[0].plane); return p0 ? E.blockMin(p0.type, r) : Math.round(E.routeDist(r) / 420 * 60 + 25); })();
    if (!r.svc) r.svc = E.defaultSvc(blkS, yf);
    const ex = E.svcExpect(blkS, yf), svcSel = k => `<label class="small muted">${{ meal: "Food", drink: "Drinks", extra: "Comfort extras" }[k]}<select data-in="svc" data-k="${k}">${E.SERVICE[k].map((o, i) => (o.from && o.from > yf) ? "" : `<option value="${i}"${r.svc[k] === i ? " selected" : ""}>${esc(E.svcName(k, i, yf))}${o.cost ? ` (~${money(o.cost * (k === "extra" ? 1 : clamp(blkS / 120, 0.5, 2.5)), yf, true)}/pax)` : ""}</option>`).join("")}</select></label>`;
    const sv = E.svcValue(r.svc, blkS, yf);
    const est = E.estimate(st, m, r), def = est.def, pts = [r.a, ...(r.stops || []), r.b], legs = E.legs(r);
    const last = r.id && m.last && m.last.routes[r.id];
    const fareRow = k => { if (k === "J" && !E.hasBusiness(yf)) return ""; const lo = def[k] * 0.85, hi = def[k] * 1.15, mx = def[k] * 1.8, val = r.fares[k];
      return `<div class="fare"><b>${{ F: "First", J: "Business", Y: "Economy" }[k]}</b><input type="number" min="1" step="1" data-in="fare" data-k="${k}" value="${Math.round(E.nominal(val, yf))}"><div><div class="range"><i style="left:${lo / mx * 100}%;width:${(hi - lo) / mx * 100}%"></i><b style="left:${Math.min(99, val / mx * 100)}%"></b></div><span class="small muted">Market ${money(lo, yf, true)}–${money(hi, yf, true)}</span></div></div>`; };
    const rivals = est.rivals || [];
    const need = E.needOffices(m, r);
    return `<div class="rgrid"><div>
        <div class="row"><select data-in="orig"${r.id ? " disabled" : ""}>${origins}</select><span>→ <b>${esc(city(r.b).name)}</b></span>${r.id ? "" : `<button class="btn small" data-act="cleardest">Change</button>`}</div>
        <p class="small">${pts.map((id, i) => `${i ? ` <span class="muted">${num(legs[i - 1][2] * 0.621371)} mi</span> → ` : ""}<b>${esc(city(id).name)}</b>${i > 0 && i < pts.length - 1 ? ` <button class="btn small" data-act="rmstop" data-i="${i - 1}">✕</button>` : ""}`).join("")}</p>
        ${(r.stops || []).length < 4 ? `<div class="row"><input type="search" data-in="stopq" value="${esc(mo.stopQ)}" placeholder="Add a fuel stop" style="flex:1"><button class="btn small" data-act="suggest">Suggest</button></div>${mo.stopQ ? `<table>${E.cities.filter(c => !pts.includes(c.id) && (c.name + " " + c.codes).toLowerCase().includes(mo.stopQ.toLowerCase())).slice(0, 6).map(c => `<tr><td>${esc(c.name)}</td><td class="n"><button class="btn small" data-act="addstop" data-id="${c.id}">Add</button></td></tr>`).join("")}</table>` : ""}` : ""}
        <div class="kv small" style="margin-top:8px"><div>Market, all carriers</div><div>${num(est.market)} a week each way</div><div>Local times</div><div>UTC${E.tz(r.a) >= 0 ? "+" : ""}${E.tz(r.a)} → UTC${E.tz(r.b) >= 0 ? "+" : ""}${E.tz(r.b)}</div>${need.length ? `<div>New offices needed</div><div>${need.map(i => esc(city(i).name)).join(", ")} · ${money(need.reduce((s, i) => s + E.officeCost(st, m, i), 0))}</div>` : ""}</div>
        <h3>Fares (one way)</h3>${fareRow("F")}${fareRow("J")}${fareRow("Y")}<button class="btn small" data-act="deffares">Reset</button>
        <h3>On board</h3><div class="svcsel">${svcSel("meal")}${svcSel("drink")}${svcSel("extra")}</div>
        <p class="small ${sv < -0.02 ? "bad" : sv > 0.02 ? "good" : "muted"}">On a ${hm(blkS)} flight in ${Math.floor(yf)} passengers expect about: ${esc(E.svcName("meal", Math.round(ex.meal - 0.2), yf).toLowerCase())}, ${esc(E.svcName("drink", Math.round(ex.drink - 0.2), yf).toLowerCase())}. ${sv < -0.02 ? "You're offering less, which costs passengers." : sv > 0.02 ? "You're offering more, which wins passengers who care about comfort." : "You're about level with that."}</p>
        <h3>Competition</h3>${rivals.length ? `<table><tr><th>Airline</th><th class="n">Flights/wk</th><th class="n">Economy fare</th></tr>${rivals.map(o => `<tr class="click" data-act="airline" data-id="${o.al.id}"><td><i class="sw" style="background:${alColor(o.al)}"></i>${esc(o.al.name)}</td><td class="n">${E.routeFreq(o.r)}</td><td class="n">${money(o.r.fares.Y)}</td></tr>`).join("")}</table>` : `<p class="small muted">Nobody else flies it.</p>`}
        ${last ? `<h3>Last turn</h3><div class="kv small"><div>Passengers</div><div>${num(last.pax)}${last.paxConn > 0.5 ? ` <span class="muted">(${num(last.paxLocal)} local, ${num(last.paxConn)} connecting)</span>` : ""}</div><div>Load factor</div><div>${pct(last.lf)}</div><div>Profit</div><div class="${last.profit < 0 ? "bad" : "good"}">${money(last.profit)}</div></div>` : ""}
        ${est.empty ? "" : `<h3>This schedule (estimate, per turn)</h3><div class="kv small"><div>Passengers</div><div>${num(est.pax * 2)}${est.conn > 0.5 ? ` <span class="muted">(${num(est.local * 2)} local, ${num(est.conn * 2)} connecting)</span>` : ""}</div><div>Load factor</div><div>${pct(est.lf)}</div><div>Revenue</div><div>${money(est.rev * 2)}</div><div>Costs</div><div>${money(est.cost * 2)}</div><div>Profit</div><div class="${est.profit < 0 ? "bad" : "good"}">${money(est.profit * 2)}</div>${est.mat < 1 ? `<div>Route still building up</div><div>${pct(est.mat)}</div>` : ""}</div>
        ${[0, 1].map(D => `<table class="dtab"><caption>${esc(city(D ? r.b : r.a).name)} → ${esc(city(D ? r.a : r.b).name)}</caption><tr><th></th>${E.DAYS.map(d => `<th class="n">${d}</th>`).join("")}</tr><tr><td>Flights</td>${est.days[D].map(x => `<td class="n">${x.n || ""}</td>`).join("")}</tr><tr><td>Seats</td>${est.days[D].map(x => `<td class="n">${x.seats || ""}</td>`).join("")}</tr><tr><td>Passengers</td>${est.days[D].map(x => `<td class="n">${x.seats ? num(x.pax) : ""}</td>`).join("")}</tr><tr><td>Load</td>${est.days[D].map(x => `<td class="n">${x.seats ? pct(x.pax / x.seats) : ""}</td>`).join("")}</tr></table>`).join("")}`}
      </div><div>${scheduler(mo)}</div></div>
      <div class="row" style="margin-top:14px"><button class="btn primary" data-act="saveroute">${r.id ? "Save changes" : "Open route"}</button>${r.id ? `<button class="btn" data-act="closeroute">Close route</button>` : ""}<button class="btn" data-act="closeModal">Cancel</button></div>`;
  };
  // ---------- timetable editor ----------
  const tIn = (v, attrs) => `<input type="time" step="300" value="${E.fmtTime(v)}" ${attrs}>`;
  const parseT = v => { const m = /^(\d+):(\d+)/.exec(v || ""); return m ? (+m[1]) * 60 + (+m[2]) : null; };
  function scheduler(mo) {
    const m = me(), r = mo.route, yf = yfNow(), use = E.slotUse(st, m.routes.find(x => x.id === r.id));
    const others = m.routes.filter(x => x.id !== r.id), pt = E.planeTrips(st, m, others.concat([Object.assign({}, r, { id: r.id || -1 })]));
    const hrs = id => (pt[id] || []).reduce((s, t) => s + 2 * t.blk / 60, 0);
    const elig = m.fleet.filter(p => E.rangeOk(p.type, r) && (!p.base || p.base === r.a) && [r.a, ...(r.stops || []), r.b].every(id => E.canUseAirport(st, id, p.type).ok));
    const comp = mo.comp || { missing: [] };
    const blkOf = p => E.blockMin(p.type, r), refP = elig[0] || m.fleet[0], blk = refP ? blkOf(refP) : Math.round(E.routeDist(r) / 400 * 60 + 25), dtz = (E.tz(r.b) - E.tz(r.a)) * 60;
    const appeal = (dir) => [...Array(24)].map((_, h) => { const arr = ((h * 60 + blk + (dir ? -dtz : dtz)) % 1440 + 1440) % 1440; return [0, 1, 2, 3].reduce((s, t) => s + E.timeAppeal(t, h * 60 + 30, arr, blk), 0) / 4 / 1.25; });
    const free = id => { const cap = E.slotCap(st, m, id), u = use[id] || new Int16Array(168); return [...Array(24)].map((_, h) => Math.min(...[0, 1, 2, 3, 4, 5, 6].map(dd => cap - u[dd * 24 + h]))); };
    const rows = r.sched.map((sv, i) => {
      const pool = sv.planes.map(id => E.planeById(m, id)).filter(Boolean), b0 = pool[0] ? blkOf(pool[0]) : blk;
      const arrB = sv.t + b0 + dtz, retT = sv.rt ?? (arrB + (pool[0] ? E.turnMin(pool[0].type, m, r.b) : 40)), arrA = retT + b0 - dtz;
      const miss = comp.missing.filter(x => x.svc === i);
      const addable = elig.filter(p => !sv.planes.includes(p.id));
      return `<div class="card svc"><div class="row" style="justify-content:space-between"><b>Departure ${i + 1}</b><button class="btn small" data-act="svdel" data-i="${i}" aria-label="Remove departure">✕</button></div>
        <div class="svgrid"><label class="small muted">Leaves ${esc(city(r.a).name)}${tIn(sv.t, `data-in="svt" data-i="${i}"`)}</label>
          <label class="small muted">Arrives ${esc(city(r.b).name)}<b class="tv">${E.fmtTime(arrB)}</b></label>
          <label class="small muted">Leaves ${esc(city(r.b).name)}<select data-in="svrtm" data-i="${i}"><option value="asap"${sv.rt == null ? " selected" : ""}>As soon as ready (${E.fmtTime(retT)})</option><option value="set"${sv.rt != null ? " selected" : ""}>At a set time</option></select>${sv.rt != null ? tIn(sv.rt, `data-in="svrt" data-i="${i}"`) : ""}</label>
          <label class="small muted">Back at ${esc(city(r.a).name)}<b class="tv">${E.fmtTime(arrA)}</b></label></div>
        <div class="row small" style="margin:6px 0"><span class="muted">Days:</span><div class="dtog">${E.DAYS.map((dd, k) => `<button aria-pressed="${!!sv.days[k]}" data-act="svday" data-i="${i}" data-k="${k}">${dd[0]}</button>`).join("")}</div><span class="muted">· ${hm(b0)} each way, local times</span></div>
        <div class="row small">${pool.map(p => `<span class="chip">${esc(p.name)} <span class="muted">${esc(acName(p.type))}</span><button data-act="svrm" data-i="${i}" data-id="${p.id}" aria-label="Remove ${esc(p.name)}">✕</button></span>`).join("") || `<span class="muted">No aircraft yet</span>`}
          ${addable.length ? `<select data-in="svadd" data-i="${i}"><option value="">Add aircraft…</option>${addable.map(p => `<option value="${p.id}">${esc(p.name)} · ${esc(acName(p.type))} · ${E.cfgSeats(p.cfg)} seats · ${Math.round(hrs(p.id))} h/wk${p.base ? "" : " · not based"}</option>`).join("")}</select>` : ""}</div>
        ${miss.length ? `<div class="msg">Not covered: ${miss.map(x => E.DAYS[x.day]).join(", ")}. ${esc(miss[0].why)}. Add another aircraft or change the times.</div>` : sv.planes.length ? `<p class="small good" style="margin:4px 0 0">All ${sv.days.reduce((a, b) => a + b, 0)} departures covered.</p>` : ""}</div>`;
    }).join("");
    // each pooled aircraft's week, in the origin's local time
    const pool = [...new Set(r.sched.flatMap(sv => sv.planes))].map(id => E.planeById(m, id)).filter(Boolean);
    const tz = E.tz(r.a), W = 560, rh = 18, lab = 74, xs = mm => lab + (mm / 10080) * (W - lab - 4);
    const weeks = pool.length ? `<svg class="gantt" viewBox="0 0 ${W} ${pool.length * rh + 16}" role="img" aria-label="Week of each aircraft on this route">
      ${[0, 1, 2, 3, 4, 5, 6].map(d => `<line x1="${xs(d * 1440)}" x2="${xs(d * 1440)}" y1="0" y2="${pool.length * rh}" class="gl"/><text x="${xs(d * 1440 + 720)}" y="${pool.length * rh + 12}" class="ax" text-anchor="middle">${E.DAYS[d]}</text>`).join("")}
      ${pool.map((p, k) => { const tr = E.planeTrips(st, m, others.concat([Object.assign({}, r, { id: r.id || -1 })]))[p.id] || [];
        return `<text x="0" y="${k * rh + 12}" class="ax">${esc(p.name.slice(0, 12))}</text>` + tr.flatMap(t => { const me2 = t.route === (r.id || -1), out = [];
          for (const [a, b, kind] of [[t.dep, t.arrB, "fly"], [t.arrB, t.retDep, "gnd"], [t.retDep, t.arrA, "fly"]]) { let s0 = E.wmod(a + tz * 60), len = b - a; while (len > 0) { const take = Math.min(len, 10080 - s0); out.push(`<rect x="${xs(s0).toFixed(1)}" y="${k * rh + 3}" width="${Math.max(0.8, xs(s0 + take) - xs(s0)).toFixed(1)}" height="${rh - 6}" rx="2" class="${kind}${me2 ? " me" : ""}"/>`); len -= take; s0 = 0; } }
          return out; }).join(""); }).join("")}</svg>` : "";
    return `<h3>Timetable</h3>
      <p class="small muted">Set when flights leave each end. Put more than one aircraft on a departure when one plane can't make every day; each day goes to the first aircraft in the list that's free.</p>
      ${rows || `<p class="small muted">No departures yet.</p>`}
      <button class="btn" data-act="svnew">Add a departure</button>
      ${elig.length ? "" : `<p class="small muted">None of your aircraft can fly this route (range, runways or based elsewhere).</p>`}
      ${weeks ? `<h3>Aircraft on this route</h3>${weeks}<p class="small muted">Highlighted: this route. Grey: waiting at ${esc(city(r.b).name)}.</p>` : ""}
      <h3>When people want to fly</h3>
      ${hourStrip(appeal(0), `Leaving ${city(r.a).name}`, "appeal")}${hourStrip(free(r.a), `Free slots at ${city(r.a).name}`, "free")}
      ${hourStrip(appeal(1), `Leaving ${city(r.b).name}`, "appeal")}${hourStrip(free(r.b), `Free slots at ${city(r.b).name}`, "free")}`;
  }

  // fleet window
  function openFleet(sub) { if (ui.tab === "fleet") ui.tab = null; openModal({ kind: "fleet", title: "Fleet", sub: sub || "fleet", type: null, ship: null }); }
  MODALS.fleet = mo => {
    const m = me(), yf = yfNow(), sub = mo.sub, hrs = E.planeHours(st, m);
    const tabs = [["fleet", "My fleet"], ["used", "Buy used"], ["new", "Order new"], ["lease", "Lease"], ["orders", `On order (${m.orders.length})`]].map(([k, l]) => `<button aria-pressed="${sub === k}" data-act="fsub" data-k="${k}">${l}</button>`).join("");
    const spec = (a, extra = "") => `<div class="kv small"><div>Range</div><div>${mi(a.range)}</div><div>Cruise</div><div>${mph(a.speed)}</div><div>Fuel burn</div><div>${galh(a.burn)}</div><div>Cockpit crew</div><div>${a.cockpit}</div><div>Runway needed</div><div>${num(a.rwy)} ft</div><div>Turnaround</div><div>${E.turnMin(a.id)} min</div><div>Cargo hold</div><div>${lb(a.holdKg)}</div><div>Maker</div><div>${esc(a.maker)} · ${a.entry}${a.end < 2031 ? "–" + a.end : ""}</div>${extra}</div>`;
    let body = "";
    if (sub === "fleet") {
      const bases = [...new Set(m.fleet.map(p => p.base || ""))], fb = bases.includes(mo.fbase) ? mo.fbase : null;
      const F = fb === null ? m.fleet : m.fleet.filter(p => (p.base || "") === fb);
      const types = [...new Set(F.map(p => p.type))];
      const sel = mo.type && types.includes(mo.type) ? mo.type : types[0];
      const own = m.fleet.filter(p => p.owned).length, idleN = m.fleet.filter(p => !hrs[p.id]).length, onOrder = m.orders.reduce((s, o) => s + o.qty - o.delivered, 0);
      const head = `<div class="cards" style="margin-bottom:10px"><div class="card"><b>${m.fleet.length}</b><span>Aircraft (${own} owned, ${m.fleet.length - own} leased)</span></div><div class="card"><b>${idleN}</b><span>Not flying</span></div><div class="card"><b>${onOrder}</b><span>On order</span></div></div>
        ${bases.length > 1 ? `<label class="small muted">Base <select data-in="fbase"><option value="*">All bases</option>${bases.map(b => `<option value="${b}"${b === fb ? " selected" : ""}>${b ? esc(city(b).name) : "Not based yet"} (${m.fleet.filter(p => (p.base || "") === b).length})</option>`).join("")}</select></label>` : ""}`;
      const left = types.map(t => { const n = F.filter(p => p.type === t).length, used = F.filter(p => p.type === t && hrs[p.id] > 0).length; return `<button class="pl${t === sel ? " on" : ""}" data-act="ftype" data-k="${esc(t)}"><b>${esc(acName(t))}</b><span>${used} of ${n} flying</span></button>`; }).join("");
      let right = `<p class="muted">No aircraft yet.</p>`;
      if (sel) {
        const ps = F.filter(p => p.type === sel), a = E.ACI[sel], cfgs = [...new Set(ps.map(p => cfgLabel(p.cfg)))];
        const ship = mo.ship && ps.find(p => p.id === mo.ship), pt = ship && E.planeTrips(st, m)[ship.id];
        right = `<div class="planebox">${planeHTML(m.livery, m.name, sel)}</div>
          <h3>${esc(a.name)}</h3><p class="small">Your cabins: ${cfgs.map(esc).join("; ")}</p>
          <div class="cards"><div class="card"><b>${ps.length}</b><span>Aircraft</span></div><div class="card"><b>${Math.round(ps.reduce((s, p) => s + p.cond, 0) / ps.length)}%</b><span>Condition</span></div><div class="card"><b>${(ps.reduce((s, p) => s + yf - p.built, 0) / ps.length).toFixed(0)} yrs</b><span>Average age</span></div></div>
          ${spec(a)}
          <label class="small muted" style="display:block;margin-top:10px">Aircraft <select data-in="ship"><option value="">Choose one…</option>${ps.map(p => `<option value="${p.id}"${ship && ship.id === p.id ? " selected" : ""}>${esc(p.name)} · ${(yf - p.built).toFixed(0)} yrs · ${Math.round(p.cond)}% · ${Math.round(hrs[p.id] || 0)} h/wk</option>`).join("")}</select></label>
          ${ship ? `<div class="kv small" style="margin-top:8px"><div>Status</div><div>${ship.owned ? "Owned" : `Leased to ${dateStr(ship.lease.end)}`}</div><div>Cabin</div><div>${cfgLabel(ship.cfg)}</div><div>Built</div><div>${Math.floor(ship.built)}</div><div>Condition</div><div>${Math.round(ship.cond)}%</div><div>Based</div><div>${ship.base ? esc(city(ship.base).name) : "-"}</div>${ship.owned ? `<div>Value</div><div>${money(E.aircraftValue(ship.type, yf - ship.built, yf, ship.cond))}</div>` : `<div>Lease</div><div>${money(ship.lease.perTurn)} a turn</div>`}
              ${ship.cab ? `<div>Seats</div><div>${esc(E.CABIN.pitch[ship.cab.pitch ?? 1].name)}${ship.cfg.F + ship.cfg.J ? ` · ${esc(E.CABIN.seat[ship.cab.seat || 0].name)}` : ""}</div><div>Entertainment</div><div>${esc(E.CABIN.ife[ship.cab.ife || 0].name)}</div>` : ""}</div>
            ${!ship.owned ? `<div class="card" style="margin:8px 0"><b>${ship.lease.due ? "Lease due: goes back next turn" : `Lease ends ${dateStr(ship.lease.end)}`}</b><div class="row small" style="margin-top:6px">Extend at ${money(E.extendOffer(st, m, ship))} a turn: ${[1, 2, 5].map(y => `<button class="btn small" data-act="extend" data-id="${ship.id}" data-k="${y}">${y} year${y > 1 ? "s" : ""}</button>`).join("")}</div></div>` : ""}
            ${shipWeek(m, ship, pt)}
            ${pt && pt.length ? (() => { const idle = E.idlePlanes(st, m).filter(p => p.id !== ship.id).sort((x, y) => (y.type === ship.type) - (x.type === ship.type) || y.built - x.built);
              return `<div class="card" style="margin:8px 0"><b>Replace this aircraft</b><p class="small muted" style="margin:4px 0 6px">An unused aircraft takes over all of ${esc(ship.name)}'s flights at the same times.</p>
              ${idle.length ? `<div class="row"><select id="repl" style="flex:1">${idle.map(p => `<option value="${p.id}">${esc(p.name)} · ${esc(acName(p.type))} · ${(yf - p.built).toFixed(0)} yrs · ${E.cfgSeats(p.cfg)} seats</option>`).join("")}</select>
              <label class="small"><input type="checkbox" id="replsell"${ship.owned ? " checked" : ""}> ${ship.owned ? "Sell" : "Return"} ${esc(ship.name)} afterwards</label><button class="btn small primary" data-act="replace" data-id="${ship.id}">Replace</button></div>` : `<p class="small muted">You have no unused aircraft. Buy, order or lease one first.</p>`}</div>`; })() : ""}
            <div class="row"><input type="text" id="shipname" value="${esc(ship.name)}" maxlength="24" style="flex:1"><button class="btn small" data-act="rename" data-id="${ship.id}">Rename</button><button class="btn small" data-act="sell" data-id="${ship.id}">${ship.owned ? "Sell" : "Return"}</button></div>` : ""}`;
      }
      body = `${head}<div class="fgrid"><div class="planes">${left}</div><div>${right}</div></div>`;
    } else if (sub === "used") {
      const ok = st.used.filter(L => E.blocAllows(m, L.type, st.turn).ok), types = [...new Set(ok.map(L => L.type))];
      const sel = mo.utype && types.includes(mo.utype) ? mo.utype : null;
      const left = types.map(t => { const ls = ok.filter(L => L.type === t), pr = ls.map(L => L.price);
        return `<button class="pl${t === sel ? " on" : ""}" data-act="utype" data-k="${esc(t)}"><b>${esc(acName(t))}</b><span>${ls.length} for sale · ${money(Math.min(...pr))}${pr.length > 1 ? "–" + money(Math.max(...pr)) : ""}</span></button>`; }).join("");
      let right = `<p class="muted">Pick an aircraft type to see the airframes for sale.</p>`;
      if (sel) { const a = E.ACI[sel];
        right = `<div class="planebox">${planeHTML(m.livery, m.name, sel)}</div><h3>${esc(a.name)}</h3>${spec(a)}
          <h3>For sale</h3><table><tr><th>Seller</th><th class="n">Built</th><th class="n">Condition</th><th>Cabin</th><th class="n">Upkeep</th><th class="n">Price</th><th></th></tr>
          ${ok.filter(L => L.type === sel).sort((x, y) => x.price - y.price).map(L => `<tr><td>${esc(L.seller || "Aircraft broker")}</td><td class="n">${Math.floor(yf - L.age)}</td><td class="n">${L.cond}%</td><td class="small">${cfgLabel(L.cfg)}</td><td class="n" title="Maintenance cost compared with a new aircraft">×${E.maintAgeFactor(L.age).toFixed(1)}</td><td class="n">${money(L.price)}</td><td class="n"><button class="btn small" data-act="buy" data-id="${L.id}"${m.cash < L.price ? " disabled" : ""}>Buy</button></td></tr>`).join("")}</table>`; }
      body = `<div class="fgrid"><div class="planes">${left || `<p class="muted small">Nothing for sale right now.</p>`}</div><div>${right}</div></div>`;
    } else if (sub === "new" || sub === "lease") {
      const list = E.aircraft.filter(a => sub === "new" ? E.orderable(m, a.id, st.turn).ok : (E.leaseOffer(st, m, a.id) && E.blocAllows(m, a.id, st.turn).ok));
      const sel = mo.pick && list.find(a => a.id === mo.pick);
      let form = "";
      if (sel) {
        // remembered layout for this type, if you've bought it before
        const pref = (m.cfgPref || {})[sel.id];
        if (!(mo.cfg && mo.cfg.type === sel.id)) { const y0 = Math.max(yf, sel.entry); mo.cfg = { type: sel.id, ...(pref ? pref.cfg : E.defaultCfg(sel.id, yf)), qty: 1, years: 5, plan: "pdp" }; mo.cab = pref && pref.cab ? { ...pref.cab } : E.defaultCab(y0, "flag"); for (const k of ["seat", "ife"]) mo.cab[k] = Math.min(mo.cab[k] || 0, E.bestCab(k, y0)); }
        const cab = mo.cab, y0 = Math.max(yf, sel.entry), cmax = E.cabUnits(sel.id, cab);
        const cfg = { F: mo.cfg.F, J: mo.cfg.J, Y: mo.cfg.Y }, bad = E.validCfg(sel.id, cfg, y0, cab), units = E.cfgUnits(cfg);
        const cabSel = (k, label, show = true) => show ? `<label class="small muted">${label}<select data-in="cab" data-k="${k}">${E.CABIN[k].map((o, i) => (o.from && o.from > y0) ? "" : `<option value="${i}"${(cab[k] ?? (k === "pitch" ? 1 : 0)) === i ? " selected" : ""}>${esc(o.name)}${o.cost ? ` (+${money(o.cost, yf)}/seat)` : ""}</option>`).join("")}</select></label>` : "";
        const prod = `<div class="svcsel" style="margin-top:8px">${cabSel("pitch", "Legroom")}${cabSel("seat", "Premium seats", cfg.F + cfg.J > 0)}${cabSel("ife", "Entertainment")}</div>
          <p class="small muted">${pref ? "Using the layout from your last " + esc(sel.name) + ". " : ""}Better seats and entertainment win comfort-minded and business travellers, more so on long flights; what impresses in one decade is standard in the next. Adds ${money(E.cabinCost(cfg, cab), yf)} per aircraft.</p>`;
        const cabin = `<div class="row small"><label>First <input type="number" min="0" data-in="cfg" data-k="F" value="${cfg.F}"></label>${E.hasBusiness(yf) ? `<label>Business <input type="number" min="0" data-in="cfg" data-k="J" value="${cfg.J}"></label>` : ""}<label>Economy <input type="number" min="0" data-in="cfg" data-k="Y" value="${cfg.Y}"></label></div><div class="bar" style="margin:8px 0 2px"><i style="width:${Math.min(100, units / cmax * 100)}%;${units > cmax ? "background:var(--bad)" : ""}"></i></div><span class="small muted">Cabin space used: ${Math.round(units)} of ${Math.round(cmax)}. A first class seat takes 2.5 economy seats, business 1.8. Fixed for the aircraft's life.</span>${prod}`;
        if (sub === "new") {
          const q = E.orderQuote(st, m, sel.id, mo.cfg.qty, mo.cfg.plan, cfg, cab), plan = q.dp;
          form = `<div class="card" style="margin:10px 0"><div class="planebox">${planeHTML(m.livery, m.name, sel.id)}</div><h3>${esc(sel.name)}</h3>${spec(sel)}<h3>Cabin</h3>${cabin}
            <div class="row" style="margin-top:10px"><label class="small">Quantity <input type="number" min="1" max="300" data-in="q" data-k="qty" value="${mo.cfg.qty}"></label>
              <label class="small">Payment <select data-in="plan"><option value="pdp"${mo.cfg.plan === "pdp" ? " selected" : ""}>Deposit + payments until delivery</option><option value="cash"${mo.cfg.plan === "cash" ? " selected" : ""}>Pay in full now (−${pct(E.CASH_DISCOUNT)})</option></select></label></div>
            <div class="kv small" style="margin-top:8px"><div>Price each</div><div>${money(q.unit)}${E.bulkDiscount(mo.cfg.qty) ? ` (−${(E.bulkDiscount(mo.cfg.qty) * 100).toFixed(1)}% for ${mo.cfg.qty})` : ""}</div><div>Total</div><div>${money(q.total)}</div><div>Pay now</div><div><b>${money(q.now)}</b></div>${mo.cfg.plan === "pdp" ? `<div>Then each turn (to start)</div><div>${money(q.perTurnFirst)}</div>` : ""}<div>Deliveries</div><div>${dateStr(plan.first)} to ${dateStr(plan.last)}</div></div>
            ${bad ? `<div class="msg">${esc(bad)}</div>` : ""}<button class="btn primary" data-act="order"${bad ? " disabled" : ""} style="margin-top:8px">Place order</button></div>`;
        } else {
          const off = E.leaseOffer(st, m, sel.id); off.perTurn += E.leaseRate(sel.id, E.cabinCost(cfg, cab));
          form = `<div class="card" style="margin:10px 0"><div class="planebox">${planeHTML(m.livery, m.name, sel.id)}</div><h3>${esc(sel.name)}</h3>${spec(sel)}<h3>Cabin</h3>${cabin}
            <div class="row" style="margin-top:8px"><label class="small">Quantity <input type="number" min="1" max="50" data-in="q" data-k="qty" value="${mo.cfg.qty}"></label><label class="small">Years <select data-in="q" data-k="years">${[2, 5, 10].map(y => `<option${mo.cfg.years == y ? " selected" : ""}>${y}</option>`).join("")}</select></label></div>
            <div class="kv small" style="margin-top:8px"><div>Each, per turn</div><div>${money(off.perTurn)}</div><div>Security deposit</div><div>${money(off.perTurn * 2 * mo.cfg.qty)}</div><div>Age</div><div>${off.age ? off.age + " years" : "New"}</div></div>
            ${bad ? `<div class="msg">${esc(bad)}</div>` : ""}<button class="btn primary" data-act="lease"${bad ? " disabled" : ""} style="margin-top:8px">Sign lease</button></div>`;
        }
      }
      const makers = [...new Set(list.map(a => a.maker))].sort(), mk = sel ? sel.maker : mo.maker && makers.includes(mo.maker) ? mo.maker : null;
      const left = !mk ? makers.map(x => { const ms = list.filter(a => a.maker === x); return `<button class="pl" data-act="fmaker" data-k="${esc(x)}"><b>${esc(x)}</b><span>${ms.length} model${ms.length > 1 ? "s" : ""}: ${ms.slice(0, 3).map(a => esc(a.name.replace(x, "").trim())).join(", ")}${ms.length > 3 ? "…" : ""}</span></button>`; }).join("")
        : `<button class="pl" data-act="fmaker" data-k=""><b>‹ All manufacturers</b><span>${esc(mk)}</span></button>` + list.filter(a => a.maker === mk).map(a => `<button class="pl${sel && sel.id === a.id ? " on" : ""}" data-act="fpick" data-k="${esc(a.id)}"><b>${esc(a.name)}</b><span>${a.seats} seats · ${mi(a.range)} · ${sub === "new" ? money(E.newPrice(a.id)) : money(E.leaseOffer(st, m, a.id).perTurn) + "/turn"}</span></button>`).join("");
      body = `<div class="fgrid"><div class="planes">${left || `<p class="muted small">Nothing available.</p>`}</div><div>${form || `<p class="muted">${mk ? "Pick a model." : "Pick a manufacturer."}</p>`}</div></div>`;
    } else {
      body = m.orders.length ? `<table><tr><th>Aircraft</th><th class="n">Delivered</th><th class="n">Next</th><th class="n">Paid</th><th class="n">Still to pay</th><th></th></tr>${m.orders.map(o => { const left = o.items.filter(it => !it.done), nx = left.length ? Math.min(...left.map(it => it.t)) : null;
        return `<tr><td>${esc(acName(o.type))}<br><span class="small muted">${cfgLabel(o.cfg)}</span></td><td class="n">${o.delivered}/${o.qty}</td><td class="n">${nx !== null ? dateStr(nx) : "-"}</td><td class="n">${money(o.paid)}</td><td class="n">${money(left.reduce((s, it) => s + it.left, 0))}</td><td class="n"><button class="btn small" data-act="cancel" data-id="${o.id}">Cancel</button></td></tr>`; }).join("")}</table><p class="small muted">Cancelling forfeits what's been paid.</p>` : `<p class="muted">No orders.</p>`;
    }
    return `<div class="sub">${tabs}</div>${body}`;
  };
  function shipWeek(m, ship, trips) {
    if (!trips || !trips.length) return `<p class="small muted">Idle this week.</p>`;
    const tz = E.tz(ship.base || m.home), W = 520, rowH = 22, lab = 34, H = 7 * rowH + 16, xs = mm => lab + (mm / 1440) * (W - lab - 4), segs = [];
    for (const t of trips) { const dest = (city(t.b).codes || "").split(/[ /,]/)[0];
      for (let [a, b, kind, lbl] of [[t.dep, t.arrB, "fly", dest], [t.arrB, t.retDep, "gnd", ""], [t.retDep, t.arrA, "fly", ""]]) { let s = E.wmod(a + tz * 60), len = b - a; while (len > 0) { const dd = Math.floor(s / 1440) % 7, mm = s % 1440, take = Math.min(len, 1440 - mm); segs.push([dd, mm, mm + take, kind, lbl]); lbl = ""; len -= take; s = (s + take) % 10080; } } }
    return `<svg class="gantt" viewBox="0 0 ${W} ${H}">${E.DAYS.map((d, i) => `<text x="0" y="${i * rowH + rowH / 2 + 4}" class="ax">${d}</text>`).join("")}${[0, 6, 12, 18, 24].map(h => `<line x1="${xs(h * 60)}" x2="${xs(h * 60)}" y1="0" y2="${7 * rowH}" class="gl"/><text x="${xs(h * 60)}" y="${7 * rowH + 12}" class="ax" text-anchor="middle">${String(h).padStart(2, "0")}</text>`).join("")}${segs.map(([d, a, b, k, lbl]) => `<rect x="${xs(a).toFixed(1)}" y="${d * rowH + 3}" width="${Math.max(1, xs(b) - xs(a)).toFixed(1)}" height="${rowH - 6}" rx="3" class="${k}"/>${lbl ? `<text x="${(xs(a) + 3).toFixed(1)}" y="${d * rowH + rowH / 2 + 4}" class="tl">${esc(lbl)}</text>` : ""}`).join("")}</svg>`;
  }

  // a rival airline (limited view) and buying it
  MODALS.airline = mo => {
    const m = me(), a = E.al(st, mo.id), yf = yfNow();
    if (!a) return `<p class="muted">Gone.</p>`;
    const h = a.history.slice(-26), rev = h.reduce((s, x) => s + x.revenue, 0), prof = h.reduce((s, x) => s + x.profit, 0);
    const types = {}; a.fleet.forEach(p => types[p.type] = (types[p.type] || 0) + 1);
    const health = a.status !== "active" ? a.status : a.bankruptUntil ? "Bankrupt, for sale" : a.cash < 0 ? "Overdrawn" : prof < 0 ? "Losing money" : prof / Math.max(1, rev) > 0.08 ? "Doing well" : "Getting by";
    const forSale = a.status === "active" && !a.player && (E.distressed(st, a) || a.bankruptUntil) && !a.owner;
    const price = forSale ? E.price(st, a) : 0;
    const sizeBand = v => v > 1e9 ? "over $1B" : v > 1e8 ? "$100M–1B" : v > 1e7 ? "$10–100M" : v > 1e6 ? "$1–10M" : "under $1M";
    return `<div class="row"><i class="sw big" style="background:${alColor(a)}"></i><span class="small muted">${esc({ flag: "National airline", legacy: "Network airline", regional: "Regional airline", lcc: "Low-cost airline", leisure: "Holiday airline", player: "Your airline" }[a.kind] || a.kind)} · founded ${a.real ? "" : "as a startup "}${a.founded > 0 ? dateStr(a.founded) : "before 1945"} · home ${esc(city(a.home).name)}</span></div>
      <div class="planebox" style="margin:8px 0">${a.fleet.length ? planeHTML(a.livery, a.name, Object.entries(types).sort((x, y) => y[1] - x[1])[0][0]) : ""}</div>
      <div class="cards"><div class="card"><b>${a.fleet.length}</b><span>Aircraft</span></div><div class="card"><b>${a.routes.length}</b><span>Routes</span></div><div class="card"><b>${a.last ? num(a.last.pax) : "-"}</b><span>Passengers last turn</span></div>
        <div class="card"><b>${Math.round(a.brand)}</b><span>Brand · ${E.brandLabel(a.brand)}</span></div><div class="card"><b>${sizeBand(E.nominal(rev * 2, yf))}</b><span>Revenue a year (est.)</span></div><div class="card"><b class="${prof < 0 ? "bad" : ""}">${health}</b><span>Health</span></div></div>
      <h3>Hubs</h3><p class="small">${Object.entries(a.hubs).map(([c, k]) => `${esc(city(c).name)} (${k})`).join(", ") || "-"}</p>
      <h3>Fleet</h3><p class="small">${Object.entries(types).map(([t, n]) => `${n} × ${esc(acName(t))}`).join(", ") || "-"}</p>
      <h3>Routes</h3><p class="small">${a.routes.slice(0, 40).map(r => `${esc(city(r.a).name)}–${esc(city(r.b).name)}`).join(" · ") || "-"}${a.routes.length > 40 ? ` and ${a.routes.length - 40} more` : ""}</p>
      <div class="row" style="margin-top:10px"><button class="btn" data-act="showmap" data-id="${a.id}">Show on globe</button>
        ${forSale ? `<span class="small">For sale: <b>${money(price)}</b> plus its debts (${money(E.debt(st, a) + Math.max(0, -a.cash))})</span><button class="btn primary" data-act="buyal" data-id="${a.id}" data-k="merge">Buy and merge</button><button class="btn" data-act="buyal" data-id="${a.id}" data-k="sub">Buy as subsidiary</button>` : ""}
        ${a.owner === m.id ? `<button class="btn" data-act="mergesub" data-id="${a.id}">Merge into ${esc(m.name)}</button><button class="btn" data-act="sellsub" data-id="${a.id}">Sell it</button>` : ""}</div>`;
  };

  // ---------- clicks and inputs ----------
  function afterRender(root) {
    const slots = root.querySelector("#slots"); if (slots) renderLoadList(slots);
    const lv2 = root.querySelector("#lv2"); if (lv2) liveryControls(lv2, me().livery, () => { const sel = root.querySelector('[data-in="amodel"]'); root.querySelector("#plane2").innerHTML = planeHTML(me().livery, me().name, sel ? sel.value : undefined); $("#barlogo").innerHTML = tailSVG(me().livery); draw(); });
    const sv = root.querySelector("#sched");
    if (sv) {
      const W = +sv.dataset.w, lab = +sv.dataset.lab, rowH = +sv.dataset.rowh, ghost = sv.querySelector("#ghost");
      const toMin = e => { const r = sv.getBoundingClientRect(), x = (e.clientX - r.left) * W / r.width, y = (e.clientY - r.top) * W / r.width; const min = Math.round(((x - lab) / (W - lab - 4)) * 1440 / 15) * 15; return { min: Math.max(0, Math.min(1425, min)), day: Math.floor(y / rowH) }; };
      sv.addEventListener("mousemove", e => { const { min, day } = toMin(e), mo = ui.modal, p = E.planeById(me(), mo.plane); if (!p || day < 0 || day > 6) return; const len = (2 * E.blockMin(p.type, mo.route) + E.turnMin(p.type, me(), mo.route.b)) / 1440 * (W - lab - 4);
        ghost.setAttribute("x", lab + min / 1440 * (W - lab - 4)); ghost.setAttribute("y", day * rowH + 4); ghost.setAttribute("width", Math.min(len, W - 4 - (lab + min / 1440 * (W - lab - 4)))); ghost.setAttribute("height", rowH - 8); });
      sv.addEventListener("mouseleave", () => ghost.setAttribute("width", 0));
      sv.addEventListener("click", e => { const { min, day } = toMin(e); if (day < 0 || day > 6) return; addFlight(min, day); });
    }
  }
  function addFlight(t, day) {
    const mo = ui.modal, m = me(), r = mo.route, p = E.planeById(m, mo.plane); if (!p) return;
    const days = mo.days.slice(); days[day] = 1;
    const draft = Object.assign({}, r, { id: r.id || -1 }), routes = m.routes.filter(x => x.id !== r.id).concat([draft]);
    const use = E.slotUse(st, m.routes.find(x => x.id === r.id));
    const ok = [0, 1, 2, 3, 4, 5, 6].map(d => days[d] ? E.fits(st, m, p, draft, t, d, { use, routes, route: draft }) : "skip");
    const good = ok.map(x => x === null ? 1 : 0);
    if (!good.some(Boolean)) { ui.mmsg = { t: ok.find(x => x && x !== "skip") || "Doesn't fit" }; renderModal(); return; }
    r.flights.push({ plane: p.id, t, days: good });
    const fails = ok.map((x, d) => x && x !== "skip" ? `${E.DAYS[d]}: ${x}` : null).filter(Boolean);
    ui.mmsg = fails.length ? { t: `Added, except ${fails.join("; ")}` } : { t: `Added ${E.fmtTime(t)} on ${good.reduce((a, b) => a + b, 0)} days`, ok: true };
    renderModal();
  }
  document.addEventListener("click", e => {
    const el = e.target.closest("[data-act]"); if (!el || !st && !["closeModal"].includes(el.dataset.act)) return;
    e.preventDefault();
    const a = el.dataset.act, id = el.dataset.id, k = el.dataset.k, m = me(), mo = ui.modal;
    switch (a) {
      case "tab": if (k === "fleet") { openFleet(); return; } ui.tab = ui.tab === k ? null : k; ui.msg = null; render(); break;
      case "closedrawer": ui.tab = null; ui.msg = null; render(); break;
      case "mftoggle": ui.mf.open = !ui.mf.open; render(); break;
      case "massfare": { const mf = ui.mf, L = m.last ? m.last.routes : {}, yf = yfNow(), hub = ui.rhub; let n = 0;
        for (const r of m.routes) { if (hub && r.a !== hub && r.b !== hub) continue; const x = L[r.id]; if (!x || x.lf === undefined || x.lf * 100 < mf.lo || x.lf * 100 > mf.hi) continue;
          const d = E.defaultFares(E.dist(r.a, r.b), yf); for (const c of ["F", "J", "Y"]) if (d[c] > 0) r.fares[c] = d[c] * mf.pct / 100; n++; }
        act(null, `Fares set to ${mf.pct}% of market on ${n} route${n === 1 ? "" : "s"}.`); break; }
      case "closeModal": closeModal(); break;
      case "city": openCity(id); break;
      case "airline": openModal({ kind: "airline", id: +id, title: E.al(st, +id).name, size: "medium" }); break;
      case "showmap": ui.mapMode = String(id); renderMapModes(); closeModal(); centreOn(E.al(st, +id).home); break;
      case "rsort": { const s = ui.rsort; ui.rsort = { k, d: s.k === k ? -s.d : (k === "name" ? 1 : -1) }; render(); break; }
      case "asort": { const s = ui.asort || { k: "fleet", d: -1 }; ui.asort = { k, d: s.k === k ? -s.d : (k === "name" || k === "home" ? 1 : -1) }; render(); break; }
      case "fper": ui.fper = k; render(); break;
      case "newroute": openRoute(newRouteDraft(), true); break;
      case "newrouteFrom": openRoute(newRouteDraft(id), true); break;
      case "routeTo": { const h = m.hubs[m.home] ? m.home : Object.keys(m.hubs)[0]; openRoute(newRouteDraft(h, id), true); break; }
      case "routePair": openRoute(newRouteDraft(el.dataset.a, el.dataset.b), true); break;
      case "route": { const r = m.routes.find(x => x.id == id); if (r) openRoute(r, false); break; }
      case "dest": mo.route.b = id; mo.route.stops = []; resetFares(mo.route); mo.title = `${city(mo.route.a).name} – ${city(id).name}`; renderModal(); break;
      case "cleardest": mo.route.b = null; mo.route.flights = []; mo.route.sched = []; mo.route.stops = []; renderModal(); break;
      case "pickmap": ui.pick = "dest"; $("#modal").hidden = true; $("#mode").textContent = "Click a destination on the globe"; $("#mode").style.display = "block"; break;
      case "deffares": resetFares(mo.route); renderModal(); break;
      case "rmstop": mo.route.stops.splice(+el.dataset.i, 1); renderModal(); break;
      case "addstop": mo.route.stops.push(id); mo.stopQ = ""; renderModal(); break;
      case "suggest": { const t = (mo.plane && E.planeById(m, mo.plane) || m.fleet.slice().sort((x, y) => E.ACI[y.type].range - E.ACI[x.type].range)[0] || {}).type; if (!t) { mact("You need an aircraft first"); break; } const s = E.suggestStops(st, m, { a: mo.route.a, b: mo.route.b }, t); if (s === null) mact(`No chain of stops works for the ${acName(t)}`); else { mo.route.stops = s; mact(null, s.length ? `Via ${s.map(x => city(x).name).join(", ")}` : "Nonstop is in range"); } break; }
      case "pickplane": mo.plane = +id; ui.mmsg = null; renderModal(); break;
      case "svnew": { const r = mo.route, used = r.sched.map(x => x.t), t = E.PREF_TIMES.find(x => !used.includes(x)) ?? 600;
        const elig = E.idlePlanes(st, m).filter(p => E.rangeOk(p.type, r) && (!p.base || p.base === r.a));
        r.sched.push({ t, rt: null, days: [1, 1, 1, 1, 1, 1, 1], planes: elig[0] ? [elig[0].id] : [] }); ui.mmsg = null; renderModal(); break; }
      case "svdel": mo.route.sched.splice(+el.dataset.i, 1); renderModal(); break;
      case "svday": { const sv = mo.route.sched[+el.dataset.i]; sv.days[+k] = sv.days[+k] ? 0 : 1; renderModal(); break; }
      case "svrm": { const sv = mo.route.sched[+el.dataset.i]; sv.planes = sv.planes.filter(x => x !== +id); renderModal(); break; }
      case "sday": mo.days[+k] = mo.days[+k] ? 0 : 1; renderModal(); break;
      case "rmflight": mo.route.flights.splice(+el.dataset.i, 1); renderModal(); break;
      case "saveroute": { const r = mo.route, need = E.needOffices(m, r); const err = E.act.saveRoute(st, m, r, { openOffices: true }); if (err) mact(err); else { const msg = need.length ? `Route saved; opened ${need.map(x => city(x).name).join(", ")} office${need.length > 1 ? "s" : ""}.` : "Route saved."; closeModal(); act(null, msg); } break; }
      case "closeroute": E.act.closeRoute(st, m, mo.route.id); closeModal(); act(null, "Route closed."); break;
      case "office": mact(E.act.openOffice(st, m, id), "Office opened."); break;
      case "closeOffice": mact(E.act.closeOffice(st, m, id), "Office closed."); break;
      case "sethub": mact(E.act.setHub(st, m, id, k), "Done."); break;
      case "unhub": { const e2 = E.act.setHub(st, m, id, null); if (e2) mact(e2); else { closeModal(); act(null, "Done."); } break; }
      case "hubMenu": openModal({ kind: "hub", id, title: `${city(id).name} ${m.hubs[id] === "hub" ? "hub" : "focus city"}`, size: "medium" }); break;
      case "amen": mact(E.act.amenity(st, m, id, k, el.dataset.on === "1"), el.dataset.on === "1" ? "Built." : "Closed."); break;
      case "fsub": mo.sub = k; mo.pick = null; mo.cfg = null; mo.maker = null; mo.utype = null; ui.mmsg = null; renderModal(); break;
      case "ftype": mo.type = k; mo.ship = null; renderModal(); break;
      case "fpick": mo.pick = k; mo.cfg = null; ui.mmsg = null; renderModal(); break;
      case "fmaker": mo.maker = k || null; mo.pick = null; mo.cfg = null; ui.mmsg = null; renderModal(); break;
      case "utype": mo.utype = k; ui.mmsg = null; renderModal(); break;
      case "replace": { const nw = +$("#repl").value, sell = $("#replsell").checked, old = E.planeById(m, +id), nm = old.name; const e2 = E.act.replacePlane(st, m, +id, nw, sell); if (!e2) { mo.ship = sell ? nw : mo.ship; mo.type = E.planeById(m, nw).type; } mact(e2, `${E.planeById(m, nw).name} now flies ${nm}'s schedule${sell ? `; ${nm} is gone` : ""}.`); break; }
      case "buy": mact(E.act.buyUsed(st, m, +id), "Bought."); break;
      case "order": mact(E.act.order(st, m, mo.pick, { F: mo.cfg.F, J: mo.cfg.J, Y: mo.cfg.Y }, mo.cfg.qty, mo.cfg.plan, { ...mo.cab }), "Order placed. This layout is saved for your next order of this type."); break;
      case "lease": mact(E.act.lease(st, m, mo.pick, { F: mo.cfg.F, J: mo.cfg.J, Y: mo.cfg.Y }, mo.cfg.years, mo.cfg.qty, { ...mo.cab }), "Leased. This layout is saved for next time."); break;
      case "extend": { const p = E.planeById(m, +id); mact(E.act.extendLease(st, m, +id, +k), `${p.name}'s lease extended by ${k} year${+k > 1 ? "s" : ""}.`); if (st.leaseDue) st.leaseDue = st.leaseDue.filter(x => x !== +id); break; }
      case "returnlease": { E.act.sell(st, m, +id); if (st.leaseDue) st.leaseDue = st.leaseDue.filter(x => x !== +id); renderModal(); break; }
      case "cancel": mact(E.act.cancelOrder(st, m, +id), "Order cancelled."); break;
      case "rename": mact(E.act.rename(st, m, +id, $("#shipname").value.trim()), "Renamed."); break;
      case "sell": mo.ship = null; mact(E.act.sell(st, m, +id), "Done."); break;
      case "borrow": { const b = E.banks(st, m)[+el.dataset.i], inp = $("#bank" + el.dataset.i); act(E.act.borrow(st, m, b.name, +inp.value || 0), "Loan drawn."); break; }
      case "payoff": act(E.act.payoff(st, m, +id), "Loan repaid."); break;
      case "prog": m.prog.ffp = !m.prog.ffp; act(null, m.prog.ffp ? "Frequent flyer program started." : "Program closed."); break;
      case "buyal": { const t = E.al(st, +id); mact(E.act.buyAirline(st, m, t, k), k === "sub" ? `${t.name} is now yours.` : `${t.name} merged into ${m.name}.`); renderMapModes(); break; }
      case "mergesub": { const t = E.al(st, +id); E.merge(st, m, t); closeModal(); act(null, `${t.name} merged.`); renderMapModes(); break; }
      case "sellsub": { const t = E.al(st, +id); mact(E.act.sellSub(st, m, t), "Sold."); break; }
      case "save": if (save(k)) toast("Saved to slot " + k); render(); break;
      case "savename": { const n = $("#aname").value.trim(); if (n) m.name = n; act(null, "Updated."); break; }
      case "newgame": closeModal(); $("#app").hidden = true; $("#start").style.display = "block"; $("#startmsg").textContent = ""; renderLoadList(); break;
    }
  });
  const onInput = (e, final) => {
    const el = e.target.closest("[data-in]"); if (!el || !st) return;
    const n = el.dataset.in, m = me(), mo = ui.modal, k = el.dataset.k;
    switch (n) {
      case "rhub": if (final) { ui.rhub = el.value; render(); } break;
      case "mf": if (final) { ui.mf[k] = Math.max(0, +el.value || 0); render(); } break;
      case "ad": if (final) { m.adLevel = +el.value; render(); } else $("#adinfo").innerHTML = adText(+el.value); break;
      case "maint": if (final) { m.maint = +el.value; render(); } else $("#mtinfo").innerHTML = mtText(+el.value); break;
      case "pay": if (final) { m.staff.pay[k] = +el.value; render(); } else el.nextElementSibling.textContent = pct(+el.value); break;
      case "training": if (final) { m.staff.training = +el.value; render(); } break;
      case "catering": if (final) { m.prog.catering = +el.value; render(); } break;
      case "sponsor": if (final) { m.prog.sponsor = +el.value; render(); } break;
      case "amodel": if (final) { ui.showType = el.value; render(); } break;
      case "orig": if (final) { mo.route.a = el.value; if (mo.route.b === el.value) mo.route.b = null; mo.route.flights = []; mo.route.sched = []; resetFares(mo.route); renderModal(); } break;
      case "destq": if (!final) { mo.q = el.value; renderModal(); const i = $("#destq"); i.focus(); i.setSelectionRange(i.value.length, i.value.length); } break;
      case "stopq": if (!final) { mo.stopQ = el.value; renderModal(); const i = document.querySelector('[data-in="stopq"]'); i.focus(); i.setSelectionRange(i.value.length, i.value.length); } break;
      case "fare": if (final) { mo.route.fares[k] = E.toBase(Math.max(1, +el.value || 1), yfNow()); renderModal(); } break;
      case "ship": if (final) { mo.ship = +el.value || null; renderModal(); } break;
      case "cab": if (final) { mo.cab[k] = +el.value; renderModal(); } break;
      case "fbase": if (final) { mo.fbase = el.value === "*" ? null : el.value; mo.type = null; mo.ship = null; renderModal(); } break;
      case "cfg": if (final) { mo.cfg[k] = Math.max(0, parseInt(el.value) || 0); renderModal(); } break;
      case "q": if (final) { mo.cfg[k] = Math.max(1, parseInt(el.value) || 1); renderModal(); } break;
      case "plan": if (final) { mo.cfg.plan = el.value; renderModal(); } break;
      case "svt": if (final) { const v = parseT(el.value); if (v != null) { mo.route.sched[+el.dataset.i].t = v; renderModal(); } } break;
      case "svrt": if (final) { const v = parseT(el.value); if (v != null) { mo.route.sched[+el.dataset.i].rt = v; renderModal(); } } break;
      case "svrtm": if (final) { const sv = mo.route.sched[+el.dataset.i], r = mo.route; if (el.value === "asap") sv.rt = null; else { const p = E.planeById(m, sv.planes[0]) || m.fleet[0]; const b = p ? E.blockMin(p.type, r) : 120; sv.rt = Math.ceil(((sv.t + b + (E.tz(r.b) - E.tz(r.a)) * 60 + 60) % 1440 + 1440) % 1440 / 15) * 15 % 1440; } renderModal(); } break;
      case "svadd": if (final && el.value) { mo.route.sched[+el.dataset.i].planes.push(+el.value); renderModal(); } break;
      case "svc": if (final) { mo.route.svc[k] = +el.value; renderModal(); } break;
    }
  };
  document.addEventListener("input", e => onInput(e, false));
  document.addEventListener("change", e => onInput(e, true));
  document.addEventListener("keydown", e => { if (e.key === "Escape" && ui.modal) closeModal(); });

  // ---------- boot ----------
  async function boot() {
    try {
      const get = async (u) => { const r = await fetch(u); if (!r.ok) throw new Error(u + " " + r.status); return r.json(); };
      $("#loading").textContent = "Loading cities and aircraft…";
      const [cities, aircraft] = await Promise.all([get("data/cities.json"), get("data/aircraft.json")]);
      E.init({ cities, aircraft });
      $("#loading").textContent = "Loading the world map…";
      GEO.topo = await get("data/borders.json");
      GEO.feats = topojson.feature(GEO.topo, GEO.topo.objects.c).features.map(rewind);
      try { const art = await fetch("data/art.json"); if (art.ok) window.AircraftArt = await art.json(); } catch (e) {}
      $("#loading").hidden = true; $("#startgrid").hidden = false;
      renderStart();
    } catch (err) { $("#loading").textContent = "Couldn't load the game data: " + err.message; }
  }
  boot();
}
