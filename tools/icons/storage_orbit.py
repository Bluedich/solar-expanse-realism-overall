# Storage icons for orbit: cargo racks (orbital facilities, blue flare) and stowage modules (station
# modules, green flare). Drawn upright on the 512 canvas and finished with angle=0, like the vanilla icons.
# Run from tools/icons: python storage_orbit.py  -> out/<key>_<a|b|c>.png and out/preview_orbit.png
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from iconlib import *

SEAM = (96, 102, 116, 255)
DK = (60, 66, 78, 255)
BOXM = [(0, 0.72), (0.3, 0.95), (1, 0.55)]


# ---------------- helpers ----------------
def truss(ic, p0, p1, width, bays, w=7, col=(205, 208, 214, 255)):
    # open truss between p0 and p1: two chords and zig-zag diagonals
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    L = math.hypot(dx, dy); ux, uy = dx / L, dy / L; nx, ny = -uy, ux
    h = width / 2
    a0 = (p0[0] + nx * h, p0[1] + ny * h); a1 = (p1[0] + nx * h, p1[1] + ny * h)
    b0 = (p0[0] - nx * h, p0[1] - ny * h); b1 = (p1[0] - nx * h, p1[1] - ny * h)
    ic.line([a0, a1], w, col); ic.line([b0, b1], w, col)
    pts = []
    for i in range(bays + 1):
        t = i / bays
        side = h if i % 2 == 0 else -h
        pts.append((p0[0] + dx * t + nx * side, p0[1] + dy * t + ny * side))
    ic.line(pts, max(3, w - 2), col)
    for i in range(bays + 1):
        t = i / bays
        c = (p0[0] + dx * t, p0[1] + dy * t)
        ic.line([(c[0] + nx * h, c[1] + ny * h), (c[0] - nx * h, c[1] - ny * h)], max(3, w - 3), col)


def box(ic, b, axis='x'):
    # cargo container: metal block with a seam frame and a centre rib
    ic.rect(b, 5, BOXM, axis)
    x0, y0, x1, y1 = b
    ic.dark(lambda d, c: d.rounded_rectangle((x0 + 5, y0 + 5, x1 - 5, y1 - 5), 3, outline=c, width=3), SEAM)
    if axis == 'x':
        ic.dark(lambda d, c: d.line(((x0 + x1) / 2, y0 + 5, (x0 + x1) / 2, y1 - 5), fill=c, width=3), SEAM)
    else:
        ic.dark(lambda d, c: d.line((x0 + 5, (y0 + y1) / 2, x1 - 5, (y0 + y1) / 2), fill=c, width=3), SEAM)


def port(ic, c, r, side):
    # docking port seen side-on, sticking out towards `side` ('l', 'r', 'u', 'd'); c = where it meets the body
    x, y = c
    if side in ('l', 'r'):
        s = -1 if side == 'l' else 1
        ic.rect((min(x, x + s * r * 0.5), y - r * 0.75, max(x, x + s * r * 0.5), y + r * 0.75), 2, DARKMETAL, 'y')
        ic.rect((min(x + s * r * 0.5, x + s * r * 0.85), y - r, max(x + s * r * 0.5, x + s * r * 0.85), y + r), 4, METAL, 'y')
    else:
        s = -1 if side == 'u' else 1
        ic.rect((x - r * 0.75, min(y, y + s * r * 0.5), x + r * 0.75, max(y, y + s * r * 0.5)), 2, DARKMETAL, 'x')
        ic.rect((x - r, min(y + s * r * 0.5, y + s * r * 0.85), x + r, max(y + s * r * 0.5, y + s * r * 0.85)), 4, METAL, 'x')


def ring(ic, c, r):
    # docking ring seen face-on
    ic.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r))
    ic.ellipse((c[0] - r * 0.62, c[1] - r * 0.62, c[0] + r * 0.62, c[1] + r * 0.62), DARKMETAL, 'y')


def wing(ic, b, rows, cols):
    ic.panel(b, rows, cols)


def hcyl(ic, b, bands=(), r=None):
    # horizontal pressurised cylinder (shaded top to bottom) with darker hoop seams at x positions
    x0, y0, x1, y1 = b
    ic.rect(b, r if r is not None else (y1 - y0) * 0.22, METAL, 'y')
    for x in bands:
        ic.dark(lambda d, c, x=x: d.line((x, y0 + 3, x, y1 - 3), fill=c, width=5), SEAM)


