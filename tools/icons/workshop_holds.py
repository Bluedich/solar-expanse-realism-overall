# Realistic Holds' Workshop preview options (the user's requests, 2026-12-16: show that the crew compartments are gone,
# the compartment icon with a red cross, but small: the focus stays on the holds). Three 1024 px layouts and a sheet in
# plugins/RealisticHolds/workshop/. Needs Pillow and the vanilla sprite (python extract.py <sharedassets0.assets>
# module_crew_compartment_large vanilla).
#   python workshop_holds.py
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import os
HERE = os.path.dirname(os.path.abspath(__file__))
WS = os.path.join(HERE, '..', '..', 'plugins', 'RealisticHolds', 'workshop')
S = 1024
RED = (232, 44, 44, 255)
YELLOW = (255, 206, 60, 255)
TEAL = (51, 173, 158, 255)
FONT = 'C:/Windows/Fonts/bahnschrift.ttf'


def font(size, weight='Bold'):
    f = ImageFont.truetype(FONT, size)
    try: f.set_variation_by_name(weight)
    except Exception: pass
    return f


def compartment(size):
    im = Image.open(os.path.join(HERE, 'vanilla', 'module_crew_compartment_large_92x94.png')).convert('RGBA')
    k = size / max(im.size)
    return im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)


def shot():
    return Image.open(os.path.join(WS, 'screenshot_2.png')).convert('RGBA')


def fit(im, w, h):
    k = min(w / im.width, h / im.height)
    return im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)


def glow(canvas, shape_fn, color, radius):
    """Draws shape_fn on a layer, blurs it into a glow under the shape."""
    layer = Image.new('RGBA', canvas.size, (0, 0, 0, 0))
    shape_fn(ImageDraw.Draw(layer), color)
    g = layer.filter(ImageFilter.GaussianBlur(radius))
    canvas.alpha_composite(g)
    canvas.alpha_composite(layer)


def red_cross(canvas, box, width):
    x0, y0, x1, y1 = box
    def shape(d, c):
        d.line([(x0, y0), (x1, y1)], fill=c, width=width)
        d.line([(x1, y0), (x0, y1)], fill=c, width=width)
        for (x, y) in [(x0, y0), (x1, y1), (x1, y0), (x0, y1)]:
            d.ellipse([x - width / 2, y - width / 2, x + width / 2, y + width / 2], fill=c)
    # dark outline, then the red stroke with a glow
    out = Image.new('RGBA', canvas.size, (0, 0, 0, 0))
    def outline(d, c):
        d.line([(x0, y0), (x1, y1)], fill=c, width=width + 14)
        d.line([(x1, y0), (x0, y1)], fill=c, width=width + 14)
    outline(ImageDraw.Draw(out), (0, 0, 0, 200))
    canvas.alpha_composite(out.filter(ImageFilter.GaussianBlur(3)))
    glow(canvas, shape, RED, 18)


def no_sign(canvas, cx, cy, r, width):
    def shape(d, c):
        d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=c, width=width)
        o = r * 0.7071 - width * 0.2
        d.line([(cx - o, cy - o), (cx + o, cy + o)], fill=c, width=width)
    glow(canvas, shape, RED, 16)


def text_center(d, cx, y, s, f, fill, stroke=0, stroke_fill=(0, 0, 0, 255), spacing=0):
    if spacing:
        widths = [d.textlength(ch, font=f) for ch in s]
        total = sum(widths) + spacing * (len(s) - 1)
        x = cx - total / 2
        for ch, w in zip(s, widths):
            d.text((x, y), ch, font=f, fill=fill, stroke_width=stroke, stroke_fill=stroke_fill)
            x += w + spacing
        return
    w = d.textlength(s, font=f)
    d.text((cx - w / 2, y), s, font=f, fill=fill, stroke_width=stroke, stroke_fill=stroke_fill)


def background(top=(16, 23, 31), bottom=(4, 6, 9)):
    bg = Image.new('RGBA', (S, S))
    d = ImageDraw.Draw(bg)
    for y in range(S):
        t = y / (S - 1)
        d.line([(0, y), (S, y)], fill=tuple(round(a + (b - a) * t) for a, b in zip(top, bottom)) + (255,))
    return bg


def framed(canvas, im, x, y, color=TEAL):
    sh = Image.new('RGBA', canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).rectangle([x + 8, y + 12, x + im.width + 8, y + im.height + 12], fill=(0, 0, 0, 170))
    canvas.alpha_composite(sh.filter(ImageFilter.GaussianBlur(10)))
    canvas.alpha_composite(im, (x, y))
    ImageDraw.Draw(canvas).rectangle([x - 2, y - 2, x + im.width + 1, y + im.height + 1], outline=color, width=3)


def badge(canvas, x, y, size, caption=None, cap_font=None):
    """The crew compartment, small and crossed out in red; an optional caption to its right."""
    comp = compartment(size)
    canvas.alpha_composite(comp, (x, y))
    m = size * 0.08
    red_cross(canvas, (x + m, y + m, x + comp.width - m, y + comp.height - m), max(8, round(size * 0.11)))
    if caption:
        d = ImageDraw.Draw(canvas)
        f = cap_font or font(34, 'Regular')
        d.text((x + comp.width + 22, y + comp.height / 2), caption, font=f, fill=(225, 230, 235, 255), anchor='lm')


