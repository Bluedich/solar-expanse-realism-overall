# Launch Rules

A BepInEx 5 plugin for Solar Expanse: the mission planner checks and prices launches the way rockets work.
It stands alone (the game and BepInEx; no Teddit, no other mod of this repository) and replaces the
third-party **Launch Fix** mod. It was part of Realistic Spacecraft until it was split out (the user's
decision), so it can be installed or removed by itself.

Its defaults are tuned for the realism pack, where Realistic Spacecraft's Teddit data gives every rocket its real payload and
propellant load; the notes say where that matters (`LvDryMass`, `AiCampaignLaunchers`, `AerobrakeShips`).
On vanilla data the rules work as well; only the numbers they act on are vanilla's.

## Rules


Fixes to how the planner checks and prices the **player's** launches. AI companies keep the vanilla rules,
because the AI plans against them; the one rule for them is `AiCampaignLaunchers`. The code is in
`src\LaunchRules.cs`.

These rules reproduce the behaviour of the third-party mod **Launch Fix** (`com.launchfix` 0.1.0), rewritten
here so the mods do not depend on it. **Do not install Launch Fix as well**: both would change the same
numbers twice. If its DLL is found under `plugins`, the launch rules switch themselves off and the log says
so.

| Rule (`[LaunchRules]` key) | What it does | Why |
|---|---|---|
| `LvPayloadCheck` | A rocket must lift the ship's dry mass, cargo, supplies and the propellant loaded on the ground. When the game trims fuel to the minimum, the fuel slider is also capped at what the rocket can lift. With several rockets on one mission the capacities add up, but a piece that cannot be split must fit on one rocket: the ship itself (empty) and each module in the cargo. The tooltip names the heaviest piece that does not fit. | Vanilla checks cargo only, so a 10 t rocket could launch a 1,470 t Stratos. Realistic Spacecraft's data sizes each rocket to its ship, which only means something with this check. Pooling rockets stands for several launches of bulk cargo and propellant, which can be shared out and transferred in orbit; a 60 t module cannot be cut in three for three 25 t rockets. The ship is checked empty because its cargo and propellant can ride on the other rockets, as Stratos does when it refuels in orbit. No packing is attempted: two pieces that each fit alone are not checked against each other. |
| `OrbitFuelCredit` | A ship launched on a rocket from a body with a low-orbit station fills its tanks from the station's stock first. Only the rest rides on the rocket, counts against its payload and adds launch fuel. | This is orbital refuelling: Starship cannot leave Earth orbit without it. |
| `LvOrbitTransfer` | No ship delta-v is charged when the rocket launches it to the low orbit of the body it starts from. | The rocket does that whole trip. Vanilla also bills the ship a transfer burn. |
| `LvGravityCost` | Surface gravity scales a rocket's launch fuel once. | Vanilla divides payload capacity by gravity and also multiplies the fuel by it, so gravity counts squared. |
| `LvFullTanks` | A rocket burns its propellant load whatever it carries. Launch fuel is charged for at least the `LvMinLoad` share of a full launch (`launcher id:percent`; default 100 % for every rocket). The fuel tooltip says so when it applies. Gravity and research bonuses still scale the result. Kinetic launchers are not affected. | Vanilla scales launch fuel with the mass lifted, so a Falcon carrying 10 t burns half a load. A real Falcon 9 is fuelled with about 520 t for every flight. Not in Launch Fix. |
| `AiCampaignLaunchers` | **AI companies only.** `launcher id:payload:propellant`: what a launcher lifts and burns when an AI company flies it. Default: none. The realism pack's config sets Eagle to 1,500 t for 45,000 t (the reasoning in the next column assumes Realistic Spacecraft's data' Eagle). The payload replaces the rocket's own when the AI picks a rocket and checks its payload; the launch fuel is scaled to match. Not covered: among rockets that can do a flight the AI prefers the smallest by listed payload, where Eagle now counts as 300 t, so it is preferred over Pelican (1,200 t) when both fit. Empty = same figures as the player. | For the player one Eagle launch is one Starship launch (300 t, 4,600 t), and a Stratos refuels in orbit from tanker flights. The AI flies a ship on a single rocket that must lift ship + cargo + the fuel for the whole trip and cannot plan tanker flights, so it gets the ship's launch and its tanker flights as one launch: the same propellant as the player's nine launches, but one per-flight fee. Not in Launch Fix. |
| `AtmospherePenalty` | Kinetic launchers lose payload in an atmosphere. `AtmospherePayloadPenalty` lists `launcher id:factor`; payload is multiplied by the factor at `AtmosphereReferencePressure` (1.2), is unchanged in vacuum and is linear in between. Defaults: Rotary Launcher and Magnetic Launch Rails keep 5 %. | A projectile leaving a spin or rail launcher at orbital speed in dense air loses most of it to drag and heating. These launchers belong on airless bodies. |
| `SelfLaunchFuelCheck` | A ship launching without a rocket is blocked when launch fuel + transfer fuel exceed its tanks. | Vanilla lets it go with fuel it cannot hold. |
| `SelfLaunchDv` | For a launch without a rocket, fuel comes from two rocket-equation burns on the mass actually loaded: the climb to low orbit (circular orbital speed at the surface), then the transfer. | Vanilla charges a fixed launch cost based on the minimum transfer fuel, whatever the ship carries. |
| `SelfLaunchCost` | For a launch without a rocket, the launch cost is the loaded fuel minus transfer fuel and leftover. | The total charged then always equals the fuel slider. |
| `LandingDv` | A ship that lands pays a descent burn, added to the arrival delta-v: the circular orbital speed at the target's surface (Luna 1.68 km/s, Mars 3.55, Earth 7.9; a few m/s on Phobos). For ships in `AerobrakeShips` an atmosphere removes the share `AerobrakeMaxShare` × (1 − exp(−pressure / `AerobrakePressureScale`)), which leaves Stratos about 0.4 km/s on Earth and 0.8 km/s on Mars. An entry `id:share` gives a ship its own largest share: the Hestia capsule and the Perseus robotic lander (Realistic Spacecraft's data) have 0.99, as they come down under parachutes and need only a braking pulse (0.08 km/s on Earth, about 0.7 km/s on Mars). From a body's own low orbit the descent is the whole trip. Not charged: orbit-only ships (they unload in low orbit), solar sails, the Orbital Payload Container, and bodies in `NoSurfaceBodies`. The fuel tooltip shows the burn. | Vanilla's delta-v is only the speed difference to the target at departure and arrival, so landing on the Moon cost the same as stopping next to it. The descent mirrors the climb `SelfLaunchDv` charges. Aerobraking needs a heat shield, which only Stratos has among the vanilla ships. The curve saturates early because even Mars's thin air (0.6 % of Earth's pressure) removes most of the speed; a linear rule like `AtmospherePenalty` would give Mars nothing. The game's pressure is the atmosphere as a share of an Earth-like one. Not in Launch Fix. Vanilla also returns zero fuel, before looking at any delta-v, for a flight from a body's low orbit down to that body; the plugin recomputes that case with the game's own arithmetic so the descent burn is charged there too. The fuel tooltip warns when the ship is expendable: vanilla removes a ship with reusability 0 when it lands on a surface (`SpacecraftType.DestroyOnLand`), so it cannot take off again. Vanilla Iris and Centaur had 0; Realistic Spacecraft's data gives every lander more (Iris, Centaur and Artemis 0.9, Hestia 0.5, Perseus 0.25), so with its defaults the warning shows for no ship. |
| `ContainerMaxOrbitalSpeed` | The Orbital Payload Container, the game's free transport between a body's low orbit and its surface, is no longer offered for the way down when the body's circular orbital speed is above this (default 0.05 km/s). It is taken out of the planner's ship lists and mission presets do not resolve to it. Cyclical missions: one from the surface up to low orbit may use it, but its way back carries nothing (the user's decision, 2026-12-13): the planner's "Cargo from <orbit> to <body>" tab is locked (add buttons disabled, adding and dragging refused), a cycle that still has return cargo there is not scheduled (a pop-up says why), and a running cycle's return cargo is emptied before each flight is planned (modules reserved for it go back to low orbit; logged). A cycle from low orbit down to the body plans no more flights. The way up, AI companies and bodies in `NoSurfaceBodies` are not affected. 0 = vanilla. | With `LandingDv` alone a ship could stop in low orbit and send its cargo down for nothing. Cargo that a tug leaves in low orbit now needs a ship that can land, refuelled from the orbit's stock. The limit is an orbital speed, not a gravity: it is the delta-v the descent costs. 0.05 km/s keeps the container on Phobos (0.007), Deimos and small asteroids, where "landing" is a docking any tug can do; Vesta (0.25), Ceres (0.36), Luna (1.68), Mars and Earth need a lander. Not in Launch Fix. A free lift to orbit on a cycle is kept because nothing comes down free with it, which is what the rule is for; before, the container was refused for cycles on Earth even for the way up, so supplying orbit needed a real ship on every cycle. It is blocked in four places: the planner's ship lists, mission presets, cyclical missions down (and every cycle's return cargo), and the Ctrl+Shift shortcut on a body's list (which has the container bring the missing resources down without opening the planner). The same limit applies to dragging a resource or a module from a body's low orbit onto the body, which in vanilla moves it down at once and for free (vanilla asks for a space elevator only for the way up); with a working space elevator the drag is still allowed. The planner's schedule button also refuses any container flight down that still gets through, with a pop-up saying why. |
| `NoLvFromOrbit` | A mission without a rocket whose ship really departs from somewhere other than the selected start is charged no transfer delta-v. | Kept from Launch Fix as it was. |
| `SolarSailNoFuel` | Solar sails need no fuel: fuel need and loaded fuel are zero, and the no-rocket fuel check passes. | A sail has no propellant. |
| `SupplyMassInFuel` | Life-support supplies set with the slider count as mass in the fuel calculation and the payload check. Their mass is shown next to the life-support time. | Supplies are payload like any other. |
| `FuelSliderDefault` | With a rocket selected, the fuel slider starts at what the rocket can still lift (plus fuel waiting in orbit) and its range covers the whole tank. | The vanilla default of a full tank fails the payload check straight away. |
| `DetailedTooltips` | When the planner blocks a mission, the tooltip lists the numbers behind it: payload vs capacity, burn time, fuel, supplies. Missing fuel shows both sources the game checks, need against stock: the spacecraft's fuel where the ship will be, and the launch vehicle's propellant at the launch site; a cyclical mission adds that it never buys fuel. The same text is the "Cyclical Mission cannot be created" notification. | The game checks the two sources separately, and for a cyclical mission it looks for the ship's fuel where the ship is parked after its planned flights (the orbit, for a container cycle up from Earth). Its message then named that place even when the rocket's propellant on the ground was short ("You need more Fuel on EARTH [ORBIT]"; it names the launch site only when the mission also carries cargo to orbit), and the old single line showed only the ship's need ("Fuel required: 0"). The plugin points the game's line at the launch site in that case. Cyclical missions never buy fuel in vanilla: the propellant for every launch must be in stock at the launch site (and Realistic Storage's fluid room must hold it). |
| `ScDryMassTooltip` | Ship tooltips show the dry mass. | |

**Off by default:**

- **`LvDryMass`** (on by default in Launch Fix). Counts the rocket's own dry mass against its payload and in
  its launch fuel, and shows it in rocket tooltips. Dry mass = `costLaunch` × the percentage in
  `LvDryMassRatio` (Launch Fix's 4–13 %, with `default` for rockets not listed). Those ratios were tuned for
  vanilla's small `costLaunch`. With realistic propellant loads the estimate equals or exceeds the whole
  capacity (Sparrow 10.5 t vs 10 t, Hawk 25 vs 25, Falcon 28 vs 20, Eagle 322 vs 300, Condor 2,400 vs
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
- `LvFullTanks`, `AiCampaignLaunchers`, `LandingDv` and `ContainerMaxOrbitalSpeed` are new.
- A few null checks where Launch Fix would throw.

Where Launch Fix relied on Harmony priorities to order several patches on one method, the rules are merged
into one patch method that runs them in that order.

## Patched methods keep their try/catch exits

Several planner methods it patches have try/catch blocks (`PMMissionParameter.CheckCargoA`,
`PMTabSelectSC.GetListLaunchSpacecraft2`, `PMTabSchedule.BeforeGravityEngineCalculate`). HarmonyX moves some of
their exits when it patches them, and `CheckCargoA` then answered "cargo fits" after an exception. The plugin
compiles `BepInEx\shared\LeaveFix.cs`, which puts every exit back (CLAUDE.md, "Gotchas"; the log says
"Leave fix: N patched method(s) ...").

## Config

`BepInEx\config\hugos.solarexpanse.launchrules.cfg` (created on the first launch). Restart the game after
editing.

| Setting | Default | Notes |
|---|---|---|
| `[LaunchRules] Enabled` | true | Master switch. The rules also switch themselves off while Launch Fix is installed. |
| `[LaunchRules] <rule>` | see the table above | `true`/`false` per rule. |
| `LvMinLoad` | `default:100` | `launcher id:percent`, for `LvFullTanks`. |
| `AiCampaignLaunchers` | empty | `launcher id:payload:propellant`. The realism pack's config: `id_Rocket_RocketType4:1500:45000`. |
| `AtmospherePayloadPenalty` | spin and rail launchers 0.05 | `launcher id:factor`. |
| `AtmosphereReferencePressure` | 1.2 | |
| `AerobrakeShips` | Stratos and its Liner, Tanker, Freighter and Bulker; Hestia and Perseus 0.99 | `spacecraft id` or `id:share`. The variants (Realistic Holds) share their base ship's heat shield. |
| `AerobrakeMaxShare`, `AerobrakePressureScale` | 0.95, 0.0035 | |
| `NoSurfaceBodies` | `Sun, Jupiter, Saturn, Uranus, Neptune` | |
| `ContainerMaxOrbitalSpeed` | 0.05 km/s | 0 = vanilla. |
| `LvDryMassRatio` | Launch Fix's ratios | Used only with `LvDryMass`. |

## Build

`src\build.ps1` (C# 5, the .NET Framework compiler that ships with Windows) compiles `Plugin.cs`,
`LaunchRules.cs` and `..\..\..\shared\LeaveFix.cs`. An optional argument sets the output path (for when the
game locks the installed DLL).
