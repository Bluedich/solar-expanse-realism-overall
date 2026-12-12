# Result-Only Contracts

BepInEx plugin for Solar Expanse: **a contract asks for its end result, not for the way to get there.**

It stands alone: it needs only the game and BepInEx, no other mod of this repository and no Teddit. It was
split out of Starting Tech Rules (now Realistic Techs) on the user's decision, so that it can be installed,
switched off or removed by itself. The other contract rules joined it later (the user's decision): the Space
Dock contract leaves the chain, First Orbit hands out a Hawk, and cyclical missions (Space Dock's other
reward) are open from the start. Each has its own switch.
Every game, saves included (`src\ContractObjectives.cs`, `[General] Enabled`; the user's
decision).

Vanilla contracts double as a tutorial, so many list the steps before the goal: Lunar Landing is "research
Helios", "build a Stratos", "build an Eagle", then "land a crew on Luna" and "bring it back". A real programme
is judged on the result: NASA's Commercial Crew contracts paid for astronauts delivered to the ISS and left the
rocket and capsule to the contractor. Here it also matters for balance, because the prescribed way is Solex's
(Falcon, Eagle, Stratos) and the agencies have other rockets and other research. So the step objectives are
removed and each contract keeps its end result.

| Contract | Removed (the way) | Kept (the result) |
|---|---|---|
| Explore Luna | build Selene, build a probe | probe delivered to Luna |
| Lunar Landing | research Helios, build Stratos, build Eagle | crew delivered to Luna, crew back on Earth |
| Explore Mars | build Falcon, build Selene, build a probe | probe delivered to Mars |
| Gravitational Slingshot | plan a flight to Jupiter orbit | gravity-assist flight to Pluto |
| Space Dock (removed from the chain by `[Contracts] RemoveSpaceDock`, below) | deliver the construction module, steel, plastic, electronics | shipyard in Earth orbit |
| Moonbase Alpha | Construction Equipment on Luna | outpost, fuel plant, ice mine, solar array, 10 crew on Luna |
| Lunar Depot (never offered) | deliver a fuel and a mining module | cyclical mission Luna → Earth orbit |
| Orbital Laboratory | two researches | station core in Earth orbit with lab, power, habitat, 20 crew |
| Preparation for Human Landing on Mars | deliver a mining module and Construction Equipment | the five stockpiles on Mars |
| Humans on Mars | deliver steel, electronics, rare metals, fissiles to Earth orbit; research Hermes; build a ship in orbit | crew delivered to Mars |
| Mars Colony | build a Habitat | 100 crew delivered to Mars |
| Phobos Carbon | deliver a mining module to Phobos | cyclical mission Phobos → Mars |
| Orbital Industry | two researches | station core in Mars orbit with electronics module, power, habitat, 20 crew |
| Artificial Magnetosphere for Mars | build the field generator | radiation on Mars below 6 |
| Deliver water to Mars | research the asteroid engine | water asteroid delivered to Mars |
| Probing Lutetia | switch the asteroid layer on | 5 rare metals from Lutetia to Earth |
| Asteroid Mining | deliver Construction Equipment and a mining module | rare-metal mine on an asteroid |
| Asteroid Pulling | build the asteroid engine, deliver it | the asteroid in Mars orbit |
| Fusion Power, Improve Launch Methods | the research | the facility built |
| Space Elevator | the research, an asteroid in Earth orbit | the elevator built on Earth |

Not changed: contracts that already list only results, and three special cases. Avoiding Armageddon keeps
its device delivery (the detonation ticks it anyway). Beyond the Solar System keeps its list, because every
line is a part of the ship. The two station contracts keep "build the station core", because that objective
is the only one that says where the station must be. Rewards, texts and the contract chain are untouched; the
description of a contract may still mention the vanilla way.

**Any origin.** Four deliveries named their starting point ("from Earth directly to Luna"). They now count
from anywhere, by any route (the user's request: the probe on Luna is what matters, not where it left from):
the telescope to Earth orbit (First Orbit), the probe to Luna, the probe to Mars and the crew to Luna. This is
vanilla's own "no origin" setting, which most of its deliveries already use. Kept on purpose: the return leg
of Lunar Landing (Luna → Earth), the Lutetia samples and the asteroid pull, where the origin is the point.
It is still a delivery: a ship of yours has to arrive with the item. Log line: `Contract objectives:
contract_tutorial_moonorbit accepts any origin for Deliver module_space_probe.`

How it works:

- The objectives are removed from the contract definitions, in a prefix of the constructor that creates each
  company's objective data, so nothing is ever tracked for a removed step. The windows, the completion test
  and the AI all read that one list; the AI takes the first unfinished objective whatever it is, as it already
  did for vanilla's result-only contracts (Callisto Landing, Asteroid Sample).
- **Saves.** A save stores each objective's state under its position in the list. A save written with the
  full list (the start saves, older saves) is renumbered while it loads and the states of removed steps are
  dropped; progress on the kept objectives is preserved. If only removed steps were still open, the game
  completes the contract on load and pays it.
- A contract whose objective count differs from vanilla's (a game update) is left alone, with a warning.
- Hooks: prefixes on `CompanyContractData`'s constructor `(Company, ContractDefinition)` and on
  `CompanyContractData.CopyFromSave`. The plugin does not include `LeaveFix.cs` (CLAUDE.md, "Gotchas"); both
  methods were checked and their try blocks end with a `leave` that points right behind the block, so the
  patches change no exit. The contract-chain rules add a prefix on `Contract.FinishContractForCompany` (a
  cancelled Space Dock never pays out) and postfixes on `ObjectInfoManager.Update` (Space Dock splice, First
  Orbit's rocket, cyclical missions); neither method has a try block.

Log lines, once per game session and contract: `Contract objectives: contract_tutorial_moonlanding keeps 2
of 5 (removed: MakeResearch research_sc_helios, CreateSpaceCraft spacecraft_chem_large, CreateVehicle
id_Rocket_RocketType4).` Turning the setting off needs a game restart.

To watch: AI companies now choose their own ship and rocket for these contracts instead of being told which
to build. If an agency stops progressing on one, the log line above and the contract name are what to report.

## Cyclical missions from the start

Every game, saves included (`src\CyclicalMissions.cs`, `[Missions] CyclicalFromStart`).

Cyclical (repeating) missions are an interface unlock per company (`EUnlockUIElement.CyclicalMission`,
checked by the Missions window and by the destination tab of the mission planner). In vanilla the only
thing that grants it is the reward of the **Space Dock** contract, a step of the tutorial chain after the
lunar landing, which asks for an orbital shipyard in Earth orbit. In vanilla that is a short wait. With Realistic Techs the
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
no longer asks for a spacecraft built in Earth orbit either (above), so no contract in the chain
requires the shipyard.

Log lines: `Contract rules: Space Dock removed from the contract chain. contract_tutorial_moonlanding now
opens: contract_moon_moonbase, contract_mars_marslanding (part).` once per game session, and
`Contract rules: <company> had Space Dock active; cancelled it and opened what it led to.` per company.
Turning the setting off needs a game restart and does not bring back a cancelled contract.

## First Orbit hands out a Hawk

`src\ContractRules.cs`, `[Contracts] FirstOrbitLaunchVehicle`. First Orbit, the first contract, gives a company a
Sparrow and a space telescope when it accepts the contract, and asks for the telescope in Earth orbit. The
telescope is now a 25 t module (Realistic Economy's Teddit data: a Hubble-class observatory needed a 15–20 t-to-LEO launcher),
which a Sparrow (10 t) cannot lift, so the contract hands out a Hawk (25 t) instead. This matters most for
Solex, which no longer has Space Telescopes: the contract's telescope is the only one it gets without the
research.

The gift is written into the contract definition on the first frames of every game session, before anyone can
accept the contract. A company that accepted it earlier keeps the Sparrow it was given. Log line:
`Contract rules: First Orbit now hands out id_Rocket_RocketType7 instead of id_Rocket_RocketType1 (the space
telescope is a 25 t module).`

## Config

`BepInEx\config\hugos.solarexpanse.resultonlycontracts.cfg`

| Setting | Default | |
|---|---|---|
| `[General] Enabled` | true | Contracts keep only their end-result objectives (table above). `false` = vanilla objectives, after a restart. |
| `[Missions] CyclicalFromStart` | true | Cyclical missions for every company from the first day. `false` = vanilla (reward of the Space Dock contract); it does not take the unlock back from a game that already has it. |
| `[Contracts] RemoveSpaceDock` | true | Takes the Space Dock contract out of the chain (Lunar Landing opens Moonbase Alpha directly). `false` = vanilla chain, after a restart. Keep `CyclicalFromStart` on while this is on. |
| `[Contracts] FirstOrbitLaunchVehicle` | id_Rocket_RocketType7 | The rocket First Orbit hands out with its space telescope (vanilla: a Sparrow). Empty = vanilla. The Hawk is needed because Realistic Economy's Teddit data makes the telescope a 25 t module; on vanilla data set it empty. |

## Build

`powershell -ExecutionPolicy Bypass -File src\build.ps1 [output path]` compiles `Plugin.cs`, `ContractObjectives.cs`,
`ContractRules.cs` and `CyclicalMissions.cs` into
`ResultOnlyContracts.dll` (C# 5, the compiler that ships with Windows).