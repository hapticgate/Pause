using UnityEngine;

// ELITES CRASH INTO THE CANNONS (user, 2026-11-30: "when we kill elites elites should crash down into the cannons to disable
// them"; and again: "when elites are shot down they shrink in size and fly down into the cannon and crash into the cannon
// while smoking and cause cannons to disable as part of the process"). GroundCannonTuning has the knobs.
//
// WHO FALLS. Every elite the PILOT shoots down (PilotKill: a shell's, a rail's or a crash's kill does not count) while
// the cannons are up -- the low pass, or the dive once they have been seeded -- falls as a wreck. With a live cannon on
// screen it rolls GroundCannonTuning.EliteCannonKillChance (about 40%, user 2026-12-13; it was a sure thing before) on the
// wrecks' own seeded stream (SeedWreckRoll): a hit goes for a cannon -- the nearest to where it was shot down, one ahead of the ship preferred, one that
// another wreck is already falling onto only when there is no other. It falls to open ground only when no live cannon is
// on screen, or when its roll missed (the cannon fights on). (It was rare before: a wreck only went for a cannon within 1.7 u of where it would have fallen on its own,
// and the cannons are few and far apart -- AltitudeLowPassTest.WreckOdds measures it.)
//
// HOW IT READS. Its own hull, darkened, over WreckSeconds: shrinking away from the camera, spinning, a fire flickering on
// it and a thick trail of smoke with embers behind it, on a curve -- out along its momentum and bowed to the side first,
// then hooking in onto the gun (which rides the ground: the curve's end follows it). On the cannon: a large blast, a
// camera kick, the explosion's sound; the cannon is charred, knocked askew, scorched round and smoking for the rest of the
// pass, and it neither turns nor fires again. The elite's own death goes small for it (EliteDeath: no break-up, no
// debris, no death strip -- the hull is what falls). Everything pooled: a kill, a fall and a crash allocate nothing.
// The pilot's weapons never see the cannons: nothing here has a collider.
public static partial class GroundCannons
{
    struct WreckState
    {
        public bool on;
        public float t, spin, deg, size, bow;
        public float restSeconds;           // its fall's length (WreckSeconds; shorter after a change of cannon)
        public Vector2 from, carry, fall;   // where it was shot down, its momentum's pull, where it would come down on its own
        public Vector2 aim;                 // where its cannon is (kept: a cannon that leaves still has a place to land)
        public int target;                  // the cannon it falls onto (-1: none)
        public float smokeIn;
        public string world;
    }

    // a puff of a wreck's smoke trail or of a dead cannon's smoke
    struct TrailState
    {
        public bool on, hot, ride;
        public float age, life, r0, r1, alpha;
        public Vector2 at, vel;
    }

    static readonly WreckState[] wrecks = new WreckState[GroundCannonTuning.Wrecks];
    static readonly SpriteRenderer[] wreckSr = new SpriteRenderer[GroundCannonTuning.Wrecks];
    static readonly SpriteRenderer[] fireSr = new SpriteRenderer[GroundCannonTuning.Wrecks];
    static readonly TrailState[] trail = new TrailState[GroundCannonTuning.TrailPuffs];
    static readonly SpriteRenderer[] trailSr = new SpriteRenderer[GroundCannonTuning.TrailPuffs];
    static bool hooked;
    static EliteShip fallingFrom;           // the last elite whose hull went down as a wreck (EliteDeath asks)

    public static int WrecksFlying { get { int n = 0; for (int i = 0; i < wrecks.Length; i++) if (wrecks[i].on) n++; return n; } }
    public static int CannonsWrecked { get; private set; }       // cannons a wreck has come down on (tests)
    public static int WreckGroundCrashes { get; private set; }   // wrecks that came down on open ground
    public static int WrecksStarted { get; private set; }        // wrecks that began to fall
    public static int LastWreckTarget { get; private set; } = -1;
    public static int WreckRolls { get; private set; }           // pilot kills that rolled for a cannon (one was on screen)
    public static int WreckRollMisses { get; private set; }      // ... and missed: they crashed on open ground, the cannon lives
    // THE ROLL: the share of pilot kills with a live cannon on screen that go down onto it (EliteCannonKillChance); tests may
    // override it (1: the old sure thing, for the tests of where a wreck lands). Its own stream, seeded: placement's rng is untouched.
    public static System.Func<float> CannonKillChanceOverride;
    public static float CannonKillChance { get { return CannonKillChanceOverride != null ? CannonKillChanceOverride() : GroundCannonTuning.EliteCannonKillChance; } }
    static System.Random wreckRng = new System.Random(System.Environment.TickCount);
    public static void SeedWreckRoll(int seed) { wreckRng = new System.Random(seed); }
    public static void ResetWreckRollCounters() { WreckRolls = 0; WreckRollMisses = 0; }
    // Tests: the roll a pilot's kill with a cannon on screen makes (the same stream and counters), with nothing falling.
    public static bool RollCannonKillForTests() { return RollCannonKill(); }
    // One roll: true = the wreck goes down onto its cannon.
    static bool RollCannonKill()
    {
        WreckRolls++;
        bool hit = wreckRng.NextDouble() < CannonKillChance;
        if (!hit) WreckRollMisses++;
        return hit;
    }
    public static int TrailLive { get { int n = 0; for (int i = 0; i < trail.Length; i++) if (trail[i].on) n++; return n; } }
    // Previews: the blasts and the sound in the editor too (TargetExplosion's flipbooks are ticked by the preview).
    public static bool PreviewFx;

