"""Trade Yard facades by level. Each is a list of cutouts from the game's own sheets, so in winter the roofs are snowy and
the game's pictures don't end up in the mod. The game assembles them from facades.json (Facades.cs), here is the same builder for preview.
Coordinates: x from the building's left edge, y from the top of the 12-cell strip; the wall bottom is 192. Margins of 16 pixels on the sides."""
import json, os, sys
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gamemap import DUMP, sheet
import props
HERE = os.path.dirname(os.path.abspath(__file__)); PROPS = props.build(os.path.join(HERE, '..', '..', 'assets', 'yard', 'props.png'))
OUT, TOWN, OBJ, CRAFT, HOUSE = 'Maps/spring_outdoorsTileSheet', 'Maps/spring_town', 'Maps/springobjects', 'TileSheets/Craftables', 'Buildings/houses'
B = 192

class Facade:
    def __init__(s, w): s.w, s.ops, s.night, s.lights, s.smoke, s.slots, s.eaves, s.door = w, [], [], [], [], [], [], None
    def cut(s, src, x, y, w, h, dx, dy, mode=''): s.ops.append([src, x, y, w, h, dx, dy, mode]); return s
    def prop(s, name, dx, dy, mode=''): x, y, w, h = PROPS.at[name]; return s.cut('props', x, y, w, h, dx, dy, mode)
    def fill(s, color, dx, dy, w, h): s.ops.append(['#' + color, 0, 0, w, h, dx, dy, '']); return s
    def obj(s, i, dx, dy): return s.cut(OBJ, i % 24 * 16, i // 24 * 16, 16, 16, dx, dy)
    def craft(s, i, dx, dy): return s.cut(CRAFT, i % 8 * 16, i // 8 * 32, 16, 32, dx, dy)
    def tile(s, src, i, w, h, dx, dy): c = 25 if 'outdoors' in src else 32; return s.cut(src, i % c * 16, i // c * 16, w * 16, h * 16, dx, dy)
    def glass(s, dx, dy, w, h, light=True):
        """A window: at night the blue glass turns warm."""
        s.night.append([dx, dy, w, h, 0])
        if light: s.lights.append([dx + w // 2, dy + h // 2])
        return s
    def fire(s, dx, dy, w, h):
        """An opening without glass: at night a forge glows inside."""
        s.night.append([dx, dy, w, h, 1]); s.lights.append([dx + w // 2, dy + h // 2]); return s
    def cone(s, src, y0, y1, left, right, dx, dy):
        """A cutout with a steep roof: each pair of rows has its own edges, so as not to grab neighbors on the sheet."""
        for y in range(y0, y1, 2):
            a, b = left(y), right(y)
            if b > a: s.cut(src, int(a), y, int(b) - int(a), min(2, y1 - y), dx + int(a), dy + y)
        return s
    def data(s): return dict(w=s.w, ops=s.ops, night=s.night, lights=s.lights, smoke=s.smoke, slots=s.slots, eaves=s.eaves, door=s.door)

def barrel(f, x, y, big=False): return f.tile(OUT, 1495, 2, 2, x, y) if big else f.tile(OUT, 1497, 1, 2, x, y)
def fence(f, x0, x1, y, seed=0):
    """Log fence: sections of three sheet cells, ends as posts."""
    n = (x1 - x0) // 16
    for i in range(n): k = 0 if i == 0 else 2 if i == n - 1 else 1; f.cut(OUT, (8 + k) * 16, 224, 16, 32, x0 + i * 16, y)
    return f
def lot(w, door, kind):
    """Empty lot: a fence, weeds, building materials and an offer sign where the door will be. Each has its own mess."""
    f = Facade(w * 16); W = w * 16
    if kind == 'depot': f.tile(OUT, 127, 1, 1, 10, 120).tile(OUT, 162, 2, 2, W - 44, 104).tile(OUT, 257, 1, 1, 40, 108).tile(OUT, 307, 1, 1, W - 70, 132).obj(668, 28, 118).obj(294, W - 24, 128).obj(670, W - 62, 112).tile(OUT, 257, 1, 1, W - 34, 148)
    if kind == 'works': f.tile(OUT, 162, 2, 2, 14, 100).tile(OUT, 257, 1, 1, 52, 122).tile(OUT, 127, 1, 1, W - 30, 112).obj(670, W - 52, 104).obj(668, 60, 100).tile(OUT, 307, 1, 1, 34, 134).obj(294, 8, 136).tile(OUT, 257, 1, 1, 100, 116)
    if kind == 'diner': f.tile(OUT, 257, 1, 1, 12, 126).tile(OUT, 257, 1, 1, 34, 112).tile(OUT, 307, 1, 1, 22, 140).tile(OUT, 307, 1, 1, W - 26, 118).obj(668, 50, 124).tile(OUT, 127, 1, 1, W - 58, 118).tile(OUT, 257, 1, 1, W - 40, 142).obj(294, 40, 140)
    # A stack of logs from under the player's house and crates: construction is about to start.
    if kind != 'diner': x = 2 if kind == 'depot' else W - 44; f.cut(HOUSE, 18, 85, 42, 32, x, 136).craft(119, x + 44 if kind == 'depot' else x - 18, 134)
    else: f.craft(119, W - 20, 134).craft(119, W - 36, 138)
    fence(f, 0, door - 16, 160); fence(f, door + 32, W, 160)
    f.tile(OUT, 362, 2, 2, door - 8, 158)
    s = PROPS.at[kind]; f.cut('props', s[0] + 10, s[1] + 2, 14, 12, door + 1, 161)
    f.door = [door - 8, 158, 32, 32]; return f

# ───── Depot: blue roofs and roll-up doors ─────
def roof(f, x0, x1, y):
    """Straight slope: 44 pixels high, the tile pattern repeats every 80."""
    x = x0
    while x < x1: w = min(80, x1 - x); f.cut(OUT, 272, 992, w, 44, x, y); x += w
    return f.fill('0a1c3c', x0, y, 1, 43).fill('0a1c3c', x1 - 1, y, 1, 43).fill('0a1c3c', x0, y, x1 - x0, 1)
def stack(f, x, top, bottom):
    """Brick chimney; placed before the roof so its bottom goes behind the slope."""
    f.cut(OUT, 303, 458, 14, 16, x, top)
    for y in range(top + 16, bottom, 8): f.cut(OUT, 303, 466, 14, 8, x, y)
    f.smoke.append([x + 7, top]); return f
def panel(f, x0, x1, y):
    """A plank wall between white posts, 52 pixels high; no windows."""
    x = x0
    while x < x1: w = min(14, x1 - x); f.cut(OUT, 268, 1036, w, 52, x, y); x += w
    f.cut(OUT, 347, 1036, 5, 52, x1 - 5, y); f.cut(OUT, 347, 1036, 5, 52, x0, y, 'f'); return f
def gate(f, x, y): return f.cut(OUT, 283, 1035, 58, 53, x, y)
def window(f, x, y): f.cut(OUT, 241, 554, 16, 23, x, y); return f.glass(x + 2, y + 3, 12, 17)

def depot1():
    f = Facade(160); roof(f, 40, 128, 96); f.cut(OUT, 264, 1036, 88, 52, 40, 140)
    barrel(f, 20, 160); barrel(f, 4, 162); f.craft(119, 130, 146).craft(119, 144, 150).obj(923, 137, 150).obj(924, 22, 150)
    f.prop('depot', 71, 133); f.door = [64, 146, 48, 46]; f.eaves = [[40, 128, 139]]; f.lights = [[50, 160]]; return f
def depot2():
    f = Facade(160); roof(f, 0, 160, 96); panel(f, 0, 160, 140); gate(f, 96, 139)
    f.cut(OUT, 268, 556, 24, 36, 60, 156); window(f, 20, 156); window(f, 38, 156)
    f.prop('depot', 55, 141); barrel(f, 2, 162); f.obj(923, 84, 176)
    f.door = [64, 160, 16, 32]; f.eaves = [[0, 160, 139]]; f.glass(67, 164, 8, 8, False); return f
def house(f, dx, sign='depot'):
    """Gable with a door: the whole front house 112 x 150."""
    slope = lambda y: (y - 442) * 1.04
    f.cone(OUT, 442, 498, lambda y: max(224, min(278 - slope(y), 242) if 466 <= y < 482 else 278 - slope(y)), lambda y: min(336, max(283 + slope(y), 317) if 458 <= y < 482 else 283 + slope(y)), dx - 224, -400)
    f.cut(OUT, 224, 498, 112, 94, dx, 98); f.prop(sign, dx + 39, 141)
    f.glass(dx + 18, 157, 13, 18).glass(dx + 80, 157, 13, 18).glass(dx + 47, 110, 18, 15).glass(dx + 51, 164, 8, 8, False); return f
def depot3():
    f = Facade(160); stack(f, 134, 62, 96); roof(f, 0, 160, 92); panel(f, 0, 160, 140); f.fill('3b160c', 0, 136, 160, 4)
    window(f, 134, 156); house(f, 16)
    barrel(f, -2, 162); f.craft(119, 144, 160); f.door = [64, 160, 16, 32]; f.eaves = [[0, 18, 135], [128, 160, 135]]; return f
def depot4():
    f = Facade(160); y = 40; stack(f, 140, 10, 44); roof(f, 0, 160, y); panel(f, 0, 160, y + 44); panel(f, 0, 160, 140); f.fill('3b160c', 0, y + 42, 160, 4)
    f.cut(OUT, 254, 421, 14, 16, 10, y - 14)
    f.cut(OUT, 236, 538, 88, 7, 0, 134).cut(OUT, 252, 538, 72, 7, 88, 134)
    window(f, 2, 100); window(f, 140, 100); window(f, 134, 156); house(f, 16)
    barrel(f, -2, 162); f.craft(119, 144, 162); f.obj(923, 130, 176)
    f.door = [64, 160, 16, 32]; f.eaves = [[0, 160, y + 43]]; return f

# ───── Workshops: stone, brown tiles, chimneys ─────
def stone(f, x0, x1, y0, y1):
    """Masonry from a 15 x 16 piece of the blacksmith's wall, rows shifted and mirrored so the pattern doesn't shimmer."""
    for k, y in enumerate(range(y0, y1, 16)):
        x = x0 - k * 7 % 15
        while x < x1:
            a, b = max(x, x0), min(x + 15, x1)
            if b > a: f.cut(TOWN, 404 + (a - x if (k + x // 15) % 2 == 0 else x + 15 - b), 80, b - a, min(16, y1 - y), a, y, '' if (k + x // 15) % 2 == 0 else 'f')
            x += 15
    return f.fill('2a1f1a', x0, y0, 1, y1 - y0).fill('2a1f1a', x1 - 1, y0, 1, y1 - y0)
def clay(f, x0, x1, y):
    """The community center's straight slope: in winter it's under snow. 46 pixels high."""
    x = x0
    while x < x1: w = min(51, x1 - x); f.cut(TOWN, 321, 668, w, 46, x, y); x += w
    return f.fill('2a0b0b', x0, y, 1, 46).fill('2a0b0b', x1 - 1, y, 1, 46)
def bars(f, x, y): f.cut(TOWN, 429, 60, 22, 28, x, y); return f.fire(x + 4, y + 5, 14, 19)
def chimney(f, x, top, bottom):
    f.cut(TOWN, 460, 11, 14, 18, x, top)
    for y in range(top + 18, bottom, 8): f.cut(TOWN, 461, 20, 12, min(8, bottom - y), x + 1, y)
    f.smoke.append([x + 7, top]); return f
def smithy(f, dx):
    f.cut(TOWN, 400, 0, 80, 128, dx, 64); f.fire(dx + 33, 128, 14, 19).fire(dx + 11, 166, 26, 24); f.smoke.append([dx + 67, 76])
    stone(f, dx + 56, dx + 71, 140, 156); return f
def works(n):
    """Workshops grow by extensions: the forge, right wing, left wing, second floor. Each workshop has its own sign and chimney."""
    f = Facade(176); right, tall, left = n >= 2, n >= 5, n >= 4
    if right:
        for x, k in ((124, 3), (156, 6)):
            if n >= k: chimney(f, x, 58 if not tall else 22, 110 if not tall else 74)
        if tall: clay(f, 108, 176, 54); stone(f, 112, 176, 100, 140); bars(f, 133, 106)
        else: clay(f, 108, 176, 94)
        stone(f, 112, 176, 140, 192); bars(f, 133, 160)
    if left:
        if n >= 4: chimney(f, 8, 72, 116)
        clay(f, 0, 40, 98); stone(f, 0, 36, 144, 192); bars(f, 6, 160)
    smithy(f, 32)
    spots = [(87, 139), (115, 143), (153, 143), (6, 144), (113, 108), (155, 108)]
    f.slots = [(*p, 1) for p in spots[:n]]
    if not left: barrel(f, 14, 160); f.craft(119, -2, 160).obj(382, 2, 160)
    if n == 1: f.craft(163, 114, 160).craft(119, 130, 160).obj(382, 132, 166); f.cut(TOWN, 480, 16, 32, 48, 144, 144)
    f.door = [80, 160, 16, 32]; f.eaves = [[112, 176, 139 if not tall else 99], [0, 36, 143]] if left else [[112, 176, 139]] if right else [[34, 60, 140]]; return f

# ───── Restaurant ─────
def diner1():
    f = Facade(160); f.cut(TOWN, 224, 320, 128, 64, 16, 128); f.prop('awning', 86, 139)
    f.prop('diner', 60, 129); f.tile(TOWN, 55, 1, 2, 2, 160).tile(TOWN, 56, 1, 2, 144, 160)
    f.glass(34, 153, 11, 11).glass(116, 153, 11, 11).glass(69, 154, 9, 10, False); f.door = [64, 146, 17, 46]; f.eaves = [[20, 140, 148]]; f.smoke = [[107, 134]]; return f
def diner2():
    f = Facade(160); f.cut(TOWN, 384, 667, 127, 132, 16, 60); f.prop('diner', 58, 143); f.tile(TOWN, 55, 1, 2, 0, 160)
    f.glass(82, 157, 22, 20).glass(69, 118, 20, 22).glass(66, 167, 10, 9, False); f.lights.append([57, 170]); f.door = [64, 161, 16, 31]; f.eaves = [[18, 142, 150]]; f.smoke = [[121, 76]]; return f
def diner3():
    f = Facade(160); f.cone(TOWN, 16, 48, lambda y: min(310 - (y - 16) * 1.08, 261 if y >= 43 else 999), lambda y: 319 + (y - 16) * 1.06, -240, 16); f.cut(TOWN, 256, 48, 144, 128, 16, 64); f.prop('diner', 57, 142); x, y, _, h = PROPS.at['awning']; f.cut('props', x, y, 35, h, 104, 147)
    f.glass(28, 160, 17, 24).glass(62, 119, 20, 20).glass(112, 160, 18, 12); f.tile(TOWN, 56, 1, 2, 0, 160); f.door = [64, 160, 16, 32]; f.eaves = [[20, 156, 142]]; f.smoke = [[28, 64]]; return f
def diner4():
    f = Facade(160); y = 32
    for sx, w, dx in ((192, 11, 0), (203, 4, 11), (211, 33, 15), (256, 64, 48), (327, 37, 112), (373, 7, 149)): f.cut(TOWN, sx, 640, w, 160, dx, y)
    f.cut(TOWN, 380, 640, 4, 84, 156, y)
    for dx in (112, 121, 130, 139, 148): f.cut(TOWN, 202, 716, min(9, 149 - dx), 15, dx, 108)
    f.prop('round', 65, 103); f.prop('diner', 113, 107)
    f.glass(18, 135, 16, 28).glass(127, 135, 16, 28).glass(70, 152, 24, 10); f.door = [64, 144, 32, 48]; f.eaves = [[2, 46, 106], [114, 158, 106]]; f.smoke = [[23, 54]]; return f

# ───── Yard odds and ends: well, water barrel, cart ─────
def extra():
    """A 12-cell strip: well 0..2, water barrel 3, crates 4..5, cart 6..9. All bottoms at 80."""
    f = Facade(192); f.cut('Buildings/Well', 0, 0, 48, 80, 0, 0); barrel(f, 48, 48); f.prop('water', 50, 50)
    f.craft(119, 64, 36).craft(119, 78, 48).obj(923, 64, 64).obj(924, 79, 44); f.prop('cart', 100, 56); f.obj(922, 104, 48).obj(923, 117, 48).obj(263, 111, 40); return f

# ───── Partner's stall: 3 cells of counter and 1 cell of the shared board, bottom at 80 ─────
FEST = 'Maps/Festivals'
def notice(f):
    """Shared board: a fair signpost, with slips of paper instead of a question mark."""
    f.cut(FEST, 368, 307, 16, 27, 48, 53).fill('8c4a28', 51, 60, 10, 10)
    for x, y, w, h, c in ((51, 60, 4, 5, 'fff6e0'), (56, 61, 5, 4, 'cfe8ff'), (52, 66, 5, 3, 'ffe08a'), (58, 66, 3, 4, 'fff6e0')): f.fill(c, x, y, w, h).fill('a08a78', x + 1, y + 1, w - 2, 1)
    return f
def counter(f, y=53):
    """A fair booth stall, squeezed to three cells."""
    f.cut(FEST, 176, y, 7, 80 - y, 0, y)
    for x in range(7, 41, 12): w = min(12, 41 - x); f.cut(FEST, 212, y, w, 13, x, y); f.cut(FEST, 214, 66, w, 14, x, 66)
    return f.cut(FEST, 233, y, 7, 80 - y, 41, y)
def posts(f): return f.cut(FEST, 180, 33, 5, 29, 3, 33).cut(FEST, 231, 33, 5, 29, 40, 33)
def awn(f, y=11):
    """Awning: eight stripes, every other one in the business color."""
    for i, sx in enumerate((177, 183, 189, 195, 215, 221, 227, 233)): f.cut(FEST, sx, 11, 6, 24, i * 6, y, 't1' if i % 2 == 0 else 't2')
    return f
def stall(n):
    """0 is a free spot, 1 is getting ready, 2..4 are sizes, 5 is a clearance sale, 6 is boarded up."""
    f = Facade(64); W, S = (1, 0)
    if n == 0: f.obj(388, 4, 60).obj(30, 26, 56).craft(37, 14, 46); f.slots = []
    elif n == 1:
        for y in (72, 69, 66): f.cut(FEST, 214, 66, 24, 4, 2, y)
        f.cut(FEST, 416, 128, 16, 48, 32, 32); f.craft(119, 14, 46); f.prop('plank', 0, 60); f.slots = [(4, 42, 1)]
    else:
        big = n in (4, 5, 6); 
        if n > 2: posts(f)
        if n == 4: f.cut(FEST, 240, 2, 12, 12, 4, 0).cut(FEST, 256, 2, 12, 12, 32, 0)
        counter(f)
        if n > 2: posts(f); awn(f)
        if n == 2: f.slots = [(14, 62, 1), (3, 46, 0), (29, 46, 0)]
        if n == 3: f.slots = [(14, 62, 1), (7, 46, 0), (25, 46, 0)]
        if n == 4: f.obj(923, 32, 64).obj(922, 0, 64); f.slots = [(14, 62, 1), (6, 47, 0), (26, 47, 0), (0, 60, 0), (32, 60, 0)]; f.cut(FEST, 461, 418, 9, 13, 8, 34); f.lights = [[24, 38]]
        if n == 5: f.slots = [(14, 62, 1)]; f.prop('sale', 0, 22)
        if n == 6: f.fill('1c0f0a', 8, 35, 32, 18); f.prop('plank+', 9, 36); f.prop('plank-', 9, 41); f.slots = [(14, 62, 1)]
    return notice(f)

FACADES = {'stall': [stall(n) for n in range(7)], 'works': [lot(11, 80, 'works')] + [works(n) for n in range(1, 7)], 'extra': [extra()], 'depot': [lot(10, 64, 'depot'), depot1(), depot2(), depot3(), depot4()], 'diner': [lot(10, 64, 'diner'), diner1(), diner2(), diner3(), diner4()]}

_src = {}
def source(name, season):
    if name == 'props': return PROPS.im
    key = name.replace('/', '_').replace('spring_', season + '_') if 'spring_' in name else name.replace('/', '_')
    if key not in _src: _src[key] = Image.open(f'{DUMP}/{key}.png').convert('RGBA')
    return _src[key]
def warm(p, kind):
    r, g, b, a = p; v = r + g + b
    if kind: return (235, 130 - v // 3, 40, 255) if v < 60 else (250, 178, 70, 255) if v < 105 else p
    if a < 40 or b < 95 or b < r + 12: return p
    v = (r + g + b) / 765; return (int(150 + 105 * v), int(84 + 150 * v), int(30 + 95 * v * v), a)
def tint(p, c):
    """Repainting an awning stripe: only the brightness of the original color is kept."""
    v = max(p[:3]) / 224; return tuple(min(255, int(k * v + (255 * max(0, v - 1) * 2))) for k in c) + (p[3],)
def compose(f, season='spring', night=False, damage=None, icons=(216, 424, 344, 348, 335, 428), color=(216, 67, 58)):
    im = Image.new('RGBA', (f.w + 32, B))
    def blit(s, dx, dy, atop=False):
        if atop:
            box = Image.new('RGBA', im.size); box.paste(s, (dx, dy)); base = im.getchannel('A'); mixed = Image.alpha_composite(im, box); mixed.putalpha(base); im.paste(mixed)
        else: box = Image.new('RGBA', im.size); box.paste(s, (dx, dy)); im.alpha_composite(box)
    for src, x, y, w, h, dx, dy, mode in f.ops:
        s = Image.new('RGBA', (w, h), props.rgb(src)) if src[0] == '#' else source(src, season).crop((x, y, x + w, y + h))
        if 'f' in mode: s = s.transpose(Image.FLIP_LEFT_RIGHT)
        if 't' in mode: s.putdata([tint(p, color if '1' in mode else (255, 241, 220)) for p in s.getdata()])
        blit(s, dx + 16, dy, 'a' in mode)
    P = lambda n: PROPS.im.crop((PROPS.at[n][0], PROPS.at[n][1], PROPS.at[n][0] + PROPS.at[n][2], PROPS.at[n][1] + PROPS.at[n][3]))
    if icons:
        for (x, y, framed), i in zip(f.slots, icons):
            if framed: blit(P('small'), x + 16, y)
            blit(source(OBJ, season).crop((i % 24 * 16, i // 24 * 16, i % 24 * 16 + 16, i // 24 * 16 + 16)), x + 16 + 2 * framed, y + 2 * framed)
    if night and not damage:
        for x, y, w, h, kind in f.night:
            for j in range(y, y + h):
                for i in range(x + 16, x + 16 + w): im.putpixel((i, j), warm(im.getpixel((i, j)), kind))
    if damage:
        blit(P('soot' if damage == 'fire' else 'frost'), 0, 0, True)
        if damage == 'frost':
            for k, (x0, x1, y) in enumerate(f.eaves):
                for x in range(x0, x1, 100): blit(P(f'ice{1 + k % 2}').crop((0, 0, min(100, x1 - x), 14)), x + 16, y)
        if f.door:
            x, y, w, h = f.door
            for n, o in (('plank+', .22), ('plank-', .5), ('plank', .82)): s = P(n); blit(s, x + 16 + (w - s.width) // 2, y + int(h * o) - s.height // 2 + (4 if n == 'plank' else 0))
            blit(P('repair'), x + 16 + w // 2 - 10, y + h // 2 - 8)
    return im

# Yard sheet: day in rows 0..11, night in 12..23, odds and ends below. Facades.cs knows the order and offsets too.
PLACE = {'depot': 0, 'works': 12, 'diner': 25}
def yard_sheet(season, levels, damage=None):
    im = Image.new('RGBA', (37 * 16, 29 * 16))
    for k, col in PLACE.items():
        for j, night in enumerate((False, True)): im.paste(compose(FACADES[k][levels[k]], season, night, (damage or {}).get(k)), (col * 16, j * B))
    im.paste(compose(FACADES['extra'][0], season).crop((16, 0, 208, 80)), (0, 2 * B)); im.paste(compose(FACADES['stall'][4], season, icons=(591, 595, 597, 376, 593)).crop((16, 0, 80, 80)), (12 * 16, 2 * B)); return im
def dump(): json.dump({'props': PROPS.at, **{k: [f.data() for f in v] for k, v in FACADES.items()}}, open(os.path.join(HERE, '..', '..', 'assets', 'yard', 'facades.json'), 'w'), separators=(',', ':'))
if __name__ == '__main__':
    dump()
    if len(sys.argv) > 1:
        rows = [(k, v, a) for k, v in FACADES.items() for a in ({}, dict(night=True), dict(season='winter', night=True), dict(damage='fire'), dict(damage='frost', season='winter'))]
        rows = [r for r in rows if len(sys.argv) < 3 or r[0] == sys.argv[2]]; im = Image.new('RGBA', (max(len(r[1]) for r in rows) * 212, len(rows) * 200), (96, 150, 70, 255))
        for j, (k, v, a) in enumerate(rows):
            for i, f in enumerate(v): c = compose(f, **a); im.alpha_composite(c, (i * 212, j * 200 + 4))
        im.resize((im.width * 2, im.height * 2), 0).convert('RGB').save(sys.argv[1])
