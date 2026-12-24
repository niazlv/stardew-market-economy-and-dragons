"""Mother Dough: a sponge dough from the Joja vat. The body lives in its own coordinates (u sideways, v up), so everything
floating in it sways with the dough. The crooked vat lid stays on its own and lags behind the jump."""
import math, sys
import numpy as np
from pix import *

LINE = rgb('#5a2432'); INNER = rgb('#a56a62')
DOUGH = ramp('#a56a62', '#cf9670', '#e9c088', '#f8e1ae', '#fffbe4')
BLUE = ramp('#23427e', '#3a6fc4', '#74b4ee'); METAL = ramp('#8d8ba0', '#cfd2d6', '#fffbe4'); CARROT = ramp('#cf6a36', '#f09a4c'); LEAF = rgb('#829a48')
MOUTH = LINE; TONGUE = rgb('#d8606a'); WHITE = DOUGH[4]; DARK = rgb('#3a1a28')
P = {'l': LINE, 'i': INNER, 'k': DARK, 'w': WHITE, 'm': MOUTH, 't': TONGUE, 'd': DOUGH[1], 'e': DOUGH[2], 'f': DOUGH[3], 'h': DOUGH[4], 'b': BLUE[0], 'B': BLUE[1], 's': BLUE[2], 'o': CARROT[1]}
FONT = {'J': ['..w', '..w', 'w.w', '.w.'], 'O': ['.w.', 'w.w', 'w.w', '.w.'], 'A': ['.w.', 'w.w', 'www', 'w.w']}
# dough lumps: center (u, v), radii as fractions of half-width and height, bulge toward the viewer
SIT = [(.02, .8, .64, .22, -1), (0, .6, .84, .34, 0), (-.5, .42, .5, .28, .6), (.54, .4, .48, .28, .6), (0, .34, .86, .3, 1.4), (-.5, .17, .52, .2, 2), (.54, .16, .5, .2, 2), (.02, .13, .66, .18, 3), (-.93, .05, .14, .08, 2), (.94, .05, .14, .08, 2), (-.4, .04, .24, .08, 3.6), (.42, .04, .26, .09, 3.6)]
AIR = [(.02, .8, .66, .22, -1), (0, .6, .88, .34, 0), (-.5, .42, .5, .28, .6), (.54, .4, .48, .28, .6), (0, .33, .92, .3, 1.4), (-.4, .19, .48, .19, 2), (.44, .18, .46, .19, 2), (.02, .14, .62, .16, 3)]
rs = np.random.RandomState(7); NOISE = ndi.gaussian_filter(rs.rand(64, 64), 2.2, mode='wrap'); NOISE = (NOISE - NOISE.mean()) / NOISE.std()


class Blob:
    """w is half-width, h is height, cx and by are the bottom middle, sway is the top's tilt, ph is the wobble phase."""
    def __init__(s, w, h, cx=32, by=61.6, sway=0, ph=0, rip=.03, set=SIT): s.w, s.h, s.cx, s.by, s.sway, s.ph, s.rip, s.set = w, h, cx, by, sway, ph, rip, set
    def mid(s, v): return s.cx + s.sway * np.maximum(v, 0) ** 1.6
    def at(s, u, v): return s.mid(v) + u * s.w * (1 - .3 * v), s.by - v * s.h


