using UnityEngine;

// The v3 main attacks of the cheaper hulls (ShipAttackRunner, partial): each one a verb of its own.
//
//   ArcaneEye       Paranoid   an eye opens ahead of the nose, gazes up its cone and runes MARK targets
//                              (they ride them); 0.8 s later every mark detonates and kills its target, and the
//                              blast (EyeBlast) also hits whatever stands near it at half weight
//   HeatWave        Solar Fang a thin wall of heat the width of the screen rolls up from the nose, burning
//                              everything it passes once
//   BoomerangStar   Ninja      a shuriken thrown on an ellipse that comes back to the ship, hitting on the
//                              way out and again on the way back; a second one leaves the tail and sweeps
//                              the area behind; every weapon step adds one more (StarTable, up to 6)
//   ProximityMines  Saboteur   mines launched from the nose land ahead, hold their screen position (hazards
//                              fall into them) and blow when something comes close; the rest fizzle out.
//                              With a boss or an elite on screen they are LIMPETS instead: each flies to a
//                              different point of its hull, sticks and rides with it, then they blow one after
//                              another (a ripple), each its own hit
//   AbductHurl      UFO        a beam lifts the nearest enemy to a hold point, then hurls it at the densest
//                              group (at the boss, homing, while one is up); it kills what it hits and dies
//                              itself (bosses and elites are hit by the beam instead; the boss anywhere on screen).
//                              While a BOSS is up the beam is a tractor on its SHOTS first: it grabs a cluster of hostile
//                              shots in its column, holds them in a swirl over the ship (harmless, a brief shield), then
//                              throws them back at the boss as one homing volley (ShipAttacksV3.Grab.cs)
//   GaleWings       Dove       a feathered gust sweeps up and shoves everything up and outward (EnemyShove,
//                              displacement only); shoves into each other or the screen top hurt. Hostile
//                              shots (boss, elite) are not shoved but turned: each becomes the player's own
//                              fast return shot that crashes into the first enemy or boss it meets
//
// Rules of the rest of the runner hold: gameplay time (dt), pooled sprites, every hit through
// ShipAttackHits with the run's budget, a whole firing worth about one boss hit.
public class AttackV3
{
    public const int Max = 12;

    public AttackRun owner;
    public readonly AttackSprite[] fx = new AttackSprite[Max];
    public readonly ClearTarget[] tgt = new ClearTarget[Max];
    public readonly Collider2D[] col = new Collider2D[Max];
    public readonly AttackLink[] link = new AttackLink[Max];   // Abduct & Hurl: the thin tractor core to each held body
    public readonly Vector3[] pos = new Vector3[Max], from = new Vector3[Max], to = new Vector3[Max];
    public readonly float[] at = new float[Max];
    public readonly int[] phase = new int[Max];
    public readonly int[] n = new int[Max];
    // Proximity Mines: seconds until a mine set off by a neighbour's blast goes (0 = not set off; ShipSignatures2.MineChainLevel)
    public readonly float[] chain = new float[Max];
    // Limpet mines (a boss or elite on screen): the run clock, when each stuck mine blows, and when the next one may
    public readonly float[] fuse = new float[Max];
    public float clock, nextBlow;
    public readonly System.Collections.Generic.List<GameObject> hit2 = new System.Collections.Generic.List<GameObject>(16);
    // Gale Wings' returned shots (a hostile shot the gust turned): position, velocity, drawing.
    public const int ReturnMax = 16;
    public readonly AttackSprite[] rFx = new AttackSprite[ReturnMax];
    public readonly Vector2[] rPos = new Vector2[ReturnMax], rVel = new Vector2[ReturnMax];
    public readonly float[] rAge = new float[ReturnMax];
    public int rCount;
    // Abduct & Hurl while a boss is up (ShipAttacksV3.Grab.cs): the hostile shots the tractor took, held in a swirl over the
    // ship, then thrown back at the boss as one volley. gLive: still held or flying; gBoss: the volley's mark.
    public const int GrabMax = 6;
    public readonly GrabbedShot[] gFx = new GrabbedShot[GrabMax];
    public readonly Vector2[] gFrom = new Vector2[GrabMax], gPos = new Vector2[GrabMax], gVel = new Vector2[GrabMax];
    public readonly bool[] gLive = new bool[GrabMax];
    public int gCount;
    public bool grabbing, thrown;
    public ClearTarget gBoss;
    public AttackSprite eye;
    public float nextPop;        // Arcane Eye: the earliest the next mark may pop (marks pop one after another)
    public bool fallbackDone;    // Arcane Eye: the no-enemy fallback has had its one look
    public int count, resolved;
    public float y0;
    // Boomerang Star: who each star already hit on each leg (index star * 2 + leg), so a boss can take a hit
    // from every star (its 0.25 s hit window paces them) while one star never hits the same target twice a leg.
    public readonly System.Collections.Generic.List<GameObject>[] starHit = MakeStarHit();
    static System.Collections.Generic.List<GameObject>[] MakeStarHit()
    {
        var a = new System.Collections.Generic.List<GameObject>[Max * 2];
        for (int i = 0; i < a.Length; i++) a[i] = new System.Collections.Generic.List<GameObject>(8);
        return a;
    }

