using UnityEngine;

// CROWN OF WARDENS: the Gold Warden's ultimate (user, 2026-12-20: "every other ship's ultimate, but it fires random ultimates from
// other ships"; "2 attacks at level 1 and 3 with an upgrade, each upgrade adds new random attacks from past ships and once it is fully
// upgraded it can trigger 5 ultimates back to back"; "each trigger is a random one from the past ones"; the pool is only the ships the
// pilot has UNLOCKED, "to incentivize other unlocks"). It replaces the old sentries.
//
// Each firing rolls a FRESH set of DIFFERENT ultimates out of the pool (CrownPoolInto: every ship the pilot owns but the Warden) and fires
// them BACK TO BACK, CrownGap seconds apart, from the Warden's hull, exactly as those ships fly them: their own runners, art, sounds and
// signatures. HOW MANY depends only on the Warden's colours (the loadout's `shots`: 2, 3, 4, 4, 5 by weapon level, ShipWeaponUpgrades).
// The set is never the set of the firing before. Each borrowed ultimate flies at the Warden's weapon level, and its boss damage is scaled
// by the count (UltimateAudit.CrownGuestScale) so the whole chain takes CrownLead(count) x the best single ultimate off a boss: 1.15x with
// 2, 1.6x with 5. The Warden stays the best ship overall at every level (UltimateAudit).
//
// Edge cases: fewer than CrownMinCount owned ships (a dev / test save, a legacy owner): the pool is every ship. A pool smaller than the
// count: the whole pool fires, then the shuffle wraps, so only then can a ship repeat.
//
// How it is built: a GUEST runner per borrowed ship (a child object of the Warden's runner, made the first time that ship is picked, then
// reused: nothing allocates per frame and the guests never exceed the roster). The host steps them (Step -> StepGuests) so the world
// pause, the hit rules and the cinematic hold all behave as for any other ultimate; the host's own run fires the chain on its clock and
// lasts while a guest is still playing. At most CrownMaxConcurrent guests play at once (a late one waits up to CrownMaxWait), and the NEXT
// set is rolled right after a firing so its guests, art and sounds are ready a firing ahead.
public partial class ShipAttackRunner
{
    public const int WardenShip = 7;
    public const int CrownMinCount = 2, CrownMaxCount = 5;
    public const float CrownGap = .4f;            // seconds between one ultimate and the next of the chain
    public const int CrownMaxConcurrent = 4;      // heavy FX cap: a guest due while this many play waits ...
    public const float CrownMaxWait = 1.2f;       // ... at most this long
    public const int CrownQuickCount = 2;         // a red atom's free shot chains this many (the shortened versions)

    // ---------------------------------------------------------------- the pool and the picking (pure: the tests drive it)

    static bool CanBeLent(int id)
    {
        return id != WardenShip && ShipLoadoutTable.Has(id) && ShipLoadoutTable.AttackFor(id) != ShipAttack.CrownOfWardens;
    }

    // THE ONE PLACE the lenders are chosen: every ship the pilot owns (developer mode owns all) but the Warden itself. With fewer than
    // CrownMinCount of them (a dev / test save, a legacy owner) it is every ship. Fills `buf` (32 long), returns how many.
    public static int CrownPoolInto(int[] buf)
    {
        int n = 0;
        foreach (int id in ShipId.All) if (CanBeLent(id) && ShipId.IsOwned(id)) buf[n++] = id;
        if (n >= CrownMinCount) return n;
        n = 0;
        foreach (int id in ShipId.All) if (CanBeLent(id)) buf[n++] = id;
        return n;
    }

    static readonly int[] poolScratch = new int[32];
    // How many ultimates are in the Warden's crown right now (the dock shows it: CROWN POOL: n SHIPS).
    public static int CrownPoolCount() { return CrownPoolInto(poolScratch); }

    // How many ultimates a firing chains with this loadout (the Warden's `shots`, from its colours).
    public static int CrownCountFor(ShipLoadout l) { return Mathf.Clamp(l.shots, CrownMinCount, CrownMaxCount); }
    public static int CrownCountAtLevel(int level) { return CrownCountFor(ShipWeaponUpgrades.LoadoutAt(WardenShip, level)); }

    // xorshift32: the picker's random numbers (a state of 0 is replaced). Deterministic for a given state, so tests can replay it.
    public static uint NextRandom(ref uint state)
    {
        if (state == 0u) state = 0x9e3779b9u;
        state ^= state << 13; state ^= state >> 17; state ^= state << 5;
        return state;
    }

    public static int CrownMask(int[] ids, int count)
    {
        int m = 0;
        for (int i = 0; i < count; i++) m |= 1 << ids[i];
        return m;
    }

