import io, re, sys, os

DUMP = sys.argv[1]
OUT_TEDDIT = sys.argv[2]
OUT_CS = sys.argv[3]

VANILLA_PRICES = {
    'alloy': 4000, 'antimatter': 1000000, 'chips': 3250, 'co2': 400, 'consumergoods': 5000, 'energy': 11.5,
    'fuel': 70, 'glass': 400, 'hel3': 10000, 'human': 200, 'hydrogen': 100, 'metal': 200, 'nitrogen': 100,
    'noblegas': 2000, 'oxygen': 50, 'plastic': 1600, 'raremetal': 800, 'silicon': 200, 'steel': 300,
    'supply': 750, 'uran': 1000, 'volatile': 800, 'water': 50,
}

# Real-world prices, USD per tonne (2020-ish). Comment = basis.
REAL_PRICES = [
    ('fuel', 400, 'one price for every propellant mix, oxidizer included: methalox ~$210/t, kerolox ~$300-530, hydrolox ~$600-1,000 (LOX ~$150, methane ~$400, RP-1 ~$700-1,500, LH2 ~$3,000-6,000)'),
    ('oxygen', 150, 'liquid oxygen, bulk'),
    ('hydrogen', 3000, 'industrial hydrogen ~$1,500-2,000/t, liquefied ~$4,000-6,000/t'),
    ('nitrogen', 100, 'liquid nitrogen, bulk'),
    ('co2', 100, 'industrial CO2'),
    ('water', 2, 'industrial/municipal water on Earth (its value in space comes from not having to launch it)'),
    ('volatile', 500, 'ammonia / methane class volatiles'),
    ('noblegas', 1000000, 'xenon (~$3,000/kg) / krypton (~$300/kg) electric-propulsion blend'),
    ('hel3', 20000000, 'CAPPED: real fusion-economy estimates are $1-5B/t, but game He-3 mines produce thousands of times more than real ones, so a real price would swamp the economy. $20M/t = vanilla price x MoneyScale, still by far the most valuable resource'),
    ('metal', 2000, 'aluminium ~$2,000-2,500/t (structural steel is ~$700)'),
    ('steel', 1200, 'structural ~$700, stainless ~$2,500'),
    ('raremetal', 30000, 'titanium ~$10k, nickel ~$15k, cobalt ~$35k, rare earths $5k-500k'),
    ('alloy', 40000, 'aerospace titanium alloys / Inconel-class superalloys $20-60k'),
    ('silicon', 2500, 'metallurgical silicon ~$2,000, polysilicon ~$10,000'),
    ('glass', 1000, 'float / technical glass'),
    ('plastic', 2000, 'engineering polymers (commodity ~$1,200; carbon-fibre composites ~$25,000)'),
    ('chips', 300000, 'bulk electronics: populated boards, avionics, power electronics (~$300/kg)'),
    ('uran', 150000, 'uranium oxide ~$65/lb plus conversion; enriched reactor fuel is far more'),
    ('supply', 5000, 'packaged food and consumables'),
    ('consumergoods', 10000, 'manufactured consumer goods (hidden resource)'),
]

T = {
    'mine':        {'steel': .65, 'metal': .20, 'alloy': .06, 'plastic': .08, 'chips': .01},
    'gasplant':    {'steel': .55, 'metal': .20, 'alloy': .10, 'plastic': .08, 'glass': .05, 'chips': .02},
    'industry':    {'steel': .55, 'metal': .15, 'plastic': .15, 'glass': .05, 'alloy': .05, 'chips': .05},
    'refinery':    {'steel': .56, 'metal': .15, 'alloy': .10, 'plastic': .10, 'glass': .03, 'raremetal': .04, 'chips': .02},
    'smelter':     {'steel': .55, 'metal': .20, 'alloy': .15, 'raremetal': .03, 'glass': .05, 'chips': .02},
    'fab':         {'steel': .40, 'metal': .20, 'glass': .15, 'plastic': .10, 'chips': .08, 'alloy': .05, 'silicon': .02},
    'farm':        {'glass': .35, 'plastic': .25, 'steel': .22, 'metal': .15, 'chips': .03},
    'outpost':     {'metal': .50, 'steel': .20, 'plastic': .20, 'glass': .05, 'chips': .05},
    'hab_under':   {'steel': .55, 'metal': .20, 'plastic': .20, 'chips': .05},
    'hab_dome':    {'glass': .35, 'steel': .40, 'plastic': .15, 'metal': .07, 'chips': .03},
    'hab_city':    {'steel': .45, 'glass': .25, 'plastic': .15, 'metal': .10, 'chips': .05},
    'space_hab':   {'metal': .52, 'steel': .15, 'glass': .15, 'plastic': .13, 'chips': .05},
    'module_hab':  {'metal': .55, 'plastic': .20, 'steel': .12, 'glass': .05, 'chips': .05, 'alloy': .03},
    'solar':       {'glass': .40, 'metal': .30, 'silicon': .15, 'steel': .10, 'plastic': .03, 'chips': .02},
    'space_solar': {'metal': .40, 'silicon': .25, 'glass': .15, 'plastic': .10, 'chips': .10},
    'wind':        {'steel': .80, 'plastic': .12, 'metal': .04, 'raremetal': .02, 'chips': .02},
    'nuclear':     {'steel': .75, 'alloy': .10, 'metal': .08, 'uran': .03, 'chips': .02, 'raremetal': .02},
    'space_nuke':  {'alloy': .35, 'metal': .25, 'steel': .10, 'uran': .10, 'chips': .10, 'raremetal': .10},
    'fusion':      {'steel': .45, 'alloy': .20, 'raremetal': .15, 'metal': .12, 'chips': .05, 'plastic': .03},
    'thermal':     {'steel': .78, 'alloy': .08, 'metal': .08, 'chips': .03, 'plastic': .03},
    'fuelcell':    {'steel': .50, 'metal': .20, 'plastic': .15, 'raremetal': .05, 'alloy': .05, 'chips': .05},
    'battery':     {'metal': .35, 'raremetal': .30, 'steel': .15, 'plastic': .12, 'chips': .08},
    'beam':        {'metal': .35, 'steel': .20, 'glass': .15, 'chips': .15, 'raremetal': .10, 'silicon': .05},
    'pad':         {'steel': .80, 'metal': .08, 'alloy': .07, 'chips': .03, 'plastic': .02},
    'emlaunch':    {'steel': .50, 'metal': .20, 'raremetal': .15, 'chips': .10, 'alloy': .05},
    'spin':        {'steel': .70, 'plastic': .10, 'alloy': .10, 'metal': .05, 'chips': .05},
    'elevator':    {'plastic': .65, 'steel': .15, 'alloy': .10, 'metal': .05, 'raremetal': .03, 'chips': .02},
    'hq':          {'steel': .55, 'glass': .15, 'metal': .15, 'plastic': .08, 'chips': .07},
    'lab':         {'steel': .45, 'metal': .15, 'glass': .15, 'chips': .12, 'plastic': .08, 'raremetal': .03, 'alloy': .02},
    'observatory': {'steel': .40, 'glass': .35, 'metal': .10, 'chips': .10, 'alloy': .05},
    'telescope':   {'glass': .30, 'metal': .30, 'chips': .15, 'alloy': .10, 'plastic': .10, 'raremetal': .05},
    'commsat':     {'metal': .40, 'chips': .20, 'silicon': .15, 'plastic': .10, 'glass': .05, 'raremetal': .05, 'alloy': .05},
    'assembly':    {'steel': .70, 'metal': .15, 'chips': .05, 'alloy': .05, 'glass': .05},
    'orbital_yard': {'metal': .45, 'steel': .30, 'plastic': .10, 'alloy': .08, 'chips': .07},
    'scoop':       {'metal': .50, 'alloy': .20, 'steel': .15, 'plastic': .10, 'chips': .05},
    'mining_module': {'steel': .45, 'metal': .30, 'alloy': .10, 'plastic': .10, 'chips': .05},
    'robots':      {'metal': .45, 'steel': .25, 'alloy': .10, 'chips': .10, 'plastic': .10},
    'tank_module': {'metal': .70, 'alloy': .10, 'plastic': .10, 'steel': .05, 'chips': .05},
    'probe':       {'metal': .45, 'chips': .20, 'alloy': .10, 'silicon': .10, 'plastic': .10, 'raremetal': .05},
    'magnet':      {'metal': .45, 'raremetal': .25, 'steel': .25, 'chips': .05},
    'film':        {'plastic': .60, 'metal': .30, 'steel': .05, 'chips': .05},
    'drive':       {'alloy': .35, 'raremetal': .25, 'steel': .25, 'metal': .10, 'chips': .05},
    'structure':   {'steel': .55, 'metal': .25, 'plastic': .10, 'alloy': .05, 'raremetal': .05},
}

