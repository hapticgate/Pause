# Space skies: the story (restyle 2026-11-30)

The user asked for this restyle on 2026-11-30: "lets make all our backdrops seem it came from the same artist". The four Space skies are
repainted by the hand of the backdrop anchors (Frost v2 Port Halvard and Ember v2 Forge City): the same texel scale, hard-edged clusters,
short stepped ramps, dithered transitions and muted dark values. Space keeps its own palette (deep indigo, blue, teal and a muted
violet-magenta). The composition is NOT new. Each sky keeps the nebula its story site (SpaceSites.cs) was laid out on, so every site still
floats over the part of the cloud it was placed on.

## The system

All four skies are one star system, Pause's Space world: the reach between the inhabited worlds, a frontier that is worked but mostly
empty. The mood is the same as the planets: quiet and half-abandoned, with small life that still goes on. A salvage crew, a gas harvester,
a lone navy picket and an observatory each work a different stretch of the same dark. No sky has a sun, a planet or a galaxy painted into
it. Those are live pieces (SpaceSun, the planet tiers and the galaxies layer) that drift over the tile, so the tile only paints what is
very far away: dust, gas and stars.

| Sky | Part of the system | What lies in it (the nebula) | Who is there (SpaceSites.cs) |
| --- | --- | --- | --- |
| sky_01 | **The Salvage Line**: the old freight lane along the dust river | A diagonal river of indigo and blue dust with a muted violet heart, edged by black dust lanes. Its left bank is a calm dark shore. | A broken freighter on the dark left bank, the salvage tug tethered to it, a tow of recovered containers, and amber warning buoys |
| sky_02 | **The Nebula Harvest**: the gas wall at the system's edge | A tall violet-magenta cloud wall down the left side, cut by a curved dark dust trench, against a black void with a loose star cluster on the right | A gas rig on its captured asteroid with its scoop in the wall, ore barges under it, and a relay mast on a split rock |
| sky_03 | **The Picket at the Rift**: the cold border | A cool blue-teal band crossing the sky, split by a dark winding rift lane, with broad clear dark zones | A navy picket inside the rift's bend (upper right), sensor buoys along both rift edges, and a crashed fighter on the far (left) bank |
| sky_04 | **The Maelstrom Observatory**: the whirlpool | A broken violet spiral of dust arcs around a near-black eye | An observatory asteroid on the whirlpool's outer rim (left), its habitat truss tethered above, and a relay mast further down the rim |

## How it is painted (the hand)

- **Gas and dust** are drawn as hard-edged clusters in short ramps of three to five tones, like the anchors' ice plates and lava-rock
  ground. Where two tones meet, the edge is stepped or broken by an ordered dither. There are no airbrushed gradients and no glow.
- **Dust lanes** are near-black, ragged, irregular bands with frayed edges. They are not smooth tubes and never drawn with geometric
  regularity.
- **Stars** are crisp points: one texel, a 2 x 2 for the brighter, a 1-texel plus (its arms a dimmer tone of the same tint) for the
  brightest. There are no long crosses, halos or lens flares; the twinkle atlas does the live sparkle.
- **The bright field is the old tiles' own** (2026-12-01, the user: "why did we remove so many stars from the space levels"). The
  restyle's finish (the palette quantize, the value-matched mute, the halo removal and the .55 caps) had cut the bright stars (local
  peaks of value over .6) from 709 / 155 / 163 / 703 to 54 / 11 / 60 / 185. Every one of the old tile's bright stars is stamped back at
  its own position, its old peak brightness and its hue, snapped to the palette's star ramp (cool whites and pale blue, amber, violet
  and cyan tints); the count lands at the old one (sky.py `restore_stars`, SpaceSkyArtTest holds >= 80 %).
- **The voids** are not flat fills (polish, 2026-12-01). Faint dust veils drift through them, one or two dark tones either side of the
  void's own colour, stepped and broken by the ordered dither. Very dim distant stars (value <= .20) sit there as single texels. The
  voids keep the same mean darkness, and none of this reaches the outer 15 % or a site disc (sky.py `roughen`).
- **Light** falls from the upper left: each cloud's upper-left rim takes the lightest tone of its ramp.
- **Values** stay dark under the gameplay guards (HSV value p90 <= .35, mean luminance <= .13). The violet stays muted, never the
  enemy-shot pink.

## Placement table (what is sited over the tiles)