    // EliteDeath: `ship` is going down as a wreck -- its own death stays small (the hull is what falls).
    public static bool Falls(EliteShip ship) { return !ReferenceEquals(ship, null) && ReferenceEquals(ship, fallingFrom); }   // (a destroyed ship still answers)

    static void BuildWrecks()
    {
        for (int i = 0; i < wrecks.Length; i++)
        {
            wrecks[i] = default(WreckState);
            wreckSr[i] = Renderer(air, "EliteWreck", GroundCannonTuning.ReticleOrder + 4);
            fireSr[i] = Renderer(air, "WreckFire", GroundCannonTuning.ReticleOrder + 5);
        }
        for (int i = 0; i < trail.Length; i++)
        {
            trail[i] = default(TrailState);
            trailSr[i] = Renderer(air, "WreckSmoke", GroundCannonTuning.ReticleOrder + 3);
        }
        // (once: a suite that cleared the event leaves no stale hook behind it either)
        EliteShip.Died -= OnEliteDied;
        EliteShip.Died += OnEliteDied;
        hooked = true;
    }

    static void ClearWrecks()
    {
        for (int i = 0; i < wrecks.Length; i++) { wrecks[i] = default(WreckState); wreckSr[i] = null; fireSr[i] = null; }
        for (int i = 0; i < trail.Length; i++) { trail[i] = default(TrailState); trailSr[i] = null; }
        fallingFrom = null;
        if (hooked) { EliteShip.Died -= OnEliteDied; hooked = false; }
    }

    // The pilot's own kills (AchievementTracker's list): a shell's, a rail's or a crash's do not bring a wreck down on the guns.
    public static bool PilotKill(EliteDamage cause)
    {
        return cause == EliteDamage.PlayerWeapon || cause == EliteDamage.Teleport || cause == EliteDamage.ShieldRam ||
               cause == EliteDamage.PlayerContact || cause == EliteDamage.Combo || cause == EliteDamage.Domino || cause == EliteDamage.ShoveCrash;
    }

    static void OnEliteDied(EliteShip ship, EliteDamage cause, string by)
    {
        if (ship == null || !PilotKill(cause) || holder == null || air == null || wreckSr[0] == null || ActiveCannons == 0) return;
        var hull = ship.Hull;
        Sprite sprite = hull != null ? hull.sprite : null;
        float size = ship.Def != null ? ship.Def.cellWorldSize : 1.5f;
        float deg = hull != null ? hull.transform.eulerAngles.z : 0f;
        int slot;
        Crash(ship.Position, ship.Velocity, sprite, size, deg, ship.Def != null ? ship.Def.world : null, true, out slot);
        if (slot >= 0) fallingFrom = ship;
    }

    // Tests / previews: a wreck shot down at `at` moving `vel`. Returns the cannon it falls onto (-1: none). No roll unless
    // `roll` (then it is the real kill's: the chance decides whether it goes for the cannon).
    public static int CrashForTests(Vector2 at, Vector2 vel, float size = 1.5f, bool roll = false)
    {
        int slot;
        return Crash(at, vel, null, size, 0f, null, roll, out slot);
    }

