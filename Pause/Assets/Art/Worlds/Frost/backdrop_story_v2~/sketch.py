import math, sys
from kit import *
SEA=(12,28,54); LEAD=(7,16,36); FAST=(150,176,196); PACK=(118,148,172); SNOW=(212,224,232); HIGH=(232,240,244); ROCK=(66,80,102); SHELF=(184,212,228)
BEACH=(112,118,124); QUAY=(128,136,146); ROAD=(88,96,110); AMBER=(255,196,90); RED=(196,70,58); MUST=(220,172,70); TEAL=(60,150,150); BLUE=(70,112,186); WHITE=(236,238,236); ORE=(120,62,48)
P=Plan(PACK)
cst=periodic([0,150,400,800,1050,1500,1750,1900,2250,2700,2900,3050,3250,3550,3720,3950],[472,440,335,305,365,385,435,330,292,300,400,455,345,330,430,482])
ch=periodic([0,600,1200,1800,2350,2900,3500],[660,620,650,700,668,706,672])
Y=list(range(-200,H+201,20))
# ---- sea: pack ice east of the ship channel (floes, leads), fast ice between the channel and the shore ------------
for pts in ([(700,60),(760,200),(880,260)],[(760,420),(840,560),(800,760),(880,900)],[(720,980),(800,1100),(770,1300)],[(770,1500),(850,1640),(820,1860),(890,2000)],
            [(760,2150),(830,2300),(800,2520)],[(780,2700),(860,2820),(830,3040),(890,3200)],[(740,3300),(810,3460),(790,3700)],[(760,3820),(850,3900),(830,4050)],
            [(720,640),(790,700)],[(740,1760),(800,1700)],[(760,2600),(840,2560)],[(750,3560),(830,3600)],[(820,1200),(890,1150)],[(800,2380),(880,2420)]):
    P.line(spline(pts),SEA,5)
P.poly([(cst(y)-4,y) for y in Y]+[(ch(y),y) for y in Y[::-1]],FAST)
for pts in ([(520,420),(560,640),(540,900)],[(560,1080),(600,1300),(570,1560)],[(600,2560),(630,2700),(610,2900)],[(540,3180),(580,3360),(550,3600)],[(590,60),(610,250)]):
    P.line(spline(pts),(196,214,226),2.4)                                              # pressure ridges
chan=[(ch(y),y) for y in Y]
P.line(chan,(60,84,112),58); P.line(chan,LEAD,44)                                      # the icebreaker's channel: dark water, brash ice at its edges
# ---- land: snow slope rising west; rock where it is steep -----------------------------------------------------------
land=[(-12,-200)]+[(cst(y),y) for y in Y]+[(-12,H+200)]
P.poly(land,SNOW)
P.poly([(-12,-200)]+[(cst(y)*.45-20,y) for y in Y]+[(-12,H+200)],HIGH)                 # the high ground inland
for y0,y1 in ((180,1060),(3200,3640)):                                                 # shingle beaches
    P.line([(cst(y)-10,y) for y in range(y0,y1,20)],BEACH,16)
