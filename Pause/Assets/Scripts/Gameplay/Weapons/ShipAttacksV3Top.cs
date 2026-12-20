using System.Collections.Generic;
using UnityEngine;

// The attack roster v3 verbs of the three top-price hulls and the premium Paragon (the rest of the
// runner is ShipAttacks.cs):
//
//   Ion Lancer   ION LASER      a thin laser leaves the nose and sweeps the screen, burning what it crosses;
//                               firing it clears half the enemy shots on screen, nearest the ship first
//   Jade Phantom FROST NOVA     a frost ring grows over the screen; what it reaches freezes, then shatters
//   Gold Warden  CROWN OF WARDENS fires two random ultimates of other ships from its hull at once (ShipAttacksCrown.cs)
//   Paragon      NUKE           a warhead drops in onto the impact point, blinks and detonates: a red shockwave kills
//                               what it reaches and a mushroom cloud rises behind the action. Its timed mini-warheads (ParagonMissiles) are the small version.
//
// The three top-tier verbs are the cinematic attacks (ShipPowerController): the runner steps on gameplay
// time and the world is never slowed. A red atom's free shot plays the same verb, shortened (AttackRun.quick).
//
// Every hit goes through ShipAttackHits like the other attacks. A boss (or an elite) takes a whole attack as
// roughly one hit: the laser and the nova hit it once per pass / once, the nuke once (but worth NukeBossDamage = 3 health: the one exception), the Crown's guest
// ultimates each take their own share (ShipAttackHits.GuestBoost, UltimateAudit.CrownGuestScale). Everything here is preallocated and pooled; nothing allocates per frame.
public partial class ShipAttackRunner
{
    // ---------------------------------------------------------------- shared

    // One contact: `go` is hit once per `seen` list, a capped target (an elite) taking it in full.
    bool HitOnce(List<GameObject> seen, GameObject go, float weight)
    {
        if (go == null || seen.Contains(go)) return false;
        seen.Add(go);
        float own = weight;
        return ShipAttackHits.Hit(go, ship, weight, ref own, HitKind.Ultimate);
    }

    static bool IsSpecial(GameObject go) { return go.TryGetComponent<IShipAttackTarget>(out _); }

    // How far from `from` the farthest corner of the view is (plus a margin): what an expanding ring has to cover.
    static float FarthestCorner(Vector3 from)
    {
        Rect v = ShipTargets.View();
        if (v.width > 1e4f) return 18f;   // no camera (tests): a generous screen
        float dx = Mathf.Max(Mathf.Abs(v.xMin - from.x), Mathf.Abs(v.xMax - from.x));
        float dy = Mathf.Max(Mathf.Abs(v.yMin - from.y), Mathf.Abs(v.yMax - from.y));
        return Mathf.Sqrt(dx * dx + dy * dy) + .6f;
    }

    static float RayExit(Vector3 o, Vector2 d, Rect view)
    {
        float t = float.MaxValue;
        if (d.y > 1e-4f) t = Mathf.Min(t, (view.yMax + .3f - o.y) / d.y);
        if (d.x > 1e-4f) t = Mathf.Min(t, (view.xMax - o.x) / d.x);
        else if (d.x < -1e-4f) t = Mathf.Min(t, (view.xMin - o.x) / d.x);
        return Mathf.Max(.5f, t);
    }

    void StartTop(AttackRun run, Vector3 nose)
    {
        switch (run.loadout.attack)
        {
            case ShipAttack.IonLaser:       StartIon(run, nose); break;
            case ShipAttack.FrostNova:      StartNova(run); break;
            case ShipAttack.CrownOfWardens: StartCrown(run); break;
            case ShipAttack.Nuke:           StartNuke(run, nose); break;
        }
    }

    void StepTop(AttackRun run, float dt)
    {
        switch (run.loadout.attack)
        {
            case ShipAttack.IonLaser:       StepIon(run); break;
            case ShipAttack.FrostNova:      StepNova(run); break;
            case ShipAttack.CrownOfWardens: StepCrownRun(run); break;
            case ShipAttack.Nuke:           StepNukeRun(run); break;
        }
    }

    // Every frame, whatever the runs are doing: the things the attacks left behind.
    void StepTopObjects(float dt)
    {
        if (frozenCount > 0) StepFrozen(dt);
        if (chilledCount > 0) StepChill(dt);   // Jade Phantom's chill (ShipSignatures2.cs)
        if (warheads != null) StepWarheads(dt);
    }

    // True while a cinematic (top tier) attack still holds the cinematic state.
    public bool CinematicHold
    {
        get
        {
            for (int i = 0; i < runs.Length; i++)
            {
                var r = runs[i];
                if (r != null && r.active && !r.quick && !r.slowDone && ShipLoadoutTable.IsCinematic(r.loadout.attack)) return true;
            }
            return false;
        }
    }

    void StopTop()
    {
        if (frozen != null)
            for (int i = 0; i < frozen.Length; i++) if (frozen[i].on) ReleaseFrozen(frozen[i], true);
        frozenCount = 0;
        StopChill();
        if (warheads != null)
            for (int i = 0; i < warheads.Length; i++)
            {
                var w = warheads[i];
                if (w.sprite != null && w.sprite.Active) w.sprite.Stop();
                if (w.ring != null && w.ring.Active) w.ring.Stop();
                if (w.mush != null && w.mush.Active) w.mush.Stop();
                ReleaseLinks(w);
                w.on = false;
                w.sprite = w.ring = w.mush = null;
            }
    }

