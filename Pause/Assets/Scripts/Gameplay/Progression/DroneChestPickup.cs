using UnityEngine;

// THE ELITE CHEST and THE BOSS VAULT (RunLevel.Active; docs/dust-levelup.md): the two pickups that open a pick without a
// level-up. Both are Bastion-style armoured boxes; the chest is the vault's smaller cousin.
//
//   ELITE CHEST   a killed elite drops one DronePickDeck.EliteChestChance of the time (17%). It gifts 2-4 upgrades (BoxGifts).
//   BOSS VAULT    every destroyed boss drops one. It gifts 3-6 upgrades, shown together (DroneVaultLineView).
//
// BOTH ARE PULLED INTO THE SHIP (ChestMonster; user: "the elite chests need to be pulled into the player"): a box pops in where the
// elite / boss died, holds a short beat, then flies to the ship by itself, accelerating and following it, and opens just above it
// (something inside knocks, then it breaks: DroneChestOpening). Nothing has to be caught; touching it early only starts the opening.
// The pull runs on the world's clock (a pause holds it), ends with the run, and several boxes go one after another. A box still
// unopened when the level would leave its world (WorldManager.OpenPortal) is opened for the pilot first (Decide / OpenOneNow): the
// gateway waits for the opening and its rewards, so a box never rides into the next planet and is never lost.
// The same holds where the ship leaves (LandingGate: the planet, the lift-off, the portal, the slingshot). A box's rewards open the
// moment its opening is over (DronePicks.CanOpen), even on the planet's approach or with the portal open.
public sealed class DroneChestPickup : MonoBehaviour
{
    public const string ChestSprite = "DronePicks/chest", VaultSprite = "DronePicks/vault";
    public const float ChestUnits = .62f, VaultUnits = .95f;   // drawn width, world units
    // The elite chest is carried (popped in, pulled, broken open in flight) this much bigger, or it is lost against the backdrop.
    // The vault is big enough already, and the held break (DroneChestOpening) sizes itself against the view.
    public const float EliteCarryScale = 1.5f;
    public static float CarriedUnits(PickSource source) { return source == PickSource.BossVault ? VaultUnits : ChestUnits * EliteCarryScale; }
    // under the ship, every enemy and every shot (with the trail under the box), as the in-flight break is
    public const int BoxOrder = DroneChestOpening.FlightOrder - 3, GlowOrder = BoxOrder - 1, TrailOrder = BoxOrder - 2;
    ChestTrail trail;
    public const string ChestName = "eliteChest", VaultName = "bossVault";

    // ---- the drop ----
    public const float PopSeconds = .22f, BobUnits = .06f, BobRadPerSecond = 9f;
    public const float ViewMargin = .8f, LaneShare = .9f;   // the pop spot: where it died, kept this far inside the view and the lane
    public const float BlinkHz = 2.2f;
    // The spot a box dropped at `at` pops in at: where it died, pulled on screen if it died off it.
    public static Vector2 AnchorFor(Vector2 at, float viewTop, float viewBottom, float laneHalfWidth)
    {
        float lane = laneHalfWidth * LaneShare;
        float lo = viewBottom + ViewMargin, hi = Mathf.Max(lo, viewTop - ViewMargin);
        return new Vector2(Mathf.Clamp(at.x, -lane, lane), Mathf.Clamp(at.y, lo, hi));
    }
    // Its scale on arrival: a pop with a small overshoot, 0 at the drop.
    public static float PopAt(float age) { float k = Mathf.Clamp01(age / PopSeconds); if (k <= 0f) return 0f; return k + Mathf.Sin(k * Mathf.PI) * .18f; }
    // The thin glow's blink, 0..1.
    public static float BlinkAt(float age) { return .5f + .5f * Mathf.Sin(age * BlinkHz * 2f * Mathf.PI); }

