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

SHIPS.update({
 'JadePhantom': dict(
   pal='jade green, mint, pale ghostly white and a little gold (no pink, no magenta)',
   ind='Top-down game UI charge indicator, fully charged: a glowing jade-green ghost-fire orb of swirling ectoplasm with a white-hot core and thin mint lightning crackles inside it, held in a ring of dashed gold segments.',
   dormant='Make it unpowered and dark: the orb becomes a tiny dim dark-green ember, the gold ring segments dull dark bronze. Keep the exact same ring shape and size.',
   shot='A phantom spirit bolt flying straight UP: a glowing jade-green ghost orb with a white core at the top and two long wavy mint wisp tails trailing below it. Vertical, slim.',
   shot_anim='the ghost wisp tails wave and flicker, the orb pulses',
   impact='Hit impact burst: a white-mint flash with jade ghost-fire wisps curling outward and small green spirit sparks and gold flecks.',
   flash='A radial muzzle flash of light: white-hot core, jade and mint star rays and short wispy streaks.',
   ring='An expanding shockwave ring of jade-green ghost light with a mint inner glow and short dashed gold ticks, thin, empty centre.',
   trail='A tiny glowing jade-green ghost wisp particle with a white core.'),
 'Ligher': dict(
   pal='fire red, orange, yellow flame and dark steel (no pink)',
   ind='Top-down game UI charge indicator, fully charged: a small red steel lighter seen from the front with a tall roaring orange and yellow flame with a white-hot core rising from its top.',
   dormant='Make it unlit: remove the flame completely, only the red steel lighter with its closed dark top remains, no glow. Keep the exact same lighter shape, size and position.',
   shot='A fireball projectile flying straight UP: a teardrop of fire with a white-yellow hot core at the top and orange and red flame licking down into a short flickering tail. Vertical, slim.',
   shot_anim='the flame tail flickers and licks, the hot core pulses',
   impact='Hit impact burst: a white-yellow flash, an orange fireball bloom with red flame tongues and ember sparks flying outward.',
   flash='A radial muzzle flash of fire light: white-hot core, orange and yellow star rays and short ember streaks.',
   ring='An expanding shockwave ring of orange fire light with a yellow inner glow and small ember ticks, thin, empty centre.',
   trail='A tiny glowing orange ember spark particle with a yellow core.'),
 'Lightning': dict(
   pal='electric yellow, white, cyan and a little red',
   ind='Top-down game UI charge indicator, fully charged: a tesla coil seen from the front, a slim gold rod with four glowing cyan coil rings stacked along it and a crackling white-yellow electric star spark at its tip.',
   dormant='Make it unpowered: the coil rings dim dark navy, no spark at the tip, the rod dull bronze. Keep the exact same coil shape and size.',
   shot='A lightning bolt projectile flying straight UP: a jagged zigzag bolt of white-hot electricity with a yellow glow and cyan edges, a bright spark at its leading tip. Vertical, slim, fills the image height.',
   shot_anim='the lightning bolt flickers and re-forks, crackling',
   impact='Hit impact burst: a white-yellow flash with forked cyan and yellow lightning arcs branching outward and small electric sparks.',
   flash='A radial muzzle flash of light: white-hot core, yellow and cyan star rays and short zigzag electric streaks.',
   ring='An expanding shockwave ring of yellow electric light with a cyan inner glow and short zigzag ticks, thin, empty centre.',
   trail='A tiny glowing yellow electric zigzag spark particle, white core.'),
 'Paranoid': dict(
   pal='toxic green, cyan, white and a scarlet red iris (no pink)',
   ind='Top-down game UI charge indicator, fully charged: a wide open all-seeing eye, a white almond eye with a glowing cyan iris and a black slit pupil, thin scarlet veins, green armoured eyelids with short spikes along the top lid.',
   dormant='Make the eye shut: the green armoured eyelids fully closed into a thin dark line, no iris visible, no glow. Keep the exact same width and position.',
   shot='An eyeball projectile flying straight UP: a small glowing white eyeball with a cyan iris looking up, trailing two wavy green and scarlet nerve tendrils below it. Vertical, slim.',
   shot_anim='the eyeball pupil twitches and the nerve tendrils wriggle',
   impact='Hit impact burst: a white flash with a cyan iris-shaped ring burst, green toxic splatter droplets and cyan shards flying outward.',
   flash='A radial muzzle flash of light: white-hot core, cyan and toxic green star rays and short streaks.',
   ring='An expanding shockwave ring of cyan light shaped like an iris with a green inner glow and short lash ticks, thin, empty centre.',
   trail='A tiny glowing cyan and green toxic droplet particle.'),
})
for _k in ('JadePhantom', 'Ligher', 'Lightning', 'Paranoid'):
    SHIPS[_k].setdefault('impact_anim', '')

