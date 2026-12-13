# Plan: crew seats, cargo holds by class, ship variants

Status: **design agreed, not implemented** (design sessions of 2026-12-13). This file is the brief for the session
that implements it. Read CLAUDE.md first, then this whole file. When a phase is done, move what it built into the
relevant README (this folder's README for the standalone mod, the RealisticSpacecraft README/DATA.md for the
ships) and shorten this plan accordingly.

Game version at design time: `0.26.12.2.15 BETA`, build `27091798`. Every game method named here was read with
`tools\inspect_il.ps1` in that version; re-check them if the version changed.

## 1. Goal

1. **No crew compartments for the player.** Every ship has a number of **crew seats** instead.
2. **Separate holds.** A ship's payload capacity is split into **crew seats, liquid, bulk and cargo**, matching
   Realistic Storage's classes: liquid = Fluids, bulk = Bulk, cargo = Goods **plus all modules** (station parts,
   satellites, kits).
3. **Ship variants.** Crew (Liner), Tanker, Freighter and Mixed variants, each with realistic dry mass.
4. **Capsule researches give seats.** They raise crew seats instead of improving compartments.

## 2. Decisions taken (the user's)

- **Architecture.**
  - The base functionality is a **standalone, vanilla-compatible mod**: a plugin **plus its own Teddit data**.
    The user doesn't count the Teddit dependency against "standalone" (2026-12-13). Name **"Realistic Holds"**,
    folder `plugins/RealisticHolds/` (the user's choice).
  - **The realism mods load last:** their folders get a `ZZZ_` prefix (the user's decision: they are the heaviest
    mods, so they belong at the end of the load order). See "Load order" in section 4.
  - Installed alone (with Teddit), it changes the game: vanilla ships get seats and holds, compartments disappear
    for the player, and **the vanilla ships get their variants** (Liner, Tanker, Freighter, Mixed), at
    vanilla-scale values.
  - The realism pack only overrides: Realistic Spacecraft sets realistic dry masses, capacities and tanks on Ship
    Holds' variants, and adds the variants of its own ships (Hestia, Artemis, Centaur).
- **AI.**
  - The AI keeps the old compartments and treats a ship as one general hold.
  - Goal: **as little coupling with AI code as possible**. Do not patch the AI's flight planning.
  - The user accepts the resulting AI advantages: crew to orbit on a bare rocket, crew size set by the
    compartment rather than seats, AI ships carrying the crew mass twice.
- **Capacities.** Real-world crew capacities. Every hold capacity is a **whole number of tonnes**: the planner
  can't load fractions.
- **Rocket-only flights.** The rocket-only "orbital payload container" (`spacecraft_capsule`, used for every flight
  between a body and its own orbit) carries **0 crew for the player**. Crew needs a capsule (Hestia).
- **Out of scope.** Ships designed in orbit from a hull: not implemented in the game.
- **Dry mass.** Each variant's dry mass = base structure + the equipment of its holds, with **scale economies**:
  a bigger hold of the same kind is lighter per tonne or per seat (section 6).
- **Supplies.**
  - Keep the game's per-ship **life-support tank** mechanism, beside supplies carried as cargo.
  - Keep the vanilla leniency: no deaths aboard, short trips need no supplies, cyclical trips may leave short.
  - Liner tanks are sized on reference trip lengths (section 6).
  - **The tank grows with the seat bonus**, so the reference trip stays covered.
- **Research.** Crewed Flight, Improved Capsule Construction and STO Transports raise crew seats (section 7).
- **Icons.**
  - Variants reuse the base ship's icon with a role badge in the top-left corner: style "C", a bare glyph with a
    dark outline.
  - The glyphs are the game's own sprites: the crew resource's orange human (`solar_expanse_icons_18`) for
    Liner, the fuel resource's purple drop (`solar_expanse_icons_5`) for Tanker, and the white cube of the
    tooltip's "Cargo Capacity" row (`capacity`) for Freighter. The user chose white over green and cyan.
  - Mixed has no badge.
  - This replaces CLAUDE.md's "draw 3 options" rule **for variants only**.
  - Generator: `tools/icons/variant_badges.py`; finished PNGs in `tools/icons/out/variant_<ship>_<role>.png`.
- **Hermes is not AI only.** `plugins/RealisticSpacecraft/DATA.md` (line ~123) and `spacecraft.yaml`
  (`spacecraft_electric_small` comment) wrongly say so: fix both.

## 3. How the game works (findings)

### Crew

- **Crew always rides in a compartment.** A compartment is a cargo item (`Cargo`) with `crew = true` and
  `crewValue = n`. The module's `specialAbilityFacilityNew` has `CrewTransport` (8192), and its
  `specialAbilityParameter` is the capacity (Type-S 5, Type-M 20, Type-L 100). `CrewCapacity` (8) is the habitat
  ability, not compartments.
- **Crew counting:** `CargoAll.HowMuchCrew()` sums `crewValue` over `listCargo` and `listCargoToOrbit`. About 45
  methods read crew this way, and about 40 check `CrewTransport`.
- **Planner window:**
  - The crew slider exists only on a compartment's row: `ResorceRow` (`SetData`, `SliderCrewChange`,
    `ModuleDropDownOnonValueChange`, `RefreshModuleOptions`).
  - Cargo rows: `PMTabCargo` (`CreateCargo`, `AddCargo`, `AddCargoOrbit`, `OnWasAddFacility`,
    `ShowCustomToolTip`), `ResourcesList.OnClickMultiAdd` / `OnClickAddCargo*`.
  - Module choices: `ObjectInfo.GetAvailableModulesForCargo` / `GetCountAvailableModulesForCargo`.
  - Checks: `PMMissionParameter.CheckCargo`, `CheckCargoA`, `CheckLV`.
  - A ship with life support 0 may not carry crew (`ObjectInfo.PopUpWindowCrewNotAllowOnSC`).
