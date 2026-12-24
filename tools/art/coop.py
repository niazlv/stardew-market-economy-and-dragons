"""Co-op fight: the dough lump and the ice block around a caught player (whole, cracked, torn) and the chain links. Sheet 112×80.
The inside of the ice block is a sparse grid of transparent pixels: you can see the player behind the ice, with no semi-transparency."""
import math, sys
import numpy as np
from pix import *

LINE = rgb('#5a2432'); INNER = rgb('#a56a62'); DOUGH = ramp('#a56a62', '#cf9670', '#e9c088', '#f8e1ae', '#fffbe4'); HOLE = rgb('#8a4a4a')
IL = rgb('#233a7a'); II = rgb('#4c74b8'); ICE = ramp('#5b86c8', '#78a9dc', '#a4dcf4', '#d4f2fc', '#f8ffff'); STEEL = ramp('#4a4862', '#77758f', '#a9a8bd', '#dcdce8'); SL = rgb('#241c34')
W, H = 32, 38


def dough(torn):
    """The lump hugs whoever stands in it: wide bottom, puffed sides, a lumpy top."""
    f = Frame(W, H); by = 36; z = np.zeros(f.X.shape)
    for x, y, rx, ry, d in ((16, 28, 13.2, 8.2, 0), (16, 20, 12.4, 11, 1), (16.2, 12.4, 11, 8.6, 1.2), (7, 30, 5.4, 5, 2.4), (24.6, 29.6, 5.6, 5.4, 2.4), (16, 31.4, 7, 4.6, 3.2), (7.6, 18.4, 4.6, 5, 2.6), (24.6, 17.6, 4.4, 5, 2.4), (10.4, 8, 4.8, 4.2, 2.6), (20.4, 6.6, 5.2, 4.4, 2.2)):
        q = ((f.X - x) / rx) ** 2 + ((f.Y - y) / ry) ** 2; z = np.maximum(z, np.where(q < 1, math.sqrt(rx * ry) * np.sqrt(np.clip(1 - q, 0, 1)) + d + 3, 0))
    m = (z > 0) & (f.Y < by); zz = ndi.gaussian_filter(z, .8 * SS); gy, gx = np.gradient(zz, 1 / SS); s = (-gx * LIGHT[0] - gy * LIGHT[1] + LIGHT[2]) / np.sqrt(1 + gx * gx + gy * gy) + .08
    f.put(Part(m, s), DOUGH, LINE, INNER)
    # Folds and bubbles, so it reads as dough, not stone.
    for pts in (((7, 23), (11, 25), (15, 25)), ((19, 22), (23, 23), (26, 21)), ((11, 12), (15, 13.4), (20, 12))): f.stroke(pts, INNER, True); f.stroke([(x, y + 1) for x, y in pts], DOUGH[3], True)
    P = {'i': INNER, 'h': DOUGH[4], 'd': DOUGH[1]}
    for x, y in ((6, 27), (24, 26), (11, 17), (22, 11)): f.stamp(x, y, ['.ii.', 'ihdi', '.ii.'], P, True)
    # Holes from hits: through them you can see someone is inside.
    for x, y, r in (((12, 18, 3), (21, 27, 2.4)) if torn == 1 else ((12, 17, 4.4), (21, 26, 3.8), (9, 28, 2.8), (20, 11, 2.8)) if torn == 2 else ()):
        yy, xx = np.mgrid[0:H, 0:W]; d = np.hypot((xx + .5 - x) * (1 + .2 * np.sin(yy)), yy + .5 - y); f.rgb[(d < r + 1) & f.a] = INNER; f.rgb[(d < r) & f.a] = HOLE; core = (d < r - 1.3) & f.a; f.a[core] = False
        for k in range(3): a = k * 2.1 + x; f.stroke([(x + math.cos(a) * r, y + math.sin(a) * r), (x + math.cos(a) * (r + 3), y + math.sin(a) * (r + 3))], INNER, True)
    return f.image()


def ice(torn):
    f = Frame(W, H); out = [(4, 36), (2.4, 25), (4.6, 12), (9, 5), (13, 6.4), (17, 1.8), (22, 4.4), (27, 12), (29.6, 24), (28, 36)]
    f.put(f.shape(out, 6, 0, smooth=False), ICE, IL, II)
    # Facets: light on the left, dark on the right, and a grid inside.
    face = f.down(f.poly([(9, 32), (7.6, 22), (10, 12), (15, 9), (21, 10), (24, 20), (23, 32)]).astype(float)) > .5; yy, xx = np.mgrid[0:H, 0:W]
    f.rgb[face] = ICE[2]; f.a[face & ((xx + yy) % 2 == 0)] = False
    for pts, c in ((((9, 5), (10, 12), (7, 22), (9, 32)), ICE[4]), (((10, 12), (15, 9), (21, 10)), ICE[4]), (((22, 5), (21, 10), (24, 20), (23, 32), (26, 36)), II), (((9, 32), (23, 32)), ICE[3]), (((17, 2), (15, 9)), ICE[3])): f.stroke(pts, c, False)
    for x, y in ((11, 16), (12, 15), (13, 14), (11, 20), (12, 19), (13, 18), (14, 17), (19, 26), (20, 25), (21, 24)): f.dot(x, y, ICE[4])
    # Icicles at the base.
    for x, h in ((3, 5), (7, 3), (26, 4), (29, 6)): f.put(f.shape([(x - 1.8, 36.5), (x, 36 - h), (x + 1.8, 36.5)], 1.6, .1, smooth=False), ICE, IL, II, cov=.4)
    cracks = [((16, 9), (14, 14), (17, 18), (14, 23)), ((17, 18), (21, 20), (23, 25))]
    if torn == 2: cracks += [((14, 14), (9, 16), (5, 15)), ((14, 23), (16, 28), (13, 33)), ((14, 23), (9, 26), (6, 31)), ((21, 20), (25, 16), (27, 13)), ((16, 28), (21, 31))]
    for c in cracks if torn else (): f.stroke([(x + 1, y) for x, y in c], ICE[4], False); f.stroke(c, IL, False)
    if torn == 2:
        for x, y in ((24, 6), (5, 11), (27, 19)): f.a[y:y + 3, x:x + 3] = False
    return f.image()


def link():
    f = Frame(11, 7); f.put(f.shape([(1.2, 3.5), (2.6, 1.2), (8.4, 1.2), (9.8, 3.5), (8.4, 5.8), (2.6, 5.8)], 1.6, .15), STEEL, SL, STEEL[0]); f.a[3, 3:8] = False; f.rgb[2, 3:8] = STEEL[1]; f.rgb[4, 3:8] = SL; g = Frame(11, 3); g.put(g.tube([(1.4, 1.5, .8), (9.6, 1.5, .8)], 6, .1), STEEL, SL, None, cov=.4); return f.image(), g.image()


im = Image.new('RGBA', (112, 80))
for i in range(3): im.paste(dough(i), (i * W, 0)); im.paste(ice(i), (i * W, 40))
a, b = link(); im.paste(a, (96, 0)); im.paste(b, (96, 8)); im.save(sys.argv[1])
if len(sys.argv) > 2: Image.alpha_composite(Image.new('RGBA', im.size, '#6a9a4a'), im).resize((im.width * 7, im.height * 7), 0).save(sys.argv[2])
