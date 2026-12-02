"""Ember v1 story loop, layout sketch: "Caldera Fields -- Hearthwell, the drowned concession" (story.md beside this file).
python3 sketch.py <out.png>   (needs ../../src~/story_sketch on PYTHONPATH for kit.py). Hand-set coordinates only: no noise, no random."""
import math, sys
from kit import *
BASALT=(38,34,34); ASH=(98,91,84); BENCH=(60,55,54); SCARP=(16,14,14); RIM=(84,76,70); SCREE=(66,60,56)
LAVA=(255,150,40); LAVA2=(235,100,30); HOT=(255,220,120); CRUST=(66,34,26); SEAM=(235,115,40); TIP=(255,120,40)
RAIL=(176,168,156); TIE=(110,100,92); RUST=(150,82,52); STEEL=(118,118,122); CONC=(150,145,135); DOME=(176,170,156)
TERR=(206,176,118); POOL=(150,160,150); STEAM=(220,220,220,170); LAMP=(255,200,90); TRAIN=(120,60,40)
P=Plan(BASALT)
# ---- open ground: the three ash flats -------------------------------------------------------------------------------------
ashflats=spline([(430,380),(620,350),(840,390),(860,560),(800,720),(640,760),(480,720),(420,560)],True)
benchflats=spline([(150,1360),(360,1330),(560,1390),(600,1560),(590,1800),(470,1900),(230,1880),(140,1700)],True)
fissure=spline([(310,2960),(520,2920),(600,3000),(610,3250),(560,3420),(380,3440),(300,3300),(290,3100)],True)
for a in (ashflats,benchflats,fissure): P.poly(a,ASH)
# ---- high ground: the Basalt Bench (east, a raised table with its scarp on the valley side) -------------------------------
bench=[(560,2180),(520,2300),(480,2500),(470,2750),(500,2920),(640,2950),(908,2940),(908,2160)]
P.poly(spline(bench[:6])+[(908,2940),(908,2160)],BENCH)
P.line(spline(bench[:6]),SCARP,5)
# the glass ridge round the pit
P.poly(oval(720,3250,175,150),SCREE)
# ---- the Cauldron: ring wall, crusted lava lake, the boil, the Notch ------------------------------------------------------
CX,CY=400,1050
BX,BY=300,995
P.poly(oval(CX,CY,250,240),SCREE)
P.poly(oval(CX,CY,222,212),RIM)
P.line(oval(CX,CY,205,195),(120,110,100),3)            # the crest
P.poly(oval(CX,CY,180,170),SCREE)
P.poly(oval(CX,CY,160,150),CRUST)
for k in range(9):                                     # the lake's crust plates: seams spoking out from the boil
    a=math.radians(20+k*40); P.line([(BX+18*math.cos(a),BY+18*math.sin(a)),(CX+150*math.cos(a)*.95,CY+140*math.sin(a)*.95)],SEAM,1.4)
P.poly(oval(CX,CY,160,150),None,LAVA2,3)                # the bright margin where crust meets the wall
P.poly(oval(BX,BY,30,24),HOT)                         # the one boil (west of the lane)
# the Notch: a gap in the wall, south-east
nx,ny=CX+205*math.cos(math.radians(48)),CY+195*math.sin(math.radians(48))
P.poly(box(nx,ny,70,60,48),LAVA)
# ---- the Spillway: Notch -> east side -> the bend at the trestle -> west side -> mouth in Cinder Lake --------------------
riv=spline([(nx,ny),(600,1330),(660,1450),(700,1600),(690,1760),(620,1890),(470,2010),(320,2110),(220,2260),(180,2480),(195,2740),
            (185,3000),(160,3250),(170,3450),(205,3620)],n=16)
widths=[(1200,46),(1900,44),(2200,42),(2800,54),(3700,64)]
def wid(y):
    for yy,w in widths:
        if y<=yy: return w
    return 64
for (a,b) in zip(riv,riv[1:]):
    w=wid(a[1]); P.line([a,b],(30,14,10),w+10)       # the valley's dark banks