- **Launch:** `Spacecraft.Launch` takes the crew from the base. A compartment bound to a real unit
  (`Cargo.SourceModule`) leaves stock.
- **Arrival:** `ObjectInfoData.AddResourcesAndModules` adds the crew to the destination's population, then
  deposits the compartment there as a module in stock. This method is **already patched** by Cyclical Module
  Delivery, and the leave fix (`shared/LeaveFix.cs`) must stay applied. Read the CLAUDE.md gotcha about
  try/catch exits before touching it. Return legs: `Spacecraft.GiveResourcesAtoBtoC`.
- **Mass:** `Cargo.get_cargoMass` = module mass + crew count. Realistic Spacecraft patches the crew term to 0.1 t
  per person (`[Crew] MassPerPersonTonnes`).
- **Population:** `ObjectInfoData.GetPopulationHabitats` also counts crew aboard ships.
- **Contracts:**
  - The "crew to Luna" and "crew to Mars" objectives are `objectiveType: Deliver`,
    `productItem: module_crew_compartment`, `checkCrewInCargoMustBe: true`. The check
    (`CompanyObjectiveData.SpacecraftOnRocketLand`) compares the cargo's `moduleData` with the product item, then
    `HowMuchCrew`.
  - "N crew at X" objectives (`resourceTypeType: crew`) read the destination's `CurrentCrew` and work unchanged.
  - Where in the dump (`plugins/3830119104/dump/contracts.yaml`): `contract_tutorial_moonlanding` (Lunar
    Landing: two Deliver objectives, plus `rewardsStartContract: GiveObject module_crew_compartment`); the
    Humans on Mars entry (around line 1074, Deliver to `MARS`); `contract_tutorial_moonlandingMultiModuleDeliverTest`
    (a test contract).

### Cyclical missions

- **A route stores module types.** `CycleMissionsData.cargoAllStart` / `cargoAllEnd`. Each trip gets a stand-in
  compartment: `ObjectInfoData.CreatedCargoToTakeNormal` builds a `Cargo` from the descriptor with
  `crewValue = specialAbilityParameter`, capped by the crew available.
- **Dead code:** `CycleMissionsData.CargoCrew` always returns 0, so its branch in
  `SpaceCraftCyclicalMissionController.TryPlanCycleMission` never runs.
- **Scheduling takes the compartment out of the base** (see `plugins/CyclicalModuleDelivery/README.md`).
- **Cyclical Module Delivery** tells crew compartments from freight by `CrewTransport`. A cabin that has that
  ability takes the crew path automatically.
