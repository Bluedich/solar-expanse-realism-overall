from iconlib import *
import os, math
os.makedirs('out', exist_ok=True)
DK = (52, 58, 70, 255)
def legs(ic, pts, w=12):
    for p in pts: ic.line(p, w)
def pad(ic, c, w=34, h=10):
    ic.rect((c[0]-w/2, c[1]-h/2, c[0]+w/2, c[1]+h/2), 4)
def nozzle(ic, cx, y0, wtop, wbot, h):
    ic.poly([(cx-wtop/2, y0), (cx+wtop/2, y0), (cx+wbot/2, y0+h), (cx-wbot/2, y0+h)], DARKMETAL)
def windows(ic, cx, y, n, w=14, h=18, gap=10):
    x = cx - (n*w + (n-1)*gap)/2
    for i in range(n):
        ic.bluefill(lambda d, x=x: d.rounded_rectangle((x, y, x+w, y+h), 4, fill=(150, 210, 255, 255)), glow=False)
        x += w + gap
def wing(ic, x0, y0, x1, y1, r, c):
    ic.panel((x0, y0, x1, y1), r, c)
def solar_round(ic, c, R, spokes=10):
    pts = [(c[0]+R*math.cos(2*math.pi*i/spokes), c[1]+R*math.sin(2*math.pi*i/spokes)) for i in range(spokes)]
    d = ImageDraw.Draw(ic.base)
    d.polygon(pts, outline=(200, 203, 210, 255), width=5)
    for p in pts: d.line((c, p), fill=(200, 203, 210, 255), width=4)
    d.ellipse((c[0]-R*0.5, c[1]-R*0.5, c[0]+R*0.5, c[1]+R*0.5), outline=(200, 203, 210, 255), width=4)

# ---------------- HESTIA (crew capsule) ----------------
def hestia_a():  # Soyuz: orbital module, descent capsule, service module with wings
    ic = Icon()
    ic.ellipse((206, 52, 306, 158))
    ic.poly([(222, 168), (290, 168), (322, 232), (318, 262), (194, 262), (190, 232)])
    windows(ic, 256, 190, 1, 16, 16)
    ic.rect((196, 270, 316, 362), 6)
    ic.poly([(196, 352), (316, 352), (334, 392), (178, 392)])
    ic.line([(180, 312), (64, 312)], 8); ic.line([(332, 312), (448, 312)], 8)
    wing(ic, 34, 286, 166, 338, 1, 4); wing(ic, 346, 286, 478, 338, 1, 4)
    nozzle(ic, 256, 394, 40, 56, 26)
    ic.plume((256, 420), 60, 90)
    return ic
def hestia_b():  # Dragon-style: blunt capsule over a trunk with body-mounted cells
    ic = Icon()
    ic.poly([(214, 92), (298, 92), (350, 262), (162, 262)])
    ic.ellipse((214, 66, 298, 118))
    ic.rect((224, 50, 288, 76), 10)
    windows(ic, 256, 150, 2, 16, 20, 14)
    ic.rect((150, 266, 362, 286), 4, DARKMETAL)
    ic.rect((160, 292, 352, 408), 6)
    ic.panel((172, 304, 252, 398), 3, 2, w=4, col=(110, 118, 132, 255))
    
    for c in ((166, 200), (346, 200)): ic.flare(c, 26, 4)
    return ic
def hestia_c():  # capsule coming home under three parachutes
    ic = Icon()
    for cx, cy, R in ((150, 120, 72), (362, 120, 72), (256, 70, 80)):
        ic.shape(lambda d, cx=cx, cy=cy, R=R: d.pieslice((cx-R, cy-R*0.8, cx+R, cy+R*0.8), 180, 360, fill=255), (cx-R, cy-R, cx+R, cy+R))
        ic.line([(cx-R+6, cy), (256, 300)], 3); ic.line([(cx+R-6, cy), (256, 300)], 3)
    ic.poly([(226, 302), (286, 302), (346, 420), (166, 420)])
    ic.shape(lambda d: d.chord((160, 392, 352, 452), 0, 180, fill=255), (160, 392, 352, 452), DARKMETAL)
    windows(ic, 256, 340, 2, 14, 16, 12)
    ic.bluefill(lambda d: d.arc((140, 380, 372, 486), 20, 160, fill=(40, 140, 255, 255), width=10))
    return ic