    // A fresh firing.
    public void Reset()
    {
        for (int i = 0; i < Max; i++)
        {
            fx[i] = null; tgt[i] = null; col[i] = null; at[i] = 0f; phase[i] = 0; n[i] = 0;
        }
        hit2.Clear();
        for (int i = 0; i < Max; i++) if (link[i] != null) link[i].Hide();
        for (int i = 0; i < starHit.Length; i++) starHit[i].Clear();
        System.Array.Clear(chain, 0, Max);
        System.Array.Clear(fuse, 0, Max);
        clock = nextBlow = 0f;
        for (int i = 0; i < ReturnMax; i++) { rFx[i] = null; rAge[i] = 0f; }
        rCount = 0;
        HideGrabbed();
        gCount = 0;
        grabbing = thrown = false;
        gBoss = null;
        eye = null;
        nextPop = 0f;
        fallbackDone = false;
        count = resolved = 0;
        y0 = 0f;
    }

    // The run is cut off (or ends): its drawings go, anything it was holding is let go.
    public void Release()
    {
        for (int i = 0; i < Max; i++)
        {
            if (fx[i] != null && fx[i].Active && fx[i].Run == owner) fx[i].Stop();
            if (col[i] != null) col[i].enabled = true;
            fx[i] = null; col[i] = null;
            if (link[i] != null) link[i].Hide();
        }
        for (int i = 0; i < ReturnMax; i++)
        {
            if (rFx[i] != null && rFx[i].Active && rFx[i].Run == owner) rFx[i].Stop();
            rFx[i] = null;
        }
        rCount = 0;
        HideGrabbed();
        gCount = 0;
        grabbing = false;
        if (eye != null && eye.Active && eye.Run == owner) eye.Stop();
        eye = null;
    }

    void HideGrabbed()
    {
        for (int i = 0; i < GrabMax; i++) { gLive[i] = false; if (gFx[i] != null) gFx[i].Hide(); }
    }

    public int LiveMines
    {
        get { int c = 0; for (int i = 0; i < Max; i++) if (phase[i] == 1 || phase[i] == 2 || phase[i] == 4) c++; return c; }
    }
}

