# Solar Expanse realism mods

This repository tracks only our own mods inside the game's `BepInEx` folder (see `.gitignore`). BepInEx
itself, the Workshop mods (Teddit, Planetary Resource Fix) and logs are not tracked.

| Folder | What it is |
|---|---|
| `plugins/TedditMods/RealisticRockets` | Teddit data mod: real resource prices, launch propellant per tonne, spacecraft stats and new ships (Centaur, Hestia, Perseus, Artemis), build recipes, workers and build times, research tree and tech gating, satellites, starting launch pads, Vehicle Assemblies, housing, Construction Equipment and staff |
| `plugins/RealisticEconomy` | Plugin: real rocket prices, per-flight fees for reusables, MoneyScale (x2000) applied to the rest of the economy, per-company funding, purchasing power and research (reference data in `BUDGETS.md`), service satellites and their markets, colonist income, the world market, UI number fixes |
| `plugins/RealisticSpacecraft` | Plugin: engine exhaust velocity and thrust, research bonus caps, ship recipes, unlock reconciliation, early creation of Teddit's new ships and research, mission-planner launch rules (replaces the Launch Fix mod), vehicle and module build rules (x4 cost and time, Improved Stack Assembly, Solex bonus), crew mass and supplies, module delivery on cyclical missions, Ctrl+click shortfall fix |
| `plugins/SolexOnlyReusables` | Plugin "Starting Tech Rules": reusable rockets for Solex only, techs nobody starts with, per-company changes, tech-tree prerequisites and layout, facility locks, starting assets and supplies, station and contract-chain rules, cyclical missions from the start, the Debug Agency (test company with all research and $100B) |
| `plugins/ResultOnlyContracts` | Plugin: contracts keep only their end-result objectives (stands alone) |
| `plugins/SpacecraftStatsDump` | Temporary diagnostic plugin: writes `BepInEx\SpacecraftStats.txt` |
| `config/*.cfg` | Our plugins' settings |
| `tools/` | Helper scripts (below) |

Each mod folder has its own README with the changes and the reasoning behind them.

## Building

The built DLLs are not tracked. To build a plugin, run its `src\build.ps1`:

```
powershell -ExecutionPolicy Bypass -File plugins\RealisticEconomy\src\build.ps1
```

The scripts use the .NET Framework C# compiler (C# 5) that ships with Windows. They reference the game's own
DLLs. The game locks plugin DLLs while it is running, so close it before building.

## Tools

- **`tools/gen_recipes.py <dump dir> <RealisticRockets dir> <VanillaValues.cs path>`** regenerates three
  files from Teddit's dump (`plugins/3830119104/dump`):
  - `facilities.yaml` (recipes by facility type, worker counts from `WORKERS`, build times from `BUILD_DAYS`,
    mass overrides from `MASS`, then the hand-written satellite entries of its `EXTRA` block);
  - `resources.yaml` (real prices);
  - `RealisticEconomy/src/VanillaValues.cs` (vanilla build values).

  It rewrites the first two files whole, so a change to them goes into the script. The dump must hold vanilla
  values of this game version (the first load of a game session). The script checks six known recipes
  (`VANILLA_CHECK`) and stops without writing anything if they differ.
- **`tools/patch_economy_cfg.py <cfg path>`** writes the economy config values hard-coded in it (MoneyScale,
  and each rocket's build cost and per-flight fee). BepInEx keeps old values in an existing config when the
  defaults change.
- **`tools/inspect_il.ps1`** reads the game's code (Assembly-CSharp) through Mono.Cecil. Modes (`-Mode`):
  `search` and `strings` (`-Pattern`), `type` (`-TypeName`, the full name), `method` (`-TypeName`,
  `-MethodName` as a pattern), `callers` (`-Pattern`). `-Assembly <dll>` reads another DLL instead, e.g. Teddit's.
