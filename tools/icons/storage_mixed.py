# Storage buildings: three surface warehouses (yellow flare, on a ground plate) and three orbital
# propellant stores (blue flare, floating). Upright: finish(angle=0).
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from iconlib import *
DK = (60, 66, 78, 255)
MID = (120, 128, 142, 255)
PANEL = (200, 203, 210, 255)

# ---------------- helpers ----------------
def ground(ic, x0=40, x1=472, y=446):
    ic.rect((x0, y, x1, y + 10), 3, DARKMETAL)
def door(ic, box, slats=4):
    ic.dark(lambda d, c: d.rectangle(box, fill=c))
    x0, y0, x1, y1 = box
    for i in range(1, slats + 1):
        y = y0 + (y1 - y0) * i / (slats + 1)
        ic.dark(lambda d, c, y=y: d.line((x0 + 4, y, x1 - 4, y), fill=c, width=3), MID)
def ribs_v(ic, x0, x1, y0, y1, n, w=4):
    for i in range(1, n):
        x = x0 + (x1 - x0) * i / n
        ic.dark(lambda d, c, x=x: d.line((x, y0, x, y1), fill=c, width=w), MID)
def arch(ic, box, stops=METAL):
    # half ellipse standing on its flat side; box is the full ellipse box, drawn top half only
    x0, y0, x1, y1 = box
    ic.shape(lambda d: d.pieslice(box, 180, 360, fill=255), (x0, y0, x1, (y0 + y1) / 2), stops, 'x')
def container(ic, box):
    ic.rect(box, 3)
    x0, y0, x1, y1 = box
    n = max(3, int((x1 - x0) / 22))
    for i in range(1, n):
        x = x0 + (x1 - x0) * i / n
        ic.dark(lambda d, c, x=x: d.line((x, y0 + 5, x, y1 - 5), fill=c, width=3), MID)
    ic.dark(lambda d, c: d.rectangle((x0, y0, x1, y1), outline=c, width=3))
def tank_v(ic, box):
    # vertical capsule tank with domed ends
    x0, y0, x1, y1 = box
    ic.rect(box, (x1 - x0) / 2)
def tank_h(ic, box):
    x0, y0, x1, y1 = box
    ic.rect(box, (y1 - y0) / 2, METAL, 'y')
def sphere(ic, c, r):
    ic.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), METAL, 'd')
def band(ic, box):
    ic.rect(box, 0, DARKMETAL)
def port_up(ic, cx, y, w=44):
    # docking port pointing up, its ring at y
    ic.rect((cx - w * 0.35, y, cx + w * 0.35, y + 26), 3, DARKMETAL)
    ic.rect((cx - w / 2, y - 10, cx + w / 2, y + 4), 4)
def port_side(ic, x, cy, h=44, left=True):
    if left:
        ic.rect((x, cy - h * 0.35, x + 26, cy + h * 0.35), 3, DARKMETAL, 'y')
        ic.rect((x - 10, cy - h / 2, x + 4, cy + h / 2), 4, METAL, 'y')
    else:
        ic.rect((x - 26, cy - h * 0.35, x, cy + h * 0.35), 3, DARKMETAL, 'y')
        ic.rect((x - 4, cy - h / 2, x + 10, cy + h / 2), 4, METAL, 'y')
def truss_h(ic, x0, x1, y, h=26):
    ic.line([(x0, y), (x1, y)], 5); ic.line([(x0, y + h), (x1, y + h)], 5)
    n = max(2, int((x1 - x0) / h))
    for i in range(n):
        a = x0 + (x1 - x0) * i / n; b = x0 + (x1 - x0) * (i + 1) / n
        ic.line([(a, y), (b, y + h)] if i % 2 == 0 else [(a, y + h), (b, y)], 4)
        ic.line([(a, y), (a, y + h)], 4)
    ic.line([(x1, y), (x1, y + h)], 4)
