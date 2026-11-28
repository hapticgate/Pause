using UnityEngine;

// THE SIGNATURE BULLET PATTERNS: FIVE per boss, themed to its world and its body, IN ADDITION to the boss's own rotation (its
// lasers, vines, flames and waves all stay). Phase 1 unlocks the first two, phase 2 the next two, phase 3 the last
// (BossSignatureTuning). The shapes live here; the pace (AttackRate, phase rate, the live cap) in BossSignatureTuning; the maths
// in BossSignaturePatterns (the first nine stream kinds) and BossTrigPatterns (the trig library: golden-angle spirals,
// spirographs, Lissajous weaves, breathing rings, forks, mirrored claws, helices). No two bosses share a set.
//
// GENERATED from the design tables the patterns were measured and previewed with (bp_tables.py -> bp_gen.py: every pattern's
// free run and live count were checked on the Python port of the runner before it was written here). Edit the numbers here
// freely: BossSignatureTest measures every one of them again.
//
// Art ids reuse the boss's own Resources/Bosses/<Key>_attackshots.png rows (the same sprites its rotation uses), so a world's
// patterns wear its own material and cue colours. `depth` is drawing only (BossShotDepth): the shots swing toward and away from
// the camera, so a ring reads as tilted and a spiral as a corkscrew; the path and the hitbox stay on the 2D plane.
//
// THE BEAT: with the boss song playing, every stream's volleys land on the song's grid (BossPatternRunner.StepBeats), `swell`
// more shots leave on each bar line (on every beat of a drop / peak), `barTurn` turns the shape bar by bar and `barFlip`
// reverses its spin each bar.
//
//   Void Archon          twin helix (Helix) | pulsar bloom (Rose) | orbital spirograph (Spiro) | lissajous gate (Lissa) | twin eight (Orbit)
//   Hoarfrost Leviathan  glacier breath (Pulse) | glacier halo (Halo) | frost fracture (Fork) | blizzard vortex (Tornado) | icicle maw (AccelFan+Hook)
//   Bloom Queen          sunflower spores (Phyllo) | vine weave (Sine) | thorn briar (Fork) | bloom rose (Rose) | acid pincers (Hook)
//   Cinder Drake         wing sweep (Hook) | fire whirl (Tornado) | heat wave (WaveWall) | cinder wheel (Arms) | ember ram (AccelFan+Hook)
//   Iron Kraken          tidal swell (WaveWall) | ebb and flow (Pulse) | riptide braid (Braid) | tentacle lash (Lissa) | maelstrom (Spiro)
//   Tempest Engine       forked lightning (Fork) | cyclone (Tornado) | tesla lissajous (Lissa) | storm eye (Halo) | ball lightning (Phyllo)
//   Dune-Eater           sand serpent (Sine) | scarab pincers (Hook) | dust devil (Tornado) | sirocco spiral (Phyllo) | dune surge (WaveWall)
public static class BossSignatureTables
{
    public const int Bosses = 7;
    public const int PerBoss = 5;
    // the telegraph of every signature pattern (the lane it leaves free, the muzzle winding up): short, but never unread
    public const float Tell = .7f;
    // phase of the i-th pattern: two from the first bar, two more at phase 2, the last at phase 3
    public static readonly int[] Phases = { 1, 1, 2, 2, 3 };
    static PatternSlot[][] all;

    public static PatternSlot[] For(int world)
    {
        if (all == null) Build();
        return all[Mathf.Clamp(world, 0, Bosses - 1)];
    }

    static string[] E(params string[] names) => names;

    // `pose`: the tell drawing (0..2); `anim`: the many-frame pose when it is not the tell's (BossAnim.PoseFor; -1 = the tell's)
    static PatternSlot S(string name, int phase, int pose, int anim, params PatternStream[] streams)
    {
        return new PatternSlot { name = name, pattern = new BossPattern { name = name, streams = streams }, minPhase = phase, pose = pose, anim = anim, tell = Tell, cooldown = 1.3f, fireFrame = true };
    }

