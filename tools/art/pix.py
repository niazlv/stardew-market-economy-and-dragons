"""Pixel drawing engine: body parts are built as smooth shapes and painted straight into art pixels.

Each part is a mask on a 4x grid, a 'height' for light and a material. When laid into the frame, a part gets
3–5 tones of its own palette and a one-pixel outline: dark on the outside, softer over other parts.
No antialiasing, no translucency: a pixel is either there or not.
"""
import math
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

SS = 4
LIGHT = np.array([-0.46, -0.70, 0.55]); LIGHT = LIGHT / np.linalg.norm(LIGHT)
STEPS = {2: [.35], 3: [.12, .68], 4: [0, .42, .84], 5: [-.12, .26, .64, .92], 6: [-.25, .1, .42, .72, .94]}
CROSS = np.array([[0, 1, 0], [1, 1, 1], [0, 1, 0]], bool)


def rgb(h):
    h = h.lstrip('#'); return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def ramp(*hexes): return [rgb(h) for h in hexes]


def hash2(a, b, seed=0):
    """Stable noise over integer coordinates: the scale pattern doesn't 'swim' between frames."""
    a = np.asarray(a).astype(np.int64); b = np.asarray(b).astype(np.int64)
    h = (a * 374761393 + b * 668265263 + seed * 982451653) & 0xffffffff; h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff
    return ((h ^ (h >> 16)) & 0xffff) / 65535.0


def spline(pts, n=24, closed=False):
    """Catmull-Rom curve through points. Extra columns (radii) are interpolated too."""
    P = np.asarray(pts, float); N = len(P); out = []
    rng = range(N if closed else N - 1)
    for i in rng:
        if closed: a, b, c, d = P[(i - 1) % N], P[i], P[(i + 1) % N], P[(i + 2) % N]
        else: a, b, c, d = P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, N - 1)]
        for k in range(n):
            t = k / n; out.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    if not closed: out.append(P[-1])
    return np.array(out)


class M:
    """Rotate, scale and shift a part's local coordinates (angle in degrees, clockwise is down)."""
    def __init__(s, x=0, y=0, a=0, k=1, flip=False): s.x, s.y, s.a, s.k, s.f = x, y, math.radians(a), k, -1 if flip else 1
    def __call__(s, *p):
        if len(p) == 1: return [s(*q) for q in p[0]]
        x, y = p[0] * s.k, p[1] * s.k * s.f; c, n = math.cos(s.a), math.sin(s.a)
        return (s.x + x * c - y * n, s.y + x * n + y * c, *[r * s.k for r in p[2:]])


class Part:
    """A part ready to lay down: mask, lighting, material number and along/across coordinates for patterns."""
    def __init__(s, mask, v, mat=None, u=None, t=None):
        s.mask, s.v = mask, v; s.mat = np.zeros(mask.shape, np.int8) if mat is None else mat; s.u, s.t = u, t


