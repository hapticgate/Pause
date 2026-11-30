"""Install the wild Desert story loops (2026-11-30) into Resources/Worlds/Desert/Backdrop3/v<n> -- as Desert v2's install.py:
    python3 install.py 1 <finished loop.png>    v1 "Day Dunes" (the Erg Edge) AND v4 "Night Dunes" (the same painting made night: night())
    python3 install.py 3 <finished loop.png>    v3 "Salt Flat" (the Dry Lake; its data.py / alive.py beside its own story)
  mid.png     the finished loop (wild_finish.py's pixel finish), out of the player's colours (desert_finish.guard), 896 x 4096 RGBA opaque;
              held under DesertTuning.ShotLine (build_r1.shot_line, the factor kept in grade.json)
  sky.png     the same ground squeezed to the sky layer's 1024 x 2048, a step dimmer (under the opaque loop: never seen; seamless)
  mask.txt / ctx.txt   the story's data.py (v4: v1's -- one terrain)
  grade.json  "haze": the tile's own pale dust (build_r1.haze), "weather": the wisps' / gusts' tint (day warm, night moonlit)
  props.png / props.json   build_r1.pack(v): only the story's kinds (v1 / v4 the camp and the caravan; v3 none: no atlas)
  alive.json / life.*      the story's alive.py"""
import sys, os, json, glob, importlib.util, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE + '/../backdrop_r1~'); sys.path.insert(0, HERE + '/../../src~/story_sketch')
import build_r1
from desert_finish import guard
NIGHT_K = .42     # v4's value against v1's (DesertBackdropTest: night < .92 x day; the old night side sat at ~.17 mean luminance)
WEATHER = {1: [1.0, .94, .86], 3: [1.0, .96, .9], 4: [.80, .86, .98]}
# v3's salt crust is the brightest ground of any layout: its glare set the shot line's exposure (x .76) and left the lane's median too dim
# for the hull shadow's 2.5:1 (DesertBackdropTest). A soft knee on the glare alone (linear luminance over .30 halved) before the shot line
# lets the exposure stay at x .80 and the lane's median rise 7%; the crust stays the palest ground in the picture.
KNEE = {3: (.30, .5)}

def _mod(name, path):
    spec = importlib.util.spec_from_file_location(name, path); m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m); return m

def night(rgb):
    """v4: the day painting under the moon, ON DESERT'S OWN PALETTE (the user's same-planet rule, 2026-11-30): the day loop graded
    darker (value x NIGHT_K, the hue kept, a touch less colour), then quantized back onto palettes/desert.png (Ammar's, v1's) with the
    finish's dither and despeckle -- the night is the same sand in shadow, not a grey moon; the runtime's night grade adds the moonlight"""
    import pixel_finish as pf
    pal = np.asarray(Image.open(HERE + '/../../src~/story_sketch/palettes/desert.png').convert('RGB')).reshape(-1, 3).astype(np.float32) / 255
    luma = (rgb @ np.array([.3, .59, .11]))[..., None]
    dark = np.clip((rgb * .8 + luma * .2) * NIGHT_K, 0, 1).astype(np.float32)
    return pf.quantize(dark, pal, .4, 1).astype(np.float64)

def put(v, rgb, story):
    D = f'{build_r1.D}/v{v}'
    if v in KNEE:
        t, c = KNEE[v]
        lin = np.where(rgb <= .04045, rgb / 12.92, ((rgb + .055) / 1.055) ** 2.4); y = lin @ np.array([.2126, .7152, .0722])
        lin = lin * (np.where(y > t, t + (y - t) * c, y) / np.maximum(y, 1e-6))[..., None]
        rgb = np.where(lin <= .0031308, lin * 12.92, 1.055 * np.power(np.maximum(lin, 0), 1 / 2.4) - .055)
    rgb = guard(rgb); rgb = guard(rgb * .995)
    a8 = (np.clip(rgb, 0, 1) * 255).round().astype(np.uint8)
    Image.fromarray(np.dstack([a8, np.full(a8.shape[:2], 255, np.uint8)]), 'RGBA').save(f'{D}/mid.png', optimize=True)
    data = _mod(f'data_v{v}', f'{story}/data.py')
    lines, ctx = data.build()
    open(f'{D}/mask.txt', 'w').write('\n'.join(lines) + '\n'); open(f'{D}/ctx.txt', 'w').write('\n'.join(ctx) + '\n')
    json.dump(dict(haze=build_r1.haze(v, a8.astype(float) / 255), weather=WEATHER[v]), open(f'{D}/grade.json', 'w'))
    build_r1.shot_line(v)
    fin = np.asarray(Image.open(f'{D}/mid.png').convert('RGB')).astype(float)
    pad = np.concatenate([fin[-64:], fin, fin[:64]], 0)
    sky = Image.fromarray((pad * .8).round().astype(np.uint8)).resize((1024, 2048 + 64), Image.LANCZOS).crop((0, 32, 1024, 2048 + 32))
    sky.convert('RGBA').save(f'{D}/sky.png', optimize=True)
    if build_r1.kinds_for(v): build_r1.pack(v)
    else:                                   # a story with no people: no props atlas at all (DesertPropsTest: none)
        for f in glob.glob(f'{D}/props.*'): os.remove(f)
    print('installed v%d ->' % v, D)

def install(v, src):
    rgb = np.asarray(Image.open(src).convert('RGB')).astype(float) / 255; assert rgb.shape[:2] == (4096, 896)
    if v == 1:
        put(1, rgb, HERE); put(4, night(rgb), HERE)
        a = _mod('alive_v1b', HERE + '/alive.py'); a.write(1); a.write(4)
    else:
        S = os.path.normpath(HERE + f'/../backdrop_story_v{v}~')
        put(v, rgb, S)
        a = _mod(f'alive_v{v}', S + '/alive.py'); a.life(); a.data()

if __name__ == '__main__': install(int(sys.argv[1]), sys.argv[2])
