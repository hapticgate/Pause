"""Placement map of a story backdrop: every placed thing with its one-line story reason, drawn on the installed tile.
    REPO=<ws> python3 placement_map.py <verdant1|verdant2> <out.png>
Drawn: the free ground (outside every keep-out disc: the only ground the game may deal wildfires and elite launch sites onto) tinted, the herd's
glade, each egret flock's roosts and the hops between them, the birds' avoid discs, and every live overlay (alive.py sites + the beacon), numbered,
with the reason from REASONS. A site without a reason fails the script: nothing goes on the ground without a story reason."""
import sys, os, json, math, numpy as np
from PIL import Image, ImageDraw, ImageFont
import alive
RES = alive.RES
REASONS = {
  'verdant1': dict(
    zone=('wildfires and elite launch sites', 'only the unbroken autumn forest of the plateau and the valley (the free ground): fires take the dry canopy, '
          'the invaders dig their hatches and pods in under it; never on the Old Ones\' stone, the water, the hut or the terraces'),
    herd=('the deer and tapirs', 'the Old Ones\' terraces: the one open meadow on the plateau, their grazing'),
    flocks=['egrets (4): the Lower River\'s gravel bars below the Edge, the only shallow wading water in the valley',
            'egrets (3): the gravel bars further down the Lower River and the oxbow\'s bar; a middle bar keeps their hops short'],
    sites=['the colony stream gauge\'s beacon on the Great Fall\'s lip (the set\'s one live light)',
           'the Great Fall: the Upper River pouring off the channel ledge into the cistern',
           'its steam rising over the cistern',
           'the cistern\'s outlet spouting into the Lower River',
           'the Old Ones\' channel spilling over the Edge (north spout)',
           'the Old Ones\' channel spilling over the Edge (south spout)',
           'spray where the two spouts hit the river',
           'the hermit\'s chimney: the one lived-in place, on the Tarn\'s north shore',
           'leaves falling where the valley\'s tallest gold canopy overhangs the river (north stretch)',
           'leaves falling where the gold canopy overhangs the river (south stretch)',
           'sun glints on the Tarn\'s open water, the plateau\'s one big still water']),
  'verdant2': dict(
    zone=('wildfires and elite launch sites', 'only the low peat backswamp forest (the free ground): peat smoulders under the canopy, the invaders '
          'hide their hatches in the trackless swamp; never on the town, the hull, the river, the marshes or the farms'),
    herd=('the buffalo', 'the commons on the island\'s high nose: Hullhaven\'s grazing meadow, still used'),
    flocks=['egrets (5): the drowned polders and the Narrows\' east marsh, shallow still water full of fish',
            'egrets (4): the west backswamps and the Lily Mere\'s reedy shallows',
            'egrets (3): the reed marsh in the karst bend at the head of the delta'],
    sites=['the survey post\'s mast beacon on the biggest karst tower (the colony\'s old mark, still blinking)',
           'cook smoke: Hullhaven\'s one kept house, by the hull\'s East Arm jetty',
           'cook smoke: the rice grower at the paddies on the island\'s nose (the terraces still worked)',
           'cook smoke: the last polder family\'s house on the dyke\'s edge (their fields drowned, they fish now)',
           'the fishing camp\'s fish smoker (the camp\'s one used hut)',
           'the kept house\'s fisher paddling home down the East Arm',
           'the breach: the river still pouring through the burst dyke onto the polders',
           'the dead pump\'s sluice draining the polders back to the river by gravity',
           'haze over the Lily Mere, the delta\'s stillest water']),
}
COL = dict(beacon=(255, 150, 40), smoke=(230, 230, 230), flow=(120, 220, 255), mist=(180, 220, 255), leaves=(255, 190, 60), glints=(255, 255, 160),
           paddler=(255, 120, 200), herd=(140, 255, 140), bird=(255, 255, 255), avoid=(255, 80, 80), zone=(255, 120, 40))

