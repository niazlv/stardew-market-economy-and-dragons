"""A wing: shoulder, elbow, wrist, fingers, with a membrane with a cut edge stretched between the fingers."""
import math
import numpy as np
from pix import Part, SS, hash2


def bez(a, c, b, n=8): return [((1 - t) ** 2 * a[0] + 2 * t * (1 - t) * c[0] + t * t * b[0], (1 - t) ** 2 * a[1] + 2 * t * (1 - t) * c[1] + t * t * b[1]) for t in [i / n for i in range(n + 1)]]


def lerp(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(len(a)))


def bow(a, b, k):
    """A finger bent slightly outward: straight sticks look like a blueprint."""
    dx, dy = b[0] - a[0], b[1] - a[1]; return ((a[0] + b[0]) / 2 - dy * k, (a[1] + b[1]) / 2 + dx * k)


def wing(f, w, mem, arm, bone, line, inner, char=None, burn=.74, pull=.34, thick=(2.3, 1.7, 1.1), claw=None, bend=.07, holes=0, seed=0, merge=()):
    """w: S, E, W, F (fingertips from front to back), B (where the membrane meets the side)."""
    S, E, W, F, B = w['S'], w['E'], w['W'], w['F'], w['B']; bend = w.get('bend', bend)
    fingers = [bez(W, bow(W, t, bend), t) for t in F]
    edge = [S, E, W] + fingers[0][1:]
    ends = F + [B]
    for a, b in zip(ends, ends[1:]):
        mid = lerp(a, b, .5); c = lerp(mid, W if b is not B else lerp(W, E, .6), pull); edge += bez(a, c, b)[1:]
    mask = f.poly(edge)
    # folds: inside each lobe the light rolls from the upper finger to the lower one
    ang = lambda p: math.atan2(p[1] - W[1], p[0] - W[0])
    A = [ang(p) for p in F + [B, S]]; base = A[0]; rel = [0.]; prev = base
    for a in A[1:]:
        d = (a - prev + math.pi) % (2 * math.pi) - math.pi; rel.append(rel[-1] + d); prev = a
    sgn = 1 if rel[-2] > 0 else -1; rel = [r * sgn for r in rel]
    for i in range(1, len(rel)): rel[i] = max(rel[i], rel[i - 1] + 1e-3)
    th = np.arctan2(f.Y - W[1], f.X - W[0]) - base; th = (th * sgn + math.pi / 2) % (2 * math.pi) - math.pi / 2
    dist = np.hypot(f.X - W[0], f.Y - W[1]); q = np.zeros(mask.shape); far = np.ones(mask.shape); idx = np.zeros(mask.shape, int)
    lens = [math.dist(W, p) for p in F] + [math.dist(W, B), math.dist(W, S)]
    for i in range(len(rel) - 1):
        sel = (th >= rel[i]) & (th < rel[i + 1]) if i else th < rel[1]; t = np.clip((th - rel[i]) / (rel[i + 1] - rel[i]), 0, 1)
        q = np.where(sel, t, q); far = np.where(sel, lens[i] + (lens[i + 1] - lens[i]) * t, far); idx = np.where(sel, i, idx)
    reach = dist / far; v = .10 + .85 * q ** .8 - .25 * (reach > .9) * (q < .5) + w.get('light', 0); v = np.where(dist < 5, v - .15, v)
    mat = np.zeros(mask.shape, np.int8); ramps = [mem]
    if char:
        # the charred edge is ragged: teeth of different depth, tied to the wing lobe
        bite = hash2(np.floor(q * 5), idx, seed) * .16 - .05 * np.abs(q - .5); mat = ((reach > burn + bite * .9 + .06 * np.sin(q * math.pi)) & (idx < len(F) - 1 + (q < .3))).astype(np.int8); ramps = [mem, char]
    f.put(Part(mask, v, mat), ramps, line, inner, merge=merge)
    for k in reversed(range(len(F))):
        pts = fingers[k][::2]; n = len(pts); f.put(f.tube([(p[0], p[1], thick[2] * (1 - .55 * i / (n - 1))) for i, p in enumerate(pts)], 6, .1), bone, line, None, cov=.42)
        if char: [f.dot(x, y, char[1], True) for x, y in (lerp(W, F[k], .97), lerp(W, F[k], .9))]
    f.put(f.tube([(*S, thick[0]), (*E, thick[1]), (*W, thick[1] * .85)], 10, .05), arm, line, inner, merge=merge)
    if claw:
        dx, dy = w.get('claw', (2, -3)); f.put(f.shape([(W[0] - 1, W[1] - .5), (W[0] + dx, W[1] + dy), (W[0] + 1.4, W[1] + .6)], 1.5, .3, smooth=False), claw, line, None, cov=.35)