# ---------------- PERSEUS (robotic lander) ----------------
def perseus_a():  # aeroshell entry vehicle with its cruise/transfer stage
    ic = Icon()
    ic.rect((206, 70, 306, 140), 8)
    wing(ic, 70, 86, 196, 126, 1, 4); wing(ic, 316, 86, 442, 126, 1, 4)
    ic.rect((226, 140, 286, 160), 2, DARKMETAL)
    ic.poly([(214, 164), (298, 164), (420, 300), (92, 300)])
    ic.poly([(84, 306), (428, 306), (256, 386)], DARKMETAL)
    ic.bluefill(lambda d: d.arc((70, 250, 442, 430), 25, 155, fill=(40, 140, 255, 255), width=12))
    ic.glow((256, 360), 90, 0.45)
    return ic
def perseus_b():  # InSight/Phoenix lander: three legs, two round solar arrays, descent thrusters
    ic = Icon()
    solar_round(ic, (116, 230), 92); solar_round(ic, (396, 230), 92)
    ic.poly([(190, 200), (322, 200), (342, 232), (322, 290), (190, 290), (170, 232)])
    ic.rect((232, 150, 280, 200), 6)
    ic.ellipse((214, 130, 298, 162), DARKMETAL, 'y')
    legs(ic, [[(200, 285), (150, 380)], [(312, 285), (362, 380)], [(256, 290), (256, 392)]])
    pad(ic, (150, 384)); pad(ic, (362, 384)); pad(ic, (256, 396))
    for x in (214, 298): ic.plume((x, 296), 34, 70)
    return ic
def perseus_c():  # lander with high-gain dish, arm and retro-rocket glow
    ic = Icon()
    ic.rect((176, 200, 336, 290), 10)
    ic.panel((188, 212, 324, 278), 2, 4, w=4, col=(120, 128, 142, 255))
    ic.line([(300, 200), (330, 128)], 9)
    ic.shape(lambda d: d.chord((282, 52, 402, 150), 160, 340, fill=255), (282, 52, 402, 150))
    ic.line([(200, 200), (150, 140), (110, 170)], 9); ic.rect((96, 160, 126, 188), 4)
    legs(ic, [[(186, 286), (126, 396)], [(326, 286), (386, 396)], [(256, 290), (256, 400)]])
    pad(ic, (126, 400)); pad(ic, (386, 400)); pad(ic, (256, 404))
    ic.plume((256, 300), 56, 80)
    return ic

# ---------------- ARTEMIS (crewed lunar lander) ----------------
def artemis_a():  # tall single-stage hydrolox lander (Blue Moon Mk2)
    ic = Icon()
    ic.rect((196, 130, 316, 350), 12)
    ic.rect((196, 230, 316, 240), 0, DARKMETAL)
    ic.shape(lambda d: d.pieslice((196, 60, 316, 200), 180, 360, fill=255), (196, 60, 316, 130))
    windows(ic, 256, 96, 2, 14, 18, 12)
    ic.rect((246, 160, 266, 220), 3, DARKMETAL)
    legs(ic, [[(200, 300), (120, 420)], [(312, 300), (392, 420)], [(256, 340), (256, 430)]], 12)
    pad(ic, (120, 424), 40); pad(ic, (392, 424), 40); pad(ic, (256, 434), 40)
    nozzle(ic, 256, 350, 44, 64, 30)
    ic.plume((256, 382), 64, 80)
    return ic
def artemis_b():  # wide descent stage with faceted crew cabin (Altair-like)
    ic = Icon()
    ic.poly([(206, 120), (306, 120), (330, 160), (330, 236), (182, 236), (182, 160)])
    ic.poly([(226, 140), (256, 140), (240, 170)], DARKMETAL)
    windows(ic, 270, 146, 1, 18, 22)
    ic.rect((138, 244, 374, 320), 8)
    for x in (156, 214, 272, 330): ic.ellipse((x, 254, x+30, 310), DARKMETAL, 'x')
    legs(ic, [[(146, 300), (70, 410)], [(366, 300), (442, 410)]], 13)
    ic.line([(160, 316), (230, 390)], 8); ic.line([(352, 316), (282, 390)], 8)
    pad(ic, (70, 414), 46); pad(ic, (442, 414), 46)
    nozzle(ic, 256, 320, 50, 70, 32)
    ic.plume((256, 354), 70, 80)
    ic.line([(300, 236), (300, 244)], 4)
    return ic
