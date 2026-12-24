"""Gorislav: a young fire dragon. Big head, lean body, flame instead of a crest, charred wing tips."""
import math, sys
import numpy as np
from pix import *
from wing import wing, lerp

LINE = rgb('#4a1024'); INNER = rgb('#831c2a')
BODY = ramp('#831c2a', '#bb2d2a', '#de4a2c', '#f27235', '#ffa546')
BELLY = ramp('#c05c2e', '#ffa546', '#ffd45c', '#fff0ae')
MEM = ramp('#de4a2c', '#f27235', '#ffa546', '#ffd45c'); CHAR = ramp('#33172a', '#54283a')
FARB = ramp('#831c2a', '#831c2a', '#bb2d2a'); FARM = ramp('#831c2a', '#bb2d2a', '#de4a2c')
HORN = ramp('#54283a', '#a87860', '#f3dcae'); FIRE = ramp('#de4a2c', '#ffa546', '#ffd45c'); HOT = ramp('#ffa546', '#ffd45c', '#fff0ae')
WHITE = rgb('#ffffff'); DARK = rgb('#33172a'); MOUTH = ramp('#4a1024', '#831c2a'); EYE = rgb('#ffd45c')
P = {'k': DARK, 'w': WHITE, 'y': EYE, 'o': HOT[0], 'l': LINE, 'r': BODY[1], 'd': BODY[0], 'h': BODY[4], 'm': BODY[2], 't': rgb('#fff0ae'), 'p': rgb('#e8607a')}


def scales(x, y, u, t, mat, level):
    """Scales: little arcs in rows along the body, denser where light meets shadow."""
    r = np.floor((t + 1) * 3.2); c = np.floor((u + (r % 2) * 2.5) / 5); fu = (u + (r % 2) * 2.5) % 5
    on = (mat == 0) & (fu < 1.15) & (np.abs(t) < .8); n = hash2(c, r, 3); d = np.zeros(level.shape, int)
    d[on & (n < .5) & (level >= 2)] = -1; d[on & (n > .82) & (level <= 3) & (level >= 1)] = 1
    return d


def bellybands(x, y, u, t, mat, level): return np.where((mat == 1) & (u % 4 < 1.0), -1, 0)


def tex(*a): return scales(*a) + bellybands(*a)


def head(f, M_, jaw=6, eye='sly', glow=0, neck=None):
    """The head in its own coordinates: zero is the back of the skull, the nose points right. jaw is how far the mouth opens, in degrees."""
    J = M(*M_(1.5, 2.6), math.degrees(M_.a) + jaw, M_.k); merge = [(*M_(-3.5, 1), 5.2)] if neck is None else neck
    f.put(f.shape(M_([(-1, -5), (-3.4, -8.6), (-8, -10.6), (-5.4, -6.4), (-3.5, -3.4)]), 2, -.1), FARB[:2] + [HORN[1]], LINE)
    # flame collar behind the cheekbone
    f.put(f.shape(M_([(-1, -3), (-6, -4.6), (-10, -4), (-7.6, -1.6), (-11, 1.6), (-7, 1.8), (-8.4, 5.8), (-3.6, 4.4), (0, 4)]), 2.6, .0, smooth=False), FIRE, LINE, INNER)
    if jaw > 10:
        f.put(f.shape(M_([(1, 1), (14.4, 1.2)]) + J([(13, 1.6), (1, 3)]), 9, .1, smooth=False), MOUTH, LINE)
        if jaw > 18: f.put(f.shape(J([(3, 1.4), (7, .1), (11.6, .6), (10, 2), (4, 3)]), 2, .3), [P['p']], LINE, ring=False)
    f.put(f.shape(J([(-2, -.6), (2, .6), (7, .8), (12.6, .4), (14.2, 1.4), (12.4, 3.2), (7, 4), (2, 3.8), (-2, 2.2)]), 3, -.12), BODY[:4], LINE, INNER, merge=merge)
    if jaw > 14:
        for tx in (12.2, 9.4): f.stamp(*[a - .5 for a in J(tx, -.1)], ['t'], P)
    f.put(f.shape(M_([(-5, -1), (-3.4, -5.4), (.6, -7.4), (4.6, -6.6), (7.4, -4), (11, -3.2), (13.6, -4.4), (16.2, -3.6), (17.4, -1), (16, 1.6), (11, 2), (6.4, 2.6), (2.6, 4.6), (-1.6, 4.8)]), 4.6, .02), BODY, LINE, INNER, merge=merge)
    f.put(f.shape(M_([(1, -6), (-1.2, -10), (-6, -12.6), (-4.2, -8), (-2.6, -4.4)]), 2, .15), HORN, LINE, INNER)
    x, y = M_(4.8, -2.6); x, y = round(x) - 2, round(y) - 2
    if eye == 'sly': f.stamp(x, y, ['ll...', 'wyll.', 'wykyl', '.yky.'], P)
    elif eye == 'mad': f.stamp(x, y, ['ll...', 'yyll.', 'wykyl', '.lll.'], P)
    elif eye == 'wide': f.stamp(x, y, ['.lll.', 'lwwyl', 'lwkyl', '.yyy.'], P)
    elif eye == 'shut': f.stamp(x, y, ['l....', '.lll.', '...ll', 'lll..'], P)
    elif eye == 'x': f.stamp(x, y - 1, ['l...l', '.l.l.', '..l..', '.l.l.', 'l...l'], P)
    f.stamp(*[a - .5 for a in M_(14.8, -2.2)], ['l'], P); f.stamp(*[a - .5 for a in M_(13.8, -2.8)], ['l'], P)
    if jaw <= 10:  # smirk: the corner of the mouth pulled up, a fang sticking out
        a = M_(5.4, 1.2); f.stroke([M_(4.2, .2), a, M_(8, 2.2), M_(13, 1.8)], LINE, True); f.stamp(*[q - .5 for q in M_(12.4, 2.8)], ['t'], P)
    else:
        for tx in (14.4, 11.2, 8.2): f.stamp(*[q - .5 for q in M_(tx, 2.4)], ['t'], P)


