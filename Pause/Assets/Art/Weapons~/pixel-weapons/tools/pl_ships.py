"""PixelLab prompts per ship (candidate B: PixelLab-drawn elements assembled by script)."""
COMMON = (' Crisp pixel art for a neon 2D space shooter, glowing light, white-hot core, hard stepped glow bands, no thick dark outline, '
          'no pink, no magenta, no green. Centered. Transparent background.')

SHIPS = {
 'NeonComet': dict(
   pal='scarlet crimson red (not pink), electric cyan and white',
   ind='Top-down game UI charge indicator, fully charged: a round ring track glowing bright crimson red all the way round, a bright cyan comet with a short tail on the ring at the top, and in the centre a glowing four-point cyan-white star. Dark navy only inside the ring.',
   dormant='Make it unpowered and dark: the ring becomes a dim dark navy-and-maroon track with no glow, the centre star a dim small grey-blue star, and remove the comet. Keep the exact same shape and size.',
   ready='the crimson ring pulses brighter and its glow swells outward, the centre star flares, then it settles back',
   shot='A comet projectile flying straight UP: a white-hot four-point cyan star head at the top and a long tapering crimson red and cyan tail trailing downward, with a few sparkle pixels. Vertical, slim, fills the image height.',
   shot_anim='the comet tail flickers and the star head glints, sparks trail off',
   impact='Hit impact burst: a sharp white-hot four-point cyan star flash with crimson red flare rays, crimson ember debris and cyan glass shards flying outward in all directions.',
   impact_anim='the burst flashes, expands outward, breaks into crimson and cyan sparks and fades away to nothing',
   flash='A radial muzzle flash of light: white-hot core, cyan four-point star rays and short crimson streaks.',
   ring='An expanding shockwave ring of cyan light with a crimson inner glow and four short light ticks, thin, empty centre.',
   trail='A tiny glowing sparkle particle, cyan and white with a crimson glint.'),
 'Ninja': dict(
   pal='steel indigo blue, ice blue and glowing cyan',
   ind='Top-down game UI charge indicator, fully charged: a four-bladed ninja shuriken seen from above, four long diamond-shaped steel-indigo blades with glowing cyan edges round a square silver hub with a white-hot cyan core. 4-fold symmetric.',
   dormant='Make it unpowered and dark: the blades become dim dark navy steel with no glow, the hub core dark and unlit. Keep the exact same shape and size.',
   ready='the shuriken blade edges pulse brighter cyan and a faint cyan motion ring glows around it, then settles',
   shot='A spinning ninja throwing star seen from above: four sharp steel-indigo blades with glowing cyan edges and a white-hot cyan hub, a faint circular cyan motion glow. 4-fold symmetric.',
   shot_anim='the shuriken spins, glints running along the blade edges',
   impact='Slash hit impact: two crossed razor-thin white and cyan slash lines forming an X, a white-hot flash in the middle, steel-blue light burst and small steel blade shards and cyan sparks flying outward.',
   impact_anim='the slash X flashes, the light burst expands, steel shards fly outward and everything fades away to nothing',
   flash='A radial muzzle flash of light: white-hot core, ice-blue and cyan four-point star rays and short steel-blue streaks.',
   ring='An expanding shockwave ring of cyan and ice-blue light with four short slash ticks, thin, empty centre.',
   trail='A tiny glowing cyan slash mark particle, ice blue and white.'),
 'Turtle': dict(
   pal='bronze, brass gold and glowing cyan',
   ind='Top-down game UI charge indicator, fully charged: a hexagonal turtle-shell frame with seven glossy bronze-gold hexagon plates (six around one centre), the centre plate a glowing cyan energy core, a lit gold rim.',
   dormant='Make it unpowered and empty: the seven hexagon sockets become empty dark navy holes with dim bronze frame edges, no plates, no cyan glow. Keep the exact same frame shape and size.',
   ready='the gold rim glow breathes brighter and the cyan core pulses, then settles',
   shot='A spinning armoured shell disc seen from above: a compact round bronze disc made of hexagon plates with a glowing cyan core and a thin gold rim light.',
   shot_anim='the shell disc spins, a highlight glint slides round the rim, the cyan core flickers',
   impact='Hit impact burst: a white-cyan core flash and a burst of golden bronze hexagonal shell plates and brass shards flying outward with cyan energy sparks.',
   impact_anim='the burst flashes, bronze hex plates and shards fly outward tumbling and everything fades away to nothing',
   flash='A radial muzzle flash of light: white-hot core, gold and cyan star rays and short bronze streaks.',
   ring='An expanding shockwave ring of cyan light with a gold inner glow and six short light ticks, hexagonal, thin, empty centre.',
   trail='A tiny glowing particle: a small bronze hexagon flake with a cyan glint.'),
}

