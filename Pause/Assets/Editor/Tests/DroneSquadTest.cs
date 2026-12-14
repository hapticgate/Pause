using System.Reflection;
using UnityEngine;
using UnityEditor.SceneManagement;

public static class DroneSquadTest
{
    static int fails;
    static void Check(string label, bool pass)
    {
        Debug.Log((pass ? "[SQUAD] PASS " : "[SQUAD] FAIL ") + label);
        if (!pass) fails++;
    }
    public static void Run() { TestHarness.Exit(Execute()); }
    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try { Opening(); PickupRoute(); Ping(); Modes(); Bosses(); Armour(); Stress(); }
        finally { FloatieBullets.ReleaseAll(); EliteSystem.Clear(); ShotAtoms.BeginRun(3); }
        Debug.Log("[SQUAD] failures: " + fails); return fails;
    }
    static void Fresh()
    {
        ShotFeelTest.FreshScene(); ShotAtoms.BeginRun(3);
        WorldManager.ClearReplayWorld();
    }
    static void Opening()
    {
        Fresh();
        var rig = ShotFeelTest.MakeShip(1, 0, activate: false);
        Check("a fully upgraded ship begins with three visible dormant slots and no bullets", rig.battery.Count == 3 && DroneSquad.ActiveCount == 0 && !rig.battery.Fire(0) && !rig.battery.Fire(1) && !rig.battery.Fire(2));
        DroneSquad.OfferStarter(); DroneSquad.OfferStarter();
        var starters = Object.FindObjectsByType<DroneCorePickup>(FindObjectsSortMode.None);
        Check("the immediate starter is exactly one STRAIGHT coin (user: the first drone is straight)", starters.Length == 1 && starters[0].mode == DroneMode.Straight && DroneSquad.StarterMode == DroneMode.Straight);
        var core = DroneSquad.CollectCore(starters[0].mode); rig.battery.Refresh();
        Check("starter activates only drone 1, STRAIGHT", core.slot == 0 && core.activated && DroneSquad.ActiveCount == 1 && DroneSquad.Mode(0) == DroneMode.Straight && !DroneSquad.IsActive(1));
        float[] rolls = { .9f, .5f };
        int r = 0;
        DroneSquad.ModeRoll = () => rolls[Mathf.Min(r++, rolls.Length - 1)];
        var twin1 = ShotAtoms.Collect(ShotAtom.Twin, .99f);
        var twin2 = ShotAtoms.Collect(ShotAtom.Twin, 0f);
        DroneSquad.ModeRoll = null;
        Check("first two TWIN coins activate dormant drones in order, each with a RANDOM mode (rolled AIMED, SWEEP)", twin1.drone == 1 && twin2.drone == 2 && twin1.activated && twin2.activated && DroneSquad.ActiveCount == 3 && DroneSquad.Mode(1) == DroneMode.Aimed && DroneSquad.Mode(2) == DroneMode.Alternating);
        Check("the roll covers all three modes evenly", DroneSquad.RollMode(0f) == DroneMode.Straight && DroneSquad.RollMode(.34f) == DroneMode.Alternating && DroneSquad.RollMode(.67f) == DroneMode.Aimed && DroneSquad.RollMode(1f) == DroneMode.Aimed);
        bool lostOne;
        DroneSquad.KnockOut(2, out lostOne);
        DroneSquad.ModeRoll = () => 0f;
        DroneSquad.TickKnockOuts(DroneSquad.KnockOutSeconds + .1f);
        DroneSquad.ModeRoll = null;
        Check("a knocked-out drone comes back with the mode it had (SWEEP), not a new roll", lostOne && DroneSquad.IsActive(2) && DroneSquad.Mode(2) == DroneMode.Alternating);
        var arc = ShotAtoms.Collect(ShotAtom.Arc);
        Check("ARC upgrades the predictable weakest eligible drone", arc.drone == 0 && !arc.activated && ShotAtoms.Level(0, ShotAtom.Arc) == 1);
        Check("the upgrade reports actual before/after behavior", DroneUpgradeView.AtomEffect(ShotAtom.Twin, 1, 2) == "+1 BULLET");
        Check("plateau upgrades describe the fan or damage that actually changes",
            DroneUpgradeView.AtomEffect(ShotAtom.Twin, 3, 4) == "WIDER FAN" &&
            DroneUpgradeView.AtomEffect(ShotAtom.Split, 1, 2) == "WIDER SHARDS" &&
            DroneUpgradeView.AtomEffect(ShotAtom.Arc, 1, 2) == "STRONGER ZAP");
        ShotFeelTest.Teardown(rig);
        ShotAtoms.BeginRun(3);
        Check("new run clears activation and restores three dormant slots", DroneSquad.Slots == 3 && DroneSquad.ActiveCount == 0 && !DroneSquad.StarterOffered);
    }
    static void PickupRoute()
    {
        Fresh();
        var catcher = ShotAtomsTest.SpawnShip();
        var battery = FloatieBattery.Attach(catcher.ship, 1, null);
        var core = DroneCorePickup.Build(DroneMode.Aimed, catcher.ship.transform.position);
        var sensor = core.GetComponent<Collider2D>();
        Physics2D.SyncTransforms();
        bool overlap = Physics2D.Distance(catcher.ship.GetComponent<Collider2D>(), sensor).isOverlapped;
        Check("starter core is a real trigger pickup with kinematic physics and hull overlap", sensor.isTrigger && core.GetComponent<Rigidbody2D>().bodyType == RigidbodyType2D.Kinematic && overlap);
        catcher.trigger(sensor);
        Check("the normal pickup collision activates a drone and discovers its core", core == null && DroneSquad.ActiveCount == 1 && Codex.IsDiscovered(CodexCatalogue.DroneCoreId(DroneMode.Aimed)));
        var twin = ShotAtomPickup.Build(ShotAtom.Twin, catcher.ship.transform.position);
        catcher.trigger(twin.GetComponent<Collider2D>());
        Check("the real TWIN pickup path activates the next drone and adds its two-shot upgrade", (twin == null || !twin.GetComponent<Collider2D>().enabled) && DroneSquad.ActiveCount == 2 && ShotAtoms.Level(1, ShotAtom.Twin) == 1);
        var recruit = DroneRewardPickup.Spawn(catcher.ship.transform.position);
        catcher.trigger(recruit.GetComponent<Collider2D>());
        Check("the real boss-reward pickup joins one active drone", recruit == null && DroneSquad.Slots == 4 && DroneSquad.IsActive(3) && battery.Count == 4);
        while (DroneSquad.Slots < DroneSquad.MaxSlots) DroneSquad.AddBossDrone();
        int awarded = score.dustPickups;
        var overflow = DroneRewardPickup.Spawn(catcher.ship.transform.position);
        catcher.trigger(overflow.GetComponent<Collider2D>());
        Check("a capped recruit pays dust once without replacing a drone", overflow == null && DroneSquad.Slots == DroneSquad.MaxSlots && score.dustPickups == awarded + 1);
        while (!DroneSquad.CollectCore(DroneMode.Aimed).maxed) { }
        Check("a fully upgraded matching core pays dust rather than changing the squad", DroneSquad.CoreRecipient(DroneMode.Aimed) == -1 && DroneSquad.CollectCore(DroneMode.Aimed).maxed);
        Object.DestroyImmediate(catcher.ship);
    }

    // THE DRONE UPGRADE PING: a core or the boss's new drone coming in pings once (its own clip), rate-limited, never a shot atom.
    static void Ping()
    {
        Fresh();
        float now = 100f;
        var clock = DroneUpgradePing.Clock; var muted = DroneUpgradePing.MutedSource; var inView = DroneUpgradePing.InView;
        bool seen = false;
        DroneUpgradePing.Clock = () => now; DroneUpgradePing.MutedSource = () => false; DroneUpgradePing.InView = p => seen;
        try
        {
            DroneUpgradePing.Reset();
            var core = DroneCorePickup.Spawn(DroneMode.Aimed, Vector3.zero);
            var watch = core != null ? core.GetComponent<DroneUpgradePingWatch>() : null;
            Check("a drone core spawned out of view is silent (user: no reload for a pickup off screen)", watch != null && DroneUpgradePing.Played == 0);
            watch.Tick();
            Check("... still silent while it stays out of view", DroneUpgradePing.Played == 0 && !watch.Done);
            seen = true;
            watch.Tick();
            Check("a drone core coming into view pings once", DroneUpgradePing.Played == 1 && watch.Done);
            watch.Tick();
            Check("... and only once", DroneUpgradePing.Played == 1);
            var twin = ShotAtomPickup.Build(ShotAtom.Twin, Vector3.zero);
            now += 5f;
            Check("a shot atom does not ping", DroneUpgradePing.Played == 1);
            now += .5f;
            var reward = DroneRewardPickup.Spawn(Vector3.zero);
            Check("a boss's new drone later pings again", reward != null && DroneUpgradePing.Played == 2 && DroneUpgradePing.Held == 0);
            var again = DroneRewardPickup.Spawn(Vector3.zero);
            Check("... and a second inside " + DroneUpgradePing.MinGapSeconds + " s is held, not stacked", DroneUpgradePing.Played == 2 && DroneUpgradePing.Held == 1);
            now += DroneUpgradePing.MinGapSeconds + .01f;
            DroneUpgradePing.MutedSource = () => true;
            DroneCorePickup.Spawn(DroneMode.Aimed, Vector3.zero);
            Check("effects off: counted muted, nothing played", DroneUpgradePing.Played == 2 && DroneUpgradePing.Muted == 1);
            var res = Resources.Load<AudioClip>(DroneUpgradePing.ClipPath);
            var imp = UnityEditor.AssetImporter.GetAtPath("Assets/Audio/Resources/" + DroneUpgradePing.ClipPath + ".wav") as UnityEditor.AudioImporter;
            Check("its own clip loads: mono, 44.1 kHz, under 1.5 s, importer normalize off",
                  res != null && res.channels == 1 && res.frequency == 44100 && res.length < 1.5f && imp != null && imp.forceToMono);
            foreach (var go in new Object[] { core, twin, reward, again }) if (go != null) Object.DestroyImmediate(go is Component c ? c.gameObject : go);
        }
        finally { DroneUpgradePing.Clock = clock; DroneUpgradePing.MutedSource = muted; DroneUpgradePing.InView = inView; DroneUpgradePing.Reset(); }
    }

    static void Modes()
    {
        Fresh();
        var rig = ShotFeelTest.MakeShip(1, 0, activate: false);
        DroneSquad.CollectCore(DroneMode.Straight); DroneSquad.CollectCore(DroneMode.Alternating); DroneSquad.CollectCore(DroneMode.Aimed);
        rig.battery.Refresh();
        rig.battery.Fire(0); float straight = rig.battery.LastAngle[0];
        rig.battery.Fire(1); float left = rig.battery.LastAngle[1];
        rig.battery.Fire(1); float right = rig.battery.LastAngle[1];
        Check("straight is forward and sweep alternates sides predictably", Mathf.Abs(straight) < .001f && left * right < 0f && Mathf.Abs(left) == 25f && Mathf.Abs(right) == 25f);
        var target = new GameObject("aimTarget"); target.tag = "Enimey"; target.transform.position = new Vector3(1f, -1f, 0f); ClearTarget.Ensure(target).SetRadius(.15f);
        rig.battery.Fire(2);
        FloatieBullet shot = null;
        foreach (var bullet in FloatieBullets.All) if (bullet.Active && bullet.Source == 2) shot = bullet;
        bool locked = rig.battery.LastSeekerLocked && shot != null;
        var heading = shot != null ? shot.Heading : Vector3.zero;
        target.transform.position += Vector3.left * 3f;
        if (shot != null) shot.Tick(.01f);
        Check("aimed chooses a direction once; moving targets never bend the bullet", locked && shot != null && (shot.Heading - heading).sqrMagnitude < 1e-8f);
        var match = DroneSquad.CollectCore(DroneMode.Aimed);
        Check("matching core upgrades the matching drone instead of randomly replacing another mode", match.slot == 2 && !match.activated && match.beforeMode == DroneMode.Aimed && match.level == 2);
        ShotFeelTest.Teardown(rig);
        // Exercise the elite reward path after the scripted TWIN / TWIN / ARC opener.
        for (int mode = 1; mode <= 3; mode++)
        {
            Fresh(); AtomSpacing.Reset();
            for (int opening = 0; opening < 3; opening++)
            {
                AtomSpacing.Reset(); ShotAtomDrops.OnEliteKilled(Vector3.up, 0f);
            }
            foreach (var coin in Object.FindObjectsByType<ShotAtomPickup>(FindObjectsSortMode.None)) Object.DestroyImmediate(coin.gameObject);
            AtomSpacing.Released();
            ShotAtomDrops.OnEliteKilled(Vector3.up, 0f);
            Check("elite reward waits for pickup spacing", ShotAtomDrops.Pending == 1);
            AtomSpacing.Reset();
            ShotAtomDrops.Pump(.8f + .2f * ((mode - .5f) / 3f));
            var cores = Object.FindObjectsByType<DroneCorePickup>(FindObjectsSortMode.None);
            Check("elite directional roll releases exactly one " + (DroneMode)mode + " coin",
                  cores.Length == 1 && cores[0].mode == (DroneMode)mode && ShotAtomDrops.Pending == 0 &&
                  Object.FindObjectsByType<ShotAtomPickup>(FindObjectsSortMode.None).Length == 0);
            if (cores.Length != 1) continue;
            var other = DroneCorePickup.SpawnRandom(Vector3.up, 1f).GetComponent<DroneCorePickup>();
            Check("one coin can be claimed only once", cores[0].TryClaim() && !cores[0].TryClaim());
            cores[0].Consume();
            Check("collecting a core leaves another independent drop in place", other != null && other.gameObject.activeSelf && other.TryClaim());
        }
    }
    static void Bosses()
    {
        Fresh();
        DroneSquad.CollectCore(DroneMode.Aimed); DroneSquad.Activate(1); DroneSquad.Activate(2);
        ShotAtoms.SetLevel(ShotAtom.Twin, 4);
        int power = ShotAtoms.PowerLevel;
        ShotAtomDrops.OnBossDestroyed(Vector3.up);
        Check("boss reward is a new drone pickup, not modifier coins", Object.FindObjectsByType<DroneRewardPickup>(FindObjectsSortMode.None).Length == 1 && Object.FindObjectsByType<ShotAtomPickup>(FindObjectsSortMode.None).Length == 0);
        DroneSquad.ModeRoll = () => .5f;
        int first = DroneSquad.AddBossDrone();
        DroneSquad.ModeRoll = null;
        Check("new drone joins active with a rolled mode and useful inherited upgrades", first == 3 && DroneSquad.ActiveCount == 4 && DroneSquad.Mode(3) == DroneMode.Alternating && ShotAtoms.Level(3, ShotAtom.Twin) == 2 && ShotAtoms.PowerLevel >= power);
        while (DroneSquad.Slots < DroneSquad.MaxSlots) DroneSquad.AddBossDrone();
        Check("boss recruitment caps at six without overwriting any drone", DroneSquad.MaxSlots == 6 && DroneSquad.Slots == 6 && DroneSquad.ActiveCount == 6 && DroneSquad.AddBossDrone() == -1 && ShotAtoms.Level(0, ShotAtom.Twin) == 4);
        ShotAtoms.BeginRun(3); Check("a new run clears boss recruits", DroneSquad.Slots == 3 && DroneSquad.ActiveCount == 0);
    }
    public sealed class Target : MonoBehaviour, IShipAttackTargetUncapped
    {
        public int hits;
        public void TakeShipAttack(int ship, float weight, Vector3 at) { hits++; }
    }
    static void Stress()
    {
        Fresh();
        var rig = ShotFeelTest.MakeShip(1, 4, activate: false);
        DroneSquad.CollectCore(DroneMode.Aimed); DroneSquad.Activate(1); DroneSquad.Activate(2);
        while (DroneSquad.Slots < DroneSquad.MaxSlots) DroneSquad.AddBossDrone();
        for (int atom = 0; atom < ShotAtomTuning.Count; atom++) ShotAtoms.SetLevel((ShotAtom)atom, 10);
        rig.battery.Refresh(); GunBoltArt.Prewarm(); FloatieFx.Prebuild();
        var target = new GameObject("endurance target"); target.tag = "Enimey"; target.transform.position = Vector3.up * 2f;
        target.AddComponent<Target>(); ClearTarget.Ensure(target).SetRadius(.5f);
        for (int i = 0; i < 180; i++) rig.battery.Step(1f / 60f);
        int peak = FloatieBullets.Active;
        int pool = FloatieBullets.All.Count;
        bool active = true;
        for (int i = 0; i < DroneSquad.MaxSlots; i++) active &= rig.battery.Shots[i] > 0;
        for (int i = 0; i < 600; i++) { rig.battery.Step(1f / 60f); peak = Mathf.Max(peak, FloatieBullets.Active); }
        Check("all six upgraded aimed drones fire while the bullet pool stays bounded", active && peak <= 128 && FloatieBullets.All.Count == pool && pool <= 128);
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        long allocated = meter ? TestHarness.AllocatedBytes(() =>
        {
            for (int frame = 0; frame < 600; frame++) rig.battery.Step(1f / 60f);
        }) : -1;
        Check("six max-upgrade drones sustain ten seconds of combat without managed allocations", meter && allocated == 0);
        Check("ultimate and drone projectile budgets have independent reserved room", AttackPool.MaxProjectiles == 40 && AttackPool.MaxCombinedProjectiles == 168);
        var boxes = new Bounds[DroneSquad.MaxSlots - 1];
        Check("every additional drone reports a resting envelope for heart/hull avoidance", rig.battery.ExtraRestBounds(boxes) == DroneSquad.MaxSlots - 1);
        bool inView = true;
        var view = ShipTargets.View();
        foreach (float x in new[] { -2f, 0f, 2f })
        foreach (float y in new[] { view.yMin + .7f, -2f, view.yMax - .7f })
        {
            rig.ship.transform.position = new Vector3(x, y, 0f);
            for (int step = 0; step < 90; step++) rig.battery.Step(1f / 60f);   // (the orbit refits the ring to the room, DroneOrbit.Fit)
            for (int i = 0; i < DroneSquad.MaxSlots - 1; i++)
            {
                var extra = rig.battery.Extra(i); extra.Place();
                var bounds = extra.Renderer.bounds;
                inView &= bounds.min.x >= view.xMin - .01f && bounds.max.x <= view.xMax + .01f && bounds.min.y >= view.yMin - .01f && bounds.max.y <= view.yMax + .01f;
            }
        }
        Check("all extra drones stay visible when the ship reaches screen corners", inView);
        var baseSprite = GunBoltArt.For(0);
        bool tiers = GunBoltArt.For(1) != baseSprite && GunBoltArt.For(2) != GunBoltArt.For(1) && GunBoltArt.For(3) != GunBoltArt.For(2);
        Check("gun milestones have distinct cached projectile silhouettes", tiers && GunBoltArt.For(3) == GunBoltArt.For(3));
        ShotFeelTest.Teardown(rig);
    }

    static void Armour()
    {
        Fresh();
        var manager = new GameObject("world").AddComponent<WorldManager>(); manager.SendMessage("Awake");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(WorldManager).GetField("levelBegun", flags).SetValue(manager, true);
        EnemyDef tier3 = null, tier4 = null;
        foreach (var def in EnemyRoster.All)
        { if (def.role == EnemyRole.Fighter && def.tier == 3 && tier3 == null) tier3 = def; if (def.role == EnemyRole.Fighter && def.tier == 4 && tier4 == null) tier4 = def; }
        WorldManager.CurrentIndex = 3;
        typeof(WorldManager).GetField("distanceLeft", flags).SetValue(manager, manager.WorldDistance * .9f);
        Check("early enemies keep two hearts even when the player is strong", Toughness.HeartsFor(tier3) == 2 && Toughness.HeartsFor(tier4) == 2);
        typeof(WorldManager).GetField("distanceLeft", flags).SetValue(manager, manager.WorldDistance * .4f);
        Check("later authored tiers introduce three-heart veterans and four-heart armour", Toughness.HeartsFor(tier3) == 3 && Toughness.HeartsFor(tier4) == 4);
        WorldManager.CurrentIndex = 0;
        typeof(WorldManager).GetField("distanceLeft", flags).SetValue(manager, manager.WorldDistance * .75f);
        PowerCreep.PowerOverride = 0;
        Check("unupgraded opening ships keep ordinary two-heart enemies", Toughness.HeartsFor(tier3) == 2 && Toughness.HeartsFor(tier4) == 2);
        PowerCreep.PowerOverride = 12;
        Check("earned drone power brings veterans into the first world after its opening", Toughness.HeartsFor(tier3) == 3 && Toughness.HeartsFor(tier4) == 3);
        PowerCreep.PowerOverride = 24;
        Check("strong drone builds meet four-heart armoured hulls", Toughness.HeartsFor(tier4) == 4);
        PowerCreep.PowerOverride = -1;
        WorldManager.CurrentIndex = 3;
        var enemy = EnemyFactory.Create(tier4, Vector3.zero, Quaternion.identity, 1f, true);
        Check("extra health has a visible armoured-hull marker", enemy.GetComponent<EnemyHearts>().Max == 4 && enemy.transform.Find("ArmouredPlates") != null);
    }
}