DESC = {
    'mine': 'excavators, crushers, conveyors: mostly steel',
    'gasplant': 'gas/regolith processing plant: steel, heat-resistant alloy, seals',
    'industry': 'industrial plant',
    'refinery': 'chemical plant / electrolyser: steel, corrosion-resistant alloy, catalyst & electrode metals',
    'smelter': 'furnace: steel, refractory alloy',
    'fab': 'electronics fab: cleanroom glass, tools, electronics',
    'farm': 'greenhouse: glass and polymer film, LED lighting',
    'outpost': 'prefab habitat: aluminium shell, insulation, life-support electronics',
    'hab_under': 'buried habitat: steel structure, polymer liner',
    'hab_dome': 'pressurised dome: glass and steel',
    'hab_city': 'city: steel, glass, polymers',
    'space_hab': 'space habitat: aluminium pressure hull, windows, polymers',
    'module_hab': 'crew/habitat module: aluminium pressure hull, polymer insulation, avionics',
    'solar': 'PV farm: cover glass, aluminium frames, silicon cells, inverters',
    'space_solar': 'space solar array: silicon cells, aluminium structure, electronics',
    'wind': 'wind turbine: steel tower, composite blades, rare-earth magnets',
    'nuclear': 'fission plant: steel, zircaloy, first fuel load',
    'space_nuke': 'space reactor: refractory alloy, fuel, shielding, power conversion',
    'fusion': 'fusion plant: steel, alloy, superconducting magnets',
    'thermal': 'thermal power plant: steel boilers and turbines',
    'fuelcell': 'fuel-cell plant: platinum-group catalysts, membranes',
    'battery': 'battery storage: lithium/nickel/cobalt, aluminium/copper',
    'beam': 'power beaming: phased-array electronics, optics, GaAs/GaN',
    'pad': 'launch pad: steel structure, refractory flame deflector',
    'emlaunch': 'electromagnetic launcher: conductors, magnets, power electronics',
    'spin': 'kinetic launcher: steel vacuum chamber, composite arm',
    'elevator': 'space elevator: carbon-composite tether, climbers, anchor',
    'hq': 'headquarters: offices, data centre',
    'lab': 'laboratory: instruments, cleanrooms',
    'observatory': 'observatory: mirror glass, mount, instruments',
    'telescope': 'space telescope: mirrors, optical bench, detectors',
    'commsat': 'communication satellite: bus, solar arrays, transponders',
    'assembly': 'vehicle assembly building: steel hall, cranes',
    'orbital_yard': 'orbital yard: aluminium trusses, robot arms',
    'scoop': 'atmospheric scoop: heat-resistant alloy, compressors',
    'mining_module': 'mining module: drills, processing',
    'robots': 'construction robots',
    'tank_module': 'tank module: aluminium tanks, insulation',
    'probe': 'probe/rover: structure, avionics, solar cells',
    'magnet': 'superconducting magnet: conductors, superconductors, steel',
    'film': 'thin-film mirror/shade: aluminised polymer film, trusses',
    'drive': 'large fusion drive: refractory alloy, superconducting magnets',
    'structure': 'megastructure: steel and aluminium',
}

