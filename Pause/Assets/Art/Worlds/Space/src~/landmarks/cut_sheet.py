#!/usr/bin/env python3
"""Cuts the Codex landmark sheet (1536 x 1024, flat #FF00FF, a 4 x 3 grid of 384 x 341 cells; prompt: codex_sheet.md) into raw/<name>.png:
the magenta keyed out (hard alpha; the 1-px magenta-tinted fringe dropped, the spill on thin lattice pulled back to grey), each cell cropped to its object.
    python3 cut_sheet.py <sheet.png>
Cells: tender, ark, prospect, relay / comet, buoy, buoydead, skiff / cargo (three blocks -> cargo_0..2), drone; the last two empty."""
import os, sys
import numpy as np
from PIL import Image
from scipy import ndimage as nd
HERE = os.path.dirname(os.path.abspath(__file__))
NAMES = ['tender', 'ark', 'prospect', 'relay', 'comet', 'buoy', 'buoydead', 'skiff', 'cargo', 'drone']

def key(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    bg = (r > 150) & (b > 150) & (g < 120) & (np.abs(r - b) < 100)
    # the anti-aliased fringe: a magenta cast next to the key
    tint = (r - g > 45) & (b - g > 45) & nd.binary_dilation(bg, iterations=2)
    return ~(bg | tint)

def main(path):
    im = np.asarray(Image.open(path).convert('RGB')).astype(np.int32)
    H, W = im.shape[:2]; cw, ch = W // 4, H // 3
    for n, name in enumerate(NAMES):
        cx, cy = n % 4, n // 4
        a = im[cy * ch:(cy + 1) * ch, cx * cw:(cx + 1) * cw]
        m = key(a)
        m = nd.binary_opening(m, iterations=1)
        lab, k = nd.label(m)
        if k == 0: print('empty', name); continue
        areas = nd.sum(m, lab, range(1, k + 1))
        big = areas.max()
        if name == 'cargo':
            order = np.argsort(-areas)[:3]
            for i, li in enumerate(sorted(order, key=lambda li: nd.center_of_mass(m, lab, li + 1)[1])):
                save(a, lab == li + 1, 'cargo_%d' % i)
            continue
        keep = np.isin(lab, [i + 1 for i in range(k) if areas[i] >= max(12, .004 * big)])
        save(a, keep, name)

def save(a, mask, name):
    ys, xs = np.nonzero(mask)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    rgba = np.zeros((y1 - y0, x1 - x0, 4), np.uint8)
    rgb = a[y0:y1, x0:x1].astype(float)
    # DESPILL: the magenta key bleeds into thin lattice and the tail's edges (red AND blue above green): pull both down to the green
    spill = np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1]
    k = np.clip(spill - 6, 0, None) * .95
    rgb[..., 0] -= k; rgb[..., 2] -= k
    rgba[..., :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    rgba[..., 3] = mask[y0:y1, x0:x1] * 255
    Image.fromarray(rgba, 'RGBA').save(os.path.join(HERE, 'raw', name + '.png'))
    print(name, rgba.shape[1], 'x', rgba.shape[0])

if __name__ == '__main__': main(sys.argv[1])
