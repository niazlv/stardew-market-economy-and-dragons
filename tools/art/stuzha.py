"""Old Rime: an old ice serpent-wyvern. A long thin body, no legs, icicles instead of a mane and beard, eyes the color of stolen warmth."""
import math, sys
import numpy as np
from pix import *
from wing import wing, lerp

LINE = rgb('#1d2452'); INNER = rgb('#33478a')
BODY = ramp('#33478a', '#4c74b8', '#78a9dc', '#b2dcf2', '#f2fdff')
BELLY = ramp('#8c8fc8', '#c9cdee', '#f2fdff')
MEM = ramp('#4c74b8', '#6590cc', '#78a9dc', '#b2dcf2'); RIME = ramp('#b2dcf2', '#f2fdff')
FARB = ramp('#33478a', '#33478a', '#4c74b8'); FARM = ramp('#2a3870', '#33478a', '#4c74b8')
ICE = ramp('#6590cc', '#a4ecf4', '#f2fdff'); FARICE = ramp('#33478a', '#4c74b8', '#6590cc'); COLD = ramp('#78a9dc', '#a4ecf4', '#f2fdff')
WARM = rgb('#ffb13d'); GLOWC = rgb('#fff0ae'); MOUTH = ramp('#2a3870', '#8a4a8c'); TONGUE = rgb('#c06aa8')
P = {'l': LINE, 'a': WARM, 'g': GLOWC, 'w': BODY[4], 'b': BODY[3], 'm': BODY[2], 'i': ICE[1], 'd': BODY[0], 'p': TONGUE}


def tex(x, y, u, t, mat, level):
    """Old hide: sparse dark notches and frost spots on the back."""
    r = np.floor((t + 1) * 2.6); c = np.floor((u + (r % 2) * 3) / 6); fu = (u + (r % 2) * 3) % 6; n = hash2(c, r, 11); d = np.zeros(level.shape, int)
    d[(mat == 0) & (fu < 1.2) & (np.abs(t) < .8) & (n < .42) & (level >= 2)] = -1
    d[(mat == 0) & (hash2(np.floor(u / 3), r, 5) > .8) & (t < -.1) & (level >= 1)] = 1
    return d + np.where((mat == 1) & (u % 4 < 1), -1, 0)


def shard(f, x, y, a, n, w=1.7, ramp_=ICE, inner=None):
    """An icicle: base, angle, length."""
    T = M(x, y, a); f.put(f.shape(T([(-1, -w), (n * .45, -w * .75), (n, 0), (n * .45, w * .75), (-1, w)]), 1.6, .12, smooth=False), ramp_, LINE, inner, cov=.42)


def ridge(f, body, at, back=150):
    """Ice spikes along the spine, leaning toward the tail."""
    for k, n in at:
        j = min(int(np.searchsorted(body.L, k * body.L[-1])), len(body.C) - 1); (x, y, r), (dx, dy) = body.C[j], body.D[j]
        shard(f, x + dy * (r - .8), y - dx * (r - .8), math.degrees(math.atan2(dy, dx)) - back, n * 1.35, 1.6)


