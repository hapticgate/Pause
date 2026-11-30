import math, sys
from kit import *
# Desert v2 "The Gorge of Ammar": a top-down plan of the 896 x 4096 loop (y down = south; the ship flies UP = north, upstream).
# Every coordinate is hand-set from story.md; nothing random.
DUNE=(206,156,100); DUNE_C=(226,184,126); CAP=(178,112,80); CAP_HI=(226,196,150); WALL=(150,72,48); WALL_SH=(92,46,38); TALUS=(124,66,48)
FLOOR=(186,128,88); WASH=(222,186,140); WASH_L=(204,166,122); CRUST=(214,208,190); RING=(232,226,210); BASALT=(46,40,42)
GRAVEL=(170,150,124); STONE=(236,218,182); STONE_D=(196,170,130); TEMPLE=(244,226,184); DOOR=(40,24,22); POOL=(40,120,116); PALM=(70,120,60)
TENT=(190,70,50); RAMP=(207,156,100); RAMP_C=(227,184,126); REACH=(214,166,110); REACH_C=(226,184,127); REACH_S=(176,124,84); ROAD=(120,108,96); ORANGE=(236,130,40)
P=Plan(CAP)
# ---- the gorge: floor edges (wall feet) and wall widths, periodic down the loop -----------------------------------------------
from geom import *
ys=list(range(-40,H+41,20))
# ---- the plateaus: west dune sea, east caprock with yardangs -----------------------------------------------------------------
P.poly([(-12,-60),(460,-60),(460,H+60),(-12,H+60)],DUNE)
for k,x0 in enumerate((24,58,92,126)):                                             # dune crests run N-S (wind from the west)
    P.line([(x0+12*math.sin(y/170+k),y) for y in range(-40,H+41,20)],DUNE_C,2.2)
for (a,b) in ((800,160),(840,330),(812,520),(850,1000),(800,1180),(842,1460),(806,2040),(848,2160),(812,2620),(846,3080),(806,3560),(846,3740),(812,3960)):
    P.poly(oval(a,b,34,7),CAP_HI); P.poly(oval(a+4,b+5,30,4),(150,92,66))         # yardangs, lined up with the wind
# the basalt dyke: a dark ridge across both plateaus, the cataract's lip in the gorge
dyke=[(-12,2226),(300,2290),(600,2352),(908,2416)]
P.line(dyke,BASALT,22)
# ---- the walls (rim caprock, cliff, talus) and the floor -----------------------------------------------------------------------
west_rim=[(xl(y)-ww(y),y) for y in ys]; east_rim=[(xr(y)+we(y),y) for y in ys]
gorge=west_rim+east_rim[::-1]
P.poly(gorge,CAP_HI)
P.poly([(xl(y)-ww(y)+8,y) for y in ys]+[(xr(y)+we(y)-8,y) for y in ys][::-1],WALL_SH)
# the lit east wall
P.poly([(xr(y),y) for y in ys]+[(xr(y)+we(y)-8,y) for y in ys][::-1],WALL)
for f in (.35,.7):                                                                 # the red ledges (strata) along both walls
    P.line([(xl(y)-ww(y)*f,y) for y in ys],(118,58,42),1.6); P.line([(xr(y)+we(y)*f,y) for y in ys],(176,94,62),1.6)
P.poly([(xl(y)-14,y) for y in ys]+[(xr(y)+14,y) for y in ys][::-1],TALUS)
P.poly([(xl(y),y) for y in ys]+[(xr(y),y) for y in ys][::-1],FLOOR)
# ---- the Sand Gap: the west rim breaks, the dune sea spills down a sand ramp into the Sand Reach --------------------------------
gap=spline([(40,3230),(120,3270),(xl(3300)+20,3300),(xl(3420)+60,3420),(xl(3540)+20,3540),(110,3560),(40,3520)],True)
P.poly(gap,RAMP)
P.poly([(xl(y)+2,y) for y in range(3260,3801,20)]+[(xr(y)-2,y) for y in range(3260,3801,20)][::-1],REACH)
for k in range(4): P.line(spline([(60+k*8,3270+k*60),(150,3300+k*55),(xl(3330+k*50)+40,3330+k*50)]),RAMP_C,1.6)
# ---- the Old Reservoir: crust, bathtub rings, the incised wash, the intake tower ------------------------------------------------
res=[(xl(y)+6,y) for y in range(520,1061,20)]+[(xr(y)-6,y) for y in range(520,1061,20)][::-1]
P.poly(res,CRUST)
for d in (10,22):
    P.line([(xl(y)-d,y) for y in range(560,1051,20)],RING,1.4); P.line([(xr(y)+d,y) for y in range(560,1051,20)],RING,1.4)
