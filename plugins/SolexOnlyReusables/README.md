# Starting Tech Rules (folder: SolexOnlyReusables)

A BepInEx 5 plugin for Solar Expanse that edits each company's starting tech on a new game, puts the
facilities and modules that vanilla gives everyone for free behind research, and reshapes the start of the
Colonization tech branch. Rules 1–3 only apply to new games; rules 4–5 apply to every game.

1. **Reusable rockets for Solex only.** It removes **Reusable Launch Vehicles** (`research_lv_main3`, which
   unlocks Falcon and Eagle) from every company except Solex. In 2020 only SpaceX (the game's Solex) flew
   reusable boosters.
2. **Techs nobody starts with.** It removes these from every company, Solex included:

   | Tech | ID | What it unlocks now |
   |---|---|---|
   | Solar Cell Arrays | `research_power_solar1` | solar power plant, batteries |
   | In-Situ Resource Utilization | `research_mine_1` | mining module, mobile refinery |
   | Planetary Habitats | `research_lifesup_9` | outpost, habitat, construction equipment |
   | Space Farming (one agency's start save) | `research_agriculture_1` | hydroponic farm, station agriculture module |
   | Materials | `research_category_mat` | alloy smelter, glass factory |
   | Space-Worthy Fibers | `research_mat_fibre1` | polymer factory |
   | Debris Shields (CNSA only) | `research_mat_upgr1` | — |
   | Launch Pad | `research_launch_pad` | launch pad (every company instead **starts with one pad on Earth**, placed by the Realistic Rockets mod) |

   **Dependents are removed too.** Any starting tech that requires one of these goes as well, or the tech
   tree would have holes. In the 2020 start that is only CNSA's **Regolith Sifting**, which needs ISRU.

   **Facilities a company already owns at the start stay** (ESA, for example, starts with 3 solar plants and
   a lab). You just can't build new ones until you research the tech again.

3. **Per-company changes.** These are applied after the two rules above:
   - **Space-station experience for the agencies.** NASA, ESA, CNSA and Roscosmos start with **Modular
     Microgravity Infrastructure** (ISS and Tiangong heritage). NASA, Roscosmos and CNSA also start with a
     **finished station core in Earth orbit** (placed by the Realistic Rockets mod,
     `facility_placements.yaml`), which the plugin names **ISS (Unity)**, **ISS (Zvezda)** and **Tiangong**
     (`[StartAssets] StationNames`; the game shows names in capitals). ESA has no station of its own: its ISS
     part, Columbus, is a module on the US segment. It keeps the tech, so it can add modules once it has a
     station, but it cannot build a core until Spin-Grav Habitation: orbital construction only comes with
     that tech, which is also why the other three are given their first station. Solex has to research the
     tech. A station core comes with its own small habitat and solar array, so it has some crew room and power
     from day one.
   - **Solex loses Improved Reusable Rockets** (`research_lv_upgr3`): −25 % build cost and +25 % build speed
     for Falcon and Eagle. Nothing it starts with depends on it.
   - **NASA and ESA lose Improved Stack Assembly** (`research_lv_upgr1`): −20 % build cost for every rocket.
     The game takes the discount off the prices Realistic Economy sets, so with it a Sparrow costs $32M and a
     Hawk $120M, and without it $40M and $150M. Roscosmos, CNSA and Solex built the cheap rockets of 2020
     (Soyuz ~$35–50M, Proton ~$65M, Long March, Falcon 9); Atlas V ($110–150M), Delta IV Heavy (~$350M) and
     Ariane 5 (~$170M) were the expensive ones. It no longer gates Reusable Launch Vehicles (see
     "Launch Vehicles branch" below), so this costs them money, not years of research.
   - **ESA loses Crewed Flight** (`research_lifesup_1`, unlocks the Crew Compartment Type-S). Europe has never
     flown its own crew vehicle. It starts with **one Crew Compartment Type-S on Earth** instead (placed by
     `facility_placements.yaml`): the Orion it builds with NASA, for which ESA supplies the service module.
     It cannot build more until it researches the tech (1,200,000 work-hours).
   - **NASA starts with one Falcon on Earth** (`[StartAssets] LaunchVehicles`): the Falcon 9 flights it buys
     from SpaceX. NASA still cannot build Falcons. The game gives Falcon a reusability of 0.5, so this one
     rocket lasts a few flights, each at the Realistic Economy per-flight fee.
   - **Solex gains Communication Satellites** (`research_commsats`), which unlocks the commsat facility and
     the Communication Satellite Batch cargo module (`module_commsat`, added by Realistic Rockets): Starlink.
     Realistic Rockets also starts it with 2 satellite units in Earth orbit.
     It already has the prerequisite, Space Telescopes. Teddit creates that module only when it applies its
     YAML, so the plugin rescans the facility list for 90 seconds after each load before locking and granting.

   A tech is only given if the company has all its prerequisites; otherwise it is skipped, with a warning
   in the log.

4. **Colonization branch.** Modular Microgravity Infrastructure is now the root of the Colonization branch
   (it used to sit behind Planetary Habitats):

   ```
   Life Support ── Modular Microgravity Infrastructure (root; agencies start with it)
                     ├── Planetary Habitats (nobody starts with it)
                     │     ├── Regolith Shielding
                     │     └── On-Site 3D Printing
                     └── Spin-Grav Habitation (orbital construction, shipyard, refineries)
                           └── In-Orbit Production ── ...
   ```

5. **Facilities and modules that need research.** In 2020 nobody had off-world mining, construction or
   habitats, orbital shipyards or refineries, or industrial-scale RTGs and batteries, so these are locked
   until a tech unlocks them:

   | Facility / module | Unlocked by | Who starts with it |
   |---|---|---|
   | Mining module (water, volatiles, metal, rare metal, silicon), mobile refinery | In-Situ Resource Utilization | nobody |
   | All ground mines and extractors: metal, ice, rare metal, carbon, silicon, O₂, H₂, N₂, CO₂, noble gas, fuel | Regolith Sifting (needs ISRU) | nobody |
   | Construction equipment (needed to build anything on another body) | Planetary Habitats | nobody |
   | Station core, station solar module, station battery module | Modular Microgravity Infrastructure | agencies |
   | Orbital construction module and facility (needed to build in orbit, new station cores included), orbital shipyard, orbital fuel refinery, station fuel production module | Spin-Grav Habitation | nobody |
   | Mobile habitat | Improved Atmosphere Recycling | nobody |
   | Vehicle assembly (new ones; the one on Earth stays) | On-Site 3D Printing | nobody |
   | Station spacecraft-construction module | In-Orbit Production | nobody |
   | Electrolysis plant, fuel refinery (ground) | Hydrolox | Solex |
   | Batteries (ground) | Solar Cell Arrays | nobody |
   | Radioisotope generator (an industrial-size RTG, not a rover's) | Nuclear Power | NASA |

   On top of this list, **every facility that some research unlocks is locked**. Vanilla forgets the lock on
   several of them (the metal, ice, rare-metal and carbon mines, the mining module, the outpost, the alloy
   smelter...), so in vanilla they were buildable without their research.

   **Still free:** research lab, observatory, probe, space telescope module. The station lab and
   construction modules need a station first. Crew compartment S and the orbital telescope come from techs
   everyone starts with.

   **Hidden content stays hidden.** The game files also contain facilities that vanilla keeps locked with
   nothing unlocking them, so they never appear: "big" mining bases (same names as the mines, 10× output),
   single-resource metal, ice and rare-metal mining modules, 11 resource release stations, an Earth
   helium-3 factory and an Earth fissile extraction facility. They are left that way.

   **Consequence:** NASA, Roscosmos and CNSA start with one station in Earth orbit and can add modules to it (solar,
   battery, lab, construction) by launching them from Earth. Building anything new in orbit, including more
   station cores, needs Spin-Grav Habitation; building on the Moon or another body needs Planetary Habitats.

## Research times

Research runs one tech at a time. Costs below are in work-hours. The game-start speed was measured from
saves: about 57 work-hours per game hour (a lab adds 3). By early 2021 the AI reaches about 100 per hour,
thanks to research-speed techs and observatory boosts.

| Tech | Work-hours | Months at game start (~57/h) | Months at ~100/h |
|---|---|---|---|
| Materials | 648,000 | ~15.5 | ~9 |
| Space-Worthy Fibers (needs Materials) | 1,200,000 | ~29 | ~16.5 |
| Solar Cell Arrays | 1,200,000 | ~29 | ~16.5 |
| In-Situ Resource Utilization | 1,200,000 | ~29 | ~16.5 |
| Launch Pad | 1,200,000 | ~29 | ~16.5 |
| Planetary Habitats (needs the station tech) | 1,200,000 | ~29 | ~16.5 |
| *All six, one after another* | *6,648,000* | *~160 (about 13 years)* | *~91 (about 7.5 years)* |
| Space Farming | 1,200,000 | ~29 | ~16.5 |
| Spin-Grav Habitation (needs the station tech) | 3,000,000 | ~72 | ~41 |
| Regolith Sifting (needs ISRU) | 2,160,000 | ~52 | ~30 |
| Modular Microgravity Infrastructure (Solex only) | 2,160,000 | ~52 | ~30 |
| Improved Stack Assembly (NASA and ESA; 4,080,000 in vanilla) | 1,200,000 | ~29 | ~16.5 |
| Hydrolox (everyone but Solex) | 1,200,000 | ~29 | ~16.5 |
| Nuclear Power (everyone but NASA) | 648,000 | ~15.5 | ~9 |
| Terraforming | 648,000 | ~15.5 | ~9 |
| Improved Atmosphere Recycling | 3,000,000 | ~72 | ~41 |
| On-Site 3D Printing (needs Planetary Habitats) | 3,000,000 | ~72 | ~41 |
| Debris Shields (CNSA) | 1,200,000 | ~29 | ~16.5 |

## How it works

**Starting tech (rules 1–3).** Each start date is a pre-built save. When you start a new game, the game
copies that save and passes it to `GameManager.EndGameToStartLoadFromFileAndModifySaveGameData` just before
loading it. The plugin edits the copy:

1. It removes or adds research in each company's completed research.
2. It removes Falcon and Eagle from the saved vehicle unlocks of companies other than Solex. The game
   re-applies that list after research, so removing only the research would leave the rockets unlocked.

Unlocks are taken back the same way the game itself undoes them (`Company.UnDoUnlockFeature`): facility
IDs for facilities, bonus name + level for bonuses. An unlock that a tech the company still has also grants
is left alone (checked against the live research data, so unlocks Teddit adds later count too). The start save is not always where a company's unlocks end up, so the removable unlocks are also
stripped from each company right after it loads, and kept removed for the first minute of the game.

Loading an existing save never goes through this code.

**Tech tree (rule 4).** Prerequisites are set by Teddit (`TedditMods\RealisticRockets\research.yaml`), but
on the first load after launching the game Teddit only applies them after the new game's starting tech has
been edited. So the plugin sets the same prerequisites itself first (`[TechTree] Requirements`). It also
moves the branch root: in the game's tree, a research is a branch root when its `showInTree` flag is set,
so the plugin swaps that flag, the stage and the position between Planetary Habitats and Modular
Microgravity Infrastructure.

**Launch Vehicles branch.** Four prerequisites change (`[TechTree] Requirements`, and the same in
research.yaml), so that the tree reads the way the technology works:

| Tech | Vanilla prerequisite | Now | Why |
|---|---|---|---|
| Aluminium-Ice Rockets | Reusable Launch Vehicles | Early Launch Systems | Simple solid rockets (aluminium powder and water ice) made on the spot; they owe nothing to reusable boosters. |
| Reusable Launch Vehicles | Improved Stack Assembly | Early Launch Systems | Reuse came from propulsive landing, not from cheaper assembly lines. Stack Assembly (−20 % build cost for every rocket) is now an optional side tech, so research.yaml cuts its cost from 4,080,000 to 1,200,000 work-hours; at the vanilla cost nobody would pick it. |
| Condor | Polynitrogen Fuel + Reusable Launch Vehicles | Polynitrogen Fuel + Improved Reusable Rockets | A fully, rapidly reusable super-heavy needs the mature reuse tech. |
| Modular Rocket Construction | Aluminium-Ice Rockets + On-Site 3D Printing | Reusable Launch Vehicles + On-Site 3D Printing | Its bonus only applies to Falcon and Eagle. |

```
Launch Vehicles ── Early Launch Systems ─┬─ Nuclear Launch Vehicles ── Magpie ── Teratorn
                                         ├─ Aluminium-Ice Rockets
                                         ├─ Improved Stack Assembly
                                         └─ Reusable Launch Vehicles ─┬─ Improved Reusable Rockets ─┬─ Advanced Payload Fairings (also needs Magpie)
                                                                      │                             └─ Condor (also needs Polynitrogen Fuel)
                                                                      └─ Modular Rocket Construction (also needs On-Site 3D Printing)
```

Every line in the drawing is now a real prerequisite. `[TechTree] DisplayParents` only sets the order of the
branches here. It can also draw a research under a tech that is not its prerequisite: the game draws every
research under one of its prerequisites, so the plugin gives it its display parent as its only prerequisite
while the research window builds its nodes, and puts the real ones back as soon as that returns.

The research window itself is laid out in the game's scene: each branch row stores its root and is not
rebuilt from the data, and Teddit only rebuilds rows whose stored root it recognises. So once the window
exists, the plugin re-points that row and its header to Modular Microgravity Infrastructure and respawns
the branch, the same way Teddit rebuilds branches. If that fails, the log says so and the window keeps
the old layout; the research rules are unaffected.

**Facility locks (rule 5).** Each locked facility gets the game's own lock flag
(`FacilityBaseDescriptor.isLocked`). A locked facility can only be built once the company's unlock list
contains it, which happens when a research that unlocks it completes. Which research unlocks what is set in
`research.yaml`.

- **Research finished before the lock existed.** The game applies a research's unlocks only when it
  completes, so a company that finished it earlier (in the start save, or in an older save) would never get
  the facility. For 90 seconds after every load, the plugin grants each company the facility unlocks of the
  research it has already finished.
- **World Government.** It has no research, so it keeps every facility vanilla left unlocked.
- **Saves.** The locks apply to saves too. Facilities you already built stay.
- **Log.** Once a game is loaded, `LogOutput.log` lists every facility vanilla leaves buildable without
  research, what the plugin locked, and what is still free. It also warns about any locked facility that no
  research unlocks.

## Config

`BepInEx\config\hugos.solarexpanse.solexonlyreusables.cfg`

| Setting | Default | Meaning |
|---|---|---|
| `Enabled` | true | Turns rules 1–3 on or off (new games only). |
| `AllowedCompanies` | Solex | Companies that keep Reusable Launch Vehicles. |
| `ResearchIds` | research_lv_main3 | Research removed from everyone else. |
| `VehicleIds` | id_Rocket_RocketType3, id_Rocket_RocketType4 | Falcon and Eagle. |
| `MaxStartYear` | 2030 | Later start dates keep vanilla tech (rules 1–3). 0 = apply to every start. |
| `[AllCompanies] RemoveResearch` | research_power_solar1, research_mine_1, research_lifesup_9, research_agriculture_1, SubBranch_Material, research_launch_pad | Removed from everyone. Research IDs, or a sub-branch name for the whole branch. |
| `[AllCompanies] RemoveDependents` | true | Also remove starting techs that require a removed one. If false, those companies are skipped. |
| `[PerCompany] RemoveResearch` | Solex:research_lv_upgr3, NASA:research_lv_upgr1, ESA:research_lv_upgr1, ESA:research_lifesup_1 | `Company:researchId`, comma-separated. `*` = every company, `!Name` = every company except Name (never the World Government). |
| `[PerCompany] AddResearch` | Solex:research_commsats, !Solex:research_station_modular | Same format; prerequisites required. |
| `[TechTree] Requirements` | station tech → Life Support; Planetary Habitats and Spin-Grav Habitation → station tech; Aluminium-Ice Rockets and Reusable Launch Vehicles → Early Launch Systems; Condor → Polynitrogen Fuel + Improved Reusable Rockets; Modular Rocket Construction → Reusable Launch Vehicles + On-Site 3D Printing | `research=req1+req2`, separated by `;`. Keep in step with research.yaml. |
| `[TechTree] SwapRoot` | research_lifesup_9>research_station_modular | `old>new` branch root swap. Empty = off. |
| `[StartAssets] LaunchVehicles` | NASA:id_Rocket_RocketType3 | Launch vehicles owned on Earth at the start of a new game. `Company:launchVehicleId` or `Company:launchVehicleId*count`, comma-separated. |
| `[StartAssets] StationNames` | NASA=ISS (Unity);Roscosmos=ISS (Zvezda);CNSA=Tiangong | Names of the starting stations. `Company=name`, separated by `;`. |
| `[TechTree] DisplayParents` | the branch order of the Launch Vehicles layout above | `child>parent`, separated by `;`: where a research is drawn, without changing what it needs. Optional `@n` sets its order among the parent's branches. Same sub-branch only. Empty = off. |
| `[FacilityLocks] Enabled` | true | Turns rule 5 on or off (every game). |
| `[FacilityLocks] Facilities` | the list in rule 5 | Facilities to lock besides those some research unlocks. |

## Build

`src\build.ps1` uses the .NET Framework C# compiler (C# 5) that ships with Windows.
