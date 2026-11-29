import math, sys
from kit import *
JUNGLE=(40,96,50); DENSE=(22,68,42); THIN=(128,132,108); SUB=(70,116,62); RIVER=(30,132,130); FLOOD=(44,126,116); MEADOW=(120,160,74)
ROAD=(168,162,140); EDGE=(48,48,40); RUST=(150,78,50); ROOF=(150,150,138); ROOF2=(112,118,112); GLASS=(120,190,180); RAIL=(92,70,56); AMBER=(255,170,60)
P=Plan(JUNGLE)
sx=periodic([0,500,1000,1500,2000,2500,3000,3500],[440,412,438,470,462,442,458,470])     # the expressway's centre line
rail=periodic([0,600,1200,1800,2400,3000,3600],[300,272,250,250,250,272,300])
river=spline([(-40,2380),(130,2400),(250,2500),(440,2590),(600,2530),(770,2410),(940,2380)],n=20)
RX0,RX1,RY0,RY1,RR=130,770,950,2900,240
def rrect(x0,x1,y0,y1,r,n=14):
    out=[]
    for cx_,cy_,a0 in ((x1-r,y0+r,-90),(x1-r,y1-r,0),(x0+r,y1-r,90),(x0+r,y0+r,180)):
        out+=[(cx_+r*math.cos(math.radians(a0+90*k/n)),cy_+r*math.sin(math.radians(a0+90*k/n))) for k in range(n+1)]
    return out+[out[0]]
ring=rrect(RX0,RX1,RY0,RY1,RR)
# ---- the ground: how thick the jungle stands (thickest low and wet, thinnest on the high terrace) -----------------
P.poly(spline([(-12,300),(200,260),(448,250),(700,270),(908,300),(908,900),(700,930),(448,900),(200,930),(-12,900)],True),SUB)       # north suburbs (high, dry)
P.poly(spline([(-12,3030),(200,3000),(448,3040),(700,3000),(908,3030),(908,3800),(700,3840),(448,3800),(200,3840),(-12,3800)],True),SUB)   # south suburbs
P.poly(spline([(190,1290),(448,1270),(720,1300),(735,1800),(730,2250),(600,2400),(440,2470),(300,2400),(185,2260),(180,1800)],True),THIN)      # the downtown terrace
P.line(river,DENSE,330)                                                                                                       # the wet ground along the river
P.poly(spline([(-12,2480),(160,2520),(300,2640),(450,2700),(620,2640),(780,2520),(908,2480),(908,3010),(700,2990),(448,3020),(200,2990),(-12,3010)],True),DENSE)  # the south floodplain
# flooded streets of the south bank (the old low town): water standing in the plan
lay=Image.new('RGBA',P.im.size,(0,0,0,0)); ld=ImageDraw.Draw(lay)
for i in range(0,9):
    a=rot([(100,2620+i*52),(820,2620+i*52)],450,2800,5); ld.line([(x*S,y*S) for x,y in a],fill=FLOOD+(255,),width=6*S)
for j in range(0,11):
    a=rot([(150+j*62,2560),(150+j*62,3010)],450,2800,5); ld.line([(x*S,y*S) for x,y in a],fill=FLOOD+(255,),width=6*S)
m=Image.new('L',P.im.size,0); md=ImageDraw.Draw(m)
md.polygon([(x*S,y*S) for x,y in spline([(170,2600),(300,2690),(450,2740),(620,2690),(740,2600),(730,2850),(560,2890),(350,2890),(180,2840)],True)],fill=255)
P.im.paste(lay,(0,0),Image.composite(lay.split()[3],Image.new('L',P.im.size,0),m))
# downtown's street grid (the one planned core), on the terrace only
lay=Image.new('RGBA',P.im.size,(0,0,0,0)); ld=ImageDraw.Draw(lay)
for i in range(0,17):
    a=rot([(150,1310+i*62),(780,1310+i*62)],450,1800,4); ld.line([(x*S,y*S) for x,y in a],fill=(96,100,84,255),width=5*S)
for j in range(0,9):
    a=rot([(338+j*56,1250),(338+j*56,2460)],450,1800,4); ld.line([(x*S,y*S) for x,y in a],fill=(96,100,84,255),width=5*S)
