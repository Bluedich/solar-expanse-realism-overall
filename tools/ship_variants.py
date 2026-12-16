# Ship variants: seats, holds per class, life-support tank, dry mass, price and recipe of every ship variant.
#
# Realistic Holds (plugins/RealisticHolds) splits a ship's payload into crew seats and liquid / bulk / cargo holds
# and adds Liner, Tanker, Freighter, Bulker and Mixed variants. Each hold is a ceiling for its class; the ship's
# cargoCapacity (the game's own limit, shown as "Total payload") caps everything aboard together. This script holds the rules (plugins/RealisticHolds/README.md, "Variants") and writes:
#   plugins/RealisticHolds/spacecraft.yaml      the vanilla ships and their variants at vanilla scale (generated)
#   plugins/ZZZ_RealisticSpacecraft/spacecraft.yaml  its generated section (between the markers): the new variants of
#                                               Hestia, Artemis, Centaur and of the vanilla ships at realism scale
#   stdout                                      the [Ships] Holds tables (plugin default and realism cfg), the
#                                               values of the existing ship IDs (edit them by hand in Realistic
#                                               Spacecraft's spacecraft.yaml), the README tables and the economy lines
#
# Run: python tools/ship_variants.py
import io, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
P = 2.0 / 3.0
UNITS_PER_DAY = 0.2          # life-support units one person uses a day aboard (vanilla and realism alike)

def crew_quarters(n, long_trip):
    if not n: return 0.0
    return 9 + 1.5 * n if long_trip else 1 + 1.0 * n
def liquid_tanks(l): return 0.30 * l ** P if l else 0.0
def bulk_bay(b): return 0.24 * b ** P if b else 0.0
def cargo_bay(c, pressurised=False): return (0.68 if pressurised else 0.30) * c ** P if c else 0.0
def supply_stores(s): return 0.30 * s ** P if s else 0.0

# Payload of each variant in units of the base ship's payload (the user's study, 2026-12-14: an existing design
# adapted without a full redesign, delta-v disregarded; the structure is the limit). Bulker 1.5-2x (compact, near the
# thrust axis), Tanker (water, oxygen) 1.3-1.5x, Freighter (boxed goods) 0.8-1x (length), Liner 0.5-0.8x (volume
# and power). The unreinforced structure carries 1x: the total payload of the Liner, Freighter and Mixed.
RATIO = dict(bulker=1.75, tanker=1.4, freighter=0.9, liner=0.65, structure=1.0)
LINER_ROOM = 0.9         # the Liner's cargo hold: its habitat volume as boxed cargo (same as the Freighter's), so cargo
                         # can take the crew's place entirely; the crew quarters stay in its dry mass
# The Liner's habitat is pressurised volume: its shell weighs as a pressurised bay of that cargo (0.68 x C^(2/3), the
# Hestia cabin's rule, Cargo Dragon / Progress), on top of the crew outfitting (balance pass, 2026-12-16: without it the
# Liner was barely heavier than the Freighter and beat it outright on small ships, e.g. Hermes 168 t vs 163 t).
FREIGHTER_SEATS = 0.25   # a Freighter's seats, as a share of its Liner's (few facilities on board)
MIXED_SEATS = 0.1        # Mixed: a tenth of the Liner's seats, 30 % of the payload in tanks, a cargo hold of 60 %
MIXED_LIQUID, MIXED_ROOM = 0.3, 0.6
PAYLOAD_PER_SEAT = 1.0   # t of the total payload a crew member reserves in the planner, space cargo cannot use
                         # (Realistic Holds [Crew] PayloadPerSeat); not mass: a person weighs 0.1 t with Realistic Spacecraft

# Two scales. Vanilla: 1 t per person, 0.714 kg of supplies a day aboard. Realism (Realistic Spacecraft [Crew]):
# 0.1 t per person, 16 kg a day.
SCALES = {
    'vanilla': dict(crew_mass=1.0, supply_t=0.000714),
    'realism': dict(crew_mass=0.1, supply_t=0.016),
}