- **Only the player** makes cyclical missions.

### AI (read only, do not patch)

- **Between a body and its own orbit:** `CompanyBehaviour.FindSuitableSpacecraftForFlight` always uses
  `ShipManager.GetLowOrbitContainer` (`spacecraft_capsule`).
- **Elsewhere:** the AI picks one of its parked ships with `CargoCapacity` ≥ compartment mass × count + crew and
  enough fuel, shortest `TimeToBuildInDays` first. Otherwise it builds the quickest unlocked type that fits. The
  selection never checks life support, so no specific ship is needed.
- **Compartment handling:** the AI looks for a compartment in stock and binds it with `SourceModule` in
  `FlightPriorityGate.PreSetupCargo` / `SetupCargo` / `TryToPartitionCargo`, `FindSuitableLaunchVehicleForFlight`
  and `FlightOrDelivery.PlanMission`. It builds compartments in `DeliverBuildingPriorityGate`.
  `CompanyAIConfig.includeUnlockableCrewCompartments` exists.
- **Consequences:**
  - The AI needs the compartments to stay **buildable and unlocked for AI companies**. Keep the research
    unlock actions, and hide the modules from the player only.
  - Ship variants: the AI sees only the total `CargoCapacity`. To stop it picking a Tanker or Freighter for crew,
    keep those out of its choices with a blocklist ("AI never builds or uses these types"). That filter goes
    outside the AI's planning code, e.g. in the unlock or "can build" check for AI companies only.

### Supplies

- **Two pools:**

  | | Ship's tank (planner slider) | Supplies as cargo (`id_resource_supply`) |
  |---|---|---|
  | Where | `CargoAll.cargoFuel.lifeSupportValue`, life-support units | cargo hold |
  | Limit | `SpacecraftType.GetMAXLifeSupport(company)` = `maxLifeSupport` × bonus 14 (global) × bonus 14 (per ship), × number of ships | cargo room |
  | Source | the base's supply stock, keeping a small reserve (`PMLifeSupport.SetData`) | the base's stock |
  | Mass | none in vanilla; Launch Rules `SupplyMassInFuel` counts it in the payload check and fuel | normal |
  | Use | first | only the shortfall, on arrival (`Spacecraft.GiveResourcesWhenLand` → `CargoAll.RemoveLifeSupportFromCargoSupply`) |
  | After arrival | **stays in the ship's tank**, reused next mission | the rest is unloaded like cargo |

- **The slider shows both pools.** Its minimum = the cargo supplies; `LifeValueSupportChange` stores
  slider − cargo supplies in the tank.
- **Units:** 1 t = 12.5 units (Realistic Spacecraft `SupplyScale` sets `supplyToLifeSupportMultiplayer`; the log
  says "Supplies: 1 t = 12.5 life-support units").
- **Consumption:** aboard, everyone uses 0.2 units = **16 kg per person per day**, on every ship
  (`Economic.GetLifeSupportMultiplayer(company, true)` = `lifeSupportMultiplayerShip` / bonus 25 / difficulty).
- **Remaining supplies** are computed, not decremented: tank − crew × days flown / multiplier
  (`Spacecraft.GetLifeSupportCurrentWhenFly`).
- **Launch check** (`PMMissionParameter.CheckCanLaunchLifeSupport`): the tank covers the trip, or tank + cargo
  supplies do, or the trip is shorter than `Economic.TimeTravelNotNeedSupplyToPlan`. Cyclical missions skip the
  check.
- **Cyclical supply top-up:** each trip loads the tank's shortfall as supply **cargo** from the origin's stock,
  limited by cargo room and stock (`CreatedCargoToTakeNormal`, `addSupply`).
- **No deaths aboard.** A shortfall on arrival only logs an error. Deaths happen only at locations
  (`ObjectInfoData.UpdateLifeSupport`, `killCrewAfterDays`).

## 4. Architecture

