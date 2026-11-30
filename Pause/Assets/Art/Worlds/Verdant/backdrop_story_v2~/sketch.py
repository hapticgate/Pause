"""Verdant v2 "Hullhaven, the Landing Delta": the layout sketch of the 896 x 4096 story loop, every shape hand-placed from the story (no noise, no random).
python3 sketch.py <out layout png>   (CLEAN_PLAN=<png> also writes the bare plan; CLASSMAP=<json> draws class colours)"""
import math, sys, os
sys.path.insert(0, os.environ.get('KIT', '/Users/sina/Developer/Pause/.claude/ws-swamp/Pause/Assets/Art/Worlds/src~/story_sketch'))
from kit import *
MANGROVE=(40,96,50); LEVEE=(62,112,58); PEAT=(28,74,44); DENSE=(22,62,40)
RIVER=(30,132,130); DEEP=(20,104,108); SILT=(70,150,132); BACK=(34,86,78); MERE=(44,110,96)
REED=(118,128,70); MEADOW=(120,160,74); PADDY=(150,172,84); SAND=(190,176,130); ROCK=(160,160,148); ROCK2=(118,120,112)
RUST=(150,78,50); TIMBER=(126,92,60); ROOF=(150,120,84); DYKE=(150,136,100); LILY=(96,150,80); BLOOM=(236,228,200)
P=Plan(MANGROVE)
def band(pts,w,col):
    a=offset(pts,w/2); b=offset(pts,-w/2); P.poly(a+b[::-1],col)
def ramp_w(y,wide,narrow,wtop):
    # the main river's width along its course: wide below the Confluence, tapering into the Narrows, widening again at the head
    def lerp(a,b,t): t=min(1,max(0,t)); t=t*t*(3-2*t); return a+(b-a)*t
    if y<3450: return lerp(wide,narrow,(y-3200)/250)
    return lerp(narrow,wtop,(y-3950)/(H+150-3950))
def vband(pts,wide,narrow,wtop,col):
    a=[]; b=[]
    for i,p in enumerate(pts):
        w=ramp_w(p[1],wide,narrow,wtop)
        a.append(offset(pts,w/2)[i]); b.append(offset(pts,-w/2)[i])
    P.poly(a+b[::-1],col)
# ---- the river: one channel round the loop (the head and the reach below the island are ONE spline that wraps) ----------------
main=spline([(420,2450),(385,2600),(362,2800),(398,3000),(448,3200),(470,3450),(458,3700),(444,3950),(440,H+0),(470,H+150),(560,H+330),(612,H+520),(578,H+740),(510,H+920)],n=24)
west=spline([(510,920),(400,990),(285,1120),(232,1360),(228,1800),(244,2100),(300,2320),(400,2440),(405,2560)],n=24)
east=spline([(510,920),(630,990),(722,1140),(752,1480),(756,1880),(716,2230),(580,2400),(440,2460),(400,2570)],n=24)
narrows=[p for p in main if p[1]>=3330 and p[1]<=H+60]
head=[p for p in main if p[1]>=H-60]
lower=[p for p in main if p[1]<=3360]
# ---- the ground first: backswamps (low, peat forest) behind the levees, levee forest along every bank ------------------------
P.poly(spline([(-12,-20),(200,-10),(380,30),(440,200),(380,330),(200,340),(-12,330)],True),PEAT)                 # head, west backswamp
P.poly(spline([(660,80),(908,60),(908,900),(720,880),(650,620),(668,330)],True),PEAT)                          # head, east backswamp
P.poly(spline([(-12,2380),(250,2420),(310,2600),(280,3240),(370,3330),(380,4000),(200,4120),(-12,4110)],True),PEAT)   # the long west backswamp (mere, narrows)
P.poly(spline([(530,3260),(908,3200),(908,4010),(530,4030),(512,3700)],True),PEAT)                               # narrows, east backswamp
vband(main,250,180,260,LEVEE)
for pts,w in ((west,230),(east,200)): band(pts,w,LEVEE)                     # the natural levees
# ---- the backswamp marshes: still tea-dark water with reed fringes, in the low ground behind the levees ------------------
def marsh(outer,inner):
    P.poly(spline(outer,True),REED); P.poly(spline(inner,True),BACK,(16,50,40),1)
