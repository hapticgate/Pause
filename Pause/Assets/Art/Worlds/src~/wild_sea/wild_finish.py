"""Finish a wild loop: stitch the four painted sections (wild_stitch.py, + the seam-strip sheet), then the PIXEL FINISH (pixel_finish.py)
with the WORLD'S SHARED PALETTE, so the new ground reads as the same planet as its approved siblings (the user, 2026-11-30: "we do want
the backdrops from the same worlds to look like they are from the same planet"):
  Frost v1 / v4 -> palettes/frost3.png: Frost's palette, built once from Jernberg (v3) and Port Halvard (v2); Port Halvard's own value and
                   chroma targets (median .173 / p90 .251 / chroma .072). v4 is the night: the same palette, lower value targets.
  Tide v1 (and v4, a byte copy darkened at draw) -> palettes/tide.png: Tide's palette, built once from the Drowned Harbour City (v3) and the
                   anchors; v3's lane targets (median .19 / p90 .49 / chroma .088), gentle settings for water.
Both palette files are copies of the siblings' own (never rebuilt here: palette() reuses an existing file).
    ANCHORS=<port_halvard mid.png>:<forge_city mid.png> WORK=<paint dir> python3 wild_finish.py <frost_v1|frost_v4|tide_v1> <outdir>
-> <outdir>/<name>_loop.png (stitched), <name>_seams.png, <name>_mid.png (finished: install this), <name>_grade.json"""
import os, sys, json, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(HERE, '..', 'story_sketch'))
if not os.environ.get('ANCHORS'): raise SystemExit('set ANCHORS=<port_halvard mid.png>:<forge_city mid.png> explicitly')
for a in os.environ['ANCHORS'].split(':'):
    if a.replace(os.sep, '/').endswith('Ember/Backdrop3/v2/mid.png'): raise SystemExit('refusing the old circuit-board tile ' + a)
os.environ.setdefault('REPO', os.path.abspath(os.path.join(HERE, '..', '..', '..', '..', '..', '..')))
import importlib.util as _iu                       # THIS folder's pixel_finish (the fixed one; palettes/ here), never story_sketch's
_sp = _iu.spec_from_file_location('pixel_finish', os.path.join(HERE, 'pixel_finish.py')); pf = _iu.module_from_spec(_sp); _sp.loader.exec_module(pf)
sys.modules['pixel_finish'] = pf
import wild_stitch

# Frost: Jernberg's own settings (finish_frost3.py): no dither on the big flat snow and ice fields, light sharpen, four despeckle passes
pf.WORLDS['frost3'] = dict(med=.173, p90=.251, chroma=.072, cell=1, colors=64, neutrals=(), dither=0., sharpen=.6, local=.08, despeckle=4,
                           own=[], share=dict(input=.6, own=0., anchors=.4))
# Tide: Greyling Field's settings (tide2_finish.py)
pf.WORLDS['tide'] = dict(med=.19, p90=.49, chroma=.088, cell=1, colors=72, neutrals=(.30, .44, .58, .72, .84), dither=.35, sharpen=.45,
                         local=.08, despeckle=2, own=['Tide/Backdrop3/v3/mid.png'], share=dict(input=.5, own=.3, anchors=.2))
CFG = {'frost_v1': ('frost3', {}),
       'frost_v4': ('frost3', dict(med=.14, p90=.225)),    # the night: Port Halvard's palette, darker
       'tide_v1': ('tide', dict(med=.16, p90=.40, chroma=.10))}   # (v3's targets greyed the open shelf: a loop of open sea has more bright shallows
                                                                # than a harbour; a stop down, a little more chroma, keeps the jade of v3's shoals)

# Frost's mute may raise chroma back up to Port Halvard's (as Jernberg's does: taking bright snow down to Frost's value greys it)
_mute = pf.mute
def frost_mute(a, med, p90, chroma):
    m = _mute(a, med, p90, 1.)
    lum = (m * [.2126, .7152, .0722]).sum(-1, keepdims=True); c0 = (m.max(-1) - m.min(-1)).mean(); s = min(2.5, chroma / max(c0, 1e-4))
    b = np.clip(lum + (m - lum) * s, 0, 1)
    return np.clip(b * (m.max(-1) / np.maximum(b.max(-1), 1e-4))[..., None], 0, 1)


def run(name, od):
    os.makedirs(od, exist_ok=True)
    world, over = CFG[name]
    if not os.path.exists(f'{HERE}/palettes/{world}.png'): raise SystemExit('the shared palette palettes/%s.png is missing' % world)
    wild_stitch.run(name, f'{od}/{name}_loop.png', f'{od}/{name}_seams.png')
    a = pf.load(f'{od}/{name}_loop.png')
    import wild_fixes; a = wild_fixes.fix(name, a).astype(np.float32)          # the painter's literal plan marks (wild_fixes.py)
    Image.fromarray((a * 255).round().astype(np.uint8)).save(f'{od}/{name}_loop_fixed.png')
    pf.WORLDS[name] = dict(pf.WORLDS[world], **over)
    pf.mute = frost_mute if world == 'frost3' else _mute
    import shutil; shutil.copy(f'{HERE}/palettes/{world}.png', f'{HERE}/palettes/{name}.png')     # the same palette, under this key
    try:
        r, pal = pf.finish(name, a)
    finally:
        os.remove(f'{HERE}/palettes/{name}.png')
    Image.fromarray((r * 255).round().astype(np.uint8)).save(f'{od}/{name}_mid.png')
    res = dict(world_palette=world, palette=len(pal), painted=pf.stats(a), finished=pf.stats(r), cfg={k: v for k, v in pf.WORLDS[name].items() if k != 'share'})
    json.dump(res, open(f'{od}/{name}_grade.json', 'w'), indent=1)
    print(name, res)


def refinish(name, loop, od):
    """the pixel finish only, of an already stitched (and since retouched) pre-finish loop: <od>/<name>_mid.png (a retouch, e.g.
    frost_v4_margins.py / rocks.py: the caller takes only the retouched pixels from it into the installed mid)"""
    os.makedirs(od, exist_ok=True)
    world, over = CFG[name]
    a = pf.load(loop)
    pf.WORLDS[name] = dict(pf.WORLDS[world], **over)
    pf.mute = frost_mute if world == 'frost3' else _mute
    import shutil; shutil.copy(f'{HERE}/palettes/{world}.png', f'{HERE}/palettes/{name}.png')
    try:
        r, pal = pf.finish(name, a)
    finally:
        os.remove(f'{HERE}/palettes/{name}.png')
    Image.fromarray((r * 255).round().astype(np.uint8)).save(f'{od}/{name}_mid.png')
    print(name, 'refinished', len(pal), 'colours')


if __name__ == '__main__':
    if sys.argv[1] == 'refinish': refinish(*sys.argv[2:5])
    else: run(*sys.argv[1:3])
