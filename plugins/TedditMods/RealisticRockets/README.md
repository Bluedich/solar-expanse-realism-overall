# Realistic Rockets (Teddit data mod)

Real-world **resource prices**, **propellant per tonne to orbit**, **spacecraft masses, tanks and cargo**,
and more realistic **build recipes** for rockets, facilities and modules. It is loaded automatically by
Teddit from `plugins\TedditMods\RealisticRockets`.

Companion plugins:

- **Realistic Economy** (`plugins\RealisticEconomy`): the money side. Rocket hardware costs and the
  per-flight fee for reusable rockets.
- **Realistic Spacecraft** (`plugins\RealisticSpacecraft`): engine exhaust velocity and thrust, research
  bonus caps, and unlocks. Teddit can't edit those.
- **Realistic Techs** (`plugins\RealisticTechs`): the research prerequisites and facility locks of
  `research.yaml` applied early, and starting research per company.
- **Launch Rules** (`plugins\LaunchRules`): the mission planner's payload and fuel rules, sized for this mod's
  rockets; **Result-Only Contracts**: First Orbit hands out a Hawk for this mod's 25 t telescope; **Debug
  Agency**: the test company this mod's start files equip.

---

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

## Resource prices

`resources.yaml` sets every market base price to its real-world value in USD per tonne. The full table is in
the Realistic Economy README. Examples:

| Resource | Vanilla | Now |
|---|---|---|
| Fuel (fuel + oxidizer, blended) | $70 | $400 |
| Aluminium (metal) | $200 | $2,000 |
| Electronics (chips) | $3,250 | $300,000 |
| Uranium | $1,000 | $150,000 |
| Noble gas | $2,000 | $1,000,000 |

**Helium-3 is capped at $20M/t**, because the game's He-3 mining rates are thousands of times real ones.

## Build recipes

The money part of every build is added by the Realistic Economy plugin: for facilities and modules, total =
2000 × vanilla cost; rockets get their real price (`[LaunchVehicles]` in its config) and ships 2000 × vanilla,
both then × 4 (`VehicleBuildCostScale`). This mod only changes what each thing is made of. The rocket and ship
recipes here are real amounts: in game the Realistic Spacecraft plugin multiplies them by 4, halved by Improved
Stack Assembly and again for Solex ([Production] `BuildMaterialScale`).

### Rockets (`launch_vehicles.yaml`)

Each rocket's recipe is roughly its dry mass plus about 20 % manufacturing scrap, split by what it is really
made of.