def body(f, B, shade=None):
    z = np.zeros(f.X.shape); bot = B.by
    for i, (u, v, ru, rv, d) in enumerate(B.set):
        k = B.rip * math.sin(B.ph + i * 1.9) * min(1, v * v * 9);  # the sole is stuck and doesn't slide
        x, y = B.mid(v) + u * B.w * (1 + k), B.by - v * B.h * (1 - k); rx, ry = ru * B.w * (1 + k), max(2.2, rv * B.h * (1 - k * .8))
        q = ((f.X - x) / rx) ** 2 + ((f.Y - y) / ry) ** 2; z = np.maximum(z, np.where(q < 1, math.sqrt(rx * min(ry, rx)) * np.sqrt(np.clip(1 - q, 0, 1)) + d + 3, 0))
    m = (z > 0) & (f.Y < bot); zz = ndi.gaussian_filter(np.where(m, z, 0), .8 * SS) / np.maximum(ndi.gaussian_filter(m.astype(float), .8 * SS), .05)
    gy, gx = np.gradient(zz, 1 / SS); s = (-gx * LIGHT[0] - gy * LIGHT[1] + LIGHT[2]) / np.sqrt(1 + gx * gx + gy * gy)
    V = (B.by - f.Y) / B.h; U = (f.X - B.mid(V)) / B.w; n = NOISE[(V * 40).astype(int) % 64, (U * 26 + 32).astype(int) % 64]
    s = s + .07 * n - .22 * np.clip(U, 0, 1) - .16 * np.clip(.3 - V, 0, 1) + .1
    if shade is not None: s = s - .5 * f.poly(shade)
    return f.put(Part(m, s), DOUGH, LINE, INNER)


def bubbles(f, B, k=0):
    for u, v, r in ((-.66, .36, 2), (-.74, .17, 1), (.8, .3, 1), (-.4, .1, 1), (.7, .1, 1), (.16, .07, 1), (-.52, .62, 1), (.62, .56, 1)):
        x, y = B.at(u, min(.9, v + .02 * math.sin(k + u * 7))); f.stamp(x - 2, y - 2, ['.ii..', 'ihfi.', 'iffd.', '.dd..'] if r == 2 else ['.d', 'hi'], P, True)


def film(f, x, y, w):
    """A film of dough over a sunken thing: a light fold below."""
    keep = f.line.copy(); old = f.rgb.copy(); f.stamp(x - w, y, ['f' + 'e' * (2 * w - 2) + 'd', '.' + 'f' * (2 * w - 3) + '.'], P, True); f.rgb[keep] = old[keep]; f.line |= keep


def spoon(f, x, y, a):
    T = M(x, y, a); f.put(f.tube(T([(0, 0, 1), (4, .2, .9), (8, 0, .8)]), 6, .1), METAL, LINE, INNER, cov=.45)
    f.put(f.shape(T([(0, 0), (-2.4, -2.9), (-6, -2.8), (-8, 0), (-6, 2.8), (-2.4, 2.9)]), 2.4, .05), METAL, LINE, INNER); f.put(f.shape(T([(-1.8, 0), (-3, -1.4), (-5.4, -1.3), (-6.4, 0), (-5.4, 1.3), (-3, 1.4)]), 3, -.5), METAL[:2], LINE, ring=False)


def carrot(f, x, y, a):
    T = M(x, y, a)
    for d, n in ((-36, 4), (0, 5), (34, 4)): q = M(*T(-5, 0), a + 180 + d); f.put(f.tube([(*q(0, 0), .8), (*q(n * .6, .4), .9), (*q(n, 0), .5)], 6), [LEAF], LINE, INNER, cov=.4)
    f.put(f.shape(T([(-5.4, 0), (-4.6, -3), (-1, -3.1), (4, -1.7), (9, .2), (4, 1.9), (-1, 3.1), (-4.6, 2.9)]), 3, .05), CARROT, LINE, INNER)
    for k, t in ((-2.4, -2), (-1.8, -1), (1.4, 0), (2, 1)): f.dot(*T(k, t), CARROT[0])


def cap(f, x, y, a):
    """A Joja soda cap with a crimped edge."""
    T = M(x, y, a); c = [(math.cos(t * math.pi / 8) * (4.9 if t % 2 else 4.2), math.sin(t * math.pi / 8) * (4.6 if t % 2 else 3.9)) for t in range(16)]
    f.put(f.shape(T(c), 2.6, .05, smooth=False), BLUE, LINE, INNER); f.stamp(x - 1.6, y - 2, ['..w', '..w', 'w.w', '.w.'], P)