    static int Crash(Vector2 at, Vector2 vel, Sprite sprite, float size, float deg, string world, bool roll, out int slot)
    {
        slot = -1;
        for (int i = 0; i < wrecks.Length; i++) if (!wrecks[i].on) { slot = i; break; }
        if (slot < 0) return -1;
        Vector2 fall = at + vel * GroundCannonTuning.WreckDrift + new Vector2(0f, -GroundCannonTuning.WreckDrop);
        int target = WreckTarget(at, true);
        if (target >= 0 && roll && !RollCannonKill()) target = -1;   // missed: it comes down on open ground, the cannon lives
        Vector2 end = target >= 0 ? (Vector2)cannons[target].root.position : fall;
        // the bow: to the side its momentum carries it (no momentum: outward, away from the gun), then in
        Vector2 d = end - at, n = new Vector2(-d.y, d.x);
        Vector2 hint = vel.sqrMagnitude > .09f ? vel : new Vector2(at.x - end.x, 0f);
        float bow = Vector2.Dot(n, hint) < 0f ? -1f : 1f;
        wrecks[slot] = new WreckState
        {
            on = true, t = 0f, restSeconds = GroundCannonTuning.WreckSeconds, from = at, carry = vel * GroundCannonTuning.WreckDrift, fall = fall, aim = end, target = target, size = size, deg = deg, bow = bow,
            spin = (vel.x >= 0f ? -1f : 1f) * GroundCannonTuning.WreckSpin, world = world,
        };
        WrecksStarted++;
        LastWreckTarget = target;
        if (wreckSr[slot] != null)
        {
            wreckSr[slot].sprite = sprite != null ? sprite : (reticleFrames != null ? reticleFrames[1] : null);
            wreckSr[slot].enabled = false;
        }
        return target;
    }

    // Tests: the cannon a pilot's kill at `at` would fall onto now (-1: none on screen) -- nothing is changed.
    public static int WreckTargetFor(Vector2 at) { return WreckTarget(at, false); }

    // The live cannon a wreck shot down at `at` goes for: any on screen (WreckReach is the whole view), the nearest, one
    // ahead of the ship (up the screen from it) counting WreckAhead nearer; one another wreck is already falling onto only
    // when there is no other. Seeded cannons still fading in under the dive's veil count (they are in by the landing).
    static int WreckTarget(Vector2 at, bool spread)
    {
        if (owner == null) return -1;
        float halfH = GroundHalfH(owner), halfW = GroundHalfW(owner);
        float shipY = Ship().y;
        int best = -1, taken = -1; float bestScore = float.MaxValue, takenScore = float.MaxValue;
        for (int i = 0; i < cannons.Length; i++)
        {
            var c = cannons[i];
            if (c == null || !c.on || c.wrecked || c.root == null) continue;
            Vector3 lp = c.root.localPosition;
            if (Mathf.Abs(lp.y) >= halfH || Mathf.Abs(lp.x) >= halfW) continue;   // (on screen only)
            Vector2 p = c.root.position;
            float d = Vector2.Distance(p, at);
            if (d > GroundCannonTuning.WreckReach) continue;
            float score = d - (p.y > shipY ? GroundCannonTuning.WreckAhead : 0f);
            if (spread && Claimed(i)) { if (score < takenScore) { takenScore = score; taken = i; } continue; }
            if (score < bestScore) { bestScore = score; best = i; }
        }
        return best >= 0 ? best : taken;
    }

    static bool Claimed(int cannon)
    {
        for (int k = 0; k < wrecks.Length; k++) if (wrecks[k].on && wrecks[k].target == cannon) return true;
        return false;
    }

    // How far along its path wreck `w` is at `u` (0..1 of its time): it falls faster as it goes.
    static float Along(float u) { return Mathf.Lerp(u, u * u, .45f); }

    // Where wreck `w` is at `u`: a curve from where it was shot down to its cannon (which rides the ground: the end follows
    // it), out along its momentum and bowed to one side first; with no cannon, to where it falls on its own.
    static Vector2 WreckAt(ref WreckState w, float u)
    {
        var c = w.target >= 0 ? cannons[w.target] : null;
        if (c != null && c.on && c.root != null) w.aim = c.root.position;
        Vector2 end = w.target >= 0 ? w.aim : w.fall;
        Vector2 d = end - w.from;
        float len = d.magnitude;
        Vector2 n = len > 1e-4f ? new Vector2(-d.y, d.x) / len : Vector2.zero;
        Vector2 ctrl = (w.from + end) * .5f + n * (w.bow * Mathf.Max(.45f, len * GroundCannonTuning.WreckBow)) + w.carry;
        float e = Along(u), a = 1f - e;
        return a * a * w.from + 2f * a * e * ctrl + e * e * end;
    }

