# CLAUDE.md

Realism mods for **Solar Expanse** (Unity 2022.3, Mono) built on BepInEx 5.4 + HarmonyX and the Teddit data-mod
framework (Workshop item `plugins/3830119104`, v1.14.9). The goal is full realism while the game stays
balanced.

The git repo root is the game's `BepInEx` folder. `.gitignore` tracks only our own mods; `README.md` has the
folder table. **Each mod folder's README is the record of what changed and why.** Read it before changing a
mod, and update it (with the real-world reasoning) in the same change.

| Folder | Kind |
|---|---|
| `plugins/RealisticEconomy/` | Plugin + Teddit data: rocket prices, per-flight fees, MoneyScale, funding, purchasing power (`BUDGETS.md` holds the reference budget table), build rules (`BuildRules.cs`) and ship recipes (`Production.cs`); YAML: prices, facility recipes, workers, build times, satellites, starting placements and staff (`DATA.md`) |
| `plugins/RealisticSpacecraft/` | Plugin + Teddit data: engines, research bonus caps, unlock reconciliation, early creation of the new ships and research, crew mass and supplies; YAML: launch vehicles, spacecraft, ship research (`DATA.md`) |
| `plugins/RealisticTechs/` | Plugin + Teddit data "Realistic Techs" (formerly Starting Tech Rules, folder SolexOnlyReusables): starting tech, facility locks, tech-tree changes and icons, starting assets and supplies (`EarthStart.cs`), station rules; YAML: Launch Vehicles tree, tech gating, satellite research (`DATA.md`) |
| `plugins/ResultOnlyContracts/` | Plugin, stands alone: contracts keep only their end-result objectives (`ContractObjectives.cs`), contract-chain rules (`ContractRules.cs`), cyclical missions from the start (`CyclicalMissions.cs`) |
| `plugins/LaunchRules/` | Plugin, stands alone: launch rules, our rewrite of the Launch Fix mod |
| `plugins/CyclicalModuleDelivery/` | Plugin, stands alone: module delivery on cyclical missions |
| `plugins/DebugAgency/` | Plugin, stands alone: the Debug Agency test company |
| `plugins/RealisticStorage/` | Plugin + Teddit data: storage capacity per location (buildings, parked ship holds and tanks), hard cap, production stop (`Storage.cs`, `HardCap.cs`), starting storage (`StartStorage.cs`); YAML: the storage buildings (research in Realistic Techs) |
| `plugins/UpkeepTooltips/` | Plugin, stands alone: an "Upkeep" row in facility, module, spacecraft and launch vehicle tooltips |
| `shared/` | `LeaveFix.cs`, compiled into each plugin that needs it (listed in its `build.ps1`) |
| `config/*.cfg` | Our plugins' configs (tracked) |
| `tools/` | `gen_recipes.py`, `patch_economy_cfg.py`, `inspect_il.ps1`, `game_version.py`, `icons/` (icon drawing; usage in README.md) |

Game names: Solex = SpaceX; Falcon and Eagle are the reusable rockets (`id_Rocket_RocketType3`/`4`, Eagle =
Super Heavy), Stratos = Starship. The companies are Solex, NASA, ESA, CNSA, Roscosmos and the World Government.

## Game version (check first)

The mods are built against this version (the user plays the open beta branch):

| | |
|---|---|
| Version | `0.26.12.2.15 BETA` |
| Steam build | `27091798` |
| Branch | selected `open_beta`; Steam's manifest says `experimental` is the one installed |
| Installed | 2026-12-05 22:10 |

