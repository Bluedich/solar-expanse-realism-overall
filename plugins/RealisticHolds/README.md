# Realistic Holds

A BepInEx 5 plugin for Solar Expanse with its own Teddit data (this folder: `teddit.json`, `spacecraft.yaml`,
`icons/`). It needs the game, BepInEx and Teddit, nothing else (the user doesn't count Teddit against
"standalone", 2026-12-13). The realism pack overrides its values: Realistic Spacecraft's `spacecraft.yaml` and
`config/hugos.solarexpanse.realisticholds.cfg`.

**What it changes** (the user's request, 2026-12-13: remove crew modules, give every ship a crew capacity, and split
its payload by the Realistic Storage classes):

1. **Crew seats instead of Crew Compartments.** The player carries crew in a ship's seats; compartments are AI-only.
2. **Holds per class.** A ship's payload is crew seats + a liquid hold (fluids) + a bulk hold + a cargo hold (goods and
   every module). Each class goes only in its own hold.
3. **Ship variants:** Liner (crew), Tanker (liquids), Freighter (cargo), Bulker (bulk, the big ships), Mixed, with
   realistic dry masses and payloads (the user's study, 2026-12-14).
5. **Total payload** (2026-12-14): the game's cargo capacity caps the crew and every hold together; the holds are
   ceilings for their class and can add up to more than it.
4. **The capsule researches add seats:** Improved Capsule Construction +25 %, STO Transports +25 %.

## 1. Crew seats (`src\Cabins.cs`)

The game moves crew only inside a module with the CrewTransport ability (a Crew Compartment): the planner's crew
slider is on its cargo row, launch takes the crew from the base, arrival adds them to the destination and puts the
compartment there in stock, cyclical routes fill a stand-in copy each trip, and life support, crew mass and the
"crew to Luna / Mars" contracts read it. About 45 game methods read crew that way. Replacing it would mean
patching all of them, so the plugin keeps the mechanism and gives each crewed ship type a **hidden cabin module**:

- `cabin_<ship type id>`: a copy of the Crew Compartment Type-S with no mass (the seats are in the ship's dry mass),
  no upkeep, no price and no build time, locked for everyone, with as many seats as the ship after the research
  bonus. Shown as "Seats: <ship>". Created before a save is read, because stock and cyclical routes store module IDs.
- **The player's stock holds one cabin for each crewed ship at a location** (parked, with a planned flight,
  launching or landing), kept in step every second and when the planner opens, added one unit at a time (with a count
  above 1 and no stack yet, the game builds one unit and queues the rest as construction, which needs Construction
  Equipment there; fixed 2026-12-16). In the planner, "Add crew module"
  offers the planned ship's cabin; its slider is the seats. The cabin leaves with the ship, is unloaded with it at
  the destination and stays there with it. A ship that leaves without crew leaves its cabin behind; the next pass
  moves it. Units selected in an open planner are never removed.
- **The planner offers only the planned ship's cabin**, and no real Crew Compartment to a ship that has seats
  (`[Crew] HideCompartments`). The build menu has no compartment for the player and no cabin for anyone.
- **Rocket-only flights** (the Orbital Payload Container) have no seats: crew go to orbit in a Hestia.
- **Contracts:** the game already accepts any CrewTransport module for "deliver a crew compartment with crew"
  (Lunar Landing, Humans on Mars) but adds up the cargo's mass against 1; a cabin with crew counts as 1 t there.
- **Cyclical routes** scheduled with a real compartment (old saves) fill the ship's cabin instead (logged once
  per route). A cabin route works as the game's compartment routes do: each trip gets a stand-in filled with crew.
- **Crew mass:** a cabin weighs nothing, so a crew is its people only: 1 t each in vanilla, 0.1 t with Realistic
  Spacecraft.

## 2. Holds per class (`src\Planner.cs`, `src\Holds.cs`)

- `[Ships] Holds` lists each ship type's seats and holds. A type that is not listed keeps one general hold and takes
  compartments, as in vanilla (Iris, Perseus, Metis, the sails, Athena).
- Classes: Realistic Storage's (`[Classes]`, same defaults): liquid = fluids, bulk, cargo = goods and every module
  (but the cabins). Supplies loaded as cargo go in the cargo hold; the life-support tank is outside the holds.
- **Planner:** the player's flight is refused (greyed-out Schedule button, the reason in its tooltip, as Realistic
  Storage does) when a class holds more than its hold × the number of ships, or there are more cabins than ships.
  The game's own total limit (cargo capacity, rocket payload) still applies.
