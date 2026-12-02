# TIDE v1 "Open Sea" (wild): The Hollin Bank. Hand-set coordinates only, no noise, no random.  NIGHT=1 draws the v4 night plan.
import math, sys, os
from kit import *; from common import *
NIGHT=os.environ.get('NIGHT')=='1'
DEEP=(6,24,30); SLOPE=(14,48,50); SHELF=(28,82,74); SHOAL=(56,126,104); SAND=(150,156,116); FOAM=(236,244,240); CREST=(58,118,112) if not __import__('os').environ.get('CLEAN_PLAN') else (58,118,112,70); WEED=(150,130,70)
P=Plan(DEEP)
Y=list(range(-200,H+201,20))
# the shelf edge: the 40-fathom line. West of it the shelf, east the deep. The Hollin Bank is a spur of the shelf that runs out
# to the east in the middle of the loop, with a reef on its tip.
ex=periodic([0,400,800,1150,1450,1700,1880,2050,2250,2500,2800,3150,3500,3800],[300,320,290,300,340,470,590,600,500,360,290,270,320,310])
P.poly([(-12,-200)]+[(ex(y)+46,y) for y in Y]+[(-12,H+200)],SLOPE)
P.poly([(-12,-200)]+[(ex(y),y) for y in Y]+[(-12,H+200)],SHELF)
# the canyon: a notch the old river cut into the shelf; deep water runs right in to its head
can=spline([(ex(700)+46,700),(220,770),(130,820),(150,850),(230,850),(ex(900)+46,900)],True)
P.poly(can,SLOPE); P.poly(spline([(ex(730)+20,735),(220,800),(160,826),(230,830),(ex(870)+20,862)],True),DEEP)
# the bank top: shoaling toward the reef
P.poly(spline([(330,1600),(450,1700),(560,1860),(590,1960),(520,2120),(400,2240),(320,2160),(300,1900)],True),SHOAL)
# the Sandbank: a long shoal on the shelf, its south face steep (breakers), sand waves square to the swell on its back
sb=spline([(90,3120),(200,3020),(270,3080),(260,3300),(210,3480),(120,3560),(80,3400)],True)
P.poly(sb,SHOAL); P.poly(spline([(120,3180),(200,3100),(240,3160),(220,3330),(170,3440),(120,3460),(110,3300)],True),SAND)
for k in range(6): P.line([(130+k*4,3220+k*40),(220-k*6,3200+k*40+20)],(176,180,140),1.6)
# ---- the swell: one long swell from the south-south-west, crests ~93 apart in deep water. Over the shelf the crests
#      slow and lag (bend back south and crowd together); they wrap round the bank and break only where it shoals
SP=H/44
def lag(x,y):
    e=ex(y); return 0 if x>=e else .42*(e-x)
lee=lambda x,y: (430<x<640 and 1730<y<1960)                 # the reef's lee: the crests are broken there
for k in range(44):
    y0=k*SP; pts=[]
    for x in range(-10,910,10):
        y=y0+.27*(x-448); y=y+lag(x,y)
        pts.append((x,y))
    seg=[]
    for p in pts:
        if (__import__('os').environ.get('CLEAN_PLAN') and p[0]>=ex(p[1])+30) or lee(*p) or (sb and 70<p[0]<280 and 3000<p[1]%H<3580): 
            if len(seg)>1: P.line(seg,CREST,2)
            seg=[]
        else: seg.append(p)
    if len(seg)>1: P.line(seg,CREST,2)
# diffraction behind the reef: the crests that get past re-form as arcs in its lee
for r in (60,110,160): P.line(oval(540,1990,r*1.2,r,0,a0=200,a1=340),CREST,1.6)
# ---- the reef on the bank's tip: crest, breakers on its swell-facing (south) side only, a calm lagoon behind it, kelp
reef=spline([(440,2080),(500,2060),(560,2030),(610,1990),(630,1940)])
P.poly(spline([(440,1960),(520,1900),(600,1880),(620,1940),(560,2000),(470,2040)],True),(70,146,118))      # the lagoon: pale calm water
P.line(reef,(110,120,96),12)
for d,wd in ((10,7),(20,4),(30,2.4)):
    P.line([(x+d*.25,y+d) for x,y in reef],FOAM,wd)                                                       # breakers: the sets roll in from the south