    // Wreck `w`, `u` into its fall, goes for cannon `next` instead: the rest of its fall starts where it is now.
    static void Retarget(ref WreckState w, int next, float u)
    {
        Vector2 now = WreckAt(ref w, u);
        float left = GroundCannonTuning.WreckSeconds * (1f - u);
        w.from = now; w.carry = Vector2.zero; w.target = next; w.aim = cannons[next].root.position;
        // (the clock restarts on the shorter fall that is left, at the size it is drawn now: it never pops)
        w.t = 0f; w.size *= WreckScale(u);
        w.restSeconds = Mathf.Max(.35f, left);
    }

    // Its drawn size, x its size in the air: 1 / its distance from the camera, the distance opening up as it falls.
    public static float WreckScale(float u)
    {
        float far = 1f / GroundCannonTuning.WreckFarScale;
        return 1f / (1f + (far - 1f) * Along(Mathf.Clamp01(u)));
    }

    static void StepWrecks(BackdropSet set, float dt)
    {
        for (int i = 0; i < wrecks.Length; i++)
        {
            ref var w = ref wrecks[i];
            var sr = wreckSr[i];
            var fire = fireSr[i];
            if (!w.on)
            {
                if (sr != null && sr.enabled) sr.enabled = false;
                if (fire != null && fire.enabled) fire.enabled = false;
                continue;
            }
            if (dt > 0f) { w.t += dt; w.deg += w.spin * dt; }
            float u = Mathf.Clamp01(w.t / w.restSeconds);
            // its cannon wrecked under it by another (or gone): early enough, it steers for another one on screen
            if (w.target >= 0 && u < .75f && (cannons[w.target] == null || !cannons[w.target].on || cannons[w.target].wrecked))
            {
                int next = WreckTarget(WreckAt(ref w, u), true);
                if (next >= 0) Retarget(ref w, next, u);
            }
            Vector2 at = WreckAt(ref w, u);
            if (u >= 1f)
            {
                Land(ref w, at);
                if (sr != null) sr.enabled = false;
                if (fire != null) fire.enabled = false;
                continue;
            }
            float s = WreckScale(u);
            int order = u < .55f ? GroundCannonTuning.ReticleOrder + 4 : GroundCannonTuning.ShellFarOrder + 1;   // (below the haze as it nears the ground)
            // the smoke trail: thick, embers in it, as wide as the burning hull is drawn
            if (dt > 0f && (w.smokeIn -= dt) <= 0f)
            {
                w.smokeIn += GroundCannonTuning.WreckSmokeEvery;
                if (w.smokeIn < 0f) w.smokeIn = 0f;
                float r = w.size * s;
                Trail(at + new Vector2(Random.Range(-.05f, .05f), Random.Range(-.05f, .05f)) * r, Vector2.zero, r * .26f, r * .75f, GroundCannonTuning.TrailSeconds * Mathf.Lerp(1f, .7f, u), .85f, true, true, order - 1);
            }
            if (sr == null || sr.sprite == null) continue;
            sr.enabled = true;
            sr.sortingOrder = order;
            sr.transform.position = new Vector3(at.x, at.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, w.deg);
            float ext = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
            sr.transform.localScale = Vector3.one * (ext > 0f ? w.size * s / ext : s);
            float burn = Mathf.Lerp(.75f, .32f, u);
            sr.color = new Color(burn, burn * .82f, burn * .74f, 1f);
            // the fire on it: a soft glow in the embers' colour, flickering
            if (fire == null) continue;
            fire.sprite = reticleFrames != null ? reticleFrames[1] : null;
            fire.enabled = fire.sprite != null;
            if (!fire.enabled) continue;
            float flicker = .7f + .3f * Random.value;
            float fext = Mathf.Max(fire.sprite.bounds.size.x, fire.sprite.bounds.size.y);
            fire.sortingOrder = order + 1;
            fire.transform.position = new Vector3(at.x, at.y, 0f);
            fire.transform.rotation = Quaternion.identity;
            fire.transform.localScale = Vector3.one * (w.size * s * (.3f + .12f * flicker) / Mathf.Max(.01f, fext));
            Color e = GroundCannonTuning.Ember;
            fire.color = new Color(e.r, Mathf.Lerp(e.g, .9f, flicker - .7f), e.b, .65f * flicker);
        }
        StepTrail(dt);
    }