m=Image.new('L',P.im.size,0); md=ImageDraw.Draw(m)
md.polygon([(x*S,y*S) for x,y in spline([(330,1320),(448,1300),(700,1330),(712,1800),(705,2230),(600,2360),(440,2420),(335,2330),(325,1800)],True)],fill=255)
P.im.paste(lay,(0,0),Image.composite(lay.split()[3],Image.new('L',P.im.size,0),m)); P.d=ImageDraw.Draw(P.im,'RGBA')
# ---- the river --------------------------------------------------------------------------------------------------
P.line(river,(16,60,48),132); P.line(river,RIVER,116)
P.poly(spline([(330,2545),(380,2560),(400,2585),(350,2580)],True),DENSE)                 # a bar the trees have taken
# ---- parks: Founders' Park (the Conservatory), the fairground field, the stadium ----------------------------------
P.poly(spline([(548,1830),(700,1836),(706,2100),(552,2096)],True,4),DENSE,(16,50,30),1.5)
P.line(spline([(552,1850),(620,1960),(700,2090)]),(110,130,90),2); P.line(spline([(700,1850),(620,1960),(556,2086)]),(110,130,90),2)
P.poly(spline([(215,2725),(360,2716),(372,2850),(222,2862)],True,4),MEADOW,(60,90,40),1.2)
# ---- suburbs: cross roads over the expressway (diamond junctions), crescents and culs-de-sac under the canopy ----
def dual(pts,w,gap=3,col=ROAD,edge=EDGE):
    a=offset(pts,(w+gap)/2); b=offset(pts,-(w+gap)/2)
    P.line(a,edge,w+2.4); P.line(b,edge,w+2.4); P.line(a,col,w); P.line(b,col,w)
SUBR=(128,140,104)
def culdesac(x,y,dx,dy,l):
    P.line(spline([(x,y),(x+dx*l*.5-dy*8,y+dy*l*.5+dx*8),(x+dx*l,y+dy*l)]),SUBR,3.4); P.circle(x+dx*l,y+dy*l,6,SUBR)
for yc,bend in ((560,-26),(3420,30)):
    cross=spline([(-20,yc+bend),(200,yc),(sx(yc),yc-6),(680,yc+8),(916,yc+bend)])
    P.line(cross,EDGE,9.4); P.line(cross,ROAD,7)
    for sgn in (-1,1):
        loop=spline([(170+sgn*0,yc),(150,yc+sgn*120),(250,yc+sgn*190),(330,yc+sgn*120),(318,yc)])
        P.line(loop,SUBR,3.4)
        loop=spline([(590,yc+4),(600,yc+sgn*130),(700,yc+sgn*200),(770,yc+sgn*120),(760,yc+10)])
        P.line(loop,SUBR,3.4)
        for x,l,d in ((110,60,-1),(215,70,1),(285,56,1),(560,60,-1),(660,74,-1),(735,64,1),(810,60,1)):
            culdesac(x,yc+sgn*(40+(x%3)*46),d*.8,sgn*.6,l)
        for x in (150,250,330,600,700,770): culdesac(x,yc+sgn*(150+(x%4)*14),0,sgn,54)
# ---- the rail: main line, the Central Station, the yard, the river bridge ------------------------------------------
rl=[(rail(y),y) for y in range(-100,H+101,25)]
P.line(rl,(30,30,26),7); P.line(rl,RAIL,4.4); P.line(rl,(190,180,160),1,dash=(3,5))
for k,dx in enumerate((-58,-36,-16,16,36,58)):
    sd=spline([(250,1590),(250+dx*.5,1680),(250+dx,1800),(250+dx,2080),(250+dx*.5,2200),(250,2290)])
    P.line(sd,RAIL,3); P.line(sd,(190,180,160),.8,dash=(3,5))
    if k in (0,2,3,5): P.poly(box(250+dx,1880+k*38,9,84),(120,66,44),(20,20,20),.6)
