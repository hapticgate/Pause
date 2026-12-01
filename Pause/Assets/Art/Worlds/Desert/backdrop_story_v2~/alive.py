"""Desert v2 "The Gorge of Ammar": the ALIVE pass (DesertAlive.cs), written next to the tile (Resources/Worlds/Desert/Backdrop3/v2):
  alive.json          spots (a shared ambient loop pinned to a painted place: tile texels, the sprite's centre x, y, its width w, alpha,
                      keep-out r), circles (vultures circling a ground point), riders (a loop riding each live prop of a kind) and
                      props (each of the story's live props PLACED: kind, centre x, y; data.py PROPS)
  life.png / .json    the layout's own strips: vulture_00..07 (64 px cells, facing UP: a glide, then one slow wingbeat; drawn here -- a
                      silhouette 20 screen px across needs no painting -- a griffon: dark flight feathers, tawny coverts and body, a pale head -- it reads over the dark walls and the pale sand alike)
                      and spill_00..07 (256 px cells: the shared sand-plume loop, Backdrop3/dust sandplume, re-coloured from its grey
                      khaki into the west dune sea's own sand, so the sand pouring over the broken rim is the plateau's sand)
Every place is the story's (story.md, "The life of the gorge"); nothing random.
python3 alive.py"""
import os, json, math, numpy as np
from PIL import Image, ImageDraw
HERE=os.path.dirname(os.path.abspath(__file__))
D=HERE+'/../../../Backgrounds/Resources/Worlds/Desert/Backdrop3/v2'
CELL,SS=64,8
# ---- where the life is (tile texels; checked against the painted loop: alive_check.png) ----------------------------------------------
SPOTS=[
  # the Sand Gap: the dune sea pours over the broken west rim down the ramp (three spills along the lip)
  dict(loop='spill',x=112,y=3262,w=110,alpha=.85,r=44),
  dict(loop='spill',x=150,y=3330,w=100,alpha=.8,r=40),
  dict(loop='spill',x=122,y=3418,w=92,alpha=.75,r=38),
  # heat shimmer over the reservoir's crust (it hangs over the pale silt; the mirage glints wander it too)
  dict(loop='heat_shimmer',x=330,y=640,w=150,alpha=.75,r=60),
  dict(loop='heat_shimmer',x=560,y=820,w=150,alpha=.75,r=60),
  dict(loop='heat_shimmer',x=380,y=960,w=130,alpha=.7,r=52),
  # the Weeping Wall's pool: its water glints
  dict(loop='mirage_glint',x=0,y=0,w=40,alpha=.8,r=24),
  # the dam's breach: grit still blows through the gap
  dict(loop='sandplume',x=452,y=1090,w=70,alpha=.5,r=32),
]
CIRCLES=[dict(x=230,y=2890,r=90,w=24,period=19,n=3),      # over the necropolis and the company's dig
         dict(x=690,y=1640,r=70,w=22,period=23,n=2)]      # over the island's high temple
# the elite LAUNCH SITES, placed by the story (never dealt; DesertDirector.StorySite): (kind, x, y, the story's reason). Each drawn
# footprint (SITE_HALF texels round its centre) stands on open floor clear of every painted feature, prop and pinned loop
SITES=[('mirrorsilo',600,700,"the company's mirror-array silo on the east salt crust: the flattest, brightest ground in the gorge, where the sun is"),
       ('glass_pad',280,820,"a launch pad on the west salt crust, its silt fused to glass by the rockets: nothing else stands on the dead reservoir"),
       ('canyondock',505,1900,"a dock dug into the wash floor just downstream of the island mesa, opposite the lower town, where the last flood scoured the floor flat"),
       ('crawlerhangar',538,2800,"the company's crawler hangar on the east bench at the Quarries' mouth, at the foot of the haul road its crawlers bring the cut stone down"),
       ('buried_silo',330,3500,"an old silo half buried as the Sand Gap's dunes poured in: the sand is still climbing it"),
       ('worm_burrow',540,3720,"a worm burrow in the soft dunes of the Sand Reach, the worms' own country")]
