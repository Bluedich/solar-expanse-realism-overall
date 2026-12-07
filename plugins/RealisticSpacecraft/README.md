# Realistic Spacecraft

A BepInEx 5 plugin for Solar Expanse. It works together with the Teddit mod **Realistic Rockets**, which
sets ship masses, tanks and cargo; the full ship table is in that mod's README. This plugin does what
Teddit cannot: sections 1 to 4 change data, section 5 changes the mission planner's launch rules, section 6
changes what a crew member weighs.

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

The money part of the price is added by Realistic Economy: total = 2000 × vanilla cost.

## 4. Unlocks of research you already have

The game applies a research's unlocks only at the moment it completes. When a game loads, it just copies
the saved unlock list. So a new unlock added to research a company already has would never arrive.

After each company loads (new game or save), the plugin adds any facility, rocket, spacecraft or part
unlock that its completed research should give. It also grants `ExtraUnlocks` from the config. The
default is **Early Launch Systems → Centaur**, so every company that has the Hawk also gets the Centaur.
The log lists what was granted.

## 5. Launch rules (mission planner)

Fixes to how the planner checks and prices the **player's** launches. AI companies keep the vanilla rules,
because the AI plans against them. The code is in `src\LaunchRules.cs`.

These rules reproduce the behaviour of the third-party mod **Launch Fix** (`com.launchfix` 0.1.0), rewritten
here so the mods do not depend on it. **Do not install Launch Fix as well**: both would change the same
numbers twice. If its DLL is found under `plugins`, the launch rules switch themselves off and the log says
so.

| Rule (`[LaunchRules]` key) | What it does | Why |
|---|---|---|
| `LvPayloadCheck` | A rocket must lift the ship's dry mass, cargo, supplies and the propellant loaded on the ground. When the game trims fuel to the minimum, the fuel slider is also capped at what the rocket can lift. | Vanilla checks cargo only, so a 10 t rocket could launch a 1,470 t Stratos. Realistic Rockets sizes each rocket to its ship, which only means something with this check. |
| `OrbitFuelCredit` | A ship launched on a rocket from a body with a low-orbit station fills its tanks from the station's stock first. Only the rest rides on the rocket, counts against its payload and adds launch fuel. | This is orbital refuelling: Starship cannot leave Earth orbit without it. |
| `LvOrbitTransfer` | No ship delta-v is charged when the rocket launches it to the low orbit of the body it starts from. | The rocket does that whole trip. Vanilla also bills the ship a transfer burn. |
| `LvGravityCost` | Surface gravity scales a rocket's launch fuel once. | Vanilla divides payload capacity by gravity and also multiplies the fuel by it, so gravity counts squared. |
| `LvFullTanks` | A rocket burns its propellant load whatever it carries. Launch fuel is charged for at least the `LvMinLoad` share of a full launch (`launcher id:percent`; default 100 %, Eagle and its cycler twin 10 %). The fuel tooltip says so when it applies. Gravity and research bonuses still scale the result. Kinetic launchers are not affected. | Vanilla scales launch fuel with the mass lifted, so a Falcon carrying 10 t burns half a load. A real Falcon 9 is fuelled with about 520 t for every flight. Eagle's 45,000 t stands for about ten Starship launches (the ship plus the tanker flights that fill it), so a light payload costs one launch, about 4,500 t. Not in Launch Fix. |
| `AtmospherePenalty` | Kinetic launchers lose payload in an atmosphere. `AtmospherePayloadPenalty` lists `launcher id:factor`; payload is multiplied by the factor at `AtmosphereReferencePressure` (1.2), is unchanged in vacuum and is linear in between. Defaults: Rotary Launcher and Magnetic Launch Rails keep 5 %. | A projectile leaving a spin or rail launcher at orbital speed in dense air loses most of it to drag and heating. These launchers belong on airless bodies. |
| `SelfLaunchFuelCheck` | A ship launching without a rocket is blocked when launch fuel + transfer fuel exceed its tanks. | Vanilla lets it go with fuel it cannot hold. |
| `SelfLaunchDv` | For a launch without a rocket, fuel comes from two rocket-equation burns on the mass actually loaded: the climb to low orbit (circular orbital speed at the surface), then the transfer. | Vanilla charges a fixed launch cost based on the minimum transfer fuel, whatever the ship carries. |
| `SelfLaunchCost` | For a launch without a rocket, the launch cost is the loaded fuel minus transfer fuel and leftover. | The total charged then always equals the fuel slider. |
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
  capacity (Sparrow 10.5 t vs 10 t, Hawk 25 vs 25, Falcon 28 vs 20, Eagle 3,150 vs 1,500, Condor 2,400 vs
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
- `LvFullTanks` is new.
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
game unpatched. Only mass changes: crew counts, life support and supply needs are untouched.

## Config

`BepInEx\config\local.solarexpanse.realisticspacecraft.cfg` (created on the first launch). Restart the game
after editing.

| Section | Format | Notes |
|---|---|---|
| `[Engines]` | `exhaustVelocity_km_s, thrust_N` | One entry per engine part. |
| `[Hulls] spacecraft_electric_metis.exhaustVBase` | number | Default 10. |
| `[ResearchExhaustBonus]` | percent | One entry per research. |
| `[Unlocks] ExtraUnlocks` | `research:Action:id`, comma-separated | |
| `[ShipRecipes] <ship id>` | `resource:tonnes`, comma-separated | Resource = id without `id_resource_`. |
| `[ShipRecipes] StripFromParts` | resource names | Default `hel3`. |
| `[LaunchRules]` | `true`/`false` per rule, plus the atmosphere penalty list | `Enabled` is the master switch. See section 5. |
| `[Crew] MassPerPersonTonnes` | tonnes | Default 0.1. Vanilla is 1. See section 6. |

## Build

`src\build.ps1` uses the .NET Framework C# compiler (C# 5) that ships with Windows.
