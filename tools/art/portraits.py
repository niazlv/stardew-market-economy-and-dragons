"""64×64 portraits in the game's style: from the shoulders up, three-quarters to the right, big expressions. Order: Mother Dough, Ashton, Mr. Tithe, Old Rime, Goldfang."""
import math, sys
import numpy as np
from pix import *
import gorislav as G, stuzha as S, zlatozub as Z, kvashnya as K, mytar as Y


def marks(f, pts, dark, light):
    """Scales: an arc and a glint, placed by hand where light turns into shadow."""
    for x, y in pts: f.stamp(x, y, ['.ll', 'd..', 'd..', '.d.'], {'d': dark, 'l': light}, True)


def put(f, pts, ramp_, line, inner, R=5, bias=0, smooth=True, **k): return f.put(f.shape(pts, R, bias, smooth), ramp_, line, inner, **k)


def gorislav():
    f = Frame(64, 64); L, I, B, H, F = G.LINE, G.INNER, G.BODY, G.HORN, G.FIRE; P = G.P
    # wing behind the shoulder
    put(f, [(1.5, 63), (2, 40), (8, 30), (13, 44), (18, 63)], G.FARM, L, I, 6, 0); put(f, [(63, 63), (62.4, 47), (57, 40), (50, 50), (47, 63)], G.FARM, L, I, 6, -.1)
    # flame collar
    put(f, [(20, 12), (12, 13), (6, 9), (8, 17), (2, 19), (7, 25), (1.6, 31), (8, 34), (4, 42), (12, 42), (11, 50), (20, 47), (28, 52), (36, 30)], F, L, I, 6, .05, False)
    # neck and shoulders
    n = f.tube([(26, 70, 23), (27, 58, 16), (30, 46, 12.5), (31, 36, 11)], 12); n.v += np.where(n.t > .3, .3, 0); n.mat = (n.t > .3 + .09 * np.abs(np.sin(n.u * math.pi / 6))).astype(np.int8)
    f.put(n, [B, G.BELLY], L, I, tex=lambda x, y, u, t, m, lv: np.where((m == 1) & (u % 6 < 1), -1, 0) + np.where((m == 0) & (((u + 3 * (np.floor(t * 5) % 2)) % 6) < 1.1) & (hash2(np.floor(u / 6), np.floor(t * 5), 2) < .6), -1, 0))
    # horns
    put(f, [(40, 15), (43, 9), (49, 5), (55, 4.6), (51, 9), (49, 14), (47, 19)], H, L, I, 3, -.1); put(f, [(17, 19), (12, 13), (10, 6), (13, 2), (16, 7), (21, 11), (27, 14)], H, L, I, 4, .1)
    for q in ([(13, 9), (15.6, 7.6)], [(15.4, 13), (18.6, 10)], [(47, 10.6), (49.4, 11.6)]): f.stroke(q, H[1], True)
    # lower jaw, skull, muzzle
    put(f, [(20, 38), (28, 44), (42, 46), (54, 42), (55, 47), (49, 52.6), (38, 54), (26, 50), (19, 44)], B[:4], L, I, 5, -.06)
    put(f, [(13, 27), (15, 18), (23, 12), (33, 10.6), (42, 13), (48, 19), (49, 27), (46, 36), (36, 42), (22, 42), (14, 36)], B, L, I, 12, .06, merge=[(26, 47, 6)])
    put(f, [(27, 30), (33, 26.6), (40, 25), (48, 26), (55, 28), (60, 33), (60.4, 39), (56, 43.4), (46, 45.4), (34, 45), (25, 42), (22, 36)], B, L, I, 9, .05, merge=[(26, 32, 9), (34, 26, 8), (24, 40, 5)])
    put(f, [(51, 27), (55, 25.4), (59.6, 28), (60, 32), (55, 32)], B[1:], L, I, 3, .1, merge=[(54, 32, 4), (51, 29, 2)])
    # smirk: the corner of the mouth goes up to the cheekbone, fangs stick out
    f.stroke([(p[0], p[1]) for p in spline([(17.6, 33), (20, 37.6), (26, 41.6), (36, 43.6), (47, 43.4), (55, 41.6), (59, 38.6)], 8)], L); f.stamp(15, 31, ['l..', '.ll'], P)
    f.stamp(27, 42, ['lttl', 'lttl', '.lt.', '.ll.'], P); f.stamp(51, 43, ['lttl', 'ltl.', '.l..'], P); f.stamp(39, 44, ['ltl', '.l.'], P); f.stamp(45, 44, ['ltl', '.l.'], P)
    f.stamp(56, 29, ['ll.', '.ll'], P); f.stamp(47, 28, ['.lll', 'll..'], P)
    # eyes: the near one squinting, the far brow raised
    f.stamp(20, 21, ['ll........', 'dlll......', '.lylll....', '.lyyylll..', 'lwyykkyyl.', 'lwwykkyyyl', '.lyykkyol.', '..looool..', '...llll...'], P)
    f.stamp(39, 17, ['..llll', '.ldddl', 'l.....', '.llll.', 'lwykyl', 'lyykyl', 'lyykol', '.lool.', '..ll..'], {**P, 'd': B[3]})
    f.stamp(19, 18, ['.hhh....', 'hmmmhh..', '..mmmmhh', '.....mmm'], P, True)
    marks(f, [(17, 30), (21, 33), (24, 14), (30, 13), (35, 16), (29, 18), (44, 31), (39, 34), (33, 36)], B[1], B[4])
    return f.image()