    static readonly int[] pickScratch = new int[32];

    // `count` ships from pool[0..poolCount) in the random order they will fire, all different while the pool lasts (a pool smaller than
    // the count wraps and repeats), and whose SET is not `prevMask` (bits by ship id; 0: no previous firing). Writes them to `ids`; no
    // allocation.
    public static void PickCrownSet(ref uint rng, int prevMask, int count, int[] ids, int[] pool, int poolCount)
    {
        int n = Mathf.Min(poolCount, pickScratch.Length);
        count = Mathf.Clamp(count, 1, ids.Length);
        if (n <= 0) { for (int i = 0; i < count; i++) ids[i] = 0; return; }
        for (int attempt = 0; attempt < 24; attempt++)
        {
            for (int i = 0; i < n; i++) pickScratch[i] = pool[i];
            for (int i = 0; i < n; i++)   // Fisher-Yates over the whole pool: the first count of it, wrapping when the pool is short
            {
                int j = i + (int)(NextRandom(ref rng) % (uint)(n - i));
                int tmp = pickScratch[i]; pickScratch[i] = pickScratch[j]; pickScratch[j] = tmp;
            }
            for (int i = 0; i < count; i++) ids[i] = pickScratch[i % n];
            if (CrownMask(ids, count) != prevMask || count >= n) return;
        }
        // (unreachable in practice) swap the last pick for a pool ship outside the set
        for (int i = 0; i < n; i++)
        {
            bool inSet = false;
            for (int k = 0; k < count; k++) inSet |= ids[k] == pool[i];
            if (!inSet) { ids[count - 1] = pool[i]; return; }
        }
    }

    // ---------------------------------------------------------------- the host side

    ShipAttackRunner[] guests;                              // by ship id, made on first use
    uint crownRng;
    int crownPrevMask;                                      // the set that fired last
    readonly int[] crownNext = new int[CrownMaxCount];      // the set that fires next (rolled ahead so its guests and clips are ready)
    readonly int[] crownPool = new int[32];
    int crownNextCount, crownNextPoolMask;
    readonly int[] crownLast = new int[CrownMaxCount];      // the set that fired this time (tests, HUD)
    int crownLastCount;
    float guestScale = 1f, guestBudget = .5f;               // (a guest) its boss share and its elite budget share, set by the host as it fires
    public int CrownFirings { get; private set; }
    public int CrownFiredCount => crownLastCount;
    public int CrownFired(int i) { return i >= 0 && i < crownLastCount ? crownLast[i] : 0; }
    public int CrownNextCount => crownNextCount;
    public int CrownNext(int i) { return i >= 0 && i < crownNextCount ? crownNext[i] : 0; }
    // Tests: seed the picker, so a run can be replayed.
    public void SeedCrown(uint seed) { crownRng = seed; crownNextCount = 0; }

    void EnsureCrownNext()
    {
        int want = CrownCountFor(loadout);
        int poolCount = CrownPoolInto(crownPool);
        int poolMask = CrownMask(crownPool, poolCount);
        // a new ship bought (or a level gained) since the set was rolled: roll it again from the pool as it is now
        if (crownNextCount == want && crownNextPoolMask == poolMask) return;
        if (crownRng == 0u) crownRng = (unchecked((uint)System.Environment.TickCount) | 1u) * 2654435761u;
        PickCrownSet(ref crownRng, crownPrevMask, want, crownNext, crownPool, poolCount);
        crownNextCount = want;
        crownNextPoolMask = poolMask;
        for (int i = 0; i < want; i++) PrepareGuest(crownNext[i]);
    }

    // Everything a borrowed ultimate would otherwise load or build on the cinematic frame, done a firing ahead: its guest runner,
    // its art (weapon sheet, attack strips) and its sounds (queued through FirstUseWarm's paced steps).
    void PrepareGuest(int id)
    {
        GuestOf(id);
        WeaponArt.QueueWarm(id);
        ShipFxArt.QueueWarm(id);
        UltimateAudio.QueueWarmGuest(id);
    }

    // The Warden's runner rolls its first set as it is set up, so the first firing finds everything ready.
    public void PrepareCrown() { if (ship == WardenShip && host == null) EnsureCrownNext(); }

    // The guest runner of `id` (made once).
    ShipAttackRunner GuestOf(int id)
    {
        if (guests == null) guests = new ShipAttackRunner[ShipId.Last + 1];
        if (id < 1 || id >= guests.Length) return null;
        var g = guests[id];
        if (g != null) return g;
        var go = new GameObject("~CrownGuest" + id);
        go.transform.SetParent(transform, false);
        g = go.AddComponent<ShipAttackRunner>();
        g.host = this;
        g.Setup(id);
        guests[id] = g;
        return g;
    }

