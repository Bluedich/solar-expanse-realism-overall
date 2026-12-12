# Research (tech tree) icons for the orbital construction and storage research: flat white pictograms on a
# transparent background, like the vanilla research icons (In-Orbit Production, Spin-Grav Habitation).
# Drawn as masks on a 512 canvas in 64-unit coordinates (U = 8 px), then scaled to 64x64.
# Usage: python -I storage_research.py  -> out/<key>_<a|b|c>.png and out/preview_research.png
import math
import os
from PIL import Image, ImageDraw, ImageFilter, ImageChops

S = 512
U = S / 64.0
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'out')


def u(*v):
    return [x * U for x in v]


def new():
    return Image.new('L', (S, S), 0)


def dilate(m, g):
    if g <= 0:
        return m
    b = m.filter(ImageFilter.GaussianBlur(g * U * 0.6))
    return b.point(lambda v: 255 if v > 8 else 0)


def put(base, top, gap=1.6):
    """Lay `top` over `base`, cutting a transparent gap around it (the vanilla icons separate parts this way)."""
    cut = dilate(top, gap)
    base = ImageChops.subtract(base, cut)
    return ImageChops.lighter(base, top)


def layer(fn):
    m = new()
    fn(ImageDraw.Draw(m))
    return m


# ---------- primitives (64-unit coordinates) ----------
def ring(d, cx, cy, rx, ry, w, fill=255):
    d.ellipse(u(cx - rx, cy - ry, cx + rx, cy + ry), outline=fill, width=int(w * U))


def disc(d, cx, cy, r, fill=255):
    d.ellipse(u(cx - r, cy - r, cx + r, cy + r), fill=fill)


def capsule(d, x0, y0, x1, y1, fill=255):
    r = min(x1 - x0, y1 - y0) / 2.0
    d.rounded_rectangle(u(x0, y0, x1, y1), radius=r * U, fill=fill)


def line(d, pts, w, fill=255):
    d.line([(x * U, y * U) for x, y in pts], fill=fill, width=int(w * U), joint='curve')


def poly(d, pts, fill=255):
    d.polygon([(x * U, y * U) for x, y in pts], fill=fill)


def gear(d, cx, cy, r, teeth=8, hole=0.38):
    """Small gear, as on In-Orbit Production."""
    disc(d, cx, cy, r * 0.78)
    for i in range(teeth):
        a = 2 * math.pi * i / teeth
        tw = 0.24
        p = []
        for (rr, da) in ((0.7, -tw), (1.05, -tw * 0.7), (1.05, tw * 0.7), (0.7, tw)):
            p.append((cx + r * rr * math.cos(a + da), cy + r * rr * math.sin(a + da)))
        poly(d, p)
    disc(d, cx, cy, r * hole, fill=0)


def rotated(m, deg, cx=32, cy=32):
    return m.rotate(deg, resample=Image.BICUBIC, center=(cx * U, cy * U))


def ellipse_halves(cx, cy, rx, ry, w, tilt):
    """Tilted orbit ellipse split into back (upper) and front (lower) halves, for objects sitting inside it."""
    full = layer(lambda d: ring(d, cx, cy, rx, ry, w))
    back = layer(lambda d: d.rectangle(u(0, 0, 64, cy), fill=255))
    full = rotated(full, tilt, cx, cy)
    back = rotated(back, tilt, cx, cy)
    return ImageChops.multiply(full, back), ImageChops.subtract(full, back)


def truss(d, x0, x1, yc, h, w=1.6, bays=None):
    """Horizontal lattice beam: two rails, posts and alternating diagonals (Warren truss)."""
    y0, y1 = yc - h / 2.0, yc + h / 2.0
    line(d, [(x0, y0), (x1, y0)], w)
    line(d, [(x0, y1), (x1, y1)], w)
    n = bays or max(1, int(round((x1 - x0) / h)))
    step = (x1 - x0) / float(n)
    for i in range(n + 1):
        x = x0 + i * step
        line(d, [(x, y0), (x, y1)], w)
    for i in range(n):
        xa = x0 + i * step
        if i % 2 == 0:
            line(d, [(xa, y0), (xa + step, y1)], w * 0.9)
        else:
            line(d, [(xa, y1), (xa + step, y0)], w * 0.9)


