"""Goldfang: an ancient treasurer. A heavy body with a paunch, gold scales, ram horns, sideburns, a monocle on a chain,
a wax seal on the chest and one gold fang. On the ground he sits upright, as if behind a desk."""
import math, sys
import numpy as np
from pix import *
from wing import wing, lerp

LINE = rgb('#43200f'); INNER = rgb('#8a4a16')
BODY = ramp('#8a4a16', '#c07a1c', '#e6a628', '#fbd24a', '#fff3a8')
BELLY = ramp('#c08a50', '#ecca8c', '#fff3a8')
MEM = ramp('#561434', '#7f1f3e', '#a8384a', '#cc5a52'); FARM = ramp('#3a0f28', '#561434', '#7f1f3e')
FARB = ramp('#8a4a16', '#8a4a16', '#c07a1c'); HORN = ramp('#8a4a16', '#c08a50', '#ecca8c', '#fffdf2'); FARH = ramp('#8a4a16', '#c08a50')
WHISK = ramp('#c08a50', '#ecca8c', '#fffdf2'); HOT = ramp('#fbd24a', '#fff3a8', '#fffdf2'); MOUTH = ramp('#3a0f28', '#7f1f3e')
P = {'l': LINE, 'd': BODY[0], 'm': BODY[1], 'o': BODY[2], 'y': BODY[3], 'h': BODY[4], 'w': HORN[3], 'c': HORN[2], 'g': rgb('#b4e6ea'), 'k': MEM[0], 'e': rgb('#2f8a5c'), 'r': MEM[3], 'R': MEM[2], 'q': MEM[1]}


def tex(x, y, u, t, mat, level):
    """Big coin scales: a dark arc and a glint beside it."""
    r = np.floor((t + 1) * 3.6); c = np.floor((u + (r % 2) * 2.5) / 5); fu = (u + (r % 2) * 2.5) % 5; n = hash2(c, r, 21); d = np.zeros(level.shape, int)
    on = (mat == 0) & (np.abs(t) < .86) & (n < .72); d[on & (fu < 1.1) & (level >= 1)] = -1; d[on & (fu >= 1.1) & (fu < 2.1) & (n > .4) & (level <= 3)] = 1
    return d + np.where((mat == 1) & (u % 4.4 < 1), -1, 0) + np.where((mat == 3) & (u % 2 < 1), -1, 0)


def bands(x, y, u, t, mat, level): return np.where(u % 3 < 1, -1, 0)


def monocle(f, x, y, eye='calm'):
    x, y = int(round(x)) - 3, int(round(y)) - 3; mid = {'calm': ('ygggy', 'ywkky', 'ygkgy'), 'mad': ('ygggy', 'ykkgy', 'ygkky'), 'empty': ('ywggy', 'ygggy', 'ygggy')}[eye]
    f.stamp(x, y, ['..lll..', '.lyyyl.', 'l' + mid[0] + 'l', 'l' + mid[1] + 'l', 'l' + mid[2] + 'l', '.lyyyl.', '..lll..'], P)


def chain(f, a, b, sag=5):
    pts = [(p[0], p[1]) for p in spline([a, ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2 + sag), b], 14)]; f.stroke(pts, P['l'])
    for i, (x, y) in enumerate(pts):
        if i % 4 < 2: f.dot(x, y, P['h'])


