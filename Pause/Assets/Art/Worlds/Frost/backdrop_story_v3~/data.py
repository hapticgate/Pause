"""Frost v3 "Jernberg": the placement mask (mask.txt, 64 x 292 cells of 14 texels: W open water, B built / painted, O a flat plot, C the rest)
from the plan's class map (class.png, sketch.py with CLASSMAP=classmap.json) and the painted loop. Nothing random.
    python3 data.py <painted loop.png> <out mask.txt> [<overlay.png>]
THE PLOTS (O) are the story's, not every patch of snow -- the user: props "placed in a sensable story driven way not just all thrown down":
  A  the AIRSTRIP and its apron (y 3600..4096 + 0..170): the company staged the closing from its one runway -- the last convoy,
     the strip's relay mast; an elite lifts off from the strip;
  B  the open bench round the MAGAZINE (y 170..430): the old north road's staging ground by the bunkers, the road out before the bridge went;
  C  the TAILINGS' two APRONS (y 2960..3070, 3410..3520): the hardstands at the frozen tailings pond's two ends, where its roads meet it --
     the north gate, where the mill road comes in through the fence, and the south apron at the dam road -- a relay mast or the
     convoy's last stand, a launch pad, drawn up by the road. Never the pond's middle: that is thin ice over slurry the company never
     put a load on (the user's playtest, 2026-12-01: "props randomly placed into the middle of a field");
  E  the shaft's STOCKPILE YARD east of the headframe (y 1680..1830): scraped flat for the ore heaps, empty since the closing -- the one
     open ground between the bench by the magazine and the tailings, so no stretch of the loop longer than a screen is without a plot
     (a landmark in view at the dive / climb, a ground cannon's story ground down low).
The town, the works, the sidings, the pit, the mountain, the river, the fen and the spoil heaps are never plots."""
import sys, json, os, numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, distance_transform_edt as edt
HERE=os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE+'/../../src~/story_sketch')
from build_data import C, cells, overlay, W, H, CELL, ROWS, COLS
a=np.asarray(Image.open(HERE+'/class.png').convert('RGB')).astype(int)
lab=np.full((H,W),'built',dtype=object)
for n in ('snow','rock','beach','fast','water','dense','suburb','meadow','terrace','shelf'):
    lab[(a==np.array(C[n])).all(-1)]=n
# (classmap: snow = snow / the mountain's slopes / the fen; rock = rock face, pit; beach = river banks; fast = river ice; water = open water;
#  dense = spruce; suburb = willow / birch scrub; meadow = tailings; terrace = spoil heaps; shelf = the airstrip)
yy,xx=np.mgrid[0:H,0:W]
built=(lab=='built')
hard=built|(lab=='rock')|(lab=='water')|(lab=='dense')|(lab=='suburb')|(lab=='terrace')|(lab=='fast')|(lab=='beach')
clear=edt(~binary_dilation(hard,iterations=1))
def band(y0,y1): return ((yy-y0)%H)<((y1-y0)%H)
A=(band(3600,170))&(xx>300)&(xx<620)&((lab=='snow')|(lab=='shelf'))
B=(band(170,430))&(xx>290)&(xx<600)&(lab=='snow')
pond=(band(2960,3520))&(xx>330)&(xx<610)&(lab=='meadow')
Cz=pond&(band(2960,3070)|band(3410,3520))                         # the two aprons by the roads; the middle is thin ice
E=(band(1680,1830))&(xx>470)&(xx<660)&(lab=='snow')
plot=(A|B|Cz|E)&(clear>14)
# KEEP-OUT for the live life (alive.py SITES: the caribou on the tailings, every overlay): no plot within its box + KEEP texels, so no
# landmark, launch pad or elite is ever dealt on the herd (BackdropStoryLoopTest checks every overlay's lit box against the mask)
KEEP=28
try:
    import importlib.util as _iu     # (by path: story_sketch/ has its own alive.py, earlier on sys.path)
    _sp=_iu.spec_from_file_location('jernberg_alive',HERE+'/alive.py'); _al=_iu.module_from_spec(_sp); _sp.loader.exec_module(_al)
    for st in _al.SITES:
        x,y,w,h=st['x'],st['y'],st['w']/_al.fx.S,st['h']/_al.fx.S
        dy=np.abs(yy-y); dy=np.minimum(dy,H-dy)
        plot&=~((np.abs(xx-x)<=w/2+KEEP)&(dy<=h/2+KEEP))
