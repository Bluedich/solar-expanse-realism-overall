# Realistic Spacecraft

A BepInEx 5 plugin for Solar Expanse. It works together with the Teddit mod **Realistic Rockets**, which
sets ship masses, tanks and cargo; the full ship table is in that mod's README. This plugin does what
Teddit cannot: sections 1 to 4 change data, section 5 changes the mission planner's launch rules, section 6
changes what a crew member weighs and how much supplies people consume, section 7 changes how long vehicles
take to build and who builds them faster and cheaper, section 8 lets cyclical missions deliver modules.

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

## 3. Ship recipes

Teddit can't edit the price of ships built from a hull. In this game the hull carries a ship's whole
recipe (its parts cost nothing), so the plugin writes each ship's recipe onto its hull. If a part has a cost
of its own, that is subtracted.

**Rule:** about 2× dry mass, the typical aerospace buy-to-fly ratio, split by what the ship is really made
of. Vanilla often asked many times more; Iris, for example, needed 20 t of steel for a 0.9 t stage.

| Ship | Vanilla | Now |
|---|---|---|
| Iris | steel 20 | metal 1.2, alloy 0.3, chips 0.1, rare metal 0.05 |
| Stratos | steel 120, rare metal 20, plastic 20 | steel 220, alloy 20, glass 15 (heat-shield tiles), chips 5, rare metal 5, plastic 5 |
| Selene | steel 30, chips 5 | metal 5, silicon 2, glass 1, chips 1, rare metal 1, plastic 1 |
| Metis | steel 3 | metal 1, silicon 0.4, chips 0.3, glass 0.2, rare metal 0.1 |
| Hermes | steel 100, rare metal 40, chips 25, uranium 10 | metal 120, steel 40, alloy 30, plastic 20, chips 10, rare metal 10, uranium 5, glass 5 |
| Hecate | steel 100, chips 40, uranium 10 | metal 100, steel 60, alloy 40, rare metal 15, chips 10, plastic 10, uranium 8 |
| Prometheus | steel 100, uranium 50, rare metal 30 | metal 250, steel 50, alloy 40, plastic 30, chips 10, uranium 5, glass 5 |
| Hephaistos | steel 100, chips 25, uranium 50 | metal 300, steel 80, alloy 80, plastic 40, rare metal 20, uranium 15, chips 15, glass 10 |
| Ariane | steel 150, alloy 50, uranium 100, chips 40 | metal 400, steel 200, alloy 150, plastic 50, rare metal 40, uranium 40, chips 20 |
| Cronos | steel 400, plastic 400, uranium 200 | steel 1,800, metal 600, alloy 300, plastic 100, uranium 100, rare metal 50, chips 30 |
| Nike / Sirius / Zeus | alloy, plastic, chips + 50–400 t helium-3 | metal, alloy, steel, rare metal (superconducting magnets), plastic, chips, glass; no helium-3 |
| Atlas | steel 4,000, alloy 1,000, chips 200, helium-3 500 | the same without the helium-3 |
| Solar sails | 140–300 t of plastic, metal or rare metal | 2–28 t, mostly polymer film |

**Helium-3 is removed** from every part and hull recipe (config `StripFromParts`). It is fusion fuel, not a
building material, and at its new price it would add billions to fusion ships.

The money part of the price is added by Realistic Economy: total = 2000 × vanilla cost × its
`VehicleBuildCostScale` (4), before the build discounts of section 7.

## 4. Unlocks of research you already have

The game applies a research's unlocks only at the moment it completes. When a game loads, it just copies
the saved unlock list. So a new unlock added to research a company already has would never arrive.

After each company loads (new game or save), the plugin adds any facility, rocket, spacecraft or part
unlock that its completed research should give. It also grants `ExtraUnlocks` from the config. The
defaults follow Realistic Rockets' `research.yaml`: the **Centaur**, **Perseus** and **Artemis** researches of
the Spacecraft branch each give their ship, and **Crewed Flight → Hestia**. The log lists what was granted.

### New ships exist before a save is read