def head(f, M_, jaw=4, eye='old', sway=0, merge=None, beard=1):
    J = M(*M_(1.5, 2), math.degrees(M_.a) + jaw, M_.k); A = math.degrees(M_.a); merge = [(*M_(-4, .6), 4.4)] if merge is None else merge
    def ice(x, y, a, n, w=1.6, r=ICE): shard(f, *M_(x, y), a + A, n, w, r, INNER)
    # mane: two rows of icicles, the back one darker
    ice(-1, -4, 205 + sway, 11, 1.5, FARICE); ice(1, -4.6, 218 + sway, 13, 1.5, FARICE)
    for q in ((-4, 4.4, 152, 8, 1.7), (-4.6, 2, 166, 10, 1.9), (-4.2, -.6, 180, 11, 2), (-3, -3, 194, 12, 2)): ice(q[0], q[1], q[2] + sway, *q[3:])
    if jaw > 10:
        f.put(f.shape(M_([(1, 1), (15.4, .8)]) + J([(14, 1), (1, 2.4)]), 9, .1, smooth=False), MOUTH, LINE)
        if jaw > 18: f.put(f.shape(J([(3, .8), (8, -.2), (12, .4), (9, 1.6), (4, 2)]), 2, .3), [TONGUE], LINE, ring=False)
    # the beard grows from the lower jaw and always hangs down
    for bx, n in ((3.4, 5.4), (6.6, 7), (9.6, 5)): x, y = J(bx, 2.2); shard(f, x, y, 96 + sway * .5, n * beard, 1.3, ICE, None)
    f.put(f.shape(J([(-2, -.6), (3, .2), (9, .2), (14, 0), (15, 1.1), (12, 2.4), (6, 3), (1, 3), (-2, 2)]), 2.6, -.1), BODY[:4], LINE, INNER, merge=merge)
    f.put(f.shape(M_([(-5.4, -.6), (-3.8, -4), (0, -5.6), (4, -5), (7.6, -2.9), (12, -2.3), (16.4, -2.6), (18.6, -1), (18, 1), (13, 1.5), (7.4, 1.9), (3, 3.8), (-1.6, 4)]), 4, .02), BODY, LINE, INNER, merge=merge)
    ice(1, -4.6, 212 + sway, 11, 1.7)
    x, y = M_(4.6, -1.9); x, y = round(x) - 2, round(y) - 2
    rows = {'old': ['ww...', 'llww.', 'lagll', '.lll.'], 'mad': ['ww...', 'llww.', 'lgall', '.aal.'], 'shut': ['ww...', '.lww.', 'l..ll', '.ll..'], 'x': ['l...l', '.l.l.', '..l..', '.l.l.', 'l...l'], 'wide': ['wwww.', 'llll.', 'lgaal', 'laall', '.ll..']}[eye]
    f.stamp(x, y - (eye == 'x'), rows, P)
    f.stamp(*[a - .5 for a in M_(16.2, -1)], ['l'], P)
    if jaw > 10:
        for tx in (15, 11.6, 8.4): f.stamp(*[q - .5 for q in M_(tx, 1.8)], ['w'], P)
        f.stamp(*[q - .5 for q in M_(15, 2.8)], ['w'], P)
    else: f.stroke([M_(4, 1), M_(8, 1.7), M_(14, 1.3)], INNER, True); f.stamp(*[q - .5 for q in M_(14.4, 2.2)], ['w'], P); f.stamp(*[q - .5 for q in M_(11.4, 2.4)], ['w'], P)


def whisker(f, pts):
    """A long whisker from the nose: mid tone, so it reads on both snow and grass."""
    f.stroke([(p[0], p[1]) for p in spline(pts, 8)], BODY[1])


def tailfan(f, body, wag=0):
    (x, y, r), (dx, dy) = body.C[0], body.D[0]; a = math.degrees(math.atan2(-dy, -dx)) + wag
    for da, n in ((-34, 7), (34, 7), (0, 9)): shard(f, x + dx * .6, y + dy * .6, a + da, n, 1.6, ICE, INNER)


def serpent(f, p):
    body = f.tube(p['spine'], 12, gap=1.2); nose = M(*p['head'][:3])
    kw = dict(claw=ICE, pull=.5, burn=.8, bend=.05, thick=(1.9, 1.5, .95), seed=4)
    if p.get('farwing'): wing(f, p['farwing'], FARM, FARB, FARB, LINE, INNER, FARICE[1:], **{**kw, 'claw': FARICE})
    tailfan(f, body, p.get('wag', 0)); ridge(f, body, p.get('ridge', [(.14, 3.4), (.21, 4), (.28, 4.6), (.35, 5), (.42, 5.2), (.49, 5.2), (.56, 5), (.63, 5), (.7, 5), (.77, 5.4), (.84, 6)]))
    low = np.where(body.u < p.get('ground', 0) * body.L[-1], body.oy, body.t)  # on resting coils the belly is at the bottom, whichever way they go
    body.t = low; body.v += np.where(low > .4, .3, 0); body.mat = ((low > .4) & (body.u > body.L[-1] * .1)).astype(np.int8)
    if p.get('glow'): body.mat = np.where((body.mat == 1) & (body.u > p['glow'] * body.L[-1]), 2, body.mat).astype(np.int8)
    f.put(body, [BODY, BELLY, COLD], LINE, INNER, tex=tex)
    if p.get('wing'): wing(f, p['wing'], MEM, BODY, BODY[1:], LINE, INNER, RIME, merge=[(*p['wing']['S'], 3)], **kw)
    head(f, nose, *p['head'][3:])
    if p.get('whisk'): whisker(f, [(nose(16.4, .2)[0] + x, nose(16.4, .2)[1] + y) for x, y in p['whisk']])
    for e in p.get('extra', ()): e(f)


def whisk(k): return [(0, 0), (2.6, 3), (1 - k * .6, 7.6), (-1.6 - k * 1.4, 11), (.4 - k * 2.4, 15)]


