"""Desert v2 "The Gorge of Ammar": the placement data from the plan's own geometry (nothing random).
  class.png   the plan rendered in class colours (sketch.py with CLASSMAP=classmap.json): blue = soft sand (the wash, the Sand Reach, the
              sand ramp), yellow = the reservoir's crust, green = the gorge floor's benches, magenta = everything painted (walls, rims, plateaus,
              ruins, temple, dam, tombs, quarries, the spring, the gravel of the old loop)
  -> mask.txt (64 x 292 cells of 14 texels): W sand (dust devils, worms), O crust (mirage glints), B bench (sites), C blocked
  -> ctx.txt  (same grid, one hex digit): 1 Flat under the placed camp, caravan and station (on the rim ledge, RIM), 2 Rocky under the dig (PROPS);
              nothing else (no shore, no open dunes). The talus at both walls' feet is C (TALUS_W / TALUS_E).
python3 data.py <out dir>      (writes mask.txt, ctx.txt, and an overlay of both on the plan)"""
import sys, os, numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); sys.path.insert(0,HERE+'/../../src~/story_sketch')
from geom import xl, xr, wc, hw
W,H,CELL,ROWS,COLS=896,4096,14,292,64
SAND,CRUST,BENCH=(0,0,255),(255,255,0),(0,255,0)
# the painting may sit a few texels off the plan: everything painted grows by this much over the free ground round it
GROW=6
def zone(x0f, x1f, y0, y1):
    """texels between x0f(y) and x1f(y), rows y0..y1 (bool H x W)"""
    m=np.zeros((H,W),bool)
    for y in range(y0,y1):
        a,b=int(round(x0f(y%H))),int(round(x1f(y%H))); m[y%H,max(0,a):min(W,b)]=True
    return m
# ---- the TALUS: the scree and fallen blocks at each wall's foot (wider in the painting than the plan's thin strip) is no ground to
# build on: the floor within this many texels of a wall's foot is blocked (C) like the walls themselves
TALUS_W,TALUS_E=45,50
# ---- the story's live props, each PLACED where its people are (DesertAlive.cs: alive.json "props"; the game deals none at random).
# kind, centre x, y (tile texels), in the story's places and never strung down one side (user, 2026-12-01: "all 4 props are next to each
# other in a line doesnt make sense ... get rid of the balloons, the mines can be on the right side, the houses can be on the cliff"):
# the nomads by the spring on the west floor, the company's mine at the east cliff foot (the Quarries' seam), its housing up on the east
# rim. Each footprint clears the next by 24 texels or more, no keep-outs overlap (DesertPropsTest), and no three of the props and the
# launch sites within a view stand in a near-straight line (every triangle 40+ texels high: BackdropStoryLoopTest.DesertSpread):
PROPS=[('caravan',372,2440),     # the nomads' camels, couched beside the Weeping Wall's pool, between it and the plunge pools
       ('camp',338,2580),        # their tents on the bench just south of the pool, in the tomb wall's shade
       ('dig',550,2620),         # the company's mine: its trench grid works the seam at the foot of the east cliff, the Quarries' mouth
       ('station',830,2975)]     # the company's housing, perched on the east rim's flat caprock above the flood line, by its haul road's top