def head(f, M_, jaw=3, eye='calm', chest=None, mono='on', merge=None, spark=0):
    A = math.degrees(M_.a); J = M(*M_(1.5, 3), A + jaw, M_.k); merge = [(*M_(-3.4, 2), 6.4)] if merge is None else merge
    curl = [(-1, -7, 2.6), (-5, -11.4, 2.6), (-10.4, -11, 2.4), (-13, -6.4, 2.1), (-10.8, -2.4, 1.7), (-7.2, -3.4, 1.1), (-7.2, -6, .7)]
    f.put(f.tube(M_([(x + 4.4, y - 1.4, r * .9) for x, y, r in curl[:4]]), 8), FARH, LINE, INNER, tex=bands)
    if jaw > 10:
        f.put(f.shape(M_([(1, 2), (14, 1.6)]) + J([(13, 2), (1, 4)]), 9, .1, smooth=False), MOUTH, LINE)
        if jaw > 18: f.put(f.shape(J([(3, 1.8), (7, .6), (11, 1.2), (9, 2.6), (4, 3)]), 2, .3), [P['r']], LINE, ring=False)
    f.put(f.shape(J([(-5, -1), (1, .6), (7, 1), (12.4, .6), (14.6, 1.8), (14, 4.6), (9, 6), (2, 7), (-4, 6)]), 3.6, -.1), BODY[:4], LINE, INNER, merge=merge)
    if jaw > 10:
        for tx in (12.4, 8.8): f.stamp(*[q - .5 for q in J(tx, .4)], ['w'], P)
    f.put(f.shape(M_([(-6, -1), (-4.8, -6.4), (-.4, -9), (5, -8.6), (8.4, -5.8), (11.6, -5.2), (14.8, -6.2), (17.4, -4), (17.6, -.2), (15, 2.4), (9.4, 2.8), (4, 4.6), (-2, 5.6), (-5.6, 3.4)]), 5, .02), BODY, LINE, INNER, merge=merge)
    # sideburns
    f.put(f.shape(M_([(1.4, -1.6), (-3, -2.4), (-6.4, .4), (-9.6, 2.6), (-6.6, 4), (-8.6, 7.4), (-4.4, 7), (-4, 10.4), (-.6, 7.6), (2, 9), (2.8, 4.6), (4.4, 2.4)]), 3, .05, smooth=False), WHISK, LINE, INNER)
    f.put(f.tube(M_(curl), 8, .1), HORN, LINE, INNER, tex=bands)
    # gold fang: big, outside the lip
    x, y = M_(12.6, 2.2); x, y = round(x) - 1, round(y); f.stamp(x - 1, y, ['lyol', 'lhol', 'lyml', '.ll.'], P)
    if jaw > 10:
        for tx in (15.6, 8.6): f.stamp(*[q - .5 for q in M_(tx, 2.6)], ['w'], P)
    else: f.stroke([M_(4.6, 2), M_(8, 2.8), M_(10.4, 2.6)], LINE, True)
    f.stamp(*[a - .5 for a in M_(15.4, -3.8)], ['l'], P); f.stamp(*[a - .5 for a in M_(14.4, -4.4)], ['l'], P)
    ex, ey = M_(5.8, -3.4)
    if mono == 'on':
        if chest: chain(f, (ex - 1, ey + 3), chest)
        monocle(f, ex, ey, 'mad' if eye == 'mad' else 'calm'); f.stamp(round(ex) - 3, round(ey) - 5, ['.cww..', 'wwwwww', '....ww'] if eye == 'mad' else ['..www.', 'wwwwww', 'w.....'], P)
    else:
        rows = {'x': ['l...l', '.l.l.', '..l..', '.l.l.', 'l...l'], 'shut': ['.....', 'l...l', '.lll.']}[eye]; f.stamp(round(ex) - 2, round(ey) - 2, rows, P); f.stamp(round(ex) - 3, round(ey) - 5, ['..ww..', 'wwwwww'], P)
        if chest and mono: chain(f, chest, mono, 3); monocle(f, *mono, 'empty')
    if spark: sx, sy = x + 1, y + 1; f.stamp(sx - 2, sy - 2, ['..w..', '..w..', 'wwwww', '..w..', '..w..'], P)


def limb(f, pts, foot, ramp_, far=False, merge=()):
    f.put(f.tube(pts, 8, .02), ramp_, LINE, INNER, merge=merge, tex=None if far else tex)
    if foot:
        x, y, a = foot; T = M(x, y, a); f.put(f.shape(T([(-3.4, -3.2), (2, -3.6), (6.2, -1), (6, .9), (-3.4, .9)]), 2.6, .05), ramp_, LINE, INNER, merge=[(*T(-.4, -3.6), 3.2)])
        for i in (5.6, 3.2, .8): q = T(i, .4); f.dot(q[0], q[1], P['c' if far else 'w']); f.dot(*T(i, -.6), P['c'])


