"""Ember v3 "Ash Ridges" (wild redo): The Ashfall Lee -- the layout sketch of the 896 x 4096 loop, every shape hand-placed from the story
(no noise, no random). A plain buried in ash from a great volcano off to the west: the west wind has combed the ash into long ridges across
its path, rain has cut them into gullies that drain to one mudflow wash, a young cinder cone in the east has sent one lava flow down into
the wash.   python3 sketch.py <out layout png>   (CLEAN_PLAN=<png> writes the bare plan)"""
import math, sys, os
sys.path.insert(0, os.environ.get('KIT', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src~', 'story_sketch')))
from kit import *
ASH=(112,104,96); LIT=(156,146,132); CREST=(184,174,156); LEE=(72,66,62); TROUGH=(92,86,80); GULLY=(60,54,52)
MUD=(176,170,160); BAR=(196,190,178); THREAD=(92,112,104); ROCK=(46,42,42); ROCK_L=(70,64,60); TAIL=(132,124,114)
CRUST=(40,34,32); GLOW=(255,150,50); CORE=(255,220,120); SULF=(196,180,80); STEAM=(220,220,214)
P=Plan(ASH)
def mix(a,b,t): return tuple(int(round(p+(q-p)*t)) for p,q in zip(a,b))
def band(pts,w,col):
    a=offset(pts,w/2); b=offset(pts,-w/2); P.poly(a+b[::-1],col)
wash=periodic([0,700,1300,1800,2250,2650,3050,3450,3800],[450,410,456,500,596,664,668,610,500])   # bends east round the volcano's foot
WP=[(wash(y),y) for y in range(-120,H+121,16)]
# ---- the kipukas' ash tails (drawn first, under the ridges' ends): wind from the west piles ash in each island's lee -------------
KIP=[(220,900,58,44),(300,1700,68,50),(210,3780,54,40)]
for (x,y,rx_,ry) in KIP:
    P.poly([(x-10,y-ry*.8),(x+rx_+190,y-6),(x+rx_+200,y+4),(x-10,y+ry*.8)],TAIL)
# ---- the ash ridges: crests across the wind (north-south), a long lit windward slope on the west, a steep dark lee face on the east ----
# each (base x, y0, y1, phase): a ridge runs a stretch of the loop and ends; where two are close they fork (Y-junctions at the ends)
RIDGES=[(110,-200,1500,0),(118,1640,2900,300),(124,3040,4300,600),
        (196,-100,760,200),(205,1080,2300,500),(190,2420,3260,100),(200,3600,4200,400),
        (290,200,1250,700),(300,1900,2650,250),(282,2850,3300,650),
        (560,-150,1100,50),(570,2000,2440,350),(552,2750,3900,150),
        (640,-80,950,450),(652,1800,2380,600),(636,2700,4150,0),
        (730,300,1080,250),(724,1500,2350,800),(740,2650,3600,350),(728,3800,4400,100),
        (812,-200,1300,600),(806,1420,2900,0),(816,3000,4300,450)]
def rpts(bx,y0,y1,ph): return [(bx+20*math.sin(2*math.pi*(y+ph)/1100)+8*math.sin(2*math.pi*(y+ph)/390)-14*abs(math.sin(math.pi*(y+ph)/260)),y) for y in range(y0,y1+1,12)]   # sinuous, scalloped: arcs bulging west between cusps
# ---- the drainage: gullies from the troughs between the ridges to the wash, each joining it pointing downstream (south) ----------
GUL=[[(120,520),(200,580),(300,640),(370,690)],[(140,1560),(240,1610),(330,1660),(wash(1720)-30,1720)],
     [(250,3880),(330,3930),(wash(3990)-30,3990)],[(860,1360),(780,1420),(690,1470),(600,1540),(wash(1620)+30,1620)],
     [(860,2940),(760,2980),(680,3020),(600,3070),(wash(3130)+30,3130)],[(700,640),(620,680),(540,720),(wash(780)+30,780)],
     [(800,3720),(700,3760),(600,3800),(wash(3860)+30,3860)],[(150,1080),(250,1130),(wash(1190)-30,1190)]]
GPTS=[p for g in GUL for p in spline(g)]
CONE=(720,1250)
VC=(272,2850); VRX,VRY=262,610                                                                 # the great volcano: its cone fills the west of this stretch
def onvolc(x,y,m=1.0): return ((x-VC[0])/(VRX*m))**2+((y-VC[1])/(VRY*m))**2<1
for (bx,y0,y1,ph) in RIDGES:
    pts=[(x,y) for x,y in rpts(bx,y0,y1,ph) if abs(x-wash(y))>64 and math.hypot(x-CONE[0],y-CONE[1])>110 and min(math.hypot(x-a,y-b) for a,b in GPTS)>30 and not onvolc(x,y,1.08)]
    runs=[[]]
    for p in pts:
        if runs[-1] and p[1]-runs[-1][-1][1]>12: runs.append([])
        runs[-1].append(p)
    for r in runs:
        if len(r)<4: continue
        n=len(r); taper=[max(0,min(1,i/14,(n-1-i)/14))**.8 for i in range(n)]
        sc=[abs(math.sin(math.pi*(y+ph)/260)) for x,y in r]
        # a SHARP SINUOUS CREST, a broad smooth lit windward slope (west) fading into the ash with no edge, a narrow steep dark lee face
        # (east) deepest in the middle of each scallop: no slab, no flat top, no square end (each ridge tapers to a point)
        for f,c in ((1.0,mix(ASH,LIT,.3)),(.7,mix(ASH,LIT,.6)),(.4,mix(ASH,LIT,.85)),(.18,LIT)):
            P.poly([(x-40*f*t*(.7+.3*q),y) for (x,y),t,q in zip(r,taper,sc)]+r[::-1],c)
        P.poly(r+[(x+16*t*(.4+.8*q),y+2*q) for (x,y),t,q in zip(r,taper,sc)][::-1],LEE)
        P.line(r,CREST,1.6)
        for i in range(3,n-3,5):                                                  # rills down the lit slope, cut by the rain
            x,y=r[i]; P.line([(x-4,y),(x-30*taper[i],y+12)],mix(ASH,TROUGH,.6),1)
# ---- the great volcano: the loop's landmark, a massive cone (about 60% of the width, 1200 texels tall), summit crater glowing ----------
P.poly(oval(VC[0]+12,VC[1]+16,VRX+18,VRY+18),(26,22,22,150))
P.poly(oval(*VC,VRX+16,VRY+16),(90,82,76))                                                     # the ash apron round its foot
for m,c in ((1.0,(70,60,56)),(.8,(78,66,60)),(.6,(86,72,64)),(.4,(94,78,68)),(.22,(100,82,70))):
    P.poly(oval(VC[0],VC[1]-30*(1-m),VRX*m,VRY*m),c)                                            # the flanks rising to the summit
P.poly(oval(VC[0]-50,VC[1]-120,VRX*.55,VRY*.5,0,40,150,300),(120,106,94))                      # the upper-left flanks, lit
CR=(286,2770)
for a in range(0,360,9):                                                                        # barrancos: erosion gullies down the full radius
    r=math.radians(a); P.line([(CR[0]+186*math.cos(r),CR[1]+190*math.sin(r)),(VC[0]+VRX*.98*math.cos(r),VC[1]+VRY*.98*math.sin(r))],(54,46,44),1.5)
# the collapsed side vent: a horseshoe scar where the north-west flank slid away, a small vent steaming in its floor
P.poly(oval(170,2460,70,90,-30),(58,50,48),(40,34,32),1.4); P.line(oval(170,2460,70,90,-30,30,200,520),(130,116,102),3)
P.circle(186,2486,9,(40,30,28)); P.circle(186,2486,4,(200,120,60))
# the old flow: long cooled, black, no glow, down the south-west flank (the volcano's history)
old=spline([(196,2930),(180,3010),(160,3150),(150,3320),(180,3460),(230,3560)]); band(old,46,(34,30,30)); band(old,34,(44,40,40))
# the summit crater (user, 2026-11-30: "make the lava crater portion much bigger"): a wide collapsed caldera ~2.3x the first one, its
# rim stepped down in terraces where the walls slumped in, a ring of spatter ramparts round a broad lava lake, crust rafts drifting on it,
# and three overflow notches in the east and south rim where the live flows spill out
P.circle(CR[0]+10,CR[1]+12,192,(20,16,16,150)); P.circle(*CR,188,(70,58,54),(30,24,22),1.8)          # the outer rim
for rr,c in ((172,(84,70,62)),(158,(60,50,46)),(146,(78,64,58)),(134,(52,42,40))):                    # the slump terraces stepping down
    P.circle(*CR,rr,c,(36,28,26),1.2)
P.circle(*CR,122,(40,30,28))                                                                            # the ledge round the lake
for k in range(22):                                                                                     # spatter ramparts: lumps of frozen spatter ringing the lake
    a=math.radians(k*360/22+7); r_=118+(k*5)%7; P.circle(CR[0]+r_*math.cos(a),CR[1]+r_*math.sin(a),7+(k%3)*2,(58,44,40),(28,20,18),1)
P.circle(*CR,108,GLOW)                                                                                  # the lava lake
for (dx,dy,rx_,ry_,d) in ((-40,-30,26,16,20),(30,-52,20,12,-15),(48,22,24,15,35),(-22,40,30,14,-10),(-64,18,16,10,60),(6,-6,14,9,0),(70,-12,12,8,10)):
    P.poly(oval(CR[0]+dx,CR[1]+dy,rx_,ry_,d),(70,40,30),(150,70,34),1.2)                               # crust rafts drifting on it
for (dx,dy,r_) in ((-6,-4,30),(36,-24,14),(-40,52,12),(60,40,10)): P.circle(CR[0]+dx,CR[1]+dy,r_,CORE)   # the hottest upwellings
for (ax,ay,bx,by) in ((380,2690,432,2652),(394,2806,462,2808),(320,2876,338,2948)):                    # the three overflow notches in the rim
    P.line([(ax,ay),(bx,by)],CRUST,30); P.line([(ax,ay),(bx,by)],GLOW,12); P.line([(ax,ay),(bx,by)],CORE,4)
# ---- the wash: the mudflow channel the whole loop, braided bars, one warm thread of water --------------------------------------
for g in GUL:
    s_=spline(g); P.line(s_,GULLY,7); P.line(s_,TROUGH,3)
band(WP,90,(74,68,64)); band(WP,76,MUD)
for (y,dx,a) in ((300,-14,-6),(820,16,8),(1250,-12,-8),(1900,14,6),(2600,-16,-4),(3300,12,8),(3800,-12,-6)):
    P.poly(oval(wash(y)+dx,y,12,70,a),BAR)
P.line([(wash(y)+10*math.sin(y/90),y) for y in range(-120,H+121,10)],THREAD,3)
# ---- the volcano's live flows: one braided channel, one tube with skylights, one open flow; each front steams where it meets the Wash ----
F1=spline([(432,2652),(470,2590),(505,2540),(540,2490),(wash(2440)-40,2440)])
F2a=spline([(462,2808),(495,2832),(530,2856),(570,2872),(wash(2890)-40,2890)])
F2b=spline([(478,2818),(505,2806),(530,2826),(546,2862)])                                       # the braid: the channel splits round a crust island and rejoins
F3open=spline([(338,2948),(360,2980),(380,3010)]); F3tube=spline([(380,3010),(410,3110),(450,3200),(500,3270)])
F3out=spline([(500,3270),(540,3300),(wash(3330)-40,3330)])
for f in (F1,F2a,F2b,F3open,F3out): band(f,34,CRUST)
band(F3tube,26,(52,44,42)); P.line(F3tube,(30,24,24),1.4,dash=(6,6))                            # the lava tube: a roofed ridge of crust
for f,w in ((F1,10),(F2a,10),(F2b,7),(F3open,9),(F3out,9)): band(f,w,GLOW); band(f[:-4],3.6,CORE)
for t in (.2,.5,.8): x,y=F3tube[int(t*(len(F3tube)-1))]; P.circle(x,y,6,(30,22,20)); P.circle(x,y,3.4,GLOW)   # skylights: holes in the tube roof
for f in (F1,F2a,F3out):
    x,y=f[-1]; P.poly(oval(x+6,y+2,22,16),CRUST); P.poly(oval(x+2,y+2,10,8),GLOW)                      # the steaming fronts on the Wash's bank
# ---- the kipukas: islands of old black rock the ash never covered, a scoured moat on their windward (west) side ----------------
for (x,y,rx_,ry) in KIP:
    P.poly(oval(x-6,y,rx_+10,ry+8),(88,82,76))
    P.poly(oval(x,y,rx_,ry,8),ROCK,(26,22,22),1.4)
    for k in range(4): P.poly(oval(x-rx_*.3+k*rx_*.22,y-ry*.2+((k*7)%3-1)*8,rx_*.22,ry*.25,20),ROCK_L)
# ---- the cinder cone, its fumarole line, and the one lava flow it sent down into the wash ------------------------------------
flow=spline([(676,1302),(626,1380),(616,1470),(572,1560),(552,1650),(506,1716),(wash(1760)+38,1760)])
band(flow,46,CRUST); band(flow,14,GLOW); band(flow[:-6],5,CORE)
P.poly(oval(wash(1770)+46,1772,30,22),CRUST); P.poly(oval(wash(1770)+40,1776,14,10),GLOW)      # the steaming front where the flow meets the wash
P.circle(CONE[0]+8,CONE[1]+10,78,(30,26,24,140)); P.circle(*CONE,78,(70,56,50),(30,24,22),1.4)
P.poly(oval(CONE[0]-22,CONE[1]-20,44,40),(98,82,72))
P.circle(*CONE,30,(40,30,28)); P.circle(*CONE,16,GLOW); P.circle(*CONE,7,CORE)
P.poly(box(CONE[0]-34,CONE[1]+42,26,40,40),CRUST)                                           # the breach in the cone's south-west wall
for (x,y) in ((772,1112),(794,1072),(816,1032),(836,994)): P.circle(x,y,8,SULF,(110,100,40),1); P.circle(x,y,3,(60,50,30))
# ---- the one human trace: a survey crawler half buried in the lee of the middle kipuka, its track drifted over ----------------
P.line(spline([(250,1440),(300,1530),(350,1620),(384,1694)]),(130,122,112),5,dash=(10,8))
P.poly(box(392,1706,26,16,30),(150,120,70),(30,26,20),1.2); P.poly(box(400,1712,16,10,30),TAIL)
P.snapshot()
# ---- annotations ---------------------------------------------------------------------------------------------------------------
for x in (299,597): P.line([(x,0),(x,H)],(255,225,60,120),1.4,dash=(16,14))
def site(x,y): P.circle(x,y,36,None,(255,120,90,220),1.4); P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],(255,120,90),(0,0,0),1)
for x,y in ((wash(420),420),(wash(1500),1500),(wash(3900),3900),(150,1700)): site(x,y)
def life(x,y,t,r=30): P.circle(x,y,r,(120,255,170,30),(120,255,170),1.4); P.name(t,x,y,13,(170,255,200))
life(CR[0],CR[1],'CRATER LAKE GLOW + EMBERS',110); life(CR[0]+130,CR[1]-170,'SUMMIT PLUME (drifts east)',40); life(470,2560,'LAVA FLOWING',26); life(470,2820,'LAVA FLOWING',26); life(430,3150,'SKYLIGHTS',26); life(186,2486,'SIDE VENT STEAM',24)
for f in (F1,F2a,F3out): life(f[-1][0]+14,f[-1][1],'STEAM',20)
life(CONE[0],CONE[1],'GLOW + EMBERS',40); life(wash(1770)+46,1772,'STEAM',30); life(804,1050,'FUMAROLE WISPS',36); life(590,1560,'HEAT HAZE',34)
life(800,600,'ASH STREAMERS',44); life(800,3500,'ASH STREAMERS',44); life(wash(1950),1950,'DUST GUSTS',40)
for n,x,y in ((11,150,2700),(12,520,2760),(1,150,1200),(2,wash(1100)+40,1100),(3,300,2000),(4,220,900),(5,CONE[0],CONE[1]-100),(6,600,1590),(7,836,960),(8,390,1700),(9,300,1640),(10,830,1400)):
    P.mark(n,x,y)
