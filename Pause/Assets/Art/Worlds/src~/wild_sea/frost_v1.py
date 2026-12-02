# FROST v1 "Frozen Ocean" (wild): The Long Lead. Hand-set coordinates only, no noise, no random.
import math, sys, os
CLEAN=bool(os.environ.get('CLEAN_PLAN'))   # the painting plan: no marks the painter would copy literally (stripes, dotted brash, boxes)
from kit import *; from common import *
WATER=(7,16,36); NILAS=(46,62,86); GREY=(118,142,166); PACK=(150,176,196); FIRST=(168,190,206); MYI=(186,204,218); SNOW=(214,226,234)
RIDGE=(236,242,246); RSH=(104,126,150); POND=(92,140,182); BRASH=(120,146,170); BERG=(226,238,246); BERGF=(140,186,214)
P=Plan(FIRST)
Y=list(range(-200,H+201,20))
lx=periodic([0,500,1000,1400,1800,2200,2600,3000,3400,3800],[430,462,508,548,536,500,468,436,404,408])
def hw(y):   # half-width of the lead: young + open from 760 to 2560, old + refrozen elsewhere
    y=y%H
    if 760<y<2560: return 14+30*math.sin(math.pi*(y-760)/1800)**.6
    return 14
def wedge(y0,y1,x1,ya,yb,col):   # a side lead: a wedge opening off the main lead, closing to a crack out in the pack
    P.poly([(lx(y0),y0),(x1,ya),(x1,yb),(lx(y1),y1)],col)
# ---- 1. the west: tight old pack held against the (unseen) coast; big floes welded by refrozen cracks, old ridges -------
P.poly([(-12,-200)]+[(lx(y)-hw(y),y) for y in Y]+[(-12,H+200)],PACK)
for pts in ([(-12,140),(120,180),(250,150),(lx(120)-12,120)],[(-12,1320),(100,1290),(220,1340),(lx(1330)-20,1330)],[(80,1340),(130,1600),(110,1900),(150,2140)],
            [(-12,2160),(150,2140),(300,2200),(lx(2240)-20,2240)],[(150,2140),(230,2400),(210,2700),(250,2980)],[(-12,3600),(140,3560),(300,3620),(lx(3640)-14,3640)],
            [(270,3060),(330,3300),(310,3620)],[(300,-200),(320,40),(250,150)],[(300,3896),(320,4136)],[(250,150),(300,460)]):
    P.line(spline(pts),(120,146,170),2.2)                                     # refrozen cracks between the big floes
for pts in ([(110,1960),(160,2040),(230,2080),(320,2060)],[(130,3700),(190,3800),(260,3830),(350,3900)],[(330,1500),(360,1640),(350,1800)],[(120,2500),(150,2600),(200,2700)]):
    P.line(spline(pts),RSH,7); P.line(spline(pts),RIDGE,4)                    # old ridges from earlier storms, snowed over and rounded
    q=spline(pts); P.poly([(x,y) for x,y in q]+[(x+46,y+10) for x,y in q[::-1]],(214,226,234,150))   # their drift tails, east (downwind)
# the Old Floe: a multi-year floe that has survived summers; thick, hummocky, its old melt ponds frozen blue
of=spline([(70,470),(200,430),(320,480),(lx(760)-40,700),(330,960),(300,1140),(170,1180),(80,1080),(90,800)],True)
P.poly(of,MYI,(110,136,160),3)
for (x,y,a,b,d) in ((140,620,34,18,10),(220,700,46,22,-20),(160,900,40,16,30),(260,980,26,14,0),(110,1030,22,12,40),(270,560,24,12,-10)):
    P.poly(oval(x,y,a,b,d),POND,(70,110,150),1)