SHIPS.update({
 'CrimsonHalo': dict(
   pal='scarlet crimson red (not pink), polished gold and a cyan glow',
   ind='Top-down game UI charge indicator, fully charged: a capacitor halo, a ring of eight curved crimson red energy segments with gold caps around a glowing red-and-gold crystal lens core, cyan sparks at the segment joints.',
   dormant='Make it unpowered and dark: the ring segments become dim dark maroon and navy, the gold caps dull bronze, the lens core dark. Keep the exact same shape and size.',
   shot='A rail slug projectile flying straight UP: a slim glowing crimson and white energy dart with two gold halo rings around it and a short crimson trail below. Vertical, slim.',
   shot_anim='the gold halo rings slide along the dart and glint, the crimson trail flickers',
   impact='Hit impact burst: a white-hot flash ringed by a shattering gold halo, crimson energy rays and small gold ring fragments and red sparks flying outward.',
   flash='A radial muzzle flash of light: white-hot core, crimson and gold star rays and short streaks.',
   ring='An expanding shockwave ring of gold light with a crimson inner glow and eight short light ticks, thin, empty centre.',
   trail='A tiny glowing gold ring particle with a crimson glint.'),
 'Dove': dict(
   pal='white and silver feathers, teal, warm gold, a little cyan',
   ind='Top-down game UI charge indicator, fully charged: a fan of seven glowing white-and-silver feathers spread in a half circle above a small golden halo ring, teal glow at the feather quills, gold light at the centre.',
   dormant='Make it unpowered: the feathers become dim grey-blue and dark, the halo dull, no glow. Keep the exact same shape and size.',
   shot='A feather dart projectile flying straight UP: one sleek glowing white feather with a gold quill tip at the top, teal light along its vane, a few sparkle pixels. Vertical, slim.',
   shot_anim='the feather vane ripples and glints, sparkles trail off',
   impact='Hit impact burst: a soft white-gold flash with a burst of small white feathers and gold light shards scattering outward, teal sparkles.',
   flash='A radial muzzle flash of light: white-hot core, gold and teal star rays and short soft streaks.',
   ring='An expanding shockwave ring of warm gold light with a teal inner glow and small feather-shaped ticks, thin, empty centre.',
   trail='A tiny glowing white feather fluff particle with a gold glint.'),
 'GoldWarden': dict(
   pal='gold, amber, dark navy armour and a cyan glow',
   ind='Top-down game UI charge indicator, fully charged: a navy armoured missile rack seen from above with four gold missiles standing side by side in a row, amber warning lights lit on the rack, cyan glow at the missile tips.',
   dormant='Make it unpowered and empty: remove the four missiles so only the empty navy rack with dark unlit slots remains, no lights. Keep the exact same rack shape and size.',
   shot='A gold homing missile flying straight UP: a slim gold missile with a navy nose band, small fins and a bright amber-and-white exhaust flame below it. Vertical, slim.',
   shot_anim='the exhaust flame flickers and the gold body glints',
   impact='Hit impact burst: a white-hot flash, an amber fireball and gold shrapnel fragments flying outward with orange sparks.',
   flash='A radial muzzle flash of light: white-hot core, amber and gold star rays and short streaks.',
   ring='An expanding shockwave ring of amber light with a gold inner glow and four short light ticks, thin, empty centre.',
   trail='A tiny glowing amber exhaust puff particle with a gold spark.'),
 'IonLancer': dict(
   pal='royal blue, ice white and electric cyan',
   ind='Top-down game UI charge indicator, fully charged: a three-pronged focusing lens array seen from above, three blue metal prongs converging on a glowing white-cyan lens orb at the centre, cyan ion beams running down each prong into the orb.',
   dormant='Make it unpowered and dark: the prongs dark navy steel, no beams, the lens orb dim grey-blue. Keep the exact same shape and size.',
   shot='An ion lance projectile flying straight UP: a long thin white-hot cyan beam bolt with a pointed bright tip and electric blue crackle along its length. Vertical, slim, fills the image height.',
   shot_anim='the ion lance crackles, electric blue arcs flicker along the beam',
   impact='Hit impact burst: a white-cyan flash with blue electric arcs and shards of ice-blue light radiating outward, small cyan sparks.',
   flash='A radial muzzle flash of light: white-hot core, cyan and blue star rays and short electric streaks.',
   ring='An expanding shockwave ring of cyan light with a blue inner glow and three short light ticks, thin, empty centre.',
   trail='A tiny glowing cyan ion spark particle, white core.'),
})
for _k in ('CrimsonHalo', 'Dove', 'GoldWarden', 'IonLancer'):
    SHIPS[_k].setdefault('impact_anim', '')