- **Total payload** (the user's decision, 2026-12-14: seats, three holds and the total cap, nothing else; a shared hold
  with a room per seat and per tonne of bulk was tried the same day and dropped). Each hold is a ceiling for its class;
  the game's cargo capacity, shown as **Total payload**, caps everything aboard. A crew member weighs 0.1 t (Realistic
  Spacecraft: launches, propellant, the game's own mass checks) and **reserves 1 t of the Total payload that cargo
  cannot use** (`[Crew] PayloadPerSeat`: seat, room and life support; the user's request of 2026-12-14, clarified
  2026-12-16: it is space, not mass). The planner refuses a flight whose liquids + bulk + cargo exceed what the crew
  leave of the Total payload × ships (never below 0: a full cabin always flies, then with no room for cargo, so the
  seats added by research are usable even where 1 t each would exceed the Total payload: Hestia, 6 seats, 4 t).
  Until 2026-12-16 crew + cargo had to fit the Total payload, so a Hestia with both capsule researches could not fly
  its 5th and 6th seats. What it gives:
  - **Cargo can fully replace crew:** a Liner's cargo hold is its habitat volume as cargo (0.9 × the base payload, the
    Freighter's), so an empty Liner carries as much cargo as a Freighter. Its crew quarters stay in its dry mass (the
    price of the seats).
  - **Crew replace cargo, to a lesser extent:** a Freighter has a quarter of its Liner's seats (few facilities on board).
  - **Bulk replaces cargo or crew:** the bulk hold of a Liner, Freighter or Mixed goes up to the Total payload (1 × the
    base payload, the unreinforced structure).
  - Liquids keep their own tanks, which count towards the Total payload too.
- **Cyclical trips** are cut to the holds, then to what the crew's reserved space leaves of the Total payload (cargo
  first, then bulk, then liquids), last row first, in whole tonnes; the crew keep their seats.
- **Cyclical Module Delivery** (`plugins\CyclicalModuleDelivery`), when installed, loads a trip's modules only into the
  cargo hold × the ships and within what the crew leave of the Total payload, then has this plugin cut the trip's
  resources to the holds (`HoldsApi.ModuleRoom`, `HoldsApi.CutTrip`). Before 2026-12-16 it filled modules up to the
  whole Total payload (a Mixed Stratos took 150 t of modules in its 90 t cargo hold).
- **Ship tooltips** list the seats (after the bonus) and the holds, formatted like the game's own rows ("Crew seats:",
  "Payload per crew member:", "Liquid hold:", "Bulk hold:", "Cargo hold:", with the mass in its short format, "20KT"). The game's "Cargo Capacity"
  row is relabelled **Total payload** (the user's request).
- **Realistic Storage** reads the table (`RealisticHolds.HoldsApi.Ceilings`: the holds and the Total payload): a parked
  ship's liquid, bulk and cargo holds store fluids, bulk and goods only, each hold a ceiling and the Total payload the cap
  on all of them, as in flight (a parked Freighter holds 150 t of bulk or 135 t of goods). `HoldsOf`, a fixed split
  (liquid, then cargo, then bulk), stays for Realistic Storage 1.0.0; it gave a Freighter only 15 t of bulk.
- **AI companies** keep compartments and one general hold. A ship with seats adds `[AI] CompartmentRoomPerSeat`
  (1.1 t) per seat to its cargo capacity for them, so a Hestia (0.4 t) still takes a Type-S compartment with its crew
  (5.5 t). The user accepted the AI's advantages (crew to orbit on a bare rocket, crew size set by the compartment,
  crew mass counted twice) for the least coupling with AI code: no AI planning code is patched.

## 3. Variants (`spacecraft.yaml`, `src\Variants.cs`, `tools/ship_variants.py`)