def vcyl(ic, b, bands=(), r=None):
    x0, y0, x1, y1 = b
    ic.rect(b, r if r is not None else (x1 - x0) * 0.22, METAL, 'x')
    for y in bands:
        ic.dark(lambda d, c, y=y: d.line((x0 + 3, y, x1 - 3, y), fill=c, width=5), SEAM)


def endcap(ic, x, y0, y1, side, depth):
    # domed/conical end of a horizontal cylinder, ending in a hatch ring
    h = y1 - y0; cy = (y0 + y1) / 2; s = -1 if side == 'l' else 1
    ic.poly([(x, y0), (x + s * depth, cy - h * 0.3), (x + s * depth, cy + h * 0.3), (x, y1)], METAL, 'y')
    hx0, hx1 = sorted((x + s * depth, x + s * (depth + 16)))
    ic.rect((hx0, cy - h * 0.34, hx1, cy + h * 0.34), 4, DARKMETAL, 'y')


def grapple(ic, c, s=26):
    # grapple fixture: small square plate with a pin
    ic.rect((c[0] - s / 2, c[1] - s / 2, c[0] + s / 2, c[1] + s / 2), 3, DARKMETAL, 'y')
    ic.line([(c[0], c[1] - s / 2), (c[0], c[1] - s / 2 - s * 0.6)], 6)
    ic.ellipse((c[0] - 6, c[1] - s / 2 - s * 0.6 - 6, c[0] + 6, c[1] - s / 2 - s * 0.6 + 6))


def pallet(ic, b, n, axis='x'):
    # external carrier: a dark plate with n small containers on it
    x0, y0, x1, y1 = b
    if axis == 'x':  # plate along the bottom of b, boxes stand on it
        ic.rect((x0, y1 - 12, x1, y1), 2, DARKMETAL, 'y')
        w = (x1 - x0) / n
        for i in range(n):
            box(ic, (x0 + i * w + 4, y0, x0 + (i + 1) * w - 4, y1 - 14), 'x')
    else:  # plate along the top of b, boxes hang under it
        ic.rect((x0, y0, x1, y0 + 12), 2, DARKMETAL, 'y')
        w = (x1 - x0) / n
        for i in range(n):
            box(ic, (x0 + i * w + 4, y0 + 14, x0 + (i + 1) * w - 4, y1), 'x')


# ---------------- RACK S: Cargo Rack (small orbital kit) ----------------
def rack_s_a():  # square open frame holding four containers, docking port below
    ic = Icon()
    truss(ic, (150, 130), (362, 130), 30, 6)
    truss(ic, (150, 382), (362, 382), 30, 6)
    truss(ic, (135, 115), (135, 397), 30, 8)
    truss(ic, (377, 115), (377, 397), 30, 8)
    for bx in ((170, 165, 250, 251), (262, 165, 342, 251), (170, 261, 250, 347), (262, 261, 342, 347)):
        box(ic, bx)
    port(ic, (256, 397), 44, 'd')
    ic.flare((256, 444), 54, 7)
    return ic


def rack_s_b():  # one short truss beam, three containers on alternate sides, port at the end
    ic = Icon()
    truss(ic, (256, 70), (256, 400), 44, 8)
    box(ic, (150, 90, 230, 190), 'x')
    box(ic, (282, 175, 362, 275), 'x')
    box(ic, (150, 260, 230, 360), 'x')
    port(ic, (256, 400), 40, 'd')
    ic.flare((256, 442), 54, 7)
    return ic


def rack_s_c():  # flat pallet frame with a stack of three containers and a docking adapter on the side
    ic = Icon()
    ic.rect((150, 360, 360, 380), 3, DARKMETAL, 'y')
    truss(ic, (150, 120), (150, 370), 26, 6)
    truss(ic, (360, 120), (360, 370), 26, 6)
    box(ic, (172, 270, 338, 350))
    box(ic, (172, 185, 338, 262))
    box(ic, (200, 112, 310, 177))
    port(ic, (373, 250), 46, 'r')
    ic.flare((420, 250), 54, 7)
    return ic


# ---------------- RACK M: Cargo Hub (medium orbital) ----------------
def rack_m_a():  # long truss, containers above and below, ports on both ends, solar wings on a mast
    ic = Icon()
    truss(ic, (256, 200), (256, 90), 16, 3, 6)
    wing(ic, (60, 40, 236, 110), 2, 5); wing(ic, (276, 40, 452, 110), 2, 5)
    ic.rect((236, 66, 276, 86), 3, DARKMETAL, 'y')
    truss(ic, (90, 300), (422, 300), 40, 10)
    for i in range(4):
        x = 102 + i * 78
        box(ic, (x, 206, x + 70, 276))
        box(ic, (x, 324, x + 70, 394))
    port(ic, (70, 300), 40, 'l'); port(ic, (442, 300), 40, 'r')
    ic.line([(90, 300), (70, 300)], 7); ic.line([(422, 300), (442, 300)], 7)
    ic.flare((478, 300), 48, 7)
    return ic


