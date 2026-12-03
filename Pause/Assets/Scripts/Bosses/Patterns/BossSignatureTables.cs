using UnityEngine;

// THE SIGNATURE BULLET PATTERNS: NINE per boss (five shapes, two GEOMETRIC waves and two FAST rhythm patterns), themed to its world and its body, IN ADDITION to the boss's own rotation (its
// lasers, vines, flames and waves all stay). Phase 1 unlocks the first two, phase 2 the next two, phase 3 the last
// (BossSignatureTuning); the fast patterns (BossRhythmPatterns: whirls, flip fans, stutter bursts, curtain sweeps, counted in
// sixteenths of the song) come one at phase 1 and one at phase 2, and BossSpecials prefers one on a drop / peak of the song. The shapes live here; the pace (AttackRate, phase rate, the live cap) in BossSignatureTuning; the maths
// in BossSignaturePatterns (the first nine stream kinds) and BossTrigPatterns (the trig library: golden-angle spirals,
// spirographs, Lissajous weaves, breathing rings, forks, mirrored claws, helices) and BossFormations3D (tilted hoops, globes,
// funnels, a knot and a cube turning in space). No two bosses share a set.
//
// GENERATED from the design tables the patterns were measured and previewed with (bp_tables.py -> bp_gen.py: every pattern's
// free run and live count were checked on the Python port of the runner before it was written here). Edit the numbers here
// freely: BossSignatureTest measures every one of them again.
//
// Art ids reuse the boss's own Resources/Bosses/<Key>_attackshots.png rows (the same flat 2D sprites its rotation uses), so a
// world's patterns wear its own material and cue colours. The 3D FORMATIONS (Ring3D, Globe, Vortex, Knot, Cube:
// BossFormations3D) are rigid bodies of those flat bullets turning in space, projected onto the play plane: the depth is in how
// the formation moves, and a shot on its near side is only drawn a little larger and in front (BossShotDepth).
//
// THE BEAT: with the boss song playing, every stream's volleys land on the song's grid (BossPatternRunner.StepBeats), `swell`
// more shots leave on each bar line (on every beat of a drop / peak), `barTurn` turns the shape bar by bar and `barFlip`
// reverses its spin each bar.
//
//   Void Archon          twin helix (Helix) | armillary rings (Ring3D) | orbital spirograph (Spiro) | void cube (Cube) | twin eight (Orbit)
//   Hoarfrost Leviathan  glacier breath (Pulse) | snow globe (Globe+Vortex) | frost fracture (Fork) | blizzard vortex (Tornado) | icicle maw (AccelFan+Hook)
//   Bloom Queen          sunflower spores (Phyllo) | vine knot (Knot) | thorn briar (Fork) | bloom rose (Rose) | acid pincers (Hook)
//   Cinder Drake         wing sweep (Hook) | fire tunnel (Vortex) | heat wave (WaveWall) | cinder wheel (Arms) | ember ram (AccelFan+Hook)
//   Iron Kraken          whirlpool torus (Ring3D) | ebb and flow (Pulse) | riptide braid (Braid) | tentacle lash (Lissa) | maelstrom (Spiro)
//   Tempest Engine       forked lightning (Fork) | plasma globe (Globe+Vortex) | tesla lissajous (Lissa) | storm eye (Halo) | ball lightning (Phyllo)
//   Dune-Eater           sand serpent (Sine) | scarab pincers (Hook) | sand funnel (Vortex) | sirocco spiral (Phyllo) | dune surge (WaveWall)
//
// THE GEOMETRIC WAVES (the sixth and seventh of each row, phase 2 and phase 3: BossGeometryPatterns): real maths in the boss's own
// style -- Fibonacci fans, factorial / doubling bursts, star polygons, Sierpinski rows, prime-gap fans, two-source interference,
// logarithmic spirals. Each kind is worn by two bosses with their own numbers; every one keeps the safe lane like any signature.
//
//   Void Archon          void star (Star {7/3}) | event ripples (Interfere, the two pods)
//   Hoarfrost Leviathan  ice fractal (Sierpinski, 8 rows) | frost hexagram (Star {6/2})
//   Bloom Queen          fibonacci bloom (FiboRing to 13) | seed multiplier (Factorial 1 2 6 24, capped 12)
//   Cinder Drake         magma doubling (Factorial 1 2 4 8 16) | prime slugs (PrimeRow, 6 primes)
//   Iron Kraken          tidal interference (Interfere, two arms) | nautilus (LogSpiral, 2 arms)
//   Tempest Engine       prime static (PrimeRow, 7 primes) | fractal lightning (Sierpinski, 16 rows)
//   Dune-Eater           dune nautilus (LogSpiral, 3 arms) | golden dunes (FiboRing to 8)
//
// THE FAST PATTERNS (the last two of each row; every stream fires on the sixteenth grid, `mask` = the sixteenths of the bar it
// plays, `crash` = the ring on a phrase line; speeds 4.3 u/s for the Archon to 5 u/s for the Dune-Eater: the first boss is no warm-up):
//
//   Void Archon          pulsar whirl (Whirl) | ion stutter (Stutter)
//   Hoarfrost Leviathan  hail stutter (Stutter) | whiteout sweep (Sweep)
//   Bloom Queen          pollen flurry (FlipFan) | thorn whirl (Whirl)
//   Cinder Drake         spark flurry (FlipFan) | backdraft sweep (Sweep)
//   Iron Kraken          sonar stutter (Stutter, a 3-3-2 tresillo) | undertow sweep (Sweep, mirrored)
//   Tempest Engine       strobe stutter (Stutter) | cyclone whirl (Whirl)
//   Dune-Eater           sandblast flurry (FlipFan) | haboob scissors (Sweep, mirrored)
public static class BossSignatureTables
{
    public const int Bosses = 7;
    public const int PerBoss = 9;
    public const int Geometric = 2;   // the two before the fast ones are the boss's geometric waves
    public const int Fast = 2;   // the last `Fast` of each boss are its rhythm patterns
    // the telegraph of every signature pattern (the lane it leaves free, the muzzle winding up): short, but never unread
    public const float Tell = .7f;
    // phase of the i-th pattern: two from the first bar, two more at phase 2, one at phase 3; the geometric waves at 2 and 3 (they
    // ramp the fight up); then the two fast ones (1, 2)
    public static readonly int[] Phases = { 1, 1, 2, 2, 3, 2, 3, 1, 2 };
    static PatternSlot[][] all;