def option_a():
    """Title and tagline on top, the variants large, a small badge line under them."""
    c = background()
    d = ImageDraw.Draw(c)
    text_center(d, S / 2, 52, 'REALISTIC HOLDS', font(80), (255, 255, 255, 255), spacing=10)
    d.rectangle([S / 2 - 150, 162, S / 2 + 150, 167], fill=TEAL)
    text_center(d, S / 2, 188, 'Specialized ships to carry each type of resource',
                font(36, 'Regular'), (168, 176, 184, 255))
    sc = fit(shot(), 880, 600)
    framed(c, sc, round(S / 2 - sc.width / 2), 262)
    y = 262 + sc.height + 46
    cap = 'No more crew compartments'
    f = font(34, 'Regular')
    w = 86 + 22 + ImageDraw.Draw(c).textlength(cap, font=f)
    badge(c, round(S / 2 - w / 2), y, 86, cap, f)
    return c


def option_b():
    """The variants over a blurred copy of themselves; the title in a band; the badge as a corner sticker."""
    sc = shot()
    k = max(S / sc.width, S / sc.height)
    bg = sc.resize((round(sc.width * k), round(sc.height * k)), Image.LANCZOS).filter(ImageFilter.GaussianBlur(14))
    c = Image.new('RGBA', (S, S))
    c.alpha_composite(bg, (round((S - bg.width) / 2), round((S - bg.height) / 2)))
    c.alpha_composite(Image.new('RGBA', (S, S), (0, 0, 0, 150)))
    fg = fit(sc, 900, 640)
    framed(c, fg, round(S / 2 - fg.width / 2), 60)
    band = Image.new('RGBA', (S, 260), (0, 0, 0, 0))
    bd = ImageDraw.Draw(band)
    for yy in range(260):
        bd.line([(0, yy), (S, yy)], fill=(2, 4, 6, round(245 * min(1, yy / 90))))
    c.alpha_composite(band, (0, S - 260))
    d = ImageDraw.Draw(c)
    text_center(d, S / 2, S - 196, 'REALISTIC HOLDS', font(84), (255, 255, 255, 255), spacing=10)
    text_center(d, S / 2, S - 92, 'Specialized ships to carry each type of resource', font(34, 'Regular'), TEAL)
    # a pill under the screenshot: the badge and "no crew compartments"
    cap = 'No more crew compartments'
    f = font(32)
    pw = 20 + 64 + 18 + ImageDraw.Draw(c).textlength(cap, font=f) + 28
    ph = 88
    px, py = round(S / 2 - pw / 2), 60 + fg.height + 34
    plate = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(plate).rounded_rectangle([px, py, px + pw, py + ph], ph / 2, fill=(8, 10, 14, 235), outline=(150, 40, 40, 255), width=2)
    c.alpha_composite(plate)
    badge(c, px + 20, py + 12, 64, cap, f)
    return c


def option_c():
    """The game's tooltip look: the variants large on top, the title in a black panel with the badge inside."""
    c = background((8, 11, 15), (20, 28, 36))
    sc = fit(shot(), S - 64, 620)
    y0 = round((S - (sc.height + 36 + 250)) / 2)   # screenshot, gap and the 250 px panel, centred together
    c.alpha_composite(sc, (round(S / 2 - sc.width / 2), y0))
    top = y0 + sc.height + 36
    panel = [36, top, S - 36, top + 250]
    d = ImageDraw.Draw(c)
    d.rectangle(panel, fill=(0, 0, 0, 250), outline=TEAL, width=2)
    d.ellipse([panel[2] - 20, panel[1] + 12, panel[2] - 13, panel[1] + 19], fill=(255, 210, 90, 255))
    text_center(d, S / 2, top + 30, 'REALISTIC HOLDS', font(80), (255, 255, 255, 255), spacing=10)
    d.line([(panel[0], top + 138), (panel[2], top + 138)], fill=(60, 66, 72, 255), width=2)
    cap = 'No more crew compartments'
    f = font(32, 'Regular')
    w = 70 + 22 + d.textlength(cap, font=f)
    badge(c, round(S / 2 - w / 2), top + 156, 70, cap, f)
    return c


def main():
    opts = {'A': option_a(), 'B': option_b(), 'C': option_c()}
    for k, im in opts.items():
        p = os.path.join(WS, 'preview_%s.png' % k)
        im.convert('RGB').save(p, optimize=True)
        print(p, os.path.getsize(p) // 1024, 'KB')
    board = Image.new('RGB', (3 * 480 + 4 * 24, 480 + 90), (30, 30, 34))
    d = ImageDraw.Draw(board)
    for n, (k, im) in enumerate(opts.items()):
        x = 24 + n * (480 + 24)
        board.paste(im.convert('RGB').resize((480, 480), Image.LANCZOS), (x, 66))
        text_center(d, x + 240, 14, k, font(34), (255, 255, 255))
    board.save(os.path.join(WS, 'preview_board.png'))


if __name__ == '__main__':
    main()
