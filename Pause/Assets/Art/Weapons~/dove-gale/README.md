Dove GALE WINGS attack art (2026-11), in the neon pixel style of the redrawn ultimates. PixelLab drawings (generate-image-v2
with the Dove's own weapon drawing pixel-weapons/Dove/ind_full_9 as the style reference, then animate-with-text-v3 for the
looping gust piece and the turned shot), assembled by script into three Resources/Weapons/Powers2 strips (16 cells of 256:
0-7 loop, 8-15 burst):

  Dove_attack.png       loop: the pair of gust wings (dock / home preview) | burst: a turned shot crashing (the Dove's own
                        weapon impact at 3x with feathers thrown clear)
  Dove_attack_gust.png  loop: one feathered gust piece (2x, a teal echo layer trailing it, two feathers drifting off);
                        the flight lays 8 along the gust front (ShipAttackRunner.GustPiece) | burst: the piece breaking
                        into drifting feathers when the gust is spent
  Dove_attack_shot.png  loop: a turned shot flying home (3x, nose up; the flight turns it to its heading) | burst: the
                        deflect whirl where the gust caught it

  gen1.py / gen2.py     the PixelLab calls (key from Pause/.env, never printed; helper swlib from the weapon-strip job)
  raw/                  the drawings the strips are built from (segA_f1-8 piece loop, shotA_f0-7 shot loop, deflect_*)
  build.py              python3 build.py raw ../pixel-weapons/Dove <out>   -> the three strips
  sim.py                python3 sim.py <strip dir> preview.gif   -> the attack as the flight draws it over four worlds
