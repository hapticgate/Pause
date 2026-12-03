using UnityEngine;

// THE PAUSE CHECK (docs/boss-rhythm-patterns.md): once a phase each boss throws a BURST of 2 or 3 sealed rows, back to back -- rows
// of its own shots, rail to rail, with no lane. It is the deliberate exception to "every pattern can be dodged without a pause":
// the game is called Pause, and this is the boss asking for one. It comes like any other attack: the boss's tell pose, then the
// rows -- no klaxon, no line marked across the lane, no marked weak spot, no long hang. A row leaves the boss's muzzles, settles
// on its line for a breath (holdSeconds) and falls; the next one follows a few beats behind it.
//
// EVERY BOSS DOES IT ITS OWN WAY (Build): its own muzzles (BossWaveSources' wall parts), its own shot drawing, how many rows
// (2 or 3), how many beats apart, the row's shape on its line (SealShape: flat, tilted, arched, a V, a ragged zigzag) and how it
// lets go (SealFall: all at once, a wipe from one side, the two ends first like closing jaws). A row is one stream; the burst is
// the pattern; each row lands on the song's beat grid (BossPatternRunner.BeginBeats: `rowBeats` apart, from the landing).
//
// THE WAYS THROUGH, for every row
//   1  a PAUSE      lift the finger (the world freezes), press on the far side of the row: the pause-blink puts the ship there
//                   (movePlayer: the ship lands on the finger). Rows are far enough apart (MinGapSeconds) that there is always
//                   room between one row and the next inside the ship's rows to land in.
//   2  a HOLE       every shot of a row is an ordinary boss shot: a drone bullet, an ultimate, a sentry or a blink landing ends
//                   the shot it meets (HostileShots.ShootDown -- nothing new), and a shot of the row that is gone takes its two
//                   neighbours with it: ONE hit is a hole three shots wide (HoleFor, over 1.4 u clear). Once a row has formed and
//                   the row before it has gone past the ship, the ship's active drones are readied (IPatternHost.SealRowArmed ->
//                   FloatieBattery.ReadyWithin): each fires at once, and a bullet going up from the ship meets THAT row, which
//                   now spans the lane between the ship and the boss with time to spare (SealArmLead).
//   3  the WEAK SPOT when the player has NO pause left (IPatternHost.PlayerCanPause), the two shots of the armed row nearest the
//                   ship crumble by themselves -- the moment the row is armed, or the moment the last pause is spent. So a player
//                   without pauses, without drones and without a charged ultimate still has a hole in front of them in every
//                   row: a row is never a guaranteed hit. Nothing marks it beforehand; the hole opening is the cue.
//
// WHEN (BossSpecials): it takes the place of a signature pattern -- so the burst lands on a bar line that is a phrase line of the
// song, and on the first one after the song turns into a drop when there is one -- at most ONCE per phase of the fight (three a
// fight), never as the fight's opener.
public enum SealShape { Flat, Tilt, Arch, Vee, Zigzag }
public enum SealFall { Together, Wipe, Pincer }

public static class BossPauseCheck
{
    public static bool Enabled = true;
    public const float Tell = .9f;           // the boss's wind-up pose, as any signature pattern's
    public const float Hold = .2f;           // a row settles on its line this long before it falls (a breath, not a hang)
    public const float Creep = .1f;          // u/s: a settled row is not quite still
    public const float Turn = .35f;          // s: a row's speed-up from the creep to its fall speed
    public const float RowLife = .6f;        // s: a row stream's own length (the runner then waits for its rows to clear: SealBusy)
    public const int WeakShots = 2;
    // A row's room to react: from the row before it going past the ship to this row reaching it, at least this long (the drones
    // fire, their bullets fly, the ship steps into the hole), on top of the row's own height (its rise, its fall's stagger).
    public const float ReactSeconds = .95f;
    public const int MinRows = 2, MaxRows = 3;

    static PatternSlot[] all;

    public static PatternSlot For(int world)
    {
        if (all == null) Build();
        return all[Mathf.Clamp(world, 0, all.Length - 1)];
    }

    // The clear room a hole of `shotsDown` neighbouring shots leaves (u), for shots of radius r standing `pitch` apart.
    public static float HoleFor(float pitch, float r, int shotsDown) => (shotsDown + 1) * pitch - 2f * r;

    // The least seconds between one row and the next of the burst (`s` a row): the reaction time plus the row's own height in time.
    public static float MinGapSeconds(PatternStream s) => ReactSeconds + s.rise / Mathf.Max(.5f, s.speed) + (s.fall == SealFall.Together ? 0f : s.sweep);

