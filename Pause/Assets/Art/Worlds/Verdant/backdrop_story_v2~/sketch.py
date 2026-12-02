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
# Natural forms (2026-11-30, the geometry audit: the first plan's marshes were smooth ovals inside an even reed ring, painted as perfect
# oval ponds behind ring dykes). A backswamp pond is a ragged lagoon: its shore wanders in and out (a deterministic sum of sines along the
# shore, phase per pond: no noise, no random), the reed bed is wide in one bay and gone in another, peat forest juts into the water in
# tongues and sits on it as islets, and reed islands stand in the open water. Reference: the backswamp lagoons of the Sundarbans and
# the Okavango.
def wobble(pts, amp, ph, k=(3, 5, 9)):
    n=len(pts); out=[]
    for i,(x,y) in enumerate(pts):
        t=2*math.pi*i/n; a=pts[i-1]; b=pts[(i+1)%n]; tx,ty=b[0]-a[0],b[1]-a[1]; l=math.hypot(tx,ty) or 1
        d=amp*(.55*math.sin(k[0]*t+ph)+.3*math.sin(k[1]*t+2.1*ph+1)+.15*math.sin(k[2]*t+3.7*ph+2))
        out.append((x+ty/l*d, y-tx/l*d))
    return out
def marsh(outer,inner,ph=0.,tongues=(),islets=()):
    o=wobble(spline(outer,True,10),22,ph); w=wobble(spline(inner,True,10),13,ph+2.3)
    P.poly(o,REED); P.poly(w,BACK,(16,50,40),1)
    for (x,y,rx,ry,a) in tongues: P.poly(wobble(oval(x,y,rx,ry,a,24),5,ph+x*.01),PEAT)          # peat forest reaching into the water
    for (x,y,r) in islets: P.poly(wobble(oval(x,y,r,r*.7,(x*7)%180,18),3,ph+y*.01),REED)          # reed islands in the open water
marsh([(700,430),(790,410),(850,440),(882,540),(870,640),(840,712),(770,728),(712,668),(690,560)],
      [(724,462),(800,445),(838,480),(858,560),(846,650),(808,690),(768,696),(726,640),(712,560)],.7,
      tongues=((842,520,30,14,-20),(740,640,24,12,30)),islets=((790,560,14),(812,640,10)))                                    # head, east: the karst bend's backswamp
marsh([(-12,50),(90,58),(160,90),(196,170),(170,240),(120,292),(-12,300)],
      [(-12,88),(80,96),(140,122),(165,176),(140,232),(100,262),(-12,266)],1.9,
      tongues=((150,200,26,12,40),),islets=((70,170,12),))                                                                      # head, west, behind the karst
marsh([(-12,2430),(110,2448),(205,2480),(262,2570),(250,2660),(205,2706),(-12,2700)],
      [(-12,2466),(100,2484),(182,2512),(230,2590),(220,2650),(190,2676),(-12,2668)],3.1,
      tongues=((120,2470,28,12,8),(210,2640,22,12,-30)),islets=((80,2580,13),(160,2560,9)))                                    # the west backswamp above the mere, opening into it
marsh([(530,3192),(640,3186),(760,3204),(908,3196),(908,3306),(790,3300),(690,3316),(560,3272)],
      [(562,3214),(650,3210),(770,3226),(908,3220),(908,3284),(800,3282),(700,3292),(586,3256)],4.4,
      tongues=((660,3200,26,10,4),(820,3290,30,10,-6)),islets=((740,3254,10),))                                                # below the dyke: the polders' seep marsh
marsh([(700,3418),(800,3404),(908,3398),(908,3604),(830,3596),(760,3560),(716,3500)],
      [(730,3440),(810,3430),(908,3426),(908,3572),(836,3566),(776,3536),(744,3490)],5.6,
      tongues=((800,3420,24,10,10),(760,3540,22,12,40)),islets=((850,3500,12),))                                               # narrows, east: the weir creek's source