P.poly(box(258,1484,124,70),(20,20,20,140)); P.poly(box(252,1478,124,70),ROOF2,(20,20,20),1.2)
for k in range(1,8): P.line([(190+k*15.5,1443),(190+k*15.5,1513)],(160,170,160),1.2)
P.poly(box(340,1478,44,96),ROOF,(20,20,20),1)                                      # the station's head house and forecourt
# ---- highways -------------------------------------------------------------------------------------------------------
sp=[(sx(y),y) for y in range(-100,H+101,20)]
def seg(y0,y1): return [(sx(y),y) for y in range(y0,y1+1,20)]
# the ring road (dual carriageway), then the expressway on top
dual(ring,8.5)
# River Drive (arterial along the north bank) and Grand Avenue (the cross-town arterial)
rd=offset([p for p in river if 130<=p[0]<=770],98)
P.line(rd,EDGE,9.4); P.line(rd,ROAD,7)
ga=spline([(130,1770),(300,1752),(sx(1760),1760),(620,1772),(770,1760)])
P.line(ga,EDGE,11.4); P.line(ga,ROAD,9); P.line(ga,(230,225,200),.8,dash=(6,6))
# the expressway: at grade in the suburbs, a viaduct on pillars through downtown, a bridge over the river
dual(seg(-60,1340),11); dual(seg(2340,2500),11); dual(seg(2680,H+60),11)
for y in range(1360,2330,44):
    if 2050<y<2150: continue
    for d in (-17,17): P.poly(box(sx(y)+d,y,6,6),(60,60,52))
P.line(offset(seg(1340,2040),-8),(10,20,10,110),30)                               # the viaduct's shadow on the streets
P.line(offset(seg(2160,2340),-8),(10,20,10,110),30)
dual(seg(1340,2040),11,col=(186,180,158)); dual(seg(2160,2340),11,col=(186,180,158))
for k,(dx,dy,a) in enumerate(((-34,2066,24),(30,2086,-18),(-26,2118,-30),(34,2134,14))):     # the fallen spans
    P.poly(box(sx(2100)+dx,dy,42,13,a),(150,146,128),(30,30,26),.8)
for y in (2060,2140): P.line([(sx(y)-16,y),(sx(y)+16,y)],(90,40,30),2.4)
# the river bridge (standing) with its piers
bseg=seg(2500,2680); P.line(bseg,(20,40,40,120),40); dual(bseg,11,col=(196,190,170))
for y in (2540,2590,2640): P.poly(box(sx(y),y,40,7),(70,70,62))
# ring road river bridges: the west one broken, the east one standing
P.poly(box(130,2400,30,150),DENSE+(0,)); 
P.line([(118,2352),(118,2372)],(90,40,30),2); 
P.poly(box(130,2400,22,74),RIVER); P.poly(box(136,2392,20,30,14),(150,146,128),(30,30,26),.8); P.poly(box(124,2424,20,26,-20),(120,150,140),(30,60,60),.8)
for y in (2380,2440): P.poly(box(770,y,34,6),(70,70,62))
# rail bridge: a truss, one span in the river
P.poly(box(rail(2500),2500,16,128),(110,60,44),(20,20,20),1)
for k in range(-3,4): P.line([(rail(2500)-8,2500+k*18),(rail(2500)+8,2500+k*18+18)],(40,30,24),1)
P.poly(box(rail(2500)-2,2548,18,34),RIVER); P.poly(box(rail(2500)+22,2552,16,38,28),(86,96,90),(30,60,60),.8)
# --- interchanges
def ramp(pts,w=5.5): P.line(pts,EDGE,w+2); P.line(pts,ROAD,w)
# south: a full cloverleaf where the expressway meets the ring
CX,CY=sx(2900),2900
for qx,qy in ((1,1),(1,-1),(-1,1),(-1,-1)):
    c=(CX+qx*50,CY+qy*50)
    P.line(oval(c[0],c[1],33,33),EDGE,7.5); P.line(oval(c[0],c[1],33,33),ROAD,5.5)                     # the four loops
    ramp(spline([(CX+qx*17,CY+qy*150),(CX+qx*40,CY+qy*110),(CX+qx*110,CY+qy*40),(CX+qx*150,CY+qy*17)]))    # the four outer ramps
dual([(CX-170,CY),(CX+170,CY)],8.5); dual(seg(2740,3060),11)
# north: a turbine / stack: four sweeping left-turn flyovers, four outer right-turn ramps
NX,NY=sx(950),950
for a in (0,90,180,270):
    ramp(rot(spline([(NX-150,NY+12),(NX-70,NY+30),(NX+4,NY+44),(NX+44,NY-4),(NX+30,NY-70),(NX+12,NY-150)]),NX,NY,a))
    ramp(rot(spline([(NX-150,NY-17),(NX-100,NY-34),(NX-34,NY-100),(NX-17,NY-150)]),NX,NY,a))
