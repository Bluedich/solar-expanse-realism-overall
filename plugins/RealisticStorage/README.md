# Realistic Storage

BepInEx plugin and Teddit data. The plugin runs with the game alone; the storage buildings need Teddit, the research
that unlocks them is in Realistic Techs (`research.yaml`), and their prices assume Realistic Economy. In vanilla a company can pile up any amount of any
resource anywhere: a hundred thousand tonnes of fuel in lunar orbit with nothing there to hold it. Here a
location (a body's surface or its orbit) holds only what the company's buildings there and its parked ships'
holds can hold.

Source: `src/Storage.cs` (capacity, cut on increases, production stop), `src/HardCap.cs` (refusals,
confirmations, deletion), `src/Purchases.cs` (purchases limited to the room), `src/StartStorage.cs` (starting storage), `src/StorageUi.cs` (tooltip rows, icon badges), `src/StorageBars.cs` (storage bars), `src/Unlocks.cs` (storage unlocks of finished research). Data: `facilities.yaml` (the storage buildings), `research.yaml` (their research without Realistic Techs), `icons/`. Config:
`config/hugos.solarexpanse.realisticstorage.cfg`.

## Status

Done: capacity, the hard cap, the production stop, the storage buildings, starting storage, purchases limited to the
room. Seen in game: capacity, starting storage, orbital storage locked until its research. Not tested yet: the
confirmations, the payload-container refusal, the purchase limit, kits, the tooltip row and badges.

## Classes

Each stored resource belongs to one class (`[Classes]`). Resources in no class (energy, people) are not limited.

| Class | Resources | Real-world storage |
|---|---|---|
| Fluids | fuel, hydrogen, oxygen, water, nitrogen, noble gas, CO₂, helium-3 | pressurised or cryogenic tanks |
| Bulk | metal, alloys, exotic alloys, silicon, carbon, rare metal, glass, polymers | open yards, silos, hoppers |
| Goods | electronics, supplies, consumer goods, fissiles (and the hidden antimatter) | sheltered, climate-controlled or secured warehouses |

## Capacity

Per class, at each location, for the company:

- **Buildings**, by rule, so a new or changed building is covered without config:
  - a mine, extractor or mining module stores 100 days of its nominal output (`MineBufferDays`), in the class of
    what it mines: a stockpile pad. A 1 t/day mine holds 100 t; a mining module (0.2-0.3 t/day) 20-30 t.
  - a factory or refinery (facility or station module) stores 100 days of its output (`RefineryBufferDays`), in
    the class of each output: a product tank or bay. The Agricultural Complex (9 t of supplies a day) holds 900 t,
    a small Fuel Refinery 7 t of fuel and 2 t of oxygen.
  - a habitat stores a year of supplies for the people it houses (`HabitatSupplyDays`, at 10 kg a person a
    day): 365 t for a 100-person Habitat. Goods.
  - fixed amounts (`[Buildings] Fixed`): the launch pad 3,000 t of fluids (a pad's propellant farm: LC-39A's
    liquid-oxygen sphere alone holds about 3,900 t), the Vehicle Assembly and the shipyards 200 t of bulk and
    200 t of goods (materials stores at the line), a station core 200 t of any class (its own stowage), the
    orbital gas extractor 10 t of fluids (100 days of its 0.1 t/day).
- **Storage buildings** (`facilities.yaml`, below), by `[Buildings] Fixed`.
- **Ships**: the cargo hold of every company ship parked there, for any class, and its propellant tanks, for
  fluids (a parked ship's tanks hold the location's propellant until it leaves). A landing ship's hold and tanks
  count while it unloads, so a delivery always fits: the cargo stays in the hold. A ship with a planned flight
  (scheduled, launching, flying) no longer counts: it is about to take its hold and tanks away. Not counted: the Orbital
  Payload Container and the game's test ships, which list 999,999 t (`[Ships] Excluded`).
  **With Realistic Holds** (`plugins\RealisticHolds`), a ship type that has holds per class stores in each only its
  own class: its liquid hold fluids, its bulk hold bulk, its cargo hold goods (read from that plugin's
  `RealisticHolds.HoldsApi.HoldsOf`; the log says "Realistic Holds found"). Types it does not list keep one hold for
  any class. The departure and scrap confirmations count the same per-class holds.

Room for class k = (building capacity for k − stock of k, if positive) + (ship holds − everything that
overflows its own class's buildings, if positive). Ship holds are shared by all classes (without Realistic Holds;
with it, per class as above).

## Hard cap

Nothing stays at a location without a building or a parked ship to hold it (the user's decision, 2026-12-12:
no stockpiles where there is no vehicle or infrastructure; a soft cap, keeping the stock and only blocking
increases, was tried first and dropped). Four layers:

1. **Increases are cut to the room.** Every change to a stockpile goes through one setter
   (`RowResourcesData.set_Value`): mining, factories, deliveries, market purchases, scrapping, life support. A
   decrease always goes through; if 50 t arrive with 20 t of room, 20 t are stored and 30 t are lost (logged).
2. **Purchases are limited to the room** (`src/Purchases.cs`), so the player never pays for what cannot be stored:
   - the market's take-offer dialog caps the amount at the room, in whole tonnes, as the game caps energy at the
     free battery space. With no room at all its Accept button is greyed out, the reason in its tooltip
     (`Offer.CanFullFill`, which the dialog asks).
   - the "buy on market" button of a building or vehicle waiting for materials is greyed out, with the reason, when
     what it would buy does not fit where it is delivered (`SpaceCraftConstructionWindow.CanIBuyOnMarket`).
   - every purchase (`Offer.FullFill`) is cut to the room before the money is taken (logged). Sales are not touched.
3. **Player actions that would leave stock without storage:**
   - a flight with an **Orbital Payload Container** (`[Ships] Containers`) to a destination without room for its
     cargo is refused: the container delivers and does not stay, so the cargo needs storage there (current
     capacity, checked when the flight is planned). The mission planner's Schedule button fails its cargo check
     (`PMMissionParameter.CheckCanRemoveResourcesCargoLoadLimit`) and is greyed out; the reason is added to its
     tooltip.
   - a flight whose departing ships' holds or tanks hold part of what stays at the start asks for confirmation:
     clicking Schedule opens a Yes/No pop-up listing the resources that will be deleted. The check counts the cargo
     and the propellant the flight takes. Yes schedules the flight, and layer 4 deletes them.
   - scrapping a building or a parked ship whose storage is needed: the game's own scrap confirmation lists the
     resources that will be deleted (for a stack, its "how many" dialog, updated with each amount typed). Yes
     scraps, and layer 4 deletes them.
   The user's decisions (2026-12-13): a payload container is refused (greyed-out button with a tooltip); a departing
   ship and scrapping are allowed after a warning that names what is lost (first greyed out too, then changed).
   The list uses the same rule as the deletion, so it names what layer 4 takes.
4. **Whatever still ends up without storage is deleted.** Once a second, at each of the player's locations, the
   stock nothing can hold (the excess) may only go down. A rise, seen on two checks in a row, is deleted from the
   classes that overflow, in proportion to each resource's stock, and logged (no pop-up). Cases: a
   ship left on a cyclical flight or on a flight planned when its hold was not needed yet; a ship unloaded and
   left again; several buildings were scrapped in one go. `[General] DeleteOverflow = false` keeps such stock
   instead (soft cap: nothing more is added until it is used).

Starting storage (below) covers what overflows before the limit starts, so nothing starts over capacity.

## Storage buildings

Three sizes of each kind (the user's design, 2026-12-12). Small: sized for a first base, about one lander's or
one Stratos's load. Small surface and orbit buildings are kits: a cargo module built on the ground that sets up
the building where it is delivered (like the communication satellites). Medium and large are built on site, and
are much cheaper per tonne. Station modules are modules in all three sizes.

| | Small (kit) | Medium | Large |
|---|---|---|---|
| Surface, fluids | Propellant Tank 100 t, $13M | Tank Farm 2,000 t, $119M | Propellant Terminal 20,000 t, $638M |
| Surface, bulk | Materials Bin 250 t, $6M | Materials Yard 5,000 t, $51M | Bulk Terminal 100,000 t, $351M |
| Surface, goods | Storage Shelter 50 t, $16M | Warehouse 1,000 t, $138M | Logistics Centre 10,000 t, $789M |
| Orbit, fluids | Orbital Tank 100 t, $115M | Propellant Depot 1,000 t, $399M | Depot Complex 10,000 t, $2.4B |
| Orbit, any class | Cargo Rack 50 t, $65M | Cargo Hub 500 t, $207M | Freight Terminal 5,000 t, $1.27B |
| Station module, any class | Stowage Module 20 t, $70M | Logistics Module 100 t, $201M | Logistics Hub Module 500 t, $524M |

- Anchors: Stratos carries 150 t of cargo and 1,200 t of propellant, the Artemis lander 30 t; a mine yields about
  1 t a day and already stores 100 t. Real sizes: a launch site's tank farm is a few thousand tonnes (LC-39A's
  liquid-oxygen sphere 3,900 t); the ISS's Leonardo logistics module carries about 9 t.
- Recipes follow a template per kind (tanks steel with insulation and instruments, yards steel and metal, warehouses
  steel, metal and polymers, orbital buildings alloy-heavy). Small kits weigh half their recipe (Realistic Economy's
  module rule), station modules two thirds.
- Price, with Realistic Economy: materials valued at 2000 x their vanilla price, plus money: 60 % on top for the
  small ones, 40 % for medium, 25 % for large. `buildCost` in the YAML is in vanilla units, so the prices also
  make sense without Realistic Economy. That valuation sets a floor: a recipe of 100 t of steel alone is $60M.
  Per tonne, large is 4-10 times cheaper than small. Upkeep 4, 3 or 2 % of the price a year. Staff: none for the
  small ones and in orbit; 5 (medium) and 20 (large) on the ground.
- Research: ground storage (tanks, yards, warehouses, all three sizes) needs none; it existed in 2020 (the
  user's decision). Orbital and station storage (Realistic Techs `research.yaml`, the user's tree): Modular
  Microgravity Infrastructure unlocks the small orbital kits and the Stowage Module (the agencies start with it),
  Orbital Construction the medium sizes, Expanded Orbital Storage the large ones (the user's decision, 2026-12-13).
- Research without Realistic Techs (asked 2026-12-15, so this mod works with Realistic Holds alone): this folder's
  `research.yaml` puts all nine orbital and station storage buildings, every size, on Modular Microgravity
  Infrastructure; nothing else would unlock them. Realistic Techs overrides it: its folder loads after this one and
  replaces that research's unlocks (`replaceUnlocks: true`), keeping only the small sizes there. `src/Unlocks.cs`
  grants these unlocks for 90 s after each load to companies that had already finished the research (the game
  applies unlocks only when a research completes, and Teddit patches the research after the companies load); it
  reads the live research data, so it follows Realistic Techs' split when that mod is installed. Log: "granted
  storage unlocks of completed research".
- Each has its own icon, chosen by the user from three drawn options (`tools/icons/storage_*.py`); a kit shares its
  building's icon.

## In the UI (`src/StorageUi.cs`)

The user asked for both (2026-12-15): the description gave one unit's capacity in words only, so a stack's total
and its class had to be worked out.

- **Tooltip row "Storage"** in every facility and module tooltip (build list, the location's grid, research links,
  info window): what the building adds to its location, per class, with the class icon. On a built stack it is the
  whole stack ("for 2"); a kit shows what it holds once installed. Mines, factories and habitats get the row too,
  since their buffers count as storage (see Capacity).
- **Badge** in the top-right corner of the icon, on the location's grid and in the build list, for buildings with
  dedicated storage (`[Buildings] Fixed`: the storage buildings and modules, launch pads, assemblies, drydocks,
  construction modules). On the grid it hides while the cell shows its cancel cross in that corner.
- **Icons:** the ones the Realistic Holds variant badges use, so a class has one picture everywhere: fluids = the
  propellant's drop, bulk = the metal's ingot, goods = the cargo cube of the game's "Cargo Capacity" row; any class
  = all three side by side. They are the game's TextMeshPro sprites (no new picture), so the badge is a small text
  element on a dark plate.
- **Resource tooltips** (asked 2026-12-15): every resource that has a class gets one line under its description,
  "Storage: <icon> Fluids", and nothing more (the user's choice: a longer line with where it can be stored, and a
  second line with the numbers at the location, were tried and dropped the same day; the numbers are in the bars).
  It shows wherever the game shows a resource's description (the location's grid, deposits, resource links).
  Energy and people have no class and no line.
- **Storage bars** (`src/StorageBars.cs`, asked 2026-12-15): in the location window's Resources header, between the
  title and the market button, four compact bars: fluids, bulk, goods and crew, each its class icon and a thin bar
  (teal, amber from 80 %, red from 95 %). A class's bar is stored / (stored + room), room counting the class's own
  storage and what the other classes' overflow leaves of the shared any-class storage (`Storage.Room`); crew is
  people living there / housing, as the game counts them (`GetPopulationHabitats`: crews aboard parked ships not
  counted; each enabled habitat's places x the housing bonus x its power share). Hovering a bar opens a panel: the
  numbers, what has no storage (orange), then every source (a building stack per row, each parked ship), each with
  a thin bar for its share of the total; for fluids, bulk and goods a second list, "Shared (any class)", gives the shared any-class storage.
  The panel is built from plain UI images (the game's tooltip is text only and cannot draw bars), on its own canvas
  sorted above the window (parts of the window have their own canvases and drew over it). Only for the
  company the limit applies to; refreshed twice a second.
- **Energy bar** (asked 2026-12-15): a fifth bar after crew, with the game's energy icon: the charge in the
  location's batteries over their capacity, as the game counts them (`EnergyInBattery` / `EnergyMaxCapacityBattery`:
  every battery facility and module, capacity x enabled units), in the game's energy format. Always teal, since a
  full battery is not a problem. The panel adds production and demand (as the game's energy tooltip gives them;
  demand in orange when above production) and lists the battery stacks by capacity. Energy is not part of the
  storage limit; the bar is information only.
- **The cube needs care:** it is not in the default sprite sheet, and Teddit hangs one copy of a game sheet per custom
  icon behind the default one (same sprite names, the icon's picture), so `<sprite name=capacity>` drew the Selene
  tanker variant. The plugin finds the game sheet that really holds the cube (the biggest texture with that name,
  never a 128 px one-icon copy), registers a copy under its own name (`RealisticStorageIcons`) and names it in the
  tag. LogOutput says which sheet: "Storage icons: the cargo cube is sprite N of '...'". Until it is found, goods show
  the consumer goods icon.

## Starting storage

A few seconds after a load (`DelaySeconds`, 5 s), any stock the company's buildings and ships cannot hold gets
storage buildings, topped up every 5 s until the limit starts (the starting resources and the Earth start supplies
arrive in the first minutes); the player sees them from the start. They are already built and free: as many full large buildings as the stock fills, then the smallest single one
that holds the rest (few, large buildings), 10 % on top (`[StartStorage]`). The
family is the first one the location allows (`Families`): surface buildings on a body, orbital ones in an orbit,
station modules on a station. Measured, not configured, so it follows the start saves, Teddit's starting resources
and the Earth start supplies as they are (the user's decision: no exception for Earth). An old save is converted
the same way. In play overflow never lasts (it is deleted), so later loads add nothing.

## Production stop

Full storage stops production instead of wasting it:

- **Mines, extractors, mining modules** (`ObjectInfoData.UpdateMining`): a resource with no room is not mined
  that day, and its deposit is not touched. With a little room the mine runs, and what does not fit is cut by
  the soft cap (at most one tick's output).
- **Factories and refineries** (`RefineryFacility.RefineStatic`, facilities and station modules): the plant runs
  only as far as its outputs fit, and uses only that share of its inputs. The check is on the net change per
  class: electrolysis turns water into hydrogen and oxygen, all fluids, so it frees as much as it fills and
  never stops for fluids.
- **Orbital gas extractor** (`UpdateMiningOrbitalGasExtractor`): stops when none of the gases it takes has room.

## Who it applies to

The player's company only (`PlayerOnly`). The AI's code is not touched (the user's decision), and the AI does
not know about storage: it would buy and mine into full storage and lose the excess.

## When it applies

Not while a save loads, and only 150 s (real time) after (`StartGraceSeconds`): the start save is loaded through
the same setter, Realistic Techs feeds the Earth start supplies over the first 120 s, and Teddit adds starting
resources a little after loading.

## Folder and load order

The folder is `plugins\RealisticStorage`, without the realism pack's `ZZZ_` prefix (the user's decision, 2026-12-16:
this is a standalone mod). Teddit loads data folders alphabetically, a later one overwriting an earlier one, and the
prefix is not needed here: `facilities.yaml` only creates new buildings, and `research.yaml` adds unlocks without
replacing any, so nothing loaded before this folder can undo them. The one order that matters is that Realistic Techs
(`ZZZ_RealisticTechs`) loads after it, to replace the storage research, and it does.

## Log lines (`BepInEx\LogOutput.log`)

- At load: `Storage limit on for the player's company: ...`
- When the limit starts, one line per location where the player has anything:
  `Storage at MOON (Solex): Fluids 950 / 1,000 t, Bulk ..., ship holds and any-class 300 t.` (`FULL` if over.)
- Every 30 s while it happens: `Storage full at ...: N t not stored` and
  `Storage full at ...: production held back (ran at N % at worst)`.
- Starting storage: `Starting storage at EARTH (Solex): 2 x build_storage_tank_l, ... (built at once, free).`
- When stock is deleted: `Storage: deleted at MOON (Solex): N t (water x t, ...), left without storage.`

## Workshop

Published as "Realistic Storage" by Bluedich (the user's decision, 2026-12-16), version 1.0.0, with Teddit as a
required item. `workshop\`: the Steam text (`description.txt`, the player-facing summary of this README; keep it in
step), screenshots and the preview (`preview.png`, chosen from `preview_A/B/C.png`; the user picked the storage
bars screenshot). `tools\workshop_stage.ps1 -Mod RealisticStorage` stages a clean copy (DLL, `teddit.json` with that
text, `facilities.yaml`, `research.yaml`, `icons\`, preview) as `plugins\Workshop_RealisticStorage`; upload it from
Teddit's mod list. Nothing in the plugin depends on its folder's name. A Workshop install (`plugins\<item id>`)
loads before the realism pack's `ZZZ_` folders, so Realistic Techs still replaces the storage research.

## Config (`[General]`, `[Classes]`, `[Buildings]`, `[Ships]`, `[StartStorage]`)

| Key | Default | |
|---|---|---|
| `Enabled` | true | |
| `PlayerOnly` | true | |
| `StartGraceSeconds` | 150 | |
| `DeleteOverflow` | true | false = soft cap |
| `Fluids`, `Bulk`, `Goods` | see Classes | resource IDs |
| `MineBufferDays`, `RefineryBufferDays` | 100, 100 | |
| `HabitatSupplyDays`, `SupplyKgPerPersonDay` | 365, 10 | |
| `Fixed` | see Capacity and Storage buildings | `id: Class t, Class t; id: ...`, classes Fluids, Bulk, Goods, Any |
| `Excluded` | container, test ships | spacecraft type IDs |
| `Containers` | `spacecraft_capsule` | ships that deliver and do not stay |
| `[StartStorage] Enabled`, `Margin`, `DelaySeconds` | true, 0.1, 5 | |
| `[StartStorage] Families` | the storage buildings | per class, families tried in order, largest first |