def up(b=0): return dict(S=(52, 30 + b), E=(47, 19 + b), W=(55, 7 + b), F=[(27, 3), (17, 12), (24, 23)], B=(43, 33 + b)), dict(S=(57, 29 + b), E=(59, 18 + b), W=(68, 7 + b), F=[(46, 2.6), (38, 9), (43, 20)], B=(50, 31 + b))
def level(b=0): return dict(S=(52, 30 + b), E=(44, 24 + b), W=(46, 14 + b), F=[(15, 14), (9, 26), (20, 33)], B=(42, 34 + b)), dict(S=(57, 29 + b), E=(58, 20 + b), W=(66, 13 + b), F=[(40, 8), (32, 17), (40, 26)], B=(49, 31 + b))
def down(b=0): return dict(S=(52, 30 + b), E=(48, 40 + b), W=(41, 47 + b), F=[(30, 60.4), (14, 59), (13, 48)], B=(41, 34 + b)), dict(S=(57, 29 + b), E=(62, 37 + b), W=(64, 45 + b), F=[(59, 60), (48, 59), (45, 49)], B=(49, 34 + b))
def rise(b=0): return dict(S=(52, 30 + b), E=(43, 23 + b), W=(49, 12 + b), F=[(24, 22), (17, 34), (26, 40)], B=(42, 34 + b)), dict(S=(57, 29 + b), E=(57, 20 + b), W=(65, 12 + b), F=[(46, 16), (38, 25), (43, 31)], B=(49, 31 + b))


def air(i, wings, bob, neck, head_, wave=1., **k):
    """Flies, writhing: a wave runs from neck to tail."""
    ph = i * math.pi / 2; sp = []
    for j, (x, r) in enumerate(((12, .8), (17, 1.7), (23, 2.7), (30, 3.7), (37, 4.6), (44, 5.2), (51, 5.4), (57, 5))):
        s = 1 - j / 8.5; sp.append((x, 33 + s * 9 + bob + wave * 6.2 * s ** .7 * math.sin(j * 1.12 + ph), r))
    sp += [(x, y + bob, r) for x, y, r in neck]; near, far = wings(bob)
    return dict(dict(spine=sp, head=(head_[0], head_[1] + bob, *head_[2:]), wing=near, farwing=far, whisk=whisk([1.4, 2.4, 1, -.4][i])), **k)


NECK = [(63, 27.5, 4.2), (67, 22.5, 3.7)]
def fly(i): return air(i, [up, level, down, rise][i], [1, 0, -2, -1][i], NECK, (71, 20, [0, -3, -6, -3][i], 3, 'old', [0, 6, 2, -5][i]))


def breath(x, y, a, k=1, n=0):
    """Icy breath at the mouth: a puff and flying needles."""
    def go(f):
        T = M(x, y, a, k); f.put(f.shape(T([(-3, -.6), (2, -2.4), (5, -4 + n), (8.4, -3.4), (10.6, -1), (10, 1.8), (7.4, 3.8 - n), (4, 3), (1, 2.2), (-3, .8)]), 3, .15), COLD, LINE, None)
        for q, d, l in (((8.6, -3), -28, 5), ((9.6, 0), 4, 6), ((8, 3), 34, 5)): shard(f, *T(*q), a + d, l * k, 1.2, ICE)
    return go


def strike(i):
    if i == 0: return air(0, up, 0, [(62, 25, 4.4), (60, 18, 3.8)], (64, 15.5, -8, 3, 'mad', -8), wag=12)
    if i == 1: return air(1, up, -1, [(63.5, 26, 5), (63, 19, 4.2)], (67, 17.5, -14, 20, 'mad', 8), glow=.74, wag=20)
    if i == 2: return air(2, down, 0, [(64, 28.6, 4.4), (69, 27.6, 3.7)], (72.6, 28, 9, 30, 'mad', -10), glow=.84, whisk=None, extra=[breath(84, 32.6, 16, .66)])
    return air(3, rise, 0, [(64, 28, 4.2), (68, 24, 3.7)], (72, 22.4, 2, 7, 'old', 4))


def coil(b=0, neck=((57, 38, 4.9), (52, 30, 4.5), (54, 21.5, 4), (59, 17, 3.7)), head_=(63.5, 16, 0, 3, 'old', 0), wings=None, **k):
    """On the ground coiled in rings, neck raised. The bottom ring is still, the top one and the neck breathe."""
    sp = [(9, 45, .8), (10, 51, 1.6), (15, 56, 2.6), (26, 57.4, 3.8), (42, 57, 4.6), (58, 56.4, 5), (69, 52, 5), (64, 46.5, 4.9), (48, 44.5, 4.8), (33, 45.5, 4.8), (25, 49, 4.9), (34, 52 - b * .4, 5 + b * .3), (48, 51 - b * .6, 5.2 + b * .3), (57, 46 - b * .8, 5.2 + b * .3)]
    sp += [(x, y - b, r) for x, y, r in neck]; S = (53, 35 - b)
    near = dict(S=S, E=(43, 28 - b), W=(45, 15 - b), F=[(19, 24 - b * .6), (15, 35 - b * .4), (25, 43)], B=(47, 43)); far = dict(S=(56, 33 - b), E=(49, 24 - b), W=(53, 11 - b), F=[(34, 13 - b), (28, 22 - b), (34, 30)], B=(48, 36))
    if wings: near, far = wings
    return dict(dict(spine=sp, head=(head_[0], head_[1] - b, *head_[2:]), wing=near, farwing=far, whisk=whisk(b * 1.2), ground=.74, ridge=[(.05, 2.6), (.1, 3), (.52, 3.6), (.575, 4), (.79, 4.6), (.84, 5), (.89, 5)], wag=b * 10), **k)