    // ============================================================ ION LASER
    //
    // A held laser leaves the nose and SWEEPS from about 70 degrees to one side of straight up to 70 to the
    // other (l.width is the half angle) over l.duration, on the side with more targets first. It reaches the
    // top of the view (never beyond l.range) and stops at the first boss in its way. Everything it crosses
    // is hit once per pass: a burst at the contact. Upgrades: a longer sweep, a second pass back.

    public const float IonBeamHalfWidth = .2f;
    // The beam drawing's thickness (the art strip's height scale; hits use IonBeamHalfWidth): 1.5 reads on a phone, .9 did not.
    public const float IonBeamDrawThick = 1.5f;   // (.9 -> 1.5 is 1.67x)
    public const float IonQuickShare = .6f;   // a free shot sweeps in this share of the time, one pass

    public int IonPasses(AttackRun run) { return run.quick ? 1 : Mathf.Max(1, run.loadout.shots); }
    public float IonPassSeconds(AttackRun run) { return Mathf.Max(.1f, run.loadout.duration * (run.quick ? IonQuickShare : 1f)); }

    // The laser's angle from straight up (right is positive) at `seconds` into a firing.
    public static float IonAngle(float half, int startSide, int pass, float prog)
    {
        float dir = -startSide * (pass % 2 == 0 ? 1f : -1f);
        return -dir * half + dir * 2f * half * Mathf.Clamp01(prog);
    }

    // The share of the enemy shots on screen the ion laser clears the moment it fires, nearest the ship first.
    public const float IonShotClearShare = .5f;