def artemis_c():  # squat lander: two big propellant spheres, cylinder cabin on top, ladder
    ic = Icon()
    ic.rect((206, 70, 306, 190), 14)
    windows(ic, 256, 96, 2, 14, 20, 14)
    ic.rect((216, 150, 296, 190), 4, DARKMETAL)
    ic.rect((136, 196, 376, 216), 4, DARKMETAL)
    ic.ellipse((136, 214, 254, 332)); ic.ellipse((258, 214, 376, 332))
    ic.rect((150, 332, 362, 350), 4, DARKMETAL)
    for y in range(230, 330, 18): ic.line([(372, y), (398, y)], 4)
    ic.line([(372, 220), (372, 340)], 4); ic.line([(398, 220), (398, 340)], 4)
    legs(ic, [[(150, 340), (84, 430)], [(362, 340), (428, 430)], [(256, 348), (256, 438)]], 12)
    pad(ic, (84, 434), 40); pad(ic, (428, 434), 40); pad(ic, (256, 442), 40)
    ic.plume((256, 352), 60, 70)
    return ic

# ---------------- NAVIGATION SATELLITES ----------------
def navsat_bus(ic, cx, cy, s=1.0, wings=True):
    w, h = 96*s, 110*s
    ic.rect((cx-w/2, cy-h/2, cx+w/2, cy+h/2), 6)
    ic.rect((cx-w/2+8*s, cy+h/2, cx+w/2-8*s, cy+h/2+18*s), 3, DARKMETAL)
    for i in range(3):
        for j in range(2):
            x = cx - 26*s + i*26*s; y = cy + h/2 + 22*s + j*16*s
            ic.ellipse((x-7*s, y-7*s, x+7*s, y+7*s))
    if wings:
        L = 150*s
        ic.line([(cx-w/2, cy), (cx-w/2-24*s, cy)], 6*s); ic.line([(cx+w/2, cy), (cx+w/2+24*s, cy)], 6*s)
        wing(ic, cx-w/2-24*s-L, cy-30*s, cx-w/2-24*s, cy+30*s, 2, 4)
        wing(ic, cx+w/2+24*s, cy-30*s, cx+w/2+24*s+L, cy+30*s, 2, 4)
def navsat_a():  # GPS-style bus, helix antenna array, timing pulses towards Earth
    ic = Icon(); navsat_bus(ic, 256, 190)
    for k, r in enumerate((60, 100, 140)):
        ic.bluefill(lambda d, r=r: d.arc((256-r, 290-r, 256+r, 290+r), 50, 130, fill=(40, 140, 255, 255 - 60*k), width=10))
    return ic
def navsat_b():  # the pair: two satellites on one orbit
    ic = Icon()
    for t in range(208, 336, 14):
        pass
    navsat_bus(ic, 116, 120, 0.48); navsat_bus(ic, 396, 120, 0.48)
    
    ic.bluefill(lambda d: [d.ellipse((246, 360, 266, 380), fill=(40, 140, 255, 255))])
    for a, b in (((116, 178), (250, 372)), ((396, 178), (262, 372))):
        ic.bluefill(lambda d, a=a, b=b: d.line((a, b), fill=(40, 140, 255, 200), width=5))
    return ic
def navsat_c():  # satellite with a map pin
    ic = Icon(); navsat_bus(ic, 256, 150, 0.85)
    def pin(d):
        d.ellipse((206, 280, 306, 380), fill=(40, 140, 255, 255))
        d.polygon([(212, 346), (300, 346), (256, 440)], fill=(40, 140, 255, 255))
        d.ellipse((236, 310, 276, 350), fill=(0, 0, 0, 0))
    g = Image.new('RGBA', (S, S), (0, 0, 0, 0)); pin(ImageDraw.Draw(g))
    ic.glowl.alpha_composite(g.filter(ImageFilter.GaussianBlur(8))); ic.glowl.alpha_composite(g)
    return ic

# ---------------- OBSERVATION SATELLITES ----------------
def obssat_a():  # WorldView-style: tall bus, telescope aperture down, three-panel wings
    ic = Icon()
    ic.rect((206, 96, 306, 300), 8)
    ic.rect((196, 300, 316, 330), 4, DARKMETAL)
    ic.ellipse((206, 316, 306, 360), DARKMETAL, 'x')
    ic.glow((256, 340), 34, 1.0)
    ic.line([(206, 150), (182, 150)], 6); ic.line([(306, 150), (330, 150)], 6)
    wing(ic, 54, 110, 182, 190, 2, 3); wing(ic, 330, 110, 458, 190, 2, 3)
    ic.rect((236, 66, 276, 96), 4)
    return ic
