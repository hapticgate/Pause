using UnityEngine;

// THE ELITE CHEST and THE BOSS VAULT (RunLevel.Active; docs/dust-levelup.md): the two pickups that open a pick without a
// level-up. Both are Bastion-style armoured boxes; the chest is the vault's smaller cousin.
//
//   ELITE CHEST   a killed elite drops one DronePickDeck.EliteChestChance of the time (12%). Catching it opens ONE pick on
//                 the Elite odds (Rare 70 / Epic 27 / Legendary 3) in which AT LEAST ONE of the three cards is Epic or better.
//   BOSS VAULT    every destroyed boss drops one. Catching it opens 1, 3 or 5 picks (70 / 25 / 5 %), one after another,
//                 each on the Boss odds (Epic 90 / Legendary 10).
//
// BOTH HOVER IN PLACE (user, 2026-12-22: the vault "activated after the player started landfall on the next planet"; it "should stay
// around the same area ... with a blinking light"): a box does not scroll or fall. It pops in where the elite / boss died, drifts to a
// hover spot on screen inside the lane and clear of the rails, bobs gently, and pulses a thin glow in its world's cue colour until the
// ship takes it. A box still uncollected when the level would leave its world (WorldManager.OpenPortal) is opened for the pilot first
// (Decide / OpenOneNow): the gateway waits for the opening and its rewards, so a box never rides into the next planet and is never lost.
// The same holds where the ship leaves (LandingGate: the planet, the lift-off, the portal, the slingshot). A box's rewards open the
// moment its opening is over (DronePicks.CanOpen), even on the planet's approach or with the portal open.
public sealed class DroneChestPickup : MonoBehaviour
{
    public const string ChestSprite = "DronePicks/chest", VaultSprite = "DronePicks/vault";
    public const float ChestUnits = .62f, VaultUnits = .95f;   // drawn width, world units
    public const string ChestName = "eliteChest", VaultName = "bossVault";

    // ---- hover ----
    public const float ArriveSeconds = .55f, PopSeconds = .25f, BobUnits = .10f, BobRadPerSecond = 2.1f;
    public const float TopMargin = 4.0f, BottomMargin = 3.0f, LaneShare = .85f;   // the hover spot: this far under the view's top / over its bottom, inside this share of the lane
    public const float BlinkHz = 1.4f;
    // The spot a box dropped at `at` hovers at: on screen, inside the lane, clear of the rails, the top band and the ship's floor.
    public static Vector2 AnchorFor(Vector2 at, float viewTop, float viewBottom, float laneHalfWidth)
    {
        float lane = laneHalfWidth * LaneShare;
        float lo = viewBottom + BottomMargin, hi = Mathf.Max(lo, viewTop - TopMargin);
        return new Vector2(Mathf.Clamp(at.x, -lane, lane), Mathf.Clamp(at.y, lo, hi));
    }
    // Where it is `age` seconds after dropping: eased from the drop to the hover spot, then bobbing. Pure (tests).
    public static Vector2 HoverAt(Vector2 from, Vector2 anchor, float age)
    {
        float k = Mathf.Clamp01(age / ArriveSeconds); k = k * k * (3f - 2f * k);
        var p = Vector2.Lerp(from, anchor, k);
        p.y += Mathf.Sin(Mathf.Max(0f, age) * BobRadPerSecond) * BobUnits * k;
        return p;
    }
    // Its scale on arrival: a pop with a small overshoot, 0 at the drop.
    public static float PopAt(float age) { float k = Mathf.Clamp01(age / PopSeconds); if (k <= 0f) return 0f; return k + Mathf.Sin(k * Mathf.PI) * .18f; }
    // The thin glow's blink, 0..1.
    public static float BlinkAt(float age) { return .5f + .5f * Mathf.Sin(age * BlinkHz * 2f * Mathf.PI); }

