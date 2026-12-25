using UnityEngine;

// WAVE 2's things in the world (DroneForms steps them on the world's clock): the MISSILE POD's micro-missiles, the MINE
// LAYER's mines, and what the shot mods leave on enemies (DroneAfflictions: FROST's slow, BURN's fire, GRAVITY's tug and
// black holes, NAPALM FIELD's pools, GLACIER PULSE's ice). Fixed pools, built on first use, nothing allocated per frame.

// A pooled sprite list under one root (rebuilt if a scene change took the root away).
sealed class Wave2Pool
{
    readonly string name;
    readonly int order;
    Transform root;
    public SpriteRenderer[] Srs;
    public Wave2Pool(string name, int size, int order) { this.name = name; this.order = order; Srs = new SpriteRenderer[size]; }

    public SpriteRenderer Get(int i, Sprite sprite)
    {
        if (root == null) { root = new GameObject("~" + name).transform; for (int k = 0; k < Srs.Length; k++) Srs[k] = null; }
        var sr = Srs[i];
        if (sr == null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            Srs[i] = sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
        }
        if (sr.sprite != sprite) sr.sprite = sprite;
        if (!sr.enabled) sr.enabled = true;
        return sr;
    }

    public void Hide(int i) { var sr = root != null ? Srs[i] : null; if (sr != null && sr.enabled) sr.enabled = false; }
    public void HideAll() { if (root == null) return; for (int i = 0; i < Srs.Length; i++) Hide(i); }
    // What is drawn now fades where it stands (BoardSweep).
    public void Ghost() { if (root == null) return; for (int i = 0; i < Srs.Length; i++) if (Srs[i] != null) BoardSweep.Ghost(Srs[i]); }
}

// ================================ MISSILE POD ================================
public static class DroneMissiles
{
    // (96: a CLUSTER SWARM at full rate with TWIN asks for about 80 at once -- 48 used to drop its seekers without a word. A launch that
    //  still finds no room pays its damage to the drone's next hit: RosterAttacks.Owe.)
    public const int Max = 96;
    struct M
    {
        public bool on, mini, breaks, cluster;
        public Vector2 at, dir;
        public float life, damage, blast, speed, size;
        public ClearTarget target;
        public int ship, slot;
    }
    static readonly M[] ms = new M[Max];
    static readonly Wave2Pool pool = new Wave2Pool("missile", Max, 74);
    public static int Launched, Blasts, Minis;
    public static int LiveCount { get { int n = 0; for (int i = 0; i < Max; i++) if (ms[i].on) n++; return n; } }

    public static bool Launch(Vector2 at, Vector2 dir, int ship, int slot, float damage, float blast, bool breaks, bool cluster, bool mini, float size = 1f)
    {
        for (int i = 0; i < Max; i++)
        {
            if (ms[i].on) continue;
            ms[i] = new M
            {
                on = true, mini = mini, breaks = breaks, cluster = cluster, at = at, dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up,
                life = mini ? DroneWave2Tuning.MiniLife : DroneWave2Tuning.MissileLife, damage = damage, blast = blast,
                speed = mini ? DroneWave2Tuning.MiniSpeed : DroneWave2Tuning.MissileSpeed, ship = ship, slot = slot, size = size,
            };
            Launched++;
            if (mini) Minis++;
            return true;
        }
        RosterAttacks.Owe(slot, damage * RosterAttacks.AmpMul * DroneBuild.EvoStep(slot));
        return false;
    }