def coin(x, y, k=0):
    """A coin in the claws: in profile, three-quarters or head-on."""
    rows = [['.lll.', 'lhyyl', 'lyyol', 'lyyol', '.lll.'], ['.ll.', 'lhyl', 'lyol', 'lyol', '.ll.'], ['..lll..', '.lhhyl.', 'lhyoyyl', 'lyoyyol', 'lyyoyol', '.lyool.', '..lll..']][k]
    return lambda f: f.stamp(x - len(rows[0]) / 2, y - len(rows) / 2, rows, P)


def plates(f, body, at):
    for k, n in at:
        j = min(int(np.searchsorted(body.L, k * body.L[-1])), len(body.C) - 1); (x, y, r), (dx, dy) = body.C[j], body.D[j]; nx, ny = dy, -dx; bx, by = x + nx * (r - 1), y + ny * (r - 1); q = lambda a, c: (bx + dx * a + nx * c, by + dy * a + ny * c)
        f.put(f.shape([q(-n * .7, -1), q(-n * .75, n * .5), q(-n * .35, n), q(n * .25, n * .7), q(n * .6, -1)], 1.8, .1), MEM[1:], LINE, INNER, cov=.45)


def dragon(f, p):
    body = f.tube(p['spine'], 12); near, far = p['wings']; kw = dict(thick=(2.7, 2, 1.2), pull=.28, seed=9)
    if far: wing(f, far, FARM, FARB, FARB, LINE, INNER, claw=FARH, **kw)
    if p.get('back'): wing(f, near, MEM, BODY, BODY[:4], LINE, INNER, claw=HORN[1:], **kw)
    for l in p.get('farlegs', ()): limb(f, *l, FARB, True)
    plates(f, body, p.get('plates', [(.1, 2.6), (.18, 3.2), (.26, 3.8), (.35, 4.4), (.45, 4.8), (.56, 4.8), (.67, 4.6), (.78, 4.2)]))
    body.v += np.where(body.t > .34, .46, 0); body.mat = ((body.t > .34) & (body.u > body.L[-1] * .2)).astype(np.int8); k = p.get('collar', .84)
    if p.get('glow'): body.mat = np.where((body.mat == 1) & (body.u > p['glow'] * body.L[-1]), 2, body.mat).astype(np.int8)
    body.mat = np.where(np.abs(body.u - k * body.L[-1]) < 1.3, 3, body.mat).astype(np.int8)
    f.put(body, [BODY, BELLY, HOT, [MEM[1], MEM[3]]], LINE, INNER, tex=tex)
    j = min(int(np.searchsorted(body.L, k * body.L[-1])), len(body.C) - 1); (x, y, r), (dx, dy) = body.C[j], body.D[j]; cx, cy = x - dy * r * .62, y + dx * r * .62
    if not p.get('back'): wing(f, near, MEM, BODY, BODY[:4], LINE, INNER, claw=HORN[1:], merge=[(*near['S'], 4)], **kw)
    for l in p.get('legs', ()): limb(f, *l, BODY, merge=[(*l[0][0][:2], l[0][0][2] + 1)])
    f.stamp(cx - 2.5, cy - .5, ['.lll.', 'lrRRl', 'lRyRl', 'lRRql', '.lll.'], P)  # wax seal
    x, y, a = p['head'][:3]; h = dict(p['head'][3]); h['chest'] = (cx - 1, cy) if h.get('mono', 'on') else None; head(f, M(x, y, a), **h)
    for e in p.get('extra', ()): e(f)