def truss_v(ic, x, y0, y1, w=26):
    ic.line([(x, y0), (x, y1)], 5); ic.line([(x + w, y0), (x + w, y1)], 5)
    n = max(2, int((y1 - y0) / w))
    for i in range(n):
        a = y0 + (y1 - y0) * i / n; b = y0 + (y1 - y0) * (i + 1) / n
        ic.line([(x, a), (x + w, b)] if i % 2 == 0 else [(x + w, a), (x, b)], 4)
        ic.line([(x, a), (x + w, a)], 4)
    ic.line([(x, y1), (x + w, y1)], 4)
def radiator(ic, box):
    ic.rect(box, 2, DARKMETAL, 'y')
    x0, y0, x1, y1 = box
    n = max(2, int((x1 - x0) / 16))
    for i in range(1, n):
        x = x0 + (x1 - x0) * i / n
        ic.line([(x, y0 + 3), (x, y1 - 3)], 2, (150, 156, 168, 255))

# ================= SURFACE =================
def ware_s_a():  # quonset hut: ribbed half-cylinder seen end-on, roll-up door
    ic = Icon()
    ground(ic, 70, 442)
    arch(ic, (110, 150, 402, 590))
    for r in (40, 80):
        ic.dark(lambda d, c, r=r: d.arc((110 + r * 0.66, 150 + r, 402 - r * 0.66, 590 - r), 180, 360, fill=c, width=4), MID)
    door(ic, (206, 300, 306, 446), 4)
    ic.flare((360, 196), 48, 6, YELLOW)
    return ic
def ware_s_b():  # kit shelter: three stacked containers under a lean roof on posts
    ic = Icon()
    ground(ic, 60, 452)
    ic.poly([(90, 150), (430, 120), (430, 146), (90, 176)])
    ic.line([(110, 170), (110, 446)], 10); ic.line([(410, 142), (410, 446)], 10)
    container(ic, (130, 340, 250, 444)); container(ic, (262, 340, 392, 444))
    container(ic, (176, 228, 336, 332))
    ic.flare((150, 196), 44, 6, YELLOW)
    return ic
def ware_s_c():  # inflatable shelter: long pill with ribs, airlock and anchor tabs
    ic = Icon()
    ground(ic, 50, 462)
    ic.shape(lambda d: d.rounded_rectangle((80, 230, 432, 520), 140, fill=255), (80, 230, 432, 446), METAL, 'y')
    ic.cut(lambda d: d.rectangle((0, 446, 512, 512), fill=255))
    ground(ic, 50, 462)
    ribs_v(ic, 80, 432, 240, 444, 6, 4)
    ic.rect((206, 330, 306, 446), 8)
    door(ic, (224, 350, 288, 444), 3)
    ic.flare((384, 220), 46, 6, YELLOW)
    return ic

def ware_m_a():  # curved-roof hangar with two roller doors
    ic = Icon()
    ground(ic, 30, 482)
    ic.rect((60, 230, 452, 446), 2)
    ic.shape(lambda d: d.chord((50, 150, 462, 310), 180, 360, fill=255), (50, 150, 462, 232), METAL, 'x')
    ic.dark(lambda d, c: d.line((60, 232, 452, 232), fill=c, width=5), MID)
    door(ic, (94, 280, 236, 446), 5); door(ic, (276, 280, 418, 446), 5)
    ic.flare((400, 162), 50, 6, YELLOW)
    return ic
def ware_m_b():  # gabled warehouse, side view: three loading docks on a raised platform
    ic = Icon()
    ground(ic, 30, 482)
    ic.poly([(50, 220), (256, 140), (462, 220), (462, 236), (50, 236)])
    ic.rect((66, 232, 446, 446), 2)
    ic.rect((50, 410, 462, 446), 2, DARKMETAL)
    for x in (92, 210, 328):
        door(ic, (x, 286, x + 92, 410), 4)
    ic.dark(lambda d, c: [d.rectangle((x, 250, x + 26, 266), fill=c) for x in (126, 244, 362)], DK)
    ic.flare((256, 140), 48, 6, YELLOW)
    return ic
