using UnityEngine;

// ELITES CRASH INTO THE CANNONS (user, 2026-11-30: "when we kill elites elites should crash down into the cannons to disable
// them"). An elite the pilot shoots down in the low pass falls to the ground as a burning, spinning wreck -- its own hull,
// darkened, shrinking away from the camera, trailing smoke -- over WreckSeconds. Where it would come down a live cannon in
// reach (on screen, one ahead of the ship preferred) draws it in, late in the fall, and it lands ON the cannon: a blast, and
// the cannon is dead for the rest of the pass (charred, smoking, it neither turns nor fires; its shells already in the air
// carry on, the ones still in its tubes never leave). No cannon in reach: it crashes where it falls. Pooled: no allocation.
public static partial class GroundCannons
{
    struct WreckState
    {
        public bool on;
        public float t, spin, deg, size;
        public Vector2 from, fall;     // where it was shot down, where it would come down on its own
        public int target;             // the cannon it is drawn onto (-1: none)
        public float smokeIn;
        public byte kind;
        public string world;
    }

    static readonly WreckState[] wrecks = new WreckState[GroundCannonTuning.Wrecks];
    static readonly SpriteRenderer[] wreckSr = new SpriteRenderer[GroundCannonTuning.Wrecks];
    static bool hooked;

    public static int WrecksFlying { get { int n = 0; for (int i = 0; i < wrecks.Length; i++) if (wrecks[i].on) n++; return n; } }
    public static int CannonsWrecked { get; private set; }       // cannons a wreck has come down on (tests)
    public static int WreckGroundCrashes { get; private set; }   // wrecks that came down on open ground
    public static int LastWreckTarget { get; private set; } = -1;

    static void BuildWrecks()
    {
        for (int i = 0; i < wrecks.Length; i++)
        {
            wrecks[i] = default(WreckState);
            wreckSr[i] = Renderer(air, "EliteWreck", GroundCannonTuning.ReticleOrder + 4);
        }
        if (!hooked) { EliteShip.Died += OnEliteDied; hooked = true; }
    }

    static void ClearWrecks()
    {
        for (int i = 0; i < wrecks.Length; i++) { wrecks[i] = default(WreckState); wreckSr[i] = null; }
        if (hooked) { EliteShip.Died -= OnEliteDied; hooked = false; }
    }

    // The pilot's own kills (AchievementTracker's list): a shell's, a rail's or a crash's do not bring a wreck down on the guns.
    static bool PilotKill(EliteDamage cause)
    {
        return cause == EliteDamage.PlayerWeapon || cause == EliteDamage.Teleport || cause == EliteDamage.ShieldRam ||
               cause == EliteDamage.PlayerContact || cause == EliteDamage.Combo || cause == EliteDamage.Domino || cause == EliteDamage.ShoveCrash;
    }

    static void OnEliteDied(EliteShip ship, EliteDamage cause, string by)
    {
        if (ship == null || !PilotKill(cause) || holder == null || air == null || ActiveCannons == 0) return;
        var hull = ship.Hull;
        Sprite sprite = hull != null ? hull.sprite : null;
        float size = ship.Def != null ? ship.Def.cellWorldSize : 1.5f;
        float deg = hull != null ? hull.transform.eulerAngles.z : 0f;
        Crash(ship.Position, ship.Velocity, sprite, size, deg, ship.Def != null ? ship.Def.world : null);
    }

    // Tests / previews: a wreck shot down at `at` moving `vel`. Returns the cannon it is drawn onto (-1: none).
    public static int CrashForTests(Vector2 at, Vector2 vel, float size = 1.5f)
    {
        return Crash(at, vel, null, size, 0f, null);
    }

    static int Crash(Vector2 at, Vector2 vel, Sprite sprite, float size, float deg, string world)
    {
        int k = -1;
        for (int i = 0; i < wrecks.Length; i++) if (!wrecks[i].on) { k = i; break; }
        if (k < 0) return -1;
        Vector2 fall = at + vel * GroundCannonTuning.WreckDrift + new Vector2(0f, -GroundCannonTuning.WreckDrop);
        int target = WreckTarget(fall);
        wrecks[k] = new WreckState
        {
            on = true, t = 0f, from = at, fall = fall, target = target, size = size, deg = deg,
            spin = (vel.x >= 0f ? -1f : 1f) * GroundCannonTuning.WreckSpin, world = world,
        };
        LastWreckTarget = target;
        if (wreckSr[k] != null)
        {
            wreckSr[k].sprite = sprite != null ? sprite : (reticleFrames != null ? reticleFrames[1] : null);
            wreckSr[k].enabled = false;
        }
        return target;
    }

    // The live cannon the wreck comes down on: within WreckReach of where it would fall, on screen; ahead of the ship
    // (up the screen from it) counts WreckAhead nearer. -1: none in reach.
    static int WreckTarget(Vector2 fall)
    {
        if (owner == null) return -1;
        float halfH = GroundHalfH(owner), halfW = GroundHalfW(owner);
        float shipY = Ship().y;
        int best = -1; float bestScore = float.MaxValue;
        for (int i = 0; i < cannons.Length; i++)
        {
            var c = cannons[i];
            if (c == null || !c.on || c.wrecked || c.fade < 1f || c.root == null) continue;
            Vector3 lp = c.root.localPosition;
            if (Mathf.Abs(lp.y) >= halfH || Mathf.Abs(lp.x) >= halfW) continue;   // (on screen only)
            Vector2 p = c.root.position;
            float d = Vector2.Distance(p, fall);
            if (d > GroundCannonTuning.WreckReach) continue;
            float score = d - (p.y > shipY ? GroundCannonTuning.WreckAhead : 0f);
            if (score < bestScore) { bestScore = score; best = i; }
        }
        return best;
    }