    public float NoseOffsetForTests => noseOffset;
    public bool HasGuest(int id) { return guests != null && id >= 0 && id < guests.Length && guests[id] != null; }
    public ShipAttackRunner GuestRunner(int id) { return HasGuest(id) ? guests[id] : null; }

    void StartCrown(AttackRun run)
    {
        EnsureCrownNext();
        int total = run.quick ? Mathf.Min(CrownQuickCount, crownNextCount) : crownNextCount;
        if (run.crown == null) run.crown = new int[CrownMaxCount];
        for (int i = 0; i < total; i++) { run.crown[i] = crownNext[i]; crownLast[i] = crownNext[i]; }
        crownLastCount = total;
        run.hops = total;        // how many to chain
        run.fired = 0;           // ... and how many have gone
        crownPrevMask = CrownMask(crownLast, total);
        CrownFirings++;
        crownNextCount = 0;
        EnsureCrownNext();       // the next set, rolled now so its guests and sounds are ready
        // (the first guest goes out on the Step(run, 0) that follows)
    }

    // The chain: the next ultimate is due every CrownGap; a late one (too many playing) waits, but never more than CrownMaxWait.
    // The run ends once the last has gone and no guest is still playing.
    void StepCrownRun(AttackRun run)
    {
        int total = run.hops;
        while (run.fired < total)
        {
            float due = run.fired * CrownGap;
            if (run.t < due) break;
            if (run.t < due + CrownMaxWait && BusyGuests() >= CrownMaxConcurrent) break;
            int id = run.crown[run.fired];
            bool fired = FireGuest(id, total, run.quick);
            if (fired) CrownCue(id, run.fired);
            run.fired++;
        }
        // the whole chain has gone: the cinematic hold (spawns, boss intros waiting) is over, as the sentries' was once they stood;
        // the guests play out on their own
        if (run.fired >= total) run.slowDone = true;
        if (run.fired >= total && run.t > .05f && !GuestsBusy) run.active = false;
    }

    // True when the guest started its ultimate.
    bool FireGuest(int id, int total, bool quick)
    {
        float was = ShipAttackHits.GuestBoost;
        bool fired = false;
        try
        {
            var g = GuestOf(id);
            if (g == null) return false;
            var hullNose = Nose;               // (reads the hull's nose into noseOffset)
            if (hullNose.y < -1e6f) return false;
            g.noseOffset = noseOffset;         // the guest's attacks read its own noseOffset directly: it is the Warden's
            g.guestScale = UltimateAudit.CrownGuestScale(id, total);
            g.guestBudget = 1f / total;        // an elite takes about one budget a chain (each ultimate brings its share)
            ShipAttackHits.GuestBoost = g.guestScale;
            fired = quick ? g.FireFree() : g.Fire();   // a red atom's free shot: the shortened versions (one with no free slot sits out)
        }
        catch (System.Exception e)
        {
            // a guest that cannot fly never takes the Warden's firing (nor the rest of the chain) down with it
            Debug.LogError("CrownOfWardens: guest " + id + " failed: " + e);
        }
        finally { ShipAttackHits.GuestBoost = was; }
        return fired;
    }

    // Each ultimate's name as it fires, over the ship (stepped up so a chain stays readable), in the free shot's word style.
    void CrownCue(int id, int index)
    {
        var hud = ScoreHud.Current;
        if (hud == null) return;
        hud.ShowWord(ShipLoadoutTable.For(id).attackName, transform.position + Vector3.up * (1.3f + .3f * (index % 4)), TagPalette.Reward);
    }

    int BusyGuests()
    {
        int n = 0;
        if (guests == null) return 0;
        for (int i = 0; i < guests.Length; i++) if (guests[i] != null && guests[i].ActiveRuns > 0) n++;
        return n;
    }

    public bool GuestsBusy => BusyGuests() > 0;

    void StepGuests(float dt)
    {
        if (guests == null) return;
        for (int i = 0; i < guests.Length; i++)
        {
            var g = guests[i];
            if (g == null) continue;
            float was = ShipAttackHits.GuestBoost;
            ShipAttackHits.GuestBoost = g.guestScale;
            try { g.StepBody(dt, false); }
            finally { ShipAttackHits.GuestBoost = was; }
        }
    }

    void StopGuests()
    {
        if (guests == null) return;
        for (int i = 0; i < guests.Length; i++) if (guests[i] != null) guests[i].StopAll();
    }
}