def stuzha():
    f = Frame(64, 64); L, I, B = S.LINE, S.INNER, S.BODY; P = {**S.P, 'k': S.LINE}
    def ice(x, y, a, n, w=2.6, r=S.ICE): S.shard(f, x, y, a, n, w, r, I)
    for q in ((20, 20, 226, 20, 3), (15, 26, 206, 16, 3), (15, 36, 176, 15, 3), (17, 44, 158, 15, 3)): ice(*q, S.FARICE)
    n = f.tube([(20, 72, 17), (20, 60, 13), (24, 48, 10.5), (27, 36, 10)], 12); n.v += np.where(n.t > .34, .3, 0); n.mat = (n.t > .34 + .09 * np.abs(np.sin(n.u * math.pi / 6))).astype(np.int8)
    f.put(n, [B, S.BELLY], L, I, tex=lambda x, y, u, t, m, lv: np.where((m == 1) & (u % 6 < 1), -1, 0) + S.tex(x, y, u * .7, t, np.where(m == 0, 0, 5), lv))
    for q in ((14, 55, 150, 13), (12, 47, 162, 11), (13, 40, 174, 12), (14, 33, 186, 13), (16, 27, 200, 14), (20, 22, 214, 17)): ice(*q)
    # beard
    for x, y, m in ((32, 45, 9), (37, 46, 13), (42, 46, 11), (47, 45, 7)): S.shard(f, x, y, 94, m, 2.2, S.ICE, I)
    put(f, [(20, 38), (30, 41), (44, 41), (56, 39.4), (58, 42), (52, 45.6), (40, 47.4), (28, 47), (20, 44)], B[:4], L, I, 5, -.08)
    put(f, [(12, 31), (15, 22), (23, 16.4), (32, 16.4), (39, 21), (46, 25), (55, 26), (60.6, 29.6), (60.4, 35), (55, 38.6), (44, 40.4), (32, 42), (20, 42), (13, 38)], B, L, I, 11, .06, merge=[(20, 44, 6)])
    put(f, [(50, 26.4), (54, 23.6), (59, 25.4), (61, 29.6), (56, 31)], B[1:], L, I, 3, .1, merge=[(55, 31, 4)])
    f.stroke([(p[0], p[1]) for p in spline([(18, 35), (22, 38.4), (32, 40.4), (44, 39.6), (55, 37.8), (60, 34.6)], 8)], L)
    for x, y in ((51, 38), (44, 39), (56, 37)): f.stamp(x, y, ['lwl', 'lwl', '.l.'], P)
    ice(26, 17, 208, 20, 3.2); ice(33, 18, 222, 13, 2.6)
    # overhanging icy brow and heavy eyelid: you can see she doesn't care
    f.stamp(24, 25, ['...llll...', '.llbbbbll.', 'lbbbbbbbbl', 'llllllllll', 'lgaakkaal.', '.lgakkal..', '..laaal...', 'd..lll..d.', '.dd...dd..', '...ddd....'], P)
    for x, y, a, m in ((23, 23, 20, 9), (27, 21.6, 24, 11)): S.shard(f, x, y, a, m, 2, S.ICE, I)
    f.stamp(56, 28, ['.ll', 'll.'], P); f.stroke([(42, 28), (46, 29.4), (50, 29)], B[1], True); f.stroke([(41, 31.6), (45, 32.8), (49, 32.4)], B[1], True)
    marks(f, [(18, 30), (21, 26), (37, 33), (19, 35), (46, 34)], B[1], B[4])
    f.put(f.tube([(57, 35.6, 1.1), (60.4, 41, 1), (58.4, 47.6, .9), (54.4, 52.6, .8), (55.6, 58, .7), (59.6, 60.6, .5)], 10, .2), B[2:4], L, I, cov=.4)
    for x, y, b in ((55, 10, 1), (44, 6, 0), (60, 16, 0), (5, 6, 0)): f.stamp(x, y, ['..m..', 'm.w.m', '.www.', 'm.w.m', '..m..'] if b else ['.m.', 'mwm', '.m.'], P)
    return f.image()


