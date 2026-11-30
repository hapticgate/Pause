"""Ember v2 story loop, layout sketch: "Forge City -- Anvil, the company town on the Main Run" (story.md beside this file).
python3 sketch.py <out.png>   (needs ../../src~/story_sketch on PYTHONPATH for kit.py). Hand-set coordinates only: no noise, no random.
North is the top; the valley falls south (down the page); the Main Run flows down the page through the whole loop."""
import math, sys
from kit import *
FLOOR=(44,40,40); SCARP=(16,14,14); HIGH=(62,58,56); CLIFF=(84,76,70); CINDER=(98,91,84); COOLED=(74,66,64)
LAVA=(255,150,40); LAVA2=(235,100,30); HOT=(255,220,120); CRUST=(66,34,26); SLAG=(30,26,28); TIP=(255,120,40)
STONE=(150,140,128); RAIL=(176,168,156); TIE=(110,100,92); RUST=(150,82,52); STEEL=(118,118,122); CONC=(150,145,135)
BRICK=(110,58,44); ROOF=(80,70,66); LAMP=(255,200,90); STEAMC=(200,200,200); WAGON=(126,70,46)
P=Plan(FLOOR)
run=periodic([0,600,1200,1800,2400,3000,3600],[190,198,178,188,206,186,196])        # the Main Run's centre line (wraps)
RW=30
def rx(y,d=0): return run(y)+d
# ---- high ground: the west scarp (beside the river) and Company Hill (the east shoulder, its cliff facing the valley) -------
west=[(rx(y,-RW-26),y) for y in range(-100,H+101,50)]
P.poly([(-12,-100)]+west+[(-12,H+100)],HIGH); P.line(west,SCARP,5)
hill=spline([(908,250),(700,260),(660,420),(650,800),(655,1200),(640,1500),(700,1760),(908,1790)])
P.poly(hill,HIGH); P.line(hill[1:-1],SCARP,5)
# the east scarp south of the hill: rough high ground behind the kilns
east=spline([(908,2600),(800,2620),(760,2900),(770,3300),(800,3600),(908,3640)])
P.poly(east,HIGH); P.line(east[1:-1],SCARP,4)
# ---- open ground: Dead Sidings (across the seam), the Parade, Forge Square, the Breakout Flats -----------------------------
dead=spline([(640,3790),(860,3780),(880,4000),(870,4250),(640,4260),(630,4000)],True)
P.poly(dead,CINDER)
parade=box(765,1420,200,190,-4); P.poly(parade,CINDER)
square=spline([(330,2700),(530,2690),(560,2860),(520,2930),(340,2920),(310,2800)],True); P.poly(square,CINDER)
brk=spline([(rx(3240,RW),3240),(420,3190),(600,3240),(640,3400),(600,3540),(420,3570),(rx(3530,RW),3530)],True); P.poly(brk,COOLED)
for (a,b) in zip(*[iter([(rx(3330,RW),3330),(330,3370),(420,3400),(500,3460),(560,3540)])]*2): pass
P.line(spline([(rx(3330,RW),3330),(330,3370),(420,3400),(500,3460),(540,3510)]),(200,80,30),2.2)     # the Breakout's crack
for (x,y) in ((330,3370),(420,3400),(500,3460)): P.circle(x,y,6,TIP)                                   # its small vents
# ---- the Main Run: walled in stone, the whole length; the Headgate weir; the broken bank at the Breakout ------------------
ys=list(range(-100,H+101,20))
P.line([(rx(y),y) for y in ys],STONE,2*RW+12)
P.line([(rx(y),y) for y in ys],LAVA,2*RW)
P.line([(rx(y),y) for y in ys],HOT,RW*.6)
P.poly(box(rx(340),340,2*RW+40,18),STONE,(20,20,20),1)                                                 # the Headgate weir
for k in (-20,0,20): P.poly(box(rx(340)+k,340,10,22),(60,60,64),(20,20,20),.6)                      # its sluice gates
P.poly(spline([(rx(3250,RW-4),3250),(rx(3300,RW+30),3300),(rx(3400,RW+44),3400),(rx(3500,RW+20),3500),(rx(3560,RW-4),3560)],True),LAVA2)   # the breach in the bank
# ---- the Great Works: three tap channels to three blast furnaces, casting house, stoves, ladle track; two slag runs south ---
FY=(500,660,820)
for y in FY:
    P.line([(rx(y,RW),y),(300,y),(326,y)],STONE,14); P.line([(rx(y,RW),y),(326,y)],LAVA,8)             # a tap channel
