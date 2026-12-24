"""Smeta Saldovna, the tax inspector: portraits, walking, seal prints and a ribbon. smeta.py <folder>

One head for all the portraits: only the eyelids, brows, mouth and where the glasses sit change.
The walk is drawn with letters pixel by pixel: in a 16×32 cell faces don't come out any other way."""
import math, os, sys
import numpy as np
from pix import *

INK = rgb('#2b2640'); HAIR = ramp('#565874', '#8d88a6', '#bcb8cc', '#ebe9f2'); SKIN = ramp('#c67a70', '#eba98a', '#fbd2ae', '#ffe9d0'); SLINE = rgb('#7b3346')
SUIT = ramp('#3a3d56', '#565874', '#7a829c', '#a4adc0'); WHITE = rgb('#fbf7f0'); RIM = rgb('#8c2440'); RED = rgb('#c8384a'); GOLD = ramp('#9c5a34', '#e8ac38', '#ffe48a'); WOOD = ramp('#5c2f2c', '#9c5a34', '#c88a50')
P = {'i': INK, 'a': HAIR[0], 'b': HAIR[1], 'c': HAIR[2], 'h': HAIR[3], 'o': SLINE, 's': SKIN[0], 'k': SKIN[1], 'f': SKIN[2], 'F': SKIN[3], 'd': SUIT[0], 'm': SUIT[1], 'l': SUIT[2], 'L': SUIT[3], 'w': WHITE, 'R': RIM, 'r': RED,
     'n': GOLD[0], 'y': GOLD[1], 'Y': GOLD[2], 'B': WOOD[0], 'C': WOOD[1], 'D': WOOD[2], 'g': rgb('#cdeaf0'), 'e': rgb('#4a6a86')}


def curve(f, pts, c, over=True): f.stroke([(p[0], p[1]) for p in spline(pts, 8)], c, over)