| Part | Where | What |
|---|---|---|
| Realistic Holds plugin (new) | `plugins/RealisticHolds/src/` | seats and hold classes per ship type; compartments hidden for the player; built-in cabins; planner limits per class; cyclical routes; contract objectives; seat and tank research bonuses; seats and holds for the vanilla ships and their variants; creating its variant types **before a save is read**; granting variant unlocks to companies that finished the base ship's research earlier; the AI blocklist for Tankers and Freighters. Compiles `shared/LeaveFix.cs`. |
| Realistic Holds Teddit data (new) | `plugins/RealisticHolds/teddit.json`, `spacecraft.yaml`, `research.yaml`, `icons/` | the variants of the **vanilla** ships (`cloneFrom`), at vanilla-scale values computed with section 6's rules from vanilla base values; their unlocks appended to the base ship's research (`replaceUnlocks: false`); their badge icons |
| Realistic Spacecraft | YAML + plugin | **overrides** the realistic values of Realistic Holds' variants (dry mass, fuel, cargo capacity, `maxLifeSupport`, build data); creates the variants of its own ships (Hestia, Artemis, Centaur), early like Hestia today; their unlocks and `[Unlocks] ExtraUnlocks`; their icons |
| Realistic Holds' cfg values for the realism pack | `config/hugos.solarexpanse.realisticholds.cfg` (tracked) | the realism pack's seats and holds per class, so the plugin needs no code link to Realistic Spacecraft |
| Realistic Storage | `src/Storage.cs` | a parked ship's hold counts for its own class only, when Realistic Holds is installed (read its table by reflection or from its cfg); otherwise any class, as today |
| Realistic Economy | `facilities.yaml`, `src/VanillaValues.cs`, `tools/gen_recipes.py` | prices and recipes of the variants (open question 3); compartments stay priced for the AI |
| Realistic Techs | research text | descriptions of the three capsule researches |

### Load order (Teddit)

