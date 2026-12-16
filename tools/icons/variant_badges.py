# Ship variant icons: the base ship's icon with a role badge (POSITION; the first version had it top left, where the
# ships, pointing from bottom-left to top-right, leave the corner empty). The badge is a bare glyph with a dark outline, taken from the game's own
# sprites (the user's choice, "option C"):
#   Liner     = the crew resource's human (solar_expanse_icons_18), in its own colours
#   Tanker    = the fuel resource's drop (solar_expanse_icons_5), in its own colours
#   Bulker    = the metal resource's ingot (solar_expanse_icons_1), in its own colours
#   Freighter = the cube of the "Cargo Capacity" row in ship tooltips (capacity), white as in the game (the user
#               chose white over green and cyan, 2026-12-13; add colours to CUBE_COLOURS to compare again)
# The Mixed variant keeps the plain icon.
#   python variant_badges.py   writes out/variant_<ship>_<role>.png and boards/variants_<colour>.png,
#                              boards/variants_cargo_colours.png (with several colours, Freighter files get
#                              a _<colour> suffix)
# Sprites come from vanilla/ (extract.py: solar_expanse_icons_18, solar_expanse_icons_5, solar_expanse_icons_1, capacity and the ship
# icons) and from the mods' icons/ folders for our own ships.
from PIL import Image, ImageDraw, ImageFilter
import os

HERE = os.path.dirname(os.path.abspath(__file__))
V = os.path.join(HERE, 'vanilla')
RS = os.path.join(HERE, '..', '..', 'plugins', 'ZZZ_RealisticSpacecraft', 'icons')
OUT = os.path.join(HERE, 'out'); BOARDS = os.path.join(HERE, 'boards')
SIZE = 128
GLYPH_BOX = 36      # badge glyph size in a 128 px icon (46 until 2026-12-16)
# badge position: 'topleft' (the first version: that corner is empty), 'topmiddle', 'topright', 'middle'
POSITIONS = ['topleft', 'topmiddle', 'topright', 'middle']
POSITION = 'topmiddle'   # the user's choice, 2026-12-16
NAVY = (22, 30, 44)

def vanilla(name):
    for f in os.listdir(V):
        if f.startswith(name + '_') and f[len(name) + 1].isdigit():
            return os.path.join(V, f)
    raise IOError(name)

# ship key, label, icon path, roles (mixed = plain icon)
BIG = ['mixed', 'liner', 'tanker', 'freighter', 'bulker']
SHIPS = [
    ('hestia', 'Hestia', os.path.join(RS, 'hestia.png'), ['liner']),
    ('artemis', 'Artemis', os.path.join(RS, 'artemis.png'), ['liner', 'tanker', 'freighter']),
    ('centaur', 'Centaur', vanilla('centaur'), ['liner', 'tanker', 'freighter']),
    ('selene', 'Selene', vanilla('selene'), ['tanker', 'freighter']),
    ('stratos', 'Stratos', vanilla('starship'), BIG),
    ('hermes', 'Hermes', vanilla('hermes'), BIG),
    ('hecate', 'Hecate', vanilla('hecate'), BIG),
    ('prometheus', 'Prometheus', vanilla('prometheus'), BIG),
    ('hephaistos', 'Hephaistos', vanilla('hephaistos'), BIG),
    ('ariane', 'Ariane', vanilla('ariane'), BIG),
    ('cronos', 'Cronos', vanilla('cronos'), BIG),
    ('nike', 'Nike', vanilla('nike'), BIG),
    ('sirius', 'Sirius', vanilla('sirius'), BIG),
    ('zeus', 'Zeus', vanilla('zeus'), BIG),
]
HUMAN = vanilla('solar_expanse_icons_18')
FUEL = vanilla('solar_expanse_icons_5')
METAL = vanilla('solar_expanse_icons_1')
CUBE = vanilla('capacity')
CUBE_COLOURS = [('white', (240, 240, 240))]   # rejected: ('green', (96, 210, 120)), ('cyan', (70, 200, 230))

def load(path):
    return Image.open(path).convert('RGBA')

def fit(im, box):
    bb = im.getbbox()
    if bb: im = im.crop(bb)
    s = min(box / float(im.width), box / float(im.height))
    return im.resize((max(1, int(round(im.width * s))), max(1, int(round(im.height * s)))), Image.LANCZOS)