    public static void Step(float dt, int ship)
    {
        if (dt <= 0f) return;
        Rect v = ShipTargets.View(.6f);
        for (int i = 0; i < Max; i++)
        {
            if (!ms[i].on) continue;
            ref M m = ref ms[i];
            m.life -= dt;
            if (m.target == null || !m.target.isActiveAndEnabled || !FloatieAim.Valid(m.target))
                m.target = DroneForms.NearestEnemy(m.at, 9f);
            if (m.target != null) m.dir = Homing.Steer(m.dir, m.at, m.target.transform.position, DroneWave2Tuning.MissileTurn * (m.mini ? 1.4f : 1f), dt);
            m.at += m.dir * (m.speed * Mathf.Lerp(.55f, 1f, Mathf.Clamp01((DroneWave2Tuning.MissileLife - m.life) * 3f)) * dt);
            // contact with any enemy (not only its target) sets it off
            var live = ClearTarget.Hazards;
            ClearTarget hit = null;
            for (int k = 0; k < live.Count && hit == null; k++)
            {
                var t = live[k];
                if (t == null) continue;
                float reach = DroneWave2Tuning.MissileHit + t.Radius;
                if (((Vector2)t.transform.position - m.at).sqrMagnitude > reach * reach || !FloatieAim.Valid(t) || !t.isActiveAndEnabled) continue;
                hit = t;
            }
            if (hit != null) { Blast(i); continue; }
            if (m.life <= 0f || (v.width < 1e4f && !v.Contains(m.at))) m.on = false;
        }
    }

    static void Blast(int i)
    {
        ref M m = ref ms[i];
        m.on = false;
        Blasts++;
        Vector2 at = m.at;
        Color c = m.mini ? new Color(1f, .75f, .4f) : new Color(1f, .5f, .3f);
        var live = ClearTarget.Hazards;
        for (int k = live.Count - 1; k >= 0; k--)
        {
            if (k >= live.Count) continue;
            var t = live[k];
            if (t == null) continue;
            float reach = m.blast + t.Radius;
            if (((Vector2)t.transform.position - at).sqrMagnitude > reach * reach || !FloatieAim.Valid(t) || !t.isActiveAndEnabled) continue;
            // (through the modules: AMPLIFIER, the evolution's level, CRIT, and for the missile itself SPLIT / ARC)
            RosterAttacks.ModHit(m.slot, t, m.damage, at, c, !m.mini);
        }
        if (m.breaks) HostileShots.ClearWithin(at, m.blast);
        DroneAfflictions.Flash(at, m.blast, c);
        if (m.cluster && !m.mini)
            for (int j = 0; j < DroneWave2Tuning.ClusterMinis; j++)
            {
                float a = 45f + 90f * j;
                Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                Launch(at + d * .15f, d, m.ship, m.slot, DroneWave2Tuning.MiniDamage, DroneWave2Tuning.MiniBlast * m.size, false, false, true, m.size);
            }
    }

    public static void Draw()
    {
        for (int i = 0; i < Max; i++)
        {
            if (!ms[i].on) { pool.Hide(i); continue; }
            var sr = pool.Get(i, DroneWave2Art.Missile);
            sr.transform.position = new Vector3(ms[i].at.x, ms[i].at.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(ms[i].dir.y, ms[i].dir.x) * Mathf.Rad2Deg - 90f);
            float flick = (Time.frameCount + i) % 4 < 2 ? 1f : .92f;
            sr.transform.localScale = new Vector3(1f, flick, 1f) * ((ms[i].mini ? 1.1f : 1.6f) * Mathf.Max(1f, ms[i].size));
            sr.color = ms[i].mini ? new Color(1f, .85f, .6f) : Color.white;
        }
    }

    public static void Fade() { pool.Ghost(); ReleaseAll(); }
    public static void ReleaseAll()
    {
        for (int i = 0; i < Max; i++) { ms[i].on = false; ms[i].target = null; }
        pool.HideAll();
    }
}

// ================================ MINE LAYER / NAPALM FIELD ================================
public static class DroneMines
{
    const int Max = DroneWave2Tuning.MaxMines;
    struct Mine { public bool on, napalm; public Vector2 at; public float age, share, size; public int level, slot; }
    static readonly Mine[] mines = new Mine[Max];
    static readonly Wave2Pool pool = new Wave2Pool("mine", Max, 70);
    static int layerSlot = -1, layerLevel, seenTurns;
    static bool layerNapalm;
    static int next;
    public static int Live { get { int n = 0; for (int i = 0; i < Max; i++) if (mines[i].on) n++; return n; } }
    static Vector2 shipAt;

