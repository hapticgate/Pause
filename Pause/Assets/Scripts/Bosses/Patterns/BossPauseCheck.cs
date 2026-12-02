using UnityEngine;

// THE PAUSE CHECK (docs/boss-rhythm-patterns.md): each boss has ONE attack with no gap -- a wall of its own shots, rail to rail,
// that forms under the boss, hangs there glowing and then falls through the ship's rows. It is the deliberate exception to "every
// pattern can be dodged without a pause": the game is called Pause, and this is the boss asking for one.
//
// THE WAYS THROUGH
//   1  a PAUSE      lift the finger (the world freezes), press on the far side of the wall: the pause-blink puts the ship there
//                   (movePlayer: the ship lands on the finger, and its landing erases the hitboxes it lands on). The wall is one
//                   row deep, so once it is inside the ship's rows there is room above it.
//   2  a HOLE       every shot of the wall is an ordinary boss shot: one drone bullet, an ultimate, a sentry or a blink landing
//                   ends the shot it meets (HostileShots.ShootDown -- nothing new), and a shot of the wall that is gone takes
//                   its two neighbours with it: ONE hit is a hole three shots wide (BossPauseCheck.HoleFor, over 1.4 u clear). When the wall forms the ship's
//                   active drones are readied (FloatieBattery.ReadyWithin): each fires once while the wall still hangs, and a
//                   bullet flying up from the ship always meets the wall, which spans the lane between the ship and the boss.
//   3  the WEAK SPOT two neighbouring shots, marked from the first frame of the warning, a step beside the ship. Whenever the
//                   wall is up and the player has NO pause left (IPatternHost.PlayerCanPause), they crumble by themselves -- at
//                   the end of the warning, or the moment the last pause is spent while the wall is falling. So a player without
//                   pauses, without drones and without a charged ultimate still has a hole to fly through: the wall is never a
//                   guaranteed hit. (The drones are the game's "basic gun", but a slot can be dormant and a bullet can be spent
//                   on something else, so the guarantee does not rest on them.)
//
// THE WARNING: the boss's tell (Tell seconds: its pose, the klaxon on the bar line before, the wall's line marked rail to rail and
// the weak spot marked on it), then the wall itself forming and hanging for `holdSeconds` before it moves: never under MinWarning.
//
// WHEN (BossSpecials): it takes the place of a signature pattern -- so it lands on a bar line that is a phrase line of the song,
// and on the first one after the song turns into a drop when there is one -- at most ONCE per phase of the fight (three a fight),
// never as the fight's opener.
public static class BossPauseCheck
{
    public static bool Enabled = true;
    public const float Tell = 1f;            // the boss's wind-up before the wall leaves it
    public const float MinWarning = 1.5f;    // tell + forming + hanging: the least time before the wall moves
    public const float WeakStep = 1.2f;      // u: the weak spot is this far beside the ship (toward the middle) when the warning starts
    public const float Creep = .1f;          // u/s: the hanging wall is not quite still (it reads as held, not as scenery)
    public const float CrumbleLead = .25f;   // the weak spot goes this long before the wall moves
    public const int WeakShots = 2;

    static PatternSlot[] all;

    public static PatternSlot For(int world)
    {
        if (all == null) Build();
        return all[Mathf.Clamp(world, 0, all.Length - 1)];
    }

    // The clear room a hole of `shotsDown` neighbouring shots leaves (u), for shots of radius r standing `pitch` apart.
    public static float HoleFor(float pitch, float r, int shotsDown) => (shotsDown + 1) * pitch - 2f * r;

    // Is this attack a pause check (its pattern has a sealed wall)?
    public static bool Is(BossAttack a)
    {
        if (a == null || a.pattern == null || a.pattern.streams == null) return false;
        foreach (var st in a.pattern.streams) if (st.kind == StreamKind.Seal) return true;
        return false;
    }

    // Seconds from the start of the tell until the wall moves (the whole warning), for a spray of `spraySeconds`.
    public static float Warning(PatternStream s, float spraySeconds) => Tell + spraySeconds + s.holdSeconds;

    static PatternSlot W(string name, int pose, int anim, float speed, int art, BossShotStyle style, params string[] emitters)
    {
        var st = new PatternStream
        {
            kind = StreamKind.Seal, emitters = emitters, duration = 5f, interval = 99f, pitch = .42f, holdSeconds = 1.2f, turnSeconds = .4f,
            speed = speed, art = art, style = style,
        };
        return new PatternSlot { name = name, pattern = new BossPattern { name = name, streams = new[] { st } }, minPhase = 1, pose = pose, anim = anim, tell = Tell, cooldown = 1.3f, fireFrame = true };
    }

