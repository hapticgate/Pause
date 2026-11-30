"""Desert v1 "Day Dunes" (wild redo, shared by v4 "Night Dunes"): The Erg Edge -- the layout sketch of the 896 x 4096 loop, every shape
hand-placed from the story (no noise, no random). The west edge of a sand sea: a bare gravel plain (serir) on the west, one black rock knoll
with a train of barchans running downwind of it, then the dune sea, its ridges lying across one wind (from the west), crescent-chained
near its edge and straighter and bigger further in.   python3 sketch.py <out layout png>   (CLEAN_PLAN=<png> writes the bare plan)"""
import math, sys, os
sys.path.insert(0, os.environ.get('KIT', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src~', 'story_sketch')))
from kit import *
SAND=(206,166,114); STOSS=(226,190,138); CREST=(244,214,166); SLIP=(150,112,74); FLAT=(214,180,132)
SERIR=(152,126,98); PEBBLE=(118,96,76); ROCK=(70,56,48); ROCK_L=(110,90,74); CLAY=(222,208,180); CRACK=(176,160,132)
WADI=(176,152,118); BONE=(232,224,204); CAIRN=(96,80,66)
P=Plan(SAND)
_erg=periodic([0,600,1300,1900,2500,2900,3300,3800],[250,236,262,240,330,470,320,246])
# v2 (the audit: "ruler-straight gravel edge"): the sand sea's west edge wanders in lobes and bays at three scales, as a real erg margin
def erg(y): return _erg(y)+16*math.sin(2*math.pi*6*y/H+.7)+8*math.sin(2*math.pi*15*y/H+2.1)+4*math.sin(2*math.pi*37*y/H+.3)
EP=[(erg(y),y) for y in range(-120,H+121,16)]
# ---- the serir: the bare gravel plain west of the sand sea (the wind has stripped it to pebbles) -------------------------------
P.poly([(-20,y) for x,y in EP][::-1]+EP,SERIR)
for y in range(-100,H+100,22):
    for x in range(10+(11 if (y//22)%2 else 0),int(erg(y))-14,22): P.circle(x+(x*7+y)%5-2,y,1.6,PEBBLE)
# the wadi: a dry stream bed off the west hills, east across the serir, dammed by the dunes; its last floods pond into a clay pan
wadi=spline([(-20,1380),(60,1400),(140,1430),(210,1440),(262,1452)])
P.line(wadi,(130,108,86),12); P.line(wadi,WADI,8)
# ---- the dune sea: ridges ACROSS the wind (crests north-south), crescent-chained near the edge, straighter and bigger further east ---
# each (x0, crescent depth, crescent count over the loop): the crest bulges WEST (upwind) between cusps whose horns point EAST (downwind)
# each (x0, crescent depth, crescent count over the loop, gaps): the crest bulges WEST (upwind) between cusps whose horns point EAST
# (downwind); a ridge breaks where it ends and its neighbour takes over (the gaps, y ranges): dune fields join and fork, never stripes
RID=[(320,34,14,((700,980),(2300,2560),(3420,3700))),(440,26,12,((1180,1400),(2950,3150))),(560,18,10,((380,560),(1950,2150),(3600,3760))),
     (690,12,7,((1300,1460),(3050,3260))),(820,7,5,((620,760),(2600,2760)))]
# v2 (the audit: "ruled zig-zag chevrons"): each crest a SMOOTH sinuous line -- rounded lobes (sin^2, no cusps) of uneven depth, a slow
# meander and a small fast one -- as the transverse ridges of the Namib Sand Sea in aerial photographs
def crest(x0,A,n): return [(x0-A*(.55+.45*math.sin(2*math.pi*3*y/H+x0/37))*math.sin(math.pi*n*y/H+.4*math.sin(2*math.pi*2*y/H+x0))**2
                            +10*math.sin(2*math.pi*2*y/H+x0/90)+5*math.sin(2*math.pi*9*y/H+x0/41),y) for y in range(-120,H+121,8)]
for (x0,A,n,gaps) in RID:
    keep=[(x,y) for x,y in crest(x0,A,n) if x>erg(y)+26 and not any(g0<=y%H<=g1 for g0,g1 in gaps)]
    runs=[[]]
    for p in keep:
        if runs[-1] and p[1]-runs[-1][-1][1]>8: runs.append([])
        runs[-1].append(p)
    W=40+x0*.05; Sf=14+x0*.02                                                                     # bigger ridges deeper in the erg
    for r in runs:
        if len(r)<3: continue
        m=len(r); tp=[min(1,i/12,(m-1-i)/12)**.7 for i in range(m)]                               # long tapering ends
        P.poly([(x-W*t*(.7+.3*math.sin(y/53+x0)),y) for (x,y),t in zip(r,tp)]+r[::-1],STOSS)     # the long lit windward slope (west), uneven
        P.poly(r+[(x+Sf*t*(.75+.25*math.sin(y/31+x0*2)),y+2) for (x,y),t in zip(r,tp)][::-1],SLIP) # the short steep slip face (east), uneven
        P.line(r,CREST,2.2)
# ---- the interdune flat that holds the clay pan; the clay pan itself --------------------------------------------------------------
P.poly(spline([(250,1400),(330,1380),(420,1410),(440,1470),(360,1510),(262,1490)],True),FLAT)
P.poly(spline([(272,1420),(340,1404),(410,1428),(420,1462),(350,1488),(280,1476)],True),CLAY,CRACK,1.4)
for i in range(6): P.line([(290+i*22,1418+(i%2)*6),(300+i*22,1470-(i%3)*5)],CRACK,1.2)
for j in range(3): P.line([(282,1432+j*16),(412,1436+j*16)],CRACK,1.2)
# ---- the Black Knoll, its echo dune (upwind), its sand shadow, and the barchan train downwind of it ------------------------------
K=(150,2900)
P.poly([(K[0]+30,K[1]-30),(K[0]+330,K[1]-20),(K[0]+330,K[1]+4),(K[0]+30,K[1]+34)],(196,160,112))      # the sand shadow streaming east
P.line(oval(K[0]-92,K[1],18,70,0,30,-80,80),STOSS,10); P.line(oval(K[0]-92,K[1],18,70,0,30,-80,80),SLIP,3)   # the echo dune
P.poly(oval(K[0]+6,K[1]+8,74,58),(40,30,26,130)); P.poly(oval(*K,74,58,-10),ROCK,(30,24,20),1.4)
for (a,b,r) in ((-22,-18,20),(10,-24,16),(26,6,18),(-10,16,14)): P.poly(oval(K[0]+a,K[1]+b,r,r*.7,-20),ROCK_L)
for i,(x,y,s_) in enumerate(((278,2840,.55),(330,2950,.65),(384,2860,.75),(428,2990,.85),(474,2890,.95))):
    arc=oval(x,y,26*s_,40*s_,0,24,-90,90)                                                         # the barchan's convex windward back (west)
    horns=spline([(x+30*s_,y-48*s_),(x+14*s_,y-26*s_),(x+6*s_,y),(x+14*s_,y+26*s_),(x+30*s_,y+48*s_)])   # curved horns, no ruled edges
    P.poly([(x-26*s_+(px-x)*-1,py) for px,py in arc]+horns[::-1],STOSS); P.poly(horns,SLIP)
# ---- the worm's carcass: a giant sand-worm died in a corridor between two ridges; vultures circle it ------------------------------
for i in range(12):
    t=i/11; x=600+14*math.sin(t*3); y=520+t*190; w=20-6*abs(t-.4)
    P.line([(x-w,y),(x-w*.5,y-4),(x+w*.5,y-4),(x+w,y)],BONE,3.2)
P.line([(600+14*math.sin(i/11*3),520+i/11*190) for i in range(12)],BONE,2)
# ---- the one human trace: an old caravan way along the serir, marked with stone cairns where the ground is hard -------------------
for y in range(40,H,150): x=erg(y)-56; P.circle(x+2,y+3,5,(40,30,24,120)); P.circle(x,y,4.5,CAIRN,(50,40,30),1)
P.snapshot()
# ---- annotations ---------------------------------------------------------------------------------------------------------------
for x in (299,597): P.line([(x,0),(x,H)],(255,225,60,120),1.4,dash=(16,14))
def site(x,y): P.circle(x,y,36,None,(255,120,90,220),1.4); P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],(255,120,90),(0,0,0),1)
for x,y in ((150,700),(140,2200),(150,3600),(330,1452)): site(x,y)
for pts in (spline([(330,200),(820,200),(820,1250),(330,1250)],True),spline([(360,1650),(820,1650),(820,2650),(360,2650)],True),spline([(560,3100),(820,3100),(820,4000),(400,4000)],True)):
    P.poly(pts,(120,220,255,30),(120,220,255),1.4)
def life(x,y,t,r=30):
    P.circle(x,y,r,(120,255,170,30),(120,255,170),1.4); P.name(t,x,y,14,(170,255,200))
life(640,560,'VULTURES',60); life(120,1150,'DUST DEVILS',70); life(120,3500,'DUST DEVILS',70); life(345,1446,'MIRAGE',44)
life(760,1000,'SAND STREAMERS',56); life(760,2300,'SAND STREAMERS',56); life(238,2985,'CAMP',26); life(erg(2700)-56,2700,'CARAVAN',30)
for n,x,y in ((1,110,1000),(2,K[0],K[1]-80),(3,430,2800),(4,560,2000),(5,770,1200),(6,200,1440),(7,440,1500),(8,640,610),(9,erg(1800)-56,1800)):
    P.mark(n,x,y)
P.name('WIND FROM THE WEST  >>>',280,120,16); P.name('THE SERIR',110,1900,16,(255,255,255),90); P.name('THE ERG',700,2700,18,(255,255,255),90)
leg=[(1,'The serir.','The bare gravel plain west of the sand sea: the wind has blown its sand away and left a dark pavement of pebbles. Hard ground; dust devils walk it.'),
(2,'The Black Knoll.','One low knoll of black rock out on the serir. Sand piles into an echo dune on its windward (west) side and streams away in a long sand shadow in its lee.'),
(3,'The barchan train.','Five crescent dunes marching downwind of the knoll, horns pointing east, growing as they go until they join the sand sea.'),
(4,'The dune ridges.','The sand sea: ridges lying across the one wind (crests north-south). Each has a long lit windward slope (west) and a short steep slip face in shadow (east). Near the sea\'s edge the ridges are chains of crescents; further in, where the sand is deeper, they are bigger, straighter and further apart.'),
(5,'The deep erg.','The tallest ridges, in the east, half under the rail.'),
(6,'The wadi.','A dry stream bed off hills to the west, crossing the serir to the sand sea, where the dunes have dammed it.'),
(7,'The clay pan.','Its last floods ponded against the first dune and dried: a small flat of pale cracked clay in an interdune hollow.'),
(8,'The carcass.','A giant sand-worm died in the corridor between two ridges: its long arc of ribs, half buried. The vultures\' place.'),
(9,'The cairn way and the camp.','The one human trace: a caravan route along the hard serir at the sand sea\'s edge, marked by small stone cairns; one caravan\'s camp in the Black Knoll\'s lee (the only shelter from the wind), its camels on the cairn way beside it. At night (v4) its fire is lit.'),
(None,'Sand',(SAND,'warm khaki sand; lit windward slopes, shaded slip faces.')),
(None,'Serir',(SERIR,'dark pebble plain.')),
(None,'Worm range',((120,220,255),'the open sand of the erg only (never the serir, the knoll, the clay pan or the carcass).')),
(None,'Flight lane',((255,225,60),'the middle third (dashed): the ridges near the sea\'s edge and their corridors.')),
(None,'Launch sites',((255,120,90),'on the serir and the clay pan (hard ground).')),
(None,'Life sites',((120,255,170),'where the alive pass lives (each with its reason in the story\'s placement table).'))]
notes=['Natural logic: one wind (west). Every dune faces it the same way: lit gentle slope west, dark steep face east, horns downwind. Sand is thin upwind (serir, small barchans) and deep downwind (big ridges).',
       'NIGHT DUNES (v4) shares this terrain: the same painting, graded to moonlight, with the alive pass changed for the night (see the story).',
       'No stamped huts, ribcages, rocks or debris (the old tile\'s repeated props are gone). The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'DESERT v1 / v4  Day Dunes / Night Dunes: the Erg Edge  -  layout sketch v2 (natural crests and erg margin)',
       'Top-down plan of the whole 896 x 4096 loop. A plan, not the art.',leg,notes,lanecol=(255,200,110))
