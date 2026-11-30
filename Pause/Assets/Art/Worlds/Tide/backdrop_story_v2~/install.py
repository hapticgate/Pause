"""Install the Greyling Field into the game: python3 install.py <graded tile.png>   (then alive.py --install for its live overlays)
  * Backdrop3/v2/mid.png (the pixel-finished loop, opaque RGBA), mask.txt (data.py's W / C grid), flow.png blanked (the current strip drifts
    over the whole ground: none over a rig field -- nothing moving passes over painted steel; the flood is the alive pass's surf and wakes);
  * overlays.json: the keep-out discs (data.py), the overlays left to alive.py; placement_r3~/keepout_tide_v2.json, install_tide_v2.json
    (TideBakedTest's manifests) and overlays_src_v2.json (no lead's bake behind this layout)."""
import sys, os, json, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
D = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Tide', 'Backdrop3', 'v2') + '/'
M = os.path.join(ASSETS, 'Art', 'Worlds', 'Tide', 'placement_r3~') + '/'
W, H = 896, 4096; S = 1080 * .98 / 896
if __name__ == '__main__':
    im = Image.open(sys.argv[1]).convert('RGB'); assert im.size == (W, H)
    Image.fromarray(np.dstack([np.asarray(im), np.full((H, W), 255, np.uint8)]), 'RGBA').save(D + 'mid.png', optimize=True)
    open(D + 'mask.txt', 'w').write(open(HERE + '/tide2_mask.txt').read())
    keep = json.load(open(HERE + '/tide2_discs.json'))
    cur = json.load(open(D + 'overlays.json'))
    cur.update(tileW=W, tileH=H, S=S, frames=8, keepouts=keep)
    cur.pop('guns', None)                    # (Tide's gun ground is Backdrop3/v2/guns.json: guns.py)
    json.dump(cur, open(D + 'overlays.json', 'w'), separators=(',', ':'))
    json.dump(dict(units='tile texels (896 x 4096, y down, wraps); screen px = texels * 1080*.98/896', keepouts=keep), open(M + 'keepout_tide_v2.json', 'w'))
    json.dump(dict(world='tide', layout=2, tile='Art/Worlds/Tide/backdrop_story_v2~ (the story loop) -> Tide/Backdrop3/v2/mid.png', S=S,
                   units='site_texel = tile texels; *_screen_px = px from the tile top-left on a 1080 px wide screen (texel * S)', overlays=[]),
              open(M + 'install_tide_v2.json', 'w'))
    json.dump({}, open(M + 'overlays_src_v2.json', 'w'))
    fl = Image.open(D + 'flow.png'); Image.new('RGBA', fl.size, (0, 0, 0, 0)).save(D + 'flow.png', optimize=True)
    print('installed', len(keep), 'discs')