Realistic Rockets adds three ships (Hestia, Perseus, Artemis) as new entries in its `spacecraft.yaml`.
Teddit creates new ships from the same late hook as the rest of its YAML, which on the first load of a game
session runs after the save was read: a save that already held such a ship would be read while its type did
not exist yet. The plugin therefore calls Teddit's own creator for the missing ships just before the game
reads a save (`[Ships] TedditModFolder`; entries with `cloneFrom` are the new ships). Ship types last for the
session, so this happens once, and the log says "New ships created before the save is read".

The same is done for the researches Realistic Rockets adds for ships (Perseus, Centaur, Artemis: `research.yaml`
entries with `researchType` whose unlocks are all spacecraft). A company's finished research is read from the
save by ID, and Starting Tech Rules gives some of them to companies when a new game starts, so they must exist
by then; the log says "New research created before the save is read". Researches that unlock facilities (Orbital
Data Centres) are left to Teddit, because their facilities do not exist yet at that point.

## 5. Launch rules (mission planner)

Fixes to how the planner checks and prices the **player's** launches. AI companies keep the vanilla rules,
because the AI plans against them; the one rule for them is `AiCampaignLaunchers`. The code is in
`src\LaunchRules.cs`.

These rules reproduce the behaviour of the third-party mod **Launch Fix** (`com.launchfix` 0.1.0), rewritten
here so the mods do not depend on it. **Do not install Launch Fix as well**: both would change the same
numbers twice. If its DLL is found under `plugins`, the launch rules switch themselves off and the log says
so.