**Before answering any request, run `python tools/game_version.py`** (it reads the version string from
`Solar Expanse_Data\globalgamemanagers` and the build, branch and date from Steam's
`steamapps\appmanifest_1369700.acf`) and compare with this table. **If anything changed, tell the user first**,
before doing the request: a game update can move or rename the game methods our patches target, change vanilla
values (the Teddit dump, `gen_recipes.py`'s `VANILLA_CHECK`) and the start saves. Update this table once the
user has seen it.

## Build and install

- Build: `powershell -ExecutionPolicy Bypass -File plugins\<Plugin>\src\build.ps1 [output path]`. It uses the .NET Framework
  `csc` that ships with Windows, so **C# 5 only**: no `$"..."`, `?.`, `nameof`, `=>` members, `out var`.
- The game locks plugin DLLs while it runs. Check `Get-Process "Solar Expanse"` first. If it is running,
  build with an output path in the scratchpad, then install with a background job:
  `Wait-Process -Id <pid>; Start-Sleep 3; Copy-Item <dll> plugins\<Plugin>\`. Another session may already
  have such a job waiting; sequence installs instead of racing them.
- DLLs are not tracked. YAML changes need no build; Teddit reads them on each game load.

## Testing

There are no automated tests; the user tests in game and reports back. When asking them to test, say what to
look for in the logs:

- `BepInEx\LogOutput.log`: our plugins and Teddit. Every plugin logs what it applied.
- `%USERPROFILE%\AppData\LocalLow\SpaceOps\Solar Expanse\Player.log`: Unity exceptions. Exceptions thrown in
  game code (e.g. from a broken UI patch) appear only here.

## Reading the game

- Game code: `tools\inspect_il.ps1 -Mode search|type|method|strings|callers` (Mono.Cecil from `core\`).
  Do not download or run external decompilers; the permission classifier blocked `ilspycmd`.
- Vanilla data and IDs: Teddit's dump, `plugins\3830119104\dump\*.yaml`. Teddit rewrites it on every load: it
  holds vanilla values only after the first load of a game session, and our modded values after later loads.
  The dump files present since the Teddit update of 2026-12-09 do not match this game version (crew compartments,
  carbon and hydrogen plants differ from `sharedassets0.assets`), and Realistic Economy's build rules multiply
  build times and rocket materials before Teddit dumps, even on a session's first load. `gen_recipes.py` checks
  known vanilla values (`VANILLA_CHECK`) and writes nothing if the dump differs. For a vanilla dump, launch once
  with `[Production] BuildTimeScale` and `BuildMaterialScale` at 1.
- Teddit's own code: `tools\inspect_il.ps1 -Assembly plugins830119104\Teddit.dll`. Its
  `gameplay_patches.yaml` already makes construction equipment work at its staff and power share.
- Serialized values missing from the dump (e.g. `FacilityBaseDescriptor.isLocked`) can be parsed from
  `..\Solar Expanse_Data\sharedassets0.assets`.

## Gotchas

- **The game never calls a plugin's `Update()`.** For periodic work, Harmony-postfix
  `Manager.ObjectInfoManager.Update` and throttle with a timer.
- **Patching a method that has try/catch changes where its blocks exit.** HarmonyX does not write a `leave`
  that stands at the edge of an exception block (any patch triggers this, a prefix too); its own generated
  `leave` goes to the instruction right after the block. Code the original skipped then runs:
  `ObjectInfoData.AddResourcesAndModules` gave every delivered module back to the origin as well (duplicates),
  `Contract.GiveRewards` ran its second reward loop after the first. `shared/LeaveFix.cs` (compiled into
  Realistic Economy, Realistic Spacecraft, Launch Rules, Cyclical Module Delivery and Upkeep Tooltips, applied to every method
  each of them patches) restores the original exits and logs "Leave fix: N patched method(s)". A plugin
  without it (Realistic Techs, Result-Only Contracts, Debug Agency) must not patch a method where a block's
  last `leave` points anywhere but right behind the block: check with `inspect_il.ps1`, or add the file to
  that plugin's `build.ps1` and call `SolarExpanseShared.LeaveFix.Apply(harmony, Log)` after patching.
- **Teddit applies YAML late.** It patches in its own `ObjectInfoManager.Update` postfix on each load. On the
  first load after launching the game that is after companies have loaded and after the new-game start save
  was edited. Anything that must hold at the start (research prerequisites, unlocks) needs plugin-side code
  too, kept in step with the YAML (e.g. `[TechTree] Requirements` vs `research.yaml`).
- **Research unlocks apply only when a research completes.** Companies that finished it earlier (start
  saves, old saves) never get new unlocks, so plugins grant them on load: RealisticSpacecraft for ships,
  RealisticTechs for facilities.
- **Teddit data lives in the plugin folders.** Teddit loads every folder under `plugins\` that has a
  `teddit.json` as a mod (then `plugins\TedditMods\*`), in alphabetical order: Realistic Economy (prices,
  facilities, start files), Realistic Spacecraft (launch vehicles, spacecraft, ship research), Realistic Techs
  (tech tree, gating). Each folder's files are applied in turn (resources, companies, facilities, spacecraft,
  launch vehicles, research, ...), and only after all folders are `facility_placements.yaml` and
  `starting_resources.yaml` applied. So a research can unlock a facility created by a folder before it, not
  after it.
- **Teddit creates new facilities in file order** and resolves `facilityOrModuleToInstall` while creating the
  module: list a new orbit facility before the module that installs it, or the module deploys nothing (Teddit
  logs "unknown facility ... in facilityOrModuleToInstall").
- **Research Teddit creates has a main unlock whose item ID is null** (Unity-loaded data never has null strings).
  Game code that reads unlock IDs without a null check throws on it; RealisticTechs `ResearchUnlockFix.cs` blanks
  them (it was crashing the AI's ship search). Expect the same from other objects Teddit makes with `CreateInstance`.
- **Teddit's facility `isLocked` only works on facilities Teddit creates.** RealisticTechs sets the flag
  at runtime for existing ones.
- **New-game start dates are pre-built saves.** Edits to them hook
  `GameManager.EndGameToStartLoadFromFileAndModifySaveGameData`.
- **The research window layout is baked into the scene**, not built from data. Moving a branch root needs
  the `TreeUi` rebuild in RealisticTechs. Unity skips `OnDestroy` on objects that were never active, so
  call the element's `OnDeInit` before destroying it, or stale event handlers break clicking in the tree.
- **Format every money amount the mod makes large.** Vanilla prints many amounts as raw integers
  ("$1541666666"), which was fine at vanilla's scale. Whenever a change adds or enlarges an amount, check
  every place the UI shows it and use the game's short format ("$1.54B"): `Econ.FormatMoney` /
  `MyExtensions.ToPostfixString`. Existing fixes are listed under "UI fixes included" in the
  RealisticEconomy README.
- **Company IDs are the short names** (`NASA`, `Solex`, `CNSA`, `ESA`, `Roscosmos`, `WorldGovernment`).
  `id_company_NASA` in Teddit's dump is only the asset's name; `Company.ID` never returns it.
- **Teddit cannot add companies.** Its `companies.yaml` documents `new_companies`, but the DLL has no code
  for it. A company is a `CompanyDefinition`, an object in the game scene, an entry in the new-game screen's
  list and an entry in each start save; `DebugAgency/src/DebugAgency.cs` builds all four from a donor.
- **The new-game company screen lists each company's bonuses** (RealisticEconomy `[CompanyScreen]`). The
  amounts are computed, but the lines about other mods (starting research, assemblies, Solex's build bonus) are
  text in the config: update them when a company's start or bonuses change.
- **BepInEx cfg files keep old values when a default changes.** Edit the cfg in `config/` as well
  (`tools/patch_economy_cfg.py` for the economy).
- `config/local.solarexpanse.realisticeconomy.cfg`: the plugin switches `ScaleMoneyOfNextLoadedSave` to
  `false` itself after converting a save. That diff is runtime state; leave it out of commits.

## Design decisions (the user's)

- **Economy ("option C"):** real resource prices (He-3 capped at $20M/t) and real rocket prices. Every other
  money amount is multiplied by MoneyScale = 2000. The user's rule: if launches cost x times more on average,
  multiply every other money amount by x.
- **World market:** the World Government's offers on Earth stand for the world economy and must barely react
  to the player. Offers are a share of real world production, never run out, and a trade moves the price in
  proportion to world production (RealisticEconomy `[Market]`, `src/Market.cs`; table in its README).
- **Vehicle production:** every launch vehicle and spacecraft costs 4 × its listed (real) price, needs 4 × its
  recipe's materials and takes 4 × the vanilla time to build. Improved Stack Assembly halves all of that, and Solex
  halves it again, so only Solex with that research pays real prices. Total price factor: RealisticEconomy
  `VehicleBuildCostScale`; the rest: RealisticEconomy `[Production]`. Reuse turnaround follows build time
  (× 4 too). Per-flight fees follow the same ×4, ÷2, ÷2. YAML and config recipes hold the amounts before the factor.
  Space modules (station modules, crew compartments, probes, satellites...) follow the build-time part only
  (`ModuleBuildRules`); their price and materials are not scaled.
- **Build times are real construction times** at the size the game gives each item (Realistic Economy `DATA.md`,
  "Build times"; `BUILD_DAYS` in `tools/gen_recipes.py`). Facilities: the time everyone waits. Vehicles and
  modules: the base time = Solex with Improved Stack Assembly. Ships with a completed hull ignore
  `timeToBuildInDays`: their times are RealisticEconomy `[Production] ShipBuildDays`.
- **Budgets follow the user's 2020 tables** (`plugins/RealisticEconomy/BUDGETS.md`, the reference for any
  rebalance, with the decisions taken and the alternatives rejected). Funding = only what the game models: the
  research fee, then at market rates exploration, infrastructure, stations, launch, and satellite production for
  Solex only (NASA 15.7, CNSA 5.5, Roscosmos 4.5, ESA 3.95, Solex 2.2 $B a year). Probes and space telescopes cost $500M.
- **Purchasing power, half effect:** the non-American agencies pay their money costs divided by the midpoint
  between 1 and their PPP factor (Roscosmos 1.75, CNSA 1.35, ESA 1.1; RealisticEconomy `[PPP]`). Not reduced: the
  research fee and market purchases. Contract rewards and satellite, data-centre and colonist income are divided
  by the same factor (a company works for its own country first); funding and market sales are unchanged.
- **Service satellites:** each unit is one full launch of one rocket: navigation 10 t (Sparrow), Earth observation
  and the space telescope 25 t (Hawk), communication 20 t (Falcon), orbital data centre 300 t (Eagle). Observation
  and navigation come with Space Telescopes, which the agencies start with and Solex does not (it still gets First
  Orbit's telescope, now with a Hawk); data centres with Orbital Data Centres, a new research after Communication
  Satellites (created by Teddit). They earn around
  Earth and every body of 400 km radius or more (not asteroids or small moons), with diminishing returns towards a
  ceiling tied to the people there: 3 units of each kind pay where nobody lives, one more per 2,000 people, capped at
  Earth's market; communication satellites add relay fees away from Earth (RealisticEconomy `[SatelliteMarkets]`,
  `[ObservationSats]`, `[NavigationSats]`, `[DataCenters]`). The
  agencies start with their countries' 2020 navigation and observation satellites (GPS, Galileo, BeiDou-3, GLONASS
  and imaging fleets; `facility_placements.yaml`), Solex with 2 Starlink units; nobody with a data centre.
- **Research:** two inputs per company, its real R&D budget (the research fee) and its research output per
  dollar; Solex is the reference. Speed = fee × efficiency relative to Solex (Solex 100 % = the game's speed, NASA
  120 %, CNSA 49 %, ESA 30 %, Roscosmos 24 %). A lab adds +3 points for everyone, one per body, none at the start;
  a less efficient company needs a bigger lab (staff, build cost × Solex 1 … Roscosmos 10), whose upkeep is what 3
  points cost in its own research. Labs on more bodies are how slow agencies catch up (RealisticEconomy `[Research]`).
- **One Eagle launch is one Starship launch** (300 t, 4,600 t of propellant, $18M fee): Stratos reaches orbit
  nearly empty and refuels at a low-orbit station stocked by tanker flights (nine launches for a full ship).
  AI companies cannot plan tanker flights, so for them Eagle is the whole campaign in one launch (1,500 t,
  45,000 t, one fee; Launch Rules `[LaunchRules] AiCampaignLaunchers`, set in the tracked cfg: its default is empty). No other rocket has such a rule.
- **Starting Vehicle Assemblies** follow each organisation's rockets in parallel production in 2020 (same
  table): Solex 12, NASA 11 (with its contractors ULA and Northrop Grumman), Roscosmos 11, CNSA 15, ESA 12, with
  the staff and power to run them (`facility_placements.yaml`, `starting_resources.yaml`).
- **Starting housing:** every company starts with enough Habitats on Earth for its whole staff, and the solar
  arrays to power them (same two files, to be changed together). Housing earns nothing on Earth: the game's
  colonist income factor is 0 for Earth and 1 for every other body.
- **Hidden vanilla content stays hidden:** facilities locked in vanilla with nothing unlocking them ("_big"
  bases, single-resource mining modules, release stations, Earth He-3 and fissile facilities, ground probe).
- **Every new element gets its own icon:** no borrowed vanilla picture (`iconRef`) for a new ship, facility,
  module or research that is a different thing. Draw 3 options in the game's style with `tools/icons/`
  (README.md), show them beside the current icon on a review sheet (`board.py`), and let the user choose. Then
  put the chosen PNG in the mod's `icons/` folder and set Teddit's `icon:` field. A module shares its
  facility's icon, as in vanilla; a ship research shows its ship's picture (`[TechTree] BorrowIcons`).
- **Keep out:** Kestrel and Albatross (unused cut content). The refinery recipe stays vanilla (the user
  reverted the hydrolox fix).
- **Tech gating:** facilities nobody had in 2020 are locked behind research. The mapping lives in
  `research.yaml` and the RealisticTechs README. Modular Microgravity Infrastructure is the Colonization
  root. The agencies start with it, and NASA, CNSA and Roscosmos with a station core in Earth orbit (ESA has
  none: Columbus is a module on the US segment); Solex has neither. Ground mines,
  extractors, the vehicle assembly and Construction Equipment are **not** gated (the user reverted that):
  their realistic staff and costs are the early-game brake. Every company starts with ten Construction
  Equipment on Earth; nothing can be built on a body without one.
- **Carbon power and supplies:** the Carbon Power Plant needs no research. Starting power on Earth stays
  the start saves' Solar Arrays: a carbon plant for every company was tried and reverted (the user's
  decision; it burns fuel every day, which the AI does not manage). The player starts with a year of
  supplies for its staff on Earth (`RealisticTechs/src/EarthStart.cs`).
- **Colonist income follows the number of people at a location:** the first pay as tourists ($35,000 a day, the
  ISS stay price), with tourism levelling off at $5B a year per company and location, and everyone also pays $35 a
  day (US rent, utilities and consumables), which is what a large colony earns. No employment effect (rejected).
  A person costs $5,000 (recruitment only). RealisticEconomy `[Colonists]`, `src/Colonists.cs`.
- **Supplies:** a person in a habitat consumes 10 kg a day (vanilla 0.45); people without habitat room and
  ship crews are scaled by the same factor (RealisticSpacecraft `[Crew] ColonistSupplyKgPerDay`).
- **Falcon and Eagle are separate research:** Reusable Launch Vehicles (Falcon), then Superheavy Launch
  (`research_lv_main2`, Eagle). Solex starts with the first only. Superheavy Launch gates the rest of the
  reusable line (Improved Reusable Rockets, Modular Rocket Construction, and so Condor).

- **Storage limits (Realistic Storage):** a location holds only what the company's buildings there and its parked
  ships can hold, per class (fluids, bulk, goods; ship holds take any class, ship propellant tanks fluids). Hard
  cap (soft cap tried and dropped): increases are cut to the room; purchases are limited to the room (never paid
  for what is not stored); payload-container flights to a place without room are refused (greyed-out button with a
  tooltip); a flight that takes a needed hold away and scrapping needed storage ask for confirmation in a Yes/No
  pop-up that lists the resources that will be deleted; what still ends up without storage is deleted. A ship with a planned flight no
  longer counts. Full storage stops production (mines skip the resource, factories run only as far as their outputs
  fit). Player only; no AI code is touched. No exception for Earth: starting storage buildings are placed after
  each load for whatever overflows, measured, not configured. Storage buildings in three sizes per kind (surface
  fluids/bulk/goods, orbital fluids/cargo, station modules); small = kits that deploy where delivered, large much
  cheaper per tonne. Ground storage needs no research. Orbital and station storage: small with Modular
  Microgravity Infrastructure, medium with Orbital Construction (new; also orbital construction, fuel production
  and the station construction module; takes Spin-Grav Habitation's place under the station tech), large with
  Expanded Orbital Storage (new, after Orbital Construction).
- **Contracts ask for the end result, not the way:** objectives that prescribe research, a vehicle to build or
  equipment to deliver first are removed (Lunar Landing keeps "crew to Luna" and "crew back to Earth"). Table
  and exceptions in the ResultOnlyContracts README; its own plugin (the user's decision), `src/ContractObjectives.cs`.

## Git

- Remote `origin` is the GitHub backup (`Bluedich/solar-expanse-realism-overall`). Branch off `main` for new work, and commit and push only when asked.
- Several Claude sessions may work in this tree at once. Check `git status` and `git log` before committing,
  and stage only your own files.
- A new top-level file or a new mod folder needs a `!` rule in `.gitignore`.