# Big ships: id, name, icon key, trip days, engine flags (copied from the dump), vanilla and realism base values.
# v / r = dry t, propellant t, payload t, exhaust km/s, thrust N. bv = vanilla build value (RealisticEconomy
# VanillaValues.BuildValues). days = build days (RealisticEconomy [Production] ShipBuildDays; Stratos 180).
BIG = [
    dict(id='spacecraft_chem_large', name='STRATOS', key='stratos', trip=180, days=180, bv=84000.0,
         v=(40, 1000, 100, 3.7, 4.8e6), r=(120, 1200, 150, 3.65, 1.47e7)),
    dict(id='spacecraft_electric_small', name='HERMES', key='hermes', trip=270, days=450, bv=153250.0,
         v=(55, 300, 300, 20, 160), r=(150, 100, 100, 30, 160)),
    dict(id='spacecraft_electric_mid', name='HECATE', key='hecate', trip=365, days=365, bv=170000.0,
         v=(30, 180, 500, 60, 240), r=(150, 180, 500, 50, 240)),
    dict(id='spacecraft_nuke_small', name='PROMETHEUS', key='prometheus', trip=270, days=365, bv=104000.0,
         v=(50, 1000, 800, 10, 1e6), r=(220, 1000, 800, 9, 1e6)),
    dict(id='spacecraft_nuke_mid', name='HEPHAISTOS', key='hephaistos', trip=120, days=450, bv=161250.0,
         v=(100, 1000, 1500, 30, 850000), r=(300, 1000, 1500, 20, 850000)),
    dict(id='spacecraft_nuke_large', name='ARIANE', key='ariane', trip=90, days=540, bv=475000.0,
         v=(200, 1500, 2500, 100, 1e6), r=(500, 1500, 2500, 100, 1e6)),
    dict(id='spacecraft_nuke_nolv', name='CRONOS', key='cronos', trip=120, days=720, bv=960000.0,
         v=(700, 1400, 1000, 40, 4.2e7), r=(1500, 1400, 1000, 40, 4.2e7)),
    dict(id='spacecraft_fusion_small', name='NIKE', key='nike', trip=90, days=540, bv=1152500.0,
         v=(400, 5000, 5000, 1000, 6e6), r=(600, 5000, 5000, 500, 6e6)),
    dict(id='spacecraft_fusion_mid', name='SIRIUS', key='sirius', trip=60, days=630, bv=3102500.0,
         v=(500, 3000, 10000, 2400, 9.8e6), r=(800, 3000, 10000, 1500, 9.8e6)),
    dict(id='spacecraft_fusion_large', name='ZEUS', key='zeus', trip=30, days=720, bv=7125000.0,
         v=(1000, 5000, 20000, 11000, 4e7), r=(1500, 5000, 20000, 11000, 4e7)),
]

