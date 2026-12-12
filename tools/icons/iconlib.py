# Procedural icon toolkit in Solar Expanse's style: silver gradient bodies, outlined grid solar panels,
# blue glow accents. Draw upright on a 512 canvas (engine at the bottom), then finish() rotates it to the
# game's 45-degree pose and scales it to 128 px.
from PIL import Image, ImageDraw, ImageFilter, ImageChops
import math
S = 512
BLUE = (30, 130, 255)
YELLOW = (255, 200, 40)
GREEN = (40, 220, 110)
def lerp(a, b, t): return a + (b - a) * t
def ramp(stops, t):
    for i in range(len(stops) - 1):
        t0, v0 = stops[i]; t1, v1 = stops[i + 1]
        if t <= t1:
            return lerp(v0, v1, (t - t0) / (t1 - t0) if t1 > t0 else 0)
    return stops[-1][1]
METAL = [(0, 0.80), (0.28, 1.0), (0.55, 0.82), (1, 0.52)]
DARKMETAL = [(0, 0.55), (0.3, 0.70), (1, 0.32)]
class Icon:
    def __init__(self):
        self.base = Image.new('RGBA', (S, S), (0, 0, 0, 0))
        self.glowl = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    def _grad(self, box, stops, axis, tint=(1, 1, 1)):
        x0, y0, x1, y1 = [int(v) for v in box]
        w = max(1, x1 - x0); h = max(1, y1 - y0)
        g = Image.new('RGBA', (S, S), (0, 0, 0, 0))
        px = g.load()
        for y in range(max(0, y0), min(S, y1 + 1)):
            for x in range(max(0, x0), min(S, x1 + 1)):
                if axis == 'x': t = (x - x0) / w
                elif axis == 'y': t = (y - y0) / h
                else: t = ((x - x0) / w + (y - y0) / h) / 2
                v = ramp(stops, t)
                px[x, y] = (int(min(255, 255 * v * tint[0])), int(min(255, 255 * v * tint[1])), int(min(255, 255 * v * tint[2])), 255)
        return g
    def shape(self, draw_fn, box, stops=METAL, axis='x', tint=(1, 1, 1.03)):
        m = Image.new('L', (S, S), 0)
        draw_fn(ImageDraw.Draw(m))
        g = self._grad(box, stops, axis, tint)
        self.base.paste(g, (0, 0), m)
    def rect(self, box, r=0, stops=METAL, axis='x'):
        self.shape(lambda d: d.rounded_rectangle(box, r, fill=255), box, stops, axis)
    def ellipse(self, box, stops=METAL, axis='x'):
        self.shape(lambda d: d.ellipse(box, fill=255), box, stops, axis)
    def poly(self, pts, stops=METAL, axis='x'):
        xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
        self.shape(lambda d: d.polygon(pts, fill=255), (min(xs), min(ys), max(xs), max(ys)), stops, axis)
    def line(self, pts, w, col=(205, 208, 214, 255)):
        ImageDraw.Draw(self.base).line(pts, fill=col, width=int(w), joint='curve')
    def cut(self, fn):
        # erase (transparent gaps between parts)
        m = Image.new('L', (S, S), 0); fn(ImageDraw.Draw(m))
        a = self.base.getchannel('A'); a = ImageChops.subtract(a, m); self.base.putalpha(a)
    def dark(self, fn, col=(60, 66, 78, 255)):
        fn(ImageDraw.Draw(self.base), col)
    def panel(self, box, rows, cols, solid=False, w=5, col=(200, 203, 210, 255)):
        d = ImageDraw.Draw(self.base)
        x0, y0, x1, y1 = box
        if solid:
            cw = (x1 - x0) / cols; ch = (y1 - y0) / rows
            for i in range(cols):
                for j in range(rows):
                    v = 150 + int(40 * (1 - (i + j) / (rows + cols)))
                    d.rectangle((x0 + i * cw + 2, y0 + j * ch + 2, x0 + (i + 1) * cw - 3, y0 + (j + 1) * ch - 3), fill=(v, v, v + 6, 255))
            return
        d.rectangle(box, outline=col, width=w)
        for i in range(1, cols):
            x = x0 + (x1 - x0) * i / cols; d.line((x, y0, x, y1), fill=col, width=w)
        for j in range(1, rows):
            y = y0 + (y1 - y0) * j / rows; d.line((x0, y, x1, y), fill=col, width=w)
    def glow(self, c, r, strength=1.0, col=BLUE):
        g = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(g)
        d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=col + (int(255 * strength),))
        g = g.filter(ImageFilter.GaussianBlur(r * 0.6))
        self.glowl.alpha_composite(g)
        d = ImageDraw.Draw(self.glowl)
        rc = r * 0.18
        d.ellipse((c[0] - rc, c[1] - rc, c[0] + rc, c[1] + rc), fill=(190, 225, 255, int(230 * strength)))
    def flare(self, c, size, thick=6, col=BLUE):
        # star flare; the game colours it by placement: BLUE orbit and ships, YELLOW surface, GREEN station modules
        light = tuple(min(255, int(v + (255 - v) * 0.45)) for v in col)
        g = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(g)
        for dx, dy in ((1, 0), (0, 1)):
            d.polygon([(c[0] - dx * size, c[1] - dy * size), (c[0] + dy * thick, c[1] + dx * thick), (c[0] + dx * size, c[1] + dy * size), (c[0] - dy * thick, c[1] - dx * thick)], fill=light + (255,))
        g2 = g.filter(ImageFilter.GaussianBlur(4))
        self.glowl.alpha_composite(g2); self.glowl.alpha_composite(g)
        self.glow(c, size * 0.45, 0.9, col)
    def bluefill(self, fn, glow=True):
        g = Image.new('RGBA', (S, S), (0, 0, 0, 0)); fn(ImageDraw.Draw(g))
        if glow: self.glowl.alpha_composite(g.filter(ImageFilter.GaussianBlur(7)))
        self.glowl.alpha_composite(g)
    def plume(self, c, w, length):
        # engine glow below a nozzle at c (pointing down)
        g = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(g)
        d.polygon([(c[0] - w / 2, c[1]), (c[0] + w / 2, c[1]), (c[0], c[1] + length)], fill=BLUE + (255,))
        g = g.filter(ImageFilter.GaussianBlur(w * 0.3))
        self.glowl.alpha_composite(g)
        self.flare((c[0], c[1] + w * 0.12), w * 0.75, max(3, w * 0.07))
    def finish(self, angle=-45, size=128, pad=4):
        img = self.base.copy()
        img.alpha_composite(self.glowl)
        big = Image.new('RGBA', (S * 2, S * 2), (0, 0, 0, 0)); big.paste(img, (S // 2, S // 2))
        # premultiply to avoid dark fringes when rotating
        r = big.rotate(angle, resample=Image.BICUBIC)
        bb = r.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox()
        r = r.crop(bb)
        k = (size - 2 * pad) / max(r.width, r.height)
        r = r.resize((max(1, round(r.width * k)), max(1, round(r.height * k))), Image.LANCZOS)
        out = Image.new('RGBA', (size, size), (0, 0, 0, 0))
        out.paste(r, ((size - r.width) // 2, (size - r.height) // 2))
        return out
