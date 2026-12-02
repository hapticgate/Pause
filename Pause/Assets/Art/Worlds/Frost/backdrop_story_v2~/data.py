import json, numpy as np, sys
from build_data import *
from scipy.ndimage import binary_erosion, binary_dilation, distance_transform_edt as edt
lab=load('frost',['pack','fast','water','snow','beach','rock','shelf'])
yy,xx=np.mgrid[0:H,0:W]
built=(lab=='built')
# FLAT PLOTS (mask O): where a dealt piece or a launch pad may stand. Hand-set from the story, read off the painted loop: the fast ice
# between the shore and the ship channel (clear of the ice road, the fjord camp, the calved bergs), the north snowfield, the snow
# behind the south beach. Never the town's slope, the quays, the beaches, the cliffs, the shelf, the pack.
clear=edt(~binary_dilation(built|(lab=='rock')|(lab=='shelf')|(lab=='beach')|(lab=='water')|(lab=='pack'),iterations=1))
fastp=(lab=='fast')&(clear>26)&(xx>300)&(xx<700)
# (the snow ashore is not offered: the painted hamlet, the works behind the south beach, the firs and the cliff tops leave no flat field there)
# STORY ZONES (2026-11-30, the user: props placed in a story-driven way, not thrown down): the plots are only the fast ice where the story has
# people at work -- along THE ICE ROAD from the old hamlet over the fast ice to the harbour's north point (rows 640 - 2100: the convoy's road,
# its relay masts, its depots, the pads beside it) and THE HARBOUR APPROACH outside the south mole, off the lighthouse and the radar post
# (rows 2560 - 3150: the town's ice-fishers' ground). The fast ice off the glacier (north of the hamlet) and off the dead whaling beach and the
# ice shelf (south of the headland) is the quiet coast: nothing is dealt there (story.md, "Placement").
story=((yy>=640)&(yy<=2100))|((yy>=2560)&(yy<=3150))
openp=fastp&story
water=(lab=='water')
# what the painter put in the water beyond the plan (a second ship in the channel, a plate of ice, a jetty's end): read off the painted loop itself --
# a water cell that is not dark navy water is painted over, and so is every cell round it
art=np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(float)/255 if len(sys.argv)>1 else None
notwater=np.zeros((H,W),bool)
if art is not None:
    v=art.max(-1); r,g,b=art[...,0],art[...,1],art[...,2]
    notwater=(v>.62)|(r>b+.04)
def cell(ys,xs):
    if water[ys,xs].mean()>=.98: return 'B' if notwater[ys,xs].mean()>.22 else 'W'
    if openp[ys,xs].mean()>=.98: return 'O'
    if built[ys,xs].mean()>=.12: return 'B'
    return 'C'
lines=cells(cell)
g=np.array([list(l) for l in lines]); wb=(g=='B')
ship=np.zeros_like(wb)
for r in range(ROWS):
    for c in range(COLS):
        if g[r,c]=='B' and water[r*CELL:(r+1)*CELL,c*CELL:(c+1)*CELL].mean()>=.98: ship[r,c]=True
near=binary_dilation(ship,iterations=1)
near|=np.roll(ship,1,0)|np.roll(ship,-1,0)
g[near&(g=='W')]='B'
lines=[''.join(r) for r in g]
open('frost_mask.txt','w').write('\n'.join(lines)+'\n')
import collections; print(collections.Counter(''.join(lines)))
if len(sys.argv)>1: overlay('frost',sys.argv[1],lines,[],'frost_overlay.png')
