# Airline Manager: read this first

This is Luke's airline management game, in the spirit of Air Tycoon 3/4, running 1945–2030 as an open-ended sandbox. It began as a browser game built with Claude in chat (Betas 1–6, Dec 2026). It is now moving to a standalone **Godot** application that Luke can update and mod.

## Who you're working with

- **Luke** has no coding experience. He brings the ideas, playtests, and decides. You write all the code.
- He's on **Windows**. Run commands in PowerShell, and explain any step he must do himself in plain words, one at a time.
- Talk in plain language. Say what changed and what he should try, not how the code works, unless he asks.
- Budget for paid assets is **$0** for now.
- His playtest feedback usually arrives as a long list. Do all of it, then summarise what changed, item by item, briefly.
- He likes realism: real cities, real aircraft, real history.

## Decisions already made

1. **Engine: Godot 4 (.NET edition).** Use the **Forward+** renderer. The starter project was set to GL Compatibility; switch it.
2. **The simulation is written in C#** for speed. The JS version takes about 0.6 s a turn by the mid-1970s, and GDScript would be several times slower. UI and scene glue can be GDScript or C#; prefer C# throughout unless there's a reason not to.
3. **Port, don't redesign, the simulation.** `reference/web-beta6/engine.js`, `rivals.js` and `world.js` are the tuned, playtested game. Port them faithfully. Luke likes the core systems; balance took many betas to get right.
   - **Verify the port numerically.** Run the JS engine with Node (`node`, installed) and the C# engine on the same scenario. Use a fixed seed and replace `Math.random` in the JS with the seeded RNG for the test. Compare passengers, revenue, costs and cash for the player and the rivals, turn by turn, for 20+ years. Fix differences until they match closely.
   - `reference/web-beta6/` runs as-is: `python -m http.server` in that folder, then open `localhost:8000`. Use it to see how anything currently behaves.
4. **Data-driven and moddable.**
   - All game data lives in plain files (JSON or CSV) under `data/`: cities, aircraft, airlines and rivals, world events, the history timeline, cabin and service options, and balance constants.
   - A `mods/` folder can override or add to any data file. Later, mods may add script-based mechanics.
   - Hard-coded tables in world.js and engine.js (CPI, fuel, prime rate, events, diaspora links, deregulation dates, TZ, AIR_ERA and so on) should move into data files.
5. **Map: a 3D globe**, aiming toward Victoria 3 quality (not that good, but much better than Beta 6).
   - Use free real data: NASA Blue Marble / ETOPO elevation for terrain relief; Natural Earth for coasts, rivers and lakes.
   - Keep the historical borders: `reference/web-beta6/data/borders.json` is CShapes 2.0 with start and end dates per shape.
   - Style: a painted, shaded terrain shader with soft country colours. Borders and labels sharpen as you zoom from the globe down to a region.
   - Colonies take their empire's colour and their period name until independence. See the COLONY, EMPIRE and METRO tables in `reference/web-beta6/ui.js`.
6. **Realistic 3D aircraft.**
   - Load glTF models per aircraft type. Each needs a paint mask or material slots so the player's livery (fuselage, tail, stripe, engines, logo) can be applied.
   - Use only free models whose licence allows reuse (CC0 or CC-BY, for example on Sketchfab). Record every artist and licence in `CREDITS.md` and show the credits in game.
   - Flight-sim add-on models must not be used.
   - Types without a model fall back to the generated side-view drawings (`profiles.js`) or a simple placeholder.
7. **New UI.** Luke doesn't like the Beta 6 UI. The globe should be most of the screen, with menus hidden until opened.
   - Before building the UI, show him mockups of a few screens and let him choose a direction.
   - Keep the features that exist (see the Beta 1–6 sections of the design doc).

## Build order (each stage should end playable)

1. Project setup: Forward+, .NET/C#, folder layout, data files moved over, git commits.
2. C# simulation port with the numeric comparison against the JS, plus a minimal debug UI to run turns.
3. The 3D globe: terrain, borders by date, cities, routes.
4. The new UI, mockups first, then all current screens: routes, timetable, fleet, finance, company, other airlines, news, turn report, city and hub menus.
5. Saves to disk (3 slots plus autosave) and the mods folder.
6. The aircraft model system, with the first free models.
7. Then new features from Luke's feedback.

## Where things are

- `reference/web-beta6/`: the complete Beta 6 game (index.html, engine.js, rivals.js, ui.js, world.js, profiles.js, data/*.json). **Don't edit; it's the reference.**
- `reference/docs/game-design-doc.md`: every design decision and what each beta changed. **This is the main spec.** Read the "Decided" sections and the Beta 2–6 change sections.
- `reference/docs/geopolitics-timeline.md`: the approved world events.
- `reference/docs/flying-and-cost-model.md`: original cost reasoning. engine.js is the source of truth where they differ.
- `reference/data-pipeline/`: the Python scripts that built the city list from UN population, Maddison GDP and OurAirports data, plus `cities.csv` (790 cities) and `aircraft.csv` (109 types). The raw source datasets aren't included; rebuild only if needed.

## Key simulation facts (details in engine.js)

- **Turns** are 2 weeks. The game starts 1 Jan 1945 and ends at the end of 2030.
- **Money** is stored in 2025 "base dollars" and shown in that year's dollars via the CPI table (`E.nominal` / `E.toBase`).
- **Airlines.** Every airline, player and rivals alike, is the same kind of object in `st.airlines`. The player has `player: true`. About 50 rivals exist in 1945, more are founded on real dates, plus random startups, capped at 150 active.
- **Routes** have a timetable `sched` of departures `[{t, rt, days, planes}]`, which `E.compileSched` turns into per-aircraft flights. Aircraft have whole, real schedules in local times. Airports have hourly slot limits by level.
- **Demand.** Each city pair has a market built from city scores (0–300 display scale), distance, tourism, diaspora, Hajj, holidays, events and Cold War rules. It is split among four passenger types, then shared flight by flight between airlines by fare, brand, time of day, comfort, cabin and on-board service, and home-country preference. A residual share goes to other transport. Connecting passengers flow through hubs.
- **Costs** follow the real cost structure of airlines. Rivals are simulated with the same rules, plus investor rescues and pre-deregulation mergers.

## Working rules

- Small steps. Commit to git after each working change with a clear message, and push to GitHub (`fambucci/airline-manager`).
- Test before telling Luke something works: run the game, run the comparison, check for errors.
- When a design choice is genuinely his to make, ask briefly. Otherwise make the sensible call and tell him what you chose.
- Keep `reference/docs/game-design-doc.md` up to date when design decisions change, or keep a `docs/` copy as the live version.