    // Who lays the mines now (-1: nobody); `turns` is the ship's sharp-turn count: each new turn lays its mines.
    public static void Layer(int slot, int level, bool napalm, int turns)
    {
        if (slot != layerSlot) { layerSlot = slot; seenTurns = turns; }
        layerLevel = level; layerNapalm = napalm;
        if (slot < 0) { seenTurns = turns; return; }
        while (seenTurns < turns)
        {
            seenTurns++;
            Lay();
        }
    }

    public static void NoteShip(Vector2 at) { shipAt = at; }
    public static bool First(out Vector2 at)
    {
        for (int i = 0; i < Max; i++) if (mines[i].on) { at = mines[i].at; return true; }
        at = Vector2.zero;
        return false;
    }

    static void Lay()
    {
        // THE MODULES (ModuleFit): TWIN lays more mines a turn at a share of the blast, BIG SHOT widens the blast and the trigger
        var mods = ModuleFit.For(layerSlot);
        int own = DroneWave2Tuning.MinesPerTurn[Mathf.Clamp(layerLevel, 1, DroneTypes.MasteryLevel)], n = own + mods.extra;
        for (int k = 0; k < n; k++)
        {
            int i = next; next = (next + 1) % Max;
            if (mines[i].on) Burst(i, -1, false);   // the oldest makes room (it goes off quietly)
            float side = n == 1 ? 0f : Mathf.Lerp(-.35f, .35f, k / (float)(n - 1)) * (1f + .25f * mods.extra);
            mines[i] = new Mine { on = true, napalm = layerNapalm, at = shipAt + new Vector2(side, -.2f), age = 0f, level = layerLevel, slot = layerSlot, share = k < own ? 1f : mods.share, size = mods.size };
            DroneForms.MinesLaid++;
        }
    }

    public static void Step(float dt, Vector3 ship, int shipId)
    {
        shipAt = ship;
        Rect v = ShipTargets.View(.4f);
        for (int i = 0; i < Max; i++)
        {
            if (!mines[i].on) continue;
            ref Mine m = ref mines[i];
            m.age += dt;
            m.at.y -= DroneWave2Tuning.MineFall * dt;   // the mines are left behind as the ship flies on
            int l = Mathf.Clamp(m.level, 1, DroneTypes.MasteryLevel);
            if (DroneWave2Tuning.MinesDrift(l))
            {
                var t = DroneForms.NearestEnemy(m.at, 3.5f);
                if (t != null) m.at = Vector2.MoveTowards(m.at, t.transform.position, DroneWave2Tuning.MineDrift * dt);
            }
            // armed after a beat (so it never bursts under the ship that laid it)
            if (m.age > .25f)
            {
                var live = ClearTarget.Hazards;
                float trig = DroneWave2Tuning.MineTrigger[l] * Mathf.Max(1f, m.size);
                for (int k = 0; k < live.Count; k++)
                {
                    var t = live[k];
                    if (t == null) continue;
                    float reach = trig + t.Radius;
                    if (((Vector2)t.transform.position - m.at).sqrMagnitude > reach * reach || !FloatieAim.Valid(t) || !t.isActiveAndEnabled) continue;
                    Burst(i, shipId, true);
                    break;
                }
            }
            if (m.on && v.width < 1e4f && m.at.y < v.yMin) m.on = false;
        }
    }

