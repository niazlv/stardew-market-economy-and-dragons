"""Trade Yard interiors: depot and restaurant by level, a shared workshop hall. Walls, floors and furniture are the game's tiles.
Everything that changes on the go (goods on racks, machines, guests) is drawn by the game: places for them are written to assets/yard/rooms.json.
Run: uv run --with pillow python tools/yard/rooms.py [preview folder]"""
import json, os, sys
from gamemap import *
HERE = os.path.dirname(os.path.abspath(__file__)); MAPS = os.path.join(HERE, '..', '..', 'assets', 'maps')
YARD = 'ValleyExchange_Yard'
SOLID = 48  # an empty townInterior tile: invisible, but on the Buildings layer it blocks

def room(w, h, wall, floor, door, exit, wsrc=WALLS, **props):
    """A room in a frame, like the game's shed: three wall rows, floor, a doorway at the bottom."""
    c = Canvas(w, h, Warp=f'{door} {h} {YARD} {exit[0]} {exit[1]}', **props); c.day, c.night, c.light, c.window = [], [], [], []
    k = 16 if wsrc == WALLS else 32
    for x in range(1, w - 1):
        c.put('Back', x, 1, wsrc, wall); c.put('Back', x, 2, wsrc, wall + k); c.put('Buildings', x, 3, wsrc, wall + 2 * k)
        for y in range(3, h): c.put('Back', x, y, WALLS, floor + x % 2 + y % 2 * 16)
    for l in ('Buildings', 'Front'):
        for x in range(w): c.put(l, x, 0, INN, 9 if x == 0 else 11 if x == w - 1 else 2)
        for y in range(1, h - 2): c.put(l, 0, y, INN, 64); c.put(l, w - 1, y, INN, 68)
        c.put(l, 0, h - 2, INN, 160); c.put(l, w - 1, h - 2, INN, 167)
    for x in range(1, w - 1): c.put('Front', x, h - 2, INN, 161 if x == 1 else 166 if x == w - 2 else 165)
    for x in range(w): c.put('Buildings', x, h - 1, INN, 0); c.put('Front', x, h - 1, INN, 0)
    c.put('Front', door - 1, h - 2, INN, 162 if door > 2 else 161); c.put('Front', door + 1, h - 2, INN, 163); c.put('Front', door, h - 2, None, 0)
    c.put('Buildings', door, h - 1, None, 0)
    for d, i in ((-1, 96), (0, 165), (1, 130)): c.put('Front', door + d, h - 1, INN, i)
    c.data = dict(door=[door, h - 2]); return c

def thing(c, x, y, src, i, w, h, solid=1):
    """An object w x h, top left corner (x, y): the bottom solid rows are obstacles, those above go over whoever walks."""
    cols = sheet(src).width // 16
    for j in range(h):
        for k in range(w): c.put('Buildings' if j >= h - solid else 'Front', x + k, y + j, src, i + j * cols + k)
def solid(c, x, y, w=1, h=1, **prop):
    for j in range(h):
        for i in range(w):
            c.get('Buildings', x + i, y + j) or c.put('Buildings', x + i, y + j, INN, SOLID)
            if prop: c.prop('Buildings', x + i, y + j, **prop)
def act(c, x, y, w, h, action): [c.prop('Buildings', x + i, y + j, Action=action) for i in range(w) for j in range(h)]
def window(c, x):
    c.put('Front', x, 1, INN, 256); c.put('Front', x, 2, INN, 288); c.day += [f'Front {x} 1 256', f'Front {x} 2 288']; c.night += [f'Front {x} 1 1253', f'Front {x} 2 1285']; c.window.append(f'{x} 3 4')
def sconce(c, x, y=2): c.put('Front', x, y, INN, 827); c.light.append(f'{x} {y} 4')
def finish(c, name, out):
    if c.day: c.props.update(DayTiles=' '.join(c.day), NightTiles=' '.join(c.night), WindowLight=' '.join(c.window))
    if c.light: c.props['Light'] = ' '.join(c.light)
    c.save(os.path.join(MAPS, name + '.tmx')); DATA[name] = c.data
    if out: c.render(2, grid=True).convert('RGB').save(os.path.join(out, name + '.png'))
DATA = {}

# ───── Depot ─────
def desk(c, x, y):
    """Office desk: a table with a green lamp, a chair behind it."""
    thing(c, x, y, INN, 1546, 4, 3, 2); act(c, x, y + 1, 4, 2, 'ValleyExchange.Desk depot')
