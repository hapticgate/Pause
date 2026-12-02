"""The gorge's hand-set geometry (shared by sketch.py and data.py): wall feet, wall widths, the wash."""
from kit import periodic
YS=[0,450,620,900,1060,1250,1600,1950,2250,2500,2900,3220,3420,3700,3900]
xl=periodic(YS,[312,318,196,176,300,186,150,166,262,214,240,220,150,160,300])      # west wall foot
xr=periodic(YS,[590,584,708,728,600,624,606,640,616,676,640,700,760,752,598])      # east wall foot
ww=periodic(YS,[92,96,70,74,96,104,112,104,96,100,96,90,40,70,92])                 # west wall width (deep where the gorge is deep)
we=periodic(YS,[90,92,84,80,92,96,92,96,96,92,96,96,70,80,92])
wc=periodic([0,450,800,1100,1500,1900,2300,2700,3100,3500,3800],[452,446,452,455,430,436,456,470,452,450,454])   # the wash's centre line
hw=periodic([0,450,800,1100,1500,1900,2300,2700,3100,3500,3800],[50,52,44,40,62,66,46,84,82,90,60])            # the wash's half width
