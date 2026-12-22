using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class spawnGoodStuff : MonoBehaviour {

    public GameObject smStar;
    public GameObject midStar;
    // The medium star dust (prefabs/medStar_1). Not wired in the scene: loaded in Start when empty.
    public GameObject medStar;
    public GameObject Atom;
    public GameObject redAtom;
    public GameObject cooldownAtom;
    public GameObject magnetAtom;
    public static bool AtomOnScreen;
    // The live spawner of this scene (the shot atoms' drops ask it for dust when everything is maxed).
    public static spawnGoodStuff Current { get; private set; }

    private float atomDelayTimer;
    private float redAtomDelayTimer;
    private float smStarTimer;
    private float midStarTimer;
    private float atomTimer;
    private float cooldownAtomDelayTimer;
    private float magnetAtomDelayTimer;
    private int magnetSpawned;

    [Header("Blue atoms")]
    [Tooltip("How many blue atoms a planet may hand out, chosen at random " +
             "within this range. One of them is always held back for the end.")]
    public Vector2Int blueAtomsPerWorld = new Vector2Int(3, 5);

    [Tooltip("A blue atom is guaranteed once this many seconds remain in the " +
             "level, so nobody reaches the portal without a shot at one.")]
    public float guaranteeWhenSecondsLeft = 60f;

    [Tooltip("Most red (pause) atoms a planet will hand out, spread randomly " +
             "across the level.")]
    public int redAtomsPerWorld = 5;

    private int redBudget;
    private int redSpawned;
    private int blueBudget;
    private int blueSpawned;
    private int cooldownBudget;
    private int cooldownSpawned;
    private bool blueGuaranteeUsed;
    private int lastWorld = -1;

    // used for random int for generating stars
    int max;

	// Use this for initialization
	void Start () {

        AtomOnScreen = false;
        Current = this;
        smStarTimer = 7f;
        midStarTimer = 14f;
        atomTimer = Random.Range(20f, 45f);
        redAtomDelayTimer = 10f;
        if (medStar == null) medStar = Resources.Load<GameObject>(PickupArt.MediumStarPrefab);
        if (cooldownAtom == null) cooldownAtom = Resources.Load<GameObject>("prefabs/cooldownAtom");
        if (magnetAtom == null) magnetAtom = Resources.Load<GameObject>("prefabs/" + MagnetPull.ObjectName);
        resetBlueBudget();
        AtomSpacing.Reset();
        AtomSpawnBias.Reset();
        Prewarm();
	
	}

    // Update is called once per frame
    void Update() {
        // DUST LEVEL-UPS: the dust pools fill a little every frame from the scene's load (PrewarmDust)
        if (DustWarming) StepDustWarm();
        // nothing new arrives during a planetfall's descent (Planetfall) or
        // a lift-off and its interlude (Liftoff)
        // (DUST LEVEL-UPS: pieces a burst held back so it would not build a pile of objects in one frame)
        if (RunLevel.Active) DustDrops.Pump();
        if (Planetfall.SuspendsSpawning || Liftoff.SuspendsSpawning || PortalArrival.SuspendsSpawning || OrbitSling.SuspendsSpawning) return;
        if (TouchInput.IsPressed && !buttonClicks.playerDied)
        {
            spawn();
        }
        else if (score.pauseCounter <= 0 && !buttonClicks.playerDied)
        {
            spawn();
        }
    


    }


    // Each planet gets its own allowance.
    void resetBlueBudget()
    {
        // x2 the inspector range (PickupRules.ShieldAtomRateMultiplier).
        blueBudget = PickupRules.ShieldAtomBudget(Random.Range(blueAtomsPerWorld.x, blueAtomsPerWorld.y + 1));
        blueSpawned = 0;
        // (x1.5 with the fusion spawn multiplier: PickupRules.PauseAtomBudget)
        redBudget = PickupRules.PauseAtomBudget(redAtomsPerWorld);
        redSpawned = 0;
        redAtomDelayTimer = Random.Range(15f, 40f);
        // violet capacitors: budget and delays in PickupRules
        cooldownBudget = Mathf.Max(0, PickupRules.CooldownAtomsPerWorld);
        cooldownSpawned = 0;
        cooldownAtomDelayTimer = PickupRules.CooldownAtomFirstDelay();
        // magnetic atoms: budget and delays in PickupRules
        magnetSpawned = 0;
        magnetAtomDelayTimer = PickupRules.MagnetAtomFirstDelay();
        blueGuaranteeUsed = false;
        atomTimer = Random.Range(20f, 45f);
        AtomSpawnBias.NewWorld();   // a fresh complement allowance
    }

    void spawn() { spawn(Time.deltaTime); }

    // dt is explicit so a headless test can step a run (Time.deltaTime is 0
    // outside Play mode); PickupRulesTest drives it.
    void spawn(float dt)
    {
        // a new planet restores the allowance
        int world = WorldManager.Instance != null ? WorldManager.CurrentIndex : 0;
        if (world != lastWorld)
        {
            lastWorld = world;
            resetBlueBudget();
        }

        // Star dust runs x3 during a boss encounter, blue atoms x2 always
        // (PickupRules); red and violet atoms keep the plain clock.
        float dustDt = dt * PickupRules.StarDustRate() * AdaptiveDifficulty.DustScale;
        smStarTimer -= dustDt;
        midStarTimer -= dustDt;
        // (THE GRAVITY RUN: every atom's clock x GravityRun.AtomRate, the spacing gap with it, and its atoms charged at
        // 1 / AtomRate of the allowance: GravityRun.ChargeAtom)
        float atomRush = GravityRun.AtomRate;
        atomTimer -= dt * atomRush * PickupRules.ShieldAtomRate * HazardScaling.ShieldRate;   // thinner with a big drone squad (HeartTierTuning.ShieldMin)
        redAtomDelayTimer -= dt * atomRush * AdaptiveDifficulty.RecoveryScale * PickupRules.PauseAtomRate;
        cooldownAtomDelayTimer -= dt * atomRush * PickupRules.CooldownAtomRate;
        magnetAtomDelayTimer -= dt * atomRush * PickupRules.MagnetAtomRate;
        // No two atoms (this spawner's or the green one's) within
        // AtomSpacing.Gap: one that comes due inside it waits its turn.
        AtomSpacing.Tick(dt * atomRush);
        // ...and the same atom not twice in a row within FusionTuning.SameKindGap,
        // plus the occasional fusion partner after a catch (AtomSpawnBias)
        AtomSpawnBias.Tick(dt);
        // A coin earned by a killed elite or boss that was waiting for the spacing gap (ShotAtomDrops).
        DroneSquad.LightStarter();   // drone 1, the ship's signature drone (DroneStarters)
        ShotAtomDrops.Pump();
        // DUST LEVEL-UPS: no dust trails, star dust drops only from enemy deaths (DustDrops)
        bool trails = !RunLevel.Active;
        if (trails && smStarTimer <= 0)
        {
            smStarTimer = Random.Range(5f, 7f);
            Vector3 randomStarPos = new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), transform.position.y, transform.rotation.z);
            // spawn up tp 5 sm stars in a row for collecting
            max = Random.Range(4, 10);
            for (int i = 0; i < max; i++)
            {
                spawnSmStar(i, randomStarPos);
            }
           
            
        }
        if(trails && midStarTimer <= 0)
        {

            midStarTimer = Random.Range(10f, 14f);
            Vector3 randomStarPos = new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), transform.position.y, transform.rotation.z);
            // spawn up to 3 mid stars for collecting
            max = Random.Range(3, 6);
            for (int i = 0; i < max; i++)
            {
                spawnMidStar(i, randomStarPos);
            }  
        }
        // DEV: a fusion combo picked in Options (FusionTestMode, developer mode only):
        // only that combo's atoms, steadily, instead of the normal allowances.
        if (FusionTestMode.Active)
        {
            AtomKind devKind;
            if (FusionTestMode.Due(dt, out devKind)) spawnDevAtom(devKind);
            return;
        }
        // The boss fight's own atoms (BossFreeShotAtoms: the free shots and the fight's planned help): a due one
        // waits out the spacing gap like any atom, but goes BEFORE the level's allowance below -- the allowance's
        // atoms used to take the free slot first, frame after frame, and could push a planned free shot a gap or
        // two past its place in the fight (BossFreeShotAtomsTest). Not part of the allowance.
        if (BossEncounter.FreeAtomDue && AtomSpacing.Ready)
        {
            var kind = BossEncounter.FreeAtomKind;
            BossEncounter.FreeAtomReleased();
            BossAtomsReleased[(int)kind]++;
            switch (kind)
            {
                case BossFreeShotAtoms.Kind.Shield: spawnAtom(); break;
                case BossFreeShotAtoms.Kind.Capacitor: if (cooldownAtom != null) spawnCooldownAtom(); else spawnAtom(); break;
                case BossFreeShotAtoms.Kind.Heal: if (Random.value <= HealScaling.Rate) spawnHealAtom(); break;
                default: spawnRedAtom(); break;
            }
        }

        // Blue atoms used to arrive every 6-9 seconds, which made a shield and
        // boost routine. They are now a scarce, per-planet allowance.
        int reserve = blueGuaranteeUsed ? 0 : 1;   // always hold one back for the end
        if (atomTimer <= 0 && blueSpawned < blueBudget - reserve && AtomSpacing.Ready && AtomSpawnBias.Allows(AtomKind.Shield))
        {
            atomDelayTimer = Random.Range(55f, 95f);
            spawnAtom();
            blueSpawned += GravityRun.ChargeAtom(AtomKind.Shield);
            atomTimer = atomDelayTimer;
        }

        // The held-back one, released near the portal.
        if (!blueGuaranteeUsed && WorldManager.Instance != null &&
            WorldManager.Instance.SecondsLeftInWorld <= guaranteeWhenSecondsLeft &&
            blueSpawned < blueBudget && AtomSpacing.Ready)
        {
            blueGuaranteeUsed = true;
            spawnAtom();
            blueSpawned++;
            atomTimer = Random.Range(55f, 95f);
        }
        // Red atoms were arriving every 5-10 seconds, so pauses were effectively
        // unlimited. Now a fixed allowance per planet, spread across the level.
        // (Held back through a boss encounter: the fight hands out exactly
        // BossFreeShotAtoms.Count of its own, below.)
        if (redAtomDelayTimer <= 0 && redSpawned < redBudget && AtomSpacing.Ready && !BossEncounter.Running && AtomSpawnBias.Allows(AtomKind.Pause))
        {
            redAtomDelayTimer = Random.Range(50f, 90f);
            spawnRedAtom();
            redSpawned += GravityRun.ChargeAtom(AtomKind.Pause);
        }


        if (cooldownAtom != null && cooldownAtomDelayTimer <= 0 && cooldownSpawned < cooldownBudget && AtomSpacing.Ready &&
            AtomSpawnBias.Allows(AtomKind.Capacitor))
        {
            cooldownAtomDelayTimer = PickupRules.CooldownAtomRepeatDelay();
            spawnCooldownAtom();
            cooldownSpawned += GravityRun.ChargeAtom(AtomKind.Capacitor);
        }

        // The magnetic atom: a fixed allowance per planet, held back through a
        // boss fight (the delay keeps running, so it arrives right after).
        if (magnetAtom != null && magnetAtomDelayTimer <= 0 && magnetSpawned < PickupRules.MagnetAtomsPerWorld &&
            AtomSpacing.Ready && !BossEncounter.Running && AtomSpawnBias.Allows(AtomKind.Magnet))
        {
            magnetAtomDelayTimer = PickupRules.MagnetAtomRepeatDelay();
            spawnMagnetAtom();
            magnetSpawned += GravityRun.ChargeAtom(AtomKind.Magnet);
        }

        // A fusion partner asked for after a catch (AtomSpawnBias), out of
        // its own allowance, after the same atom spacing as any atom.
        if (AtomSpawnBias.Due && AtomSpacing.Ready) spawnComplement();

        // A power-up refund (PowerUpRefund): the guaranteed drop its use
        // meter earned, after the same atom spacing as any atom.
        if (PowerUpRefund.Due && AtomSpacing.Ready) spawnRefund();
    }

    // The shot atoms' drop when every unlocked atom is at its cap: a bright star of dust where the coin would have been.
    public void DropDust(Vector3 at)
    {
        if (midStar != null) Place(midStar, at);
    }

    // DUST LEVEL-UPS (DustDrops): one piece of an enemy's dust, where it died. The same pooled pickups as the trails.
    // EXACTLY at `at` (the spot the body died on): never through Place / SpawnSpace.PickupSpot, which moves a pickup that
    // overlaps an enemy's footprint to a random x of the lane -- and the dying enemy's own footprint is still there, so the
    // dust used to appear somewhere else on the screen. The piece pours out from here (DustPour).
    public GameObject DropStar(DustSize size, Vector3 at)
    {
        GameObject prefab = DustPrefab(size);
        return prefab != null ? PrefabPool.Get(prefab, at, transform.rotation, SpecFor(prefab).dress) : null;
    }

    GameObject DustPrefab(DustSize size) { return size == DustSize.Large ? midStar : size == DustSize.Medium && medStar != null ? medStar : smStar; }

    // A fraction (1 / 2 / 3 quarters: DustBitPickup), exactly at `at`: a code-built pickup out of its own pool.
    public GameObject DropBit(int quarters, Vector3 at)
    {
        return PrefabPool.Get(DustBitPickup.Key(quarters), BitFactory(quarters), at, transform.rotation);
    }

    // The three fractions' factories, made once per spawner (a lambda per call allocated a closure for every piece, even
    // when the pool already had one waiting and never called it).
    System.Func<GameObject>[] bitFactories;
    System.Func<GameObject> BitFactory(int quarters)
    {
        if (bitFactories == null)
        {
            bitFactories = new System.Func<GameObject>[DustBitPickup.Kinds];
            for (int i = 0; i < DustBitPickup.Kinds; i++) { int q = DustBitPickup.Values[i]; bitFactories[i] = () => BuildBit(q); }
        }
        return bitFactories[Mathf.Max(0, DustBitPickup.IndexOf(quarters))];
    }

    // (drawn at the small star's own scale and sorting, so one art pixel of a bit is one art pixel of a 1)
    GameObject BuildBit(int quarters)
    {
        Vector3 scale = smStar != null ? smStar.transform.localScale * PickupArt.InGameScale(smStar) : Vector3.one;
        // (the 2 and the 4 wear the 1's and the 3's star until their own art is in the family sheet: DustBitPickup.Art)
        GameObject lend = quarters >= 16 && medStar != null ? medStar : smStar;
        Sprite fallback = lend != null && lend.TryGetComponent(out SpriteRenderer lr) ? lr.sprite : null;
        return DustBitPickup.Build(quarters, scale, smStar != null ? smStar.GetComponent<SpriteRenderer>() : null, fallback, quarters >= 16 ? 1.1f : 1.3f);
    }

    // Is an idle pooled piece of this worth waiting (so dropping one builds nothing)? (1 / 2 / 3 quarters: a fraction;
    // 4 / 12 / 20: the 1 / 3 / 5.)
    public bool DustPooled(int quarters)
    {
        if (!PrefabPool.Enabled) return true;
        return DustDrops.IsBit(quarters) ? PrefabPool.FreeCount(DustBitPickup.Key(quarters)) > 0 : PrefabPool.FreeCount(DustPrefab(DustDrops.SizeOf(quarters))) > 0;
    }

    // DUST LEVEL-UPS: THE DUST POOLS ARE FILLED FROM THE SCENE'S LOAD, deep enough that the biggest burst builds nothing. A
    // boss burst at its cap is 44 of each fraction, 80 ones, 28 threes and 8 fives, on top of the ordinary shower (the sim's
    // ~3 pieces a second living a few seconds each, an elite's 20): the pools fill to DustPrewarm* idle pieces and keep up
    // to DustCap* (the surplus of a rare overlap is kept, not destroyed).
    //
    // INCREMENTALLY (about 470 pickups and their trail children were built in one go in Start, a hitch on every run
    // start): Start only sets the caps; every frame from then on builds pieces until DustWarmBudgetMs is spent (at least
    // one a frame), one pool after another so every size fills together, until every pool is full. A burst that comes
    // before it is done holds back what the pool cannot serve and builds at most DustDrops.MaxBuildsPerFrame a frame
    // (DustDrops.Pump); once it is done a burst builds nothing.
    //
    // The pools are not kept across replays: the pieces live in the scene (a load takes them, PrefabPool.OnSceneLoaded),
    // and how they are dressed depends on the run (DustPourPiece is only added while RunLevel.Active, read again every run),
    // so a pool kept from a run with the flag off would hand out pieces with no pour. The warm-up is spread instead.
    //
    // THE LINGER (DustLinger) keeps a poured piece on the board up to ~15 s (4.5 s until Dec 21; before that it scrolled off in about one), so more are
    // alive at once: the fraction and 1 pools are deeper by the ordinary shower's longer stay (DustLingerTest sizes them
    // against a capped boss burst, an elite's cluster and two kills a second lingering their full life).
    public const int DustPrewarmBit = 270, DustPrewarmSmall = 150, DustPrewarmMedium = 48, DustPrewarmLarge = 20;
    public const int DustCapBit = 300, DustCapSmall = 260, DustCapMedium = 96, DustCapLarge = 48;
    public const int DustPrewarmTwo = 36, DustCapTwo = 90, DustPrewarmFour = 18, DustCapFour = 48;   // the 2 and the 4
    public const float DustWarmBudgetMs = 2f;
    public bool DustWarming { get; private set; }
    public int DustWarmedPieces { get; private set; }   // built by the warm-up so far (tests)
    static readonly System.Diagnostics.Stopwatch warmClock = new System.Diagnostics.Stopwatch();

    // Starts the warm-up: the caps now, the pieces over the frames that follow (StepDustWarm).
    public void PrewarmDust()
    {
        if (!PrefabPool.Enabled) return;
        PrefabPool.SetCap(smStar, DustCapSmall);
        if (medStar != null) PrefabPool.SetCap(medStar, DustCapMedium);
        PrefabPool.SetCap(midStar, DustCapLarge);
        for (int i = 0; i < DustBitPickup.Kinds; i++) PrefabPool.SetCap(DustBitPickup.Key(DustBitPickup.Values[i]), DustBitCap(DustBitPickup.Values[i]));
        DustWarming = true;
        DustWarmedPieces = 0;
    }

    // One frame of the warm-up: builds idle pieces until `budgetMs` is spent (at least one), round-robin over the pools so
    // every size fills together. False once every pool is full (and from then on).
    public bool StepDustWarm(float budgetMs = DustWarmBudgetMs)
    {
        if (!DustWarming) return false;
        if (!PrefabPool.Enabled) { DustWarming = false; return false; }
        warmClock.Reset();
        warmClock.Start();
        do
        {
            if (!WarmNext()) { DustWarming = false; break; }
            DustWarmedPieces++;
        }
        while (warmClock.Elapsed.TotalMilliseconds < budgetMs);
        warmClock.Stop();
        return DustWarming;
    }

    // Finishes the warm-up now (tests, tools).
    public void CompleteDustWarm() { while (StepDustWarm(float.MaxValue)) { } }

    // Builds ONE idle piece, in the next pool (round-robin) still short of its prewarm depth. False when every pool is full.
    const int WarmPools = DustBitPickup.Kinds + 3;
    // The idle depth of a code-built pool: the fractions are the bulk of every pour; the 2 and the 4 are far fewer.
    static int DustBitCap(int quarters) { return quarters >= 16 ? DustCapFour : quarters >= 8 ? DustCapTwo : DustCapBit; }
    static int DustBitPrewarm(int quarters) { return quarters >= 16 ? DustPrewarmFour : quarters >= 8 ? DustPrewarmTwo : DustPrewarmBit; }
    int warmCursor;
    bool WarmNext()
    {
        for (int tried = 0; tried < WarmPools; tried++)
        {
            int k = warmCursor;
            warmCursor = (warmCursor + 1) % WarmPools;
            if (WarmPool(k)) return true;
        }
        return false;
    }

    bool WarmPool(int k)
    {
        if (k < DustBitPickup.Kinds) { int q = DustBitPickup.Values[k]; return PrefabPool.WarmOne(DustBitPickup.Key(q), BitFactory(q), DustBitPrewarm(q)); }
        if (k == DustBitPickup.Kinds) return PrefabPool.WarmOne(smStar, DustPrewarmSmall, SpecFor(smStar).dress);
        if (k == DustBitPickup.Kinds + 1) return medStar != null && PrefabPool.WarmOne(medStar, DustPrewarmMedium, SpecFor(medStar).dress);
        return PrefabPool.WarmOne(midStar, DustPrewarmLarge, SpecFor(midStar).dress);
    }

    // One atom of the dev fusion test's combo (no allowance, no boss limits).
    void spawnDevAtom(AtomKind kind)
    {
        Vector3 pos = new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), transform.position.y, transform.rotation.z);
        switch (kind)
        {
            case AtomKind.Shield: spawnAtom(); break;
            case AtomKind.Pause: spawnRedAtom(); break;
            case AtomKind.Capacitor: if (cooldownAtom != null) spawnCooldownAtom(); break;
            case AtomKind.Magnet: if (magnetAtom != null) spawnMagnetAtom(); break;
            case AtomKind.Heal:
                {
                    Vector2 half = Vector2.one * HealAtom.TargetDiameter * .5f;
                    Vector3 at = SpawnSpace.PickupSpot(new Vector3(pos.x, CameraFit.ViewTop + .5f, 0f), half, -RailInset.PickupLaneHalf, RailInset.PickupLaneHalf);
                    SpawnFootprint.Attach(HealAtom.SpawnPooled(at), half, SpawnLayer.Pickup);
                    AtomSpacing.Released();
                    AtomSpawnBias.Released(AtomKind.Heal);
                }
                break;
        }
    }

    // The partner AtomSpawnBias asked for: pulled forward out of that atom's
    // own per-world allowance (never extra), never in a boss fight; its own
    // clock restarts from the usual repeat delay. Dropped if the allowance is spent.
    void spawnComplement()
    {
        bool boss = BossEncounter.Running;
        bool released = false;
        switch (AtomSpawnBias.PendingKind)
        {
            case AtomKind.Shield:
                if (!boss && Atom != null && blueSpawned < blueBudget - (blueGuaranteeUsed ? 0 : 1))
                {
                    spawnAtom();
                    blueSpawned++;
                    atomTimer = Random.Range(55f, 95f);
                    released = true;
                }
                break;
            case AtomKind.Pause:
                if (!boss && redAtom != null && redSpawned < redBudget)
                {
                    spawnRedAtom();
                    redSpawned++;
                    redAtomDelayTimer = Random.Range(50f, 90f);
                    released = true;
                }
                break;
            case AtomKind.Capacitor:
                if (!boss && cooldownAtom != null && cooldownSpawned < cooldownBudget)
                {
                    spawnCooldownAtom();
                    cooldownSpawned++;
                    cooldownAtomDelayTimer = PickupRules.CooldownAtomRepeatDelay();
                    released = true;
                }
                break;
            case AtomKind.Magnet:
                if (!boss && magnetAtom != null && magnetSpawned < PickupRules.MagnetAtomsPerWorld)
                {
                    spawnMagnetAtom();
                    magnetSpawned++;
                    magnetAtomDelayTimer = PickupRules.MagnetAtomRepeatDelay();
                    released = true;
                }
                break;
        }
        AtomSpawnBias.Resolve(released);
    }

    // The refund's drop: an ordinary atom (same prefab, spawn and visuals),
    // marked so collecting and using it never feeds the meter again.
    void spawnRefund()
    {
        var kind = PowerUpRefund.Pick(score.pauseCounter, collisionDetection.atomCheck, Random.value);
        GameObject prefab = kind == PowerUpRefund.Kind.Pause ? redAtom
            : kind == PowerUpRefund.Kind.Shield ? Atom
            : kind == PowerUpRefund.Kind.Capacitor ? cooldownAtom : null;
        if (prefab == null) return;
        Vector3 pos = new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), transform.position.y, transform.rotation.z);
        var go = Place(prefab, pos);
        AtomSpin.AddTo(go);
        go.AddComponent<RefundMark>().kind = kind;
        AtomSpacing.Released();
        PowerUpRefund.OnIssued(kind);
    }
    // Each star in a cluster used to share vPos.x, so a whole burst landed
    // in one straight vertical line at a single horizontal spot. Rolling a
    // fresh x per star spreads the cluster across the lane instead, while
    // the vPos.y + pos stagger (unchanged) still keeps them from all
    // spawning on top of each other at once.
    // A star's x: random across the lane, pulled toward the ship while the
    // pilot is doing well (AdaptiveDifficulty.LaneFollow) so the chain has
    // something in reach. 0 follow (the default) is the plain roll.
    static collisionDetection laneShip;
    static float StarX()
    {
        float x = Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf);
        float follow = AdaptiveDifficulty.LaneFollow;
        if (follow <= 0f) return x;
        if (laneShip == null) laneShip = FindFirstObjectByType<collisionDetection>();
        if (laneShip == null) return x;
        return Mathf.Clamp(Mathf.Lerp(x, laneShip.transform.position.x, follow), -RailInset.PickupLaneHalf, RailInset.PickupLaneHalf);
    }

    // Of every small-dust trail, this share of the stars are medium dust (worth more, drawn bigger), so the
    // middle size shows up in most trails: ~2 per 6-star trail. Overall pickup dust moves only a few percent
    // (see DustEconomyTest): a medium pays 0.75 against the small's 0.5.
    public const float MediumShare = .18f;

    // The prefab for the index-th star of a trail: a medium with MediumShare chance (roll in 0..1), else the small.
    public GameObject TrailStar(float roll)
    {
        return medStar != null && roll < MediumShare ? medStar : smStar;
    }

    void spawnSmStar(int pos, Vector3 vPos)
    {
        Vector3 spawner = new Vector3(StarX(), vPos.y + pos, vPos.z);
        Place(TrailStar(Random.value), spawner);
    }
    void spawnMidStar(int pos, Vector3 vPos)
    {
        Vector3 spawner = new Vector3(StarX(), vPos.y + pos, vPos.z);
        Place(midStar, spawner);
    }
    // will make you invensiable for a few seconds.
    void spawnAtom()
    {

        Vector3 randomStarPos = new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), transform.position.y, transform.rotation.z);
        // spawn 3 enimies at the same time
        AtomSpin.AddTo(Place(Atom, randomStarPos));
        AtomSpacing.Released();
        AtomSpawnBias.Released(AtomKind.Shield);

    }
    // Boss-fight plan atoms released this session, by BossFreeShotAtoms.Kind (tests).
    public static readonly int[] BossAtomsReleased = new int[4];

    void spawnHealAtom()
    {
        if (!BossEncounter.TryReserveHealAtom()) return;   // boss fight: max 2 heal atoms
        Vector2 half = Vector2.one * HealAtom.TargetDiameter * .5f;
        Vector3 at = SpawnSpace.PickupSpot(new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), CameraFit.ViewTop + .5f, 0f), half, -RailInset.PickupLaneHalf, RailInset.PickupLaneHalf);
        SpawnFootprint.Attach(HealAtom.SpawnPooled(at), half, SpawnLayer.Pickup);
        AtomSpacing.Released();
        AtomSpawnBias.Released(AtomKind.Heal);
    }

    void spawnRedAtom()
    {
        if (!BossEncounter.TryReserveRedAtom()) return;   // boss fight: max 2 red atoms
        Vector3 randomStarPos = new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), transform.position.y, transform.rotation.z);
        AtomSpin.AddTo(Place(redAtom, randomStarPos));
        AtomSpacing.Released();
        AtomSpawnBias.Released(AtomKind.Pause);
    }
    void spawnCooldownAtom()
    {
        Vector3 randomStarPos = new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), transform.position.y, transform.rotation.z);
        AtomSpin.AddTo(Place(cooldownAtom, randomStarPos));
        AtomSpacing.Released();
        AtomSpawnBias.Released(AtomKind.Capacitor);
    }

    void spawnMagnetAtom()
    {
        Vector3 randomStarPos = new Vector3(Random.Range(-RailInset.PickupLaneHalf, RailInset.PickupLaneHalf), transform.position.y, transform.rotation.z);
        AtomSpin.AddTo(Place(magnetAtom, randomStarPos));
        AtomSpacing.Released();
        AtomSpawnBias.Released(AtomKind.Magnet);
    }

    // Placement only (SpawnSpace): a pickup lands clear of the enemies'
    // footprints when there's room nearby (another x, or a short lift above
    // the spawn line), and reserves its spot so enemy spawns prefer to keep
    // off it. Soft both ways -- on a packed board it keeps its spot.
    GameObject Place(GameObject prefab, Vector3 pos)
    {
        var spec = SpecFor(prefab);
        pos = SpawnSpace.PickupSpot(pos, spec.half, -RailInset.PickupLaneHalf, RailInset.PickupLaneHalf);
        // pooled (PrefabPool): built and dressed once per instance, then reused
        return PrefabPool.Get(prefab, pos, transform.rotation, spec.dress);
    }

    // What a prefab needs to spawn as a pickup, worked out once: its footprint and how an instance
    // is dressed (the in-game scale, the soft halo, the footprint, an atom's spin).
    sealed class PickupSpec
    {
        public Vector2 half;
        public System.Action<GameObject> dress;
    }
    static readonly Dictionary<GameObject, PickupSpec> specs = new Dictionary<GameObject, PickupSpec>();
    static readonly PickupSpec NoPrefab = new PickupSpec { half = Vector2.one * .2f };

    static PickupSpec SpecFor(GameObject prefab)
    {
        if (prefab == null) return NoPrefab;
        PickupSpec spec;
        if (specs.TryGetValue(prefab, out spec) && spec.dress != null) return spec;
        // star dust flies PickupArt.StarDustScale bigger: its footprint too
        Vector2 half = SpawnSpace.BodyHalf(prefab) * PickupArt.InGameScale(prefab);
        spec = new PickupSpec { half = half };
        spec.dress = go =>
        {
            PickupArt.ApplyInGameScale(go, prefab);
            PickupGlow.Dress(go);   // star dust's soft halo (atoms: AtomSpin.AddTo)
            SpawnFootprint.Attach(go, half, SpawnLayer.Pickup);
            // (DUST LEVEL-UPS: a star's pour and its trail ghost are made with it, at prewarm, never mid-run)
            if (RunLevel.Active && PickupArt.IsStarDust(go)) DustPourPiece.Ensure(go);
            PickupKind kind;
            if (PickupArt.TryKindOf(go, out kind) && PickupGlow.IsAtom(kind)) AtomSpin.AddTo(go);   // (the callers add it too: a no-op then)
        };
        specs[prefab] = spec;
        return spec;
    }

    // Scene start: the pools hold a few instances of every pickup, so the first spawns build nothing.
    // (No-op outside play.)
    void Prewarm()
    {
        if (!PrefabPool.Enabled) return;
        if (RunLevel.Active) { PrewarmDust(); }
        else PrefabPool.Prewarm(smStar, 12, SpecFor(smStar).dress);
        PrefabPool.Prewarm(midStar, 6, SpecFor(midStar).dress);
        if (medStar != null) PrefabPool.Prewarm(medStar, 4, SpecFor(medStar).dress);
        PrefabPool.Prewarm(Atom, 1, SpecFor(Atom).dress);
        PrefabPool.Prewarm(redAtom, 1, SpecFor(redAtom).dress);
        PrefabPool.Prewarm(cooldownAtom, 1, SpecFor(cooldownAtom).dress);
        PrefabPool.Prewarm(magnetAtom, 1, SpecFor(magnetAtom).dress);
        HealAtom.Prewarm(1);
    }
}
