"""STORY PLACEMENT MAP of a story loop (2026-11-30, the user: "make sure the props are placed in a sensable story driven way not just all thrown
down"): every placed prop, live overlay, designed site, dealt-prop zone and elite launch zone with its one-line reason from the story.
    python3 story_placement.py <tide|verdant|frost> <out.png> [--md]
Draws the installed tile (its in-game grade) at half size in two columns (rows 0 - 2047 | 2048 - 4095), tints the ground the game may deal on
(the mask cells outside every keep-out disc that the world's dealt things accept), outlines the keep-out discs faintly, and marks every
placement with a number keyed to the legend. --md prints the placement table for the story.md (prop | site | story reason).
The placements are read from the installed data (mask.txt, the keep-outs, sites/layout.json) and from the layout's alive.py (each live overlay's
`what` is its reason); the dealt zones' reasons are written here, per world, beside the rule that makes them."""
import sys, os, json, importlib.util, numpy as np
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.normpath(HERE + '/../../')
RES = os.path.normpath(HERE + '/../../../Backgrounds/Resources/Worlds') + '/'
W, H, CELL = 896, 4096, 14
LIFT = {'tide': .7, 'verdant': .95, 'frost': 1.95}
def F(s, b=False): return ImageFont.truetype('/System/Library/Fonts/Helvetica.ttc', s, index=1 if b else 0)

# per world: the folder, the story dir, the DEALT ZONES (mask letters the dealt things accept, outside the discs) with their reasons
WORLD = {
    'tide': dict(world='Tide', v=3, story='Tide/backdrop_story_v3~', name='Tide v3, The Drowned Harbour City', zones=[
        ('W', (255, 214, 60), 'dealt: vessels at anchor, mooring buoys, a hulk\'s slick, the river-mouth eddy; the floating launch docks; whales and mantas',
         'the anchorages of a port: the roadstead (bay / lagoon), the Crescent\'s bay where the fishing fleet lay, the dock basin, and the channel through the city, the harbour\'s road, where craft lie moored and the low pass\'s gun platforms float; the drowned city is under the discs'),
    ]),
    'verdant': dict(world='Verdant', v=3, story='Verdant/backdrop_story_v3~', name='Verdant v3, The Swallowed City', zones=[
        ('C', (255, 150, 40), 'dealt: wildfires and their burn patches; launch sites (root hangars, pod pads)',
         'only the unbroken jungle beyond the suburbs: the dry high canopy, far from the river, the one ground that still burns in the hot afternoon and where the growth pushes its pods up; the wet city never burns'),
        ('B', (255, 230, 90), 'dealt: launch sites only (no fire on grass)',
         'the two open meadows the evacuation left -- the school field and the mall\'s car park -- the only clear ground in the north suburb\'s reach'),
    ]),
    'frost': dict(world='Frost', v=2, story='Frost/backdrop_story_v2~', name='Frost v2, Port Halvard', zones=[
        ('O', (255, 214, 60), 'dealt: relay masts, the convoy, a depot or lone platform; launch pads',
         'the fast ice where the story has people at work: along the ICE ROAD from the old hamlet to the harbour\'s north point, and the harbour approach outside the south mole (the town\'s ice-fishing ground); the coast off the glacier and off the dead whaling beach stays empty'),
        ('W', (90, 170, 255), 'dealt: whales, orcas, narwhals', 'the only open water: the channel the icebreaker keeps cut and the basin'),
    ]),
}
DESIGNED = {   # placements that are not live overlays nor dealt: their reason
    'frost': {'seals': 'seals by a breathing hole off the old whaling beach -- the whalers\' old hunting ground, quiet now',
              'bears': 'a bear and cubs on the pack ice off the glacier, the emptiest coast, far from the town',
              'fishcamp': 'the town\'s ice-fishers\' huts on the fast ice just outside the south mole (fish next to the town)',
              'whale': 'a whale surfacing in the channel the icebreaker keeps open', 'orca': 'orcas in the harbour basin\'s open water',
              'narwhal': 'narwhals in the channel off the headland'},
    'verdant': {'crashplane': 'the last lifter\'s emergency beacon, still blinking on the fairground field where it came down'},
}