def portrait(mood):
    f = Frame(64, 64); rage = mood == 'rage'; X, Y = (7, 1) if rage else (0, 0); low = {'calm': 0, 'suspect': 1, 'pleased': 0, 'rage': 1}[mood]; Y += low
    at = lambda *q: [(x + X, y + Y, *r) for x, y, *r in q]; sh = lambda pts, R, ramp_, line, inner=None, bias=0, smooth=True, **k: f.put(f.shape(pts, R, bias, smooth), ramp_, line, inner, **k)
    # jacket: narrow shoulders, shoulder pads, sharp lapels
    sh([(7 + X, 66), (8 + X, 58), (13 + X, 53.6), (23 + X, 50), (42 + X, 50), (52 + X * .6, 53.6), (57 + X * .15, 58), (58 + X * .15, 66)], 7, SUIT, INK, bias=.02)
    curve(f, [(15 + X, 57), (14.6 + X, 61), (15.6 + X, 64)], SUIT[0]); curve(f, [(50 + X, 57), (50.6 + X, 61), (49.6 + X, 64)], SUIT[0])
    # neck, high-collar blouse, brooch
    sh(at((27, 44), (38, 44), (38.6, 54), (33, 58), (26.6, 54)), 5, SKIN[:3], SLINE, bias=-.3); 
    sh([(24 + X, 51), (28 + X, 54), (32.6 + X, 56.4), (37 + X, 54), (41 + X, 51), (42 + X, 57), (36 + X, 66), (29 + X, 66), (23 + X, 57)], 3, [SUIT[3], WHITE], INK, bias=.3, smooth=False)
    f.stroke([(32.5 + X, 57), (32.5 + X, 63)], SUIT[3], True); sh([(20 + X, 50.6), (24.6 + X, 50.4), (31.6 + X, 64), (31 + X, 66), (24 + X, 66), (18 + X, 58), (21 + X, 56.6)], 3, SUIT[1:], INK, INK, .02, False); sh([(45 + X, 50.6), (40.6 + X, 50.4), (33.6 + X, 64), (34 + X, 66), (41 + X, 66), (47 + X, 58), (44 + X, 56.6)], 3, SUIT, INK, INK, -.12, False)
    f.stamp(30 + X, 55, ['.iii.', 'iYyni', 'iyrRi', 'inRni', '.iii.'], P); f.stamp(47 + X, 59, ['r..', 'ri.', 'iii'], P, True)
    # ears and hair: slicked back into a tight bun; a pencil stuck through
    for ex, d in ((18, -1), (46.4, 1)): sh(at((ex - 1.8, 28), (ex + 1.8, 28), (ex + 1.8, 33), (ex + .8, 36), (ex - .8, 36), (ex - 1.8, 33)), 2.4, SKIN[:3], SLINE, bias=0, smooth=False); f.dot(ex + X, 36 + Y, WHITE)
    b = f.shape(at((25, 9), (27, 3.8), (33, 2), (39.4, 3.8), (41.6, 9), (39, 13.6), (33, 15), (27, 13.6)), 6, .05); f.put(b, HAIR, INK)
    for q in ([(27, 11), (30, 6), (36, 4)], [(29, 13), (33, 8.4), (39, 6.6)], [(33, 13.6), (37, 10.6), (40, 9.4)]): curve(f, at(*q), HAIR[0])
    sh(at((19, 29), (16.8, 27), (17, 21.6), (20, 14.6), (26, 10.8), (33, 9.8), (40, 10.8), (45.4, 14.6), (48, 21.6), (48.2, 27), (46, 29), (44, 26), (20.4, 26)), 9, HAIR, INK, INK, .02)
    for q in ([(20, 25), (21.6, 17.6), (28.6, 11.6)], [(23, 22), (25.6, 16.4), (31, 11.4)], [(43.4, 22), (40.6, 16.4), (36, 11.4)], [(46, 26), (44.6, 18), (38.6, 11.8)], [(32.6, 17), (33, 11.6)]): curve(f, at(*q), HAIR[0])
    for q in ([(22, 19), (25, 14.4), (29.6, 11.8)], [(29, 16), (31.6, 12)]): curve(f, at(*q), HAIR[3])
    p0, p1 = at((21.6, 13.6), (45.4, 3.6)); a = math.degrees(math.atan2(p1[1] - p0[1], p1[0] - p0[0])); T = M(*p0, a); n = math.dist(p0, p1)
    f.put(f.shape(T([(-3.4, 0), (0, -1.4), (n, -1.4), (n, 1.4), (0, 1.4)]), 2, .1, smooth=False), GOLD, INK); bx = [(27.6, 9.4), (31, 6), (37.4, 5), (39.6, 8.4), (34, 11.4)]
    f.dot(*T(-2.6, 0), INK); f.dot(*T(-1.2, 0), WOOD[2]); f.dot(*T(-.6, .8), WOOD[2]); [f.dot(*T(n - 1, k), RED) for k in (-.9, 0, .9)]; [f.dot(*T(n - 2.2, k), RED) for k in (-.9, 0, .9)]; [f.dot(*T(n - 3.4, k), HAIR[2]) for k in (-.9, 0, .9)]
    sh(at(*bx), 3, HAIR, INK, HAIR[0], .06, clip=f.a.copy())  # a strand over the pencil holds it in the bun
    # face: long, dry, cheekbones and a sharp chin
    face = at((20.4, 24), (23, 19.4), (28, 17), (33, 16.6), (38, 17), (43, 19.4), (45.2, 24), (45.6, 31), (44, 36.6), (40, 43.2), (36, 48.8), (33, 50.2), (29.8, 48.8), (25.6, 43.2), (21.6, 36.6), (19.8, 31))
    m = f.poly(face, True); u = (f.X - 32.5 - X) / 13; v = .74 - .34 * np.clip(u, 0, 1) ** 2 - .5 * np.clip(u - .72, 0, 1) - .5 * np.clip(-u - .8, 0, 1) - .55 * (f.Y > 45.5 + Y + 2.6 * (1 - u * u)) - .42 * (f.Y < 19.4 + Y + 3.2 * u * u)
    hollow = ((np.abs(u) - .62) ** 2 / .04 + ((f.Y - 40 - Y) / 4.4) ** 2) < 1; v = np.where(hollow, v - .32, v); f.put(Part(m, v), SKIN, SLINE, SLINE)
    if mood in ('pleased', 'rage'):
        for cx in (23, 40.6): f.stamp(cx + X, 38 + Y, ['kkk.', '.kkk'] if mood == 'pleased' else ['rr.r', '.rr.', 'r.rr'], {**P, 'r': SKIN[0]}, True)
    # nose: long, thin, with a shadow on the right
    curve(f, at((33.6, 29), (34, 34), (34.6, 37.6)), SKIN[1]); f.stamp(30 + X, 37 + Y, ['.FFfk.', 'kFFfks', 'sssfss', '..kk..'], P, True)
    # wrinkles: stern, but not a caricature
    curve(f, at((28.4, 39.6), (26.8, 42.4), (26.8, 44.4)), SKIN[1]); curve(f, at((37.4, 39.6), (39, 42.4), (39, 44.4)), SKIN[1])
    f.stroke(at((44, 33), (45.4, 34.4)), SKIN[0], True); f.stroke(at((21, 33), (20.4, 34)), SKIN[0], True); f.stroke(at((29.6, 46.4), (35.4, 46.4)), SKIN[1], True)
    if mood in ('suspect', 'rage'): curve(f, at((27, 21.6), (32, 20.8), (38, 21.6)), SKIN[1]); f.stroke(at((32, 25), (32, 27.6)), SKIN[0], True); f.stroke(at((34, 25), (34, 27)), SKIN[0], True)
    eyes(f, X, Y, mood); glasses(f, X, Y + {'suspect': 5}.get(mood, 0), mood); mouth(f, X, Y, mood)
    if rage: stamp_up(f); [curve(f, q, HAIR[0], False) for q in ([(52, 17), (55.6, 14.6), (56.4, 11.6)], [(54, 22), (57.4, 21.4), (59.4, 19)], [(49, 13), (52, 13.6), (53.4, 11.4)])]
    return f.image()


