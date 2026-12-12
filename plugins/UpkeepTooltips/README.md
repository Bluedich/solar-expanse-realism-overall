# Upkeep Tooltips

BepInEx 5 plugin for Solar Expanse. Stands alone: needs only the game, no other mod and no Teddit. No config.

## What it does

The tooltips of facilities, modules, spacecraft and launch vehicles get an **"Upkeep"** row: "$20K a day ($7.31M
a year)". Vanilla shows upkeep only in the facility info window, which is left as it is. Things that cost no
upkeep (Habitats, for example) get no row (the user's decision).

It appears wherever the game builds those tooltips: the build lists, the rows of what is at a location, the
mission planner's rocket choice and the links in research text.

- **The amount is what the company is charged**, with the game's own formula
  (`ObjectInfoData.CalculateMaintenanceCostAndIncome`): `maintenanceCostPerDay` × the company's upkeep-reduction
  bonus from research × the difficulty's upkeep multiplier. It reads the values in memory, so whatever another
  mod sets (Realistic Economy's money scale, satellite and lab upkeep, purchasing power) is what is shown.
- **A built facility** shows what its whole stack costs (`Facility.GetFinalUpkeepAndLicenseCost`, with "for 10"
  when there are ten). **One under construction** shows the upkeep of one, "once built".
- **A module with no upkeep of its own that installs a facility** (satellite crates, storage kits) shows that
  facility's upkeep, "once installed": the upkeep starts when the satellites or the building work.
- Rockets and ships cost upkeep while they exist, whether or not they fly.

## Known limitations

- The tooltip uses the bonuses of the company it is given, or the player's when the game gives none (research
  links). Values that another mod writes per player into shared data (Realistic Economy's purchasing power) are
  the player's even on another company's facility.
- English only.

## How it works

- Postfix on `FacilityBaseDescriptor.GetFacilityStats`, only when `addRequirements` is false (tooltips; the info
  window passes true and has its own upkeep line). Modules reach it through `SpaceModuleDescriptor`'s override,
  which calls the base method; the row is added once.
- Postfixes on `LaunchVehicleType.GetTooltipStats` and `SpacecraftType.GetTooltipStats`.
- Each patch switches itself off after its first error and logs it.
- `GetFacilityStats` has try/finally blocks, so `shared/LeaveFix.cs` is compiled in and applied (CLAUDE.md, "Gotchas").

## Build

`powershell -ExecutionPolicy Bypass -File plugins\UpkeepTooltips\src\build.ps1 [output path]`

Log line: "Upkeep Tooltips 1.0.0 loaded, 3 of 3 tooltip patches".