for (a,b) in zip(riv,riv[1:]):
    w=wid(a[1]); fast=a[1]<2150
    P.line([a,b],LAVA if fast else LAVA2,w)
    if a[1]>2900: P.line([a,b],(150,56,24),w*.8)        # it skins over as it slows (rafts drawn below)
for (a,b) in zip(riv,riv[1:]):
    if a[1]<2150: P.line([a,b],HOT,wid(a[1])*.3)        # bright and fast out of the Notch, under the trestle
# ---- Cinder Lake (across the seam): crust plates, seams, open glow only at the mouth --------------------------------------
south=[(-12,3560),(120,3590),(260,3660),(420,3700),(560,3690),(700,3720),(908,3700)]
north=[(908,300),(720,330),(560,300),(380,330),(200,350),(60,330),(-12,340)]
P.poly(spline(south)+[(908,4300),(-12,4300)],CRUST)
P.poly([(-12,-200),(908,-200)]+spline(north),CRUST)
P.line(spline(south),(130,60,30),3); P.line(spline(north),(130,60,30),3)
plates=[(120,3780,90,50,10),(300,3800,120,60,-8),(500,3840,110,55,15),(220,3930,140,60,5),(460,3980,100,50,-12),(640,4020,130,55,8),
        (120,4060,100,50,-5),(330,4080,90,40,12),(560,60,120,55,-6),(240,110,120,60,9),(420,190,100,50,-10),(700,150,110,50,6),(110,220,80,40,0),
        (800,3980,70,40,10),(820,60,70,40,-8)]
def raft(x,y,w,h,d,i):
    """an irregular crust raft: a polygon whose corners step in and out by a fixed pattern (its index), never an oval"""
    n=7+i%3; pts=[]
    for k in range(n):
        t=2*math.pi*k/n+.3*math.sin(i*1.7+k)
        f=1-.28*abs(math.sin(i*2.3+k*1.9))
        pts.append((x+w/2*f*math.cos(t),y+h/2*f*math.sin(t)))
    return rot(pts,x,y,d)
# the lake is one sheet of black crust broken into rafts: draw the seams as the gaps between big irregular rafts (no outlines)
P.poly(spline(south)+[(908,4300),(-12,4300)],(150,56,24)); P.poly([(-12,-200),(908,-200)]+spline(north),(150,56,24))
for i,(x,y,w,h,d) in enumerate(plates): P.poly(raft(x,y,w*2.1,h*2.6,d,i),(52,28,22))
for i,(x,y) in enumerate(((60,3700),(380,3760),(620,3780),(40,3900),(300,3990),(540,3920),(760,3880),(860,4060),(200,4060),(420,4090),(680,4090),
                          (60,60),(330,40),(460,100),(130,160),(330,170),(600,180),(760,230),(860,140),(470,260),(40,280),(860,30))):
    P.poly(raft(x,y,200,170,i*23,i+20),(52,28,22))
for i,y in enumerate(range(2960,3600,46)):                  # rafts on the river's slow reach
    xr=[q for q in riv if abs(q[1]-y)<12]
    if xr: P.poly(raft(xr[0][0]+(6 if i%2 else -6),y,34,30,i*31,i+50),(52,28,22))
P.poly(spline([(150,3600),(250,3640),(300,3720),(220,3760),(140,3700)],True),LAVA2)   # the mouth: the one open glow
# ---- the Ore Line: railhead in the Glass Pit -> bench -> the High Trestle -> the Cauldron's west foot -> Old Hearthwell -> under the lake
line=spline([(690,3230),(700,3080),(720,2900),(740,2700),(735,2480),(700,2280),(600,2140),(470,2010),(330,1910),(190,1850),(125,1700),
             (115,1450),(120,1250),(115,1050),(120,860),(160,720),(210,600),(250,480),(270,360)],n=16)