def eyes(f, X, Y, mood):
    L, R = {'calm': (['aaaaaa..', '........', 'iiiiiii.', 'iwwieww.', '.wwieww.', '..kkkk..'], ['..aaaaaa', '........', '.iiiiiii', '.wwiewwi', '.wwieww.', '..kkkk..']),
            'suspect': (['..aaaa..', 'aa....aa', '.kkkkkk.', 'iiiiiiii', '.wwweei.', '..ssss..'], ['...aaaa.', '.aa....a', '........', '.kkkkkk.', '.iiiiiii', '.wwweeii']),
            'pleased': (['.aaaaa..', 'a.......', '..iiiii.', '.iweeiwi', '..ffff..', '.kkkkkk.'], ['..aaaaa.', '.......a', '.iiiii..', 'iweeiwi.', '..ffff..', '.kkkkkk.']),
            'rage': (['ii......', '.iiii...', '...iiii.', 'iiiiiiii', '.wwwiww.', '.wwwiww.', '..kkkkk.'], ['......ii', '...iiii.', '.iiii...', 'iiiiiiii', '.wwiwww.', '.wwiwww.', '.kkkkk..'])}[mood]
    f.stamp(22 + X, 26 + Y - (mood == 'suspect'), L, P, True); f.stamp(35 + X, 26 + Y - (mood == 'suspect') - (mood == 'suspect'), R, P, True)


def glasses(f, X, Y, mood):
    """Cherry-colored cat-eye frames; a chain loops from the temples behind the shoulders."""
    L = ['RR.........', '.RRRRRRRRR.', '.R.......R.', '.R.......R.', '.R.......R.', '.R.......R.', '..R.....R..', '...RRRRR...']; R = [r[::-1] for r in L]
    f.stamp(19 + X, 27 + Y, L, P, True); f.stamp(34 + X, 27 + Y, R, P, True); f.stamp(29 + X, 29 + Y, ['.RRRR.'], P, True)
    gl = {'calm': [(27, 30), (26, 31), (42, 30), (41, 31)], 'suspect': [(22, 31), (23, 30), (24, 30), (37, 31), (38, 30), (39, 30), (27, 32), (42, 32)], 'pleased': [(27, 30), (26, 31), (42, 30), (41, 31)], 'rage': [(26, 33), (27, 32), (42, 32), (41, 33)]}[mood]
    for x, y in gl: f.dot(x + X, y + Y, WHITE, True)
    for pts in ([(18.6, 28), (16.6, 34), (15.6, 42), (18.6, 49), (22, 52)], [(46.4, 28), (48.6, 34), (49.6, 42), (47, 49), (43.6, 52)]):
        path = [(p[0] + X, p[1] + (Y if i == 0 else Y * .4)) for i, p in enumerate(spline(pts, 10))]; f.stroke(path, GOLD[0])
        for i, (x, y) in enumerate(path):
            if i % 4 < 2: f.dot(x, y, GOLD[1] if i % 8 < 4 else GOLD[2])