def up(b=0): return dict(S=(50, 34 + b), E=(41, 21 + b), W=(49, 7 + b), F=[(29, 3), (13, 8), (8, 21), (18, 33)], B=(32, 41 + b)), dict(S=(57, 32 + b), E=(56, 19 + b), W=(65, 8 + b), F=[(54, 2.4), (40, 3), (32, 13), (38, 24)], B=(46, 34 + b))
def level(b=0): return dict(S=(50, 34 + b), E=(40, 27 + b), W=(42, 17 + b), F=[(20, 13), (6, 22), (6, 35), (19, 43)], B=(32, 42 + b)), dict(S=(57, 32 + b), E=(56, 22 + b), W=(64, 14 + b), F=[(49, 7), (35, 10), (29, 20), (36, 30)], B=(46, 34 + b))
def down(b=0): return dict(S=(50, 34 + b), E=(46, 44 + b), W=(39, 49 + b), F=[(35, 60.6), (21, 60.6), (8, 55), (9, 45)], B=(31, 41 + b)), dict(S=(57, 32 + b), E=(62, 40 + b), W=(65, 47 + b), F=[(65, 60), (56, 60.6), (48, 57), (46, 49)], B=(46, 38 + b))
def rise(b=0): return dict(S=(50, 34 + b), E=(40, 25 + b), W=(45, 13 + b), F=[(27, 20), (14, 31), (12, 43), (22, 48)], B=(32, 43 + b)), dict(S=(57, 32 + b), E=(56, 21 + b), W=(64, 12 + b), F=[(50, 12), (40, 19), (35, 27), (40, 33)], B=(46, 34 + b))


def air(wings, bob, neck, head_, tail=0, swing=0, belly=0, **k):
    b = bob; sp = [(11, 47 - tail, 1), (18, 49 - tail * .6, 2.7), (27, 47 - tail * .2, 5.2), (37, 43.5, 9), (47, 41, 10.4 + belly), (56, 36.5, 9 + belly), *neck]
    return dict(dict(spine=[(x, y + b, r) for x, y, r in sp], head=(head_[0], head_[1] + b, *head_[2:]), wings=wings(b),
        legs=[([(38, 46 + b, 6), (32, 52 + b, 3.6), (28, 54 + b, 2.6)], (27 - swing, 57 + b, 30)), ([(57, 42 + b, 4), (59, 48 + b, 3), (63, 49 + b, 2.2)], (65 + swing * .5, 51.6 + b, 22))],
        farlegs=[([(47, 46 + b, 5), (43, 53 + b, 3), (40, 55 + b, 2.2)], (40 - swing, 57.6 + b, 30)), ([(63, 40 + b, 3.2), (67, 45 + b, 2.4), (70, 46 + b, 1.9)], (72 + swing * .5, 48 + b, 18))]), **k)


NECK = [(63, 30, 7), (67, 25, 6.2)]
def fly(i): return air([up, level, down, rise][i], [1, 0, -1.5, 0][i], NECK, (70, 23, [0, -2, -4, -2][i], {}), [0, 2, 3, 1][i], [0, 1, 0, -1][i])


def breath(x, y, a, k=1, n=0):
    """Golden breath: heat with coins in it."""
    def go(f):
        T = M(x, y, a, k); f.put(f.shape(T([(-3, -.8), (2, -3), (5, -4.6 - n), (7.4, -3), (11, -3.6 + n), (10.4, 0), (12, 2.4), (8, 2.8), (6, 4.8 - n), (3, 3.2), (-3, 1)]), 3.2, .15, smooth=False), HOT, LINE, None)
        for q in ((6, -2), (9, 1.4)): q = T(*q); f.stamp(q[0] - 1, q[1] - 1, ['yo', 'om'], P)
    return go


