"""The PIXEL FINISH of the Hearthwell loop (2026-11-30, the style lock: crisp, muted, hard-edged pixel art like the anchors Frost v2 Port
Halvard and Ember v2 Forge City): src~/story_sketch/pixel_finish.py's `ember` finish (mute, sharpen, Ember's limited palette, Bayer dither,
despeckle) over the graded loop, then the spring terraces toned back into their ground (ember_grade.springs: the lane guard's blend).
    python3 pixel_finish_v1.py <graded tile: ember_grade.py's output, the pre-finish v1 mid.png> <out: the finished tile>
then install.py <out> (it re-cuts the live overlays from the finished tile)."""
import sys, os, numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE + '/../../src~/story_sketch'); sys.path.insert(0, HERE)
import pixel_finish as pf
from ember_grade import springs
a = pf.load(sys.argv[1]); r, pal = pf.finish('ember', a)
r, (v, sd, sr) = springs(r)
print('finished', pf.stats(r), 'palette', len(pal), 'springs value x%.2f sat %.2f (ring %.2f)' % (v, sd, sr))
Image.fromarray((r * 255).round().astype(np.uint8)).save(sys.argv[2], optimize=True)
