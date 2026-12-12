# Surface storage buildings (Realistic Storage): propellant tanks and bulk-materials yards, small/medium/large.
# Three options each; buildings are drawn upright and finished with angle=0, standing on a thin ground plate.
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from iconlib import *
from PIL import Image
import os

DK = (70, 76, 88, 255)        # dark detail
MID = (150, 155, 164, 255)    # mid-grey detail
LT = (205, 208, 214, 255)     # light line (lattice, rails)
GY = 440                      # ground line y
HEAP = [(0, 0.50), (0.35, 0.74), (0.7, 0.60), (1, 0.38)]   # duller gradient for piles of ore
SPH = [(0, 0.62), (0.3, 1.0), (0.6, 0.80), (1, 0.45)]


def ground(ic, x0, x1, y=GY, h=10):
    ic.rect((x0, y, x1, y + h), 3, DARKMETAL, 'y')


def vtank(ic, x0, x1, y0, y1, dome=True):
    # vertical cylinder standing at y1, top at y0 (with a shallow dome)
    w = x1 - x0
    if dome:
        ic.ellipse((x0, y0 - w * 0.16, x1, y0 + w * 0.16))
    ic.rect((x0, y0, x1, y1), 2)
    ic.dark(lambda d, c: d.line((x0 + 2, y0 + 2, x1 - 2, y0 + 2), fill=c, width=3), MID)


def bands(ic, x0, x1, ys, col=MID, w=3):
    ic.dark(lambda d, c: [d.line((x0 + 1, y, x1 - 1, y), fill=c, width=w) for y in ys], col)


def sphere(ic, cx, cy, r, legs=True, foot=GY):
    if legs:
        for dx in (-0.75, -0.28, 0.28, 0.75):
            x = cx + dx * r
            ic.line([(x, cy + r * 0.2), (x, foot)], max(6, r * 0.09), LT)
        ic.line([(cx - r * 0.75, cy + r * 0.85), (cx + r * 0.75, cy + r * 0.85)], max(4, r * 0.05), MID)
    ic.ellipse((cx - r, cy - r, cx + r, cy + r), SPH, 'd')
    ic.dark(lambda d, c: d.arc((cx - r, cy - r * 0.18, cx + r, cy + r * 0.18), 0, 180, fill=c, width=max(3, int(r * 0.04))), MID)


def htank(ic, x0, x1, y0, y1):
    # horizontal capsule (bullet) tank, gradient top to bottom
    h = y1 - y0
    ic.rect((x0, y0, x1, y1), h / 2, METAL, 'y')


def saddle(ic, cx, ytop, w, foot=GY):
    ic.poly([(cx - w / 2, ytop), (cx + w / 2, ytop), (cx + w / 2 + 8, foot), (cx - w / 2 - 8, foot)], DARKMETAL)


def pipe(ic, pts, w=10, col=LT):
    ic.line(pts, w, col)


def heap(ic, cx, w, h, y=GY):
    ic.shape(lambda d: d.chord((cx - w / 2, y - h, cx + w / 2, y + h), 180, 360, fill=255), (cx - w / 2, y - h, cx + w / 2, y), HEAP, 'd')
    # a few rock lumps on the surface
    ic.dark(lambda d, c: [d.ellipse((cx + dx * w / 2 - 7, y - h * dy - 5, cx + dx * w / 2 + 7, y - h * dy + 5), fill=c)
                          for dx, dy in ((-0.4, 0.45), (0.15, 0.62), (0.45, 0.3), (-0.1, 0.25))], (110, 115, 125, 255))


def silo(ic, x0, x1, y0, y1, legs=0):
    # cylinder with a conical roof; legs > 0 gives a hopper bottom on legs
    w = x1 - x0
    cx = (x0 + x1) / 2
    ic.poly([(x0 - 4, y0), (cx, y0 - w * 0.32), (x1 + 4, y0)])
    if legs:
        yb = y1 - legs
        for x in (x0 + 8, x1 - 8):
            ic.line([(x, yb - 20), (x, y1)], 10, LT)
        ic.line([(x0 + 8, y1 - legs * 0.4), (x1 - 8, y1 - legs * 0.4)], 6, MID)
        ic.poly([(x0, yb - 30), (x1, yb - 30), (cx + w * 0.12, yb + 30), (cx - w * 0.12, yb + 30)], DARKMETAL)
        ic.rect((x0, y0, x1, yb - 28), 2)
    else:
        ic.rect((x0, y0, x1, y1), 2)
    bands(ic, x0, x1, [y0 + (y1 - y0) * k for k in (0.3, 0.55)] if not legs else [y0 + (y1 - legs - y0) * 0.5])


