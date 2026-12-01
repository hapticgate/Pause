"""Ember v2 story loop "Forge City: Anvil" -> placement data, from the plan's own geometry (class.png: sketch.py rendered with
classmap.json). Nothing random.
  mask.txt  64 x 292 cells of 14 texels: W lava (river, lakes, slag), O open ash flat, B built, C everything else (basalt, bench, ring wall)
  ctx.txt   the same grid, one hex digit a cell (GroundMask.WithContext): 1 Flat + 8 Plain on the ash flats, 2 Rocky on basalt / works, 4 Shore beside lava
  discs     keep-out discs {i, kind, x, y, r} covering EVERYTHING but the four open grounds (eroded by ERODE texels): the only ground the
            game deals on is the Dead Sidings, the Parade, Forge Square and the Breakout Flats
  nofire    discs over the Dead Sidings, the Parade and Forge Square: eruptions only on the Breakout Flats (the ground that still vents)
python3 data.py   (writes mask.txt, ctx.txt, discs.json, nofire.json, guns.json beside this file; overlay.png with an art path argument)"""
import json, sys, os, collections, numpy as np
from PIL import Image
from scipy.ndimage import binary_erosion, binary_dilation
HERE=os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE+'/../../src~/story_sketch')
from build_data import cells, cover, overlay, W, H, CELL
ERODE=14
a=np.asarray(Image.open(HERE+'/class.png').convert('RGB')).astype(int)
def isc(c): return (a==np.array(c)).all(-1)
lava=isc((255,64,0)); open_=isc((255,255,0)); built=isc((255,0,255))
yy,xx=np.mgrid[0:H,0:W]
def cell(ys,xs):
    if lava[ys,xs].mean()>=.5: return 'W'
    if open_[ys,xs].mean()>=.9: return 'O'
    if built[ys,xs].mean()>=.25: return 'B'
    return 'C'
lines=cells(cell)
near_lava=binary_dilation(lava,iterations=28)
def ctx(ys,xs):
    if lava[ys,xs].mean()>=.5: return '0'
    v=0
    if open_[ys,xs].mean()>=.9: v|=1|8
    else: v|=2
    if near_lava[ys,xs].any() and not lava[ys,xs].mean()>=.5: v|=4
    return '%x'%v
ctxl=cells(ctx)
# the dealt ground: the open flats, eroded (the painting's edges wander a little from the plan's)
free=binary_erosion(open_,iterations=ERODE)
region=~free
discs=cover(region,pad=7,rmin=34,stop=.0002)
def kind(d):
    x,y=d['x'],d['y']
    if 400<y<1050 and 220<x<620: return 'foundry'
    if 250<y<1800 and x>640: return 'geoplant'
    if 1150<y<1700 and 220<x<620: return 'slag'
    if 1780<y<2580 and x>400: return 'town'
    if 2560<y<3100 and 220<x<640: return 'oldforge'
    if 2650<y<3250 and x>640: return 'kilns'
    if (y>3640 or y<300) and 300<x<600: return 'yard'
    if lava[int(y)%H,int(x)%W]: return 'mainrun'
    return 'ground'
# every named feature of the story carries its own disc too
FEATURES=[('headgate',190,340,60),('foundry',440,660,300),('slag',420,1420,220),('geoplant',780,640,110),('geoplant',780,1000,110),('geoplant',770,1110,80),
          ('town',650,2180,380),('oldforge',440,2590,60),('kilns',690,2790,70),('kilns',690,3060,70),('yard',450,3900,120),('yard',450,100,120),('roundhouse',470,3625,60),('breach',225,3400,55)]
discs=[dict(x=d['x'],y=d['y'],r=d['r'],kind=kind(d)) for d in discs]+[dict(x=float(x),y=float(y),r=float(r),kind=k) for k,x,y,r in FEATURES]
discs=[dict(i=i,kind=d['kind'],x=d['x'],y=d['y'],r=d['r']) for i,d in enumerate(discs)]
# the open grounds that are not the Breakout Flats: no eruption there (launch sites may stand)
squares=free&~((yy>3150)&(yy<3620))
nof=[dict(i=i,kind='square',x=d['x'],y=d['y'],r=d['r']) for i,d in enumerate(cover(squares,pad=40,rmin=40,stop=.0005))]
open(HERE+'/mask.txt','w').write('\n'.join(lines)+'\n')
open(HERE+'/ctx.txt','w').write('\n'.join(ctxl)+'\n')
json.dump(discs,open(HERE+'/discs.json','w'))
json.dump(nof,open(HERE+'/nofire.json','w'))
# gun ground: painted open valley floor inside the keep-outs the story gives the company's guns (a low pass's ground cannons only; nothing
# else is dealt there): the Works' Apron between the east slag run and the Main Line, the Quay Flats between the Main Run's quay and Cinder Row
# (+ 2026-11-30 low-pass audit: the yard's west apron along the river wall and its south throat, the Works' Apron's north and south ends,
# the cold Slag Terraces' benches, the Dead Sidings' west edge, the Old Forge Quarter's lane: no stretch of the loop without two guns)
GUNS=[('apron',543,1060,70),('quay',340,1760,85),('quay',350,1960,75),('quay',355,2250,75),('quay',335,2440,75),('apron',543,1130,60),('terraces',460,1315,55),('terraces',330,1400,55),('terraces',460,1400,55),('terraces',330,1485,55),('terraces',460,1485,55),('terraces',360,1572,55),('sidings',680,3900,80),('sidings',680,60,80),('yard',290,180,55),('yard',290,260,55),('throat',375,325,60),('apron',543,1000,55),('oldforge',408,3080,48)]
json.dump([dict(i=i,kind=k,x=float(x),y=float(y),r=float(r)) for i,(k,x,y,r) in enumerate(GUNS)],open(HERE+'/guns.json','w'))
print(len(discs),'discs',collections.Counter(d['kind'] for d in discs),len(nof),'nofire',collections.Counter(''.join(lines)),'free share',round(float(free.mean()),3))
if len(sys.argv)>1: overlay('ember',sys.argv[1],lines,discs,sys.argv[2] if len(sys.argv)>2 else HERE+'/overlay.png')