    // ---- every box on screen, and the gateway's wait ----
    static readonly System.Collections.Generic.List<DroneChestPickup> live = new System.Collections.Generic.List<DroneChestPickup>();
    public static int Alive { get { return live.Count; } }
    public static bool OpensForTests;   // edit-mode tests step the whole sequence, the opening included
    public static DroneChestPickup First { get { return live.Count > 0 ? live[0] : null; } }
    // A dropped box that has not been opened yet (popped in, or flying to the ship).
    public static bool Incoming { get { live.RemoveAll(c => c == null); return live.Count > 0; } }
    public const float GraceSeconds = 4f, MaxHoldSeconds = 30f;
    public enum Hold { Wait, Collect, Release }
    // What the gateway does `waited` seconds after the level would end: wait for the pilot to take the box, open it for them once
    // the grace is up, wait out its opening and cards, then let the gateway open (never later than MaxHoldSeconds). Pure (tests).
    public static Hold Decide(float waited, int alive, bool busy)
    {
        if (waited >= MaxHoldSeconds) return Hold.Release;
        if (alive > 0) return waited < GraceSeconds || busy ? Hold.Wait : Hold.Collect;   // (never a second box opened over one still opening)
        return busy ? Hold.Wait : Hold.Release;
    }
    // The gateway must wait: a box is up or opening, its reward is queued, or a pick is on screen or awaiting the press that
    // flies on. A banked level-up alone starts no wait; once waiting, one about to open is waited for too (Busy).
    public static bool HoldsLeave { get { return live.Count > 0 || DronePicks.BoxPending || OnScreen; } }
    public static bool Busy { get { return DroneChestOpening.Playing > 0 || DronePicks.HoldsGateway; } }
    // Something is in front of the pilot right now (the wait's safety net does not run).
    public static bool OnScreen { get { return DroneChestOpening.Playing > 0 || DronePicks.IsOpen || DronePicks.AwaitingResume; } }
    // The ship is about to leave the world (LandingGate): a box still up is opened, and the answer is "wait" until its rewards
    // have been shown and the pilot flies on. Banked level-ups never hold it (they cannot open on the way out).
    public static bool HoldsCommit()
    {
        if (!RunLevel.Active || buttonClicks.playerDied) return false;
        live.RemoveAll(c => c == null);
        // (it is flying to the ship by itself: only one that cannot get there is opened where it is)
        if (live.Count > 0 && !OnScreen && !DronePicks.BoxPending && (ChestMonster.Ship == null || live[0].Age > ChestMonster.PopBeat + ChestMonster.PullMax + 1f)) OpenOneNow();
        return HoldsLeave;
    }
    // Opens ONE box still up, as if the ship had caught it where it hovers (the gateway asks again once its opening and cards are done: one at a time). 1 or 0.
    public static int OpenOneNow()
    {
        for (int i = live.Count - 1; i >= 0; i--) { var c = live[i]; if (c != null && c.Open() > 0) return 1; }
        return 0;
    }
    // A boss is down and the queue is draining: every box still on its way goes in now.
    public static void BankAll()
    {
        if (!UpgradeQueue.Banking) return;
        for (int i = live.Count - 1; i >= 0; i--) if (live[i] != null) live[i].Open(true);
        live.RemoveAll(c => c == null);
    }
    void OnEnable() { if (!live.Contains(this)) live.Add(this); }
    void OnDisable() { live.Remove(this); }
    // (edit-mode tests add and drop components without Unity's enable / disable callbacks: Spawn and Open keep the list themselves)
    public static void ClearLive() { live.Clear(); }

    Vector2 anchor, pullFrom;
    float age, baseScale = 1f, pullAge, pullSeconds;
    bool pulling;
    SpriteRenderer glow;
    public const float RimWide = 1.12f;  // the rim of light round the crate, as a share of its size
    public Vector2 Anchor { get { return anchor; } }
    public bool Claimed { get { return claimed; } }
    public bool Pulling { get { return pulling; } }
    public float Age { get { return age; } }

    // Another box, its opening or its rewards are in front: this one waits its turn where it popped.
    public static bool PullBlocked { get { return DroneChestOpening.Busy || DronePicks.IsOpen || DronePicks.AwaitingResume || DronePicks.BoxPending; } }

    // (after every other mover: the Magnet and the Tractor cannot drag it off its flight)
    void LateUpdate()
    {
        if (Application.isPlaying) Step(Mathf.Min(Time.deltaTime, .05f));
    }