    static void Burst(int i, int shipId, bool loud)
    {
        ref Mine m = ref mines[i];
        m.on = false;
        if (!loud) return;
        DroneForms.MineBursts++;
        int l = Mathf.Clamp(m.level, 1, DroneTypes.MasteryLevel);
        float blast = DroneWave2Tuning.MineBlast[l] * Mathf.Max(1f, m.size);
        Color c = m.napalm ? (Color)DroneWave2Art.Flame : (Color)DroneWave2Art.MineRed;
        var live = ClearTarget.Hazards;
        for (int k = live.Count - 1; k >= 0; k--)
        {
            if (k >= live.Count) continue;
            var t = live[k];
            if (t == null) continue;
            float reach = blast + t.Radius;
            if (((Vector2)t.transform.position - m.at).sqrMagnitude > reach * reach || !FloatieAim.Valid(t) || !t.isActiveAndEnabled) continue;
            // (through the modules: AMPLIFIER, CRIT, SPLIT, ARC, ECHO; a mine waits, so the rate lane is paid as damage)
            RosterAttacks.ModHit(m.slot, t, DroneWave2Tuning.MineDamage * (m.share > 0f ? m.share : 1f), m.at, c, true, true);
        }
        if (DroneWave2Tuning.MinesClear(l)) HostileShots.ClearWithin(m.at, blast);
        DroneAfflictions.Flash(m.at, blast, c);
        if (m.napalm) DroneAfflictions.Pool(m.at, Mathf.Max(1, DroneBuild.PartBLevel(m.slot)));
    }

    public static void Draw()
    {
        for (int i = 0; i < Max; i++)
        {
            if (!mines[i].on) { pool.Hide(i); continue; }
            var sr = pool.Get(i, DroneWave2Art.Mine);
            sr.transform.position = new Vector3(mines[i].at.x, mines[i].at.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, mines[i].age * 40f);
            bool blink = Mathf.Repeat(mines[i].age, .5f) < .25f;
            sr.transform.localScale = Vector3.one * (1.7f * Mathf.Max(1f, mines[i].size) * (mines[i].share > 0f && mines[i].share < 1f ? .7f + .3f * mines[i].share : 1f));
            sr.color = mines[i].napalm ? (blink ? new Color(1f, .8f, .4f) : new Color(1f, .6f, .3f)) : (blink ? Color.white : new Color(1f, .7f, .7f));
        }
    }

    public static void Fade() { pool.Ghost(); ReleaseAll(); }
    public static void ReleaseAll()
    {
        for (int i = 0; i < Max; i++) mines[i].on = false;
        layerSlot = -1;
        pool.HideAll();
    }
}

// ================================ FROST / BURN / GRAVITY / GLACIER / NAPALM / BLACK HOLES ================================
public static class DroneAfflictions
{
    const int Max = 32;
    struct E
    {
        public ClearTarget t;
        public Vector3 last;
        public FrostSlow frost;
        public float frostCap;
        public bool freezes;
        public BurnDot burn;
        public int burnLevel;
        public Vector3 tugTo;
        public float tugLeft, tugRate;
        public float glacierLeft;
        public bool inView;
    }
    static readonly E[] es = new E[Max];
    static readonly Wave2Pool frostFx = new Wave2Pool("frostFx", Max, 76);
    static readonly Wave2Pool flameFx = new Wave2Pool("flameFx", Max, 76);

    public static int Slowed, Frozen, Ignited, BurnTicks, Tugged, Holes, Shatters, PoolsMade;

    static int Find(ClearTarget t, bool make)
    {
        int free = -1;
        for (int i = 0; i < Max; i++)
        {
            if (es[i].t == t && t != null) return i;
            if (free < 0 && es[i].t == null) free = i;
        }
        if (!make || free < 0) return -1;
        es[free] = new E { t = t, last = t.transform.position };
        return free;
    }

    public static bool IsSlowed(ClearTarget t) { int i = Find(t, false); return i >= 0 && es[i].frost.Slow > 0f; }
    public static float SlowOf(ClearTarget t) { int i = Find(t, false); return i >= 0 ? es[i].frost.Slow : 0f; }
    public static bool IsBurning(ClearTarget t) { int i = Find(t, false); return i >= 0 && es[i].burn.Burning; }
    public static bool IsGlaciated(ClearTarget t) { int i = Find(t, false); return i >= 0 && es[i].glacierLeft > 0f; }