    void StartIon(AttackRun run, Vector3 nose)
    {
        HostileShots.ClearNearestShare(nose, ShipTargets.View(), IonShotClearShare);
        // the side with more targets goes first
        ShipTargets.Collect(targets);
        int left = 0, right = 0;
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] == null) continue;
            if (targets[i].transform.position.x < nose.x) left++; else right++;
        }
        run.hops = left > right ? -1 : 1;
        run.fired = 0;
        run.visual = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, nose, new Vector3(1f, IonBeamDrawThick, 1f), 90f,
            ShipFxArt.LoopTicks, true, 0f, null, Vector3.zero, 69).Owned(run);
        AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, ship, nose, Vector3.one * .45f, 0f,
            ShipFxArt.BurstTicks, false, 0f, transform, Vector3.up * noseOffset, 71);
    }

    void StepIon(AttackRun run)
    {
        var l = run.loadout;
        int passes = IonPasses(run);
        float passSeconds = IonPassSeconds(run);
        if (run.t >= passSeconds * passes) { run.slowDone = true; run.Stop(); return; }
        int pass = Mathf.Min(passes - 1, (int)(run.t / passSeconds));
        if (pass != run.fired) { run.fired = pass; run.hit.Clear(); }   // a new pass can hit everything again
        float angle = IonAngle(l.width, run.hops, pass, (run.t - pass * passSeconds) / passSeconds);
        float rad = angle * Mathf.Deg2Rad;
        Vector2 d = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
        Vector3 nose = Nose;
        Rect view = ShipTargets.View();
        float len = Mathf.Min(l.range, RayExit(nose, d, view));
        ShipTargets.Collect(targets);

        // a boss in the way ends the beam at it
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t == null || !t.isActiveAndEnabled || !ShipTargets.IsBossTarget(t)) continue;
            Vector2 to = t.transform.position - nose;
            float along = Vector2.Dot(to, d);
            if (along <= 0f) continue;
            float side = Mathf.Abs(to.x * d.y - to.y * d.x);
            if (side > IonBeamHalfWidth + t.Radius * .55f) continue;
            len = Mathf.Min(len, Mathf.Max(.6f, along));
        }

        float weight = 1f / passes;
        Vector3 end = nose + (Vector3)(d * len);
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t == null || !t.isActiveAndEnabled || run.hit.Contains(t.gameObject)) continue;
            float reach = IonBeamHalfWidth + t.Radius * .55f;
            if (HostileShots.SegmentDistanceSq(nose, end, t.transform.position) > reach * reach) continue;
            if (Vector2.Dot((Vector2)(t.transform.position - nose), d) > len + t.Radius) continue;
            AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, ship, t.transform.position, Vector3.one * .5f, 0f,
                ShipFxArt.BurstTicks, false, 0f, null, Vector3.zero, 71);
            HitOnce(run.hit, t.gameObject, weight);
        }

        if (ShipSignatures.IonCross(l)) StepIonCross(run, nose, angle, weight);   // signature: the crossing beam

        // the beam itself: art is a horizontal strip, so it is stretched along x and turned onto the line
        if (run.visual != null && run.visual.Active && run.visual.Run == run)
        {
            var b = run.visual.Body;
            b.position = nose + (Vector3)(d * len * .5f);
            b.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            b.localScale = new Vector3(len / .6f, IonBeamDrawThick, 1f);
        }
    }

    // ============================================================ FROST NOVA
    //
    // A thin frost ring grows from the ship over NovaSeconds until it has covered the screen. Everything it
    // reaches FREEZES (FrozenState: movers and brain suspended, its shots on screen cancelled, an ice overlay
    // sized to it) and SHATTERS l.duration later: an ice burst, then the kill. A boss or an elite does not
    // freeze: it takes one hit and the world stalls for a moment. Upgrade: the shatter also hits whatever is
    // within l.width of the shattered one.

    public const float NovaSeconds = 1f;
    public const float NovaQuickShare = .7f;
    public const float CrackSeconds = .33f;     // the crust cracks over the last of the freeze
    public const float ShatterSplashWeight = .5f;
    public const int MaxFrozen = 48;
    // CHAIN REACTION: a shatter freezes every ordinary enemy within ChainRadius (+ the splash upgrades' width) that
    // the run has not caught yet; those shatter ChainLinkSeconds later and pass the ice on in turn. No link limit:
    // the chain ends when a shatter has nobody new in range, or ChainWindowSeconds after the ring finished
    // (a hard stop while enemies keep arriving). Each enemy is caught once per firing (run.hit).
    public const float ChainRadius = 1.5f;          // world units, at level 0
    public const float ChainLinkSeconds = .12f;   // freeze-to-shatter of a chained enemy: the delay between links
    // ICE CRACKS: frozen enemies within IceLinkReach (+ the splash width) of each other are joined by a jagged crack (each one
    // to its nearest frozen neighbour, at most IceLinkCap on screen). When one shatters the crack runs through the frozen
    // enemies linked to it and they shatter IceCrackSeconds later, in a quick chain: the same hits, sooner.
    public const float IceLinkReach = 1.5f, IceCrackSeconds = .12f;
    public const int IceLinkCap = 12;
    public int CrackedLinks { get; private set; }   // frozen enemies a shatter pulled in through a crack (tests)
    public const float ChainWindowSeconds = 6f;   // new links stop this long after the ring has covered the screen
    public int ChainLinks { get; private set; }   // enemies frozen by a shatter so far (tests)
    const float NovaRingArtRadius = .35f;       // the ring drawing's radius in world units at scale 1

    class FrozenEntry
    {
        public bool on, cracking, pulled;
        public GameObject go;
        public ClearTarget target;
        public FrozenState state;
        public AttackSprite overlay;
        public AttackRun run;
        public float t, shatterAt, radius;
    }

    FrozenEntry[] frozen;
    int frozenCount;
    public int FrozenNow { get { return frozenCount; } }
    public int ShatterCount { get; private set; }

    void StartNova(AttackRun run)
    {
        if (frozen == null)
        {
            frozen = new FrozenEntry[MaxFrozen];
            for (int i = 0; i < frozen.Length; i++) frozen[i] = new FrozenEntry();
        }
        run.point = new Vector3(FarthestCorner(transform.position), 0f, 0f);
        run.visual = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, transform.position, Vector3.one * .3f, 0f,
            HoldTicks, true, 0f, null, Vector3.zero, 66).Strip("attack", 7, true).Owned(run);
    }

    static readonly int[] HoldTicks = { 1000 };   // one drawing held

    void StepNova(AttackRun run)
    {
        float seconds = NovaSeconds * (run.quick ? NovaQuickShare : 1f);
        float maxR = run.point.x;
        float p = Mathf.Clamp01(run.t / seconds);
        float r = maxR * p;
        Vector3 center = transform.position;
        bool growing = run.t < seconds;

        if (run.visual != null && run.visual.Active && run.visual.Run == run)
        {
            run.visual.Body.position = center;
            run.visual.Body.localScale = Vector3.one * Mathf.Max(.3f, r / NovaRingArtRadius);
            run.visual.SetColor(new Color(1f, 1f, 1f, 1f - .6f * p));
        }
        if (growing)
        {
            HostileShots.ClearWithin(center, r);
            ShipTargets.Collect(targets);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || !t.isActiveAndEnabled || run.hit.Contains(t.gameObject)) continue;
                Vector2 dv = t.transform.position - center;
                float reach = r + t.Radius * .5f;
                if (dv.sqrMagnitude > reach * reach) continue;
                if (IsSpecial(t.gameObject))
                {
                    // bosses and elites don't freeze: one hit
                    HitOnce(run.hit, t.gameObject, 1f);
                    continue;
                }
                if (Freeze(run, t)) run.hit.Add(t.gameObject);
            }
        }
        else
        {
            if (run.visual != null) { if (run.visual.Active && run.visual.Run == run) run.visual.Stop(); run.visual = null; }
            if (!HasFrozenOf(run)) { run.slowDone = true; run.Stop(); }
        }
    }

    bool HasFrozenOf(AttackRun run)
    {
        if (frozen == null) return false;
        for (int i = 0; i < frozen.Length; i++) if (frozen[i].on && frozen[i].run == run) return true;
        return false;
    }

    bool Freeze(AttackRun run, ClearTarget t, float shatterIn = -1f)
    {
        FrozenEntry e = null;
        for (int i = 0; i < frozen.Length; i++) if (!frozen[i].on) { e = frozen[i]; break; }
        if (e == null) return false;
        var st = FrozenState.Freeze(t.gameObject);
        if (st == null) return false;
        e.on = true;
        e.cracking = false;
        e.pulled = false;
        e.go = t.gameObject;
        e.target = t;
        e.state = st;
        e.run = run;
        e.t = 0f;
        e.radius = t.Radius;
        e.shatterAt = shatterIn >= 0f ? shatterIn : Mathf.Max(.3f, run.loadout.duration * (run.quick ? NovaQuickShare : 1f));
        e.cracking = shatterIn >= 0f;   // a chained link is too short to crack: it just shatters
        frozenCount++;
        e.overlay = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, t.transform.position,
            Vector3.one * Mathf.Max(.7f, e.radius * 2.6f), 0f, ShipFxArt.LoopTicks, true, 0f, t.transform, Vector3.zero, 67)
            .Strip("attack_ice", 0, true);
        return true;
    }

    void ReleaseFrozen(FrozenEntry e, bool thaw)
    {
        if (!e.on) return;
        e.on = false;
        if (e.overlay != null && e.overlay.Active) e.overlay.Stop();
        e.overlay = null;
        if (thaw && e.state != null) e.state.Thaw();
        e.state = null;
        e.go = null;
        e.target = null;
        frozenCount = Mathf.Max(0, frozenCount - 1);
    }

    void DrawIceLinks()
    {
        var lines = Links;
        int drawn = 0;
        for (int i = 0; i < frozen.Length && drawn < IceLinkCap; i++)
        {
            var e = frozen[i];
            if (!e.on || e.go == null) continue;
            float reach = IceLinkReach + (e.run != null ? e.run.loadout.width : 0f);
            int best = NearestFrozen(i, reach);
            if (best < 0) continue;
            if (best < i && NearestFrozen(best, reach) == i) continue;   // the pair is drawn from the lower index
            var o = frozen[best];
            if (lines.Link(ShipLinkLines.Kind.Ice, e.go.transform.position, o.go.transform.position, e.radius * .5f, o.radius * .5f,
                    ShipLinkLines.IceWidth, ShipLinkLines.IceColor, .1f, i * 11 + best)) drawn++;
        }
    }

    int NearestFrozen(int i, float reach)
    {
        var e = frozen[i];
        int best = -1;
        float bestSq = reach * reach;
        for (int j = 0; j < frozen.Length; j++)
        {
            var o = frozen[j];
            if (j == i || !o.on || o.go == null) continue;
            float sq = ((Vector2)(o.go.transform.position - e.go.transform.position)).sqrMagnitude;
            if (sq <= bestSq) { bestSq = sq; best = j; }
        }
        return best;
    }

    // A shatter at `at` runs its crack to the frozen enemies near it: they shatter IceCrackSeconds from now.
    void CrackThrough(FrozenEntry from, Vector3 at, float reach)
    {
        var lines = Links;
        for (int j = 0; j < frozen.Length; j++)
        {
            var o = frozen[j];
            if (o == from || !o.on || o.pulled || o.go == null) continue;
            Vector3 p = o.go.transform.position;
            if (((Vector2)(p - at)).sqrMagnitude > reach * reach) continue;
            o.pulled = true;
            o.cracking = true;
            o.shatterAt = Mathf.Min(o.shatterAt, o.t + IceCrackSeconds);
            CrackedLinks++;
            lines.Crack(at, p, IceCrackSeconds);
        }
    }

    void StepFrozen(float dt)
    {
        DrawIceLinks();
        for (int i = 0; i < frozen.Length; i++)
        {
            var e = frozen[i];
            if (!e.on) continue;
            // destroyed (shot down by something else) or despawned: nothing left to shatter
            if (e.go == null || e.target == null || !e.target.isActiveAndEnabled || !e.go.activeInHierarchy)
            {
                // a pooled enemy returned to its pool (inactive, still alive) must not keep its stale frozen state
                ReleaseFrozen(e, e.go != null);
                continue;
            }
            e.t += dt;
            if (!e.cracking && e.t >= e.shatterAt - CrackSeconds)
            {
                e.cracking = true;
                if (e.overlay != null && e.overlay.Active) e.overlay.Stop();
                e.overlay = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, e.go.transform.position,
                    Vector3.one * Mathf.Max(.7f, e.radius * 2.6f), 0f, ShipFxArt.BurstTicks, false, 0f, e.go.transform,
                    Vector3.zero, 67).Strip("attack_ice", 8, false);
            }
            if (e.t >= e.shatterAt) Shatter(e);
        }
    }

    void Shatter(FrozenEntry e)
    {
        Vector3 at = e.go.transform.position;
        float splash = e.run != null ? e.run.loadout.width : 0f;
        var go = e.go;
        var run = e.run;
        float radius = e.radius;
        var shattered = e;
        ReleaseFrozen(e, false);
        ShatterCount++;
        UltimateAudio.Hit(ship, "shatter");
        if (run != null && run.active) CrackThrough(shattered, at, IceLinkReach + splash);
        AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, ship, at, Vector3.one * Mathf.Max(.8f, radius * 2.6f), 0f,
            ShipFxArt.BurstTicks, false, 0f, null, Vector3.zero, 71);
        ShipAttackHits.Hit(go, ship, HitKind.Ultimate);
        if (run != null && run.active) ChainFrom(at, splash, run);
        if (splash > 0f)
        {
            ShipTargets.Collect(targets);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || !t.isActiveAndEnabled || t.gameObject == go) continue;
                Vector2 dv = t.transform.position - at;
                float reach = splash + t.Radius * .5f;
                if (dv.sqrMagnitude > reach * reach) continue;
                if (run != null) HitOnce(run.hit, t.gameObject, ShatterSplashWeight);
                else ShipAttackHits.Hit(t.gameObject, ship, HitKind.Ultimate);
            }
            // Jade Phantom's chill (level 2+): what stands just outside the splash stops for a moment
            ChillAround(at, splash, run != null ? run.loadout : loadout);
        }
    }

    // The chain reaction: freezes what the run has not caught within reach of a shatter at `at`. A boss or an elite
    // takes the splash's half hit once (run.hit) and does not pass the chain on. Cost: one pass over the screen's
    // targets per shatter, and shatters are ChainLinkSeconds apart.
    void ChainFrom(Vector3 at, float splash, AttackRun run)
    {
        if (run.t > NovaSeconds * (run.quick ? NovaQuickShare : 1f) + ChainWindowSeconds) return;
        float range = ChainRadius + splash;
        ShipTargets.Collect(targets);
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t == null || !t.isActiveAndEnabled || ShipAttackHits.AlreadyHit(t.gameObject)) continue;
            Vector2 dv = t.transform.position - at;
            float reach = range + t.Radius * .5f;
            if (dv.sqrMagnitude > reach * reach) continue;
            if (run.hit.Contains(t.gameObject) || FrozenByNova(t.gameObject)) continue;
            if (IsSpecial(t.gameObject)) { HitOnce(run.hit, t.gameObject, ShatterSplashWeight); continue; }
            if (Freeze(run, t, ChainLinkSeconds)) { run.hit.Add(t.gameObject); ChainLinks++; Links.Crack(at, t.transform.position, ChainLinkSeconds); }
        }
    }

    // ================================================================ NUKE
    //
    // A warhead leaves the nose and flies up to ~55% of the screen height (or towards the densest cluster),
    // blinks its fuse (l.duration), detonates: a core flash, a red shockwave ring and a mushroom cloud; the ring grows to cover the
    // screen and kills every non-boss target as the ring reaches it. The boss and elites take one hit each.
    // The premium hull's timed mini-warheads (FireMiniWarheads) are the
    // same thing small: straight ahead, detonating at MiniRange with a MiniRadius shockwave.

    public const float MiniRange = 4f, MiniRadius = 1.4f, MiniSpeed = 16f, MiniStagger = .12f, MiniSpread = .35f;
    // Room for every warhead that can be up at once: two nukes pulled back to back (PULL BACK fires every banked charge
    // at once, 2 x 2 at the top level), a red atom's free nuke (2) and a premium mini volley (up to 5) = 11. A nuke that
    // found no free warhead would end at once and waste its charge.
    public const int MaxWarheads = 12;
    // Every warhead, big or small, is SEEN falling nose-down onto its impact point for this long before it
    // detonates (damage lands on the detonation). Independent of the loadout's speed so it is never a blink.
    public const float FallSeconds = .4f, MiniFallSeconds = .3f, FallHeight = 3.2f, MiniFallHeight = 1.6f;
    public const float FallRotation = 180f;   // the warhead drawing points up; turned over it falls nose first
    static readonly int[] ShockTicks = { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };   // all 16 cells, one animation
    // Mean radius of the shockwave drawing per cell, as a share of its full radius (measured from the art).
    static readonly float[] ShockRadius =
        { .13f, .18f, .27f, .36f, .50f, .59f, .68f, .70f, .80f, .84f, .90f, .95f, .96f, .97f, 1f, 1f };
    const float ShockArtRadius = .39f;
    public const float MushroomSize = 3.6f, MushroomAlpha = .8f;
    const int MushroomFadeCells = 3;   // the last cell still has faint smoke: fade to nothing over the last three   // the drawing's full ring radius in world units at scale 1

    public static float ShockFrac(float seconds)
    {
        float f = Mathf.Clamp(seconds / WeaponArt.Tick, 0f, ShockRadius.Length - 1f);
        int a = (int)f;
        int b = Mathf.Min(a + 1, ShockRadius.Length - 1);
        return Mathf.Lerp(ShockRadius[a], ShockRadius[b], f - a);
    }

    public const float NukeRingAlphaAtEdge = .3f;
    public static float NukeRingAlpha(float frac) { return Mathf.Lerp(1f, NukeRingAlphaAtEdge, Mathf.Clamp01(frac)); }

    public static float ShockSeconds { get { return WeaponArt.Seconds(ShockTicks); } }

    class Warhead
    {
        public bool on, mini;
        public int stage;   // 0 waiting, 1 flying, 2 fuse, 3 shockwave
        public AttackRun run;
        public AttackSprite sprite, ring, mush;
        public int ringGen, mushGen;   // AttackSprite.Generation at detonation: a recycled sprite is not ours any more
        public LinkLine trail, spark;   // the faint path behind the falling warhead, the flicker at its impact point
        public float bow;
        public Vector3 from, to, center;
        public bool fell;
        public float t, delay, flight, fuse, maxRadius, weight, bossWeight;
        public readonly List<GameObject> hit = new List<GameObject>(24);
    }

    Warhead[] warheads;
    public int Detonations { get; private set; }
    public int MiniDetonations { get; private set; }
    public int WarheadFalls { get; private set; }   // falling-warhead sprites spawned (every detonation has one first)
    public int FallsShown { get; private set; }     // detonations that were preceded by a visible fall
    public int WarheadsNow { get { int n = 0; if (warheads != null) for (int i = 0; i < warheads.Length; i++) if (warheads[i].on) n++; return n; } }

    Warhead FreeWarhead()
    {
        if (warheads == null)
        {
            warheads = new Warhead[MaxWarheads];
            for (int i = 0; i < warheads.Length; i++) warheads[i] = new Warhead();
        }
        for (int i = 0; i < warheads.Length; i++) if (!warheads[i].on) return warheads[i];
        return null;
    }

    void StartNuke(AttackRun run, Vector3 nose)
    {
        var l = run.loadout;
        var w = FreeWarhead();
        if (w == null) { run.Stop(); return; }
        Rect view = ShipTargets.View();
        float topY = view.width > 1e4f ? nose.y + 6f : Mathf.Lerp(view.yMin, view.yMax, l.range);
        topY = Mathf.Max(topY, nose.y + 2f);
        float x = nose.x;
        // the densest cluster, if there is one worth the trip
        ShipTargets.Collect(targets);
        int best = 1;
        for (int i = 0; i < targets.Count; i++)
        {
            var a = targets[i];
            if (a == null || !a.isActiveAndEnabled) continue;
            if (ShipTargets.IsBossTarget(a)) { x = a.transform.position.x; best = int.MaxValue; break; }
            int n = 0;
            for (int j = 0; j < targets.Count; j++)
                if (targets[j] != null && ((Vector2)(targets[j].transform.position - a.transform.position)).sqrMagnitude < 2.5f * 2.5f) n++;
            if (n > best) { best = n; x = a.transform.position.x; }
        }
        w.on = true;
        w.mini = false;
        w.stage = 1;
        w.run = run;
        w.to = new Vector3(Mathf.Clamp(x, view.xMin + .8f, view.xMax - .8f), topY, 0f);
        // the bomb drops in from above the impact point (the muzzle puff below marks the launch at the nose)
        w.from = w.to + Vector3.up * (view.width > 1e4f ? FallHeight : Mathf.Min(FallHeight + 2.5f, Mathf.Max(FallHeight, view.yMax + .6f - topY)));
        w.t = 0f;
        w.delay = 0f;
        w.flight = FallSeconds;
        w.fell = false;
        w.fuse = l.duration * (run.quick ? .7f : 1f);
        w.weight = ShipSignaturesG3.NukeWarheadWeight(l.weaponLevel);
        w.bossWeight = ShipSignaturesG3.NukeBossWeight(l.weaponLevel);
        w.hit.Clear();
        AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, ship, nose, Vector3.one * .4f, 0f,
            ShipFxArt.BurstTicks, false, 0f, transform, Vector3.up * noseOffset, 71);
        SpawnFalling(w, .6f);
        // Paragon signature (top level): a second full warhead drops a moment later, on the other side of the first
        // (ShipSignaturesG3); the two share the nuke's boss damage.
        if (ShipSignaturesG3.NukeWarheads(l.weaponLevel) < 2) return;
        var w2 = FreeWarhead();
        if (w2 == null) return;
        float mid = (view.xMin + view.xMax) * .5f;
        float x2 = Mathf.Clamp(w.to.x + (w.to.x > mid ? -1f : 1f) * ShipSignaturesG3.NukeSecondOffset, view.xMin + .8f, view.xMax - .8f);
        w2.on = true;
        w2.mini = false;
        w2.stage = 0;
        w2.run = run;
        w2.to = new Vector3(x2, w.to.y, 0f);
        w2.from = w2.to + (w.from - w.to);
        w2.t = 0f;
        w2.delay = ShipSignaturesG3.NukeSecondDelay;
        w2.flight = FallSeconds;
        w2.fell = false;
        w2.sprite = null;
        w2.fuse = w.fuse;
        w2.weight = w.weight;
        w2.bossWeight = w.bossWeight;
        w2.hit.Clear();
    }

    // The falling warhead drawing (nose down), at its start point. The one place a warhead sprite is made.
    void SpawnFalling(Warhead w, float size)
    {
        if (w.trail != null) w.trail.Stop();
        w.trail = null;
        w.bow = ((int)(w.to.x * 7f) & 1) == 0 ? FxLinks.TrailBow : -FxLinks.TrailBow;   // arc either way, by where it lands
        w.sprite = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, w.from, Vector3.one * size, FallRotation,
            ShipFxArt.LoopTicks, true, 0f, null, Vector3.zero, 69).Owned(w.run);
        w.fell = true;
        WarheadFalls++;
    }

    static void ReleaseLinks(Warhead w)
    {
        if (w.trail != null) w.trail.Stop();
        if (w.spark != null) w.spark.Stop();
        w.trail = w.spark = null;
    }

    // The faint curved trail behind a falling warhead (it follows the warhead), and, for the last SparkLead
    // seconds before impact (and through the nuke's fuse), a short flickering spark at the impact point.
    void ShowWarheadLinks(Warhead w, Vector3 p, float secondsToImpact)
    {
        Vector3 tail = Vector3.Lerp(p, w.from, Mathf.Clamp01(FxLinks.TrailLength / Mathf.Max(.01f, (w.from - p).magnitude)));
        if (w.trail == null || !w.trail.Active) w.trail = FxLinks.MissileTrail(ship, tail, p, w.bow);
        else w.trail.MoveTrail(tail, p, w.bow);
        if (secondsToImpact <= FxLinks.SparkLead && (w.spark == null || !w.spark.Active))
            w.spark = FxLinks.ImpactSpark(ship, w.to);
    }

    // Test hooks: warhead i's drawn position and its trail (null when it has none right now).
    public bool WarheadLinks(int i, out Vector3 warheadAt, out LinkLine trail, out LinkLine spark)
    {
        warheadAt = Vector3.zero; trail = spark = null;
        if (warheads == null || i < 0 || i >= warheads.Length || !warheads[i].on) return false;
        var w = warheads[i];
        if (w.sprite != null && w.sprite.Active) warheadAt = w.sprite.Body.position;
        trail = w.trail; spark = w.spark;
        return w.sprite != null && w.sprite.Active;
    }

    void StepNukeRun(AttackRun run)
    {
        if (warheads != null)
            for (int i = 0; i < warheads.Length; i++) if (warheads[i].on && warheads[i].run == run) return;
        run.slowDone = true;
        run.Stop();
    }

    // A premium hull's timed mini-warheads (ParagonMissiles): `count` small warheads, one after another and a
    // little apart, straight ahead from the nose; each detonates at MiniRange with a MiniRadius shockwave.
    // Their own run (budget, hit lists), never one of the attack slots. Returns how many left; 0 (and nothing
    // launched) when there is nothing on screen to hit.
    public int MiniVolleys { get; private set; }
    AttackRun miniRun;

    public int FireMiniWarheads(int count)
    {
        if (count <= 0) return 0;
        if (runs[0] == null) Setup(ship);
        ShipTargets.Collect(targets);
        if (targets.Count == 0) return 0;
        if (miniRun == null) miniRun = new AttackRun();
        miniRun.Begin(loadout, ship, Time.unscaledTime);
        miniRun.active = false;
        Vector3 nose = Nose;
        int launched = 0;
        for (int i = 0; i < count; i++)
        {
            var w = FreeWarhead();
            if (w == null) break;
            Vector3 from = nose + Vector3.right * ((i - (count - 1) * .5f) * MiniSpread);
            w.on = true;
            w.mini = true;
            w.stage = 0;
            w.run = miniRun;
            w.to = from + Vector3.up * MiniRange;
            w.from = w.to + Vector3.up * MiniFallHeight;
            w.fell = false;
            w.t = 0f;
            w.delay = i * MiniStagger;
            w.flight = MiniFallSeconds;
            w.fuse = 0f;
            w.weight = 1f / count;
            w.bossWeight = w.weight;   // a mini-warhead is not the nuke: one firing is still about one boss hit
            w.maxRadius = MiniRadius;
            w.hit.Clear();
            w.sprite = null;
            launched++;
        }
        if (launched > 0)
        {
            MiniVolleys++;
            AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, ship, nose, Vector3.one * .4f, 0f,
                ShipFxArt.BurstTicks, false, 0f, transform, Vector3.up * noseOffset, 71);
        }
        return launched;
    }

    void StepWarheads(float dt)
    {
        for (int i = 0; i < warheads.Length; i++)
        {
            var w = warheads[i];
            if (!w.on) continue;
            w.t += dt;
            switch (w.stage)
            {
                case 0:
                    if (w.t < w.delay) break;
                    w.stage = 1;
                    w.t = 0f;
                    SpawnFalling(w, w.mini ? .3f : .6f);
                    break;
                case 1:
                    {
                        float k = Mathf.Clamp01(w.t / w.flight);
                        float e = k * k;   // gravity: it speeds up as it drops
                        Vector3 p = Vector3.Lerp(w.from, w.to, e);
                        if (w.sprite == null && !w.fell) SpawnFalling(w, w.mini ? .3f : .6f);   // never skip the fall
                        if (w.sprite != null && w.sprite.Active) w.sprite.Body.position = p;
                        if (k < 1f) { ShowWarheadLinks(w, p, w.flight - w.t); break; }
                        if (w.trail != null) { w.trail.Stop(); w.trail = null; }
                        w.center = w.to;
                        w.t = 0f;
                        if (w.fuse > 0f) w.stage = 2; else Detonate(w);
                    }
                    break;
                case 2:
                    if (w.spark == null || !w.spark.Active) w.spark = FxLinks.ImpactSpark(ship, w.to);   // the nuke's fuse: the impact point flickers
                    // the fuse: the warhead blinks, faster as it burns down
                    if (w.sprite != null && w.sprite.Active)
                    {
                        float rate = Mathf.Lerp(8f, 22f, w.t / w.fuse);
                        w.sprite.SetColor(((int)(w.t * rate) & 1) == 0 ? Color.white : new Color(1f, 1f, 1f, .3f));
                    }
                    if (w.t >= w.fuse) Detonate(w);
                    break;
                default:
                    StepShockwave(w);
                    break;
            }
        }
    }

    void Detonate(Warhead w)
    {
        if (!w.fell) SpawnFalling(w, w.mini ? .3f : .6f);   // belt and braces: no detonation without a fall
        FallsShown++;
        if (w.sprite != null && w.sprite.Active) w.sprite.Stop();
        w.sprite = null;
        ReleaseLinks(w);
        w.stage = 3;
        w.t = 0f;
        if (!w.mini) { w.maxRadius = FarthestCorner(w.center); UltimateAudio.Hit(ship, "detonate"); }
        float scale = w.maxRadius / ShockArtRadius;
        // Paragon signature: a bigger core flash and mushroom from the mild level (ShipSignaturesG3)
        float blast = w.mini || w.run == null ? 1f : ShipSignaturesG3.NukeBlastScale(w.run.loadout.weaponLevel);
        AttackPool.Sprite().Play(AttackSprite.Source.AttackBurst, ship, w.center, Vector3.one * (w.mini ? .7f : 1.6f * blast), 0f,
            ShipFxArt.BurstTicks, false, 0f, null, Vector3.zero, 71);
        w.ring = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, w.center, Vector3.one * scale, 0f,
            ShockTicks, false, 0f, null, Vector3.zero, 70).Strip("attack_shockwave", 0, true);
        w.ringGen = w.ring.Generation;
        w.mush = null;
        if (!w.mini)
        {
            // the mushroom cloud: the one deliberate exception to the restraint rule (the cheat ship). Its stem
            // base is the bottom-centre of the cell, so it stands on the detonation point; behind enemies and
            // shots (their sorting orders start at 2) and at 0.8 alpha, so it never hides a threat.
            w.mush = AttackPool.Sprite().Play(AttackSprite.Source.AttackLoop, ship, w.center + Vector3.up * MushroomSize * blast * .5f,
                Vector3.one * MushroomSize * blast, 0f, ShockTicks, false, 0f, null, Vector3.zero, 1)
                .Strip("attack_mushroom", 0, false).Alpha(MushroomAlpha);
            w.mushGen = w.mush.Generation;
        }
        if (w.mini) MiniDetonations++;
        else
        {
            Detonations++;
            CameraKick.Kick(.04f);
        }
    }

    void StepShockwave(Warhead w)
    {
        float r = w.maxRadius * ShockFrac(w.t);
        if (!w.mini) HostileShots.ClearWithin(w.center, r);
        // The shockwave drawing is a ring with a hot fill: at full radius it covers the whole frame. It thins as it
        // grows (NukeRingAlphaAtEdge of its strength at the full radius) so the screen stays readable.
        if (!w.mini && w.ring != null && w.ring.Active && w.ring.Generation == w.ringGen) w.ring.SetColor(new Color(1f, 1f, 1f, NukeRingAlpha(ShockFrac(w.t))));
        if (w.mush != null && w.mush.Active && w.mush.Generation == w.mushGen)
        {
            int cell = Mathf.Min(ShockTicks.Length - 1, (int)(w.t / WeaponArt.Tick));
            float k = Mathf.Clamp01((ShockTicks.Length - cell) / (float)(MushroomFadeCells + 1));
            w.mush.SetColor(new Color(1f, 1f, 1f, k));
        }
        ShipTargets.Collect(targets);
        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (t == null || !t.isActiveAndEnabled || w.hit.Contains(t.gameObject)) continue;
            Vector2 dv = t.transform.position - w.center;
            float reach = r + t.Radius * .5f;
            if (dv.sqrMagnitude > reach * reach) continue;
            // The nuke's one heavy hit on a boss (NukeBossDamage, shared by its warheads). If the boss's hit window
            // blocks it, it stays pending (not in w.hit) and lands as soon as the window closes, while the ring lasts.
            if (!w.mini && t.TryGetComponent<IBossAttackTarget>(out var boss))
            {
                if (ShipAttackHits.HitBoss(boss, ship, w.bossWeight, t.transform.position)) w.hit.Add(t.gameObject);
                continue;
            }
            HitOnce(w.hit, t.gameObject, w.weight);
        }
        if (w.t < ShockSeconds) return;
        if (w.ring != null && w.ring.Active && w.ring.Generation == w.ringGen) w.ring.Stop();
        if (w.mush != null && w.mush.Active && w.mush.Generation == w.mushGen) w.mush.Stop();
        w.ring = w.mush = null;
        w.on = false;
    }
}