dual([(NX-170,NY),(NX+170,NY)],8.5); dual(seg(790,1110),11)
# Grand Avenue's diamond: slip ramps up to the viaduct
for sgn in (-1,1):
    for side in (-1,1):
        ramp(spline([(sx(1760)+side*46,1760+sgn*10),(sx(1760)+side*34,1760+sgn*60),(sx(1760+sgn*150)+side*17,1760+sgn*150)]),4.5)
# suburb diamonds
for yc in (560,3420):
    for sgn in (-1,1):
        for side in (-1,1):
            ramp(spline([(sx(yc)+side*44,yc+sgn*6-6),(sx(yc)+side*32,yc+sgn*50),(sx(yc+sgn*120)+side*17,yc+sgn*120)]),4.5)
    P.line([(sx(yc)-30,yc-6),(sx(yc)+30,yc-6)],(196,190,170),8)
# ---- the evacuation: the outbound jam, every lane pointing south, thickest at the cloverleaf ---------------------
cols=((170,60,50),(70,100,140),(190,180,150),(90,120,80),(60,60,60),(180,140,60))
k=0
for y in range(2960,3736,9):
    dens=1.0 if (y<3200 or y>3640) else (.6 if y<3450 else .45)
    for lane in (-12,-7,7,12):
        k+=1
        if (k*7)%10<dens*10: P.poly(box(sx(y)+lane,y,3.4,6),cols[k%6])
for t in range(0,10):
    a=spline([(CX-17,CY-150),(CX-40,CY-110),(CX-110,CY-40),(CX-150,CY-17)])[t*4]; P.poly(box(a[0],a[1],4,6,40),cols[t%6])