marsh([(700,430),(840,420),(880,560),(860,700),(760,720),(690,600)],[(720,460),(830,455),(855,570),(840,680),(770,690),(712,590)])          # head, east: the karst bend's backswamp
marsh([(-12,60),(150,70),(190,170),(130,280),(-12,290)],[(-12,90),(130,100),(160,170),(115,250),(-12,260)])                                 # head, west, behind the karst
marsh([(-12,2440),(200,2470),(260,2600),(230,2700),(-12,2690)],[(-12,2470),(180,2500),(228,2600),(205,2672),(-12,2665)])                     # the west backswamp above the mere, opening into it
marsh([(530,3195),(908,3200),(908,3300),(700,3310),(560,3270)],[(560,3215),(908,3222),(908,3280),(700,3288),(585,3255)])                     # below the dyke: the polders' seep marsh
marsh([(700,3420),(908,3400),(908,3600),(800,3590),(720,3520)],[(730,3440),(908,3428),(908,3570),(810,3562),(748,3510)])                     # narrows, east: the weir creek's source
marsh([(-12,3060),(130,3090),(200,3200),(150,3280),(-12,3290)],[(-12,3090),(110,3115),(170,3200),(130,3255),(-12,3262)])                     # below the mere, draining into it
P.line(spline([(150,150),(260,110),(360,120),(430,140)]),BACK,16)                                      # head, west marsh: its creek round the karst's north foot to the river
P.line(spline([(712,560),(690,575),(668,580)]),BACK,16)                                                   # head, east marsh: drains into the bend
P.line(spline([(585,3250),(520,3230),(478,3225)]),BACK,14)                                                # the seep marsh drains to the river beside the sluice
# ---- the karst at the head: the only rock in the delta, the river bends round it ---------------------------------------------
for (x,y,rx,ry,a) in ((236,400,70,56,20),(306,488,56,70,-10),(208,560,62,50,35),(300,610,46,40,0),(150,470,40,46,10)):
    P.poly(oval(x+8,y+10,rx,ry,a),(10,30,20,140)); P.poly(oval(x,y,rx,ry,a),ROCK,(60,60,56),1.4); P.poly(oval(x-6,y-6,rx*.55,ry*.55,a),ROCK2)
P.poly(box(300,470,40,28,-10),MEADOW,(60,90,40),1)                                         # the post's old pad, gone to grass
P.poly(box(270,452,18,14,-10),ROOF,(30,30,26),1); P.line([(252,486),(252,440)],(200,200,200),2.4); P.circle(252,438,5,(255,170,60))   # hut + mast + beacon
# ---- the water ----------------------------------------------------------------------------------------------------------
for pts,w,col in ((west,108,DEEP),(east,82,SILT)): band(pts,w+12,(16,60,48))
vband(main,130,96,140,(16,60,48))
for pts,w,col in ((west,108,DEEP),(east,82,SILT)): band(pts,w,col)
vband(main,118,84,128,RIVER)
P.poly(oval(420,2452,59,40,-14,40,180,360),RIVER)                                              # the Confluence, where the arms meet
P.poly(spline([(470,935),(510,905),(552,935),(510,985)],True),SAND)                                   # the Fork's sand point
P.poly(spline([(700,1520),(740,1470),(760,1560),(732,1640)],True),SAND)                              # a silt bar in the East Arm
# ---- Hullhaven Island's nose: the commons (the herd) and the paddies, on the high levee ---------------------------------------
P.poly(spline([(318,1080),(450,1050),(476,1180),(420,1270),(320,1250)],True,6),MEADOW,(60,90,40),1.2)
for i in range(4):                                                                         # terraces round the nose's high point (510,1000)
    r0,r1=96+i*36,128+i*36
    for a0,a1 in ((28,58),(62,92),(96,122)):
        arc=oval(510,1000,r1,r1*.9,0,8,a0,a1)+oval(510,1000,r0,r0*.9,0,8,a1,a0)
        if min(p[0] for p in arc)>478: P.poly(arc,PADDY,(110,120,70),1.4)