def rail(pts):
    for i in range(0,len(pts)-1,2):
        a,b=pts[i],pts[i+1]; tx,ty=b[0]-a[0],b[1]-a[1]; l=math.hypot(tx,ty) or 1
        P.line([(a[0]-ty/l*7,a[1]+tx/l*7),(a[0]+ty/l*7,a[1]-tx/l*7)],TIE,1.4)
    P.line(pts,RAIL,2.2)
rail(line)
# the High Trestle: the steel span over the Spillway, the middle sagging, the ore train standing on it
tr=spline([(600,2140),(470,2010),(330,1910)],n=20)
P.line(tr,(20,20,22),16); P.line(tr,STEEL,10); P.line(tr,RAIL,2.4)
for i in range(4,len(tr)-4,3):
    a,b=tr[i],tr[i+1]; d=math.degrees(math.atan2(b[1]-a[1],b[0]-a[0]))
    P.poly(box(a[0],a[1],12,8,d),TRAIN if i>6 else (70,70,74),(20,20,20),.6)
# ---- the Rimside Plant (outside the east wall), its pipes over the rim to the bores -------------------------------------
P.poly(box(760,1000,120,150,-8),(54,52,52)); P.poly(box(750,985,70,90,-8),STEEL,(20,20,20),1); P.poly(box(800,1050,40,60,-8),RUST,(20,20,20),1)
for (x,y) in ((790,920),(820,1110)): P.circle(x,y,24,CONC,(20,20,20),1); P.circle(x,y,14,(200,200,200))
for dy in (-8,8): P.line([(560,1000+dy),(640,990+dy),(700,985+dy)],(170,170,160),2)
P.circle(565,995,6,LAMP); P.circle(565,1012,6,LAMP)
# the Lake Station on stilts and its catwalk from the north rim
P.line([(470,860),(470,960),(462,1020)],(170,170,160),2.4)
P.poly(box(462,1040,46,34,-6),CONC,(20,20,20),1); P.circle(476,1034,3,LAMP)
# ---- Old Hearthwell: eight domes on the lake's north shore, the lower ones drowned in black crust --------------------------
for (x,y,r,sunk) in ((110,400,26,1),(185,420,32,1),(270,395,24,1),(140,490,30,0),(230,505,34,0),(320,470,26,0),(170,580,24,0),(270,600,28,0)):
    P.circle(x,y,r,DOME,(30,30,30),1)
    if sunk: P.poly(oval(x,y+r*.35,r*1.15,r*.7),CRUST)
P.poly(spline([(60,340),(150,370),(300,360),(360,400),(300,440),(160,450),(60,420)],True),(52,28,22,170))
# the salvage crawler, sinking offshore
P.poly(box(330,240,44,26,24),(140,120,60),(20,20,20),1); P.poly(oval(330,240,40,26,24),None,LAVA2,2)
# the Steam Terraces: pale mineral steps at the Cauldron's north-west foot
for k,(x,y,w,h) in enumerate(((300,700,150,46),(290,735,130,40),(282,765,104,32),(276,790,76,24))):
    P.poly(oval(x,y,w/2,h/2,-6),TERR,(150,120,70),1); P.poly(oval(x+8,y,w/4,h/4,-6),POOL)