def leg(f, pts, foot, ramp_, line=LINE, merge=()):
    """A leg: thigh and shin as a tube, and a foot with claws. foot = x, y, whether it's the near one, foot angle."""
    f.put(f.tube(pts, 8, .02), ramp_, line, INNER, merge=merge); x, y, d = foot[:3]; T = M(x, y, foot[3] if len(foot) > 3 else 0)
    f.put(f.shape(T([(-2.4, -2.6), (1.5, -2.8), (4.6, -.8), (4.4, .9), (-2.4, .9)]), 2.2, .05), ramp_, line, INNER, merge=[(*T(0, -3), 2.8)])
    for i in (4.2, 2.2, .2): f.dot(*T(i, .5), HORN[2] if d else HORN[1])


def spikes(f, body, at, size=5.2, lean=-3.6):
    """A crest of little flame tongues along the spine."""
    for k, s in at:
        j = min(int(np.searchsorted(body.L, k * body.L[-1])), len(body.C) - 1); (x, y, r), (dx, dy) = body.C[j], body.D[j]; nx, ny = dy, -dx
        h = size * s; w = 2.9 * s; bx, by = x + nx * (r - 1), y + ny * (r - 1); q = lambda a, c: (bx + dx * a + nx * c, by + dy * a + ny * c)
        f.put(f.shape([q(-w, -1), q(-w * .8, h * .35), q(lean * s, h * 1.25), q(w * .5, h * .55), q(w, -1)], 1.6, .12, smooth=False), FIRE, LINE, cov=.45)


def tailflame(f, body, s=1, wag=0):
    (x, y, r), (dx, dy) = body.C[0], body.D[0]; a = math.degrees(math.atan2(-dy, -dx)) + wag; T = M(x + dx, y + dy, a, s)
    f.put(f.shape(T([(-1, -1.4), (2, -4.6), (4.6, -3.6), (9, -5), (6.6, -1.4), (10.4, 1), (6, 1.6), (6.2, 4.8), (2, 3.4), (-1, 1.4)]), 2.6, .1, smooth=False), FIRE, LINE, INNER)


