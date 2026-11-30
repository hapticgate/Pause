# Frost v3 story redo: Jernberg, the mine at the head of the Ore Line -- layout sketch (hand-set coordinates, no noise, no random).
import math, sys
from kit import *
SNOW=(212,224,232); HIGH=(232,240,244); ROCK=(66,80,102); BENCH=(98,108,122); ICE=(150,176,196); LEAD=(7,16,36); PITLAKE=(84,112,118)
TAIL=(178,174,160); RUSTY=(132,78,54); SPOIL=(120,110,104); SCRUB=(92,104,90); SPRUCE=(52,72,64); ROAD=(88,96,110); RAILC=(60,52,50)
ROOF=(120,130,146); DARKR=(70,76,90); AMBER=(255,196,90); RED=(196,70,58); BRICK=(140,80,64); STEAM=(236,240,244,160); WHITE=(236,238,236)
P=Plan(SNOW)
Y=list(range(-200,H+201,20))
# ---- the frozen river Jern down the east side (flows south, downhill to the coast and Port Halvard) and the Ore Line on its west bank
riv=periodic([0,450,950,1450,1800,2300,2800,3300,3800],[760,736,772,744,760,790,756,778,748])
rail=periodic([0,450,950,1450,1800,2300,2800,3300,3800],[664,650,676,650,664,690,660,684,656])
P.poly([(riv(y)-38,y) for y in Y]+[(riv(y)+38,y) for y in Y[::-1]],(126,150,170))          # the banks: low, snowy, a little darker
P.poly([(riv(y)-30,y) for y in Y]+[(riv(y)+30,y) for y in Y[::-1]],ICE)
P.line([(riv(y)-4,y) for y in Y],(188,206,220),1.6)                                           # the pressure crack down the middle
# open water: where the warm mine water comes in (below the adit stream's mouth) and at the rapids under the old road bridge
P.poly([(riv(y)-12+6*math.sin(y/40),y) for y in range(1800,2161,20)]+[(riv(y)+10,y) for y in range(2160,1799,-20)],LEAD)
P.poly([(riv(y)-14,y) for y in range(260,381,20)]+[(riv(y)+16,y) for y in range(380,259,-20)],LEAD)
# the far bank: tundra flats and spruce stands (east of the river)
for (x,y,rx,ry) in ((850,180,30,70),(840,620,36,90),(856,1120,26,60),(846,1560,34,80),(852,2440,30,100),(842,2980,36,70),(850,3560,30,90),(846,3960,34,60)):
    P.poly(oval(x,y,rx,ry),SPRUCE)
# ---- the Jernberg: the iron mountain along the west side (high ground); the pit is cut into its east flank
crest=periodic([0,500,1000,1350,1700,1950,2250,2600,2900,3300,3700],[210,190,220,250,280,350,360,330,250,190,200])
P.poly([(-12,y) for y in (Y[0],)]+[(crest(y),y) for y in Y]+[(-12,Y[-1])],(176,188,202))         # its lower flank (shadowed slope)
P.poly([(-12,-200)]+[(crest(y)*.72,y) for y in Y]+[(-12,H+200)],(204,214,224))                 # the upper slope
P.line([(crest(y)+4,y) for y in Y],ROCK,14)                                                    # its steep east face: dark rock
P.poly([(-12,-200)]+[(crest(y)*.42,y) for y in Y]+[(-12,H+200)],(240,245,249))                 # the summit ridge (wind-scoured, bright)
for pts in ([(40,300),(120,330),(170,380)],[(30,700),(110,760),(170,800)],[(40,3500),(110,3560),(160,3620)],[(30,3900),(100,3960),(170,4010)]):
    P.line(spline(pts),ROCK,3)                                                                  # rock ribs down its flank
# spruce on the mountain's lower slopes (in stands, hand-placed)
for (x,y,rx,ry) in ((260,140,30,60),(250,560,26,80),(270,3640,30,70),(250,3980,26,50),(236,3200,20,46)):
    P.poly(oval(x,y,rx,ry),SPRUCE)
# ---- 3 the open pit: benches stepping down to a frozen pit lake; the haul road spirals out to the crusher at the rim
pc=(200,2250)
for k,(rx,ry) in enumerate(((165,330),(140,290),(116,250),(92,208),(68,166))):
    P.poly(oval(pc[0],pc[1],rx,ry,n=60),(BENCH,ROCK)[k%2],(40,48,62),1)
