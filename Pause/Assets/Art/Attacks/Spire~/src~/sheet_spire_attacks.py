# contact sheet: each atlas at 1x on a flat dark ground and over two real Spire mid tiles (dark night v3, bright v2)
import sys
from PIL import Image, ImageDraw
BG='/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Backgrounds/Resources/Worlds/Spire/Backdrop3'
out=sys.argv[1]; sc=int(sys.argv[2]); fs=sys.argv[3:]
tiles=[Image.open(f'{BG}/{v}/mid.png').convert('RGBA') for v in ('v3','v2')]
rows=[]
for f in fs:
    im=Image.open(f).convert('RGBA')
    W,H=im.size
    row=Image.new('RGBA',(W*sc,H*sc*3+30),(24,28,48,255)); d=ImageDraw.Draw(row)
    d.text((2,1),f.split('/')[-1],fill=(255,255,255,255))
    big=im.resize((W*sc,H*sc),Image.NEAREST)
    row.alpha_composite(big,(0,10))
    for k,t in enumerate(tiles):
        y=10+H*sc*(k+1)+ (10*k)
        bgp=Image.new('RGBA',(W*sc,H*sc))
        for yy in range(0,H*sc,t.height):
            for xx in range(0,W*sc,t.width): bgp.alpha_composite(t,(xx,yy))
        bgp.alpha_composite(big); row.alpha_composite(bgp,(0,y))
    rows.append(row)
S=Image.new('RGBA',(max(r.width for r in rows),sum(r.height+6 for r in rows)),(10,10,20,255)); y=0
for r in rows: S.alpha_composite(r,(0,y)); y+=r.height+6
S.convert('RGB').save(out); print(S.size)