    // It hits: on its cannon (a large blast, a kick, the cannon dead), or on open ground (a smaller one).
    static void Land(ref WreckState w, Vector2 at)
    {
        w.on = false;
        var c = w.target >= 0 ? cannons[w.target] : null;
        var kind = TargetExplosion.KindForWorld(w.world ?? artWorld);
        bool fx = Application.isPlaying || PreviewFx;
        AltitudeSfx.Crump(at);
        if (c != null && c.on && !c.wrecked && c.root != null)
        {
            Vector2 p = c.root.position;
            float k = Mathf.Max(.2f, c.root.lossyScale.x);
            if (fx) TargetExplosion.Spawn(new Vector3(p.x, p.y, 0f), kind, TargetExplosion.Size.Large, 0);
            if (Application.isPlaying) { collisionDetection.PlayExplosion(); CameraKick.Kick(GroundCannonTuning.WreckKick); }
            AltitudeSfx.Boom(p);
            Disable(c);
            PuffAt(p, .6f, (byte)c.def.index, false);   // (the flash and the shrapnel ring of the world's own bursts)
            for (int n = 0; n < 10; n++)
            {
                Vector2 v = Random.insideUnitCircle * 1.1f + new Vector2(0f, .4f);
                Trail(p + v * .15f * k, v, .3f * k, 1.3f * k, 1.3f, .9f, n < 4, false, GroundCannonTuning.ReticleOrder + 3);
            }
            CannonsWrecked++;
            return;
        }
        if (fx) TargetExplosion.Spawn(new Vector3(at.x, at.y, 0f), kind, TargetExplosion.Size.Medium, 0);
        for (int n = 0; n < 4; n++) Trail(at + Random.insideUnitCircle * .1f, Random.insideUnitCircle * .5f, .15f, .55f, .9f, .75f, n < 2, true, GroundCannonTuning.ReticleOrder + 3);
        WreckGroundCrashes++;
    }

    // Dead for the rest of the pass: no glint, no turn, no fire; the shells still in its tubes never leave (the ones in the
    // air carry on); the emplacement knocked askew, its turret slumped off its heading, a scorch round it.
    static void Disable(Cannon c)
    {
        c.wrecked = true;
        c.smokeIn = 0f;
        c.flashFor = 0f; c.recoil = 0f;
        if (firing == c) { firing.aim.End(); firing = null; }
        if (c.salvo > 0)
        {
            var sh = volley.shells;
            for (int i = 0; i < sh.Length; i++)
                if (sh[i].on && sh[i].salvo == c.salvo && !sh[i].Launched && (sh[i].parent < 0 || !sh[sh[i].parent].Launched)) sh[i].on = false;
        }
        if (c.root != null) c.root.localRotation = Quaternion.Euler(0f, 0f, GroundCannonTuning.WreckTilt);
        if (c.turret != null)
        {
            c.turret.localRotation = c.turret.localRotation * Quaternion.Euler(0f, 0f, GroundCannonTuning.WreckSlump);
            c.turret.localPosition = Vector3.zero;
        }
        if (c.shadow != null)
        {
            c.shadow.transform.localPosition = Vector3.zero;
            c.shadow.transform.localScale = Vector3.one * GroundCannonTuning.ScorchScale;
        }
    }

    // A live emplacement as it was placed (PlaceOne): upright, its contact shadow down-right.
    static void Upright(Cannon c)
    {
        if (c.root != null) c.root.localRotation = Quaternion.identity;
        if (c.shadow != null)
        {
            c.shadow.transform.localPosition = new Vector3(GroundCannonTuning.ShadowOffset * .6f, -GroundCannonTuning.ShadowOffset, 0f);
            c.shadow.transform.localScale = Vector3.one * 1.08f;
        }
    }

    // A wreck's smoke: a column off it, now and then an ember in it.
    static void Smoulder(Cannon c, float dt)
    {
        if (dt <= 0f || c.root == null) return;
        if ((c.smokeIn -= dt) > 0f) return;
        c.smokeIn = GroundCannonTuning.SmoulderEvery;
        float k = Mathf.Max(.2f, c.root.lossyScale.x);
        Vector2 p = (Vector2)c.root.position + new Vector2(Random.Range(-.12f, .12f) * k, .05f);
        Trail(p, new Vector2(Random.Range(.02f, .12f), Random.Range(.35f, .55f)), .18f * k, .8f * k, 1.4f, .7f, Random.value < .25f, false, GroundCannonTuning.ReticleOrder + 3);
    }

    // ---- the smoke ----