def truss(ic, x0, x1, y0, y1, n, w=7, col=LT):
    # horizontal lattice girder
    d = ImageDraw.Draw(ic.base)
    d.line((x0, y0, x1, y0), fill=col, width=w); d.line((x0, y1, x1, y1), fill=col, width=w)
    step = (x1 - x0) / n
    for i in range(n + 1):
        x = x0 + i * step
        d.line((x, y0, x, y1), fill=col, width=w - 2)
        if i < n:
            d.line((x, y1, x + step, y0), fill=col, width=w - 3)


def tower(ic, x0, x1, y0, y1, n, w=8, col=LT):
    # vertical lattice tower
    d = ImageDraw.Draw(ic.base)
    d.line((x0, y0, x0, y1), fill=col, width=w); d.line((x1, y0, x1, y1), fill=col, width=w)
    step = (y1 - y0) / n
    for i in range(n + 1):
        y = y0 + i * step
        d.line((x0, y, x1, y), fill=col, width=w - 2)
        if i < n:
            d.line((x0, y, x1, y + step), fill=col, width=w - 3)


def flare(ic, c, size=40, thick=6):
    ic.flare(c, size, thick, col=YELLOW)


# ---------------- tank_s: Propellant Tank (small) ----------------
def tank_s_a():  # horizontal pressure tank on two saddles, valve on top
    ic = Icon()
    ground(ic, 90, 422)
    saddle(ic, 180, 330, 50); saddle(ic, 332, 330, 50)
    htank(ic, 100, 412, 220, 350)
    ic.dark(lambda d, c: [d.line((x, 224, x, 346), fill=c, width=4) for x in (176, 336)], MID)
    ic.rect((240, 186, 272, 222), 3, DARKMETAL)
    ic.rect((228, 178, 284, 192), 3)
    flare(ic, (256, 168), 46)
    return ic


def tank_s_b():  # vertical tank on four legs with a fill line
    ic = Icon()
    ground(ic, 140, 372)
    for x in (178, 214, 298, 334):
        ic.line([(x, 330), (x + (x - 256) * 0.18, GY)], 12, LT)
    ic.line([(170, 396), (342, 396)], 6, MID)
    ic.ellipse((176, 300, 336, 362), METAL, 'x')
    vtank(ic, 176, 336, 120, 332)
    bands(ic, 176, 336, [190, 262])
    pipe(ic, [(336, 300), (370, 300), (370, GY)], 10)
    ic.rect((360, 290, 380, 312), 3, DARKMETAL)
    flare(ic, (256, 92), 46)
    return ic


def tank_s_c():  # containerised kit: horizontal tank inside an ISO frame on the ground
    ic = Icon()
    ground(ic, 70, 442)
    htank(ic, 108, 404, 222, 378)
    ic.dark(lambda d, c: [d.line((x, 228, x, 372), fill=c, width=4) for x in (170, 342)], MID)
    # frame
    d = ImageDraw.Draw(ic.base)
    for x in (84, 428):
        ic.rect((x - 12, 196, x + 12, GY), 2, DARKMETAL)
    ic.rect((72, 196, 440, 214), 2, DARKMETAL, 'y')
    ic.rect((72, 404, 440, 422), 2, DARKMETAL, 'y')
    for x0, x1 in ((96, 108), (404, 416)):
        d.line((x0, 214, x1, 300), fill=MID, width=6); d.line((x0, 404, x1, 320), fill=MID, width=6)
    # corner castings
    ic.dark(lambda d, c: [d.rectangle((x - 10, y - 8, x + 10, y + 8), fill=c) for x in (84, 428) for y in (205, 413)])
    flare(ic, (400, 170), 40)
    return ic