class Frame:
    def __init__(s, w, h):
        s.w, s.h = w, h; s.rgb = np.zeros((h, w, 3), np.uint8); s.a = np.zeros((h, w), bool); s.line = np.zeros((h, w), bool)
        s.Y, s.X = np.mgrid[0:h * SS, 0:w * SS]; s.X = (s.X + .5) / SS; s.Y = (s.Y + .5) / SS

    # ---------- shapes ----------
    def poly(s, pts, smooth=False, n=10):
        if smooth: pts = spline(pts, n, True)
        im = Image.new('1', (s.w * SS, s.h * SS)); ImageDraw.Draw(im).polygon([(p[0] * SS - .5, p[1] * SS - .5) for p in pts], fill=1); return np.array(im)

    def inflate(s, mask, R, bias=0, soft=.6):
        """Inflates a flat mask: the closer to the edge, the steeper the slope, hence light from the top left and shadow at the bottom right."""
        d = np.clip(ndi.distance_transform_edt(mask) / SS / R, 0, 1); z = R * np.sqrt(1 - (1 - d) ** 2)
        z = ndi.gaussian_filter(z, soft * SS); gy, gx = np.gradient(z, 1 / SS); q = np.sqrt(1 + gx * gx + gy * gy)
        return (-gx * LIGHT[0] - gy * LIGHT[1] + LIGHT[2]) / q + bias

    def shape(s, pts, R=4, bias=0, smooth=True, mat=None):
        m = s.poly(pts, smooth); return Part(m, s.inflate(m, R, bias), mat)

    def tube(s, pts, n=10, bias=0, gap=1.4):
        """A tube of varying thickness along a curve (x, y, r): torso, neck, tail. Coils further along lie on top."""
        C = spline(pts, n); D = np.gradient(C[:, :2], axis=0); D /= np.linalg.norm(D, axis=1)[:, None] + 1e-9
        L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(C[:, :2], axis=0), axis=1))])
        best = np.full(s.X.shape, 9.); U = np.full(s.X.shape, -1e3); T = np.zeros(s.X.shape); O = np.zeros(s.X.shape); V = np.full(s.X.shape, -1.)
        for (x, y, r), (dx, dy), l in zip(C, D, L):
            r = max(r, .3); x0, x1 = max(0, int((x - r) * SS) - 1), int((x + r) * SS) + 2; y0, y1 = max(0, int((y - r) * SS) - 1), int((y + r) * SS) + 2
            if x1 <= 0 or y1 <= 0: continue
            sl = (slice(y0, y1), slice(x0, x1)); ox = (s.X[sl] - x) / r; oy = (s.Y[sl] - y) / r; q = np.hypot(ox, oy)
            hit = (q < 1) & ((q < best[sl]) | (l - U[sl] > gap * 2 * r + 2))
            best[sl] = np.where(hit, q, best[sl]); U[sl] = np.where(hit, l, U[sl]); T[sl] = np.where(hit, -ox * dy + oy * dx, T[sl])
            O[sl] = np.where(hit, oy, O[sl])
            V[sl] = np.where(hit, ox * LIGHT[0] + oy * LIGHT[1] + np.sqrt(np.clip(1 - q * q, 0, 1)) * LIGHT[2], V[sl])
        p = Part(best < 1, V + bias, None, U, T); p.C, p.D, p.L, p.oy = C, D, L, O; return p

    # ---------- laying down ----------
    def down(s, a): return a.reshape(s.h, SS, s.w, SS).mean((1, 3))

    def put(s, p, ramps, line, inner=None, cov=.5, merge=(), tex=None, clip=None, ring=True):
        """Paints a part into pixels. merge is circles (x, y, r) where the seam with the part below isn't drawn (shoulder, neck)."""
        if isinstance(ramps[0], tuple): ramps = [ramps]
        w = s.down(p.mask.astype(float)); m = w >= cov
        if clip is not None: m &= clip
        safe = np.maximum(w, 1e-6); v = s.down(np.where(p.mask, p.v, 0)) / safe
        votes = np.stack([s.down((p.mask & (p.mat == i)).astype(float)) for i in range(len(ramps))]); mat = votes.argmax(0)
        yy, xx = np.nonzero(m)
        if p.u is not None:
            u = s.down(np.where(p.mask, p.u, 0)) / safe; t = s.down(np.where(p.mask, p.t, 0)) / safe
        else: u = t = np.zeros_like(v)
        level = np.zeros(m.shape, int)
        for i, r in enumerate(ramps): level = np.where(mat == i, np.digitize(v, STEPS[len(r)]) if len(r) > 1 else 0, level)
        level = s.tidy(level, mat, m)
        if tex is not None: level = level + tex(np.mgrid[0:s.h, 0:s.w][1], np.mgrid[0:s.h, 0:s.w][0], u, t, mat, level)
        under, uline = s.a.copy(), s.line.copy()
        for y, x in zip(yy, xx): r = ramps[mat[y, x]]; s.rgb[y, x] = r[int(np.clip(level[y, x], 0, len(r) - 1))]
        s.a |= m; s.line &= ~m
        if ring:
            edge = ndi.binary_dilation(m, CROSS) & ~m
            for y, x in zip(*np.nonzero(edge)):
                if under[y, x]:
                    if inner is None or uline[y, x] or any(math.hypot(x + .5 - a, y + .5 - b) < r for a, b, r in merge): continue
                    s.rgb[y, x] = inner
                else: s.rgb[y, x] = line; s.a[y, x] = True; s.line[y, x] = True
            if p.u is not None and inner is not None:
                # fold: the near coil of the tube covers the far one
                g = np.where(m, u, np.nan)
                for y, x in zip(yy, xx):
                    for ay, ax in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)):
                        if 0 <= ay < s.h and 0 <= ax < s.w and m[ay, ax] and g[ay, ax] - g[y, x] > 9: s.rgb[y, x] = line; break
        return m

    @staticmethod
    def tidy(level, mat, m):
        """Removes lone tone pixels: an artist puts shadow in patches, not grains."""
        for _ in range(2):
            out = level.copy(); P = np.pad(level, 1, constant_values=-9); Q = np.pad(np.where(m, mat, -1), 1, constant_values=-1); h, w = level.shape
            nb = np.stack([P[:-2, 1:-1], P[2:, 1:-1], P[1:-1, :-2], P[1:-1, 2:]]); nm = np.stack([Q[:-2, 1:-1], Q[2:, 1:-1], Q[1:-1, :-2], Q[1:-1, 2:]])
            ok = nm == mat; same = ((nb == level) & ok).sum(0); lone = m & (same == 0) & (ok.sum(0) >= 2)
            med = np.where(ok, nb, 0).sum(0) / np.maximum(ok.sum(0), 1); out[lone] = np.round(med[lone]).astype(int); level = out
        return level

    # ---------- pixels ----------
    def dot(s, x, y, c, over=False):
        x, y = int(math.floor(x)), int(math.floor(y))
        if 0 <= x < s.w and 0 <= y < s.h and (not over or s.a[y, x]): s.rgb[y, x] = c; s.a[y, x] = True; s.line[y, x] = False

    def stamp(s, x, y, rows, pal, over=False, flip=False):
        """Places a little piece drawn with letters: an eye, teeth, a nostril. Dot and space are transparent."""
        x, y = int(round(x)), int(round(y))
        for j, r in enumerate(rows):
            for i, ch in enumerate(r[::-1] if flip else r):
                if ch not in '. ': s.dot(x + i, y + j, pal[ch], over)

    def stroke(s, pts, c, over=False):
        """A one-pixel line without doubled 'staircase' pixels."""
        path = []
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            k = max(1, int(math.ceil(max(abs(x1 - x0), abs(y1 - y0)) * 2)))
            for i in range(k + 1):
                q = (int(math.floor(x0 + (x1 - x0) * i / k)), int(math.floor(y0 + (y1 - y0) * i / k)))
                if not path or path[-1] != q: path.append(q)
        i = 1
        while i < len(path) - 1:
            a, b, d = path[i - 1], path[i], path[i + 1]
            if (a[0] == b[0] or a[1] == b[1]) and (d[0] == b[0] or d[1] == b[1]) and a[0] != d[0] and a[1] != d[1]: path.pop(i)
            else: i += 1
        for x, y in path: s.dot(x, y, c, over)

    def image(s): return Image.fromarray(np.dstack([s.rgb, s.a.astype(np.uint8) * 255]), 'RGBA')


def sheet(frames, cols=4):
    w, h = frames[0].size; im = Image.new('RGBA', (w * cols, h * ((len(frames) + cols - 1) // cols)))
    for i, f in enumerate(frames): im.paste(f, (i % cols * w, i // cols * h))
    return im
