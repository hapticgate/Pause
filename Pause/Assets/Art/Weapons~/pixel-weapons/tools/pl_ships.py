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