def strike(i):
    if i == 0: return air(up, 0, [(61, 28, 7.2), (62, 21.6, 6.4)], (64.6, 20, -14, dict(eye='mad', spark=1)), 2, 1)
    if i == 1: return air(up, -.5, [(62, 29, 8), (64, 22.6, 6.8)], (67, 21.4, -12, dict(eye='mad', jaw=18)), 3, 1, .8, glow=.66)
    if i == 2: return air(down, 0, [(64, 33, 7), (68, 31, 6.2)], (71, 30.4, 6, dict(eye='mad', jaw=27)), 0, -1, glow=.8, extra=[breath(83.6, 36.6, 14, .74)])
    return air(rise, 0, [(63, 31, 7), (67, 27, 6.2)], (70.4, 25.4, 1, dict(jaw=5)), 1, 0)


def sit(b=0, neck=((55, 28.5, 8), (58, 22.5, 6.8)), head_=(61, 21, 0, {}), wings=None, arm=None, extra=(), **k):
    """Sits upright, belly forward, a coin in his paw. Feet and tail don't move."""
    sp = [(9, 54, 1), (13, 58, 2.4), (21, 58, 4), (29, 55, 7), (37, 50.5, 10.4), (48.5, 46, 13.2 + b * .5), (52.5, 37 - b * .4, 11 + b * .6), *[(x, y - b, r) for x, y, r in neck]]
    w = wings or (dict(S=(46, 34 - b), E=(35, 25 - b), W=(38, 11 - b), F=[(15, 25 - b * .7), (9, 36 - b * .5), (12, 46), (22, 50)], B=(32, 47), bend=.05), dict(S=(51, 32 - b), E=(44, 21 - b), W=(49, 8 - b), F=[(29, 13 - b), (22, 23 - b), (26, 31), (33, 34)], B=(42, 36), bend=.05))
    arm = arm or ([(50, 37 - b, 4.4), (55, 43 - b * .7, 3.2), (62, 41 - b * .7, 2.3)], None)
    return dict(dict(spine=sp, head=(head_[0], head_[1] - b, *head_[2:]), wings=w, plates=[(.12, 2.6), (.22, 3.2), (.33, 4), (.45, 4.6), (.57, 4.8), (.69, 4.6), (.8, 4)], collar=.86,
        legs=[([(38, 52, 8), (44, 56, 5), (47, 58, 3.4)], (48, 61, 0)), arm], farlegs=[([(52, 54, 5), (59, 57, 3.6), (60, 58.6, 2.8)], (61, 60.4, 0)), ([(59, 36 - b, 3.4), (65, 41 - b * .7, 2.5), (66, 44 - b * .7, 1.9)], None)],
        extra=[coin(66.4, 38.4 - b, 0), fingers(63.4, 40.4 - b), *extra]), **k)


def fingers(x, y): return lambda f: f.stamp(x - 1, y - 1, ['.cw', '..l', '.cw'], P)


def spew():
    w = dict(S=(45, 36), E=(34, 25), W=(36, 9), F=[(17, 4), (5, 13), (5, 28), (16, 41)], B=(31, 48)), dict(S=(50, 34), E=(46, 21), W=(53, 8), F=[(39, 3), (27, 7), (22, 18), (29, 29)], B=(41, 38))
    p = sit(0, ((58, 32, 8), (63, 28.6, 6.8)), (66.4, 28, 4, dict(eye='mad', jaw=27)), w, ([(52, 41, 4.6), (59, 47, 3.2), (66, 47, 2.4)], None), glow=.8); p['extra'] = [fingers(67, 46), breath(79.4, 34.2, 12, .9, .5)]; return p


def star(f, x, y, big): f.stamp(x, y, ['..l..', '.lyl.', 'lywyl', '.lyl.', '..l..'] if big else ['.l.', 'lyl', '.l.'], P)


def stunned():
    w = dict(S=(44, 39), E=(33, 32), W=(33, 20), F=[(13, 34), (6, 45), (8, 55), (20, 58)], B=(30, 51), bend=.03), dict(S=(49, 37), E=(43, 27), W=(49, 16), F=[(31, 23), (25, 32), (28, 39), (34, 41)], B=(40, 41), bend=.03)
    p = sit(0, ((58, 37, 8), (64, 36.6, 6.8)), (67, 38.4, 14, dict(eye='x', jaw=14, mono=(66, 57))), w, ([(51, 44, 4.6), (55, 51, 3.4), (60, 56, 2.6)], (61, 60.6, 0)))
    p['spine'][5] = (45, 47, 12); p['spine'][6] = (52, 41.5, 10.4); p['farlegs'].pop(); p['extra'] = [lambda f: [star(f, *q) for q in ((57, 17, 0), (66, 13, 1), (78, 18, 0))]]; return p