def zlatozub():
    f = Frame(64, 64); L, I, B, H = Z.LINE, Z.INNER, Z.BODY, Z.HORN; P = Z.P
    put(f, [(1.6, 63), (1.6, 44), (7, 33), (14, 46), (18, 63)], Z.FARM, L, I, 7, 0); put(f, [(62.4, 63), (62.4, 46), (57, 38), (50, 50), (46, 63)], Z.FARM, L, I, 7, -.1)
    n = f.tube([(28, 76, 30), (29, 62, 22), (31, 50, 17), (32, 38, 15)], 12); n.v += np.where(n.t > .1, .34, 0); n.mat = (n.t > .1 + .09 * np.abs(np.sin(n.u * math.pi / 6))).astype(np.int8)
    f.put(n, [B, Z.BELLY], L, I, tex=lambda x, y, u, t, m, lv: np.where((m == 1) & (u % 6 < 1), -1, 0) + Z.tex(x, y, u, t * 1.6, np.where(m == 0, 0, 5), lv))
    # far horn
    c = [(44, 14, 4), (51, 9.6, 4.4), (57, 14, 4), (58.6, 21, 3.4), (54.6, 25.6, 2.5), (51, 22.6, 1.7)]; f.put(f.tube(c, 10, -.12), H, L, I, tex=lambda x, y, u, t, m, lv: np.where(u % 5 < 1, -1, 0))
    # jaw with a double chin
    put(f, [(19, 42), (28, 47), (42, 49), (54, 45), (56, 50), (50, 56), (38, 58), (26, 55), (18, 49)], B[:4], L, I, 6, -.08)
    put(f, [(13, 29), (15, 19), (23, 12.6), (33, 11), (42, 13), (48, 19), (50, 27), (47, 37), (36, 44), (22, 44), (14, 38)], B, L, I, 13, .06, merge=[(24, 50, 6)])
    put(f, [(28, 33), (34, 28.6), (41, 27), (49, 27.4), (56, 30), (61, 35), (61, 41), (56, 45.6), (46, 48), (34, 48), (26, 45), (23, 39)], B, L, I, 10, .05, merge=[(27, 35, 9), (35, 28, 8), (25, 43, 5)])
    put(f, [(51, 29), (55, 27), (60, 30), (60.6, 34), (55, 34)], B[1:], L, I, 3, .1, merge=[(54, 34, 4), (51, 31, 2)])
    f.stroke([(p[0], p[1]) for p in spline([(22, 42), (27, 45.4), (36, 46.6), (47, 46), (56, 43.6), (60, 40.4)], 8)], L)
    # sideburns and near horn
    put(f, [(20, 30), (24, 37), (24.6, 43), (28, 47), (25.6, 50), (26, 56), (20.6, 53.6), (18.6, 60), (14.6, 53.6), (9.6, 57), (9.6, 49.6), (4.6, 49), (8.6, 42), (6, 36), (12.6, 34)], Z.WHISK, L, I, 6, .02, False)
    for q in ([(13, 40), (11, 45), (12.4, 50)], [(18, 40), (16.4, 46), (17.6, 53)], [(21.6, 43), (21, 48), (22.6, 51)]): f.stroke(q, Z.WHISK[0], True)
    c = [(24, 16, 5), (16.4, 9.2, 5.4), (8.6, 11.4, 5), (5.4, 20, 4.4), (8, 28, 3.6), (14, 29, 2.6), (16.6, 24.4, 1.7), (13.6, 21, 1)]; f.put(f.tube(c, 12, .06), H, L, I, tex=lambda x, y, u, t, m, lv: np.where(u % 5 < 1, -1, 0))
    # teeth: the gold fang is bigger than the rest and gleams
    f.stamp(47, 45, ['lyyyyl', 'lyhyol', 'lyhyol', '.lyol.', '.lyol.', '..ll..'], P); f.stamp(33, 46, ['lwcl', 'lwcl', '.ll.'], P); f.stamp(40, 47, ['lwl', '.l.'], P); f.stamp(56, 43, ['lwl', '.l.'], P); f.stamp(52, 42, ['..w..', '..w..', 'wwwww', '..w..', '..w..'], P)
    f.stamp(56, 31, ['ll.', '.ll'], P); f.stamp(47, 30, ['.lll', 'll..'], P)
    # monocle on the near eye, the far one looks over
    Z.chain(f, (24.6, 37), (35, 60), 2)
    f.stamp(19, 22, ['....lllll....', '..llyyyyyll..', '.lyyhhhyyool.', '.lyllllllyol.', 'lyhlggkkgglyl', 'lyhwggkkgglol', 'lyywwgkkgglol', 'lyylgggggglol', '.lyylggggool.', '.loyyllllool.', '..llooooll...', '....llll.....'], P)
    f.stamp(18, 17, ['....wwww....', '.wwwwwwwwww.', 'wwccwwwwwwww', 'c.....ccwwww', '.........ccc'], P, True)
    f.stamp(39, 19, ['.wwwww.', 'wwwwwww', 'c...ccc', '.lllll.', 'lwekkyl', 'lweekyl', '.lyyol.', '..lll..'], P)
    marks(f, [(26, 14), (32, 15), (38, 15), (30, 36), (36, 37), (44, 39), (45, 23), (34, 21)], B[1], B[4])
    # ribbon with a wax seal
    f.stamp(31, 57, ['.llll.', 'lrrRRl', 'lrRyRl', 'lRyRql', 'lRRqql', '.llll.'], P)
    return f.image()


