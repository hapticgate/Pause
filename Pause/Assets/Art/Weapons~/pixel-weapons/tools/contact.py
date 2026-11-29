"""contact.py out.png scale img... : nearest-upscaled contact sheet on dark, labelled by index."""
import sys
from PIL import Image, ImageDraw
out, scale = sys.argv[1], int(sys.argv[2])
ims = [Image.open(p).convert('RGBA') for p in sys.argv[3:]]
w = max(i.width for i in ims) * scale; h = max(i.height for i in ims) * scale
cols = min(8, len(ims)); rows = (len(ims) + cols - 1) // cols
sheet = Image.new('RGBA', (cols * (w + 6), rows * (h + 18)), (14, 20, 36, 255))
d = ImageDraw.Draw(sheet)
for k, im in enumerate(ims):
    x, y = (k % cols) * (w + 6), (k // cols) * (h + 18)
    sheet.alpha_composite(im.resize((im.width * scale, im.height * scale), Image.NEAREST), (x, y + 16))
    d.text((x + 2, y + 2), str(k), fill=(255, 255, 0, 255))
sheet.convert('RGB').save(out)
