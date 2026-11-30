# FROST v4 "Glacier Night" (wild): The Varr Ice Stream by moonlight. Hand-set coordinates only, no noise, no random.
import math, os, sys
from kit import *; from common import *
PLAT=(150,170,198); STREAM=(122,148,180); BLUE=(78,120,172); MOR=(58,60,72); CREV=(12,20,40); ROCK=(42,46,58); SNOWL=(178,196,220); LAKE=(60,104,160)
P=Plan(PLAT)
Y=list(range(-200,H+201,20))
sc=periodic([0,600,1100,1600,2100,2600,3100,3600],[440,420,470,500,470,430,450,470])
HWs=lambda y: 150
west=[(sc(y)-HWs(y),y) for y in Y]; east=[(sc(y)+HWs(y),y) for y in Y]
# ---- the plateau (slow ice under wind-packed snow) both sides; sastrugi down the katabatic wind (north to south)
for (x0,y0) in ((70,150),(150,300),(90,1300),(200,1450),(120,1700),(250,1800),(80,2900),(180,3050),(110,3700),(230,3850),
                (680,350),(780,520),(700,1500),(800,1650),(690,1850),(800,2000),(700,3500),(790,3700),(660,3900)):
    if os.environ.get('CLEAN_PLAN'): continue    # (the painting plan: no stroke marks the painter would copy literally)
    for j in range(3): P.line([(x0+j*14,y0+j*6),(x0+j*14+2,y0+j*6+46)],SNOWL,2)
# ---- the west tributary: joins from the north-west at the confluence
trib=spline([(-12,560),(100,700),(200,860),(sc(1100)-150,1100)])
P.poly(offset(trib,-70)+offset(trib,70)[::-1],STREAM)
# ---- the ice stream itself: fast ice down the middle of the loop
P.poly(west+east[::-1],STREAM)
# the dead lobe: at ~2800 the stream's east edge spills out east past a nunatak and dies on the plateau
lobe=spline([(sc(2760)+140,2740),(640,2800),(760,2900),(820,3060),(760,3200),(640,3180),(sc(3000)+140,3000)],True)
P.poly(lobe,BLUE)
for k in range(4): P.line(spline([(sc(2780)+150,2790+k*40),(660,2840+k*40),(740,2950+k*36),(780,3060+k*20)]),(100,140,190),1.6)
P.line(spline([(640,2800),(760,2900),(820,3060),(760,3200),(640,3180)]),MOR,6)            # its end moraine
# ---- shear margins: crevasses at 45 degrees, pointing up-glacier, in a band down each edge
for y in range(-160,H+160,34):
    if 1060<y%H<1140: continue
    x=sc(y)-HWs(y); P.line([(x+4,y),(x+34,y-30)],CREV,3)
    if not (2740<y%H<3010): x=sc(y)+HWs(y); P.line([(x-4,y),(x-34,y-30)],CREV,3)
for y in range(560,1100,34):                                            # the tributary's own margins
    p=trib[min(len(trib)-1,int((y-560)/540*len(trib)))]; P.line([(p[0]-60,p[1]),(p[0]-36,p[1]-26)],CREV,2.4)
# ---- moraines: lateral moraines merge into medial ones at the confluence; the east-most is shed with the dead lobe.
#      Interior slots: 1100-2800 three (-90,-10,+70); 2800-1100(+loop) two (-50,+40) and the east lateral (+150)
def mor(pts): P.line(spline(pts),MOR,5); P.line(spline(pts),(90,90,100),1.6)
mor([(sc(1100)-150,1100),(sc(1300)-90,1300),(sc(2000)-90,2000),(sc(2700)-90,2700),(sc(3000)-50,3000),(sc(3600)-50,3600),(sc(4096)-50,4096)])
mor([(sc(0)-50,0),(sc(600)-50,600),(sc(1000)-50,1000),(sc(1300)-10,1300),(sc(2000)-10,2000),(sc(2700)-10,2700),(sc(3000)+40,3000),(sc(3600)+40,3600),(sc(4096)+40,4096)])
mor([(sc(0)+40,0),(sc(600)+40,600),(sc(1000)+40,1000),(sc(1300)+70,1300),(sc(2000)+70,2000),(sc(2700)+70,2700),(sc(3000)+146,3000),(sc(3600)+146,3600),(sc(4096)+146,4096)])
mor([(sc(0)+146,0),(sc(1000)+146,1000),(sc(2000)+146,2000),(sc(2700)+146,2700),(660,2860),(760,2960)])
mor(offset(trib,62))
# ---- the icefall: the bed steps down; transverse crevasses and seracs, then ogives (bands bowed downstream) below it
for k in range(8):
    yy=1880+k*30; P.line([(sc(yy)-140+abs(j-7)*0,yy+28*math.sin(math.pi*j/14)) for j in range(15) for _ in [0]] if False else
                         [(sc(yy)-140+j*20,yy+26*math.sin(math.pi*j/14)) for j in range(15)],CREV,4)
if not os.environ.get('CLEAN_PLAN'):
  for (x,y) in ((400,1920),(460,1960),(520,1930),(430,2010),(500,2040),(560,1990),(380,2070),(470,2100)): P.poly(box(x,y,16,12,20),(190,206,228),(30,40,60),1)
for k in range(10):
    yy=2220+k*52; P.line([(sc(yy)-140+j*20,yy+40*math.sin(math.pi*j/14)) for j in range(15)],(100,126,160),6 if k%2==0 else 3)