| Rule (`[LaunchRules]` key) | What it does | Why |
|---|---|---|
| `LvPayloadCheck` | A rocket must lift the ship's dry mass, cargo, supplies and the propellant loaded on the ground. When the game trims fuel to the minimum, the fuel slider is also capped at what the rocket can lift. With several rockets on one mission the capacities add up, but a piece that cannot be split must fit on one rocket: the ship itself (empty) and each module in the cargo. The tooltip names the heaviest piece that does not fit. | Vanilla checks cargo only, so a 10 t rocket could launch a 1,470 t Stratos. Realistic Rockets sizes each rocket to its ship, which only means something with this check. Pooling rockets stands for several launches of bulk cargo and propellant, which can be shared out and transferred in orbit; a 60 t module cannot be cut in three for three 25 t rockets. The ship is checked empty because its cargo and propellant can ride on the other rockets, as Stratos does when it refuels in orbit. No packing is attempted: two pieces that each fit alone are not checked against each other. |
| `OrbitFuelCredit` | A ship launched on a rocket from a body with a low-orbit station fills its tanks from the station's stock first. Only the rest rides on the rocket, counts against its payload and adds launch fuel. | This is orbital refuelling: Starship cannot leave Earth orbit without it. |
| `LvOrbitTransfer` | No ship delta-v is charged when the rocket launches it to the low orbit of the body it starts from. | The rocket does that whole trip. Vanilla also bills the ship a transfer burn. |
| `LvGravityCost` | Surface gravity scales a rocket's launch fuel once. | Vanilla divides payload capacity by gravity and also multiplies the fuel by it, so gravity counts squared. |
| `LvFullTanks` | A rocket burns its propellant load whatever it carries. Launch fuel is charged for at least the `LvMinLoad` share of a full launch (`launcher id:percent`; default 100 % for every rocket). The fuel tooltip says so when it applies. Gravity and research bonuses still scale the result. Kinetic launchers are not affected. | Vanilla scales launch fuel with the mass lifted, so a Falcon carrying 10 t burns half a load. A real Falcon 9 is fuelled with about 520 t for every flight. Not in Launch Fix. |
| `AiCampaignLaunchers` | **AI companies only.** `launcher id:payload:propellant`: what a launcher lifts and burns when an AI company flies it. Default: Eagle 1,500 t for 45,000 t. The payload replaces the rocket's own when the AI picks a rocket and checks its payload; the launch fuel is scaled to match. Not covered: among rockets that can do a flight the AI prefers the smallest by listed payload, where Eagle now counts as 300 t, so it is preferred over Pelican (1,200 t) when both fit. Empty = same figures as the player. | For the player one Eagle launch is one Starship launch (300 t, 4,600 t), and a Stratos refuels in orbit from tanker flights. The AI flies a ship on a single rocket that must lift ship + cargo + the fuel for the whole trip and cannot plan tanker flights, so it gets the ship's launch and its tanker flights as one launch: the same propellant as the player's nine launches, but one per-flight fee. Not in Launch Fix. |
| `AtmospherePenalty` | Kinetic launchers lose payload in an atmosphere. `AtmospherePayloadPenalty` lists `launcher id:factor`; payload is multiplied by the factor at `AtmosphereReferencePressure` (1.2), is unchanged in vacuum and is linear in between. Defaults: Rotary Launcher and Magnetic Launch Rails keep 5 %. | A projectile leaving a spin or rail launcher at orbital speed in dense air loses most of it to drag and heating. These launchers belong on airless bodies. |
| `SelfLaunchFuelCheck` | A ship launching without a rocket is blocked when launch fuel + transfer fuel exceed its tanks. | Vanilla lets it go with fuel it cannot hold. |
| `SelfLaunchDv` | For a launch without a rocket, fuel comes from two rocket-equation burns on the mass actually loaded: the climb to low orbit (circular orbital speed at the surface), then the transfer. | Vanilla charges a fixed launch cost based on the minimum transfer fuel, whatever the ship carries. |
| `SelfLaunchCost` | For a launch without a rocket, the launch cost is the loaded fuel minus transfer fuel and leftover. | The total charged then always equals the fuel slider. |
| `LandingDv` | A ship that lands pays a descent burn, added to the arrival delta-v: the circular orbital speed at the target's surface (Luna 1.68 km/s, Mars 3.55, Earth 7.9; a few m/s on Phobos). For ships in `AerobrakeShips` an atmosphere removes the share `AerobrakeMaxShare` × (1 − exp(−pressure / `AerobrakePressureScale`)), which leaves Stratos about 0.4 km/s on Earth and 0.8 km/s on Mars. An entry `id:share` gives a ship its own largest share: the Hestia capsule and the Perseus robotic lander (Realistic Rockets) have 0.99, as they come down under parachutes and need only a braking pulse (0.08 km/s on Earth, about 0.7 km/s on Mars). From a body's own low orbit the descent is the whole trip. Not charged: orbit-only ships (they unload in low orbit), solar sails, the Orbital Payload Container, and bodies in `NoSurfaceBodies`. The fuel tooltip shows the burn. | Vanilla's delta-v is only the speed difference to the target at departure and arrival, so landing on the Moon cost the same as stopping next to it. The descent mirrors the climb `SelfLaunchDv` charges. Aerobraking needs a heat shield, which only Stratos has among the vanilla ships. The curve saturates early because even Mars's thin air (0.6 % of Earth's pressure) removes most of the speed; a linear rule like `AtmospherePenalty` would give Mars nothing. The game's pressure is the atmosphere as a share of an Earth-like one. Not in Launch Fix. Vanilla also returns zero fuel, before looking at any delta-v, for a flight from a body's low orbit down to that body; the plugin recomputes that case with the game's own arithmetic so the descent burn is charged there too. The fuel tooltip warns when the ship is expendable: vanilla removes a ship with reusability 0 when it lands on a surface (`SpacecraftType.DestroyOnLand`), so it cannot take off again. Vanilla Iris and Centaur had 0; Realistic Rockets gives every lander more (Iris, Centaur and Artemis 0.9, Hestia 0.5, Perseus 0.25), so with its defaults the warning shows for no ship. |
| `ContainerMaxOrbitalSpeed` | The Orbital Payload Container, the game's free transport between a body's low orbit and its surface, is no longer offered for the way down when the body's circular orbital speed is above this (default 0.05 km/s). It is taken out of the planner's ship lists, mission presets do not resolve to it, and it is not offered for cyclical missions on such a body in either direction (a cycle includes the way down); cyclical missions it already runs there plan no more flights. The way up, AI companies and bodies in `NoSurfaceBodies` are not affected. 0 = vanilla. | With `LandingDv` alone a ship could stop in low orbit and send its cargo down for nothing. Cargo that a tug leaves in low orbit now needs a ship that can land, refuelled from the orbit's stock. The limit is an orbital speed, not a gravity: it is the delta-v the descent costs. 0.05 km/s keeps the container on Phobos (0.007), Deimos and small asteroids, where "landing" is a docking any tug can do; Vesta (0.25), Ceres (0.36), Luna (1.68), Mars and Earth need a lander. Not in Launch Fix. It is blocked in four places: the planner's ship lists, mission presets, cyclical missions, and the Ctrl+Shift shortcut on a body's list (which has the container bring the missing resources down without opening the planner). The same limit applies to dragging a resource or a module from a body's low orbit onto the body, which in vanilla moves it down at once and for free (vanilla asks for a space elevator only for the way up); with a working space elevator the drag is still allowed. The planner's schedule button also refuses any container flight down that still gets through, with a pop-up saying why. |
| `NoLvFromOrbit` | A mission without a rocket whose ship really departs from somewhere other than the selected start is charged no transfer delta-v. | Kept from Launch Fix as it was. |
| `SolarSailNoFuel` | Solar sails need no fuel: fuel need and loaded fuel are zero, and the no-rocket fuel check passes. | A sail has no propellant. |
| `SupplyMassInFuel` | Life-support supplies set with the slider count as mass in the fuel calculation and the payload check. Their mass is shown next to the life-support time. | Supplies are payload like any other. |
| `FuelSliderDefault` | With a rocket selected, the fuel slider starts at what the rocket can still lift (plus fuel waiting in orbit) and its range covers the whole tank. | The vanilla default of a full tank fails the payload check straight away. |
| `DetailedTooltips` | When the planner blocks a mission, the tooltip lists the numbers behind it: payload vs capacity, burn time, fuel, supplies. | |
| `ScDryMassTooltip` | Ship tooltips show the dry mass. | |

**Off by default:**

- **`LvDryMass`** (on by default in Launch Fix). Counts the rocket's own dry mass against its payload and in
  its launch fuel, and shows it in rocket tooltips. Dry mass = `costLaunch` × the percentage in
  `LvDryMassRatio` (Launch Fix's 4–13 %, with `default` for rockets not listed). Those ratios were tuned for
  vanilla's small `costLaunch`. With realistic propellant loads the estimate equals or exceeds the whole
  capacity (Sparrow 10.5 t vs 10 t, Hawk 25 vs 25, Falcon 28 vs 20, Eagle 322 vs 300, Condor 2,400 vs
  1,500), so nothing could launch. It is also wrong in principle here: our `maxPayload` values are real
  payload-to-orbit figures, already net of the rocket's own mass. Leave it off unless the payload figures
  change meaning.
- **`FuelCalcDiagnostics`** (off in Launch Fix too). Logs the inputs and results of every fuel calculation in
  the planner as `[LaunchRules:DIAG]` lines.

**Differences from Launch Fix:**

- Config is in the plugin's cfg instead of `config.yaml`.
- The "LV dry mass" tooltip lines appear only when `LvDryMass` is on. Launch Fix printed them even with the
  rule off.
- `NoLvFromOrbit` and `SolarSailNoFuel` had no switch in Launch Fix.
- `LvFullTanks`, `AiCampaignLaunchers`, `LandingDv` and `ContainerMaxOrbitalSpeed` are new.
- A few null checks where Launch Fix would throw.

Where Launch Fix relied on Harmony priorities to order several patches on one method, the rules are merged
into one patch method that runs them in that order.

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
game unpatched. Only mass changes: crew counts are untouched.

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
  (section 5) that mass counts against the rocket's payload and in the fuel calculation. A ship's life-support
  capacity is in units, so the longest mission it can fly is unchanged, and ships already in flight keep
  their days.
- Only the player's staff on a body consume supplies (`UpdateLifeSupport` returns for other companies), but
  every company's crewed missions load them.
- The year of starting supplies given by Starting Tech Rules reads the game's demand figure, so it follows
  (22 × more).

## 7. Build rules (build time, Improved Stack Assembly, Solex)

The user's rule, in three parts. The code is in `src\BuildRules.cs`; the price half of part 1 is in
Realistic Economy (`VehicleBuildCostScale`).

1. **Every launch vehicle and spacecraft takes 4 × longer and costs 4 × more to build**, in money and in
   materials (`[Production] BuildTimeScale` and `BuildMaterialScale`). Sparrow 50 → 200 days, Falcon
   90 → 360, Hawk 180 → 720, Eagle 110 → 440, Stratos 180 → 720, Centaur 60 → 240. Spacecraft parts are
   slower too, so a ship built from a hull (hull time + parts time) and a custom design both come out at
   4 ×. A Sparrow needs 160 t of metal instead of 40, a Stratos 880 t of steel instead of 220.
   **Space modules follow the same rule for build time only** (`ModuleBuildRules`, see "Space modules"
   below): their price and materials are not scaled.
2. **Improved Stack Assembly halves the build cost and doubles the build speed** of every launch vehicle
   and spacecraft (`ResearchBuildBonus`). Vanilla: −20 % cost, launch vehicles only.
3. **Solex pays half and builds twice as fast again** (`CompanyBuildBonus`), with or without the research.

| Builder | Cost | Build time |
|---|---|---|
| Without Improved Stack Assembly (NASA and ESA at the start) | × 4 | × 4 |
| With it (Roscosmos and CNSA at the start) | × 2 | × 2 |
| Solex without it | × 2 | × 2 |
| Solex with it (as at the start) | × 1 | × 1 |

So the real-world prices in Realistic Economy and the base build times are what an efficient builder
with an efficient production line gets: SpaceX builds a Falcon 9 booster in about a month and an upper
stage every few days, while an Ariane 5, an Atlas V or an SLS core takes one to several years.

### Base build times

The base time is Solex's with Improved Stack Assembly; NASA and ESA at the start wait 4 ×, Roscosmos and
CNSA 2 ×. Each was chosen so that both ends match real programmes. The reasoning for every value, and the
facilities (which every company builds in the same time), is in the Realistic Rockets README, "Build times".

| Vehicle | Vanilla | Base | NASA (× 4) | Real |
|---|---|---|---|---|
| Sparrow, Falcon, Eagle, Stratos, Centaur | 50, 90, 110, 180, 150 | 50, 90, 110, 180, 60 | | unchanged (Centaur since its creation) |
| Hawk | 120 | **180** | 2 years | Atlas V 551 / Delta IV Heavy; × 2 = 1 year, Long March 5, Angara A5 |
| Condor; Pelican, Magpie, Teratorn | 160; 140, 180, 360 | **240; 240, 360, 540** | | size, first reactor core |
| Iris | 30 | **60** | 240 days | Fregat |
| Hestia | 90 | **180** | 2 years | new Crew Dragon about 6 months; Soyuz MS about a year (× 2) |
| Perseus | 90 | **270** | 3 years | InSight, Perseverance |
| Artemis | 240 | **360** | 4 years | Altair / HLS-class landers |
| Selene | 60 | **240** | 2.6 years | Gateway's 60 kW power module took 5+ years |
| Metis | 30 | **240** | 2.6 years | Dawn about 3 years |
| Hecate, Prometheus | 220, 180 | **365** | 4 years | reactor fabrication |
| Hermes, Hephaistos | 280, 180 | **450** | 5 years | |
| Ariane, Cronos | 180, 180 | **540, 720** | 6-8 years | grows with mass (500 t, 1,500 t) |
| Nike, Sirius, Zeus | 185, 180, 180 | **540, 630, 720** | | grows with mass; vanilla built the 1,500 t Zeus faster than the 600 t Nike |
| Asteroid puller | 360 | **1,080** | | 5,500 t |
| Sails, interstellar ships | | unchanged | | |

**Ships built from a hull ignore `timeToBuildInDays`.** Every predefined ship except Centaur and the three
new landers has a completed hull design, and the game takes its build time from the hull (`buildTimeBase` +
the parts' `buildTime`). Teddit writes only the plain field, so those ships' times are set by this plugin
(`[Production] ShipBuildDays`, logged as "... build time: N days before bonuses (hull a -> b)"). The new
landers (Teddit clones of Centaur, no hull) and the launch vehicles take theirs from the YAML.

### Space modules

Station modules, crew compartments, the Probe, the Space Telescope, the satellite batches, mobile habitats
and mining modules are aerospace hardware like the vehicles, so they follow the same build-time rule
(`ModuleBuildRules`): × 4, halved by Improved Stack Assembly, halved again for Solex. Realistic Rockets'
`facilities.yaml` holds the base times (a station habitat module 135 days: Solex with the research 135,
NASA and ESA 540). Exceptions (`ModuleExceptions`): Construction Equipment (a site kit of cranes and
excavators, 30 days for everyone), the contract's nuclear device and the asteroid engine.

Types nobody builds keep their vanilla time and materials (`BuildRules.IsPlaceholder`): the kinetic launchers'
stand-in rockets and hulls (`id_LV_launch_*_Fake`, `SpacecraftFake*`), the cheat types, the hidden Eagle twin of
cyclical missions (`id_Rocket_ForCycleMision`) and the asteroid engine's stand-in ship.

- **Build time only.** Module prices and materials are not multiplied; the economy keeps them as they were.
- **The ×4** is written into the module's `timeToBuildInDays` like the vehicles' (logged per module).
- **The research and Solex bonuses** are applied in the same `GetBonus` postfix as the company bonus. A
  research bonus can name all launch vehicles, all spacecraft, all facilities (ground ones included) or a
  list of IDs; a list of 30 modules would fill the research tooltip, so instead a company that holds the
  research's build unlocks (the ones it grants for vehicles) gets the same time percent on modules. The
  build menu and the construction timers read the same `GetBonus`, so both show the right time.
- Modules already in production keep their progress; the rest takes the new time.

**How it works:**

- **Build time** is written into the data (`timeToBuildInDays`, the hull's `buildTimeBase`, each part's
  `buildTime`), after Teddit. A value is multiplied when it is not the one written last, so the Centaur's
  60 days from `spacecraft.yaml` are scaled again each time Teddit re-applies its YAML.
- **Build materials** are multiplied in memory, after Teddit, the same way: a recipe is multiplied when it
  is not the one written last. So `launch_vehicles.yaml`, `spacecraft.yaml` and `[ShipRecipes]` keep the
  real amounts (about the dry mass, section 3) and the factor stays one setting. The extra stands for what
  a production line consumes beyond the vehicle itself: test articles, tooling, rejected parts. Spacecraft
  parts keep their own (small) materials. Realistic Economy sets the money part so that materials + money
  is 4 × the listed total.
- **Turnaround is slower too** (the user's choice). The game computes a reusable vehicle's turnaround as
  (1 − reusability) × build time, and build-speed bonuses shorten it, as in vanilla (that is how Improved
  Reusable Rockets works). So turnaround follows the table above:

  | | Vanilla | Without the research | With it, or Solex without it | Solex with it |
  |---|---|---|---|---|
  | Falcon (reusability 0.5) | 45 days | 180 | 90 | 45 |
  | Eagle (reusability 0.1) | 99 days | 396 | 198 | 99 |

  `ScaleTurnaround = false` installs a transpiler that divides the factor back out at each of those
  places (the vehicles' timers, the planner's schedule, the rocket tooltip), so that only building is
  slower.
- **The research bonus** is set on the research itself, so its tooltip shows it. The plugin sets the vanilla
  cost bonus to 50 % and adds three unlocks next to it (cost for spacecraft, speed for launch vehicles,
  speed for spacecraft). The game registers bonuses when a research completes and when a save loads, so
  companies that already have the research are given the new ones (logged).
- **The game adds percentages up.** Improved Reusable Rockets (−25 % cost, +25 % speed on Falcon and Eagle)
  on top of Improved Stack Assembly gives −75 %, not −62.5 %. Solar-sail research (−20 %) adds the same
  way. Keep the sum for one vehicle under 100 %.
- **The company bonus** multiplies the result of the game's `BonusController.GetBonus` for build cost and
  build speed, for launch vehicles and spacecraft only. It cannot be a research-style bonus: two −50 %
  would add up to free. It applies whether Solex is the player or an AI.
- **The discounts apply to the whole price**, materials included: that is how the game applies a build-cost
  bonus. Solex with the research therefore needs the real amounts (a Sparrow: 40 t of metal).
- **The game rounds each material of a build up to whole tonnes.** A Centaur (alloy 0.6, plastic 0.3,
  chips 0.2 t for Solex with the research) takes 1 t of each when it starts. Vanilla recipes are whole tonnes,
  so vanilla never noticed that two of its own functions disagree about this. The production queue rounds the
  amounts first and then checks the stock (`ObjectInfoData.AddToProductionFromQuery`). The helper behind
  Ctrl+click (buy on the market), Shift+click (deliver) and the row's tooltip subtracts the stock first and
  rounds what is left (`UIRowRocket.GetResourcePriceAndObjectInfoForSpacecraftToConstructNotYetPay`). With
  0.6 t of chips in stock, the queue wants 1 t but the helper finds nothing missing: Ctrl+click bought nothing
  (`ok BuyOnMarket` in Player.log) and the Centaur stayed "awaiting resources" for good. A postfix
  (`QueueShortfallPatch`) recomputes the shortfall from the rounded amounts, so Ctrl+click buys up to what the
  queue checks (0.4 t short of 1 t: it buys 1 t). Each new correction is logged once ("Queued vehicle at …").
  The rounding itself is vanilla and stays: it costs at most one tonne per material per build.

## 8. Cyclical missions deliver modules

`src\CyclicalCargo.cs`, `[CyclicalMissions] ModuleDelivery` (the user's request: a repeating route should be
able to carry comsat batches to orbit, the way real constellations are launched).

**Vanilla.** A cyclical mission can carry one kind of module, the crew compartment, and treats it as part of
the route, not as freight: the cargo dropdown lists nothing else; scheduling takes the compartment out of the
base and remembers only its type; every trip gets a stand-in copy filled with crew; arrival skips modules of
a cyclical mission (only self-installing ones get through); a ship without life support may carry none.
Cyclical missions were built as resource pipelines, and the compartment was added so they could move crew.

**Here.** Every module that can be cargo can be put on a cyclical route. Crew compartments keep the vanilla
behaviour. Any other module is freight on the outbound leg (first body to second):

| Step | What happens |
|---|---|
| Planning | The dropdown lists every cargo module. Add one row per unit wanted on each trip. |
| Scheduling | The route remembers the module types; the units stay in the base. |
| Each departure | One unit per row is taken from the first body's stock. Modules come first: resources are cut back to what still fits (vanilla sizes resources against the whole cargo capacity). |
| Unit missing | "Wait for cargo to fill" routes wait; "fly with what is available" routes leave without it. |
| Arrival | Unloaded like any delivered module: a comsat batch installs itself, others go to the destination's stock. |
| Cancelled flight | The unit goes back to the base (the game's normal cancel code). |

How: a trip's module cargo is bound to a real unit (`Cargo.SourceModule`), so the game's own launch code
removes it from stock, as for a hand-planned mission. Nothing new is saved: the route already stores its
module types, and "crew compartment or not" tells the two kinds apart. Only the player makes cyclical
missions; the AI has no code for them.

**Patched methods keep their try/catch exits (`LeaveFix.cs`).** HarmonyX rebuilds a patched method and does
not write a `leave` that stands at the edge of an exception block; the `leave` it generates itself goes to the
instruction right after the block, whatever the original pointed at. Any patch does this, a prefix too. The
game then runs code it used to skip:

| Patched method | What ran by mistake |
|---|---|
| `ObjectInfoData.AddResourcesAndModules` (cyclical cargo) | After unloading a module, the "flight cancelled: give it back" code: every delivered module, on any mission, was also returned to the origin. One extra copy per trip. |
| `ObjectInfo.GetCountAvailableModulesForCargo` (cyclical cargo) | The second counting loop after the first: modules available as cargo could be counted twice. |
| `PMMissionParameter.CheckCargoA` | After an exception, the result was set to "cargo fits". |
| `PMTabSelectSC.GetListLaunchSpacecraft2`, `PMTabSchedule.BeforeGravityEngineCalculate`, `ObjectInfoManager.ExtractFromSaveGameData` | Only a stray log line. |

`LeaveFix` adds a last transpiler to every method this plugin has patched that contains exception handling: a
no-op after each such `leave` (and the end-of-block marker moved behind it) makes it an ordinary instruction
again, written with its own target. The log says "Leave fix: N patched method(s) with try/catch keep their
original exits". Nothing has to be listed by hand: a patch added later is covered. The same file is compiled
into Realistic Economy.

Limits: freight travels on the outbound leg only (vanilla ignores return-leg modules altogether), and a
module heavier than the trip's limit is left behind. The log says what each trip does:
`Cyclical cargo: EARTH -> EARTH [ORBIT]: loads 2 x module_commsat; not in stock: ... (waiting).` (written
when it changes, not on every retry).

## Config

`BepInEx\config\local.solarexpanse.realisticspacecraft.cfg` (created on the first launch). Restart the game
after editing.

| Section | Format | Notes |
|---|---|---|
| `[General] Enabled` | `true`/`false` | Default true. false = the plugin patches nothing. |
| `[Engines]` | `exhaustVelocity_km_s, thrust_N` | One entry per engine part. |
| `[Hulls] spacecraft_electric_metis.exhaustVBase` | number | Default 10. |
| `[ResearchExhaustBonus]` | percent | One entry per research. |
| `[Unlocks] ExtraUnlocks` | `research:Action:id`, comma-separated | Keep in step with Realistic Rockets' `research.yaml`. |
| `[Ships] TedditModFolder` | `TedditMods\RealisticRockets` | The Teddit mod whose new ships are created before a save is read. Empty = off. |
| `[ShipRecipes] <ship id>` | `resource:tonnes`, comma-separated | Resource = id without `id_resource_`. Amounts before `BuildMaterialScale`. |
| `[ShipRecipes] StripFromParts` | resource names | Default `hel3`. |
| `[LaunchRules]` | `true`/`false` per rule, plus the settings below | `Enabled` is the master switch. See section 5. |
| `[LaunchRules]` lists and numbers | | `LvMinLoad` (`default:100`), `AiCampaignLaunchers` (`id_Rocket_RocketType4:1500:45000`), `AtmospherePayloadPenalty` (spin and rail launchers 0.05), `AtmosphereReferencePressure` (1.2), `AerobrakeShips` (Stratos; Hestia and Perseus 0.99), `AerobrakeMaxShare` (0.95), `AerobrakePressureScale` (0.0035), `NoSurfaceBodies` (`Sun, Jupiter, Saturn, Uranus, Neptune`), `ContainerMaxOrbitalSpeed` (0.05 km/s), `LvDryMassRatio` (Launch Fix's ratios). |
| `[Crew] MassPerPersonTonnes` | tonnes | Default 0.1. Vanilla is 1. See section 6. |
| `[Crew] ColonistSupplyKgPerDay` | kg | Default 10. 0 = vanilla (0.45). Ship crews scale with it. See section 6. |
| `[CyclicalMissions] ModuleDelivery` | `true`/`false` | Default true. false = vanilla (crew compartments only). See section 8. |
| `[Production] BuildTimeScale` | number | Default 4. 1 = vanilla build times. See section 7. |
| `[Production] ModuleBuildRules` | `true`/`false` | Default true: space modules follow the build-time rule (time only). |
| `[Production] ModuleExceptions` | ids, comma-separated | Default `module_construction, module_contractitem, build_asteroid_engine_module`. |
| `[Production] ShipBuildDays` | `id:days`, comma-separated | Base build days of hull ships (the game ignores their `timeToBuildInDays`). See section 7. |
| `[Production] BuildMaterialScale` | number | Default 4. 1 = the recipes as written. |
| `[Production] ScaleTurnaround` | `true`/`false` | Default true: turnaround is 4 × longer too. false = turnaround keeps its vanilla length. |
| `[Production] ResearchBuildBonus` | `research:costPercent:timePercent`, comma-separated | Default `research_lv_upgr1:50:50`. |
| `[Production] CompanyBuildBonus` | `company:costFactor:timeFactor`, comma-separated | Default `Solex:0.5:0.5`. Company = its ID (`NASA`, `Solex`, ...). |

## Build

`src\build.ps1` uses the .NET Framework C# compiler (C# 5) that ships with Windows.
