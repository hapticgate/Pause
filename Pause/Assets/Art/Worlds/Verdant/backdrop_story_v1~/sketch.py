"""Verdant v1 "The Highland Edge" (Autumn Canopy): the layout sketch of the 896 x 4096 story loop, every shape hand-placed from the story (no noise, no random).
python3 autumn_sketch.py <out layout png>   (CLEAN_PLAN=<png> writes the bare plan; CLASSMAP=<json> draws class colours)"""
import math, sys, os
sys.path.insert(0, os.environ.get('KIT', '/Users/sina/Developer/Pause/.claude/ws-swamp/Pause/Assets/Art/Worlds/src~/story_sketch'))
from kit import *
PLATEAU=(92,96,52); EVERGREEN=(48,78,52); VALLEY=(150,112,48); GOLD=(176,140,56); LARCH=(196,160,60)
RIVER=(40,128,120); POOL=(70,160,150); WHITE=(226,236,230); ROCK=(150,140,112); TALUS=(124,116,96); RAVINE=(40,46,34)
STONE=(170,160,128); MEADOW=(150,156,80); GRAVEL=(176,166,130); CHANNEL=(60,140,130); AMBER=(255,170,60)
P=Plan(PLATEAU)
def inside(poly,x,y):
    c=False
    for i in range(len(poly)):
        (x1,y1),(x2,y2)=poly[i],poly[i-1]
        if (y1>y)!=(y2>y) and x<(x2-x1)*(y-y1)/(y2-y1)+x1: c=not c
    return c
def band(pts,w,col):
    a=offset(pts,w/2); b=offset(pts,-w/2); P.poly(a+b[::-1],col)
