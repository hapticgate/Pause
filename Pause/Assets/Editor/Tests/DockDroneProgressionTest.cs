using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.UI;

public static class DockDroneProgressionTest
{
    static int fails;
    static void Check(string text, bool ok) { Debug.Log((ok ? "[DOCK-DRONE] PASS " : "[DOCK-DRONE] FAIL ") + text); if (!ok) fails++; }
    public static void Run() { TestHarness.Exit(Execute()); }
    static void Level(int ship, int level)
    {
        PlayerPrefs.SetString(ShipId.OwnedKey(ship), "True");
        for (int skin = 1; skin < ShipSkins.CountFor(ship); skin++) PlayerPrefs.SetInt(ShipSkins.OwnedKey(ship, skin), skin <= level ? 1 : 0);
        PlayerPrefs.SetInt("spawnShip", ship);
    }
    public static int Execute()
    {
        fails = 0; using var sandbox = new TestHarness.Sandbox();
        DeveloperUnlocks.SetEnabled(false); startMenu.youAreInTutorial = false;
        int[] expected = { 3, 3, 3, 3, 3 };   // every ship starts with 3 drones whatever its colours (the colours no longer unlock drones)
        foreach (int ship in ShipId.All)
        for (int tier = 0; tier <= 4; tier++)
        {
            Level(ship, tier); ShotAtoms.BeginRun();
            bool count = DroneSquad.StartingFor(ship) == expected[tier] && ShotAtoms.DroneCount == expected[tier] && DroneSquad.Slots == expected[tier];
            DroneSquad.CollectCore(DroneMode.Aimed);
            for (int coin = 0; coin < 8; coin++) ShotAtoms.Collect(ShotAtom.Twin);
            Check(ShipId.NameOf(ship) + " tier " + tier + ": coins activate only dock-unlocked slots", count && DroneSquad.ActiveCount == expected[tier] && DroneSquad.Slots == expected[tier]);
            int recruited = DroneSquad.AddBossDrone();
            Check("boss recruit adds one slot beyond the dock allowance", recruited == expected[tier] && DroneSquad.Slots == expected[tier] + 1);
        }
        Check("starter hull prices and upgrades remain accessible", shopingShips.CostFor(1) == 0f && shopingShips.CostFor(2) == 300f && ShipSkins.PriceOf(1, 1) == 50f && ShipSkins.PriceOf(2, 1) == 50f);
        Check("ship 15 is the 15k price anchor", shopingShips.CostFor(15) == 15000f && shopingShips.CostFor(7) > shopingShips.CostFor(15));
        Offscreen(); Paused(); DockBadges();
        return fails;
    }
    static void Offscreen()
    {
        ShotFeelTest.FreshScene();
        var camera = Camera.main;
        foreach (float halfHeight in new[] { 5f, 8.7f, 11f })
        {
            camera.orthographicSize = halfHeight; camera.transform.position = new Vector3(0f, 2f, -10f);
            var modifier = ShotAtomPickup.Spawn(ShotAtom.Twin, Vector3.zero);
            var core = DroneCorePickup.Spawn(DroneMode.Aimed, Vector3.zero);
            DroneCorePickup.SpawnRandom(Vector3.zero, .5f);
            bool hidden = modifier.GetComponent<SpriteRenderer>().bounds.min.y > halfHeight + 2f;
            foreach (var pickup in Object.FindObjectsByType<DroneCorePickup>(FindObjectsSortMode.None)) hidden &= pickup.GetComponent<SpriteRenderer>().bounds.min.y > halfHeight + 2f;
            Check("all modifier/mode coins enter above camera top " + halfHeight, hidden);
            foreach (var pickup in Object.FindObjectsByType<DroneCorePickup>(FindObjectsSortMode.None)) Object.DestroyImmediate(pickup.gameObject);
            Object.DestroyImmediate(modifier);
        }
        Bounds hull = new Bounds(Vector3.zero, new Vector3(.7f, 1f, 0f));
        Vector3 bank = HealBankIcon.Place(hull, false, default, new Rect(-3f, -5f, 6f, 10f), .25f, true);
        Check("a banked heal sits directly under the hull", Mathf.Abs(bank.x) < .001f && bank.y < hull.min.y && !ShipUiSlots.Overlaps(HealBankIcon.FootprintAt(bank, .25f, true), hull));
    }
    // The drone strip is the same live and paused (the paused review rows are retired: every drone's line is always up).
    static void Paused()
    {
        EditorSceneLoader.Open("gameS1"); ShotAtoms.BeginRun(3);
        var rig = ShotFeelTest.MakeShip(1, 4, activate: true);
        while (DroneSquad.Slots < DroneSquad.MaxSlots) DroneSquad.AddBossDrone(); rig.battery.Refresh();
        for (int drone = 0; drone < DroneSquad.MaxSlots; drone++) ShotAtoms.SetLevel(drone, ShotAtom.Twin, drone % 10 + 1);
        var hud = new GameObject(ShotAtomHud.HostName).AddComponent<ShotAtomHud>();
        TouchInput.PressedOverride = () => false; score.pauseCounter = 5;
        hud.SendMessage("Update");
        bool levels = true;
        for (int drone = 0; drone < DroneSquad.MaxSlots; drone++) levels &= hud.ChipLabel(drone, 0) == "x" + (drone % 10 + 1) && hud.ChipAtom(drone, 0) == ShotAtom.Twin;
        Check("paused, the strip still shows all six drone lines with their own levels", hud.LineCount == DroneSquad.MaxSlots && levels);
        bool separated = true;
        for (int drone = 1; drone < DroneSquad.MaxSlots; drone++)
            separated &= hud.LineRoot(drone).anchoredPosition.y + hud.LineRoot(drone).sizeDelta.y <= hud.LineRoot(drone - 1).anchoredPosition.y;
        Check("all lines remain distinct and inside the screen", separated && hud.LineRoot(DroneSquad.MaxSlots - 1).anchoredPosition.y >= ScreenInfo.SafeArea.yMin);
        bool inert = true;
        foreach (var graphic in hud.GetComponentsInChildren<Graphic>(true)) inert &= !graphic.raycastTarget;
        ShotAtoms.SetLevel(0, ShotAtom.Twin, 0);
        ShotAtoms.SetLevel(1, ShotAtom.Arc, 2);
        hud.SendMessage("Update");
        Check("each line omits uncollected upgrades", hud.ChipsAt(0) == 0 && hud.ChipLabel(0, 0) == null && hud.ChipsAt(1) == 2);
        Check("the strip never intercepts the resume press", inert);
        TouchInput.PressedOverride = () => true; hud.SendMessage("Update");
        Check("flight keeps the same lines", hud.LineCount == DroneSquad.MaxSlots);
        Object.DestroyImmediate(hud.gameObject);
        ShotFeelTest.Teardown(rig); TouchInput.PressedOverride = null; score.pauseCounter = 0;
    }
    static void DockBadges()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Level(3, 3);
        var root = new GameObject("Dock"); var bay = DockBay.Create(root.transform, 3, AtlasLogUi.FindFont());
        bay.RefreshStatus(true, false, shopingShips.CostFor(3));
        Check("owned berth shows current health and the three starting drones", bay.ShowsLoadout && bay.DroneCountText == "3" && bay.HealthCountText == ShipLives.Max(3).ToString());
        foreach (Facing facing in System.Enum.GetValues(typeof(Facing)))
        {
            bay.SetFacing(facing);
            bay.SetLabelScale(1f);
            Check("wall loadout stays below its larger number: " + facing,
                bay.LoadoutPosition.y < bay.NumberRect.yMin && Mathf.Abs(bay.LoadoutPosition.x - bay.NumberRect.center.x) < .001f);
        }
        Level(3, 4); bay.RefreshStatus(true, true, shopingShips.CostFor(3));
        Check("berth badge updates immediately after the final upgrade", bay.DroneCountText == "3");
        bay.RefreshStatus(false, false, shopingShips.CostFor(3));
        Check("locked silhouette does not expose owned loadout badges", !bay.ShowsLoadout);
    }
}
