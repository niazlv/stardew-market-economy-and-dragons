"""Mr. Tithe: a tax collector. A shadow under a top hat, a long cloak with a smoky hem, a sack over the shoulder, a lantern in hand.
The lantern is the only sign of the real one: the doubles (mytar_phantom) have it out and it doesn't light the cloak."""
import math, sys
import numpy as np
from pix import *

LINE = rgb('#140d26'); INNER = rgb('#1f1739')
CLOAK = ramp('#1f1739', '#2f2557', '#46397c', '#6b5dab'); WARMC = ramp('#2f2557', '#6d3550', '#b8693e'); COOLC = CLOAK[1:]
SHADE = ramp('#140d26', '#1f1739', '#2f2557'); WINE = ramp('#2f2557', '#6d3550'); SACK = ramp('#5c3a38', '#8a5d44', '#b98a58', '#e0b97c')
GOLD = ramp('#b8693e', '#f0a83c', '#ffe27a'); PAPER = ramp('#b98a58', '#f4e6c0'); WHITE = rgb('#fffbe0'); RED = rgb('#c8404c')
P = {'l': LINE, 'n': GOLD[0], 'o': GOLD[1], 'y': GOLD[2], 'w': WHITE, 'p': PAPER[1], 'q': PAPER[0], 'r': RED, 'c': CLOAK[1], 'C': CLOAK[2], 'v': CLOAK[3], 's': CLOAK[0]}
LAMP = ['....lll....', '...l...l...', '...lnnnl...', '..lnoyonl..', '.lnnnnnnnl.', '..loywyol..', '..lywwwyl..', '..lywwwyl..', '..loywyol..', '..lnoyonl..', '.lnnnnnnnl.', '..lllllll..']
DEAD = ['....lll....', '...l...l...', '...lnnnl...', '..lnnnnnl..', '.lnnnnnnnl.', '..lsccCsl..', '..lscCvcl..', '..lssccsl..', '..lssscsl..', '..lnnnnnl..', '.lnnnnnnnl.', '..lllllll..']


class Pose:
    def __init__(s, **k):
        s.cx, s.bob, s.lean, s.sink, s.ph = 25, 0, 0, 0, 0; s.eyes = 'on'; s.hat = (0, 0, 0); s.near = (36, 34); s.far = None; s.lamp = 0; s.paper = None; s.sack = (.2, 0, .96); s.extra = (); s.hem = 1.; s.lit = True; s.lampat = None
        s.__dict__.update(k)


def cloak_shape(f, p):
    """The cloak: width set by height, folds spread from the collar, the hem frays into smoky tongues."""
    top = 22 + p.bob + p.sink * 26; hem = 53 + p.bob * .5 + p.sink * 6; H = hem - top
    KY = [0, .1, .3, .55, .8, 1]; KW = [4.6, 9, 10, 9.4 + p.sink * 4, 11.4 + p.sink * 7, 12.6 + p.sink * 8]
    mid = lambda t: p.cx + p.lean * (1 - t) - 2.6 * t * t * (1 - p.sink)
    side = lambda t, d: (mid(t) + d * np.interp(t, KY, KW), top + t * H)
    pts = [side(t, -1) for t in (0, .06, .14, .3, .5, .7, .85, 1)]; L = side(1, -1); R = side(1, 1); n = 6; low = []
    for i in range(n):  # hem tongues: the tip lags behind, so it's bent back
        a, b = i / n, (i + 1) / n; w = (R[0] - L[0]) / n; ln = (3.4 + 2.6 * math.sin(p.ph + i * 2.1)) * p.hem * (1 - .7 * p.sink) + 1.4; x = L[0] + a * (R[0] - L[0])
        low += [(x + w * .16, hem + ln * .55), (x - w * .15 - ln * .22, min(61, hem + ln + 1.6)), (x + w * .62, hem + ln * .45), (x + w * .95, hem - 1.2)]
    low = [q for q in low]; pts = pts + low + [side(t, 1) for t in (1, .85, .7, .5, .3, .14, .06, 0)]
    m = f.poly(spline(pts, 5, True)); t = np.clip((f.Y - top) / max(H, 1), 0, 1.3); u = (f.X - mid(np.minimum(t, 1))) / np.interp(t, KY, KW)
    nz = np.sqrt(np.clip(1 - u * u * .9, 0, 1)); v = u * LIGHT[0] + nz * .62 + .12 - .22 * t
    v = v + (.12 + .3 * t) * np.sin(u * 6.4 + 1.1 + .35 * math.sin(p.ph) * t * 2) * (t > .12)
    mat = np.zeros(m.shape, np.int8)
    if p.lampat:
        d = np.hypot(f.X - p.lampat[0], (f.Y - p.lampat[1]) * .8); mat = ((d < 13.5) & (u > .1)).astype(np.int8); v = np.where(mat == 1, np.clip(1.15 - d / 13, 0, 1) + .25 * np.sin(u * 6.4 + 1.1) + .1, v)
    return Part(m, v, mat), mid, top


