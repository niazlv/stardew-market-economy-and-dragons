"""Map canvas: takes pieces from the game's own maps, writes TMX for SMAPI and draws a preview.
The game's maps and sheets are unpacked by tools/yard/dump into the DUMP folder; only tile numbers go into the mod, not pictures.
If the folder is gone, unpack again: dotnet run --project tools/yard/dump <DUMP> $(cat tools/yard/sheets.txt)"""
import json, os, random
from PIL import Image, ImageDraw
DUMP = os.environ.get('DUMP') or os.path.expanduser('~/temp/stardew-market/2026-12-23-yard-tiles')
ORDER = ['Back', 'Back2', 'Buildings', 'Buildings2', 'Front', 'Front2', 'AlwaysFront', 'AlwaysFront2']
OUT, TOWN, OUT2, INN, INN2, WALLS = 'spring_outdoorsTileSheet', 'spring_town', 'spring_outdoorsTileSheet2', 'townInterior', 'townInterior_2', 'walls_and_floors'
_sheets, _maps = {}, {}

def sheet(name, season='spring'):
    if name.startswith('spring_'): name = season + name[6:]
    if name not in _sheets:
        for p in (f'{DUMP}/Maps_{name}.png', f'{DUMP}/{name}.png', f'{os.path.dirname(__file__)}/{name}.png'):
            if os.path.exists(p): _sheets[name] = Image.open(p).convert('RGBA'); break
        else: raise SystemExit(f'no sheet {name}')
    return _sheets[name]

def game_map(name):
    if name not in _maps:
        m = json.load(open(f'{DUMP}/Maps_{name}.json')); src = {s['id']: os.path.basename(s['src'].replace('\\', '/')).replace('.png', '') for s in m['sheets']}
        _maps[name] = {l['id']: [[(src[t['s']], t['i'], t.get('ms')) if t else None for t in row] for row in l['tiles']] for l in m['layers']}
    return _maps[name]