    static void Build()
    {
        const BossShotStyle B = BossShotStyle.Bolt, H = BossShotStyle.Shard;
        all = new[]
        {
            W("event horizon", 2, -1, 2.6f, 3, H, "PodL", "PodR"),      // Space: the Void Archon's pods draw a line of void shards
            W("glacier wall", 0, -1, 2.6f, 3, H, "Jaw"),                // Frost: a sheet of ice out of the Leviathan's maw
            W("briar hedge", 2, 5, 2.7f, 3, H, "CannonL", "CannonR"),   // Verdant: the Bloom Queen's cannons plant a hedge
            W("firewall", 1, -1, 2.8f, 3, B, "CannonL", "CannonR"),     // Ember: the Drake's wings lay a wall of flame
            W("tidal bore", 1, -1, 2.9f, 3, H, "LeftA", "RightA"),      // Tide: one wave, rail to rail, off the Kraken's arms
            W("squall line", 2, -1, 3f, 1, B, "CoilL", "CoilR"),        // Storm: the coils string a line of lightning
            W("sandstorm front", 0, -1, 3.1f, 2, H, "Maw"),             // Desert: the Dune-Eater breathes a wall of sand
        };
    }
}

public sealed partial class BossPatternRunner
{
    public const int MaxSealShots = 62;
    readonly bool[] sealLive = new bool[MaxStreams], sealBroken = new bool[MaxStreams];
    readonly float[] sealAt = new float[MaxStreams], sealFall = new float[MaxStreams], sealUntil = new float[MaxStreams], sealWarn = new float[MaxStreams];
    readonly int[] sealCount = new int[MaxStreams], sealWeak = new int[MaxStreams], sealBase = new int[MaxStreams];
    readonly ulong[] sealSeen = new ulong[MaxStreams];   // the places already known to be gone (bit n = place n)
    readonly bool[] sealFell = new bool[MaxStreams];     // its fall has started (its slam played)

    // (tests, the actor) the weak spot's place, whether it has crumbled, how long after the wall leaves the boss it starts to fall,
    // its line, and how many shots it was built from
    public float SealWeakX(int stream) => gapNow[stream];
    public bool SealCrumbled(int stream) => sealBroken[stream];
    public float SealFallSeconds(int stream) => sealFall[stream];
    public float SealFormY(int stream) => FormY(pat.streams[stream]);
    public int SealShots(int stream) => sealCount[stream];
    public float SealWarning(int stream) => sealWarn[stream];   // from the tell's start until the wall moves (BossPauseCue shows for it)
    public int SealHoles { get; private set; }   // holes opened round a shot the player shot down

    void ResetSeal()
    {
        SealHoles = 0;
        for (int i = 0; i < MaxStreams; i++)
        {
            sealLive[i] = sealBroken[i] = sealFell[i] = false; sealAt[i] = sealFall[i] = sealUntil[i] = sealWarn[i] = 0f;
            sealCount[i] = sealWeak[i] = sealBase[i] = 0; sealSeen[i] = 0UL;
        }
    }

    void PlanSeal(int i, PatternStream s, float tell)
    {
        var p = host.Player;
        float lim = Mathf.Max(0f, host.ShipHalfWidth - s.pitch);
        float away = p.x > 0f ? -1f : 1f;
        gapNow[i] = Mathf.Clamp(p.x + away * BossPauseCheck.WeakStep, -lim, lim);
        float y = FormY(s), edge = host.RailEdge;
        float warn = tell + Spray(s) + s.holdSeconds;
        sealWarn[i] = warn;
        host.Mark(new Vector2(-edge, y), new Vector2(edge, y), .22f, warn);                       // the wall's line, rail to rail
        host.Mark(new Vector2(gapNow[i], y), new Vector2(gapNow[i], y), s.pitch + .1f, warn);     // its weak spot
    }