P.name('WIND FROM THE WEST  >>>',260,180,16); P.name('THE WASH',wash(2900)+2,2900,15,(255,255,255),90)
leg=[(11,'The great volcano.','The loop\'s landmark: a massive cone about 60% of the width and 1200 texels tall, its summit crater (well inside the view) glowing with a lava lake, erosion gullies running its full radius, an old black flow down its south-west flank and a collapsed side vent (a horseshoe scar, steaming) on its north-west flank. The Wash bends east round its foot. It is where all the ash came from.'),
(12,'Its live flows.','Three long flows run from the summit down the east flank, cross the apron and reach the Wash: a braided channel splitting round a crust island, a lava tube whose roof shows three glowing skylights before it breaks out again, and one open flow. Each front steams where it meets the Wash\'s wet mud.'),
(1,'The ash ridges.','The ash blown east from the great volcano, combed by the same west wind into long ridges ACROSS its path (crests north-south): a long lit windward slope on the west, a short steep dark lee face on the east. Each ridge runs a stretch and ends; neighbours fork and rejoin. Light from the upper left.'),
(2,'The Wash.','One mudflow channel the whole loop (the lahars\' road south): smooth pale grey mud, braided bars, one thin warm thread of water. It is the low ground and the flight lane: calm.'),
(3,'The gullies.','Rain cuts rills down every slope; they gather in the troughs between the ridges and run out to the Wash through gaps in the ridges, always joining it pointing downstream (south). No gully starts or ends in nothing.'),
(4,'The kipukas.','Three islands of old black rock the ash never buried: a scoured moat on their windward (west) side, a long pale ash tail in their lee (east).'),
(5,'The cinder cone.','A young parasitic cone in the east, its crater glowing, its south-west wall breached. The ridges stop short of it.'),
(6,'The lava flow.','The one flow out of the breach, running downhill south-west over the buried ridges to the Wash; its crust black, its channel still glowing; it steams where its front meets the wet mud.'),
(7,'The fumarole line.','Four vents in a line on the cone\'s north-east flank, ringed with yellow sulphur.'),
(8,'The survey crawler.','The one human trace: a small tracked rover half buried in the lee of the middle kipuka, its track already drifted over.'),
(9,'The middle kipuka.','The largest island, its tail reaching the east ridges.'),
(10,'The east ridges.','Ash is deepest in the east (downwind), the ridges there tallest and closest together.'),
(None,'Ash',(ASH,'grey-brown ash; lit windward slopes, dark lee faces.')),
(None,'Wash',(MUD,'pale grey mud, the calm lane.')),
(None,'Flight lane',((255,225,60),'the middle third (dashed): the Wash and the ridge ends beside it.')),
(None,'Launch sites',((255,120,90),'on the Wash\'s broad bends and the flat lee of a kipuka.')),
(None,'Life sites',((120,255,170),'where the alive pass lives (reasons in the story\'s placement table).'))]
notes=['Natural logic: one wind (west) blowing the volcano\'s ash east, one slope (south, the Wash), fire only from the volcano and its young cone. Every ridge lies across the wind, every gully drains to the Wash downstream, glow only on the volcano, its flows and the cone. The flight lane (the Wash) stays clear of the volcano\'s body.',
       'No scattered cones, stamped lava rivers, buildings or pits (the old tile\'s generator texture is gone).',
       'The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'EMBER v3  Ash Ridges: the Ashfall Lee  -  layout sketch v3 (the great volcano, the landmark)',
       'Top-down plan of the whole 896 x 4096 loop. A plan, not the art.',leg,notes,lanecol=(255,180,90))