# ---- the Furrow and the wreck of the Long Patience ------------------------------------------------------------------------
fx0,fy0,fx1,fy1=330,1290,520,1640
L=math.hypot(fx1-fx0,fy1-fy0); ux,uy=(fx1-fx0)/L,(fy1-fy0)/L; ang=math.degrees(math.atan2(uy,ux))-90
P.line([(fx0,fy0),(fx1,fy1)],(16,60,48),52); P.line([(fx0,fy0),(fx1,fy1)],DEEP,42)
hx,hy=fx1+ux*150,fy1+uy*150
P.poly(box(hx+10,hy+14,92,170,ang),(10,20,10,140)); P.poly(box(hx-ux*80,hy-uy*80,88,150,ang),RUST,(30,20,16),1.4)
P.poly(box(hx+ux*92+8,hy+uy*92,80,130,ang+7),(128,70,48),(30,20,16),1.4)                   # the broken stern half, knocked askew
P.poly(box(hx+ux*150+14,hy+uy*150,50,40,ang+7),(96,90,84),(30,20,16),1)                    # engines
for k in range(-2,3): P.line(rot([(hx-ux*80-30,hy-uy*80+k*24),(hx-ux*80+30,hy-uy*80+k*24)],hx-ux*80,hy-uy*80,ang),(110,56,40),1.2)
P.poly(spline([(hx-ux*40-30,hy-uy*40),(hx-ux*40+10,hy-uy*40-26),(hx-ux*40+26,hy-uy*40+10),(hx-ux*40-6,hy-uy*40+30)],True),(70,130,60))  # trees on its back
# ---- Hullhaven: stilt houses along both banks of the Furrow and round the hull; boardwalks to paddies and jetties ------------
def stilt(x,y,deg=0,col=ROOF): P.poly(box(x+3,y+4,18,14,deg),(10,20,10,120)); P.poly(box(x,y,18,14,deg),col,(30,24,18),1)
for t in range(40,int(L)-10,30):
    for side in (-1,1):
        x=fx0+ux*t+(-uy)*side*40; y=fy0+uy*t+ux*side*40; stilt(x,y,ang+90)
ring=rot(oval(hx,hy,105,175,0,48),hx,hy,ang+0)
P.line(ring,(40,30,20),6); P.line(ring,TIMBER,3.6)
for k in range(0,48,3):
    x,y=ring[k]
    if math.hypot(x-(fx1-ux*20),y-(fy1-uy*20))>40: stilt(x+(x-hx)*.16,y+(y-hy)*.1,ang+k*7.5)
walks=[[(fx0+ux*40-uy*58,fy0+uy*40+ux*58),(470,1290),(520,1250)],                     # north: from the Furrow's head to the paddies
       [(hx-ux*40-90,hy-uy*40+10),(380,1700),(292,1720)],                                # west: to the West Arm jetty
       [(hx+80,hy+30),(700,1790),(740,1800)],                                            # east: to the East Arm jetty
       [(fx0-uy*-40,fy0+ux*-40),(380,1240),(410,1180)]]                                   # the commons path
for w in walks: P.line(spline(w),(40,30,20),6); P.line(spline(w),TIMBER,3.6)
for (x,y,a) in ((292,1720,0),(740,1800,0)):
    P.poly(box(x,y,40,10,a),TIMBER,(40,30,20),1)
    for k in (-14,0,14): P.poly(box(x+k,y+(14 if x<400 else -14),5,12,0),(90,70,50))         # dugouts
# ---- below the Confluence: the dyke, the Breach, the splay, the drowned polders, the pump house ---------------------------
dyke=[(468,2530),(522,3150),(908,3175)]
P.poly([(470,2540),(908,2540),(908,3165),(524,3150)],(64,126,108))                             # drowned polders: shallow water over the fields
for i in range(12):
    for j in range(6):
        x=548+j*58; y=2570+i*48
        if x<908: P.poly(box(x,y,54,44,0),None,(120,150,110),1.4)                             # the old field banks under water