# Flags copied from the Teddit dump for every variant of a ship (they do not change between variants).
FLAGS = {
    'spacecraft_chem_large': dict(engineType='chemical', fuelType='id_resource_fuel', orbitSC='false', needLaunchVehicleToGoToMoon='false', reusability=1, constanceAcceleration='false', availableDeltaV=100, maxPayload=1000),
    'spacecraft_electric_small': dict(engineType='electric', fuelType='id_resource_noblegas', orbitSC='true', needLaunchVehicleToGoToMoon='true', reusability=1, constanceAcceleration='false', availableDeltaV=100),
    'spacecraft_electric_mid': dict(engineType='electric', fuelType='id_resource_noblegas', orbitSC='true', needLaunchVehicleToGoToMoon='true', reusability=1, constanceAcceleration='false', availableDeltaV=100),
    'spacecraft_nuke_small': dict(engineType='nuclear', fuelType='id_resource_hydrogen', orbitSC='true', needLaunchVehicleToGoToMoon='false', reusability=1, constanceAcceleration='false', availableDeltaV=100),
    'spacecraft_nuke_mid': dict(engineType='nuclear', fuelType='id_resource_hydrogen', orbitSC='true', needLaunchVehicleToGoToMoon='false', reusability=1, constanceAcceleration='false', availableDeltaV=100),
    'spacecraft_nuke_large': dict(engineType='nuclear', fuelType='id_resource_hydrogen', orbitSC='true', needLaunchVehicleToGoToMoon='false', reusability=1, constanceAcceleration='true', availableDeltaV=100),
    'spacecraft_nuke_nolv': dict(engineType='nuclear', fuelType='id_resource_hydrogen', orbitSC='false', needLaunchVehicleToGoToMoon='false', reusability=1, constanceAcceleration='false', availableDeltaV=100),
    'spacecraft_fusion_small': dict(engineType='fusion', fuelType='id_resource_hydrogen', orbitSC='true', needLaunchVehicleToGoToMoon='false', reusability=1, constanceAcceleration='true', availableDeltaV=500),
    'spacecraft_fusion_mid': dict(engineType='fusion', fuelType='id_resource_hydrogen', orbitSC='true', needLaunchVehicleToGoToMoon='false', reusability=1, constanceAcceleration='true', availableDeltaV=100),
    'spacecraft_fusion_large': dict(engineType='fusion', fuelType='id_resource_hydrogen', orbitSC='true', needLaunchVehicleToGoToMoon='false', reusability=1, constanceAcceleration='true', availableDeltaV=100),
    'spacecraft_chem_mid2': dict(engineType='electric', fuelType='id_resource_noblegas', orbitSC='false', needLaunchVehicleToGoToMoon='true', reusability=1, constanceAcceleration='false', availableDeltaV=100),
    'spacecraft_chem_mid': dict(engineType='chemical', fuelType='id_resource_fuel', orbitSC='false', needLaunchVehicleToGoToMoon='true', reusability=0.9, constanceAcceleration='false', availableDeltaV=100),
    'spacecraft_chem_crewcapsule': dict(engineType='chemical', fuelType='id_resource_fuel', orbitSC='false', needLaunchVehicleToGoToMoon='true', reusability=0.5, constanceAcceleration='false', availableDeltaV=100),
    'spacecraft_chem_heavylander': dict(engineType='chemical', fuelType='id_resource_fuel', orbitSC='false', needLaunchVehicleToGoToMoon='true', reusability=0.9, constanceAcceleration='false', availableDeltaV=100),
}

# Realism recipes of the base ships (RealisticEconomy [Recipes] for hull ships, Realistic Spacecraft spacecraft.yaml
# for the others), before BuildMaterialScale.
RECIPES = {
    'spacecraft_chem_large': dict(steel=220, alloy=20, glass=15, chips=5, raremetal=5, plastic=5),
    'spacecraft_chem_mid2': dict(metal=5, silicon=2, glass=1, chips=1, raremetal=1, plastic=1),
    'spacecraft_electric_small': dict(metal=120, steel=40, alloy=30, plastic=20, chips=10, raremetal=10, uran=5, glass=5),
    'spacecraft_electric_mid': dict(metal=100, steel=60, alloy=40, raremetal=15, chips=10, plastic=10, uran=8),
    'spacecraft_nuke_small': dict(metal=250, steel=50, alloy=40, plastic=30, chips=10, uran=5, glass=5),
    'spacecraft_nuke_mid': dict(metal=300, steel=80, alloy=80, plastic=40, raremetal=20, uran=15, chips=15, glass=10),
    'spacecraft_nuke_large': dict(metal=400, steel=200, alloy=150, plastic=50, raremetal=40, uran=40, chips=20),
    'spacecraft_nuke_nolv': dict(steel=1800, metal=600, alloy=300, plastic=100, uran=100, raremetal=50, chips=30),
    'spacecraft_fusion_small': dict(metal=500, alloy=300, steel=200, raremetal=150, plastic=60, chips=40, glass=20),
    'spacecraft_fusion_mid': dict(metal=700, alloy=400, steel=250, raremetal=200, plastic=80, chips=50, glass=20),
    'spacecraft_fusion_large': dict(metal=1200, alloy=800, steel=500, raremetal=400, plastic=150, chips=100, glass=50),
    'spacecraft_chem_mid': dict(steel=3.5, alloy=0.6, plastic=0.3, chips=0.2),
    'spacecraft_chem_crewcapsule': dict(metal=3.5, alloy=1, plastic=1, chips=0.4, glass=0.1),
    'spacecraft_chem_heavylander': dict(metal=14, alloy=3.5, plastic=2.5, chips=1.5, glass=0.5),
}