def base_icon(path):
    im = load(path)
    canvas = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
    if im.size != (SIZE, SIZE):
        s = min(SIZE / float(im.width), SIZE / float(im.height))
        im = im.resize((int(im.width * s), int(im.height * s)), Image.LANCZOS)
    canvas.alpha_composite(im, ((SIZE - im.width) // 2, (SIZE - im.height) // 2))
    return canvas

def tint(glyph, rgb):
    solid = Image.new('RGBA', glyph.size, rgb + (255,))
    solid.putalpha(glyph.getchannel('A'))
    return solid

def outline(im, px, rgba):
    a = im.getchannel('A').filter(ImageFilter.MaxFilter(px * 2 + 1))
    o = Image.new('RGBA', im.size, rgba); o.putalpha(a)
    o.alpha_composite(im)
    return o

def pad(im, p):
    c = Image.new('RGBA', (im.width + 2 * p, im.height + 2 * p), (0, 0, 0, 0))
    c.alpha_composite(im, (p, p)); return c

def badge(role, cube_rgb):
    if role == 'liner': g = fit(load(HUMAN), GLYPH_BOX)
    elif role == 'tanker': g = fit(load(FUEL), GLYPH_BOX)
    elif role == 'bulker': g = fit(load(METAL), GLYPH_BOX - 8)   # a full square: smaller to weigh as much as the others
    else: g = tint(fit(load(CUBE), GLYPH_BOX - 4), cube_rgb)   # the cube fills its box more than the others
    return outline(pad(g, 4), 3, NAVY + (230,))

def badge_xy(b, position):
    bb = b.getbbox() or (0, 0, b.width, b.height)   # place the visible badge, not its padding
    w = bb[2] - bb[0]; h = bb[3] - bb[1]; m = 1
    x = {'topleft': m, 'topmiddle': (SIZE - w) // 2, 'topright': SIZE - w - m - 3, 'middle': (SIZE - w) // 2}[position]
    y = (SIZE - h) // 2 if position == 'middle' else m
    return x - bb[0], y - bb[1]

def make(ship_path, role, cube_rgb, position=None):
    im = base_icon(ship_path)
    if role == 'mixed': return im
    b = badge(role, cube_rgb)
    shadow = Image.new('RGBA', b.size, (0, 0, 0, 0)); shadow.putalpha(b.getchannel('A').point(lambda v: v * 0.45))
    shadow = shadow.filter(ImageFilter.GaussianBlur(2))
    x, y = badge_xy(b, position or POSITION)
    canvas = Image.new('RGBA', (SIZE + 8, SIZE + 8), (0, 0, 0, 0))   # room for the shadow, cropped below
    canvas.alpha_composite(shadow, (x + 2 + 4, y + 3 + 4)); canvas.alpha_composite(b, (x + 4, y + 4))
    im.alpha_composite(canvas.crop((4, 4, SIZE + 4, SIZE + 4)))
    return im

def cell_draw(bd, dr, im, x, y, label):
    small = 48
    bd.alpha_composite(im.resize((2 * SIZE, 2 * SIZE), Image.LANCZOS), (x, y))
    bd.alpha_composite(im.resize((small, small), Image.LANCZOS), (x + 2 * SIZE - small, y + 2 * SIZE - small + 18))
    dr.text((x, y + 2 * SIZE + 4), label, fill=(200, 200, 200, 255))

def board(colour_name, cube_rgb):
    cell = 2 * SIZE + 24; lab = 26
    W = 150 + len(BIG) * cell; H = 40 + len(SHIPS) * (cell + lab)
    bd = Image.new('RGBA', (W, H), (20, 26, 36, 255)); dr = ImageDraw.Draw(bd)
    dr.text((10, 10), 'Ship variants, badge %s, %d px (each icon at 2x, with a 48 px copy)' % (POSITION, GLYPH_BOX), fill=(235, 235, 235, 255))
    for r, (key, label, path, roles) in enumerate(SHIPS):
        y = 40 + r * (cell + lab)
        dr.text((10, y + cell // 2), label, fill=(235, 235, 235, 255))
        for c, role in enumerate(BIG):
            if role in roles: cell_draw(bd, dr, make(path, role, cube_rgb), 150 + c * cell, y, role.capitalize())
    return bd

def cargo_colours(keys):
    cell = 2 * SIZE + 24; lab = 26
    rows = [s for s in SHIPS if s[0] in keys]
    W = 150 + (2 + len(CUBE_COLOURS)) * cell; H = 40 + len(rows) * (cell + lab)
    bd = Image.new('RGBA', (W, H), (20, 26, 36, 255)); dr = ImageDraw.Draw(bd)
    dr.text((10, 10), 'Liner and Tanker for reference, then the Freighter cube in each colour', fill=(235, 235, 235, 255))
    for r, (key, label, path, roles) in enumerate(rows):
        y = 40 + r * (cell + lab)
        dr.text((10, y + cell // 2), label, fill=(235, 235, 235, 255))
        x = 150
        for role in ('liner', 'tanker'):
            if role in roles: cell_draw(bd, dr, make(path, role, None), x, y, role.capitalize())
            x += cell
        for name, rgb in CUBE_COLOURS:
            cell_draw(bd, dr, make(path, 'freighter', rgb), x, y, 'Freighter, ' + name); x += cell
    return bd

def positions_board(rows):
    # one row per (ship, role), one column per position
    cell = 2 * SIZE + 24; lab = 26
    W = 220 + len(POSITIONS) * cell; H = 40 + len(rows) * (cell + lab)
    bd = Image.new('RGBA', (W, H), (20, 26, 36, 255)); dr = ImageDraw.Draw(bd)
    dr.text((10, 10), 'Badge positions, %d px badge (each icon at 2x, with a 48 px copy)' % GLYPH_BOX, fill=(235, 235, 235, 255))
    ships = dict((k, (l, p)) for k, l, p, r in SHIPS)
    for r, (key, role) in enumerate(rows):
        label, path = ships[key]; y = 40 + r * (cell + lab)
        dr.text((10, y + cell // 2), '%s %s' % (label, role.capitalize()), fill=(235, 235, 235, 255))
        for c, pos in enumerate(POSITIONS):
            cell_draw(bd, dr, make(path, role, CUBE_COLOURS[0][1], pos), 220 + c * cell, y, pos)
    return bd

def write_all(out):
    os.makedirs(out, exist_ok=True)
    n = 0
    for key, label, path, roles in SHIPS:
        for role in roles:
            if role in ('liner', 'tanker', 'bulker'):
                make(path, role, None).save(os.path.join(out, 'variant_%s_%s.png' % (key, role))); n += 1
            elif role == 'freighter':
                for name, rgb in CUBE_COLOURS:
                    suffix = '' if len(CUBE_COLOURS) == 1 else '_' + name
                    make(path, role, rgb).save(os.path.join(out, 'variant_%s_freighter%s.png' % (key, suffix))); n += 1
    return n

if __name__ == '__main__':
    #   python variant_badges.py              icons at POSITION in out/, boards as before
    #   python variant_badges.py <position>   icons in out/variants_<position>/, board boards/variants_<position>.png
    #   python variant_badges.py positions    boards/variants_positions.png: every position side by side
    import sys
    os.makedirs(OUT, exist_ok=True); os.makedirs(BOARDS, exist_ok=True)
    arg = sys.argv[1] if len(sys.argv) > 1 else None
    if arg == 'positions':
        positions_board([('hestia', 'liner'), ('artemis', 'tanker'), ('centaur', 'freighter'), ('stratos', 'bulker'),
                         ('hecate', 'liner'), ('zeus', 'freighter')]).save(os.path.join(BOARDS, 'variants_positions.png'))
        print('positions board')
    elif arg:
        if arg not in POSITIONS: raise SystemExit('position: ' + ', '.join(POSITIONS))
        POSITION = arg
        n = write_all(os.path.join(OUT, 'variants_' + arg))
        board(*CUBE_COLOURS[0]).save(os.path.join(BOARDS, 'variants_%s.png' % arg))
        print('%d icons at %s, 1 board' % (n, arg))
    else:
        n = write_all(OUT)
        for name, rgb in CUBE_COLOURS:
            board(name, rgb).save(os.path.join(BOARDS, 'variants_%s.png' % name))
        cargo_colours(['hestia', 'artemis', 'stratos', 'hecate', 'zeus']).save(os.path.join(BOARDS, 'variants_cargo_colours.png'))
        print('%d icons, %d boards' % (n, len(CUBE_COLOURS) + 1))