# ---- downtown: towers gutted, leaning, toppled ---------------------------------------------------------------------
def tower(x,y,w,h,kind='gut',deg=4,col=ROOF):
    if kind=='down':
        P.poly(box(x+4,y+5,w,h,deg),(10,20,10,120)); P.poly(box(x,y,w,h,deg),col,(30,30,26),1)
        n=int(max(w,h)//18)
        for i in range(1,n): 
            t=i/n-.5
            P.line(rot([(x+t*w,y-h/2),(x+t*w,y+h/2)] if w>h else [(x-w/2,y+t*h),(x+w/2,y+t*h)],x,y,deg),(96,96,86),1)
        return
    off=(14,20) if kind=='lean' else (8,11)
    P.poly(box(x+off[0],y+off[1],w,h,deg),(10,20,10,130)); P.poly(box(x,y,w,h,deg),col,(30,30,26),1)
    if kind=='gut': P.poly(box(x,y,w*.55,h*.55,deg),(50,58,46))
    if kind=='lean': P.poly(box(x+5,y+7,w*.8,h*.8,deg),(176,176,162),(30,30,26),.8)
    if kind=='green': P.poly(box(x,y,w*.6,h*.6,deg),(60,120,60))
for (x,y,w,h,kd) in ((372,1400,40,42,'gut'),(520,1390,44,40,'green'),(580,1450,40,46,'gut'),(380,1530,46,40,'lean'),(530,1560,42,44,'gut'),(640,1580,40,40,'green'),
                    (400,1690,40,40,'gut'),(540,1680,46,42,'lean'),(650,1700,40,44,'gut'),(380,1850,44,42,'green'),(400,1990,42,46,'gut'),(380,2130,46,40,'gut'),
                    (520,2180,40,40,'green'),(410,2270,42,40,'gut'),(520,2300,44,40,'lean'),(640,2200,40,44,'gut'),(520,1840,40,40,'gut')):
    tower(x,y,w,h,kd)
tower(556,1975,150,36,'down',deg=-8); tower(628,1975,0,0) if False else None                                    # the toppled tower, across the street into the park's edge
P.poly(box(478,1988,34,36,4),(110,110,98),(30,30,26),1)
# the Conservatory: the great glasshouse in Founders' Park, a giant tree through its dome
P.circle(626,1968,46,GLASS,(30,60,60),1.5)
for a in range(0,180,30): P.line(rot([(580,1968),(672,1968)],626,1968,a),(70,130,125),1)
P.poly(spline([(600,1930),(640,1920),(668,1950),(662,1992),(630,2010),(596,1990)],True),(70,150,60),(20,60,30),1.2); P.circle(630,1964,7,(86,60,40))
# ---- the river port: wharf, cranes, sheds, sunk barges ---------------------------------------------------------------
wh=offset([p for p in river if 548<=p[0]<=736],62)
P.line(wh,(30,30,26),12); P.line(wh,(176,172,154),9)
for i in (3,10,17):
    if i<len(wh): P.poly(box(wh[i][0],wh[i][1]-4,16,22,-30),(190,140,60),(20,20,20),.8); P.line([wh[i],(wh[i][0]+18,wh[i][1]+26)],(190,140,60),3)
for k,(x,y) in enumerate(((566,2440),(626,2416),(686,2380))): P.poly(box(x,y,50,26,-30),RUST if k%2 else ROOF2,(20,20,20),.8)
for (x,y,a) in ((604,2548,-22),(680,2500,-36)): P.poly(box(x,y,46,15,a),(80,110,100),(20,50,50),.8)
# ---- the stadium (a pond in its bowl), the crashed evacuation lifter on the fairground field --------------------------
P.poly(oval(634,2752,96,74,6),(10,20,10,130)); P.poly(oval(630,2746,96,74,6),ROOF,(30,30,26),1.2); P.poly(oval(630,2746,62,42,6),FLOOD); P.poly(oval(640,2750,26,14,6),DENSE)
P.line([(352,2738),(300,2790)],(96,80,50),9)                                                                     # the furrow it ploughed
P.poly(spline([(250,2770),(300,2760),(318,2800),(280,2830),(240,2812)],True),(60,54,40))
P.poly(box(278,2800,74,26,-44),(196,196,188),(30,30,30),1); P.poly(box(262,2816,22,40,-44),(160,160,150),(30,30,30),.8); P.circle(300,2782,5,AMBER)
# ---- edge of town: the mall and its car park gone to meadow, the school field, the checkpoint the jam piled up behind
P.poly(spline([(590,3076),(790,3068),(800,3200),(596,3206)],True,4),MEADOW,(60,90,40),1.2)
for k in range(5): P.line([(604,3090+k*24),(700,3088+k*24)],(150,170,110),1,dash=(5,4))
P.poly(box(752,3140,70,104,3),(10,20,10,130)); P.poly(box(748,3136,70,104,3),ROOF2,(30,30,26),1); P.poly(box(748,3136,30,60,3),(60,120,60))
P.poly(spline([(150,700),(330,694),(336,840),(156,846)],True,4),MEADOW,(60,90,40),1.2); P.line(oval(240,770,56,36),(190,120,90),4); P.poly(box(290,720,60,30,2),ROOF,(30,30,26),1)
P.line([(sx(3740)-30,3740),(sx(3740)+30,3740)],(200,60,40),5); P.poly(box(sx(3740)+44,3740,22,16),ROOF,(30,30,26),1); P.poly(box(sx(3740)-44,3736,22,16),ROOF,(30,30,26),1)
P.snapshot()
# ---- the flight lane
P.line([(sx(y),y) for y in range(0,H+1,20)],(255,225,60,220),2.2,dash=(16,14))
# ---- sites and ranges
def site(x,y):
    P.circle(x,y,36,None,(255,120,90,220),1.4); P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],(255,120,90),(0,0,0),1)
for x,y in ((338,1560),(652,2330),(740,2880),(240,770),(650,3140)): site(x,y)
for pts in (spline([(520,330),(820,350),(830,480),(560,470)],True),spline([(540,640),(820,650),(810,860),(550,850)],True)):
    P.poly(pts,(255,120,40,40),(255,140,60),1.4)
for pts in (spline([(150,2900),(380,2880),(400,2990),(160,3000)],True),spline([(560,1850),(600,1838),(604,1900),(562,1904)],True)):
    P.poly(pts,(120,220,255,40),(120,220,255),1.4)
for n,x,y in ((1,sx(3300)+50,3300),(2,sx(2900)+110,2990),(3,sx(2590)+70,2590),(4,sx(2100)+72,2100),(5,490,1560),(6,626,1900),(7,480,1930),(8,330,1410),(9,180,1940),
              (10,rail(2500)-40,2540),(11,640,2470),(12,96,2400),(13,630,2660),(14,330,2760),(15,sx(950)+120,870),(16,580,1760),(17,420,330),(18,700,3620),(19,810,1500),(20,sx(3740)+86,3740),(21,690,3050),(22,150,690)):
    P.mark(n,x,y)
