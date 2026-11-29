"""Doubling check: painted flame-coloured pixels left in the hull right at / above a live flame's root (a second flame)."""
import numpy as np, src_cells as s
def check(key):
    e = s.elite(key); h = e['hull']; ramp = np.array(s.ramp(e['flame_px']), float)
    out = []
    for n in e['nozzles']:
        x, y, w = int(n['x']), int(n['y']), int(n['w'])
        box = h[max(0, y - 16):y + 24, max(0, x - w - 4):x + w + 5]
        rgb = box[..., :3].astype(float)
        d = np.sqrt(((rgb[..., None, :] - ramp[None, None]) ** 2).sum(-1)).min(-1)
        hot = (d < 40) & (box[..., 3] > 0) & (rgb.max(-1) > 140)
        out.append((round(n['x']), int(n['y']), int(hot.sum())))
    return out
if __name__ == '__main__':
    import sys
    for k in sys.argv[1:]: print(k.ljust(34), check(k))