class Canvas:
    def __init__(s, w, h, **props): s.w, s.h, s.props, s.layers, s.tp = w, h, dict(props), {}, {}
    def layer(s, n): return s.layers.setdefault(n, [[None] * s.w for _ in range(s.h)])
    def inside(s, x, y): return 0 <= x < s.w and 0 <= y < s.h
    def put(s, layer, x, y, src, i, ms=None):
        if s.inside(x, y): s.layer(layer)[y][x] = None if src is None else (src, i, ms)
    def get(s, layer, x, y): return s.layer(layer)[y][x] if s.inside(x, y) else None
    def clear(s, x0, y0, x1, y1, layers=ORDER[2:]):
        for l in layers:
            for y in range(y0, y1):
                for x in range(x0, x1): s.put(l, x, y, None, 0)
    def block(s, layer, x, y, src, i, w, h):
        """A rectangle of sheet tiles in one piece."""
        cols = sheet(src).width // 16
        for dy in range(h):
            for dx in range(w): s.put(layer, x + dx, y + dy, src, i + dy * cols + dx)
    def copy(s, name, box, dx, dy, layers=None, to=None, keep=None):
        """A piece of a game map. to is which layers to put it in, keep(src, i) is which tiles to take."""
        m = game_map(name); x0, y0, x1, y1 = box
        for l in layers or ORDER:
            if l not in m: continue
            for y in range(y0, y1):
                for x in range(x0, x1):
                    t = m[l][y][x] if 0 <= y < len(m[l]) and 0 <= x < len(m[l][0]) else None
                    if t and (keep is None or keep(t[0], t[1])): s.put((to or {}).get(l, l), dx + x - x0, dy + y - y0, *t)
    def cut(s, x0, y0, w, h):
        o = Canvas(w, h, **s.props)
        for l in s.layers: o.layer(l); [o.put(l, x, y, *s.layers[l][y0 + y][x0 + x]) for y in range(h) for x in range(w) if s.get(l, x0 + x, y0 + y)]
        o.tp = {(l, x - x0, y - y0): p for (l, x, y), p in s.tp.items() if x0 <= x < x0 + w and y0 <= y < y0 + h}; return o
    def paste(s, o, dx, dy, replace=True):
        for l in ORDER:
            if l not in o.layers: continue
            for y in range(o.h):
                for x in range(o.w):
                    t = o.layers[l][y][x]
                    if t or replace: s.put(l, dx + x, dy + y, *(t or (None, 0)))
        for (l, x, y), p in o.tp.items(): s.prop(l, x + dx, y + dy, **p)
    def prop(s, layer, x, y, **kv): s.tp.setdefault((layer, x, y), {}).update(kv)

    def render(s, scale=2, season='spring', grid=False, box=None, bg=(20, 20, 30, 255)):
        x0, y0, x1, y1 = box or (0, 0, s.w, s.h); im = Image.new('RGBA', ((x1 - x0) * 16, (y1 - y0) * 16), bg)
        for l in ORDER:
            if l not in s.layers: continue
            for y in range(y0, y1):
                for x in range(x0, x1):
                    t = s.layers[l][y][x]
                    if not t: continue
                    sh = sheet(t[0], season); i = t[1][0] if isinstance(t[1], (list, tuple)) else t[1]; c = sh.width // 16
                    im.alpha_composite(sh.crop((i % c * 16, i // c * 16, i % c * 16 + 16, i // c * 16 + 16)), ((x - x0) * 16, (y - y0) * 16))
        im = im.resize((im.width * scale, im.height * scale), 0)
        if grid:
            d = ImageDraw.Draw(im); k = 16 * scale
            for x in range(x0, x1): d.line([((x - x0) * k, 0), ((x - x0) * k, im.height)], fill=(255, 255, 255, 70)); d.text(((x - x0) * k + 1, 0), str(x), fill=(255, 255, 0))
            for y in range(y0, y1): d.line([(0, (y - y0) * k), (im.width, (y - y0) * k)], fill=(255, 255, 255, 70)); d.text((0, (y - y0) * k + 1), str(y), fill=(255, 255, 0))
        return im

    def save(s, path):
        used = []
        for l in ORDER:
            for row in s.layers.get(l, []):
                for t in row:
                    if t and t[0] not in used: used.append(t[0])
        first, gid, anim = {}, 1, {}
        for n in used: first[n] = gid; gid += (sheet(n).width // 16) * (sheet(n).height // 16)
        # Animation in TMX lives on the sheet tile, so the first frame must unambiguously determine the rest.
        for l in ORDER:
            for row in s.layers.get(l, []):
                for t in row:
                    if t and isinstance(t[1], (list, tuple)): anim.setdefault(t[0], {})[t[1][0]] = (t[1], t[2] or 100)
        esc = lambda v: str(v).replace('&', '&amp;').replace('"', '&quot;').replace('<', '&lt;')
        o = [f'<?xml version="1.0" encoding="UTF-8"?>\n<map version="1.10" orientation="orthogonal" renderorder="right-down" width="{s.w}" height="{s.h}" tilewidth="16" tileheight="16" infinite="0" nextlayerid="50" nextobjectid="5000">']
        if s.props: o += [' <properties>'] + [f'  <property name="{k}" value="{esc(v)}"/>' for k, v in s.props.items()] + [' </properties>']
        for n in used:
            im = sheet(n); c, r = im.width // 16, im.height // 16
            o.append(f' <tileset firstgid="{first[n]}" name="{n}" tilewidth="16" tileheight="16" tilecount="{c * r}" columns="{c}">\n  <image source="{n}.png" width="{im.width}" height="{im.height}"/>')
            for i, (frames, ms) in sorted(anim.get(n, {}).items()): o.append(f'  <tile id="{i}"><animation>' + ''.join(f'<frame tileid="{f}" duration="{ms}"/>' for f in frames) + '</animation></tile>')
            o.append(' </tileset>')
        lid = 1
        for l in ORDER:
            if l not in s.layers: continue
            rows = [','.join(str(first[t[0]] + (t[1][0] if isinstance(t[1], (list, tuple)) else t[1])) if t else '0' for t in row) for row in s.layers[l]]
            o.append(f' <layer id="{lid}" name="{l}" width="{s.w}" height="{s.h}">\n  <data encoding="csv">\n' + ',\n'.join(rows) + '\n</data>\n </layer>'); lid += 1
        oid = 1
        for l in ORDER:
            items = [(x, y, p) for (ll, x, y), p in s.tp.items() if ll == l and s.get(l, x, y)]
            if not items: continue
            o.append(f' <objectgroup id="{lid}" name="{l}">'); lid += 1
            for x, y, p in items:
                o.append(f'  <object id="{oid}" name="TileData" x="{x * 16}" y="{y * 16}" width="16" height="16"><properties>' + ''.join(f'<property name="{k}" value="{esc(v)}"/>' for k, v in p.items()) + '</properties></object>'); oid += 1
            o.append(' </objectgroup>')
        o.append('</map>\n'); os.makedirs(os.path.dirname(path), exist_ok=True); open(path, 'w').write('\n'.join(o))

# Grass-to-dirt transition: which tile is needed for these four corners (top-left, top-right, bottom-left, bottom-right; 1 is dirt).
DIRT = {(0,0,0,1): [200], (0,0,1,0): [203], (0,1,0,0): [250], (1,0,0,0): [253], (0,0,1,1): [201, 201, 205], (0,1,0,1): [225], (1,0,1,0): [228], (1,1,0,0): [251, 251, 204, 230],
        (0,1,1,1): [202], (1,0,1,1): [177], (1,1,0,1): [252], (1,1,1,0): [178], (1,1,1,1): [227] * 26 + [206, 207, 231, 463, 488]}
def dirt(c, inside, rng, layer='Back'):
    """inside(vertex x, y) is whether a grid node is dirt. Nodes sit on cell corners, so the edges come out smooth."""
    for y in range(c.h):
        for x in range(c.w):
            k = tuple(int(bool(inside(x + dx, y + dy))) for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)))
            if k == (0, 0, 0, 0): continue
            if k in ((1, 0, 0, 1), (0, 1, 1, 0)): k = (1, 1, 1, 1)
            c.put(layer, x, y, OUT, rng.choice(DIRT[k]))