P.poly(oval(pc[0],pc[1]+10,46,120,n=60),PITLAKE,(50,70,80),1)
hr=[(pc[0]+rx*math.cos(math.radians(a)),pc[1]+ry*math.sin(math.radians(a))) for a,rx,ry in
    [(a,165-a*0.11,330-a*0.22) for a in range(0,560,20)]]
P.line(hr[::-1],(150,140,128),4)
P.line([hr[0],(350,2250),(372,2330)],(150,140,128),5)                                          # out over the rim to the crusher
P.poly(box(150,2080,22,12,30),RUSTY,(20,20,20),.8); P.poly(box(270,2400,26,14,-20),(170,120,50),(20,20,20),.8)   # the shovel, a haul truck, left on the benches
# ---- the spoil heaps: flat-topped dumps of waste rock below the pit, scrub growing on them
for (x,y,rx,ry) in ((150,2760,120,110),(140,3060,100,100)):
    P.poly(oval(x,y,rx+10,ry+10),(90,84,82)); P.poly(oval(x,y,rx,ry),SPOIL)
for (x,y,rx,ry) in ((120,2740,30,20),(176,2800,24,16),(130,3080,28,22)): P.poly(oval(x,y,rx,ry),SCRUB)
# ---- 4 the mill: the concentrator stepped down the hill, the conveyor gallery up to the crusher at the pit rim
P.poly(box(380,2350,40,40),DARKR,(20,20,20),1)                                                  # the crusher
P.line([(380,2370),(392,2560)],(70,74,86),6)                                                    # the conveyor gallery
for k in range(5):
    P.poly(box(400+k*20,2590+k*52,104,48),ROOF if k else (40,40,48),(24,24,30),1)              # five roofs, the top one fallen in
P.poly(box(410,2600,40,20),(110,120,134),(24,24,30),.6)
P.poly(box(546,2780,34,34),DARKR,(20,20,20),1); P.circle(546,2780,10,(90,96,110),(20,20,20),1)  # the concentrate silo
P.line([(486,2780),(530,2780)],(70,74,86),5); P.line([(546,2800),(rail(2830)-30,2830)],(70,74,86),5)
# ---- 5 the tailings dam: the mill's ground rock piped south into a pond held by an earth dam; flat, frozen, pale, rust at the edges
td=spline([(330,2980),(470,2930),(600,2970),(620,3140),(610,3360),(560,3520),(420,3560),(320,3480),(300,3240)],True)
P.poly(td,(150,110,84),(150,110,84),14); P.poly(td,TAIL)
P.line(spline([(330,3500),(440,3600),(570,3560),(624,3380),(632,3150)]),(150,156,168),12)        # the dam wall on its downhill sides
P.line([(470,2830),(470,2950)],(90,90,96),3)                                                     # the tailings pipe
for (x,y,rx,ry) in ((340,3000,26,18),(600,3000,20,26),(330,3420,22,30),(590,3460,24,18)): P.poly(oval(x,y,rx,ry),SCRUB)   # willow coming back at its edges
P.line(spline([(330,3300),(420,3250),(520,3280),(600,3220)]),(150,146,136),1.4,dash=(5,5))       # the caribou's trail across it
# ---- the Ore Line and the yard: the main line the whole loop; sidings fan out under the loadout; wagons left standing, birch between the tracks
RL=[(rail(y),y) for y in Y]
P.line(RL,(30,30,36),6); P.line(RL,(150,120,100),2.6)
for dx in (-22,-40,-58):
    sd=[(rail(2700)-4,2700)]+[(rail(y)+dx,y) for y in range(2760,3241,20)]+[(rail(3300)-4,3300)]
    P.line(sd,(30,30,36),5); P.line(sd,(150,120,100),2)