| Ship | Variants (new IDs: `<base id>_liner`, `_tanker`, `_freighter`, `_bulker`) |
|---|---|
| Hestia | Liner (existing ID) only: no Freighter (the user's decision, 2026-12-15) |
| Artemis | Liner (existing ID), Tanker, Freighter |
| Centaur | Freighter (existing ID), Tanker, Liner (the user's request, 2026-12-13); shown as CENTAUR CARGO, CENTAUR TANKER, CENTAUR CREW |
| Selene | Freighter (existing ID), Tanker |
| Stratos, Hermes, Hecate, Prometheus, Hephaistos, Ariane, Cronos, Nike, Sirius, Zeus | Mixed (existing ID), Liner, Tanker, Freighter, Bulker (the user's request, 2026-12-14); Stratos's Liner and Freighter are shown as STRATOS CREW and STRATOS CARGO |
| Iris, Perseus, Metis, Athena | one variant, unchanged |

Hestia, Artemis and Centaur are Realistic Spacecraft's ships: their variants are in its data. This folder's
`spacecraft.yaml` has the vanilla ships (vanilla scale), which Realistic Spacecraft overrides. The existing IDs keep
their place in saves and take one role. Names (the user's request, 2026-12-15): Centaur's and Stratos's Liner and
Freighter are called **Crew** and **Cargo** (only the names; the IDs and roles stay). The existing Centaur ID is renamed by
the plugin (`[Ships] Names`, injected into the game's translations; Teddit names only the ships it creates). Hermes is not AI only (the user's correction): it gets all five variants.

- **Unlocks:** every research that unlocks a ship also unlocks all its variants (the user's rule): the plugin adds them
  to that research's unlock list at runtime, so the research window lists them, and a variant also counts as unlocked
  whenever its base ship is (`Company.IsUnlockSpacecraftType`), so companies that finished the research earlier have
  them too. Log: "Variants: added to the unlocks of their base ship's research: N".
- **Engines:** Teddit's new ships have no hull design, so their exhaust velocity and thrust would be plain numbers
  without the engine research bonuses. Each variant reads its base ship's (`GetExhaustV`, `GetThrust`): same engines
  and propellant tanks across a ship's variants.
- **Created before a save is read** (`[Ships] TedditModFolder`), as Realistic Spacecraft does for its ships.
- **Icons:** the base ship's picture with a role badge at the top middle, 36 px in a 128 px icon (style "C", a bare
  glyph with a dark outline; the user moved it from the top-left corner and shrank it from 46 px on 2026-12-16, after
  comparing top middle, top right and the centre on `boards/variants_positions.png`): the crew resource's orange human for Liner, the fuel resource's purple drop for Tanker, the tooltip's
  white "Cargo Capacity" cube for Freighter (the user chose white over green and cyan), the metal resource's grey ingot
  for Bulker (`solar_expanse_icons_1`); Mixed has none. This replaces
  CLAUDE.md's "draw 3 options" rule for variants only. Generator: `tools/icons/variant_badges.py`. A ship research keeps the plain picture (the user's
  rule): where an existing ID now has a badge (Centaur, Artemis), its research sets the plain one with `icon:` in
  Realistic Spacecraft's `research.yaml`. Hestia's research (Crewed Flight) has its own vanilla icon.
- **Price** (realism pack): the base ship's value × dry mass ÷ the base ship's (Realistic Economy README, "Build
  costs"); materials the same ratio; build time the base ship's. Vanilla scale: `buildCost` = the base ship's vanilla
  value × the same ratio, no materials.

### The rules behind the numbers

Descriptions are written double-quoted: a plain YAML value containing ": " is invalid, and Teddit skipped every new
variant the first time (log: "Skipping malformed block").

All in `tools/ship_variants.py`, which writes this folder's `spacecraft.yaml`, the generated section of Realistic
Spacecraft's and prints the tables below, the `[Ships] Holds` tables and the economy values. Change the script, not
the numbers.

- **Whole tonnes:** every hold is a whole number of tonnes (the planner loads whole tonnes; the user's rule).
- **Dry mass = base structure + the equipment of its holds**, with scale economies (the user's request: a bigger
  hold of the same kind is lighter per tonne or per seat):

  | Hold | Mass (t) | Calibration |
  |---|---|---|
  | Crew, short trips (Hestia, Artemis, Centaur) | 1 + 1.0 × seats | Soyuz / Crew Dragon about 1.25 t per seat at 4 seats |
  | Crew, long trips (the others) | 9 + 1.5 × seats | shared life-support core, galley, hygiene, storm shelter + a cabin each: 3 t per seat at 6, 1.6 at 80 |
  | Liquid | 0.30 × L^(2/3) | Centaur stage 2.3 t for 20.8 t; Shuttle external tank 26 t for 730 t |
  | Bulk | 0.24 × B^(2/3) | a shipping container 2.2 t for 28 t |
  | Cargo, open bay or adapter | 0.30 × C^(2/3) | |
  | Cargo, pressurised (the Hestia Liner's cabin, every big Liner's habitat) | 0.68 × C^(2/3) | 2 t for 5 t (Cargo Dragon, Progress) |
  | Supply stores (the tank) | 0.30 × S^(2/3), S in tonnes | racks, pantry, freezers |

  Surfaces grow as capacity^(2/3); crew quarters have a shared core plus a fixed mass per seat, so the economies level
  off instead of reaching absurd values.
- **Base structure:** big ships = today's dry mass − the bay their general hold implied (0.30 × C^(2/3)); small ships
  (real stage masses without payload equipment) = today's dry mass.
- **Payloads** (the user's study, 2026-12-14): an existing design adapted without a full redesign, delta-v disregarded.
  Thrust is not the limit (the spine never carries more than the engine pushes); bending, vibration modes, keeping the
  centre of mass on the thrust axis and how far the truss can be stretched (about 3 × the cargo envelope) are. So
  cargo density sets the order:

  | Variant | × base payload | Limit (the study) | Here |
  |---|---|---|---|
  | Bulker | 1.5-2 | mounts, floors, bending; compact, near the thrust axis; 2 × still fits the bay | 1.75, bulk only |
  | Tanker (water, oxygen) | 1.3-1.5 | slosh, the centre of mass moving as tanks drain; 1.5-2 × the bay in external tanks | 1.4 |
  | Freighter (boxed goods) | 0.8-1 | length: 1 × needs ~3 bays, a long stack lowers vibration frequencies | 0.9 cargo |
  | Liner | 0.5-0.8 | volume and power (~300 people with a storm shelter, ~200 fully shielded; 0.3-0.6 MW of life support) | crew, quarters, supplies and stores ≤ 0.65 |

  The unreinforced structure carries 1 × the base payload: the Total payload of the Liner, Freighter and Mixed, and their
  bulk ceiling. Liner = the most seats whose crew (crew mass), quarters, trip supplies and stores weigh no more than
  0.65 × the base payload; cargo hold 0.9 × (as the Freighter: same envelope). Freighter = 0.9 × as cargo, a quarter of
  the Liner's seats. Mixed = a tenth of the Liner's seats, 30 % of the payload in tanks, a cargo hold of 60 %, bulk up
  to the rest. Small ships' holds are set by hand (no bulker); a small Liner's Total
  payload is 1 t per seat + the cargo it carried beside its full crew (Hestia 4 t: 4 crew, or 3 and 1 t; Artemis 6 t: 4
  crew and 2 t; Centaur Liner 2 t: 2 crew, or 1 and 1 t).
  Not modelled: liquid hydrogen's low density (0.2 × in the study) would need a density per resource; the Tanker's
  ratio is water's and oxygen's.
- **Life-support tank** (`maxLifeSupport`) = seats × trip days × 0.2 units (a person uses 0.2 units a day aboard in
  both scales; 16 kg with Realistic Spacecraft). Reference trips: Hestia, Artemis, Centaur 30 days; Stratos 180;
  Hermes and Prometheus 270 (the user's); Hecate 365; Hephaistos and Cronos 120; Ariane and Nike 90; Sirius 60;
  Zeus 30 (assumptions). Tankers and Bulkers have none; a Freighter's tank covers its few seats.
- **Cargo capacity** (the game's single payload figure, shown as Total payload; the AI and the planner's total check
  use it, the rocket checks weigh what is loaded) = the structure's limit where the holds overlap, else seats × 1 t +
  the holds.
- **Dry mass where the holds overlap:** a Liner's cargo hold is its habitat: a pressurised shell sized for that cargo
  (0.68 × C^(2/3)) with the crew quarters in it; a Freighter's is an open cargo bay (0.30 × C^(2/3)) with its few crew
  quarters; bulk rides in the same bay, with no equipment of its own. The Bulker has a bulk bay, sized for 1.75 ×.
  The Liner's shell was added in a balance pass (2026-12-16, the user's request): without it the habitat had no
  structure, and a Liner weighed barely more than its Freighter while carrying the same holds and four times the
  seats (Hermes 168 t against 163 t, Stratos 152 t against 136 t), so it beat the Freighter outright on the smaller
  ships. Now Stratos 170 t against 136 t (+25 %), Hermes 181 t against 163 t (+11 %), Hecate 251 t against 177 t
  (+42 %); price and materials follow the dry mass. Seats and holds are unchanged.

### Realism pack values

| Ship | Variant | Seats / liquid / bulk / cargo | Tank (units) | Dry (t) | Total payload (t) |
|---|---|---|---|---|---|
| Hestia | Liner (existing ID) | 4 / 0 / 1 / 1 | 24 | 8.5 | 4 |
| Artemis | Liner (existing ID) | 4 / 0 / 4 / 4 | 24 | 16.9 | 6 |
| Artemis | Tanker | 0 / 30 / 0 / 0 | 0 | 13.9 | 30 |
| Artemis | Freighter | 1 / 0 / 30 / 20 | 6 | 15.4 | 30 |
| Centaur | Liner | 2 / 0 / 1 / 1 | 12 | 5.6 | 2 |
| Centaur | Tanker | 0 / 4 / 0 / 0 | 0 | 3.1 | 4 |
| Centaur | Freighter (existing ID) | 0 / 0 / 4 / 4 | 0 | 3.1 | 4 |
| Selene | Tanker | 0 / 5 / 0 / 0 | 0 | 6.9 | 5 |
| Selene | Freighter (existing ID) | 0 / 0 / 5 / 5 | 0 | 6.9 | 5 |
| Stratos | Mixed (existing ID) | 2 / 45 / 105 / 90 | 72 | 134 | 150 |
| Stratos | Liner | 18 / 0 / 150 / 135 | 648 | 170 | 150 |
| Stratos | Tanker | 0 / 210 / 0 / 0 | 0 | 122 | 210 |
| Stratos | Freighter | 4 / 0 / 150 / 135 | 144 | 136 | 150 |
| Stratos | Bulker | 0 / 0 / 262 / 0 | 0 | 121 | 262 |
| Hermes | Mixed (existing ID) | 1 / 30 / 70 / 60 | 54 | 162 | 100 |
| Hermes | Liner | 8 / 0 / 100 / 90 | 432 | 181 | 100 |
| Hermes | Tanker | 0 / 140 / 0 / 0 | 0 | 152 | 140 |
| Hermes | Freighter | 2 / 0 / 100 / 90 | 108 | 163 | 100 |
| Hermes | Bulker | 0 / 0 / 175 / 0 | 0 | 151 | 175 |
| Hecate | Mixed (existing ID) | 4 / 150 / 350 / 300 | 292 | 170 | 500 |
| Hecate | Liner | 40 / 0 / 500 / 450 | 2,920 | 251 | 500 |
| Hecate | Tanker | 0 / 700 / 0 / 0 | 0 | 155 | 700 |
| Hecate | Freighter | 10 / 0 / 500 / 450 | 730 | 177 | 500 |
| Hecate | Bulker | 0 / 0 / 875 / 0 | 0 | 153 | 875 |
| Prometheus | Mixed (existing ID) | 8 / 240 / 560 / 480 | 432 | 248 | 800 |
| Prometheus | Liner | 83 / 0 / 800 / 720 | 4,482 | 397 | 800 |
| Prometheus | Tanker | 0 / 1120 / 0 / 0 | 0 | 227 | 1120 |
| Prometheus | Freighter | 20 / 0 / 800 / 720 | 1,080 | 263 | 800 |
| Prometheus | Bulker | 0 / 0 / 1400 / 0 | 0 | 224 | 1400 |
| Hephaistos | Mixed (existing ID) | 27 / 450 / 1050 / 900 | 648 | 360 | 1500 |
| Hephaistos | Liner | 268 / 0 / 1500 / 1350 | 6,432 | 774 | 1500 |
| Hephaistos | Tanker | 0 / 2100 / 0 / 0 | 0 | 310 | 2100 |
| Hephaistos | Freighter | 67 / 0 / 1500 / 1350 | 1,608 | 414 | 1500 |
| Hephaistos | Bulker | 0 / 0 / 2625 / 0 | 0 | 306 | 2625 |
| Ariane | Mixed (existing ID) | 52 / 750 / 1750 / 1500 | 936 | 601 | 2500 |
| Ariane | Liner | 523 / 0 / 2500 / 2250 | 9,414 | 1380 | 2500 |
| Ariane | Tanker | 0 / 3500 / 0 / 0 | 0 | 514 | 3500 |
| Ariane | Freighter | 130 / 0 / 2500 / 2250 | 2,340 | 710 | 2500 |
| Ariane | Bulker | 0 / 0 / 4375 / 0 | 0 | 509 | 4375 |
| Cronos | Mixed (existing ID) | 18 / 300 / 700 / 600 | 432 | 1544 | 1000 |
| Cronos | Liner | 177 / 0 / 1000 / 900 | 4,248 | 1822 | 1000 |
| Cronos | Tanker | 0 / 1400 / 0 / 0 | 0 | 1508 | 1400 |
| Cronos | Freighter | 44 / 0 / 1000 / 900 | 1,056 | 1579 | 1000 |
| Cronos | Bulker | 0 / 0 / 1750 / 0 | 0 | 1505 | 1750 |
| Nike | Mixed (existing ID) | 105 / 1500 / 3500 / 3000 | 1,890 | 789 | 5000 |
| Nike | Liner | 1053 / 0 / 5000 / 4500 | 18,954 | 2326 | 5000 |
| Nike | Tanker | 0 / 7000 / 0 / 0 | 0 | 622 | 7000 |
| Nike | Freighter | 263 / 0 / 5000 / 4500 | 4,734 | 1013 | 5000 |
| Nike | Bulker | 0 / 0 / 8750 / 0 | 0 | 614 | 8750 |
| Sirius | Mixed (existing ID) | 251 / 3000 / 7000 / 6000 | 3,012 | 1219 | 10000 |
| Sirius | Liner | 2514 / 0 / 10000 / 9000 | 30,168 | 4789 | 10000 |
| Sirius | Tanker | 0 / 14000 / 0 / 0 | 0 | 835 | 14000 |
| Sirius | Freighter | 628 / 0 / 10000 / 9000 | 7,536 | 1763 | 10000 |
| Sirius | Bulker | 0 / 0 / 17500 / 0 | 0 | 823 | 17500 |
| Zeus | Mixed (existing ID) | 622 / 6000 / 14000 / 12000 | 3,732 | 2491 | 20000 |
| Zeus | Liner | 6215 / 0 / 20000 / 18000 | 37,290 | 11140 | 20000 |
| Zeus | Tanker | 0 / 28000 / 0 / 0 | 0 | 1556 | 28000 |
| Zeus | Freighter | 1553 / 0 / 20000 / 18000 | 9,318 | 3848 | 20000 |
| Zeus | Bulker | 0 / 0 / 35000 / 0 | 0 | 1536 | 35000 |

### Vanilla-scale values (this folder alone)

Crew 1 t a person, supplies 0.7 kg a day (vanilla). Vanilla build values, engines and propellant.

| Ship | Variant | Seats / liquid / bulk / cargo | Tank (units) | Dry (t) | Total payload (t) |
|---|---|---|---|---|---|
| Selene | Tanker | 0 / 5 / 0 / 0 | 0 | 2.9 | 5 |
| Selene | Freighter (existing ID) | 0 / 0 / 5 / 5 | 0 | 2.9 | 5 |
| Stratos | Mixed (existing ID) | 2 / 30 / 70 / 60 | 72 | 53.2 | 100 |
| Stratos | Liner | 21 / 0 / 100 / 90 | 756 | 88.3 | 100 |
| Stratos | Tanker | 0 / 140 / 0 / 0 | 0 | 41.6 | 140 |
| Stratos | Freighter | 5 / 0 / 100 / 90 | 180 | 56.3 | 100 |
| Stratos | Bulker | 0 / 0 / 175 / 0 | 0 | 41 | 175 |
| Hermes | Mixed (existing ID) | 7 / 90 / 210 / 180 | 378 | 77 | 300 |
| Hermes | Liner | 68 / 0 / 300 / 270 | 3,672 | 183 | 300 |
| Hermes | Tanker | 0 / 420 / 0 / 0 | 0 | 58.4 | 420 |
| Hermes | Freighter | 17 / 0 / 300 / 270 | 918 | 89.2 | 300 |
| Hermes | Bulker | 0 / 0 / 525 / 0 | 0 | 57.2 | 525 |
| Hecate | Mixed (existing ID) | 11 / 150 / 350 / 300 | 803 | 59.1 | 500 |
| Hecate | Liner | 113 / 0 / 500 / 450 | 8,249 | 232 | 500 |
| Hecate | Tanker | 0 / 700 / 0 / 0 | 0 | 34.8 | 700 |
| Hecate | Freighter | 28 / 0 / 500 / 450 | 2,044 | 80.8 | 500 |
| Hecate | Bulker | 0 / 0 / 875 / 0 | 0 | 33.1 | 875 |
| Prometheus | Mixed (existing ID) | 19 / 240 / 560 / 480 | 1,026 | 92.3 | 800 |
| Prometheus | Liner | 188 / 0 / 800 / 720 | 10,152 | 373 | 800 |
| Prometheus | Tanker | 0 / 1120 / 0 / 0 | 0 | 56.5 | 1120 |
| Prometheus | Freighter | 47 / 0 / 800 / 720 | 2,538 | 129 | 800 |
| Prometheus | Bulker | 0 / 0 / 1400 / 0 | 0 | 54.2 | 1400 |
| Hephaistos | Mixed (existing ID) | 37 / 450 / 1050 / 900 | 888 | 171 | 1500 |
| Hephaistos | Liner | 372 / 0 / 1500 / 1350 | 8,928 | 714 | 1500 |
| Hephaistos | Tanker | 0 / 2100 / 0 / 0 | 0 | 110 | 2100 |
| Hephaistos | Freighter | 93 / 0 / 1500 / 1350 | 2,232 | 247 | 1500 |
| Hephaistos | Bulker | 0 / 0 / 2625 / 0 | 0 | 106 | 2625 |
| Ariane | Mixed (existing ID) | 63 / 750 / 1750 / 1500 | 1,134 | 313 | 2500 |
| Ariane | Liner | 628 / 0 / 2500 / 2250 | 11,304 | 1216 | 2500 |
| Ariane | Tanker | 0 / 3500 / 0 / 0 | 0 | 214 | 3500 |
| Ariane | Freighter | 157 / 0 / 2500 / 2250 | 2,826 | 442 | 2500 |
| Ariane | Bulker | 0 / 0 / 4375 / 0 | 0 | 209 | 4375 |
| Cronos | Mixed (existing ID) | 25 / 300 / 700 / 600 | 600 | 752 | 1000 |
| Cronos | Liner | 247 / 0 / 1000 / 900 | 5,928 | 1115 | 1000 |
| Cronos | Tanker | 0 / 1400 / 0 / 0 | 0 | 708 | 1400 |
| Cronos | Freighter | 61 / 0 / 1000 / 900 | 1,464 | 799 | 1000 |
| Cronos | Bulker | 0 / 0 / 1750 / 0 | 0 | 705 | 1750 |
| Nike | Mixed (existing ID) | 126 / 1500 / 3500 / 3000 | 2,268 | 613 | 5000 |
| Nike | Liner | 1261 / 0 / 5000 / 4500 | 22,698 | 2404 | 5000 |
| Nike | Tanker | 0 / 7000 / 0 / 0 | 0 | 422 | 7000 |
| Nike | Freighter | 315 / 0 / 5000 / 4500 | 5,670 | 878 | 5000 |
| Nike | Bulker | 0 / 0 / 8750 / 0 | 0 | 414 | 8750 |
| Sirius | Mixed (existing ID) | 255 / 3000 / 7000 / 6000 | 3,060 | 915 | 10000 |
| Sirius | Liner | 2549 / 0 / 10000 / 9000 | 30,588 | 4494 | 10000 |
| Sirius | Tanker | 0 / 14000 / 0 / 0 | 0 | 535 | 14000 |
| Sirius | Freighter | 637 / 0 / 10000 / 9000 | 7,644 | 1458 | 10000 |
| Sirius | Bulker | 0 / 0 / 17500 / 0 | 0 | 523 | 17500 |
| Zeus | Mixed (existing ID) | 515 / 6000 / 14000 / 12000 | 3,090 | 1818 | 20000 |
| Zeus | Liner | 5149 / 0 / 20000 / 18000 | 30,894 | 8985 | 20000 |
| Zeus | Tanker | 0 / 28000 / 0 / 0 | 0 | 1056 | 28000 |
| Zeus | Freighter | 1287 / 0 / 20000 / 18000 | 7,722 | 2927 | 20000 |
| Zeus | Bulker | 0 / 0 / 35000 / 0 | 0 | 1036 | 35000 |

## 4. Research bonus

`[Crew] SeatBonusResearch`: Improved Capsule Construction (`research_lifesup_2`) and STO Transports
(`research_lifesup_4`) each add 25 % seats to every crewed ship (rounded down: Hestia 4 → 5 → 6, Stratos Liner 18 →
22 → 27) for the company that completed them, and grow the life-support tank by the same factor (the user's
decision), so the reference trip stays covered. The research's description and the research panel's Rewards list show
the bonus ("Crew seats on every crewed ship +25 % (rounded down), and their life-support tanks by as much"; the
description no longer adds "Crew Compartments are for AI companies only.", which was wrong with `HideCompartments`
off; removed 2026-12-16), and for the player the Rewards list
leaves out the Crew Compartment unlocks and the compartment discount of Crewed Flight, Improved Capsule Construction
and STO Transports (`ResearchRewardsPatch`; the user's request of 2026-12-15). The compartment unlocks and the
−20 % compartment price still apply, for the AI. Crewed Flight unlocks Hestia. ESA starts without
Crewed Flight (Realistic Techs), so without seats.

## Supplies (unchanged)

The game's two pools stay (the user's decisions): each ship's life-support tank (the planner slider, in units; it
stays in the ship after arrival) and supplies carried as cargo (only the tank's shortfall is taken from them, on
arrival). Vanilla's leniency stays too: no deaths aboard, short trips need no supplies, cyclical trips may leave short.

## Load order

Teddit loads every folder with a `teddit.json` in alphabetical order, and a later folder overwrites what an earlier
one set; it has no load-order setting. The realism mods' folders start with `ZZZ_` (the user's decision: the heaviest
mods load last), so this folder comes first and the realism pack overrides it: `3838423477` (Realistic-ish planetary
resources), `RealisticHolds`, `RealisticStorage` (standalone, no prefix), `ZZZ_RealisticEconomy`,
`ZZZ_RealisticSpacecraft`, `ZZZ_RealisticTechs`.

## Log lines (`BepInEx\LogOutput.log`)

- `Holds: N ship types with seats and holds per class (M crewed); seat bonus ...; a crew member reserves 1 t of the total payload that cargo cannot use.`
- `Variants created before the save is read: N (...)` and `Cabins created for N crewed ship types: ...`
- `Cabins: player's seat factor x1.25.` when the bonus changes.
- `Cabins: cyclical route of a <ship>: N crew module(s) now the ship's seats (cabin_...).`
- `Storage: Realistic Holds found; ship holds count for their own class.` (Realistic Storage)
- `Leave fix: N patched method(s) ...`

## Config (`BepInEx\config\hugos.solarexpanse.realisticholds.cfg`)

| Setting | Default | |
|---|---|---|
| `[General] Enabled` | true | Restart the game after changing. |
| `[Ships] Holds` | the vanilla table (+ Realistic Spacecraft's ships) | `id: seats/liquid/bulk/cargo; ...` (tonnes; each hold a ceiling, the ship's cargo capacity caps the total). The tracked cfg holds the realism table. |
| `[Ships] Names` | `spacecraft_chem_mid: CENTAUR CARGO` | Display names of existing ship types (`id: NAME; ...`). |
| `[Ships] TedditModFolder` | empty | This mod's Teddit folder (early creation of its variants). Empty = the folder the DLL is in, so a Workshop install (`plugins\<item id>`) finds its `spacecraft.yaml`; `-` = off. |
| `[Crew] PayloadPerSeat` | 1 | Tonnes of the Total payload each crew member reserves in the player's planner, space cargo cannot use (not mass). 0 = none. |
| `[Crew] HideCompartments` | true | No compartments for the player (build menu; planner of ships with seats). |
| `[Crew] CabinDonor` | `module_crew_compartment` | Module the cabins are copied from. |
| `[Crew] SeatBonusResearch` | `research_lifesup_2: 25; research_lifesup_4: 25` | Percent seats per research. |
| `[Classes] Liquid / Bulk / Cargo` | Realistic Storage's lists | A resource in no list goes in the cargo hold. |
| `[AI] CompartmentRoomPerSeat` | 1.1 | Tonnes per seat added to the AI's view of a ship's cargo capacity. |
| `[AI] Blocked` | empty | Ship types the AI never builds or uses. |

## Workshop

Published as "Realistic Holds" by Bluedich (the user's decision, 2026-12-16), version 1.0.0, with Teddit as a
required item. `workshop\`: the Steam text (`description.txt`, the player-facing summary of this README; keep it in
step), screenshots and the preview (`preview.png`, chosen from `preview_A/B/C.png`; the user's brief,
2026-12-16: the holds and variants first, the game's Crew Compartment icon crossed out in red as a small badge, not
the headline; drawn by `tools\icons\workshop_holds.py`). `tools\workshop_stage.ps1 -Mod
RealisticHolds` stages a clean copy (DLL, `teddit.json` with that text, `spacecraft.yaml`, `icons\`, preview) as
`plugins\Workshop_RealisticHolds`; upload it from Teddit's mod list. A Workshop install lives in `plugins\<item id>`,
so the plugin reads its Teddit data from its DLL's folder (`[Ships] TedditModFolder` empty). The realism pack still
overrides it: its `ZZZ_` folders load after any numeric folder.

## Build

`src\build.ps1` (C# 5) compiles `Plugin.cs`, `Holds.cs`, `Cabins.cs`, `Planner.cs`, `Variants.cs` and
`..\..\..\shared\LeaveFix.cs` (the plugin patches `ObjectInfoData.CreatedCargoToTakeNormal` and
`CompanyObjectiveData.SpacecraftOnRocketLand`, which have try/catch blocks). An optional argument sets the output path.

## Known limits and open questions

"AI blocklist off", "Cabins are visible" and "Return legs" are Claude's choices, awaiting the user's view.

- **Hestia has no cargo bay** (the user's decision, 2026-12-13): 4 seats and 30 days of supply stores, 8.5 t dry; up
  to 1 t of cargo can take the crew's place in the cabin (Total payload 1 t). With crew and propellant it is 10.3 t,
  still 0.3 t over a Sparrow: it flies on a Hawk or a Falcon (Crew Dragon class).
  Dropping the supply stores too (0.5 t) would bring it to 9.8 t.
- **AI blocklist off:** the plan had AI companies never use Tankers and Freighters, so that they don't fly crew in
  them. Blocking them would leave the AI without its cargo ships (it sees one general hold and needs a Freighter
  for a refinery), so `[AI] Blocked` is empty by default.
- **Cabins are visible** in a location's module list ("Seats: STRATOS", one per crewed ship).
- **Return legs:** crew coming back on the same mission's return cargo are not handled; plan the way back as its own
  flight (the cabin is at the destination with the ship).
- **Old saves:** compartments already in the player's stock stay but are not offered to ships with seats.
  Starting compartments (Realistic Economy `facility_placements.yaml`) are still placed for everyone.
- **Athena** (`spacecraft_chem_extralarge`) has no variants and keeps compartments.
- **Far-future reference trips** (Hecate, Hephaistos, Ariane, Cronos, Nike, Sirius, Zeus) are assumptions.
- **Seats are a count, not a volume:** a cabin always offers all the ship's seats, and each crew member reserves 1 t of
  the Total payload, so a full Stratos Liner (18 seats) has 132 t left for cargo.
- **Planner display:** limits per class show only as the greyed-out Schedule button with its tooltip, no
  "used / capacity" row per class.

## Current issues

Open points from the review of 2026-12-16, not decided yet:

- **AI and the role variants:** AI companies see one general hold, the Total payload, so an AI Stratos Bulker carries
  262 t of anything (1.75 × the Mixed), crew compartments included, and a Tanker 1.4 ×. AI money is infinite, so the
  variant's price does not hold it back. A possible fix: for the AI, cap a role variant's capacity at its base ship's
  (`AiCargoPatch`).
- **Hermes Liner against Freighter:** after the habitat shell the Liner is 11 % heavier (181 t against 163 t) for 8
  seats against 2 and the same holds: about 6 % less delta-v and 11 % dearer. Still the closest pair; heavier
  outfitting per seat would widen it.
- **Two names per role:** the in-game names say LINER and FREIGHTER, except Stratos and Centaur (CREW, CARGO), and the
  descriptions and the Workshop text mix both (`tools/ship_variants.py`, `role_name`, `describe`).
- **Vanilla scale (without the realism pack):**
  - crew capacity drops sharply: in vanilla a Stratos carried about 50 people in 5-seat compartments (5 t each plus
    1 t a person); now the Mixed Stratos has 2 seats and the Liner 21 (31 with both researches); Hermes about 150 →
    68. Staffing a colony takes 2-3 times more flights.
  - the existing ships are heavier with their hold equipment (Stratos 40 → 53 t, Hecate 30 → 59 t, Prometheus 50 →
    92 t, Zeus 1,000 → 1,818 t): about 3-5 % less delta-v loaded.
- **Not tested in game yet:** the reserved-space rule with research seats, the Cyclical Module Delivery limit, the
  heavier Liners, the cabins added one at a time.