def dragon(f, p):
    """p is the pose: spine (tail → neck), head, wings, legs."""
    body = f.tube(p['spine'], 12)
    if p.get('farwing'): wing(f, p['farwing'], FARM, FARB, FARB, LINE, INNER, CHAR, claw=HORN[:2] + [HORN[1]])
    for l in p.get('farlegs', ()): leg(f, *l, FARB)
    tailflame(f, body, p.get('flame', 1), p.get('wag', 0)); spikes(f, body, p.get('spikes', [(.2, .55), (.31, .7), (.42, .85), (.54, 1), (.66, 1), (.77, .95), (.88, .85)]))
    body.v += np.where(body.t > .42, .28, 0); body.mat = ((body.t > .42) & (body.u > body.L[-1] * .16)).astype(np.int8)
    if p.get('glow'):  # fire rises up the throat: the belly and neck glow from inside
        g0, g1 = p['glow']; body.mat = np.where((body.mat == 1) & (body.u > g0 * body.L[-1]) & (body.u < g1 * body.L[-1]), 2, body.mat).astype(np.int8)
    f.put(body, [BODY, BELLY, HOT], LINE, INNER, tex=tex)
    for l in p.get('legs', ()): leg(f, *l, BODY, merge=[(*l[0][0][:2], l[0][0][2] + .8)])
    x, y, a = p['head'][:3]; order = p.get('wingfirst', False)
    if order and p.get('wing'): wing(f, p['wing'], MEM, BODY, BODY[:4], LINE, INNER, CHAR, claw=HORN, merge=[(*p['wing']['S'], 3.4)])
    head(f, M(x, y, a, p.get('hk', 1)), *p['head'][3:])
    if not order and p.get('wing'): wing(f, p['wing'], MEM, BODY, BODY[:4], LINE, INNER, CHAR, claw=HORN, merge=[(*p['wing']['S'], 3.4)])
    for e in p.get('extra', ()): e(f)


def up(b=0): return dict(S=(53, 32 + b), E=(45, 20 + b), W=(52, 7 + b), F=[(32, 3), (19, 9), (16, 21), (25, 30)], B=(39, 37 + b)), dict(S=(59, 31 + b), E=(58, 19 + b), W=(68, 8 + b), F=[(56, 2), (43, 3), (37, 12), (42, 22)], B=(48, 32 + b))
def level(b=0): return dict(S=(53, 32 + b), E=(43, 26 + b), W=(45, 17 + b), F=[(22, 14), (8, 23), (10, 35), (24, 41)], B=(38, 38 + b)), dict(S=(59, 31 + b), E=(59, 22 + b), W=(66, 15 + b), F=[(51, 8), (37, 11), (32, 20), (38, 29)], B=(48, 32 + b))
def down(b=0): return dict(S=(53, 32 + b), E=(49, 42 + b), W=(42, 48 + b), F=[(37, 60.6), (23, 60.4), (12, 54), (14, 45)], B=(36, 38 + b)), dict(S=(59, 31 + b), E=(63, 38 + b), W=(65, 45 + b), F=[(63, 58), (54, 59), (47, 55), (46, 47)], B=(48, 38 + b))
def rise(b=0): return dict(S=(53, 32 + b), E=(43, 24 + b), W=(48, 13 + b), F=[(29, 20), (18, 31), (17, 41), (26, 46)], B=(38, 39 + b)), dict(S=(59, 31 + b), E=(58, 21 + b), W=(66, 13 + b), F=[(51, 13), (41, 20), (37, 28), (42, 34)], B=(48, 32 + b))


def air(wings, bob, neck, head, tail=0, chest=0, glow=None, legs=0, extra=(), wag=0):
    """Airborne pose: legs tucked, the tail steers against the wing beat."""
    sp = [(11, 44 - tail, .8), (18, 47 - tail * .6, 1.9), (27, 45.5 - tail * .2, 3.8), (38, 41, 6.6), (49, 38, 7.8 + chest * .6), (58, 35, 7.2 + chest), *neck]
    sp = [(x, y + bob, r) for x, y, r in sp]; near, far = wings(bob); b = bob
    return dict(spine=sp, head=(head[0], head[1] + bob, *head[2:]), wing=near, farwing=far, glow=glow, wag=wag, extra=extra,
        legs=[([(41, 43 + b, 4.6), (34, 47 + b, 2.9), (29, 49 + b, 1.8)], (26, 51.5 + b - legs, 1, 42)), ([(59, 40 + b, 3.2), (59, 45 + b, 2.3), (63, 46.5 + b, 1.7)], (65.5, 49 + b - legs, 1, 28))],
        farlegs=[([(47, 43 + b, 3.6), (42, 48 + b, 2.4), (38, 50 + b, 1.7)], (36, 52 + b - legs, 0, 40)), ([(63, 39 + b, 2.6), (66, 43 + b, 2), (70, 44 + b, 1.5)], (72, 46 + b, 0, 24))])


NECK = [(65, 30, 5), (70, 24.5, 4.4)]
def fly(i): return air([up, level, down, rise][i], [1, -1, -2, 0][i], NECK, (74, 22.5, [-2, -5, -8, -4][i], 2, 'sly'), [0, 2, 3, 1][i], wag=[8, 0, -10, -2][i])