# ---------------- tank_m: Tank Farm (medium) ----------------
def tank_m_a():  # three vertical tanks of different heights joined by a pipe rack
    ic = Icon()
    ground(ic, 50, 462)
    vtank(ic, 70, 180, 210, GY); bands(ic, 70, 180, [280, 350])
    vtank(ic, 200, 330, 140, GY); bands(ic, 200, 330, [220, 300, 380])
    vtank(ic, 350, 450, 250, GY); bands(ic, 350, 450, [320, 380])
    pipe(ic, [(52, 400), (460, 400)], 10, DK)
    pipe(ic, [(52, 420), (460, 420)], 8, MID)
    for x in (125, 265, 400):
        ic.rect((x - 10, 392, x + 10, 408), 3, DARKMETAL)
    flare(ic, (265, 110), 46)
    return ic


def tank_m_b():  # a spherical tank on legs between two vertical tanks
    ic = Icon()
    ground(ic, 40, 472)
    vtank(ic, 50, 140, 190, GY); bands(ic, 50, 140, [260, 340])
    vtank(ic, 372, 462, 220, GY); bands(ic, 372, 462, [300, 370])
    sphere(ic, 256, 260, 108)
    pipe(ic, [(140, 380), (372, 380)], 9, DK)
    pipe(ic, [(256, 368), (256, 380)], 9, DK)
    flare(ic, (256, 152), 48)
    return ic


def tank_m_c():  # four tanks in two rows inside a low bund wall
    ic = Icon()
    ground(ic, 40, 472)
    vtank(ic, 120, 230, 170, 400); bands(ic, 120, 230, [240, 320])
    vtank(ic, 282, 392, 170, 400); bands(ic, 282, 392, [240, 320])
    vtank(ic, 60, 180, 240, GY - 20); bands(ic, 60, 180, [310, 370])
    vtank(ic, 196, 316, 240, GY - 20); bands(ic, 196, 316, [310, 370])
    vtank(ic, 332, 452, 240, GY - 20); bands(ic, 332, 452, [310, 370])
    ic.rect((44, 400, 468, GY), 2, DARKMETAL, 'y')
    ic.dark(lambda d, c: [d.line((x, 404, x, GY - 2), fill=c, width=3) for x in range(80, 468, 48)], (90, 96, 108, 255))
    flare(ic, (256, 214), 42)
    return ic


# ---------------- tank_l: Propellant Terminal (large) ----------------
def tank_l_a():  # two big cryogenic spheres, a row of tanks, pipe rack and a vent stack
    ic = Icon()
    ground(ic, 10, 502)
    tower(ic, 448, 478, 90, GY, 9, 6)
    ic.rect((452, 70, 474, 96), 3, DARKMETAL)
    vtank(ic, 20, 72, 250, GY); vtank(ic, 80, 132, 230, GY)
    sphere(ic, 200, 250, 92)
    sphere(ic, 360, 220, 100)
    vtank(ic, 270, 300, 320, GY, dome=False)
    truss(ic, 14, 498, 390, 412, 14, 6, MID)
    pipe(ic, [(14, 380), (498, 380)], 9, DK)
    flare(ic, (463, 60), 42)
    flare(ic, (200, 160), 34, 5)
    return ic


def tank_l_b():  # two giant domed cryogenic tanks joined by a pipe bridge, vent tower and a small sphere
    ic = Icon()
    ground(ic, 10, 502)
    for x0, x1 in ((20, 220), (292, 492)):
        ic.shape(lambda d, x0=x0, x1=x1: d.chord((x0, 150, x1, 250), 180, 360, fill=255), (x0, 150, x1, 200), METAL, 'x')
        ic.rect((x0, 198, x1, GY), 3)
        bands(ic, x0, x1, [250, 310, 370])
        ic.dark(lambda d, c, x0=x0: d.line((x0 + 30, 210, x0 + 30, GY - 4), fill=c, width=5), MID)
    tower(ic, 232, 280, 70, GY, 10, 6)
    ic.rect((236, 52, 276, 76), 3, DARKMETAL)
    truss(ic, 120, 392, 130, 150, 10, 6)
    for x in (120, 392):
        ic.line([(x, 150), (x, 170)], 8, LT)
    sphere(ic, 256, 380, 50)
    flare(ic, (256, 42), 46)
    return ic