def mouth(f, X, Y, mood):
    rows, x, y = {'calm': (['.oooooo.', '..rrrr..', '...kk...'], 29, 43), 'suspect': (['.oooo.', 'orrrro', '..kk..'], 29, 43), 'pleased': (['o......o', '.oooooo.', '..rrrr..', '...kk...'], 29, 42),
                  'rage': (['..ooooooo..', '.owwowwowo.', 'owwowwowwoo', 'oooooooooo.', 'owwowwowwo.', '.ooooooooo.', '...rrrrr...'], 28, 41)}[mood]
    f.stamp(x + X, y + Y, rows, P, True)


def stamp_up(f):
    """The raised stamp: a fist on the handle, under it a block with a brass rim and a dripping red pad."""
    f.put(f.tube([(9.4, 70, 6), (8, 54, 5.4), (7.8, 40, 4.6), (10, 26, 4)], 10), SUIT, INK, SUIT[0]); T = M(14.6, 23, -7)
    f.put(f.shape(T([(-3, 3), (-3.4, -3), (-2.8, -8), (2.8, -8), (3.4, -3), (3, 3)]), 3, .05, False), WOOD, INK, INK)
    f.put(f.shape(T([(-7, 5), (-5.6, .6), (0, -1), (5.6, .6), (7, 5)]), 5, .1), WOOD, INK, INK)
    f.put(f.shape(T([(-10.6, 4), (10.6, 4), (11, 11), (-11, 11)]), 4, .02, False), WOOD, INK, INK); f.put(f.shape(T([(-11.2, 10.4), (11.2, 10.4), (11.2, 14), (-11.2, 14)]), 2, .1, False), GOLD, INK, INK); f.put(f.shape(T([(-10.6, 14), (10.6, 14), (10.4, 18.6), (-10.4, 18.6)]), 3, .15, False), [RIM, RED], INK, INK)
    for x, y in ((-6, 7.4), (0, 7), (5, 7.6)): f.stroke([T(x - 1.6, y), T(x + 2, y + .3)], WOOD[2], True)
    for x, y, n in ((8, 44, 2), (19, 43.4, 1)): f.stamp(x, y, ['i.', 'rr', 'ri'][:1 + n] if n < 2 else ['.r.', 'irr', 'irr', '.i.'], {**P, 'i': RIM}, False)
    for i, y in enumerate((16.4, 13.4, 10.4, 7.6)):  # fingers on the handle
        f.put(f.tube([(9, y + .4, 2.3), (14, y - .2, 2.4), (18.6, y + .2, 1.9)], 8, .1), SKIN, SLINE, SKIN[0])
    f.put(f.tube([(7.6, 16, 2.6), (8, 11.6, 2.5), (11.4, 8.2, 2)], 8, .08), SKIN, SLINE, SKIN[0])