P.poly(spline([(482,2680),(560,2600),(700,2620),(800,2760),(760,2900),(620,2930),(520,2800)],True),SAND)  # the splay
for pts in ([(490,2700),(560,2690),(640,2740),(720,2800)],[(495,2715),(580,2760),(630,2850),(660,2930)],[(492,2705),(560,2730),(590,2820)]):
    P.line(spline(pts),SILT,7)
P.line(dyke[:1]+[(478,2660)],(40,30,20),12); P.line(dyke[:1]+[(478,2660)],DYKE,9)             # the dyke, north of the breach
P.line([(486,2760)]+dyke[1:],(40,30,20),12); P.line([(486,2760)]+dyke[1:],DYKE,9)             # ... south of it
P.poly(box(482,2712,22,90,-5),RIVER)                                                           # THE BREACH
P.poly(box(548,3140,30,22,0),ROOF,(30,24,18),1)                                                 # the pump house at the sluice
P.line(spline([(522,3130),(500,3170),(455,3200)]),SILT,9)                                       # the sluice creek back to the river
# ---- the Lily Mere and its creek ----------------------------------------------------------------------------------------------
P.poly(oval(185,2870,185,230),REED); P.poly(oval(185,2870,150,195),MERE,(16,60,48),1.2)
P.line(spline([(318,2800),(326,2786),(332,2776)]),MERE,16)
for (x,y,r) in ((150,2740,22),(205,2810,28),(120,2880,20),(240,2940,24),(165,3010,26),(270,2850,18),(90,2800,16),(215,2700,16),(110,2960,16),(240,3040,16)):
    P.circle(x,y,r,LILY,(50,100,60),1); P.circle(x+r*.3,y-r*.3,4,BLOOM)
# ---- the Mangrove Narrows: the fishing camp, the weir creek --------------------------------------------------------------
P.line(spline([(908,3530),(800,3560),(700,3620),(600,3640),(500,3690)]),BACK,22)
for k in (-1,1): P.line([(640,3600+k*0),(660,3630+k*18)],(40,30,20),3)
P.line([(620,3620),(652,3660),(684,3615)],(110,80,50),3)                                         # the V weir
P.line([(330,3570),(350,3720)],TIMBER,4)                                                     # the camp's walk along the bank
for k in range(6): stilt(316+k*3.3,3582+k*26,8)
P.line([(345,3650),(412,3650)],TIMBER,4); P.poly(box(420,3640,5,14),(90,70,50)); P.poly(box(420,3664,5,14),(90,70,50))
P.snapshot()
# ---- annotations: flight lane, sites, ranges ------------------------------------------------------------------------------
for x in (299,597): P.line([(x,0),(x,H)],(255,225,60,120),1.4,dash=(16,14))
def site(x,y):
    P.circle(x,y,36,None,(255,120,90,220),1.4); P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],(255,120,90),(0,0,0),1)
for x,y in ((270,200),(780,810),(470,2150),(240,3480),(720,3880)): site(x,y)
for pts in (spline([(700,130),(850,120),(850,380),(700,380)],True),spline([(80,3340),(330,3360),(330,3560),(80,3580)],True),spline([(600,3720),(840,3720),(840,3820),(600,3820)],True),spline([(80,3800),(340,3780),(340,3990),(80,4000)],True)):
    P.poly(pts,(255,120,40,40),(255,140,60),1.4)
P.poly(spline([(318,1080),(450,1050),(476,1180),(420,1270),(320,1250)],True,6),(120,220,255,50),(120,220,255),1.6)
for n,x,y in ((1,140,380),(2,520,860),(3,600,1030),(4,400,1150),(5,410,1430),(6,680,1620),(7,280,1680),(8,170,1500),(9,800,1350),(10,460,2470),
              (11,440,2700),(12,700,2720),(13,620,3050),(14,560,3200),(15,90,2650),(16,300,3620),(17,700,3580),(18,520,3480)):
    P.mark(n,x,y)
