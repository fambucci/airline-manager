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