def ware_m_c():  # two barrel-vault hangars side by side with a central loading door
    ic = Icon()
    ground(ic, 30, 482)
    for x0 in (50, 262):
        ic.rect((x0, 290, x0 + 200, 446), 2)
        arch(ic, (x0, 200, x0 + 200, 380))
        ic.dark(lambda d, c, x0=x0: d.arc((x0 + 30, 226, x0 + 170, 354), 180, 360, fill=c, width=4), MID)
    door(ic, (84, 324, 216, 446), 4); door(ic, (296, 324, 428, 446), 4)
    ic.flare((256, 220), 46, 6, YELLOW)
    return ic

def ware_l_a():  # sawtooth multi-bay hall, office block and container yard
    ic = Icon()
    ground(ic, 10, 502)
    # five sawtooth bays
    x = 140
    for i in range(5):
        ic.poly([(x, 230), (x + 64, 170), (x + 64, 230)])
        ic.dark(lambda d, c, x=x: d.polygon([(x + 50, 186), (x + 60, 176), (x + 60, 226), (x + 50, 226)], fill=c), DK)
        x += 64
    ic.rect((140, 226, 466, 446), 2)
    for i in range(4):
        door(ic, (160 + i * 78, 316, 216 + i * 78, 446), 4)
    # office tower
    ic.rect((40, 160, 134, 446), 3)
    for yy in (190, 240, 290, 340):
        ic.dark(lambda d, c, yy=yy: d.rectangle((54, yy, 120, yy + 24), fill=c), DK)
    ic.flare((88, 128), 50, 6, YELLOW)
    return ic
def ware_l_b():  # tall central hall with two wings and a gantry crane over the yard
    ic = Icon()
    ground(ic, 10, 502)
    ic.rect((30, 290, 170, 446), 2); ic.rect((342, 290, 482, 446), 2)
    ic.poly([(30, 290), (170, 266), (170, 294), (30, 294)]); ic.poly([(342, 266), (482, 290), (482, 294), (342, 294)])
    ic.rect((166, 180, 346, 446), 2)
    ic.poly([(156, 180), (256, 130), (356, 180), (356, 192), (156, 192)])
    door(ic, (196, 290, 316, 446), 6)
    door(ic, (54, 350, 146, 446), 3); door(ic, (366, 350, 458, 446), 3)
    ic.dark(lambda d, c: [d.rectangle((x, 212, x + 22, 236), fill=c) for x in (200, 245, 290)], DK)
    # gantry crane on top of the left wing roof line
    ic.line([(40, 120), (40, 268)], 8); ic.line([(160, 120), (160, 262)], 8)
    ic.rect((24, 104, 176, 124), 3, DARKMETAL)
    ic.line([(100, 124), (100, 200)], 3); ic.rect((80, 200, 120, 226), 3)
    ic.flare((420, 200), 52, 6, YELLOW)
    return ic
def ware_l_c():  # row of four vault halls behind a long loading front
    ic = Icon()
    ground(ic, 10, 502)
    for i, x0 in enumerate((20, 140, 260, 380)):
        arch(ic, (x0, 170, x0 + 112, 390))
        ic.dark(lambda d, c, x0=x0: d.arc((x0 + 18, 196, x0 + 94, 364), 180, 360, fill=c, width=4), MID)
    ic.rect((14, 280, 498, 446), 2)
    ic.rect((14, 280, 498, 296), 0, DARKMETAL)
    for i in range(6):
        door(ic, (34 + i * 78, 330, 92 + i * 78, 446), 4)
    ic.flare((256, 150), 50, 6, YELLOW)
    return ic

# ================= ORBIT =================
def otank_s_a():  # one upright capsule tank, docking port on top, small solar wing
    ic = Icon()
    port_up(ic, 256, 84)
    tank_v(ic, (196, 108, 316, 410))
    band(ic, (196, 250, 316, 262))
    ic.line([(316, 256), (350, 256)], 8)
    ic.panel((350, 206, 470, 306), 2, 3)
    ic.rect((236, 410, 276, 432), 3, DARKMETAL)
    ic.flare((160, 150), 46, 6)
    return ic