P.poly(box(440,665,250,560,0),(40,36,36))                                                               # the works' yard
for y in FY:
    P.circle(345,y,34,BRICK,(20,20,20),1.2); P.circle(345,y,14,HOT)                                     # a blast furnace, its mouth
    for k in (0,1): P.circle(420+k*34,y-20,15,STEEL,(20,20,20),1)                                      # its hot-blast stoves
P.poly(box(470,660,90,420,0),ROOF,(20,20,20),1.2)                                                       # the casting house
P.poly(box(560,520,70,90,0),RUST,(20,20,20),1); P.poly(box(560,820,70,110,0),STEEL,(20,20,20),1)        # pig-casting shed, blowing house
P.line([(395,420),(395,940)],RAIL,2)                                                                     # the ladle track
for x0 in (380,500):                                                                                     # the two slag runs to the terraces
    sr=spline([(x0,940),(x0-20,1040),(x0-40,1140),(x0-50,1200)])
    P.line(sr,STONE,12); P.line(sr,TIP,6)
# ---- the Slag Terraces: stepped arcs of black slag, fresh tongues only at the tipping edges ---------------------------------
for k in range(5):
    y=1210+k*90
    P.poly(spline([(250,y),(420,y-24),(590,y),(590,y+70),(420,y+46),(250,y+70)],True),SLAG,(70,64,62),1.4)
for (x,y) in ((330,1240),(450,1225)): P.poly(spline([(x,y),(x+16,y+30),(x+8,y+70),(x-10,y+40)],True),TIP)   # the fresh tongues at the top tips
P.poly(spline([(560,1520),(575,1560),(565,1610),(548,1570)],True),TIP)
# ---- the Main Line, its spurs, the Marshalling Yard across the seam ---------------------------------------------------------
def rail(pts,w=2.2):
    for i in range(0,len(pts)-1,2):
        a,b=pts[i],pts[i+1]; tx,ty=b[0]-a[0],b[1]-a[1]; l=math.hypot(tx,ty) or 1
        P.line([(a[0]-ty/l*7,a[1]+tx/l*7),(a[0]+ty/l*7,a[1]-tx/l*7)],TIE,1.4)
    P.line(pts,RAIL,w)