Coordinates are tile pixels (896 x 1792, y down; SpaceSites gives them in 448 x 896 sky px, which is half). The keep-out radius
(KeepOutShare 1.25 x half the drawn size) is where drifting bodies stay out; the calm disc (half the drawn size + 6) is what the sky art
keeps calm. As a run starts, the whole tile may turn by half (SpaceSkySelection.HalfTurn), so each site
can appear at its mirrored spot. The rules below hold for both orientations.

| Sky | Site part | Centre (x, y) | Drawn size | Keep-out radius | Calm disc | Hangs |
| --- | --- | --- | --- | ---: | ---: | --- |
| sky_01 | freighter | 50, 910 | 300 x 274 | 188 | 156 | free |
| sky_01 | tug | 140, 1150 | 76 x 82 | 51 | 47 | tethered |
| sky_01 | containers | 84, 1300 | 156 x 132 | 98 | 84 | tethered |
| sky_01 | buoy (collection) | 36, 1424 | 44 x 56 | 35 | 34 | tethered |
| sky_01 | buoy | 164, 660 | 30 x 44 | 28 | 28 | free |
| sky_01 | buoy | 168, 1540 | 30 x 44 | 28 | 28 | free |
| sky_01 | buoy | 160, 1720 | 30 x 46 | 29 | 29 | free |
| sky_02 | gas rig | 64, 880 | 300 x 276 | 188 | 156 | free |
| sky_02 | barges | 84, 1150 | 144 x 116 | 90 | 78 | tethered |
| sky_02 | mast | 88, 1424 | 80 x 168 | 105 | 90 | tethered |
| sky_03 | picket | 864, 420 | 280 x 240 | 175 | 146 | free |
| sky_03 | buoy | 80, 300 | 30 x 46 | 29 | 29 | free |
| sky_03 | buoy | 144, 464 | 30 x 46 | 29 | 29 | free |
| sky_03 | buoy | 792, 720 | 30 x 46 | 29 | 29 | free |
| sky_03 | buoy | 804, 940 | 30 x 46 | 29 | 29 | free |
| sky_03 | crashed fighter | 68, 940 | 148 x 150 | 94 | 81 | free |
| sky_04 | observatory | 56, 690 | 236 x 294 | 184 | 153 | free |
| sky_04 | habitat truss | 52, 450 | 132 x 200 | 125 | 106 | tethered |
| sky_04 | mast | 84, 1440 | 76 x 140 | 88 | 76 | free |

Other live pieces over every sky:

- **The sun** (SpaceSun.cs) is picked per run. It sits at the left or right screen edge, never over the lane.
- **Planets, moons, stations, planetoids and docks** (the SpaceDirector tiers) drift anywhere and draw over the sky.
- **Galaxies, wisps, stars and twinkles** are their own Sky-role layers and also draw over the sky.

The tile paints nothing that competes with these pieces:

1. **No landmark in the sky art.** There is no planet-like disc, galaxy spiral core, bright star cluster or sun-like glow anywhere. The
   brightest cloud tones stay small, and the stars stay points.
2. **The outer 15 % of the width on both sides is the sun's and the sites' ground.** Clouds there stay in the lower half of their ramp:
   no bright rim or knot. The sun's side is picked per run (SpaceSunPick.SideFor) and is shared by all four skies, so the band holds on
   both sides; it caps only the cloud, never the stars, which come back across the whole open sky. Wherever a site sits, the nebula behind it is the calm
   shoulder its story needs: the freighter's dark bank, the rig's wall edge, the rift's bank and the rim.
3. **Inside each calm disc** the art is calm. It holds the dark or mid tone of the local cloud, with no bright star (value > .6)
   and no dust-lane edge running through the part's centre. The lamps of a part must read against the cloud, not against a star.
4. **The lane (20 to 80 % of the width)** keeps lower contrast than the edges and has no speckle field brighter than the star points.

## The loop (wrap)

The sky layer is drawn wrap-blended (BackdropSkyWrap, SkyWrapBlend = .1). Each copy shows the first 90 % of the art, and the shader
cross-fades the last 10 % (179 rows) into the first rows. The repainted tiles are built so that this cross-fade is an identity:
rows 0 to 178 are copies of rows 1613 to 1791, so the art loops with a period of exactly 1613 rows. Row 1791 flows into row 179 as
painted, and the blend mixes identical pixels, so there is no ghosting and no seam. The loop is painted in two overlapping sections. The
second section is painted with the first section's finished bands pasted in at both ends, and the bands are joined along
minimum-difference seams (sky.py).
