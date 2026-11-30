"""Frost v3 "Jernberg": the PIXEL FINISH (story_sketch/pixel_finish.py, the user-approved method) with a Frost palette built from Port Halvard.
    ANCHORS=<port_halvard mid.png>:<forge_city mid.png> python3 finish_frost3.py <stitched loop.png> <out.png>
Targets are Port Halvard's own (Frost v2, the anchor: HSV value median .173 / p90 .251, mean chroma .069): the ground keeps Frost's palette.
The palette (palettes/frost3.png, built once) samples the painted loop and Port Halvard only -- never Forge City's lava browns; Forge City
is still checked as an anchor (check_anchors below refuses the old circuit-board tile). Snow and ice are big flat fields: NO
dither, a light sharpen and four despeckle passes, so no lone bright / dark texel peppers them."""
import os, sys, numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE+'/../../src~/story_sketch')
import pixel_finish as pf
pf.WORLDS['frost3']=dict(med=.173, p90=.251, chroma=.072, cell=1, colors=64, neutrals=(), dither=0., sharpen=.6, local=.08, despeckle=4,
                         own=[], share=dict(input=.6, own=0., anchors=.4))
# The shared mute only ever LOWERS chroma (s = min(1, target / c0)); taking Codex's bright snow down to Port Halvard's value also takes its
# blue out (chroma .099 -> .03, a grey tile). Frost's mute may raise it back up to Port Halvard's chroma (at most x2.5).
_mute=pf.mute
def mute(a, med, p90, chroma):
    m=_mute(a, med, p90, 1.)
    lum=(m*[.2126,.7152,.0722]).sum(-1,keepdims=True); c0=(m.max(-1)-m.min(-1)).mean(); s=min(2.5, chroma/max(c0,1e-4))
    b=np.clip(lum+(m-lum)*s,0,1)
    return np.clip(b*(m.max(-1)/np.maximum(b.max(-1),1e-4))[...,None],0,1)      # ... at the SAME HSV value (the value targets hold)
pf.mute=mute
OLD_TILE='Ember/Backdrop3/v2/mid.png'   # the repo's Ember v2 mid is the OLD circuit-board tile, not Forge City
def check_anchors():
    if not os.environ.get('ANCHORS'): raise SystemExit('set ANCHORS=<port_halvard mid.png>:<forge_city mid.png> explicitly')
    for a in pf.ANCHORS:
        if not os.path.exists(a): raise SystemExit('missing anchor '+a)
        if a.replace(os.sep,'/').endswith(OLD_TILE): raise SystemExit('refusing the old circuit-board tile '+a)
if __name__=='__main__':
    src,out=sys.argv[1:3]
    check_anchors()
    full=pf.ANCHORS; pf.ANCHORS=[a for a in full if 'halvard' in os.path.basename(a).lower()] or full[:1]   # the palette: Port Halvard only
    a=pf.load(src); r,pal=pf.finish('frost3',a)
    pf.ANCHORS=full
    Image.fromarray((r*255).round().astype(np.uint8)).save(out)
    print('in',pf.stats(a),'\nout',pf.stats(r),'\npalette',len(pal))