# id -> template  (None = leave vanilla / skip)
def classify(fid):
    gas = ['co2', 'nitrogen', 'oxygen', 'hydrogen', 'noblegas', 'hel3', 'he3', 'fuel']
    if re.search(r'(?i)test|_hide$|^NuclearReactor$|^NucleartermalReactor$|^SolarPanel$|^module_contractitem$', fid):
        return None
    m = re.match(r'build_(\w+?)_deposition$', fid)
    if m: return 'gasplant' if m.group(1) in gas else 'mine'
    m = re.match(r'build_(\w+?)mine(_big)?$', fid)
    if m:
        k = m.group(1)
        if k in gas: return 'gasplant'
        if k in ('steel', 'glass', 'plastic', 'electronics', 'alloy'): return 'industry'
        return 'mine'
    table = {
        'build_space_atmoscoop': 'scoop',
        'build_fuel': 'refinery', 'build_fuel_big': 'refinery', 'build_electrolysis': 'refinery', 'build_electrolysis_big': 'refinery',
        'build_co2_splitting': 'refinery', 'build_polymerproduction': 'refinery', 'build_polymerproduction_big': 'refinery',
        'build_space_fuel': 'refinery', 'module_station_fuel_prod': 'refinery',
        'build_alloysmelting': 'smelter', 'build_alloysmelting_big': 'smelter', 'build_exoticalloy': 'smelter',
        'build_exoticalloy_big': 'smelter', 'build_glass': 'smelter', 'build_glass_big': 'smelter',
        'build_electronicsfactory': 'fab', 'build_electronicsfactory_big': 'fab', 'module_station_electronic_prod': 'fab',
        'build_consumergoods_big': 'industry',
        'build_farm': 'farm', 'build_earthfarm': 'farm', 'module_station_farm': 'farm',
        'build_outpost': 'outpost', 'build_habitat': 'outpost', 'build_habitatunder': 'hab_under', 'build_habitatdome': 'hab_dome',
        'build_habitatcity': 'hab_city', 'build_space_0gcolony': 'space_hab', 'build_space_0gdome': 'space_hab', 'build_space_0gcity': 'space_hab',
        'module_habitat': 'module_hab', 'module_station_habitat': 'module_hab', 'module_crew_compartment': 'module_hab',
        'module_crew_medium': 'module_hab', 'module_crew_large': 'module_hab',
        'station_rotary_construction': 'space_hab', 'station_rotary_segment': 'space_hab', 'station_modular_construction': 'space_hab',
        'build_power_solar': 'solar', 'build_power_solar_big': 'solar', 'module_station_power_solar': 'space_solar',
        'build_power_wind': 'wind', 'build_power_wind_big': 'wind',
        'build_power_nuke': 'nuclear', 'build_power_nuke_big': 'nuclear', 'build_earthnuke': 'nuclear', 'build_earthhe3': 'nuclear',
        'module_station_power_nuke': 'space_nuke', 'module_power': 'space_nuke',
        'build_power_fusion': 'fusion', 'module_station_power_fusion': 'fusion',
        'build_power_geothermal': 'thermal', 'build_power_geothermal_big': 'thermal', 'build_power_chemical': 'thermal',
        'build_power_fuel_big': 'thermal', 'build_power_carbon': 'thermal', 'build_power_hydrogen': 'fuelcell',
        'build_power_battery': 'battery', 'module_station_power_batery': 'battery',
        'build_power_transfer': 'beam', 'build_power_transfer_orbit': 'beam', 'build_power_receiver': 'beam',
        'build_power_receiver_orbit': 'beam', 'module_station_power_transfer': 'beam', 'module_station_power_receiver': 'beam',
        'build_launch_pad': 'pad', 'build_launch_massdriver': 'emlaunch', 'build_launch_magrails': 'emlaunch',
        'build_launch_magnetic_catapult': 'emlaunch', 'build_launch_spin': 'spin', 'build_launch_elevator': 'elevator',
        'build_hq': 'hq', 'build_lab': 'lab', 'module_station_lab': 'lab',
        'build_observatory': 'observatory', 'build_observatoryShipMetis': 'observatory',
        'build_space_telescope': 'telescope', 'module_hubel_telescope': 'telescope', 'build_commsat_orbit': 'commsat',
        'build_veh_assembly': 'assembly', 'build_veh_assemblyInterstellarShip': 'assembly',
        'build_space_construction': 'orbital_yard', 'build_space_drydock': 'orbital_yard', 'module_station_construction': 'orbital_yard',
        'module_station_drydock': 'orbital_yard', 'module_space_construction_cargo': 'orbital_yard',
        'build_space_interstellarconstruction': 'orbital_yard', 'build_space_interstellarconstruction2': 'orbital_yard',
        'module_construction': 'robots',
        'module_basemining': 'mining_module', 'module_icemining': 'mining_module', 'module_metalmining': 'mining_module',
        'module_raremining': 'mining_module', 'module_fuel': 'tank_module',
        'module_ground_probe': 'probe', 'module_space_probe': 'probe',
        'build_terraform_magnet': 'magnet', 'build_terraform_space_magnet': 'magnet',
        'build_terraform_space_mirror': 'film', 'build_terraform_space_shade': 'film',
        'build_interstellar_drive': 'drive', 'build_interstellar_drive2': 'drive',
        'build_interstellar_habitat': 'space_hab', 'build_interstellar_habitat2': 'space_hab', 'build_interstellar_HouseTheCrew2': 'space_hab',
        'build_interstellar_structure': 'structure', 'build_interstellar_structure2': 'structure',
        'build_asteroid_engine_module': 'drive', 'build_asteroid_engine_facility': 'drive',
        'module_commsat': None,   # ours: defined in EXTRA below
        'module_obssat': None, 'build_obssat_orbit': None, 'module_navsat': None, 'build_navsat_orbit': None,
        'module_datacenter': None, 'build_datacenter_orbit': None,
    }
    return table.get(fid, 'UNMAPPED')

NON_MATERIAL = {'supply', 'hel3', 'water', 'volatile'}   # provisions / fuel, not construction materials

# Workers needed per enabled unit (needWorkersToWork). Basis: the staff a real plant of this kind needs at
# the game's output, with everything that can be done remotely done from Earth, so what is left is mostly
# hands-on maintenance. The reasoning behind each figure is in plugins/ZZZ_RealisticEconomy/DATA.md, "Workers".
# Facilities not listed keep their vanilla value: uncrewed items, habitats, the other free-standing orbital
# facilities, hidden "_big" variants, and (the user's decisions) the Research Laboratory and Laboratory
# Module at 18 and the Helium-3 Extractor at 20.
WORKERS = {
    # surface industry
    'build_veh_assembly': 1000, 'build_electronicsfactory': 80, 'build_exoticalloy': 20,
    'build_alloysmelting': 15, 'build_glass': 12, 'build_polymerproduction': 8, 'build_fuel': 8,
    'build_electrolysis': 6, 'build_co2_splitting': 6, 'build_farm': 8, 'build_earthfarm': 20,
    # mines and extractors
    'build_uranmine': 20, 'build_raremine': 12, 'build_earthmine': 12, 'build_metalmine': 6,
    'build_carbonmine': 4, 'build_siliconmine': 4, 'build_icemine': 4, 'build_fuelmine': 4,
    'build_co2mine': 4, 'build_nitrogenmine': 4, 'build_oxygenmine': 4, 'build_hydrogenmine': 4,
    'build_noblegasmine': 4,
    # power
    'build_power_fusion': 400, 'build_power_carbon': 60, 'build_power_geothermal': 20,
    'build_power_hydrogen': 12, 'build_power_chemical': 12, 'build_power_transfer': 10,
    'build_power_receiver': 5, 'build_power_solar': 1, 'build_power_wind': 1,
    # launch and science
    'build_launch_elevator': 800, 'build_launch_pad': 100, 'build_launch_magnetic_catapult': 60,
    'build_launch_magrails': 60, 'build_launch_spin': 60, 'build_launch_massdriver': 60,
    'build_observatory': 20,
    # station modules: same figure as the surface building with the same output
    'module_station_drydock': 2500, 'module_station_electronic_prod': 80, 'module_station_power_fusion': 40,
    'module_station_power_nuke': 20, 'module_station_farm': 8, 'module_station_fuel_prod': 8,
    'module_station_construction': 10, 'module_station_power_solar': 1, 'module_station_power_receiver': 0,
    'module_station_power_transfer': 0,
    # construction: one unit is one build slot (crew at the peak of installation; README "Construction crews")
    'module_construction': 30, 'build_space_construction': 10,
    # mobile modules: the floor
    'module_basemining': 4, 'module_fuel': 4,
}