# ---- the wash: the dry riverbed, the flight lane (buried by dunes in the Sand Reach) --------------------------------------------
wl=[(wc(y)-hw(y),y) for y in ys]; wr=[(wc(y)+hw(y),y) for y in ys]
P.poly(wl+wr[::-1],WASH)
for f in (-.45,.1,.55):                                                            # braided lines of its last flows
    P.line([(wc(y)+f*hw(y)+6*math.sin(y/90),y) for y in ys],WASH_L,1.2)
# the Sand Reach: transverse dunes across the floor (crests N-S, horns to the east), the wash lost under them
for (a,b,l) in ((210,3330,90),(300,3420,110),(400,3360,100),(520,3440,120),(640,3380,100),(250,3560,110),(380,3620,120),(520,3580,110),
                (660,3560,100),(300,3740,90),(470,3760,100),(610,3720,80)):
    arc=[(a+18*math.cos(math.radians(t)),b+l*.5*math.sin(math.radians(t))) for t in range(-80,81,10)]
    P.line(arc,REACH_C,2.6); P.line([(x+5,y) for x,y in arc],REACH_S,1.4)
# ---- the Broken Dam and the flood's rubble fan ----------------------------------------------------------------------------------
dam_w=spline([(xl(1060)-20,1072),(330,1052),(400,1046)]); dam_e=spline([(500,1046),(560,1050),(xr(1060)+20,1070)])
for seg in (dam_w,dam_e): P.line(seg,(60,40,32),20); P.line(seg,STONE_D,15); P.line(offset(seg,4),STONE,4)
for (a,b,r) in ((420,1110,10),(470,1130,12),(440,1160,8),(500,1180,9),(410,1200,7),(520,1220,6),(460,1240,7)):
    P.poly(box(a,b,r*2,r*1.4,a%40),STONE_D,(60,40,32),.6)
P.poly(spline([(xl(1140)+70,1130),(wc(1180)-hw(1180)-4,1150),(wc(1300)-hw(1300)-4,1300),(wc(1420)-hw(1420)-4,1430),(xl(1420)+110,1440),(xl(1280)+90,1280)],True),GRAVEL)   # the gravel bar where the east of the town was
P.circle(xl(1040)+24,1028,15,STONE,(60,40,32),1.2); P.circle(xl(1040)+24,1028,7,(70,52,40))        # the intake tower
# ---- the Aqueduct: a channel on a ledge of the west wall, from the intake to the cistern ----------------------------------------
aq=[(xl(y)-18,y) for y in range(1040,1521,20)]
P.line(aq,(70,48,40),5); P.line(aq,STONE,2.4)
# ---- the Island and the High Temple: the dry old meander loop round the rock spur ----------------------------------------------
IX,IY=712,1600
P.poly(oval(IX,IY,150,300),WALL)                                                   # the outer bend's wall
P.poly(oval(IX,IY,138,284),TALUS); P.poly(oval(IX,IY,128,272),GRAVEL)              # the old loop's floor: cobbles, dry
P.poly([(x,y) for x,y in oval(IX,IY,152,302) if x<=IX-70]+[(IX-70,IY-302),(IX-70,IY+302)],FLOOR)
P.poly(oval(IX+6,IY+8,82,178),WALL_SH); P.poly(oval(IX,IY,80,174),WALL)           # the island mesa: its cliff ring
P.poly(oval(IX,IY,62,152),CAP); P.poly(oval(IX,IY,58,146),CAP_HI)
for (w,h,c) in ((96,96,STONE_D),(72,72,STONE),(50,50,TEMPLE),(26,26,(250,236,200))):   # the stepped temple
    P.poly(box(IX+3,IY-27,w,h),(70,40,30,140)); P.poly(box(IX,IY-30,w,h),c,(90,60,40),1)