def depot(level):
    w, h, cols, rows = {1: (13, 12, 2, 0), 2: (19, 13, 4, 0), 3: (23, 16, 5, 1), 4: (27, 20, 6, 2)}[level]; door = w // 2
    c = room(w, h, {1: 296, 2: 296, 3: 11, 4: 11}[level], {1: 338, 2: 338, 3: 372, 4: 372}[level], door, (10, 14), AmbientLight='60 70 35', AmbientNightLight='120 125 40'); racks = []
    def rack(x, y): racks.append([x, y]); solid(c, x, y, 3, 1, Action=f'ValleyExchange.Rack {len(racks) - 1}')
    x0 = w - 1 - cols * 4 if level < 3 else 2
    for i in range(cols): rack(x0 + i * 4, 4)
    for j in range(rows):
        for i in range(cols): 
            if j == 0 and i in (0,) and level == 3: continue
            if i * 4 + x0 <= door <= i * 4 + x0 + 2 and level < 4: continue
            rack(x0 + i * 4, 8 + j * 4)
    lamps = [x0 + i * 4 + 3 for i in range(cols - 1)]
    for x in lamps: sconce(c, x)
    if level < 3: window(c, 2)
    y = h - 5
    desk(c, 1, y)
    # Receiving corner: crates, barrels, sacks.
    right = w - 2
    thing(c, right, h - 4, INN, 1335, 1, 2); thing(c, right, h - 5, INN, 1393, 1, 1) if level > 1 else thing(c, right - 1, h - 3, INN, 1393, 1, 1)
    if level > 1: thing(c, right - 2, h - 4, INN, 1327, 2, 2); thing(c, 6, h - 4, INN, 1322, 1, 2)
    if level > 2: thing(c, right, h - 7, INN, 1335, 1, 2); thing(c, 6, h - 4, INN, 1322, 1, 2); thing(c, 7, h - 4, INN, 1335, 1, 2)
    c.data.update(racks=racks); return c

# ───── Workshops ─────
BAYS = [('bakery', 412), ('dairy', 368), ('cannery', 346), ('brewery', 338), ('smelter', 534), ('atelier', 402)]
def works():
    w, h = 30, 23; c = room(w, h, 12, 372, 14, (24, 14), AmbientLight='65 65 50', AmbientNightLight='115 115 45'); bays = []
    for i, (_, floor) in enumerate(BAYS):
        x, y = 1 + i % 3 * 10, 4 + i // 3 * 10
        if i > 2:
            # Partition: a beam and three rows of masonry, standing free in the middle of the hall.
            for k in range(8): c.put('Front', x + k, 10, INN, 195 if k < 7 else 197); solid(c, x + k, 10); c.put('Buildings', x + k, 11, WALLS, 12); c.put('Buildings', x + k, 12, WALLS, 28); c.put('Buildings', x + k, 13, WALLS, 44)
        for j in range(4):
            for k in range(8): c.put('Back', x + k, y + j, WALLS, floor + k % 2 + j % 2 * 16)
        bays.append([x, y])
        for k in (0, 7): sconce(c, x + k, y - 2)
    # Boiler with pipes in the aisles, coal, tools.
    thing(c, 9, 1, INN, 1583, 2, 4); thing(c, 19, 3, INN, 1522, 2, 2); c.light.append('9 4 4')
    # Register by the entrance.
    thing(c, 17, 19, INN, 917, 3, 1, 0); [c.put('Buildings', 17 + i, 20, INN, 949 + min(i, 1)) for i in range(3)]
    act(c, 17, 20, 3, 1, 'ValleyExchange.Desk works')
    c.data.update(bays=bays); return c

