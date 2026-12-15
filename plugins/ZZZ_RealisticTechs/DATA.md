# Realistic Techs: Teddit data

`plugins\ZZZ_RealisticTechs` is also a Teddit data mod (`teddit.json`): Teddit loads every folder under `plugins` that
has one, in alphabetical order (Realistic Economy, Realistic Spacecraft, Realistic Techs), and applies each
folder's files before it places anyone's starting facilities and resources. These files were the Realistic
Rockets mod (`plugins\TedditMods\RealisticRockets`) until it was split among the three plugins that use them
(the user's decision). This file records what the data changes and why; the plugin's own changes are in
`README.md`.

Files here: `research.yaml` (the Launch Vehicles tree, the satellite research, which research unlocks each tech-gated facility, the Colonization root). The plugin applies the same prerequisites and locks early (`[TechTree]`, `[FacilityLocks]`): keep both in step.

## Research

`research.yaml` does these things:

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
  only from an image file: `icons/datacenter.png`, the orbital data centre's own picture (the same image as
  Realistic Economy's, drawn in the game's style; it used to borrow the Communication Satellites icon).
- **Tech-gated facilities.** It says which research unlocks the facilities and modules that vanilla lets
  everyone build without research: mining module → ISRU,
  station Habitat Module → Modular Microgravity Infrastructure, station Construction Module → In-Orbit
  Production, and so on. The ground mines and extractors, the vehicle assembly and Construction Equipment stay free, as in
  vanilla: their realistic staff and build costs already make them hard to exploit early. (Construction
  Equipment was behind Planetary Habitats for a while, which left nobody able to build anything on
  Earth.) It also makes Modular Microgravity
  Infrastructure the start of the Colonization branch, with Planetary Habitats and Orbital Construction
  behind it (then In-Orbit Production, Expanded Orbital Storage, and Spin-Grav Habitation). The Realistic Techs plugin (`plugins\ZZZ_RealisticTechs`) sets the locks, applies the same
  prerequisites early, moves the branch root in the tree display, and has the full table in its README.