def rack_m_b():  # cross of four truss arms with containers, a port on each arm, panels in the corners
    ic = Icon()
    for (x0, y0, x1, y1) in ((40, 40, 170, 170), (342, 40, 472, 170), (40, 342, 170, 472), (342, 342, 472, 472)):
        wing(ic, (x0, y0, x1, y1), 3, 3)
    for p in ((256, 80), (256, 432), (80, 256), (432, 256)):
        truss(ic, (256, 256), p, 34, 4)
    for b in ((196, 110, 236, 200), (276, 110, 316, 200), (196, 312, 236, 402), (276, 312, 316, 402),
              (110, 196, 200, 236), (110, 276, 200, 316), (312, 196, 402, 236), (312, 276, 402, 316)):
        box(ic, b, 'x' if b[3] - b[1] > b[2] - b[0] else 'y')
    port(ic, (256, 80), 30, 'u'); port(ic, (256, 432), 30, 'd')
    port(ic, (80, 256), 30, 'l'); port(ic, (432, 256), 30, 'r')
    ring(ic, (256, 256), 40)
    ic.flare((256, 256), 50, 6)
    return ic


def rack_m_c():  # 3x3 rack of containers in a truss frame, wide solar wings, two ports below
    ic = Icon()
    ic.line([(170, 250), (110, 250)], 8); ic.line([(342, 250), (402, 250)], 8)
    wing(ic, (20, 170, 110, 330), 4, 2); wing(ic, (402, 170, 492, 330), 4, 2)
    truss(ic, (160, 120), (352, 120), 22, 6)
    truss(ic, (160, 380), (352, 380), 22, 6)
    truss(ic, (160, 109), (160, 391), 22, 8)
    truss(ic, (352, 109), (352, 391), 22, 8)
    for i in range(3):
        for j in range(3):
            x = 178 + i * 54; y = 138 + j * 77
            box(ic, (x, y, x + 48, y + 69), 'x')
    port(ic, (208, 391), 32, 'd'); port(ic, (304, 391), 32, 'd')
    ic.flare((304, 430), 50, 7)
    return ic


# ---------------- RACK L: Freight Terminal (large orbital) ----------------
def rack_l_a():  # big ring of container racks on spokes around a docking hub, two big solar wings
    ic = Icon()
    c = (256, 256); R = 150
    ic.line([(256 - R - 30, 256), (30, 256)], 10); ic.line([(256 + R + 30, 256), (482, 256)], 10)
    wing(ic, (4, 140, 76, 372), 6, 2); wing(ic, (436, 140, 508, 372), 6, 2)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        truss(ic, c, (c[0] + R * math.cos(a), c[1] + R * math.sin(a)), 18, 4, 6)
    d = ImageDraw.Draw(ic.base)
    d.ellipse((c[0] - R, c[1] - R, c[0] + R, c[1] + R), outline=(205, 208, 214, 255), width=14)
    for k in range(12):
        a = k * math.pi / 6
        x, y = c[0] + R * math.cos(a), c[1] + R * math.sin(a)
        s = 26
        pts = []
        for (u, v) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            # boxes oriented along the ring
            px = u * s * 0.75; py = v * s
            pts.append((x + px * math.cos(a) - py * math.sin(a), y + px * math.sin(a) + py * math.cos(a)))
        ic.poly(pts, BOXM, 'x')
        ic.dark(lambda dd, col, pts=pts: dd.polygon(pts, outline=col, width=3), SEAM)
    ring(ic, c, 52)
    ic.flare(c, 56, 7)
    return ic


def rack_l_b():  # long spine truss lined with container racks, a robot arm moving a container, big solar wings
    ic = Icon()
    truss(ic, (60, 256), (452, 256), 46, 14)
    for x in (60, 452):
        ic.line([(x, 220), (x, 60)], 8); ic.line([(x, 292), (x, 452)], 8)
    wing(ic, (20, 40, 100, 210), 4, 2); wing(ic, (20, 302, 100, 472), 4, 2)
    wing(ic, (412, 40, 492, 210), 4, 2); wing(ic, (412, 302, 492, 472), 4, 2)
    for i in range(5):
        x = 122 + i * 56
        box(ic, (x, 168, x + 48, 226))
        box(ic, (x, 286, x + 48, 344))
    ic.line([(318, 168), (330, 100), (262, 64)], 10)
    for c in ((330, 100), (318, 168)):
        ic.ellipse((c[0] - 10, c[1] - 10, c[0] + 10, c[1] + 10), DARKMETAL)
    box(ic, (196, 38, 262, 94))
    port(ic, (256, 344), 32, 'd')
    ic.flare((256, 382), 48, 6)
    return ic