SITE_HALF=(48,40)
RIDERS=[dict(kind='camp',loop='smoke_b',dx=.02,dy=.36,w=.7,alpha=.9,tint=[.92,.9,.86]),      # the nomads' cook smoke
        dict(kind='dig',loop='smoke_b',dx=-.12,dy=.2,w=.5,alpha=.75,tint=[.96,.82,.62])]     # the dig's machines throwing up dust
def spring():
    import sys; sys.path.insert(0,HERE+'/../../src~/story_sketch'); sys.path.insert(0,HERE)
    from geom import xl
    return xl(2450)+22+10, 2450+8
def vulture(f):
    """one frame, facing up; f 0..4 glide (wingtips flex), 5..7 one beat (the wings swept down and in)"""
    S=CELL*SS; im=Image.new('RGBA',(S,S),(0,0,0,0)); d=ImageDraw.Draw(im); c=S/2
    beat=[0,0,0,0,0,.55,1,.45][f]; flex=math.sin(f/5*2*math.pi)*.04 if f<5 else 0
    span=(.46-.16*beat)*S; chord=.15*S; sweep=(.03+.08*beat)*S
    dark=(40,30,26,255); band=(168,128,88,255); head=(196,186,170,255)     # a griffon from above: dark flight feathers, tawny coverts
    for s in (-1,1):
        root=(c,c-.02*S); tip=(c+s*span,c+sweep-flex*S)
        lead=[(c+s*.04*S,c-.07*S),(c+s*span*.55,c-.06*S+sweep*.5),(tip[0],tip[1]-.02*S)]
        trail=[(tip[0],tip[1]+.03*S),(c+s*span*.6,c+chord*.6+sweep*.6),(c+s*.05*S,c+.08*S)]
        d.polygon(lead+trail,fill=dark)
        # the tawny coverts: the front half of the inner wing
        d.polygon([(c+s*.04*S,c-.065*S),(c+s*span*.55,c-.05*S+sweep*.5),(c+s*span*.8,c-.02*S+sweep*.8),(c+s*span*.55,c+.02*S+sweep*.55),(c+s*.05*S,c+.03*S)],fill=band)
        # fingered primaries at the tip
        for k in range(4):
            a=tip[0]-s*k*.018*S; d.line([(a,tip[1]-.01*S+k*.012*S),(a+s*.05*S,tip[1]-.005*S+k*.016*S)],fill=dark,width=int(.012*S))
    d.ellipse([c-.045*S,c-.13*S,c+.045*S,c+.12*S],fill=band,outline=dark,width=int(.01*S))   # body
    d.polygon([(c-.05*S,c+.1*S),(c+.05*S,c+.1*S),(c+.035*S,c+.2*S),(c-.035*S,c+.2*S)],fill=dark)   # tail
    d.ellipse([c-.022*S,c-.2*S,c+.022*S,c-.12*S],fill=head)                 # bare head
    return im.resize((CELL,CELL),Image.LANCZOS)
SAND_D,SAND_L=np.array([150,104,62.]),np.array([232,190,132.])     # the dune sea's shade and crest, from the painted plateau
def spill(f):
    js=json.load(open(D+'/../dust.json')); im=Image.open(D+'/../dust.png').convert('RGBA'); Hh=im.height
    s=[q for q in js['sprites'] if q['n']=='sandplume_%02d'%f][0]
    a=np.asarray(im.crop((s['x'],Hh-s['y']-s['h'],s['x']+s['w'],Hh-s['y']))).astype(float)
    l=(a[...,:3]@[.299,.587,.114])/255; l=np.clip((l-.2)/.35,0,1)[...,None]
    a[...,:3]=SAND_D*(1-l)+SAND_L*l
    return Image.fromarray(a.round().astype(np.uint8),'RGBA')