BEGIN = '# >>> GENERATED by tools/ship_variants.py: the new variants. Do not edit between these markers.'
END = '# <<< END GENERATED'
GEN_NOTE = ('# Realism values of the variants Realistic Holds adds to the vanilla ships (they override its vanilla-scale\n'
            '# entries) and the variants of this mod\'s own ships. A variant is unlocked with its base ship and flies on its\n'
            '# engine (Realistic Holds). Money: Realistic Economy (VanillaValues.BuildValues).\n\n')
RS_ONLY = ('spacecraft_chem_crewcapsule', 'spacecraft_chem_heavylander',
           'spacecraft_chem_heavylander_tanker', 'spacecraft_chem_heavylander_freighter', 'spacecraft_chem_mid',
           'spacecraft_chem_mid_liner', 'spacecraft_chem_mid_tanker')

ROLE_NAME = dict(liner='LINER', tanker='TANKER', freighter='FREIGHTER', bulker='BULKER', mixed='')
# Ships whose crew and cargo variants are called Crew and Cargo (the user's request, 2026-12-15).
CREW_CARGO = ('centaur', 'stratos')
def role_name(key, role):
    if key in CREW_CARGO and role in ('liner', 'freighter'): return 'CREW' if role == 'liner' else 'CARGO'
    return ROLE_NAME[role]
ROLES = ('mixed', 'liner', 'tanker', 'freighter', 'bulker')

def V(seats=0, liquid=0, bulk=0, cargo=0, room=0, seat_room=0.0, tank=0.0, dry=0.0, cap=None):
    """One variant. Each hold is a ceiling for its class; cap = cargoCapacity, the game's total payload (crew mass, liquids,
    bulk and cargo together). room / seat_room only size the dry mass of small ships (the bay the seats sit in)."""
    if cap is None: cap = liquid + max(bulk, cargo)
    return dict(seats=seats, liquid=liquid, bulk=bulk, cargo=cargo, room=room, seat_room=seat_room, tank=tank, dry=dry, payload=cap)

def r1(x): return round(x, 1)
def rdry(x): return round(x) if x >= 100 else round(x, 1)