def sack(f, x, y, k, a=0):
    T = M(x, y, a, k)
    f.put(f.shape(T([(9, -11), (5, -10.4), (0, -9), (-6, -6), (-9.4, 0), (-9, 6.4), (-4, 10), (3, 9.6), (7, 5), (7.4, -2), (7, -7), (10, -9)]), 7, .04), SACK, LINE, INNER)
    f.stroke([T(-5, -4), T(-7, 1), T(-6, 6)], SACK[1], True); f.stroke([T(1, -7), T(-1, -3)], SACK[0], True); f.stroke([T(3.6, -7), T(2.6, -2)], SACK[1], True)
    q = T(-3.4, 2.6); f.stamp(q[0] - 3, q[1] - 2, ['q.q.q.', '.rrrrq', 'qrrrr.', '.rrrrq', 'qrrrr.', '.q.q.q'], {'q': SACK[0], 'r': SACK[1]}, True)  # patch


def hat(f, x, y, a):
    """The top hat: crumpled, wider at the top than the bottom, a receipt behind the band."""
    T = M(x, y, a); c = [(math.cos(t * math.pi / 10), math.sin(t * math.pi / 10)) for t in range(20)]
    crown = f.shape(T([(-6, 0), (-6.2, -4), (-7.2, -8.8), (-3, -10), (3, -9.8), (7.2, -8.4), (6.2, -4), (6, 0)]), 6, .06); loc = (f.X - T(0, 0)[0]) * -math.sin(math.radians(a)) + (f.Y - T(0, 0)[1]) * math.cos(math.radians(a)); crown.mat = ((loc > -3.6) & (loc < -.4)).astype(np.int8)
    brim = f.shape(T([(p[0] * 11, p[1] * 2.7) for p in c]), 2.2, .1); f.put(brim, CLOAK, LINE, INNER); f.put(crown, [CLOAK, [WINE[0], WINE[1], RED]], LINE, INNER, merge=[(*T(0, 1), 6)])
    q = T(3.2, -5.4); f.stamp(q[0] - 1, q[1] - 2, ['ppp', 'pqp', 'ppp', 'pqp'], P, True); q = T(-1.4, -2); f.stamp(q[0] - 1, q[1] - 1, ['oy', 'no'], P, True)


def lantern(f, x, y, a, lit):
    """The lantern hangs on a ring; drawn whole, rows shift when it swings."""
    for j, r in enumerate(LAMP if lit else DEAD): f.stamp(x - 5 + round(math.tan(math.radians(a)) * j), y + j - 1, [r], P)


def hand(f, x, y, down=True): f.stamp(x - 2, y - 2, ['.lll.', 'lCvCl', 'lcCcl', '.lll.'] if down else ['l.l.l', 'lClCl', 'lcCcl', '.lll.'], P)


def sleeve(f, a, b, ramp_=CLOAK, warm=False):
    m = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2 + 2); f.put(f.tube([(*a, 3.6), (*m, 3.8), (b[0] - (b[0] - m[0]) * .2, b[1] - (b[1] - m[1]) * .2, 4)], 8, .02), ramp_, LINE, INNER, merge=[(*a, 4.4)])


EYE = {'on': ['yy..yy', 'ywyywy', '.yy.yy'], 'slit': ['yy...yy', '.ywy.yw'], 'x': ['y.y.y.y', '.y...y.', 'y.y.y.y'], 'shut': ['y.y..y.y', '.y....y.'], 'wide': ['.yy..yy', 'ywwyywwy', 'ywwyywwy', '.yy..yy']}


def eyes(f, x, y, kind):
    """Two burning eyes under the hat brim."""
    E = {'on': (['.oo.', 'oywy', 'oyyy', '.oo.'], ['.oo.', 'ywyo', 'yyyo', '.oo.']), 'slit': (['oo..', 'ywyo', '.ooo'], ['..oo', 'oywy', 'ooo.']), 'x': (['y.y', '.o.', 'y.y'], ['y.y', '.o.', 'y.y']), 'shut': (['yo..', '..yo', 'yo..'], ['..oy', 'oy..', '..oy']), 'wide': (['oyyo', 'ywwy', 'ywwy', 'oyyo'], ['oyyo', 'ywwy', 'ywwy', 'oyyo']), 'low': (['oyyo', '.oo.'], ['oyyo', '.oo.'])}[kind]
    f.stamp(x - 4, y - 2, E[0], P); f.stamp(x + 2, y - 2, E[1], P)