def lid(f, x, y, a, squash=.36):
    """The vat lid: a disc, a rim below, a handle and lettering."""
    T = M(x, y, a); c = [(math.cos(t * math.pi / 12), math.sin(t * math.pi / 12)) for t in range(24)]; R = 14.6; r = R * squash
    side = [(p[0] * R, p[1] * r + (3 if p[1] >= 0 else 0)) for p in c]; f.put(f.shape(T(side), 3, -.35), BLUE[:2], LINE, INNER)
    top = f.shape(T([(p[0] * R, p[1] * r) for p in c]), 2.2, .12); f.put(top, BLUE[1:], BLUE[0], BLUE[0], ring=False)
    f.put(f.shape(T([(p[0] * (R - 2), p[1] * (r - 1.3)) for p in c]), 30, -.3), [BLUE[1]], LINE, None, ring=False)
    f.put(f.tube(T([(-3.6, -r + 1.2, .9), (-3, -r - 2.4, .9), (3, -r - 2.4, .9), (3.6, -r + 1.2, .9)]), 6, .1), METAL, LINE, LINE, cov=.45)
    for i, ch in enumerate('JOJA'): px, py = T(-7.4 + i * 4, .6); f.stamp(px - .4, py - 1.6, FONT[ch], P)


EYES = {'soft': ['.iiii.', 'iffffi', 'kkkkkk', '.kwkk.', '.kkkk.', '..kk..'], 'look': ['iiii..', 'ffffi.', 'kkkkk.', 'kkwkk.', '.kkk..'], 'joy': ['..ii..', '......', '.kkkk.', 'kk..kk', 'k....k'], 'wide': ['.kkkk.', 'kwwwwk', 'kwkkwk', 'kwkkwk', 'kwwwwk', '.kkkk.'],
        'x': ['k...k', '.k.k.', '..k..', '.k.k.', 'k...k'], 'sleep': ['.iiii.', 'iffffi', 'kffffk', '.kkkk.'], 'tl': ['kk....', '.kkk..', '...kkk', '.kkk..', 'kk....'], 'tr': ['....kk', '..kkk.', 'kkk...', '..kkk.', '....kk']}


