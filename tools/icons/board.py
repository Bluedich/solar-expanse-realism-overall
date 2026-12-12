# Review board: each concept is a row; the current (duplicate) icon first, then options A, B, C.
from PIL import Image, ImageDraw
import sys
rows = [('hestia', 'HESTIA crew capsule', 'vanilla/orbital_payload_container_120x120.png'),
        ('perseus', 'PERSEUS robotic lander', 'vanilla/iris_118x111.png'),
        ('artemis', 'ARTEMIS crewed lunar lander', 'vanilla/centaur_117x117.png'),
        ('navsat', 'Navigation satellites', 'vanilla/build_comm_sats_112x112.png'),
        ('obssat', 'Observation satellites', 'vanilla/build_space_telescope_103x97.png'),
        ('datacenter', 'Orbital data centre (+ research)', 'vanilla/build_comm_sats_112x112.png')]
if len(sys.argv) > 2: rows = [r for r in rows if r[0] in sys.argv[2:]]
sc = 2; cell = 128*sc + 20; lab = 30
W = 4*cell; H = len(rows)*(cell+lab)
b = Image.new('RGBA', (W, H), (20, 26, 36, 255)); d = ImageDraw.Draw(b)
for r, (key, title, cur) in enumerate(rows):
    y = r*(cell+lab)
    for c, (path, label) in enumerate([(cur, title + ' - NOW')] + [('out/%s_%s.png' % (key, k), 'Option ' + k.upper()) for k in 'abc']):
        im = Image.open(path).convert('RGBA'); im = im.resize((im.width*sc, im.height*sc), Image.LANCZOS)
        x = c*cell
        b.alpha_composite(im, (x+(cell-im.width)//2, y+lab+(cell-im.height)//2))
        d.text((x+8, y+8), label, fill=(230, 230, 230, 255) if c else (150, 160, 175, 255))
b.save(sys.argv[1])
