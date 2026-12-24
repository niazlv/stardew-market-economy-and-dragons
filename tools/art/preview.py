"""Preview: the sheet ×6 on grass (or snow) and a GIF of each row. preview.py sheet.png width height folder [background]"""
import sys, os
from PIL import Image
src, w, h, out = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]; bg = sys.argv[5] if len(sys.argv) > 5 else '#5aa03c'
im = Image.open(src).convert('RGBA'); n = os.path.basename(src)[:-4]; os.makedirs(out, exist_ok=True)
def lay(c, k): b = Image.new('RGBA', c.size, bg); b.alpha_composite(c); return b.convert('RGB').resize((c.width * k, c.height * k), 0)
lay(im, 6).save(f'{out}/{n}-x6.png')
for r in range(im.height // h):
    fr = [lay(im.crop((i * w, r * h, i * w + w, r * h + h)), 4) for i in range(im.width // w)]
    fr[0].save(f'{out}/{n}-row{r}.gif', save_all=True, append_images=fr[1:], duration=[140, 160, 200, 280][r % 4], loop=0)