def tank_l_c():  # three spheres in a row behind a large flat-roofed tank and pipe bridge
    ic = Icon()
    ground(ic, 10, 502)
    for cx in (100, 256, 412):
        sphere(ic, cx, 180, 76, foot=300)
    pipe(ic, [(24, 290), (488, 290)], 10, DK)
    ic.rect((20, 296, 492, 306), 2, DARKMETAL, 'y')
    for x in (40, 180, 332, 472):
        ic.line([(x, 306), (x, GY)], 8, LT)
    vtank(ic, 120, 392, 316, GY, dome=False)
    ic.rect((112, 308, 400, 322), 3, DARKMETAL, 'y')
    bands(ic, 120, 392, [356, 396])
    vtank(ic, 30, 100, 350, GY); vtank(ic, 412, 482, 350, GY)
    flare(ic, (256, 112), 44)
    flare(ic, (412, 112), 30, 5)
    return ic


# ---------------- yard_s: Materials Bin (small) ----------------
def yard_s_a():  # open-top hopper on legs, ore heaped in it
    ic = Icon()
    ground(ic, 120, 392)
    for x in (160, 352):
        ic.line([(x, 260), (x, GY)], 14, LT)
    ic.line([(160, 400), (352, 400)], 7, MID)
    heap(ic, 256, 230, 60, 182)
    ic.poly([(130, 180), (382, 180), (300, 330), (212, 330)])
    ic.rect((122, 172, 390, 192), 3, DARKMETAL, 'y')
    ic.rect((226, 330, 286, 362), 3, DARKMETAL)
    flare(ic, (360, 150), 40)
    return ic


def yard_s_b():  # small silo with a cone roof and a hopper bottom on legs
    ic = Icon()
    ground(ic, 150, 362)
    silo(ic, 190, 322, 140, GY, legs=110)
    ic.rect((246, 360, 266, 380), 3, DARKMETAL)
    pipe(ic, [(322, 160), (350, 160), (350, 400)], 8, LT)
    flare(ic, (256, 80), 44)
    return ic


def yard_s_c():  # open skip container on the ground, full of ore
    ic = Icon()
    ground(ic, 70, 442)
    heap(ic, 256, 300, 80, 250)
    ic.poly([(80, 240), (432, 240), (402, GY - 4), (110, GY - 4)])
    ic.rect((72, 232, 440, 252), 3, DARKMETAL, 'y')
    ic.dark(lambda d, c: [d.line((x, 256, x + (256 - x) * 0.08, GY - 8), fill=c, width=6) for x in (150, 220, 292, 362)], MID)
    for x in (96, 416):
        ic.rect((x - 12, 262, x + 12, 290), 4, DARKMETAL)
    flare(ic, (256, 176), 40)
    return ic


# ---------------- yard_m: Materials Yard (medium) ----------------
def yard_m_a():  # two ore heaps on a pad and a silo
    ic = Icon()
    ground(ic, 30, 482, GY - 6, 16)
    silo(ic, 352, 452, 160, GY - 6)
    heap(ic, 150, 230, 150, GY - 6)
    heap(ic, 300, 140, 80, GY - 6)
    flare(ic, (402, 100), 44)
    return ic


def yard_m_b():  # stockpile worked by a wheel loader, hopper bin behind
    ic = Icon()
    ground(ic, 20, 492)
    # bin on legs at the back right
    ic.line([(388, 230), (388, GY)], 10, LT); ic.line([(468, 230), (468, GY)], 10, LT)
    ic.line([(388, 330), (468, 330)], 6, MID)
    heap(ic, 428, 90, 26, 152)
    ic.poly([(372, 150), (484, 150), (448, 250), (408, 250)])
    ic.rect((366, 142, 490, 158), 3, DARKMETAL, 'y')
    heap(ic, 130, 230, 150)
    # wheel loader facing the heap
    ic.rect((250, 330, 400, 402), 10)
    ic.rect((330, 262, 392, 334), 8)
    ic.rect((342, 274, 382, 306), 4, DARKMETAL)
    ic.rect((260, 308, 290, 332), 3, DARKMETAL)
    ic.line([(256, 352), (212, 372)], 16, DK)
    ic.poly([(178, 330), (222, 340), (220, 410), (172, 404)], DARKMETAL)
    for x in (286, 370):
        ic.ellipse((x - 36, 368, x + 36, GY), DARKMETAL, 'd')
        ic.ellipse((x - 13, 391, x + 13, 417), METAL, 'd')
    flare(ic, (428, 110), 40)
    return ic