def tank_v(d, cx, y0, y1, r, bands=2):
    """Vertical propellant tank: capsule with dark bands."""
    capsule(d, cx - r, y0, cx + r, y1)
    for i in range(bands):
        y = y0 + (y1 - y0) * (i + 1) / float(bands + 1)
        d.rectangle(u(cx - r, y - 0.55, cx + r, y + 0.55), fill=0)


def tank_h(d, x0, x1, cy, r, bands=2):
    capsule(d, x0, cy - r, x1, cy + r)
    for i in range(bands):
        x = x0 + (x1 - x0) * (i + 1) / float(bands + 1)
        d.rectangle(u(x - 0.55, cy - r, x + 0.55, cy + r), fill=0)


def crate(d, x0, y0, x1, y1, ribs=3):
    """Cargo container: block with vertical ribs cut in."""
    d.rounded_rectangle(u(x0, y0, x1, y1), radius=1.2 * U, fill=255)
    inset = 1.8
    for i in range(ribs):
        x = x0 + (x1 - x0) * (i + 1) / float(ribs + 1)
        d.rectangle(u(x - 0.5, y0 + inset, x + 0.5, y1 - inset), fill=0)


def finish(m, margin=3):
    """Scale the mask into a 64x64 white icon, centred, keeping `margin` px free."""
    box = m.getbbox()
    out = Image.new('RGBA', (64, 64), (0, 0, 0, 0))
    if not box:
        return out
    crop = m.crop(box)
    w, h = crop.size
    k = (64 - 2 * margin) / float(max(w, h))
    nw, nh = max(1, int(round(w * k))), max(1, int(round(h * k)))
    a = crop.resize((nw, nh), Image.LANCZOS)
    white = Image.new('RGBA', (nw, nh), (255, 255, 255, 255))
    white.putalpha(a)
    out.alpha_composite(white, ((64 - nw) // 2, (64 - nh) // 2))
    return out


# ---------- Microgravity Construction ----------
def res_mgc_a():
    """Orbit ring with a truss beam across it, its next segment floating in, assembly gear on the ring."""
    m = layer(lambda d: ring(d, 32, 32, 27, 27, 3.2))
    beam = layer(lambda d: truss(d, 8, 38, 32, 10, 2.3, bays=3))
    beam = rotated(beam, 35)
    m = put(m, beam, 1.5)
    seg = layer(lambda d: truss(d, 43, 53, 32, 10, 2.3, bays=1))
    seg = rotated(seg, 35)
    m = put(m, seg, 1.5)
    g = layer(lambda d: gear(d, 50, 50, 7))
    m = put(m, g, 1.6)
    return finish(m)


def res_mgc_b():
    """Robotic arm (Canadarm style) holding a truss beam."""
    m = layer(lambda d: truss(d, 16, 61, 11, 10, 2.3, bays=4))
    arm = new()
    d = ImageDraw.Draw(arm)
    base = (10, 57)
    j1 = (13, 37)
    j2 = (33, 43)
    eff = (40, 25)
    d.rounded_rectangle(u(2, 55, 18, 61), radius=1.0 * U, fill=255)
    line(d, [base, j1], 5.0)
    line(d, [j1, j2], 4.4)
    line(d, [j2, eff], 4.0)
    for (x, y), r in ((base, 4.0), (j1, 4.0), (j2, 3.8)):
        disc(d, x, y, r)
    for (x, y), r in ((j1, 1.5), (j2, 1.4)):
        disc(d, x, y, r, fill=0)
    # end effector: a claw gripping the beam's lower rail
    line(d, [(34.5, 23), (45.5, 23)], 3.0)
    line(d, [(35, 23), (35, 19.5)], 2.4)
    line(d, [(45, 23), (45, 19.5)], 2.4)
    m = put(m, arm, 1.3)
    return finish(m)


def res_mgc_c():
    """Segmented ring under assembly: five segments in place, the sixth floating in."""
    m = new()
    d = ImageDraw.Draw(m)
    w = int(7 * U)
    miss = 315
    for k in range(6):
        c = miss + 60 * k
        if k == 0:
            continue
        d.arc(u(6, 6, 58, 58), start=c - 27, end=c + 27, fill=255, width=w)
    off = 6.0
    t = math.radians(miss)
    ox, oy = off * math.cos(t), off * math.sin(t)
    d.arc(u(6 + ox, 6 + oy, 58 + ox, 58 + oy), start=miss - 25, end=miss + 25, fill=255, width=w)
    # hub with three spokes
    disc(d, 32, 32, 6.5)
    disc(d, 32, 32, 2.4, fill=0)
    for a in (15, 135, 255):
        t = math.radians(a)
        line(d, [(32 + 6 * math.cos(t), 32 + 6 * math.sin(t)), (32 + 20 * math.cos(t), 32 + 20 * math.sin(t))], 2.6)
    return finish(m)


# ---------- Orbital Storage I ----------
def res_os1_a():
    """One propellant tank inside an orbit ring, a small craft on the ring."""
    m = layer(lambda d: ring(d, 32, 32, 27, 27, 3.2))
    t = layer(lambda d: tank_v(d, 32, 14, 50, 9, bands=2))
    m = put(m, t, 1.8)
    s = layer(lambda d: (disc(d, 51, 13, 4.2), disc(d, 51, 13, 1.6, fill=0)))
    m = put(m, s, 1.6)
    return finish(m)


def _docked_tanks(cols, length=38, bands=2):
    """Upright tanks side by side (centre x, radius) on one docking ring at the top, then tilted 45 degrees."""
    t = new()
    d = ImageDraw.Draw(t)
    y0 = 32 - length / 2.0 + 4
    for (cx, r) in cols:
        tank_v(d, cx, y0, y0 + length, r, bands=bands)
    for i in range(len(cols) - 1):
        xg = (cols[i][0] + cols[i][1] + cols[i + 1][0] - cols[i + 1][1]) / 2.0
        d.rectangle(u(xg - 1.1, y0, xg + 1.1, y0 + length), fill=0)
    left = cols[0][0] - cols[0][1]
    right = cols[-1][0] + cols[-1][1]
    d.rectangle(u(left + 3, y0 - 4, right - 3, y0 + 1), fill=255)
    d.rounded_rectangle(u(left - 2.5, y0 - 8.5, right + 2.5, y0 - 4), radius=1.2 * U, fill=255)
    return rotated(t, -45)


def _orbit_around(obj, rx=31):
    back, front = ellipse_halves(32, 34, rx, 8.5, 2.4, -28)
    m = put(back, obj, 1.6)
    return put(m, front, 1.4)


def res_os1_b():
    """Tank with a docking ring at its end, tilted like a station, a tilted orbit around it."""
    return finish(_orbit_around(_docked_tanks([(32, 8.5)])))


def res_os1_c():
    """Cargo container and a tank side by side, docking port on top, an orbit arc below."""
    m = new()
    d = ImageDraw.Draw(m)
    crate(d, 8, 20, 34, 50, ribs=3)
    capsule(d, 38, 16, 56, 50)
    d.rectangle(u(38, 26.5, 56, 27.7), fill=0)
    d.rectangle(u(38, 38.3, 56, 39.5), fill=0)
    d.rectangle(u(17, 14, 25, 20), fill=255)
    d.rectangle(u(14, 10, 28, 13), fill=255)
    o = layer(lambda dd: dd.arc(u(-4, 52, 68, 80), start=200, end=340, fill=255, width=int(2.8 * U)))
    m = put(m, o, 1.4)
    return finish(m)


# ---------- Orbital Storage II ----------
def res_os2_a():
    """Three tanks clustered inside the orbit ring (the bigger form of Orbital Storage I a)."""
    m = layer(lambda d: ring(d, 32, 32, 27, 27, 3.2))
    t = new()
    d = ImageDraw.Draw(t)
    tank_v(d, 17.5, 20, 46, 5.4, bands=1)
    tank_v(d, 46.5, 20, 46, 5.4, bands=1)
    m = put(m, t, 1.8)
    mid = layer(lambda d: tank_v(d, 32, 12, 52, 7.6, bands=2))
    m = put(m, mid, 1.4)
    s = layer(lambda d: (disc(d, 51, 13, 4.2), disc(d, 51, 13, 1.6, fill=0)))
    m = put(m, s, 1.6)
    return finish(m)


def res_os2_b():
    """Three tanks on one docking ring, a tilted orbit around them (the bigger form of Orbital Storage I b)."""
    return finish(_orbit_around(_docked_tanks([(18.5, 6), (32, 6.6), (45.5, 6)], bands=0), rx=36))


def res_os2_c():
    """Stacked containers and a tall tank over an orbit arc (the bigger form of Orbital Storage I c)."""
    m = new()
    d = ImageDraw.Draw(m)
    crate(d, 4, 30, 24, 52, ribs=2)
    crate(d, 27, 30, 47, 52, ribs=2)
    crate(d, 15, 6, 35, 27, ribs=2)
    capsule(d, 50, 6, 62, 52)
    d.rectangle(u(50, 20.5, 62, 21.7), fill=0)
    d.rectangle(u(50, 36.3, 62, 37.5), fill=0)
    d.rectangle(u(35, 13, 50, 19), fill=255)
    o = layer(lambda dd: dd.arc(u(-6, 55, 70, 83), start=200, end=340, fill=255, width=int(2.8 * U)))
    m = put(m, o, 1.4)
    return finish(m)


KEYS = ['res_mgc', 'res_os1', 'res_os2']


def preview(icons):
    bg = (20, 26, 36, 255)
    ref = Image.open(os.path.join(HERE, 'vanilla', 'icon_In-Orbit Production_58x58.png')).convert('RGBA')
    cell = 64 * 3 + 16
    small = 90
    W = 4 * cell + 4 * small + 20
    H = len(KEYS) * cell + 10
    sheet = Image.new('RGBA', (W, H), bg)
    d = ImageDraw.Draw(sheet)
    for r, key in enumerate(KEYS):
        y = 5 + r * cell
        imgs = [ref] + [icons[key + '_' + x] for x in 'abc']
        for c, im in enumerate(imgs):
            big = im.resize((im.width * 3, im.height * 3), Image.LANCZOS)
            sheet.alpha_composite(big, (8 + c * cell + (192 - big.width) // 2, y + (192 - big.height) // 2))
            # 1x inside a node-like circle
            cx = 4 * cell + 10 + c * small + small // 2
            cy = y + cell // 2
            d.ellipse((cx - 40, cy - 40, cx + 40, cy + 40), fill=(52, 58, 68, 255), outline=(110, 120, 135, 255), width=3)
            sm = im.resize((int(im.width * 0.85), int(im.height * 0.85)), Image.LANCZOS)
            sheet.alpha_composite(sm, (cx - sm.width // 2, cy - sm.height // 2))
    sheet.save(os.path.join(OUT, 'preview_research.png'))


def main():
    if not os.path.isdir(OUT):
        os.makedirs(OUT)
    icons = {}
    g = globals()
    for key in KEYS:
        for x in 'abc':
            name = key + '_' + x
            im = g[name]()
            im.save(os.path.join(OUT, name + '.png'))
            icons[name] = im
    preview(icons)
    print('wrote', len(icons), 'icons and preview_research.png to', OUT)


if __name__ == '__main__':
    main()