def mytar():
    f = Frame(64, 64); L, I, C = Y.LINE, Y.INNER, Y.CLOAK; P = Y.P
    Y.sack(f, 11, 46, 1.35)
    put(f, [(11, 50), (6, 29), (12, 26), (22, 35), (44, 35), (53, 27), (58, 30), (54, 50)], [Y.WINE[0], Y.WINE[1], Y.WINE[1]], L, I, 6, .05, False)
    # shoulders with folds, warm lantern light on the right
    m = f.poly(spline([(4, 66), (6, 55), (13, 47), (24, 44), (40, 44), (50, 47), (57, 55), (59, 66)], 8, True)); u = (f.X - 32) / 27; d = np.hypot(f.X - 57, f.Y - 50); mat = ((d < 17) & (u > .2)).astype(np.int8)
    v = u * LIGHT[0] + .5 - .012 * (f.Y - 44) + .2 * np.sin(u * 9 + 1); f.put(Part(m, np.where(mat == 1, 1.15 - d / 17 + .2 * np.sin(u * 9 + 1), v), mat), [C, Y.WARMC], L, I)
    # shadow head
    put(f, [(18, 32), (20, 24), (32, 21), (44, 24), (47, 33), (43, 42), (33, 46), (23, 42)], Y.SHADE, L, I, 12, -.12)
    put(f, [(9, 44), (14, 34), (23, 43), (33, 56), (24, 55), (15, 51)], C, L, I, 5, .1, False); put(f, [(55, 45), (50, 35), (43, 43), (33.6, 56), (42, 55), (50, 51)], C[:3], L, I, 5, 0, False)
    f.stamp(30, 53, ['..lll..', '.loyyl.', 'loywyol', 'lnoyonl', '.lnnnl.', '..lll..'], P)
    # eyes
    f.stamp(22, 29, ['oo.......', 'oyyoo....', 'oywwyyo..', 'oywwwwyyo', '.oywwwyo.', '..oyyyo..', '...ooo...'], P); f.stamp(37, 29, ['.......oo', '....ooyyo', '..oyyywyo', 'oyywwwwyo', '.oywwwyo.', '..oyyyo..', '...ooo...'], P)
    f.stroke([(27, 40), (31, 41.4), (36, 41.4), (40.6, 39)], C[2]); f.stroke([(40.6, 39), (41.6, 37.6)], C[2])
    # top hat
    e = [(math.cos(t * math.pi / 12), math.sin(t * math.pi / 12)) for t in range(24)]; T = M(32, 23.4, -5)
    put(f, T([(p[0] * 25, p[1] * 5) for p in e]), C, L, I, 4, .08)
    cr = f.shape(T([(-14.6, 1), (-15, -8), (-17, -19), (-8, -21.4), (8, -21), (17, -18), (15, -8), (14.4, 1), (0, 3.4)]), 13, .08); a = math.radians(-5); loc = -(f.X - 32) * math.sin(a) + (f.Y - 23.4) * math.cos(a); cv = 2.4 * (1 - ((f.X - 32) / 15) ** 2); cr.mat = ((loc > -8 + cv) & (loc < -1 + cv)).astype(np.int8)
    f.put(cr, [C, [Y.WINE[1], Y.RED]], L, I, merge=[(32, 25, 13)])
    f.stroke([T(-9, -17), T(-7, -13), T(-9.4, -10)], C[1], True); f.stroke([T(9, -18), T(8, -14)], C[1], True)
    f.stamp(40, 7, ['.pppppp.', 'pppppppp', 'pqqqqqpp', 'pppppppp', 'pqqqqppp', 'pppppppp', 'pqqrrrpp', 'ppprrrpp', 'pppppppp'], P, True); f.stamp(22, 18, ['.ooo.', 'oywyo', 'oyynn', '.nnn.'], P, True)
    # lantern in the raised hand
    f.stamp(48, 36, ['.....lllll.....', '....lCvvCcl....', '....lcCCccl....', '.....lllll.....', '.....l...l.....', '....lnnnnnl....', '...lnoyyyonl...', '..lnnnnnnnnnl..', '...loywwyyol...', '...lywwwwwyl...', '...lywwwwwyl...', '...lywwwwwyl...', '...lywwwwyol...', '...loyywyyol...', '...lnoyyyonl...', '..lnnnnnnnnnl..', '..lnnooooonnl..', '...lllllllll...'], P)
    return f.image()