# the fjord: cut into the land between cliffs, frozen
fj=spline([(420,1120),(310,1180),(210,1248),(120,1268),(74,1300),(120,1334),(210,1342),(310,1404),(420,1466),(470,1300)],True)
P.poly(fj,ROCK,ROCK,22); P.poly(fj,FAST)
P.poly([(cst(y)+9,y) for y in range(1100,1481,20)]+[(540,1480),(540,1100)],FAST)
P.line(spline([(100,1300),(220,1296),(330,1300),(450,1296)]),(120,150,176),3)           # the tide crack down its middle
# the south headland: cliffs on its seaward faces
P.line([(cst(y)-6,y) for y in range(2900,3221,20)],ROCK,18)
P.line([(cst(y)-6,y) for y in range(1500,1761,20)],ROCK,12)
P.line([(cst(y)-6,y) for y in range(1040,1121,20)],ROCK,12)
# the ice shelf: the glacier's tongue, pushed out over the old coast road; its front calves into the sea
sh=spline([(-12,3690),(200,3650),(400,3690),(500,3800),(520,3960),(510,4130),(470,4230),(330,4290),(150,4300),(-12,4290)],True)
P.poly(sh,(120,160,190),(120,160,190),10); P.poly(sh,SHELF)
for k in range(7): P.line(spline([(40+k*62,3740+k*8),(70+k*62,3900),(50+k*62,4100),(80+k*60,4240)]),(130,176,206),1.6)
for pts in (box(590,3900,60,44,20),box(600,4060,44,34,-12)): P.poly(pts,SHELF,(120,160,190),2)   # tabular bergs it has calved, frozen into the fast ice
# ---- the harbour ---------------------------------------------------------------------------------------------------
smole=spline([(408,2896),(486,2790),(548,2650),(582,2520),(588,2420)]); nmole=spline([(446,1836),(516,1950),(560,2090),(570,2250)])
basin=[(cst(y),y) for y in range(1840,2901,20)]+smole+[(640,2400),(640,2270)]+nmole[::-1]
P.poly(basin,LEAD)
P.poly([(588,2420),(ch(2350),2400),(ch(2330),2290),(570,2250)],LEAD)                    # the channel's branch through the entrance
P.poly(spline([(320,1900),(420,1880),(470,1990),(380,2010)],True),(40,58,86)); P.poly(spline([(330,2830),(400,2700),(470,2720),(420,2850)],True),(40,58,86))   # new ice skinning over the quiet corners
for mo in (smole,nmole): P.line(mo,(30,36,50),17); P.line(mo,QUAY,12)
P.circle(588,2420,9,RED,(20,20,20),1); P.circle(588,2420,3,AMBER); P.circle(570,2250,9,(60,150,90),(20,20,20),1); P.circle(570,2250,3,AMBER)
# quay line along the west shore
ql=[(cst(y)+4,y) for y in range(1930,2841,20)]
P.line(ql,(30,36,50),20); P.line(ql,QUAY,15)
def ship(x,y,l,w,deg,hull,sup=WHITE):
    pts=rot([(-l/2,-w/2),(l/2-w*.7,-w/2),(l/2,0),(l/2-w*.7,w/2),(-l/2,w/2)],0,0,deg); pts=[(a+x,b+y) for a,b in pts]
    P.poly([(a+3,b+4) for a,b in pts],(0,0,10,120)); P.poly(pts,hull,(16,16,20),1); P.poly(box(x-l*.28*math.cos(math.radians(deg)),y-l*.28*math.sin(math.radians(deg)),w*.8,w*.7,deg),sup,(16,16,20),.6)
def house(x,y,w,h,col,deg=0,lit=True):
    P.poly(box(x+2,y+3,w,h,deg),(20,30,50,110)); P.poly(box(x,y,w,h,deg),col,(24,24,30),.7)
    if lit: P.circle(x,y,1.8,AMBER)
# fuel depot on the north point, away from the town; tanker jetty on the inside of the north mole
P.poly(box(404,1770,96,112,-20),(170,180,188),(90,100,112),1.5)
for (x,y) in ((384,1736),(420,1750),(378,1780),(414,1796),(396,1826),(432,1812)): P.circle(x,y,14,WHITE,(60,70,84),1)
P.line([(446,1836),(430,1800)],(190,150,60),2); P.line(offset(nmole[:22],5),(190,150,60),1.6)
P.line([(500,1940),(470,1975)],QUAY,7); ship(452,2000,74,18,-54,(150,60,50))
# the fish quay: three finger piers, the trawlers frozen in between them; the cannery behind with its stack
for k,y in enumerate((1990,2060,2130)):
    P.line([(cst(y),y),(cst(y)+62,y+6)],QUAY,7)
    ship(cst(y)+34,y+24,40,12,8,(BLUE,RED,TEAL)[k]); ship(cst(y)+40,y+44,36,11,4,(MUST,WHITE,RED)[k],(60,70,84))
for k,y in enumerate((2000,2090)): house(248-k*6,y,36,78,RED,-4,False)
P.circle(214,2046,6,(70,70,80),(20,20,20),1); P.poly(spline([(214,2040),(190,2010),(150,1996),(170,2024)],True),(220,226,232,150))
# the slip: a hull hauled out
P.line([(cst(2230)-40,2228),(cst(2230)+40,2236)],(60,66,80),14); ship(cst(2230)-12,2231,54,14,6,(90,96,110),(60,70,84))
# the cargo quay: three gantry cranes, the container stacks, a freighter alongside (frozen in)
for y in (2340,2420,2500): P.poly(box(cst(y)-8,y,30,16),MUST,(20,20,20),1); P.line([(cst(y)-8,y),(cst(y)+44,y)],MUST,3.4)
for i in range(3):
    for j in range(4): P.poly(box(222+i*20,2330+j*52,16,40),((RED,BLUE,TEAL),(MUST,RED,WHITE),(TEAL,MUST,BLUE),(BLUE,WHITE,RED))[j][i],(20,20,24),.6)
