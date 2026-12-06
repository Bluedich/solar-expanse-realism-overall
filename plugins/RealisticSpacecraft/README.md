# Realistic Spacecraft

A BepInEx 5 plugin for Solar Expanse. It works together with the Teddit mod **Realistic Rockets**, which
sets ship masses, tanks and cargo; the full ship table is in that mod's README. This plugin does the three
things Teddit cannot.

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

## Build

`src\build.ps1` uses the .NET Framework C# compiler (C# 5) that ships with Windows.