for (x,y) in ((470,1960),(500,1930),(540,1915),(580,1915)): P.poly(oval(x,y,12,6,-20),(40,80,40))         # kelp in the lee
# the Sandbank's south face breaks too
sbf=spline([(70,3380),(100,3540),(160,3570),(225,3480)])
for d,wd in ((10,6),(20,3.4)): P.line([(x+d*.25,y+d) for x,y in sbf],FOAM,wd)
# ---- the current: the slope current runs north along the shelf edge; its seam with the shelf water is a line of
#      foam, weed and slick; where it swings round the bank tip it stands up in a tide rip
sx=lambda y: ex(y)+86
seam=[(sx(y)+6*math.sin(y/90),y) for y in Y]
P.line(seam,(196,214,204),2.6,dash=(3,5)); P.line([(x+5,y+3) for x,y in seam],WEED,2,dash=(8,14))
for (x,y,d) in ((690,1760,-20),(720,1820,-10),(700,1700,-30),(740,1880,0),(670,1650,-35),(760,1940,10)):
    for j in range(3): P.line([(x-16+j*4,y+j*10),(x+16+j*4,y+j*10-6)],(150,200,190),2)                   # the rip: short steep chop
# the one human trace: an isolated-danger buoy on the reef (black and red, two balls, a white light, group of two flashes)
bx,by=570,1945
P.circle(bx,by,7,(20,20,20),(200,40,40),3); P.circle(bx,by,2.5,(255,255,255))
P.snapshot()
if NIGHT:   # the night plan: same ground, what lights up
    def glow(pts,w,a=150): P.line(pts,(80,255,210,a),w)
    glow(seam,6,120)
    for d in (10,20): glow([(x+d*.25,y+d) for x,y in reef],5,170); glow([(x+d*.25,y+d) for x,y in sbf],4,150)
    P.circle(bx,by,22,(255,255,230,90))
    for (x,y) in ((760,1300),(700,2700),(760,3500)): P.line(spline([(x,y+90),(x-10,y+40),(x,y)]),(80,255,210,120),5)
    P.poly(box(590,3700,140,30,-80),(220,230,255,40))
# ---- lane, sites, marks
lane=[(720+20*math.sin(y/400),y) for y in Y]
P.line(lane,(255,225,60,220),2.2,dash=(16,14))
# placement, from the story (see the table in the concept):
zone(P,[(ex(y)+50,y) for y in range(300,1201,50)]+[(ex(y)+190,y) for y in range(1200,299,-50)],'life')      # whales: the shelf break by the canyon
zone(P,[(ex(y)+60,y) for y in range(2500,3401,50)]+[(ex(y)+170,y) for y in range(3400,2499,-50)],'life')     # mantas: the seam water
zone(P,spline([(120,1300),(260,1280),(300,1500),(250,1620),(110,1600)],True),'piece')                        # pieces: the shelf's quiet mid-depth water
zone(P,spline([(110,2500),(240,2480),(250,2850),(120,2900)],True),'piece')
for x,y,k in ((470,1820,'pad'),(170,2990,'pad'),(330,1560,'pad'),
              (190,3260,'decal'),
              (240,800,'bird'),(330,760,'bird'),(710,1760,'bird'),(bx,by,'trace')):
    site(P,x,y,k)