    // A drone bullet with wave-2 mods struck `t` at `impact` (FloatieBullet.Strike). `killed`: it died of the hit.
    public static void OnBulletHit(ClearTarget t, FloatieBullet.Mods m, Vector3 impact, bool killed, int ship)
    {
        if (t == null) return;
        // GLACIER PULSE: a frozen one shatters on the next hit, and the shards break shots
        int g = Find(t, false);
        if (g >= 0 && es[g].glacierLeft > 0f)
        {
            es[g].glacierLeft = 0f;
            Shatters++;
            HostileShots.ClearWithin(impact, .9f);
            Flash(impact, .9f, DroneWave2Art.Ice);
            if (!killed && t.isActiveAndEnabled) DroneForms.Strike(t.gameObject, ship, 8f, impact, DroneWave2Art.Ice);
            return;
        }
        if (killed)
        {
            if (m.gravity > 0 && DroneWave2Tuning.GravityHole(m.gravity)) Hole(impact, m.gravity);
            return;
        }
        if (m.frost > 0) Slow(t, m.frost);
        if (m.burn > 0) Ignite(t, m.burn);
        if (m.gravity > 0) Tug(impact, m.gravity, t);
    }

    public static void Slow(ClearTarget t, int level)
    {
        if (!DroneForms.Ordinary(t.gameObject, false)) return;
        int i = Find(t, true);
        if (i < 0) return;
        float cap = DroneWave2Tuning.FrostCap[Mathf.Clamp(level, 1, DroneTypes.MasteryLevel)];
        es[i].frostCap = cap;
        es[i].freezes = DroneWave2Tuning.FrostFreezes(level);
        es[i].frost.Hit(cap);
        Slowed++;
        if (es[i].freezes && es[i].frost.Full(cap) && DroneForms.Ordinary(t.gameObject, true))
            if (ShipSignatures.Stun(t.gameObject, DroneWave2Tuning.FrostFreezeSeconds)) Frozen++;
    }

    public static void Ignite(ClearTarget t, int level)
    {
        if (t == null || !t.isActiveAndEnabled) return;
        int i = Find(t, true);
        if (i < 0) return;
        es[i].burn.Ignite(DroneWave2Tuning.BurnDps[Mathf.Clamp(level, 1, DroneTypes.MasteryLevel)]);
        es[i].burnLevel = Mathf.Max(es[i].burnLevel, level);
        Ignited++;
    }

    // GRAVITY: the small enemies near `at` are tugged toward it (L4: medium ones too).
    public static void Tug(Vector3 at, int level, ClearTarget struck)
    {
        int l = Mathf.Clamp(level, 1, DroneTypes.MasteryLevel);
        float reach = DroneWave2Tuning.GravityReach[l], pull = DroneWave2Tuning.GravityPull[l];
        bool medium = DroneWave2Tuning.GravityMedium(l);
        var live = ClearTarget.Hazards;
        for (int k = 0; k < live.Count; k++)
        {
            var t = live[k];
            if (t == null || t == struck || !t.isActiveAndEnabled || !FloatieAim.Valid(t)) continue;
            Vector2 d = at - t.transform.position;
            if (d.sqrMagnitude > reach * reach || d.sqrMagnitude < .01f) continue;
            if (!DroneForms.Ordinary(t.gameObject, !medium)) continue;
            int i = Find(t, true);
            if (i < 0) return;
            es[i].tugTo = at;
            es[i].tugLeft = DroneWave2Tuning.TugSeconds;
            es[i].tugRate = Mathf.Min(pull, d.magnitude - .25f) / DroneWave2Tuning.TugSeconds;
            Tugged++;
        }
        Flash(at, reach * .6f, DroneWave2Art.Grav);
    }