def rack_l_c():  # tall twin-truss warehouse tower with a 4x4 container grid, docking ports and huge wings
    ic = Icon()
    for y in (130, 380):
        ic.line([(170, y), (100, y)], 8); ic.line([(342, y), (412, y)], 8)
        wing(ic, (8, y - 66, 100, y + 66), 3, 2); wing(ic, (412, y - 66, 504, y + 66), 3, 2)
    truss(ic, (170, 40), (170, 472), 24, 12)
    truss(ic, (342, 40), (342, 472), 24, 12)
    for y in (52, 460):
        ic.line([(170, y), (342, y)], 8)
    for i in range(3):
        for j in range(6):
            x = 190 + i * 45; y = 68 + j * 64
            box(ic, (x, y, x + 40, y + 58), 'x')
    port(ic, (256, 472), 34, 'd')
    ic.line([(256, 460), (256, 472)], 8)
    ic.flare((256, 500), 40, 6)
    return ic


# ---------------- STOW S: Stowage Module (small station module, MPLM-like) ----------------
def stow_s_a():  # short MPLM: ribbed cylinder, conical aft end, hatch forward, grapple fixture on top
    ic = Icon()
    hcyl(ic, (130, 200, 370, 330), (190, 250, 310))
    endcap(ic, 130, 200, 330, 'l', 40)
    endcap(ic, 370, 200, 330, 'r', 22)
    grapple(ic, (256, 186))
    ic.flare((404, 265), 52, 7, GREEN)
    return ic


def stow_s_b():  # plain stowage can, flat ends, square hatch face, grapple fixture and handrails
    ic = Icon()
    hcyl(ic, (110, 190, 402, 340), (170, 342))
    ic.rect((402, 222, 426, 308), 4, DARKMETAL, 'y')
    ic.rect((86, 222, 110, 308), 4, DARKMETAL, 'y')
    for x in (210, 300):
        ic.dark(lambda d, c, x=x: d.rounded_rectangle((x - 2, 236, x + 2, 296), 2, fill=c), SEAM)
    grapple(ic, (256, 176))
    ic.dark(lambda d, c: d.rounded_rectangle((226, 250, 286, 282), 6, fill=c), SEAM)
    ic.flare((256, 266), 52, 7, GREEN)
    return ic


def stow_s_c():  # blanketed cylinder: quilted insulation panels, flat aft cone, berthing ring forward
    ic = Icon()
    hcyl(ic, (150, 196, 370, 336), (), 26)
    ic.panel((172, 210, 348, 322), 2, 4, w=4, col=(120, 128, 142, 255))
    ic.poly([(150, 196), (112, 232), (112, 300), (150, 336)], METAL, 'y')
    ic.rect((96, 238, 114, 294), 3, DARKMETAL, 'y')
    port(ic, (370, 266), 54, 'r')
    grapple(ic, (216, 182), 22)
    ic.flare((300, 266), 48, 6, GREEN)
    return ic


# ---------------- STOW M: Logistics Module (medium station module) ----------------
def stow_m_a():  # long logistics cylinder with an external pallet of containers on top
    ic = Icon()
    pallet(ic, (130, 140, 382, 220), 4)
    ic.line([(170, 220), (170, 236)], 8); ic.line([(342, 220), (342, 236)], 8)
    hcyl(ic, (90, 236, 422, 360), (150, 222, 290, 362))
    endcap(ic, 90, 236, 360, 'l', 30)
    endcap(ic, 422, 236, 360, 'r', 30)
    ic.flare((470, 298), 40, 6, GREEN)
    return ic


def stow_m_b():  # wide cylinder with external racks above and below
    ic = Icon()
    pallet(ic, (130, 110, 382, 190), 3)
    pallet(ic, (130, 322, 382, 402), 3, 'y')
    hcyl(ic, (80, 190, 432, 322), (150, 256, 362))
    ic.rect((432, 220, 458, 292), 4, DARKMETAL, 'y')
    ic.rect((54, 220, 80, 292), 4, DARKMETAL, 'y')
    ic.flare((256, 256), 46, 6, GREEN)
    return ic


