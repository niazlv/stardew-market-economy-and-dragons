"""Sheet check: size, empty frames, transparency, margin to the cell edge, footing on the ground, color count."""
import sys, os
import numpy as np
from PIL import Image
D = sys.argv[1]; SPEC = {'gorislav': (96, 64), 'stuzha': (96, 64), 'zlatozub': (96, 64), 'kvashnya': (64, 64), 'mytar': (48, 64), 'mytar_phantom': (48, 64)}
GROUND = {'gorislav': range(8, 16), 'stuzha': range(8, 16), 'zlatozub': range(8, 16), 'kvashnya': [0, 1, 2, 3, 4, 7, 8, 9, 10, 11, 12, 13, 14, 15]}
bad = 0
for n, (w, h) in SPEC.items():
    p = f'{D}/{n}.png'
    if not os.path.exists(p): print(f'{n}: missing'); continue
    im = np.array(Image.open(p)); err = []
    if im.shape != (h * 4, w * 4, 4): err.append(f'size {im.shape}')
    foot = []; low = []
    for i in range(16):
        c = im[i // 4 * h:(i // 4 + 1) * h, i % 4 * w:(i % 4 + 1) * w]; a = c[..., 3]
        if (a > 0).sum() < (30 if n.startswith('mytar') else 200): err.append(f'frame {i} is almost empty')
        if not n.startswith('mytar') or i // 4 != 2:
            if not set(np.unique(a)) <= {0, 255}: err.append(f'frame {i}: half-transparent pixels')
        if a[0].any() or a[-1].any() or a[:, 0].any() or a[:, -1].any(): err.append(f'frame {i} touches the edge')
        ys, xs = np.nonzero(a); foot.append(int(ys.max()) if len(ys) else -1); low.append((int(xs.min()), int(xs.max())))
    g = {foot[i] for i in GROUND.get(n, [])}
    if len(g) > 1: err.append(f'footing drifts: {[foot[i] for i in GROUND[n]]}')
    colors = len({tuple(c) for c in im[im[..., 3] == 255][:, :3]}); bad += len(err)
    print(f'{n}: {im.shape[1]}x{im.shape[0]}, colors {colors}, frame bottoms {foot}', 'OK' if not err else '\n   ' + '\n   '.join(err))
for n, w, fr in (('gorislav', 96, (8, 9, 10)), ('stuzha', 96, (8, 9, 10)), ('zlatozub', 96, (8, 9, 10)), ('kvashnya', 64, (0, 1, 2, 3))):
    im = np.array(Image.open(f'{D}/{n}.png')); feet = [im[i // 4 * 64 + 59:i // 4 * 64 + 63, i % 4 * w:(i % 4 + 1) * w] for i in fr]
    print(f'{n}: pixels changing at the footing between idle frames:', [int((a != b).any(-1).sum()) for a, b in zip(feet, feet[1:])], 'support center', [round(float(np.nonzero(x[..., 3])[1].mean()), 1) for x in feet])
p = f'{D}/portraits.png'
if os.path.exists(p):
    im = np.array(Image.open(p)); ok = im.shape == (64, 320, 4) and set(np.unique(im[..., 3])) <= {0, 255}; bad += not ok
    print('portraits:', im.shape, [len({tuple(c) for c in im[:, i * 64:(i + 1) * 64][im[:, i * 64:(i + 1) * 64, 3] == 255][:, :3]}) for i in range(5)], 'OK' if ok else 'ERROR')
print('ALL OK' if not bad else f'ERRORS: {bad}')