# ───── Restaurant ─────
def bar(c, x, w, stools):
    """A bar by the wall, the bartender in front of it, a counter w cells long and stools."""
    sw = min(8, w); s0 = x + (w - sw) // 2
    for i in range(sw):
        k = i if i < sw // 2 else 8 - sw + i
        for j, r in enumerate((845, 877, 909, 941)): c.put('Buildings' if j == 3 else 'Front', s0 + i, 1 + j, INN, r + k)
        solid(c, s0 + i, 3)
    for i in range(w): c.put('Front', x + i, 6, INN, 918 if i != w - 2 else 919); c.put('Buildings', x + i, 7, INN, 950); c.prop('Buildings', x + i, 7, Action='ValleyExchange.Desk diner')
    solid(c, x + w, 5, 1, 1); c.get('Buildings', x - 1, 5) or solid(c, x - 1, 5, 1, 1)
    seats = []
    for i in range(stools): sx = x + round((i + .5) * w / stools - .5); c.put('Front', sx, 7, INN, 854); c.put('Buildings', sx, 8, INN, 886); seats.append([sx, 8, 0])
    c.data['bar'] = [x + w // 2, 5]; return seats
def table4(c, x, y, lamp=True):
    """A round table for four: seats above, left, right, below."""
    thing(c, x + 1, y + 1, INN, 855, 2, 2, 2)
    if lamp: c.light.append(f'{x + 1} {y + 1} 4'); c.put('Buildings', x + 1, y + 1, INN, 1297); c.put('Buildings', x + 2, y + 1, INN, 1298)
    c.put('Buildings', x + 1, y, INN, 683); c.put('Buildings', x, y + 1, INN, 682); c.put('Buildings', x, y + 2, INN, 714); c.put('Buildings', x + 3, y + 1, INN, 746); c.put('Buildings', x + 3, y + 2, INN, 778)
    c.put('Buildings', x + 2, y + 3, INN, 779); c.put('Front', x + 2, y + 2, INN, 747)
    return [[x + 1, y, 2], [x, y + 2, 1], [x + 3, y + 2, 3], [x + 2, y + 3, 0]]
def diner(level):
    w, h, cols, rows, stools, bw = {1: (15, 12, 3, 0, 2, 4), 2: (15, 20, 2, 2, 4, 6), 3: (20, 24, 3, 3, 9, 10), 4: (28, 28, 5, 4, 10, 12)}[level]; door = w // 2
    wall, src, floor = {1: (104, WALLS, 336), 2: (103, WALLS, 346), 3: (106, WALLS, 402), 4: (758, INN2, 400)}[level]
    c = room(w, h, wall, floor, door, (38, 14), wsrc=src, AmbientLight='45 60 30', AmbientNightLight='105 115 35')
    if level == 1:
        seats = bar(c, 9, 4, 2)
        for i in range(3):
            x = [1, 5, 10][i]; y = [4, 4, 7][i]
            if i == 2: x = 1; y = 7
            thing(c, x + 1, y, INN, 855, 2, 2, 2); [c.put('Buildings', x + a, y + b, INN, t) for a, b, t in ((0, 0, 682), (0, 1, 714), (3, 0, 746), (3, 1, 778))]; seats += [[x, y + 1, 1], [x + 3, y + 1, 3]]
        window(c, 1); window(c, 7); board = 3
    else:
        b0 = w - 2 - bw if level < 4 else (w - bw) // 2; seats = bar(c, b0, bw, stools); pitch = 5; x0 = (w - (cols * pitch - 1)) // 2
        for j in range(rows):
            for i in range(cols): seats += table4(c, x0 + i * pitch, 10 + j * 4, (i + j) % 2 == 0)
        plant = {2: 331, 3: 331, 4: 502}[level]; board = {2: 2, 3: 3, 4: 4}[level]
        window(c, 1); window(c, {2: 5, 3: 7, 4: 2}[level]); window(c, w - 2)
        for x, y in ((1, 4),) + (((w - 2, 4),) if level == 4 else ()): thing(c, x, y, INN, plant, 1, 2)
        if level > 2: sconce(c, 2 if level == 3 else 8)
        if level == 4: window(c, w - 3); thing(c, w - 7, 1, INN, 666, 2, 4); c.light.append(f'{w - 6} 4 4'); sconce(c, w - 9)
    act(c, board, 3, 3, 1, 'ValleyExchange.Rating')
    for i, (x, y, f) in enumerate(seats): c.prop('Buildings', x, y, Action=f'ValleyExchange.Guest {i}'); f in (1, 3) and c.prop('Buildings', x, y - 1, Action=f'ValleyExchange.Guest {i}')
    c.data.update(seats=seats, board=[board, 2]); return c

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else None
    for n in range(1, 5): finish(depot(n), f'depot{n}', out); finish(diner(n), f'diner{n}', out)
    finish(works(), 'works', out)
    json.dump(DATA, open(os.path.join(HERE, '..', '..', 'assets', 'yard', 'rooms.json'), 'w'), separators=(',', ':'))
    if out:
        ims = [Image.open(os.path.join(out, n + '.png')) for n in DATA]; W = 2300; x = y = m = 0; at = []
        for im in ims:
            if x + im.width > W: x, y, m = 0, y + m + 8, 0
            at.append((x, y)); x += im.width + 8; m = max(m, im.height)
        big = Image.new('RGB', (W, y + m), (60, 60, 70)); [big.paste(i, p) for i, p in zip(ims, at)]; big.save(os.path.join(out, 'rooms.png'))