    static void Build()
    {
        const BossShotStyle B = BossShotStyle.Bolt, H = BossShotStyle.Shard;
        all = new PatternSlot[Bosses][];
        // ---- Space: the Void Archon
        all[0] = new[]
        {
            // two strands at +-38 sin(2 pi t / 2) deg about straight down, one per pod arm: a double helix; a 3-shot rung on each bar line
            S("twin helix", 1, 2, -1,
                new PatternStream { kind = StreamKind.Helix, emitters = E("PodL", "PodR"), duration = 4f, interval = .18f, count = 1, angle = 38, period = 2f, speed = 3f, swell = 3, spread = 30, depth = .8f, depthHz = .9f, art = 1, style = B }),
            // rose curve: speed = v (.38 + .62 |cos(3 theta)|), turned 18 deg a burst
            S("pulsar bloom", 1, 1, -1,
                new PatternStream { kind = StreamKind.Rose, emitters = E("Core"), duration = 4.4f, interval = 1.45f, count = 26, petals = 3, gap = 58, spread = 30, rotStep = 18, speed = 3.4f, art = 4, style = H }),
            // 3 arms turning 55 deg/s, every shot on an epicycle .45 u at .9 Hz (a trochoid); the spin reverses each bar
            S("orbital spirograph", 2, 1, -1,
                new PatternStream { kind = StreamKind.Spiro, emitters = E("Core"), duration = 4.2f, interval = .16f, count = 3, spin = 55, amp = .45f, hz = .9f, speed = 2.6f, barFlip = true, swell = 1, depth = .7f, depthHz = .9f, art = 3, style = H }),
            // x = .7 sin(wt + phi), y = .35 sin(2 wt): figure-8 ribbons from alternating pods, phi + 24 deg a shot
            S("lissajous gate", 2, 2, -1,
                new PatternStream { kind = StreamKind.Lissa, emitters = E("PodL", "PodR"), alternate = true, duration = 4.2f, interval = .14f, count = 1, speed = 2.9f, amp = .6f, hz = .5f, petals = 2, gain = .5f, rotStep = 24, barTurn = 10, swell = 1, depth = .5f, art = 2, style = H }),
            // 6 shots circle each pod on a figure-8 for 1.3 s, then fly out
            S("twin eight", 3, 2, -1,
                new PatternStream { kind = StreamKind.Orbit, emitters = E("PodL", "PodR"), duration = 4.6f, interval = 1.5f, count = 6, orbitR = 1.1f, hz = .42f, holdSeconds = 1.3f, speed = 3.4f, art = 2, style = H }),
        };
        // ---- Frost: the Hoarfrost Leviathan
        all[1] = new[]
        {
            // a gapped ring out of the maw whose radius is v t + .55 sin(wt): it breathes; squashed .72 so it reads as a tilted ring
            S("glacier breath", 1, 0, -1,
                new PatternStream { kind = StreamKind.Pulse, emitters = E("Jaw"), beats = 2.6f, duration = 4f, interval = 1f, count = 30, gap = 62, spread = 38, rotStep = 70, speed = 2.5f, amp = .55f, hz = .55f, squash = .72f, swell = 2, depth = .9f, depthHz = .35f, art = 3, style = H }),
            // rings of 30 with a 60 deg gap sweeping +-40 deg
            S("glacier halo", 1, 2, -1,
                new PatternStream { kind = StreamKind.Halo, emitters = E("Crown"), duration = 3.8f, interval = 1.1f, count = 30, gap = 60, spread = 40, rotStep = 80, speed = 2.7f, depth = .6f, depthHz = .3f, art = 3, style = H }),
            // 3 shards that crack in two (+-22 deg) at .55 s and again (+-11 deg) at 1.1 s: a binary ice fracture
            S("frost fracture", 2, 0, -1,
                new PatternStream { kind = StreamKind.Fork, emitters = E("Jaw"), beats = 3, duration = 4f, interval = .8f, count = 3, spread = 70, amp = 12, speed = 3f, turnDeg = 44, turnSeconds = .55f, burst = 4, swell = 1, barTurn = 14, art = 1, style = B }),
            // 3 arms spinning 70 deg/s, each shot curving 38 deg/s for 1.6 s
            S("blizzard vortex", 2, 2, -1,
                new PatternStream { kind = StreamKind.Tornado, emitters = E("Crown"), duration = 4.2f, interval = .24f, count = 3, armDeg = 120, spin = 70, turnDeg = 38, turnSeconds = 1.6f, gain = 1.25f, speed = 2.6f, depth = .6f, art = 3, style = H }),
            // an aimed fan that starts slow and speeds up x3.2, inside two claws that hook inward
            S("icicle maw", 3, 0, -1,
                new PatternStream { kind = StreamKind.AccelFan, emitters = E("Jaw"), duration = 4.4f, interval = 1.15f, count = 6, spread = 60, speed = 5.2f, gain = 3.2f, turnSeconds = 1.5f, art = 1, style = B },
                new PatternStream { kind = StreamKind.Hook, emitters = E("EyeL", "EyeR"), start = .55f, duration = 3.6f, interval = 1.15f, count = 2, angle = 42, spread = 18, speed = 2.6f, turnDeg = 52, turnSeconds = 1.3f, holdSeconds = .35f, art = 2, style = H }),
        };
        // ---- Verdant: the Bloom Queen
        all[2] = new[]
        {
            // golden-angle spiral: shot n leaves at n * 137.508 deg -- a sunflower head; 3 more seeds on each bar line
            S("sunflower spores", 1, 1, 4,
                new PatternStream { kind = StreamKind.Phyllo, emitters = E("Bulb"), duration = 4.2f, interval = .1f, count = 3, speed = 2.5f, swell = 3, barTurn = 20, depth = .6f, depthHz = .5f, art = 2, style = H }),
            // a stream weaving .8 sin(pi t) about its line
            S("vine weave", 1, 0, 0,
                new PatternStream { kind = StreamKind.Sine, emitters = E("Stinger"), duration = 4.4f, interval = .34f, count = 2, spread = 26, speed = 3f, amp = .8f, hz = .5f, art = 1, style = B }),
            // 2 thorns that branch +-30 deg at .5 s and +-15 deg at 1 s: a growing briar
            S("thorn briar", 2, 0, 3,
                new PatternStream { kind = StreamKind.Fork, emitters = E("Stinger"), beats = 3, duration = 4f, interval = .7f, count = 2, spread = 50, amp = 15, speed = 3.1f, turnDeg = 60, turnSeconds = .5f, burst = 4, swell = 1, barTurn = 18, art = 1, style = B }),
            // rose curve with 5 petals: speed = v (.38 + .62 |cos(5 theta)|)
            S("bloom rose", 2, 1, 4,
                new PatternStream { kind = StreamKind.Rose, emitters = E("Bulb"), duration = 4.4f, interval = 1.4f, count = 30, petals = 5, gap = 58, spread = 30, rotStep = 12, speed = 3f, art = 2, style = H }),
            // mirror-symmetric: 3 globs a cannon splayed 25..61 deg outward that curve back in at 62 deg/s
            S("acid pincers", 3, 2, 5,
                new PatternStream { kind = StreamKind.Hook, emitters = E("CannonL", "CannonR"), duration = 4.2f, beats = 2, interval = .42f, count = 3, angle = 25, spread = 36, speed = 3f, turnDeg = 62, turnSeconds = 1.2f, holdSeconds = .3f, gain = 1.15f, swell = 1, barTurn = 12, depth = .5f, art = 3, style = H }),
        };
        // ---- Ember: the Cinder Drake
        all[3] = new[]
        {
            // mirror-symmetric wing beats: 3 flames a wing splayed outward, hooking in at 58 deg/s
            S("wing sweep", 1, 1, -1,
                new PatternStream { kind = StreamKind.Hook, emitters = E("CannonL", "CannonR"), duration = 4f, beats = 2, interval = .36f, count = 3, angle = 34, spread = 30, speed = 3.1f, turnDeg = 58, turnSeconds = 1.3f, holdSeconds = .28f, gain = 1.2f, swell = 1, depth = .5f, art = 3, style = B }),
            // 4 arms spinning 60 deg/s, shots curving 42 deg/s and speeding up x1.3
            S("fire whirl", 1, 1, -1,
                new PatternStream { kind = StreamKind.Tornado, emitters = E("Furnace"), duration = 4f, interval = .18f, count = 4, armDeg = 90, spin = 60, turnDeg = 42, turnSeconds = 1.5f, gain = 1.3f, speed = 2.7f, depth = .6f, art = 2, style = H }),
            // a wall bobbing .38 sin(wt + 70 deg x): a travelling heat shimmer with a stepping gap
            S("heat wave", 2, 0, -1,
                new PatternStream { kind = StreamKind.WaveWall, emitters = E("Jaw"), duration = 4.4f, interval = 1.25f, pitch = .55f, gap = 1.8f, gapStep = 1f, amp = .38f, hz = .7f, spread = 70, speed = 2.9f, art = 3, style = B }),
            // 5 evenly spaced arms at 46 deg/s that wind back the way they came at 2.2 s
            S("cinder wheel", 2, 1, -1,
                new PatternStream { kind = StreamKind.Arms, emitters = E("Furnace"), duration = 4.4f, interval = .15f, count = 5, spin = 46, reverseAt = 2.2f, speed = 2.9f, depth = .6f, depthHz = .6f, art = 1, style = H }),
            // slag slugs that start slow and ram x3.5, under the wings' hooks
            S("ember ram", 3, 0, -1,
                new PatternStream { kind = StreamKind.AccelFan, emitters = E("Furnace"), duration = 4.4f, interval = 1.1f, count = 6, spread = 54, speed = 5.5f, gain = 3.5f, turnSeconds = 1.5f, art = 1, style = H },
                new PatternStream { kind = StreamKind.Hook, emitters = E("CannonL", "CannonR"), start = .55f, beats = 3, duration = 3.6f, interval = .7f, count = 2, angle = 40, spread = 20, speed = 2.9f, turnDeg = 56, turnSeconds = 1.3f, holdSeconds = .3f, art = 3, style = B }),
        };
        // ---- Tide: the Iron Kraken
        all[4] = new[]
        {
            // a wall bobbing in a travelling sine with a stepping gap
            S("tidal swell", 1, 0, -1,
                new PatternStream { kind = StreamKind.WaveWall, emitters = E("Beak"), duration = 4.4f, interval = 1.25f, pitch = .55f, gap = 1.7f, gapStep = 1f, amp = .4f, hz = .6f, spread = 60, speed = 3f, art = 3, style = H }),
            // rings that surge out, are pulled back and surge again: r = v t + .7 sin(wt)
            S("ebb and flow", 1, 0, -1,
                new PatternStream { kind = StreamKind.Pulse, emitters = E("Beak"), beats = 2.6f, duration = 4.2f, interval = .7f, count = 30, gap = 56, spread = 42, rotStep = 75, speed = 2.9f, amp = .7f, hz = .6f, squash = .78f, swell = 2, barTurn = 6, depth = .9f, depthHz = .4f, art = 3, style = H }),
            // two anti-phase sine streams (+-.85 u) braided, from alternating arms
            S("riptide braid", 2, 1, -1,
                new PatternStream { kind = StreamKind.Braid, emitters = E("LeftA", "RightA"), alternate = true, duration = 4.4f, interval = .26f, count = 1, speed = 3.3f, amp = .85f, hz = .5f, spin = 6, art = 1, style = B }),
            // Lissajous 1:2 ribbons thrashing from alternating tentacles, the lash swinging side to side bar by bar
            S("tentacle lash", 2, 2, -1,
                new PatternStream { kind = StreamKind.Lissa, emitters = E("LeftB", "RightB"), alternate = true, duration = 4.2f, interval = .1f, count = 1, speed = 3.2f, amp = .8f, hz = .6f, petals = 2, gain = .45f, rotStep = 30, barTurn = 12, swell = 1, depth = .6f, art = 2, style = H }),
            // 4 arms at 62 deg/s, shots looping on a .5 u epicycle at 1 Hz; reverses each bar
            S("maelstrom", 3, 0, -1,
                new PatternStream { kind = StreamKind.Spiro, emitters = E("Beak"), duration = 4.6f, interval = .11f, count = 5, spin = 62, amp = .5f, hz = 1f, speed = 3f, barFlip = true, swell = 1, depth = .8f, depthHz = 1f, art = 3, style = H }),
        };
        // ---- Storm: the Tempest Engine
        all[5] = new[]
        {
            // bolts from alternating coils that fork +-25 deg at .42 s and +-12.5 deg at .84 s
            S("forked lightning", 1, 2, -1,
                new PatternStream { kind = StreamKind.Fork, emitters = E("CoilL", "CoilR"), beats = 2, alternate = true, duration = 4f, interval = .42f, count = 3, spread = 56, amp = 10, speed = 3.6f, turnDeg = 50, turnSeconds = .42f, burst = 4, swell = 1, barTurn = 16, art = 1, style = B }),
            // 4 arms at 85 deg/s, shots curving 45 deg/s
            S("cyclone", 1, 0, -1,
                new PatternStream { kind = StreamKind.Tornado, emitters = E("Core"), duration = 4.2f, interval = .16f, count = 4, armDeg = 90, spin = 85, turnDeg = 45, turnSeconds = 1.5f, gain = 1.35f, speed = 2.9f, depth = .6f, art = 3, style = B }),
            // Lissajous 2:3 arcs off the rods: x = .6 sin(wt + phi), y = .36 sin(1.5 wt)
            S("tesla lissajous", 2, 1, -1,
                new PatternStream { kind = StreamKind.Lissa, emitters = E("Rods"), duration = 4.2f, interval = .15f, count = 2, spread = 30, speed = 3.4f, amp = .6f, hz = .9f, petals = 1.5f, gain = .6f, rotStep = 40, barTurn = 14, swell = 1, depth = .5f, art = 3, style = B }),
            // rings of 34 with a 52 deg gap sweeping +-45 deg
            S("storm eye", 2, 0, -1,
                new PatternStream { kind = StreamKind.Halo, emitters = E("Core"), beats = 2.2f, duration = 4f, interval = .75f, count = 34, gap = 52, spread = 45, rotStep = 95, speed = 3f, depth = .7f, depthHz = .3f, art = 2, style = H }),
            // a dense golden-angle spiral out of the eye, 3 more on each bar line
            S("ball lightning", 3, 0, -1,
                new PatternStream { kind = StreamKind.Phyllo, emitters = E("Core"), duration = 4.6f, interval = .11f, count = 6, speed = 3.3f, swell = 3, barTurn = 25, depth = .7f, depthHz = .7f, art = 2, style = H }),
        };
        // ---- Desert: the Dune-Eater
        all[6] = new[]
        {
            // a stream slithering .85 sin(wt), swept 8 deg/s
            S("sand serpent", 1, 0, -1,
                new PatternStream { kind = StreamKind.Sine, emitters = E("Maw"), duration = 4.4f, interval = .26f, count = 2, spread = 26, speed = 3f, amp = .85f, hz = .42f, spin = 8, art = 1, style = H }),
            // two mirrored claws of 3 scarabs splayed 30..64 deg that snap shut at 66 deg/s
            S("scarab pincers", 1, 0, -1,
                new PatternStream { kind = StreamKind.Hook, emitters = E("Maw"), beats = 2, duration = 4f, interval = .36f, count = 4, angle = 30, spread = 34, speed = 3.3f, turnDeg = 66, turnSeconds = 1.15f, holdSeconds = .25f, gain = 1.2f, swell = 1, barTurn = 12, depth = .6f, art = 3, style = H }),
            // 5 arms at 75 deg/s, shots curving 50 deg/s
            S("dust devil", 2, 0, -1,
                new PatternStream { kind = StreamKind.Tornado, emitters = E("Maw"), duration = 4.2f, interval = .15f, count = 5, armDeg = 72, spin = 75, turnDeg = 50, turnSeconds = 1.6f, gain = 1.3f, speed = 3f, depth = .6f, art = 2, style = B }),
            // golden-angle sand spray off the sail lens, turned 30 deg a bar
            S("sirocco spiral", 2, 2, -1,
                new PatternStream { kind = StreamKind.Phyllo, emitters = E("Lens"), duration = 4.4f, interval = .11f, count = 6, speed = 3.2f, swell = 2, barTurn = 30, depth = .6f, depthHz = .6f, art = 2, style = B }),
            // dune walls bobbing in a travelling sine with a stepping gap
            S("dune surge", 3, 1, -1,
                new PatternStream { kind = StreamKind.WaveWall, emitters = E("Boom"), duration = 4.4f, interval = 1.15f, pitch = .55f, gap = 1.7f, gapStep = 1.1f, amp = .42f, hz = .75f, spread = 65, speed = 3.2f, art = 2, style = H }),
        };
    }
}