except ImportError: pass
water=(lab=='water')
art=np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(float)/255 if len(sys.argv)>1 else None
painted=np.zeros((H,W),bool)
if art is not None:
    # what the painter put on a plot beyond the plan (a shed, a wagon, a dark machine): a plot cell must read as snow / ice / tailings --
    # pale and grey, no dark object in it (relative to the plots' own snow: the raw paint and the finished tile differ ~3x in value)
    v=art.max(-1); painted=(v<.6*np.median(v[plot]))
def cell(ys,xs):
    if water[ys,xs].mean()>=.6: return 'W'
    # (the stockpile yard E is painted with a few willow tufts over its scraped ground: a piece's own snow slab covers a tuft)
    if plot[ys,xs].mean()>=.98 and painted[ys,xs].mean()<(.14 if E[ys,xs].any() else .04): return 'O'
    if built[ys,xs].mean()>=.12: return 'B'
    return 'C'
lines=cells(cell)
# ... and a plot has no pinholes: a C cell inside the plot ground (its texels all plot ground, so off every keep-out) with O on 3 or 4 sides
# (or on two opposite sides) is a lone dark tuft or one cell the finish's palette tipped under the painted threshold; it would put a hole under a dealt piece's centre
# (BackdropStoryLoopTest: every landmark stands with its centre on a plot). Filled when its own painted share stays small (< .25).
def _fill(lines):
    g=np.array([list(l) for l in lines]); R,Cn=g.shape; ch=0
    for _ in range(3):
        o=(g=='O'); n=np.zeros_like(o,int)
        n[1:]+=o[:-1]; n[:-1]+=o[1:]; n[:,1:]+=o[:,:-1]; n[:,:-1]+=o[:,1:]
        ud=np.zeros_like(o); lr=np.zeros_like(o); ud[1:-1]=o[:-2]&o[2:]; lr[:,1:-1]=o[:,:-2]&o[:,2:]    # (or O on two opposite sides: a one-cell gap)
        for r,c in zip(*np.nonzero((g=='C')&((n>=3)|ud|lr))):
            ys=slice(int(r*H/R),int((r+1)*H/R)); xs=slice(int(c*W/Cn),int((c+1)*W/Cn))
            if plot[ys,xs].all() and painted[ys,xs].mean()<.25: g[r,c]='O'; ch+=1
    print('pinholes filled',ch); return [''.join(r) for r in g]
lines=_fill(lines)
# one plot is one patch of open ground, not a sprinkle: O cells in pieces smaller than MINPLOT cells (the gaps the painted scrub, the hangar
# and the tanks leave on the apron) go back to C, so a dealt piece always stands in a real clearing
from scipy.ndimage import label as _label
MINPLOT=12
g=np.array([list(l) for l in lines]); g2=np.concatenate([g,g]); lab2,n=_label(g2=='O')
sizes=np.bincount(lab2.ravel()); keep=(sizes>=MINPLOT); keep[0]=False
k=keep[lab2]; k=k[:len(g)]|k[len(g):]
g[(g=='O')&~k]='C'
lines=[''.join(r) for r in g]
out=sys.argv[2] if len(sys.argv)>2 else HERE+'/mask.txt'
open(out,'w').write('\n'.join(lines)+'\n')
import collections; print(collections.Counter(''.join(lines)))
if len(sys.argv)>3: overlay('frost',sys.argv[1],lines,[],sys.argv[3])