# the old landing pad on the Ash Flats
P.circle(680,520,70,(110,104,96),(150,145,136),2); P.line([(640,520),(720,520)],(150,145,136),2,dash=(8,6)); P.line([(680,480),(680,560)],(150,145,136),2,dash=(8,6))
# ---- the Bench Foundry, the slag tip, the Shelter, the Glass Pit and its rig ------------------------------------------------
P.poly(box(560,2250,44,34,-10),CONC,(20,20,20),1)                                  # the Shelter (blast bunker) at the trestle's east end
P.poly(box(700,2600,150,110,-6),(52,48,46)); P.poly(box(680,2580,90,60,-6),RUST,(20,20,20),1); P.poly(box(760,2640,50,70,-6),STEEL,(20,20,20),1)
P.poly(box(640,2680,40,40,-6),(80,40,30),(20,20,20),1); P.circle(640,2680,10,HOT)  # the one lit furnace
P.line([(780,2480),(770,2560)],(140,140,140),4); P.line([(810,2700),(860,2720)],(140,140,140),4)
P.poly(spline([(560,2600),(500,2580),(460,2640),(380,2690),(300,2720),(440,2700),(510,2660),(570,2650)],True),(90,46,30))   # the slag tip over the scarp
P.line(spline([(560,2620),(490,2620),(420,2670),(330,2710)]),TIP,4)
P.poly(oval(720,3250,120,100),(28,26,30)); P.poly(oval(720,3250,90,72),(18,18,24)); P.poly(oval(720,3250,55,42),(10,10,16))   # the Glass Pit, terraced
P.poly(box(590,3160,40,40,20),RUST,(20,20,20),1); P.line([(590,3160),(640,3200)],(150,150,150),2)                         # the mining rig on its rim
for (x,y) in ((690,3215),(705,3205),(680,3240)): P.circle(x,y,4,LAMP)                                                   # the railhead lamps
# the Fissure Field: a line of fresh cracks from the Spillway's bank towards the pit
P.line(spline([(240,3020),(330,3070),(410,3130),(470,3220),(540,3280),(610,3300)]),(200,80,30),2.2)
for (a,b) in (((330,3070),(320,3010)),((410,3130),(440,3060)),((470,3220),(420,3280)),((540,3280),(560,3350))): P.line([a,b],(170,70,30),1.4)
# ---- the Hearthwell: the colony ship, broken-backed, half in Cinder Lake, its landing furrow running inland ----------------
P.poly(spline([(880,3300),(850,3430),(790,3560),(740,3680),(720,3700),(770,3600),(830,3450)],True),(30,28,28))   # the furrow
hull=box(700,3820,90,300,-28); P.poly(hull,(150,140,130),(20,20,20),1.4)
P.poly(box(745,3735,70,120,-28),(170,160,150),(20,20,20),1); P.line([(640,3830),(760,3880)],(40,30,30),5)            # the broken back
P.poly(oval(640,3940,70,50,-28),CRUST)                                                                                  # the stern under the crust
P.snapshot()
# ---- the flight lane
P.line([(448,y) for y in range(0,H+1,20)],(255,225,60,180),2.2,dash=(16,14))
# ---- dealt-ground sites: where the game's pieces may stand, each with its keep-out ring
def site(x,y,kind):
    col={'erupt':(255,140,60),'pad':(120,220,255)}[kind]
    P.circle(x,y,34,None,col+(220,),1.4)
    if kind=='pad': P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],col,(0,0,0),1)
    else: P.poly([(x,y-10),(x+9,y+8),(x-9,y+8)],col,(0,0,0),1)
for x,y,k in ((560,450,'pad'),(760,640,'pad'),(520,680,'pad'),(260,1480,'pad'),(470,1700,'pad'),(350,1780,'erupt'),(500,1480,'erupt'),
              (380,3020,'erupt'),(470,3330,'erupt'),(380,3240,'erupt'),(560,3100,'erupt')):
    site(x,y,k)
# ---- numbers and names
for n,x,y in ((1,330,900),(2,640,1520),(3,430,2060),(4,820,2560),(5,330,3160),(6,420,3860),(7,610,1230),(8,840,950),(9,505,1075),(10,560,2210),
              (11,400,2730),(12,820,3180),(13,250,540),(14,370,240),(15,410,740),(16,800,3820)):
    P.mark(n,x,y)