    // `dt` seconds of the world (0 while it is paused: the pull holds).
    public void Step(float dt)
    {
        if (claimed) return;
        if (buttonClicks.playerDied) { Discard(); return; }
        if (dt <= 0f) return;
        age += dt;
        var ship = ChestMonster.Ship;
        if (!pulling)
        {
            Apply(age);
            if (age < ChestMonster.PopBeat || ship == null || (live.Count > 0 && live[0] != this) || PullBlocked) return;
            pulling = true; pullAge = 0f; pullFrom = transform.position;
            pullSeconds = ChestMonster.PullSeconds(Vector2.Distance(pullFrom, RestSpot(ship)));
            return;
        }
        if (ship != null) pullAge += dt;
        float u = pullSeconds > 0f ? Mathf.Clamp01(pullAge / pullSeconds) : 1f;
        if (ship != null)
        {
            Vector2 p = ChestMonster.PullAt(pullFrom, RestSpot(ship), u);
            transform.position = new Vector3(p.x, p.y, transform.position.z);
            if (trail == null) trail = new ChestTrail(TrailOrder);
            trail.Draw(pullFrom, RestSpot(ship), u, CarriedUnits(source), DroneChestOpening.TintFor(WorldManager.CurrentIndex));
        }
        // it leans into the flight and stretches a little as it speeds up
        float stretch = .14f * Mathf.Sin(u * Mathf.PI);
        transform.localScale = new Vector3(baseScale * (1f - stretch * .5f), baseScale * (1f + stretch), 1f);
        Glow(age);
        if (u >= 1f && !PullBlocked) Open();
    }

    // Where the opening will sit, sized for its swollen crate.
    Vector2 RestSpot(Transform ship)
    {
        Rect view = ChestMonster.View;
        float units = !Freezes(source) ? CarriedUnits(source) : source == PickSource.BossVault ? VaultUnits : ChestUnits;
        float half = units * DroneChestOpening.PeakOnView(source, units, view, !Freezes(source)) * .5f;
        return ChestMonster.Rest(ship.position, ChestMonster.ShipHalf, half, view);
    }

    // The box `at` seconds after its drop, before it is pulled: popped in where it died, shivering (the captures seek with it).
    public void Apply(float at)
    {
        transform.position = new Vector3(anchor.x, anchor.y + Mathf.Sin(at * BobRadPerSecond) * BobUnits * Mathf.Clamp01(at / PopSeconds), transform.position.z);
        transform.localScale = Vector3.one * (baseScale * PopAt(at));
        Glow(at);
    }

    void Glow(float at)
    {
        if (glow == null) return;
        // (brighter and a little wider in flight: it has to be followed with the eye)
        var c = glow.color; c.a = (pulling ? .7f + .25f * BlinkAt(at) : .35f + .4f * BlinkAt(at)) * Mathf.Clamp01(at / .2f); glow.color = c;
        float s = RimWide + (pulling ? .02f : 0f) + .03f * BlinkAt(at);
        glow.transform.localScale = new Vector3(s, s, 1f);
    }

    // (a scene unload takes the box without Open or Discard: its pooled trail goes back all the same)
    void OnDestroy() { ReleaseTrail(); }

    // The run is over: the box goes with it.
    void Discard()
    {
        claimed = true;
        live.Remove(this);
        ReleaseTrail();
        if (Application.isPlaying) Pooled.Destroy(gameObject);
        else Object.DestroyImmediate(gameObject);
    }

    void ReleaseTrail() { if (trail != null) trail.Release(); trail = null; }

    public PickSource source;
    bool claimed;
    // THE BOXES GIFT UPGRADES (BoxGifts): one card each, no choice. False: the old chest picks (three cards, choose one), kept for tests.
    public static bool BoxesGift = true;

    public static int ChestsDropped { get; private set; }
    public static int VaultsDropped { get; private set; }
    public static int Opened { get; private set; }
    public static void BeginRun() { live.Clear(); ChestsDropped = 0; VaultsDropped = 0; Opened = 0; }

    // A killed elite: a chest EliteChestChance of the time (`roll` 0..1; -1 rolls it).
    public static bool OnEliteKilled(Vector3 at, float roll = -1f)
    {
        if (!RunLevel.Active || buttonClicks.playerDied) return false;
        if (roll < 0f) roll = Random.value;
        if (!DronePickDeck.RollEliteChest(roll)) return false;
        ChestsDropped++;
        Spawn(PickSource.EliteChest, at);
        return true;
    }

    public static bool OnBossDestroyed(Vector3 at)
    {
        if (!RunLevel.Active || buttonClicks.playerDied) return false;
        VaultsDropped++;
        // the queue: the vault flies straight in and joins the end of it (the drain opens it last)
        if (BoxesGift && UpgradeQueue.Active)   // (Random Mode too: its pages are the boss's payday)
        {
            UpgradeQueue.BankBox(PickSource.BossVault, BoxGifts.RollTier(Random.value));
            if (Application.isPlaying) UpgradeQueueRunner.Bank(PickSource.BossVault, at);
            return true;
        }
        Spawn(PickSource.BossVault, at);
        return true;
    }

