"""Install the Ember v2 story loop: python3 install.py <final tile mid.png> (ember_grade.py's output).
Backdrop3/v2: mid.png (RGB, as the old r1 tile), mask.txt, ctx.txt, overlays.png + .json (overlays.py: the live pixels, keep-outs, nofire);
placement_r5~/install_ember_v2.json (the manifest EmberBakedTest reads). sky.png / grade.json stay (the sky lies under the opaque loop).
The old tile and its data are kept in old_v2/."""
import sys, os, shutil
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
A=os.path.abspath(HERE+'/../../../')+'/'
D=A+'Backgrounds/Resources/Worlds/Ember/Backdrop3/v2/'
Image.open(sys.argv[1]).convert('RGB').save(D+'mid.png',optimize=True)
for f in ('mask.txt','ctx.txt'): shutil.copyfile(HERE+'/'+f,D+f)
sys.path.insert(0,HERE); import overlays
overlays.build(D+'mid.png',D,A+'Worlds/Ember/placement_r5~/install_ember_v2.json')
