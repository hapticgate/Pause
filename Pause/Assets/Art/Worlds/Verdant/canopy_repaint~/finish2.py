"""pixel_finish verdant2 with one change for canopy: a chromatic texel never snaps to the pinned cool-grey ramp (it put grey-white
'snow' specks on the leaf highlights); low-chroma texels (timber, snags, foam, ripples, stone) still use it."""
import sys, numpy as np
sys.path.insert(0, '/Users/sina/Developer/Pause/Pause/Assets/Art/Worlds/src~/story_sketch')
import pixel_finish as pf
def finish2(world, a):
    pf.check_anchors(); cfg = dict(pf.WORLDS[world])
    m = pf.mute(a, cfg['med'], cfg['p90'], cfg['chroma'])
    s = pf.sharpen(m, cfg['sharpen'], cfg.get('local', 0.))
    g = pf.snap(s, cfg['cell'])
    pal = pf.palette(world, m, cfg)
    pch = pal.max(1) - pal.min(1)
    neutral = np.array([any(np.allclose(p, np.round(np.array([v * .96, v, v * 1.02]).clip(0, 1) * 255) / 255, atol=2 / 255) for v in cfg['neutrals']) for p in pal])
    H, W = g.shape[:2]
    d = np.sqrt(((pal[:, None] - pal[None]) ** 2).sum(-1)); d[d == 0] = 9; step = float(np.median(d.min(1)))
    t = np.tile(pf.BAYER, (H // 4 + 1, W // 4 + 1))[:H, :W][..., None] * step * cfg['dither']
    x = (g + t).reshape(-1, 3)
    idx_all = pf.nearest(x, pal)
    keep = np.where(~neutral)[0]; idx_col = keep[pf.nearest(x, pal[keep])]
    chroma = (m.max(-1) - m.min(-1)).reshape(-1)
    idx = np.where(chroma > .05, idx_col, idx_all).reshape(H, W)
    idx = pf.despeckle(idx, cfg.get('despeckle', 0))
    return pal[idx], pal
