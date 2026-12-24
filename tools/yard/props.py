"""Our own odds and ends for the yard: signs, awning, soot, frost, boards. Drawn by code, so edit them here, not in the png."""
import os, random
from PIL import Image
P = {'.': None, 'k': '#2b1409', 'd': '#5a2c10', 'm': '#8c4a1c', 'b': '#b9692c', 'l': '#e29a4a', 'y': '#ffd27a', 'w': '#fff6e0', 'g': '#c9c3b8', 's': '#8d8a90', 'x': '#54525c', 'r': '#c8362c', 'R': '#8a1f24', 'G': '#4f9b3a', 'B': '#4c79c9', 'i': '#d8f4ff', 'I': '#8fd0f2', 'J': '#5a9fd6'}
def rgb(h, a=255): return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5)) + (a,)
class Sheet:
    def __init__(s, w, h): s.im, s.at, s.x, s.y, s.h = Image.new('RGBA', (w, h)), {}, 0, 0, 0
    def add(s, name, im):
        if s.x + im.width > s.im.width: s.x, s.y, s.h = 0, s.y + s.h, 0
        s.im.paste(im, (s.x, s.y)); s.at[name] = (s.x, s.y, im.width, im.height); s.x += im.width; s.h = max(s.h, im.height)
def art(rows):
    im = Image.new('RGBA', (max(map(len, rows)), len(rows)))
    for y, r in enumerate(rows):
        for x, c in enumerate(r):
            if P[c]: im.putpixel((x, y), rgb(P[c]))
    return im
def rect(im, x0, y0, x1, y1, c, a=255): [im.putpixel((x, y), rgb(c, a)) for y in range(y0, y1) for x in range(x0, x1) if 0 <= x < im.width and 0 <= y < im.height]

def board(w, h):
    """Signboard: frame, a light edge on top, cut corners."""
    im = Image.new('RGBA', (w, h)); rect(im, 0, 0, w, h, P['k']); rect(im, 1, 1, w - 1, h - 1, P['m']); rect(im, 1, 1, w - 1, 2, P['l']); rect(im, 1, h - 2, w - 1, h - 1, P['d']); rect(im, 2, 3, w - 2, h - 2, P['b'])
    rng = random.Random(w * h)
    for _ in range(w * h // 40): x, y = rng.randrange(3, w - 5), rng.randrange(4, h - 2); rect(im, x, y, x + rng.randrange(2, 4), y + 1, P['m'])
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)): im.putpixel((x, y), (0, 0, 0, 0))
    return im
CLOCHE = art(['.....ww.....', '....wggw....', '...wwwwgg...', '..wwwwgggg..', '.wwwggggggs.', '.wwggggggss.', 'wwgggggggsss', 'kkkkkkkkkkkk', '.ggggssssss.'])
CRATE = art(['kkkkkkkkkk', 'klllllllyk', 'kbmbbbbmbk', 'kbbmbbmbbk', 'kbbbmmbbbk', 'kbbbmmbbbk', 'kbbmbbmbbk', 'kbmbbbbmbk', 'kddddddddk', 'kkkkkkkkkk'])
GEAR = art(['....ss....', '.s.sggs.s.', '.sggggggs.', '..ggxxgs..', 'sggx..xgss', 'sggx..xgss', '..ggxxgs..', '.sgggggss.', '.s.sgss.s.', '....ss....'])
PLATE = ['.........kkkkkkkkkkkk.........', '......kkkllllllllllllkkk......', '.....kllbbbbbbbbbbbbbbllk.....', '....klbbmmmmmmmmmmmmmmbbmk....', '...klbmmwwwwwwwwwwwwwwmmbmk...', '..klbmwwwwwwwwwwwwwwwwwwmbmk..', '.klbmwwwwwwwwwwwwwwwwwwwwmbmk.', '.klbwwwwwwwwwwwwwwwwwwwwwwbmk.', '.kbmwwwwwwwggggggggwwwwwwwmbk.',
         'klbwwxwwwggwwwwwwwwggwwwxxwbmk', 'klbwxwxwgwwwwwwwwwwwwgwwxxwbmk', 'klbwxwxwgwwwggggggwwwgwwxxwbmk', 'klbwxwxgwwwgwwwwwwgwwwgwxxwbmk', 'klbwxxxgwwgwwwwwwwwgwwgwxxwbmk', 'klbwwxwgwwgwwwwwwwwgwwgwxwwbmk', 'klbwwxwgwwgwwwwwwwwgwwgwxwwbmk', 'klbwwxwgwwgwwwwwwwwgwwgwxwwbmk', 'klbwwxwgwwwgwwwwwwgwwwgwxwwbmk', 'klbwwxwwgwwwggggggwwwgwwxwwbmk', 'klbwwxwwgwwwwwwwwwwwwgwwxwwbmk',
         'klbwwxwwwggwwwwwwwwggwwwxwwbmk', '.kbmwwwwwwwggggggggwwwwwwwmbk.', '.klbwwwwwwwwwwwwwwwwwwwwwwbmk.', '.kbbmwwwwwwwwwwwwwwwwwwwwmbmk.', '..kbbmwwwwwwwwwwwwwwwwwwmbmk..', '...kbbmmwwwwwwwwwwwwwwmmbmk...', '....kmbbmmmmmmmmmmmmmmbbmk....', '.....kmmbbbbbbbbbbbbbbmmk.....', '......kkkmmmmmmmmmmmmkkk......', '.........kkkkkkkkkkkk.........']
