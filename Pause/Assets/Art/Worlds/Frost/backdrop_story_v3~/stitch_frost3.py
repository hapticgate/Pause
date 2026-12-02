"""Stitch Jernberg's four painted sections into the 896 x 4096 loop with the shared story_sketch/stitch.py (minimum-difference seams,
multi-band joins). Section order of painting: s1 after s0 (its top band pasted), s3 alone, s2 between s1 and s3, s0 repainted last between
s3 and s1 (both bands).  WORK=<dir> python3 stitch_frost3.py <out.png>"""
import os, sys
HERE=os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import paint_frost3 as pf
import paint, stitch
paint.HERE=pf.WORK
stitch.DEP['frost3']={1:('top',),2:('top','bottom'),0:('top','bottom')}
# s0's repaint drew its own copy of the adit and stream just above the pasted s1 band (out of register with s1's shaft head), so
# the 0->1 cut is pinned near the top of that overlap: s1 owns the shaft, the adit and the stream; s0 stops on plain slope and scrub.
PIN={264:6}
_seam=stitch.seam
def seam(A,B):
    m,y,err=_seam(A,B)
    if A.shape[0] in PIN:
        import numpy as np
        y=np.full_like(y,PIN[A.shape[0]]); m=(np.arange(A.shape[0])[:,None]<y[None,:]).astype(float)
    return m,y,err
stitch.seam=seam
if __name__=='__main__': stitch.build('frost3', sys.argv[1])