    // Where wreck `w` is now: on its own fall line, pulled onto its cannon (which rides the ground) more and more as it falls.
    static Vector2 WreckAt(in WreckState w, float u)
    {
        Vector2 own = Vector2.Lerp(w.from, w.fall, u);
        var c = w.target >= 0 ? cannons[w.target] : null;
        if (c == null || !c.on || c.root == null) return own;
        Vector2 onto = (Vector2)c.root.position - w.fall;
        return own + onto * (u * u);   // (late: the pull is a quarter at half-way, all of it on landing)
    }

    static void StepWrecks(BackdropSet set, float dt)
    {
        for (int i = 0; i < wrecks.Length; i++)
        {
            ref var w = ref wrecks[i];
            var sr = wreckSr[i];
            if (!w.on) { if (sr != null && sr.enabled) sr.enabled = false; continue; }
            if (dt > 0f) { w.t += dt; w.deg += w.spin * dt; }
            float u = Mathf.Clamp01(w.t / GroundCannonTuning.WreckSeconds);
            Vector2 at = WreckAt(w, u);
            if (u >= 1f) { Land(ref w, at); if (sr != null) sr.enabled = false; continue; }
            // smoke off it as it falls
            if (dt > 0f && (w.smokeIn -= dt) <= 0f) { w.smokeIn = GroundCannonTuning.WreckSmokeEvery; PuffAt(at, w.size * .18f * (1f - .5f * u), 0, true); }
            if (sr == null || sr.sprite == null) continue;
            sr.enabled = true;
            sr.transform.position = new Vector3(at.x, at.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, w.deg);
            // away from the camera: 1 / its distance, the distance opening up over the fall
            float far = 1f / GroundCannonTuning.WreckFarScale;
            float s = 1f / (1f + (far - 1f) * u * u);
            float ext = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
            sr.transform.localScale = Vector3.one * (ext > 0f ? w.size * s / ext : s);
            float burn = Mathf.Lerp(.7f, .35f, u);
            sr.color = new Color(burn, burn * .85f, burn * .78f, 1f);
            sr.sortingOrder = u < .55f ? GroundCannonTuning.ReticleOrder + 4 : GroundCannonTuning.ShellFarOrder + 1;   // (below the haze as it nears the ground)
        }
    }

    // It hits: on its cannon (a big blast; the cannon is dead), or on open ground (a smaller one).
    static void Land(ref WreckState w, Vector2 at)
    {
        w.on = false;
        var c = w.target >= 0 ? cannons[w.target] : null;
        var kind = TargetExplosion.KindForWorld(w.world ?? artWorld);
        AltitudeSfx.Crump(at);
        if (c != null && c.on && !c.wrecked && c.root != null)
        {
            Vector2 p = c.root.position;
            if (Application.isPlaying) TargetExplosion.Spawn(new Vector3(p.x, p.y, 0f), kind, TargetExplosion.Size.Large, 0);
            Disable(c);
            for (int k = 0; k < 4; k++) PuffAt(p + Random.insideUnitCircle * .25f, .22f, (byte)c.def.index, true);
            CannonsWrecked++;
            return;
        }
        if (Application.isPlaying) TargetExplosion.Spawn(new Vector3(at.x, at.y, 0f), kind, TargetExplosion.Size.Medium, 0);
        PuffAt(at, .3f, 0, true);
        WreckGroundCrashes++;
    }

    // Dead for the rest of the pass: no glint, no turn, no fire; the shells still in its tubes never leave (the ones in the
    // air carry on); the turret slumps a little off its heading.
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
        if (c.turret != null) c.turret.rotation = Quaternion.Euler(0f, 0f, c.turret.eulerAngles.z + 23f);
        c.turret.localPosition = Vector3.zero;
    }

    // A wreck's smoke: a slow column off it.
    static void Smoulder(Cannon c, float dt)
    {
        if (dt <= 0f || c.root == null) return;
        if ((c.smokeIn -= dt) > 0f) return;
        c.smokeIn = GroundCannonTuning.SmoulderEvery;
        PuffAt((Vector2)c.root.position + new Vector2(Random.Range(-.08f, .08f), .05f), .14f, (byte)c.def.index, true);
    }

    // Tests: is live cannon `i` a wreck? how many volleys has it fired? its turret's heading?
    public static bool IsWrecked(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on && cannons[i].wrecked; }
    public static int ShotsOf(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on ? cannons[i].shots : -1; }
    public static Vector2 CannonPoint(int i) { return i >= 0 && i < cannons.Length && cannons[i] != null && cannons[i].on && cannons[i].root != null ? (Vector2)cannons[i].root.position : Vector2.zero; }
}