    public static PatternSlot[] For(int world)
    {
        if (all == null) Build();
        return all[Mathf.Clamp(world, 0, Bosses - 1)];
    }

    static string[] E(params string[] names) => names;

    // `pose`: the tell drawing (0..2); `anim`: the many-frame pose when it is not the tell's (BossAnim.PoseFor; -1 = the tell's)
    static PatternSlot S(string name, int phase, int pose, int anim, params PatternStream[] streams)
        => PatternSlot.Named(name, phase, pose, anim, Tell, 1.3f, true, streams);

    // A FAST stream (the rhythm library): a volley a sixteenth (beats .5 under every boss's beatsScale .5; the timed fallback's
    // .15 s is a sixteenth of its nominal beat at the signature rate), straight shots, the boss's own art.
    static PatternStream R(StreamKind kind, string[] emitters, float speed, string mask = null)
    {
        return new PatternStream { kind = kind, emitters = emitters, duration = 4.2f, interval = .15f, beats = .5f, speed = speed, mask = BossRhythm.Mask(mask) };
    }

    static PatternStream With(PatternStream st, System.Action<PatternStream> set) { set(st); return st; }

    static void Build()
    {
        const BossShotStyle B = BossShotStyle.Bolt, H = BossShotStyle.Shard;
        all = new PatternSlot[Bosses][];
        // ---- Space: the Void Archon
        all[0] = new[]
        {
            // two strands at +-38 sin(2 pi t / 2) deg about straight down, one per pod arm: a double helix; a 3-shot rung on each bar line
            S("twin helix", 1, 2, -1,
                new PatternStream { kind = StreamKind.Helix, emitters = E("PodL", "PodR"), duration = 4f, interval = .18f, count = 1, angle = 38, period = 2f, speed = 3f, swell = 3, spread = 30, art = 1, style = B }),
            // hoops of 14 turning 80 deg/s about an axis leaned 58 deg, alternately leaned the other way (a gyroscope), widening .32 u/s as they come: the far side crawls, the near side sweeps
            S("armillary rings", 1, 1, -1,
                new PatternStream { kind = StreamKind.Ring3D, emitters = E("Core"), beats = 6, duration = 4.2f, interval = 1.6f, count = 14, orbitR = .35f, grow = .32f, spin = 80, tilt = 58, mirror = true, rotStep = 13, speed = 2.4f, swell = 2, barTurn = 10, art = 3, style = H }),
            // 3 arms turning 55 deg/s, every shot on an epicycle .45 u at .9 Hz (a trochoid); the spin reverses each bar
            S("orbital spirograph", 2, 1, -1,
                new PatternStream { kind = StreamKind.Spiro, emitters = E("Core"), duration = 4.2f, interval = .16f, count = 3, spin = 55, amp = .45f, hz = .9f, speed = 2.6f, barFlip = true, swell = 1, art = 3, style = H }),
            // a cube of 20 (corners + edge middles) tumbling on two axes (70 and 45 deg/s), growing as it comes down
            S("void cube", 2, 2, -1,
                new PatternStream { kind = StreamKind.Cube, emitters = E("Chin"), beats = 8, duration = 4.2f, interval = 2.2f, count = 20, orbitR = .5f, grow = .3f, spin = 70, tilt = 30, tiltRate = 45, speed = 2.2f, art = 2, style = H }),
            // 6 shots circle each pod on a figure-8 for 1.3 s, then fly out
            S("twin eight", 3, 2, -1,
                new PatternStream { kind = StreamKind.Orbit, emitters = E("PodL", "PodR"), duration = 4.6f, interval = 1.5f, count = 6, orbitR = 1.1f, hz = .42f, holdSeconds = 1.3f, speed = 3.4f, art = 2, style = H }),
            // GEOMETRIC: the star polygon {7/3} -- 7 points, every third joined -- 2 shards an edge, expanding as one star and turning 17 deg a volley
            S("void star", 2, 1, -1,
                new PatternStream { kind = StreamKind.Star, emitters = E("Core"), beats = 3, duration = 4.2f, interval = 1.1f, count = 7, petals = 3, burst = 2, rotStep = 17, speed = 2.5f, swell = 1, barTurn = 8, art = 3, style = H }),
            // GEOMETRIC: two sources -- a ring of 7 from each pod whose speeds ripple 1 + .35 cos(3 theta +- 40 deg k): their crests cross in a moire
            S("event ripples", 3, 2, -1,
                new PatternStream { kind = StreamKind.Interfere, emitters = E("PodL", "PodR"), beats = 3, duration = 4.2f, interval = 1.5f, count = 7, petals = 3, gain = .35f, rotStep = 40, speed = 2.6f, art = 2, style = H }),
            // FAST: 4 arms stepping 13 deg a sixteenth, fourteen sixteenths on and two off, turning back each bar; a ring of 6 on the phrase line
            S("pulsar whirl", 1, 1, -1,
                With(R(StreamKind.Whirl, E("Core"), 4.3f, "xxxxxxxxxxxxxx--"), st => { st.count = 4; st.rotStep = 13; st.barFlip = true; st.swell = 1; st.crash = 6; st.art = 3; st.style = H; })),
            // FAST: three triplet bursts a bar (xxx--xxx--xxx---) from alternating pods, each locked on where the ship was and opening 7 deg a hit
            S("ion stutter", 2, 2, -1,
                With(R(StreamKind.Stutter, E("PodL", "PodR"), 4.5f, "xxx--xxx--xxx---"), st => { st.alternate = true; st.count = 3; st.spread = 12; st.amp = 7; st.swell = 1; st.art = 1; st.style = B; })),
        };
        // ---- Frost: the Hoarfrost Leviathan
        all[1] = new[]
        {
            // a gapped ring out of the maw whose radius is v t + .55 sin(wt): it breathes; squashed .72 so it reads as a tilted ring
            S("glacier breath", 1, 0, -1,
                new PatternStream { kind = StreamKind.Pulse, emitters = E("Jaw"), beats = 2.6f, duration = 4f, interval = 1f, count = 30, gap = 62, spread = 38, rotStep = 70, speed = 2.5f, amp = .55f, hz = .55f, squash = .72f, swell = 2, art = 3, style = H }),
            // a Fibonacci sphere of 20 turning 60 deg/s about an axis leaned 25 deg, swelling .34 u/s (a wireframe globe whose meridians cross), shedding a corkscrew stream
            S("snow globe", 1, 2, -1,
                new PatternStream { kind = StreamKind.Globe, emitters = E("Crown"), beats = 8, duration = 4f, interval = 2.3f, count = 20, orbitR = .5f, grow = .34f, spin = 60, tilt = 25, speed = 2.3f, art = 3, style = H },
                new PatternStream { kind = StreamKind.Vortex, emitters = E("Crown"), start = .8f, duration = 3f, interval = .3f, count = 1, orbitR = .1f, grow = .4f, spin = 110, tilt = 76, rotStep = 40, speed = 3f, art = 1, style = B, persp = 5 }),
            // 3 shards that crack in two (+-22 deg) at .55 s and again (+-11 deg) at 1.1 s: a binary ice fracture
            S("frost fracture", 2, 0, -1,
                new PatternStream { kind = StreamKind.Fork, emitters = E("Jaw"), beats = 3, duration = 4f, interval = .8f, count = 3, spread = 70, amp = 12, speed = 3f, turnDeg = 44, turnSeconds = .55f, burst = 4, swell = 1, barTurn = 14, art = 1, style = B }),
            // 3 arms spinning 70 deg/s, each shot curving 38 deg/s for 1.6 s
            S("blizzard vortex", 2, 2, -1,
                new PatternStream { kind = StreamKind.Tornado, emitters = E("Crown"), duration = 4.2f, interval = .24f, count = 3, armDeg = 120, spin = 70, turnDeg = 38, turnSeconds = 1.6f, gain = 1.25f, speed = 2.6f, art = 3, style = H }),
            // an aimed fan that starts slow and speeds up x3.2, inside two claws that hook inward
            S("icicle maw", 3, 0, -1,
                new PatternStream { kind = StreamKind.AccelFan, emitters = E("Jaw"), duration = 4.4f, interval = 1.15f, count = 6, spread = 60, speed = 5.2f, gain = 3.2f, turnSeconds = 1.5f, art = 1, style = B },
                new PatternStream { kind = StreamKind.Hook, emitters = E("EyeL", "EyeR"), start = .55f, duration = 3.6f, interval = 1.15f, count = 2, angle = 42, spread = 18, speed = 2.6f, turnDeg = 52, turnSeconds = 1.3f, holdSeconds = .35f, art = 2, style = H }),
            // GEOMETRIC: Pascal's triangle mod 2, a row a beat (8 rows, C(r, j) odd), 7 deg between slots: a Sierpinski triangle of ice
            S("ice fractal", 2, 0, -1,
                new PatternStream { kind = StreamKind.Sierpinski, emitters = E("Jaw"), beats = 1, duration = 4.2f, interval = .45f, count = 3, amp = 7, speed = 2.9f, art = 1, style = B }),
            // GEOMETRIC: the star polygon {6/2} -- two triangles, a hexagram like a snow crystal -- turning 10 deg a volley, back each bar
            S("frost hexagram", 3, 2, -1,
                new PatternStream { kind = StreamKind.Star, emitters = E("Crown"), beats = 3, duration = 4.2f, interval = 1.2f, count = 6, petals = 2, burst = 2, rotStep = 10, barFlip = true, speed = 2.4f, art = 3, style = H }),
            // FAST: hail in threes and a two (xxx---xxx---xx--) out of the maw, each burst locked on the ship and opening 8 deg a hit
            S("hail stutter", 1, 0, -1,
                With(R(StreamKind.Stutter, E("Jaw"), 4.5f, "xxx---xxx---xx--"), st => { st.count = 3; st.spread = 16; st.amp = 8; st.art = 1; st.style = B; })),
            // FAST: a curtain of sleet wiping 6 deg a sixteenth from the ship's side across the lane and back; the safe lane is its gap
            S("whiteout sweep", 2, 2, -1,
                With(R(StreamKind.Sweep, E("Crown"), 4.4f), st => { st.count = 1; st.spread = 120; st.rotStep = 6; st.swell = 1; st.crash = 8; st.art = 3; st.style = H; })),
        };
        // ---- Verdant: the Bloom Queen
        all[2] = new[]
        {
            // golden-angle spiral: shot n leaves at n * 137.508 deg -- a sunflower head; 3 more seeds on each bar line
            S("sunflower spores", 1, 1, 4,
                new PatternStream { kind = StreamKind.Phyllo, emitters = E("Bulb"), duration = 4.2f, interval = .1f, count = 3, speed = 2.5f, swell = 3, barTurn = 20, art = 2, style = H }),
            // a stream riding a trefoil knot (sin u + 2 sin 2u, cos u - 2 cos 2u, -sin 3u) that turns 40 deg/s in space, projected down
            S("vine knot", 1, 0, 0,
                new PatternStream { kind = StreamKind.Knot, emitters = E("Stinger"), duration = 4.4f, interval = .16f, count = 1, orbitR = .55f, grow = .3f, hz = .45f, rotStep = 22, spin = 40, tilt = 20, speed = 2.6f, swell = 1, art = 1, style = B, persp = 6 }),
            // 2 thorns that branch +-30 deg at .5 s and +-15 deg at 1 s: a growing briar
            S("thorn briar", 2, 0, 3,
                new PatternStream { kind = StreamKind.Fork, emitters = E("Stinger"), beats = 3, duration = 4f, interval = .7f, count = 2, spread = 50, amp = 15, speed = 3.1f, turnDeg = 60, turnSeconds = .5f, burst = 4, swell = 1, barTurn = 18, art = 1, style = B }),
            // rose curve with 5 petals: speed = v (.38 + .62 |cos(5 theta)|)
            S("bloom rose", 2, 1, 4,
                new PatternStream { kind = StreamKind.Rose, emitters = E("Bulb"), duration = 4.4f, interval = 1.4f, count = 30, petals = 5, gap = 58, spread = 30, rotStep = 12, speed = 3f, art = 2, style = H }),
            // mirror-symmetric: 3 globs a cannon splayed 25..61 deg outward that curve back in at 62 deg/s
            S("acid pincers", 3, 2, 5,
                new PatternStream { kind = StreamKind.Hook, emitters = E("CannonL", "CannonR"), duration = 4.2f, beats = 2, interval = .42f, count = 3, angle = 25, spread = 36, speed = 3f, turnDeg = 62, turnSeconds = 1.2f, holdSeconds = .3f, gain = 1.15f, swell = 1, barTurn = 12, art = 3, style = H }),
            // GEOMETRIC: fans of 1, 1, 2, 3, 5, 8, 13 spores over 120 deg, each ring a golden angle on: the Fibonacci numbers in bloom
            S("fibonacci bloom", 2, 1, 4,
                new PatternStream { kind = StreamKind.FiboRing, emitters = E("Bulb"), beats = 1.5f, duration = 4.2f, interval = .55f, count = 7, spread = 120, speed = 2.6f, barTurn = 10, art = 2, style = H }),
            // GEOMETRIC: aimed seed bursts of 1, 2, 6 then 24 capped at 12, 7 deg apart, from alternating cannons: n! seeds
            S("seed multiplier", 3, 2, 5,
                new PatternStream { kind = StreamKind.Factorial, emitters = E("CannonL", "CannonR"), alternate = true, beats = 2, duration = 4.2f, interval = .7f, count = 4, burst = 12, amp = 7, spread = 80, speed = 3f, art = 3, style = H }),
            // FAST: fans of 3 from alternating cannons, leaning 16 deg left then right, six sixteenths on and two off
            S("pollen flurry", 1, 2, 5,
                With(R(StreamKind.FlipFan, E("CannonL", "CannonR"), 4.5f, "xxxxxx--xxxxxx--"), st => { st.alternate = true; st.count = 3; st.spread = 30; st.angle = 16; st.swell = 1; st.barTurn = 8; st.art = 3; st.style = H; })),
            // FAST: 4 thorn arms stepping 17 deg a sixteenth off the stinger, turning back each bar; a ring of 8 on the phrase line
            S("thorn whirl", 2, 0, 3,
                With(R(StreamKind.Whirl, E("Stinger"), 4.5f), st => { st.count = 4; st.rotStep = -17; st.barFlip = true; st.swell = 2; st.crash = 8; st.art = 1; st.style = B; })),
        };
        // ---- Ember: the Cinder Drake
        all[3] = new[]
        {
            // mirror-symmetric wing beats: 3 flames a wing splayed outward, hooking in at 58 deg/s
            S("wing sweep", 1, 1, -1,
                new PatternStream { kind = StreamKind.Hook, emitters = E("CannonL", "CannonR"), duration = 4f, beats = 2, interval = .36f, count = 3, angle = 34, spread = 30, speed = 3.1f, turnDeg = 58, turnSeconds = 1.3f, holdSeconds = .28f, gain = 1.2f, swell = 1, art = 3, style = B }),
            // two strands wound on a cone that widens .45 u/s, turning 120 deg/s, seen almost down its axis: a corkscrew tunnel opening toward the ship
            S("fire tunnel", 1, 1, -1,
                new PatternStream { kind = StreamKind.Vortex, emitters = E("Furnace"), duration = 4f, interval = .12f, count = 2, orbitR = .12f, grow = .45f, spin = 120, tilt = 78, rotStep = 31, speed = 2.7f, swell = 1, art = 2, style = H, persp = 5 }),
            // a wall bobbing .38 sin(wt + 70 deg x): a travelling heat shimmer with a stepping gap
            S("heat wave", 2, 0, -1,
                new PatternStream { kind = StreamKind.WaveWall, emitters = E("Jaw"), duration = 4.4f, interval = 1.25f, pitch = .55f, gap = 1.8f, gapStep = 1f, amp = .38f, hz = .7f, spread = 70, speed = 2.9f, art = 3, style = B }),
            // 5 evenly spaced arms at 46 deg/s that wind back the way they came at 2.2 s
            S("cinder wheel", 2, 1, -1,
                new PatternStream { kind = StreamKind.Arms, emitters = E("Furnace"), duration = 4.4f, interval = .15f, count = 5, spin = 46, reverseAt = 2.2f, speed = 2.9f, art = 1, style = H }),
            // slag slugs that start slow and ram x3.5, under the wings' hooks
            S("ember ram", 3, 0, -1,
                new PatternStream { kind = StreamKind.AccelFan, emitters = E("Furnace"), duration = 4.4f, interval = 1.1f, count = 6, spread = 54, speed = 5.5f, gain = 3.5f, turnSeconds = 1.5f, art = 1, style = H },
                new PatternStream { kind = StreamKind.Hook, emitters = E("CannonL", "CannonR"), start = .55f, beats = 3, duration = 3.6f, interval = .7f, count = 2, angle = 40, spread = 20, speed = 2.9f, turnDeg = 56, turnSeconds = 1.3f, holdSeconds = .3f, art = 3, style = B }),
            // GEOMETRIC: aimed magma bursts doubling 1, 2, 4, 8, 16 (2^n, capped 16), 5 deg apart, out of the furnace
            S("magma doubling", 2, 1, -1,
                new PatternStream { kind = StreamKind.Factorial, emitters = E("Furnace"), beats = 1.5f, duration = 4.2f, interval = .6f, count = 5, petals = 2, burst = 16, amp = 5, spread = 90, speed = 3.1f, art = 1, style = H }),
            // GEOMETRIC: slug fans standing at 6 consecutive primes (2.5 deg a unit), the window sliding a prime a volley: the gaps are the prime gaps
            S("prime slugs", 3, 1, -1,
                new PatternStream { kind = StreamKind.PrimeRow, emitters = E("CannonL", "CannonR"), alternate = true, beats = 1, duration = 4.2f, interval = .5f, count = 6, burst = 1, amp = 2.5f, speed = 3.2f, art = 3, style = B }),
            // FAST: fans of 4 sparks out of the jaw, leaning 20 deg left then right, six sixteenths on and two off
            S("spark flurry", 1, 0, -1,
                With(R(StreamKind.FlipFan, E("Jaw"), 4.7f, "xxxxxx--xxxxxx--"), st => { st.count = 4; st.spread = 42; st.angle = 20; st.swell = 2; st.art = 3; st.style = B; })),
            // FAST: a double curtain of flame (12 deg apart) wiping 7 deg a sixteenth from the ship's side across the lane and back
            S("backdraft sweep", 2, 1, -1,
                With(R(StreamKind.Sweep, E("Furnace"), 4.6f), st => { st.count = 2; st.armDeg = 12; st.spread = 126; st.rotStep = 7; st.swell = 1; st.crash = 8; st.art = 1; st.style = H; })),
        };
        // ---- Tide: the Iron Kraken
        all[4] = new[]
        {
            // hoops of 14 turning 95 deg/s, leaned 64 deg, one behind the other and widening .36 u/s: a torus / whirlpool wall coming at the camera
            S("whirlpool torus", 1, 0, -1,
                new PatternStream { kind = StreamKind.Ring3D, emitters = E("Beak"), beats = 5, duration = 4.2f, interval = 1.2f, count = 14, orbitR = .3f, grow = .36f, spin = -95, tilt = 64, rotStep = 11, speed = 2.6f, swell = 2, barTurn = 12, art = 3, style = H }),
            // rings that surge out, are pulled back and surge again: r = v t + .7 sin(wt)
            S("ebb and flow", 1, 0, -1,
                new PatternStream { kind = StreamKind.Pulse, emitters = E("Beak"), beats = 2.6f, duration = 4.2f, interval = .7f, count = 30, gap = 56, spread = 42, rotStep = 75, speed = 2.9f, amp = .7f, hz = .6f, squash = .78f, swell = 2, barTurn = 6, art = 3, style = H }),
            // two anti-phase sine streams (+-.85 u) braided, from alternating arms
            S("riptide braid", 2, 1, -1,
                new PatternStream { kind = StreamKind.Braid, emitters = E("LeftA", "RightA"), alternate = true, duration = 4.4f, interval = .26f, count = 1, speed = 3.3f, amp = .85f, hz = .5f, spin = 6, art = 1, style = B }),
            // Lissajous 1:2 ribbons thrashing from alternating tentacles, the lash swinging side to side bar by bar
            S("tentacle lash", 2, 2, -1,
                new PatternStream { kind = StreamKind.Lissa, emitters = E("LeftB", "RightB"), alternate = true, duration = 4.2f, interval = .1f, count = 1, speed = 3.2f, amp = .8f, hz = .6f, petals = 2, gain = .45f, rotStep = 30, barTurn = 12, swell = 1, art = 2, style = H }),
            // 4 arms at 62 deg/s, shots looping on a .5 u epicycle at 1 Hz; reverses each bar
            S("maelstrom", 3, 0, -1,
                new PatternStream { kind = StreamKind.Spiro, emitters = E("Beak"), duration = 4.6f, interval = .11f, count = 5, spin = 62, amp = .5f, hz = 1f, speed = 3f, barFlip = true, swell = 1, art = 3, style = H }),
            // GEOMETRIC: two sources -- a ring of 8 off each front arm, rippling 1 + .3 cos(4 theta +- 30 deg k): waves from two stones crossing
            S("tidal interference", 2, 1, -1,
                new PatternStream { kind = StreamKind.Interfere, emitters = E("LeftA", "RightA"), beats = 3.5f, duration = 4.2f, interval = 1.5f, count = 8, petals = 4, gain = .3f, rotStep = 30, speed = 2.8f, art = 3, style = H }),
            // GEOMETRIC: 2 arms of 7 on the equiangular spiral r = e^(b theta) (outer / inner 2.2) sweeping 160 deg, turning 23 deg a volley: a nautilus shell
            S("nautilus", 3, 0, -1,
                new PatternStream { kind = StreamKind.LogSpiral, emitters = E("Beak"), beats = 2, duration = 4.2f, interval = .9f, count = 2, burst = 7, amp = 160, gain = 2.2f, rotStep = 23, barFlip = true, speed = 3f, art = 1, style = B }),
            // FAST: sonar pings on a 3-3-2 tresillo (x--x--x-), a fan of 3 at the ship each; a ring of 10 on the phrase line
            S("sonar stutter", 1, 0, -1,
                With(R(StreamKind.Stutter, E("Beak"), 4.8f, "x--x--x-x--x--x-"), st => { st.count = 3; st.spread = 20; st.swell = 2; st.crash = 10; st.art = 3; st.style = H; })),
            // FAST: two curtains, one from each arm, closing 6 deg a sixteenth like scissors, crossing and opening again
            S("undertow sweep", 2, 1, -1,
                With(R(StreamKind.Sweep, E("LeftA", "RightA"), 4.7f), st => { st.mirror = true; st.count = 1; st.spread = 110; st.rotStep = 6; st.swell = 1; st.art = 1; st.style = B; })),
        };
        // ---- Storm: the Tempest Engine
        all[5] = new[]
        {
            // bolts from alternating coils that fork +-25 deg at .42 s and +-12.5 deg at .84 s
            S("forked lightning", 1, 2, -1,
                new PatternStream { kind = StreamKind.Fork, emitters = E("CoilL", "CoilR"), beats = 2, alternate = true, duration = 4f, interval = .42f, count = 3, spread = 56, amp = 10, speed = 3.6f, turnDeg = 50, turnSeconds = .42f, burst = 4, swell = 1, barTurn = 16, art = 1, style = B }),
            // Fibonacci spheres of 22 turning 85 deg/s (the other way each bar) about a leaned axis, swelling .3 u/s out of the eye, shedding a corkscrew stream down their axis
            S("plasma globe", 1, 0, -1,
                new PatternStream { kind = StreamKind.Globe, emitters = E("Core"), beats = 8, duration = 4.2f, interval = 2.3f, count = 22, orbitR = .45f, grow = .3f, spin = 85, tilt = 35, barFlip = true, speed = 2.6f, art = 3, style = B },
                new PatternStream { kind = StreamKind.Vortex, emitters = E("Core"), start = .6f, duration = 3.4f, interval = .26f, count = 1, orbitR = .1f, grow = .5f, spin = 160, tilt = 76, rotStep = 34, speed = 3.4f, art = 1, style = B, persp = 5 }),
            // Lissajous 2:3 arcs off the rods: x = .6 sin(wt + phi), y = .36 sin(1.5 wt)
            S("tesla lissajous", 2, 1, -1,
                new PatternStream { kind = StreamKind.Lissa, emitters = E("Rods"), duration = 4.2f, interval = .15f, count = 2, spread = 30, speed = 3.4f, amp = .6f, hz = .9f, petals = 1.5f, gain = .6f, rotStep = 40, barTurn = 14, swell = 1, art = 3, style = B }),
            // rings of 34 with a 52 deg gap sweeping +-45 deg
            S("storm eye", 2, 0, -1,
                new PatternStream { kind = StreamKind.Halo, emitters = E("Core"), beats = 2.2f, duration = 4f, interval = .75f, count = 34, gap = 52, spread = 45, rotStep = 95, speed = 3f, art = 2, style = H }),
            // a dense golden-angle spiral out of the eye, 3 more on each bar line
            S("ball lightning", 3, 0, -1,
                new PatternStream { kind = StreamKind.Phyllo, emitters = E("Core"), duration = 4.6f, interval = .11f, count = 6, speed = 3.3f, swell = 3, barTurn = 25, art = 2, style = H }),
            // GEOMETRIC: arc-bolt fans at 7 consecutive primes (2 deg a unit), the window sliding two primes a volley, from alternating coils
            S("prime static", 2, 2, -1,
                new PatternStream { kind = StreamKind.PrimeRow, emitters = E("CoilL", "CoilR"), alternate = true, beats = 1, duration = 4.2f, interval = .45f, count = 7, burst = 2, amp = 2f, speed = 3.5f, art = 1, style = B }),
            // GEOMETRIC: Pascal's triangle mod 2 to 16 rows, a row every three sixteenths, 4.5 deg between slots: a Sierpinski bolt
            S("fractal lightning", 3, 0, -1,
                new PatternStream { kind = StreamKind.Sierpinski, emitters = E("Core"), beats = .75f, duration = 4.2f, interval = .36f, count = 4, amp = 4.5f, speed = 3.2f, barTurn = 10, art = 2, style = H }),
            // FAST: strobing bursts (xxxx----xx--xx--) from alternating coils, each locked on the ship and opening 9 deg a hit
            S("strobe stutter", 1, 2, -1,
                With(R(StreamKind.Stutter, E("CoilL", "CoilR"), 5f, "xxxx----xx--xx--"), st => { st.alternate = true; st.count = 3; st.spread = 14; st.amp = 9; st.swell = 1; st.art = 1; st.style = B; })),
            // FAST: 5 arms stepping 19 deg a sixteenth out of the eye, turning back each bar; a ring of 10 on the phrase line
            S("cyclone whirl", 2, 0, -1,
                With(R(StreamKind.Whirl, E("Core"), 4.8f), st => { st.count = 5; st.rotStep = 19; st.barFlip = true; st.swell = 2; st.crash = 10; st.art = 2; st.style = H; })),
        };
        // ---- Desert: the Dune-Eater
        all[6] = new[]
        {
            // a stream slithering .85 sin(wt), swept 8 deg/s
            S("sand serpent", 1, 0, -1,
                new PatternStream { kind = StreamKind.Sine, emitters = E("Maw"), duration = 4.4f, interval = .26f, count = 2, spread = 26, speed = 3f, amp = .85f, hz = .42f, spin = 8, art = 1, style = H }),
            // two mirrored claws of 3 scarabs splayed 30..64 deg that snap shut at 66 deg/s
            S("scarab pincers", 1, 0, -1,
                new PatternStream { kind = StreamKind.Hook, emitters = E("Maw"), beats = 2, duration = 4f, interval = .36f, count = 4, angle = 30, spread = 34, speed = 3.3f, turnDeg = 66, turnSeconds = 1.15f, holdSeconds = .25f, gain = 1.2f, swell = 1, barTurn = 12, art = 3, style = H }),
            // three strands on a cone widening .5 u/s, turning 140 deg/s: a dust funnel that opens toward the ship
            S("sand funnel", 2, 0, -1,
                new PatternStream { kind = StreamKind.Vortex, emitters = E("Maw"), duration = 4.2f, interval = .11f, count = 3, orbitR = .1f, grow = .5f, spin = -140, tilt = 74, rotStep = 27, speed = 3f, swell = 1, art = 2, style = B, persp = 5 }),
            // golden-angle sand spray off the sail lens, turned 30 deg a bar
            S("sirocco spiral", 2, 2, -1,
                new PatternStream { kind = StreamKind.Phyllo, emitters = E("Lens"), duration = 4.4f, interval = .11f, count = 6, speed = 3.2f, swell = 2, barTurn = 30, art = 2, style = B }),
            // dune walls bobbing in a travelling sine with a stepping gap
            S("dune surge", 3, 1, -1,
                new PatternStream { kind = StreamKind.WaveWall, emitters = E("Boom"), duration = 4.4f, interval = 1.15f, pitch = .55f, gap = 1.7f, gapStep = 1.1f, amp = .42f, hz = .75f, spread = 65, speed = 3.2f, art = 2, style = H }),
            // GEOMETRIC: 3 arms of 6 on the equiangular spiral (outer / inner 2) sweeping 120 deg, winding the other way every volley
            S("dune nautilus", 2, 0, -1,
                new PatternStream { kind = StreamKind.LogSpiral, emitters = E("Maw"), beats = 2.5f, duration = 4.2f, interval = 1f, count = 3, burst = 6, amp = 120, gain = 2f, rotStep = -31, mirror = true, speed = 3.1f, art = 2, style = B }),
            // GEOMETRIC: sand fans of 1, 1, 2, 3, 5, 8 over 90 deg off the sail lens, each a golden angle on
            S("golden dunes", 3, 2, -1,
                new PatternStream { kind = StreamKind.FiboRing, emitters = E("Lens"), beats = 1.5f, duration = 4.2f, interval = .5f, count = 6, spread = 90, speed = 3.2f, art = 1, style = H }),
            // FAST: fans of 5 out of the maw, leaning 18 deg left then right, seven sixteenths on and one off, swung 10 deg a bar
            S("sandblast flurry", 1, 0, -1,
                With(R(StreamKind.FlipFan, E("Maw"), 5f, "xxxxxxx-xxxxxxx-"), st => { st.count = 5; st.spread = 56; st.angle = 18; st.swell = 2; st.barTurn = 10; st.art = 1; st.style = H; })),
            // FAST: two curtains out of the maw closing 8 deg a sixteenth like jaws, crossing and opening again; a ring of 10 on the phrase line
            S("haboob scissors", 2, 0, -1,
                With(R(StreamKind.Sweep, E("Maw"), 5f), st => { st.mirror = true; st.count = 1; st.spread = 130; st.rotStep = 8; st.swell = 2; st.crash = 10; st.art = 2; st.style = B; })),
        };
    }
}