def size_big(ship, scale):
    sc = SCALES[scale]
    cm, st = sc['crew_mass'], sc['supply_t']
    dry0, fuel, T, ve, thrust = ship['v' if scale == 'vanilla' else 'r']
    D = ship['trip']
    base = dry0 - cargo_bay(T)                 # the structure without the bay its general hold implied
    cap = int(round(RATIO['structure'] * T))
    out = {}
    L = int(round(RATIO['tanker'] * T))
    out['tanker'] = V(liquid=L, dry=base + liquid_tanks(L))
    B = int(round(RATIO['bulker'] * T))
    out['bulker'] = V(bulk=B, dry=base + bulk_bay(B))
    # Liner: the most seats whose crew, quarters, supplies and their stores weigh no more than RATIO['liner'] x payload.
    best = None
    for n in range(1, 200000):
        S = n * D * st
        if crew_quarters(n, True) + supply_stores(S) + S + cm * n > RATIO['liner'] * T: break
        best = (n, S)
    n, S = best
    R = int(round(LINER_ROOM * T))
    out['liner'] = V(seats=n, bulk=cap, cargo=R, tank=n * D * UNITS_PER_DAY,
                     dry=base + cargo_bay(R, pressurised=True) + crew_quarters(n, True) + supply_stores(S), cap=cap)
    C = int(round(RATIO['freighter'] * T))
    nf = int(n * FREIGHTER_SEATS); SF = nf * D * st
    out['freighter'] = V(seats=nf, bulk=cap, cargo=C, tank=nf * D * UNITS_PER_DAY,
                         dry=base + cargo_bay(C) + crew_quarters(nf, True) + supply_stores(SF), cap=cap)
    ms = max(1, int(round(n * MIXED_SEATS))); MS = ms * D * st
    ml = int(round(MIXED_LIQUID * T)); mr = int(round(MIXED_ROOM * T))
    out['mixed'] = V(seats=ms, liquid=ml, bulk=cap - ml, cargo=mr, tank=ms * D * UNITS_PER_DAY,
                     dry=base + crew_quarters(ms, True) + liquid_tanks(ml) + cargo_bay(mr) + supply_stores(MS), cap=cap)
    for v in out.values():
        v['fuel'] = fuel; v['ve'] = ve; v['thrust'] = thrust
        v['dry'] = rdry(v['dry'])
    return out

# Small ships: holds fixed by hand (whole tonnes; plugins/RealisticHolds/README.md), dry mass from the rules.
# A role: (seats, liquid, bulk, cargo, room, pressurised). room > 0 = one bay of that many tonnes of cargo that also
# takes the bulk (no bulk equipment of its own) and, in a Liner, the cabin (bay = room - seats x seat room); the total
# payload is then liquid + max(bulk, cargo).
def small(base, fuel, ve, thrust, roles, scale, seat_room, trip=30):
    sc = SCALES[scale]
    out = {}
    for role, (seats, liquid, bulk, cargo, room, pressurised) in roles.items():
        S = seats * trip * sc['supply_t']
        bay = cargo if not room else (room - seats * seat_room if role == 'liner' else room)
        bulk_equipment = bulk_bay(bulk) if not room else 0.0   # bulk rides in the cargo bay
        dry = base + crew_quarters(seats, False) + liquid_tanks(liquid) + bulk_equipment + cargo_bay(bay, pressurised) + supply_stores(S)
        v = V(seats=seats, liquid=liquid, bulk=bulk, cargo=cargo, room=room, seat_room=seat_room if room and seats else 0.0,
              tank=seats * trip * UNITS_PER_DAY, dry=r1(dry))
        if not room: v['payload'] = round(PAYLOAD_PER_SEAT * seats + liquid + bulk + cargo, 1)
        elif role == 'liner' and seats:   # the full crew keeps the cargo it had beside it: the bay minus the cabin
            v['payload'] = liquid + max(bulk, cargo, room - seats * seat_room + seats * PAYLOAD_PER_SEAT)
        v.update(fuel=fuel, ve=ve, thrust=thrust)
        out[role] = v
    return out