def pain():
    w = dict(S=(44, 35), E=(33, 26), W=(31, 12), F=[(17, 3), (5, 9), (3, 23), (13, 37)], B=(30, 48)), dict(S=(49, 33), E=(48, 20), W=(57, 8), F=[(45, 2.4), (32, 4), (25, 14), (31, 27)], B=(40, 37))
    p = sit(0, ((52, 27.5, 8), (52.6, 22.4, 6.8)), (55, 21, -20, dict(eye='shut', jaw=20, mono=(78, 30))), w, ([(51, 38, 4.6), (59, 40, 3.2), (66, 37, 2.6)], None)); p['extra'] = [fingers(67.4, 36), coin(75, 45, 1)]; return p


def dying(i):
    if i == 0:
        w = dict(S=(45, 39), E=(34, 30), W=(34, 16), F=[(17, 14), (6, 24), (6, 38), (17, 49)], B=(30, 50)), dict(S=(50, 37), E=(46, 25), W=(54, 13), F=[(40, 8), (28, 13), (24, 24), (31, 34)], B=(41, 40))
        p = sit(0, ((59, 35, 8), (64, 31, 6.8)), (67, 31.6, 12, dict(eye='shut', jaw=16, mono=(74, 52))), w, ([(53, 44, 4.6), (59, 51, 3.4), (62, 56, 2.6)], (64, 60.6, 0)))
        p['spine'][5] = (46, 46, 12); p['spine'][6] = (53, 40.5, 10.4); p['farlegs'].pop(); p['extra'] = []; return p
    d = i - 1; w = [(dict(S=(45, 46), E=(35, 39), W=(31, 27), F=[(13, 29), (3, 39), (5, 51), (17, 57)], B=(30, 54), bend=.03), dict(S=(50, 44), E=(48, 33), W=(56, 23), F=[(41, 18), (30, 24), (27, 33), (34, 41)], B=(41, 46))),
                    (dict(S=(45, 49), E=(37, 45), W=(29, 41), F=[(12, 46), (3, 54), (8, 60), (22, 60.4)], B=(31, 57), bend=.03), dict(S=(50, 47), E=(50, 39), W=(57, 34), F=[(43, 32), (33, 35), (31, 41), (36, 46)], B=(42, 49)))][d]
    p = sit(0, (), (68, 51 + d * .4, 4 - d * 4, dict(eye='shut' if d else 'x', jaw=8 - d * 5, mono=(87, 44) if not d else (90, 58))), w, collar=.88)
    p['spine'] = [(10, 57, 1), (15, 59, 2.2), (22, 57.6, 4), (30, 54.4, 7), (39, 51 + d * .6, 10), (48, 50 + d, 10.8), (57, 51.4 + d, 9), (64, 53 + d, 7.4), (67, 53.4 + d, 6.6)]
    p['legs'] = [([(38, 54, 6.6), (33, 58.4, 3.4), (30, 59, 2.6)], (30, 61, 0)), ([(57, 55, 4), (60, 58.6, 2.8), (62, 59.4, 2.4)], (63, 61, 0))]; p['farlegs'] = []; p['extra'] = []; return p


def frames():
    out = []
    for p in [fly(i) for i in range(4)] + [strike(i) for i in range(4)] + [sit(0), sit(1), spew(), stunned(), pain()] + [dying(i) for i in range(3)]: f = Frame(96, 64); dragon(f, p); out.append(f.image())
    return out


if __name__ == '__main__': sheet(frames()).save(sys.argv[1])