# Build time in days (timeToBuildInDays): id -> (days, reason). Construction only, from the start of work to
# operation, at the size the game gives the facility (a 125 t extractor, a 500 MW reactor); design and development
# are what research stands for. The reasoning is in plugins/ZZZ_RealisticEconomy/DATA.md, "Build times".
# Facilities: the time every company waits. Space modules: the BASE time, before the Realistic Spacecraft build
# rules ([Production] in its config): x4 for everyone, halved by Improved Stack Assembly, halved again for Solex,
# as for launch vehicles and spacecraft. So the figure here is Solex's with the research, and NASA and ESA at
# the start wait 4 x as long. Not listed: vanilla time (hidden and test entries, science fiction).
BUILD_DAYS = {
    # --- facilities (everyone) ---
    'build_veh_assembly': (540, 'a new launcher production line takes about 2 years (Starfactory, Neutron factory)'),
    'build_launch_pad': (730, 'new pads take 1.5-3 years (Starbase pad 2, Rocket Lab LC-2, LC-39A for Starship)'),
    'build_lab': (365, 'a research building, 1-2 years'),
    'build_observatory': (730, 'a 2-4 m professional telescope, 2-3 years'),
    'build_outpost': (90, 'prefabricated camp for 10'),
    'build_habitat': (365, 'housing for 100: about a year, as an apartment building'),
    'build_habitatunder': (365, 'housing for 100, excavated'),
    'build_habitatdome': (730, 'housing for 1,000 under a pressure dome'),
    'build_habitatcity': (1460, 'a city for 300,000: Brasilia took 41 months to its inauguration'),
    'build_carbonmine': (120, 'small modular extraction unit (125 t)'),
    'build_co2mine': (120, 'small air-separation-class plant'),
    'build_fuelmine': (120, 'small modular extraction unit'),
    'build_hydrogenmine': (120, 'small air-separation-class plant'),
    'build_icemine': (120, 'small modular extraction unit'),
    'build_metalmine': (120, 'small automated mine'),
    'build_nitrogenmine': (120, 'small air-separation-class plant'),
    'build_noblegasmine': (120, 'small air-separation-class plant'),
    'build_oxygenmine': (120, 'small air-separation-class plant'),
    'build_siliconmine': (120, 'small modular extraction unit'),
    'build_raremine': (180, 'mine plus separation plant'),
    'build_earthmine': (180, 'small underground mine'),
    'build_uranmine': (365, 'uranium mine and mill, the smallest real ones take years'),
    'build_alloysmelting': (365, 'smelter, 1-2 years'),
    'build_glass': (365, 'glass furnace, 1-2 years'),
    'build_polymerproduction': (365, 'small chemical plant, 1-2 years'),
    'build_exoticalloy': (365, 'vacuum melting shop'),
    'build_electronicsfactory': (365, 'contract electronics plant (not a chip fab)'),
    'build_fuel': (270, 'electrolysis, liquefaction and storage'),
    'build_electrolysis': (240, 'packaged electrolyser plant'),
    'build_co2_splitting': (240, 'packaged electrolyser plant'),
    'build_farm': (180, 'about 2 ha of greenhouse'),
    'build_earthfarm': (270, 'farm plus packaging plant'),
    'build_power_solar': (120, '5 MW solar farm'),
    'build_power_wind': (150, '5 MW: one or two turbines'),
    'build_power_battery': (90, 'containerised grid battery'),
    'build_power_carbon': (1095, '350 MW: coal 4-5 years, gas combined cycle 2-3'),
    'build_power_chemical': (900, '400 MW combined-cycle class'),
    'build_power_hydrogen': (900, '270 MW combined-cycle class'),
    'build_power_geothermal': (1460, '400 MW with its well field, 3-5 years'),
    'build_power_nuke': (2190, '500 MW reactor: real median 6-7 years, China 5-6'),
    'build_power_fusion': (2920, '5 GW fusion plant; speculative, longer than fission'),
    'build_power_receiver': (540, 'rectenna: wire mesh on posts, simpler than the vanilla 800 days'),
    'build_power_receiver_orbit': (540, 'rectenna in orbit'),
    'build_power_transfer_orbit': (730, '20 MW space solar power station'),
    'station_modular_construction': (365, 'station core, 160 t assembled in orbit (still about 5 x the ISS rate)'),
    'station_rotary_construction': (720, 'rotating station core, 490 t in orbit'),
    'station_rotary_segment': (720, 'rotating station segment, 490 t in orbit'),
    'build_space_0gcolony': (540, 'spin-gravity habitat for 100, assembled in orbit'),
    'build_space_0gdome': (1460, 'spin-gravity complex for 1,000'),
    'build_space_0gcity': (3650, 'spin-gravity city for 20,000'),
    'build_space_drydock': (540, 'orbital shipyard, 225 t in orbit'),
    'build_space_fuel': (365, 'orbital propellant plant'),
    'build_space_atmoscoop': (365, 'orbital gas extractor'),
    'build_space_construction': (60, 'setting up an orbital yard from its cargo module'),
    'build_launch_spin': (730, 'SpinLaunch built its suborbital test accelerator in about a year; an orbital one is far bigger'),
    'build_launch_massdriver': (1460, 'kilometres of electromagnetic track and its power plant'),
    'build_launch_magrails': (1460, 'kilometres of electromagnetic track and its power plant'),
    'build_launch_magnetic_catapult': (1460, 'kilometres of electromagnetic track and its power plant'),
    'build_launch_elevator': (3650, 'space elevator; speculative'),
    # --- space modules (base times: x4, halved by Improved Stack Assembly, halved for Solex) ---
    'module_crew_compartment': (30, '5-person pressurised cabin; NASA 120 days'),
    'module_crew_medium': (45, '20-person cabin; NASA 180 days'),
    'module_crew_large': (90, '100-person cabin; NASA 1 year'),
    'module_habitat': (90, 'surface habitat for 20; NASA 1 year'),
    'module_basemining': (45, 'in-situ mining plant; NASA 180 days'),
    'module_metalmining': (30, 'mining kit; NASA 120 days'),
    'module_icemining': (30, 'volatile refining kit; NASA 120 days'),
    'module_raremining': (30, 'extraction kit; NASA 120 days'),
    'module_fuel': (60, 'compact in-situ propellant plant; NASA 240 days'),
    'module_power': (90, 'radioisotope/reactor power unit: the MMRTG takes 2-3 years; NASA 1 year'),
    'module_space_probe': (135, '1 t science probe: Dawn, MAVEN, Juno took 2-3 years; NASA 540 days'),
    'module_hubel_telescope': (270, 'Hubble-class observatory; NASA 3 years'),
    'module_space_construction_cargo': (60, 'orbital construction kit (arms, tools); NASA 240 days'),
    'module_station_habitat': (135, 'ISS/Tiangong modules took 2-4+ years, Haven-1 and Axiom about 2.5-3; NASA 540 days'),
    'module_station_drydock': (135, 'station module; NASA 540 days'),
    'module_station_electronic_prod': (135, 'station module; NASA 540 days'),
    'module_station_lab': (180, 'laboratory modules (Columbus, Kibo) were the slowest; NASA 2 years'),
    'module_station_farm': (90, 'station module; NASA 1 year'),
    'module_station_fuel_prod': (90, 'station module; NASA 1 year'),
    'module_station_construction': (90, 'station module; NASA 1 year'),
    'module_station_power_solar': (70, 'array module (IROSA took about a year); NASA 280 days'),
    'module_station_power_batery': (70, 'battery module; NASA 280 days'),
    'module_station_power_receiver': (90, 'station module; NASA 1 year'),
    'module_station_power_transfer': (90, 'station module; NASA 1 year'),
    'module_station_power_nuke': (270, '50 MW space reactor: years of fabrication; NASA 3 years'),
    'module_station_power_fusion': (270, 'space fusion reactor; NASA 3 years'),
}