for (x,y) in ((200,560),(120,760),(280,840),(200,1060)): P.line([(x-14,y+6),(x,y-6),(x+14,y+6)],RIDGE,3); P.line([(x,y),(x+40,y+6)],(214,226,234,160),6)
# east field background: looser ice with water between
east=[(lx(y)+hw(y),y) for y in Y]+[(908,H+200),(908,-200)]
P.poly(east,GREY)
# ---- 2. the Long Lead: opened by the offshore (west) wind; young, black and steaming in the middle of the loop, ------
#         old and skinned over with grey nilas at both ends; brash at its edges
# side leads: cracks that opened as the east pack spread; wide where they leave the lead, zigzagging along floe edges,
# pinching out to nothing in the pack (the young ones open, the old ones refrozen like the lead's ends)
def sidelead(y0,pts,w0,col):
    q=[(lx(y0)+8,y0)]+pts; n=len(q)
    for i in range(n-1):
        a,b=q[i],q[i+1]; wa=w0*(1-i/(n-1)); wb=w0*(1-(i+1)/(n-1))
        P.poly([(a[0],a[1]-wa/2),(b[0],b[1]-wb/2),(b[0],b[1]+wb/2),(a[0],a[1]+wa/2)],col)
lead=[(lx(y),y) for y in Y]
for y in Y[:-1]:
    col=WATER if 760<y%H<2560 else NILAS
    P.poly([(lx(y)-hw(y),y),(lx(y)+hw(y),y),(lx(y+20)+hw(y+20),y+20),(lx(y+20)-hw(y+20),y+20)],col)
P.line([(lx(y)+2*math.sin(y/37),y) for y in Y if not (760<y%H<2560)],(20,30,50),1.4)   # the fresh crack down the old nilas
P.poly([(lx(1650),1636),(574,1648),(606,1668),(612,1692),(640,1708),(652,1744),(646,1770),(668,1796),(660,1830),(642,1846),(650,1872),(628,1898),(598,1906),(582,1926),(lx(1946),1946)],WATER)     # the polynya: the lead's widest point, its rim
# broken along the floe edges round it (never a clean curve)
for side in (-1,1):
    if CLEAN: break                      # (the painting plan: the brash is the alive pass's; a dotted line here is copied literally)
    P.line([(lx(y)+side*(hw(y)+3),y) for y in range(780,2541,20)],BRASH,3,dash=(5,3))
for (x,y) in ((lx(300)+20,300),(lx(3150)-22,3150),(lx(3720)+18,3720)): P.circle(x,y,4,WATER,RSH,1)  # seals' breathing holes in the nilas
# ---- 4. the east: the pack drifting off; floes sized by how they broke (small and angular by the lead, big out east)
T=[(-1,-.8),(-.2,-1),(.7,-.9),(1,-.1),(.8,.7),(.1,1),(-.7,.9),(-1,.2)]
U=[(-1,-.5),(-.4,-1),(.6,-.8),(1,.1),(.5,.9),(-.5,1),(-.9,.4)]
V=[(-.9,-.9),(.3,-1),(1,-.4),(.8,.6),(-.1,1),(-1,.5)]
def floe(x,y,w,h,d,t,col=FIRST):
    pts=rot([(x+a*w/2,y+b*h/2) for a,b in t],x,y,d); P.poly(pts,col,(116,142,166),1.6)
fl=[ # x, y, w, h, deg, shape -- small by the lead, larger to the east
 (lx(60)+60,60,60,44,10,T),(700,40,150,110,-6,U),(lx(220)+54,230,40,30,30,V),(640,250,110,90,20,T),(800,200,90,120,0,V),
 (lx(560)+48,600,52,40,-20,U),(650,620,140,110,8,T),(790,700,110,150,-12,U),(lx(800)+60,820,46,34,40,T),(620,880,90,70,-30,V),
 (700,1090,180,120,4,U),(lx(1100)+62,1110,44,40,15,V),(820,1270,120,90,20,T),(lx(1300)+70,1320,60,40,-10,U),(700,1400,140,110,-8,V),
 (800,1520,90,140,6,T),(lx(1540)+60,1500,40,30,0,T),(760,1700,70,60,30,U),(800,1860,90,80,-20,V),(720,2000,150,110,10,T),
 (lx(2060)+60,2060,48,36,-25,U),(620,2280,70,60,20,V),(780,2440,170,130,-4,U),(lx(2440)+56,2470,46,40,30,T),(lx(2600)+54,2600,50,36,0,V),
 (820,2780,110,120,12,T),(680,2860,140,100,-10,U),(lx(2940)+56,2960,44,40,10,T),(780,3060,150,110,6,V),(640,3130,90,70,-20,T),
 (lx(3250)+50,3250,48,36,25,U),(820,3310,90,80,0,T),(560,3420,70,50,-5,V),(lx(3640)+50,3660,46,34,-10,U),(600,3760,80,60,10,T),
 (800,3900,130,140,-6,V),(lx(3960)+56,3960,52,40,20,T),(650,3990,110,90,0,U),(lx(3800)+40,3830,34,28,0,V)]