P.name('THE KARST',230,300,20); P.name('HULLHAVEN ISLAND',480,2000,20); P.name('THE NARROWS',560,3330,18,(190,230,170)); P.name('DROWNED POLDERS',760,3060,15)
P.name('WEST ARM',236,2000,15,(255,255,255),90); P.name('EAST ARM',760,2050,15,(255,255,255),90); P.name('BACKSWAMP',150,3900,18,(190,230,170))
leg=[(1,'The karst + the survey post.','The only rock in the delta: limestone towers on the west bank. The river bends east round them. On top: the colony\'s old post, a hut, the radio mast (its beacon blinks: the set\'s one live light), a pad gone to grass.'),
(2,'The Fork.','The river splits round Hullhaven Island on a sand point.'),
(3,'The paddies.','Rice terraced into the island\'s high nose, above flood.'),
(4,'The commons.','Open grazing meadow on the levee: the herd lives here and only here.'),
(5,'The Furrow.','The dead-straight lagoon the colony ship ploughed when it came down from the north-west: the one straight line in the delta, pointing at the hull.'),
(6,'The wreck of the Long Patience (landmark).','The colony ship at the Furrow\'s end on the same heading, back broken, stern knocked askew, rusted, trees on its back. The town\'s hall and store.'),
(7,'Hullhaven.','Stilt houses packed along both banks of the Furrow and round the hull; boardwalks to the paddies and to a jetty on each arm, dugouts moored.'),
(8,'The West Arm.','Deep, dark, the main channel.'),
(9,'The East Arm.','Shallow, pale with silt, a sand bar: it is silting up.'),
(10,'The Confluence.','The arms rejoin below the island\'s tail (levee forest).'),
(11,'The Breach.','Last wet season the river broke the colony\'s straight dyke here.'),
(12,'The splay.','The fan of fresh pale sand and mud the flood spread through the gap, rivulets braided across it.'),
(13,'The drowned polders.','The square rice fields behind the dyke, under shallow water now; their banks still show.'),
(14,'The pump house + sluice.','The polders drain back to the river through the old sluice.'),
(15,'The Lily Mere.','The lowest ground: a round backswamp lake of giant lily pads and blooms, one creek to the river.'),
(16,'The fishing camp.','Six stilt huts and a jetty on the west bank of the Narrows.'),
(17,'The weir creek.','A side creek from the east backswamp with a V-shaped fish weir across it.'),
(18,'The Mangrove Narrows.','The river runs narrow and deep between dense mangrove, out at the bottom edge where it came in at the top.'),
(None,'Water',(RIVER,'jade-teal river; darker in the West Arm and Narrows, paler and silty in the East Arm; tea-dark backswamp water.')),
(None,'Levee forest',(LEVEE,'higher ground along every bank: tall trees, mangrove at the water\'s edge.')),
(None,'Backswamp',(PEAT,'low peat forest away from the river (the wildfires burn only here).')),
(None,'Marsh',(BACK,'still tea-dark backswamp water in reed beds (reed fringe = olive); each joins the mere, a creek or the dyke seep.')),
(None,'Flight lane',((255,225,60),'the middle third (dashed).')),
(None,'Launch sites',((255,120,90),'diamond + keep-out ring, in clearings of the backswamp / levee forest.')),
(None,'Wildfire range',((255,140,60),'peat fires: the backswamps only, clear of every site.')),
(None,'Herd range',((120,220,255),'the commons only.'))]
notes=['Flow logic: one river, top to bottom (the ship flies upriver); every creek starts and ends at water; nothing random.',
       'Everything painted (karst, paddies, wreck, Furrow, town, dyke, splay, polders, mere, camp, weir) gets keep-out discs.',
       'The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'VERDANT v2  Hullhaven, the Landing Delta  -  layout sketch v2 (bigger swamps)',
       'Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: the art will be painted lush and lit (value p90 ~.5) from this.',leg,notes)