def life():
    """one 1024 x 576 sheet (the import caps it at 1024 wide): spill in two rows of four 256 px cells, the vultures in a 64 px row under
    them; rects counted from the sheet's bottom, sheetW / sheetH given so a smaller import scales them"""
    SW,SH=1024,512+CELL
    sheet=Image.new('RGBA',(SW,SH),(0,0,0,0)); sprites=[]
    for f in range(8):
        cx,cy=(f%4)*256,(f//4)*256
        sheet.alpha_composite(spill(f),(cx,cy)); sprites.append(dict(n='spill_%02d'%f,x=cx,y=SH-cy-256,w=256,h=256))
        sheet.alpha_composite(vulture(f),(f*CELL,512)); sprites.append(dict(n='vulture_%02d'%f,x=f*CELL,y=0,w=CELL,h=CELL))
    # out of the player's colours (WorldBackdropTest.IsForbiddenDesert) like the tile itself (desert_finish.guard)
    import sys; sys.path.insert(0,HERE+'/../../src~/story_sketch')
    from desert_finish import guard
    arr=np.asarray(sheet).astype(float)/255; arr[...,:3]=guard(arr[...,:3]); arr[...,:3]=guard(arr[...,:3]*.985)
    sheet=Image.fromarray((arr*255).round().astype(np.uint8),'RGBA')
    sheet.save(D+'/life.png',optimize=True)
    json.dump(dict(sprites=sorted(sprites,key=lambda q:q['n']),sheetW=SW,sheetH=SH),open(D+'/life.json','w'),indent=1)
SCALE=.8                     # DesertPropsTuning.StoryScale(2): the story's people drawn a size down, to stand on the gorge floor
PX={'camp':104,'caravan':110,'dig':180,'station':180}     # DesertPropsTuning.Kinds px
def footprints():
    """each kind's opaque box (alpha > 60) in texels from its centre, at the story's drawn size (frame 0, variant 0)"""
    js=json.load(open(D+'/props.json')); im=np.asarray(Image.open(D+'/props.png').convert('RGBA')); Hh=im.shape[0]
    tex=1080*.98/896; out={}
    for k,px in PX.items():
        s=[q for q in js['sprites'] if q['n']==k+'_0_00'][0]
        a=im[Hh-s['y']-s['h']:Hh-s['y'],s['x']:s['x']+s['w'],3]>60; ys,xs=np.where(a)
        f=px*.49/.41*SCALE/s['w']/tex
        out[k]=(int(math.floor((xs.min()-s['w']/2)*f)),int(math.ceil((xs.max()+1-s['w']/2)*f)),int(math.floor((ys.min()-s['h']/2)*f)),int(math.ceil((ys.max()+1-s['h']/2)*f)))
    return out
def data():
    import sys; sys.path.insert(0,HERE); sys.path.insert(0,HERE+'/../../src~/story_sketch')
    import data as plots
    fp=footprints()
    for k,b in fp.items():
        assert all(abs(p-q)<=2 for p,q in zip(b,plots.FOOT[k])), (k,b,plots.FOOT[k])     # data.py's plots are cut to these
    sx,sy=spring()
    spots=[dict(s,x=float(sx),y=float(sy)) if s['loop']=='mirage_glint' else s for s in SPOTS]
    props=[dict(kind=k,x=float(x),y=float(y)) for k,x,y in plots.PROPS]
    M=[l.rstrip('\n') for l in open(D+'/mask.txt')]
    for k,x,y,_ in SITES:                   # every site's drawn footprint on open floor, clear of the props and the pinned loops
        hx,hy=SITE_HALF
        assert all(M[r][c]!='C' for r in range((y-hy)//14,(y+hy)//14+1) for c in range((x-hx)//14,(x+hx)//14+1)),k
        assert all(abs(x-p['x'])>110 or abs(y-p['y'])>110 for p in props+spots),k
    sites=[dict(kind=k,x=float(x),y=float(y)) for k,x,y,_ in SITES]
    json.dump(dict(spots=spots,circles=CIRCLES,riders=RIDERS,props=props,sites=sites),open(D+'/alive.json','w'),indent=1)
if __name__=='__main__':
    life(); data(); print('alive ->',os.path.normpath(D))