# Cargo mass overrides for space modules: id -> (new mass in t, vanilla mass). The recipe follows the new mass.
# Construction Equipment: the plant of a 30-person site crew (crane, excavator, telehandler, power and welding
# sets, tooling); the same mass as the Orbital Construction cargo module.
# Space Telescope: a Hubble-class observatory (11 t, a 2.4 m mirror) needed a 15-20 t-to-LEO launcher to reach its
# 540 km orbit (the Shuttle); 25 t makes it exactly a Hawk load (the user's decision).
MASS = {'module_construction': (50, 5), 'module_hubel_telescope': (25, 2)}

def rnd(v):
    if v >= 100: return int(round(v))
    if v >= 10: return round(v)
    if v >= 1: return round(v, 1)
    return round(v, 2)

txt = io.open(os.path.join(DUMP, 'facilities.yaml'), encoding='utf-8').read()
rows = []
VANILLA_WORKERS = {}
VANILLA_DAYS = {}
unmapped = []
for b in re.split(r'\n(?=# )', txt):
    m = re.match(r'# (.+?)\s+\((\w+)\)\n(\S+):', b)
    if not m: continue
    name, kind, fid = m.group(1), m.group(2), m.group(3)
    br = re.search(r'\n  buildResources:\n((?:    \S+: \S+\n)+)', b + '\n')
    res = dict((k.replace('id_resource_', ''), float(v)) for k, v in re.findall(r'    (\S+): (\S+)', br.group(1))) if br else {}
    mass = re.search(r'\n  mass: (\S+)', b)
    mass = float(mass.group(1)) if mass and mass.group(1) not in ('null', '') else None
    vval = sum(VANILLA_PRICES[k] * v for k, v in res.items())
    tpl = classify(fid)
    VANILLA_WORKERS[fid] = int(re.search(r'\n  needWorkersToWork: (\d+)', b).group(1))
    VANILLA_DAYS[fid] = float(re.search(r'\n  timeToBuildInDays: (\S+)', b).group(1))
    rows.append((fid, name, kind, res, mass, vval, tpl))
    if tpl == 'UNMAPPED': unmapped.append(fid)

# The dump must hold this game version's vanilla recipes. A modded dump (a later load of a session) or a dump
# from another game build fails here. These are the values in Solar Expanse_Data\sharedassets0.assets
# (game files of 2026-12-05). The dump that came with the Teddit update of 2026-12-09 differs from them all but
# Construction Equipment: it gave the carbon plant 70 alloy and the crew compartments other recipes.
VANILLA_CHECK = {
    'module_construction': {'steel': 50, 'chips': 5},
    'build_power_carbon': {'steel': 730},
    'build_power_hydrogen': {'steel': 500, 'chips': 70},
    'module_crew_compartment': {'steel': 5, 'metal': 10},
    'module_crew_medium': {'steel': 15, 'plastic': 5},
    'module_crew_large': {'steel': 60, 'plastic': 15},
}
_dumped = dict((r[0], r[3]) for r in rows)
_bad = ['%s: dump %s, vanilla %s' % (f, _dumped.get(f), want) for f, want in sorted(VANILLA_CHECK.items())
        if _dumped.get(f) != dict((k, float(v)) for k, v in want.items())]
# Plugins edit some values in memory before Teddit dumps them, even on the first load of a session: Realistic
# Economy's build rules multiply build times and launch-vehicle materials by 4. So check one of each too.
if VANILLA_DAYS.get('module_station_power_batery') != 100.0:
    _bad.append('module_station_power_batery timeToBuildInDays: dump %s, vanilla 100' % VANILLA_DAYS.get('module_station_power_batery'))
_lv = io.open(os.path.join(DUMP, 'launch_vehicles.yaml'), encoding='utf-8').read()
_m = re.search(r'(?m)^id_Rocket_RocketType1:\n((?:  .*\n)+)', _lv)
_br = re.search(r'\n  buildResources:\n((?:    \S+: \S+\n)+)', '\n' + _m.group(1)) if _m else None
_sparrow = sum(VANILLA_PRICES.get(k.replace('id_resource_', ''), 0) * float(v)
               for k, v in re.findall(r'    (\S+): (\S+)', _br.group(1))) if _br else None
if _sparrow != 10000.0:
    _bad.append('id_Rocket_RocketType1 materials at vanilla prices: dump %s, vanilla 10000' % _sparrow)
if _bad:
    sys.exit('The dump is not this game version\'s vanilla data; nothing written.\n  ' + '\n  '.join(_bad))