def otank_s_b():  # spherical tank on a short adapter with a docking port and a round-ended panel pair
    ic = Icon()
    sphere(ic, (256, 270), 120)
    ic.dark(lambda d, c: d.arc((136, 230, 376, 310), 0, 180, fill=c, width=5), MID)
    ic.rect((226, 120, 286, 156), 3, DARKMETAL)
    port_up(ic, 256, 96, 70)
    ic.line([(136, 270), (100, 270)], 8)
    ic.panel((20, 236, 100, 304), 2, 2)
    ic.flare((360, 170), 44, 6)
    return ic
def otank_s_c():  # horizontal tank with an end docking port and a panel on a boom
    ic = Icon()
    tank_h(ic, (120, 210, 410, 310))
    band(ic, (200, 210, 212, 310)); band(ic, (318, 210, 330, 310))
    port_side(ic, 96, 260)
    ic.rect((410, 240, 440, 280), 3, DARKMETAL, 'y')
    ic.line([(265, 310), (265, 350)], 8)
    ic.panel((190, 350, 340, 410), 1, 4)
    ic.flare((360, 190), 44, 6)
    return ic

def otank_m_a():  # three tanks under a horizontal truss, sunshield on top, wings at both ends
    ic = Icon()
    ic.poly([(120, 120), (392, 120), (412, 150), (100, 150)], DARKMETAL, 'y')
    truss_h(ic, 100, 412, 160)
    for x in (130, 222, 314):
        tank_v(ic, (x, 196, x + 70, 392))
        band(ic, (x, 290, x + 70, 298))
    port_up(ic, 256, 96, 50)
    ic.line([(40, 172), (100, 172)], 6); ic.line([(412, 172), (472, 172)], 6)
    ic.panel((10, 196, 70, 330), 3, 1); ic.panel((442, 196, 502, 330), 3, 1)
    ic.line([(40, 172), (40, 196)], 6); ic.line([(472, 172), (472, 196)], 6)
    ic.flare((256, 430), 44, 6)
    return ic
def otank_m_b():  # bundle of four tanks with a central docking core and two solar wings
    ic = Icon()
    ic.line([(60, 260), (452, 260)], 8)
    ic.panel((20, 190, 120, 330), 3, 2); ic.panel((392, 190, 492, 330), 3, 2)
    tank_v(ic, (226, 130, 286, 396))
    band(ic, (226, 200, 286, 208)); band(ic, (226, 318, 286, 326))
    for x in (122, 174, 290, 342):
        tank_v(ic, (x, 160, x + 48, 368))
        band(ic, (x, 260, x + 48, 268))
    port_up(ic, 256, 108, 54)
    ic.rect((236, 396, 276, 418), 3, DARKMETAL)
    ic.flare((256, 440), 40, 6)
    return ic
def otank_m_c():  # vertical truss with two spheres and a long tank, conical sunshield, ports at both ends
    ic = Icon()
    truss_v(ic, 243, 120, 430)
    ic.poly([(256, 60), (380, 120), (132, 120)], DARKMETAL, 'y')
    sphere(ic, (196, 190), 58); sphere(ic, (316, 190), 58)
    tank_h(ic, (150, 268, 362, 330))
    sphere(ic, (196, 386), 50); sphere(ic, (316, 386), 50)
    port_side(ic, 126, 299, 40, True); port_side(ic, 386, 299, 40, False)
    ic.line([(256, 430), (256, 460)], 8)
    ic.panel((150, 460, 362, 500), 1, 5)
    ic.flare((420, 210), 42, 6)
    return ic

