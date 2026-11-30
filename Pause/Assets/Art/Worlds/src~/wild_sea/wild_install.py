"""Install a finished wild loop into the game's Resources, then its alive pass (wild_alive.py: overlays, keepout discs, the mask).
    python3 wild_install.py frost_v1 <finished mid.png>     Frost v1 "The Long Lead"
    python3 wild_install.py frost_v4 <finished mid.png>     Frost v4 "The Varr Ice Stream" (night)
    python3 wild_install.py tide_v1  <finished mid.png>     Tide v1 "The Hollin Bank"
    python3 wild_install.py tide_v4                         Tide v4 "Night Currents": a BYTE COPY of v1's installed mid.png (the same
                                                            ground, drawn at night), its own overlays / keepouts / mask
Frost: mid 896 x 4096 opaque; sky / far = the same ground at half size (448 x 2048), a step dimmer each (as Port Halvard: x.67 / x.85);
the floe flow strip blanked (the floes are painted); mid.png.meta takes Port Halvard's loop import settings (guid kept); the old designed
sites (Backdrop3/v<n>/sites) are removed: a wild set deals no human props.
Tide: mid 896 x 4096 opaque; sky / far kept (they lie under the opaque loop); flow blanked; v1's old placement.json removed (unreferenced)."""
import sys, os, re, shutil, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import wild_alive as wa
RES = wa.RES
W, H = 896, 4096


def tile(src, dst):
    im = Image.open(src).convert('RGB'); assert im.size == (W, H), im.size
    rgb = np.asarray(im)
    Image.fromarray(np.dstack([rgb, np.full((H, W), 255, np.uint8)]), 'RGBA').save(dst, optimize=True)
    return rgb


def half(rgb, dst, size=(448, 2048)):
    Image.fromarray(rgb).resize(size, Image.LANCZOS).convert('RGBA').save(dst, optimize=True)


def blank(dst):
    im = Image.open(dst); Image.new('RGBA', im.size, (0, 0, 0, 0)).save(dst, optimize=True)


def meta_like(dst_meta, src_meta):
    """dst's .meta takes src's import settings, keeping dst's own guid"""
    guid = re.search(r'guid: ([0-9a-f]{32})', open(dst_meta).read()).group(1)
    open(dst_meta, 'w').write(re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + guid, open(src_meta).read(), count=1))


def rm(p):
    for q in (p, p + '.meta'):
        if os.path.isdir(q): shutil.rmtree(q)
        elif os.path.exists(q): os.remove(q)


# Frost's open water as finished: the lead, the polynya and the berg's wake are the darkest, bluest texels of the tile (Frost's palette
# runs its sea-water navies far below any ice or snow; measured on the finished loops: water value < .075, snow and ice > .09)
def frost_water(a):
    v = a.max(-1); return (v < .075) & (a[..., 2] > a[..., 0])


# Frost v4 has no water: its W cells are the ground nothing may stand on -- the icefall (seracs and transverse crevasses, rows ~1870-2130 across
# the stream) and the two shear margins (the chevron crevasse bands along both stream edges), as BackdropStoryLoopTest expects of the glacier
def glacier_crevasses(a):
    H_, W_ = a.shape[:2]; yy, xx = np.mgrid[0:H_, 0:W_]
    c = np.array([wa.sc(y) for y in range(H_)])[:, None]
    fall = (yy > 1870) & (yy < 2130) & (np.abs(xx - c) < 150)
    margins = np.abs(np.abs(xx - c) - 140) < 20
    return fall | margins


def frost(name, src):
    d = RES + 'Frost/Backdrop3/%s/' % name.split('_')[1]
    rgb = tile(src, d + 'mid.png')
    meta_like(d + 'mid.png.meta', RES + 'Frost/Backdrop3/v2/mid.png.meta')
    for layer, k in (('far', .85), ('sky', .67)):
        half((rgb * k).astype(np.uint8), d + layer + '.png'); meta_like(d + layer + '.png.meta', RES + 'Frost/Backdrop3/v2/%s.png.meta' % layer)
    blank(d + 'flow.png')
    rm(d + 'sites')
    r = wa.build(name); wa.install(name, r); wa.mask(name, r, frost_water if name == 'frost_v1' else glacier_crevasses)


def tide(name, src=None):
    d1 = RES + 'Tide/Backdrop3/v1/'; d = RES + 'Tide/Backdrop3/%s/' % name.split('_')[1]
    if name == 'tide_v1':
        tile(src, d + 'mid.png')
        rm(d + 'placement.json')
    else:
        shutil.copyfile(d1 + 'mid.png', d + 'mid.png')        # the same ground, byte for byte
    blank(d + 'flow.png')
    r = wa.build(name); wa.install(name, r); wa.mask(name, r, None)


if __name__ == '__main__':
    n = sys.argv[1]
    (frost if n.startswith('frost') else tide)(n, *sys.argv[2:3])
