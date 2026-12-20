using UnityEngine;

// THE ELITE CHEST and THE BOSS VAULT (RunLevel.Active; docs/dust-levelup.md): the two pickups that open a pick without a
// level-up. Both are Bastion-style armoured boxes; the chest is the vault's smaller cousin.
//
//   ELITE CHEST   a killed elite drops one DronePickDeck.EliteChestChance of the time (12%). Catching it opens ONE pick on
//                 the Elite odds (Rare 70 / Epic 27 / Legendary 3) in which AT LEAST ONE of the three cards is Epic or better.
//   BOSS VAULT    every destroyed boss drops one. Catching it opens 1, 3 or 5 picks (70 / 25 / 5 %), one after another,
//                 each on the Boss odds (Epic 90 / Legendary 10).
//
// Both fall slowly (the boss drone's linger: half the normal pickup descent), so they stay collectable.
public sealed class DroneChestPickup : MonoBehaviour
{
    public const string ChestSprite = "DronePicks/chest", VaultSprite = "DronePicks/vault";
    public const float ChestUnits = .62f, VaultUnits = .95f;   // drawn width, world units
    public const string ChestName = "eliteChest", VaultName = "bossVault";

    public PickSource source;
    bool claimed;
    // THE BOXES GIFT UPGRADES (BoxGifts): one card each, no choice. False: the old chest picks (three cards, choose one), kept for tests.
    public static bool BoxesGift = true;

    public static int ChestsDropped { get; private set; }
    public static int VaultsDropped { get; private set; }
    public static int Opened { get; private set; }
    public static void BeginRun() { ChestsDropped = 0; VaultsDropped = 0; Opened = 0; }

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
        go.AddComponent<DroneChestPickup>().source = source;
        var wander = AtomWander.Roll(); wander.descentScale = DroneRewardPickup.LingerDescentScale; mover.SetWander(wander);
        SpawnFootprint.Attach(go, Vector2.one * units * .5f, SpawnLayer.Pickup);
        DroneUpgradePing.WhenInView(go);
        return go;
    }

    // Caught by the ship (collisionDetection): queues its pick(s).
    public int Open()
    {
        if (claimed) return 0;
        claimed = true;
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
        if (Application.isPlaying) DroneChestOpening.Play(source, transform.position, source == PickSource.BossVault ? VaultUnits : ChestUnits, null, tier);
        if (Application.isPlaying) Pooled.Destroy(gameObject);
        else Object.DestroyImmediate(gameObject);
        return n;
    }
}
