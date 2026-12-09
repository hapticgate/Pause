"""The Comet Dive comet (CometDive): three PixelLab drawings of one comet side by side -> Resources/Weapons/CometDive.png.
Hard alpha, each 64 x 128, head centre at 0.8 of the height (CometDive.HeadAt). usage: build.py <this dir> <out png>"""
import sys
from PIL import Image
d,out=sys.argv[1],sys.argv[2]
picks=['head_0.png','head_1.png','head_3.png']
sheet=Image.new('RGBA',(64*len(picks),128),(0,0,0,0))
for i,p in enumerate(picks):
    im=Image.open(f'{d}/{p}').convert('RGBA'); px=im.load()
    for y in range(im.height):
        for x in range(im.width):
            r,g,b,a=px[x,y]; px[x,y]=(r,g,b,255) if a>=128 else (0,0,0,0)
    sheet.alpha_composite(im,(i*64,0))
sheet.save(out)