ml=periodic([0,800,1600,2400,3200],[610,620,600,615,610])
rail([(ml(y),y) for y in range(-100,H+101,16)])
rail(spline([(ml(400),400),(590,460),(560,540),(540,620)],n=10))                 # the ore spur into the works
rail(spline([(ml(1150),1150),(600,1200),(600,1300),(590,1440)],n=10))           # the slag train spur to the terraces' east edge
P.line(spline([(640,780),(690,740),(740,720)]),(150,140,130),4)                   # the incline up Company Hill
for k in range(8):                                                                  # the yard: eight tracks, idle wagons
    x=340+k*30
    rail([(x,y) for y in range(-120,300,16)]); rail([(x,y) for y in range(3650,4220,16)])
    for y in [3700+((k*53)%90)+j*36 for j in range(0,10,1)]+[30+((k*37)%60)+j*36 for j in range(0,6)]:
        if k%3==1 and (y//36)%4==0: continue
        P.poly(box(x,y,16,28),WAGON,(20,20,20),.6)
for y in (3680,260): P.line([(320,y),(580,y)],(60,60,64),4)                       # signal gantries
P.circle(470,3625,40,(60,56,54),(20,20,20),1.2); P.circle(470,3625,22,(40,36,36),RAIL,2)   # roundhouse turntable (south end of the yard)
P.poly(spline([(540,3600),(600,3600),(600,3650),(540,3650)],True),ROOF,(20,20,20),1)
# ---- Company Hill: headquarters round its courtyard, the power station and two cooling towers ------------------------------
P.poly(box(780,640,170,150,-4),ROOF,(20,20,20),1.4); P.poly(box(780,640,90,70,-4),(70,64,60),(20,20,20),1)
P.poly(box(760,960,120,90,-4),STEEL,(20,20,20),1.2); P.poly(box(840,960,40,60,-4),RUST,(20,20,20),1)
for (x,y) in ((720,1100),(820,1120)): P.circle(x,y,30,CONC,(20,20,20),1); P.circle(x,y,18,STEAMC)
for (x,y) in ((720,600),(840,700),(800,560),(700,960)): P.circle(x,y,4,LAMP)
# ---- Cinder Row: rows of joined houses along the east slope's contours, the market square and bell tower, the avenue -------
for r_ in range(7):                                   # seven contour rows round the slope (one centre, far east: arcs open to the hill)
    cx,cy=1080,2190; R=260+r_*62; a0,a1=136,226
    for k in range(int((a1-a0)/3)):
        t=math.radians(a0+k*3+(r_%2)*1.5); x=cx+R*math.cos(t); y=cy+R*math.sin(t)
        if 420<x<880 and 1790<y<2570 and not (530<x<670 and 2070<y<2230) and (k+r_*5)%11!=0:
            P.poly(box(x,y,18,24,math.degrees(t)),(BRICK if (k+r_)%3 else ROOF),(20,20,20),.5)
            if (k*7+r_*3)%5==0: P.circle(x,y,2.4,LAMP)
P.poly(box(600,2150,110,120,0),(97,90,83),(150,140,128),1.2)                         # the market square (paved: not dealt ground)
P.poly(box(600,2150,22,22,0),STONE,(20,20,20),1)                                  # the bell tower
P.line([(545,2150),(400,2120),(rx(2100,RW+8),2100)],(120,112,104),8)               # the avenue to the river quay
P.line([(rx(y,RW+10),y) for y in range(1950,2300,20)],STONE,6)                     # the quay
# ---- the Old Forge Quarter (cold): roofless halls, the dead chimney ---------------------------------------------------------
for (x,y,w,h) in ((300,2600,90,70),(420,2590,110,60),(560,2620,70,90),(300,3020,80,60),(560,3030,90,70)):
    P.poly(box(x,y,w,h),(52,48,46),(110,100,92),2)
P.circle(470,3050,16,BRICK,(20,20,20),1)
# ---- the kilns along the Main Line (east, below the hill) --------------------------------------------------------------------
for k in range(6): P.circle(690,2700+k*90,18,BRICK,(20,20,20),1); P.circle(690,2700+k*90,7,(140,60,30))
P.snapshot()
# ---- the flight lane
P.line([(448,y) for y in range(0,H+1,20)],(255,225,60,180),2.2,dash=(16,14))
def site(x,y,kind):
    col={'erupt':(255,140,60),'pad':(120,220,255)}[kind]
    P.circle(x,y,34,None,col+(220,),1.4)
    if kind=='pad': P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],col,(0,0,0),1)
    else: P.poly([(x,y-10),(x+9,y+8),(x-9,y+8)],col,(0,0,0),1)
for x,y,k in ((760,3880,'pad'),(760,90,'pad'),(765,1420,'pad'),(430,2800,'pad'),(580,3420,'pad'),
              (370,3300,'erupt'),(450,3370,'erupt'),(500,3480,'erupt')):
    site(x,y,k)