edge=periodic([0,500,800,1050,1300,1600,1950,2050,2400,2900,3300,3700],[590,585,575,600,642,604,575,562,600,612,592,578])
low=periodic([0,600,1200,1800,2400,3000,3600],[742,760,734,748,722,752,736])
EP=[(edge(y),y) for y in range(-120,H+121,20)]
LP=[(low(y),y) for y in range(-120,H+121,20)]
# ---- ground: the plateau (high, west), its evergreen stands on the poorer ground, the valley (low, east) ---------------------------
for pts in (spline([(60,1400),(170,1380),(260,1500),(250,1700),(120,1720),(50,1600)],True),
            spline([(340,3500),(520,3480),(540,3800),(400,3860),(330,3700)],True),spline([(300,120),(480,100),(520,330),(400,420),(300,320)],True)):
    P.poly(pts,EVERGREEN)
    if CLASSMAP is None:                                                                       # dark conifer crowns: a forest stand, never a lake
        xs=[a for a,b in pts]; ys_=[b for a,b in pts]
        for y in range(int(min(ys_)),int(max(ys_)),14):
            for x in range(int(min(xs))+(7 if (y//14)%2 else 0),int(max(xs)),14):
                if inside(pts,x,y): P.circle(x,y,6,[(34,62,40),(58,92,58),(42,74,48)][(x+y)//14%3],(20,36,24),1)
P.poly(EP+[(908,H+120),(908,-120)],VALLEY)
band(LP,250,GOLD)                                                                              # the tallest gold canopy along the Lower River
if CLASSMAP is None:                                                                           # the valley drawn as tree crowns (it is forest, not fields)
    TONES=[(196,150,58),(170,112,44),(150,96,40),(206,168,70),(132,104,48),(184,128,50)]
    for y in range(-20,H+20,16):
        for x in range(560+(8 if (y//16)%2 else 0),900,16):
            if x>edge(y)+30: P.circle(x,y,7.2,TONES[(x*3+y*5)//16%6],(90,66,30),1)
# ---- the Edge: the cliff, its talus at the foot (east) -----------------------------------------------------------------------
# v2 (user: "make the mountain ranges bigger"): a taller Edge -- a broad cliff band, its shadow falling on the valley (light from the upper
# left), big talus fans at its foot -- the West Ridge along the plateau's west side, and the Crown, the highest peaks, where the Edge rises
SHADE=(96,72,34); RIDGE=(122,114,90); LIT=(178,168,132); DARKR=(84,78,62)
band(offset(EP,92),56,SHADE)                                                                   # the cliff's shadow on the valley floor (wide: the cliff is tall)
band(offset(EP,62),60,TALUS)                                                                   # the talus apron
# talus cones spilling from the gullies (2026-11-30, the geometry audit: they were ovals half under the face, painted as round ledges
# bitten out of the cliff): each cone starts narrow in its gully at the cliff's foot and spreads downslope (east, a little south) in a
# ragged lobed toe of fallen blocks, one side longer than the other -- the scarp's foot is broken, never a half-disc. Reference: the scree
# cones under the limestone scarps of the Dolomites and the gritstone edges of the Peak District, seen from the air.
def cone(x, y, i):
    pts=[(x+40,y-10)]
    for k in range(25):
        a=math.radians(-48+108*k/24)
        R=(58+10*math.sin(i*1.7))*(1+.16*math.sin(3*a+i*.9)+.09*math.sin(7*a+i*2.3)+.05*math.sin(13*a+i))*(1+.25*(k/24))
        pts.append((x+40+R*math.cos(a)*.9, y+R*math.sin(a)*1.25))
    pts.append((x+40,y+12)); return pts
for i,y in enumerate(range(150,H,420)):
    x=edge(y); P.poly(cone(x,y,i),TALUS,(96,90,74),1)
# the cliff FACE, seen steeply from above: a broad band shading from the lit lip (west) down to the dark foot (east), ribbed across by
# gullies and buttresses running DOWN the face (lines across the band), so it reads as a drop and never as the top of a wall
FACE=[(184,172,136),(160,150,118),(138,128,100),(116,108,84),(94,88,70),(74,70,56)]
for k,c in enumerate(FACE): band(offset(EP,-12+k*10+5),10.6,c)
band(offset(EP,-16),5,LIT)
if CLASSMAP is None:
    for y in range(-100,H+100,13):
        x=edge(y); L=34+((y*7)%5)*7
        P.line([(x-8,y),(x-8+L*.55,y+5),(x-8+L,y+3+(y%3))],(70,64,50),2.2)                    # a gully
        P.line([(x-6,y+5),(x-6+L*.5,y+9)],(196,186,150),1.2)                                  # the buttress beside it, lit
ridge=periodic([0,500,1000,1300,1700,2200,2600,2950,3350,3700],[150,160,140,115,125,165,175,95,95,150])
RP=[(ridge(y),y) for y in range(-120,H+121,20)]
P.poly([(-20,y) for x,y in RP][::-1]+RP,RIDGE)                                                 # the West Ridge
P.line([(ridge(y)*.45,y) for y in range(-120,H+121,20)],LIT,5)                                # its crest
for y in range(80,H,260):                                                                      # its peaks, lit to the upper left
    x=ridge(y)*.45; P.poly([(x,y-34),(x+26,y+10),(x,y+22),(x-24,y+8)],DARKR); P.poly([(x,y-34),(x-24,y+8),(x,y+22)],LIT)
# the Crown: one massif of bare rock on the Edge's lip -- an irregular mass with scree aprons, its summits joined by a crest; each summit
# faceted (lit to the upper left, shadowed to the lower right), ridges running out from it: mountains, not cones
CROWN=[(430,2470,1.2),(520,2410,1.45),(480,2600,1.0),(390,2620,.8),(560,2560,.9)]
P.poly(spline([(360,2400),(470,2330),(600,2350),(625,2500),(610,2660),(500,2700),(360,2690),(330,2560)],True),(132,124,100))   # scree and rock base
P.poly(spline([(380,2420),(470,2360),(585,2380),(600,2510),(585,2640),(500,2670),(380,2660),(355,2560)],True),RIDGE)
P.line([(430,2470),(520,2410),(560,2560),(480,2600),(390,2620)],(214,204,170),3)               # the crest joining the summits
for (x,y,s_) in CROWN:
    arms=[(-74,-30),(-20,-78),(40,-62),(70,6),(30,64),(-30,58),(-66,30)]
    pk=[(x+a*s_*.8,y+b*s_*.8) for a,b in arms]
    P.poly([(a+10,b+12) for a,b in pk],(30,26,16,120))
    for i in range(len(pk)):
        a,b=pk[i],pk[(i+1)%len(pk)]
        lit=(a[0]+b[0])/2-x+(a[1]+b[1])/2-y < 0                                                   # facets facing the upper left catch the sun
        P.poly([(x,y),a,b],LIT if lit else DARKR)
    for a in pk: P.line([(x,y),a],(206,196,160),1.4)
# ---- the Lower River, its gravel bars, the oxbow -----------------------------------------------------------------------------
band(LP,92,(20,60,50)); band(LP,80,RIVER)
for (x,y,a) in ((770,620,-10),(720,1240,12),(752,2480,-8),(712,3640,10)): P.poly(oval(x,y,18,46,a),GRAVEL)
P.line(oval(800,3330,60,120,0,40,-80,80),(20,60,50),28); P.line(oval(800,3330,60,120,0,40,-80,80),RIVER,22)    # the oxbow lake
# ---- the Upper River: rises in the Tarn, south through the seam, down the plateau's west, over the Edge -------------------------
up=spline([(250,3330),(232,3600),(214,3900),(200,H),(188,H+400),(205,H+800),(172,H+1200),(210,H+1550),(330,H+1800),(470,H+1930),(562,H+2000)],n=24)
band(up,84,(20,60,50)); band(up,72,RIVER)
# the Tarn (2026-11-30, the geometry audit: was a perfect oval in an even larch ring): a glacial tarn in a cirque under the West Ridge --
# a broad head against the scree of the ridge (west), a shore that wanders in coves and points, a rock bar at the south where the Upper
# River spills out; the larches stand thick on the sheltered east shore and thin out on the scree. Reference: the cirque tarns of the
# Tatras and the Scottish Highlands (Lochnagar), seen from the air.
TARN_RING=[(110,2990),(170,2940),(250,2928),(330,2950),(392,3010),(410,3100),(396,3200),(360,3280),(300,3350),(250,3372),(190,3340),(130,3280),(92,3190),(86,3080)]
TARN=[(126,3040),(160,2998),(204,2980),(244,2972),(292,2986),(332,3014),(356,3062),(368,3120),(350,3180),(334,3236),(300,3282),(266,3324),
      (236,3314),(204,3292),(166,3262),(132,3210),(114,3144),(112,3086)]
def jag(pts, amp, ph):
    pts=spline(pts,True,8); n=len(pts); out=[]
    for i,(x,y) in enumerate(pts):
        t=2*math.pi*i/n; a=pts[i-1]; b=pts[(i+1)%n]; tx,ty=b[0]-a[0],b[1]-a[1]; l=math.hypot(tx,ty) or 1
        d=amp*(.5*math.sin(4*t+ph)+.3*math.sin(9*t+2.1*ph+1)+.2*math.sin(17*t+3.7*ph+2))
        out.append((x+ty/l*d, y-tx/l*d))
    return out
P.poly(jag(TARN_RING,16,.7),LARCH); P.poly(jag(TARN,9,2.2),RIVER,(20,60,50),1.4)
# ---- the Great Fall, the plunge pool, the outlet to the Lower River; the gauge and its beacon ---------------------------------
P.poly(box(590,2005,60,40,-8),WHITE)                                                         # the fall over the Edge
P.circle(648,2030,46,POOL,(20,60,50),1.4); P.circle(648,2030,24,WHITE)
P.line(spline([(690,2040),(715,2070),(728,2110)]),RIVER,40)
P.poly(box(556,1972,12,10),STONE,(30,30,26),1); P.circle(556,1966,4,AMBER)
# ---- the Stair, the Shrine, the gatehouse ------------------------------------------------------------------------------------
for (x,y) in ((512,2088),(540,2122),(506,2146)): P.poly(box(x+3,y+4,22,22),(20,20,10,120)); P.poly(box(x,y,22,22),STONE,(40,36,26),1.2); P.circle(x,y,6,(150,90,40))
P.line([(552,2110),(586,2130),(574,2152),(610,2170),(600,2190),(636,2200)],STONE,6)
P.poly(box(656,2206,26,18),STONE,(40,36,26),1.2)
# ---- the brook, its Ravine, the Twin Falls ---------------------------------------------------------------------------------
brook=spline([(330,620),(400,690),(480,745),(560,775),(586,782)])
band(brook,64,RAVINE); band(brook,16,RIVER)
for dy in (-10,10): P.poly(box(600,782+dy,30,8,4),WHITE)
P.line(spline([(612,782),(660,790),(712,800)]),RIVER,16)
P.circle(330,620,10,RIVER)                                                                      # the springs
# ---- the intake weir, the channel, the aqueduct over the Ravine, the terraces -------------------------------------------------
P.line([(160,470),(232,470)],STONE,7)                                                           # the weir across the Upper River
ch=spline([(214,476),(300,560),(392,640),(426,668)])
P.line(ch,STONE,9); P.line(ch,CHANNEL,4)
aq=[(426,668),(458,790)]
P.line(aq,(30,30,20,140),18); P.line(aq,STONE,12); P.line(aq,CHANNEL,4)
for k in range(1,6): t=k/6; P.circle(426+32*t,668+122*t,3,(60,56,44))
ch2=spline([(458,790),(470,840),(476,880)]); P.line(ch2,STONE,9); P.line(ch2,CHANNEL,4)
MEADOW_PTS=[]
for k in range(240):                                                                            # the terraces' meadow: the spur's open ground, its edge
    a=2*math.pi*k/240; f=1+.08*math.sin(2*a+.6)+.05*math.sin(5*a+1.9)+.02*math.sin(11*a+.3)     # wandering where the forest takes it back
    x=470+200*f*math.cos(a); y=1100+215*f*math.sin(a); MEADOW_PTS.append((min(x,edge(y)-14),y))
P.poly(MEADOW_PTS,MEADOW,(110,110,60),1.4)
# the terrace walls, stepping down east toward the Edge (2026-11-30, the geometry audit: the first plan's five even concentric arcs read as a
# drawn target). Field terraces follow the spur's contours: the walls bulge where the spur noses out and pull in at its gullies (a
# deterministic sum of sines per wall: no noise, no random), the steps are uneven, the walls are broken where they slumped and taper away at
# their ends into the slope. Reference: abandoned dry-stone farming terraces on the Andean slopes at Pisac and in the Ligurian hills.
WALL=(118,112,64)
def contour(i, r, a0, a1):
    pts=[]
    for k in range(61):
        a=math.radians(a0+(a1-a0)*k/60)
        rr=r*(1+.06*math.sin(2*a+i*.9)+.03*math.sin(4*a+i*1.7)+.012*math.sin(9*a+i*.7))
        x=330+(rr+55)*math.cos(a); y=1100+(rr*1.05+55)*math.sin(a)
        pts.append((min(x,edge(y)-14),y))
    return pts
def wall(pts, gaps):
    n=len(pts); seg=[]; runs=[]
    for k,p in enumerate(pts):
        if any(g0<=k<g1 for g0,g1 in gaps):
            if len(seg)>1: runs.append(seg)
            seg=[]
        else: seg.append(p)
    if len(seg)>1: runs.append(seg)
    for r in runs:                                                                              # each run tapers at both ends into the slope
        m=len(r)
        if m<6: P.line(r,WALL,1.6); continue
        q=max(2,m//5)
        P.line(r[:q+1],WALL,1.6); P.line(r[q:m-q],WALL,3); P.line(r[m-q-1:],WALL,1.6)
for i,(r,a0,a1,gaps) in enumerate(((44,-52,58,((20,26),)),(92,-62,64,((9,13),(38,45))),(128,-56,50,((26,31),)),
                                   (178,-60,60,((14,18),(44,52))),(214,-48,44,((30,36),)),(246,-38,30,((8,12),)))):
    wall(contour(i,r,a0,a1),gaps)
# ---- the hermit's hut on the Tarn's north shore: the one lived-in place (a thin smoke line, a kitchen garden, a path to the water) ----
P.poly(box(212,2902,22,16,-6),(20,20,10,120)); P.poly(box(208,2898,22,16,-6),(112,84,56),(40,30,20),1.2)       # the hut, turf-roofed
P.poly(box(236,2906,18,14,-6),(104,112,60),(70,60,40),1)                                                         # its kitchen garden
P.line([(214,2908),(226,2930),(236,2950)],(150,136,104),2)                                                      # the path to the water
P.snapshot()
# ---- annotations -------------------------------------------------------------------------------------------------------------
for x in (299,597): P.line([(x,0),(x,H)],(255,225,60,120),1.4,dash=(16,14))
def site(x,y):
    P.circle(x,y,36,None,(255,120,90,220),1.4); P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],(255,120,90),(0,0,0),1)
for x,y in ((420,300),(440,1700),(470,2840),(450,3750),(690,2900)): site(x,y)
for pts in (spline([(420,2920),(560,2920),(560,3300),(420,3300)],True),spline([(320,3420),(540,3420),(540,3620),(320,3640)],True),spline([(280,1420),(540,1430),(540,1600),(300,1600)],True),spline([(210,2250),(330,2250),(330,2700),(210,2700)],True)):
    P.poly(pts,(255,120,40,40),(255,140,60),1.4)
P.poly([(min(x,edge(y)-20),y) for x,y in oval(470,1100,190,205,0,240)],(120,220,255,40),(120,220,255),1.6)
for n,x,y in ((1,640,1450),(2,520,1985),(3,480,2190),(4,140,470),(5,380,720),(6,640,740),(7,400,1100),(8,250,2900),(9,860,3330),(10,800,1900),(11,150,1050),(12,700,2250),(13,60,1800),(14,560,2330),(15,170,2870)):
    P.mark(n,x,y)
P.name('THE PLATEAU (high)',300,1950,20); P.name('THE VALLEY (low)',770,2600,16,(255,255,255),90); P.name('THE EDGE',612,3050,15,(255,255,255),80); P.name('UPPER RIVER',150,3700,15,(255,255,255),90)
leg=[(1,'The Edge.','One long, tall cliff the whole loop down the east side: a broad rock face (lit lip, dark foot), big talus fans and fallen blocks below it, its shadow on the valley floor. The plateau (high) to its west, the valley (low) far below to its east; it bulges under the terraces\' spur and is notched by the Great Fall.'),
(2,'The Great Fall.','The Upper River plunges over the Edge into a round plunge pool (white water, mist) and joins the Lower River. The colony\'s stream gauge on the lip: its beacon blinks (the set\'s one live light).'),
(3,'The Stair and the Shrine.','The Old Ones\' stair cut down the cliff beside the fall; three roofless shrine towers (a tree in each) on top; a gatehouse at the foot.'),
(4,'The intake.','The Old Ones\' stone weir across the Upper River; their cut channel leaves it eastward.'),
(5,'The aqueduct over the Ravine.','Tall stone arches carry the channel across the Ravine to the terraces.'),
(6,'The Twin Falls.','The brook leaves its Ravine over the Edge in two ribbons and runs to the Lower River.'),
(7,'The Terraces.','The Old Ones\' curved field terraces on the plateau spur above the Edge: an open autumn meadow now. The herd lives here and only here.'),
(8,'The Tarn.','A highland lake ringed with golden larches: the Upper River rises here and flows south through the loop\'s seam.'),
(9,'The oxbow lake.','A bend the Lower River left behind.'),
(10,'The Lower River.','The valley\'s river, the whole loop, gravel bars, the tallest gold canopy on its banks.'),
(11,'The Upper River.','Meanders down the plateau\'s west side, swings east to the Great Fall.'),
(12,'The valley floor.','Broad, wet, the brightest autumn gold, in the Edge\'s shadow at its foot.'),
(13,'The West Ridge.','A rocky ridgeline along the plateau\'s west side, its peaks in a row; the Upper River runs in the trough below it.'),
(15,'The hermit\'s hut.','The one lived-in place: a lone hut on the Tarn\'s north shore, a thin smoke line, a kitchen garden, a path to the water.'),
(14,'The Crown.','The highest peaks: bare rock summits where the Edge rises, just south of the Great Fall.'),
(None,'Plateau',(PLATEAU,'mixed copper / ochre broadleaf; dark evergreen stands on the poorer ground.')),
(None,'Valley',(VALLEY,'gold and amber broadleaf, tallest along the river.')),
(None,'Flight lane',((255,225,60),'the middle third (dashed): plateau forest, the Ravine, the terraces\' west end, the Tarn\'s shore.')),
(None,'Launch sites',((255,120,90),'diamond + keep-out ring, in clearings of the plateau and valley forest.')),
(None,'Wildfire range',((255,140,60),'autumn forest fires: the unbroken plateau forest, clear of every site.')),
(None,'Herd range',((120,220,255),'the terraces\' meadow only.'))]
notes=['Flow logic: one river system, all downhill; every waterfall is where water reaches the Edge, nowhere else; every stream starts at a spring, the Tarn or a river and ends in a river.',
       'Everything painted (Edge, falls, pool, stair, shrine, gatehouse, intake, channel, aqueduct, Ravine, terraces, Tarn, rivers, oxbow) gets keep-out discs.',
       'The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'VERDANT v1  The Highland Edge (Autumn Canopy)  -  layout sketch v2 (bigger mountains)',
       'Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: the art will be painted lush, lit and autumn-coloured from this.',leg,notes)