    // Beats between the rows on a song of `spb` seconds a beat: the row's own `rowBeats`, or (a fast song) the next half beat that
    // keeps MinGapSeconds.
    public static double StepBeats(PatternStream s, double spb)
    {
        double need = MinGapSeconds(s) / System.Math.Max(.05, spb);
        return System.Math.Max(s.rowBeats, System.Math.Ceiling(need * 2.0 - 1e-6) * .5);
    }

    // Is this attack a pause check (its pattern has a sealed row)?
    public static bool Is(BossAttack a)
    {
        if (a == null || a.pattern == null || a.pattern.streams == null) return false;
        foreach (var st in a.pattern.streams) if (st.kind == StreamKind.Seal) return true;
        return false;
    }

    // How many rows a burst throws.
    public static int Rows(BossAttack a)
    {
        int n = 0;
        if (a != null && a.pattern != null && a.pattern.streams != null) foreach (var st in a.pattern.streams) if (st.kind == StreamKind.Seal) n++;
        return n;
    }

    // One boss's burst: `rows` rows `rowBeats` apart (timed fallback: BossPatternRunner.NominalBeat a beat), each from `emitters(row)`.
    // `alternate`: every other row is mirrored (a tilt leans, a wipe runs, the other way).
    static PatternSlot Burst(string name, int pose, int anim, float speed, int art, BossShotStyle style, int rows, float rowBeats,
                             SealShape shape, float rise, SealFall fall, float sweep, bool alternate, float pitch, System.Func<int, string[]> emitters)
    {
        var streams = new PatternStream[rows];
        for (int r = 0; r < rows; r++)
        {
            var st = new PatternStream
            {
                kind = StreamKind.Seal, emitters = emitters(r), duration = RowLife, interval = 99f, pitch = pitch, holdSeconds = Hold, turnSeconds = Turn,
                speed = speed, art = art, style = style, row = r, rowBeats = rowBeats, shape = shape, rise = rise, fall = fall, sweep = sweep,
                mirror = alternate && (r & 1) == 1,
            };
            st.start = r * Mathf.Max(rowBeats * BossPatternRunner.NominalBeat, MinGapSeconds(st));
            streams[r] = st;
        }
        return new PatternSlot { name = name, pattern = new BossPattern { name = name, streams = streams }, minPhase = 1, pose = pose, anim = anim, tell = Tell, cooldown = 1.3f, fireFrame = true };
    }

    static System.Func<int, string[]> From(params string[] e) => r => e;

    static void Build()
    {
        const BossShotStyle B = BossShotStyle.Bolt, H = BossShotStyle.Shard;
        all = new[]
        {
            // Space: the Void Archon's pod nozzles lay three rows of pulsar shards a bar apart, each bent into a V (an event horizon)
            Burst("event horizon", 2, -1, 2.6f, 3, H, 3, 4f, SealShape.Vee, .5f, SealFall.Together, 0f, false, .42f, From("PodL", "PodR")),
            // Frost: the Leviathan's jaw drops two ragged fringes of icicles, three beats apart
            Burst("icicle fringe", 0, -1, 2.6f, 1, H, 2, 3f, SealShape.Zigzag, .3f, SealFall.Together, 0f, false, .42f, From("Jaw")),
            // Verdant: the Bloom Queen's acid cannons spit three slanted hedges of sap, leaning one way then the other, on the off-beat
            Burst("acid hedge", 2, 5, 2.7f, 3, H, 3, 3.5f, SealShape.Tilt, .6f, SealFall.Together, 0f, true, .42f, From("CannonL", "CannonR")),
            // Ember: the Drake's shoulder cannons and furnace fire three straight rows of brass slugs, three beats apart: no tricks
            Burst("slug battery", 1, -1, 2.8f, 1, B, 3, 3f, SealShape.Flat, 0f, SealFall.Together, 0f, false, .42f, From("CannonL", "CannonR", "Furnace")),
            // Tide: two tidal rows a bar apart, the first off the Kraken's left arms, the second off its right, each cresting in the
            // middle and breaking from its own side across the lane
            Burst("tidal rows", 1, -1, 2.9f, 1, H, 2, 4f, SealShape.Arch, .4f, SealFall.Wipe, .45f, true, .42f,
                  r => (r & 1) == 0 ? new[] { "LeftA", "LeftB" } : new[] { "RightA", "RightB" }),
            // Storm: the Tesla coils string three ragged rain curtains of arc bolts that sheet down one way, then back
            Burst("rain curtain", 2, -1, 3f, 1, B, 3, 3f, SealShape.Zigzag, .15f, SealFall.Wipe, .15f, true, .42f, From("CoilL", "CoilR")),
            // Desert: the Dune-Eater's maw spits two walls of sand whose ends fall first and close in like pincers
            Burst("sand pincers", 0, -1, 3.1f, 1, H, 2, 3.5f, SealShape.Flat, 0f, SealFall.Pincer, .4f, false, .42f, From("Maw")),
        };
    }
}