    // ---- every box on screen, and the gateway's wait ----
    static readonly System.Collections.Generic.List<DroneChestPickup> live = new System.Collections.Generic.List<DroneChestPickup>();
    public static int Alive { get { return live.Count; } }
    public static DroneChestPickup First { get { return live.Count > 0 ? live[0] : null; } }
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
        if (live.Count > 0 && !OnScreen && !DronePicks.BoxPending) OpenOneNow();
        return HoldsLeave;
    }
    // Opens ONE box still up, as if the ship had caught it where it hovers (the gateway asks again once its opening and cards are done: one at a time). 1 or 0.
    public static int OpenOneNow()
    {
        for (int i = live.Count - 1; i >= 0; i--) { var c = live[i]; if (c != null && c.Open() > 0) return 1; }
        return 0;
    }
    void OnEnable() { if (!live.Contains(this)) live.Add(this); }
    void OnDisable() { live.Remove(this); }
    // (edit-mode tests add and drop components without Unity's enable / disable callbacks: Spawn and Open keep the list themselves)
    public static void ClearLive() { live.Clear(); }

    Vector2 from, anchor;
    float born = -1f, baseScale = 1f;
    SpriteRenderer glow;
    public Vector2 Anchor { get { return anchor; } }
    public bool Claimed { get { return claimed; } }

    void Update()
    {
        if (born < 0f || claimed) return;
        Apply(Time.unscaledTime - born);
    }

    // The box `age` seconds after its drop (Update's own body; the captures seek with it).
    Vector2 lastSet; bool hasLast;
    public void Apply(float age)
    {
        // moved from outside since we last placed it (the Magnet drone pulls boxes at its higher levels): carry the hover spot along
        if (hasLast)
        {
            Vector2 d = (Vector2)transform.position - lastSet;
            if (d.sqrMagnitude > 1e-8f) { from += d; anchor += d; }
        }
        Vector2 p = HoverAt(from, anchor, age);
        transform.position = new Vector3(p.x, p.y, transform.position.z);
        lastSet = p; hasLast = true;
        float pop = PopAt(age);
        transform.localScale = Vector3.one * (baseScale * pop);
        if (glow != null)
        {
            var c = glow.color; c.a = (.10f + .42f * BlinkAt(age)) * Mathf.Clamp01(age / .4f); glow.color = c;
            float s = 1.10f + .06f * BlinkAt(age);
            glow.transform.localScale = new Vector3(s, s, 1f);
        }
    }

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
        sr.sortingOrder = 9;
        float units = vault ? VaultUnits : ChestUnits;
        float native = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
        go.transform.localScale = Vector3.one * (native > 0f ? units / native : 1f);
        var col = go.AddComponent<CircleCollider2D>(); col.isTrigger = true; col.radius = native * .42f;
        var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.gravityScale = 0f;
        var mover = go.AddComponent<moveItemEnmInStrightLine>();
        mover.station = true;   // it hovers (DroneChestPickup.Update): the world's scroll does not carry it off
        var chest = go.AddComponent<DroneChestPickup>(); chest.source = source;
        chest.from = at; chest.baseScale = go.transform.localScale.x; chest.born = Application.isPlaying ? Time.unscaledTime : -1f;
        chest.anchor = AnchorFor(at, CameraFit.ViewTop, CameraFit.ViewBottom, AtomWander.LaneHalfWidth);
        // the blinking light: the crate's own silhouette, a touch larger, behind it, in the world's cue colour (Space: its magenta; never pink elsewhere)
        var halo = new GameObject("Blink");
        halo.transform.SetParent(go.transform, false);
        if (!live.Contains(chest)) live.Add(chest);
        chest.glow = halo.AddComponent<SpriteRenderer>();
        chest.glow.sprite = sr.sprite; chest.glow.sortingOrder = 8;
        var gc = DroneChestOpening.TintFor(WorldManager.CurrentIndex); gc.a = 0f; chest.glow.color = gc;
        halo.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
        SpawnFootprint.Attach(go, Vector2.one * units * .5f, SpawnLayer.Pickup);
        DroneUpgradePing.WhenInView(go);
        return go;
    }

    // Does catching this box stop the flight for its opening? Not an elite chest under RANDOM UPGRADES.
    public static bool Freezes(PickSource source) { return source == PickSource.BossVault || !RandomUpgrades.Enabled; }

    // Caught by the ship (collisionDetection): queues its pick(s). `silent` (BoardSweep: the world is changing under it): no
    // opening animation to hold the world; the rewards are queued all the same.
    public int Open(bool silent = false)
    {
        if (claimed) return 0;
        claimed = true;
        live.Remove(this);
        Opened++;
        int n;
        var tier = BoxTier.Normal;
        if (BoxesGift)
        {
            tier = BoxGifts.RollTier(Random.value);
            n = BoxGifts.Queue(source, tier);
            if (source != PickSource.BossVault) LevelUpAchievements.OnEliteChestOpened();
        }
        else if (source == PickSource.BossVault) n = DronePicks.QueueVault();
        else { DronePicks.Queue(PickSource.EliteChest); n = 1; LevelUpAchievements.OnEliteChestOpened(); }
        // in a run the box splits open where it was caught (DroneChestOpening), and its pick waits for that
        if (Application.isPlaying && !silent && !Freezes(source)) ChestOpenAudio.Play(source, tier != BoxTier.Normal, .1f);
        else if (Application.isPlaying && !silent) DroneChestOpening.Play(source, transform.position, source == PickSource.BossVault ? VaultUnits : ChestUnits, null, tier);
        if (Application.isPlaying) Pooled.Destroy(gameObject);
        else Object.DestroyImmediate(gameObject);
        return n;
    }
}