P.poly(box(IX,IY+48,64,40),STONE_D,(90,60,40),1); P.poly(box(IX,IY+48,40,22),(150,120,90))  # the forecourt and its dry sacred pool
for k in range(5): P.circle(IX-34,IY-70+k*24,3.2,TEMPLE); P.circle(IX+34,IY-70+k*24,3.2,TEMPLE)   # the colonnade
P.line([(IX-58,IY+70),(IX-40,IY+100),(IX-20,IY+118)],STONE,5)                     # the ramp up the island's west side
# ---- the Lower Town of Ammar: streets along the wall's contour, the plaza, the cistern; the cliff dwellings; the Thousand Steps ---
def tx(y,d): return xl(y)+d
streets=(26,60,96,132,168)
for d in streets:
    P.line([(tx(y,d),y) for y in range(1300 if d>110 else 1180,2181,20)],(150,118,86),3)
LEN=[62,38,84,50,70,44,92,56,40,76]
for i,d in enumerate(streets[:-1]):
    y=1190+i*23; j=0
    while y<2160:
        L=LEN[(j*3+i*7)%len(LEN)]; y1=min(y+L,2170)
        if not ((d>100 and y<1440) or (abs(y-1600)<48 and d>40) or (abs((y+y1)/2-1600)<48 and d>40)):
            pts=[(tx(t,d+8),t) for t in range(int(y),int(y1)+1,6)]
            wdt=16+(j*5+i*3)%9
            P.poly(pts+[(tx(t,d+8+wdt),t) for t in range(int(y),int(y1)+1,6)][::-1],(STONE,STONE_D,(226,200,160))[(i+j)%3],(90,60,40),.7)
        y=y1+10+(j*7+i)%3*6; j+=1
for y in range(1330,2151,170): P.line([(tx(y,10),y),(tx(y,150),y+6)],(150,118,86),2)   # cross lanes (stairs) down to the wash
P.poly(oval(290,1600,34,30),(216,196,160),(90,60,40),1); P.circle(262,1522,16,(70,60,52),(90,60,40),1.2)   # plaza and cistern
for tier,d in ((0,-30),(1,-62)):                                                   # the cliff dwellings in the shaded west wall
    for y in range(1200+tier*20,2131,40): P.poly(box(xl(y)+d,y,9,6),DOOR,STONE_D,1)
st=[(xl(1950)-2,1990),(xl(1950)-30,1960),(xl(1950)-14,1936),(xl(1950)-50,1910),(xl(1950)-34,1888),(xl(1950)-80,1862),(xl(1950)-110,1850)]
P.line(st,STONE,3)                                                                 # the Thousand Steps
# the Processional Causeway, from the plaza to the island's ramp, broken in the middle by the flood
P.line([(324,1600),(408,1604)],(60,40,32),14); P.line([(324,1600),(408,1604)],STONE,10)
P.line([(492,1608),(IX-58,1650)],(60,40,32),14); P.line([(492,1608),(IX-58,1650)],STONE,10)
for (a,b) in ((424,1622),(452,1630),(476,1618)): P.poly(box(a,b,14,9,a%30),STONE_D,(60,40,32),.6)
# ---- the Cataract: the dyke's lip across the floor, the notch, the plunge pools ------------------------------------------------
P.line([(xl(2300)-4,2296),(420,2324)],BASALT,30); P.line([(486,2338),(xr(2350)+4,2358)],BASALT,30)
for (a,b,r) in ((440,2376,18),(476,2404,14),(456,2440,11)): P.poly(oval(a,b,r,r*.8),(108,74,58),(40,30,28),1)
# ---- the Weeping Wall: the spring, its pool and palms, the nomad camp (a painted pen; tents are live props) ----------------------
SX,SY=xl(2450)+22,2450
P.line([(SX-26,2420),(SX-18,2440),(SX-6,2448)],(90,140,80),5)
P.poly(oval(SX+10,SY+8,22,16),POOL,(40,70,60),1)
for (a,b) in ((SX-6,SY-14),(SX+30,SY-6),(SX+34,SY+22),(SX+4,SY+30),(SX-14,SY+18),(SX+50,SY+8)): P.circle(a,b,7,PALM,(40,70,40),.8)
# ---- the Quarries: the east side canyon (joins pointing downstream), its walls cut in steps, blocks on the ramp ---------------
side=spline([(908,2640),(820,2680),(xr(2770),2770),(xr(2860)-30,2860),(xr(2830)+40,2860),(830,2780),(908,2760)],True)
P.poly(side,WALL); P.poly(spline([(908,2676),(830,2710),(xr(2790)+6,2800),(xr(2840)+20,2836),(830,2758),(908,2730)],True),FLOOR)
for k in range(5):
    x=760+k*28; P.poly(box(x,2700+k*7,22,10,-24),(214,150,110),(90,50,36),.8); P.poly(box(x+8,2752+k*6,22,10,-24),(214,150,110),(90,50,36),.8)