// A hazard held frozen: its movers, its brain (so it neither flies nor shoots) and its tumble are switched
// off and switched back on by Thaw(), so the scripts are suspended, not broken. Reusable by anything that
// wants a "frozen" state (Frost Nova today). Safe by construction:
//   * destroyed or despawned while frozen: nothing to restore (the components went with it);
//   * the freezer vanishing (the ship died, the scene changed): a failsafe thaws it after FailSafeSeconds of
//     gameplay time, so nothing can stay frozen for good.
// Bosses and elites are never frozen (they take a hit instead): Freeze refuses an IShipAttackTarget.
[DisallowMultipleComponent]
public class FrozenState : MonoBehaviour
{
    public const float FailSafeSeconds = 4f;

    readonly Behaviour[] held = new Behaviour[6];
    int heldCount;
    float left;

    public bool IsFrozen { get; private set; }

    public static bool CanFreeze(GameObject go)
    {
        return go != null && !go.TryGetComponent<IShipAttackTarget>(out _);
    }

    // Freezes `go` (null if it can't be). Freezing a frozen hazard just refreshes the failsafe.
    public static FrozenState Freeze(GameObject go, float failSafe = FailSafeSeconds)
    {
        if (!CanFreeze(go)) return null;
        FrozenState st;
        if (!go.TryGetComponent(out st)) st = go.AddComponent<FrozenState>();
        st.Hold(failSafe);
        return st;
    }

    // Already frozen: just push the failsafe out (what Freeze does to a frozen hazard).
    public void Refresh(float failSafe) { left = failSafe; }

    void Hold(float failSafe)
    {
        left = failSafe;
        if (IsFrozen) return;
        IsFrozen = true;
        heldCount = HazardMovers.Disable(gameObject, held, 0);
        heldCount = Suspend(GetComponent<EnemyBrain>(), heldCount);
        heldCount = Suspend(GetComponent<AsteroidSpin>(), heldCount);
    }

    int Suspend(Behaviour b, int count)
    {
        if (b == null || !b.enabled || count >= held.Length) return count;
        b.enabled = false;
        held[count] = b;
        return count + 1;
    }

    // Switches everything it held back on (a component that has since been destroyed is skipped).
    public void Thaw()
    {
        for (int i = 0; i < heldCount; i++)
        {
            if (held[i] != null) held[i].enabled = true;
            held[i] = null;
        }
        heldCount = 0;
        IsFrozen = false;
    }

    void Update()
    {
        if (!IsFrozen) return;
        left -= ShipAttackRunner.ScaledDelta();
        if (left <= 0f) Thaw();
    }
}
