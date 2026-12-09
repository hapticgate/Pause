import sys,glob,os
from PIL import Image, ImageDraw
d=sys.argv[1]; out=sys.argv[2]; pat=sys.argv[3] if len(sys.argv)>3 else 'ammo_*.png'
fs=sorted(glob.glob(f'{d}/{pat}'),key=lambda p:int(''.join(c for c in os.path.basename(p).split('_')[-1] if c.isdigit()) or 0))
s=4; n=len(fs); cols=8; w=64*s+8
sh=Image.new('RGBA',(cols*w,((n+cols-1)//cols)*(w+14)),(24,26,48,255)); dr=ImageDraw.Draw(sh)
for i,f in enumerate(fs):
    im=Image.open(f).convert('RGBA'); im=im.resize((im.width*s,im.height*s),Image.NEAREST)
    x,y=(i%cols)*w,(i//cols)*(w+14); sh.alpha_composite(im,(x+4,y+14)); dr.text((x+4,y),os.path.basename(f),fill='white')
sh.save(out)