    void EmitSeal(int i, PatternStream s)
    {
        float y = FormY(s), t = Spray(s), edge = host.RailEdge - .15f, g = gapNow[i];
        float pitch = Mathf.Max(.2f, s.pitch);
        var m = new PMotion { kind = MotionKind.Accel, a = Mathf.Max(1f, s.speed / BossPauseCheck.Creep), sec = Mathf.Max(.1f, s.turnSeconds), delay = t + s.holdSeconds };
        // laid out from the weak spot, so the two shots either side of g are always a whole pair: places left .. right
        int left = 0, right = 0;
        for (float x = g - pitch * .5f; x > -edge && left < MaxSealShots / 2; x -= pitch) left++;
        for (float x = g + pitch * .5f; x < edge && right < MaxSealShots / 2; x += pitch) right++;
        int n = left + right;
        float x0 = g - pitch * .5f - (left - 1) * pitch;
        sealBase[i] = 1 + i * 64;
        for (int k = 0; k < n; k++) SealShot(i, s, x0 + k * pitch, y, t, m, sealBase[i] + k);
        sealLive[i] = n > 0; sealBroken[i] = sealFell[i] = false; sealSeen[i] = 0UL;
        sealCount[i] = n; sealWeak[i] = left - 1;
        sealAt[i] = clock; sealFall[i] = t + s.holdSeconds;
        // watched until it is well into the ship's rows (after that a shot leaving play is the wall leaving, not a hole)
        float fall = Mathf.Max(.2f, s.speed * emitSpeed * Mathf.Max(.01f, host.ShotSpeedScale));
        sealUntil[i] = sealFall[i] + Mathf.Max(0f, y - host.ZoneBottom) / fall;
    }

    void SealShot(int i, PatternStream s, float x, float y, float turn, PMotion m, int group)
    {
        var from = WaveDeploy.Nearest(host, PartsOf(s), x);
        var sh = shot[i];
        float k = Mathf.Max(.01f, host.ShotSpeedScale);
        sh.turnAt = turn;
        sh.then = new Vector2(0f, -BossPauseCheck.Creep) * emitSpeed;
        sh.motion = m;
        sh.group = group;
        host.Fire(from, (new Vector2(x, y) - from) / turn / k, ref sh);
        Fired++;
    }

    // Every step while a wall is up:
    //   * a shot of it that is gone (shot down by a drone, an ultimate, a sentry, a blink landing; spent on the ship) takes its
    //     two neighbours with it, once: ONE hit is a hole three shots wide;
    //   * with no pause left to spend, the weak spot crumbles (once), from just before the wall moves on.
    const float HoleSoundAfterFall = .6f;   // s after the wall lets go that a hole still sounds

    void SealStep()
    {
        if (pat == null || host == null) return;
        for (int i = 0; i < pat.streams.Length && i < MaxStreams; i++)
        {
            if (!sealLive[i]) continue;
            float age = clock - sealAt[i];
            if (age > sealUntil[i]) { sealLive[i] = false; continue; }
            if (!sealFell[i] && age >= sealFall[i]) { sealFell[i] = true; host.Cue(BossCue.WallSlam); }   // the hanging wall lets go
            int n = sealCount[i];
            // one pass over the pool for the whole wall (it was one per slot, every frame the wall is up), and none at all
            // once every slot has been seen gone
            ulong all = n >= 64 ? ulong.MaxValue : (1UL << n) - 1UL;
            ulong alive = (sealSeen[i] & all) == all ? all : host.ShotGroupsAlive(sealBase[i], n);
            for (int k = 0; k < n; k++)
            {
                if ((sealSeen[i] >> k & 1UL) != 0UL || (k < 64 ? (alive >> k & 1UL) != 0UL : host.ShotGroupAlive(sealBase[i] + k))) continue;
                SealHoles++;
                // a hole shot in the hanging (or just-let-go) wall sounds; its shots leaving the screen below do not
                if (age < sealFall[i] + HoleSoundAfterFall) host.Cue(BossCue.WallHole);
                for (int d = -1; d <= 1; d++)
                {
                    int q = k + d;
                    if (q < 0 || q >= n) continue;
                    if (d != 0 && (sealSeen[i] >> q & 1UL) == 0UL) host.BreakShotGroup(sealBase[i] + q);
                    sealSeen[i] |= 1UL << q;
                }
            }
            if (sealBroken[i] || age < sealFall[i] - BossPauseCheck.CrumbleLead || host.PlayerCanPause) continue;
            for (int d = 0; d < BossPauseCheck.WeakShots; d++)
            {
                int q = sealWeak[i] + d;
                if (q < 0 || q >= n) continue;
                if ((sealSeen[i] >> q & 1UL) == 0UL) host.BreakShotGroup(sealBase[i] + q);
                sealSeen[i] |= 1UL << q;
            }
            sealBroken[i] = true;
            host.Cue(BossCue.WallHole);   // the weak spot crumbles
        }
    }
}
