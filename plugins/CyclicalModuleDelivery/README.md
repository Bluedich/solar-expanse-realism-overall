# Cyclical Module Delivery

A BepInEx 5 plugin for Solar Expanse: **cyclical missions deliver modules**, not only crew compartments. It
stands alone (the game and BepInEx; no Teddit, no other mod of this repository). It was part of Realistic
Spacecraft until it was split out (the user's decision). Cyclical missions themselves are open from the start
with Result-Only Contracts (`[Missions] CyclicalFromStart`); in vanilla they come with the Space Dock contract.


`src\CyclicalCargo.cs`, `[General] Enabled` (the user's request: a repeating route should be
able to carry comsat batches to orbit, the way real constellations are launched).

**Vanilla.** A cyclical mission can carry one kind of module, the crew compartment, and treats it as part of
the route, not as freight: the cargo dropdown lists nothing else; scheduling takes the compartment out of the
base and remembers only its type; every trip gets a stand-in copy filled with crew; arrival skips modules of
a cyclical mission (only self-installing ones get through); a ship without life support may carry none.
Cyclical missions were built as resource pipelines, and the compartment was added so they could move crew.

**Here.** Every module that can be cargo can be put on a cyclical route. Crew compartments keep the vanilla
behaviour. Any other module is freight on the outbound leg (first body to second):

| Step | What happens |
|---|---|
| Planning | The dropdown lists every cargo module. Add one row per unit wanted on each trip. |
| Scheduling | The route remembers the module types; the units stay in the base. |
| Each departure | One unit per row is taken from the first body's stock. Modules come first: resources are cut back to what still fits (vanilla sizes resources against the whole cargo capacity). |
| Unit missing | "Wait for cargo to fill" routes wait; "fly with what is available" routes leave without it. |
| Arrival | Unloaded like any delivered module: a comsat batch installs itself, others go to the destination's stock. |
| Cancelled flight | The unit goes back to the base (the game's normal cancel code). |

How: a trip's module cargo is bound to a real unit (`Cargo.SourceModule`), so the game's own launch code
removes it from stock, as for a hand-planned mission. Nothing new is saved: the route already stores its
module types, and "crew compartment or not" tells the two kinds apart. Only the player makes cyclical
missions; the AI has no code for them.

**Patched methods keep their try/catch exits.** HarmonyX rebuilds a patched method and does not write a
`leave` that stands at the edge of an exception block; the `leave` it generates itself goes to the instruction
right after the block, whatever the original pointed at. Any patch does this, a prefix too. The game then runs
code it used to skip:

| Patched method | What ran by mistake |
|---|---|
| `ObjectInfoData.AddResourcesAndModules` | After unloading a module, the "flight cancelled: give it back" code: every delivered module, on any mission, was also returned to the origin. One extra copy per trip. |
| `ObjectInfo.GetCountAvailableModulesForCargo` | The second counting loop after the first: modules available as cargo could be counted twice. |

The plugin compiles `BepInEx\shared\LeaveFix.cs`, which adds a last transpiler to every method it has patched
that contains exception handling: a no-op after each such `leave` (and the end-of-block marker moved behind it)
makes it an ordinary instruction again, written with its own target. The log says "Leave fix: N patched
method(s) with try/catch keep their original exits".

Limits: freight travels on the outbound leg only (vanilla ignores return-leg modules altogether), and a
module heavier than the trip's limit is left behind. The log says what each trip does:
`Cyclical cargo: EARTH -> EARTH [ORBIT]: loads 2 x module_commsat; not in stock: ... (waiting).` (written
when it changes, not on every retry).

## Config

`BepInEx\config\hugos.solarexpanse.cyclicalmoduledelivery.cfg`

| Setting | Default | |
|---|---|---|
| `[General] Enabled` | true | false = vanilla (crew compartments only); restart the game after changing it. |

## Build

`src\build.ps1` (C# 5) compiles `Plugin.cs`, `CyclicalCargo.cs` and `..\..\..\shared\LeaveFix.cs`. An
optional argument sets the output path.