for k in range(8): P.poly(box(rail(2870+k*32)-40,2870+k*32,10,26),(RUSTY,(110,72,56))[k%2],(20,20,20),.6)   # a rake of ore wagons
P.poly(box(rail(3150)-58,3150,10,26,40),RUSTY,(20,20,20),.6)                                          # one tipped over
for (x,y,rx,ry) in ((rail(3060)-30,3060,16,40),(rail(3220)-50,3220,14,30)): P.poly(oval(x,y,rx,ry),SCRUB)
P.poly(box(rail(2720)-70,2720,40,22),(110,110,118),(20,20,20),1)                                      # the station
# ---- 6 shaft No. 1 and the adit: the headframe and winder house; warm mine water draining from the adit keeps a steaming pool and a stream open
P.poly(box(376,1690,46,34),BRICK,(20,20,20),1)                                                      # the winder house
P.poly(box(420,1690,22,22),(60,60,70),(20,20,20),1); P.line([(398,1690),(420,1690)],(40,40,48),2)    # the headframe
P.poly(oval(352,1820,18,12),(14,30,40)); P.poly(box(340,1820,10,14),(30,30,36),(20,20,20),1)          # the adit portal + its pool
adit=spline([(352,1820),(420,1860),(500,1850),(580,1880),(rail(1900),1900),(riv(1900)-20,1910)])
P.line(adit,(40,60,70),8); P.line(adit,LEAD,5)
for (x,y) in ((360,1810),(440,1855),(540,1855)): P.poly(oval(x,y-6,14,8),STEAM)
# ---- 7 the company town: three rows on terraces along the contours; church, school, canteen; the manager's house on its knoll
def house(x,y,w,h,col,deg=0,lit=False):
    P.poly(box(x+2,y+3,w,h,deg),(20,30,50,110)); P.poly(box(x,y,w,h,deg),col,(24,24,30),.7)
    if lit: P.circle(x,y,2,AMBER)
road=spline([(rail(3700)-44,3700),(646,3540),(650,3250),(646,3000),(612,2840),(590,2700),(500,2500),(480,2200),(500,1960),(470,1700),(520,1500),(560,1200),(560,900),(560,700),(600,560)])
P.road(road,4.4,ROAD)
fallen=((0,2),(1,0),(1,4),(2,1),(2,3))
for r,x0 in enumerate((350,420,490)):
    row=[(x0+10*math.sin(y/180),y) for y in range(960,1441,60)]
    P.line(row,ROAD,2.4)
    for i,(x,y) in enumerate(row[:-1]):
        if (r,i)==(2,7): continue
        house(x-16,y+26,14,44,(70,70,78) if (r,i) in fallen else ROOF,0)
        if (r,i) in fallen: P.poly(box(x-16,y+26,8,20),(30,30,36))
house(390,880,30,40,WHITE); P.poly(box(390,856,10,10),(110,120,134),(20,20,24),.8)                   # the church
house(470,890,50,26,(150,140,120)); house(540,1000,40,30,(150,140,120))                              # the school, the canteen
house(280,1020,40,30,(150,120,110),10)                                                               # the manager's house on its knoll
P.line(spline([(560,1000),(470,1000),(380,1020),(290,1030)]),ROAD,2.4)
for (x,y,rx,ry) in ((330,1180,16,30),(460,1250,14,24),(400,1400,18,20),(530,1320,12,22)): P.poly(oval(x,y,rx,ry),SCRUB)   # birch in the old gardens
# ---- 8 the caretaker's cabin: the one lived-in house, by the road at the foot of the town -- smoke, a lit window, a woodpile, the snowcat
house(590,1500,30,22,(150,90,60),0,True); P.poly(box(590,1525,26,6),(110,80,56)); P.poly(box(626,1500,16,10),(200,120,40),(20,20,20),.8)
P.poly(spline([(584,1494),(570,1460),(548,1440),(560,1470)],True),STEAM)
P.line(spline([(612,1520),(630,1560),(650,1600),(670,1640)]),(150,160,172),1.2,dash=(3,3))          # footprints / ski track to the river
# ---- 9 the power station by the river: brick hall, two cold chimneys, coal yard, switchyard; one small diesel shed still running
P.poly(box(616,560,70,130),BRICK,(20,20,20),1)
for y in (494,530): P.circle(570,y,11,(60,56,56),(20,20,20),1); P.circle(570,y,5,(20,20,24))
P.poly(oval(520,640,40,30),(84,86,92)); P.poly(oval(520,640,30,20),(150,156,164))                     # the coal yard, snowed over
for i in range(3):
    for j in range(3): P.poly(box(470+i*16,440+j*16,6,6),(70,74,86),(20,20,20),.5)                     # the switchyard