| Rocket | Vanilla recipe | Now |
|---|---|---|
| Sparrow | metal 50 | metal 40, steel 5, alloy 4, rare metal 1, chips 0.5 |
| Falcon | metal 80, rare metal 15 | metal 70 (Al-Li tanks), alloy 10 (Merlins), plastic 6 (composites), steel 5, rare metal 2, chips 1 |
| Hawk | metal 120 | metal 90, steel 25, plastic 15 (booster casings), alloy 10, rare metal 2, chips 1 |
| Eagle | metal 250, rare metal 25 | steel 380 (stainless), alloy 45 (33 Raptors), rare metal 5, chips 3, plastic 2 |
| Condor | metal 500, plastic 500, rare metal 100 | steel 1,000, plastic 500, alloy 200, rare metal 80, chips 20 (about 1,500 t dry: 5 % of its propellant, against Starship's 7 %) |
| Pelican | metal 400, rare metal 50, uranium 40 | metal 250, steel 150, alloy 60, rare metal 20, uranium 15, chips 5 |
| Magpie | steel 500, rare metal 100, uranium 100 | steel 450, metal 250, alloy 150, rare metal 60, uranium 40, chips 10 |
| Teratorn | steel 1,000, alloy 100, uranium 200 | steel 1,000, metal 400, alloy 300, rare metal 120, uranium 100, chips 20 |

The Al-Ice rockets keep their vanilla recipe (aluminium and water).

### Ships

- **Centaur** is set here (`spacecraft.yaml`): steel 3.5, alloy 0.6, plastic 0.3, chips 0.2.
- **Ships built from a hull** get their recipe from the Realistic Spacecraft plugin, because Teddit cannot
  edit hull prices. Rule: about 2× dry mass. Iris, for example, goes from 20 t of steel to 1.65 t of
  aluminium, alloy and electronics.

### Facilities and modules (`facilities.yaml`, generated)

**Mass.** Each facility keeps roughly its vanilla construction mass, with four exceptions:

- **Supplies and helium-3 are no longer counted as building materials.** They are provisions and fuel.
- **Space modules** (anything with a cargo mass) need 2× their mass in materials, or 1.5× for station
  modules. That is the usual buy-to-fly ratio of aerospace hardware; vanilla often asked 10–50×.
- **The launch pad** takes 400 t instead of 120 t.
- **Construction Equipment** weighs 50 t as cargo instead of 5 t, so it takes 100 t of materials. Five
  tonnes is one small excavator. The 30-person crew it now needs (see Workers) works with a crane, an
  excavator, a telehandler, power and welding sets and tooling: 60-80 t on Earth, less where gravity is
  lower. 50 t is also the mass of the Orbital Construction cargo module. A Falcon can no longer carry
  it, so building on another body needs a heavy lifter. Its money cost does not change (the Realistic
  Economy plugin keeps the total at MoneyScale × the vanilla cost).
- **The Space Telescope module** weighs 25 t instead of 2 t (the user's decision), so it takes 50 t of
  materials. Hubble is 11 t, but reaching its 540 km orbit took the Shuttle, a 15–20 t-to-low-orbit launcher;
  25 t makes it exactly a Hawk load. The First Orbit contract hands out a Hawk with it instead of a Sparrow
  (Result-Only Contracts plugin, "First Orbit hands out a Hawk"). Its price stays $500M (Realistic Economy).

**Composition** follows a template for the facility type (mass fractions):

| Type | Template |
|---|---|
| Mines | steel 65 %, metal 20 %, plastic 8 %, alloy 6 %, chips 1 % |
| Gas / regolith processing | steel 55 %, metal 20 %, alloy 10 %, plastic 8 %, glass 5 %, chips 2 % |
| Refineries, electrolysers | steel 56 %, metal 15 %, alloy 10 %, plastic 10 %, rare metal 4 % (catalysts), glass 3 %, chips 2 % |
| Smelters, glass works | steel 55 %, metal 20 %, alloy 15 % (refractory), glass 5 %, rare metal 3 %, chips 2 % |
| Electronics fabs | steel 40 %, metal 20 %, glass 15 %, plastic 10 %, chips 8 %, alloy 5 %, silicon 2 % |
| Farms / greenhouses | glass 35 %, plastic 25 %, steel 22 %, metal 15 %, chips 3 % |
| Outposts, habitats | metal 50 %, steel 20 %, plastic 20 %, glass 5 %, chips 5 % |
| Domes / cities / underground | glass-heavy, steel-heavy and steel/polymer respectively |
| Space habitats, station hulls | metal 52 %, steel 15 %, glass 15 %, plastic 13 %, chips 5 % |
| Solar farms | glass 40 %, metal 30 %, silicon 15 %, steel 10 %, plastic 3 %, chips 2 % |
| Wind | steel 80 %, plastic 12 % (blades), metal 4 %, rare metal 2 % (magnets), chips 2 % |
| Fission plants | steel 75 %, alloy 10 %, metal 8 %, uranium 3 % (first core), chips 2 %, rare metal 2 % |
| Space reactors | alloy 35 %, metal 25 %, steel 10 %, uranium 10 %, chips 10 %, rare metal 10 % |
| Fusion plants | steel 45 %, alloy 20 %, rare metal 15 % (superconductors), metal 12 %, chips 5 %, plastic 3 % |
| Batteries | metal 35 %, rare metal 30 % (Li/Ni/Co), steel 15 %, plastic 12 %, chips 8 % |
| Power beaming | metal 35 %, steel 20 %, glass 15 %, chips 15 %, rare metal 10 %, silicon 5 % |
| Launch pad | steel 80 %, metal 8 %, alloy 7 % (flame deflector), chips 3 %, plastic 2 % |
| EM launchers | steel 50 %, metal 20 %, rare metal 15 % (magnets), chips 10 %, alloy 5 % |
| Space elevator | plastic 65 % (composite tether), steel 15 %, alloy 10 %, metal 5 %, rare metal 3 %, chips 2 % |
| HQ / labs / observatories / telescopes | steel, glass and electronics in different proportions |
| Probes and rovers | metal 45 %, chips 20 %, alloy 10 %, silicon 10 %, plastic 10 %, rare metal 5 % |
| Terraforming magnets | metal 45 %, rare metal 25 %, steel 25 %, chips 5 % |
| Mirrors / shades | plastic 60 % (aluminised film), metal 30 %, steel 5 %, chips 5 % |
| Interstellar drives | alloy 35 %, rare metal 25 %, steel 25 %, metal 10 %, chips 5 % |

Each facility's line in `facilities.yaml` shows its vanilla recipe as a comment. The interstellar crew
provisioning segment and test/placeholder entries are left alone.

### Communication Satellite Batch (new module)

`module_commsat` makes communication satellites work like the space telescope: a cargo module built on the
ground, launched, and deployed as the satellite facility (`build_commsat_orbit`) when it is delivered to an
orbit. In vanilla the satellites had to be built in the orbit itself.

- **One module = one Falcon 9 load of Starlink satellites:** about 24 V2 Mini satellites and their
  dispenser, **20 t**. That is a full Falcon (20 t) in the orbital payload container. A Stratos carries seven.
- **Recipe:** 40 t (2× mass, the space-module rule) in the communication-satellite mix: metal 16,
  electronics 8, silicon 6, plastic 4, and 2 each of glass, rare metal and alloy.
- **30 days to build** before the space-module build rule (Solex with Improved Stack Assembly: 30, NASA at the
  start: 120; see Build times). SpaceX built a Starlink launch load a month in 2020.
- **Unlocked by Communication Satellites** (`research_commsats`), together with the satellite facility.
- Its money cost and the satellites' capacity, income and upkeep come from the Realistic Economy plugin
  (real Starlink figures; see its README).

The module is hand-written, not generated: `tools/gen_recipes.py` keeps it in its `EXTRA` block.

### Observation, navigation and data-centre satellites (new modules and facilities)

Three more satellite types, built the same way: a cargo module (built on the ground, deployed on delivery to
an orbit) and the orbit facility it becomes (which can also be built in orbit directly). Each module is one
full launch of one rocket, so every rocket has a job (the user's request):

| Module → facility | Mass | Rocket | What it stands for | Unlocked by |
|---|---|---|---|---|
| `module_navsat` → `build_navsat_orbit` | 10 t | Sparrow | two medium-orbit navigation satellites (Galileo, GPS, GLONASS, BeiDou) with the stage that takes them up | Space Telescopes |
| `module_obssat` → `build_obssat_orbit` | 25 t | Hawk | a KH-11-class imaging satellite (17–20 t, a Hubble-sized mirror) | Space Telescopes |
| `module_datacenter` → `build_datacenter_orbit` | 300 t | Eagle | about 10 MW of AI computing with its solar arrays and radiators | Orbital Data Centres (new) |

- **Recipes:** 2× mass (the space-module rule). Satellites: mostly aluminium, with electronics, solar
  silicon, composites, mirror glass (observation) and clock metals (navigation). Data centre: 180 t of
  electronics, 180 t of aluminium (radiators and structure), 120 t of solar silicon.
- **Build times:** modules 45, 90 and 90 days before the space-module build rule (× 4 for NASA and ESA at the
  start, Solex 1 ×; see Build times); the orbit facilities 90, 120 and 180 days.
- **Icons:** the communication satellite's for navigation and the data centre (a data centre in orbit is a
  satellite network that sells computing), the space telescope's for observation.
- **Money, upkeep and income** come from the Realistic Economy plugin (real figures; its README, "Service
  satellites"). They earn around Earth and around every planet or moon of 400 km radius or more, with a market
  that grows with the people living there; not around asteroids or small moons.
- **Research:** Space Telescopes is the satellite-applications tech of the 2020 agencies, which all start with
  it; Solex does not (Realistic Techs). Orbital data centres have their own research, **Orbital Data
  Centres**, after Communication Satellites (the user's decision): nobody starts with it. See Research.

All six are hand-written in the `EXTRA` block too. **Each orbit facility is listed before its module:** Teddit
creates new entries in file order and resolves `facilityOrModuleToInstall` when it creates the module, so a
module listed first would deploy nothing (a first version did this; Teddit logged "unknown facility" and the
build list showed those modules with the plain module badge). The descriptions say what each unit is; the Realistic
Economy plugin appends the income figures and the best fleet size.

## Build times

Every build time was checked against what the item is **at the size the game gives it** (a 125 t extractor
with 4 staff, a 500 MW reactor, a habitat for 100) and set to the real construction time: from the start of
work to operation. Design and development are what research stands for, so they are not counted. The
figures are good to about a factor of 1.5; science-fiction items are set by size and consistency.

**Three kinds of figure:**

- **Facilities** (`facilities.yaml`, `BUILD_DAYS` in `tools/gen_recipes.py`, with the reason for each in a
  comment): the time every company waits.
- **Space modules** (station modules, crew compartments, Probe, Space Telescope, satellite batches, mobile
  habitats, mining modules; same table): the **base** time. The Realistic Spacecraft plugin applies the
  vehicle build rule to it ([Production] `ModuleBuildRules`, its README section 7): × 4, halved by Improved
  Stack Assembly, halved again for Solex. So NASA and ESA at the start wait 4 × the figure, Roscosmos and CNSA
  2 ×, Solex 1 ×. Construction Equipment is an exception (30 days for everyone).
- **Launch vehicles and ships:** base times in `launch_vehicles.yaml` and `spacecraft.yaml`, and for ships
  built from a hull in the Realistic Spacecraft config (`ShipBuildDays`); table in its README, section 7.

### Biggest changes

| Item | Vanilla | Now | Effective | Why |
|---|---|---|---|---|
| Space Telescope (module, 25 t) | 30 | 270 base | NASA 3 years, Solex 9 months | a Hubble-class observatory took years to build; large imaging satellites about 3 |
| Probe (module, 1 t) | 35 | 135 base | NASA 540 days | Dawn, MAVEN, Juno: 2–3 years of build plus integration and tests |
| City (300,000 people) | 100 | 1,460 | everyone | Brasília took 41 months to its inauguration |
| Crew Compartment Type-S / M / L | 10 / 30 / 90 | 30 / 45 / 90 base | NASA 120 / 180 / 365 | a pressurised crewed cabin takes months |
| Station reactor modules (nuclear, fusion) | 100 | 270 base | NASA 3 years | reactor fabrication |
| Launch Pad | 90 | 730 | everyone | new pads take 1.5–3 years (Starbase pad 2, Rocket Lab LC-2, LC-39A for Starship) |
| Observatory | 100 | 730 | everyone | a 2–4 m professional telescope, 2–3 years |
| Station modules (habitat, shipyard, electronics; lab) | 100 | 135; 180 base | NASA 540 days; 2 years | ISS and Tiangong modules 2–4+ years; Haven-1 and Axiom about 2.5–3 |
| Navigation / observation satellite batch | 30 / 60 | 45 / 90 base | NASA 180 days / 1 year | GPS III 18–24 months a satellite; imaging fleets about 2 years |
| Mining Module, Mobile Refinery, mining kits | 30, 60, 50 | 45, 60, 30 base | NASA 180, 240, 120 | in-situ plants and kits, space-rated |
| Spin-gravity habitat / complex / city | 120 / 450 / 1,200 | 540 / 1,460 / 3,650 | everyone | in-orbit assembly |
| Station core; rotating core and segment | 100; 300 | 365; 720 | everyone | 160 t assembled in orbit is still about 5 × the ISS rate |
| Orbital Shipyard, Orbital Fuel Refinery, Orbital Gas Extractor | 150, 100, 120 | 540, 365, 365 | everyone | in-orbit assembly |
| Vehicle Assembly | 300 | 540 | everyone | a new launcher production line took about 2 years (Starfactory, Neutron factory) |
| Research Laboratory | 100 | 365 | everyone | a research building, 1–2 years |
| Rotary Launcher; mass driver, rails, catapult; space elevator | 180; 800; 2,200 | 730; 1,460; 3,650 | everyone | SpinLaunch's suborbital test accelerator took about a year |
| Nuclear Reactor (500 MW) | 1,000 | 2,190 | everyone | real median 6–7 years, China 5–6 |
| Habitat (100) / Underground / Dome (1,000) / Outpost | 150 / 300 / 300 / 50 | 365 / 365 / 730 / 90 | everyone | vanilla built the City faster than a Habitat |
| Extractors; rare metal, Earth mine; fissiles mine | 50; 50, 100; 100 | 120; 180; 365 | everyone | small modular units; with a separation plant; uranium mine and mill |
| Smelter, glass, polymers, exotic alloy, electronics factory | 150 | 365 | everyone | process plants, 1–2 years |
| Fuel refinery; electrolysis; farm; agricultural complex | 150; 150; 150; 100 | 270; 240; 180; 270 | everyone | packaged plants, greenhouse |
| Solar, wind, batteries | 50 | 120, 150, 90 | everyone | 5 MW farms, a grid battery |
| Carbon, chemical, hydrogen, geothermal, fusion plants | 800, 800, 800, 800, 1,200 | 1,095, 900, 900, 1,460, 2,920 | everyone | coal 4–5 years, gas 2–3, geothermal with its well field 3–5 |
| Orbital Power Station; power receivers | 200; 800 | 730; 540 | everyone | a rectenna is simpler than vanilla assumed (the only shorter figure) |
| Orbital Construction (facility) | 15 | 60 | everyone | setting up a 110 t yard |

Unchanged: Construction Equipment (30, a site kit of cranes and excavators), the Communication Satellite
Batch (30 base: SpaceX built a Starlink launch load a month in 2020), He-3 Extractor (200), HQ, terraforming,
interstellar parts, the asteroid engine, Remote Power Emitter, hidden `_big`, release-station and test entries.

**Not counted (open):** the satellite and telescope orbit facilities (`build_*_orbit`, `build_space_telescope`)
are deployed by their module; whether their own build time is ever used has not been checked.

**Gameplay:** the first things every company builds (launch pads, the Vehicle Assembly, extractors, factories)
now take a year or two, and the AI is slowed as much as the player; ten Construction Equipment working in
parallel soften it. Crewed flight is slower for the agencies (Hestia 2 years for NASA, a Type-S 120 days).

## Workers

`facilities.yaml` sets `needWorkersToWork` for 54 facilities and modules (the `WORKERS` table in
`tools/gen_recipes.py`). Workers are the humans a company has on the same body; a facility's output scales
with the share of its staff it gets, and research can cut the requirement by up to 35 %.

### How the figures were set

1. **Real staff of a full-size plant** of that kind, counting the operator's own people and embedded
   contractors and subcontractors, but not the industries that make its inputs.
2. **Scaled to the game's output**, which is far below a real plant's (a game smelter makes 0.1 t of steel
   a day). Staff does not shrink in proportion:
   - Process plants (smelting, glass, electrolysis, refining, gas extraction) need a fixed crew per
     process step whatever the tonnage: about 3 operators a shift for a fluids plant and 6 with solids
     handling, times 4.5 for round-the-clock cover, times 1.5 for maintenance and supervision.
   - Mines and batch plants: staff scales with output to the power 0.5, with a floor of about 10.
   - Electronics and food: sized by the value of output, because real plants of that size exist.
   - Power plants, launch sites and observatories are sized per MW or per site, so they do not shrink.
3. **Cut to the on-site minimum with today's technology**: operators, supervisors, engineers, planners and
   administration work remotely from Earth, as in remote-run mines, air separation plants and offshore
   platforms. What stays is mostly hands-on maintenance, about 30-40 % of the staff, with a floor of 4.

The figures are estimates, good to about a factor of two. They assume live remote control, which works in
Earth orbit and on the Moon (2.6 s round trip) but not at Mars and beyond; the game has one number per
facility.

### Figures

| Facility | Vanilla | Now | Basis |
|---|---|---|---|
| Vehicle Assembly | 10 | **1,000** | A low-rate launcher line is 2,000-3,000 people (ULA, Rocket Lab) for the 4-7 vehicles a year the game's build times give; shop-floor and test staff stay on site |
| Electronics Factory | 40 | **80** | $33M a year of output is a 200-person contract electronics plant |
| Exotic Alloy Production | 20 | **20** | Batch vacuum melting |
| Alloy Smelting | 10 | **15** | Solids process plant |
| Glass Kiln | 10 | **12** | Solids process plant |
| Polymers Production | 20 | **8** | Fluids plant plus pelletising |
| Fuel Refinery | 5 | **8** | Electrolysis, liquefaction, storage |
| Electrolysis Plant, CO2 Electrolysis | 10 | **6** | Fluids process plant |
| Hydroponic Farm | 5 | **8** | About 2 ha of intensive greenhouse |
| Agricultural Complex | 100 | **20** | Farm plus packaging plant at 9 t a day |
| Fissiles Mine | 10 | **20** | About 55 t a year against a 600-person, 7,000 t mine |
| Rare Metal Extractor | 5 | **12** | Mine plus separation plant |
| Mining Facility (Earth) | 0 | **12** | Small underground mine crew |
| Metal Mining Base | 5 | **6** | Maintenance crew of an automated mine |
| Carbon, Silicon, Water Ice, Fuel extractors | 5 | **4** | Floor |
| CO2, nitrogen, oxygen, hydrogen, noble gas extractors | 5 | **4** | Air separation plants run nearly unattended |
| Fusion Reactor | 200 | **400** | ITER-class operating organisation; speculative |
| Carbon Power Plant | 200 | **60** | Coal plant at 0.2-0.3 staff per MW, remote control room |
| Geothermal Power | 100 | **20** | Binary plants run remotely |
| Hydrogen Power Plant, Chemical Reactor | 150 / 100 | **12** | Combined-cycle gas plant |
| Remote Power Emitter / Receiver | 0 | **10 / 5** | Speculative |
| Solar Array, Wind Power | 2 | **1** | Unattended; occasional maintenance |
| Space Elevator | 50 | **800** | A Channel Tunnel-sized operator; speculative |
| Launch Pad | 0 | **100** | Pad, propellant and integration crews; launch control is remote |
| Catapult, Magnetic Rails, Rotary Launcher, Mass Driver | 20 / 0 | **60** | Speculative |
| Observatory | 5 | **20** | Remote observing; technicians on site |
| Spacecraft Construction Module | 10 | **2,500** | Counts as four Vehicle Assemblies in the game (ability parameter 4), sharing overheads |
| Electronics Module | 10 | **80** | Same output as the factory |
| Fusion / Nuclear Reactor Module | 15 | **40 / 20** | A fortieth and a tenth of the surface plants' output |
| Agriculture Module, Fuel Production Module | 5 | **8** | Same output as the farm and refinery |
| Construction Equipment | 0 | **30** | See Construction crews below |
| Orbital Construction, station Construction Module | 0 / 5 | **10** | See Construction crews below |
| Mining Module, Mobile Refinery | 0 | **4** | Floor, like the fixed extractors |
| Solar Power Module | 2 | **1** | |
| Power Receiver / Emitter Module | 5 | **0** | |

Unchanged:

- **Nuclear Reactor (200):** the on-site minimum of a 500 MW plant is what vanilla already asks.
- **Research Laboratory and Laboratory Module (18), Helium-3 Extractor (20):** the user's decisions. (18 is
  Solex's lab; Realistic Economy multiplies a lab's staff, power and cost by the played company's lab size,
  up to 10 for Roscosmos, and removes ESA's starting lab: its README, "Research".) A
  realistic figure for the He-3 extractor at the game's output would be thousands, for the same reason its
  price is capped.
- **Free-standing orbital facilities** (Orbital Shipyard, Orbital Fuel Refinery, orbital power stations)
  stay at 0 for now. On the same basis the shipyard would be 1,000.
- Uncrewed items, habitats, the other mobile modules, hidden "_big" variants, release stations and test entries.

### Construction crews

One Construction Equipment, Orbital Construction or station Construction Module is one build slot: it
builds one facility at a time, at that facility's build time. More units build more things at once, not
faster. Teddit's `constructionRespectsEfficiency` patch (on by default, `gameplay_patches.yaml` in the
Teddit folder) makes a slot work at the share of its staff it gets, so an unstaffed unit builds nothing.
The game still lets you order the build; it just does not progress. A unit can be switched off while
nothing is being built, which frees its crew.

- **Surface, 30.** The figure was set when typical facilities (125-370 t of materials) took 50-150 days,
  1-2.5 t a day: installing industrial plant takes roughly 150 man-hours per tonne, which is 20-45 people
  on site. Since the build-time pass (see Build times) the same facilities take 120-365 days, which also
  covers delivery, foundations and commissioning; 30 stays the crew at the peak of installation. Unlike
  operating a plant, craft labour cannot be done remotely, so nothing is cut for remote work.
- **Orbit, 10.** A slot assembles about 0.4-0.5 t a day (station core 160 t in 365 days, shipyard 225 t in
  540), about 5 times the rate at which the ISS was assembled (it was 1.5-2 t a day, 20 times, before the
  build-time pass). Spacewalks, arm work and outfitting for that still need a crew of about 10. The station
  Construction Module does the same job, so it has the same crew. The interstellar shipyard's built-in
  Orbital Construction needs its 10 as well.

Both figures are estimates, good to about a factor of two. Every company starts with Construction
Equipment on Earth (`facility_placements.yaml`; ten of them, see "Starting Construction Equipment"),
because the equipment itself cannot be built without one.

### Starting staff on Earth

Every company starts with a Vehicle Assembly, an Observatory, a Launch Pad and a first Construction
Equipment on Earth, which now need about 1,170 people against 30-45 in vanilla. `starting_resources.yaml` adds
**1,230 humans on Earth to each of the five companies** in new games. Old saves get nothing: there the
player has to recruit the staff (about 1,100 people), and the company has to have a Construction Equipment
already.

### Starting Construction Equipment

**Every company starts with ten Construction Equipment on Earth** (the user's decision), so it can build ten
things at once there from day one. A space agency and its contractors work on many sites at a time, and with
a single slot a company that starts with 11 to 15 assembly lines could add one facility at a time. Each one
costs its upkeep ($20,000 a day before purchasing power, $73M a year for the ten) and 30 staff;
`starting_resources.yaml` adds 270 people for the nine beyond the first.

### Starting Vehicle Assemblies

One Vehicle Assembly builds one launch vehicle or spacecraft at a time, and the game's start saves give
every company one. In 2020 the real organisations had many rockets in production at once, so new games
start with as many assemblies as each had in parallel production, taking the middle of the range. The
figures are the user's (`plugins\RealisticEconomy\BUDGETS.md`):

| Organisation | Launched in 2020 | In parallel production | Assemblies at start | Staff added |
|---|---|---|---|---|
| SpaceX (Solex) | ~22 | ~10–14 | **12** | 12,780 |
| NASA | 0 (8 bought) | ~2, ~9–12 with contractors | **11** | 11,730 |
| Roscosmos | ~10 | ~10–12 | **11** | 11,730 |
| China (CNSA) | ~15–18 | ~12–18 | **15** | 15,930 |
| ESA (ArianeGroup, Avio) | 5 | ~10–14 | **12** | 12,780 |

"Staff added" is the 1,230 and the assemblies' share only; the Construction Equipment (270) and the solar
arrays of the starting habitats come on top ("Starting housing" has the totals).

- **NASA's count includes its contractors.** NASA builds almost nothing itself (two SLS in flow) and bought
  8 launches in 2020 from United Launch Alliance and Northrop Grumman. In the game a company can only launch
  what it builds, so their production lines are NASA's.
- `facility_placements.yaml` adds the assemblies beyond the first (Teddit adds to what the start save
  holds) and solar arrays to power them: 0.5 power per assembly, covered twice over (Solex, ESA and CNSA 3
  arrays, NASA and Roscosmos 2; the arrays of the starting habitats are counted in the same entries).
- `starting_resources.yaml` adds 1,050 people per added assembly on top of the 1,230: the 1,000 it needs
  and a 5 % reserve.
- Each assembly costs its normal upkeep ($20,000 a day, $7.3M a year, less for a company with a
  purchasing-power factor).
- The game's build times are shorter than the real ones, so a company that kept every assembly busy would
  out-build 2020: 11 assemblies give Roscosmos 40 Sparrows a year against about 10 real launches. Money is
  the limit (Realistic Economy, "Funding").

### Starting housing

**Every company starts with enough Habitats on Earth to house its whole staff** (the user's decision). The
start saves hold two Habitats (200 places) for 200 people; with the realistic worker counts a company starts
with 12,000 to 16,000, so `facility_placements.yaml` adds the rest:

| Company | Staff on Earth | Habitats (start save + added) | Places | Solar arrays added for them |
|---|---|---|---|---|
| Solex, ESA | 13,278 | 2 + 131 | 13,300 | 28 |
| NASA, Roscosmos | 12,226 | 2 + 121 | 12,300 | 26 |
| CNSA | 16,434 | 2 + 163 | 16,500 | 34 |
| Debug Agency | 1,600 | 16 | 1,600 | 3 (7 in all) |

- A Habitat houses 100 and draws 1 power, so one Solar Array (5 power) is added for every five Habitats,
  plus one spare, and `starting_resources.yaml` adds the one person each array needs. The two files must be
  changed together: more staff needs more Habitats.
- Habitats have no upkeep. The arrays cost theirs: $6,000 a day each before purchasing power, about $61M a
  year for Solex's 28 and $74M for CNSA's 34.
- Real staff on Earth live in ordinary towns. The game has no such thing, so a Habitat stands for it.

What housing does in the game (read from `ObjectInfoData`):

- **It does not limit who can work.** Unhoused staff run facilities all the same.
- **It earns nothing on Earth.** Colonist income counts the smaller of population and habitat capacity, times
  a factor set per body: 0 for Earth, 1 for every other body (`ObjectInfo.humanDailyMoneyProductionMultiplier`,
  read from the game's scene file `level3`; it is not in Teddit's dump).
- **Housed people eat half as much** (`Economic.crewInHabitatsLifeSupportConsumptionMultiplayer` = 0.5). Only
  the player's staff eat. The year of supplies the player starts with (Realistic Techs) is computed from
  the game's own demand figure, so it follows.
- **The player's population shrinks when it is above habitat capacity**, at up to 1 % a year, and can grow
  when there is room and food. Before this change that was up to about 130 people a year to replace for
  Solex; now the staff is stable.

## Research

`research.yaml` does these things:

- **Ship researches in the Spacecraft branch** (the user's decision). Every vanilla ship has its own research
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
  BorrowIcons`, which accepts a spacecraft id as the source). Artemis borrows the Centaur's picture as a ship
  (`iconRef: centaur`), so the two nodes look alike.

  **Hestia stays on Crewed Flight** (`research_lifesup_1`), which already unlocks the Crew Compartment Type-S it
  carries (the user's decision). ESA starts without it, so it has no capsule, as in reality.

  Kept in step with this file: Realistic Spacecraft creates the researches before a save is read and grants
  their ships (`[Unlocks] ExtraUnlocks`); Realistic Techs hands them out at the start (`[PerCompany]
  AddResearch`), sets Stratos' prerequisite itself (`[TechTree] Requirements`) and gives them their ships'
  pictures (`[TechTree] BorrowIcons`). A save made before this change keeps the ships it had unlocked.
- **Launch Vehicles prerequisites.** Aluminium-Ice Rockets and Reusable Launch Vehicles both need only
  **Early Launch Systems**; Condor needs Improved Reusable Rockets (and Polynitrogen Fuel); Modular Rocket
  Construction needs Superheavy Launch (and On-Site 3D Printing), as does Improved Reusable Rockets. Improved Stack Assembly, which now
  gates nothing, costs 1,200,000 work-hours instead of 4,080,000 (its bonus, half the build cost and twice the build
  speed for every launch vehicle and spacecraft, is set by the Realistic Spacecraft plugin). Reusable Launch Vehicles unlocks only
  **Falcon**; **Eagle** moves to **Superheavy Launch** (`research_lv_main2`, hidden and unused in vanilla),
  which follows it: a Super Heavy is a second programme, years after the first booster landing. The reasons and the resulting
  tree are in the Realistic Techs plugin's README, which applies the same prerequisites early.
- **Communication Satellites** (`research_commsats`) also unlocks the Communication Satellite Batch module, and
  needs the Observation root instead of Space Telescopes (comm satellites predate space telescopes by decades;
  Solex keeps them without Space Telescopes).
- **Space Telescopes** (`research_observation_3`) also unlocks the space telescope module (free in vanilla) and
  the observation and navigation satellites.
- **Orbital Data Centres** (`research_orbital_datacenters`) is a new research, created by Teddit (which can
  add research: it appends the node to the tree under its `newViewResearchTreeParent`, here Communication
  Satellites, its prerequisite). It costs 4,080,000 work-hours, vanilla's cost of Superheavy Launch (which
  now costs 1,500,000), whose Eagle it needs anyway, and unlocks the orbital data centre (module and orbit facility). Teddit takes a new research's icon
  only from an image file, so the Realistic Techs plugin gives it the Communication Satellites icon
  (`[TechTree] BorrowIcons`).
- **Tech-gated facilities.** It says which research unlocks the facilities and modules that vanilla lets
  everyone build without research: mining module → ISRU,
  station Habitat Module → Modular Microgravity Infrastructure, station Construction Module → In-Orbit
  Production, and so on. The ground mines and extractors, the vehicle assembly and Construction Equipment stay free, as in
  vanilla: their realistic staff and build costs already make them hard to exploit early. (Construction
  Equipment was behind Planetary Habitats for a while, which left nobody able to build anything on
  Earth.) It also makes Modular Microgravity
  Infrastructure the start of the Colonization branch, with Planetary Habitats and Spin-Grav Habitation
  behind it. The Realistic Techs plugin (`plugins\RealisticTechs`) sets the locks, applies the same
  prerequisites early, moves the branch root in the tree display, and has the full table in its README.

## Decisions

- **Kestrel and Albatross were removed** from this mod. Both are unused content: nothing unlocks them, and
  Albatross still has a placeholder icon.
- **Refinery recipe kept vanilla** (90 hydrogen + 30 oxygen → 120 fuel). An earlier version changed it to a
  realistic hydrolox mixture ratio; that change was reverted.

## Files

- `teddit.json`: mod manifest.
- `resources.yaml`: real-world resource prices.
- `facilities.yaml`: facility and module recipes and worker counts (generated), and the hand-written satellite
  modules and facilities (communication, navigation, observation, data centre).
- `launch_vehicles.yaml`: rocket propellant and recipes.
- `spacecraft.yaml`: ship masses, tanks and cargo; the Centaur's full definition; the three added landers.
- `research.yaml`: the new Centaur, Perseus, Artemis and Orbital Data Centres researches; Stratos, Selene and
  Hermes prerequisites; Hestia on Crewed Flight; the Launch Vehicles prerequisites (Superheavy Launch for Eagle,
  Improved Stack Assembly cost); the satellite unlocks; which research unlocks each tech-gated facility;
  Modular Microgravity Infrastructure as the Colonization root.
- `starting_resources.yaml` (new games): the World Government's population on Earth is 8 billion instead of
  8 million. One human resource is one person, and this is the market communication satellites around Earth
  serve. Only the player's population uses life support or grows, so the larger stock has no upkeep.
  It also gives each of the five companies 1,230 more humans on Earth, the staff their starting facilities
  now need (see Workers), plus 1,050 for each extra Vehicle Assembly they start with (see Starting Vehicle
  Assemblies). The Debug Agency (a test company added by the Debug Agency plugin) has no
  vanilla staff, so its 1,600 on Earth and 100 in Earth orbit are set here.
- `facility_placements.yaml` (new games): Solex starts with 2 communication satellite units in Earth orbit,
  the two Starlink launches flown before 1 January 2020 (60 satellites each, May and November 2019). The
  agencies start with their countries' navigation and observation satellites of January 2020 (the user's
  request; the reasoning is in the file's header): navigation pairs NASA 15 (GPS, 31 satellites), ESA 11
  (Galileo, 22 usable), CNSA 14 (BeiDou-3, 28), Roscosmos 12 (GLONASS, 24); observation units of about 25 t
  NASA 4, ESA 2, CNSA 3, Roscosmos 1. Nobody starts with an orbital data centre, and the agencies' telecom
  satellites stay out. Also: every company starts with one launch pad on Earth (Launch Pad
  research is removed from everyone's starting tech by the Realistic Techs plugin) and 10 Construction
  Equipment (ten build slots; see Construction crews), and NASA,
  Roscosmos and CNSA start with a finished modular station core in Earth orbit (named ISS (Unity),
  ISS (Zvezda) and Tiangong by that plugin). ESA has no station; it starts with one Crew Compartment Type-S
  on Earth (its share of Orion) because it no longer starts with Crewed Flight. The Debug Agency is not in
  the game's start saves, so its whole base on Earth is placed here: headquarters, 16 habitats, observatory,
  space telescope, 7 solar plants, vehicle assembly and launch pad, plus 10 Construction Equipment modules (`module_construction`)
  for testing bases on other bodies. In Earth orbit it gets 10 Orbital Construction facilities
  (`build_space_construction`) and 1,000,000 t of every material and propellant (`starting_resources.yaml`),
  so orbital building can be tested without launching anything. In a game without the Debug Agency
  Teddit skips its entries (here and in `starting_resources.yaml`) and logs one line for each.