def flame(x, y, a, k=1, n=0):
    """The jet right at the mouth; further on the game draws the fire."""
    def go(f):
        T = M(x, y, a, k); z = n * .8
        f.put(f.shape(T([(-3, -.6), (2, -2.6), (5, -4.4 - z), (7, -2.6), (11, -3.8 + z), (10, -.4), (13.4, .6), (9.4, 2), (9.6, 4.6 - z), (5.4, 3.4), (2, 2.8), (-3, .8)]), 3.4, .1, smooth=False), FIRE, LINE, None)
        f.put(f.shape(T([(-3, -.4), (3, -1.6), (7, .1), (3, 1.7), (-3, .6)]), 1.5, .4), [HOT[2]], LINE, ring=False)
    return go


def strike(i):
    if i == 0: return air(up, 0, [(64, 28, 5.2), (66, 21, 4.4)], (69, 18.5, -16, 3, 'mad'), 2, .4, legs=1, wag=10)
    if i == 1: return air(up, -1, [(65, 29, 5.6), (67.5, 22.5, 4.8)], (71, 20, -10, 20, 'mad'), 3, 1.4, (.55, 1), wag=16)
    if i == 2: return air(down, 0, [(66, 32, 5.2), (71, 30, 4.4)], (74, 30, 7, 34, 'mad'), 0, .2, (.72, 1), wag=-14, extra=[flame(84, 34.6, 14, .8)])
    return air(rise, 0, [(65, 31, 5), (70, 26.5, 4.4)], (74, 25, 2, 6, 'sly'), 1, wag=-4)


def stand(breath=0, neck=((63, 33, 5.6), (66, 25, 4.6)), head=(69.5, 21.5, 0, 2, 'sly'), wings=None, **k):
    """Sits on all fours; the feet don't move, the chest, neck and wing breathe."""
    b = breath; near = dict(S=(52, 37 - b), E=(41, 29 - b), W=(48, 19 - b), F=[(18, 33 - b * .5), (14, 40 - b * .3), (19, 46), (29, 49)], B=(39, 45), bend=.05, light=-.05)
    far = dict(S=(57, 35 - b), E=(51, 25 - b), W=(57, 15 - b), F=[(33, 23 - b), (28, 30 - b), (32, 37), (39, 40)], B=(47, 38), bend=.05)
    if wings: near, far = wings
    sp = [(10, 53, .8), (14, 57.5, 1.8), (21, 57.5, 3), (29, 52, 5), (37, 47, 8), (47, 44.5, 8 + b * .4), (56, 41 - b * .3, 7.8 + b * .7), *[(x, y - b, r) for x, y, r in neck]]
    return dict(dict(spine=sp, head=(head[0], head[1] - b, *head[2:]), wing=near, farwing=far, spikes=[(.27, .6), (.37, .75), (.48, .9), (.59, 1), (.7, 1), (.8, .95), (.9, .85)], wag=30 + b * 10,
        legs=[([(37, 50, 6), (33, 55, 3.6), (35, 58.5, 2.2)], (36, 61, 1)), ([(56, 46, 4), (56.5, 53, 2.8), (56, 58.5, 2.2)], (57, 61, 1))],
        farlegs=[([(45, 50, 4.6), (43, 55, 3), (45, 58, 2)], (46, 60, 0)), ([(62, 44, 3.2), (64, 52, 2.4), (64, 57.5, 1.9)], (65, 60, 0))]), **k)


def spew():
    w = dict(S=(51, 38), E=(42, 27), W=(46, 15), F=[(24, 11), (12, 20), (12, 32), (22, 41)], B=(38, 45)), dict(S=(56, 36), E=(54, 24), W=(60, 14), F=[(44, 7), (32, 10), (28, 20), (34, 31)], B=(46, 38))
    return stand(0, ((63, 36, 5.4), (68, 32, 4.6)), (71, 31.5, 6, 34, 'mad'), w, glow=(.72, 1), extra=[flame(81.4, 36, 12, .84, 1)])


def stars(pts, c=None):
    def go(f):
        for x, y, big in pts: f.stamp(x, y, ['.l.', 'lyl', '.l.'] if not big else ['..l..', '.lyl.', 'lywyl', '.lyl.', '..l..'], P)
    return go


def tongue(x, y):
    def go(f): f.stamp(x, y, ['lppl', 'lppl', '.ll.'], P)
    return go