# ---------- walking: 16×32, drawn with letters ----------
BUN = ['......aaaa......', '.....ahhcba.....', '....ahhccbba....', '....abccbbaa....', '.....aaaaaa.....']
PEN = ['............rr..', '...........yn...', '..........yn....', '................', '...yn...........', '..Dn............']
FRONT = ['....ahhccbba....', '...ahhhccbbaa...', '..ahhacccabbaa..', '..ahcokffkobaa..', '..acofFFfffkoa..', '..aoffffffffoa..', '..oRRRRffRRRRo..', '..oRwiRffRiwRo..', '..ykwifkkfiwky..', '..y.offkkffo.y..', '..Y..ofrrko..n..', '...y..osso..y...']
DOWN = FRONT[:6] + ['..oRRRRffRRRRo..', '..oRkkRffRkkRo..', '..ykookkfkooky..'] + FRONT[9:]
BACK = ['....ahhccbba....', '...ahhcbbcbaa...', '..ahhcbccbcbaa..', '..ahcbccccbcba..', '..ahcbccccbcba..', '..acbccccccbba..', '..acbccccccbba..', '..oabccccccbao..', '..oaabccccbaao..', '..y.aabbbbaa.y..', '..Y..osssso..n..', '...y..osso..y...']
SIDE = ['......aaaaaa....', '....aahhhccba...', '...ahhhccccbba..', '...ahhccccbofo..', '...ahcccbaoffFo.', '...abccbaofffFo.', '...abbaokRRRRRo.', '....abaosfRwiRfo', '....aayokffwikFo', '.....y.okfffkoo.', '.....Y.oskfrro..', '......y.osooo...']
SBUN = ['...aaaa.........', '..ahhcba........', '..ahccbba.......', '..aabbbaaa......']; SPEN = ['........ry......', '.......yn.......', '................', '................', '.y..............', '.n..............']
TORSO_F = ['....iiwsswii....', '...illwyywmdi...', '..illmlwrwmddi..', '..ilimlwwmdidi..', '..ilimllmmdidi..', '..ilimmlymdidi..', '..iddimmmdiddi..']; TORSO_B = ['....iiwwwwii....', '...illlmmmmdi...', '..ilmlmmmmdddi..', '..ilimlmmmdidi..', '..ilimlmmddidi..', '..ilimmiimdidi..', '..iddimiididdi..']
SKIRT_F = ['....illmmddi....', '....ilmmmddi....', '....ilmmmddi....']; HAND = ['off', '.ko']
TORSO_S = ['......iiswwi....', '.....illmwwwi...', '.....ilmmmdwi...', '.....ilimmmddi..', '.....ilimmmddi..', '.....ilimmmydi..', '.....iddimmddi..']; SKIRT_S = ['......ilmmmdi...', '......ilmmmdi...', '......ilmmmdi...']
CASE_E = ['.nn.', 'iiii', 'iDCi', 'iyCi', 'iCBi', 'iiii']; CASE_W = ['...yy...', 'iiiiiiii', 'iDDCCCBi', 'iDyCCyBi', 'iCCCCBBi', 'iiiiiiii']


def put(f, rows, dy=0, dx=0): f.stamp(dx, dy, rows, P)


def legs_front(f, k, back=False):
    """k: 0 is standing, 1 and 3 are a step with one leg then the other: the supporting one lower, the other tucked."""
    if k in (0, 2): put(f, ['.....osiiso.....', '.....okiiko.....', '....iidiidii....'] if not back else ['.....osiiso.....', '.....osiiso.....', '.....idiidi.....'], 28); return
    rows = ['.....osiiso.....', '....okoidii.....', '....iidi........'] if not back else ['.....osiiso.....', '.....osiidi.....', '.....idi........']
    put(f, rows if k == 1 else [r[::-1] for r in rows], 28)


def legs_side(f, k):
    put(f, {0: ['......osko......', '......osko......', '......iiddi.....'], 1: ['.....osookoi....', '....oso..oki....', '....iii..iddi...'], 3: ['......oskoo.....', '.....osoiko.....', '.....idi.iddi...']}[k if k % 2 else 0], 28)


def hands_front(f, d, a, b, case=True, back=False):
    """The hands swing opposite; the briefcase hangs in her right hand: from the front that's the left edge, from the back the right."""
    if case: put(f, CASE_E, 25 + (b if back else a), 11 if back else 1)
    put(f, HAND, 24 + d + a, 2); put(f, [q[::-1] for q in HAND], 24 + d + b, 11)


