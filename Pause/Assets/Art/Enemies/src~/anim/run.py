import sys, time, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anim, specs
for key in sys.argv[1:]:
    t = time.time()
    s = specs.SPECS[key]()
    name = key.replace(s['world'] + '_', '', 1)
    gif, png, seq = anim.review(s, name)
    print(key, len(seq), 'frames', round(time.time() - t, 1), 's', gif)
