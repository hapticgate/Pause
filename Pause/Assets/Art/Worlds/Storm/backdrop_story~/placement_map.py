"""The labelled PLACEMENT MAP of a Storm layout as built: its tile (as drawn: VariantBrightness .6), the painted sites' windows, and every
alive.json item (plumes from their source pixel along their measured drift, nests, rain / scud / aurora spots, creature circles, the story
vortex and cell, launch sites, land zones) with its id from story.md's placement table.
    python3 placement_map.py <v> <out.png>"""
import os, sys, json, math, numpy as np
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__))
RES = os.path.normpath(HERE + '/../../../Backgrounds/Resources/Worlds/Storm/Backdrop3') + '/'
F = lambda s: ImageFont.truetype('/System/Library/Fonts/Helvetica.ttc', s)
COL = dict(plume=(255, 170, 60), nest=(190, 140, 255), rain=(90, 170, 255), scud=(220, 220, 255), aurora=(120, 255, 200), circle=(90, 230, 140),
           vortex=(255, 90, 90), cell=(120, 200, 255), site=(255, 255, 90), zone=(255, 255, 255), guns=(255, 60, 60))
PLUMES = ('smoke', 'smolder', 'steam', 'exhaust', 'vapour')

def drawn(a, k=.6):
    v = a.max(-1); nv = 1 - np.power(np.clip(1 - v, 0, 1), k)
    return a * (nv / np.maximum(v, 1e-4))[..., None]

def build(v, out):
    d = json.load(open(RES + f'v{v}/alive.json')); boxes = json.load(open(RES + f'v{v}/overlays.json'))['boxes']
    a = np.asarray(Image.open(RES + f'v{v}/mid.png').convert('RGB')).astype(float) / 255
    im = Image.fromarray((drawn(a) * 255).astype(np.uint8)).resize((448, 2048), Image.LANCZOS)
    im = Image.blend(im, Image.new('RGB', im.size, (0, 0, 0)), .3); g = ImageDraw.Draw(im); k = .5
    for y in range(0, 4096, 512): g.text((2, y * k + 1), str(y), font=F(11), fill=(200, 200, 120))
    for b in boxes:
        g.rectangle([b['x0'] * k, b['y0'] * k, (b['x0'] + b['w']) * k, (b['y0'] + b['h']) * k], outline=(150, 150, 150))
        g.text((b['x0'] * k + 2, b['y0'] * k + 2), b['site'], font=F(10), fill=(170, 170, 170))
    labels = []
    def ring(x, y, r, c, w=2): g.ellipse([x * k - r * k, y * k - r * k, x * k + r * k, y * k + r * k], outline=c, width=w)
    for z in d['zones']: g.rectangle([(z['x'] - z['r']) * k, (z['y'] - z['r']) * k, (z['x'] + z['r']) * k, (z['y'] + z['r']) * k], outline=COL['zone'])
    for s in d['spots']:
        t = 'plume' if s['kind'] in PLUMES else s['kind']; c = COL[t]; X, Y = s['x'] * k, s['y'] * k
        if t == 'plume':
            g.ellipse([X - 3, Y - 3, X + 3, Y + 3], fill=c); g.line([(X, Y), (X + s['dx'] / 1.18 * k * 2, Y + s['dy'] / 1.18 * k * 2)], fill=c, width=2)
        else: ring(s['x'], s['y'], s['r'], c)
        labels.append((f"sp{s['i']} {s['kind']}", c)); g.text((X + 5, Y - 13), f"sp{s['i']}", font=F(12), fill=c)
    for n in d['nests']: ring(n['x'], n['y'], n['r'], COL['nest']); g.text((n['x'] * k + 5, n['y'] * k - 13), f"n{n['i']}", font=F(12), fill=COL['nest']); labels.append((f"n{n['i']} lightning nest", COL['nest']))
    for i, c in enumerate(d['circles']): ring(c['x'], c['y'], c['r'] + c['w'] / 2, COL['circle']); g.text((c['x'] * k + 5, c['y'] * k - 13), f"c{i}", font=F(12), fill=COL['circle']); labels.append((f"c{i} {c['n']} {c['kind']}", COL['circle']))
    for p in d['props']:
        c = COL[p['kind']]; ring(p['x'], p['y'], 150 if p['kind'] == 'vortex' else 45, c, 3); g.text((p['x'] * k + 5, p['y'] * k - 13), p['kind'], font=F(12), fill=c); labels.append((p['kind'] + ' (story)', c))
    gp = RES + f'v{v}/guns.json'           # the gun ground (gun_ground.py write ... guns_v<n>.py)
    guns = json.load(open(gp))['guns'] if os.path.exists(gp) else []
    for gg in guns: ring(gg['x'], gg['y'], gg['r'], COL['guns'], 2); g.text((gg['x'] * k + 5, gg['y'] * k + 4), 'G%d' % (gg['i'] + 1), font=F(11), fill=COL['guns'])
    if guns: labels.append(('G: gun ground (low-pass cannons)', COL['guns']))
    for s in d['sites']:
        c = COL['site']; g.rectangle([s['x'] * k - 15, s['y'] * k - 15, s['x'] * k + 15, s['y'] * k + 15], outline=c, width=2); g.text((s['x'] * k + 17, s['y'] * k - 6), s['kind'], font=F(11), fill=c); labels.append((s['kind'] + ' launch', c))
    g.line([(380, 30), (430, 62)], fill=(255, 255, 255), width=3); g.polygon([(430, 62), (418, 62), (426, 52)], fill=(255, 255, 255)); g.text((330, 10), 'wind', font=F(13), fill=(255, 255, 255))
    o = Image.new('RGB', (906 + 300, 1024 + 60), (16, 18, 22)); dd = ImageDraw.Draw(o)
    o.paste(im.crop((0, 0, 448, 1024)), (0, 60)); o.paste(im.crop((0, 1024, 448, 2048)), (458, 60))
    dd.text((10, 6), f'Storm v{v}: placement as built (alive.json)', font=F(20), fill=(255, 255, 255))
    dd.text((10, 34), 'left rows 0-2048, right 2048-4096. Grey: painted sites. White squares: landmark land zones.', font=F(12), fill=(180, 180, 180))
    y = 70
    for t, c in labels: dd.text((915, y), t, font=F(12), fill=c); y += 16
    o.save(out); print('wrote', out)

if __name__ == '__main__': build(int(sys.argv[1]), sys.argv[2])