def face(f, B, kind, v=.47, u=.14):
    """The face is turned slightly right. A wide mouth, strings of dough stretch between the lips."""
    x, y = B.at(u, v); x, y = round(x), round(y)
    def eyes(k, dy=0, gap=0):
        l, r = ('tl', 'tr') if k == 'tight' else (k, k); f.stamp(x - 11 - gap, y - 8 + dy, EYES[l], P, True); f.stamp(x + 6 + gap, y - 8 + dy, EYES[r], P, True)
    def cheek(big=False):  # cheeks are dough lumps, rosy underneath
        for cx in (x - 14, x + 10): f.stamp(cx, y - 1, ['.ffff.', 'fhhfff', 'ffffoo', 'ooooo.', '.iii..'] if big else ['.ff..', 'fhfo.', '.ooo.'], P, True)
    if kind == 'yum':
        eyes('soft'); cheek(); f.stamp(x - 8, y, ['ll...........ll', '.lmmmmmmmmmmml.', '.lmmfmmmmfmmml.', '..lmfmmmmfmml..', '..lmfttttfmml..', '...ltttttttl...', '....lllllll....'], P)
    elif kind == 'lick':
        eyes('joy', 1); cheek(); f.stamp(x - 8, y, ['ll...........ll', '.lmmmmmmmmmmml.', '.lmmfmmmmmttttl', '..lmfmmmttttttl', '..lmftttttttll.', '...ltttttttl...', '....lllllll....'], P)
    elif kind == 'crouch': eyes('look', 1); cheek(); f.stamp(x - 6, y + 1, ['l..........l', 'lllllllllll.', '.ltttl......', '..lll.......'], P, True)
    elif kind == 'whee': eyes('joy'); cheek(); f.stamp(x - 7, y - 1, ['.llllllllllll.', 'lmmmmmmmmmmmml', 'lmmfmmmmmmfmml', 'lmmfmmmmmmfmml', '.lmfttttttfml.', '.lmttttttttml.', '..ltttttttll..', '...lllllll....'], P)
    elif kind == 'slam': eyes('tight', 2); f.stamp(x - 9, y + 2, ['.llllllllllllllll.', 'lmmmmmmmmmmmmmmmml', 'lmttttttttttttttml', '.llllllllllllllll.'], P, True)
    elif kind == 'puff': eyes('tight', -1); cheek(True); f.stamp(x - 2, y + 1, ['.ll.', 'lddl', 'lddl', '.ll.'], P, True)
    elif kind == 'spit': eyes('wide', -2); f.stamp(x + 1, y - 2, ['..lllllll..', '.lmmmmmmml.', 'lmmmmmmmmml', 'lmmmmmmmmml', 'lmmmmmmmmml', 'lmmtttttmml', '.ltttttttl.', '..lllllll..'], P)
    elif kind in ('stuck', 'stuck2'):
        eyes('tight'); f.stamp(x - 7, y + 1, ['.llllllllllll.', 'lwwlwwlwwlwwwl', 'lwwlwwlwwlwwwl', '.llllllllllll.'], P, True); a = 1 if kind == 'stuck' else -1
        f.stamp(x + 15, y - 9 - a, ['..B.', '.BsB', 'BswB', 'BssB', '.BB.'], P); f.stamp(x - 19, y - 6 + a, ['.B.', 'BsB', 'BwB', '.B.'], P)
    elif kind == 'ouch': eyes('tight', -1); f.stamp(x - 5, y, ['..llllll..', '.lmmmmmml.', 'lmmmmmmmml', 'lmttttttml', '.llllllll.'], P, True)
    elif kind == 'oh': eyes('wide', -1); f.stamp(x - 3, y + 1, ['.llll.', 'lmmmml', 'lmmmml', 'lmttml', '.llll.'], P, True)
    elif kind == 'dizzy': eyes('x', 1, -2); f.stamp(x - 6, y, ['.ll..ll...l', 'l..ll..lll.', '......lttl.', '.......ll..'], P, True)
    elif kind == 'sleep': eyes('sleep', 3, -2); f.stamp(x - 4, y, ['l......l', '.llllll.'], P, True)


def drops(f, pts):
    for x, y, r in pts: f.put(f.shape([(x - r, y), (x, y - r * .9), (x + r, y), (x, y + r * .9)], r, .2), DOUGH[1:], LINE, INNER)


def slime(f, p):
    B = p['b']; k = B.ph; lx, ly, la = p['lid']; tx, ty = B.at(0, .97); T = M(tx + lx + 1, ty + ly + 3.4, la)
    out = p.get('out')
    body(f, B, T([(math.cos(t * math.pi / 12) * 14.6, math.sin(t * math.pi / 12) * 5.6) for t in range(24)]) if p.get('cast', True) else None); bubbles(f, B, k)
    it = p.get('items', {}); c, g = it.get('c', (-.46, .19, 20)), it.get('j', (.56, .13, 8))
    x, y = B.at(c[0], c[1] + .015 * math.sin(k)); carrot(f, x, y, c[2] + 5 * math.sin(k)); film(f, x + 3, y + 2, 4)
    x, y = B.at(g[0], g[1] + .015 * math.sin(k + 2)); cap(f, x, y, g[2]); film(f, x, y + 4, 4)
    if out: spoon(f, *out); film(f, out[0] + 4.4, out[1] + 3, 3)
    face(f, B, *p['face']); lid(f, tx + lx, ty + ly, la)
    for e in p.get('extra', ()): e(f)