for f in fl: floe(*f)
for (x,y,w,h,d,t) in fl:
    if w>100 and not CLEAN: P.line([(x-w*.3,y-h*.2),(x+w*.3,y-h*.1)],SNOW,3); P.line([(x-w*.25,y+h*.15),(x+w*.2,y+h*.22)],SNOW,2.4)   # sastrugi, along the wind
# ---- 3. the Great Ridge: built by the last storm, then cut by the lead; the east half has ridden ~260 north on the --
#         current since. Rubble blocks, snow drift east of it
gw=spline([(-12,3210),(150,3130),(300,3070),(lx(3000)-hw(3000),3000)])
ge=spline([(lx(2740)+hw(2740),2740),(600,2690),(760,2620),(908,2565)])
for g in (gw,ge):
    P.poly([(x,y) for x,y in g]+[(x+60,y+14) for x,y in g[::-1]],(214,226,234,170))
    P.line(g,RSH,13); P.line(g,RIDGE,8)
    for i in range(2,len(g)-1,3): P.poly(box(g[i][0],g[i][1],9,7,(i*31)%90),(250,252,255),RSH,1)
sidelead(1190,[(600,1150),(640,1170),(700,1110),(760,1090),(800,1040)],26,WATER)
sidelead(2160,[(580,2200),(630,2250),(690,2240),(740,2300),(790,2320)],22,WATER)
sidelead(3430,[(520,3400),(560,3370),(600,3380)],12,NILAS)
sidelead(520,[(540,480),(600,470),(650,430),(700,420)],12,NILAS)
# the berg: a tabular iceberg frozen into the pack, its keel in the deep current; it runs north faster than the surface
# ice, ploughs rubble up on its north face and leaves a wake of open water and brash behind it (south)
wake=spline([(640,3560),(700,3600),(760,3560),(780,3700),(740,3860),(700,3900),(670,3800)],True)
P.poly(wake,WATER)
for (x,y) in ((690,3640),(720,3700),(700,3780),(740,3640),(712,3830)):
    if not CLEAN: P.poly(box(x,y,10,7,x%60),BRASH)
bg=rot([(620,3410),(800,3400),(810,3520),(630,3540)],715,3470,-8)
P.poly([(x+10,y+12) for x,y in bg],(10,20,40,140)); P.poly(bg,BERG,BERGF,4)
for k in range(4):
    if not CLEAN: P.line([(640+k*44,3420-k*6),(650+k*44,3530-k*6)],(206,222,236),1.4)
P.line(spline([(612,3400),(660,3376),(720,3366),(790,3370),(820,3392)]),RSH,9); P.line(spline([(612,3400),(660,3376),(720,3366),(790,3370),(820,3392)]),RIDGE,5)
# the one human trace: a drift beacon left on the Old Floe by some survey, tilted, half buried in a snow drift
P.poly(oval(196,820,26,10,0),SNOW); P.line([(190,826),(204,800)],(230,110,40),3); P.circle(204,800,3,(255,80,60))
P.snapshot()
# ---- prop sites, marks, names ------------------------------------------------------------------------------------
P.line([(lx(y),y) for y in range(760,2561,20)],(255,225,60,220),2.2,dash=(16,14))
# placement, from the story (see the table in the concept):
zone(P,[(lx(y)-hw(y)-4,y) for y in range(800,2541,40)]+[(lx(y)+hw(y)+4,y) for y in range(2540,799,-40)],'life')   # whales: the open lead
zone(P,spline([(lx(1650),1630),(630,1670),(675,1790),(630,1910),(lx(1950),1950)],True),'life')                  # ...and the polynya
zone(P,wake,'life')                                                                                              # ...and the berg's wake
zone(P,[(90,1340),(300,1360),(330,1800),(300,2200),(150,2160),(100,1900)],'piece')                               # pieces: the old pack's big welded floes
zone(P,[(90,3270),(290,3250),(300,3560),(100,3570)],'piece')
for x,y,k in ((250,640,'pad'),(250,1060,'pad'),(200,1650,'pad'),
              (lx(260)+26,260,'decal'),(lx(3160)-30,3160,'decal'),(lx(3020)-70,3050,'decal'),
              (600,1730,'bird'),(640,1860,'bird'),(720,3700,'bird'),(196,820,'trace')):
    site(P,x,y,k)
