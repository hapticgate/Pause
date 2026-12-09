"""Measure each hull's two wing hardpoints (sprite-rect px, x from left, y from bottom) on every hull column."""
import json,sys,os
from PIL import Image, ImageDraw
R=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','..','Resources','ShipArt'))
KEYS=["NeonComet","VoltViper","SolarFang","CrimsonHalo","IonLancer","JadePhantom","GoldWarden","Lightning","Ligher","Paranoid","Ninja","Saboteur","UFO","Dove","Turtle","Paragon"]
SPAN=float(sys.argv[1]) if len(sys.argv)>1 else .62
def measure(im,r,col):
    cell=im.crop((col*256,0,col*256+256,256)); x0,y0=r['x'],256-r['y']-r['h']
    a=cell.crop((x0,y0,x0+r['w'],y0+r['h'])).split()[3].load(); w,h=r['w'],r['h']
    painted=lambda x,y: a[x,h-1-y]>128
    cx=w/2.
    pts=[]
    for side in (-1,1):
        xs=[x for x in range(w) for y in range(int(h*.1),int(h*.9)) if painted(x,y) and (x-cx)*side>0]
        outer=max(abs(x-cx) for x in xs)
        best=None
        for f in (SPAN,SPAN-.05,SPAN+.05,SPAN-.1,SPAN-.15):
            x=int(round(cx+side*f*outer)); ys=[y for y in range(h) if painted(x,y)]
            if len(ys)>=6: best=(x,ys); break
        x,ys=best
        # the lower half of the wing's painted span in that column: the munition hangs under the wing
        lo,hi=min(ys),max(ys); y=lo+(hi-lo)*.42
        pts.append((x+.5,round(y,1),hi+1))   # x, the old under-wing point, the wing's leading edge (top of its paint)
    return pts
out={}
sheet=Image.new('RGBA',(8*270,2*290),(20,22,40,255)); d=ImageDraw.Draw(sheet)
for i,k in enumerate(KEYS):
    im=Image.open(f'{R}/{k}/{k}.png').convert('RGBA'); r=json.load(open(f'{R}/{k}/{k}_data.json'))['rect']
    base=measure(im,r,0); offs=[[],[]]
    for c in range(9):
        p=measure(im,r,c)
        for s in range(2): offs[s]+= [round(p[s][0]-base[s][0],1), round(p[s][2]-base[s][2],1)]
    out[k]={'pts':base,'offsets':offs,'w':r['w'],'h':r['h']}
    x0,y0=r['x'],256-r['y']-r['h']; crop=im.crop((0,0,256,256)).crop((x0,y0,x0+r['w'],y0+r['h']))
    ox,oy=(i%8)*270+5,(i//8)*290+20; sheet.alpha_composite(crop,(ox,oy)); d.text((ox,oy-15),k,fill='white')
    for (x,y,top) in base:
        X,Y=ox+x,oy+r['h']-y; d.rectangle((X-5,Y-14,X+5,Y+14),outline=(0,255,0,255))
json.dump(out,open(sys.argv[2] if len(sys.argv)>2 else '/dev/stdout','w'))
sheet.save(os.environ.get('WINGS_PNG','wings.png'))