- **Teddit has no load-order setting.** `teddit.json` holds only id, name, version, author, description and
  workshop fields. It loads every folder under `plugins\` with a `teddit.json` **in alphabetical order**, and a
  later folder overwrites the values an earlier one set.
- **The realism pack must load after Realistic Holds**, or Realistic Holds' vanilla-scale values would overwrite
  the realistic ones. Realistic Economy also has to load after it, to price the variants. `RealisticHolds` would
  sort between `RealisticEconomy` and `RealisticSpacecraft`.
- **The user's fix: rename the realism mods' folders with a `ZZZ_` prefix**, so they come last:
  `ZZZ_RealisticEconomy`, `ZZZ_RealisticSpacecraft`, `ZZZ_RealisticStorage`, `ZZZ_RealisticTechs` (the four
  folders with a `teddit.json`). The resulting order:
  1. `3838423477` (the Workshop mod "Realistic-ish planetary resources")
  2. `RealisticHolds`
  3. `ZZZ_RealisticEconomy` → `ZZZ_RealisticSpacecraft` → `ZZZ_RealisticStorage` → `ZZZ_RealisticTechs`
     (the same relative order as today)

  Teddit's own folder `3830119104` has no `teddit.json`.
- **This rename is phase 0** (section 8). It touches every reference to these folders.
- **Unlocks:** Realistic Spacecraft's `research.yaml` edits the same ship researches. Check that no entry uses
  `replaceUnlocks: true` on a research where Realistic Holds appended variant unlocks, or they're lost.
- **Plugin code runs in BepInEx order, not Teddit's.** Anything plugin-side that must win (e.g. creating types
  early) needs its own ordering. Give Realistic Spacecraft a `BepInDependency` on Realistic Holds (soft), or make the
  two plugins' early creation idempotent.
- **The first load of a session is the risky one.** Teddit applies YAML late there (see CLAUDE.md), so both
  plugins create their variant types before a save is read, as Realistic Spacecraft does for Hestia today.

### Built-in cabins (how seats work without touching the crew model)

- **One hidden cabin module per crew-capable ship type,** with a stable ID such as `cabin_<spacecraftTypeId>`:
  - created by Realistic Holds at runtime (clone `module_crew_compartment`'s `SpaceModuleDescriptor`, register it with
    the module list) **before any save is read**, because cyclical routes store module type IDs
  - mass 0 (the cabin's mass is in the ship's dry mass), `CrewTransport`, `specialAbilityParameter` = the ship's
    seats after research bonuses, locked and hidden from the build list
- **Why this works:** every place that reads crew (life support, crew mass, population, "crew back on Earth",
  cyclical stand-ins) keeps working, because crew still rides in a `CrewTransport` cargo item.
- **Planner:** when the player picks a ship with seats, add its cabin row automatically. It needs no stock unit
  and no `SourceModule`, one per ship, and the slider maximum = seats × number of ships. Hide real compartments
  from the player's module dropdown.
- **Launch:** nothing leaves stock for a cabin.
- **Arrival:** unload the crew as usual, but **do not deposit the cabin as a module**. It stays with the ship for
  the return leg. Order the patch carefully with Cyclical Module Delivery's patch on the same method.
- **Cyclical routes:**
  - Scheduling must not take a cabin from stock.
  - On load, remap routes that remember `module_crew_compartment` (or Type-M/L) to the ship's cabin. Keep the old
    descriptors so old saves load.
- **Rocket-only flights** (`spacecraft_capsule`): no cabin, so 0 seats for the player.
- **Contracts:** make Deliver objectives whose product item is a crew compartment, with `checkCrewInCargoMustBe`,
  accept any `CrewTransport` cargo with crew (one patch in `SpacecraftOnRocketLand`). Drop the tutorial's
  `GiveObject module_crew_compartment` reward for the player.
- **Old saves:** compartments already in the player's stock should be scrapped with a refund, or kept and left
  unusable. Open question 5.

### Holds by class (planner)

- **Per-class capacity** for every ship type: crew seats, liquid, bulk, cargo (t).
- **Every cargo row** counts against its class:
  - a resource by Realistic Storage's class lists (Realistic Holds needs its own copy with the same defaults, so it
    works alone)
  - modules count as cargo
  - supplies as cargo count as cargo (Goods)
- **Each class's free room limits that row's slider.** A ship type without an entry keeps one general hold
  (vanilla behaviour).
- **The tank** (`maxLifeSupport`) stays outside the four holds. Its mass already counts through Launch Rules.
- **Cyclical trips:** resources are cut back to each class's room. Cyclical Module Delivery already cuts resources
  after modules, so extend that logic per class.
- **Player only.** The AI ignores classes.

## 5. Ship variants (realism pack)

### Which ships get which variants

| Ship | Variants |
|---|---|
| Hestia | Liner, Freighter |
| Artemis | Liner, Tanker, Freighter |
| Centaur | Tanker, Freighter |
| Selene | Tanker, Freighter |
| Stratos, Hermes, Hecate, Prometheus, Hephaistos, Ariane, Cronos, Nike, Sirius, Zeus | Mixed, Liner, Tanker, Freighter |
| Iris, Perseus, Metis | one variant (no change) |

- **35 new ship types.**
  - In Realistic Holds: the variants of vanilla buildable ships (Stratos, Selene, Hermes, Hecate, Prometheus,
    Hephaistos, Ariane, Cronos, Nike, Sirius, Zeus), at vanilla-scale values. The realism pack overrides them.
  - In Realistic Spacecraft: Hestia's, Artemis's and Centaur's (Centaur can't be built in vanilla).
  - **Selene in vanilla:** Realistic Holds gives it Tanker and Freighter only, as in the realism pack. Confirm the
    vanilla variant sets with the user (open question 1).
- **The values below are the realism pack's.** Realistic Holds' vanilla-scale values are computed with the same
  rules (section 6) from vanilla dry masses and capacities (the "was" values in RealisticSpacecraft `DATA.md`;
  vanilla life support from `sharedassets0.assets`, since the Teddit dump holds modded values after the first
  load).
- **Existing ship IDs stay valid** (saves keep working):
  - big ships: the existing ID becomes the **Mixed** variant
  - Hestia → Liner, Artemis → Liner, Centaur → Freighter, Selene → Freighter
- **Research:** variants share their base ship's research. Add them to its `UnlockSpacecraftType` list, and to
  `[Unlocks] ExtraUnlocks` for companies that finished it earlier.
- **Uncrewed variants:** Tankers and Freighters have life support 0.
- **Engines and propellant tanks** are the same across a ship's variants.
- **Not covered yet:** Athena (`spacecraft_chem_extralarge`). Open question 2.

### Capacities and dry masses

Holds are given as crew / liquid / bulk / cargo, in seats and tonnes. "Tank" is `maxLifeSupport` in units.
Values are before research bonuses.

**Small ships**

| Ship | Variant | Holds | Tank | Dry |
|---|---|---|---|---|
| Hestia | Liner | 4 / – / – / 1 | 24 (1.9 t, 30 days for 4) | 9.1 t |
| | Freighter | – / 1 / – / 5 | 0 | 5.3 t |
| Artemis | Liner | 4 / – / – / 2 | 24 | 16.9 t |
| | Freighter | – / – / 10 / 20 | 0 | 14.3 t |
| | Tanker | – / 30 / – / – | 0 | 13.9 t |
| Centaur | Freighter | – / – / – / 4 | 0 (was 60) | 3.1 t |
| | Tanker | – / 4 / – / – | 0 | 3.1 t |
| Selene | Freighter | – / – / – / 5 | 0 | 6.9 t |
| | Tanker | – / 5 / – / – | 0 | 6.9 t |

Centaur's holds are 4 t: with 5 t, a full Centaur weighs 3.2 + 17 + 5 = 25.2 t, over the Hawk's 25 t.

**Big ships** (reference trip in days; the far-future ones are assumptions, see open question 4)

| Ship | Trip | Liner holds / tank / dry | Mixed holds / tank / dry | Tanker (liquid) / dry | Freighter (bulk / cargo) / dry |
|---|---|---|---|---|---|
| Stratos | 180 | 30 / – / – / 6 · 1,080 · 172 t | 3 / 42 / 42 / 56 · 108 · 137 t | 150 · 120 t | 50 / 100 · 121 t |
| Hermes | 270 | 15 / – / – / 3 · 810 · 181 t | 2 / 27 / 27 / 37 · 108 · 165 t | 100 · 150 t | 33 / 67 · 151 t |
| Hecate | 365 | 64 / – / – / 13 · 4,672 · 253 t | 6 / 139 / 139 / 185 · 438 · 177 t | 500 · 150 t | 167 / 333 · 153 t |
| Prometheus | 270 | 130 / – / – / 26 · 7,020 · 421 t | 13 / 222 / 222 / 296 · 702 · 260 t | 800 · 220 t | 267 / 533 · 224 t |
| Hephaistos | 120 | 404 / – / – / 81 · 9,696 · 907 t | 40 / 423 / 423 / 565 · 960 · 386 t | 1,500 · 300 t | 500 / 1,000 · 306 t |
| Ariane | 90 | 775 / – / – / 155 · 13,950 · 1,657 t | 78 / 709 / 709 / 946 · 1,404 · 650 t | 2,500 · 500 t | 833 / 1,667 · 508 t |
| Cronos | 120 | 269 / – / – / 54 · 6,456 · 1,906 t | 27 / 282 / 282 / 376 · 648 · 1,563 t | 1,000 · 1,500 t | 333 / 667 · 1,504 t |
| Nike | 90 | 1,551 / – / – / 310 · 27,918 · 2,913 t | 155 / 1,419 / 1,419 / 1,892 · 2,790 · 879 t | 5,000 · 600 t | 1,667 / 3,333 · 613 t |
| Sirius | 60 | 3,643 / – / – / 729 · 43,716 · 6,228 t | 364 / 2,863 / 2,863 / 3,816 · 4,368 · 1,413 t | 10,000 · 800 t | 3,333 / 6,667 · 821 t |
| Zeus | 30 | 8,825 / – / – / 1,765 · 52,950 · 14,648 t | 882 / 5,794 / 5,794 / 7,725 · 5,292 · 2,919 t | 20,000 · 1,500 t | 6,667 / 13,333 · 1,533 t |

**Hold totals:** today's cargo capacity (Stratos 150 t, Hermes 100 t, ... Zeus 20,000 t) is split. A full Liner
weighs the same as a full Freighter (crew at 0.1 t, supplies, cargo), so all variants have the same fully
loaded delta-v.

## 6. The rules behind the numbers

Recompute with these rules if a base value changes; keep the computation in a script (e.g.
`tools/ship_variants.py`) rather than by hand.

- **Base structure:**
  - big ships: today's dry mass − the bay that today's general hold implies (0.30 × C^(2/3)). Stratos 111.5 t,
    Hermes 143.5, Hecate 131.1, Prometheus 194.1, Hephaistos 260.7, Ariane 444.7, Cronos 1,470, Nike 512.3,
    Sirius 660.8, Zeus 1,279.
  - small ships (real stage masses that exclude payload equipment): today's dry mass. Hestia 3, Artemis 11,
    Centaur 2.3, Selene 6.
- **Hold equipment** (t):

  | Hold | Mass | Calibration |
  |---|---|---|
  | Crew, short trips (Hestia, Artemis) | 1 + 1.0 × seats | Soyuz / Crew Dragon about 1.25 t per seat at 4 seats |
  | Crew, long trips (the others) | 9 + 1.5 × seats | shared life-support core, galley, hygiene, storm shelter + cabin per person; 3 t per seat at 6 seats, about 1.6 at 80 |
  | Liquid | 0.30 × L^(2/3) | Centaur 2.3 t for 20.8 t; Shuttle external tank 26 t for 730 t |
  | Bulk | 0.24 × B^(2/3) | shipping container 2.2 t for 28 t |
  | Cargo, open bay or adapter | 0.30 × C^(2/3) | |
  | Cargo, pressurised capsule (Hestia only) | 0.68 × C^(2/3) | 2 t for 5 t (Cargo Dragon, Progress) |
  | Supply stores (the tank) | 0.30 × S^(2/3), S in tonnes | racks, pantry, freezers |

  Surfaces grow as capacity^(2/3); crew quarters have a shared core plus a fixed mass per seat, so scale
  economies level off instead of reaching absurd values.
- **Variant sizing:**
  - Tanker = today's total payload as liquid.
  - Freighter = ⅓ bulk, ⅔ cargo.
  - Liner: the largest number of seats N whose full mass (base + crew quarters + 0.1 t × N + cargo 0.2 t × N +
    supplies N × trip days × 0.016 t + their stores) is no more than the full Freighter's.
  - Mixed: a tenth of the Liner's seats, a tank for the same trip, the rest of the payload split 30 % liquid,
    30 % bulk, 40 % cargo.
- **Tank** = seats × trip days × 16 kg, × 12.5 units per tonne.
- **Reference trips:** Hestia and Artemis 30 days, Stratos 180, Hermes and Prometheus 270 (the user's), Hecate
  365, Hephaistos and Cronos 120, Ariane and Nike 90, Sirius 60, Zeus 30 (assumptions).

## 7. Capsule researches

| Research | Today | New effect |
|---|---|---|
| Crewed Flight (`research_lifesup_1`) | unlocks Type-S | unlocks Hestia's variants (Hestia is already there), base seats |
| Improved Capsule Construction (`research_lifesup_2`) | compartments −20 % build cost, unlocks Type-M | **+25 % seats** on every crew hold |
| STO Transports (`research_lifesup_4`) | unlocks Type-L | another **+25 %** (+50 % in total) |

- **Seats round down.** Hestia 4 → 5 → 6; Stratos Liner 30 → 37 → 45.
- **The tank grows by the same factor** (the user's decision), so the reference trip stays covered. Implement it
  in Realistic Holds, either through the per-ship life-support capacity bonus (`EBonus` 14, the one
  `GetMAXLifeSupport` reads) or with a postfix on `GetMAXLifeSupport`. The cabin's `specialAbilityParameter`
  follows the seats.
- **Keep the compartment unlocks and the −20 % bonus in these researches** for the AI. Realistic Holds hides
  compartments from the player.
- **Research tooltips** should show the seat bonus. Realistic Techs owns the texts; Realistic Holds adds the generic
  line for vanilla.
- **ESA** doesn't have Crewed Flight (Realistic Techs `[PerCompany] RemoveResearch`), so it starts without
  seats on Hestia.

## 8. Phases

0. **Rename the realism mods' folders** (`RealisticEconomy`, `RealisticSpacecraft`, `RealisticStorage`,
   `RealisticTechs` → `ZZZ_` + name).
   - **Before:** the game must not be running (it locks the DLLs). Check `git status` and make sure **no other
     session has uncommitted work** in these folders; otherwise coordinate with the user first, because a session
     still writing to the old path would recreate the old folder, and Teddit would load the mod twice.
   - **Move with `git mv`** so history follows.
   - **Update every reference:**
     - `.gitignore` (`!/plugins/ZZZ_.../`)
     - CLAUDE.md (folder table and every path)
     - the root README folder table and each mod's README/DATA.md
     - `build.ps1` files (default output paths, and relative paths such as `..\..\..\shared`, which stay valid)
     - `tools/gen_recipes.py`, `tools/patch_economy_cfg.py` and any other script with a plugin path
     - code that builds paths to these folders (e.g. icon or YAML lookups); search the sources for the old names
   - **Not affected:** BepInEx plugin GUIDs and the cfg file names, which come from the GUIDs.
   - **Test:** LogOutput.log shows Teddit loading the mods in the new order, and every plugin logs as before.
1. **Realistic Holds core, crew.**
   - Cabins, compartments hidden for the player, planner crew row, launch and arrival, cyclical routes (incl.
     remapping old routes), contract objectives, rocket-only container at 0 seats.
   - Default seats for vanilla ships (open question 1).
   - Test with our other mods installed and with Realistic Holds alone.
2. **Realistic Holds, hold classes.** Per-class limits in the planner, resource classes, cyclical per-class cutting,
   defaults for vanilla ships.
3. **Variants.**
   - **Realistic Holds:** the vanilla ships' variants in its own `spacecraft.yaml` and `research.yaml` (vanilla-scale
     values), created early by the plugin; unlock grants for old saves; their seats and holds; badge icons from
     `tools/icons/out/` in its `icons/`; the AI blocklist.
   - **Realistic Spacecraft:** overrides for those variants (the section 5 values); Hestia's, Artemis's and
     Centaur's variants, created early; their unlocks and `ExtraUnlocks`; their icons; the realism pack's seats
     and holds in `config/hugos.solarexpanse.realisticholds.cfg`.
   - Hestia's and Artemis's descriptions (no more compartments); the Hermes label; `DATA.md` tables.
   - Check the load order: Realistic Holds before the `ZZZ_` mods, and no unlocks lost to `replaceUnlocks: true`.
4. **Research bonuses.** Seats and tank (section 7) and the research texts.
5. **Realistic Storage.** Ship holds per class.
6. **Economy and docs.**
   - Variant prices and recipes (open question 3).
   - Starting compartments: `plugins/RealisticEconomy/facility_placements.yaml` (line ~176, `module_crew_compartment`).
   - READMEs, CLAUDE.md (design decisions; folder table row; the icon rule for variants), `.gitignore` rules for
     the new cfg, the root README folder table.

## 9. Open questions (ask the user)

1. **The vanilla variant table:** Realistic Holds' own seats, holds, tanks and dry masses for the vanilla ships
   and their variants, computed with section 6's rules from vanilla values. Show the user the table before writing
   the YAML.
2. **Athena** (`spacecraft_chem_extralarge`, after Hermes in the tech tree): variants or not.
3. **Variant prices, materials and build times.** Suggestion: price and materials in proportion to dry mass
   relative to the base ship, build time unchanged. Then run `gen_recipes.py`.
4. **The far-future reference trip lengths** (section 6).
5. **Compartments already in the player's stock in old saves:** scrap with a refund, or leave them unusable.
6. **How the planner shows the per-class limits:** one row per class with "used / capacity", or only a greyed-out
   slider with a tooltip (the Realistic Storage style: never a pop-up).

## 10. Testing (the user tests in game)

- **`BepInEx\LogOutput.log`:**
  - Realistic Holds logs what it applied: cabins created (ship → seats), compartments hidden, routes remapped,
    contract objectives patched.
  - "Leave fix: N patched method(s)".
  - Realistic Spacecraft's "Supplies: 1 t = 12.5 life-support units".
- **`%USERPROFILE%\AppData\LocalLow\SpaceOps\Solar Expanse\Player.log`:** exceptions from UI patches.
- **Cases to try:**
  - Hestia to the station and back with 4 crew.
  - Artemis Liner from low Earth orbit to lunar orbit, refuel, land and return.
  - A cyclical crew route, in a new save and in an old save that has a compartment route.
  - Lunar Landing completing with a cabin.
  - An AI company still staffing its stations.
  - A Freighter refusing liquid beyond its room.
  - Rocket-only flight to orbit refusing crew.
