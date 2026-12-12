# Starting Tech Rules (folder: SolexOnlyReusables)

The log and the cfg header call it "Starting Tech Rules"; the folder, the DLL and the GUID
(`hugos.solarexpanse.solexonlyreusables`, hence the cfg file name) keep the old name, Solex-Only Reusable Rockets.

A BepInEx 5 plugin for Solar Expanse that edits each company's starting tech on a new game, puts the
facilities and modules that vanilla gives everyone for free behind research, and reshapes the start of the
Colonization tech branch. Rules 1–3 only apply to new games; rules 4–5 apply to every game. It also gives the
player a year of supplies ([Earth start](#earth-start)) and adds a test company, the
[Debug Agency](#debug-agency).

Over time it has taken on rules that have little to do with starting tech, so the name no longer covers all of it:

| Feature | Source | Games |
|---|---|---|
| Starting tech (rules 1–3), starting rockets and station names (`[StartAssets]`) | `Plugin.cs` | new games |
| Tech tree: prerequisites, moved unlocks, branch root, draw order, borrowed icons (rule 4, `[TechTree]`) | `Plugin.cs` | every game |
| Facility locks (rule 5, `[FacilityLocks]`) | `Plugin.cs` | every game |
| No free construction on stations (`[Stations]`) | `StationRules.cs` | every game |
| [Earth start](#earth-start) supplies | `EarthStart.cs` | new games |
| [Cyclical missions from the start](#cyclical-missions-from-the-start) | `CyclicalMissions.cs` | every game |
| [Space Dock contract removed](#space-dock-contract-removed), [First Orbit hands out a Hawk](#first-orbit-hands-out-a-hawk) | `ContractRules.cs` | every game |
| [Debug Agency](#debug-agency) | `DebugAgency.cs` | games started as it |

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
   | Launch Pad | `research_launch_pad` | launch pad (every company instead **starts with one pad on Earth**, placed by the Realistic Rockets mod) |

   **Dependents are removed too.** Any starting tech that requires one of these goes as well, or the tech
   tree would have holes. In the 2020 start that is only CNSA's **Regolith Sifting**, which needs ISRU.

   **Facilities a company already owns at the start stay** (ESA, for example, starts with 3 solar plants).
   You just can't build new ones until you research the tech again. ESA's start-save lab is removed by
   Realistic Economy (`[Research] RemoveStartingLabs`), not by this plugin.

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
     from day one. The tech also unlocks the **Habitat Module** (`module_station_habitat`, On-Site 3D Printing
     in vanilla), so the agencies can add crew quarters to their station from the start.
   - **Solex loses Improved Reusable Rockets** (`research_lv_upgr3`): −25 % build cost and +25 % build speed
     for Falcon and Eagle. Nothing it starts with depends on it.
   - **Solex loses Space Telescopes** (`research_observation_3`, the user's decision). It is the
     satellite-applications tech of the 2020 agencies: the space telescope module, and the observation and
     navigation satellites (Realistic Rockets). SpaceX built none of them in 2020. Solex still receives the
     telescope the First Orbit contract hands out (with a Hawk, see "First Orbit hands out a Hawk"). Exoplanet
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
     the Communication Satellite Batch cargo module (`module_commsat`, added by Realistic Rockets): Starlink.
     Realistic Rockets also starts it with 2 satellite units in Earth orbit.
     Its prerequisite is now the Observation root instead of Space Telescopes (`[TechTree] Requirements`
     and research.yaml): communication satellites owe nothing to space telescopes (Telstar flew in 1962,
     Hubble in 1990), and Solex no longer has Space Telescopes. Teddit creates that module only when it applies its
     YAML, so the plugin rescans the facility list for 90 seconds after each load before locking and granting.
   - **NASA, ESA and CNSA gain Centaur** (`research_sc_centaur`), **NASA and CNSA gain Perseus**
     (`research_sc_perseus`). Both are new Spacecraft-branch researches of Realistic Rockets (its README has the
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
                     └── Spin-Grav Habitation (orbital construction, refineries)
                           └── In-Orbit Production ── ...
   ```

5. **Facilities and modules that need research.** In 2020 nobody had off-world mining modules, construction
   or habitats, orbital shipyards or refineries, or industrial-scale RTGs and batteries, so these are locked
   until a tech unlocks them:

   | Facility / module | Unlocked by | Who starts with it |
   |---|---|---|
   | Mining module (water, volatiles, metal, rare metal, silicon), mobile refinery | In-Situ Resource Utilization | nobody |
   | Station core, station habitat, solar and battery modules | Modular Microgravity Infrastructure | agencies |
   | Orbital construction module and facility (needed to build in orbit, new station cores included), orbital fuel refinery, station fuel production module | Spin-Grav Habitation | nobody |
   | Mobile habitat | Improved Atmosphere Recycling | nobody |
   | Station construction module, station spacecraft-construction module, orbital shipyard (moved from Spin-Grav Habitation, the user's decision) | In-Orbit Production | nobody |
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
   and what slows building on other bodies is its 50 t mass and 30-person crew (Realistic Rockets
   README, "Construction crews"). They were locked behind Regolith Sifting and On-Site 3D Printing for
   a while; that was reverted (the user's decision) because Realistic Rockets' staff numbers and build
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
   station cores, needs Spin-Grav Habitation; building on the Moon or another body needs Planetary Habitats.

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

## Cyclical missions from the start

Every game, saves included (`src\CyclicalMissions.cs`, `[Missions] CyclicalFromStart`).

Cyclical (repeating) missions are an interface unlock per company (`EUnlockUIElement.CyclicalMission`,
checked by the Missions window and by the destination tab of the mission planner). In vanilla the only
thing that grants it is the reward of the **Space Dock** contract, a step of the tutorial chain after the
lunar landing, which asks for an orbital shipyard in Earth orbit. In vanilla that is a short wait. Here the
orbital construction module needs Spin-Grav Habitation (3,000,000 work hours) and the shipyard In-Orbit Production
after it (4,800,000 more); nobody starts with either, so repeating cargo runs would have been years away.

Nothing about a repeating route depends on a shipyard: scheduled resupply flights (Progress, Dragon, Cygnus
to the ISS) were routine in 2020, and the tanker flights that refuel Stratos in low orbit are the same kind
of mission. So every company has the unlock from the first day (the user's decision). The plugin writes it
the way `Company.UnlockFeature` does, checks every few seconds, and logs
`Cyclical missions: unlocked for <companies>.` when it adds it.

## Space Dock contract removed

Every game, saves included (`src\ContractRules.cs`, `[Contracts] RemoveSpaceDock`; the user's decision).

Vanilla chain: Lunar Landing → **Space Dock** → Moonbase Alpha. Space Dock is also one of the two parts that
open Humans on Mars (the other is Preparation for Human Landing on Mars 2). It asks for an orbital
construction module and an orbital shipyard in Earth orbit, which here need Spin-Grav Habitation and In-Orbit Production, so the Moon
base, which needs nothing in orbit, would have waited years behind a shipyard. With cyclical missions given
to everyone (above), the contract had nothing left to give but that delay.

What the plugin does:

- **Splice.** A contract reward "unlock contract" starts the named contract for the company. In every
  contract whose rewards open Space Dock (only Lunar Landing), that reward is replaced by Space Dock's own
  contract rewards: Moonbase Alpha, and Space Dock's part of Humans on Mars. The game counts those parts per
  contract definition, so the part still has to be handed out. Nothing opens Space Dock any more.
- **Companies that already have it active** (start saves, older saves) get it cancelled with the game's own
  cancel (the state of the Decline button, shown in no list) and receive the same two rewards. Companies
  that completed it are not touched.
- A cancelled Space Dock can never pay out (`FinishContractForCompany` is skipped for it).

Dropped with it: its money reward (1,600,000 in vanilla's contract data, before MoneyScale). Humans on Mars
no longer asks for a spacecraft built in Earth orbit either (the Result-Only Contracts plugin), so no contract in the chain
requires the shipyard.

Log lines: `Contract rules: Space Dock removed from the contract chain. contract_tutorial_moonlanding now
opens: contract_moon_moonbase, contract_mars_marslanding (part).` once per game session, and
`Contract rules: <company> had Space Dock active; cancelled it and opened what it led to.` per company.
Turning the setting off needs a game restart and does not bring back a cancelled contract.

## First Orbit hands out a Hawk

`src\ContractRules.cs`, `[Contracts] FirstOrbitLaunchVehicle`. First Orbit, the first contract, gives a company a
Sparrow and a space telescope when it accepts the contract, and asks for the telescope in Earth orbit. The
telescope is now a 25 t module (Realistic Rockets: a Hubble-class observatory needed a 15–20 t-to-LEO launcher),
which a Sparrow (10 t) cannot lift, so the contract hands out a Hawk (25 t) instead. This matters most for
Solex, which no longer has Space Telescopes: the contract's telescope is the only one it gets without the
research.

The gift is written into the contract definition on the first frames of every game session, before anyone can
accept the contract. A company that accepted it earlier keeps the Sparrow it was given. Log line:
`Contract rules: First Orbit now hands out id_Rocket_RocketType7 instead of id_Rocket_RocketType1 (the space
telescope is a 25 t module).`

## Debug Agency

A sixth company on the new-game screen, for testing: **every research finished and $100B**. It is not part
of the realism rules, and rules 1–3 do not apply to it. It is a tool for trying a late-game facility, ship or
price without first playing through the research tree.

| | |
|---|---|
| Research | Everything in the research tree is finished, so every facility, rocket, ship, component and bonus it unlocks is available. The roughly 30 research entries the game hides (cut content that nothing unlocks) are left out; `IncludeHiddenResearch` adds them. |
| Money | $100,000,000,000, exactly. The difficulty setting and Realistic Economy's MoneyScale do not change it. It gets no yearly funding (Realistic Economy has no `[Funding]` entry for it). |
| Base on Earth | Headquarters, 16 habitats (housing for its whole staff), observatory with the space telescope, 7 solar plants, vehicle assembly, launch pad, 1,600 staff, and 10 Construction Equipment modules (to test bases on other bodies without building the equipment first). Set in Realistic Rockets' `facility_placements.yaml` and `starting_resources.yaml`, so it can be changed there. |
| Earth orbit | 10 Orbital Construction facilities with their 100 staff, and 1,000,000 t of every material and propellant (19 resources), so stations, shipyards and ships can be built and fuelled in orbit without launching anything. Set in the same two files. |
| Ships and rockets | None. Build them. |
| Who can be it | The player only. It never appears as an AI rival, and it only exists in games started as the Debug Agency. Every other game, and every save you already have, is unchanged. |

**Saves made as the Debug Agency need this plugin.** Without it the game cannot find the save's company
and the save does not load. Turning `[DebugAgency] Enabled` off only removes the entry from the new-game
screen; such saves keep loading.

**It is a copy of NASA** (`[DebugAgency] Donor`) with its own name and logo (a yellow and black striped
badge). From NASA's entry in the start save it keeps the ship designs and the interface unlocks. NASA's
ships, rockets, missions and research in progress are not copied, and NASA itself is untouched and can be
an AI rival as usual.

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
| Spin-Grav Habitation (needs the station tech) | 3,000,000 | ~72 | ~41 |
| Regolith Sifting (needs ISRU; mining bonus only) | 2,160,000 | ~52 | ~30 |
| Reusable Launch Vehicles (Falcon; everyone but Solex) | 4,800,000 | ~115 | ~66 |
| Superheavy Launch (Eagle; needs the one above) | 1,500,000 (vanilla 4,080,000; with Stratos at the same cost, about 6 years: Realistic Rockets `research.yaml`) | ~36 | ~21 |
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

**Tech tree (rule 4).** Prerequisites are set by Teddit (`TedditMods\RealisticRockets\research.yaml`), but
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

**Debug Agency** (`src\DebugAgency.cs`). The game has no data-driven way to add a company. Teddit's
`companies.yaml` documents a `new_companies` block, but Teddit 1.14.7 has no code behind it. So the plugin
builds the company from the donor in five places:

1. **Definition.** A runtime copy of the donor's `CompanyDefinition` with the ID `DebugAgency` and a logo
   drawn in code.
2. **New-game screen.** `CorporationSelectUI` holds a fixed list of company entries. Before it wires them
   up, the plugin copies the last entry, swaps its logo and adds it to the list. The start dates only allow
   the companies they list (`StartGameEpoch.possiblePlayerCompanies`), so it is added to each of them.
3. **Scene.** The game scene contains the five companies and the World Government as objects. When the game
   being started or loaded has the Debug Agency as its player, the plugin copies the donor's company object
   before `GameManager.Awake` and adds it to `GameManager.companies`. The game then creates its per-body data
   and contracts as for any company. If the copy fails, the game starts as the donor and the log says why.
4. **Start save.** A copy of the donor's entry is added to the new game's start save, after the other
   start-save edits (Harmony priority `Last`), so the starting-tech rules and MoneyScale leave it alone. All
   research is listed as finished, in prerequisite order; the game replays that list when it loads and
   applies every unlock and bonus itself.
5. **Saves and names.** A save names its player company as `CompanyDefinition/DebugAgency` and the game
   resolves that among its own assets only, so the plugin resolves it. It also supplies the company's name
   and its new-game-screen texts, which the game looks up as translation keys.

Things that work on company IDs need no change: Teddit's placements and starting resources, the facility
unlock grants above, Realistic Spacecraft's ship unlock grants.

**Game hooks.** The plugin does not include `LeaveFix.cs` (CLAUDE.md, "Gotchas"). Every method it patches
was checked: those with try blocks end each block with a `leave` that points right behind the block, so
patching them changes no exit. Check again before adding a patch.

| Method | Patch | Used by | try blocks |
|---|---|---|---|
| `GameManager.EndGameToStartLoadFromFileAndModifySaveGameData` | prefix ×2 (Debug Agency: priority Last) | starting tech, Debug Agency start save | 1, fine |
| `Company.ExtractFromSaveGameData` (interface method) | prefix, postfix | tech tree, unlock strip/grant, start assets, Earth start, facility grants | 24, fine |
| `ObjectInfoManager.Update` | 7 postfixes, each on its own timer | late unlock strip, facility locks, tree UI, start assets, Earth start, station rules, cyclical missions, Space Dock, First Orbit, icons | none |
| `ResearchTreeTypeStageUIElement.SetData` | prefix, finalizer | `[TechTree] DisplayParents` | 2, fine |
| `Contract.FinishContractForCompany` | prefix | Space Dock never pays out | none |
| `CorporationSelectUI.Awake` | prefix | Debug Agency menu entry | 1, fine |
| `GameManager.Awake` | prefix | Debug Agency scene object | none |
| `ScriptableObjectStringReferenceResolver.TryResolveReference` | prefix | Debug Agency in saves | none |
| `LEManager.GetLocString` | prefix | Debug Agency texts | none |

## Config

`BepInEx\config\hugos.solarexpanse.solexonlyreusables.cfg`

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
| `[PerCompany] AddResearch` | Solex:research_commsats, !Solex:research_station_modular, NASA/ESA/CNSA:research_sc_centaur, NASA/CNSA:research_sc_perseus | Same format; prerequisites required. The ship researches are created by Realistic Rockets (its README has the table and the reasons): a hydrolox upper stage and robotic landers were in service at those agencies in 2020. |
| `[TechTree] Requirements` | station tech → Life Support; Planetary Habitats and Spin-Grav Habitation → station tech; Aluminium-Ice Rockets and Reusable Launch Vehicles → Early Launch Systems; Superheavy Launch → Reusable Launch Vehicles; Improved Reusable Rockets → Superheavy Launch; Condor → Polynitrogen Fuel + Improved Reusable Rockets; Modular Rocket Construction → Superheavy Launch + On-Site 3D Printing; Communication Satellites → Observation (root); Stratos → Centaur + Superheavy Launch, Selene → Spacecraft, Hermes → Selene (the Spacecraft branch of Realistic Rockets) | `research=req1+req2`, separated by `;`. Keep in step with research.yaml. |
| `[TechTree] MoveUnlocks` | id_Rocket_RocketType4:research_lv_main3>research_lv_main2 | `unlockedId:fromResearch>toResearch`, separated by `;`. Moves an unlock and un-hides the target research. Keep in step with research.yaml. |
| `[TechTree] SwapRoot` | research_lifesup_9>research_station_modular | `old>new` branch root swap. Empty = off. |
| `[StartAssets] LaunchVehicles` | NASA:id_Rocket_RocketType3 | Launch vehicles owned on Earth at the start of a new game. `Company:launchVehicleId` or `Company:launchVehicleId*count`, comma-separated. |
| `[StartAssets] StationNames` | NASA=ISS (Unity);Roscosmos=ISS (Zvezda);CNSA=Tiangong | Names of the starting stations. `Company=name`, separated by `;`. |
| `[StartAssets] SupplyDays` | 365 | The player starts with the supplies its staff on Earth eat in this many days. 0 = off. |
| `[Stations] FreeConstruction` | false | `true` gives stations back vanilla's hidden, free Orbital Construction facility. Applies to saves; switching back takes effect within seconds. |
| `[Missions] CyclicalFromStart` | true | Cyclical missions for every company from the first day. `false` = vanilla (reward of the Space Dock contract); it does not take the unlock back from a game that already has it. |
| `[Contracts] RemoveSpaceDock` | true | Takes the Space Dock contract out of the chain (Lunar Landing opens Moonbase Alpha directly). `false` = vanilla chain, after a restart. Keep `CyclicalFromStart` on while this is on. |
| `[Contracts] FirstOrbitLaunchVehicle` | id_Rocket_RocketType7 | The rocket First Orbit hands out with its space telescope (vanilla: a Sparrow). Empty = vanilla. |
| `[TechTree] BorrowIcons` | research_orbital_datacenters=research_commsats; Perseus, Centaur and Artemis = their spacecraft (the source may be a spacecraft id: its picture becomes the icon) | `research=iconSource`, separated by `;`: a research without an icon (Teddit gives one it creates an icon only from an image file) shows another one's. Its sprite, landscape sprite and sprite id are copied once the research exists; log line `Tech tree: <research> uses the icon of <source>.` (`... uses the picture of the spacecraft <source>.` for a spacecraft source). A missing research or source is retried, every second at first and every 10 s at most; after 10 minutes the log warns once about a research that exists but whose source does not |
| `[TechTree] DisplayParents` | the branch order of the Launch Vehicles layout above | `child>parent`, separated by `;`: where a research is drawn, without changing what it needs. Optional `@n` sets its order among the parent's branches. Same sub-branch only. Empty = off. |
| `[FacilityLocks] Enabled` | true | Turns rule 5 on or off (every game). |
| `[FacilityLocks] Facilities` | the list in rule 5 | Facilities to lock besides those some research unlocks. |
| `[FacilityLocks] KeepFree` | the ground mines and extractors, vehicle assembly, Construction Equipment (`module_construction`) | Facilities the plugin never locks. |
| `[FacilityLocks] Unlock` | build_power_carbon | Facilities vanilla locks behind research that everyone can build here. Take the unlock off the research in research.yaml too. |
| `[DebugAgency] Enabled` | true | Show the Debug Agency on the new-game screen. Saves made with it load either way. |
| `[DebugAgency] StartMoney` | 100000000000 | Its starting money in dollars, used as written. |
| `[DebugAgency] IncludeHiddenResearch` | false | Also finish the research the game hides. |
| `[DebugAgency] Donor` | NASA | The company it is copied from. |

## Build

`src\build.ps1` uses the .NET Framework C# compiler (C# 5) that ships with Windows. It compiles `Plugin.cs`,
`DebugAgency.cs`, `StationRules.cs`, `EarthStart.cs`, `CyclicalMissions.cs` and `ContractRules.cs` into one DLL.
