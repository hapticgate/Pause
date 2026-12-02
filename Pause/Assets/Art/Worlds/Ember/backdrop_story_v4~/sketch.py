"""Ember v4 "Cracked Crust" (wild redo): The Spreading Lake -- the layout sketch of the 896 x 4096 loop, every shape hand-placed from the
story (no noise, no random). A cooling lava lake split by ONE rift: new crust is born at the rift and drifts away from it on both sides,
growing older, thicker, darker and more broken the further it gets; two transform faults offset the rift; the old crust crumples against
the shores.   python3 sketch.py <out layout png>   (CLEAN_PLAN=<png> writes the bare plan)"""
import math, sys, os
sys.path.insert(0, os.environ.get('KIT', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src~', 'story_sketch')))
from kit import *
OLD=(46,42,42); BENCH=(78,70,62); BENCH_D=(56,50,46); RIDGE=(92,84,76); RIDGE_D=(34,30,30); JOINT=(26,22,22)
SEAM=[(255,226,120),(255,170,60),(236,104,36),(176,60,30),(120,40,28),(78,34,28),(50,34,32),(36,30,30)]
PLATE=[(104,48,34),(90,50,38),(78,52,44),(70,56,52),(66,60,58),(62,58,56),(58,56,54),(56,54,52)]
P=Plan(OLD)
def band(pts,w,col):
    a=offset(pts,w/2); b=offset(pts,-w/2); P.poly(a+b[::-1],col)
# the rift: segment A (x ~640) from the 2700 transform north through the seam to the 1300 transform, segment B (x ~540) between them
TA,TB=1300,2700
def rx(y):
    y=y%H
    if TA<=y<TB: return 540+9*math.sin(2*math.pi*(y-TA)/700)
    return 640+9*math.sin(2*math.pi*((y-TB)%H)/700)
SEGS=[(TB,TA+H),(TA,TB)]                                     # (y0,y1) of each rift segment, y1>y0 (A wraps through the seam)
D=[0,9,22,40,64,96,138,190,254,330,420,520]                    # the crust's age lines: distance from the rift (wider = older)
CR=[0,26,34,46,62,84,112,150,196,250,320,400]                  # the cross-crack spacing on each age band
# ---- the crust, band by band out from the rift ---------------------------------------------------------------------------------------
for (y0,y1) in SEGS:
    for side in (-1,1):
        for k in range(len(D)-1,0,-1):
            s=CR[k]; off=(s//2 if (k%2) else 0)+(37*k)%s
            ys=[y0]+list(range(y0+off,y1,s))+[y1]
            for j,(ya,yb) in enumerate(zip(ys,ys[1:])):           # each plate its own slab: a slightly different tone, lit on its upper-left lip
                far=[(rx(y)+side*D[k],y) for y in range(ya,yb+1,6)]; near=[(rx(y)+side*D[k-1],y) for y in range(ya,yb+1,6)]
                base=PLATE[min(k-1,7)]; t=[0,10,-8,5,-4][(j*3+k*2)%5]
                P.poly(far+near[::-1],tuple(max(0,c+t) for c in base))
                P.line([(x+side*-2,y+2) for x,y in near[:4]],tuple(min(255,c+26) for c in base),1.2)
            far=[(rx(y)+side*D[k],y) for y in range(y0,y1+1,10)]
            if k>=5: P.line([(x+1,y+1) for x,y in far],JOINT,3.4)
            P.line(far,SEAM[min(k,7)],2.6 if k<4 else 1.6)       # the seam at the band's outer edge (a crack that opened when it was young)
            for yy in ys[1:-1]:                                   # the cross-cracks: the band broken into plates, staggered like brickwork
                xa=rx(yy)+side*D[k-1]; xb=rx(yy)+side*D[k]
                if k>=5: P.line([(xa,yy+1),((xa+xb)/2,yy+side*3+1),(xb,yy+(k%3))],JOINT,3)
                P.line([(xa,yy),((xa+xb)/2,yy+side*3),(xb,yy+(k%3)-1)],SEAM[min(k+1,7)],2 if k<4 else 1.4)
            if k>=8:                                              # the oldest plates: cooling joints (a polygon net) on their surface
                for yy in range(y0+off+s//4,y1,s):
                    xa=rx(yy)+side*D[k-1]; xb=rx(yy)+side*D[k]; xm=(xa+xb)/2
                    P.line([(xa+side*8,yy+s*.25),(xm,yy+s*.32),(xb-side*8,yy+s*.22)],JOINT,1.4)
                    P.line([(xm,yy+s*.32),(xm+side*6,yy+s*.62)],JOINT,1.4)
    seg=[(rx(y),y) for y in range(y0,y1+1,8)]
    band(seg,10,SEAM[1]); band(seg,4,SEAM[0])                    # the rift: an open glowing seam where the new crust wells up
# ---- the two transform faults: active (glowing) between the rift ends, a fossil scar beyond them -------------------------------------
for ty in (TA,TB):
    P.line([(110,ty),(870,ty)],RIDGE_D,7); P.line([(110,ty-3),(870,ty-3)],(70,62,58),1.6)
    P.line([(540,ty),(640,ty)],SEAM[1],8); P.line([(540,ty),(640,ty)],SEAM[0],3)
# ---- the two spatter cones on the rift (the lava fountains) ---------------------------------------------------------------------
for (x,y) in ((rx(3420),3420),(rx(2010),2010)):
    P.circle(x+4,y+6,24,(20,14,14,140)); P.circle(x,y,22,(70,40,32),(30,20,18),1.4); P.circle(x,y,9,SEAM[1]); P.circle(x,y,4,SEAM[0])
# ---- tumuli: domes pushed up on the old crust, each split along its crest ---------------------------------------------------------
for (x,y,r) in ((300,620,26),(250,980,20),(380,1980,22),(260,2240,30),(330,3120,24),(230,3560,20),(760,2050,18),(800,3700,16)):
    P.circle(x+5,y+6,r,(16,12,12,140)); P.circle(x,y,r,(70,64,60),(28,24,24),1.4); P.circle(x-r*.3,y-r*.3,r*.45,(92,86,80))
    P.line([(x-r*.7,y-r*.2),(x+r*.7,y+r*.2)],SEAM[4],2)
# ---- the west shore: the bench of old solid rock, its high-lava marks, the pressure ridges at its foot ----------------------------
shore=periodic([0,600,1300,1800,2400,3000,3500],[160,176,150,168,182,156,172])
SP=[(shore(y),y) for y in range(-120,H+121,20)]
P.poly([(-20,y) for x,y in SP][::-1]+SP,BENCH)
for d,c in ((-14,BENCH_D),(-34,(96,88,78)),(-56,BENCH_D)): P.line(offset(SP,d),c,2.2)        # the high-lava marks: old lake levels on the bench
for d in (8,18,28):                                                                           # pressure ridges: the old crust crumpling against the shore
    pts=offset(SP,-d); P.line(pts,RIDGE,4.2); P.line([(x+2,y+2) for x,y in pts],RIDGE_D,2)
eshore=periodic([0,900,1800,2600,3400],[826,814,830,818,822])
EP=[(eshore(y),y) for y in range(-120,H+121,20)]
P.poly(EP+[(916,H+120),(916,-120)],BENCH)
for d in (8,18): pts=offset(EP,d); P.line(pts,RIDGE,4.2); P.line([(x-2,y+2) for x,y in pts],RIDGE_D,2)
# ---- the one human trace: a seismic probe on the west bench, its beacon ------------------------------------------------------------
P.poly(box(122,2330,14,14,20),(140,130,110),(30,26,22),1.2); P.circle(122,2322,3.5,(255,90,60))
P.line([(110,2342),(122,2330),(134,2344)],(150,140,120),1.2)
P.snapshot()
# ---- annotations ---------------------------------------------------------------------------------------------------------------
for x in (299,597): P.line([(x,0),(x,H)],(255,225,60,120),1.4,dash=(16,14))
def site(x,y): P.circle(x,y,36,None,(255,120,90,220),1.4); P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],(255,120,90),(0,0,0),1)
for x,y in ((300,380),(280,1700),(300,2900),(260,3850)): site(x,y)
def life(x,y,t,r=30): P.circle(x,y,r,(120,255,170,30),(120,255,170),1.4); P.name(t,x,y,13,(170,255,200))
life(rx(3420),3420,'FOUNTAIN',36); life(rx(2010),2010,'FOUNTAIN',36); life(122,2330,'BEACON',20); life(590,TA,'HAZE + SPARKS',30); life(590,TB,'HAZE + SPARKS',30)
life(rx(700),700,'GLOW PULSE + GAS',44); life(rx(2400),2400,'GLOW PULSE + GAS',44)
for n,x,y in ((1,rx(600)+40,600),(2,rx(2010)+40,2010),(3,590,TA-30),(4,300,TA+26),(5,470,820),(6,190,1500),(7,110,2390),(8,260,2240),(9,800,1000),(10,rx(3420)+40,3420)):
    P.mark(n,x,y)
P.name('THE RIFT',rx(3000)+30,3000,15,(255,235,170),90); P.name('OLD CRUST',340,3350,18); P.name('WEST BENCH',100,700,14,(255,255,255),90)
leg=[(1,'The Rift.','One fissure the whole loop: an open seam where lava wells up and freezes into new crust, glowing yellow-white at its core. Everything else on the lake was made here.'),
(2,'The spatter cones.','Two small cones built on the rift where gas pushes up hardest; they fountain lava now and then (one in each rift segment).'),
(3,'The transform faults.','Two straight faults (at 1300 and 2700) offset the rift sideways by 100 texels; between the rift ends they glow and grind, beyond them they are dead fossil scars straight across the old crust. The age bands on either side of a scar do not line up: the offset shows.'),
(4,'The age bands.','The crust spreads away from the rift on both sides like a conveyor. Each band is older, thicker, darker and wider than the last: narrow bright strips by the rift, then wider plates with dimming seams, then big black plates whose seams have gone cold. The cross-cracks break each band into plates, staggered like brickwork, longer the older they are.'),
(5,'Cooling joints.','On the oldest plates (the lane, the far west) the surface has shrunk into a polygon net of fine dark joints: no glow left.'),
(6,'The pressure ridges.','Where the old crust is pushed against the shores it crumples into ridges parallel to the shore (west and, under the rail, east).'),
(7,'The west bench and its high-lava marks.','The lake shore of old solid rock; its stripes are the lake\'s former levels, left as it drained down. The one human trace: a seismic probe on the bench, its red beacon blinking.'),
(8,'Tumuli.','Eight domes of crust pushed up by lava underneath, each split along its crest. Only on the old crust.'),
(9,'The east side.','The same bands mirrored east of the rift: young near it, old against the east shore under the rail.'),
(10,'The north cone.','The larger spatter cone on rift segment A.'),
(None,'New crust',(SEAM[2],'young plates by the rift, dull red seams.')),
(None,'Old crust',(OLD,'cold black-grey plates, polygon joints.')),
(None,'Flight lane',((255,225,60),'the middle third (dashed): mostly old cold plates; the rift crosses it only in segment B.')),
(None,'Launch sites',((255,120,90),'on the broad old plates, clear of the rift, cones, faults and tumuli.')),
(None,'Life sites',((120,255,170),'where the alive pass lives (reasons in the story\'s placement table).'))]
notes=['Natural logic: one rift, one direction of spreading, one age gradient. Nothing glows that is not young or on a fault; no crack goes anywhere a spreading crust would not break.',
       'No pipes, derricks, towers or domes (the old tile\'s machinery is gone); the lake is wild but for the one probe.',
       'Light from the upper left. The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'EMBER v4  Cracked Crust: the Spreading Lake  -  layout sketch v1',
       'Top-down plan of the whole 896 x 4096 loop (the old v4 tile was a short 896 x 1792 one). A plan, not the art.',leg,notes,lanecol=(255,180,90))