SHIPS.update({
 'Saboteur': dict(
   pal='violet purple, dark gunmetal steel, electric cyan and a scarlet red warning light (not pink)',
   ind='Top-down game UI charge indicator, fully charged: a round revolver-drum bomb dispenser seen from above, six round chambers around a glowing cyan crystal core, each chamber loaded with a glowing violet sticky bomb with a small red blinking light, gunmetal drum rim.',
   dormant='Make it unloaded and dark: the six chambers become empty dark holes, no bombs, no red lights, the core a dim dark crystal. Keep the exact same drum shape and size.',
   shot='A sticky time-bomb projectile flying straight UP: a compact violet spiked limpet mine with a blinking red light and a cyan glow, a short sparking fuse trail below it. Vertical, slim.',
   shot_anim='the red light blinks, the fuse sparks flicker and the bomb wobbles',
   impact='Hit impact burst: a white-hot detonation flash, a violet and scarlet red shock blast, gunmetal shrapnel and cyan electric circuit sparks flying outward.',
   flash='A radial muzzle flash of light: white-hot core, violet and cyan star rays and short red streaks.',
   ring='An expanding shockwave ring of violet light with a cyan inner glow and six short light ticks, thin, empty centre.',
   trail='A tiny glowing fuse spark particle, cyan and white with a red glint.'),
 'SolarFang': dict(
   pal='solar gold, blazing orange, white-hot yellow and a little sky blue',
   ind='Top-down game UI charge indicator, fully charged: a blazing sun disc with a white-hot core, ringed by eight sharp curved fang-shaped flame rays of gold and orange, a thin blue corona glint.',
   dormant='Make it cold and dark: the sun becomes a dim dark cinder disc, the fang rays dull dark bronze stubs with no glow. Keep the exact same shape and size.',
   shot='A solar fang projectile flying straight UP: a sharp curved white-hot crescent fang of sunfire pointing up, gold and orange flame trailing below in a short tail. Vertical, slim.',
   shot_anim='the sunfire fang shimmers and its flame tail flickers',
   impact='Hit impact burst: a white-gold solar flare flash, curved fang-shaped flame rays slashing outward, orange embers and gold sparks.',
   flash='A radial muzzle flash of sunlight: white-hot core, gold and orange star rays and short blue-tipped streaks.',
   ring='An expanding shockwave ring of gold sunlight with an orange inner glow and eight short fang-shaped ticks, thin, empty centre.',
   trail='A tiny glowing gold sun ember particle, white core.'),
 'UFO': dict(
   pal='violet purple, glowing cyan crystal, warm gold lights',
   ind='Top-down game UI charge indicator, fully charged: a round flying saucer seen from slightly above, violet hull rim with a ring of eight glowing gold lights, a big glowing cyan crystal dome in the centre, a soft cyan tractor-beam glow beneath.',
   dormant='Make it powered down: the gold rim lights all off and dark, the crystal dome dim dark blue, no beam glow. Keep the exact same saucer shape and size.',
   shot='A small flying saucer projectile flying straight UP: a tiny violet saucer with a cyan dome and gold lights at the top, a cone of cyan tractor-beam light trailing below it. Vertical, slim.',
   shot_anim='the saucer lights chase round its rim and the tractor beam shimmers',
   impact='Hit impact burst: a white-cyan flash with a cyan abduction-beam ring burst, violet hull fragments and gold light sparks flying outward.',
   flash='A radial muzzle flash of light: white-hot core, cyan and violet star rays and short gold streaks.',
   ring='An expanding shockwave ring of cyan light with a violet inner glow and eight small gold light dots, thin, empty centre.',
   trail='A tiny glowing cyan beam sparkle particle with a gold glint.'),
 'VoltViper': dict(
   pal='electric blue, cyan, white and a little gold',
   ind='Top-down game UI charge indicator, fully charged: a coiled electric viper seen from above, a spiral coil of glossy blue scales with crackling cyan lightning along its back, its head in the middle with glowing gold eyes and white fangs.',
   dormant='Make it unpowered: the snake scales dark navy, no lightning, the eyes dim. Keep the exact same coil shape and size.',
   shot='A lightning viper projectile striking straight UP: a slim snake made of cyan and white electricity, its fanged head with gold eyes at the top, its body a zigzag of crackling blue lightning trailing below. Vertical, slim, fills the image height.',
   shot_anim='the electric snake body writhes and crackles, the head stays fixed',
   impact='Hit impact burst: a white-cyan flash with two fang-shaped lightning arcs biting inward, blue electric crackles and gold sparks flying outward.',
   flash='A radial muzzle flash of light: white-hot core, cyan and blue star rays and short zigzag electric streaks.',
   ring='An expanding shockwave ring of cyan electric light with a blue inner glow and short zigzag ticks, thin, empty centre.',
   trail='A tiny glowing cyan electric scale spark particle, white core.'),
})
for _k in ('Saboteur', 'SolarFang', 'UFO', 'VoltViper'):
    SHIPS[_k].setdefault('impact_anim', '')