arrow(P,140,1500,-75,110,(255,255,255),3); P.name('SWELL',180,1380,16)
arrow(P,ex(2700)+150,2800,-90,100,(255,210,120),3); P.name('CURRENT',ex(2700)+150,2670,15,(255,210,120))
marks=((1,ex(300)-120,300),(2,260,860),(3,520,1700),(4,540,2090),(5,540,1940),(6,720,1780),(7,sx(2900)+30,2900),(8,180,3390),(9,800,1100),(10,160,2400))
for n,x,y in marks: P.mark(n,x,y)
P.name('THE SHELF',160,2050,18); P.name('THE DEEP',790,2900,18); P.name('THE HOLLIN BANK',400,2300,16)
if not NIGHT:
    leg=[(1,'The shelf.','Shallow sea on the west: lighter jade water, sand showing through in the shallows. The swell slows here: its crests lag behind and crowd together.'),
(2,'The canyon.','A notch the old river cut into the shelf edge. Deep water runs in to its head; the current wells up there and the seabirds work it.'),
(3,'The Hollin Bank.','A spur of the shelf running out east into the deep. The swell crests wrap round it.'),
(4,'The reef.','On the bank\'s tip. The swell breaks on its south (swell-facing) side only: white water in sets. The one place the open sea foams.'),
(5,'The lagoon + the buoy.','Calm pale water and kelp in the reef\'s lee; the crests re-form as arcs behind it. The one human trace: an isolated-danger buoy on the reef, its light flashing twice.'),
(6,'The tide rip.','Where the slope current swings round the bank tip it stands up in short steep chop.'),
(7,'The current seam.','The slope current runs north along the shelf edge; its seam with the shelf water is a wavering line of foam, weed and slick.'),
(8,'The Sandbank.','A long shoal on the shelf: sand waves on its back, breakers on its south face.'),
(9,'The deep.','Dark, long, regular swell, no foam: the flight lane, the whales\' water.'),
(10,'Shelf edge.','The drop from shelf to deep: a band of mid-depth water.'),
(None,'Flight lane',((255,225,60),'the deep water east of the seam.')),(None,'Sea',(SAND,'sand;')),(None,'',(SHOAL,'shoal;')),(None,'',(SHELF,'shelf;')),(None,'',(SLOPE,'drop-off;')),(None,'',(DEEP,'deep.')),
KEY]
    notes=['No land, no settlement, one painted buoy. Tide\'s own green-black sea and jade shallows; foam only where waves break (the reef, the Sandbank).','Tide v4 Night Currents proposal: the SAME painted ground (this plan), graded night, with night life (see the v4 sheet).']
    P.save(sys.argv[1],'TIDE v1  Open Sea: The Hollin Bank  -  wild layout sketch v1','Top-down plan of the 896 x 4096 loop at GroundZoom .49 (tile .98). Open sea over a shelf edge. One swell from the SSW, current to the north.',leg,notes,cut=1000)
else:
    leg=[(None,'Same ground as Tide v1',((40,90,90),'the Hollin Bank plan, untouched: one painting serves both sets.')),
(7,'The seam glows.','Plankton gathers where the current meets the shelf water: the seam is a line of bioluminescence that flares and drifts north.'),
(4,'The breakers glow.','Each set breaking on the reef and the Sandbank lights blue-green as it rolls.'),
(5,'The buoy.','Its light is the only warm point in the loop: two white flashes, a pause.'),
(9,'Whale trails.','Whales and mantas in the deep leave glowing trails as they surface and dive.'),
(None,'Moon',((220,230,255),'a moonlit band of glitter on the swell crests, slowly drifting (a screen-space overlay, not painted).')),
(None,'Grade',((255,225,60),'Tide\'s night side (TideTuning.Night, brightness .55); the night overlays are the only new texture.'))]
    notes=['Proposal: Night Currents is Tide v1\'s ground at night. One painted mid serves both sets, so the budget gains a whole mid (~1.6 MB) toward the night overlays.']
    P.save(sys.argv[1],'TIDE v4  Night Currents: the Hollin Bank by night  -  wild layout sketch v1','The same 896 x 4096 loop as Tide v1, shown with what lights up at night. Proposal: shared terrain, night grade, night life.',leg,notes,cut=1000)
