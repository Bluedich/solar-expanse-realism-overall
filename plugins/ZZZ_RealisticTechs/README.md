# Realistic Techs

Formerly "Starting Tech Rules" (folder `SolexOnlyReusables`, GUID `hugos.solarexpanse.solexonlyreusables`),
renamed on the user's decision. Its config moved with it: `hugos.solarexpanse.realistictechs.cfg`.

A BepInEx 5 plugin for Solar Expanse that edits each company's starting tech on a new game, puts the
facilities and modules that vanilla gives everyone for free behind research, and reshapes the start of the
Colonization tech branch. Rules 1–3 only apply to new games; rules 4–5 apply to every game. It also gives the
player a year of supplies ([Earth start](#earth-start)).

Three features moved out to their own plugins: the contract-chain rules and cyclical missions from the start
(into **Result-Only Contracts**) and the test company (**Debug Agency**, `plugins\DebugAgency`).

| Feature | Source | Games |
|---|---|---|
| Starting tech (rules 1–3), starting rockets and station names (`[StartAssets]`) | `Plugin.cs` | new games |
| Tech tree: prerequisites, moved unlocks, branch root, draw order, borrowed icons (rule 4, `[TechTree]`) | `Plugin.cs` | every game |
| Facility locks (rule 5, `[FacilityLocks]`) | `Plugin.cs` | every game |
| No free construction on stations (`[Stations]`) | `StationRules.cs` | every game |
| [Earth start](#earth-start) supplies | `EarthStart.cs` | new games |

1. **Reusable rockets for Solex only, and only Falcon.** It removes **Reusable Launch Vehicles**
   (`research_lv_main3`) from every company except Solex. In 2020 only SpaceX (the game's Solex) flew
   reusable boosters.

   **Falcon and Eagle are two research steps.** In vanilla that one research unlocks both. Now it unlocks
   only Falcon, and Eagle comes from **Superheavy Launch** (`research_lv_main2`), a research vanilla leaves
   hidden and empty, placed right after it (1,500,000 work-hours; vanilla 4,080,000). Landing a Falcon 9
   booster (2015) did not give SpaceX a Super Heavy: that first flew in 2023 and was first caught in 2024.
   Solex starts with the first step only, so it has to research Eagle, and until then it cannot launch a
   Stratos. Superheavy Launch is also the **bottleneck of the reusable line** (the user's decision):
   Improved Reusable Rockets and Modular Rocket Construction need it, and through them Advanced Payload
   Fairings and Condor. Saves made before this change keep the rockets their companies already had.
2. **Techs nobody starts with.** It removes these from every company, Solex included:

   | Tech | ID | What it unlocks now |
   |---|---|---|
   | Solar Cell Arrays | `research_power_solar1` | solar power plant, batteries |
   | In-Situ Resource Utilization | `research_mine_1` | mining module, mobile refinery (the ground mines are free) |
   | Planetary Habitats | `research_lifesup_9` | outpost, habitat |
   | Space Farming (one agency's start save) | `research_agriculture_1` | hydroponic farm, station agriculture module |
   | Materials | `research_category_mat` | alloy smelter, glass factory |
   | Space-Worthy Fibers | `research_mat_fibre1` | polymer factory |
   | Debris Shields (CNSA only) | `research_mat_upgr1` | — |
   | Launch Pad | `research_launch_pad` | launch pad (every company instead **starts with one pad on Earth**, placed by Realistic Economy's Teddit data) |

   **Dependents are removed too.** Any starting tech that requires one of these goes as well, or the tech
   tree would have holes. In the 2020 start that is only CNSA's **Regolith Sifting**, which needs ISRU.

   **Facilities a company already owns at the start stay** (ESA, for example, starts with 3 solar plants).
   You just can't build new ones until you research the tech again. ESA's start-save lab is removed by
   Realistic Economy (`[Research] RemoveStartingLabs`), not by this plugin.

3. **Per-company changes.** These are applied after the two rules above:
   - **Space-station experience for the agencies.** NASA, ESA, CNSA and Roscosmos start with **Modular
     Microgravity Infrastructure** (ISS and Tiangong heritage). NASA, Roscosmos and CNSA also start with a
     **finished station core in Earth orbit** (placed by Realistic Economy's Teddit data,
     `facility_placements.yaml`), which the plugin names **ISS (Unity)**, **ISS (Zvezda)** and **Tiangong**
     (`[StartAssets] StationNames`; the game shows names in capitals). ESA has no station of its own: its ISS
     part, Columbus, is a module on the US segment. It keeps the tech, so it can add modules once it has a
     station, but it cannot build a core until Orbital Construction: orbital construction only comes with
     that tech, which is also why the other three are given their first station. Solex has to research the
     tech. A station core comes with its own small habitat and solar array, so it has some crew room and power
     from day one. The tech also unlocks the **Habitat Module** (`module_station_habitat`, On-Site 3D Printing
     in vanilla), so the agencies can add crew quarters to their station from the start.
   - **Solex loses Improved Reusable Rockets** (`research_lv_upgr3`): −25 % build cost and +25 % build speed
     for Falcon and Eagle. Nothing it starts with depends on it.
   - **Solex loses Space Telescopes** (`research_observation_3`, the user's decision). It is the
     satellite-applications tech of the 2020 agencies: the space telescope module, and the observation and
     navigation satellites (Realistic Economy's Teddit data). SpaceX built none of them in 2020. Solex still receives the
     telescope the First Orbit contract hands out (with a Hawk: Result-Only Contracts, "First Orbit hands out a Hawk"). Exoplanet
     Detection, which needs it, goes with it if Solex had it.
   - **NASA and ESA lose Improved Stack Assembly** (`research_lv_upgr1`): half the build cost and twice the
     build speed for every launch vehicle and spacecraft (Realistic Spacecraft, "Build rules"; −20 % cost for
     rockets only in vanilla). The game takes the discount off the prices Realistic Economy sets, which are
     four times the real ones: with it a Sparrow costs $150M and a Hawk $300M, without it $300M and $600M.
     Solex has it and a company bonus of its own, and pays the listed $75M. Roscosmos, CNSA and Solex built the cheap rockets of 2020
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
     the Communication Satellite Batch cargo module (`module_commsat`, added by Realistic Economy's Teddit data): Starlink.
     Realistic Economy's Teddit data also starts it with 2 satellite units in Earth orbit.
     Its prerequisite is now the Observation root instead of Space Telescopes (`[TechTree] Requirements`
     and research.yaml): communication satellites owe nothing to space telescopes (Telstar flew in 1962,
     Hubble in 1990), and Solex no longer has Space Telescopes. Teddit creates that module only when it applies its
     YAML, so the plugin rescans the facility list for 90 seconds after each load before locking and granting.
   - **NASA, ESA and CNSA gain Centaur** (`research_sc_centaur`), **NASA and CNSA gain Perseus**
     (`research_sc_perseus`). Both are new Spacecraft-branch researches of Realistic Spacecraft (its DATA.md has the
     table): a hydrolox upper stage (Centaur, Ariane 5's ESC-A, Long March 5's second stage) and robotic landers
     (Curiosity, Perseverance, Chang'e 3 to 5) were in service at those agencies in 2020. Realistic Spacecraft
     creates the two researches before the start save is edited; without it they do not exist yet on the first
     load and the log says "research ... not found; not added".

   A tech is only given if the company has all its prerequisites; otherwise it is skipped, with a warning
   in the log.

4. **Colonization branch.** Modular Microgravity Infrastructure is now the root of the Colonization branch
   (it used to sit behind Planetary Habitats):

   ```
   Life Support ── Modular Microgravity Infrastructure (root; agencies start with it)
                     ├── Planetary Habitats (nobody starts with it)
                     │     ├── Regolith Shielding
                     │     └── On-Site 3D Printing
                     └── Orbital Construction (new: building in orbit, station construction module, refineries, medium orbital storage)
                           ├── In-Orbit Production ── Orbital Gas Extractor
                           ├── Expanded Orbital Storage (new: large orbital storage)
                           └── Spin-Grav Habitation ── Modular Spin-Grav Infrastructure
   ```

   The Orbital Construction line is the user's tree (2026-12-12): building in orbit comes before living in spun
   habitats, so the new research takes Spin-Grav Habitation's place and the construction and fuel-production unlocks
   this mod had put there; Spin-Grav Habitation keeps its vanilla unlock (the 0g colony). Realistic Storage's
   orbital and station storage follows the same line (the user's decision, 2026-12-13): the small orbital kits and the
   Stowage Module come with Modular Microgravity Infrastructure (so the agencies have them from the start), the medium
   sizes with Orbital Construction, the large ones with Expanded Orbital Storage. Ground storage (tanks, yards, warehouses) needs no research: it
   existed in 2020 (the user's decision). Realistic Storage on its own puts every size on Modular Microgravity
   Infrastructure (its `research.yaml`, 2026-12-15); this mod's entry for that research therefore replaces its unlocks
   (`replaceUnlocks: true`, vanilla's station construction listed again) to take the medium and large sizes off it. Modular Spin-Grav Infrastructure is drawn under Spin-Grav Habitation and
   needs it, and still needs In-Orbit Production as in vanilla. The two new research are created by Teddit
   (`research.yaml`), each with its own icon (`icons/`, chosen by the user from three drawn options).

5. **Facilities and modules that need research.** In 2020 nobody had off-world mining modules, construction
   or habitats, orbital shipyards or refineries, or industrial-scale RTGs and batteries, so these are locked
   until a tech unlocks them:

   | Facility / module | Unlocked by | Who starts with it |
   |---|---|---|
   | Mining module (water, volatiles, metal, rare metal, silicon), mobile refinery | In-Situ Resource Utilization | nobody |
   | Station core, station habitat, solar and battery modules; Orbital Tank and Cargo Rack kits, Stowage Module (Realistic Storage) | Modular Microgravity Infrastructure | agencies |
   | Orbital construction module and facility (needed to build in orbit, new station cores included), station construction module (moved from In-Orbit Production, the user's decision), orbital fuel refinery, station fuel production module | Orbital Construction | nobody |
   | Propellant Depot, Cargo Hub, Logistics Module (Realistic Storage; ground storage is free) | Orbital Construction | nobody |
   | Depot Complex, Freight Terminal, Logistics Hub Module | Expanded Orbital Storage | nobody |
   | Mobile habitat | Improved Atmosphere Recycling | nobody |
   | Station spacecraft-construction module, orbital shipyard (moved from Spin-Grav Habitation, the user's decision; In-Orbit Production now follows Orbital Construction) | In-Orbit Production | nobody |
   | Electrolysis plant, fuel refinery (ground) | Hydrolox | Solex |
   | Batteries (ground) | Solar Cell Arrays | nobody |
   | Radioisotope generator (an industrial-size RTG, not a rover's) | Nuclear Power | NASA |
   | Space telescope module, observation and navigation satellites (modules and orbit facilities) | Space Telescopes | agencies |
   | Orbital data centre (module and orbit facility) | Orbital Data Centres (new research after Communication Satellites) | nobody |

   On top of this list, **every facility that some research unlocks is locked**, except those in
   `[FacilityLocks] KeepFree`. Vanilla forgets the lock on several of them (the mining module, the outpost,
   the alloy smelter...), so in vanilla they were buildable without their research.

   **The Carbon Power Plant is free** (the user's decision). Vanilla locks it behind Carbon Release, a
   terraforming research; burning fuel for power is the oldest power technology there is and needs none.
   `[FacilityLocks] Unlock` clears the game's lock for everyone, and research.yaml takes it off Carbon
   Release (which keeps the CO₂ splitter and the Hydrogen Power Plant), because the plugin locks whatever a
   research unlocks. It is the only power plant a company can build before Solar Cell Arrays. It burns
   3.9 t of volatiles and 10.4 t of oxygen a day, whatever the load, and produces nothing without them.

   **Still free:** research lab, observatory, probe, and also **every ground mine
   and extractor** (metal, ice, rare metal, carbon, silicon, O₂, H₂, N₂, CO₂, noble gas, fuel) and the
   **vehicle assembly**, as in vanilla. **Construction Equipment** is free too: it was locked behind
   Planetary Habitats for a while, but the game needs one on a body to build anything there, Earth
   included, so nobody could build at all. It is in `KeepFree`, every company starts with ten on Earth,
   and what slows building on other bodies is its 50 t mass and 30-person crew (Realistic Economy's Teddit data
   README, "Construction crews"). They were locked behind Regolith Sifting and On-Site 3D Printing for
   a while; that was reverted (the user's decision) because Realistic Economy's staff numbers and build
   costs already make them hard to exploit early, so a research gate on top is not needed. No research
   lists them any more, and `KeepFree` makes sure the plugin never locks them: vanilla's ISRU lists four of
   the mines until Teddit has patched it, and a lock set in that window would stay. The station lab
   module needs a station first. Crew compartment S and the orbital telescope come from techs
   the agencies start with; the space telescope module, free in vanilla, now needs Space Telescopes too.

   **The station Construction Module** (`module_station_construction`) is free in vanilla: no research
   lists it. It is now locked and comes with In-Orbit Production (the user's decision), next to the
   Spacecraft Construction Module. It gives a station the construction-equipment ability, i.e. turns it
   into a building site, and no station of 2020 was one: the ISS and Tiangong were assembled by docking
   modules finished on the ground.

   **No free construction capacity on stations** (`StationRules.cs`, `[Stations] FreeConstruction`). When a
   station core is finished, vanilla adds a hidden, prebuilt **Orbital Construction** facility
   (`build_space_construction`) to the new station, so every station can build modules in place from its
   first day. It comes from the interstellar shipyard code, which the station core inherits
   (`InterstellarConstructionFacility.OnBuildInternal`). That made the two research gates above pointless
   for stations. The plugin switches the hidden facility off on every station, in saves too (the user's
   decision). It is switched off rather than removed because the game adds it back on load. A station now
   grows as the ISS did, by modules built elsewhere and delivered as cargo, until it has a Construction
   Module; a rotating station needs one to build its extra segments. The interstellar shipyard keeps its
   facility.

   **Hidden content stays hidden.** The game files also contain facilities that vanilla keeps locked with
   nothing unlocking them, so they never appear: "big" mining bases (same names as the mines, 10× output),
   single-resource metal, ice and rare-metal mining modules, 11 resource release stations, an Earth
   helium-3 factory and an Earth fissile extraction facility. They are left that way.

   **Consequence:** NASA, Roscosmos and CNSA start with one station in Earth orbit and can add modules to it (solar,
   battery, habitat, lab) by launching them from Earth. Building anything new in orbit, including more
   station cores, needs Orbital Construction; building on the Moon or another body needs Planetary Habitats.

## Earth start

New games only (`src\EarthStart.cs`). Like the starting rockets and station names (`[StartAssets]`), it is set
up by the starting-tech edit, so it is off when `[General] Enabled` is false or the start date is after
`MaxStartYear`.

**Supplies for a year** (the user's decision). Only the player's staff eat
(`ObjectInfoData.UpdateLifeSupport` returns for every other company), and with the realistic worker
counts the player starts with over 11,000 people on Earth. The player gets what they eat in 365 days, by
the game's own figure (`ObjectInfoData.GetSupplyDemandPerDay`, which includes the company's life-support
bonuses, the difficulty setting and Earth's habitability). Teddit adds the starting staff slightly after
the companies load, so for the first two minutes the amount follows the demand upward. The log line
`Earth start: <company> (player): staff on Earth eat ...` gives the daily rate and the total. AI
companies get nothing: they would only sell it.

**Starting power stays solar.** Replacing each company's Solar Arrays on Earth with one Carbon Power
Plant was tried and reverted (the user's decision). The plant burns its full fuel rate every day at any
load, every company would need a fuel stock, and the game's AI never deals with power-plant fuel (when it
needs power it only picks plants without a fuel input, `EnergySupplyPriorityGate`), so the plugin would
have had to keep the AI's plants fuelled for free. The Solar Arrays of the start saves need none of that.
The Carbon Power Plant is still free to build (rule 5).

## Research times

Research runs one tech at a time. Costs below are in work-hours. The game-start speed was measured from
saves: about 57 work-hours per game hour (a lab adds 3). By early 2021 the AI reaches about 100 per hour,
thanks to research-speed techs and observatory boosts.

Realistic Economy now multiplies each company's speed by its research speed (Solex 100 %, NASA 120 %, CNSA
49 %, ESA 30 %, Roscosmos 24 %; its README, "Research"), so the months below are Solex's.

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
| Orbital Construction (new; needs the station tech) | 3,000,000 | ~72 | ~41 |
| Spin-Grav Habitation (needs Orbital Construction) | 3,000,000 | ~72 | ~41 |
| Expanded Orbital Storage (new; needs Orbital Construction; Modular Spin-Grav Infrastructure's cost) | 5,520,000 | ~133 | ~76 |
| Regolith Sifting (needs ISRU; mining bonus only) | 2,160,000 | ~52 | ~30 |
| Reusable Launch Vehicles (Falcon; everyone but Solex) | 4,800,000 | ~115 | ~66 |
| Superheavy Launch (Eagle; needs the one above) | 1,500,000 (vanilla 4,080,000; with Stratos at the same cost, about 6 years: this plugin's `research.yaml`) | ~36 | ~21 |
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
   Solex keeps only the ones a research it starts with unlocks, so it loses Eagle.

Teddit moves Eagle to Superheavy Launch (research.yaml), but too late for a new game's start, so the plugin
moves the unlock itself first (`[TechTree] MoveUnlocks`) and un-hides that research.

Unlocks are taken back the same way the game itself undoes them (`Company.UnDoUnlockFeature`): facility
IDs for facilities, bonus name + level for bonuses. An unlock that a tech the company still has also grants
is left alone (checked against the live research data, so unlocks Teddit adds later count too). The start save is not always where a company's unlocks end up, so the removable unlocks are also
stripped from each company right after it loads, and kept removed for the first minute of the game.

Loading an existing save never goes through this code.

**Tech tree (rule 4).** Prerequisites are set by Teddit (this plugin's `research.yaml`), but
on the first load after launching the game Teddit only applies them after the new game's starting tech has
been edited. So the plugin sets the same prerequisites itself first (`[TechTree] Requirements`). It also
moves the branch root: in the game's tree, a research is a branch root when its `showInTree` flag is set,
so the plugin swaps that flag, the stage and the position between Planetary Habitats and Modular
Microgravity Infrastructure.

**Launch Vehicles branch.** Six prerequisites change (`[TechTree] Requirements`, and the same in
research.yaml), so that the tree reads the way the technology works:

| Tech | Vanilla prerequisite | Now | Why |
|---|---|---|---|
| Aluminium-Ice Rockets | Reusable Launch Vehicles | Early Launch Systems | Simple solid rockets (aluminium powder and water ice) made on the spot; they owe nothing to reusable boosters. |
| Reusable Launch Vehicles | Improved Stack Assembly | Early Launch Systems | Reuse came from propulsive landing, not from cheaper assembly lines. Stack Assembly (half the build cost and twice the build speed for every launch vehicle and spacecraft) is now an optional side tech, so research.yaml cuts its cost from 4,080,000 to 1,200,000 work-hours; at the vanilla cost nobody would pick it. |
| Superheavy Launch | none (hidden, unused) | Reusable Launch Vehicles | It now unlocks Eagle; a reusable super-heavy builds on the first reusable booster. |
| Improved Reusable Rockets | Reusable Launch Vehicles | Superheavy Launch | Its bonus covers Falcon and Eagle, so it comes once both exist. This puts everything later in the reusable line behind Eagle. |
| Condor | Polynitrogen Fuel + Reusable Launch Vehicles | Polynitrogen Fuel + Improved Reusable Rockets | A fully, rapidly reusable super-heavy needs the mature reuse tech. |
| Modular Rocket Construction | Aluminium-Ice Rockets + On-Site 3D Printing | Superheavy Launch + On-Site 3D Printing | Its bonus only applies to Falcon and Eagle. |

```
Launch Vehicles ── Early Launch Systems ─┬─ Nuclear Launch Vehicles ── Magpie ── Teratorn
                                         ├─ Aluminium-Ice Rockets
                                         ├─ Improved Stack Assembly
                                         └─ Reusable Launch Vehicles ── Superheavy Launch ─┬─ Improved Reusable Rockets ─┬─ Advanced Payload Fairings (also needs Magpie)
                                              (Falcon)                  (Eagle)            │                             └─ Condor (also needs Polynitrogen Fuel)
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

**Research created by Teddit: empty unlock** (`src/ResearchUnlockFix.cs`). A bug fix, not a rule. Teddit makes
a research with `ScriptableObject.CreateInstance`, so it keeps the empty main unlock the constructor gives it, whose
item ID is null (vanilla research is loaded by Unity, which never leaves a string null). The game's
`ResearchManager.FindResearchForProductionItem` (which research unlocks this ship, rocket or facility?) compares every
research's unlock IDs without a null check, so it threw for any item that no vanilla research before the Teddit ones
unlocks. The AI asks it when it picks a ship for a flight (`CompanyBehaviour.FindSuitableSpacecraftForFlight`): each
throw ended that flight plan, and one session logged 151,000 NullReferenceExceptions in `Player.log` (2026-12-13).
Before that method runs, the plugin gives every unlock without an item ID an empty one, as on vanilla research. It
rescans when the number of research changes and every 10 seconds, and logs "Research unlocks: N unlock(s) without an
item ID ...".

**Game hooks.** The plugin does not include `shared\LeaveFix.cs` (CLAUDE.md, "Gotchas"). Every method it patches
was checked: those with try blocks end each block with a `leave` that points right behind the block, so
patching them changes no exit. Check again before adding a patch.

| Method | Patch | Used by | try blocks |
|---|---|---|---|
| `GameManager.EndGameToStartLoadFromFileAndModifySaveGameData` | prefix | starting tech | 1, fine |
| `Company.ExtractFromSaveGameData` (interface method) | prefix, postfix | tech tree, unlock strip/grant, start assets, Earth start, facility grants | 24, fine |
| `ObjectInfoManager.Update` | postfixes, each on its own timer | late unlock strip, facility locks, tree UI, start assets, Earth start, station rules, icons | none |
| `ResearchTreeTypeStageUIElement.SetData` | prefix, finalizer | `[TechTree] DisplayParents` | 2, fine |
| `ResearchManager.FindResearchForProductionItem` | prefix | empty research unlocks | none |

## Config

`BepInEx\config\hugos.solarexpanse.realistictechs.cfg`

| Setting | Default | Meaning |
|---|---|---|
| `Enabled` | true | Turns rules 1–3, `[StartAssets]` and the Earth-start supplies on or off (new games only). The other rules have their own switches. |
| `AllowedCompanies` | Solex | Companies that keep Reusable Launch Vehicles. |
| `ResearchIds` | research_lv_main3 | Research removed from everyone else. |
| `VehicleIds` | id_Rocket_RocketType3, id_Rocket_RocketType4 | Falcon and Eagle. Solex keeps only those its starting research unlocks. |
| `MaxStartYear` | 2030 | Later start dates keep vanilla tech (rules 1–3) and get no `[StartAssets]` or Earth-start supplies. 0 = apply to every start. |
| `[AllCompanies] RemoveResearch` | research_power_solar1, research_mine_1, research_lifesup_9, research_agriculture_1, SubBranch_Material, research_launch_pad | Removed from everyone. Research IDs, or a sub-branch name for the whole branch. |
| `[AllCompanies] RemoveDependents` | true | Also remove starting techs that require a removed one. If false, those companies are skipped. |
| `[PerCompany] RemoveResearch` | Solex:research_lv_upgr3, Solex:research_observation_3, NASA:research_lv_upgr1, ESA:research_lv_upgr1, ESA:research_lifesup_1 | `Company:researchId`, comma-separated. `*` = every company, `!Name` = every company except Name (never the World Government). |
| `[PerCompany] AddResearch` | Solex:research_commsats, !Solex:research_station_modular, NASA/ESA/CNSA:research_sc_centaur, NASA/CNSA:research_sc_perseus | Same format; prerequisites required. The ship researches are created by Realistic Spacecraft's Teddit data (its README has the table and the reasons): a hydrolox upper stage and robotic landers were in service at those agencies in 2020. |
| `[TechTree] Requirements` | station tech → Life Support; Planetary Habitats and Orbital Construction → station tech; Spin-Grav Habitation, In-Orbit Production and Expanded Orbital Storage → Orbital Construction; Modular Spin-Grav Infrastructure → Spin-Grav Habitation + In-Orbit Production; Aluminium-Ice Rockets and Reusable Launch Vehicles → Early Launch Systems; Superheavy Launch → Reusable Launch Vehicles; Improved Reusable Rockets → Superheavy Launch; Condor → Polynitrogen Fuel + Improved Reusable Rockets; Modular Rocket Construction → Superheavy Launch + On-Site 3D Printing; Communication Satellites → Observation (root); Stratos → Centaur + Superheavy Launch, Selene → Spacecraft, Hermes → Selene (the Spacecraft branch of Realistic Spacecraft) | `research=req1+req2`, separated by `;`. Keep in step with research.yaml. |
| `[TechTree] MoveUnlocks` | id_Rocket_RocketType4:research_lv_main3>research_lv_main2 | `unlockedId:fromResearch>toResearch`, separated by `;`. Moves an unlock and un-hides the target research. Keep in step with research.yaml. |
| `[TechTree] SwapRoot` | research_lifesup_9>research_station_modular | `old>new` branch root swap. Empty = off. |
| `[StartAssets] LaunchVehicles` | NASA:id_Rocket_RocketType3 | Launch vehicles owned on Earth at the start of a new game. `Company:launchVehicleId` or `Company:launchVehicleId*count`, comma-separated. |
| `[StartAssets] StationNames` | NASA=ISS (Unity);Roscosmos=ISS (Zvezda);CNSA=Tiangong | Names of the starting stations. `Company=name`, separated by `;`. |
| `[StartAssets] SupplyDays` | 365 | The player starts with the supplies its staff on Earth eat in this many days. 0 = off. |
| `[Stations] FreeConstruction` | false | `true` gives stations back vanilla's hidden, free Orbital Construction facility. Applies to saves; switching back takes effect within seconds. |
| `[TechTree] BorrowIcons` | Perseus = its spacecraft (Centaur and Artemis set their plain ship picture with Teddit's `icon:` in Realistic Spacecraft's research.yaml: their ships now show a variant badge) (the source may be a spacecraft id: its picture becomes the icon) | `research=iconSource`, separated by `;`: a research without an icon (Teddit gives one it creates an icon only from an image file) shows another one's. Its sprite, landscape sprite and sprite id are copied once the research exists (from a spacecraft: its picture as the sprite only, the landscape sprite stays empty as on every vanilla research, or the detail panel shows the square picture); log line `Tech tree: <research> uses the icon of <source>.` (`... uses the picture of the spacecraft <source>.` for a spacecraft source). A missing research or source is retried, every second at first and every 10 s at most; after 10 minutes the log warns once about a research that exists but whose source does not |
| `[TechTree] DisplayParents` | the branch order of the Launch Vehicles layout above, and of the Colonization branch (Planetary Habitats over Orbital Construction; In-Orbit Production, Expanded Orbital Storage, Spin-Grav Habitation; Modular Spin-Grav Infrastructure under Spin-Grav Habitation) | `child>parent`, separated by `;`: where a research is drawn, without changing what it needs. Optional `@n` sets its order among the parent's branches. Same sub-branch only. Empty = off. |
| `[FacilityLocks] Enabled` | true | Turns rule 5 on or off (every game). |
| `[FacilityLocks] Facilities` | the list in rule 5 | Facilities to lock besides those some research unlocks. |
| `[FacilityLocks] KeepFree` | the ground mines and extractors, vehicle assembly, Construction Equipment (`module_construction`) | Facilities the plugin never locks. |
| `[FacilityLocks] Unlock` | build_power_carbon | Facilities vanilla locks behind research that everyone can build here. Take the unlock off the research in research.yaml too. |

## Build

`src\build.ps1` uses the .NET Framework C# compiler (C# 5) that ships with Windows. It compiles `Plugin.cs`,
`StationRules.cs` and `EarthStart.cs` into `RealisticTechs.dll`. An optional argument sets the output path.