def stunned():
    w = dict(S=(50, 42), E=(40, 36), W=(42, 28), F=[(17, 41), (11, 49), (15, 57), (26, 60)], B=(37, 50), bend=.03, light=-.08), dict(S=(55, 40), E=(51, 31), W=(56, 24), F=[(35, 30), (28, 37), (30, 43), (36, 45)], B=(46, 42), bend=.03)
    p = stand(0, ((63, 44, 5.4), (68, 46, 4.4)), (71, 48.5, 14, 16, 'x'), w, extra=[tongue(80, 58.4), stars([(62, 33, 0), (70, 30, 1), (81, 34, 0)])], wag=-10)
    p['spine'] = [(13, 57, .8), (17, 58.5, 1.8), (22, 57.5, 3), (29, 53.5, 5), (37, 49.5, 7.8), (47, 48, 8), (56, 46, 7.4), (63, 46, 5.4), (68, 47, 4.4)]; return p


def pain():
    w = dict(S=(49, 37), E=(39, 28), W=(38, 15), F=[(23, 5), (11, 11), (8, 23), (17, 36)], B=(36, 45)), dict(S=(55, 35), E=(56, 22), W=(64, 12), F=[(54, 3), (42, 4), (34, 12), (36, 26)], B=(45, 38))
    p = stand(0, ((60, 32, 5.6), (61, 25, 4.6)), (64, 21.5, -26, 26, 'shut'), w, wag=50)
    p['legs'][1] = ([(56, 44, 4), (61, 49, 2.8), (65, 49, 2)], (67, 50.5, 1, -20)); p['farlegs'][1] = ([(61, 41, 3.2), (67, 44, 2.3), (70, 43, 1.7)], (72, 44, 0, -28)); return p


def dying(i):
    if i == 0:
        w = dict(S=(49, 41), E=(39, 33), W=(39, 21), F=[(20, 17), (10, 26), (10, 38), (20, 47)], B=(36, 49)), dict(S=(55, 39), E=(53, 28), W=(60, 19), F=[(44, 11), (32, 14), (28, 24), (34, 36)], B=(45, 41))
        p = stand(0, ((63, 40, 5.4), (67, 36, 4.5)), (70, 35, 10, 22, 'shut'), w, wag=10)
        p['spine'] = [(12, 56, .8), (16, 58.5, 1.8), (21, 57.5, 3), (29, 53, 5), (37, 48.5, 8), (47, 47, 8), (56, 45, 7.6), (63, 41, 5.4), (67, 37, 4.4)]
        p['legs'][1] = ([(56, 49, 4), (61, 54, 2.8), (59, 59, 2.2)], (61, 61, 1)); p['farlegs'][1] = ([(62, 48, 3.2), (67, 53, 2.4), (66, 58, 1.9)], (68, 60, 0)); return p
    d = i - 1; w = [(dict(S=(50, 48), E=(41, 42), W=(37, 32), F=[(16, 34), (7, 43), (8, 53), (22, 58)], B=(36, 54), bend=.03, light=-.05), dict(S=(55, 46), E=(54, 36), W=(60, 28), F=[(43, 22), (32, 27), (30, 36), (38, 44)], B=(46, 48))),
                    (dict(S=(50, 50), E=(43, 46), W=(35, 43), F=[(16, 47), (6, 54), (12, 60), (26, 60.4)], B=(37, 57), bend=.02, light=-.05), dict(S=(55, 48), E=(56, 42), W=(61, 38), F=[(46, 36), (37, 39), (35, 44), (40, 48)], B=(47, 50)))][d]
    p = stand(0, (), (71, 53 + d * .4, 6 - d * 3, 9, 'shut' if d else 'x'), w, extra=[tongue(82, 58)] if not d else [], wag=-20, flame=1 - d * .3)
    p['spine'] = [(14, 57, .8), (18, 59, 1.7), (23, 59, 3), (29, 56.5 + d * .5, 4.6), (37, 54 + d * .7, 7), (47, 53 + d * .7, 7.6), (56, 53 + d, 7), (63, 54 + d, 5.4), (68, 54 + d, 4.4)]
    p['legs'] = [([(37, 56, 5), (31, 59, 2.8), (29, 60, 1.8)], (30, 61, 1)), ([(57, 56, 3.6), (62, 59.5, 2.4), (65, 60, 1.8)], (67, 61, 1))]; p['farlegs'] = []; return p


def frames():
    poses = [fly(i) for i in range(4)] + [strike(i) for i in range(4)] + [stand(0), stand(1), spew(), stunned(), pain()] + [dying(i) for i in range(3)]; out = []
    for p in poses: f = Frame(96, 64); dragon(f, p); out.append(f.image())
    return out


if __name__ == '__main__': sheet(frames()).save(sys.argv[1])
