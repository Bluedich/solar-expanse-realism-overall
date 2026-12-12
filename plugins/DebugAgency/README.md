# Debug Agency

A BepInEx 5 plugin for Solar Expanse that adds a test company. It was part of Starting Tech Rules (now
Realistic Techs) until it was split out (the user's decision): it is a developer tool, not a realism rule. It
needs only the game; the realism pack's Realistic Rockets gives it its base on Earth and its stock in orbit.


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

## How it works

The game has no data-driven way to add a company. Teddit's
`companies.yaml` documents a `new_companies` block, but Teddit has no code behind it. So the plugin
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

Things that work on company IDs need no change: Teddit's placements and starting resources, Realistic Techs'
facility unlock grants, Realistic Spacecraft's ship unlock grants.

Its research is finished by `src\ResearchGrant.cs` (copied from Realistic Techs): every research goes into the
start save in prerequisite order with its unlocks, which are also put on the live company once it has loaded
(the game copies the saved unlock list on load).

**Game hooks.** No `LeaveFix.cs` (CLAUDE.md, "Gotchas"); every patched method was checked:

| Method | Patch | try blocks |
|---|---|---|
| `GameManager.EndGameToStartLoadFromFileAndModifySaveGameData` | prefix, priority Last (after Realistic Techs and Realistic Economy edit the start save) | 1, fine |
| `Company.ExtractFromSaveGameData` (interface method) | postfix: unlocks of its research | 24, fine |
| `CorporationSelectUI.Awake` | prefix: menu entry | 1, fine |
| `GameManager.Awake` | prefix: scene object | none |
| `ScriptableObjectStringReferenceResolver.TryResolveReference` | prefix: saves | none |
| `LEManager.GetLocString` | prefix: texts | none |

## Config

`BepInEx\config\hugos.solarexpanse.debugagency.cfg`

| Setting | Default | Meaning |
|---|---|---|
| `[DebugAgency] Enabled` | true | Show the Debug Agency on the new-game screen. Saves made with it load either way. |
| `[DebugAgency] StartMoney` | 100000000000 | Its starting money in dollars, used as written. |
| `[DebugAgency] IncludeHiddenResearch` | false | Also finish the research the game hides. |
| `[DebugAgency] Donor` | NASA | The company it is copied from. |

## Build

`src\build.ps1` (C# 5) compiles `Plugin.cs`, `DebugAgency.cs` and `ResearchGrant.cs`. An optional argument
sets the output path.