public sealed partial class BossPatternRunner
{
    public const int MaxSealShots = 62;
    readonly bool[] sealLive = new bool[MaxStreams], sealBroken = new bool[MaxStreams], sealArmed = new bool[MaxStreams], sealPassed = new bool[MaxStreams];
    readonly float[] sealAt = new float[MaxStreams], sealFall = new float[MaxStreams], sealUntil = new float[MaxStreams], sealForm = new float[MaxStreams];
    readonly float[] sealX0 = new float[MaxStreams], sealPitch = new float[MaxStreams], sealTop = new float[MaxStreams], sealBottom = new float[MaxStreams];
    readonly float[] sealV = new float[MaxStreams], sealLast = new float[MaxStreams], sealLead = new float[MaxStreams], sealWeakX = new float[MaxStreams], sealC = new float[MaxStreams], sealLift = new float[MaxStreams], sealEdge = new float[MaxStreams];
    readonly int[] sealCount = new int[MaxStreams], sealBase = new int[MaxStreams];
    readonly ulong[] sealSeen = new ulong[MaxStreams];   // the places already known to be gone (bit n = place n)
    readonly bool[] sealFell = new bool[MaxStreams];     // its fall has started (its slam played)

    // (tests, the actor) per row: whether its weak spot crumbled (and where), when it lets go after leaving the boss, its line, how
    // many shots it was built from, when it left the boss (the runner's clock), whether the drones were readied for it and how long
    // before it reached the ship
    public bool SealCrumbled(int stream) => sealBroken[stream];
    public float SealWeakX(int stream) => sealWeakX[stream];
    public float SealFallSeconds(int stream) => sealFall[stream];
    public float SealFormSeconds(int stream) => sealForm[stream];
    public float SealFormY(int stream) => FormY(pat.streams[stream]);
    public int SealShots(int stream) => sealCount[stream];
    public float SealRowAt(int stream) => sealAt[stream];
    public bool SealArmed(int stream) => sealArmed[stream];
    public float SealArmLead(int stream) => sealLead[stream];
    public int SealBase(int stream) => sealBase[stream];
    public int SealHoles { get; private set; }   // holes opened round a shot the player shot down
    public int SealRows { get; private set; }    // rows thrown since Begin

    // A row is still up (or still to come): the pattern is not over until every row has gone past the ship.
    bool SealBusy()
    {
        if (pat == null) return false;
        for (int i = 0; i < pat.streams.Length && i < MaxStreams; i++)
            if (pat.streams[i].kind == StreamKind.Seal && (emitted[i] == 0 || sealLive[i])) return true;
        return false;
    }

    void ResetSeal()
    {
        SealHoles = SealRows = 0;
        for (int i = 0; i < MaxStreams; i++)
        {
            sealLive[i] = sealBroken[i] = sealFell[i] = sealArmed[i] = sealPassed[i] = false;
            sealAt[i] = sealFall[i] = sealUntil[i] = sealForm[i] = sealX0[i] = sealPitch[i] = sealTop[i] = sealBottom[i] = sealV[i] = sealLast[i] = sealLead[i] = sealWeakX[i] = sealC[i] = sealLift[i] = sealEdge[i] = 0f;
            sealCount[i] = sealBase[i] = 0; sealSeen[i] = 0UL;
        }
    }

    // The row's lift above its line at x (k: the shot's place), and how long after the row settles shot k lets go.
    static float SealRise(PatternStream s, float u, int k, float rise)
    {
        float dir = s.mirror ? -1f : 1f;
        switch (s.shape)
        {
            case SealShape.Tilt: return rise * (1f + dir * u) * .5f;
            case SealShape.Arch: return rise * (1f - u * u);
            case SealShape.Vee: return rise * u * u;
            case SealShape.Zigzag: return (k & 1) == 1 ? rise : 0f;
            default: return 0f;
        }
    }

    static float SealDelay(PatternStream s, float u)
    {
        float dir = s.mirror ? -1f : 1f;
        switch (s.fall)
        {
            case SealFall.Wipe: return s.sweep * (1f + dir * u) * .5f;
            case SealFall.Pincer: return s.sweep * (1f - Mathf.Abs(u));
            default: return 0f;
        }
    }