def stow_m_c():  # pressurised module towing an unpressurised open carrier with containers
    ic = Icon()
    hcyl(ic, (60, 196, 280, 316), (120, 200))
    endcap(ic, 60, 196, 316, 'l', 28)
    ic.rect((280, 230, 300, 282), 3, DARKMETAL, 'y')
    truss(ic, (300, 190), (470, 190), 18, 5, 6)
    truss(ic, (300, 322), (470, 322), 18, 5, 6)
    truss(ic, (470, 180), (470, 332), 18, 4, 6)
    box(ic, (312, 210, 380, 302)); box(ic, (390, 210, 458, 302))
    grapple(ic, (170, 182))
    ic.flare((300, 256), 42, 6, GREEN)
    return ic


# ---------------- STOW L: Logistics Hub (large station module) ----------------
def stow_l_a():  # central node with four logistics cylinders in a cross
    ic = Icon()
    hcyl(ic, (36, 206, 196, 306), (90, 140))
    hcyl(ic, (316, 206, 476, 306), (372, 422))
    vcyl(ic, (206, 36, 306, 196), (90, 140))
    vcyl(ic, (206, 316, 306, 476), (372, 422))
    ic.ellipse((176, 176, 336, 336), METAL, 'xy')
    ring(ic, (256, 256), 36)
    ic.flare((256, 256), 54, 7, GREEN)
    return ic


def stow_l_b():  # big spherical node, logistics cylinders left and right, cargo pallets above and below
    ic = Icon()
    pallet(ic, (150, 60, 362, 140), 3)
    pallet(ic, (150, 372, 362, 452), 3, 'y')
    ic.rect((236, 140, 276, 372), 4, DARKMETAL, 'x')
    hcyl(ic, (40, 206, 200, 306), (96, 146))
    hcyl(ic, (312, 206, 472, 306), (366, 416))
    ic.rect((20, 228, 40, 284), 3, DARKMETAL, 'y'); ic.rect((472, 228, 492, 284), 3, DARKMETAL, 'y')
    ic.ellipse((176, 176, 336, 336), METAL, 'xy')
    ic.ellipse((226, 226, 286, 286), DARKMETAL, 'y')
    ic.flare((256, 256), 54, 7, GREEN)
    return ic


def stow_l_c():  # horizontal node with three logistics cylinders berthed below and a pallet on top
    ic = Icon()
    pallet(ic, (150, 74, 362, 142), 3)
    hcyl(ic, (60, 146, 452, 236), (110, 402))
    endcap(ic, 60, 146, 236, 'l', 20)
    endcap(ic, 452, 146, 236, 'r', 20)
    for x in (112, 216, 320):
        vcyl(ic, (x, 244, x + 80, 450), (300, 390))
        ic.rect((x + 14, 236, x + 66, 250), 2, DARKMETAL, 'x')
    ic.flare((256, 191), 46, 6, GREEN)
    return ic


ALL = [('rack_s', [rack_s_a, rack_s_b, rack_s_c]), ('rack_m', [rack_m_a, rack_m_b, rack_m_c]),
       ('rack_l', [rack_l_a, rack_l_b, rack_l_c]), ('stow_s', [stow_s_a, stow_s_b, stow_s_c]),
       ('stow_m', [stow_m_a, stow_m_b, stow_m_c]), ('stow_l', [stow_l_a, stow_l_b, stow_l_c])]
REF = {'rack': 'build_space_fuel_orbital_111x102.png', 'stow': 'module_station_habitat_126x80.png'}


def preview(imgs):
    cell = 256 + 20
    sheet = Image.new('RGBA', (cell * 4 + 20, cell * len(ALL) + 20), (20, 26, 36, 255))
    for r, (key, fns) in enumerate(ALL):
        ref = Image.open(os.path.join('vanilla', REF[key[:4]])).convert('RGBA')
        k = 120 / max(ref.size); ref = ref.resize((round(ref.width * k), round(ref.height * k)), Image.LANCZOS)
        row = [ref] + imgs[key]
        for c, im in enumerate(row):
            big = im.resize((im.width * 2, im.height * 2), Image.LANCZOS)
            x = 20 + c * cell + (256 - big.width) // 2; y = 20 + r * cell + (256 - big.height) // 2
            sheet.alpha_composite(big, (x, y))
    sheet.save('out/preview_orbit.png')


if __name__ == '__main__':
    import sys
    os.makedirs('out', exist_ok=True)
    only = sys.argv[1:]
    imgs = {}
    for key, fns in ALL:
        imgs[key] = []
        for i, f in enumerate(fns):
            im = f().finish(angle=0)
            if not only or key in only:
                im.save('out/%s_%s.png' % (key, 'abc'[i]))
            imgs[key].append(im)
    preview(imgs)