P.poly(box(660,700,22,16),(110,110,118),(20,20,20),1); P.circle(660,700,2.4,AMBER)
P.line([(rail(620),620),(560,640)],(30,30,36),4)                                                       # the coal spur
# ---- the power line from the station along the bench to the town, the shaft and the mill (pylons, wires down in places)
pl=[(470,520),(450,760),(420,1000),(400,1250),(400,1500),(410,1700),(440,1960),(450,2200),(440,2460)]
for i,(x,y) in enumerate(pl):
    P.poly(box(x,y,8,8,45),(60,64,76),(20,20,24),.6)
    if i and i!=5: P.line([pl[i-1],(x,y)],(90,96,110),1)
# ---- the explosives magazine, well away from the town: two bunkers in a berm
P.poly(oval(330,330,40,30),(170,180,192)); P.poly(box(320,320,14,10),(90,90,96),(20,20,20),.8); P.poly(box(344,342,14,10),(90,90,96),(20,20,20),.8)
P.line(spline([(330,360),(400,420),(470,520)]),ROAD,2)
# ---- the old north road and its bridge: the piers still stand in the rapids, the deck is gone
P.road(spline([(600,560),(640,420),(riv(320)-50,330)]),3.4,ROAD); P.road(spline([(riv(320)+50,310),(870,280),(910,260)]),3.4,ROAD)
for dx in (-18,4,26): P.poly(box(riv(320)+dx,320,6,14),(70,74,86),(20,20,20),.8)
# ---- the fen: a frozen bog with willow on the bench below the mountain
P.poly(spline([(300,700),(380,660),(420,760),(360,840),(290,800)],True),(186,196,190))
for (x,y,rx,ry) in ((330,720,14,10),(380,780,12,16),(350,820,10,8)): P.poly(oval(x,y,rx,ry),SCRUB)
# ---- 10 the radio mast on the summit: the weather station still reports; its beacon blinks
P.circle(120,1260,6,RED,(20,20,20),1.2); P.line([(120,1260),(170,1300)],ROAD,2); P.poly(box(176,1306,16,12),(110,110,118),(20,20,20),.8)
# ---- 11 the airstrip on the bench south of the dam: gravel strip drifted over, hangar, windsock; willow at its south end
P.poly(box(450,3910,40,560),(190,196,204),(150,156,166),1)
for y in range(3660,4170,60): P.line([(450,y),(450,y+26)],(150,156,166),1.4)
P.poly(box(380,3770,44,30),(110,120,134),(20,20,20),1); P.circle(410,3720,3,(220,120,60))
for (x,y,rx,ry) in ((450,4160,30,22),(430,4190,20,14)): P.poly(oval(x,y,rx,ry),SCRUB)
P.snapshot()
# ---- the flight lane (calm ground mostly: the airstrip, the dam, the town's snow and the bench)
P.line([(448,y) for y in range(0,H,20)],(255,225,60,200),2.2,dash=(16,14))
def site(x,y,kind):
    col={'pad':(255,120,90),'piece':(255,255,255),'life':(120,220,255)}[kind]
    P.circle(x,y,34,None,col+(220,),1.4)
    if kind=='pad': P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],col,(0,0,0),1)
    elif kind=='life': P.circle(x,y,8,col,(0,0,0),1)
    else: P.poly(box(x,y,16,16),col,(0,0,0),1)
for x,y,k in ((470,3150,'pad'),(540,4050,'pad'),(380,240,'pad'),(520,1740,'piece'),(380,600,'piece'),(560,3820,'piece'),(820,820,'piece'),(820,2760,'piece'),
              (420,3380,'life'),(830,1880,'life'),(90,2650,'life')):
    site(x,y,k)
for n,x,y in ((1,rail(2200)-30,2200),(2,60,1200),(3,200,2250),(4,460,2640),(5,520,3320),(6,400,1760),(7,440,1150),(8,620,1460),(9,620,470),(10,120,1300),
              (11,500,3980),(12,riv(1980)+44,1980),(13,riv(320)+44,380),(14,90,2900),(15,330,290)):
    P.mark(n,x,y)
