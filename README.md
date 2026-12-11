# Airline Manager

An airline management sandbox, 1945–2030, built in Godot 4 (.NET / C#).

## Getting started
1. Install the .NET SDK (10 or newer) and **Godot 4.8 .NET** from https://godotengine.org
2. Open Godot, choose **Import**, and select `project.godot` in this folder.
3. Press F5 to run.

## Layout
- `sim/` – the simulation, plain C# with no Godot code (ported from the Beta 6 JS)
- `scripts/` – C# that connects the simulation to Godot (autoloads, screens)
- `scenes/`, `ui/` – Godot scenes and UI
- `data/` – all game data (cities, aircraft, map shapes, and soon every balance table)
- `mods/` – files here override files in `data/`
- `assets/` – art, models, audio, fonts
- `docs/` – the live design documents
- `tools/` – development tools (e.g. the JS-vs-C# comparison), not part of the game
- `reference/` – the original Beta 6 web game and data pipeline; read-only

## Checking the simulation against Beta 6
The C# simulation is a faithful port of the Beta 6 JS. To check it still matches, run from this folder:

    powershell -File tools\compare\run-compare.ps1 -Seed 12345 -Years 25

It plays the same scripted game in both (Node runs the original `reference/web-beta6` files with a seeded
`Math.random`), then compares every airline's cash, fleet, routes, revenue, costs, profit, passengers and brand
turn by turn. Set `DUMP_TURN` or `TRACE_TURN` to a turn number to get detailed dumps for hunting differences.

## Debug screen (stage 2)
The current main scene is a plain debug screen: start a game, run turns, open a test route, read the news and
the airline table. `godot --headless --path . -- --selftest` plays two years and prints a summary.