# Hand-written definitions of facilities this mod adds; appended to facilities.yaml as they are.
EXTRA = '''
# ---- hand-written (kept by tools/gen_recipes.py, EXTRA block): new facilities
# Communication satellites as a cargo module, like the space telescope: built on the ground, carried to an
# orbit (20 t, a full Falcon in the orbital payload container) and deployed there as build_commsat_orbit.
# One module = one Falcon 9 load of Starlink satellites (about 24 V2 Mini with their dispenser). Recipe = 2x mass, commsat
# template. Its money cost, and the satellites' capacity, income and upkeep, are set by the Realistic Economy
# plugin ([CommSats] in its config). Unlocked by Communication Satellites (research.yaml).
module_commsat:
  facilityType: Module
  possiblePlacement: Surface
  name: Communication Satellite Batch
  description: One launch load of broadband communication satellites. Deliver it to an orbit to deploy the satellites there.
  iconRef: build_comm_sats
  isLocked: true
  maintenanceCostPerDay: 0
  energyConsumption: 0
  needWorkersToWork: 0
  specialAbility: InstallationModule
  specialAbilityParameter: 0
  upkeepStacking: false
  upkeepStackingValue: 0
  blockStacking: false
  canBuildBy: None
  timeToBuildInDays: 30   # base time (x4, halved by Improved Stack Assembly and for Solex): SpaceX built a Starlink launch load a month in 2020
  constructionEquipmentCountIsRequired: true
  facilityItemClass: SpaceModule
  buildCost: 0
  buildResources:
    id_resource_metal: 16
    id_resource_chips: 8
    id_resource_silicon: 6
    id_resource_plastic: 4
    id_resource_glass: 2
    id_resource_raremetal: 2
    id_resource_alloy: 2
  mass: 20
  canBeLoadAsCargo: true
  buildOnOrbitSpaceModuleAllow: false
  spaceModuleType: None
  typeSubObjectInfo: None
  isLockedCreate: false
  isSpaceConstructionOnOrbit: false
  facilityOrModuleToInstall: build_commsat_orbit

# Service satellites and orbital data centres, built like the communication satellite batch: a cargo module built on
# the ground and deployed as the orbit facility when it is delivered to an orbit (the facility can also be built in
# orbit directly). Each module is one full launch of one rocket: navigation 10 t (Sparrow), observation 25 t (Hawk),
# data centre 300 t (Eagle). Recipe = 2x mass.
# Each facility is listed before its module: Teddit resolves facilityOrModuleToInstall when it creates the module,
# so a module listed first would deploy nothing.
# Money cost, upkeep and the income they earn (around Earth and every planet or moon of 400 km radius or more, growing
# with the people living there) are set by the Realistic Economy plugin ([NavigationSats], [ObservationSats],
# [DataCenters], [SatelliteMarkets] in its config), which also adds the income figures and the best fleet size to
# these descriptions. Unlocked by Space Telescopes (observation, navigation) and Orbital Data
# Centres, a new research after Communication Satellites (data centres): research.yaml. Each kind has its own
# icon (icons/, drawn in the game's style); a module shares its facility's icon, as in vanilla.
build_navsat_orbit:
  facilityType: Other
  possiblePlacement: Orbit
  name: Navigation Satellites
  description: Navigation satellites (GPS, Galileo, GLONASS, BeiDou class), paid by a government navigation programme. A global constellation needs about 24 satellites.
  icon: icons/navsat.png
  isLocked: true
  maintenanceCostPerDay: 0
  energyConsumption: 0
  needWorkersToWork: 0
  specialAbility: None
  specialAbilityParameter: 0
  upkeepStacking: false
  upkeepStackingValue: 0
  blockStacking: false
  canBuildBy: None
  timeToBuildInDays: 90
  constructionEquipmentCountIsRequired: true
  facilityItemClass: Facility
  buildCost: 0
  buildResources:
    id_resource_metal: 8
    id_resource_chips: 4
    id_resource_silicon: 3
    id_resource_plastic: 2
    id_resource_glass: 1
    id_resource_raremetal: 1
    id_resource_alloy: 1
  resourceExplorationBonus: 1
module_navsat:
  facilityType: Module
  possiblePlacement: Surface
  name: Navigation Satellite Pair
  description: Two medium-orbit navigation satellites with the stage that takes them to their orbit (10 t, a Sparrow load). Deliver them to the orbit of Earth or of another planet or large moon.
  icon: icons/navsat.png
  isLocked: true
  maintenanceCostPerDay: 0
  energyConsumption: 0
  needWorkersToWork: 0
  specialAbility: InstallationModule
  specialAbilityParameter: 0
  upkeepStacking: false
  upkeepStackingValue: 0
  blockStacking: false
  canBuildBy: None
  timeToBuildInDays: 45   # base time (was 30): GPS III takes 18-24 months a satellite, Galileo came off a line at a few a year; NASA 180 days
  constructionEquipmentCountIsRequired: true
  facilityItemClass: SpaceModule
  buildCost: 0
  buildResources:
    id_resource_metal: 8
    id_resource_chips: 4
    id_resource_silicon: 3
    id_resource_plastic: 2
    id_resource_glass: 1
    id_resource_raremetal: 1
    id_resource_alloy: 1
  mass: 10
  canBeLoadAsCargo: true
  buildOnOrbitSpaceModuleAllow: false
  spaceModuleType: None
  typeSubObjectInfo: None
  isLockedCreate: false
  isSpaceConstructionOnOrbit: false
  facilityOrModuleToInstall: build_navsat_orbit
build_obssat_orbit:
  facilityType: Other
  possiblePlacement: Orbit
  name: Observation Satellites
  description: Imaging satellites selling imagery and intelligence to governments, armed forces and businesses.
  icon: icons/obssat.png
  isLocked: true
  maintenanceCostPerDay: 0
  energyConsumption: 0
  needWorkersToWork: 0
  specialAbility: None
  specialAbilityParameter: 0
  upkeepStacking: false
  upkeepStackingValue: 0
  blockStacking: false
  canBuildBy: None
  timeToBuildInDays: 120
  constructionEquipmentCountIsRequired: true
  facilityItemClass: Facility
  buildCost: 0
  buildResources:
    id_resource_metal: 22
    id_resource_glass: 8
    id_resource_chips: 7
    id_resource_plastic: 6
    id_resource_silicon: 3
    id_resource_alloy: 2
    id_resource_raremetal: 2
  resourceExplorationBonus: 1
module_obssat:
  facilityType: Module
  possiblePlacement: Surface
  name: Observation Satellite
  description: A large imaging satellite for intelligence and Earth observation (25 t, a Hawk load), the size of the reconnaissance satellites built on Hubble's design. Deliver it to the orbit of Earth or of another planet or large moon.
  icon: icons/obssat.png
  isLocked: true
  maintenanceCostPerDay: 0
  energyConsumption: 0
  needWorkersToWork: 0
  specialAbility: InstallationModule
  specialAbilityParameter: 0
  upkeepStacking: false
  upkeepStackingValue: 0
  blockStacking: false
  canBuildBy: None
  timeToBuildInDays: 90   # base time (was 60): imaging fleets (WorldView Legion class) take about 2 years; NASA 1 year
  constructionEquipmentCountIsRequired: true
  facilityItemClass: SpaceModule
  buildCost: 0
  buildResources:
    id_resource_metal: 22
    id_resource_glass: 8
    id_resource_chips: 7
    id_resource_plastic: 6
    id_resource_silicon: 3
    id_resource_alloy: 2
    id_resource_raremetal: 2
  mass: 25
  canBeLoadAsCargo: true
  buildOnOrbitSpaceModuleAllow: false
  spaceModuleType: None
  typeSubObjectInfo: None
  isLockedCreate: false
  isSpaceConstructionOnOrbit: false
  facilityOrModuleToInstall: build_obssat_orbit
build_datacenter_orbit:
  facilityType: Other
  possiblePlacement: Orbit
  name: Orbital Data Centres
  description: Solar-powered AI computing in orbit, selling computing time.
  icon: icons/datacenter.png
  isLocked: true
  maintenanceCostPerDay: 0
  energyConsumption: 0
  needWorkersToWork: 0
  specialAbility: None
  specialAbilityParameter: 0
  upkeepStacking: false
  upkeepStackingValue: 0
  blockStacking: false
  canBuildBy: None
  timeToBuildInDays: 180
  constructionEquipmentCountIsRequired: true
  facilityItemClass: Facility
  buildCost: 0
  buildResources:
    id_resource_chips: 180
    id_resource_metal: 180
    id_resource_silicon: 120
    id_resource_plastic: 60
    id_resource_glass: 30
    id_resource_raremetal: 15
    id_resource_alloy: 15
  resourceExplorationBonus: 1
module_datacenter:
  facilityType: Module
  possiblePlacement: Surface
  name: Orbital Data Centre
  description: About 10 MW of AI computing with its solar arrays and radiators, a full Eagle load (300 t). Deliver it to the orbit of Earth or of another planet or large moon.
  icon: icons/datacenter.png
  isLocked: true
  maintenanceCostPerDay: 0
  energyConsumption: 0
  needWorkersToWork: 0
  specialAbility: InstallationModule
  specialAbilityParameter: 0
  upkeepStacking: false
  upkeepStackingValue: 0
  blockStacking: false
  canBuildBy: None
  timeToBuildInDays: 90   # base time (unchanged): 300 t of solar arrays, radiators and computers, built like Starlink; NASA 1 year
  constructionEquipmentCountIsRequired: true
  facilityItemClass: SpaceModule
  buildCost: 0
  buildResources:
    id_resource_chips: 180
    id_resource_metal: 180
    id_resource_silicon: 120
    id_resource_plastic: 60
    id_resource_glass: 30
    id_resource_raremetal: 15
    id_resource_alloy: 15
  mass: 300
  canBeLoadAsCargo: true
  buildOnOrbitSpaceModuleAllow: false
  spaceModuleType: None
  typeSubObjectInfo: None
  isLockedCreate: false
  isSpaceConstructionOnOrbit: false
  facilityOrModuleToInstall: build_datacenter_orbit
'''

