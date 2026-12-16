# Solar Expanse realism mods

This repository tracks only our own mods inside the game's `BepInEx` folder (see `.gitignore`). BepInEx
itself, the Workshop mods (Teddit, Planetary Resource Fix) and logs are not tracked.

| Folder | What it is |
|---|---|
| `plugins/ZZZ_RealisticEconomy` | Plugin + Teddit data: real resource prices, real rocket prices and per-flight fees, MoneyScale (x2000), funding, purchasing power and research cost (`BUDGETS.md`), service satellites and their markets, colonist income, the world market, UI number fixes; the build rules (x4 price, materials and time, Improved Stack Assembly, Solex) and ship recipes; data: recipes, workers and build times, satellite modules, starting assets and staff (`DATA.md`) |
| `plugins/ZZZ_RealisticSpacecraft` | Plugin + Teddit data: engine exhaust velocity and thrust, research bonus caps, unlock reconciliation, early creation of the new ships and research, crew mass and supplies; data: launch propellant and payloads, ship masses, tanks and cargo, new landers (Centaur, Hestia, Perseus, Artemis) and the ship research (`DATA.md`) |
| `plugins/ZZZ_RealisticTechs` | Plugin + Teddit data "Realistic Techs" (formerly Starting Tech Rules / SolexOnlyReusables): reusable rockets for Solex only, techs nobody starts with, per-company changes, tech-tree prerequisites and layout, facility locks, starting assets and supplies, station rules; data: the Launch Vehicles tree, tech gating, satellite research (`DATA.md`) |
| `plugins/ResultOnlyContracts` | Plugin, stands alone: contracts keep only their end-result objectives; the Space Dock contract leaves the chain, First Orbit hands out a Hawk, cyclical missions from the start |
| `plugins/LaunchRules` | Plugin, stands alone: mission-planner launch rules (our rewrite of the Launch Fix mod) |
| `plugins/CyclicalModuleDelivery` | Plugin, stands alone: cyclical missions deliver modules |
| `plugins/DebugAgency` | Plugin, stands alone: a test company with all research and $100B |
| `plugins/RealisticStorage` | Plugin + Teddit data: storage limits; a location holds what its buildings and parked ships can hold, production stops when storage is full; storage buildings in three sizes (surface, orbit, station), starting storage |
| `plugins/UpkeepTooltips` | Plugin, stands alone: an "Upkeep" row in facility, module, spacecraft and launch vehicle tooltips |
| `plugins/RealisticHolds` | Plugin + Teddit data, needs only Teddit: crew seats instead of Crew Compartments, holds per class (liquid, bulk, cargo), Liner / Tanker / Freighter / Mixed ship variants, seats from the capsule researches; the realism pack overrides its vanilla-scale values |
| `shared/` | Source compiled into several plugins: `LeaveFix.cs` (see CLAUDE.md, "Gotchas") |
| `config/*.cfg` | Our plugins' settings |
| `tools/` | Helper scripts (below) |

Each mod folder has its own README with the changes and the reasoning behind them. The realism mods' folders start with `ZZZ_` so that Teddit, which loads data folders alphabetically, applies them last. Realistic Storage has no prefix: it is a standalone mod that only creates new buildings, and it still loads before Realistic Techs, which replaces its storage research.

## Setting up on a new PC