    public static GameObject Spawn(PickSource source, Vector3 at)
    {
        bool vault = source == PickSource.BossVault;
        var go = new GameObject(vault ? VaultName : ChestName);
        go.tag = "pickUp"; go.transform.position = at;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Resources.Load<Sprite>(vault ? VaultSprite : ChestSprite);
        sr.sortingOrder = BoxOrder;
        float units = CarriedUnits(source);
        float native = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
        go.transform.localScale = Vector3.one * (native > 0f ? units / native : 1f);
        var col = go.AddComponent<CircleCollider2D>(); col.isTrigger = true; col.radius = native * .42f * (vault ? 1f : 1f / EliteCarryScale);   // (the touch reach is unchanged)
        var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.gravityScale = 0f;
        var mover = go.AddComponent<moveItemEnmInStrightLine>();
        mover.station = true;   // it is flown by DroneChestPickup.Step: the world's scroll does not carry it off
        var chest = go.AddComponent<DroneChestPickup>(); chest.source = source;
        chest.baseScale = go.transform.localScale.x;
        chest.anchor = AnchorFor(at, CameraFit.ViewTop, CameraFit.ViewBottom, AtomWander.LaneHalfWidth);
        // the blinking light: the crate's own silhouette, a touch larger, behind it, in the world's cue colour (Space: its magenta; never pink elsewhere)
        var halo = new GameObject("Blink");
        halo.transform.SetParent(go.transform, false);
        if (!live.Contains(chest)) live.Add(chest);
        chest.glow = halo.AddComponent<SpriteRenderer>();
        // a tight rim of light: the crate's own shape in flat colour (a tint of the dark art could not be seen), just larger
        chest.glow.sprite = sr.sprite; chest.glow.sortingOrder = GlowOrder;
        if (AtlasLogUi.SilhouetteMaterial != null) chest.glow.sharedMaterial = AtlasLogUi.SilhouetteMaterial;
        var gc = DroneChestOpening.TintFor(WorldManager.CurrentIndex); gc.a = 0f; chest.glow.color = gc;
        halo.transform.localScale = Vector3.one * RimWide;
        SpawnFootprint.Attach(go, Vector2.one * (vault ? VaultUnits : ChestUnits) * .5f, SpawnLayer.Pickup);
        DroneUpgradePing.WhenInView(go);
        return go;
    }

    // Does opening this box stop the flight? Not an elite chest in Random Mode: that one breaks open in flight.
    public static bool Freezes(PickSource source) { return source == PickSource.BossVault || !RandomMode.InRun; }

    // It reached the ship, or the ship touched it (collisionDetection): queues its pick(s). `silent` (BoardSweep: the world is changing under it): no
    // opening animation to hold the world; the rewards are queued all the same.
    public int Open(bool silent = false)
    {
        if (claimed) return 0;
        if (!silent && Application.isPlaying && DroneChestOpening.Busy) return 0;   // one opening at a time (its turn comes)
        claimed = true;
        live.Remove(this);
        Opened++;
        int n;
        var tier = BoxTier.Normal;
        // THE UPGRADE QUEUE: it does not break open now; it goes into the queue, still shut (a shake, then into the icon)
        if (BoxesGift && UpgradeQueue.Banking)
        {
            tier = BoxGifts.RollTier(Random.value);
            UpgradeQueue.BankBox(source, tier);
            if (!silent && Application.isPlaying) UpgradeQueueRunner.Bank(source, transform.position);
            ReleaseTrail();
            if (Application.isPlaying) Pooled.Destroy(gameObject);
            else Object.DestroyImmediate(gameObject);
            return 1;
        }
        if (BoxesGift)
        {
            tier = BoxGifts.RollTier(Random.value);
            n = BoxGifts.Queue(source, tier);
            if (source != PickSource.BossVault) LevelUpAchievements.OnEliteChestOpened();
        }
        else if (source == PickSource.BossVault) n = DronePicks.QueueVault();
        else { DronePicks.Queue(PickSource.EliteChest); n = 1; LevelUpAchievements.OnEliteChestOpened(); }
        // in a run the box is broken open from inside (DroneChestOpening), and its rewards wait for that
        if ((Application.isPlaying || OpensForTests) && !silent)
            DroneChestOpening.Play(source, transform.position, Freezes(source) ? (source == PickSource.BossVault ? VaultUnits : ChestUnits) : CarriedUnits(source), null, tier, !Freezes(source));
        ReleaseTrail();
        if (Application.isPlaying) Pooled.Destroy(gameObject);
        else Object.DestroyImmediate(gameObject);
        return n;
    }
}