for n,x,y in ((1,450,3940),(2,rx(340)+70,300),(3,280,960),(4,300,1450),(5,790,800),(6,560,2050),(7,430,2580),(8,300,3520),(9,740,3000),(10,850,1180),(11,640,3700),(12,760,1530)):
    P.mark(n,x,y)
P.name('THE MAIN RUN',rx(1600)-2,1600,18,(255,225,150),90); P.name('MARSHALLING YARD',450,140,20); P.name('DEAD SIDINGS',760,3980,16,(230,225,215))
P.name('MOTHER FURNACE',450,420,18); P.name('SLAG TERRACES',420,1660,18); P.name('COMPANY HILL',780,480,18); P.name('THE PARADE',765,1350,16,(230,225,215))
P.name('CINDER ROW',700,2420,20); P.name('FORGE SQUARE',430,2860,16,(230,225,215)); P.name('OLD FORGE',440,2550,16); P.name('BREAKOUT FLATS',470,3215,16,(230,225,215))
P.name('MAIN LINE',ml(2000)+0,1800,16,(230,220,200),90)
leg=[(2,'The Headgate.','A stone weir across the Main Run with sluice gates: where the company takes the river under control.'),
(3,'The Great Works / Mother Furnace.','Three tap channels from the river to three blast furnaces; the casting house, hot-blast stoves, ladle track, sheds. The brightest made things in the city.'),
(4,'The slag runs + Slag Terraces.','Two stone channels of glowing slag run south (downhill) to stepped terraces of black slag; fresh slag glows only at two or three tipping edges.'),
(5,'Company Hill.','The high east shoulder: the headquarters round its courtyard, the power station, an incline railway down to the works.'),
(10,'The cooling towers.','Two, steaming.'),
(12,'The Parade.','The open square at the hill\'s south end.'),
(6,'Cinder Row.','The workers\' town: rows of joined houses following the slope\'s contours, a market square with a bell tower, half the windows dark; the avenue runs down to the river quay.'),
(7,'The Old Forge Quarter.','The cold first works: roofless halls, one dead chimney, Forge Square in front of them.'),
(8,'The Breakout.','Where the Main Run broke its east bank thirty years ago: a black lava fan over the old south quarter; its crack still vents.'),
(9,'The kilns.','A row of ore kilns along the Main Line, thin smoke.'),
(1,'The Marshalling Yard.','Across the loop\'s seam: eight tracks of idle ore wagons (the Hearthwell trains stopped), signal gantries; the roundhouse and turntable at its south end.'),
(11,'The Dead Sidings.','Track beds stripped of rails: open cinder east of the yard.'),
(None,'The Main Run',(LAVA,'one walled river of lava, north to south through the whole loop (in at the top, out at the bottom, the same place): it never crosses the flight lane.')),
(None,'Main Line',((176,168,156),'one railway the whole valley along the foot of Company Hill; spurs to the works, the slag terraces, the yard.')),
(None,'Ground',(HIGH,'scarps / Company Hill = HIGH;')),(None,'',(FLOOR,'valley floor, falling south;')),(None,'',(CINDER,'open cinder (dealt ground);')),(None,'',(COOLED,'the Breakout\'s cooled lava fan (dealt ground, it vents).')),
(None,'Flight lane',((255,225,60),'the valley\'s middle: yard, works\' east side, slag terraces, Cinder Row\'s west edge, Old Forge, Breakout Flats.')),
(None,'Dealt-ground sites',((255,255,255),'ringed: triangle = eruption and its pall, Breakout Flats only; diamond = elite launch site, Dead Sidings / Parade / Forge Square / Breakout Flats. Everything else is painted ground under keep-out discs.')),
]
notes=['North is the top. Everything molten flows south (down the page): river, taps, slag runs. The ship flies north, upstream.',
       'Nothing is stamped or scattered: every glow has a cause, every district has its own logic (works by the river, town on the slope, company on the hill).',
       'The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'EMBER v2  Forge City: Anvil  -  layout sketch v1','Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: the art will be painted in Ember\'s palette from this.',leg,notes,cut=1900)