SELENE_ROLES = dict(freighter=(0, 0, 5, 5, 5, False), tanker=(0, 5, 0, 0, 0, False))
SMALL_REALISM = [
    # id, name, key, existing role, base dry, fuel, ve, thrust, build days, bv, seat room (t of cargo a seat takes), roles
    ('spacecraft_chem_crewcapsule', 'HESTIA', 'hestia', 'liner', 3, 1.4, 3.1, 26700, 180, 20000.0, 0.25,
     dict(liner=(4, 0, 1, 1, 1, True))),   # no Freighter (the user's decision, 2026-12-15)
    ('spacecraft_chem_heavylander', 'ARTEMIS', 'artemis', 'liner', 11, 29, 4.41, 133000, 360, 60000.0, 0.5,
     dict(liner=(4, 0, 4, 4, 4, False), tanker=(0, 30, 0, 0, 0, False), freighter=(1, 0, 30, 20, 20, False))),
    ('spacecraft_chem_mid', 'CENTAUR', 'centaur', 'freighter', 2.3, 17, 4.41, 101800, 60, 12000.0, 0.5,
     dict(freighter=(0, 0, 4, 4, 4, False), tanker=(0, 4, 0, 0, 0, False), liner=(2, 0, 1, 1, 1, False))),
    ('spacecraft_chem_mid2', 'SELENE', 'selene', 'freighter', 6, 4, 20, 40, 240, 25250.0, 0.0, SELENE_ROLES),
]
SELENE_VANILLA = ('spacecraft_chem_mid2', 'SELENE', 'selene', 'freighter', 2, 10, 20, 40, 240, 25250.0, 0.0, SELENE_ROLES)

def variant_id(base_id, role, existing):
    return base_id if role == existing else base_id + '_' + role

def describe(role, name, trip, v, key=None):
    """One sentence per variant, naming only what it carries."""
    label = {'liner': 'Crew', 'tanker': 'Tanker', 'freighter': 'Cargo' if key in CREW_CARGO else 'Freighter', 'bulker': 'Bulker',
             'mixed': 'Mixed'}[role] + ' variant of ' + name
    parts = []
    if v['seats']: parts.append('%d seats with supplies for %d days' % (v['seats'], trip))
    if v['liquid']: parts.append('%s t of liquids in tanks' % fmt(v['liquid']))
    if v['bulk']: parts.append('%s t of bulk' % fmt(v['bulk']))
    if v['cargo']: parts.append('%s t of cargo (goods and modules)' % fmt(v['cargo']))
    text = '%s: %s.' % (label, ', '.join(parts[:-1]) + (' and ' if len(parts) > 1 else '') + parts[-1])
    if v['payload'] < v['liquid'] + v['bulk'] + v['cargo'] + PAYLOAD_PER_SEAT * v['seats'] - 1e-6:
        text += ' %s t of payload in all%s.' % (fmt(v['payload']), ', %s t of it reserved per crew member' % fmt(PAYLOAD_PER_SEAT) if v['seats'] else '')
    if not v['seats']: text += ' Uncrewed.'
    return text + ' Same engines and propellant tanks as the other %s variants.' % name

def fmt(x):
    if isinstance(x, float) and x.is_integer(): x = int(x)
    return repr(x) if isinstance(x, float) else str(x)

def recipe_scaled(base_id, ratio):
    out = {}
    for k, v in RECIPES[base_id].items():
        x = v * ratio
        out[k] = round(x) if x >= 10 else round(x, 1)
    return out

def all_ships(scale):
    """[(base_id, name, key, existing_role, trip, build days, bv, {role: values})]"""
    ships = []
    smalls = SMALL_REALISM if scale == 'realism' else [SELENE_VANILLA]
    for (sid, name, key, existing, base, fuel, ve, thrust, days, bv, seat_room, roles) in smalls:
        ships.append((sid, name, key, existing, 30, days, bv, small(base, fuel, ve, thrust, roles, scale, seat_room)))
    for s in BIG:
        ships.append((s['id'], s['name'], s['key'], 'mixed', s['trip'], s['days'], s['bv'], size_big(s, scale)))
    return ships

def holds_table(scale):
    parts = []
    for (sid, name, key, existing, trip, days, bv, roles) in all_ships(scale):
        for role in ROLES:
            if role not in roles: continue
            v = roles[role]
            e = '%s: %d/%d/%d/%d' % (variant_id(sid, role, existing), v['seats'], v['liquid'], v['bulk'], v['cargo'])
            parts.append(e)
    return '; '.join(parts)