arrow(P,120,300,0,90,(255,255,255),3); P.name('WIND',165,272,16)
arrow(P,820,1300,-90,90,(140,220,255),3); P.name('CURRENT',820,1180,15,(140,220,255))
for n,x,y in ((1,lx(1600)-60,1600),(2,600,1790),(3,lx(300)-50,320),(4,120,3160),(5,700,2650),(6,210,860),(7,715,3330),(8,720,3760),
              (9,780,1060),(10,lx(1300)+90,1340),(11,330,1400),(12,170,1990)):
    P.mark(n,x,y)
P.name('THE LONG LEAD',lx(1300)-4,1300,15,(255,225,60),90); P.name('OLD PACK',190,1500,18,(30,50,80)); P.name('DRIFTING PACK',740,2200,17)
P.name('THE OLD FLOE',200,1250,16,(30,50,80)); P.name('THE BERG',715,3470,15,(40,80,120))
leg=[(1,'The Long Lead.','A flaw lead the west wind has opened between the old pack (held against a coast off the loop to the west) and the pack drifting east. Young and black in the middle third (it still steams), skinned over with grey nilas at both ends, brash along its edges. The flight lane.'),
(2,'The polynya.','Where the lead is widest; open all winter. Whales, orcas and narwhals surface here and along the open lead.'),
(3,'Old nilas.','The lead\'s older stretch, refrozen dark grey with one fresh crack down it; seals keep breathing holes along it.'),
(4,'The Great Ridge, west half.','Rubble pushed up by the last storm, snow drifted east of it.'),
(5,'The Great Ridge, east half.','The same ridge, cut by the lead and carried ~260 north on the current since: the offset is the record of the drift.'),
(6,'The Old Floe.','A multi-year floe: thicker, hummocky, its summer melt ponds frozen blue.'),
(7,'The berg.','A tabular iceberg frozen in. Its keel rides the deep current, faster than the wind-driven surface ice: rubble ploughed up on its north face...'),
(8,'...its wake.','...and open water with brash trailing behind it to the south.'),
(9,'Big floes.','Out east the pack broke into big floes along old weaknesses; water between them widens to the east.'),
(10,'Small floes.','By the lead edge the shear broke the ice small and angular.'),
(11,'Refrozen cracks.','The old pack is a mosaic of big floes welded by refrozen cracks; low, rounded old ridges.'),
(12,'Drift tails.','Every ridge and hummock has a snow tail on its east (downwind) side; sastrugi run west to east.'),
(None,'Flight lane',((255,225,60),'the young open lead.')),(None,'Ground',(MYI,'multi-year ice;')),(None,'',(PACK,'old pack;')),(None,'',(FIRST,'floes;')),(None,'',(NILAS,'nilas (thin new ice);')),(None,'',(WATER,'open water.')),
KEY]
notes=['No settlement. One painted trace only. Ground palette stays Frost\'s own: navy-black water, blue-grey ice, white snow.','Converts v1 from the 448 x 896 repeated tile to one 896 x 4096 loop (as Frost v2).']
P.save(sys.argv[1],'FROST v1  Frozen Ocean: The Long Lead  -  wild layout sketch v1','Top-down plan of the 896 x 4096 loop at GroundZoom .49 (tile .98). Open pack ice, no coast in view. Wind from the west, current to the north.',leg,notes,cut=0)