ship(cst(2420)+34,2420,150,26,90,BLUE)
# the ore quay: the railway down the valley, the balloon loop round the stockpiles, the loader, a bulk carrier at the berth
railway=spline([(-20,2600),(60,2640),(140,2700),(200,2760),(236,2820),(200,2868),(140,2850),(140,2770),(200,2700)])
P.line(railway,(30,30,36),5); P.line(railway,(150,120,100),2.4); P.line(railway,(230,230,230),.8,dash=(3,4))
for (x,y,r) in ((176,2800,17),(204,2836,13),(166,2834,11)): P.circle(x,y,r,ORE,(60,30,24),1)
P.line([(196,2790),(cst(2700)+30,2700)],(70,74,86),5); P.poly(box(cst(2700)+30,2700,16,16),MUST,(20,20,20),1)
ship(cst(2690)+36,2690,170,28,90,(40,40,48),(200,90,60))
house(250,2600,60,22,(96,110,130),0)                                                   # the rail station
# ---- the town, climbing the slope behind the quays: rows along the contours, the church, the road over the pass ----
cols=(RED,MUST,TEAL,BLUE,WHITE,RED,(120,90,150),MUST)
for r,(x0,dark) in enumerate(((176,()),(146,(2,7)),(116,(0,1,5,9)),(88,(1,2,3,6,8,10)))):
    row=spline([(x0+26,2190-r*8),(x0+6,2290),(x0,2400),(x0+8,2500),(x0+30,2570+r*6)],n=4)
    P.line(row,ROAD,3)
    for i,(x,y) in enumerate(row[:-1]):
        if x<74: continue
        b=row[i+1]; ang=math.degrees(math.atan2(b[1]-y,b[0]-x))
        house(x-12,y+10,18,13,cols[(i+r*3)%8] if i not in dark else (120,130,146),ang,i not in dark)
house(104,2130,22,34,WHITE,10); P.poly(box(104,2108,10,10,10),(70,150,150),(20,20,24),.8)                # the church on its knoll
pass_=spline([(262,2180),(200,2150),(140,2180),(170,2110),(110,2070),(70,2020),(-20,2000)])
P.line(pass_,ROAD,4.4)
# the coast road: town -> fuel depot -> over the fjord narrows -> the old hamlet -> under the glacier
cr=spline([(262,2180),(290,1960),(350,1840),(330,1640),(250,1500),(214,1370),(214,1230),(250,1080),(250,800),(280,560),(330,330),(368,226)])
P.line(cr,ROAD,4.4)
P.line([(214,1356),(214,1240)],(30,36,50),10); P.line([(214,1356),(214,1240)],QUAY,6)                    # the fjord bridge
# the old hamlet on the north beach: boat sheds, boats hauled out
for k,(x,y) in enumerate(((236,640),(250,690),(232,740),(256,790),(270,620),(282,730))): house(x,y,17,13,cols[k],6,k in (1,3))
for (x,y) in ((300,660),(312,760)): ship(x,y,24,8,-20,(150,110,70),(110,80,50))
# the ice road: the winter track over the fast ice from the hamlet to the harbour
ir=spline([(318,700),(430,820),(500,1100),(520,1400),(500,1650),(520,1800)])
P.line(ir,(60,86,124),2.6,dash=(9,6))
# the fish camp on the fjord ice; the old whaling station on the south beach; the lighthouse; the radar
for (x,y) in ((330,1262),(352,1280),(322,1318)): house(x,y,12,10,(RED,MUST,TEAL)[(x+y)%3]); 
for (x,y) in ((346,1306),(366,1326)): P.circle(x,y,3,LEAD)
for (x,y) in ((250,3380),(272,3420),(244,3450)): P.circle(x,y,10,(120,70,50),(50,30,24),1)
P.line([(300,3400),(360,3410)],(70,74,86),8); house(214,3410,40,20,(96,90,90),8,False)
for (x,y) in ((300,3470),(316,3500),(290,3520)): P.line(oval(x,y,10,6,30,a0=180,a1=360),WHITE,1.6)
P.circle(446,3056,10,WHITE,(20,20,20),1.2); P.circle(446,3056,4,AMBER); P.poly(oval(446,3056,70,70,0,a0=-50,a1=40)+[(446,3056)],(255,220,120,50))
house(350,3010,30,24,(150,160,172),0); P.circle(336,2990,11,WHITE,(60,70,84),1)
# the icebreaker, stopped in her own channel off the entrance; the last convoy that did not get out
ship(ch(2110),2110,110,26,92,(210,70,40),WHITE)
P.snapshot()
# ---- the flight lane: the basin, the entrance, the channel
P.line(chan,(255,225,60,220),2.2,dash=(16,14))
# ---- prop sites
def site(x,y,kind):
    col={'pad':(255,120,90),'piece':(255,255,255),'life':(120,220,255)}[kind]
    P.circle(x,y,34,None,col+(220,),1.4)
    if kind=='pad': P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],col,(0,0,0),1)
    elif kind=='life': P.circle(x,y,8,col,(0,0,0),1)
    else: P.poly(box(x,y,16,16),col,(0,0,0),1)