marsh([(-12,3052),(90,3070),(150,3100),(204,3180),(186,3250),(140,3290),(-12,3296)],
      [(-12,3088),(80,3104),(126,3130),(172,3196),(150,3246),(110,3264),(-12,3264)],6.8,
      tongues=((120,3100,24,10,12),),islets=((60,3180,11),))                                                                   # below the mere, draining into it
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
# the old field banks under water (2026-11-30, the geometry audit: the first plan's ruler grid of equal squares). Polders are laid out from
# their dyke: the long banks run with the dyke (bending a little where the dyke bends and the land falls toward the river), at uneven
# spacing; the cross banks are set per strip, never lined up with the next strip's, a little skewed; plots narrow and widen; banks have
# slumped away in places (gaps) and the breach's flood washed them out near the splay. Reference: the old rice polders of the Mekong delta.
def dx_dyke(y): return 468+(y-2530)*(522-468)/(3150-2530)
LONG=(40,92,150,196,262,318,371)
CROSS=((2580,2626,2690,2731,2800,2858,2905,2978,3036,3090),(2566,2622,2668,2742,2790,2846,2930,2984,3050,3104),
       (2598,2644,2710,2760,2822,2870,2936,2992,3040,3098),(2574,2640,2682,2748,2812,2852,2914,2970,3030,3088),
       (2590,2632,2700,2752,2808,2880,2926,2996,3062,3110),(2570,2628,2676,2736,2796,2850,2918,2960,3026,3084),
       (2604,2652,2694,2770,2818,2864,2944,2990,3044,3100),(2582,2620,2688,2730,2798,2856,2902,2976,3034,3092))
GAPS={(1,2700),(3,2930),(4,2640),(6,2830),(2,3020),(5,3060)}
BANK=(120,150,110)
def bend(o,y): return o+6*math.sin((y-2540)/170.+o*.03)+(y-2540)*.012*(o/100.)
for o in LONG:
    pts=[(dx_dyke(y)+bend(o,y),y) for y in range(2550,3150,10)]
    pts=[p for p in pts if p[0]<906]
    run=[]
    for p in pts:
        if any(abs(p[1]-gy)<16 and LONG.index(o)==gi for gi,gy in GAPS):
            if len(run)>1: P.line(run,BANK,2.2)
            run=[]
        else: run.append(p)
    if len(run)>1: P.line(run,BANK,2.2)
edges=(0,)+LONG+(460,)
for si in range(len(edges)-1):
    for k,y in enumerate(CROSS[si%len(CROSS)]):
        if (si*7+k*3)%11==0: continue                                                           # a cross bank slumped away
        o0,o1=edges[si],edges[si+1]; sk=((si*5+k*3)%7-3)*1.6                                   # each a little skewed
        a=(dx_dyke(y)+bend(o0,y)+3,y-sk); b=(dx_dyke(y)+bend(o1,y)-3,y+sk)
        if a[0]<906: P.line([a,(min(b[0],906),b[1])],BANK,2.2)
P.poly(spline([(482,2680),(560,2600),(700,2620),(800,2760),(760,2900),(620,2930),(520,2800)],True),SAND)  # the splay
for pts in ([(490,2700),(560,2690),(640,2740),(720,2800)],[(495,2715),(580,2760),(630,2850),(660,2930)],[(492,2705),(560,2730),(590,2820)]):
    P.line(spline(pts),SILT,7)
P.line(dyke[:1]+[(478,2660)],(40,30,20),12); P.line(dyke[:1]+[(478,2660)],DYKE,9)             # the dyke, north of the breach
P.line([(486,2760)]+dyke[1:],(40,30,20),12); P.line([(486,2760)]+dyke[1:],DYKE,9)             # ... south of it
P.poly(box(482,2712,22,90,-5),RIVER)                                                           # THE BREACH
P.poly(box(548,3140,30,22,0),ROOF,(30,24,18),1)                                                 # the pump house at the sluice
P.line(spline([(522,3130),(500,3170),(455,3200)]),SILT,9)                                       # the sluice creek back to the river
# ---- the Lily Mere and its creek ----------------------------------------------------------------------------------------------
# the Lily Mere (2026-11-30, the geometry audit: was a perfect oval in an even reed ring): a round-ish oxbow lake with a wandering
# shore, a wide reed bed on its south-west, forest down to the water on the north-east, two peat points. Reference: an oxbow lagoon
# of the Okavango / the Sundarbans.
P.poly(wobble(spline([(30,2650),(150,2632),(280,2660),(352,2760),(360,2900),(320,3040),(220,3108),(90,3100),(14,3000),(0,2780)],True,10),20,8.1),REED)
P.poly(wobble(spline([(60,2690),(160,2676),(262,2700),(320,2786),(330,2900),(298,3010),(210,3064),(100,3060),(40,2980),(34,2780)],True,10),11,9.3),MERE,(16,60,48),1.2)
for (x,y,rx,ry,a) in ((300,2720,34,14,-40),(312,3000,30,12,35)): P.poly(wobble(oval(x,y,rx,ry,a,24),5,x*.01),PEAT)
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
