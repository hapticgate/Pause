"""Desert v3 "Salt Flat" (wild redo): The Dry Lake -- the layout sketch of the 896 x 4096 loop, every shape hand-placed from the story
(no noise, no random). A closed basin: gravel fans run down from the west hills, a lake that once filled the basin has dried to a clay
playa ringed by its old shorelines, with a salt crust (polygon ridges) at its lowest part and one last brine pool; the west wind has
blown the playa's dust and sand into lunette dunes on its east (downwind) shore.   python3 sketch.py <out>   (CLEAN_PLAN=<png>)"""
import math, sys, os
sys.path.insert(0, os.environ.get('KIT', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src~', 'story_sketch')))
from kit import *
CLAY=(198,174,136); CRACK=(160,138,106); SALT=(232,226,210); RIDGE_S=(250,248,238); SALT_D=(196,190,174); SHORE=(214,194,156)
FAN=(160,136,106); FAN_L=(184,160,126); CHAN=(206,186,150); SAND=(212,174,120); LIT=(232,198,146); SLIP=(156,120,82)
BRINE=(112,146,138); BRINE_D=(80,110,104); ROCK=(66,54,48); ROCK_L=(104,88,74); STONE=(90,76,64); TRACK=(170,148,116)
P=Plan(CLAY)
CX,CY,RX,RY=452,2048,236,1580                                       # the playa (the old lake floor), y ~290 .. 3810
def ell(s,rx=RX,ry=RY,cx=CX,cy=CY,n=160): return [(cx+rx*s*math.cos(2*math.pi*i/n),cy+ry*s*math.sin(2*math.pi*i/n)) for i in range(n+1)]
def inside(x,y,s,rx=RX,ry=RY,cx=CX,cy=CY): return ((x-cx)/(rx*s))**2+((y-cy)/(ry*s))**2<1
# ---- the bajada: gravel fans off the west hills (three apexes at the west edge), braided channels fanning out east -------------
FANS=[(-10,560,300,420),(-10,1880,320,460),(-10,3220,300,420)]
for (x,y,r,ry) in FANS: P.poly(oval(x,y,r,ry,0,40,-90,90)+[(x,y)],FAN)
P.poly([(-20,-200),(916,-200),(916,180),(-20,240)],FAN)                                  # the gravel sill at the loop's seam: the basin's end
P.poly([(-20,H-260),(916,H-180),(916,H+200),(-20,H+200)],FAN)
for (x,y,r,ry) in FANS:
    for k,a in enumerate((-60,-36,-14,8,30,54)):                                       # braided channels radiating from the apex
        a2=math.radians(a); pts=[(x+r*t*math.cos(a2)+8*math.sin(t*9+k),y+ry*t*math.sin(a2)) for t in [i/20 for i in range(2,21)]]
        P.line(pts,CHAN,3.2 if k%2 else 2)
    P.poly(oval(x,y,r*.25,ry*.25,0,20,-90,90)+[(x,y)],FAN_L)
# ---- the lunette dunes: the playa's own dust and sand, blown east by the west wind and piled on the east shore -------------------
lun=periodic([0,700,1400,2048,2700,3400],[720,706,690,684,692,708])
LP=[(lun(y),y) for y in range(-120,H+121,16)]
P.poly(LP+[(916,H+120),(916,-120)],SAND)
def mix(a,b,t): return tuple(int(round(p+(q-p)*t)) for p,q in zip(a,b))
# the lunettes as real dunes: long crescent arcs along the shore, each CONCAVE TO THE LAKE (its middle bowed east, its horns curving back west
# toward the shore and tapering to points), a smooth lit lake-facing slope fading into the sand with no edge, a narrow shaded slip face on the
# east; three rows, the arcs of each row overlapping their neighbours' ends (they hand over, never one stripe the length of the loop)
ARCS={0:[(-200,560),(420,1220),(1100,1900),(1780,2560),(2440,3180),(3060,3820),(3700,4420)],
      70:[(-80,820),(700,1500),(1380,2260),(2120,2900),(2780,3560),(3420,4180)],
      140:[(100,760),(640,1460),(1340,2080),(1960,2800),(2680,3380),(3260,4040)]}
for d,arcs in ARCS.items():
    w=40-d*.08; sf=13-d*.03
    for j,(y0,y1) in enumerate(arcs):
        n=max(8,int((y1-y0)/12)); B=26+((j*7+d)%3)*8
        pts=[];tp=[]
        for i in range(n+1):
            t=i/n; y=y0+(y1-y0)*t
            pts.append((lun(y)+d+10+B*math.sin(math.pi*t)+6*math.sin(2*math.pi*y/530+d),y)); tp.append(max(0,min(1,t*4,(1-t)*4))**.8)
        for f,c in ((1.0,mix(SAND,LIT,.35)),(.66,mix(SAND,LIT,.7)),(.33,LIT)):
            P.poly([(x-w*f*t,y) for (x,y),t in zip(pts,tp)]+pts[::-1],c)
        P.poly(pts+[(x+sf*t,y) for (x,y),t in zip(pts,tp)][::-1],SLIP); P.line(pts,(244,214,166),1.6)
# ---- the old shorelines: beach ridges of the lake's past levels, highest outermost -----------------------------------------------
P.poly(ell(1.0),CLAY)
for s in (1.16,1.10,1.05): P.line(ell(s),SHORE,3.2); P.line([(x+1.5,y+2) for x,y in ell(s)],CRACK,1.2)
for y in range(460,3640,40):                                                            # the clay's mud cracks (big polygons)
    for x in range(240,680,40):
        xx=x+(20 if (y//40)%2 else 0)
        if inside(xx,y,.98) and not inside(xx,y,.80,170,1300,CX,CY+60):
            # the crack net's corners each pushed about by their own position (shared corners move together): no brickwork
            J=lambda px,py: (px+(((int(px)*92821)^(int(py)*68917))%23-11),py+(((int(px)*15731)^(int(py)*78989))%19-9))
            a,b,c,d=J(xx,y),J(xx+20,y+8),J(xx+40,y),J(xx+20,y+40)
            P.line([a,b,c],CRACK,1.2); P.line([b,d],CRACK,1.2)
# ---- the salt crust: the lowest ground; pressure ridges in a polygon net, the cells getting smaller toward the brine pool --------
P.poly(ell(1,170,1300,CX,CY+60),SALT,SALT_D,2)
for y in range(0):
    pass
def hexnet(cell):
    out=[]
    for j in range(-1,int(2900/(cell*1.5))+2):
        for i in range(-1,int(380/(cell*1.73))+2):
            cx=CX-190+i*cell*1.732+(cell*.866 if j%2 else 0); cy=CY+60-1440+j*cell*1.5
            out.append((cx,cy))
    return out
for (cx,cy) in hexnet(30):
    d=((cx-CX)/170)**2+((cy-CY-60)/1300)**2
    if d>.92: continue
    c=30
    # natural salt polygons, not a honeycomb: the net's corners are each pushed about by their own position (shared corners move together,
    # so the cells still tile), some rims broken where the crust buckled -- nothing random
    def jit(x,y):
        h=((int(round(x))*73856093)^(int(round(y))*19349663))
        return x+((h%997)/997-.5)*c*.8, y+(((h//997)%991)/991-.5)*c*.8
    hx=[jit(cx+c*math.cos(math.radians(30+60*k)),cy+c*math.sin(math.radians(30+60*k))) for k in range(7)]
    if not all(inside(x,y,1,170,1300,CX,CY+60) for x,y in hx): continue
    for k in range(6):
        e=[hx[k],hx[k+1]]
        if ((int(e[0][0]+e[1][0])*31+int(e[0][1]+e[1][1])*17)%11)<2: continue
        P.line(e,RIDGE_S,2.2); P.line([(x+1,y+1.5) for x,y in e],SALT_D,1)
# ---- the brine pool at the lowest point, its evaporation rings -------------------------------------------------------------
BP=(470,2380)
# the brine pool: the last water, lying in the lowest ground -- a lobed, shallow shoreline (bays and points, longer along the basin's axis),
# two satellite puddles, the pale green shallows grading to a darker middle, a broken white evaporation crust round its edge with salt
# rims creeping into the water, a rust-ochre mineral stain on its west side and dark wet mud patches (all hand-set: nothing random)
def lobed(cx,cy,rx,ry,harm,k=1.0,n=72):
    out=[]
    for i in range(n):
        a=2*math.pi*i/n; r=1+sum(A*math.sin(m*a+p) for m,A,p in harm)
        out.append((cx+rx*k*r*math.cos(a),cy+ry*k*r*math.sin(a)))
    return out
HARM=((2,.10,.6),(3,.13,1.9),(5,.07,.4),(7,.05,2.6))
P.poly(lobed(BP[0]-10,BP[1]+10,64,140,HARM,1.0),(200,172,132))                                           # the rust-ochre stain (shows on the west)
P.poly(lobed(*BP,60,148,HARM,1.0),(214,210,190))                                                       # the broken salt crust on the margin
for (dx,dy,r_) in ((-52,-60,9),(40,90,11),(-30,120,8),(48,-110,7)): P.poly(oval(BP[0]+dx,BP[1]+dy,r_*1.6,r_,30),(96,88,74))   # dark wet mud
for k_,c in ((.86,(150,176,160)),(.72,(124,156,144)),(.52,BRINE),(.32,BRINE_D)):                       # shallows to the deep middle
    P.poly(lobed(BP[0]+2,BP[1]+4,60,148,HARM,k_),c)
for (a0,L) in ((20,26),(95,22),(160,30),(230,24),(300,20),(340,18)):                                 # salt rims creeping into the water
    a=math.radians(a0); r=.86*(1+sum(A*math.sin(m*a+p) for m,A,p in HARM)); x0=BP[0]+2+60*r*math.cos(a); y0=BP[1]+4+148*r*math.sin(a)
    P.line([(x0,y0),(x0-L*.6*math.cos(a)+4,y0-L*math.sin(a)*.8)],(232,228,212),2)
for (x,y,rx_,ry_) in ((BP[0]+58,BP[1]-170,16,24),(BP[0]-44,BP[1]+178,12,18)):                      # two satellite puddles
    P.poly(oval(x,y,rx_+6,ry_+6,15),(214,210,190)); P.poly(oval(x,y,rx_,ry_,15),(140,168,152)); P.poly(oval(x,y,rx_*.5,ry_*.5,15),BRINE)
# ---- two fan channels reach the shore and spread small mud deltas onto the playa ------------------------------------------------
for (x,y) in ((262,1880),(258,3200)): P.poly(oval(x+12,y,22,34),(176,156,124)); P.line([(x-20,y),(x+20,y-14)],CHAN,2); P.line([(x-20,y),(x+22,y+12)],CHAN,2)
# ---- the racetrack: a dolerite islet at the north end of the playa and the sailing stones the wind drives east from its foot ----
IS=(330,640)
P.poly(oval(IS[0]+4,IS[1]+5,34,26),(40,30,26,120)); P.poly(oval(*IS,34,26,-12),ROCK,(30,24,20),1.4); P.poly(oval(IS[0]-8,IS[1]-6,14,10),ROCK_L)
for k,(dy,L,bend) in enumerate(((-34,190,-8),(-14,250,10),(4,160,4),(22,280,-12),(40,210,6))):
    y0=IS[1]+dy; x0=IS[0]+38; pts=[(x0+L*t,y0+bend*math.sin(t*3.1)+dy*.1*t) for t in [i/12 for i in range(13)]]
    P.line(pts,TRACK,2); P.circle(*pts[-1],4,STONE,(40,30,24),1)
# ---- the one human trace: an old pair of straight tyre ruts across the basin, from the fans to the dunes ------------------------
for off in (-3,3): P.line([(80,2780+off),(700,2690+off)],(176,152,120),1.4,dash=(14,6))
P.snapshot()
# ---- annotations ---------------------------------------------------------------------------------------------------------------
for x in (299,597): P.line([(x,0),(x,H)],(255,225,60,120),1.4,dash=(16,14))
def site(x,y): P.circle(x,y,36,None,(255,120,90,220),1.4); P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],(255,120,90),(0,0,0),1)
for x,y in ((450,520),(610,3300),(380,3600)): site(x,y)
def life(x,y,t,r=30): P.circle(x,y,r,(120,255,170,30),(120,255,170),1.4); P.name(t,x,y,14,(170,255,200))
life(452,1500,'MIRAGE',70); life(452,2900,'MIRAGE',70); life(BP[0]+50,BP[1]-110,'WADERS',34); life(130,1880,'DUST DEVILS',70); life(130,560,'DUST DEVILS',60)
life(790,1200,'SAND STREAMERS',50); life(790,3000,'SAND STREAMERS',50)
for pts in (spline([(700,200),(880,200),(880,3900),(700,3900)],True),): P.poly(pts,(120,220,255,30),(120,220,255),1.4)
for n,x,y in ((1,90,1300),(2,640,1700),(3,452,1240),(4,BP[0]+70,BP[1]),(5,800,2200),(6,IS[0]-60,IS[1]),(7,300,1940),(8,420,2780),(9,450,120)):
    P.mark(n,x,y)
P.name('WIND FROM THE WEST  >>>',300,250,16); P.name('THE PLAYA',600,2300,16,(60,50,40),90)
leg=[(1,'The bajada.','Gravel fans running down from hills off the west edge, three apexes, braided dry channels spreading east to the lake floor.'),
(2,'The old shorelines.','Three beach ridges ringing the playa: the lake\'s past levels as it shrank, the highest outermost. They are the "bathtub rings" of the basin.'),
(3,'The salt crust.','The lowest ground, where the last water dried: white salt pushed up into a polygon net of pressure ridges, the cells getting smaller toward the brine pool.'),
(4,'The brine pool.','The lake\'s last water at the lowest point: a shallow grey-green pool, white evaporation rings round it.'),
(5,'The lunettes.','The lake\'s dust and sand blown east by the west wind and heaped into crescent dunes along the east (downwind) shore, concave to the lake. The only soft sand here.'),
(6,'The racetrack.','A small islet of dark dolerite at the playa\'s north end; on wet winter mud the wind drives stones from its foot east across the clay, each leaving a long track.'),
(7,'The deltas.','Where two fan channels reached the shore, small lobes of mud spread onto the playa.'),
(8,'The tyre ruts.','The one human trace: an old straight pair of ruts across the basin from the fans to the dunes, fading.'),
(9,'The sill.','The basin\'s gravel rim at the loop\'s seam, where the fans and the dunes meet.'),
(None,'Clay playa',(CLAY,'mud-cracked tan clay floor.')),
(None,'Salt',(SALT,'off-white crust, mid value after grading (not glare).')),
(None,'Worm range',((120,220,255),'the lunette sand only.')),
(None,'Flight lane',((255,225,60),'the middle third (dashed): the playa and its crust, the calmest ground.')),
(None,'Launch sites',((255,120,90),'on the hard clay of the playa\'s ends.')),
(None,'Life sites',((120,255,170),'where the alive pass lives (reasons in the story\'s placement table).'))]
notes=['Natural logic: one closed basin, all water ran to its lowest point; one wind (west) carried the dry lake\'s dust to its east shore. Shorelines are concentric, salt is lowest, sand is downwind.',
       'No oasis, palms, outpost or scattered rocks (the old tile\'s repeated props are gone). No pink brine.',
       'The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'DESERT v3  Salt Flat: the Dry Lake  -  layout sketch v1','Top-down plan of the whole 896 x 4096 loop. A plan, not the art.',leg,notes,lanecol=(255,200,110))