# (a NEAR kind stands NORTH of its host and close -- the caravan of the camp: DesertPropsTest's hosts rule -- so flying up the host is up first)
# the RIM LEDGE: the flat caprock on the east plateau the housing stands on (no yardang, no slab in it); free ground (B) in the mask so its
# whole footprint is on ground that holds it -- texels x0, x1, y0, y1
RIM=(752,896,2912,3031)
FLAT={'camp','caravan','station'}         # (DesertPropsTuning: these stand on Flat, the dig on Rocky)
# each kind's opaque footprint (texels from its centre: x0, x1, y0, y1) at the story's drawn size (DesertPropsTuning.StoryScale .8);
# measured from the props atlas by alive.py (footprints()), kept here so the plots below need no atlas
FOOT={'camp':(-41,36,-30,25),'caravan':(-44,38,-48,41),'dig':(-70,62,-52,43),'station':(-71,62,-52,43)}   # (the pixel-restyled sprites, build_r1.PIXEL)
def build():
    a=np.asarray(Image.open(HERE+'/class.png').convert('RGB'))
    sand=(a==SAND).all(-1); crust=(a==CRUST).all(-1); bench=(a==BENCH).all(-1)
    painted=~(sand|crust|bench)
    # the whole lower town (its streets and the gaps between its rows are ruins, not free ground) and the dam's rubble fan
    painted|=zone(lambda y:xl(y)-2, lambda y:wc(y)-hw(y)-2, 1150, 2200)
    painted|=zone(lambda y:380, lambda y:570, 1060, 1270)
    # the talus along both walls' feet, the whole loop round
    painted|=zone(lambda y:0, lambda y:xl(y)+TALUS_W, 0, H)|zone(lambda y:xr(y)-TALUS_E, lambda y:W, 0, H)
    big=np.pad(painted,((GROW,GROW),(0,0)),mode='wrap')
    painted=binary_dilation(big,iterations=GROW)[GROW:-GROW]
    sand&=~painted; crust&=~painted; bench&=~painted
    x0,x1,y0,y1=RIM; painted[y0:y1,x0:x1]=False; sand[y0:y1,x0:x1]=crust[y0:y1,x0:x1]=False; bench[y0:y1,x0:x1]=True   # the rim ledge
    lines=[]; ctx=[]
    # the ctx plots: each placed prop's own footprint (Flat, the dig Rocky), so the game's context rule reads its ground
    flat=np.zeros((H,W),bool); rocky=np.zeros((H,W),bool)
    for k,x,y in PROPS:
        x0,x1,y0,y1=FOOT[k]; (flat if k in FLAT else rocky)[y+y0:y+y1,x+x0:x+x1]=True
    for r in range(ROWS):
        row=''; crow=''
        for c in range(COLS):
            ys=slice(r*CELL,min(H,(r+1)*CELL)); xs=slice(c*CELL,(c+1)*CELL)
            n=painted[ys,xs].size
            if painted[ys,xs].mean()>=.2: ch='C'
            else:
                k=[sand[ys,xs].sum(),crust[ys,xs].sum(),bench[ys,xs].sum()]; ch='WOB'[int(np.argmax(k))]
            row+=ch
            f=0
            if ch!='C':
                if flat[ys,xs].mean()>.5: f|=1
                if rocky[ys,xs].mean()>.5: f|=2
            crow+='%x'%f
        lines.append(row); ctx.append(crow)
    return lines, ctx
def overlay(lines, ctx, out):
    im=np.asarray(Image.open(HERE+'/plan.png').convert('RGB')).astype(float)
    tint={'W':(40,90,255),'O':(255,230,40),'B':(40,220,60),'C':(255,40,200)}
    for r,(row,crow) in enumerate(zip(lines,ctx)):
        for c,ch in enumerate(row):
            s=im[r*CELL:(r+1)*CELL,c*CELL:(c+1)*CELL]; t=np.array(tint[ch]); k=.45 if ch!='C' else .25
            if crow[c]!='0': t=np.array((255,120,0) if crow[c]=='1' else (120,60,0)); k=.6
            im[r*CELL:(r+1)*CELL,c*CELL:(c+1)*CELL]=s*(1-k)+t*k
    im=Image.fromarray(im.astype(np.uint8)); h=H//2
    o=Image.new('RGB',(W*2+8,h)); o.paste(im.crop((0,0,W,h)),(0,0)); o.paste(im.crop((0,h,W,H)),(W+8,0)); o.save(out)
if __name__=='__main__':
    out=sys.argv[1] if len(sys.argv)>1 else HERE
    lines,ctx=build()
    open(out+'/mask.txt','w').write('\n'.join(lines)+'\n'); open(out+'/ctx.txt','w').write('\n'.join(ctx)+'\n')
    s=''.join(lines); n=len(s)
    print({k:round(s.count(k)/n,3) for k in 'WOBC'}, 'flat',round(''.join(ctx).count('1')/n,4),'rocky',round(''.join(ctx).count('2')/n,4))
    overlay(lines,ctx,(sys.argv[2] if len(sys.argv)>2 else out+'/mask_overlay.png'))
