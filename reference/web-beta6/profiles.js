/* Side-view aircraft drawings from real proportions, in the player's livery. Units are metres; nose points right. */
(function (root) {
  // [length, fuselage height, engines, wing, tail, nose, extras]
  // engines: P2/P4 radial pistons · T2/T4 turboprops · J2w/J4w under wing · J2r rear pair · J3r 727-style · J3s DC-10 · J3l TriStar · J4r Il-62 · J4h BAe 146 · Jroot in wing root
  // wing: l low, h high · tail: c conventional, t T-tail, 3 triple, x cruciform, 2 twin fins
  // nose: r round prop, t turboprop, g glazed, b Boeing, b7 737, a Airbus, d Douglas, j early jet, e regional jet, n 787/A350
  const S = {
    "Douglas DC-3/C-47": [19.7, 2.4, "P2", "l", "c", "r", "tw rect"],
    "Curtiss C-46 Commando": [23.3, 3.2, "P2", "l", "c", "r", "tw rect"],
    "Douglas DC-4/C-54": [28.6, 3.0, "P4", "l", "c", "r", "rect"],
    "Lockheed Constellation": [29.0, 3.4, "P4", "l", "3", "r", "curve round"],
    "Douglas DC-6": [30.7, 3.3, "P4", "l", "c", "r", "rect"],
    "Convair 240/340/440": [24.8, 2.9, "P2", "l", "c", "r", "rect"],
    "Martin 2-0-2/4-0-4": [22.7, 2.9, "P2", "l", "c", "r", "rect"],
    "Vickers Viking": [19.9, 2.5, "P2", "m", "c", "r", "tw rect"],
    "Ilyushin Il-12": [21.3, 2.8, "P2", "l", "c", "r", "rect"],
    "Lockheed Super Constellation": [35.4, 3.4, "P4", "l", "3", "r", "curve rect"],
    "de Havilland Heron": [14.8, 1.9, "P4i", "l", "c", "r", "rect"],
    "Douglas DC-7": [34.2, 3.3, "P4", "l", "c", "r", "rect"],
    "Ilyushin Il-14": [21.3, 2.8, "P2", "l", "c", "r", "rect"],
    "Vickers Viscount": [26.1, 3.0, "T4", "l", "c", "r", "oval"],
    "Fokker F27 Friendship": [23.6, 2.7, "T2", "h", "c", "r", "oval"],
    "Lockheed L-188 Electra": [31.8, 3.5, "T4", "l", "c", "r", "rect"],
    "Ilyushin Il-18": [35.9, 3.5, "T4", "l", "c", "r", "round"],
    "Antonov An-10": [34.0, 4.1, "T4", "h", "c", "g", "round"],
    "Hawker Siddeley HS 748": [20.4, 2.7, "T2", "l", "c", "r", "oval"],
    "Antonov An-24": [23.5, 2.9, "T2", "h", "c", "g", "round"],
    "Nord 262": [19.3, 2.4, "T2", "h", "c", "t", "round"],
    "NAMC YS-11": [26.3, 2.9, "T2", "l", "c", "r", "round"],
    "de Havilland Canada DHC-6 Twin Otter": [15.8, 1.7, "T2", "h", "c", "t", "fix strut rect"],
    "Let L-410 Turbolet": [14.4, 2.0, "T2", "h", "c", "t", "rect"],
    "Fairchild Swearingen Metro": [18.1, 1.7, "T2", "l", "x", "e", "rect"],
    "Embraer EMB 110 Bandeirante": [15.1, 1.8, "T2", "l", "c", "t", "rect"],
    "de Havilland Canada DHC-7 Dash 7": [24.6, 2.8, "T4", "h", "t", "t", "rect"],
    "Shorts 330/360": [21.6, 2.2, "T2", "h", "c", "t", "box fix strut rect"],
    "Dornier 228": [16.6, 1.8, "T2", "h", "c", "e", "fix rect"],
    "BAe Jetstream 31/32": [14.4, 1.9, "T2", "l", "x", "e", "oval"],
    "Beechcraft 1900": [17.6, 1.8, "T2", "l", "t", "e", "rect"],
    "Saab 340": [19.7, 2.3, "T2", "l", "c", "t", "rect"],
    "de Havilland Canada Dash 8-100/200/300": [25.7, 2.7, "T2", "h", "t", "t", "rect"],
    "Embraer EMB 120 Brasilia": [20.0, 2.3, "T2", "l", "t", "e", "rect"],
    "ATR 42": [22.7, 2.6, "T2", "h", "t", "t", "rect"],
    "Fokker 50": [25.2, 2.7, "T2", "h", "c", "r", "rect"],
    "ATR 72": [27.2, 2.6, "T2", "h", "t", "t", "rect"],
    "Dornier 328": [21.3, 2.4, "T2", "h", "t", "e", "rect"],
    "De Havilland Canada Dash 8 Q400": [32.8, 2.7, "T2", "h", "t", "e", "rect"],
    "de Havilland Comet": [34.0, 3.0, "Jroot", "l", "c", "j", "oval"],
    "Tupolev Tu-104": [38.9, 3.5, "Jroot", "l", "c", "g", "round"],
    "Boeing 707-120/720": [44.2, 3.8, "J4w", "l", "c", "b", "dorsal"],
    "Boeing 707-320": [46.6, 3.8, "J4w", "l", "c", "b", "dorsal"],
    "Douglas DC-8": [45.9, 3.7, "J4w", "l", "c", "d", ""],
    "Sud Aviation Caravelle": [32.0, 3.2, "J2r", "l", "x", "j", "tri"],
    "Tupolev Tu-124": [30.6, 2.9, "Jroot", "l", "c", "g", "round"],
    "Hawker Siddeley Trident": [35.0, 3.4, "J3r", "l", "t", "j", ""],
    "Boeing 727-100": [40.6, 3.76, "J3r", "l", "t", "b", ""],
    "BAC One-Eleven": [28.5, 3.2, "J2r", "l", "t", "j", ""],
    "McDonnell Douglas DC-9": [36.4, 3.3, "J2r", "l", "t", "d", ""],
    "Boeing 727-200": [46.7, 3.76, "J3r", "l", "t", "b", ""],
    "Douglas DC-8 Super 60": [57.1, 3.7, "J4w", "l", "c", "d", ""],
    "Tupolev Tu-134": [37.1, 2.9, "J2r", "l", "t", "g", "round"],
    "Ilyushin Il-62": [53.1, 3.75, "J4r", "l", "t", "d", ""],
    "Boeing 737-100/200": [30.5, 3.76, "J2w", "l", "c", "b7", "lowpod dorsal"],
    "Yakovlev Yak-40": [20.4, 2.4, "J3r", "l", "t", "j", ""],
    "Fokker F28 Fellowship": [29.6, 3.3, "J2r", "l", "t", "j", ""],
    "Boeing 747-100/200": [70.6, 6.5, "J4w", "l", "c", "b", "hump bogie2 body"],
    "McDonnell Douglas DC-10": [55.5, 6.0, "J3s", "l", "c", "a", "bogie2"],
    "Lockheed L-1011 TriStar": [54.2, 6.0, "J3l", "l", "c", "a", "bogie2"],
    "Tupolev Tu-154": [47.9, 3.8, "J3r", "l", "t", "d", "bogie3"],
    "Airbus A300": [54.1, 5.64, "J2w", "l", "c", "a", "bogie2"],
    "Ilyushin Il-86": [59.9, 6.08, "J4w", "l", "c", "a", "bogie2"],
    "Yakovlev Yak-42": [36.4, 3.8, "J3r", "l", "t", "j", ""],
    "McDonnell Douglas MD-80": [45.1, 3.3, "J2r", "l", "t", "d", ""],
    "Boeing 767-200": [48.5, 5.0, "J2w", "l", "c", "b", "bogie2"],
    "Boeing 757-200": [47.3, 3.8, "J2w", "l", "c", "b", "bogie2 tall"],
    "Airbus A310": [46.7, 5.64, "J2w", "l", "c", "a", "fence bogie2"],
    "BAe 146/Avro RJ": [28.6, 3.5, "J4h", "h", "t", "e", ""],
    "Boeing 737-300/500": [33.4, 3.76, "J2w", "l", "c", "b7", "dorsal"],
    "Boeing 767-300": [54.9, 5.0, "J2w", "l", "c", "b", "bogie2"],
    "Boeing 737-400": [36.4, 3.76, "J2w", "l", "c", "b7", "dorsal"],
    "Fokker 100": [35.5, 3.3, "J2r", "l", "t", "j", ""],
    "Airbus A320ceo": [37.6, 3.95, "J2w", "l", "c", "a", "fence"],
    "Boeing 747-400": [70.7, 6.5, "J4w", "l", "c", "b", "hump4 winglet bogie2 body"],
    "McDonnell Douglas MD-11": [61.6, 6.0, "J3s", "l", "c", "a", "winglet bogie2"],
    "Bombardier CRJ100/200": [26.8, 2.7, "J2r", "l", "t", "e", "winglet"],
    "Airbus A340-300": [63.7, 5.64, "J4w", "l", "c", "a", "winglet bogie2 body"],
    "Airbus A330-300": [63.7, 5.64, "J2w", "l", "c", "a", "winglet bogie2"],
    "Airbus A321ceo": [44.5, 3.95, "J2w", "l", "c", "a", "fence"],
    "Boeing 777-200": [63.7, 6.2, "J2w", "l", "c", "b", "big bogie3"],
    "McDonnell Douglas MD-90": [46.5, 3.3, "J2r", "l", "t", "d", ""],
    "Airbus A319ceo": [33.8, 3.95, "J2w", "l", "c", "a", "fence"],
    "Embraer ERJ 135/140/145": [29.9, 2.3, "J2r", "l", "t", "e", ""],
    "Airbus A330-200": [58.8, 5.64, "J2w", "l", "c", "a", "winglet bogie2"],
    "Boeing 737-700": [33.6, 3.76, "J2w", "l", "c", "b7", "dorsal winglet"],
    "Boeing 737-800": [39.5, 3.76, "J2w", "l", "c", "b7", "dorsal winglet"],
    "Boeing 717": [37.8, 3.3, "J2r", "l", "t", "d", ""],
    "Bombardier CRJ700/900/1000": [36.2, 2.7, "J2r", "l", "t", "e", "winglet"],
    "Boeing 737-900": [42.1, 3.76, "J2w", "l", "c", "b7", "dorsal winglet"],
    "Airbus A340-500/600": [75.4, 5.64, "J4w", "l", "c", "a", "winglet bogie2 body"],
    "Embraer E170/E175": [31.7, 3.0, "J2w", "l", "c", "a", "winglet"],
    "Boeing 777-300ER": [73.9, 6.2, "J2w", "l", "c", "b", "big raked bogie3"],
    "Embraer E190/E195": [38.7, 3.0, "J2w", "l", "c", "a", "winglet"],
    "Airbus A380": [72.7, 8.4, "J4w", "l", "c", "a", "dd winglet bogie3 body"],
    "Sukhoi Superjet 100": [29.9, 3.5, "J2w", "l", "c", "a", "winglet"],
    "Boeing 787-8": [56.7, 5.9, "J2w", "l", "c", "n", "big raked bogie2 chevron"],
    "Boeing 787-9": [62.8, 5.9, "J2w", "l", "c", "n", "big raked bogie2 chevron"],
    "Airbus A350-900": [66.8, 6.1, "J2w", "l", "c", "n", "big curl bogie2 mask"],
    "Airbus A320neo": [37.6, 3.95, "J2w", "l", "c", "a", "neo sharklet"],
    "Airbus A220": [35.0, 3.7, "J2w", "l", "c", "a", "neo"],
    "Comac ARJ21": [33.5, 3.1, "J2r", "l", "t", "d", "winglet"],
    "Airbus A321neo": [44.5, 3.95, "J2w", "l", "c", "a", "neo sharklet"],
    "Boeing 737 MAX 8": [39.5, 3.76, "J2w", "l", "c", "b7", "dorsal neo split chevron"],
    "Boeing 737 MAX 9": [42.2, 3.76, "J2w", "l", "c", "b7", "dorsal neo split chevron"],
    "Airbus A350-1000": [73.8, 6.1, "J2w", "l", "c", "n", "big curl bogie3 mask"],
    "Boeing 787-10": [68.3, 5.9, "J2w", "l", "c", "n", "big raked bogie2 chevron"],
    "Airbus A330-900neo": [63.7, 5.64, "J2w", "l", "c", "a", "big curl bogie2"],
    "Embraer E195-E2": [41.5, 3.0, "J2w", "l", "c", "a", "neo winglet"],
  };
  let uid = 0;
  const f = x => +(+x).toFixed(2);
  const P = pts => pts.map((p, i) => (i ? "L" : "M") + f(p[0]) + "," + f(p[1])).join("") + "Z";
  const shade = (hex, k) => { const m = /^#?([0-9a-f]{6})$/i.exec(hex || ""); if (!m) return hex; const n = parseInt(m[1], 16); const c = [n >> 16, (n >> 8) & 255, n & 255].map(v => Math.max(0, Math.min(255, Math.round(k < 0 ? v * (1 + k) : v + (255 - v) * k)))); return "#" + c.map(v => v.toString(16).padStart(2, "0")).join(""); };
  const esc = s => String(s).replace(/[&<>"]/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
  const bez = (p0, p1, p2, p3, t) => { const u = 1 - t; return [u * u * u * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t * t * t * p3[0], u * u * u * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t * t * t * p3[1]]; };
  const rad = d => d * Math.PI / 180;

  function build(type, lv, opts = {}) {
    const sp = S[type] || [35, 3.7, "J2w", "l", "c", "a", ""];
    const [L, D, eng, wingPos, tail, nose, exs = ""] = sp;
    const X = new Set(exs.split(" ").filter(Boolean)), has = k => X.has(k);
    const ac = opts.ac || {}, id = "p" + (++uid), ink = "#14242d";
    const jet = eng[0] === "J", piston = eng[0] === "P", turbo = eng[0] === "T";
    const R = D / 2, dd = has("dd"), wide = D > 5;
    const fc = lv.fuselage || "#f4f4f0", tc = lv.tail || "#1f6f8b", scc = lv.stripe || "#1f6f8b", ec = lv.engine || "#c9ced3";
    const stroke = `stroke="${ink}" stroke-opacity=".32" stroke-width="${f(Math.max(0.035, D * 0.012))}"`;
    const thin = `stroke="${ink}" stroke-opacity=".22" stroke-width="${f(Math.max(0.025, D * 0.008))}"`;

    // ---- fuselage outline ----
    const noseLen = { r: 1.25, t: 1.55, g: 1.6, b: 1.75, b7: 1.6, a: 1.5, d: 2.05, j: 1.7, e: 2.0, n: 1.85 }[nose] * D * (dd ? 0.85 : 1);
    const noseY = { r: 0.02, t: 0.12, g: 0.25, b: 0.12, b7: 0.24, a: 0.1, d: 0.14, j: 0.1, e: 0.18, n: 0.12 }[nose] * R;
    const tcLen = (jet ? 2.7 : 2.4) * D * (dd ? 0.75 : 1) * (has("curve") ? 1.1 : 1);
    const lift = has("curve") ? 0.32 * D : 0;        // Constellation's raised tail
    const sag = has("curve") ? -0.25 * D : 0;        // and humped middle
    const tailTop = -R * (jet ? 0.82 : 0.75) - lift, tailBot = -R * 0.28 - lift, endH = jet ? 0.16 * D : 0.12 * D;
    const humpLen = has("hump4") ? 0.36 * L : has("hump") ? 0.29 * L : 0, humpH = 0.42 * D;
    const nx = L - noseLen;
    const topStart = humpLen ? -R - humpH : -R;
    let noseTop, noseBot;
    if (nose === "r") { noseTop = [[nx, topStart], [L - noseLen * 0.25, topStart], [L, -R * 0.45], [L, noseY]]; noseBot = [[L, noseY], [L, R * 0.55], [L - noseLen * 0.3, R], [nx, R]]; }
    else if (nose === "a" || nose === "n") { noseTop = [[nx, topStart], [L - noseLen * 0.42, topStart], [L - D * 0.03, -R * 0.5], [L, noseY]]; noseBot = [[L, noseY], [L - D * 0.01, R * 0.62], [L - noseLen * 0.35, R], [nx, R]]; }
    else if (nose === "b7") { noseTop = [[nx, topStart], [L - noseLen * 0.5, topStart], [L - D * 0.12, -R * 0.35], [L, noseY]]; noseBot = [[L, noseY], [L - D * 0.05, R * 0.6], [L - noseLen * 0.45, R * 0.98], [nx, R]]; }
    else { noseTop = [[nx, topStart], [L - noseLen * 0.5, topStart], [L - D * 0.06, -R * 0.42], [L, noseY]]; noseBot = [[L, noseY], [L - D * 0.04, R * 0.6], [L - noseLen * 0.38, R], [nx, R]]; }
    if (humpLen) noseTop = [[L - 0.11 * L, -R - humpH], [L - 0.04 * L, -R - humpH], [L - 0.004 * L, -R * 0.5], [L, noseY]];
    const C = (a) => `C${f(a[1][0])},${f(a[1][1])} ${f(a[2][0])},${f(a[2][1])} ${f(a[3][0])},${f(a[3][1])}`;
    let top = `M0,${f(tailTop + endH)}L0,${f(tailTop)}`;
    if (humpLen) top += `Q${f(L * 0.4)},${f(-R + sag)} ${f(L - humpLen)},${f(-R)}C${f(L - humpLen + 0.06 * L)},${f(-R)} ${f(L - humpLen + 0.07 * L)},${f(-R - humpH)} ${f(L - humpLen + 0.13 * L)},${f(-R - humpH)}L${f(noseTop[0][0])},${f(noseTop[0][1])}`;
    else top += `C${f(tcLen * 0.6)},${f(-R + sag * 0.3)} ${f(L * 0.4)},${f(-R + sag)} ${f(nx)},${f(-R)}`;
    const fus = `${top}${C(noseTop)}${C(noseBot)}L${f(tcLen)},${f(R)}C${f(tcLen * 0.55)},${f(R)} ${f(tcLen * 0.18)},${f(tailBot + 0.25 * D)} 0,${f(tailTop + endH)}Z`;
    const boxFus = has("box") ? `M0,${f(-R * 0.75)}L${f(nx)},${f(-R)}C${f(L - noseLen * 0.3)},${f(-R)} ${f(L)},${f(-R * 0.3)} ${f(L)},${f(noseY)}C${f(L)},${f(R * 0.7)} ${f(L - noseLen * 0.3)},${f(R)} ${f(nx)},${f(R)}L${f(tcLen * 0.8)},${f(R)}L0,${f(-R * 0.1)}Z` : null;
    const FUS = boxFus || fus;

    // ---- wing ----
    const rear = ["J2r", "J3r", "J4r"].includes(eng);
    const spanF = jet ? (dd ? 1.1 : wide ? 0.92 : rear ? 0.85 : 0.95) : turbo ? (wingPos === "h" ? 1.05 : 1.0) : 1.35;
    const half = Math.max(2, L * spanF / 2 - R);
    const sweep = rad(jet ? (rear ? 26 : wide ? 32 : 26) : turbo ? 3 : 4);
    const dih = rad(wingPos === "h" ? (eng === "J4h" ? -3 : 1) : jet ? 4.5 : 5);
    const cr = (jet ? (wide ? 0.2 : rear ? 0.15 : 0.17) : 0.16) * L * (dd ? 1.1 : 1), ct = cr * (jet ? 0.3 : 0.5);
    const wLE = L * (rear ? 0.55 : jet ? 0.62 : wingPos === "h" ? 0.6 : 0.64), wTE = wLE - cr;
    const wy = wingPos === "h" ? -R * 0.82 : wingPos === "m" ? R * 0.1 : R * 0.68;
    const tipX = wLE - half * Math.tan(sweep), tipY = wy - half * Math.tan(dih), th = cr * 0.06;
    const wingAt = s => ({ x: wLE - s * half * Math.tan(sweep), y: wy - s * half * Math.tan(dih) });
    const wingPath = `M${f(wLE)},${f(wy)}C${f(wLE - 0.08 * cr)},${f(wy - th * 1.6)} ${f(wLE - 0.5 * cr)},${f(wy - th)} ${f(wTE)},${f(wy + th * 0.2)}L${f(tipX - ct)},${f(tipY + th * 0.15)}L${f(tipX)},${f(tipY - th * 0.25)}C${f(tipX + 0.02)},${f(tipY)} ${f(wLE - 0.02 * cr)},${f(wy + th * 0.9)} ${f(wLE)},${f(wy)}Z`;
    let tipDev = "";
    const tdh = Math.min(0.42 * D, 2.6);
    if (has("winglet") || has("sharklet")) tipDev = `<path d="M${f(tipX - ct * 0.85)},${f(tipY)}C${f(tipX - ct * 0.9)},${f(tipY - tdh * 0.5)} ${f(tipX - ct * 0.95)},${f(tipY - tdh * 0.9)} ${f(tipX - ct * 1.05)},${f(tipY - tdh)}L${f(tipX - ct * 0.55)},${f(tipY - tdh)}C${f(tipX - ct * 0.4)},${f(tipY - tdh * 0.5)} ${f(tipX - ct * (has("sharklet") ? 0.1 : 0.2))},${f(tipY - tdh * 0.15)} ${f(tipX)},${f(tipY)}Z" fill="${tc}" ${thin}/>`;
    if (has("split")) tipDev += `<path d="M${f(tipX - ct * 0.7)},${f(tipY)}L${f(tipX - ct * 0.85)},${f(tipY + tdh * 0.35)}L${f(tipX - ct * 0.6)},${f(tipY + tdh * 0.33)}L${f(tipX - ct * 0.2)},${f(tipY)}Z" fill="${tc}" ${thin}/>`;
    if (has("fence")) tipDev = `<path d="M${f(tipX - ct * 0.9)},${f(tipY - tdh * 0.18)}L${f(tipX - ct * 0.75)},${f(tipY + tdh * 0.18)}L${f(tipX - ct * 0.1)},${f(tipY + tdh * 0.15)}L${f(tipX + ct * 0.05)},${f(tipY - tdh * 0.18)}Z" fill="${tc}" ${thin}/>`;
    if (has("curl")) tipDev = `<path d="M${f(tipX - ct)},${f(tipY)}C${f(tipX - ct * 1.1)},${f(tipY - tdh * 0.6)} ${f(tipX - ct * 1.25)},${f(tipY - tdh)} ${f(tipX - ct * 1.4)},${f(tipY - tdh * 1.05)}L${f(tipX - ct * 0.9)},${f(tipY - tdh * 1.05)}C${f(tipX - ct * 0.5)},${f(tipY - tdh * 0.4)} ${f(tipX - ct * 0.2)},${f(tipY - tdh * 0.1)} ${f(tipX)},${f(tipY)}Z" fill="${tc}" ${thin}/>`;
    if (has("raked")) tipDev = `<path d="M${f(tipX - ct)},${f(tipY + th * 0.2)}L${f(tipX - ct - 0.04 * L)},${f(tipY - 0.03 * D)}L${f(tipX - ct * 0.9)},${f(tipY - 0.06 * D)}L${f(tipX)},${f(tipY - th * 0.2)}Z" fill="${shade(fc, -0.18)}" ${thin}/>`;
    // flap-track fairings under jet wings
    let fairings = "";
    if (jet && wingPos !== "h") for (const s of [0.25, 0.48, 0.7]) { const w = wingAt(s), x = w.x - cr * (1 - s * 0.7) * 0.75; fairings += `<path d="M${f(x)},${f(w.y + th * 0.4)}Q${f(x - cr * 0.12)},${f(w.y + th * 3.2)} ${f(x - cr * 0.3)},${f(w.y + th * 0.6)}Z" fill="${shade(fc, -0.25)}"/>`; }
    // wing-body fairing (belly) for low-wing jets
    const belly = jet && wingPos === "l" ? `<path d="M${f(wLE + 0.25 * cr)},${f(R * 0.82)}C${f(wLE)},${f(R * 1.08)} ${f(wTE - 0.1 * cr)},${f(R * 1.1)} ${f(wTE - 0.55 * cr)},${f(R * 0.86)}Z" fill="${shade(fc, -0.1)}" ${thin}/>` : "";
    const strut = has("strut") ? (() => { const s = 0.45, w = wingAt(s); return `<path d="M${f(wLE - cr * 0.55)},${f(R * 0.75)}L${f(w.x - cr * 0.45)},${f(w.y + th)}L${f(w.x - cr * 0.35)},${f(w.y + th)}L${f(wLE - cr * 0.45)},${f(R * 0.75)}Z" fill="${shade(fc, -0.3)}"/>`; })() : "";

    // ---- tail fin ----
    const finH = (dd ? 1.0 : tail === "t" ? (jet ? 1.25 : 1.3) : jet ? (wide ? 1.4 : has("dorsal") ? 1.95 : has("tall") ? 1.95 : 1.65) : turbo ? 1.35 : 1.15) * D;
    const cf = (tail === "t" ? 0.17 : jet ? (has("dorsal") ? 0.19 : 0.17) : 0.16) * L * (wide ? 0.82 : 1) * (dd ? 0.85 : 1);
    const finSw = rad(jet ? (tail === "t" ? 46 : 40) : turbo ? (tail === "t" ? 32 : 20) : 12);
    const baseY = tailTop + 0.06 * D - (eng === "J3s" ? 0.7 * D : 0);
    const fTE = (jet ? 0.0 : 0.01) * L - (eng === "J3s" ? 0 : 0), fLE = fTE + cf;
    const topY = tailTop - finH, topLE = fLE - finH * Math.tan(finSw), topC = cf * (tail === "t" ? 0.6 : jet ? 0.34 : 0.5), topTE = topLE - topC;
    let fin = "";
    if (tail !== "3" && tail !== "2") {
      const r0 = piston ? topC * 0.45 : topC * 0.12;
      fin = `M${f(fTE + 0.02 * L)},${f(baseY + 0.25 * D)}L${f(fLE)},${f(baseY)}` + (has("dorsal") ? `` : ``) +
        `L${f(topLE)},${f(topY + r0)}Q${f(topLE - 0.1)},${f(topY)} ${f(topLE - r0)},${f(topY)}L${f(topTE + r0 * 0.5)},${f(topY)}Q${f(topTE)},${f(topY)} ${f(topTE)},${f(topY + r0 * 0.6)}L${f(fTE - (jet ? 0.02 * L : 0.0))},${f(baseY + 0.15 * D)}Z`;
      if (has("dorsal")) { const dy = baseY - 0.4 * D, dx = fLE - 0.4 * D * Math.tan(finSw); fin = `M${f(fTE + 0.02 * L)},${f(baseY + 0.25 * D)}L${f(fLE + 0.3 * cf)},${f(baseY + 0.04 * D)}Q${f(fLE)},${f(baseY)} ${f(dx)},${f(dy)}` + fin.slice(fin.indexOf("L" + f(topLE))); }
    }
    const rudder = fin ? `<path d="M${f(fTE + cf * 0.28)},${f(baseY + 0.05 * D)}L${f(topTE + topC * 0.3)},${f(topY + 0.05 * D)}" stroke="${ink}" stroke-opacity=".25" stroke-width="${f(D * 0.012)}" fill="none"/>` : "";
    // horizontal stabiliser
    const hcr = cf * (jet ? 0.75 : 0.85), hsw = rad(jet ? 32 : 6), hspan = L * (jet ? 0.17 : 0.2), hdih = rad(jet && tail !== "t" ? 7 : 2);
    const stabAt = (x0, y0) => { const tx = x0 - hspan * Math.tan(hsw), ty = y0 - hspan * Math.tan(hdih), t2 = hcr * 0.38;
      return `M${f(x0)},${f(y0)}C${f(x0 - 0.1 * hcr)},${f(y0 - 0.08 * hcr)} ${f(x0 - 0.6 * hcr)},${f(y0 - 0.06 * hcr)} ${f(x0 - hcr)},${f(y0 + 0.02 * hcr)}L${f(tx - t2)},${f(ty)}L${f(tx)},${f(ty - 0.03 * hcr)}Z`; };
    let stab = "", stabFront = false, bullet = "";
    if (tail === "t") { stab = stabAt(topLE + 0.05 * topC, topY + 0.05 * D); stabFront = true; if (jet) bullet = `<path d="M${f(topLE + 0.18 * topC)},${f(topY + 0.04 * D)}C${f(topLE + 0.12 * topC)},${f(topY - 0.12 * D)} ${f(topTE)},${f(topY - 0.1 * D)} ${f(topTE - 0.25 * topC)},${f(topY + 0.03 * D)}Z" fill="${shade(tc, -0.15)}" ${thin}/>`; }
    else if (tail === "x") { stab = stabAt(fLE - (finH * 0.45) * Math.tan(finSw), tailTop - finH * 0.45); stabFront = true; }
    else stab = stabAt(fTE + hcr + 0.02 * L, tailTop + 0.35 * D + lift * 0);
    // triple / twin fins
    let multi = "";
    if (tail === "3" || tail === "2") {
      const fh = (tail === "3" ? 1.25 : 1.2) * D, x0 = 0.0, y0 = tailTop + 0.15 * D, w = tail === "3" ? 0.11 * L : 0.09 * L;
      const oval = (dx, h, op) => `<path d="M${f(x0 + dx)},${f(y0)}C${f(x0 + dx - 0.02 * L)},${f(y0 - h * 0.6)} ${f(x0 + dx + 0.01 * L)},${f(y0 - h)} ${f(x0 + dx + w * 0.45)},${f(y0 - h)}C${f(x0 + dx + w * 0.9)},${f(y0 - h)} ${f(x0 + dx + w)},${f(y0 - h * 0.35)} ${f(x0 + dx + w * 1.05)},${f(y0 + 0.15 * D)}Z" fill="${shade(tc, op)}" ${stroke}/>`;
      multi = tail === "3" ? oval(0.005 * L, fh * 0.7, -0.2) + oval(0, fh, 0) : oval(0.01 * L, fh, -0.15);
    }

    // ---- engines ----
    const nEng = /4/.test(eng) ? 4 : /3/.test(eng) ? 3 : 2, seatsM = ac.seatsMax || 150;
    const byp = (ac.cat === "WB" ? { J1: 0.17, J2: 0.235, J3: 0.235, J4: 0.225 } : { J1: 0.15, J2: 0.17, J3: 0.205, J4: 0.21 })[ac.gen] || 0.2;
    let ed = Math.sqrt(seatsM / nEng) * byp * (has("big") ? 1.14 : 1) * (has("neo") ? 1.15 : 1);
    if (dd) ed = 3.0;
    const lowB = ac.gen === "J1" || (ac.gen === "J2" && ac.cat !== "WB");
    const el = ed * (lowB ? 3.3 : 2.05) * (has("lowpod") ? 1.05 : 1);
    const parts = [], back = [];
    function nacelleJet(x, y, len, d, out = parts) {
      const r = d / 2, lip = `stroke="${ink}" stroke-opacity=".3" stroke-width="${f(d * 0.02)}"`;
      let s;
      if (lowB) {
        s = `<path d="M${f(x + len)},${f(y - r * 0.92)}Q${f(x + len * 0.96)},${f(y - r)} ${f(x + len * 0.9)},${f(y - r)}L${f(x + len * 0.22)},${f(y - r * 0.9)}L${f(x + len * 0.02)},${f(y - r * 0.62)}L${f(x)},${f(y - r * 0.55)}L${f(x)},${f(y + r * 0.55)}L${f(x + len * 0.02)},${f(y + r * 0.62)}L${f(x + len * 0.22)},${f(y + r * 0.9)}L${f(x + len * 0.9)},${f(y + r)}Q${f(x + len * 0.96)},${f(y + r)} ${f(x + len)},${f(y + r * 0.92)}Z" fill="${ec}" ${lip}/>` +
          `<ellipse cx="${f(x + len - 0.012 * len)}" cy="${f(y)}" rx="${f(len * 0.035)}" ry="${f(r * 0.86)}" fill="#2a3238"/><line x1="${f(x + len * 0.45)}" y1="${f(y - r * 0.96)}" x2="${f(x + len * 0.45)}" y2="${f(y + r * 0.96)}" stroke="${ink}" stroke-opacity=".18" stroke-width="${f(d * 0.02)}"/>`;
      } else {
        const fan = len * 0.62;
        s = `<path d="M${f(x + len * 0.38)},${f(y - r * 0.55)}L${f(x + len * 0.08)},${f(y - r * 0.36)}L${f(x - len * 0.06)},${f(y - r * 0.08)}L${f(x - len * 0.06)},${f(y + r * 0.08)}L${f(x + len * 0.08)},${f(y + r * 0.36)}L${f(x + len * 0.38)},${f(y + r * 0.55)}Z" fill="${shade(ec, -0.35)}" ${lip}/>` +
          `<path d="M${f(x + len)},${f(y - r * 0.9)}C${f(x + len * 0.98)},${f(y - r * 1.02)} ${f(x + len * 0.9)},${f(y - r)} ${f(x + len * 0.85)},${f(y - r)}C${f(x + len * 0.6)},${f(y - r * 0.99)} ${f(x + len - fan)},${f(y - r * 0.9)} ${f(x + len - fan * 1.02)},${f(y - r * 0.72)}L${f(x + len - fan * 1.02)},${f(y + r * 0.72)}C${f(x + len - fan)},${f(y + r * 0.9)} ${f(x + len * 0.6)},${f(y + r * 0.99)} ${f(x + len * 0.85)},${f(y + r)}C${f(x + len * 0.9)},${f(y + r)} ${f(x + len * 0.98)},${f(y + r * 1.02)} ${f(x + len)},${f(y + r * 0.9)}Z" fill="${ec}" ${lip}/>` +
          (has("chevron") ? `<path d="M${f(x + len - fan * 1.02)},${f(y - r * 0.72)}l${f(-len * 0.03)},${f(r * 0.18)}l${f(len * 0.03)},${f(r * 0.18)}l${f(-len * 0.03)},${f(r * 0.18)}l${f(len * 0.03)},${f(r * 0.18)}l${f(-len * 0.03)},${f(r * 0.18)}l${f(len * 0.03)},${f(r * 0.18)}l${f(-len * 0.03)},${f(r * 0.18)}l${f(len * 0.03)},${f(r * 0.1)}Z" fill="${shade(ec, -0.2)}"/>` : "") +
          `<ellipse cx="${f(x + len - 0.01 * len)}" cy="${f(y)}" rx="${f(len * 0.05)}" ry="${f(r * 0.9)}" fill="#20282e"/><ellipse cx="${f(x + len + 0.004 * len)}" cy="${f(y)}" rx="${f(len * 0.025)}" ry="${f(r * 0.92)}" fill="none" stroke="#fff" stroke-opacity=".55" stroke-width="${f(d * 0.03)}"/>` +
          `<path d="M${f(x + len * 0.92)},${f(y - r * 0.6)}Q${f(x + len * 0.7)},${f(y - r * 0.85)} ${f(x + len * 0.45)},${f(y - r * 0.7)}" stroke="#fff" stroke-opacity=".35" stroke-width="${f(d * 0.06)}" fill="none"/>`;
      }
      out.push(s);
    }
    function pylon(x, y, len, d, wyy) {
      return `<path d="M${f(x + len * 0.55)},${f(y - d * 0.45)}L${f(x + len * 0.15)},${f(y - d * 0.42)}L${f(x - len * 0.05)},${f(wyy + 0.02 * D)}L${f(x + len * 0.62)},${f(wyy + 0.03 * D)}Z" fill="${shade(ec, -0.12)}" ${thin}/>`;
    }
    if (eng === "J2w" || eng === "J4w" || eng === "J4h") {
      const spans = eng === "J2w" ? [has("lowpod") ? 0.22 : 0.34] : [0.36, 0.66];
      spans.slice().reverse().forEach((s, k) => {
        const w = wingAt(s), lowp = has("lowpod");
        const y = wingPos === "h" ? w.y + R * 0.15 + ed * 0.55 : w.y + (lowp ? th * 2 : ed * 0.62);
        const x = w.x - el * (lowp ? 0.68 : 0.5);
        const target = spans.length > 1 && k === 0 ? back : parts;
        if (!lowp) target.push(pylon(x, y, el, ed, w.y));
        nacelleJet(x, y, el, ed, target);
      });
    }
    let tailEng = "";
    if (rear) {
      const x = 0.1 * L + (eng === "J3r" ? 0.035 * L : 0), y = tailTop + 0.55 * D + (eng === "J4r" ? 0.05 * D : 0), py = `<path d="M${f(x + el * 0.35)},${f(y - ed * 0.4)}L${f(x + el * 0.62)},${f(y - ed * 0.4)}L${f(x + el * 0.5)},${f(y - ed * 0.9)}L${f(x + el * 0.25)},${f(y - ed * 0.9)}Z" fill="${shade(fc, -0.15)}"/>`;
      if (eng === "J4r") { nacelleJet(x - 0.035 * L, y - 0.62 * ed, el, ed * 0.92, back); parts.push(py); nacelleJet(x, y + 0.15 * ed, el, ed * 0.92); }
      else { parts.push(py); nacelleJet(x, y, el, ed); }
    }
    if (eng === "J3r") { const x = fLE - 0.01 * L, y = tailTop; tailEng = `<path d="M${f(x - 0.03 * L)},${f(y + 0.12 * D)}Q${f(x)},${f(y - 0.3 * D)} ${f(x + 0.07 * L)},${f(y - 0.22 * D)}L${f(x + 0.075 * L)},${f(y + 0.12 * D)}Z" fill="${shade(fc, -0.04)}" ${thin}/><ellipse cx="${f(x + 0.073 * L)}" cy="${f(y - 0.05 * D)}" rx="${f(0.006 * L)}" ry="${f(0.17 * D)}" fill="#20282e"/><ellipse cx="0" cy="${f(tailTop + endH * 0.6)}" rx="${f(0.004 * L)}" ry="${f(0.22 * D)}" fill="#3a3f44"/>`; }
    if (eng === "J3l") { const x = fLE + 0.01 * L, y = tailTop; tailEng = `<path d="M${f(x - 0.16 * L)},${f(y + 0.18 * D)}L${f(x - 0.12 * L)},${f(y - 0.15 * D)}C${f(x - 0.05 * L)},${f(y - 0.32 * D)} ${f(x)},${f(y - 0.34 * D)} ${f(x + 0.04 * L)},${f(y - 0.33 * D)}L${f(x + 0.045 * L)},${f(y + 0.1 * D)}Z" fill="${shade(fc, -0.04)}" ${thin}/><ellipse cx="${f(x + 0.043 * L)}" cy="${f(y - 0.12 * D)}" rx="${f(0.005 * L)}" ry="${f(0.2 * D)}" fill="#20282e"/>`; }
    if (eng === "J3s") { const len = 0.13 * L, y = baseY + 0.36 * D, r = 0.26 * D; tailEng = `<path d="M${f(-0.035 * L)},${f(y - r * 0.7)}L${f(len * 0.85)},${f(y - r)}Q${f(len)},${f(y - r)} ${f(len)},${f(y)}Q${f(len)},${f(y + r)} ${f(len * 0.85)},${f(y + r)}L${f(-0.035 * L)},${f(y + r * 0.7)}Z" fill="${ec}" ${stroke}/><ellipse cx="${f(len - 0.004 * L)}" cy="${f(y)}" rx="${f(0.007 * L)}" ry="${f(r * 0.85)}" fill="#20282e"/><path d="M${f(len * 0.4)},${f(y + r * 0.95)}L${f(len * 0.95)},${f(y + r * 0.95)}L${f(len * 0.8)},${f(tailTop + 0.15 * D)}L${f(len * 0.3)},${f(tailTop + 0.15 * D)}Z" fill="${tc}"/>`; }
    if (eng === "Jroot") { const y = wy - 0.12 * D; parts.push(`<ellipse cx="${f(wLE + 0.03 * L)}" cy="${f(y)}" rx="${f(0.012 * L)}" ry="${f(0.13 * D)}" fill="#20282e"/><path d="M${f(wTE - 0.15 * cr)},${f(y - 0.1 * D)}L${f(wTE - 0.45 * cr)},${f(y - 0.04 * D)}L${f(wTE - 0.45 * cr)},${f(y + 0.1 * D)}L${f(wTE - 0.15 * cr)},${f(y + 0.14 * D)}Z" fill="#3a3f44" opacity=".8"/>`); }
    // propellers
    const props = [];
    if (piston || turbo) {
      const four = /4/.test(eng), nlen = (turbo ? 0.27 : 0.2) * L * (four ? 0.8 : 1) * (L < 18 ? 1.15 : 1), nd = Math.min((turbo ? 0.34 : 0.46) * D, turbo ? 1.25 : 1.6) * (L < 18 ? 0.85 : 1);
      const pr = Math.min(turbo ? 2.1 : 1.95, Math.max(1.15, (four ? 0.55 : 0.68) * D));
      const add = (s, scale, target) => {
        const w = wingAt(s), len = nlen * scale, d = nd * scale, r = d / 2, hi = wingPos === "h";
        const cy = hi ? w.y + r * 0.75 : w.y - r * 0.15, x = w.x - len * (hi ? 0.42 : 0.48);
        let body;
        if (piston) body = `<path d="M${f(x + len * 0.9)},${f(cy - r)}C${f(x + len)},${f(cy - r)} ${f(x + len)},${f(cy + r)} ${f(x + len * 0.9)},${f(cy + r)}L${f(x + len * 0.35)},${f(cy + r * 0.75)}C${f(x + len * 0.05)},${f(cy + r * 0.5)} ${f(x)},${f(cy + r * 0.2)} ${f(x - len * 0.1)},${f(cy)}C${f(x)},${f(cy - r * 0.3)} ${f(x + len * 0.2)},${f(cy - r * 0.8)} ${f(x + len * 0.35)},${f(cy - r * 0.85)}Z" fill="${ec}" ${stroke}/><path d="M${f(x + len * 0.9)},${f(cy - r)}C${f(x + len * 0.96)},${f(cy - r)} ${f(x + len * 0.96)},${f(cy + r)} ${f(x + len * 0.9)},${f(cy + r)}" stroke="${shade(ec, -0.35)}" stroke-width="${f(r * 0.14)}" fill="none"/><rect x="${f(x + len * 0.55)}" y="${f(cy + r * 0.55)}" width="${f(len * 0.15)}" height="${f(r * 0.12)}" fill="#2a2a2a" opacity=".6"/>`;
        else body = `<path d="M${f(x + len)},${f(cy - r * 0.55)}C${f(x + len * 0.96)},${f(cy - r)} ${f(x + len * 0.8)},${f(cy - r)} ${f(x + len * 0.7)},${f(cy - r)}L${f(x + len * 0.15)},${f(cy - r * (hi ? 0.7 : 0.5))}C${f(x)},${f(cy - r * 0.3)} ${f(x - len * 0.08)},${f(cy + r * 0.2)} ${f(x - len * 0.06)},${f(cy + r * 0.3)}L${f(x + len * 0.3)},${f(cy + r * 0.92)}L${f(x + len * 0.75)},${f(cy + r)}C${f(x + len * 0.9)},${f(cy + r)} ${f(x + len)},${f(cy + r * 0.6)} ${f(x + len)},${f(cy + r * 0.2)}Z" fill="${ec}" ${stroke}/><ellipse cx="${f(x + len * 0.82)}" cy="${f(cy + r * 0.62)}" rx="${f(len * 0.05)}" ry="${f(r * 0.18)}" fill="#20282e" opacity=".7"/>`;
        target.push(body);
        const hub = x + len + 0.05, spin = Math.max(0.25, r * (turbo ? 0.55 : 0.5));
        props.push(`<ellipse cx="${f(hub + 0.06)}" cy="${f(cy)}" rx="${f(0.12)}" ry="${f(pr * scale)}" fill="${ink}" opacity=".13"/>` +
          `<path d="M${f(hub)},${f(cy - 0.08)}L${f(hub + 0.1)},${f(cy - pr * scale * 0.95)}L${f(hub + 0.2)},${f(cy - pr * scale * 0.9)}L${f(hub + 0.12)},${f(cy)}Z" fill="#23282c" opacity=".7"/><path d="M${f(hub)},${f(cy + 0.08)}L${f(hub + 0.12)},${f(cy + pr * scale * 0.7)}L${f(hub + 0.21)},${f(cy + pr * scale * 0.66)}L${f(hub + 0.13)},${f(cy)}Z" fill="#23282c" opacity=".55"/>` +
          `<path d="M${f(hub - 0.05)},${f(cy - spin)}Q${f(hub + spin * 1.6)},${f(cy - spin * 0.2)} ${f(hub + spin * 1.7)},${f(cy)}Q${f(hub + spin * 1.6)},${f(cy + spin * 0.2)} ${f(hub - 0.05)},${f(cy + spin)}Z" fill="${shade(ec, -0.1)}" ${thin}/>`);
      };
      if (four) add(eng === "P4i" ? 0.5 : 0.62, 0.95, back);
      add(eng === "P4i" ? 0.25 : four ? 0.3 : (wingPos === "h" ? 0.3 : 0.27), 1, parts);
    }

    // ---- landing gear ----
    const tw = has("tw"), fix = has("fix");
    const gearH = tw ? 0.75 * D : fix ? 0.45 * D : jet ? (wide ? 0.48 * D : D < 3.5 ? 0.42 * D : has("b7") || nose === "b7" ? 0.33 * D : 0.4 * D) : wingPos === "h" ? 0.45 * D : 0.55 * D;
    const ground = R + gearH, wr = Math.min(0.66, 0.24 + 0.075 * D) * (tw ? 1.25 : 1);
    const wheel = (x, y, r) => `<circle cx="${f(x)}" cy="${f(y)}" r="${f(r)}" fill="#24292d"/><circle cx="${f(x)}" cy="${f(y)}" r="${f(r * 0.48)}" fill="#8f979d"/><circle cx="${f(x)}" cy="${f(y)}" r="${f(r * 0.15)}" fill="#50585e"/>`;
    const strutL = (x1, y1, x2, y2, w) => `<line x1="${f(x1)}" y1="${f(y1)}" x2="${f(x2)}" y2="${f(y2)}" stroke="#7b858b" stroke-width="${f(w)}" stroke-linecap="round"/>`;
    let gear = "";
    const mgx = tw ? wingAt(0.27).x - 0.02 * L : wTE + 0.32 * cr, axles = has("bogie3") ? 3 : has("bogie2") ? 2 : 1;
    const mainSet = (x, extraY = 0) => {
      let g = strutL(x, (wingPos === "h" ? R * 0.7 : wy), x, ground - wr, Math.max(0.12, D * 0.045)) + strutL(x - wr * 0.2, ground - wr * 2.2, x + wr * 0.6, ground - wr * 1.2, Math.max(0.06, D * 0.02));
      if (axles === 1) g += wheel(x, ground - wr, wr);
      else { const span = (axles - 1) * wr * 2.25; g += `<rect x="${f(x - span / 2)}" y="${f(ground - wr - 0.06)}" width="${f(span)}" height="0.12" fill="#5b646a"/>`; for (let k = 0; k < axles; k++) g += wheel(x - span / 2 + k * wr * 2.25, ground - wr, wr); }
      return g;
    };
    if (tw) gear = strutL(mgx, wy, mgx + 0.15, ground - wr, 0.16) + wheel(mgx + 0.15, ground - wr, wr) + strutL(0.05 * L, R * 0.3, 0.05 * L, R + 0.25 * D, 0.1) + wheel(0.05 * L, R + 0.25 * D + wr * 0.4, wr * 0.45);
    else {
      if (fix) { const fy = R + 0.55 * D; gear = `<path d="M${f(wLE - 0.45 * cr)},${f(R * 0.7)}L${f(wLE - 0.6 * cr)},${f(fy - wr)}" stroke="#7b858b" stroke-width="0.12"/>` + wheel(wLE - 0.6 * cr, fy - wr * 0.3, wr) + strutL(L - noseLen * 0.55, R * 0.8, L - noseLen * 0.55, fy - wr * 0.6, 0.09) + wheel(L - noseLen * 0.55, fy - wr * 0.3, wr * 0.75); }
      else {
        gear = mainSet(mgx);
        if (has("body")) gear = mainSet(mgx - 0.06 * L) + gear;
        const ngx = L - noseLen * (jet ? 0.85 : 0.7);
        gear += strutL(ngx, R * 0.8, ngx, ground - wr * 0.8, Math.max(0.09, D * 0.035)) + wheel(ngx, ground - wr * 0.8, wr * 0.8);
      }
    }
    const gTilt = tw ? -Math.atan((ground - (R + 0.25 * D + wr * 0.85)) / (mgx + 0.15 - 0.05 * L)) * 180 / Math.PI : 0;

    // ---- windows, doors, cockpit ----
    const win = [];
    const pitch = jet ? (nose === "a" || nose === "n" ? 0.533 : 0.508) : turbo ? 0.76 : 1.0;
    let ww = jet ? 0.24 : turbo ? 0.38 : 0.42, wh = jet ? 0.34 : turbo ? 0.42 : 0.44;
    if (has("oval")) { ww = 0.46; wh = 0.62; } if (has("round")) { ww = wh = jet ? 0.32 : 0.4; } if (has("rect")) { ww = piston ? 0.5 : 0.4; wh = piston ? 0.46 : 0.42; }
    if (nose === "n") { ww = 0.27; wh = 0.47; }
    const rowY = dd ? [-0.34 * R, 0.24 * R] : [-0.16 * R];
    const w0 = tcLen * 0.78, w1 = nx - 0.35 * D;
    const doorXs = [nx - 0.25 * D, tcLen * 0.95];
    if (L > 44) doorXs.push(wLE + 0.25 * cr, (wLE + nx) / 2 + 0.05 * L);
    if (L > 60) doorXs.push((tcLen + wTE) / 2);
    const exits = jet && !wide && L > 30 ? [wLE - cr * 0.45] : [];
    const dw = Math.min(1.05, 0.28 * D + 0.2), dh = Math.min(1.95, 0.62 * D + 0.15);
    const rx = Math.min(ww, wh) * (has("rect") ? 0.18 : 0.48);
    for (const ry of rowY) for (let x = w0; x < w1; x += pitch) {
      if (doorXs.some(dx => Math.abs(x - dx) < dw * 0.75)) continue;
      if (exits.some(dx => Math.abs(x - dx) < 0.5)) continue;
      if (has("tri")) win.push(`<path d="M${f(x)},${f(ry - wh * 0.45)}L${f(x + ww * 1.1)},${f(ry - wh * 0.45)}L${f(x + ww * 0.55)},${f(ry + wh * 0.5)}Z" fill="#1b2e38"/>`);
      else win.push(`<rect x="${f(x)}" y="${f(ry - wh / 2)}" width="${f(ww)}" height="${f(wh)}" rx="${f(rx)}" fill="#1b2e38"/>`);
    }
    if (humpLen) for (let x = L - humpLen + 0.13 * L; x < L - 0.16 * L; x += pitch * 1.1) win.push(`<rect x="${f(x)}" y="${f(-R - humpH * 0.55 - wh / 2)}" width="${f(ww)}" height="${f(wh)}" rx="${f(ww * 0.45)}" fill="#1b2e38"/>`);
    const doorY = rowY[0] - wh * 0.6;
    const doors = doorXs.map(x => `<rect x="${f(x - dw / 2)}" y="${f(doorY)}" width="${f(dw)}" height="${f(dh)}" rx="${f(dw * 0.18)}" fill="none" ${thin}/>`).join("") +
      (dd ? doorXs.map(x => `<rect x="${f(x - dw / 2)}" y="${f(rowY[1] - wh * 0.6)}" width="${f(dw)}" height="${f(dh)}" rx="${f(dw * 0.18)}" fill="none" ${thin}/>`).join("") : "") +
      exits.map(x => `<rect x="${f(x - 0.25)}" y="${f(rowY[0] - 0.45)}" width="0.5" height="0.95" rx="0.1" fill="none" ${thin}/>`).join("") +
      (jet ? `<rect x="${f(wLE + 0.06 * L)}" y="${f(R * 0.35)}" width="${f(Math.min(3.4, 0.5 * D + 0.6))}" height="${f(Math.min(1.7, 0.3 * D))}" rx="0.12" fill="none" ${thin}/>` : "");
    // cockpit windscreen: panes following the top of the nose
    let cockpit = "";
    if (nose === "g") {
      cockpit = `<path d="M${f(L - noseLen * 0.62)},${f(-R * 0.72)}L${f(L - noseLen * 0.3)},${f(-R * 0.55)}L${f(L - noseLen * 0.36)},${f(-R * 0.32)}L${f(L - noseLen * 0.64)},${f(-R * 0.4)}Z" fill="#1b2e38"/>` +
        `<path d="M${f(L - noseLen * 0.2)},${f(noseY - R * 0.35)}C${f(L - noseLen * 0.05)},${f(noseY - R * 0.25)} ${f(L - 0.02)},${f(noseY)} ${f(L - noseLen * 0.06)},${f(noseY + R * 0.3)}L${f(L - noseLen * 0.22)},${f(noseY + R * 0.28)}Z" fill="#2b4250" opacity=".85"/>` +
        [0.08, 0.14, 0.2].map(t => `<line x1="${f(L - noseLen * t)}" y1="${f(noseY - R * 0.33)}" x2="${f(L - noseLen * t)}" y2="${f(noseY + R * 0.28)}" stroke="${fc}" stroke-width="0.05"/>`).join("");
    } else {
      const [p0, p1, p2, p3] = noseTop, ts = nose === "r" ? [0.38, 0.52, 0.64, 0.74] : nose === "n" ? [0.42, 0.58, 0.7, 0.8] : [0.46, 0.6, 0.71, 0.8];
      const pts = ts.map(t => bez(p0, p1, p2, p3, t)), dn = (nose === "r" ? 0.2 : nose === "n" ? 0.22 : 0.18) * R;
      for (let k = 0; k < pts.length - 1; k++) {
        const a = pts[k], b = pts[k + 1], inset = 0.04 * R;
        const pane = nose === "n" && k === 0 ? 0 : 1;
        if (!pane) continue;
        cockpit += `<path d="M${f(a[0] + 0.03)},${f(a[1] + inset)}L${f(b[0] - 0.03)},${f(b[1] + inset)}L${f(b[0] - 0.03 - (k === pts.length - 2 ? 0.06 * R : 0))},${f(b[1] + inset + dn * (k === pts.length - 2 ? 0.75 : 1))}L${f(a[0] + 0.03)},${f(a[1] + inset + dn)}Z" fill="#1b2e38"/>`;
      }
      if (nose === "n") { const a = pts[0], b = pts[3]; cockpit = `<path d="M${f(a[0])},${f(a[1] + 0.05 * R)}C${f((a[0] + b[0]) / 2)},${f(a[1] + 0.02 * R)} ${f(b[0] - 0.1)},${f(b[1] + 0.02 * R)} ${f(b[0])},${f(b[1] + 0.06 * R)}L${f(b[0] - 0.2)},${f(b[1] + 0.26 * R)}C${f((a[0] + b[0]) / 2)},${f(a[1] + 0.3 * R)} ${f(a[0] + 0.1)},${f(a[1] + 0.3 * R)} ${f(a[0])},${f(a[1] + 0.25 * R)}Z" fill="#1b2e38"/>`; }
      if (has("mask")) cockpit = `<path d="M${f(pts[0][0] - 0.4)},${f(pts[0][1] + 0.02 * R)}C${f(pts[1][0])},${f(pts[0][1])} ${f(pts[3][0])},${f(pts[3][1])} ${f(pts[3][0] + 0.3)},${f(pts[3][1] + 0.1 * R)}L${f(pts[3][0] + 0.15)},${f(pts[3][1] + 0.35 * R)}C${f(pts[2][0])},${f(pts[1][1] + 0.4 * R)} ${f(pts[0][0])},${f(pts[0][1] + 0.4 * R)} ${f(pts[0][0] - 0.4)},${f(pts[0][1] + 0.3 * R)}Z" fill="#24343c"/>` + cockpit;
    }
    // ---- livery ----
    const wy0 = rowY[0];
    let stripe = "";
    if (lv.style === "classic") stripe = `<path d="M0,${f(wy0 - 0.2 * R)}L${f(L - noseLen * 0.2)},${f(wy0 - 0.2 * R)}Q${f(L + 0.1)},${f(wy0 + 0.08 * R)} ${f(L - noseLen * 0.15)},${f(wy0 + 0.24 * R)}L0,${f(wy0 + 0.24 * R)}Z" fill="${scc}"/><rect x="0" y="${f(wy0 + 0.33 * R)}" width="${f(L - noseLen * 0.35)}" height="${f(0.06 * R)}" fill="${scc}"/>`;
    else if (lv.style === "bands") stripe = `<path d="M${f(L)},${f(wy0 + 0.35 * R)}L${f(tcLen * 0.7)},${f(wy0 + 0.35 * R)}C${f(tcLen * 0.35)},${f(wy0 + 0.35 * R)} ${f(0.04 * L)},${f(tailTop + 0.1 * D)} ${f(-0.01 * L)},${f(tailTop - 0.2 * D)}L${f(0.06 * L)},${f(tailTop - 0.2 * D)}C${f(0.1 * L)},${f(tailTop + 0.1 * D)} ${f(tcLen * 0.45)},${f(wy0 + 0.6 * R)} ${f(tcLen * 0.8)},${f(wy0 + 0.6 * R)}L${f(L)},${f(wy0 + 0.6 * R)}Z" fill="${scc}"/><path d="M${f(L)},${f(wy0 + 0.66 * R)}L${f(tcLen * 0.82)},${f(wy0 + 0.66 * R)}C${f(tcLen * 0.47)},${f(wy0 + 0.66 * R)} ${f(0.115 * L)},${f(tailTop + 0.1 * D)} ${f(0.075 * L)},${f(tailTop - 0.2 * D)}L${f(0.11 * L)},${f(tailTop - 0.2 * D)}C${f(0.15 * L)},${f(tailTop + 0.1 * D)} ${f(tcLen * 0.55)},${f(wy0 + 0.82 * R)} ${f(tcLen * 0.88)},${f(wy0 + 0.82 * R)}L${f(L)},${f(wy0 + 0.82 * R)}Z" fill="${tc}"/>`;
    else if (lv.style === "swoosh") stripe = `<path d="M${f(L * 0.88)},${f(R * 1.2)}C${f(L * 0.55)},${f(R * 0.9)} ${f(L * 0.3)},${f(R * 0.2)} ${f(0.06 * L)},${f(tailTop - 0.3 * D)}L${f(0.15 * L)},${f(tailTop - 0.3 * D)}C${f(L * 0.35)},${f(R * 0.05)} ${f(L * 0.58)},${f(R * 0.72)} ${f(L * 0.95)},${f(R * 1.2)}Z" fill="${scc}"/><path d="M${f(L * 0.95)},${f(R * 1.2)}C${f(L * 0.6)},${f(R * 0.68)} ${f(L * 0.38)},${f(0)} ${f(0.17 * L)},${f(tailTop - 0.3 * D)}L${f(0.22 * L)},${f(tailTop - 0.3 * D)}C${f(L * 0.42)},${f(-R * 0.05)} ${f(L * 0.65)},${f(R * 0.62)} ${f(L)},${f(R * 0.95)}Z" fill="${tc}" opacity=".9"/>`;
    const nm = opts.name ? esc(opts.name.toUpperCase()) : "";
    const fs = Math.min(0.36 * R + (dd ? 0.4 : 0), 1.6, (w1 - w0) * 0.62 / Math.max(5, nm.length) * 1.55);
    const titleY = dd ? -0.62 * R : humpLen ? wy0 - 0.38 * R : wy0 - 0.36 * R;
    const titleX = humpLen ? (w0 + L - humpLen) / 2 + 0.05 * L : (w0 + w1) / 2 + 0.06 * L;
    const title = nm ? `<text x="${f(titleX)}" y="${f(titleY)}" text-anchor="middle" font-family="Overpass,'Segoe UI',sans-serif" font-weight="800" font-size="${f(fs)}" fill="${lv.style === "classic" || lv.style === "plain" ? scc : tc}" letter-spacing="${f(fs * 0.05)}">${nm}</text>` : "";
    // tail logo
    const finMidY = (baseY + topY) / 2 + 0.05 * D, finMidX = (fLE + fTE + topLE + topTE) / 4;
    const lr = tail === "3" || tail === "2" ? 0.32 * D : Math.min((fLE - fTE) * 0.28, finH * 0.24);
    const lcx = tail === "3" || tail === "2" ? 0.055 * L : finMidX + 0.02 * cf, lcy = tail === "3" || tail === "2" ? tailTop - 0.55 * D : finMidY;
    const logo = opts.logo ? opts.logo(lv, f(lcx), f(lcy), f(lr)) : "";
    // beacons and details
    const details = `<ellipse cx="${f(wLE - 0.1 * cr)}" cy="${f(humpLen ? -R - humpH : -R) - 0.03}" rx="0.18" ry="0.09" fill="#d12" opacity=".9"/><ellipse cx="${f(wLE - 0.2 * cr)}" cy="${f(R + 0.03)}" rx="0.18" ry="0.09" fill="#d12" opacity=".9"/>` +
      (jet ? `<line x1="${f(nx + 0.4 * D)}" y1="${f(-R - (humpLen ? humpH : 0) - 0.02)}" x2="${f(nx + 0.4 * D - 0.35)}" y2="${f(-R - (humpLen ? humpH : 0) - 0.45)}" stroke="#555" stroke-width="0.05"/>` : "");
    // ---- assemble (back to front) ----
    const minY = Math.min(topY, tail === "3" || tail === "2" ? tailTop - 1.4 * D : topY, -R - humpH - 0.8, tipDev ? tipY - tdh : 0, wingPos === "h" ? tipY - 0.6 * D : 0) - 0.5;
    const minX = Math.min(-0.04 * L, topTE - 0.5, eng === "J3s" ? -0.05 * L : 0);
    const maxX = L + 1 + (piston || turbo ? 0.5 : 0);
    const maxY = ground + 0.35;
    const grad = `<defs><clipPath id="${id}c"><path d="${FUS}"/></clipPath>
      <linearGradient id="${id}g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".55"/><stop offset=".3" stop-color="#fff" stop-opacity=".08"/><stop offset=".62" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity=".26"/></linearGradient>
      <linearGradient id="${id}w" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#e2e5e8"/><stop offset=".5" stop-color="#b9bfc4"/><stop offset="1" stop-color="#8d959b"/></linearGradient>
      <linearGradient id="${id}f" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#000" stop-opacity=".15"/><stop offset=".5" stop-color="#fff" stop-opacity=".1"/><stop offset="1" stop-color="#000" stop-opacity=".05"/></linearGradient></defs>`;
    const farWing = "";
    const wingFill = `url(#${id}w)`;
    const body = `
      ${farWing}${back.join("")}
      ${tail === "t" || tail === "x" ? "" : `<path d="${stab}" fill="${shade(tc, -0.18)}" ${stroke}/>`}
      ${multi}
      ${fin ? `<path d="${fin}" fill="${tc}" ${stroke}/><path d="${fin}" fill="url(#${id}f)"/>${rudder}` : ""}${logo}
      ${stabFront ? `<path d="${stab}" fill="${shade(tc, -0.22)}" ${stroke}/>${bullet}` : ""}
      ${tailEng}
      ${gear}
      <path d="${FUS}" fill="${fc}" ${stroke}/>
      <g clip-path="url(#${id}c)">${stripe}<rect x="0" y="${f(R * 0.25)}" width="${f(L)}" height="${f(R)}" fill="#000" opacity=".05"/></g>
      ${belly}
      ${win.join("")}${doors}${cockpit}${title}${details}
      <path d="${FUS}" fill="url(#${id}g)"/>
      ${wingPos === "h" ? "" : `<path d="${wingPath}" fill="${wingFill}" ${stroke}/>${fairings}${tipDev}`}
      ${parts.join("")}${props.join("")}
      ${wingPos === "h" ? `<path d="${wingPath}" fill="${wingFill}" ${stroke}/>${tipDev}${strut}` : ""}`;
    const shadow = `<ellipse cx="${f(L * 0.5)}" cy="${f(ground)}" rx="${f(L * 0.47)}" ry="${f(0.18 + 0.03 * D)}" fill="#000" opacity=".12"/>`;
    const g = gTilt ? `<g transform="rotate(${f(gTilt)} ${f(mgx)} ${f(ground - wr)})">${body}</g>` : body;
    return { svg: grad + shadow + g, minX, minY: minY + (gTilt ? -0.12 * L : 0), W: maxX - minX, H: maxY - minY + (gTilt ? 0.12 * L : 0), L };
  }
  // full <svg>; fixed: show at a common scale (metres across) so sizes compare
  function svg(type, lv, opts = {}) {
    const art = root.AircraftArt && root.AircraftArt[type];
    if (art && art.svg) {
      const fill = { fuselage: lv.fuselage || "#f4f4f0", tail: lv.tail || "#1f6f8b", stripe: lv.stripe || "#1f6f8b", engine: lv.engine || "#c9ced3", name: esc((opts.name || "").toUpperCase()) };
      const body = art.svg.replace(/\{\{(\w+)\}\}/g, (m, k) => fill[k] !== undefined ? fill[k] : m);
      return `<svg viewBox="${art.viewBox || "0 0 1000 300"}" xmlns="http://www.w3.org/2000/svg" class="${opts.cls || "prof"}" preserveAspectRatio="xMidYMax meet">${body}</svg>`;
    }
    const b = build(type, lv, opts);
    const w = opts.fixed ? Math.max(opts.fixed, b.W) : b.W, x0 = b.minX - (w - b.W) / 2;
    const h = opts.fixed ? Math.max(b.H, opts.fixed * 0.3) : b.H, y0 = b.minY - (h - b.H);
    return `<svg viewBox="${f(x0)} ${f(y0)} ${f(w)} ${f(h)}" xmlns="http://www.w3.org/2000/svg" class="${opts.cls || "prof"}" preserveAspectRatio="xMidYMax meet">${b.svg}</svg>`;
  }
  root.Profiles = { svg, spec: S, has: t => !!S[t] };
})(typeof window !== "undefined" ? window : globalThis);
