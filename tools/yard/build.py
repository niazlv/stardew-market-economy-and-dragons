"""Builds the Trade Yard maps: uv run --with pillow python tools/yard/build.py [preview folder]"""
import os, random, sys
sys.path.insert(0, os.path.dirname(__file__))
from gamemap import *
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'assets', 'maps'); W, H = 48, 34

MINE = 'spring_ValleyExchange'
PAVE = {(0,0,0,1): [608], (0,0,1,0): [610], (0,1,0,0): [672], (1,0,0,0): [674], (0,0,1,1): [611, 611, 611, 609], (0,1,0,1): [675], (1,0,1,0): [643], (1,1,0,0): [707, 707, 673], (0,1,1,1): [705], (1,0,1,1): [704], (1,1,0,1): [706], (1,1,1,0): [738]}
SHADE = {(0,0,0,1): [325], (0,0,1,0): [327], (0,1,0,0): [375], (1,0,0,0): [377], (0,0,1,1): [326], (0,1,0,1): [350], (1,0,1,0): [352], (1,1,0,0): [376], (0,1,1,1): [328], (1,0,1,1): [378], (1,1,0,1): [403], (1,1,1,0): [353], (1,1,1,1): [351] * 14 + [300, 304, 305, 329]}
def ground(c, table, src, inside, rng, full=None):
    for y in range(c.h):
        for x in range(c.w):
            k = tuple(int(bool(inside(x + dx, y + dy))) for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)))
            if any(k): c.put('Back', x, y, src, full(x, y) if k == (1, 1, 1, 1) and full else rng.choice(table.get(k) or table.get((1, 1, 1, 1)) or [736]))