for (a,b) in ((690,2850),(712,2864),(668,2872),(700,2888)): P.poly(box(a,b,12,8,18),STONE,(90,60,40),.6)
# ---- the Necropolis: tombs cut in the west wall, mounds on the rim; the company's haul road --------------------------------------
for y in range(2660,3161,36): P.poly(box(xl(y)-40,y,14,9),DOOR,STONE,1.2)
for row,x in enumerate((96,128,160)):
    for y in range(2700+row*18,3121,54): P.circle(x+(y//54)%2*4,y,8,(196,140,96),(120,74,52),.8)
hr=[(xl(3110)+18,3110),(xl(3080)-10,3086),(xl(3080)-36,3100),(xl(3060)-58,3072),(xl(3060)-80,3086),(xl(3040)-100,3060),(110,3060)]
P.line(hr,ROAD,4,dash=(6,4))
# ---- the South Gate and the fallen colossi ---------------------------------------------------------------------------------------
P.line([(xl(3240)+4,3240),(404,3244)],STONE_D,9); P.line([(500,3246),(xr(3246)-4,3246)],STONE_D,9)
P.poly(box(392,3244,22,22),STONE,(90,60,40),1); P.poly(box(512,3246,22,22),STONE,(90,60,40),1)
for (a,b,deg) in ((300,3300,-24),(618,3296,30)):
    P.poly(box(a,b,110,30,deg),STONE,(90,60,40),1); P.circle(*rot([(a+62,b)],a,b,deg)[0],16,STONE,(90,60,40),1)
    P.poly(box(a+18,b+10,70,22,deg),(222,184,128))                                 # the sand over its legs
# ---- the Upper Gorge watchtower ---------------------------------------------------------------------------------------------------
P.circle(xr(240)+60,240,13,STONE,(90,60,40),1.2); P.circle(xr(240)+60,240,6,(120,90,70))
P.snapshot()
# ---- the flight lane ---------------------------------------------------------------------------------------------------------------
P.line([(wc(y),y) for y in range(0,H+1,20)],(255,225,60,210),2.2,dash=(16,14))
# ---- the worms' ground: the soft sand of the wash and the Sand Reach (hatched outline) --------------------------------------------
WORM=(120,220,255)
P.line([(wc(y)-hw(y)+4,y) for y in range(0,H+1,20)],WORM+(170,),1.2,dash=(5,5)); P.line([(wc(y)+hw(y)-4,y) for y in range(0,H+1,20)],WORM+(170,),1.2,dash=(5,5))
P.poly(spline([(xl(3330)+10,3330),(xr(3330)-10,3330),(xr(3780)-10,3780),(xl(3780)+10,3780)],True),None,WORM+(220,),1.6)
# ---- prop sites: rings are keep-outs (worms, dust devils, other props stay out) -------------------------------------------------
def site(x,y,kind):
    col={'camp':(255,150,60),'company':(255,240,120),'pad':(255,120,90)}[kind]
    P.circle(x,y,34,None,col+(220,),1.4)
    if kind=='pad': P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],col,(0,0,0),1)
    elif kind=='camp': P.poly([(x,y-10),(x+9,y+8),(x-9,y+8)],col,(0,0,0),1)
    else: P.poly(box(x,y,16,16),col,(0,0,0),1)
for x,y,k in ((300,2540,'camp'),(330,2640,'camp'),(xl(2560)+40,2600,'camp'),(110,2940,'company'),(118,3170,'company'),(100,2800,'company'),
              (330,760,'pad'),(590,900,'pad'),(600,2560,'pad'),(420,3300,'pad')):
    site(x,y,k)