# ---------- facilities.yaml ----------
out = io.StringIO()
out.write('''# Realistic Economy (Teddit data) - facility & module recipes
#
# Generated: each facility keeps roughly its vanilla construction mass (provisions such as supplies and
# fuel such as helium-3 are no longer counted as building materials), but the mix of materials follows a
# realistic template for its type. Exceptions:
#   - space modules (anything with a cargo "mass"): recipe = 2x the module's mass (1.5x for station
#     modules), the typical buy-to-fly ratio of aerospace hardware. Vanilla often asked 10-50x.
#   - launch pad: 400 t instead of 120 t.
#   - Construction Equipment: cargo mass 50 t instead of 5 t (the plant of a 30-person site crew), so 100 t.
# Money: the Realistic Economy plugin adds a money cost so the total build cost stays MoneyScale x the
# vanilla cost; cheaper materials therefore mean more of the price is labour and equipment.
# Workers: needWorkersToWork is the realistic on-site staff at the game's output, with remote operation
# from Earth (WORKERS table in tools/gen_recipes.py; reasoning in the README). Facilities without the
# line keep their vanilla value.
# Test/placeholder entries are left alone.
''')
by_tpl = {}
for r in rows:
    if r[6] in (None, 'UNMAPPED'): continue
    by_tpl.setdefault(r[6], []).append(r)
patched = 0
staffed = set()
timed = set()
for tpl in sorted(by_tpl):
    out.write('\n# ---- %s: %s\n' % (tpl, DESC[tpl]))
    for fid, name, kind, res, mass, vval, _ in by_tpl[tpl]:
        construct = sum(v for k, v in res.items() if k not in NON_MATERIAL)
        if fid in MASS: mass = float(MASS[fid][0])
        if fid == 'build_launch_pad': total = 400.0
        elif mass:
            total = mass * (1.5 if fid.startswith('module_station_') else 2.0)
        else: total = construct
        if total <= 0: continue
        recipe = {}
        for k, f in T[tpl].items():
            a = rnd(total * f)
            if a > 0: recipe[k] = a
        old = ' '.join('%s %g' % (k, v) for k, v in res.items()) or 'nothing'
        out.write('%s:%s# %s. was: %s\n' % (fid, ' ' * max(1, 34 - len(fid)), name.title(), old))
        if fid in WORKERS:
            out.write('  needWorkersToWork: %-6d # vanilla %d\n' % (WORKERS[fid], VANILLA_WORKERS[fid]))
            staffed.add(fid)
        if fid in BUILD_DAYS:
            out.write('  timeToBuildInDays: %-9d # vanilla %g. %s\n' % (BUILD_DAYS[fid][0], VANILLA_DAYS[fid], BUILD_DAYS[fid][1]))
            timed.add(fid)
        if fid in MASS:
            out.write('  mass: %-19g # vanilla %g\n' % MASS[fid])
        out.write('  buildResources:\n')
        for k, a in sorted(recipe.items(), key=lambda kv: -kv[1]):
            out.write('    id_resource_%s: %s\n' % (k, a))
        patched += 1
missing = sorted(set(WORKERS) - staffed)
if missing: raise SystemExit('WORKERS entries without a facility block: %s' % missing)
missing = sorted(set(BUILD_DAYS) - timed)
if missing: raise SystemExit('BUILD_DAYS entries without a facility block: %s' % missing)
out.write(EXTRA)
io.open(os.path.join(OUT_TEDDIT, 'facilities.yaml'), 'w', encoding='utf-8', newline='\n').write(out.getvalue())