def obssat_b():  # imaging satellite and its swath on the ground
    ic = Icon()
    ic.rect((210, 70, 302, 200), 8)
    ic.rect((226, 200, 286, 226), 3, DARKMETAL)
    wing(ic, 70, 96, 196, 156, 2, 4); wing(ic, 316, 96, 442, 156, 2, 4)
    ic.line([(210, 126), (196, 126)], 6); ic.line([(302, 126), (316, 126)], 6)
    g = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(g)
    d.polygon([(240, 228), (272, 228), (380, 420), (132, 420)], fill=(40, 140, 255, 110))
    ic.glowl.alpha_composite(g.filter(ImageFilter.GaussianBlur(6)))
    ic.bluefill(lambda d: d.line(((132, 424), (380, 424)), fill=(80, 170, 255, 255), width=8))
    ic.glow((256, 230), 24, 1.0)
    return ic
def obssat_c():  # radar (SAR) satellite: big flat antenna, small bus, one wing, radar waves
    ic = Icon()
    ic.rect((120, 180, 392, 250), 4)
    d = ImageDraw.Draw(ic.base)
    for x in range(140, 392, 22): d.line((x, 186, x, 244), fill=(120, 126, 138, 255), width=3)
    ic.rect((220, 110, 292, 176), 6)
    ic.line([(256, 110), (256, 80)], 6); wing(ic, 186, 30, 326, 80, 1, 4)
    for k, r in enumerate((40, 72, 104)):
        ic.bluefill(lambda d, r=r, k=k: d.arc((256-r*1.6, 250-r, 256+r*1.6, 250+r), 35, 145, fill=(40, 140, 255, 255 - 60*k), width=9))
    return ic

# ---------------- ORBITAL DATA CENTRE ----------------
def server_slots(ic, x0, y0, x1, y1, rows, cols):
    cw = (x1-x0)/cols; ch = (y1-y0)/rows
    for i in range(cols):
        for j in range(rows):
            bx = x0 + i*cw + 4; by = y0 + j*ch + 3
            ic.bluefill(lambda d, bx=bx, by=by: d.rectangle((bx, by, bx+cw-8, by+ch-6), fill=(60, 160, 255, 255)), glow=(j % 2 == 0))
def dc_a():  # long server module, two big solar wings, white radiators
    ic = Icon()
    ic.rect((206, 50, 306, 420), 14)
    server_slots(ic, 222, 80, 290, 390, 10, 2)
    ic.line([(206, 140), (180, 140)], 8); ic.line([(306, 140), (332, 140)], 8)
    wing(ic, 30, 90, 180, 190, 2, 4); wing(ic, 332, 90, 482, 190, 2, 4)
    ic.line([(206, 330), (180, 330)], 8); ic.line([(306, 330), (332, 330)], 8)
    ic.rect((60, 296, 180, 364), 3, [(0, 0.95), (1, 0.75)]); ic.rect((332, 296, 452, 364), 3, [(0, 0.95), (1, 0.75)])
    for x in (90, 120, 150, 362, 392, 422): ic.line([(x, 300), (x, 360)], 3, (150, 156, 168, 255))
    return ic
def dc_b():  # one huge solar sheet with the server block at its centre
    ic = Icon()
    ic.panel((40, 40, 472, 472), 4, 4)
    ic.rect((150, 150, 362, 362), 14)
    server_slots(ic, 172, 176, 340, 336, 6, 3)
    return ic
def dc_c():  # four server modules around a hub, solar wings on the ends
    ic = Icon()
    for (x0, y0, x1, y1, hor) in ((216, 40, 296, 216, False), (216, 296, 296, 472, False), (40, 216, 216, 296, True), (296, 216, 472, 296, True)):
        ic.rect((x0, y0, x1, y1), 10, METAL, 'y' if hor else 'x')
        if hor: server_slots(ic, x0+16, y0+14, x1-16, y1-14, 2, 5)
        else: server_slots(ic, x0+14, y0+16, x1-14, y1-16, 5, 2)
    ic.ellipse((206, 206, 306, 306))
    ic.glow((256, 256), 30, 1.0)
    return ic

ALL = [('hestia', [hestia_a, hestia_b, hestia_c]), ('perseus', [perseus_a, perseus_b, perseus_c]),
       ('artemis', [artemis_a, artemis_b, artemis_c]), ('navsat', [navsat_a, navsat_b, navsat_c]),
       ('obssat', [obssat_a, obssat_b, obssat_c]), ('datacenter', [dc_a, dc_b, dc_c])]
if __name__ == '__main__':
    import sys
    only = sys.argv[1:] 
    for name, fns in ALL:
        if only and name not in only: continue
        for i, f in enumerate(fns):
            f().finish().save('out/%s_%s.png' % (name, 'abc'[i]))