def kvashnya():
    f = Frame(64, 64); P = K.P; L, I = K.LINE, K.INNER; B = K.Blob(30, 57, cx=31, by=68, ph=.6, rip=.02)
    T = M(29, 17.6, -11); e = [(math.cos(t * math.pi / 12), math.sin(t * math.pi / 12)) for t in range(24)]
    q = M(51.5, 34, -62); f.put(f.tube(q([(-4, 0, 1.4), (6, 0, 1.3)]), 6, .1), K.METAL, L, I)  # a spoon tucked behind the ear
    f.put(f.shape(q([(4, 0), (7, -4), (12, -4.6), (16.4, -2.6), (17.4, 0), (16.4, 2.6), (12, 4.6), (7, 4)]), 4, .05), K.METAL, L, I); f.put(f.shape(q([(7, 0), (9, -2.4), (12.4, -2.8), (15, 0), (12.4, 2.8), (9, 2.4)]), 5, -.5), K.METAL[:2], L, ring=False)
    K.body(f, B, T([(p[0] * 23, p[1] * 9.4 + 4) for p in e]))
    for x, y in ((55, 38), (52, 55), (38, 60)): f.stamp(x, y, ['.iii.', 'ihhfi', 'ihffi', 'iffdi', '.idi.'], P, True)
    for x, y in ((47, 60), (13, 36), (57, 46), (33, 59)): f.stamp(x, y, ['.d.', 'dhi', '.i.'], P, True)
    # face: lumpy cheeks, a well-fed squint, dough strings in the yawning mouth
    f.stamp(9, 42, ['..ffff...', '.fhhfff..', 'fhhffffe.', 'fffffooe.', 'eoooooe..', '.iiiii...'], P, True); f.stamp(48, 41, ['..ffff..', '.fhhfff.', 'fffffffe', 'efoooooe', '.eooooe.', '..iiii..'], P, True)
    eye = ['..iiiiii..', '.iffffffi.', 'ifffffffei', 'kkkkkkkkkk', '.kkwwkkkk.', '.kkwwkkkk.', '.kkkkkkkk.', '..kkkkwk..', '...kkkk...']; f.stamp(17, 29, eye, P, True); f.stamp(39, 28, eye, P, True)
    f.stamp(17, 41, ['ll............................', '.llll.....................lll.', '..lmmlllll...........lllllml..', '..lmmfmmmmllllllllllllmfmmml..', '..lmmfmmmmmffmmmmmmmmmmfmmml..', '...lmffmmmmffmmmmmfmmmffmml...', '...lmmfmmmmfmmmmmmfmmmfmmml...', '....lmfmmtttftttttftttfmml....', '....lmfttfttttttfttttfttml....', '.....llfttfttthhtftttfll......', '.......llltttttttttll.........', '..........llllllll............'], P)
    f.stroke([(26, 56), (31, 57.6), (37, 56.4)], I, True)
    q = M(17, 57, 12, 1.35)  # a carrot sinking into the chest
    for d in (-34, 0, 32): z = M(*q(-5, 0), 192 + d); f.put(f.tube([(*z(0, 0), 1.1), (*z(4, .5), 1.2), (*z(6.4, 0), .6)], 6), [K.LEAF], L, I, cov=.4)
    put(f, q([(-5.4, 0), (-4.6, -3), (-1, -3.1), (4, -1.7), (9, .2), (4, 1.9), (-1, 3.1), (-4.6, 2.9)]), K.CARROT, L, I, 4, .05)
    for k, t in ((-2.4, -1.8), (-2, -.8), (1.4, -.2), (2, .8), (4.6, -.4)): f.dot(*q(k, t), K.CARROT[0])
    K.film(f, 21, 60, 7)
    side = [(p[0] * 22.6, p[1] * 8.2 + (4.4 if p[1] >= 0 else 0)) for p in e]; put(f, T(side), K.BLUE[:2], L, I, 3.4, -.35)
    f.put(f.shape(T([(p[0] * 22.6, p[1] * 8.2) for p in e]), 2.4, .12), K.BLUE[1:], K.BLUE[0], K.BLUE[0], ring=False); f.put(f.shape(T([(p[0] * 20.4, p[1] * 6.6) for p in e]), 40, -.3), [K.BLUE[1]], L, None, ring=False)
    f.put(f.tube(T([(-6, -6.4, 1.4), (-5, -11, 1.4), (5, -11, 1.4), (6, -6.4, 1.4)]), 8, .1), K.METAL, L, L)
    big = {'J': ['...ww', '...ww', '...ww', 'ww.ww', 'ww.ww', '.www.'], 'O': ['.www.', 'ww.ww', 'ww.ww', 'ww.ww', 'ww.ww', '.www.'], 'A': ['.www.', 'ww.ww', 'ww.ww', 'wwwww', 'ww.ww', 'ww.ww']}
    for i, ch in enumerate('JOJA'): x, y = T(-12.4 + i * 6.6, .4); f.stamp(x - .6, y - 2.6, big[ch], P)
    return f.image()


def frames(): return [kvashnya(), gorislav(), mytar(), stuzha(), zlatozub()]


if __name__ == '__main__': sheet(frames(), 5).save(sys.argv[1])