# ---------- resources.yaml ----------
r = io.StringIO()
r.write('''# Realistic Economy (Teddit data) - resource prices
#
# Market base prices set to real-world values (USD per tonne, ~2020). Vanilla prices were 3-150x
# below reality (fuel $70, metal $200, uranium $1,000...). Humans are priced by the Realistic Economy
# plugin (MoneyScale x vanilla), energy is left alone (its units are unclear).
''')
for k, p, why in REAL_PRICES:
    r.write('\nid_resource_%s:%s# vanilla %g. %s\n  marketClearingPriceBase: %s\n' % (k, ' ' * max(1, 16 - len(k)), VANILLA_PRICES[k], why, p))
io.open(os.path.join(OUT_TEDDIT, 'resources.yaml'), 'w', encoding='utf-8', newline='\n').write(r.getvalue())

# ---------- vanilla build values for the economy plugin ----------
vals = {}
for fid, name, kind, res, mass, vval, tpl in rows:
    if vval < 1e10: vals[fid] = vval
def recipes(path):
    t = io.open(os.path.join(DUMP, path), encoding='utf-8').read()
    d = {}
    for b in re.split(r'\n(?=\S)', t):
        m = re.match(r'(\S+):\n', b)
        if not m: continue
        br = re.search(r'\n  buildResources:\n((?:    \S+: \S+\n)+)', b + '\n')
        res = dict((k.replace('id_resource_', ''), float(v)) for k, v in re.findall(r'    (\S+): (\S+)', br.group(1))) if br else {}
        d[m.group(1)] = sum(VANILLA_PRICES.get(k, 0) * v for k, v in res.items())
    return d
for k, v in recipes('spacecraft.yaml').items():
    if v < 1e10: vals[k] = v
vals['id_Spacecraft_InterstellarShip'] = vals.get('id_Spacecraft_InterstellarShip', 0) + 1500
vals['spacecraft_chem_mid'] = 12000.0   # Centaur: never buildable in vanilla; assigned between Iris (6k) and Stratos (84k)
# Ships added by Realistic Spacecraft (spacecraft.yaml): no vanilla value, assigned on the same scale (x2000 = reference price).
vals['spacecraft_chem_crewcapsule'] = 20000.0   # Hestia crew capsule: $40M (Soyuz class)
vals['spacecraft_chem_lander'] = 18000.0        # Perseus robotic lander: $36M (hydrolox transfer stage + aeroshell lander)
vals['spacecraft_chem_heavylander'] = 60000.0   # Artemis crewed lunar lander: $120M
# Ship variants (Realistic Holds; values from tools/ship_variants.py): the base ship's value x the dry-mass ratio.
vals['spacecraft_chem_heavylander_tanker'] = 49349.1
vals['spacecraft_chem_heavylander_freighter'] = 54674.6
vals['spacecraft_chem_mid_liner'] = 21677.4
vals['spacecraft_chem_mid_tanker'] = 12000.0
vals['spacecraft_chem_mid2_tanker'] = 25250.0
vals['spacecraft_chem_large_liner'] = 106567.2
vals['spacecraft_chem_large_tanker'] = 76477.6
vals['spacecraft_chem_large_freighter'] = 85253.7
vals['spacecraft_chem_large_bulker'] = 75850.7
vals['spacecraft_electric_small_liner'] = 171223.8
vals['spacecraft_electric_small_tanker'] = 143790.1
vals['spacecraft_electric_small_freighter'] = 154196.0
vals['spacecraft_electric_small_bulker'] = 142844.1
vals['spacecraft_electric_mid_liner'] = 251000.0
vals['spacecraft_electric_mid_tanker'] = 155000.0
vals['spacecraft_electric_mid_freighter'] = 177000.0
vals['spacecraft_electric_mid_bulker'] = 153000.0
vals['spacecraft_nuke_small_liner'] = 166483.9
vals['spacecraft_nuke_small_tanker'] = 95193.5
vals['spacecraft_nuke_small_freighter'] = 110290.3
vals['spacecraft_nuke_small_bulker'] = 93935.5
vals['spacecraft_nuke_mid_liner'] = 346687.5
vals['spacecraft_nuke_mid_tanker'] = 138854.2
vals['spacecraft_nuke_mid_freighter'] = 185437.5
vals['spacecraft_nuke_mid_bulker'] = 137062.5
vals['spacecraft_nuke_large_liner'] = 1090682.2
vals['spacecraft_nuke_large_tanker'] = 406239.6
vals['spacecraft_nuke_large_freighter'] = 561148.1
vals['spacecraft_nuke_large_bulker'] = 402287.9
vals['spacecraft_nuke_nolv_liner'] = 1132849.7
vals['spacecraft_nuke_nolv_tanker'] = 937616.6
vals['spacecraft_nuke_nolv_freighter'] = 981761.7
vals['spacecraft_nuke_nolv_bulker'] = 935751.3
vals['spacecraft_fusion_small_liner'] = 3397610.9
vals['spacecraft_fusion_small_tanker'] = 908561.5
vals['spacecraft_fusion_small_freighter'] = 1479699.0
vals['spacecraft_fusion_small_bulker'] = 896875.8
vals['spacecraft_fusion_mid_liner'] = 12188574.7
vals['spacecraft_fusion_mid_tanker'] = 2125174.3
vals['spacecraft_fusion_mid_freighter'] = 4487044.7
vals['spacecraft_fusion_mid_bulker'] = 2094632.9
vals['spacecraft_fusion_large_liner'] = 31863709.4
vals['spacecraft_fusion_large_tanker'] = 4450622.2
vals['spacecraft_fusion_large_freighter'] = 11006423.1
vals['spacecraft_fusion_large_bulker'] = 4393416.3
for k, v in recipes('launch_vehicles.yaml').items():
    if v < 1e10: vals[k] = v

cs = io.StringIO()
cs.write('// Generated from the vanilla Teddit dumps. Do not edit by hand.\n')
cs.write('using System.Collections.Generic;\n\nnamespace RealisticEconomy\n{\n    internal static class Vanilla\n    {\n')
cs.write('        // Vanilla market base prices (USD/t).\n        internal static readonly Dictionary<string, double> Prices = new Dictionary<string, double>\n        {\n')
for k, v in sorted(VANILLA_PRICES.items()):
    cs.write('            { "id_resource_%s", %r },\n' % (k, float(v)))
cs.write('        };\n\n')
cs.write('        // Vanilla build value (materials at vanilla prices + vanilla money cost) per facility, spacecraft, rocket.\n')
cs.write('        internal static readonly Dictionary<string, double> BuildValues = new Dictionary<string, double>\n        {\n')
for k, v in sorted(vals.items()):
    cs.write('            { "%s", %r },\n' % (k, float(v)))
cs.write('        };\n    }\n}\n')
io.open(OUT_CS, 'w', encoding='utf-8', newline='\n').write(cs.getvalue())

print('facilities patched:', patched, ' skipped:', sum(1 for r in rows if r[6] is None), ' unmapped:', unmapped)
print('vanilla values:', len(vals))
