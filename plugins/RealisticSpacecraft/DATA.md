# Realistic Spacecraft: Teddit data

`plugins\RealisticSpacecraft` is also a Teddit data mod (`teddit.json`): Teddit loads every folder under `plugins` that
has one, in alphabetical order (Realistic Economy, Realistic Spacecraft, Realistic Techs), and applies each
folder's files before it places anyone's starting facilities and resources. These files were the Realistic
Rockets mod (`plugins\TedditMods\RealisticRockets`) until it was split among the three plugins that use them
(the user's decision). This file records what the data changes and why; the plugin's own changes are in
`README.md`.

Files here: `launch_vehicles.yaml` (propellant per launch, payloads, recipes, build times), `spacecraft.yaml` (ship masses, tanks and cargo; the Centaur; the added landers), `research.yaml` (the ship researches of the Spacecraft branch). The plugin creates the new ships and researches from these files before a save is read (`[Ships] TedditModFolder` = `RealisticSpacecraft`).

## Launch vehicles

### How the game charges a launch

```
launch fuel = costLaunch x (mass lifted / maxPayload) x (surface g / Earth g) x atmosphere factor x bonuses
```

- `costLaunch` is the rocket's whole propellant load, all stages and boosters. On Earth, fuel per tonne
  to orbit is therefore `costLaunch / maxPayload`.
- Mass lifted = spacecraft dry mass + cargo + the fuel you load into the spacecraft.
- **A real rocket is fuelled in full whatever it carries.** The game alone would let a half-empty Falcon
  burn half. The Realistic Spacecraft plugin's `LvFullTanks` launch rule makes the player's rockets burn
  the whole load on every launch (see its README).
- The rocket's own exhaust velocity is only shown in the UI; there is no rocket equation for launches.
- The AI always uses a single rocket, which must lift ship + cargo + the fuel for its whole trip
  (`AI.CompanyBehaviour.FindSuitableLaunchVehicleForFlight`). It cannot plan tanker flights.

Real chemical rockets burn about 20–45 t of propellant per tonne delivered to low orbit (Delta IV Heavy
22, Falcon 9 23–30, Soyuz 33, Starship about 31–46). Vanilla ranged from 15 down to 1.

### Changes

| Rocket (id) | Vanilla | Now | Propellant per tonne | Why |
|---|---|---|---|---|
| Sparrow (`id_Rocket_RocketType1`) | costLaunch 150 | **280** | 15 → **28** | Soyuz-2 burns about 272 t for 8.2 t, Atlas V 401 about 305 t for 9.8 t. 10 t exactly fits a fully fuelled Iris (9.9 t). |
| Falcon (`id_Rocket_RocketType3`) | maxPayload 42, costLaunch 400 | **20 / 520** | 9.5 → **26** | Falcon 9 Block 5 loads about 520 t (411 t in the first stage, 108 t in the second) for 17.5 t to orbit reused, 22.8 t expended. |
| Hawk (`id_Rocket_RocketType7`) | maxPayload 200, costLaunch 500 | **25 / 625** | 2.5 → **25** | Delta IV Heavy burns about 633 t for 28.8 t, Atlas V 551 about 518 t for 18.8 t. 25 t exactly fits a fully fuelled **Centaur** (24.8 t). |
| Eagle (`id_Rocket_RocketType4`) | maxPayload 800, costLaunch 3,000 | **300 / 4,600** | 3.75 → **15** (31 per tonne of cargo) | One Starship launch: 3,400 t in Super Heavy + 1,200 t in the ship for 100–150 t of cargo. See below. |
| Hidden Eagle twin (`id_Rocket_ForCycleMision`) | same as Eagle | **300 / 4,600** | 15 | Kept identical to Eagle. The game code that reads it is never called. |
| Condor (`lv_chemadvanced`) | maxPayload 8,000, costLaunch 8,000 | **1,500 / 30,000** | 1 → **20** | 1 t per tonne is impossible for any chemical rocket. 1,500 t fits a full Stratos (1,470 t). |

**Eagle and Stratos: one Eagle launch is one Starship launch.** Eagle is the Super Heavy booster and
Stratos is the Starship upper stage. A real Starship burns its own 1,200 t climbing and reaches orbit nearly
empty; to go further it is refilled by tanker flights.

- **Payload 300 t** = Stratos' 120 t dry + 150 t of cargo + 30 t of propellant left, its landing reserve.
  With no cargo it arrives with up to 180 t. The launch rules count the ship and its loaded fuel as payload.
- **Propellant 4,600 t** = 3,400 t in the booster + the 1,200 t the ship burns on the way up, burnt in full
  on every launch. That is 31 t per tonne of cargo, the low end of the real 31–46.
- **Leaving Earth orbit needs a depot.** A Stratos launched from a body with a low-orbit station fills its
  tanks from the station's stock (`OrbitFuelCredit`). Tanker flights of 150 t stock it: 8 for a full 1,200 t
  tank, so a fully fuelled Stratos costs 9 launches and 41,400 t of propellant.
- **AI companies keep the whole campaign in one launch:** 1,500 t for 45,000 t, the figures Eagle had for
  everyone until this change. The AI cannot plan tanker flights, and with a 300 t Eagle its Stratos could not
  leave Earth orbit before Condor. The Launch Rules plugin does this (`[LaunchRules] AiCampaignLaunchers`, set in the pack's config).

Until this change Eagle was the campaign for the player too (1,500 t / 45,000 t, with a 10 % minimum burn
for light payloads). The user chose real single launches now that ship fuel counts as payload and
orbital refuelling exists.

**Condor** is the next-generation fully reusable super-heavy, unlocked by Polynitrogen Fuel.

- **20 t of propellant per tonne.** That matches the best expendable rockets (Saturn V about 20, Delta IV
  Heavy 22). Full reuse normally costs more (Starship needs about 31–46), so this relies on the advanced
  propellant.
- **1,500 t of payload,** so a fully loaded Stratos fits on one Condor and the AI can fly it. That is its
  advantage over Eagle: one launch and 30,000 t instead of nine launches and 41,400 t. 30,000 t of
  propellant is about 6× Starship, the scale of the 1960s Sea Dragon concept.
- **Exhaust velocity 10 → 4.5 km/s** (Isp about 460 s, hydrolox class). Vanilla's 10 km/s is beyond any
  chemical propellant. The game only shows this number; it doesn't use it for launches.

**Unchanged:**

- Pelican, Magpie and Teratorn (nuclear) burn 0.75–2.5 t of hydrogen per tonne. That is aggressive, but
  within advanced nuclear-thermal concepts.
- Al-Ice rockets burn no fuel; they launch from icy bodies.

### Each rocket's matching ship

| Rocket | Payload | Ship | Full ship (dry + propellant + cargo) |
|---|---|---|---|
| Sparrow | 10 t | Iris | 0.9 + 7 + 2 = 9.9 t |
| Hawk | 25 t | Centaur | 2.3 + 17 + 5.5 = 24.8 t |
| Falcon | 20 t | Selene, or Iris with more cargo | 6 + 4 + 5 = 15 t |
| Eagle | 300 t | Stratos, nearly empty | 120 + 30 + 150 = 300 t; the other 1,170 t of propellant comes from a low-orbit station |
| Condor | 1,500 t | Stratos | 120 + 1,200 + 150 = 1,470 t |

### Launch rules

The planner's payload and fuel checks (a rocket must lift ship + cargo + loaded fuel, fuel from orbit, and so
on) are in the Launch Rules plugin (`plugins\LaunchRules`; its README has every rule). They replace the third-party Launch
Fix mod, which must not be installed alongside.

---

## Spacecraft

Mass, propellant, cargo and life support live in each hull's base values, so this mod sets them in
`spacecraft.yaml`. Exhaust velocity and thrust live on the engine parts and are set by the Realistic
Spacecraft plugin; they are listed here for completeness.

**The rule:**

- Near-term ships copy a real vehicle.
- Speculative ships keep their vanilla capacities but get realistic dry mass (tanks, reactors, radiators
  and habitats are heavy).
- Exhaust velocity and thrust stay within published concepts.

Delta-v is shown with full cargo and with no cargo, before research bonuses.

| Ship | Real analogue | Dry | Propellant | Cargo | Exhaust (km/s) | Thrust | Delta-v (km/s) | Vanilla delta-v |
|---|---|---|---|---|---|---|---|---|
| **Iris** | Fregat upper stage | 1 → **0.9** | 20 → **7** | 2 | 3.7 → **3.27** | 19.6 kN | 4.0 / 7.1 | 7.5 / 11.3 (didn't fit a Sparrow fully fuelled) |
| **Centaur** (new) | Centaur III upper stage | 25 → **2.3** | 165 → **17** | 10 → **5.5** | 8.25 → **4.41** | 300 → **101.8 kN** | 5.1 / 9.4 | — (unbuildable) |
| **Hestia** (added) | Crew capsule: Soyuz, Crew Dragon | **3** | **1.4** | **5.5** | **3.1** | 26.7 kN | 0.5 / 1.2 | — |
| **Perseus** (added) | Robotic lander: Centaur stage + Mars 2020 aeroshell; Chang'e 3 | **3.2** | **15.8** | **1** | **4.41** | 101.8 kN | 6.9 / 7.9 | — |
| **Artemis** (added) | Crewed lunar lander: Blue Moon Mk2, Altair | **11** | **29** | **30** | **4.41** | 133 kN | 2.4 / 5.7 | — |
| **Stratos** | Starship | 40 → **120** | 1,000 → **1,200** | 100 → **150** | 3.7 → **3.65** | 4.8 → **14.7 MN** | 6.2 / 8.8 | 7.8 / 12.1 |
| **Selene** | Solar-electric (Hall) tug | 2 → **6** | 10 → **4** | 5 | 20 | 40 N | 6.2 / 10.2 | 17.7 / 35.8 |
| **Metis** | Dawn ion probe | 1 → **1.2** | 50 → **0.5** | 0 | 20 → **30** | 40 N | 10.4 | 78.6 |
| **Hermes** (AI only) | Nuclear-electric crewed ship | 55 → **150** | 300 → **100** | 300 → **100** | 20 → **30** | 160 N | 10.1 / 15.3 | — |
| **Hecate** | Nuclear-electric (MPD) hauler | 30 → **150** | 180 | 500 | 60 → **50** | 240 N | 12.2 / 39.4 | 17.5 / 117 |
| **Prometheus** | Solid-core NTR (NERVA/Phoebus) | 50 → **220** | 1,000 | 800 | 10 → **9** | 1 MN | 6.2 / 15.4 | 7.8 / 30.4 |
| **Hephaistos** | Gas-core NTR | 100 → **300** | 1,000 | 1,500 | 30 → **20** | 850 kN | 8.8 / 29.3 | 14.6 / 71.9 |
| **Ariane** | Nuclear salt-water / fission fragment | 200 → **500** | 1,500 | 2,500 | 100 | 1 MN | 40.5 / 139 | 44.2 / 214 |
| **Cronos** | Orion nuclear pulse | 700 → **1,500** | 1,400 | 1,000 | 40 | 42 MN | 17.8 / 26.4 | 24.0 / 43.9 |
| **Nike** | Early fusion | 400 → **600** | 5,000 | 5,000 | 1,000 → **500** | 6 MN | 319 / 1,117 | 655 / 2,603 |
| **Sirius** | Mature fusion | 500 → **800** | 3,000 | 10,000 | 2,400 → **1,500** | 9.8 MN | 368 / 2,337 | — |
| **Zeus** | Daedalus-class fusion | 1,000 → **1,500** | 5,000 | 20,000 | 11,000 | 40 MN | 2,300 / 16,100 | — |

Units: tonnes (dry, propellant, cargo); "/" separates full cargo from no cargo.

### Notes

- **Iris (Sparrow's ship).** Fregat-M is 0.93 t dry with 7.1 t of propellant, 333 s Isp and 19.6 kN, the
  same thrust vanilla already used. With 2 t of cargo it fills a Sparrow exactly.
- **Centaur (Hawk's ship).** It was unbuildable in vanilla: hidden, no build cost, and 8.25 km/s, which is
  nuclear territory. It is now a Centaur III-class hydrolox upper stage:
  - RL10C-1 engine, 4.41 km/s, 101.8 kN.
  - 5.5 t of cargo: a Crew Compartment Type-S (5 t) with its five crew (0.1 t each), so it can move the
    small capsule between orbits. The planner loads bulk cargo in whole tonnes, so the half tonne is only
    usable by crew. The real Centaur holds 20.8 t of propellant; the tank is 17 t here so that the ship
    fully fuelled with that cargo weighs 24.8 t and fits a Hawk (25 t).
  - 5.1 km/s with that cargo is enough for a lunar transfer plus capture, or a Mars transfer; 9.4 km/s
    empty.
  - Unlocked by its own research, **Centaur**, in the Spacecraft branch (see "Research").
  - Costs 3.5 t of steel, 0.6 t of alloy, 0.3 t of plastic and 0.2 t of electronics plus money (Realistic
    Economy rule), and takes 60 days to build. Both are base figures: the vehicle build rule (Realistic
    Spacecraft, [Production]) multiplies them by 4, halved by Improved Stack Assembly and again for Solex.
  - Life support as Hestia (60), so it can carry the capsule with its crew for a short trip.
  - Reusability 0.9 (0 in vanilla for Iris and Centaur). At 0 the game deletes the ship the moment it lands
    on a surface (`SpacecraftType.DestroyOnLand`), which strands whatever it carried: a crew landed that way
    had no ship to leave with. The value sets the refit after a landing: (1 − reusability) × build time.
    Every lander without a heat shield gets 0.9 (the user's decision): Iris, Centaur and Artemis land on
    their engines, nothing burns away, so the refit is 10 % of a build. The ships with an ablative shield
    keep a longer one: Hestia 0.5 (the service module is lost), Perseus 0.25 (the aeroshell is spent).
- **Stratos.** 120 t dry, 1,200 t of propellant, 150 t of cargo and 6 Raptors (14.7 MN). Accelerates at
  1 g fully loaded.
- **Three added ships: landers for the years before Stratos.** Landing now costs a descent burn (Realistic
  Spacecraft, `LandingDv`), and only a heat shield removes most of it where there is an atmosphere. Iris and
  Centaur have none: Centaur can still land a light load on the Moon and carry a Crew Compartment Type-S between
  orbits, but nothing except Stratos could land on Mars or come back to Earth. The three ships
  below are what flew, or was under contract, around 2020. They are new entries in `spacecraft.yaml`: Teddit
  creates a ship for an unknown ID from a donor (`cloneFrom`, model only). The game has no staging, so each is
  the whole stack that leaves low Earth orbit. Each is unlocked by a different research (see "Research").
  - **Hestia, crew capsule.** Heat shield and a small service module; the cabin is the Crew Compartment
    Type-S it carries. 3 + 1.4 + 5.5 = 9.9 t, so it fits a Sparrow, as Soyuz does. Its 0.5 km/s is rendezvous
    and the deorbit burn; the heat shield does the rest (0.08 km/s to land on Earth from low orbit). Life
    support for days, not months. Half reusable, like Crew Dragon.
  - **Perseus, robotic lander.** A Centaur-class hydrolox transfer stage carrying a lander in an aeroshell:
    how Atlas V sent Curiosity and Perseverance to Mars. 3.2 + 15.8 + 1 = 20 t, so it fits a Falcon or a
    Hawk. With a 1 t Probe it has 6.9 km/s: enough for the Moon (about 3.9 to lunar orbit + 1.68 descent) or
    for Mars (about 5.6 transfer + about 0.7 landing after aerobraking). Uncrewed; reusability 0.25 (see Centaur).
  - **Artemis, crewed lunar lander.** Blue Moon Mk2: single-stage hydrolox, no heat shield, 29 t of propellant.
    The real lander is 16 t dry with its crew cabin; here the cabin is the Crew Compartment it carries as cargo
    (as for Hestia), so the lander is 11 t dry, which avoids counting the cabin twice.
    30 t of cargo: the cargo variant's one-way figure to the lunar surface (20 t in its
    reusable form). 30 t lets it land the Mobile Refinery (25 t), the Mining Module and the Type-M compartment
    (15 t each), none of which fit a Centaur (5.5 t): it is the ship that builds a lunar base before Stratos. Like the real one it does
    not make the trip from low Earth orbit loaded: it has 5.7 km/s empty, enough to reach lunar orbit (about
    3.9), and is refuelled there, as Blue Moon is by its transporter. From lunar orbit one fill lands 30 t
    one way (2.4 km/s; the descent is 1.68), or takes a Crew Compartment Type-S down and back up (4.5 km/s).
    The cargo and the propellant reach lunar orbit on other ships (Centaur) and wait at a station there. It
    can only return to low Earth orbit, where the crew changes to a Hestia. The empty ship fits one Hawk and
    its propellant two more, or everything on one Eagle. No crewed Mars lander before Stratos (the user's
    decision): nobody was near one in 2020.
  - **Upkeep is written at vanilla scale** (`maintenanceCostPerDay: 10`, as every vanilla ship), because Realistic
    Economy multiplies every ship's upkeep by MoneyScale. The first version wrote the already-scaled 20,000, which
    the plugin scaled again to $40M a day per ship ($1.2B a month for one Hestia).
- **Electric ships** keep vanilla-level thrust. The game checks that burns fit inside the mission time, so
  real-world milli-newton thrust would make them unusable. Selene's 40 N needs about 600 kW of advanced
  solar arrays, which is why its dry mass went from 2 to 6 t.
- **Nuclear ships** keep their tank sizes but carry realistic hardware. Liquid hydrogen tanks alone weigh
  about 15 % of their contents, and reactors, shields, radiators and habitats add the rest.
- **Fusion ships** keep vanilla thrust: constant-acceleration travel is how the game uses them. Exhaust
  velocity was cut where it was beyond published concepts. Zeus keeps 11,000 km/s, the Project Daedalus
  figure, because it is also the interstellar ship's engine.
- **Unchanged:** solar sails, Atlas, and the two unbuildable interstellar hulls.

---

## Research

`research.yaml` (in this folder) holds the **ship researches of the Spacecraft branch** (the user's decision). Every vanilla ship has its own research
  there; the Centaur and the added landers now do too, instead of riding on Early Launch Systems and Improved
  Capsule Construction as they first did. Teddit creates the three researches and hangs them in the tree.

  ```
  Spacecraft ─┬─ Iris ── Perseus
              ├─ Selene ── Hermes ── Athena
              └─ Centaur ─┬─ Stratos   (also needs Superheavy Launch, the Eagle research)
                          └─ Artemis
  ```

  | Research | Needs | Cost (work-hours) | Starts with it | Why |
  |---|---|---|---|---|
  | Perseus (new) | Iris | 1,200,000, as Iris | NASA, CNSA | A robotic lander grows out of the probe bus. NASA (Curiosity, Perseverance) and CNSA (Chang'e 3 to 5) were landing them in 2020. |
  | Centaur (new) | Spacecraft | 250,000 (about 6 months at the start: 1960s technology, and it must not delay Stratos by years) | NASA, ESA, CNSA | A hydrolox upper stage flown as a spacecraft: Centaur, Ariane 5's ESC-A, Long March 5's second stage. Roscosmos flew only storable and kerosene stages; Solex has none. |
  | Stratos | Centaur + Superheavy Launch (was: Spacecraft) | 1,500,000 (was 144,000) | as before | A refuellable deep-space stage comes after the plain upper stage, and it only flies on an Eagle. Eagle + Stratos together take about 6 years at the game-start research speed (the user's figure; Starship: 2019 to about 2026), so Superheavy Launch costs 1,500,000 too (vanilla 4,080,000). Vanilla's 144,000 for Stratos is about three months. |
  | Artemis (new) | Centaur | 1,500,000, as Stratos alone | nobody | The other ship that grows out of the hydrolox stage: the alternative to Stratos for the Moon. Nobody had a crewed lander in 2020. |

  **The electric ships are their own line** (the user's decision): Selene needs only Spacecraft (vanilla: Iris)
  and Hermes needs Selene (vanilla: Stratos). Vanilla would put the ion tugs behind the Starship research;
  solar-electric propulsion owes nothing to it (Dawn flew in 2007 on a Delta II). Athena is unchanged.

  **Icons:** the three new researches show the picture of their spacecraft (Realistic Techs, `[TechTree]
  BorrowIcons`, which accepts a spacecraft id as the source). Hestia, Perseus and Artemis have their own pictures
  (`icons/`, drawn in the game's style: silver bodies at 45°, grid solar panels, blue glow), set with Teddit's
  `icon:`; they used to copy the payload container's, Iris' and Centaur's. Hestia is a capsule under its
  parachutes, Perseus an aeroshell on its transfer stage, Artemis a lander with two propellant spheres.

  **Hestia stays on Crewed Flight** (`research_lifesup_1`), which already unlocks the Crew Compartment Type-S it
  carries (the user's decision). ESA starts without it, so it has no capsule, as in reality.

  Kept in step with this file: Realistic Spacecraft creates the researches before a save is read and grants
  their ships (`[Unlocks] ExtraUnlocks`); Realistic Techs hands them out at the start (`[PerCompany]
  AddResearch`), sets Stratos' prerequisite itself (`[TechTree] Requirements`) and gives them their ships'
  pictures (`[TechTree] BorrowIcons`). A save made before this change keeps the ships it had unlocked.

## Decisions

- **Kestrel and Albatross were removed** from this mod. Both are unused content: nothing unlocks them, and
  Albatross still has a placeholder icon.
