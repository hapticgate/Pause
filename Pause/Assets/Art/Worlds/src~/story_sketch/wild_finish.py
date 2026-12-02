"""The wild land layouts' PIXEL FINISH (2026-11-30): pixel_finish.py (the Ember v1 copy with the despeckle tie fix: Art/Worlds/src~/
story_sketch/pixel_finish.py as the Caldera Fields and Canyon work carry it) with this work's own entries, so nothing in the shared script
changes.   ANCHORS=port_halvard.png:forge_city.png python3 wild_finish.py <key> <in.png> <out.png>"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image
import pixel_finish as pf

def check_anchors():
    """the style lock: the palette's anchor images are EXACTLY the two anchors (Frost v2 Port Halvard, Forge City), given explicitly"""
    import hashlib
    assert os.environ.get('ANCHORS'), 'set ANCHORS=port_halvard.png:forge_city.png'
    for a in pf.ANCHORS: assert os.path.exists(a), a
    md5 = [hashlib.md5(open(a, 'rb').read()).hexdigest() for a in pf.ANCHORS]
    assert any(m.startswith('daae8ee9') for m in md5), ('Forge City anchor is not the approved tile', md5)
    print('anchors', pf.ANCHORS, [m[:8] for m in md5])

WORLDS = pf.WORLDS
# the wild land layouts (2026-11-30): each keeps its own palette, built from its own painting and the two anchors only (own=[]: no
# installed tile is sampled, so an old tile under the same path can never leak in). Gentle: the paintings are already pixel art.
#   ember3 / ember4 (Ash Ridges, Cracked Crust) use `ember` itself (palettes/ember.png, Forge City and Hearthwell's palette)
#   verdant4 = the Sinkhole Forest at night (blue-black canopy, moonlit cenote water, fungus and lantern lights)
#   desert1  = the Erg Edge by day (Desert v4 is the same painting made night: it is regraded, not re-finished)
#   desert3  = the Dry Lake (pale salt crust, brine pool)
WORLDS['verdant4'] = dict(med=.22, p90=.42, chroma=.13, cell=1, colors=72, neutrals=(.30, .42, .54, .66), dither=.4, sharpen=.7, local=.15, despeckle=1,
                          own=[], share=dict(input=.8, own=0., anchors=.2))
WORLDS['desert1'] = dict(med=.52, p90=.60, chroma=.17, cell=1, colors=64, neutrals=(.40, .55, .68, .80), dither=.4, sharpen=.55, local=.08, despeckle=1,
                         own=[], share=dict(input=.85, own=0., anchors=.15))
WORLDS['desert3'] = dict(med=.58, p90=.66, chroma=.16, cell=1, colors=64, neutrals=(.40, .55, .68, .80, .88), dither=.4, sharpen=.55, local=.08, despeckle=1,
                         own=[], share=dict(input=.85, own=0., anchors=.15))

if __name__ == '__main__':
    check_anchors()
    key, src, out = sys.argv[1:4]
    a = pf.load(src); r, pal = pf.finish(key, a)
    Image.fromarray((r * 255).round().astype(np.uint8)).save(out)
    print('in', pf.stats(a), '\nout', pf.stats(r), '\npalette', len(pal))