    // GLACIER PULSE: frozen solid; the next drone hit shatters it.
    public static void Glaciate(ClearTarget t, float seconds)
    {
        if (FrozenState.Freeze(t.gameObject, seconds) == null) return;
        int i = Find(t, true);
        if (i < 0) return;
        es[i].glacierLeft = seconds;
        Frozen++;
    }

    // ---- black holes (GRAVITY L5), napalm pools (NAPALM FIELD), the blast flashes ----
    struct Spot { public bool on; public Vector2 at; public float left, life, r; public int level; public Color c; }
    static readonly Spot[] holes = new Spot[4], pools = new Spot[6], flashes = new Spot[12];
    static readonly Wave2Pool holeFx = new Wave2Pool("hole", 4, 69), poolFx = new Wave2Pool("napalm", 6, 8), flashFx = new Wave2Pool("flash", 12, 75);
    static int nextFlash;

    public static void Hole(Vector2 at, int level)
    {
        for (int i = 0; i < holes.Length; i++)
            if (!holes[i].on) { holes[i] = new Spot { on = true, at = at, left = DroneWave2Tuning.HoleSeconds, life = DroneWave2Tuning.HoleSeconds, r = DroneWave2Tuning.HoleRadius * (level >= DroneTypes.MasteryLevel ? 1.3f : 1f), level = level }; Holes++; return; }
    }

    public static void Pool(Vector2 at, int burnLevel)
    {
        int pick = 0; float least = float.MaxValue;
        for (int i = 0; i < pools.Length; i++) { if (!pools[i].on) { pick = i; break; } if (pools[i].left < least) { least = pools[i].left; pick = i; } }
        pools[pick] = new Spot { on = true, at = at, left = DroneWave2Tuning.PoolSeconds, life = DroneWave2Tuning.PoolSeconds, r = DroneWave2Tuning.PoolRadius, level = burnLevel };
        PoolsMade++;
    }

    public static void Flash(Vector2 at, float r, Color c)
    {
        int i = nextFlash; nextFlash = (nextFlash + 1) % flashes.Length;
        flashes[i] = new Spot { on = true, at = at, left = .28f, life = .28f, r = Mathf.Max(.2f, r), c = c };
    }

    public static int LivePools { get { int n = 0; for (int i = 0; i < pools.Length; i++) if (pools[i].on) n++; return n; } }
    public static int LiveHoles { get { int n = 0; for (int i = 0; i < holes.Length; i++) if (holes[i].on) n++; return n; } }

