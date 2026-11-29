import math, sys
from kit import *
OPEN=(13,46,45); DEEP=(6,24,27); DROWN=(20,62,58); MID=(34,92,80); HIGH=(62,134,108); MUD=(96,112,70); REED=(120,146,72)
QUAY=(176,180,168); RUST=(164,86,56); SLATE=(96,108,124); COPPER=(84,170,136); CONC=(150,150,140); AMBER=(255,190,70); PAVE=(70,128,112)
P=Plan(OPEN)
cx=periodic([0,450,900,1350,1800,2250,2700,3150,3600],[470,520,455,385,420,485,540,480,425])
HW=84
ys=list(range(-200,H+201,20))
chan=[(cx(y),y) for y in ys]
def cw(y,d=0): return cx(y)-HW-d      # west edge of the channel
def ce(y,d=0): return cx(y)+HW+d
# ---- swell of the open bay (a hint of the sea's own paint)
for y in list(range(3720,4096,46))+list(range(10,300,46)):
    for x0 in (60,300,560,760):
        k=(y//46+x0)%3*30
        P.line(spline([(x0+k,y),(x0+k+50,y-10),(x0+k+110,y+2)]),(40,92,86),1.6)
# ---- the banks: the drowned ground, by depth -------------------------------------------------------------
# west bank north: The Terraces (a hillside: high ground, shallow)
P.poly(spline([(-12,700),(120,690),(240,760),(cw(900,4),900),(cw(1100,2),1100),(cw(1300,2),1300),(cw(1450,2),1450),(250,1545),(90,1530),(-12,1520)],True),MID)
P.poly(spline([(-12,820),(120,800),(215,900),(240,1100),(215,1330),(120,1440),(-12,1440)],True),HIGH)
# west shore beyond the moat (under the rail)
P.poly(spline([(-12,1560),(60,1600),(78,1960),(60,2330),(-12,2400)],True),MID)
# west bank south: Bridgefoot and the Crescent (the old shoreline)
cres=spline([(cw(2640,0),2640),(300,2770),(218,2920),(206,3080),(262,3240),(350,3352)])
wb=[(cw(y),y) for y in range(2400,2641,40)]+cres+[(300,3470),(200,3560),(60,3600),(-12,3590),(-12,2420),(120,2400)]
P.poly(wb,MID)
P.poly(spline([(-12,2700),(120,2690),(175,2900),(165,3090),(215,3270),(160,3420),(-12,3440)],True),HIGH)
# east bank: delta suburb -> Towers ridge -> New Quarter (reclaimed land, sunk deepest) -> Docklands
eb=[(ce(y),y) for y in range(800,3441,40)]+[(600,3500),(760,3560),(908,3540),(908,780),(760,740),(620,770)]
P.poly(eb,DROWN)
P.poly(spline([(ce(840,6),840),(700,800),(908,830),(908,1400),(760,1420),(ce(1380,4),1390),(ce(1100,4),1100)],True),MID)       # the Towers' ridge
P.poly(spline([(660,880),(800,900),(830,1120),(790,1320),(660,1300),(620,1090)],True),HIGH)
P.poly(spline([(ce(2780,4),2780),(720,2740),(908,2760),(908,3500),(760,3520),(610,3470),(ce(3300,4),3300)],True),MID)        # Docklands: quays awash
# ---- the delta: the river splits round two mud islets ----------------------------------------------------------
P.poly(spline([(250,330),(330,380),(350,560),(330,720),(250,700),(170,560),(190,400)],True),MUD)
P.poly(spline([(560,360),(640,330),(720,440),(700,640),(640,760),(590,700),(600,520)],True),MUD)
for (a,b,c) in ((262,430,60),(250,560,70),(280,650,40),(640,430,60),(650,560,60),(635,680,36)):
    P.poly(oval(a,b,c*.5,c*.8),REED)
P.poly(spline([(-12,360),(70,380),(110,540),(80,690),(-12,700)],True),MUD)
P.poly(spline([(908,380),(830,400),(800,560),(840,720),(908,760)],True),MUD)
# ---- deep water: the channel, the moat, the basin, the breach ---------------------------------------------
# inside the city the channel is a hard-edged cut between the banks; out in the bay / lagoon it has no edge at all: the same open
# water, a touch darker and calmer, marked only by pairs of channel buoys
cityc=[(cx(y),y) for y in range(330,3621,20)]
P.line(cityc,DEEP,2*HW)
P.line(cityc,(10,36,38),2*HW-40)                                          # the dredged middle, a touch paler: the flight lane
for y in list(range(3700,4096,130))+list(range(60,300,130)):
    P.circle(cw(y,-4),y,4,(190,70,50)); P.circle(ce(y,-4),y,4,(60,150,90))
def R(t):   # Old Town's outline round the hall (polar, hand-set)
    rs=[112,150,215,300,250,150,116,128,200,318,235,140]; t=t%360; i=int(t//30); f=t/30-i
    return rs[i]*(1-f)+rs[(i+1)%12]*f
HX,HY=228,1962
def ot(f,t): return (HX+f*R(t)*math.cos(math.radians(t)), HY+f*R(t)*math.sin(math.radians(t)))
P.poly([ot(1.13,t) for t in range(0,360,5)],DEEP)                        # the moat (the old town ditch), both ends in the channel
P.poly([ot(1.0,t) for t in range(0,360,5)],HIGH)
# the Breach: the reclaimed land slumped into the channel
br=spline([(ce(2070),2070),(622,2090),(640,2170),(612,2260),(ce(2290),2290)])
P.poly(br+[(cx(2290),2290),(cx(2070),2070)],DEEP)
for i,(a,b) in enumerate(((590,2100),(618,2140),(626,2200),(606,2250),(575,2230),(580,2165),(600,2125),(556,2190))):
    P.poly(box(a,b,16+i%3*6,10+i%2*6,i*37),(118,126,118))
# the dock basin and its mouth
basin=rot([(590,2930),(800,2930),(820,3190),(600,3215)],700,3060,-6)
P.poly(basin,(6,24,28)); P.poly([(ce(2996,-6),2996),(640,2990),(640,3216),(ce(3222,-6),3222)],(6,24,28))      # the basin's mouth: one clean gap in the quay line
# the crescent harbour: the old fishing bay
P.poly([(cx(y),y) for y in range(2640,3361,40)]+cres[::-1],(12,40,42))
# ---- the New Quarter's plan: one grid, turned to the quay, showing through the water; broken by the breach and the delta
import PIL
lay=Image.new('RGBA',P.im.size,(0,0,0,0)); ld=ImageDraw.Draw(lay)
G=12
for i in range(-6,22):
    a=rot([(430,1300+i*86),(1000,1300+i*86)],660,2050,-G); ld.line([(x*S,y*S) for x,y in a],fill=PAVE+(255,),width=5*S if i in (6,13) else 3*S)
for j in range(-2,8):
    a=rot([(470+j*104,1200),(470+j*104,2900)],660,2050,-G); ld.line([(x*S,y*S) for x,y in a],fill=PAVE+(255,),width=7*S if j==2 else 3*S)
m=Image.new('L',P.im.size,0); md=ImageDraw.Draw(m)
nq=[(ce(y,10),y) for y in range(1400,2061,40)]+[(x+14,y) for x,y in br]+[(ce(y,10),y) for y in range(2300,2761,40)]+[(908,2740),(908,1420)]
md.polygon([(x*S,y*S) for x,y in nq],fill=255)
md.polygon([(x*S,y*S) for x,y in spline([(540,1380),(700,1400),(908,1500),(908,1380)],True)],fill=0)
P.im.paste(lay,(0,0),Image.composite(lay.split()[3],Image.new('L',P.im.size,0),m)); P.d=ImageDraw.Draw(P.im,'RGBA')
def bld(x,y,w,h,col,deg=-G,lit=0):
    P.poly(box(x+3,y+4,w,h,deg),(4,18,20,150)); P.poly(box(x,y,w,h,deg),col,(30,30,30),.8)
    for k in range(lit): P.circle(x-w/4+k*w/3,y,2.2,AMBER)
# what still breaks the surface in the New Quarter: the big slabs and sheds only
for (x,y,w,h,c,l) in ((612,1470,70,48,CONC,1),(730,1500,74,50,SLATE,0),(590,1800,64,46,CONC,0),(600,1920,70,50,SLATE,1),(800,1830,60,50,CONC,0),
                      (770,2010,72,50,RUST,0),(760,2290,70,46,CONC,1),(660,2380,60,44,SLATE,0),(600,2520,70,48,CONC,0),(720,2560,74,50,RUST,1),
                      (800,2470,60,48,SLATE,0),(610,2660,70,46,RUST,0),(740,2680,66,44,CONC,0)):
    bld(x,y,w,h,c,lit=l)
# the stadium: a flooded bowl, the scavengers' fish farm
P.poly(oval(700,1650,98,76,-G),(4,18,20,150)); P.poly(oval(698,1646,98,76,-G),CONC,(30,30,30),1); P.poly(oval(698,1646,66,46,-G),(40,120,104))
for a,b in ((676,1636),(700,1650),(722,1640),(690,1664),(714,1662)): P.circle(a,b,8,None,(220,220,200),1.2)
# the toppled tower, lying across the Grand Canal
P.poly(box(706,2166,170,40,24),(4,18,20,150)); P.poly(box(702,2160,170,40,24),CONC,(30,30,30),1)
for k in range(1,6): P.line(rot([(702-85+k*28,2141),(702-85+k*28,2179)],702,2160,24),(90,92,88),1)
bld(796,2204,46,46,(120,120,112))
# the sunken tram line: from the bridge, along the boulevard, up the Grand Canal to the stadium
tram=spline([(ce(2440,8),2440),(640,2428),(690,2400),(700,2300),(690,2240)])+spline([(716,2090),(722,1900),(712,1760),(704,1730)])[0:]
for seg in (spline([(ce(2440,8),2440),(640,2428),(684,2400),(694,2320),(690,2250)]),spline([(716,2090),(722,1900),(712,1760),(704,1728)])):
    P.line(offset(seg,3),(190,200,180),1.2); P.line(offset(seg,-3),(190,200,180),1.2)
P.poly(box(650,2424,44,12,-14),(150,60,44),(20,20,20),.8)
# ---- the Towers (the business quarter on its ridge)
for (x,y,w,h,c,l) in ((640,900,54,54,SLATE,2),(730,880,46,60,CONC,1),(800,960,56,50,SLATE,1),(660,1010,60,48,CONC,2),(760,1080,50,60,SLATE,2),
                      (650,1150,48,52,CONC,0),(800,1200,54,54,CONC,1),(700,1260,60,46,SLATE,1)):
    P.poly(box(x+10,y+14,w,h,-G),(4,18,20,170)); bld(x,y,w,h,c,lit=l)
P.line([(668,1010),(730,1070)],(190,170,120),1.4); P.line([(690,1160),(700,1240)],(190,170,120),1.4)      # plank bridges
P.poly(box(590,1250,120,34,-38),CONC,(30,30,30),1)                                                         # one tower down the slope, into the channel
# ---- Docklands: quays, cranes, sheds, the beached freighter
P.line(rot([(590,2926),(800,2926)],700,3060,-6),QUAY,10); P.line(rot([(806,2926),(826,3190)],700,3060,-6),QUAY,10)
for k,(x,y) in enumerate(((640,2874),(735,2864))):
    P.poly(box(x,y,40,26,-6),(196,150,60),(30,30,30),1); P.line(rot([(x,y),(x+4,y+62)],x,y,-6),(196,150,60),4)
for k in range(4): bld(620+k*58,2812-k*5,50,34,RUST if k%2 else SLATE,-6)
for k in range(5): P.poly(box(852,2990+k*44,26,34,-6),((150,70,50),(60,110,120),(170,150,80),(70,120,90),(150,70,50))[k],(20,20,20),.6)
ship=rot([(-86,-17),(60,-17),(88,0),(60,17),(-86,17)],0,0,-52); ship=[(x+806,y+2868) for x,y in ship]
P.poly([(x+4,y+5) for x,y in ship],(4,18,20,150)); P.poly(ship,(120,62,50),(20,20,20),1); P.poly(box(790,2890,26,22,-52),(214,214,200))
# the outer breakwaters and the harbour light
mw=spline([(262,3392),(300,3450),(336,3520),(cw(3560,-6),3566)]); me=spline([(860,3420),(740,3440),(620,3490),(ce(3560,-2),3552)])
P.line(mw,(30,30,30),15); P.line(mw,QUAY,11); P.line(me,(30,30,30),15); P.line(me,QUAY,11)
P.circle(cw(3560,-6),3566,11,(240,240,230),(30,30,30),1.2); P.circle(cw(3560,-6),3566,4,AMBER)
# ---- the Crescent: the curved quay on the old shoreline, two rows of houses bending with it
P.line(cres,QUAY,8)
for d,c in ((-22,RUST),(-48,SLATE)):
    row=offset(cres,d)
    for i in range(3,len(row)-3,5):
        a,b=row[i],row[i+3]; ang=math.degrees(math.atan2(b[1]-a[1],b[0]-a[0]))
        P.poly(box((a[0]+b[0])/2,(a[1]+b[1])/2,math.hypot(b[0]-a[0],b[1]-a[1])*.86,17,ang),c if i%2 else (150,96,64),(30,30,30),.6)
for i in (8,20,33,46,58):                                    # the fishing boats, moored along the quay
    a=offset(cres,10)[i]; P.poly(oval(a[0],a[1],5,11,[20,5,-5,-25,-40][(i//12)%5]),(210,200,170),(20,20,20),.6)
bld(140,2980,60,40,SLATE,8,1); bld(120,3200,56,40,RUST,-6,1); bld(150,2790,50,36,CONC,10)
# Bridgefoot + the snapped bridge
by=2452
P.line([(236,by),(cw(by,-4),by)],(120,124,118),13)            # the west approach
P.line([(cw(by,-4),by),(cw(by,-64),by)],(170,74,50),16); P.line([(cw(by,-4),by),(cw(by,-64),by)],(120,124,118),8)
P.poly(box(cw(by,-4),by,16,26),(128,130,124),(20,20,20),1); P.poly(box(cw(by,-40),by,12,24),(128,130,124),(20,20,20),1)
P.poly(box(cx(by)+14,by+30,74,15,18),(18,52,52),(60,110,104),1)       # the fallen span on the bottom
P.poly(box(ce(by,-2),by,16,26),(128,130,124),(20,20,20),1); P.line([(ce(by,6),by),(ce(by,60),by-8)],(120,124,118),11)
bld(200,2520,60,40,RUST,4); bld(120,2560,54,40,SLATE,-3,1); bld(270,2580,48,36,CONC,6)
# ---- Old Town: winding lanes round the domed hall; the moat round the whole
rings=((.30,.48,[10,70,118,170,235,292,340]),(.52,.73,[0,40,82,104,138,176,214,250,276,300,330]),(.77,.98,[8,30,58,80,95,112,132,160,190,218,244,262,278,294,318,342]))
for f0,f1,angs in rings:
    for i,a0 in enumerate(angs):
        a1=angs[(i+1)%len(angs)]; a1+=360 if a1<=a0 else 0
        g=2.6/(.5*(f0+f1)*R(a0)/57)       # a lane's width, as an angle
        pts=[ot(f1,a0+g+(a1-a0-2*g)*k/8) for k in range(9)]+[ot(f0,a1-g-(a1-a0-2*g)*k/8) for k in range(9)]
        P.poly(pts,(RUST,(150,96,64),SLATE,(176,104,70))[(i+int(f0*10))%4],(30,30,30),.6)
P.poly([ot(.26,t) for t in range(0,360,10)],(120,160,140))               # the flooded plaza
P.circle(HX,HY,24,COPPER,(20,20,20),1.2); P.circle(HX,HY,9,(150,220,190)); P.poly(box(HX+26,HY+18,15,15),(170,170,160),(20,20,20),1); P.circle(HX+26,HY+18,3,AMBER)
# the rooftop market: the hall quarter's roofs, lamps and rope bridges
mk=[ot(.44,300),ot(.44,330),ot(.46,35),ot(.80,14),ot(.80,335),ot(.78,308),ot(.44,300),ot(.80,335),ot(.46,35)]
P.line(mk,(230,200,130),1.5)
for q in mk: P.circle(q[0],q[1],3.4,AMBER,(60,40,10),.6)
for t in (78,150,222,286): P.circle(*ot(.8,t),2.4,AMBER)
# ---- the Terraces: rows of roofs following the hill's contours; a church on the shoulder
for r,c in ((70,RUST),(105,SLATE),(140,RUST),(176,(150,96,64))):
    arc=[(-30+r*1.25*math.cos(math.radians(t)),1125+r*1.9*math.sin(math.radians(t))) for t in range(-72,73,6)]
    for i in range(0,len(arc)-2,3):
        a,b=arc[i],arc[i+2]; ang=math.degrees(math.atan2(b[1]-a[1],b[0]-a[0]))
        if a[0]>20: P.poly(box((a[0]+b[0])/2,(a[1]+b[1])/2,math.hypot(b[0]-a[0],b[1]-a[1])*.9,16,ang),c,(30,30,30),.6)
bld(262,1010,34,50,SLATE,-20,1); P.circle(262,984,7,COPPER,(20,20,20),1)
bld(280,1380,60,36,CONC,20); bld(300,1250,50,34,RUST,8)
# ---- the delta: stilt village, fish weirs
for a,b in ((236,440),(262,470),(240,505),(270,530),(246,560),(276,600)):
    P.poly(box(a,b,15,13,a%30),(150,110,70),(30,20,10),.6); P.circle(a,b,1.8,AMBER)
P.line([(236,440),(262,470),(240,505),(270,530),(246,560),(276,600)],(200,180,130),1.2)
for a,b in ((430,470),(520,560),(455,650)):
    P.line([(a-30,b-22),(a,b),(a+30,b-22)],(190,180,150),1.2,dash=(4,3))
P.snapshot()
# ---- the flight lane
P.line([(cx(y),y) for y in range(0,H+1,20)],(255,225,60,210),2.2,dash=(16,14))
# ---- prop sites: where the game's pieces may stand, each with its keep-out ring
def site(x,y,kind):
    col={'boat':(120,220,255),'pad':(255,120,90),'piece':(255,255,255)}[kind]
    P.circle(x,y,34,None,col+(200,),1.2); 
    if kind=='pad': P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],col,(0,0,0),1)
    elif kind=='boat': P.poly([(x,y-10),(x+9,y+8),(x-9,y+8)],col,(0,0,0),1)
    else: P.poly(box(x,y,16,16),col,(0,0,0),1)
for x,y,k in ((300,3120,'boat'),(700,3090,'pad'),(640,3010,'boat'),(520,3780,'pad'),(250,3860,'piece'),(700,3900,'piece'),(300,120,'piece'),(660,180,'pad'),
              (cx(1500)+40,1500,'boat'),(470,560,'piece'),(330,2760,'boat'),(420,3330,'piece')):
    site(x,y,k)
# ---- numbers and names
for n,x,y in ((1,450,3960),(2,400,3600),(3,150,3090),(4,700,2960),(5,848,2800),(6,cx(2452)-150,2500),(7,740,2452),(8,120,1700),(9,228,1905),(10,330,1880),
              (11,840,2100),(12,580,2170),(13,700,2110),(14,698,1560),(15,720,1140),(16,150,1130),(17,440,400)):
    P.mark(n,x,y)
P.name('OPEN BAY',448,3830,26,(170,220,210)); P.name('LAGOON',448,150,26,(170,220,210)); P.name('OLD TOWN',150,2110,22); P.name('NEW QUARTER',770,2620,20)
P.name('DOCKLANDS',720,3300,22); P.name('THE CRESCENT',110,3330,20); P.name('THE TOWERS',740,1340,20); P.name('THE TERRACES',150,1480,20); P.name('THE DELTA',448,740,22)
P.name('SHIPPING CHANNEL',cx(1250)+0,1250,18,(255,225,60),90)
leg=[(1,'Open bay / upstream lagoon.','The loop\'s breathing space: open green-black sea with Tide\'s own swell. The bay below the city and the lagoon above it are the same water, so the loop closes unseen.'),
(2,'Outer breakwaters + the harbour light.','Two curved moles close the harbour; the channel passes between their heads. The light still burns (amber).'),
(3,'The Crescent.','The oldest shoreline: a curved fishing quay, two rows of narrow houses bending with it, boats moored along it. High ground, shallow jade water.'),
(4,'Docklands.','The dock basin (deep), its quays just awash, two gantry cranes, sheds, a stack of containers. The basin mouth opens to the channel.'),
(5,'The beached freighter.','The surge that took the docks left a ship lying bow-first in a warehouse.'),
(6,'The snapped bridge.','West abutment and first span stand; the middle span lies on the channel bed (seen through the water); the east stub faces it.'),
(7,'The sunken tram line.','Twin rails under the water from the bridge along the boulevard and up the Grand Canal to the stadium; one drowned tram.'),
(8,'Old Town + its moat.','An island on the old hill. No grid: lanes wind out from the hall and round it in two irregular rings. The town ditch is a canal now, both ends in the channel.'),
(9,'The domed hall on its flooded plaza.','Copper dome, lit clock tower. The centre everything in Old Town turns round.'),
(10,'The scavengers\' rooftop market.','The roofs between the hall and the channel quay: lamps, stalls, rope bridges from roof to roof.'),
(11,'The New Quarter.','Planned, built on reclaimed land, so it sank deepest: the ONE gridded district. Its plan shows as pale lines under dark water; only big slabs and sheds break the surface.'),
(12,'The Breach.','Where the reclaimed land slumped into the channel: the grid is bitten off, rubble fans into deep water.'),
(13,'The toppled tower.','Fell across the Grand Canal; it is the scavengers\' bridge now.'),
(14,'The flooded stadium.','A bowl full of sea: fish pens inside the stands.'),
(15,'The Towers.','The business quarter on its ridge: high-rises, lit floors, plank bridges; one tower has gone down the slope into the channel.'),
(16,'The Terraces.','Hillside rows of roofs following the contours, a church with a copper spire.'),
(17,'The Delta.','The river splits round mudbanks and reeds; a stilt village and fish weirs; the last streets fade into the lagoon.'),
(None,'Flight lane',((255,225,60),'the shipping channel: the deepest, darkest, emptiest water, bending through the city.')),
(None,'Depth of drowning',(HIGH,'pale jade = high ground, shallow;')),(None,'',(MID,'mid = awash;')),(None,'',(DROWN,'dark = sunk deepest (plan shows through);')),(None,'',(DEEP,'black-green = dredged / deep.')),
(None,'Prop sites',((255,255,255),'ringed: square = a lone piece (wreck, vent, buoy field); triangle = a moored boat at a quay; diamond = elite launch site (carrier pad in the roads, sub pen in the basin). The ring is the keep-out for currents, crests and wanderers.')),
]
notes=['Nothing is stamped: every district has its own street logic, every landmark is drawn once.','The dark side strips are hidden under the game\'s side rails: nothing important sits there.']
P.save(sys.argv[1],'TIDE v3  The Drowned Harbour City  -  layout sketch v1','Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: the art will be painted in Tide\'s palette from this.',leg,notes,cut=2388)