    // How far a row has fallen `tau` seconds after it let go: the creep, then a smooth speed-up over `Turn` to its full speed `v`.
    static float FallDistance(float tau, float v, float c)
    {
        if (tau <= 0f) return 0f;
        float sec = BossPauseCheck.Turn;
        float x = Mathf.Min(1f, tau / sec);
        float ramp = tau >= sec ? tau - sec * .5f : sec * (x * x * x - x * x * x * x * .5f);
        return c * tau + (v - c) * ramp;
    }

    void EmitSeal(int i, PatternStream s)
    {
        float y = FormY(s), t = Spray(s), edge = host.RailEdge - .15f;
        float pitch = Mathf.Max(.2f, s.pitch);
        float room = Mathf.Max(0f, WaveDeploy.LowestY(host, PartsOf(s)) - .35f - y);
        float rise = Mathf.Min(s.rise, room);
        int n = Mathf.Min(MaxSealShots, Mathf.FloorToInt(2f * edge / pitch) + 1);
        float x0 = -(n - 1) * pitch * .5f;
        float k = Mathf.Max(.01f, host.ShotSpeedScale);
        float creep = BossPauseCheck.Creep * emitSpeed;
        float v = s.speed * emitSpeed * k;
        sealBase[i] = 1 + i * 64;
        float top = y, last = 0f;
        for (int q = 0; q < n; q++)
        {
            float x = x0 + q * pitch, u = Mathf.Clamp(x / Mathf.Max(.1f, edge), -1f, 1f);
            float lift = SealRise(s, u, q, rise), d = s.holdSeconds + SealDelay(s, u);
            top = Mathf.Max(top, y + lift);
            last = Mathf.Max(last, d);
            var m = new PMotion { kind = MotionKind.Accel, a = Mathf.Max(1f, s.speed / BossPauseCheck.Creep), sec = Mathf.Max(.1f, s.turnSeconds), delay = t + d };
            SealShot(i, x, y + lift, t, m, sealBase[i] + q, creep);
        }
        sealLive[i] = n > 0; sealBroken[i] = sealFell[i] = sealArmed[i] = sealPassed[i] = false; sealSeen[i] = 0UL;
        sealCount[i] = n; sealX0[i] = x0; sealPitch[i] = pitch; sealTop[i] = top; sealBottom[i] = y; sealLift[i] = rise; sealEdge[i] = edge;
        sealAt[i] = clock; sealForm[i] = t; sealFall[i] = t + s.holdSeconds; sealLast[i] = t + last; sealV[i] = v; sealC[i] = creep * k;
        sealLead[i] = -1f; sealWeakX[i] = float.NaN;
        SealRows++;
        // watched until its last shot is below the ship's rows (after that a shot leaving play is the row leaving, not a hole)
        sealUntil[i] = sealLast[i] + Mathf.Max(0f, top - host.ZoneBottom + .5f) / Mathf.Max(.2f, v) + BossPauseCheck.Turn;
    }

    void SealShot(int i, float x, float y, float turn, PMotion m, int group, float creep)
    {
        var from = WaveDeploy.Nearest(host, PartsOf(pat.streams[i]), x);
        var sh = shot[i];
        float k = Mathf.Max(.01f, host.ShotSpeedScale);
        sh.turnAt = turn;
        sh.then = new Vector2(0f, -creep);
        sh.motion = m;
        sh.group = group;
        host.Fire(from, (new Vector2(x, y) - from) / turn / k, ref sh);
        Fired++;
    }

    // Where a row's highest (top) or lowest (bottom) point is `age` seconds after it left the boss (before it formed: its line).
    float SealTopAt(int i, float age) => sealTop[i] - FallDistance(age - sealLast[i], sealV[i], sealC[i]);
    float SealBottomAt(int i, float age) => sealBottom[i] - FallDistance(age - sealFall[i], sealV[i], sealC[i]);

    // Where shot k of a row is `age` seconds after the row left the boss: its place in the shape, the creep until it lets go,
    // then the fall.
    float SealShotYAt(int i, int k, float age)
    {
        var s = pat.streams[i];
        float x = sealX0[i] + k * sealPitch[i], u = Mathf.Clamp(x / Mathf.Max(.1f, sealEdge[i]), -1f, 1f);
        float d = s.holdSeconds + SealDelay(s, u), since = age - sealForm[i];
        return sealBottom[i] + SealRise(s, u, k, sealLift[i]) - sealC[i] * Mathf.Clamp(since, 0f, d) - FallDistance(since - d, sealV[i], sealC[i]);
    }