def poses():
    B = Blob; out = []; sp = lambda b, u=-.98, v=.6, a=40: (*b.at(u, v), a + 4 * math.cos(b.ph))
    def add(b, **k): out.append(dict(dict(b=b, out=sp(b)), **k))
    for i in range(4):  # idle: settles and rises, the lid slides down after it
        a = i * math.pi / 2; q = math.sin(a); add(B(25.4 + .9 * q, 46 - 1.8 * q, sway=1.6 * math.cos(a), ph=a), face=('lick' if i == 3 else 'yum',), lid=(-2.6, 1.6, -13 + 2 * math.cos(a)))
    add(B(27, 35.5, ph=1), face=('crouch', .46), lid=(-2, 1.6, -7))
    b = B(19.6, 49, by=57.4, ph=2, rip=.05, set=AIR); add(b, face=('whee', .5), lid=(-2.6, 1.8, -9), items=dict(c=(-.46, .17, 62), j=(.5, .16, 0)), extra=[lambda f: strands(f, 57)])
    b = B(22.6, 42, by=55, ph=3, rip=.06, set=AIR); add(b, face=('whee', .47), lid=(-1, -1.6, -18), extra=[lambda f: drops(f, [(20, 58.6, 1.7), (32, 60, 1.9), (44, 58.4, 1.6)])])
    b = B(27, 27, ph=4, rip=.02); add(b, face=('slam', .44, .1), lid=(-2, -7, -15), cast=False, items=dict(c=(-.56, .22, 8), j=(.68, .16, 0)), extra=[lambda f: drops(f, [(4.6, 43, 1.8), (9, 35, 1.5), (59, 41, 1.9), (55, 33, 1.4)])])
    add(B(26, 45, sway=-5, ph=1), face=('puff', .46, .14), lid=(-2.6, 1.6, -20))
    add(B(24.6, 44, sway=5, ph=2.4), face=('spit', .5, .3), lid=(-3, 1.6, -4), extra=[lambda f: drops(f, [(58.6, 34, 2.8), (56, 42, 1.4)])])
    add(B(27, 37.5, sway=-3, ph=0, rip=.05), face=('stuck', .48, .12), lid=(-3, 1.6, -16), extra=[dirt]); add(B(26.4, 39, sway=3.4, ph=3.1, rip=.05), face=('stuck2', .48, .12), lid=(-3, 1.6, -8), extra=[dirt])
    add(B(24, 45, sway=-7, ph=2, rip=.07), face=('ouch', .49, .12), lid=(-3, -2.4, -26), cast=False, extra=[lambda f: drops(f, [(58, 30, 1.6), (54, 21, 1.3)])])
    add(B(26, 35, sway=2, ph=1, rip=.07), face=('oh', .47, .14), lid=(-3, 1.6, 8), items=dict(c=(-.5, .2, 14), j=(.62, .14, 0)))
    b = B(27.4, 23, ph=2, rip=.05); add(b, out=(*b.at(-.86, .42), 24), face=('dizzy', .4, .34), lid=(-12.4, -1.6, 4), items=dict(c=(-.6, .22, 4), j=(.8, .2, 0)))
    b = B(27.6, 15, ph=3, rip=.02); add(b, out=None, face=('sleep', .42, .2), lid=(-15.4, .2, 5), items=dict(c=(-.5, .3, 2), j=(.84, .36, 0)))
    return out


def strands(f, y):
    """The dough won't let go of the ground and stretches in strings."""
    for x, r in ((24, 1.5), (33, 1.9), (41, 1.4)): f.put(f.tube([(x, y - 3, r + .8), (x + .4, y + 1, r * .6), (x, 60.4, r)], 6, .1), DOUGH, LINE, INNER, merge=[(x, y - 2, 4)])


def dirt(f):
    """Clods of dirt where she got stuck."""
    for x, y in ((4, 60), (9, 58), (55, 58), (59, 60)): f.stamp(x - 1, y - 1, ['.ll.', 'liil', 'llll'] if x % 2 else ['.l.', 'lil', 'lll'], P)


def frames():
    out = []
    for p in poses(): f = Frame(64, 64); slime(f, p); out.append(f.image())
    return out


if __name__ == '__main__': sheet(frames()).save(sys.argv[1])