def walk_frame(row, k):
    f = Frame(16, 32); d = k % 2
    if row in (0, 2):
        back = row == 2; put(f, TORSO_B if back else TORSO_F, 18 + d); put(f, SKIRT_F[:3 - d], 25 + d); legs_front(f, k, back)
        hands_front(f, d, -(k == 1), -(k == 3), back=back); put(f, BUN, 2 + d); put(f, PEN, 1 + d); put(f, BACK if back else FRONT, 7 + d)
    else:
        g = Frame(16, 32); left = row == 3
        if left: put(g, CASE_W, 24 + d, 7 + (k == 1) - (k == 3))
        legs_side(g, k); put(g, SKIRT_S[:3 - d], 25 + d); put(g, TORSO_S, 18 + d)
        s = {0: 0, 1: -2, 2: 0, 3: 2}[k] * (1 if left else .5); s = int(s)
        put(g, SBUN, 4 + d); put(g, SPEN, 3 + d, 1); put(g, SIDE, 7 + d)
        put(g, ['ilmi', 'ilmi', 'ilmi', 'off.', '.ko.'], 20 + d, 5 + s)
        if not left: put(g, CASE_W, 24 + d, 3 + s)
        g.rgb, g.a = np.roll(g.rgb, -1, 1), np.roll(g.a, -1, 1)  # the nose must not hit the cell edge
        if left: g.rgb, g.a = g.rgb[:, ::-1].copy(), g.a[:, ::-1].copy()
        f = g
    return f


def note_frame(k):
    """Writing in a notepad; the pencil is out of the bun, the briefcase stands by her leg."""
    f = Frame(16, 32); put(f, TORSO_F, 18); put(f, SKIRT_F, 25); legs_front(f, 0); put(f, CASE_E, 25, 1); put(f, BUN, 2); put(f, DOWN, 7)
    put(f, ['.iiiiii.', 'iwwwwwwi', 'iwbbwwwi' if k == 0 else 'iwbbbbwi', 'iwwwwwwi', 'iwbwwwwi' if k == 0 else 'iwbbbwwi', '.iiiiii.'], 20, 6); put(f, ['iiii', 'ilfo', '.offo'[:4]], 23, 11); put(f, ['iiii.', 'illfo', '.iiffo'[:5]], 22, 3 + k)
    put(f, ['..r', '.y.', 'y..', 'i..'], 19 + k, 7 + 2 * k); return f


STAMP = ['....iiii....', '....iDCi....', '...iDDCCi...', '.iiiiCBiiii.', '.iDDDCCCCBi.', '.iYYyyyyyni.', '.irrrrrrRRi.', '.iiiiiiiiii.']


def stamp_frame(k):
    """The briefcase set up as a little table with paper on it; the stamp in both hands over her head, then down."""
    f = Frame(16, 32)
    if k == 0:
        put(f, TORSO_F, 19); put(f, SKIRT_F, 26); put(f, FRONT, 8); put(f, STAMP, 1, 2)
        for x, fl in ((1, False), (12, True)):
            arm = ['.oo', 'oFf', 'ofk', 'iww', 'il.', 'il.', 'il.', 'il.', 'il.', 'il.', 'il.', 'il.', 'il.', 'ill', '.il']; put(f, [r[::-1] for r in arm] if fl else arm, 6, x)
    else:
        put(f, TORSO_F, 19); put(f, SKIRT_F, 26); put(f, BUN, 3); put(f, PEN, 2); put(f, DOWN, 8); put(f, ['..iilm....mdii..', '..ilm......mdi..', '...ii......ii...'], 20); put(f, STAMP[2:], 20, 2); put(f, ['.oooooo.', 'oFfofFko', '.oooooo.'], 19, 4)
    put(f, ['..iiiiiiiiii..', '.iwwwwwwwwwwi.', '..iiiiiiiiii..'], 24 + (k == 1) * 0, 1) if k == 0 else put(f, ['.iwrrrrrrrrwi.', '..iiiiiiiiii..'], 25, 1)
    put(f, ['..iDDDCCCCBi..', '..iDyCCCCyBi..', '..iCCCCCCBBi..', '..iiiiiiiiii..'], 27, 1)
    if k: put(f, ['r', 'r'], 23, 1); put(f, ['r', 'r'], 23, 14)
    return f


def walk(): return sheet([walk_frame(r, k).image() for r in range(4) for k in range(4)] + [note_frame(0).image(), note_frame(1).image(), stamp_frame(0).image(), stamp_frame(1).image()], 4)


def portraits(): return sheet([portrait(m) for m in ('calm', 'suspect', 'pleased', 'rage')], 4)


# ---------- prints and ribbon ----------
def star(x, y, r, k=.42): return [(x + math.sin(i * math.pi / 5) * (r if i % 2 == 0 else r * k), y - math.cos(i * math.pi / 5) * (r if i % 2 == 0 else r * k)) for i in range(10)]