def cobble(rng): return lambda x, y: (736 + x % 2 + y % 2 * 32) if rng.random() > .07 else rng.choice([641, 646, 770])
def blob(*ovals):
    """A patch of ovals with a ragged edge; grid nodes, so we take a slightly noisy border."""
    return lambda x, y: any(((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 < 1 + .18 * (((x * 7 + y * 13) % 5) / 2 - 1) for cx, cy, rx, ry in ovals)

def tree(c, kind, x, y):
    """A tree with its trunk in cell (x, y): the crown is always on top, the trunk is an obstacle."""
    col, w, trunk = {'oak': (0, 3, [[101], [126]]), 'maple': (3, 3, [[104], [129]]), 'leaf': (6, 4, [[107, 108], [132, 133], [157, 158]]), 'pine': (10, 3, [[111], [136]]), 'cherry': (16, 5, [[118, 119], [143, 144], [168, 169]])}[kind]
    th = len(trunk); left = {'oak': 1, 'maple': 1, 'leaf': 1, 'pine': 1, 'cherry': 2}[kind]
    for j, row in enumerate(trunk):
        for i, t in enumerate(row): c.put('Buildings' if j == th - 1 else 'Front', x + i, y - th + 1 + j, OUT, t)
    for j in range(4):
        for i in range(w): c.put('AlwaysFront', x - left + i, y - th - 3 + j, OUT, col + i + j * 25) if sheet(OUT).crop(((col + i) * 16, j * 16, (col + i) * 16 + 16, j * 16 + 16)).getchannel('A').getextrema()[1] else None
def bush(c, x, y, big=False):
    ids = [[13, 14, 15], [38, 39, 40], [63, 64, 65]] if big else [[88, 89], [113, 114]]
    for j, row in enumerate(ids):
        for i, t in enumerate(row): c.put('Buildings' if j else 'Front', x + i, y + j, OUT, t)
def lamp(c, x, y):
    c.put('Buildings', x, y, TOWN, 1003); c.put('Front', x, y - 1, TOWN, 971); c.put('AlwaysFront', x, y - 2, TOWN, 939); c.put('AlwaysFront', x, y - 3, TOWN, 907)
    c.day.append(f'AlwaysFront {x} {y - 3} 907'); c.night.append(f'AlwaysFront {x} {y - 3} 908'); c.light.append(f'{x} {y - 3} 4')
def fence_h(c, x0, x1, y):
    for x in range(x0, x1): k = 0 if x == x0 else 2 if x == x1 - 1 else 1; c.put('Front', x, y, OUT, 358 + k); c.put('Buildings', x, y + 1, OUT, 383 + k)
def fence_v(c, x, y0, y1):
    for y in range(y0, y1): c.put('Buildings', x, y, OUT, 361 if y == y0 else 436 if y == y1 - 1 else 386 if y % 5 else 411)

RECTS = {'depot': (6, 6, 10, 7, 0), 'works': (19, 5, 11, 8, 12), 'diner': (34, 6, 10, 7, 25)}
def yard():
    c = Canvas(W, H, Outdoors='T'); c.day, c.night, c.light = [], [], []; rng = random.Random(11)
    for y in range(H):
        for x in range(W): c.put('Back', x, y, OUT, 175 if rng.random() > .10 else rng.choice([150, 150, 254, 255, 402, 151, 152]))
    # The cliff behind the yard is a piece of the town map without its swings.
    c.copy('Town', (11, 5, 59, 10), 0, 0, layers=['Back', 'Buildings'], keep=lambda s, i: s == OUT and i not in (118, 119))
    for x in range(W): c.get('Buildings', x, 4) and c.get('Buildings', x, 4)[1] in range(300, 330) and c.put('Buildings', x, 4, None, 0)
    # Above the sixth row lies the cliff's shadow: tree patches don't break it.
    spots = blob((8, 25, 4.6, 3.2), (13, 27, 3, 1.8), (39, 25, 4.4, 3), (36, 27.2, 3.4, 1.4), (17, 9.6, 2.2, 3.6), (31.8, 9, 2.6, 4), (45.6, 10, 3, 5), (1, 9, 3.5, 6))
    ground(c, SHADE, OUT, lambda x, y: y > 5 and spots(x, y), rng)
    ground(c, SHADE, OUT, lambda x, y: y >= 31 or y > 5 and (x <= 1 or x >= 47) and (y < 16 or y > 21), rng)
    dirt(c, lambda x, y: (x <= 16 and 17 <= y <= 20 - (x % 7 == 3)) or (x >= 33 and 17 + (x % 6 == 2) <= y <= 20) or (23 <= x <= 26 - (y % 4 == 1) and y >= 24) or blob((7.5, 19.5, 3.6, 2.6), (40, 19.4, 3.2, 2.7), (41, 27.5, 1.4, 1.2))(x, y), rng)
    pave = lambda x, y: (4 <= x <= 45 and 14 <= y <= 16) or (15 <= x <= 34 and 14 <= y <= 25) or any(a <= x <= a + 3 and 13 <= y <= 14 for a in (9, 23, 37))
    ground(c, PAVE, TOWN, pave, rng, cobble(rng)); c.block('Back', 22, 18, TOWN, 858, 6, 6)
    # Fence, gates, trees: everything outside the lot.
    fence_v(c, 2, 14, 17); fence_v(c, 2, 20, 30); fence_v(c, 45, 14, 17); fence_v(c, 45, 20, 30); fence_h(c, 2, 23, 29); fence_h(c, 26, 46, 29)
    for x, y, big in ((0, 14, 0), (0, 20, 0), (0, 23, 0), (0, 26, 0), (46, 14, 0), (46, 20, 0), (46, 24, 0), (46, 27, 0), (0, 5, 0), (3, 4, 0), (46, 5, 0)): bush(c, x, y, big)
    for x in (0, 1, 46, 47):
        for y in list(range(5, 17)) + list(range(20, 34)): c.get('Buildings', x, y) or c.put('Buildings', x, y, *(c.get('Back', x, y)[:2]))
    for y in range(31, H):
        for x in range(W):
            if not 23 <= x <= 25: c.put('Buildings', x, y, *c.get('Back', x, y)[:2])
    for k, x, y in (('oak', 4, 36), ('cherry', 9, 37), ('pine', 15, 36), ('maple', 20, 36), ('leaf', 28, 37), ('cherry', 34, 37), ('oak', 40, 36), ('pine', 45, 36), ('pine', 17, 8), ('maple', 32, 8), ('oak', 45, 11), ('pine', 1, 9)): tree(c, k, x, y)
    for x, y in ((12, 31), (18, 32), (31, 31), (37, 32), (43, 31), (1, 31)): bush(c, x, y)
    # Buildings: walls are obstacles, roofs and margins go on top.
    for x0, y0, w, h, col in RECTS.values():
        for j in range(12):
            for i in range(w + 2):
                x, y = x0 - 1 + i, 1 + j; wall = 1 <= i <= w and y >= y0; layer = 'Buildings' if wall else 'Front'
                if wall: c.put('Front', x, y, None, 0)
                c.put(layer, x, y, MINE, col + i + j * 37); c.day.append(f'{layer} {x} {y} {col + i + j * 37}'); c.night.append(f'{layer} {x} {y} {col + i + (j + 12) * 37}')
    # The partner's stall and the shared board in the gap between the workshops and the restaurant.
    for j in range(5):
        for i in range(4):
            c.put('Front', 30 + i, 9 + j, MINE, (24 + j) * 37 + 12 + i)
            if j >= 3: c.put('Buildings', 30 + i, 9 + j, MINE, 28 * 37 + 36); c.prop('Buildings', 30 + i, 9 + j, Action='ValleyExchange.' + ('Stall' if i < 3 else 'Board'))
    for (k, r), x, two in zip(RECTS.items(), (10, 24, 38), (3, 1, 2)):
        for i in range(two): c.prop('Buildings', x + i, 12, Action=f'ValleyExchange.Door {k}'); c.prop('Buildings', x + i, 11, Action=f'ValleyExchange.Door {k}')
    put = lambda x, y, i, w, h, solid=1: [c.put('Buildings' if j >= h - solid else 'Front', x + a, y + j, MINE, (24 + j + 5 - h) * 37 + i + a) for j in range(h) for a in range(w)]
    put(16, 9, 0, 3, 5, 2); put(5, 12, 3, 1, 2); put(44, 12, 3, 1, 2)
    put(1, 12, 6, 4, 2); put(3, 10, 4, 2, 2)
    c.put('Front', 41, 12, TOWN, 290); c.put('Front', 42, 12, TOWN, 291); c.put('Buildings', 41, 13, TOWN, 322); c.put('Buildings', 42, 13, TOWN, 323)
    for x, y in ((16, 13), (17, 13), (18, 13), (16, 12), (17, 12), (18, 12), (5, 13), (44, 13)): c.prop('Back', x, y, WaterSource='T')
    lamp(c, 2, 16); lamp(c, 45, 16); lamp(c, 34, 13); lamp(c, 14, 29); lamp(c, 34, 29)
    # Building margins are partly covered by the well, barrels and stall: no night swap there.
    mine = lambda e: (lambda l, x, y, i: c.get(l, int(x), int(y)) == (MINE, int(i), None) or l != 'Front' or c.get(l, int(x), int(y))[0] == TOWN)(*e.split())
    pairs = [(d, n) for d, n in zip(c.day, c.night) if mine(d)]; c.day, c.night = [p[0] for p in pairs], [p[1] for p in pairs]
    c.props.update(Light=' '.join(c.light), DayTiles=' '.join(c.day), NightTiles=' '.join(c.night), Warp=' '.join(f'-1 {y} BusStop 43 {y - 1}' for y in (17, 18, 19)))
    return c

def busgate():
    """The gate at the bus stop: cells 38..47 x 13..20 of the real map with a path going east."""
    c = Canvas(65, 30); c.copy('BusStop', (0, 0, 65, 30), 0, 0); rng = random.Random(3)
    c.clear(40, 16, 48, 19)                                             # Passage under the branches.
    for x in range(43, 48):                                             # A cherry tree grew right on the road.
        for y in range(15, 19): c.put('AlwaysFront', x, y, None, 0)
    for x in range(44, 48):
        for y in range(19, 23): c.put('Front', x, y, None, 0) if c.get('Front', x, y) and c.get('Front', x, y)[1] in (118, 119) else None
    for x, y in ((45, 20), (46, 20)): c.put('Buildings', x, y, OUT, 351)
    c.put('Buildings', 40, 15, OUT, 436); c.put('Buildings', 40, 19, OUT, 361); c.put('Buildings', 40, 20, OUT, 436)
    dirt(c, lambda x, y: x >= 39 and 17 <= y <= 18, rng)
    for x in range(45, 48):
        for y in range(16, 19): t = c.get('Back', x, y); c.put('Buildings', x, y, *t)
    c.put('Buildings', 38, 19, OUT, 435); c.put('Front', 38, 18, OUT, 410); c.prop('Buildings', 38, 19, Action='ValleyExchange.Sign')
    return c.cut(38, 13, 10, 8)

if __name__ == '__main__':
    import facades; facades.dump()
    for season in ('spring', 'summer', 'fall', 'winter'): facades.yard_sheet(season, dict(depot=4, works=6, diner=4) if season != 'fall' else dict(depot=2, works=3, diner=2)).save(f'{DUMP}/Maps_{season}_ValleyExchange.png')
    y, g = yard(), busgate(); y.save(os.path.join(ROOT, 'yard.tmx')); g.save(os.path.join(ROOT, 'busgate.tmx'))
    if len(sys.argv) > 1:
        y.render(2, grid=True).convert('RGB').save(os.path.join(sys.argv[1], 'yard.png')); y.render(2, 'winter').convert('RGB').save(os.path.join(sys.argv[1], 'yardw.png')); y.render(2, 'fall').convert('RGB').save(os.path.join(sys.argv[1], 'yardf.png'))
        b = Canvas(65, 30); b.copy('BusStop', (0, 0, 65, 30), 0, 0); b.paste(g, 38, 13); b.render(3, grid=True, box=(30, 8, 50, 26)).convert('RGB').save(os.path.join(sys.argv[1], 'gate.png'))