# the live overlays' reasons from the story, by what they show (a `what` not listed here falls back to itself, and --md flags it)
WHY = {
    'frost': {
        'hamlet chimney smoke': 'the old hamlet on the north beach is still lived in: its stoves burn',
        'a truck idling on the coast road': 'the coast road is the port\'s one road out, still driven',
        'fish camp stove smoke': 'the fish camp on the fjord ice: its huts are heated',
        'steam off the fishing holes': 'the fish camp keeps its holes open in the fjord ice',
        'the fuel depot\'s warning lamp': 'the fuel depot on the north point, kept away from the houses, is lit as a hazard',
        'the cannery\'s steam': 'the cannery beside the fish quay still works the catch',
        'a trawler idling': 'the trawlers at the fish quay keep their engines warm in the ice',
        'gulls over the fish quay': 'fish next to the town: the gulls follow the catch',
        'town chimney smoke': 'the lower rows of the town are still lived in (the upper rows are dark)',
        'crane top lamp': 'the cargo quay\'s gantry cranes stand lit over the frozen-in convoy',
        'the icebreaker\'s funnel': 'the one icebreaker, stopped in the channel off the entrance, keeps steam up',
        'brash ice moving in the channel': 'the channel the icebreaker cuts fills with brash ice that drifts along it',
        'the radar post\'s lamp': 'the radar post on the south headland',
        'the lighthouse\'s turning beam': 'the lighthouse on the south headland still turns',
    },
    'verdant': {
        'the river running east': 'the one river comes in at the west edge and runs east round the terrace',
        'the river pulling past the rail bridge\'s fallen span': 'the rail bridge lost one span into the river',
        'the river past the downed west bridge': 'the ring road\'s west bridge is down in the river',
        'sun glints on the river': 'the hot afternoon sun on the open river',
        'fish rising by the island': 'the river is full of life now the city is gone',
        'egrets on the sunk barges': 'the river port\'s sunk barges are perches now',
        'egrets in the stadium\'s pond': 'the stadium\'s bowl is a pond',
        'sun glinting on the jam\'s windscreens': 'the evacuation jam, every vehicle pointing out of town, still packed behind the checkpoint',
        'a flock wheeling over the Conservatory\'s tree': 'the giant tree through the Conservatory\'s dome, where the growth began',
        'a flock over the southern jungle': 'the unbroken jungle beyond the suburbs',
        'steam off the flooded south bank': 'the wet south bank, standing water in the old streets, in the hot afternoon',
        'steam off the river\'s east bank': 'overgrowth follows water: the steaming river banks',
        'steam over the stadium\'s pond': 'the stadium\'s pond in the hot afternoon',
        'steam off the jungle pools': 'standing water in the jungle',
    },
    'tide': {
        'stilt hut cook smoke': 'the stilt village on the delta\'s islet: scavengers cook on its huts',
        'Old Town chimney smoke': 'Old Town on its hill drowned last and least: people still live under its roofs',
        'a market stall\'s cook fire': 'the rooftop market the scavengers keep round the domed hall',
        'Crescent chimney smoke': 'the Crescent, the oldest shoreline, still lived in along its quay',
        'roof plant steam': 'the Towers: the crews run a roof plant on one tower',
        'stilt village lamps': 'the stilt village is lived in',
        'tower windows': 'the scavengers keep lamps in the towers',
        'the domed hall\'s lit clock': 'the domed hall\'s clock on the flooded plaza, still lit',
        'rooftop market lanterns': 'the rooftop market\'s lamps between the hall and the channel quay',
        'Crescent windows': 'the Crescent\'s houses along the fishing quay',
        'dock sheds\' windows': 'Docklands: crews salvage the warehouse sheds',
        'helipad light': 'a helipad on a tower roof in the Towers',
        'roof warning beacon': 'the tallest tower\'s red warning beacon',
        'fish rising in the stadium pens': 'the flooded stadium holds the crews\' fish pens',
        'river past the fish weirs': 'the river runs to the sea through the delta\'s fish weirs',
        'the river running past the snapped span': 'the bridge\'s middle span lies on the channel bed',
        'the river pulling past the Breach\'s rubble': 'the reclaimed land slid into the channel at the Breach',
        'gulls over the Crescent\'s boats': 'the fishing boats moored to the Crescent\'s quay',
        'crane jib lamp': 'the Docklands\' two gantry cranes',
        'the sea at the beached freighter\'s stern': 'the storm drove a freighter bow-first into a warehouse',
        'surf on the west mole head': 'the outer moles break the open bay\'s swell',
        'surf on the east mole head': 'the outer moles break the open bay\'s swell',
        'the harbour light': 'the harbour light on the west mole head',
    },
}
def reason_of(key, what): return WHY.get(key, {}).get(what)