# ---- nunataks: rock through the ice; a wind scoop on the north (upwind) side, a drift tail and blue ice in the lee
def nun(cx,cy,pts):
    P.poly([(cx+a,cy-46+b*.4) for a,b in pts],CREV)                                           # the scoop: a moat of wind-cut ice
    P.poly(spline([(cx-50,cy+20),(cx+50,cy+20),(cx+30,cy+170),(cx,cy+220),(cx-30,cy+170)],True),BLUE)   # blue ice, scoured in its lee
    P.poly([(cx+a,cy+b) for a,b in pts],ROCK,(20,22,30),2)
    P.line([(cx-20,cy-10),(cx+4,cy-30),(cx+24,cy-4)],(110,116,130),3)
rk=[(-50,-10),(-30,-40),(0,-50),(34,-36),(52,0),(30,34),(-10,40),(-44,26)]
nun(110,420,rk); nun(780,3120,[(a*.9,b*.9) for a,b in rk]); nun(120,2450,[(a*.7,b*.8) for a,b in rk])
# ---- the frozen melt lake on the east plateau: dark blue, a radial crack
P.poly(oval(740,1150,70,44,-10),LAKE,(40,70,120),2)
for d in (0,70,150,230,300): P.line([(740,1150),(740+60*math.cos(math.radians(d)),1150+36*math.sin(math.radians(d)))],(110,150,200),1.4)
# ---- the one human trace: an old traverse camp's radio mast, all but its top drifted over, in the lee of the north nunatak
P.poly(oval(205,560,30,12,0),SNOWL); P.line([(201,566),(205,530)],(200,80,60),3); P.line([(205,530),(221,536)],(220,90,70),2)
P.snapshot()
# ---- placement
P.line([(sc(y),y) for y in Y],(255,225,60,220),2.2,dash=(16,14))
zone(P,[(80,1250),(260,1260),(290,1700),(250,1850),(90,1840)],'piece')
zone(P,[(640,3420),(820,3420),(820,3900),(650,3920)],'piece')
for x,y,k in ((sc(1500)+30,1500,'pad'),(sc(1700)-40,1700,'pad'),(sc(3400),3400,'pad'),(720,2990,'pad'),
              (110,360,'bird'),(780,3060,'bird'),(205,560,'trace')):
    site(P,x,y,k)
arrow(P,60,900,90,100,(255,255,255),3); P.name('WIND',60,860,15)
arrow(P,sc(700)+100,650,90,110,(150,200,255),3); P.name('ICE FLOW',sc(700)+100,620,15,(150,200,255))
for n,x,y in ((1,sc(1500)-110,1500),(2,200,900),(3,sc(1100)-120,1140),(4,sc(2000)+170,1990),(5,sc(2400)+170,2420),(6,820,2860),(7,110,420),(8,780,3120),
              (9,740,1240),(10,sc(600)-185,640),(11,120,2450),(12,205,600)):
    P.mark(n,x,y)
P.name('THE VARR',sc(1600)-4,1640,15,(255,225,60),90); P.name('PLATEAU',170,2050,17); P.name('PLATEAU',740,2400,17); P.name('DEAD LOBE',720,3240,14)
leg=[(1,'The Varr ice stream.','A river of fast ice down the middle of the loop, flowing south (down the page) to a sea off the loop. Smooth between its moraines: the flight lane.'),
(2,'The west tributary.','A smaller glacier joining from the north-west.'),
(3,'The confluence.','Where they meet, their lateral moraines merge into a new medial moraine: one more dark stripe down the stream.'),
(4,'The icefall.','The bed steps down: transverse crevasses and toppled seracs across the whole stream.'),
(5,'Ogives.','Below the icefall, light and dark bands bowed downstream: one pair per year of flow.'),
(6,'The dead lobe.','The stream\'s east edge spills out past a nunatak and stagnates on the plateau: blue ice, an end moraine. The east-most moraine leaves with it (so the loop closes with the same stripes it began with).'),
(7,'North nunatak.','Rock through the ice. A wind-cut scoop on its north side, blue ice scoured in its lee.'),
(8,'East nunatak.','Holds back the dead lobe.'),
(9,'The frozen melt lake.','Last summer\'s pond on the slow ice, frozen dark blue, cracked.'),
(10,'Shear margins.','Where the fast ice tears past the slow: crevasses at 45 degrees, pointing up-glacier, down both edges.'),
(11,'West nunatak.','A small one; its lee is blue ice.'),
(12,'The buried mast.','The one human trace: the top of an old traverse camp\'s radio mast, all but drifted over in the lee of the north nunatak; a rag of flag.'),
(None,'Flight lane',((255,225,60),'the stream between its moraines.')),(None,'Ground',(PLAT,'plateau snow;')),(None,'',(STREAM,'stream ice;')),(None,'',(BLUE,'blue ice;')),(None,'',(MOR,'moraine;')),(None,'',(CREV,'crevasse / scoop.')),
KEY]
notes=['Night: moonlight from the north-west, long blue shadows on the south-east of every serac and ridge. No aurora tint on the ground (Frost\'s own palette). No water anywhere: no whales, orcas, narwhals, seals or bears (FrostProps already keeps wet kinds off v4).','Converts v4 from the 448 x 896 repeated tile to one 896 x 4096 loop.']
P.save(sys.argv[1],'FROST v4  Glacier Night: the Varr Ice Stream  -  wild layout sketch v1','Top-down plan of the 896 x 4096 loop at GroundZoom .49 (tile .98). An ice sheet with one ice stream through it, by moonlight. Katabatic wind and ice flow both run south.',leg,notes,cut=200)