def spew():
    w = dict(S=(50, 37), E=(41, 27), W=(43, 12), F=[(18, 10), (10, 21), (20, 32)], B=(44, 43)), dict(S=(54, 35), E=(51, 23), W=(57, 9), F=[(38, 4), (30, 13), (36, 24)], B=(47, 37))
    return coil(0, ((57, 39, 4.9), (55, 32, 4.6), (60, 27.4, 4.2), (66, 26.4, 3.8)), (69.4, 27, 9, 30, 'mad', -8), w, glow=.84, whisk=None, extra=[breath(81.6, 32, 16, .84, .4)])


def star(f, x, y, big): f.stamp(x, y, ['..l..', '.lgl.', 'lgwgl', '.lgl.', '..l..'] if big else ['.l.', 'lgl', '.l.'], P)


def stunned():
    w = dict(S=(50, 41), E=(39, 36), W=(37, 25), F=[(16, 36), (9, 47), (18, 55)], B=(42, 49), light=-.05), dict(S=(54, 39), E=(51, 29), W=(57, 20), F=[(38, 22), (30, 31), (36, 38)], B=(47, 41))
    return coil(0, ((60, 41, 4.9), (65, 37.5, 4.5), (69, 40, 4), (70, 44, 3.7)), (72, 47, 24, 14, 'x', 20), w, whisk=None, extra=[lambda f: [star(f, *q) for q in ((62, 28, 0), (70, 24, 1), (81, 30, 0))]])


def pain():
    w = dict(S=(48, 36), E=(37, 28), W=(34, 14), F=[(18, 4), (7, 11), (9, 25)], B=(42, 43)), dict(S=(52, 34), E=(52, 22), W=(60, 10), F=[(46, 3), (35, 6), (34, 18)], B=(46, 37))
    return coil(0, ((55, 38, 4.9), (49, 31, 4.6), (50, 23, 4.1), (56, 20, 3.7)), (60, 19.4, -24, 26, 'shut', 16), w, whisk=None, wag=40)


def dying(i):
    if i == 0:
        w = dict(S=(50, 40), E=(39, 33), W=(38, 20), F=[(17, 21), (8, 33), (16, 44)], B=(42, 47)), dict(S=(54, 38), E=(52, 27), W=(59, 16), F=[(42, 13), (32, 20), (36, 30)], B=(47, 40))
        return coil(0, ((60, 40, 4.9), (62, 33, 4.5), (66, 30.6, 4), (69, 32, 3.7)), (71.4, 35, 20, 18, 'shut', 14), w, whisk=None)
    d = i - 1; w = [(dict(S=(48, 47), E=(38, 41), W=(33, 30), F=[(14, 35), (6, 46), (17, 55)], B=(40, 53), light=-.05), dict(S=(53, 46), E=(53, 35), W=(60, 26), F=[(43, 23), (34, 30), (38, 39)], B=(46, 47))),
                    (dict(S=(48, 51), E=(40, 47), W=(32, 43), F=[(13, 47), (6, 55), (20, 60)], B=(40, 57), light=-.05), dict(S=(53, 49), E=(55, 43), W=(61, 38), F=[(45, 36), (37, 41), (41, 47)], B=(47, 50)))][d]
    p = coil(0, (), (72, 52.6 + d * 1, 6 - d * 4, 10 - d * 4, 'shut' if d else 'x', 16 - d * 6, None, .55), w, whisk=None)
    p['spine'] = [(12, 50 + d * 6, .8), (15, 54 + d * 3.6, 1.6), (21, 56.6 + d, 2.6), (29, 54 + d * 2, 3.8), (36, 50.6 + d * 2, 4.6), (43, 51 + d * 1.4, 5), (49, 55.4 + d * .4, 5.2), (56, 56.6, 5), (62, 53.6 + d * 1.4, 4.6), (68, 54 + d, 3.9)]
    p['ridge'] = [(.2, 3), (.3, 3.6), (.4, 4), (.5, 4.4), (.6, 4.6), (.7, 4.6), (.8, 5)]; return p


def frames():
    out = []
    for p in [fly(i) for i in range(4)] + [strike(i) for i in range(4)] + [coil(0), coil(1), spew(), stunned(), pain()] + [dying(i) for i in range(3)]: f = Frame(96, 64); serpent(f, p); out.append(f.image())
    return out


if __name__ == '__main__': sheet(frames()).save(sys.argv[1])