def otank_l_a():  # long truss carrying six tanks (spheres and cylinders), big solar wings at the ends
    ic = Icon()
    truss_h(ic, 80, 432, 243)
    for i, x in enumerate((120, 196, 272, 348)):
        if i % 2 == 0:
            tank_v(ic, (x - 4, 120, x + 52, 236)); tank_v(ic, (x - 4, 276, x + 52, 392))
        else:
            sphere(ic, (x + 24, 190), 40); sphere(ic, (x + 24, 326), 40)
    ic.line([(30, 256), (80, 256)], 6); ic.line([(432, 256), (482, 256)], 6)
    ic.panel((6, 60, 58, 228), 4, 1); ic.panel((6, 284, 58, 452), 4, 1)
    ic.panel((454, 60, 506, 228), 4, 1); ic.panel((454, 284, 506, 452), 4, 1)
    radiator(ic, (196, 420, 316, 444)); ic.line([(256, 392), (256, 420)], 5)
    ic.flare((256, 80), 46, 6)
    return ic
def otank_l_b():  # hub with four large tanks in a cross, radiators and two large solar wings
    ic = Icon()
    ic.line([(30, 256), (482, 256)], 10)
    ic.panel((10, 140, 110, 372), 5, 2); ic.panel((402, 140, 502, 372), 5, 2)
    tank_h(ic, (120, 222, 232, 290)); tank_h(ic, (280, 222, 392, 290))
    tank_v(ic, (222, 60, 290, 214)); tank_v(ic, (222, 298, 290, 452))
    for y in (110, 160, 348, 398): band(ic, (222, y, 290, y + 8))
    for x in (160, 344): band(ic, (x, 222, x + 8, 290))
    sphere(ic, (256, 256), 40)
    radiator(ic, (126, 130, 210, 200)); radiator(ic, (302, 312, 386, 382))
    ic.line([(210, 165), (222, 165)], 5); ic.line([(290, 347), (302, 347)], 5)
    port_up(ic, 256, 40, 44)
    ic.flare((380, 140), 46, 6)
    return ic
def otank_l_c():  # tall spine with three big spheres, radiator fins and four solar wings
    ic = Icon()
    truss_v(ic, 243, 40, 470)
    for cy in (120, 256, 392):
        sphere(ic, (256, cy), 70)
        band(ic, (186, cy - 4, 326, cy + 4))
    for cy in (188, 324):
        ic.line([(120, cy), (392, cy)], 6)
        ic.panel((20, cy - 40, 120, cy + 40), 2, 3); ic.panel((392, cy - 40, 492, cy + 40), 2, 3)
    radiator(ic, (150, 40, 220, 64)); radiator(ic, (292, 40, 362, 64))
    radiator(ic, (150, 450, 220, 474)); radiator(ic, (292, 450, 362, 474))
    port_up(ic, 256, 20, 40)
    ic.flare((140, 100), 46, 6)
    return ic

KEYS = ['ware_s', 'ware_m', 'ware_l', 'otank_s', 'otank_m', 'otank_l']
REFS = {'ware': 'build_veh_assembly_119x112.png', 'otank': 'build_space_fuel_orbital_111x102.png'}
if __name__ == '__main__':
    os.makedirs('out', exist_ok=True)
    cell = 256 + 16
    sheet = Image.new('RGBA', (cell * 4 + 16, cell * len(KEYS) + 16), (20, 26, 36, 255))
    for r, k in enumerate(KEYS):
        ref = Image.open(os.path.join('vanilla', REFS[k.split('_')[0]])).convert('RGBA')
        ref = ref.resize((ref.width * 2, ref.height * 2), Image.LANCZOS)
        sheet.alpha_composite(ref, (16 + (256 - ref.width) // 2, 16 + r * cell + (256 - ref.height) // 2))
        for c, x in enumerate('abc'):
            img = globals()[k + '_' + x]().finish(angle=0)
            img.save('out/%s_%s.png' % (k, x))
            sheet.alpha_composite(img.resize((256, 256), Image.LANCZOS), (16 + (c + 1) * cell, 16 + r * cell))
    sheet.save('out/preview_mixed.png')
    print('ok')
