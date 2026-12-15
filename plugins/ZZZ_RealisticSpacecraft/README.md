# Realistic Spacecraft

A BepInEx 5 plugin for Solar Expanse. Its Teddit data, in this folder, sets ship masses, tanks and cargo, rocket
payloads and propellant, and the ship research; the full ship table is in `DATA.md`. This plugin does what
Teddit cannot: sections 1, 2 and 4 change data, section 6 changes what a crew member weighs and how much
supplies people consume. Sections 5 and 8 (launch rules, module delivery on cyclical missions) are now plugins
of their own, and sections 3 and 7 (ship recipes, build rules) are in Realistic Economy.

## 1. Engine parts: exhaust velocity and thrust

On completed hull designs, a ship's thrust and exhaust velocity come only from its engine part (the hull
adds 0). Teddit can't edit parts, and its `thrust`/`exhaustV` fields would add to the engine instead of
replacing it.

| Engine part | Ship | Exhaust velocity (km/s) | Thrust | Basis |
|---|---|---|---|---|
| eng_chemsmall | Iris | 3.7 → **3.27** | 20 → **19.6 kN** | Fregat S5.92 (storable hypergolic, Isp 333 s) |
| eng_chemhelios | Stratos | 3.7 → **3.65** | 4.8 → **14.7 MN** | 3 vacuum + 3 sea-level Raptors |
| eng_electrichermes | Hermes | 20 → **30** | 160 N | Gridded ion engines on a multi-MW reactor (Isp ~3,000 s) |
| eng_electricmpd | Hecate | 60 → **50** | 240 N | Upper end of MPD thrusters |
| eng_nukeprometheus | Prometheus | 10 → **9** | 1 MN | Solid-core NTR, Isp ~920 s (NERVA tested 841 s), Phoebus-class thrust |
| eng_nukenter | Hephaistos | 30 → **20** | 850 kN | Closed-cycle gas core ("nuclear lightbulb"), Isp ~2,000 s |
| eng_fusionnike | Nike | 1,000 → **500** | 6 MN | Early fusion (published D-He3 concepts: 170–350 km/s) |
| eng_fusionsirius | Sirius | 2,400 → **1,500** | 9.8 MN | Mature fusion |

**Unchanged:**

- Selene's Hall engine: 20 km/s, 40 N. 40 N is optimistic but possible with about 600 kW of advanced
  solar arrays.
- Ariane: 100 km/s, within nuclear salt-water / fission-fragment concepts.
- Cronos: 40 km/s at 42 MN, Orion nuclear-pulse class.
- Zeus: 11,000 km/s, the Project Daedalus figure. It is also the engine of the interstellar ship.
- Atlas.

**Metis** shares Selene's engine. Its hull gets +10 km/s (Dawn-class ion probe, 30 km/s). Its thrust is
too high for a 1.7 t probe, because the shared part can't be split.

**Fusion thrust is kept on purpose.** Realistic fusion would have kilonewtons, not meganewtons, and the
game's constant-acceleration trips would take years.

## 2. Research bonus caps (exhaust velocity)

Vanilla stacks nuclear bonuses to +375 % and fusion to +425 %. A solid-core nuclear engine would end up
at 43 km/s. The game reads these bonuses live, so the change also applies to research already done.

| Research | Vanilla | Now |
|---|---|---|
| Nuclear Thermal Electric Rocket | +100 % | +10 % |
| MPD-based NTER | +50 % | +10 % |
| Liquid Core | +100 % | +25 % |
| Advanced Liquid Core | +50 % | +10 % |
| Closed-Cycle Gas Core | +75 % | +10 % |
| Magnetic Spin Alignment | +200 % | +40 % |
| Improved Plasma Containment | +100 % | +25 % |
| Fuel Injection Optimization | +100 % | +25 % |
| Advanced Fusion Propulsion | +25 % | +10 % |

Fully researched:

| Ship | Exhaust velocity |
|---|---|
| Prometheus | 9 → 14.9 km/s (liquid-core class) |
| Hephaistos | 20 → 28 km/s (gas-core range) |
| Ariane | 100 → 110 km/s |
| Nike | 500 → 1,000 km/s |
| Sirius | 1,500 → 2,625 km/s |
| Zeus | 11,000 → 12,100 km/s |

Thrust bonuses are unchanged.

**Kept:**

- Chemical: +55–66 %. That takes 3.7 to about 6 km/s, which matches theoretical exotic propellants
  (atomic hydrogen, polynitrogen).
- Electric: +125 %. That takes Hall thrusters up to MPD and VASIMR-class figures.

## 3. Ship recipes: moved to Realistic Economy

What ships are built from (whole-ship recipes, He-3 removed from parts, `[ShipRecipes]`) is now in Realistic
Economy (`src\Production.cs`), with the rest of the build rule (the user's decision).

## 4. Unlocks of research you already have

The game applies a research's unlocks only at the moment it completes. When a game loads, it just copies
the saved unlock list. So a new unlock added to research a company already has would never arrive.

After each company loads (new game or save), the plugin adds any facility, rocket, spacecraft or part
unlock that its completed research should give. It also grants `ExtraUnlocks` from the config. The
defaults follow this plugin's `research.yaml`: the **Centaur**, **Perseus** and **Artemis** researches of
the Spacecraft branch each give their ship, and **Crewed Flight → Hestia**. The log lists what was granted.

### New ships exist before a save is read

This plugin's Teddit data adds three ships (Hestia, Perseus, Artemis) as new entries in its `spacecraft.yaml`, and
the variants of Artemis and Centaur (Realistic Holds' Liner, Tanker and Freighter; Centaur's are named Crew and Cargo; its own plugin unlocks them
with their base ship).
Teddit creates new ships from the same late hook as the rest of its YAML, which on the first load of a game
session runs after the save was read: a save that already held such a ship would be read while its type did
not exist yet. The plugin therefore calls Teddit's own creator for the missing ships just before the game
reads a save (`[Ships] TedditModFolder`; entries with `cloneFrom` are the new ships). Ship types last for the
session, so this happens once, and the log says "New ships created before the save is read".

The same is done for the researches its `research.yaml` adds for ships (Perseus, Centaur, Artemis: `research.yaml`
entries with `researchType` whose unlocks are all spacecraft). A company's finished research is read from the
save by ID, and Realistic Techs gives some of them to companies when a new game starts, so they must exist
by then; the log says "New research created before the save is read". Researches that unlock facilities (Orbital
Data Centres) are left to Teddit, because their facilities do not exist yet at that point.

## 5. Launch rules: now their own plugin

The mission planner's launch rules (our rewrite of the Launch Fix mod) are the **Launch Rules** plugin,
`plugins\LaunchRules` (its README has every rule). It stands alone; the realism pack installs it.

## 6. Crew mass

A person aboard a crew module counts **0.1 t** of payload (`[Crew] MassPerPersonTonnes`). Vanilla counts 1 t
per person: `Cargo.get_cargoMass` returns module mass + crew count, and the value is hard-coded, so Teddit
cannot change it.

Why 0.1 t: a person is about 80 kg, and a flight suit and personal effects bring that to roughly 100 kg. The
seat, cabin and life-support hardware are the crew module's own mass, and food, water and air are the
supplies cargo, so neither belongs in the per-person figure. At 1 t each, a full crew outweighed its module.

The plugin multiplies the crew term in that getter, so payload checks, free cargo space and fuel
calculations all follow. The planner's cargo row computes its own text, so it is patched separately and
shows crew modules with one decimal (vanilla truncates to whole tonnes). Setting the value to 1 leaves the
game unpatched. Only mass changes: crew counts are untouched. With Realistic Holds the player's crew ride in their
ship's seats (a hidden cabin module of no mass), so a crew of four adds 0.4 t.

### Supplies

A person living in a habitat on a body consumes **10 kg of supplies a day** (`[Crew] ColonistSupplyKgPerDay`,
the user's figure), and every other consumption rate is scaled by the same factor (the user's decision): people
without habitat room, and crews aboard ships.

The game counts life support in units. A person consumes, per day:

| Where | Units a day | Field of the `Economic` asset |
|---|---|---|
| In a habitat on a body | `crewInHabitats` ÷ `lifeSupportMultiplayer` | code defaults 0.5 and 5 |
| On a body without habitat room | (`crewInHabitats` + 1) ÷ `lifeSupportMultiplayer` | |
| Aboard a ship | 1 ÷ `lifeSupportMultiplayerShip` | code default 5 |

`supplyToLifeSupportMultiplayer` (code default 365) is the number of units in a tonne of supplies, and every
conversion between the two reads it: colony consumption (`ObjectInfoData.GetSupplyDemandPerDay`), the supplies
a mission loads for its crew, the planner's supply mass, what a ship unloads on arrival. The plugin sets that
one value so that the habitat rate is 10 kg, which multiplies all three rates alike. The asset's real values
differ from the code defaults: the game's habitat rate was logged as 0.446 kg a day, so the factor is 22.4.
The log line gives all the figures:

`Supplies: 1 t = ... life-support units (was ...), every rate x ... Per person per day: in a habitat 10 kg
(was ...), without habitat room ... kg (was ...), aboard a ship ... kg (was ...).`

- Research bonuses, the difficulty setting and the body's habitability still apply on top, as in vanilla.
- **Crewed missions carry 22 × the supply mass** for the same crew and duration. With `SupplyMassInFuel`
  (Launch Rules) that mass counts against the rocket's payload and in the fuel calculation. A ship's life-support
  capacity is in units, so the longest mission it can fly is unchanged, and ships already in flight keep
  their days.
- Only the player's staff on a body consume supplies (`UpdateLifeSupport` returns for other companies), but
  every company's crewed missions load them.
- The year of starting supplies given by Realistic Techs reads the game's demand figure, so it follows
  (22 × more).

## 7. Build rules: moved to Realistic Economy

Build time × 4, materials × 4, Improved Stack Assembly, Solex's bonus, space-module and hull-ship build times
and the Ctrl+click shortfall fix are now in Realistic Economy (`src\BuildRules.cs`, `[Production]`), so the
whole build rule (price, materials, time, per-flight fees) lives in one plugin.

## 8. Module delivery on cyclical missions: now its own plugin

**Cyclical Module Delivery**, `plugins\CyclicalModuleDelivery`.

## Patched methods keep their try/catch exits

The plugin compiles `BepInEx\shared\LeaveFix.cs` (CLAUDE.md, "Gotchas"): HarmonyX moves some exits of a
patched method that has try/catch blocks, and LeaveFix puts them back. Of the methods this plugin patches,
`ObjectInfoManager.ExtractFromSaveGameData` has such a block (only a stray log line ran by mistake).

## Config

`BepInEx\config\local.solarexpanse.realisticspacecraft.cfg` (created on the first launch). Restart the game
after editing.

| Section | Format | Notes |
|---|---|---|
| `[General] Enabled` | `true`/`false` | Default true. false = the plugin patches nothing. |
| `[Engines]` | `exhaustVelocity_km_s, thrust_N` | One entry per engine part. |
| `[Hulls] spacecraft_electric_metis.exhaustVBase` | number | Default 10. |
| `[ResearchExhaustBonus]` | percent | One entry per research. |
| `[Unlocks] ExtraUnlocks` | `research:Action:id`, comma-separated | Keep in step with this plugin's `research.yaml`. |
| `[Ships] TedditModFolder` | `ZZZ_RealisticSpacecraft` (this folder) | The Teddit mod whose new ships are created before a save is read. Empty = off. |
| `[Crew] MassPerPersonTonnes` | tonnes | Default 0.1. Vanilla is 1. See section 6. |
| `[Crew] ColonistSupplyKgPerDay` | kg | Default 10. 0 = vanilla (0.45). Ship crews scale with it. See section 6. |

## Build

`src\build.ps1` uses the .NET Framework C# compiler (C# 5) that ships with Windows.