P.name('THE CAULDRON',400,1180,22); P.name('CINDER LAKE',420,3760,26,(255,200,150)); P.name('CINDER LAKE',560,240,22,(255,200,150))
P.name('THE SPILLWAY',245,2450,18,(255,225,150),80); P.name('ASH FLATS',690,420,18,(230,225,215)); P.name('BENCH FLATS',300,1600,18,(230,225,215))
P.name('FISSURE FIELD',440,2950,18,(230,225,215)); P.name('BASALT BENCH',760,2350,18,(230,225,215)); P.name('OLD HEARTHWELL',200,650,18)
P.name('ORE LINE',95,1300,16,(230,220,200),90); P.name('GLASS PIT',720,3390,18)
leg=[(1,'The Cauldron.','The collapsed volcano: a black ring wall (the highest ground) round a crusted lava lake with one boil. The source of everything that glows.'),
(7,'The Notch.','The one gap in the wall, south-east: where the lake broke out forty years ago and still pours.'),
(9,'The Lake Station.','The concession\'s old research station on stilts in the lake, a catwalk out from the north rim.'),
(8,'The Rimside Plant.','Outside the east wall: turbine halls, two steaming cooling towers, pipes over the rim to the bores. Runs on automatic.'),
(2,'The Spillway.','The one river of fire, downhill only: Notch -> east side of the valley -> one bend west at the trestle -> west side, crusting as it slows -> its mouth in Cinder Lake. Crosses the flight lane ONCE.'),
(3,'The High Trestle + the ore train.','The Ore Line\'s long steel span over the Spillway; its middle sags; a loaded train (locomotive + wagons) stands on it where the lava caught it.'),
(10,'The Shelter.','The crew\'s blast bunker at the trestle\'s east end.'),
(4,'The Bench Foundry.','On the high Basalt Bench: sheds, casting hall, the ONE lit furnace.'),
(11,'The slag tip.','Glowing slag poured over the bench\'s scarp towards the river: the only fire on the high ground.'),
(12,'The Glass Pit.','A terraced black-obsidian quarry, the mining rig on its rim, the railhead and its lamps (the Ore Line starts here).'),
(5,'The Fissure Field.','Open ash where the basin floor is still splitting: one line of fresh cracks. The game\'s eruptions stand here.'),
(6,'Cinder Lake.','The bottom of the basin, across the loop\'s seam: black crust plates, thin orange seams, open glow only at the river mouth.'),
(16,'The Hearthwell.','The colony ship, broken-backed, half under the lake\'s crust; its landing furrow still runs inland.'),
(13,'Old Hearthwell.','The first town: eight domes on the north shore, the lower ones drowned to the roof; the Ore Line runs in among them and on under the lake.'),
(14,'The salvage crawler.','Went in after the domes; sinking offshore.'),
(15,'The Steam Terraces.','Pale mineral steps and pools where groundwater meets the Cauldron\'s heat.'),
(None,'Flight lane',((255,225,60),'the middle third: lake crust, ash flats, the Cauldron\'s crusted lake, the trestle crossing, the Fissure Field.')),
(None,'Ground',(RIM,'ring wall / scree = HIGH;')),(None,'',(BENCH,'Basalt Bench = high table, scarp on its valley side;')),(None,'',(ASH,'ash flats = open ground (the only dealt ground);')),
(None,'',(BASALT,'basalt plain;')),(None,'',(CRUST,'crusted lava (lake, Cauldron, the river\'s slow reach);')),(None,'',(LAVA,'open lava (fast reach, Notch, mouth, slag).')),
(None,'Dealt-ground sites',((255,255,255),'ringed: triangle = eruption (fountain, scar, coal bed, flare stack) and its pall, Fissure Field + Bench Flats only; diamond = elite launch site, Ash Flats + Bench Flats only. Everything else is painted ground under keep-out discs.')),
]
notes=['Nothing is stamped or scattered: every glow has a cause (the Cauldron, the river, the lake mouth, the furnace and slag, the fissure), every structure is drawn once.',
       'The ship flies UPSTREAM: from the Hearthwell wreck over the Fissure Field, the foundry, the trestle, up the Spillway to the Notch and the Cauldron, over the old town to the lake again.',
       'The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'EMBER v1  Caldera Fields: Hearthwell  -  layout sketch v1','Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: the art will be painted in Ember\'s palette from this.',leg,notes,cut=1900)
