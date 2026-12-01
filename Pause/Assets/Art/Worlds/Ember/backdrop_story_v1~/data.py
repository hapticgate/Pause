"""Ember v1 story loop "Caldera Fields: Hearthwell" -> placement data, from the plan's own geometry (class.png: sketch.py rendered with
classmap.json). Nothing random.
  mask.txt  64 x 292 cells of 14 texels: W lava (river, lakes, slag), O open ash flat, B built, C everything else (basalt, bench, ring wall)
  ctx.txt   the same grid, one hex digit a cell (GroundMask.WithContext): 1 Flat + 8 Plain on the ash flats, 2 Rocky on basalt / works, 4 Shore beside lava
  discs     keep-out discs {i, kind, x, y, r} covering EVERYTHING but the three open ash flats (eroded by ERODE texels): the only ground the
            game deals on (eruptions, ash palls, launch sites) is the Ash Flats, the Bench Flats and the Fissure Field
  nofire    discs over the Ash Flats only: the story keeps eruptions off the old town's side (launch sites may stand there)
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
    if 640<y<820 and 180<x<420: return 'springs'
    if 780<y<1300 and ((x-400)**2/250**2+(y-1050)**2/240**2)<=1.05: return 'cauldron'
    if 850<y<1200 and x>620: return 'geoplant'
    if 1880<y<2180 and 280<x<660: return 'trestle'
    if 2200<y<2300 and 500<x<620: return 'bunker'
    if 2440<y<2760 and x>420: return 'foundry'
    if 3060<y<3430 and x>560: return 'quarry'
    if 3400<y<4000 and x>580: return 'starship'
    if 340<y<640 and x<400: return 'domes'
    if (y<340 or y>3560) : return 'lake'
    if lava[int(y)%H,int(x)%W]: return 'spillway'
    return 'ground'
# every named feature of the story carries its own disc too (the cover's discs sit where the painted ground is widest, not on the features)
FEATURES=[('springs',292,745,95),('cauldron',400,1050,250),('geoplant',770,1010,120),('stilts',462,1040,45),('trestle',465,2020,90),('orehauler',420,1985,70),
          ('bunker',560,2250,45),('foundry',690,2610,120),('slag',450,2660,90),('quarry',720,3250,175),('miningrig',595,3160,50),('starship',720,3800,190),
          ('domes',220,500,150),('crawler',330,240,50),
          ('domes',700,728,105)]          # (the painter set a few more domes on the Ash Flats' south edge: the old town's outskirts, kept off too)
discs=[dict(x=d['x'],y=d['y'],r=d['r'],kind=kind(d)) for d in discs]+[dict(x=float(x),y=float(y),r=float(r),kind=k) for k,x,y,r in FEATURES]
discs=[dict(i=i,kind=d['kind'],x=d['x'],y=d['y'],r=d['r']) for i,d in enumerate(discs)]
# the Ash Flats (rows 340 - 780, the right half): no eruption there
ash=free&(yy>300)&(yy<800)&(xx>400)
nof=[dict(i=i,kind='ashflats',x=d['x'],y=d['y'],r=d['r']) for i,d in enumerate(cover(ash,pad=40,rmin=40,stop=.0005))]
open(HERE+'/mask.txt','w').write('\n'.join(lines)+'\n')
open(HERE+'/ctx.txt','w').write('\n'.join(ctxl)+'\n')
json.dump(discs,open(HERE+'/discs.json','w'))
json.dump(nof,open(HERE+'/nofire.json','w'))
# gun ground (a low pass's ground cannons only; GroundCannons' first tier, EmberDirector.OnGunGround): the concession's guns on the
# open ash -- the Ash Flats by the old landing field, the Bench Flats, the Spillway's valley floor under the Bench scarp, the Fissure
# Field and the Hearthwell's furrow -- plus the Rimside Plant's yard battery and the colony ship's re-armed deck turret, so a pass never
# flies a stretch with fewer than two guns (Cinder Lake and the Cauldron leave ~6 u without ground)
GUNS=[('ashflats',600,395,70),('ashflats',520,500,100),('ashflats',540,630,75),('plant',648,905,72),('benchflats',330,1450,110),('benchflats',420,1650,120),('benchflats',300,1800,90),('valley',270,1950,75),('valley',360,2200,75),('valley',360,2380,85),('valley',350,2470,80),('valley',320,2820,90),('fissure',420,3150,130),('furrow',380,3520,100),('furrow',560,3620,55),('wreck',680,3765,75)]
json.dump([dict(i=i,kind=k,x=float(x),y=float(y),r=float(r)) for i,(k,x,y,r) in enumerate(GUNS)],open(HERE+'/guns.json','w'))
print(len(discs),'discs',collections.Counter(d['kind'] for d in discs),len(nof),'nofire',collections.Counter(''.join(lines)),'free share',round(float(free.mean()),3))
if len(sys.argv)>1: overlay('ember',sys.argv[1],lines,discs,sys.argv[2] if len(sys.argv)>2 else HERE+'/overlay.png')