def variants_map(scale):
    parts = []
    for (sid, name, key, existing, trip, days, bv, roles) in all_ships(scale):
        for role in roles:
            if role != existing: parts.append('%s: %s' % (variant_id(sid, role, existing), sid))
    return ', '.join(parts)

def holds_comment(v):
    seats = ('%d seat%s' % (v['seats'], '' if v['seats'] == 1 else 's')) if v['seats'] else 'uncrewed'
    return 'total payload; %s, holds %d t liquid, %d t bulk, %d t cargo' % (seats, v['liquid'], v['bulk'], v['cargo'])

def yaml_entry(w, vid, sid, name, key, role, existing, trip, days, v, scale, base_dry, bv, icon_dir, new):
    f = FLAGS[sid]
    label = name + (' ' + role_name(key, role) if role != existing and role_name(key, role) else '')
    w('%s:   # %s (%s)\n' % (vid, label, role))
    if new:
        w('  cloneFrom: %s\n' % sid)
        w('  name: %s\n' % label)
    if role != existing or new:
        w('  description: "%s"\n' % describe(role, name.capitalize(), trip, v, key).replace('\\', '\\\\').replace('"', '\\"'))
    if role != 'mixed' and icon_dir:
        w('  icon: %s/variant_%s_%s.png\n' % (icon_dir, key, role))
    if new:
        for k in ('engineType', 'fuelType', 'orbitSC', 'needLaunchVehicleToGoToMoon', 'constanceAcceleration', 'reusability', 'availableDeltaV', 'maxPayload'):
            if k in f: w('  %s: %s\n' % (k, fmt(f[k])))
        w('  isLocked: true             # unlocked with %s (Realistic Holds)\n' % sid)
        w('  canByBuildByUser: true\n')
        w('  constructionEquipmentCountIsRequired: true\n')
        w('  exhaustV: %s\n' % fmt(v['ve']))
        w('  thrust: %s\n' % fmt(float(v['thrust'])))
        w('  timeToBuildInDays: %s\n' % fmt(days))
        w('  maintenanceCostPerDay: 10\n')
    w('  mass: %s\n' % fmt(v['dry']))
    w('  fuelCapacity: %s\n' % fmt(v['fuel']))
    w('  cargoCapacity: %s      # %s\n' % (fmt(v['payload']), holds_comment(v)))
    w('  maxLifeSupport: %s\n' % fmt(round(v['tank'])))
    if new:
        ratio = v['dry'] / base_dry
        if scale == 'vanilla':
            w('  buildCost: %s       # %s vanilla value x %.2f (dry mass)\n' % (fmt(round(bv * ratio)), name.capitalize(), ratio))
        else:
            w('  buildCost: 0               # money: Realistic Economy (VanillaValues.BuildValues)\n')
            w('  buildResources:            # %s x %.2f (dry mass)\n' % (name.capitalize(), ratio))
            for k, x in recipe_scaled(sid, ratio).items():
                w('    id_resource_%s: %s\n' % (k, fmt(x)))
    w('\n')