def sign(kind):
    """The print's symbol large, as a silhouette: check mark, quill, coin, lightning."""
    f = Frame(48, 32); fit = lambda pts: [(24.5 + (x - 24.5) * .9, 6.4 + (y - 3) * .8) for x, y in pts]; on = lambda pts, c=.5, sm=False: f.down(f.poly(fit(pts), sm).astype(float)) >= c; ring = lambda R: f.down((np.hypot(f.X - 24.5, f.Y - 13.4) < R).astype(float)) >= .5
    if kind == 'check': return on([(14, 12.4), (17.6, 8.8), (22, 13), (31.4, 3.6), (35, 7), (22, 20)])
    if kind == 'bolt': return on([(26.6, 3), (17, 13), (22.6, 13), (18.4, 21), (31.6, 9.8), (25.8, 9.8), (32, 3)])
    if kind == 'coin': return (ring(7.4) & ~ring(6)) | on(star(24.5, 12.2, 5.6))
    m = on([(37, 2.6), (37, 7), (34.4, 10.6), (31.4, 11), (33, 12.4), (29.6, 15), (26.6, 15), (27.6, 16.6), (21, 17.6), (19.4, 14.6), (20.4, 10), (24, 6), (30, 3.4)]); rib = Frame(48, 32); rib.stroke(fit([(30, 8.6), (21, 17.4)]), INK); q = Frame(48, 32); q.stroke(fit([(20.6, 16), (16, 20.6)]), INK); q.stroke(fit([(21.7, 16), (17.1, 20.6)]), INK); w = Frame(48, 32); w.stroke([(23, 20), (33, 20)], INK)
    return (m & ~rib.a) | q.a | w.a


def grain(w, h, seed, k): g = ndi.gaussian_filter(np.random.RandomState(seed).rand(h, w), k, mode='wrap'); return (g - g.mean()) / g.std()


def imprint(kind, ink, seed, form):
    """A print: double frame, symbol on top, an empty strip for the word (x 6–41, y 22–27). The ink went on unevenly."""
    W, H = 48, 32; y, x = np.mgrid[0:H, 0:W]; m = np.zeros((H, W), bool)
    def box(g, cut):  # frame with cut corners
        dx = np.minimum(x - g, W - 1 - g - x); dy = np.minimum(y - g, H - 1 - g - y); return (dx >= 0) & (dy >= 0) & (dx + dy >= cut)
    c = {'round': 5, 'square': 1, 'cut': 7, 'jag': 3}[form]; wide = 2 if form in ('cut', 'jag') else 1
    m |= box(1, c) & ~box(1 + wide, c); m |= box(2 + wide, max(c - 1, 0)) & ~box(3 + wide, max(c - 1, 0))
    if form == 'jag':  # the shutdown frame is cracked
        for px, py in ((9, 1), (10, 2), (9, 3), (10, 4), (37, 27), (38, 28), (37, 29), (38, 30), (45, 11), (44, 12), (43, 12), (46, 11)): m[py, px] = False
    m |= sign(kind)
    for y0, n in ((10, 5), (13, 7), (16, 5)):  # strokes on the sides, like a postmark cancellation
        for x0 in (*range(12 - n + 2, 14), *range(35, 35 + n)): m[y0, x0] = True
    # unevenness: the pad edge wobbles, patches didn't print
    big, small = grain(W, H, seed, 4), grain(W, H, seed + 50, .7); out = np.zeros((H, W, 4), np.uint8); v = big * .62 + small * .5
    keep = m & (v < 1.75); halo = ndi.binary_dilation(m, CROSS) & ~m & (small > 1.7) & (big < .2) & box(1, c)
    lvl = np.where(v > .95, 2, np.where(v < -.45, 0, 1))
    for yy, xx in zip(*np.nonzero(keep)): out[yy, xx] = (*ink[lvl[yy, xx]], 255)
    for yy, xx in zip(*np.nonzero(halo)): out[yy, xx] = (*ink[2], 255)
    return Image.fromarray(out, 'RGBA')