1. **Game.** Install Solar Expanse with Steam and select the beta branch in CLAUDE.md's "Game version" table
   (Properties → Betas: `open_beta`). Launch it once. The game installs subscribed Workshop mods into
   `BepInEx\plugins\<item id>`, so the `BepInEx` folder (with `core\`) must exist; if it does not, install
   BepInEx 5.4 (x64) into the game folder first.
2. **Workshop mods.** Subscribe to Teddit (`3830119104`, required). The others installed on the main PC (optional):
   Planetary Resource Fix (`3838423477`), NoQueuePopup (`3852164981`), PlannerAutoSelect (`3852165281`),
   EnterConfirms (`3852165859`), OrbitCycler (`3852672422`), StopWithTheScrolling (`3855569435`). **Do not
   subscribe to our own Workshop items** (Upkeep Tooltips `3856914934`, Realistic Holds, Realistic Storage): they
   would load beside the dev copies in this repository.
3. **Tools.** Git; Python 3 (`tools/*.py`); for the icon tools `pip install Pillow UnityPy`; the `gh` CLI if you
   want it. The C# compiler comes with Windows (.NET Framework).
4. **Repository.** `git clone` refuses a folder that is not empty, so turn the existing `BepInEx` folder into a
   clone (game closed):

   ```
   cd "C:\Program Files (x86)\Steam\steamapps\common\Solar Expanse\BepInEx"
   git init
   git remote add origin https://github.com/Bluedich/solar-expanse-realism-overall.git
   git fetch origin
   git checkout -t origin/<branch>      # main, or the branch the work is on
   git config user.name "<name>"
   git config user.email "<email>"
   ```

   If git refuses with "dubious ownership", add the folder: `git config --global --add safe.directory "<path>"`.
5. **Build every plugin** (the DLLs are not tracked):

   ```
   Get-ChildItem plugins\*\src\build.ps1 | ForEach-Object { powershell -ExecutionPolicy Bypass -File $_.FullName }
   ```

6. **Saves from the other PC** (`%USERPROFILE%\AppData\LocalLow\SpaceOps\Solar Expanse\Saves`, unless Steam Cloud
   syncs them): before loading one, set `ScaleMoneyOfNextLoadedSave = false` in
   `config\local.solarexpanse.realisticeconomy.cfg`. The tracked value is `true`, which multiplies the money of the
   next loaded save by MoneyScale (meant for saves started without the mod); a save already played with the mod would
   be scaled twice. New games are not affected.
7. **Check.** `python tools\game_version.py` must match CLAUDE.md's table. Start the game and look in
   `BepInEx\LogOutput.log` for each plugin's lines (what it applied, "Leave fix: N patched method(s)") and Teddit
   loading the data folders. `tools/icons/vanilla/` is not tracked: rebuild it with `extract.py` when needed
   (Tools, below).

Working on two PCs: push before leaving one, pull before starting on the other. Only one PC at a time on a branch.

## Building

The built DLLs are not tracked. To build a plugin, run its `src\build.ps1`:

```
powershell -ExecutionPolicy Bypass -File plugins\ZZZ_RealisticEconomy\src\build.ps1
```

The scripts use the .NET Framework C# compiler (C# 5) that ships with Windows. They reference the game's own
DLLs. The game locks plugin DLLs while it is running: close it before building, or pass an output path
(`build.ps1 <path to .dll>`) and copy the DLL in after the game has closed.

## Tools

- **`tools/gen_recipes.py <dump dir> <plugins\ZZZ_RealisticEconomy dir> <VanillaValues.cs path>`** regenerates three
  files from Teddit's dump (`plugins/3830119104/dump`):
  - `facilities.yaml` (recipes by facility type, worker counts from `WORKERS`, build times from `BUILD_DAYS`,
    mass overrides from `MASS`, then the hand-written satellite entries of its `EXTRA` block);
  - `resources.yaml` (real prices);
  - `ZZZ_RealisticEconomy/src/VanillaValues.cs` (vanilla build values).

  It rewrites the first two files whole, so a change to them goes into the script. The dump must hold vanilla
  values of this game version. The script checks six known recipes, a module's build time and the Sparrow's
  materials (`VANILLA_CHECK`) and stops without writing anything if they differ. Realistic Economy's build
  rules multiply times and rocket materials before Teddit dumps, even on the first load: for a vanilla dump,
  launch once with `[Production] BuildTimeScale` and `BuildMaterialScale` at 1 (or without the plugin).
- **`tools/ship_variants.py`** (no arguments) holds Realistic Holds' variant rules and values: it writes
  `plugins/RealisticHolds/spacecraft.yaml` (vanilla scale) and the generated section of
  `plugins/ZZZ_RealisticSpacecraft/spacecraft.yaml` (realism), and prints the `[Ships] Holds` tables (plugin default and
  realism cfg), the existing ship IDs' values to edit by hand, the README tables and the variants' economy values.
- **`tools/patch_economy_cfg.py <cfg path>`** writes the economy config values hard-coded in it (MoneyScale,
  and each rocket's build cost and per-flight fee). BepInEx keeps old values in an existing config when the
  defaults change.
- **`tools/workshop_stage.ps1 [-Mod RealisticHolds|RealisticStorage|UpkeepTooltips|all] [-Unstage]`** prepares the
  Workshop uploads (game closed): it builds each mod into `plugins\Workshop_<Mod>\` with only what players need (DLL,
  Teddit data, `preview.png`, a README.txt from `workshop\description.txt`), puts the full Workshop text into the staged
  `teddit.json` (Teddit's uploader sends title, description, preview and tags from it on every upload), and switches
  the dev copy off. `-Unstage` saves the Workshop ID back into the dev `teddit.json` (Upkeep Tooltips: into
  `workshop\workshop_id.txt`), switches the staged copy off and the dev copy on. Upload from Teddit's mod list
  (TEDDIT in the main menu) between the two. Each mod's `workshop\` folder holds its Steam text (`description.txt`,
  the master copy), screenshots and preview. The release steps and tags: CLAUDE.md, "Workshop releases".
- **`tools/workshop_preview.ps1 -Mod <folder> -Title <name> -Tagline <text> -Shots <a.png,b.png>`** draws three
  1024 px Workshop preview layouts (A, B, C) and a review sheet from screenshots in `plugins\<folder>\workshop\`
  (System.Drawing, no Python needed). Copy the chosen one to `preview.png`. Realistic Holds' options are drawn by
  `tools/icons/workshop_holds.py` instead (Pillow; the crossed-out Crew Compartment, extracted with `extract.py`).
- **`tools/game_version.py`** prints the installed game version, Steam build, branch and install date, to
  compare with the table in CLAUDE.md ("Game version").
- **`tools/inspect_il.ps1`** reads the game's code (Assembly-CSharp) through Mono.Cecil. Modes (`-Mode`):
  `search` and `strings` (`-Pattern`), `type` (`-TypeName`, the full name), `method` (`-TypeName`,
  `-MethodName` as a pattern), `callers` (`-Pattern`). `-Assembly <dll>` reads another DLL instead, e.g. Teddit's.
- **`tools/icons/`** draws icons in the game's style (silver bodies at 45°, grid solar panels, blue glow) for
  items that have no picture of their own. Needs Python with Pillow (`pip install Pillow`, in a venv).
  `python draw.py [name ...]` writes 128 px PNGs to `out/` (one function per option in `draw.py`, toolkit in
  `iconlib.py`). `python board.py <png> [name ...]` builds a review sheet that shows the current icon beside
  the options; it reads the vanilla sprites from `vanilla/`: `python extract.py ..\..\..\Solar Expanse_Data\sharedassets0.assets iris,centaur vanilla` (needs UnityPy too).
  The chosen PNGs live in each mod's `icons/` folder and are set with Teddit's `icon:` field.
  `python variant_badges.py` builds the ship-variant icons (base ship icon + a role badge at `POSITION`:
  the crew resource's human, the fuel resource's drop, the tooltip's cargo cube) and their boards
  (`boards/variants_*.png`); `python variant_badges.py topmiddle|topright|middle|topleft` writes one position to
  `out/variants_<position>/`, `python variant_badges.py positions` a board with every position side by side; it needs `solar_expanse_icons_18`, `solar_expanse_icons_5`, `capacity` and the ship
  icons in `vanilla/` (`extract.py`).