P.name('THE JERNBERG',110,1650,20,(40,60,90),90); P.name('THE PIT',200,2050,18); P.name('TAILINGS',470,3420,18,(60,60,70)); P.name('JERNBERG TOWN',430,940,18)
P.name('RIVER JERN',riv(2600)+2,2600,15,(30,50,80),90); P.name('ORE LINE',rail(1200)-14,1200,15,(255,225,60),90); P.name('AIRSTRIP',450,3820,15,(60,60,70),90)
leg=[(1,'The Ore Line.','The railway the whole loop along the river\'s west bank, south (downstream) to the coast: the line that ends at Port Halvard\'s ore quay (Frost v2). The yard and its sidings fan out under the loadout.'),
(2,'The Jernberg.','The iron mountain: the high ground down the whole west side, a bright wind-scoured summit ridge, a steep dark-rock east face, rock ribs, spruce on its lower slopes.'),
(3,'The open pit.','Cut into the mountain\'s east flank: benches stepping down to a frozen pit lake; the haul road spirals out to the crusher on the rim; a shovel and a haul truck left where they stopped.'),
(4,'The mill.','The concentrator, five roofs stepped down the hill under the conveyor gallery from the crusher; the top roof has fallen in. Concentrate silo and its conveyor to the loadout over the sidings.'),
(5,'The tailings dam.','The mill\'s ground rock, piped south into a pond held by an earth dam on its downhill sides: flat, frozen, pale, rust-stained at its edges, willow coming back round it. The caribou cross it on their own trail.'),
(6,'Shaft No. 1 + the adit.','The headframe and its brick winder house at the mountain\'s foot. Below them the adit still drains warm mine water: a steaming pool at the portal, a stream that never freezes running down to the river.'),
(7,'Jernberg town.','The company town: three rows of barracks on terraces along the contours, the church, the school, the canteen, the manager\'s house on its knoll. Dark; snow to the sills; some roofs fallen in; birch in the gardens.'),
(8,'The caretaker\'s cabin.','The one lived-in house, by the road at the foot of the town: stove smoke, a lit window, a woodpile, the snowcat, a ski track down to the river.'),
(9,'The power station.','By the river: brick hall, two cold chimneys, the coal yard snowed over, the switchyard. One small diesel shed still runs (an amber light): it keeps the cabin and the mast going.'),
(10,'The radio mast.','On the summit: the weather station still reports; its red beacon blinks.'),
(11,'The airstrip.','The company\'s gravel strip on the bench south of the dam, drifted over; the hangar, the windsock; willow taking its south end.'),
(12,'The warm lead.','Where the adit stream comes in the river never freezes: black water, steam. Ducks winter on it; the fox hunts its edge.'),
(13,'The rapids + the old bridge.','Open water round the piers of the old north road\'s bridge; its deck is gone.'),
(14,'The spoil heaps.','Flat-topped dumps of waste rock below the pit, scrub growing on them; the foxes\' dens.'),
(15,'The magazine.','Two explosives bunkers in a berm, well away from the town. Beside them the fen, a frozen bog with willow; the power line (pylons, wires down in places) runs from the power station along the bench to the town, the shaft and the mill.'),
(None,'Flight lane',((255,225,60),'the middle third: the airstrip, the dam, the town\'s snow, the bench.')),
(None,'Ground',(SNOW,'snow; paler up the mountain; dark = rock and pit benches; blue = river ice; black = open water; tan = tailings; grey-green = scrub; dark green = spruce.')),
(None,'Prop sites',((255,255,255),'ringed: square = a dealt standing piece where it belongs (relay, depot, convoy on the flats); diamond = elite launch site (the dam, the airstrip, the bench); dot = life (caribou on the dam, a fox at the spoil, ducks on the warm lead). The ring is the keep-out: nothing moving crosses a painted building.')),
]
notes=['The ground keeps Frost\'s palette (blue-grey ice, white snow, dark rock). Colour only in rust (the iron: wagons, the stained tailings, the pit\'s walls), brick, the cabin\'s amber window, the mast\'s red light.','Engine: Frost v3 becomes a two-column 896 x 4096 loop like v2 (today a 448 x 896 tile repeated).']
P.save(sys.argv[1],'FROST v3  Jernberg, the mine at the head of the Ore Line  -  layout sketch v1','Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: the mountain to the west, the river to the east.',leg,notes,cut=1580)