def stamps():
    I = [ramp('#1f6b3a', '#2f8f4a', '#6dbb78'), ramp('#24478f', '#3a66bd', '#7fa3de'), ramp('#a81f2c', '#d03a3c', '#ee8478'), ramp('#4f0d1e', '#7d1628', '#b04a50')]
    return sheet([imprint('check', I[0], 3, 'round'), imprint('quill', I[1], 12, 'square'), imprint('coin', I[2], 14, 'cut'), imprint('bolt', I[3], 21, 'jag')], 4)


def tape():
    """A 32×16 paper ribbon: torn edges with a period of its width, so it tiles; wax in the middle."""
    f = Frame(32, 16); pap = ramp('#b99a6c', '#dcc596', '#f3e6c4', '#fffbe9'); line = rgb('#6b4a3a'); red = ramp('#7d1628', '#c8303c', '#ee7a6c')
    top = [2, 2, 2, 2, 3, 3, 2, 2, 2, 2, 2, 2, 2, 3, 2, 2, 2, 2, 2, 2, 2, 2, 3, 3, 3, 2, 2, 2, 2, 2, 2, 2]; bot = [13, 13, 13, 13, 13, 13, 12, 12, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 12, 12, 13, 13, 13, 13, 13, 13, 12, 13, 13, 13]
    g = grain(32, 16, 5, 1.1)
    for x in range(32):
        for y in range(top[x], bot[x] + 1):
            c = line if y in (top[x], bot[x]) else pap[3] if y == top[x] + 1 else pap[1] if y == bot[x] - 1 else pap[2]
            if c == pap[2] and g[y, x] > 1.5: c = pap[1]
            f.dot(x, y, c)
        if (x // 2) % 2 == 0: f.dot(x, 5, red[1]); f.dot(x, 10, red[1])  # the dashed line is continuous at the seam: 32 divides by 4
    for x0, t in ((1, ('##.#.##.', '#.##.#.#')), (22, ('.#.##.##', '.##.#.#.'))):  # small seal
        for j, q in enumerate(t):
            for i, ch in enumerate(q):
                if ch == '#': f.dot(x0 + i, 7 + j, HAIR[j])
    rows = ['...lllll...', '.llrrrrrll.', '.lrhhrrrdl.', 'lrhrrwrrrdl', 'lrrrwwwrrdl', 'lrwwwwwwwdl', 'lrrwwwwwrdl', 'lrrwwrwwddl', '.lrwrrrwdl.', '.lldddddll.', '...lllll...']
    f.stamp(10, 2, rows, {'l': rgb('#4f0d1e'), 'r': red[1], 'h': red[2], 'd': red[0], 'w': pap[2]}); return f.image()


def check(d):
    """Sizes, transparency and margin to the edge (portraits are cut at the shoulders below, the ribbon joins at the sides)."""
    bad = 0
    for n, w, h, cols, rows, sides in (('portraits', 64, 64, 4, 1, 'TLR'), ('walk', 16, 32, 4, 5, 'TBLR'), ('stamps', 48, 32, 4, 1, 'TBLR'), ('tape', 32, 16, 1, 1, 'TB')):
        im = np.array(Image.open(f'{d}/{n}.png')); err = [] if im.shape == (h * rows, w * cols, 4) else [f'size {im.shape}']; feet = []
        if not set(np.unique(im[..., 3])) <= {0, 255}: err.append('translucency')
        for i in range(cols * rows):
            a = im[i // cols * h:(i // cols + 1) * h, i % cols * w:(i % cols + 1) * w, 3]; hit = [k for k, e in zip('TBLR', (a[0], a[-1], a[:, 0], a[:, -1])) if e.any() and k in sides]; feet.append(int(np.nonzero(a)[0].max()) if a.any() else -1)
            if hit: err.append(f'frame {i} touches {hit}')
            if not a.any(): err.append(f'frame {i} is empty')
        bad += len(err); print(f'{n}: {im.shape[1]}x{im.shape[0]}, colors {len({tuple(c) for c in im[im[..., 3] == 255][:, :3]})}, bottom {sorted(set(feet))}', 'OK' if not err else err)
    print('ALL OK' if not bad else f'ERRORS: {bad}')


if __name__ == '__main__':
    d = sys.argv[1]; os.makedirs(d, exist_ok=True)
    for n, im in (('portraits', portraits()), ('walk', walk()), ('stamps', stamps()), ('tape', tape())): im.save(f'{d}/{n}.png')
    check(d)