    public static void Step(float dt, int ship)
    {
        if (dt <= 0f) return;
        Rect v = ShipTargets.View(0f);
        for (int i = 0; i < Max; i++)
        {
            var t = es[i].t;
            if (t == null) continue;
            ref E e = ref es[i];
            if (!t.isActiveAndEnabled || !t.gameObject.activeInHierarchy)
            {
                // BURN L5: a burning kill sets its neighbours alight
                if (e.burn.Burning && e.inView && DroneWave2Tuning.BurnKillSpreads(e.burnLevel)) Spread(e.last, e.burnLevel, null, DroneWave2Tuning.BurnSpreadReach);
                es[i] = default(E);
                continue;
            }
            Vector3 p = t.transform.position;
            e.inView = v.width > 1e4f || v.Contains(p);
            // FROST: what the enemy moved since the last step, held back by the slow
            e.frost.Step(dt);
            if (e.frost.Slow > 0f) { p -= (p - e.last) * e.frost.Slow; t.transform.position = p; }
            // GRAVITY: the tug
            if (e.tugLeft > 0f)
            {
                float d = Mathf.Min(e.tugLeft, dt);
                e.tugLeft -= d;
                p = Vector3.MoveTowards(p, e.tugTo, e.tugRate * d);
                t.transform.position = p;
            }
            e.last = p;
            // BURN: the damage over time, and (L3) the fire spreading to what it touches
            float due = e.burn.Step(dt);
            if (due > 0f)
            {
                BurnTicks++;
                // (a boss takes RosterAttacks.BossWeight of a burn, as of every other roster hit)
                if (!RosterAttacks.AsOnMasterForTests && ShipTargets.IsBossTarget(t)) due *= RosterAttacks.BossWeight;
                DroneForms.Strike(t.gameObject, ship, due, p + Vector3.down * .2f, DroneWave2Art.Flame);
                if (t == null || !t.isActiveAndEnabled) continue;
            }
            if (e.burn.Burning && DroneWave2Tuning.BurnTouchSpreads(e.burnLevel)) Spread(p, e.burnLevel, t, DroneWave2Tuning.BurnTouch + t.Radius);
            if (e.glacierLeft > 0f) e.glacierLeft -= dt;
        }
        // black holes swallow the shots near them and draw small enemies in
        for (int i = 0; i < holes.Length; i++)
        {
            if (!holes[i].on) continue;
            holes[i].left -= dt;
            if (holes[i].left <= 0f) { holes[i].on = false; continue; }
            HostileShots.ClearWithin(holes[i].at, holes[i].r);
            Draw(holes[i].at, holes[i].r * 2f, 1.2f * dt);
        }
        // napalm pools burn what is in them and push the rest round
        for (int i = 0; i < pools.Length; i++)
        {
            if (!pools[i].on) continue;
            pools[i].left -= dt;
            if (pools[i].left <= 0f) { pools[i].on = false; continue; }
            var live = ClearTarget.Hazards;
            for (int k = 0; k < live.Count; k++)
            {
                var t = live[k];
                if (t == null) continue;
                Vector2 d = (Vector2)t.transform.position - pools[i].at;
                float r = pools[i].r + t.Radius;
                if (d.sqrMagnitude > (r + .35f) * (r + .35f)) continue;
                if (!t.isActiveAndEnabled || !FloatieAim.Valid(t)) continue;
                if (d.sqrMagnitude <= r * r * .5f) { if (!IsBurning(t)) Ignite(t, pools[i].level); }
                else if (DroneForms.Ordinary(t.gameObject, false) && d.sqrMagnitude > 1e-4f)
                    t.transform.position += (Vector3)(d.normalized * DroneWave2Tuning.PoolRepel * dt);   // enemies steer round the fire
            }
        }
        for (int i = 0; i < flashes.Length; i++) if (flashes[i].on) { flashes[i].left -= dt; if (flashes[i].left <= 0f) flashes[i].on = false; }
        DrawFx();
    }

    static void Spread(Vector3 from, int level, ClearTarget skip, float reach)
    {
        var live = ClearTarget.Hazards;
        for (int k = 0; k < live.Count; k++)
        {
            var t = live[k];
            if (t == null || t == skip) continue;
            // (distance first: this runs for every burning enemy every frame, and most of the board fails on distance alone)
            float r = reach + t.Radius;
            if (((Vector2)(t.transform.position - from)).sqrMagnitude > r * r) continue;
            if (!t.isActiveAndEnabled || !FloatieAim.Valid(t) || IsBurning(t)) continue;
            Ignite(t, level);
        }
    }

    // Small enemies within `r` of `at` drawn `step` toward it.
    static void Draw(Vector2 at, float r, float step)
    {
        var live = ClearTarget.Hazards;
        for (int k = 0; k < live.Count; k++)
        {
            var t = live[k];
            if (t == null) continue;
            Vector2 p = t.transform.position;
            if ((p - at).sqrMagnitude > r * r) continue;
            if (!t.isActiveAndEnabled || !FloatieAim.Valid(t) || !DroneForms.Ordinary(t.gameObject, true)) continue;
            t.transform.position = Vector2.MoveTowards(p, at, step);
        }
    }