def paper(f, x, y, k=0):
    f.stamp(x - 3, y - 3, [['.lllll.', 'lppppl.', 'lpqqpl.', 'lppppl.', 'lpqrrl.', 'lpprrl.', '.llll..'], ['..llll.', '.lpppql', 'lpqqpl.', 'lppppl.', 'lqrrl..', '.lll...'], ['.lllll.', 'lpqppql', 'lppqrrl', '.lllll.']][k], P)


def collector(f, p):
    x, b = p.cx + p.lean, p.bob + p.sink * 26
    if p.sack: sack(f, x - 11.6 + p.sack[0], 33.5 + b + p.sack[1], p.sack[2], p.sack[3] if len(p.sack) > 3 else 0)
    if p.far: sleeve(f, (x + 5, 27 + b), p.far, CLOAK[:3]); hand(f, *p.far, False)
    if p.paper: paper(f, *p.paper)
    # stand-up collar behind the head, lined in wine
    if p.sink < .9: f.put(f.shape([(x - 6, 26 + b), (x - 9.6, 14.6 + b), (x - 4, 18 + b), (x + 5, 18 + b), (x + 10.4, 16 + b), (x + 7, 26 + b)], 3, -.05, smooth=False), [WINE[0], WINE[1], WINE[1]], LINE, INNER)
    lit = p.lit; hx, hy = p.near; p.lampat = (hx, hy + 9) if lit and p.lampat is not False else None
    c, mid, top = cloak_shape(f, p); f.put(c, [CLOAK, WARMC if lit else CLOAK], LINE, INNER, cov=.5)
    f.put(f.shape([(x - 5.4, 17 + b), (x - 4.6, 12.4 + b), (x + 1.6, 11 + b), (x + 7.4, 13 + b), (x + 8, 18 + b), (x + 5, 22.4 + b), (x, 23 + b), (x - 4, 21.4 + b)], 6, -.1), SHADE, LINE, INNER)
    # lapels and buckle
    if p.sink < .9: f.put(f.shape([(x - 7.6, 22 + b), (x - 2, 22.6 + b), (x + 1.4, 28 + b), (x - 4, 26.6 + b)], 2, .1, smooth=False), CLOAK[1:], LINE, INNER); f.put(f.shape([(x + 8.6, 22 + b), (x + 4, 22.6 + b), (x + 1.6, 28 + b), (x + 6.4, 26.6 + b)], 2, 0, smooth=False), CLOAK[:3], LINE, INNER); f.stamp(x, 26.4 + b, ['.l.', 'loyl', 'lnol', '.ll.'], P)
    hat(f, x + .8 + p.hat[0], 13.4 + b + p.hat[1], p.hat[2]); eyes(f, round(x + 2), round(18.4 + b), p.eyes)
    if p.near and p.near[0]: lantern(f, hx, hy + 2, p.lamp, lit); sleeve(f, (x + 2, 28.6 + b), (hx - .5, hy - 1.5), CLOAK); hand(f, hx, hy)
    for e in p.extra: e(f)


def puddle(f, w, h, cx=23, y=59, alpha=()):
    c = [(cx + math.cos(t * math.pi / 14) * w * (1 + .07 * math.sin(t * 2.4)), min(61.4, y + math.sin(t * math.pi / 14) * h)) for t in range(28)]; f.put(f.shape(c, 3, -.1), CLOAK[:2] + [CLOAK[1]], LINE, None)


def motes(pts, c='c'):
    """Shreds of shadow flying up."""
    def go(f):
        for x, y, r in pts: f.stamp(x, y, [['l'], ['cl', 'l.'], ['.l.', 'lCl', '.l.']][r], P)
    return go


def star(x, y, big): return lambda f: f.stamp(x, y, ['..l..', '.lyl.', 'lywyl', '.lyl.', '..l..'] if big else ['.l.', 'lyl', '.l.'], P)