def main():
    rep = io.StringIO()
    p = lambda *a: rep.write(' '.join(str(x) for x in a) + '\n')

    # ---- Realistic Holds: vanilla scale
    out = io.StringIO(); w = out.write
    w('# Realistic Holds (Teddit data) - the vanilla ships and their variants, at vanilla scale.\n')
    w('# GENERATED by tools/ship_variants.py: edit the script, not this file.\n')
    w('# The existing ship IDs keep their role (big ships = Mixed, Selene = Freighter); the variants are new IDs\n')
    w('# (cloneFrom: model only, every stat set here). cargoCapacity = the total payload (the structure\'s limit on\n')
    w('# crew (1 t each in the planner), liquids, bulk and cargo together; each hold is a ceiling for its class). maxLifeSupport =\n')
    w('# seats x trip days x 0.2 units. A variant is unlocked with its base ship (the plugin), and its exhaust velocity\n')
    w('# and thrust follow the base ship\'s engine with every research bonus. The realism pack (Realistic Spacecraft)\n')
    w('# overrides these values.\n\n')
    for (sid, name, key, existing, trip, days, bv, roles) in all_ships('vanilla'):
        base_dry = roles[existing]['dry']
        for role in ROLES:
            if role not in roles: continue
            vid = variant_id(sid, role, existing)
            yaml_entry(w, vid, sid, name, key, role, existing, trip, days, roles[role], 'vanilla', base_dry, bv, 'icons', vid != sid)
    io.open(os.path.join(ROOT, 'plugins', 'RealisticHolds', 'spacecraft.yaml'), 'w', encoding='utf-8', newline='\n').write(out.getvalue())

    # ---- Realistic Spacecraft: realism scale (new IDs into the generated section; existing IDs printed)
    out = io.StringIO(); w = out.write
    base_lines = io.StringIO()
    econ = []
    for (sid, name, key, existing, trip, days, bv, roles) in all_ships('realism'):
        base_dry = roles[existing]['dry']
        for role in ROLES:
            if role not in roles: continue
            vid = variant_id(sid, role, existing)
            if vid == sid:
                yaml_entry(base_lines.write, vid, sid, name, key, role, existing, trip, days, roles[role], 'realism', base_dry, bv, 'icons', False)
                continue
            # icons: Realistic Spacecraft's own ships only; the vanilla ships' variants have theirs in Realistic Holds
            yaml_entry(w, vid, sid, name, key, role, existing, trip, days, roles[role], 'realism', base_dry, bv,
                       'icons' if sid in RS_ONLY else None, True)
            econ.append((vid, bv * roles[role]['dry'] / base_dry, sid))
    rs = os.path.join(ROOT, 'plugins', 'ZZZ_RealisticSpacecraft', 'spacecraft.yaml')
    text = io.open(rs, encoding='utf-8').read()
    a, b = text.find(BEGIN), text.find(END)
    if a < 0 or b < 0:
        text = text.rstrip('\n') + '\n\n' + BEGIN + '\n' + END + '\n'
        a, b = text.find(BEGIN), text.find(END)
    text = text[:a] + BEGIN + '\n' + GEN_NOTE + out.getvalue() + text[b:]
    io.open(rs, 'w', encoding='utf-8', newline='\n').write(text)

    default = '; '.join([x for x in holds_table('realism').split('; ') if x.split(':')[0] in RS_ONLY] + [holds_table('vanilla')])
    p('## [Ships] Holds, plugin default (Holds.DefaultTable)\n\n' + default + '\n')
    p('## [Ships] Holds, realism pack (config/hugos.solarexpanse.realisticholds.cfg)\n\n' + holds_table('realism') + '\n')
    p('## Existing ship IDs at realism scale (edit by hand in Realistic Spacecraft spacecraft.yaml)\n\n' + base_lines.getvalue())

    for scale in ('realism', 'vanilla'):
        p('\n## %s\n' % scale)
        p('| Ship | Variant | Seats / liquid / bulk / cargo | Tank (units) | Dry (t) | Total payload (t) |')
        p('|---|---|---|---|---|---|')
        for (sid, name, key, existing, trip, days, bv, roles) in all_ships(scale):
            for role in ROLES:
                if role not in roles: continue
                v = roles[role]
                p('| %s | %s%s | %d / %d / %d / %d | %s | %s | %s |' % (name.capitalize(), role.capitalize(), ' (existing ID)' if role == existing else '',
                  v['seats'], v['liquid'], v['bulk'], v['cargo'], format(int(round(v['tank'])), ','), fmt(v['dry']), fmt(v['payload'])))
    p('\n## RealisticEconomy VanillaValues.BuildValues / gen_recipes.py\n')
    for vid, val, sid in econ:
        p("vals['%s'] = %s   # %s x dry-mass ratio" % (vid, repr(round(val, 1)), sid))
    print(rep.getvalue())

if __name__ == '__main__':
    main()