for x,y,k in ((160,430,'piece'),(800,1400,'piece'),(790,2900,'piece'),(120,3120,'pad'),(540,3420,'pad'),(160,960,'pad'),(510,1250,'piece'),(330,1690,'piece'),
              (800,330,'life'),(600,3250,'life'),(560,2900,'piece'),(90,2440,'piece')):
    site(x,y,k)
for n,x,y in ((1,ch(3400)+60,3400),(2,446,3120),(3,520,2740),(4,440,2560),(5,150,2800),(6,250,2470),(7,380,2130),(8,470,1730),(9,104,2070),(10,250,2640),
              (11,ch(2110)+60,2110),(12,400,1300),(13,170,1340),(14,200,700),(15,440,1000),(16,300,3930),(17,330,3440),(18,290,3030),(19,790,3600)):
    P.mark(n,x,y)
P.name('FAST ICE',560,3560,18,(30,50,80)); P.name('PACK ICE',800,3760,18,(220,235,245)); P.name('THE BASIN',440,2300,20); P.name('PORT HALVARD',150,2660,20)
P.name('THE FJORD',300,1420,18); P.name('ICE SHELF',260,3800,22,(40,80,120)); P.name('NORTH BEACH',170,300,18); P.name('SOUTH BEACH',200,3560,18); P.name('SHIP CHANNEL',ch(900)+36,900,15,(255,225,60),90)
leg=[(1,'The ship channel.','A dark lead the icebreaker keeps cut through the ice, along the whole coast: fast ice (smooth, shore-bound) to landward, pack ice (floes, leads) to seaward. A branch turns in through the harbour entrance.'),
(2,'The south headland + lighthouse.','Rock cliffs to seaward; the light still turns. The radar post (18) stands on its top.'),
(3,'The south mole.','Springs from the headland and curves round the basin; red light at its head. The north mole (green light) closes the other side.'),
(4,'The basin + the cargo quay.','Open black water the tugs keep moving; three gantry cranes, container stacks in real liveries, a freighter frozen in alongside.'),
(5,'The ore quay + the railway.','Why the port exists: the line comes down the valley from the inland mines (Frost v3), loops round the red ore stockpiles; the loader reaches a bulk carrier at the berth.'),
(6,'Port Halvard, the town.','Rows of painted houses along the contours of the slope behind the quays. Lit windows low down; the upper rows are dark (the half that left).'),
(7,'The fish quay + cannery.','Finger piers, trawlers frozen in between them, two long red sheds, a stack with steam.'),
(8,'The fuel depot.','Tanks in a bund on the north point, away from the town; pipeline along the mole to the tanker jetty.'),
(9,'The church on its knoll.',''),
(10,'The pass road + the station.','The road zigzags up and over inland; the rail station at the foot of the town.'),
(11,'The icebreaker.','Stopped in her own channel off the entrance. Not under way: held by the ice she is cutting.'),
(12,'The fjord + the fish camp.','A frozen arm of the sea between cliffs; huts and fishing holes on its ice.'),
(13,'The fjord bridge.','The coast road crosses the narrows.'),
(14,'The old hamlet.','Boat sheds and hauled-out boats on the north beach: what was here before the port.'),
(15,'The ice road.','The winter track over the fast ice from the hamlet to the harbour.'),
(16,'The ice shelf.','The glacier\'s tongue. It has come down over the coast road and calves tabular bergs into the fast ice.'),
(17,'The whaling station.','Ruined try-pots, a slip and whale bones on the south beach: the first settlement.'),
(18,'The radar post.',''),
(19,'Pack ice.','Floes and leads, drifting ground: the bears\' and seals\' country.'),
(None,'Flight lane',((255,225,60),'the ship channel (with the basin and its entrance).')),
(None,'Ground',(SNOW,'snow land;')),(None,'',(ROCK,'cliff;')),(None,'',(FAST,'fast ice;')),(None,'',(PACK,'pack ice;')),(None,'',(LEAD,'open water.')),
(None,'Prop sites',((255,255,255),'ringed: square = a standing piece where it belongs (relay on the hill, refinery at the depot, rig in the pack, convoy on the ice road, crashed plane on the snowfield); diamond = elite launch site (flat snow or fast ice); dot = seals / bears on the ice. Whales only in the channel and basin. The ring is the keep-out for whales, floes and wanderers.')),
]
notes=['The ground keeps Frost\'s own palette (navy sea, blue-grey ice, white snow). All colour is in the props: hull and roof liveries, nav lights, lit windows.','Needs one engine change: Frost v2 becomes a two-column 896 x 4096 loop like the other worlds (today it is a 448 x 896 tile repeated).']
P.save(sys.argv[1],'FROST v2  Port Halvard, the ice-bound coast  -  layout sketch v1','Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: land to the west, sea to the east, one continuous coast.',leg,notes,cut=1620)