def load_alive(cfg):
    p = f'{ART}/{cfg["story"]}/alive.py'
    spec = importlib.util.spec_from_file_location('alive_' + cfg['world'], p); m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m)
    tile = None
    if hasattr(m, 'sites'):                      # Tide: the lamp sites are found on the tile
        import alive_fx as fx
        tile = fx.load_drawn(RES + f'{cfg["world"]}/Backdrop3/v{cfg["v"]}/mid.png', cfg['world'].lower())
        return m.sites(tile)
    return list(m.SITES)

def discs_of(cfg):
    d = RES + f'{cfg["world"]}/Backdrop3/v{cfg["v"]}/'
    if cfg['world'] == 'Tide': return json.load(open(d + 'overlays.json'))['keepouts']
    if cfg['world'] == 'Verdant': return json.load(open(d + 'keepout.json'))['keepouts']
    out = []
    lay = json.load(open(d + 'sites/layout.json'))
    for s in lay['sites']:
        for q in s['discs']: out.append(dict(x=s['x0'] + q['dx'], y=s['y0'] + q['dy'], r=q['r']))
    return out

def covered(discs):
    m = np.zeros((H, W), bool); xx = np.arange(W)
    for d in discs:
        rows = np.unique(np.arange(int(d['y'] - d['r'] - 1), int(d['y'] + d['r'] + 2)) % H); dy = np.abs(rows - d['y']); dy = np.minimum(dy, H - dy)
        dx = np.abs(xx - d['x']); dx = np.minimum(dx, W - dx); m[rows] |= (dy[:, None] ** 2 + dx[None, :] ** 2) <= d['r'] ** 2
    return m