P.name('DOWNTOWN',448,1330,22); P.name('SOUTH BANK',620,2870,16); P.name('NORTH SUBURBS',200,300,20); P.name('SOUTH SUBURBS',690,3780,20)
P.name('RING ROAD',790,1300,16,(255,255,255),90); P.name('JUNGLE',448,4040,26,(190,230,170)); P.name('EXPRESSWAY',sx(3560)-34,3600,15,(255,225,60),90)
leg=[(1,'The expressway + the evacuation.','The city\'s spine: a six-lane dual carriageway with gentle curves, unbroken round the loop. South of the cloverleaf BOTH carriageways are jammed with abandoned vehicles, all pointing out of town.'),
(2,'The cloverleaf.','Expressway meets ring road: four loops, four outer ramps, every lane joins and leaves properly.'),
(3,'The expressway bridge.','Crosses the river on piers; still standing.'),
(4,'The viaduct + the collapse.','Through downtown the expressway runs on pillars over the streets. Two spans have fallen; the lane is cut for one gap, the pillars still stand.'),
(5,'Downtown.','The one gridded core, on the dry terrace above the river: towers gutted (hollow), leaning, or roofed in green. Least overgrown: grey concrete still shows.'),
(6,'The Conservatory (central landmark).','The great glasshouse in Founders\' Park. A giant tree has gone up through its dome: where the jungle came back from.'),
(7,'The toppled tower.','Fell across the avenue into the park\'s edge.'),
(8,'Central Station.','Arched train shed and head house on its forecourt.'),
(9,'The rail yard.','A fan of six sidings between two throats, rusted trains still standing on them.'),
(10,'The rail bridge.','A truss; one span lies in the river.'),
(11,'The river port.','Wharf on the outside of the bend (deep water), three cranes, sheds, two sunk barges still moored.'),
(12,'The broken ring bridge (west).','The ring road\'s west river crossing is down; the east one stands.'),
(13,'The stadium.','In the low wet ground: its bowl is a pond now.'),
(14,'The last lifter.','The final evacuation craft, down on the open fairground field at the end of its own furrow. Crashed, never flying.'),
(15,'The turbine interchange (north).','Ring road meets expressway again: four sweeping flyover ramps and four outer ramps.'),
(16,'Grand Avenue + River Drive.','The cross-town arterials; Grand Avenue climbs to the viaduct by a diamond of slip ramps.'),
(17,'North suburbs.','High, dry ground: crescents and culs-de-sac off one cross road (diamond junction), the houses already under the canopy. Eaten first.'),
(18,'South suburbs.','The same, lower and wetter.'),
(19,'The ring road.','A full loop round the city; elevated where it crosses the river.'),
(20,'The checkpoint.','The roadblock at the edge of town: the jam is packed solid behind it.'),
(21,'The mall.','Its car park is a meadow now: open flat ground.'),
(22,'The school field.','Running track and field, open ground.'),
(None,'The river',(RIVER,'One river, in at the west edge, round the bend under downtown, out at the east edge. Thickest jungle along it.')),
(None,'Overgrowth',(DENSE,'darkest = thickest (low, wet);')),(None,'',(JUNGLE,'mid = closed canopy;')),(None,'',(SUB,'paler = suburbs under canopy;')),(None,'',(THIN,'grey = thinnest (terrace, roads, roofs).')),
(None,'Flight lane',((255,225,60),'the expressway.')),
(None,'Launch sites',((255,120,90),'diamond + keep-out ring: station forecourt, port apron, stadium car park, school field, mall car park.')),
(None,'Wildfire range',((255,140,60),'only the dry north-suburb scrub, clear of every site.')),
(None,'Beast range',((120,220,255),'the wet south bank and the park.')),
]
notes=['Road logic: no road ends in nothing; every crossing is a bridge, a junction or an interchange.','The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'VERDANT v3  The Swallowed City  -  layout sketch v1','Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: the art will be painted lush and lit (value p90 ~.5) from this.',leg,notes,cut=1200)