def yard_m_c():  # two silos fed by an inclined conveyor from a heap
    ic = Icon()
    ground(ic, 20, 492)
    silo(ic, 300, 380, 150, GY); silo(ic, 396, 476, 150, GY)
    heap(ic, 120, 200, 110)
    # conveyor from heap foot up to the silo tops
    ic.line([(150, 400), (350, 110)], 14, LT)
    ic.line([(170, 410), (370, 120)], 6, MID)
    ic.line([(350, 110), (436, 110)], 14, LT)
    for x, y in ((220, 300), (290, 196)):
        ic.line([(x, y), (x, GY)], 8, LT)
    flare(ic, (436, 82), 40)
    return ic


# ---------------- yard_l: Bulk Terminal (large) ----------------
def yard_l_a():  # row of four tall silos under a conveyor gantry, heap in front
    ic = Icon()
    ground(ic, 10, 502)
    for i in range(4):
        x0 = 170 + i * 82
        silo(ic, x0, x0 + 70, 140, GY)
    truss(ic, 150, 500, 70, 94, 12, 6)
    tower(ic, 130, 168, 70, GY, 10, 6)
    ic.line([(20, 380), (150, 82)], 12, LT)
    heap(ic, 90, 170, 110)
    flare(ic, (149, 50), 42)
    return ic


def yard_l_b():  # stacker-reclaimer boom over a long stockpile, silos behind
    ic = Icon()
    ground(ic, 10, 502)
    for x0 in (330, 410):
        silo(ic, x0, x0 + 70, 120, GY)
    heap(ic, 190, 360, 150)
    heap(ic, 400, 160, 70)
    # stacker: rail portal + boom
    ic.rect((216, 300, 296, 330), 4, DARKMETAL, 'y')
    ic.poly([(226, 330), (286, 330), (300, GY), (212, GY)])
    tower(ic, 236, 276, 170, 300, 4, 6)
    ic.line([(256, 170), (40, 290)], 16, LT)
    ic.line([(256, 170), (470, 110)], 12, LT)
    ic.line([(256, 140), (60, 280)], 4, MID); ic.line([(256, 140), (450, 104)], 4, MID)
    ic.ellipse((22, 268, 70, 316), DARKMETAL, 'd')
    ic.rect((452, 92, 500, 132), 4, DARKMETAL)
    flare(ic, (256, 140), 44)
    return ic


def yard_l_c():  # domed storage shed, heaps, transfer tower and silos joined by a gantry
    ic = Icon()
    ground(ic, 10, 502)
    for x0 in (360, 432):
        silo(ic, x0, x0 + 62, 200, GY)
    ic.shape(lambda d: d.chord((20, 280, 300, 600), 180, 360, fill=255), (20, 280, 300, GY), METAL, 'x')
    ic.dark(lambda d, c: [d.arc((20 + k, 280 + k, 300 - k, 600 - k), 180, 360, fill=c, width=3) for k in (40, 90)], MID)
    ic.rect((130, 380, 190, GY), 3, DARKMETAL)
    tower(ic, 310, 346, 110, GY, 9, 6)
    truss(ic, 120, 494, 96, 118, 13, 6)
    ic.line([(170, 290), (170, 118)], 8, LT)
    heap(ic, 330, 90, 50)
    flare(ic, (328, 84), 42)
    return ic


KEYS = ['tank_s', 'tank_m', 'tank_l', 'yard_s', 'yard_m', 'yard_l']

if __name__ == '__main__':
    os.makedirs('out', exist_ok=True)
    g = globals()
    imgs = {}
    for k in KEYS:
        for v in 'abc':
            im = g[k + '_' + v]().finish(angle=0)
            im.save('out/%s_%s.png' % (k, v))
            imgs[k, v] = im
    ref = Image.open('vanilla/build_space_fuel_ground_102x93.png').convert('RGBA')
    cell = 280
    sheet = Image.new('RGBA', (cell * 4, cell * len(KEYS)), (20, 26, 36, 255))
    for r, k in enumerate(KEYS):
        rr = ref.resize((ref.width * 2, ref.height * 2), Image.LANCZOS)
        sheet.alpha_composite(rr, ((cell - rr.width) // 2, r * cell + (cell - rr.height) // 2))
        for c, v in enumerate('abc'):
            im = imgs[k, v].resize((256, 256), Image.LANCZOS)
            sheet.alpha_composite(im, ((c + 1) * cell + 12, r * cell + 12))
    sheet.save('out/preview_surface1.png')
    print('ok')