    // Drawn every frame (also while the world is frozen: nothing moves then, but nothing vanishes).
    public static void DrawFx()
    {
        float now = Time.time;
        for (int i = 0; i < Max; i++)
        {
            var t = es[i].t;
            bool on = t != null && t.isActiveAndEnabled;
            if (on && (es[i].frost.Slow > 0f || es[i].glacierLeft > 0f))
            {
                var sr = frostFx.Get(i, DroneWave2Art.Frost);
                sr.transform.position = t.transform.position + new Vector3(0f, t.Radius * .9f + .08f, 0f);
                float k = es[i].glacierLeft > 0f ? 1f : es[i].frost.Slow / Mathf.Max(.01f, es[i].frostCap);
                sr.transform.localScale = Vector3.one * (es[i].glacierLeft > 0f ? 2.6f : 1.4f + .8f * k);
                sr.color = new Color(1f, 1f, 1f, .45f + .55f * k);
            }
            else frostFx.Hide(i);
            if (on && es[i].burn.Burning)
            {
                var sr = flameFx.Get(i, DroneWave2Art.FlameSprite);
                sr.transform.position = t.transform.position + new Vector3(((i * 7) % 5 - 2) * .03f, -t.Radius * .4f, 0f);
                bool flip = (Mathf.FloorToInt(now * 12f) + i) % 2 == 0;
                sr.transform.localScale = new Vector3(flip ? -1.8f : 1.8f, 1.6f + .3f * Mathf.Sin(now * 20f + i), 1f);
                sr.color = Color.white;
            }
            else flameFx.Hide(i);
        }
        for (int i = 0; i < holes.Length; i++)
        {
            if (!holes[i].on) { holeFx.Hide(i); continue; }
            var sr = holeFx.Get(i, DroneWave2Art.Hole);
            float k = holes[i].left / holes[i].life;
            sr.transform.position = holes[i].at;
            sr.transform.rotation = Quaternion.Euler(0f, 0f, now * 360f);
            sr.transform.localScale = Vector3.one * (holes[i].r * 2f / .23f) * Mathf.Min(1f, (1f - k) * 6f) * (k < .15f ? k / .15f : 1f);
            sr.color = Color.white;
        }
        for (int i = 0; i < pools.Length; i++)
        {
            if (!pools[i].on) { poolFx.Hide(i); continue; }
            var sr = poolFx.Get(i, DroneWave2Art.Pool);
            float k = pools[i].left / pools[i].life;
            sr.transform.position = pools[i].at;
            sr.transform.localScale = Vector3.one * (pools[i].r * 2f / .375f) * (1f + .05f * Mathf.Sin(now * 9f + i));
            sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 3f) * (.75f + .25f * Mathf.Sin(now * 14f + i)));
        }
        for (int i = 0; i < flashes.Length; i++)
        {
            if (!flashes[i].on) { flashFx.Hide(i); continue; }
            var sr = flashFx.Get(i, DroneWave2Art.Ring);
            float k = 1f - flashes[i].left / flashes[i].life;
            sr.transform.position = flashes[i].at;
            sr.transform.localScale = Vector3.one * (flashes[i].r * (.4f + .6f * k) / .48f);
            var c = flashes[i].c;
            sr.color = new Color(c.r, c.g, c.b, 1f - k);
        }
    }

    public static void Fade() { frostFx.Ghost(); flameFx.Ghost(); holeFx.Ghost(); poolFx.Ghost(); flashFx.Ghost(); ReleaseAll(); }
    public static void ReleaseAll()
    {
        for (int i = 0; i < Max; i++) es[i] = default(E);
        for (int i = 0; i < holes.Length; i++) holes[i].on = false;
        for (int i = 0; i < pools.Length; i++) pools[i].on = false;
        for (int i = 0; i < flashes.Length; i++) flashes[i].on = false;
        frostFx.HideAll(); flameFx.HideAll(); holeFx.HideAll(); poolFx.HideAll(); flashFx.HideAll();
    }

    public static void ResetCounters() { Slowed = Frozen = Ignited = BurnTicks = Tugged = Holes = Shatters = PoolsMade = 0; }
}