def build(key):
    cfg = WORLD[key]; d = RES + f'{cfg["world"]}/Backdrop3/v{cfg["v"]}/'
    a = np.asarray(Image.open(d + 'mid.png').convert('RGB')).astype(float) / 255
    v = a.max(-1); nv = 1 - np.power(np.clip(1 - v, 0, 1), LIFT[key]); a = a * (nv / np.maximum(v, 1e-4))[..., None] * .8
    mask = [l for l in open(d + 'mask.txt').read().split('\n') if l]
    discs = discs_of(cfg); cov = covered(discs) if cfg['world'] != 'Frost' else np.zeros((H, W), bool)
    for letter, col, _, _ in cfg['zones']:
        z = np.zeros((H, W), bool)
        for r, row in enumerate(mask):
            for c, ch in enumerate(row):
                if ch == letter: z[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL] = True
        z &= ~cov
        hatch = ((np.add.outer(np.arange(H), np.arange(W)) // 6) % 2 == 0)
        a[z & hatch] = a[z & hatch] * .45 + np.array(col) / 255 * .55
    im = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)); dr = ImageDraw.Draw(im)
    for q in discs:
        for oy in (-H, 0, H): dr.ellipse((q['x'] - q['r'], q['y'] + oy - q['r'], q['x'] + q['r'], q['y'] + oy + q['r']), outline=(150, 150, 150))
    # placements: live overlays grouped by what they show; designed sites; creatures
    groups = []; idx = {}
    def add(what, reason, kind, x, y):
        k = (what, reason)
        if k not in idx: idx[k] = len(groups) + 1; groups.append(dict(n=idx[k], what=what, reason=reason, kind=kind, pts=[]))
        groups[idx[k] - 1]['pts'].append((x, y))
    for s in load_alive(cfg): add(s["what"], reason_of(key, s["what"]) or ('NO REASON: ' + s['what']), 'alive', s['x'], s['y'])
    if cfg['world'] == 'Frost':
        lay = json.load(open(d + 'sites/layout.json'))
        for s in lay['sites']:
            p = s['props'][0]; add(s['name'] + ' (designed site, decal)', DESIGNED['frost'][s['name']], 'site', p['x'], p['y'])
        for c in lay['creatures']: add(c['name'] + ' (marine life spawn)', DESIGNED['frost'][c['name']], 'creature', c['x'], c['y'])
    if cfg['world'] == 'Verdant':
        for o in json.load(open(d + 'overlays.json'))['overlays']:
            if o['kind'] == 'crashplane': add('the lifter\'s beacon (baked overlay)', DESIGNED['verdant']['crashplane'], 'site', o['x'], o['y'])
    big = im.resize((W // 2, H // 2), Image.LANCZOS)
    L = 820; o = Image.new('RGB', (W + 24 + L, max(H // 4 + 90, 90 + 40 * len(groups) + 80 * len(cfg['zones']) + 40)), (16, 18, 22))
    o.paste(big.crop((0, 0, W // 2, H // 4)), (0, 70)); o.paste(big.crop((0, H // 4, W // 2, H // 2)), (W // 2 + 8, 70))
    g = ImageDraw.Draw(o); g.text((12, 16), 'Story placement: ' + cfg['name'], font=F(26, True), fill=(255, 255, 255))
    g.text((12, 48), 'left column rows 0-2047, right 2048-4095 (tile texels, y down); grey rings = keep-out discs', font=F(14), fill=(170, 175, 182))
    for gr in groups:
        for x, y in gr['pts']:
            col = 0 if y < H // 2 else 1; px = x // 2 + col * (W // 2 + 8); py = 70 + (y - col * H // 2) // 2
            colr = {'alive': (120, 255, 160), 'site': (255, 120, 220), 'creature': (120, 200, 255)}[gr['kind']]
            g.ellipse((px - 7, py - 7, px + 7, py + 7), fill=(0, 0, 0), outline=colr, width=2)
            t = str(gr['n']); g.text((px - (4 if len(t) == 1 else 7), py - 7), t, font=F(11, True), fill=colr)
    x0 = W + 24; y = 76
    for letter, col, what, why in cfg['zones']:
        g.rectangle((x0, y + 2, x0 + 16, y + 18), fill=col); g.text((x0 + 24, y), what, font=F(14, True), fill=(235, 235, 235)); y += 20
        for line in wrap(why, 110): g.text((x0 + 24, y), line, font=F(13), fill=(190, 195, 200)); y += 17
        y += 8
    for gr in groups:
        colr = {'alive': (120, 255, 160), 'site': (255, 120, 220), 'creature': (120, 200, 255)}[gr['kind']]
        g.text((x0, y), f'{gr["n"]:>2}', font=F(14, True), fill=colr)
        g.text((x0 + 30, y), f'{gr["what"]} (x{len(gr["pts"])})', font=F(14, True), fill=(225, 228, 232)); y += 18
        for line in wrap(gr['reason'], 105): g.text((x0 + 30, y), line, font=F(13), fill=(170, 176, 184)); y += 16
        y += 4
    return o, groups, cfg

def wrap(s, n):
    out, line = [], ''
    for w_ in s.split():
        if len(line) + len(w_) + 1 > n: out.append(line); line = w_
        else: line = (line + ' ' + w_).strip()
    return out + [line]

def md(groups, cfg):
    rows = ['| prop | site (tile texels x, y) | story reason |', '|---|---|---|']
    for letter, col, what, why in cfg['zones']:
        rows.append(f'| {what.replace("dealt: ", "dealt -- ")} | mask {letter} outside every disc | {why} |')
    for gr in groups:
        pts = ', '.join(f'{x},{y}' for x, y in gr['pts'][:6]) + (' ...' if len(gr['pts']) > 6 else '')
        rows.append(f'| {gr["what"]} ({len(gr["pts"])}) | {pts} | {gr["reason"]} |')
    return '\n'.join(rows)

if __name__ == '__main__':
    sys.path.insert(0, HERE)
    o, groups, cfg = build(sys.argv[1]); o.save(sys.argv[2]); print(sys.argv[2], o.size)
    if '--md' in sys.argv: print(md(groups, cfg))
