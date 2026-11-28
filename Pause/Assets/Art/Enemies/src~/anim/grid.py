import sys, numpy as np
from PIL import Image, ImageDraw
def grid(arr, out, z=2, step=16):
    im = Image.fromarray(arr); W, H = im.size
    b = Image.new('RGBA', (W, H), (30, 28, 44, 255)); b.alpha_composite(im)
    b = b.resize((W * z, H * z), Image.NEAREST); d = ImageDraw.Draw(b)
    for v in range(0, max(W, H), step):
        c = (90, 90, 120, 255) if v % 64 else (200, 200, 90, 255)
        d.line([(v * z, 0), (v * z, H * z)], fill=c if v % 64 == 0 else (70, 70, 100, 255), width=1)
        d.line([(0, v * z), (W * z, v * z)], fill=c if v % 64 == 0 else (70, 70, 100, 255), width=1)
        if v % 64 == 0: d.text((v * z + 2, 2), str(v), fill=(255, 255, 0, 255)); d.text((2, v * z + 2), str(v), fill=(255, 255, 0, 255))
    b.save(out)