# ---- numbers and names -------------------------------------------------------------------------------------------------------------
for n,x,y in ((1,450,3960),(2,560,3520),(3,300,3250),(4,140,2880),(5,790,2820),(6,xl(2450)+60,2420),(7,560,2330),(8,250,1820),(9,xl(1700)-58,1700),
              (10,450,1570),(11,IX,1700),(12,xl(1300)-24,1300),(13,450,1050),(14,450,700),(15,xr(240)+60,280)):
    P.mark(n,x,y)
P.name('THE NARROWS',450,4040,20); P.name('SAND REACH',450,3660,24); P.name('THE OLD RESERVOIR',450,820,22); P.name('AMMAR',230,1420,26)
P.name('WEST DUNE SEA',40,2000,18,(255,240,200),90); P.name('EAST CAPROCK',852,2300,18,(255,240,200),90); P.name('THE WASH',wc(2000)+0,2000,16,(255,225,60),90)
leg=[(1,'The Narrows.','The gorge at its tightest: wash and red walls only. The loop joins here, so it closes unseen.'),
(2,'The Sand Reach + the Sand Gap.','The west rim breaks; the dune sea pours down a sand ramp and buries the floor in dunes (crests N-S, wind from the west). Worm country.'),
(3,'The South Gate + the fallen colossi.','Ammar\'s outer wall across the gorge, its gateway on the wash; the two giant statues that flanked it lie half buried.'),
(4,'The Necropolis + the company dig.','Tombs cut in the west wall, burial mounds on the rim; the company\'s trench grid, station and the switchback haul road up the wall.'),
(5,'The Quarries.','An east side canyon (joins pointing downstream) whose walls are cut in steps; cut blocks still lie on its ramp.'),
(6,'The Weeping Wall.','The last spring seeps out of the west wall: a green streak, a pool, palms. The nomad clan camps on the bench beside it.'),
(7,'The Cataract.','The black basalt dyke crosses the gorge (and both plateaus as a ridge): the dry falls lip, the notch the river cut, plunge pools.'),
(8,'The Lower Town of Ammar.','Pale stone houses in rows along the wall\'s contour (no grid), a plaza and its cistern. The east blocks were washed away into a gravel bar.'),
(9,'Cliff dwellings + the Thousand Steps.','Two tiers of doorways in the shaded west wall; the stair zigzags up to the rim.'),
(10,'The Processional Causeway.','From the plaza across the wash to the island, broken in the middle by the last flood.'),
(11,'The Island + the High Temple.','The river cut through the neck of its old bend: the rock spur stands as an island mesa in the dry loop. The stepped temple on top, colonnade, forecourt.'),
(12,'The Aqueduct.','A channel along a ledge of the west wall from the dam\'s intake down to the town cistern.'),
(13,'The Broken Dam.','A curved stone wall across the gorge\'s throat, breached in the middle where the wash runs; the flood\'s rubble fan below.'),
(14,'The Old Reservoir.','A wide basin floored with pale silt and salt crust, the wash cut through it, bathtub rings on the walls, the intake tower.'),
(15,'The watchtower.','A lookout on the east rim over the upper gorge.'),
(None,'Flight lane',((255,225,60),'the wash: the lowest, smoothest, calmest ground, winding down the gorge floor.')),
(None,'Ground',(CAP_HI,'pale = caprock rim / plateau;')),(None,'',(WALL,'red = lit east wall;')),(None,'',(WALL_SH,'dark = shaded west wall;')),(None,'',(WASH,'sand = the wash;')),(None,'',(CRUST,'grey-white = reservoir crust.')),
(None,'Worms',(WORM,'swim only the soft sand: the wash (dashed) and the Sand Reach (ringed). Never the crust, the benches, the ruins or the rock.')),
(None,'Prop sites',((255,255,255),'triangle = nomad camp / caravan plot; square = the company\'s dig, station, survey balloon; diamond = elite launch site on open floor sand. The ring is the keep-out.')),
]
notes=['Nothing is stamped or scattered: every ruin, tomb and quarry is drawn once, where the story puts it.','The dark side strips are hidden under the game\'s side rails: only the plateaus lie there.',
       'Light from the upper left: the west wall (facing east) is in shadow, the east wall is lit.']
P.save(sys.argv[1],'DESERT v2  The Gorge of Ammar  -  layout sketch v1','Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: it will be painted in a red-rock palette from this.',leg,notes,cut=2190)