public partial class ShipAttackRunner
{
    // ARCANE EYE (Paranoid)
    public const float EyeAhead = .7f, MarkDelay = .8f;
    // A detonation also hits everything within EyeBlast (+ half the neighbour's radius, like MineBlast) of the
    // marked target at EyeSplash of the weapon hit. Still-waiting marks are skipped: they take their own full hit.
    public const float EyeBlast = 1.2f, EyeSplash = .5f;
    // The tethers: a mark pops no sooner than EyePopGap after the one before it (they pop in the order they were marked,
    // each tether snapping as its mark goes), and a tether snaps over EyeSnapSeconds.
    public const float EyePopGap = .12f, EyeSnapSeconds = .18f;
    // HEAT WAVE (Solar Fang)
    public const int WaveSegments = 5;
    // BOOMERANG STAR (Ninja)
    public const float StarHalfWidth = 1.9f, StarRadius = .35f;
    // Stars per firing: the base attack throws 2 (one forward, one from the tail); each of the Ninja's four
    // weapon steps (ShipWeaponUpgrades) adds one: 2, 3, 4, 5, 6. The row's `shots` IS the star count.
    public const int StarMin = 2, StarMax = 6;
    // The throws, in the order stars are added. dir: +1 thrown forward from the nose, -1 from the tail
    // backwards; side: which way the ellipse bulges first; wide / tall: scale on StarHalfWidth / half range.
    //   0 front, right, standard   1 rear, left, standard    (the base pair, a pinwheel)
    //   2 front, left, wide+short  3 rear, right, wide+short (the flanks)
    //   4 front, right, narrow+tall  5 rear, left, narrow+tall (reach)
    static readonly float[] StarDir  = { 1f, -1f, 1f, -1f, 1f, -1f };
    static readonly float[] StarSide = { 1f, -1f, -1f, 1f, 1f, -1f };
    static readonly float[] StarWide = { 1f, 1f, 1.6f, 1.6f, .6f, .6f };
    static readonly float[] StarTall = { 1f, 1f, .7f, .7f, 1.3f, 1.3f };
    const float StarEdge = .4f;   // a star stays this far inside the view and the rails
    // PROXIMITY MINES (Saboteur)
    public const int MineCap = 12;
    public const float MineTrigger = .9f, MineBlast = 1.1f, MineLife = 6f, MineFlight = .4f;
    // Two armed mines within MineWireReach are joined by a faint wire (at most MineWireCap on screen); a blowing mine runs
    // its blast along its wires and sets off the mines on them MineChainDelay later (ShipSignatures2). Level 4 (the
    // chain upgrade) lengthens the wires to MineChainReach.
    public const float MineWireReach = 1.6f;
    // LIMPET MINES (a boss or elite is on screen): flight to the hull, a short settle, then one blow per LimpetGap (level 4,
    // the chain upgrade: LimpetChainGap, a faster ripple on visible wires). The gap is never under the boss's hit window
    // (BossConfig.HitInvulnerableSeconds + LimpetWindowPad), so every mine lands as its own hit.
    // MineBossTotal is what a whole firing is worth on a boss in all, split over the firing's mines (the owner can raise it).
    public const float LimpetFlight = .45f, LimpetSettle = .15f, LimpetGap = .4f, LimpetChainGap = .28f, LimpetWindowPad = .03f;
    public const float MineBossTotal = 1f, LimpetScale = .4f;
    public static float LimpetWeight(int shots) { return MineBossTotal / Mathf.Max(1, shots); }
    public static float LimpetBlowGap(int weaponLevel)
    {
        float g = ShipSignatures2.MinesChainAt(weaponLevel) ? LimpetChainGap : LimpetGap;
        return Mathf.Max(g, BossConfig.HitInvulnerableSeconds + LimpetWindowPad);
    }
    public const int MineWireCap = 8;
    // ABDUCT & HURL (UFO)
    public const float HoldAhead = 1.5f, PullSeconds = .5f, HurlSpeed = 15f, HurlRadius = .3f, GroupRadius = 1.8f;
    // GALE WINGS (Dove)
    public const float GustSeconds = .8f, KnockDistance = 3f, KnockSeconds = .4f;
    // a hostile shot the gust turns flies back at ReturnSpeed (a body is shoved KnockDistance over KnockSeconds, ~7.5/s),
    // for at most ReturnSeconds, and crashes into the first thing it meets: ReturnWeight of a hit (the boss:
    // ReturnBossWeight, a whole one; its own hit window still limits it to one hurt per shot)
    public const float ReturnSpeed = 18f, ReturnSeconds = 2.5f, ReturnRadius = .3f, ReturnWeight = .5f, ReturnBossWeight = 1f;
    // ...but one gust's returns (the twins included) take at most this many hearts off a boss in all, measured after the
    // ultimate boss scale (AttackRun.bossCap). Up to ReturnMax returns at 0.75 each could take 12 (user, 2026-11-30: "A cap
    // 3 hearts per gust"). Returns past the cap still fly, crash and pop on the boss, and hit everything else normally.
    public const float ReturnBossHeartsPerGust = 3f;

    static readonly int[] OneShot = ShipFxArt.BurstTicks;

    public static bool IsV3(ShipAttack a)
    {
        return a == ShipAttack.ArcaneEye || a == ShipAttack.HeatWave || a == ShipAttack.BoomerangStar ||
               a == ShipAttack.ProximityMines || a == ShipAttack.AbductHurl || a == ShipAttack.GaleWings;
    }

    // Mines still armed or flying across every slot (the cap).
    public int LiveMines
    {
        get
        {
            int c = 0;
            for (int i = 0; i < runs.Length; i++) if (runs[i] != null && runs[i].v3 != null) c += runs[i].v3.LiveMines;
            return c;
        }
    }

    // ------------------------------------------------------------ start

    void StartV3(AttackRun run, Vector3 nose)
    {
        var l = run.loadout;
        if (run.v3 == null) run.v3 = new AttackV3();
        var v = run.v3;
        v.Reset();
        v.owner = run;
        Rect view = ShipTargets.View();
        switch (l.attack)
        {
            case ShipAttack.ArcaneEye:
                v.eye = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, nose + Vector3.up * EyeAhead,
                    Vector3.one * .9f, 0f, ShipFxArt.LoopTicks, true, 0f, transform,
                    Vector3.up * (noseOffset + EyeAhead), 69).Owned(run);
                break;

            case ShipAttack.HeatWave:
                v.y0 = nose.y;
                break;

            case ShipAttack.BoomerangStar:
                {
                    int stars = Mathf.Min(StarCount(l), AttackV3.Max);
                    for (int j = 0; j < stars; j++)
                    {
                        Vector3 o = StarClamp(StarOrigin(j), view);
                        v.pos[j] = o;
                        v.fx[j] = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, o,
                            Vector3.one * (StarIsRear(j) ? .95f : 1.1f), 0f,
                            ShipFxArt.LoopTicks, true, 0f, null, Vector3.zero, 71).Owned(run);
                    }
                    v.count = stars;
                }
                break;