def scene(i, lit):
    """Frame i; lit is whether the lantern is real."""
    f = Frame(48, 64); soft = None
    if i < 4:  # floats
        a = i * math.pi / 2; b = round(1.4 * math.sin(a), 1); collector(f, Pose(bob=b, ph=a, near=(38, 31 + b), lamp=[0, 7, 0, -7][i], hat=(0, 0, -4), lit=lit))
    elif i < 8:  # snatches a receipt from the sleeve and throws it forward
        k = i - 4; q = [dict(lean=-1.6, eyes='slit', far=(38, 25), near=(36, 34), lamp=-8, hat=(0, 0, -7)), dict(lean=-3, eyes='slit', far=(38.6, 15.4), paper=(40.6, 8.6, 0), near=(34.6, 34), lamp=-14, hat=(-.6, 0, -11), sack=(1.6, 0, .96)),
                        dict(lean=2, eyes='on', far=(43, 24), paper=(43, 14.4, 1), near=(38.4, 35), lamp=10, hat=(0, 0, 2)), dict(lean=1, eyes='on', far=(41.6, 28), near=(38, 33), lamp=5, hat=(0, 0, -1))][k]
        collector(f, Pose(bob=[0, -.6, .6, 0][k], ph=k * 1.4 + .5, lit=lit, **q))
    elif i < 12:  # fades into shadow
        k = i - 8
        if k == 0: puddle(f, 13, 2); collector(f, Pose(ph=2, bob=1.6, near=(38, 34), eyes='slit', hat=(0, 0, -6), lit=lit, hem=1.6, extra=[motes([(4, 50, 1), (42, 53, 2), (8, 20, 0), (40, 22, 0)])]))
        elif k == 1: puddle(f, 17, 2.6); collector(f, Pose(ph=3, sink=.42, near=(38.4, 40), eyes='slit', hat=(0, 0, -9), lit=lit, sack=(1, 5, .84), extra=[motes([(3, 40, 2), (43, 34, 1), (10, 26, 1), (34, 19, 0), (5, 31, 0)])]))
        elif k == 2: puddle(f, 19.6, 3); collector(f, Pose(ph=4, sink=.86, near=(39, 45), eyes='low', hat=(-.4, 1, -13), lit=lit, sack=None, extra=[lambda g: puddle(g, 20, 2.4, 23, 60), motes([(4, 46, 2), (12, 36, 1), (30, 28, 1), (22, 24, 0), (43, 40, 0)])]))
        else:
            puddle(f, 18.6, 2.4); f.stamp(17, 57, ['oyo...oyo'], P); motes([(8, 48, 1), (24, 42, 0), (35, 46, 1), (16, 50, 0)])(f)
            if lit: f.stamp(36, 51, ['.o.', 'oyo', '.o.'], P)
        soft = [1, .92, .8, .62][k]
    elif i == 12: collector(f, Pose(lean=-4, ph=1, bob=1.4, eyes='shut', hat=(-2, -1, -19), near=(36, 29), lamp=18, sack=(3.4, 1, .94), lit=lit, extra=[star(40, 14, 0), star(43, 22, 0)]))
    elif i == 13: collector(f, Pose(lean=1.4, bob=3, ph=2, eyes='x', hat=(1.4, .8, 9), near=(38, 39), lamp=0, hem=.5, lit=lit, extra=[star(37, 8, 1), star(6, 12, 0), star(43, 18, 0)]))
    elif i == 14:  # the cloak empties and slumps
        collector(f, Pose(sink=.5, ph=1.3, eyes='low', hat=(3, -4, 18), near=(39, 44), lamp=0, sack=(.6, 6, .86, -8), hem=.6, lit=lit, extra=[motes([(5, 24, 1), (12, 15, 2), (30, 9, 1), (38, 20, 0), (22, 6, 0)])]))
    else: heap(f, lit)
    im = np.array(f.image())
    if soft and soft < 1:  # the shadow thins: the edge in shreds, all of it translucent
        im[..., 3] = (im[..., 3] * soft).astype(np.uint8); bright = (im[..., 0] > 220); im[bright & (im[..., 3] > 0), 3] = 255
    return Image.fromarray(im, 'RGBA')


def heap(f, lit):
    """Only things remain: the slumped cloak, the top hat on it, the sack of receipts and the lantern."""
    sack(f, 11, 52, .86, 6)
    f.put(f.shape([(9, 61), (11, 55), (16, 52), (22, 49.6), (29, 51), (34, 55), (38, 58), (39, 61.2), (24, 61.6)], 6, .02), CLOAK, LINE, INNER)
    for q in ([(17, 54), (15, 58), (16, 61)], [(24, 53), (23, 57), (25, 61)], [(30, 54), (32, 58), (32, 61)]): f.stroke(q, CLOAK[0], True)
    f.put(f.shape([(18, 53), (22, 50), (25, 53), (21, 56)], 2, 0), WINE + [WINE[1]], LINE, INNER); hat(f, 24.6, 49.4, 9); lantern(f, 41, 50, 0, lit); paper(f, 5.4, 58.4, 2); f.stamp(29, 57, ['.lll.', 'lyool', '.lll.'], P)


def frames(lit): return [scene(i, lit) for i in range(16)]


if __name__ == '__main__': sheet(frames(True)).save(sys.argv[1]); sheet(frames(False)).save(sys.argv[1].replace('.png', '_phantom.png'))