    // A puff at `at`: `r0` -> `r1` in radius over `life`, moving `vel` (and riding the board's scroll down, `ride`); `hot`: it
    // starts as an ember and darkens to soot. With the pool full the oldest goes.
    static void Trail(Vector2 at, Vector2 vel, float r0, float r1, float life, float alpha, bool hot, bool ride, int order)
    {
        if (trailSr[0] == null) return;
        int k = -1; float oldest = -1f;
        for (int i = 0; i < trail.Length; i++)
        {
            if (!trail[i].on) { k = i; break; }
            float age = trail[i].age / trail[i].life;
            if (age > oldest) { oldest = age; k = i; }
        }
        if (k < 0) return;
        trail[k] = new TrailState { on = true, hot = hot, ride = ride, age = 0f, life = Mathf.Max(.05f, life), r0 = r0, r1 = r1, alpha = alpha, at = at, vel = vel };
        if (trailSr[k] != null) trailSr[k].sortingOrder = order;
    }

    static void StepTrail(float dt)
    {
        if (trailSr[0] == null) return;
        float scroll = Application.isPlaying ? EliteSystem.Scroll : 0f;
        Sprite disc = reticleFrames != null ? reticleFrames[1] : null;
        Color ember = GroundCannonTuning.Ember, soot = GroundCannonTuning.Soot;
        for (int i = 0; i < trail.Length; i++)
        {
            ref var p = ref trail[i];
            var sr = trailSr[i];
            if (!p.on) { if (sr != null && sr.enabled) sr.enabled = false; continue; }
            if (dt > 0f)
            {
                p.age += dt;
                p.at += p.vel * dt;
                p.vel *= 1f - Mathf.Min(1f, 1.5f * dt);
                if (p.ride) p.at.y -= scroll * dt;
            }
            if (p.age >= p.life) { p.on = false; if (sr != null) sr.enabled = false; continue; }
            if (sr == null) continue;
            sr.enabled = disc != null;
            if (!sr.enabled) continue;
            float u = p.age / p.life;
            float r = Mathf.Lerp(p.r0, p.r1, 1f - (1f - u) * (1f - u));
            float h = p.hot ? Mathf.Clamp01(1f - p.age / .2f) : 0f;
            Color col = Color.Lerp(soot, ember, h);
            col.a = p.alpha * (1f - u) * (1f - .35f * u);
            sr.sprite = disc;
            sr.transform.position = new Vector3(p.at.x, p.at.y, 0f);
            sr.transform.localScale = Vector3.one * (r * 2f);
            sr.color = col;
        }
    }

    // ---- tests ----

    // Tests: is live cannon `i` a wreck? how many volleys has it fired? its turret's heading?
    public static bool IsWrecked(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on && cannons[i].wrecked; }
    public static int ShotsOf(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on ? cannons[i].shots : -1; }
    public static Vector2 CannonPoint(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on && cannons[i].root != null ? (Vector2)cannons[i].root.position : Vector2.zero; }
    // ... its emplacement's tilt (degrees) and its scorch's alpha as drawn
    public static float CannonTilt(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on && cannons[i].root != null ? Mathf.DeltaAngle(0f, cannons[i].root.localEulerAngles.z) : 0f; }
    public static float ScorchAlpha(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on && cannons[i].shadow != null && cannons[i].shadow.enabled ? cannons[i].shadow.color.a : 0f; }

    // Tests: wreck `k` as drawn (false: none drawn): where, its drawn size (its scale x the sprite's extent), its heading, and
    // whether its fire is drawn.
    public static bool WreckDrawn(int k, out Vector2 at, out float drawn, out float deg, out bool burning)
    {
        at = Vector2.zero; drawn = 0f; deg = 0f; burning = false;
        if (k < 0 || k >= wrecks.Length || !wrecks[k].on || wreckSr[k] == null || !wreckSr[k].enabled || wreckSr[k].sprite == null) return false;
        var sr = wreckSr[k];
        at = sr.transform.position;
        drawn = sr.transform.localScale.x * Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
        deg = sr.transform.eulerAngles.z;
        burning = fireSr[k] != null && fireSr[k].enabled;
        return true;
    }
    public static int WreckSlotFlying { get { for (int i = 0; i < wrecks.Length; i++) if (wrecks[i].on) return i; return -1; } }

    // Tests: the falling wrecks, their smoke and the bursts stepped `dt`, nothing else (the allocation check).
    public static void StepWrecksForTests(float dt)
    {
        StepWrecks(owner, dt);
        StepPuffs(dt);
    }
}