    // Every step while a row is up:
    //   * a shot of it that is gone (shot down by a drone, an ultimate, a sentry, a blink landing; spent on the ship) takes its
    //     two neighbours with it, once: ONE hit is a hole three shots wide;
    //   * once it has formed and the row before it has gone past the ship, the drones are readied for it (once);
    //   * from then, with no pause left to spend, its two shots nearest the ship crumble (once).
    const float HoleSoundAfterFall = .6f;
    const float LeavingBelow = .5f;   // u below the ship's hull past which a gone shot is leaving, not shot   // s after the row lets go that a hole still sounds

    void SealStep()
    {
        if (pat == null || host == null) return;
        float shipY = host.Player.y;
        for (int i = 0; i < pat.streams.Length && i < MaxStreams; i++)
        {
            if (!sealLive[i]) continue;
            float age = clock - sealAt[i];
            if (age > sealUntil[i]) { sealLive[i] = false; sealPassed[i] = true; continue; }
            if (!sealPassed[i] && SealTopAt(i, age) < shipY - PatternSim.ShipRadius) sealPassed[i] = true;
            if (!sealFell[i] && age >= sealFall[i]) { sealFell[i] = true; host.Cue(BossCue.WallSlam); }   // the row lets go
            int n = sealCount[i];
            // one pass over the pool for the whole row, and none at all once every slot has been seen gone
            ulong all = n >= 64 ? ulong.MaxValue : (1UL << n) - 1UL;
            ulong alive = (sealSeen[i] & all) == all ? all : host.ShotGroupsAlive(sealBase[i], n);
            for (int k = 0; k < n; k++)
            {
                if ((sealSeen[i] >> k & 1UL) != 0UL || (k < 64 ? (alive >> k & 1UL) != 0UL : host.ShotGroupAlive(sealBase[i] + k))) continue;
                // a shot already well below the ship is leaving play (a wipe's first shots go long before its last): no hole
                if (SealShotYAt(i, k, age) < shipY - PatternSim.ShipRadius - LeavingBelow) { sealSeen[i] |= 1UL << k; continue; }
                SealHoles++;
                // a hole shot in the settling (or just-let-go) row sounds; its shots leaving the screen below do not
                if (age < sealFall[i] + HoleSoundAfterFall) host.Cue(BossCue.WallHole);
                for (int d = -1; d <= 1; d++)
                {
                    int q = k + d;
                    if (q < 0 || q >= n) continue;
                    if (d != 0 && (sealSeen[i] >> q & 1UL) == 0UL) host.BreakShotGroup(sealBase[i] + q);
                    sealSeen[i] |= 1UL << q;
                }
            }
            if (!sealArmed[i] && age >= sealForm[i] && PreviousRowPassed(i))
            {
                sealArmed[i] = true;
                // how long until the row's lowest point reaches the ship's top (coarse steps: the analytic fall)
                float lead = 0f;
                while (lead < 6f && SealBottomAt(i, age + lead) > shipY + PatternSim.ShipRadius) lead += .02f;
                sealLead[i] = lead;
                host.SealRowArmed(i, lead);
            }
            if (sealBroken[i] || !sealArmed[i] || sealPassed[i] || host.PlayerCanPause) continue;   // (a row already past the ship is left whole)
            // the weak spot: the two neighbouring shots whose middle is nearest the ship
            float px = host.Player.x;
            int w0 = Mathf.Clamp(Mathf.RoundToInt((px - sealX0[i]) / sealPitch[i] - .5f), 0, Mathf.Max(0, n - 2));
            sealWeakX[i] = sealX0[i] + (w0 + .5f) * sealPitch[i];
            for (int d = 0; d < BossPauseCheck.WeakShots; d++)
            {
                int q = w0 + d;
                if (q < 0 || q >= n) continue;
                if ((sealSeen[i] >> q & 1UL) == 0UL) host.BreakShotGroup(sealBase[i] + q);
                sealSeen[i] |= 1UL << q;
            }
            sealBroken[i] = true;
            host.Cue(BossCue.WallHole);   // the weak spot crumbles
        }
    }

    // The row before row `i` of the burst (the stream before it) has gone below the ship -- or there is none.
    bool PreviousRowPassed(int i)
    {
        int row = pat.streams[i].row;
        if (row <= 0) return true;
        for (int j = 0; j < pat.streams.Length && j < MaxStreams; j++)
            if (j != i && pat.streams[j].kind == StreamKind.Seal && pat.streams[j].row == row - 1) return sealPassed[j] || (emitted[j] > 0 && !sealLive[j]);
        return true;
    }
}