def sign(icon, w=30, h=15):
    im = board(w, h); im.alpha_composite(icon, ((w - icon.width) // 2, max(2, (h - icon.height) // 2 + (h - icon.height) % 2))); return im
def awning(w, a='#d8433a', b='#fff1dc'):
    """A striped awning with scallops."""
    im = Image.new('RGBA', (w, 14)); dark = {a: '#a02a2c', b: '#d9bfa4'}
    for x in range(w):
        c = a if x // 5 % 2 == 0 else b; edge = x % 5 in (0, 4)
        for y in range(14):
            if y >= 12 and edge: continue
            im.putpixel((x, y), rgb(P['k'] if y == 0 or x in (0, w - 1) and y < 12 else dark[c] if y in (9,) or y >= 12 else dark[c] if y == 10 and edge else c))
    return im
def plank(w, tilt=0):
    im = Image.new('RGBA', (w, 6 + abs(tilt)))
    for x in range(w):
        o = round(tilt * x / (w - 1)) if tilt >= 0 else round(-tilt * (1 - x / (w - 1)))
        for y, c in enumerate('klbbdk'): im.putpixel((x, y + o), rgb(P[c] if 0 < x < w - 1 else P['k']))
        if x in (2, w - 3): im.putpixel((x, o + 2), rgb(P['g'])); im.putpixel((x, o + 3), rgb(P['x']))
    return im
def noise(w, h, cell, rng):
    g = [[rng.random() for _ in range(w // cell + 2)] for _ in range(h // cell + 2)]; s = lambda t: t * t * (3 - 2 * t)
    def at(x, y): fx, fy = x / cell, y / cell; i, j = int(fx), int(fy); u, v = s(fx - i), s(fy - j); return (g[j][i] * (1 - u) + g[j][i + 1] * u) * (1 - v) + (g[j + 1][i] * (1 - u) + g[j + 1][i + 1] * u) * v
    return at
BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]
def stain(w, h, color, levels, seed, top):
    """Soot or frost patches in steps of transparency with pixel dithering. top is how much denser toward the top."""
    rng = random.Random(seed); a, b = noise(w, h, 23, rng), noise(w, h, 9, rng); im = Image.new('RGBA', (w, h))
    for y in range(h):
        for x in range(w):
            v = .62 * a(x, y) + .38 * b(x, y) + top * (1 - y / h) - .5 + (BAYER[y % 4][x % 4] / 16 - .5) * .10
            for lim, alpha in levels:
                if v > lim: im.putpixel((x, y), rgb(color, alpha)); break
    return im
def icicles(w, seed):
    rng = random.Random(seed); im = Image.new('RGBA', (w, 14)); x = 0
    while x < w - 2:
        n, k = rng.choice([4, 6, 8, 11, 13]), rng.choice([2, 3, 3])
        for y in range(n):
            half = k if y < n * .45 else max(1, k - 1) if y < n * .75 else 1
            for i in range(half): im.putpixel((min(w - 1, x + i), y), rgb(P['w'] if i == 0 else P['i'] if i < half - 1 or half == 1 else P['J'], 240))
        x += k + rng.choice([0, 1, 1, 3])
    return im
def repair():
    im = board(20, 14); ham = art(['..xxxxs.', '.xsssgx.', '.xxxxxx.', '...dl...', '...dl...', '...dl...', '...dl...', '...dd...']); im.alpha_composite(ham, (6, 3)); return im
def scaffold(w, h):
    """Scaffolding over a repair."""
    im = Image.new('RGBA', (w, h))
    for x in (0, w // 2 - 1, w - 3): rect(im, x, 0, x + 3, h, P['m']); rect(im, x, 0, x + 1, h, P['l']); rect(im, x + 2, 0, x + 3, h, P['d'])
    for y in range(6, h - 6, 24): rect(im, 0, y, w, y + 5, P['b']); rect(im, 0, y, w, y + 1, P['l']); rect(im, 0, y + 4, w, y + 5, P['k'])
    return im

def rack():
    """A 48 x 60 storage rack: three shelves, a dark back wall so the goods read."""
    im = Image.new('RGBA', (48, 60)); rect(im, 0, 0, 48, 58, P['k']); rect(im, 3, 3, 45, 56, '#3a1c10')
    for x in range(6, 45, 7): rect(im, x, 3, x + 1, 56, '#2f150b')
    for x in (0, 44): rect(im, x, 0, x + 4, 60, P['k']); rect(im, x + 1, 1, x + 3, 59, P['m']); rect(im, x + 1, 1, x + 2, 59, P['b'])
    rect(im, 1, 0, 47, 1, P['k']); rect(im, 1, 1, 47, 3, P['b']); rect(im, 1, 1, 47, 2, P['l'])
    for y in (19, 37, 55): rect(im, 1, y, 47, y + 4, P['k']); rect(im, 1, y, 47, y + 1, P['l']); rect(im, 1, y + 1, 47, y + 3, P['b']); rect(im, 1, y + 2, 47, y + 3, P['m'])
    return im
def chalk():
    """Restaurant board: a slate in a frame, the game draws stars and the taste of the week on it."""
    im = Image.new('RGBA', (48, 30)); rect(im, 0, 0, 48, 30, P['k']); rect(im, 1, 1, 47, 29, P['b']); rect(im, 1, 1, 47, 2, P['l']); rect(im, 1, 28, 47, 29, P['d']); rect(im, 3, 3, 45, 27, P['k']); rect(im, 4, 4, 44, 26, '#28443c')
    rng = random.Random(5)
    for _ in range(26): x, y = rng.randrange(4, 42), rng.randrange(4, 26); rect(im, x, y, x + rng.randrange(1, 4), y + 1, '#2f5046')
    rect(im, 8, 15, 40, 16, '#5d7d6c'); return im
def sale():
    """A '%' banner: you can see the sale even without letters."""
    im = Image.new('RGBA', (48, 13)); rect(im, 0, 1, 48, 12, P['k']); rect(im, 1, 2, 47, 11, P['r']); rect(im, 1, 9, 47, 11, P['R']); pct = ['ww..w', 'ww.w.', '..w..', '.w.ww', 'w..ww']
    for x in (6, 21, 36): im.alpha_composite(art(pct), (x, 4))
    return im
WATER = art(['..kkkkkkkk..', '.kJJIIIIJJk.', 'kJIIwIIIIIJk', 'kJJIIIIwIIJk', '.kJJJJJJJJk.', '..kkkkkkkk..'])
def cart():
    """A hand cart with crates: sides, spokes, shafts."""
    im = Image.new('RGBA', (46, 24)); rect(im, 0, 6, 36, 16, P['k']); rect(im, 1, 7, 35, 15, P['b']); rect(im, 1, 7, 35, 8, P['l']); rect(im, 1, 11, 35, 12, P['d']); rect(im, 1, 14, 35, 15, P['m'])
    for x in (10, 24): rect(im, x, 6, x + 2, 16, P['d'])
    rect(im, 35, 9, 46, 11, P['m']); rect(im, 35, 8, 46, 9, P['l']); rect(im, 35, 11, 46, 12, P['k'])
    wheel = art(['..kkkkkk..', '.kllllllk.', 'klk.dd.kmk', 'kl.kddk.mk', 'kldddddddk', 'kldddddddk', 'kl.kddk.mk', 'kmk.dd.kmk', '.kmmmmmmk.', '..kkkkkk..']); im.alpha_composite(wheel, (3, 13)); im.alpha_composite(wheel, (22, 13)); return im
def build(path):
    s = Sheet(256, 640); s.add('soot', stain(208, 192, '#120c0c', ((.24, 205), (.13, 160), (.03, 105), (-.05, 55)), 5, .28)); s.add('frost', stain(208, 192, '#dff6ff', ((.26, 190), (.14, 135), (.04, 85), (-.05, 45)), 11, .10))
    s.add('round', art(PLATE)); s.add('diner', sign(CLOCHE, 34, 16)); s.add('depot', sign(CRATE, 34, 16)); s.add('works', sign(GEAR, 34, 16)); s.add('awning', awning(56)); s.add('small', board(20, 20)); s.add('repair', repair())
    s.add('plank', plank(30)); s.add('plank+', plank(30, 9)); s.add('plank-', plank(30, -9)); s.add('ice1', icicles(100, 3)); s.add('ice2', icicles(100, 8)); s.add('scaffold', scaffold(48, 88))
    s.add('sale', sale()); s.add('rack', rack()); s.add('chalk', chalk()); s.add('water', WATER); s.add('cart', cart()); s.im = s.im.crop((0, 0, 256, s.y + s.h)); s.im.save(path); return s
if __name__ == '__main__':
    import sys; s = build(sys.argv[1]); im = Image.new('RGBA', s.im.size, (110, 130, 90, 255)); im.alpha_composite(s.im); im.resize((im.width * 4, im.height * 4), 0).convert('RGB').save(sys.argv[2]); print(s.at)