            case ShipAttack.ProximityMines:
                {
                    int n = Mathf.Min(Mathf.Clamp(l.shots, 1, AttackV3.Max), MineCap - LiveMines);
                    for (int i = 0; i < n; i++)
                    {
                        float a = n <= 1 ? 0f : (i - (n - 1) * .5f) * (70f / (n - 1));
                        float dist = 2.2f + 2.8f * ((i * .618f) % 1f);
                        Vector3 land = nose + Quaternion.Euler(0f, 0f, -a) * Vector3.up * dist;
                        if (view.width < 100f)
                        {
                            land.x = Mathf.Clamp(land.x, view.xMin + .4f, view.xMax - .4f);
                            land.y = Mathf.Min(land.y, view.yMax - .5f);
                        }
                        v.phase[i] = 1;
                        v.from[i] = v.pos[i] = nose;
                        v.to[i] = land;
                        v.at[i] = 0f;
                        v.fx[i] = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, nose, Vector3.one * .6f, 0f,
                            ShipFxArt.LoopTicks, true, 0f, null, Vector3.zero, 70).Owned(run);
                    }
                    var limpetHost = LimpetHost(view, nose);
                    if (limpetHost != null) for (int i = 0; i < n; i++) if (LimpetTakes(limpetHost, i)) Latch(v, i, limpetHost, view);
                    v.count = n;
                    if (n <= 0) run.active = false;
                }
                break;

            case ShipAttack.AbductHurl:
                StartAbduct(run, nose);
                break;

            case ShipAttack.GaleWings:
                StartGale(run, v, nose);
                break;
        }
    }

    // ------------------------------------------------------------- step

    void StepV3(AttackRun run, float dt)
    {
        var v = run.v3;
        if (v == null) { run.active = false; return; }
        switch (run.loadout.attack)
        {
            case ShipAttack.ArcaneEye:       StepEye(run, v); break;
            case ShipAttack.HeatWave:        StepWave(run, v); break;
            case ShipAttack.BoomerangStar:   StepStars(run, v); break;
            case ShipAttack.ProximityMines:  StepMines(run, v, dt); break;
            case ShipAttack.AbductHurl:      StepAbduct(run, v, dt); break;
            case ShipAttack.GaleWings:       StepGale(run, v, dt); break;
        }
    }

    void Burst(AttackRun run, Vector3 at, float size, string strip = null)
    {
        var s = AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, ship, at, Vector3.one * size, 0f,
            OneShot, false, 0f, null, Vector3.zero, 72);
        if (strip != null) s.Strip(strip);
    }

    static bool Special(GameObject go) { return go.TryGetComponent<IShipAttackTarget>(out _); }

    // ------------------------------------------------------- arcane eye

    void StepEye(AttackRun run, AttackV3 v)
    {
        var l = run.loadout;
        Vector3 eyePos = Nose + Vector3.up * EyeAhead;
        float gaze = Mathf.Max(.1f, l.duration);
        float w = 1f / Mathf.Max(1, l.shots);
        float blast = ShipSignatures2.EyeBlastAt(l.weaponLevel);   // grows with the weapon level (Paranoid's signature)
        if (v.count < l.shots && v.count < AttackV3.Max && run.t <= gaze + .05f)
        {
            // the gaze sweeps its cone left to right; whatever it passes over is marked
            float scan = Mathf.Lerp(-l.width, l.width, Mathf.Clamp01(run.t / gaze));
            ShipTargets.Collect(targets);
            for (int i = 0; i < targets.Count && v.count < l.shots; i++)
            {
                var t = targets[i];
                if (t == null || !t.isActiveAndEnabled) continue;
                Vector2 d = t.transform.position - eyePos;
                if (d.y <= 0f || d.magnitude > l.range + t.Radius) continue;
                float bearing = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                if (Mathf.Abs(bearing) > l.width || bearing > scan) continue;
                bool marked = false;
                for (int k = 0; k < v.count; k++) marked |= v.tgt[k] == t;
                if (marked) continue;
                int s = v.count++;
                v.tgt[s] = t;
                v.at[s] = run.t;
                v.fx[s] = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, t.transform.position,
                    Vector3.one * .75f, 0f, ShipFxArt.LoopTicks, true, 0f, t.transform, Vector3.zero, 71).Owned(run).Strip("mark");
            }
        }
        if (!v.fallbackDone && run.t >= gaze) { v.fallbackDone = true; if (v.count == 0) MarkFallback(run, v, eyePos); }
        int kills = 0;
        var lines = Links;
        for (int i = 0; i < v.count; i++)
        {
            if (v.phase[i] != 0) continue;
            var t = v.tgt[i];
            if (t == null || !t.isActiveAndEnabled) { Resolve(v, i); continue; }   // gone already
            if (run.t < Mathf.Max(v.at[i] + MarkDelay, v.nextPop))
            {
                // the tether from the eye to what will blow
                lines.Link(ShipLinkLines.Kind.Tether, eyePos, t.transform.position, 0f, t.Radius * .5f,
                    ShipLinkLines.TetherWidth, ShipLinkLines.TetherColor, .06f, i * 7 + 1);
                continue;
            }
            v.nextPop = run.t + EyePopGap;   // the marks pop one after another
            Vector3 at = t.transform.position;
            lines.Snap(eyePos, at, EyeSnapSeconds);
            Burst(run, at, blast * 2f, "mark");   // the mark burst, sized to the blast so its reach reads
            UltimateAudio.Hit(ship, "mark_pop");
            ShipTargets.Collect(targets);
            for (int k = 0; k < targets.Count; k++)
            {
                var n = targets[k];
                if (n == null || n == t || !n.isActiveAndEnabled || ShipAttackHits.AlreadyHit(n.gameObject) || run.hit.Contains(n.gameObject)) continue;   // a mark that already went off took its own full hit
                bool waiting = false;   // a mark still counting down takes its own full hit instead of a splash
                for (int m = 0; m < v.count && !waiting; m++) waiting = v.phase[m] == 0 && v.tgt[m] == n;
                if (waiting) continue;
                Vector2 d = n.transform.position - at;
                // a boss or an elite keeps the level 0 reach: a bigger blast never stacks extra hits on them
                float r = (Special(n.gameObject) ? EyeBlast : blast) + n.Radius * .5f;
                if (d.sqrMagnitude > r * r) continue;
                if (ShipAttackHits.Hit(n.gameObject, ship, w * EyeSplash, ref run.budget, HitKind.Ultimate)) kills++;
            }
            var markedGo = t.gameObject;   // read before the hit: a kill can destroy it on the spot
            if (ShipAttackHits.Hit(markedGo, ship, w, ref run.budget, HitKind.Ultimate)) kills++;
            run.hit.Add(markedGo);   // later blasts of this firing leave it alone
            Resolve(v, i);
        }
        if (run.t >= gaze + .05f && v.resolved >= v.count)
        {
            Burst(run, eyePos, 1f);
            v.Release();
            run.active = false;
        }
    }

    // Nothing in the gaze's cone (no enemy ahead): the eye marks what hazards are in view instead (rocks, mines, anything
    // the weapons can hit), nearest first, up to its mark count. Each takes the same full hit a normal mark does.
    void MarkFallback(AttackRun run, AttackV3 v, Vector3 eyePos)
    {
        var l = run.loadout;
        ShipTargets.Collect(targets);
        int max = Mathf.Min(l.shots, AttackV3.Max);
        while (v.count < max)
        {
            ClearTarget best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || !t.isActiveAndEnabled || !ShipTargets.IsThreat(t) || t.IsShotHitbox) continue;
                if (t.transform.position.y <= eyePos.y) continue;   // never behind the eye
                bool taken = false;
                for (int k = 0; k < v.count; k++) taken |= v.tgt[k] == t;
                if (taken) continue;
                float sq = ((Vector2)(t.transform.position - eyePos)).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = t; }
            }
            if (best == null) break;
            int s = v.count++;
            v.tgt[s] = best;
            v.at[s] = run.t;
            v.fx[s] = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, best.transform.position,
                Vector3.one * .75f, 0f, ShipFxArt.LoopTicks, true, 0f, best.transform, Vector3.zero, 71).Owned(run).Strip("mark");
        }
    }

    static void Resolve(AttackV3 v, int i)
    {
        v.phase[i] = 3;
        v.resolved++;
        if (v.fx[i] != null && v.fx[i].Active && v.fx[i].Run == v.owner) v.fx[i].Stop();
        v.fx[i] = null;
        v.tgt[i] = null;
    }
}