def main(key, out):
    (world, v), _ = alive.SITES[key]; d = f'{RES}{world}/Backdrop3/v{v}/'; R = REASONS[key]
    ovs = json.load(open(d + 'overlays.json'))['overlays']
    assert len(ovs) == len(R['sites']), f'{key}: {len(ovs)} overlays but {len(R["sites"])} reasons: every site needs its story reason'
    discs = json.load(open(d + 'keepout.json'))['keepouts']; birds = json.load(open(d + 'birds.json'))
    tile = np.asarray(Image.open(d + 'mid.png').convert('RGB')).astype(float) / 255; tile = alive.drawn(tile)
    H, W = tile.shape[:2]; yy, xx = np.mgrid[0:H, 0:W]
    free = np.ones((H, W), bool)
    for c in discs:
        for dx in (-W, 0, W):
            for dy in (-H, 0, H):
                y0, y1 = int(max(0, c['y'] + dy - c['r'])), int(min(H, c['y'] + dy + c['r'] + 1)); x0, x1 = int(max(0, c['x'] + dx - c['r'])), int(min(W, c['x'] + dx + c['r'] + 1))
                if y0 < y1 and x0 < x1: free[y0:y1, x0:x1] &= (xx[y0:y1, x0:x1] - c['x'] - dx) ** 2 + (yy[y0:y1, x0:x1] - c['y'] - dy) ** 2 > c['r'] ** 2
    z = np.array(COL['zone']) / 255; img = np.where(free[..., None], tile * .55 + z * .45 * .5, tile * .8)
    im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).convert('RGBA'); dr = ImageDraw.Draw(im, 'RGBA')
    for c in discs:
        if c.get('kind') == 'beasts': dr.ellipse([c['x'] - c['r'], c['y'] - c['r'], c['x'] + c['r'], c['y'] + c['r']], outline=COL['herd'] + (255,), width=4)
    for a in birds['avoid']: dr.ellipse([a['x'] - a['r'], a['y'] - a['r'], a['x'] + a['r'], a['y'] + a['r']], outline=COL['avoid'] + (200,), width=2)
    for k, f in enumerate(birds['flocks']):
        rs = f['roosts']
        for i in range(len(rs)):
            for j in range(i + 1, len(rs)): dr.line([(rs[i]['x'], rs[i]['y']), (rs[j]['x'], rs[j]['y'])], fill=COL['bird'] + (150,), width=2)
        for r in rs:
            dr.ellipse([r['x'] - r['r'], r['y'] - r['r'], r['x'] + r['r'], r['y'] + r['r']], outline=COL['bird'] + (255,), width=3)
            dr.text((r['x'] + r['r'] + 3, r['y'] - 6), f'B{k + 1}', fill=COL['bird'] + (255,))
    for n, o in enumerate(ovs):
        c = COL.get(o['kind'], (255, 255, 255)); x, y = o['x'], o['y']
        dr.ellipse([x - 13, y - 13, x + 13, y + 13], fill=(0, 0, 0, 200), outline=c + (255,), width=3); dr.text((x - 6 if n < 10 else x - 9, y - 7), str(n), fill=c + (255,))
    # two halves side by side + the legend
    top, bot = im.crop((0, 0, W, H // 2)), im.crop((0, H // 2, W, H))
    LW = 1100; sheet = Image.new('RGB', (W * 2 + 30 + LW, H // 2 + 80), (16, 18, 22)); sheet.paste(top, (10, 70)); sheet.paste(bot, (W + 20, 70))
    sd = ImageDraw.Draw(sheet)
    try: fnt = ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf', 22); big = ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial Bold.ttf', 30)
    except OSError: fnt = big = ImageFont.load_default()
    sd.text((10, 18), f'{key}: placements and their story reasons (tile texels; left: rows 0-2047, right: rows 2048-4095)', fill=(255, 255, 255), font=big)
    def wrap(t, n=80):
        out, line = [], ''
        for w in t.split():
            if len(line) + len(w) > n: out.append(line); line = w
            else: line = (line + ' ' + w).strip()
        return out + [line]
    y = 80; X = W * 2 + 40
    def item(col, label, text):
        nonlocal y
        sd.rectangle([X, y + 4, X + 18, y + 22], fill=col); ls = wrap(f'{label}  {text}')
        for l in ls: sd.text((X + 28, y), l, fill=(235, 235, 235), font=fnt); y += 27
        y += 6
    item(COL['zone'], 'tinted ground: ' + R['zone'][0] + '.', R['zone'][1])
    item(COL['herd'], 'green ring: ' + R['herd'][0] + '.', R['herd'][1])
    for k, t in enumerate(R['flocks']): item(COL['bird'], f'B{k + 1} roosts + hops:', t)
    item(COL['avoid'], 'red rings:', 'where no bird ever stands or lands (the built and lived places)')
    for n, (o, t) in enumerate(zip(ovs, R['sites'])): item(COL.get(o['kind'], (255, 255, 255)), f'{n} {o["kind"]} ({o["x"]}, {o["y"]}):', t)
    sheet.save(out); print(out, sheet.size, 'free share', round(float(free.mean()), 3))

def table(key):
    """story.md's placement table (markdown)"""
    (world, v), _ = alive.SITES[key]; d = f'{RES}{world}/Backdrop3/v{v}/'; R = REASONS[key]
    ovs = json.load(open(d + 'overlays.json'))['overlays']; birds = json.load(open(d + 'birds.json'))
    rows = ['| prop | site (tile texels) | story reason |', '|---|---|---|', f'| {R["zone"][0]} | the free ground (outside every keep-out disc) | {R["zone"][1]} |',
            f'| {R["herd"][0]} | the beasts disc | {R["herd"][1]} |']
    for k, (f, t) in enumerate(zip(birds['flocks'], R['flocks'])): rows.append(f'| egret flock {k + 1} | ' + ', '.join(f'({r["x"]}, {r["y"]})' for r in f['roosts']) + f' | {t} |')
    for o, t in zip(ovs, R['sites']): rows.append(f'| {o["kind"]} | ({o["x"]}, {o["y"]}) | {t} |')
    return '\n'.join(rows)

if __name__ == '__main__':
    if sys.argv[2] == '--table': print(table(sys.argv[1]))
    else: main(sys.argv[1], sys.argv[2])
