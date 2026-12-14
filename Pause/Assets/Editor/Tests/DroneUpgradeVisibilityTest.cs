using System.IO;
using UnityEngine;
using UnityEngine.UI;

// DRONE UPGRADES YOU CAN SEE (user, 2026-12-13; DroneUpgradeView, DroneUpgradeMarks, DroneCatchFx, ShotAtomHud):
//
//   1. View   what each drone shows per level: its notches (core level, 0 when dormant), its mode tint, its growth, its top
//             upgrades biggest first (never the shared RAPID), and the catch labels' words for every atom and level.
//   2. Marks  on the drones in the world: a 6-drone squad wears one notch arc + up to two badges each, sized off the drone, tinted by
//             mode, faint enough (alpha, size) and under every hostile shot's sorting; a core level grows the drone; a catch flashes
//             its arc; nothing for a knocked-out drone or a dead ship. The arc's pixel art leaves the top (the muzzle) open.
//   3. Catch  the upgrade flies into the drone that got it (FlySeconds), it lands (flash), its line floats over that drone, RAPID
//             flies to every drone, two lines never overlap, one drone keeps one line; nothing takes a raycast; the old card is gone.
//   4. Strip  six drones (+ RAPID's line) fit a small phone's strip under the 171-unit score panel and stay readable.
//   Unity -batchmode -quit -projectPath Pause -executeMethod DroneUpgradeVisibilityTest.Run
public static class DroneUpgradeVisibilityTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DRONEVIS] PASS  " : "[DRONEVIS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            View();
            Labels();
            Marks();
            Catch();
            Strip();
        }
        finally
        {
            TouchInput.PressedOverride = null;
            buttonClicks.playerDied = false;
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[DRONEVIS] failures: " + fails);
        return fails;
    }

    // ---- 1. what each drone shows ----

    static void View()
    {
        Check("a drone grows +6% a core level past 1 (x1, x1.06, x1.12, x1.18; a dormant one is x1)",
              DroneUpgradeView.GrowthScale(0) == 1f && DroneUpgradeView.GrowthScale(1) == 1f && Mathf.Approximately(DroneUpgradeView.GrowthScale(2), 1.06f) &&
              Mathf.Approximately(DroneUpgradeView.GrowthScale(3), 1.12f) && Mathf.Approximately(DroneUpgradeView.GrowthScale(4), 1.18f) &&
              Mathf.Approximately(DroneUpgradeView.GrowthScale(9), 1.18f));

        ShotAtoms.BeginRun(3);
        Check("a new run's dormant drones show no notches", DroneUpgradeView.Notches(0) == 0 && DroneUpgradeView.Notches(2) == 0);
        var a = DroneSquad.CollectCore(DroneMode.Straight);
        bool notches = DroneUpgradeView.Notches(a.slot) == 1;
        for (int i = 0; i < 12; i++) DroneSquad.CollectCore(DroneMode.Straight);   // wakes the other two, then levels all three to the cap
        int maxed = 0;
        for (int s = 0; s < DroneSquad.Slots; s++) if (DroneSquad.Mode(s) == DroneMode.Straight) maxed = Mathf.Max(maxed, DroneUpgradeView.Notches(s));
        Check("its notches are its core level, 1 .. 4 (never more)", notches && maxed == DroneSquad.MaxCoreLevel);
        Check("its tint is its firing mode's colour", DroneUpgradeView.Tint(0) == DroneSquad.Colour(DroneSquad.Mode(0)) && DroneUpgradeView.Tint(9) == DroneSquad.Colour(DroneMode.Dormant));

        ShotAtoms.BeginRun(3);
        ShotAtoms.SetLevel(0, ShotAtom.Arc, 2);      // caught first
        ShotAtoms.SetLevel(0, ShotAtom.Twin, 2);     // same level, caught later
        ShotAtoms.SetLevel(0, ShotAtom.Pierce, 5);
        ShotAtoms.SetLevel(0, ShotAtom.Split, 1);
        ShotAtoms.SetLevel(ShotAtom.Rapid, 9);       // shared: never a drone's own
        var atoms = new ShotAtom[3]; var levels = new int[3];
        int total;
        int n = DroneUpgradeView.TopUpgrades(0, atoms, levels, 3, out total);
        Check("top upgrades: biggest first, a tie in first-catch order, RAPID never one of them (PIERCE 5, ARC 2, TWIN 2; 4 in all)",
              n == 3 && total == 4 && atoms[0] == ShotAtom.Pierce && levels[0] == 5 && atoms[1] == ShotAtom.Arc && atoms[2] == ShotAtom.Twin);
        var two = new ShotAtom[DroneUpgradeView.MarkBadges]; var twoLevels = new int[DroneUpgradeView.MarkBadges];
        Check("the world badges are its two biggest; a drone with none has no badge",
              DroneUpgradeView.TopUpgrades(0, two, twoLevels, DroneUpgradeView.MarkBadges) == 2 && two[0] == ShotAtom.Pierce && two[1] == ShotAtom.Arc &&
              DroneUpgradeView.TopUpgrades(1, two, twoLevels, DroneUpgradeView.MarkBadges) == 0);
    }

    // ---- the catch's words ----

    static void Labels()
    {
        Check("the user's example reads exactly: " + DroneUpgradeView.AtomLabel(1, ShotAtom.Twin, 3, 4),
              DroneUpgradeView.AtomLabel(1, ShotAtom.Twin, 1, 2) == "DRONE 2 · TWIN 1→2 (+1 BULLET)" &&
              DroneUpgradeView.AtomLabel(1, ShotAtom.Twin, 3, 4) == "DRONE 2 · TWIN 3→4 (WIDER FAN)");
        Check("every effect is plain words: bounces, pierces, shards, chain jumps, fire rate",
              DroneUpgradeView.AtomEffect(ShotAtom.Ricochet, 2, 3) == "+1 BOUNCE" && DroneUpgradeView.AtomEffect(ShotAtom.Pierce, 0, 1) == "PIERCES +1 ENEMY" &&
              DroneUpgradeView.AtomEffect(ShotAtom.Split, 0, 1) == "+2 SHARDS" && DroneUpgradeView.AtomEffect(ShotAtom.Arc, 0, 1) == "+1 CHAIN JUMP" &&
              DroneUpgradeView.AtomEffect(ShotAtom.Rapid, 1, 2) == "+25% FIRE RATE");
        Check("RAPID names all drones; a woken drone says ONLINE; a LIMIT BREAK bonus says OVERCHARGE",
              DroneUpgradeView.AtomLabel(-1, ShotAtom.Rapid, 1, 2) == "ALL DRONES · RAPID 1→2 (+25% FIRE RATE)" &&
              DroneUpgradeView.AtomLabel(2, ShotAtom.Twin, 0, 1, activated: true) == "DRONE 3 ONLINE · TWIN 0→1 (+1 BULLET)" &&
              DroneUpgradeView.AtomLabel(0, ShotAtom.Arc, 1, 2, false, true) == "DRONE 1 · ARC 1→2 (STRONGER ZAP) · OVERCHARGE");
        Check("cores: online with the mode in words, a mode change, a level, maxed",
              DroneUpgradeView.CoreLabel(new DroneSquad.CoreCatch { slot = 1, activated = true, mode = DroneMode.Aimed, level = 1 }) == "DRONE 2 ONLINE · AIMED (AIMS AT ENEMIES)" &&
              DroneUpgradeView.CoreLabel(new DroneSquad.CoreCatch { slot = 0, beforeMode = DroneMode.Straight, mode = DroneMode.Alternating, beforeLevel = 2, level = 1 }) == "DRONE 1 · STRAIGHT→SWEEP (SWEEPS SIDE TO SIDE)" &&
              DroneUpgradeView.CoreLabel(new DroneSquad.CoreCatch { slot = 3, beforeMode = DroneMode.Aimed, mode = DroneMode.Aimed, beforeLevel = 2, level = 3 }) == "DRONE 4 · CORE 2→3 (+25% FIRE RATE)" &&
              DroneUpgradeView.CoreLabel(new DroneSquad.CoreCatch { slot = -1, maxed = true, mode = DroneMode.Aimed }) == "AIMED CORE MAXED · +2 DUST");
        Check("a boss's recruit, a full squad, a maxed atom",
              DroneUpgradeView.JoinLabel(4, DroneMode.Alternating) == "DRONE 5 JOINED · SWEEP (SWEEPS SIDE TO SIDE)" &&
              DroneUpgradeView.JoinLabel(-1, DroneMode.Dormant) == "SQUAD COMPLETE · +5 DUST" && DroneUpgradeView.MaxedLabel(ShotAtom.Twin) == "TWIN MAXED · +2 DUST");
        bool all = true; int longest = 0; string worst = "";
        foreach (ShotAtom atom in System.Enum.GetValues(typeof(ShotAtom)))
            for (int lv = 0; lv < ShotAtomTuning.MaxLevel; lv++)
                for (int d = 0; d < DroneSquad.Capacity; d++)
                {
                    string t = DroneUpgradeView.AtomLabel(d, atom, lv, lv + 1, lv == 0, true);
                    string e = DroneUpgradeView.AtomEffect(atom, lv, lv + 1);
                    all &= e.Length > 0 && !e.Contains("-") && t.Contains(lv + "→" + (lv + 1)) && t.Contains("(" + e + ")");
                    if (t.Length > longest) { longest = t.Length; worst = t; }
                }
        Check("every atom, every level, every drone has a label with its before→after and its effect (longest " + longest + ": " + worst + ")", all && longest <= 64);
        Check("the coloured label keeps the words and paints the effect amber, OVERCHARGE electric",
              DroneCatchFx.Rich("DRONE 2 · TWIN 3→4 (+1 BULLET)", ShotAtoms.Colour(ShotAtom.Twin)).Contains("(+1 BULLET)</color>") &&
              DroneCatchFx.Rich("DRONE 2 · TWIN 3→4 (+1 BULLET)", ShotAtoms.Colour(ShotAtom.Twin)).Contains("#" + ColorUtility.ToHtmlStringRGB(DroneCatchFx.EffectColour)) &&
              DroneCatchFx.Rich("DRONE 1 · ARC 1→2 (STRONGER ZAP) · OVERCHARGE", Color.white).Contains("#" + ColorUtility.ToHtmlStringRGB(ShipLimitBreak.Electric) + "> · OVERCHARGE"));
    }

    // ---- 2. on the drones ----

    static ShotFeelTest.Rig SixDrones()
    {
        ShotFeelTest.FreshScene();
        ShotAtoms.BeginRun(3);
        TouchInput.PressedOverride = () => true;
        var rig = ShotFeelTest.MakeShip(1, 4, 6, activate: true);
        rig.battery.Refresh();
        for (int i = 0; i < 4; i++) Frame(rig, .02f);
        return rig;
    }

    static void Frame(ShotFeelTest.Rig rig, float dt)
    {
        rig.battery.Step(dt);
        for (int i = 0; i < rig.battery.Count - 1; i++) if (rig.battery.Extra(i) != null) rig.battery.Extra(i).SendMessage("LateUpdate");
        var marks = rig.battery.GetComponent<DroneUpgradeMarks>();
        if (marks != null) marks.Step(dt);
    }

    static void Marks()
    {
        var rig = SixDrones();
        var marks = rig.battery.GetComponent<DroneUpgradeMarks>();
        Check("the battery wears the marks (" + rig.battery.Count + " drones)", marks != null && rig.battery.Count == 6 && DroneSquad.ActiveCount == 6);
        if (marks == null) { ShotFeelTest.Teardown(rig); return; }
        ShotAtoms.SetLevel(1, ShotAtom.Ricochet, 6); ShotAtoms.SetLevel(1, ShotAtom.Twin, 2); ShotAtoms.SetLevel(1, ShotAtom.Arc, 1);
        Frame(rig, .02f);
        bool shown = true, tinted = true, modest = true, under = true, ring = true;
        for (int s = 0; s < 6; s++)
        {
            var sr = rig.battery.DroneRenderer(s);
            shown &= marks.Shown(s) && marks.ShownNotches(s) == DroneSquad.CoreLevel(s);
            var r = marks.Ring(s);
            float lit = FloatieBattery.Orbiting(s) ? DroneOrbit.Lit(s) : 1f;
            Color want = DroneSquad.Colour(DroneSquad.Mode(s));
            tinted &= Mathf.Abs(r.color.r - want.r * lit) < .02f && Mathf.Abs(r.color.g - want.g * lit) < .02f && Mathf.Abs(r.color.b - want.b * lit) < .02f;
            float size = DroneUpgradeMarks.DroneSize(sr);
            modest &= r.color.a <= DroneUpgradeMarks.RingAlpha + .001f && r.bounds.size.x <= size * 1.4f + .001f;
            under &= r.sortingOrder < 30 && r.sortingOrder < sr.sortingOrder;
            ring &= Vector2.Distance(r.transform.position, sr.bounds.center) < .001f;
            for (int b = 0; b < DroneUpgradeView.MarkBadges; b++)
            {
                var badge = marks.Badge(s, b);
                if (!badge.gameObject.activeSelf) continue;
                modest &= badge.bounds.size.x <= size * DroneUpgradeMarks.BadgeShare + .002f && badge.color.a <= DroneUpgradeMarks.BadgeAlpha + .001f;
                under &= badge.sortingOrder < 30;
            }
        }
        Check("all six drones wear their own notch arc (lit = core level), centred on the drawn drone", shown && ring);
        Check("... tinted by each one's firing mode (dimmed round the back of the flow)", tinted);
        Check("... modest: the arc at most 1.4x the drone and alpha " + DroneUpgradeMarks.RingAlpha + ", badges a third of it at alpha " + DroneUpgradeMarks.BadgeAlpha, modest);
        Check("... drawn under the drone and under every hostile shot (sorting 30+)", under);
        Check("drone 2 wears its two biggest upgrades as badges (RICOCHET, then TWIN); drone 3, with none, wears no badge",
              marks.Badge(1, 0).gameObject.activeSelf && marks.Badge(1, 0).sprite == DroneUpgradeMarks.BadgeSprite(ShotAtom.Ricochet) &&
              marks.Badge(1, 1).sprite == DroneUpgradeMarks.BadgeSprite(ShotAtom.Twin) &&
              !marks.Badge(2, 0).gameObject.activeSelf && !marks.Badge(2, 1).gameObject.activeSelf);
        Check("... the biggest on its right shoulder, the next on its left, both above its middle",
              marks.Badge(1, 0).transform.localPosition.x > 0f && marks.Badge(1, 1).transform.localPosition.x < 0f &&
              marks.Badge(1, 0).transform.localPosition.y > 0f && marks.Badge(1, 1).transform.localPosition.y > 0f);

        // STEADY STATE ALLOCATES NOTHING: the badges' art is looked up once per atom and the choice redone only when the build
        // changes (each badge used to build its art's name, a string, every frame); the positions still follow every frame
        {
            long control;
            if (TestHarness.AllocMeterWorks(out control))
            {
                marks.Step(.016f);
                long bytes = TestHarness.AllocatedBytes(() => { for (int f = 0; f < 60; f++) marks.Step(.016f); });
                Check("60 steady frames of six drones' marks allocate nothing (" + bytes + " B)", bytes == 0);
            }
            else Check("the allocation meter sees allocations", false);
            Vector3 drone = rig.battery.DroneRenderer(1).transform.position;
            rig.battery.DroneRenderer(1).transform.position = drone + new Vector3(.37f, .21f, 0f);
            marks.Step(.016f);
            bool followed = Vector2.Distance(marks.Ring(1).transform.position, rig.battery.DroneRenderer(1).bounds.center) < .001f;
            rig.battery.DroneRenderer(1).transform.position = drone;
            ShotAtoms.SetLevel(1, ShotAtom.Pierce, 9);
            marks.Step(.016f);
            Check("... the marks still follow their drone every frame, and a new upgrade re-picks the badges (PIERCE 9 now leads)",
                  followed && marks.Badge(1, 0).sprite == DroneUpgradeMarks.BadgeSprite(ShotAtom.Pierce) && marks.Badge(1, 1).sprite == DroneUpgradeMarks.BadgeSprite(ShotAtom.Ricochet));
            ShotAtoms.SetLevel(1, ShotAtom.Pierce, 0);
            marks.Step(.016f);
        }

        // a core level grows the drone (same moment in the flow, so only the level differs)
        var extra = rig.battery.Extra(0);
        float before = extra.transform.localScale.x;
        var got = DroneSquad.CollectCore(DroneSquad.Mode(1));
        rig.battery.Refresh(); extra.SendMessage("LateUpdate"); marks.Step(0f);
        Check("a core level grows that drone by 6% (" + before.ToString("F3") + " -> " + extra.transform.localScale.x.ToString("F3") + ") and lights a notch",
              got.slot == 1 && Mathf.Abs(extra.transform.localScale.x / before - 1.06f) < .002f && marks.ShownNotches(1) == 2);

        // the flash
        float idle = marks.Ring(1).transform.localScale.x;
        marks.Flash(1); marks.Step(.0f);
        float peak = marks.Ring(1).transform.localScale.x;
        Color white = marks.Ring(1).color;
        marks.Step(DroneUpgradeMarks.FlashSeconds);
        Check("a catch flashes its arc: it swells (x" + (peak / idle).ToString("F2") + ") and whitens, then settles in " + DroneUpgradeMarks.FlashSeconds + " s",
              peak > idle * 1.3f && white.a > .99f && marks.FlashOf(1) == 0f && Mathf.Abs(marks.Ring(1).transform.localScale.x - idle) < .001f);

        // knocked out / dead
        bool lost;
        DroneSquad.KnockOut(4, out lost);
        while (!lost) DroneSquad.KnockOut(4, out lost);
        Frame(rig, .02f);
        Check("a knocked-out drone wears nothing", !marks.Shown(4) && marks.Shown(3));
        buttonClicks.playerDied = true;
        Frame(rig, .02f);
        bool none = true;
        for (int s = 0; s < 6; s++) none &= !marks.Shown(s);
        Check("a dead ship's drones wear nothing", none);
        buttonClicks.playerDied = false;

        // the art
        var px = DroneUpgradeMarks.ArcPixelsFor(2);
        int half = DroneUpgradeMarks.ArcPixels / 2, topPixels = 0, litPixels = 0, ghostPixels = 0;
        for (int y = 0; y < DroneUpgradeMarks.ArcPixels; y++)
            for (int x = 0; x < DroneUpgradeMarks.ArcPixels; x++)
            {
                var p = px[y * DroneUpgradeMarks.ArcPixels + x];
                if (p.a > 0 && y > half + 2) topPixels++;
                if (p.a == 255 && p.r == 255) litPixels++;
                if (p.a > 0 && p.a < 120 && p.r == 255) ghostPixels++;
            }
        var sprite = DroneUpgradeMarks.ArcSprite(2);
        Check("the arc is crisp pixel art (" + DroneUpgradeMarks.ArcPixels + " px, point-filtered) under the drone: the top stays open for the muzzle; 2 notches lit, 2 ghosts (" + litPixels + " lit px, " + ghostPixels + " ghost px)",
              topPixels == 0 && litPixels > 20 && ghostPixels > 20 && sprite.texture.filterMode == FilterMode.Point &&
              DroneUpgradeMarks.NotchAt(250f) >= 0 && DroneUpgradeMarks.NotchAt(290f) >= 0 && DroneUpgradeMarks.NotchAt(90f) == -1 && DroneUpgradeMarks.NotchAt(DroneUpgradeMarks.ArcFrom + 1f) == 0 &&
              DroneUpgradeMarks.NotchAt(DroneUpgradeMarks.ArcTo - 1f) == DroneSquad.MaxCoreLevel - 1);

        var holder = GameObject.Find(DroneUpgradeMarks.HolderName);
        ShotFeelTest.Teardown(rig);
        if (holder != null) Object.DestroyImmediate(holder);
    }

    // ---- 3. the catch moment ----

    static void Catch()
    {
        var rig = SixDrones();
        var marks = rig.battery.GetComponent<DroneUpgradeMarks>();
        var fx = DroneCatchFx.Ensure(); fx.Clear();
        int landed = DroneCatchFx.Landed;
        Vector3 from = rig.ship.transform.position + new Vector3(1.5f, 4f, 0f);

        ShotAtoms.SetLevel(1, ShotAtom.Twin, 3);
        var got = new ShotAtoms.Catch { atom = ShotAtom.Twin, drone = 1, beforeLevel = 3, level = 4 };
        DroneCatchFx.Atom(got, from);
        Check("a catch sends the coin flying to its drone; its line waits for it", fx.LiveFlyers == 1 && fx.LiveLabels == 1 && !fx.LabelShownFor(1));
        fx.Step(DroneCatchFx.FlySeconds * .5f); Frame(rig, 0f);
        Check("... still in the air half way (" + DroneCatchFx.FlySeconds + " s flight)", fx.LiveFlyers == 1 && DroneCatchFx.Landed == landed);
        fx.Step(DroneCatchFx.FlySeconds * .6f);
        Check("... it lands IN drone 2, which flashes", fx.LiveFlyers == 0 && DroneCatchFx.Landed == landed + 1 && marks != null && marks.FlashOf(1) > .9f && marks.FlashOf(0) == 0f);
        fx.Step(0f);
        Check("... and its line floats over drone 2: \"" + fx.LabelFor(1) + "\"", fx.LabelShownFor(1) && fx.LabelFor(1) == "DRONE 2 · TWIN 3→4 (WIDER FAN)");
        Vector2 drone = Camera.main.WorldToScreenPoint(rig.battery.DroneRenderer(1).bounds.center);
        Rect label = fx.LabelRectFor(1);
        Rect safe = ScreenInfo.SafeArea;
        Check("... above the drone, inside the safe area (" + label + " over " + drone + ")",
              label.yMin > drone.y && label.xMin >= safe.xMin - 1f && label.xMax <= safe.xMax + 1f);

        // one line per drone; two drones' lines never overlap
        DroneCatchFx.Atom(new ShotAtoms.Catch { atom = ShotAtom.Twin, drone = 1, beforeLevel = 4, level = 5 }, from);
        Check("a second catch on the same drone replaces its line (one line per drone)", fx.LiveLabels == 1 && fx.LabelFor(1) == "DRONE 2 · TWIN 4→5 (+1 BULLET)");
        DroneCatchFx.Atom(new ShotAtoms.Catch { atom = ShotAtom.Arc, drone = 2, beforeLevel = 0, level = 1 }, from);
        DroneCatchFx.Atom(new ShotAtoms.Catch { atom = ShotAtom.Pierce, drone = 3, beforeLevel = 0, level = 1 }, from);
        fx.Step(DroneCatchFx.FlySeconds + .05f); fx.Step(0f);
        Rect a = fx.LabelRectFor(1), b = fx.LabelRectFor(2), c = fx.LabelRectFor(3);
        Check("three drones' lines show at once and never overlap", fx.LiveLabels == 3 && !a.Overlaps(b) && !a.Overlaps(c) && !b.Overlaps(c));

        // RAPID: a coin into every drone
        fx.Clear();
        DroneCatchFx.Atom(new ShotAtoms.Catch { atom = ShotAtom.Rapid, drone = -1, beforeLevel = 1, level = 2 }, from);
        Check("RAPID flies a coin into each of the " + DroneSquad.ActiveCount + " drones, its line over the ship",
              fx.LiveFlyers == DroneSquad.ActiveCount && fx.LabelFor(-1) == "ALL DRONES · RAPID 1→2 (+25% FIRE RATE)" && fx.LabelShownFor(-1));
        fx.Step(DroneCatchFx.LabelSeconds);
        Check("... every line is gone after " + DroneCatchFx.LabelSeconds + " s", fx.LiveLabels == 0 && fx.LiveFlyers == 0);
        int hold = fx.LiveLabels;
        DroneCatchFx.Atom(new ShotAtoms.Catch { atom = ShotAtom.Twin, drone = 0, beforeLevel = 0, level = 1 }, from);
        fx.Step(0f); fx.Step(0f);
        Check("a frozen world (no time) holds the flight where it is", fx.LiveFlyers == 1 && hold == 0);

        bool inert = true;
        foreach (var g in fx.GetComponentsInChildren<Graphic>(true)) inert &= !g.raycastTarget;
        foreach (var g in fx.GetComponentsInChildren<CanvasGroup>(true)) inert &= !g.blocksRaycasts;
        Check("nothing of the catch takes a press (tap anywhere to pause)", inert && fx.GetComponentsInChildren<GraphicRaycaster>(true).Length == 0 && fx.Canvas.sortingOrder < ShotAtomHud.SortOrder);

        string cd = File.ReadAllText("Assets/Scripts/Ship/collisionDetection.cs");
        Check("the old upgrade card is retired: no catch calls it, ScoreHud has no atom card",
              !cd.Contains("ShowAtomUpgrade") && cd.Contains("DroneCatchFx.Atom(") && cd.Contains("DroneCatchFx.Core(") && cd.Contains("DroneCatchFx.Join(") &&
              typeof(ScoreHud).GetMethod("ShowAtomUpgrade") == null && !File.Exists("Assets/Scripts/UI/ScoreHud.UpgradeCard.cs"));

        Object.DestroyImmediate(fx.gameObject);
        var holder = GameObject.Find(DroneUpgradeMarks.HolderName);
        ShotFeelTest.Teardown(rig);
        if (holder != null) Object.DestroyImmediate(holder);
    }

    // ---- 4. the strip on a small phone ----

    static void Strip()
    {
        foreach (var id in new[] { "and-480x854", "iphone-se", "and-1080x2340-notch", "flip7-cover-948x1048" })
        {
            var d = FitDevice.Find(id);
            var screen = new Vector2(d.w, d.h);
            var band = TopBand.FrameFor(d.Safe, screen, 0f, d.Cutouts);
            Rect hud = ShotAtomsTest.AuthoredHud(band, screen);
            int lines = ShotAtomHud.LinesFor(6, 3);   // six drones and RAPID's line
            var g = ShotAtomHud.Compute(band, d.Safe, screen, hud, 0, lines);
            Rect block = ShotAtomHud.BlockRect(g);
            Rect coin = ShotAtomHud.CoinRect(g, ShotAtomHud.LineRect(g, 0), 0);
            int font = ShotAtomHud.LabelFontSize(g);
            float s = PauseQuickActions.CanvasScaleFor(screen);
            // readable: a line at least the old row's 24-unit coin on a narrow phone's floor, coins at least 16 px, levels at least 9 px type
            bool readable = coin.width >= 16f && font >= 9 && g.line >= 20f;
            bool fits = block.height <= screen.y * ShotAtomHud.MaxHeightShare + .5f && block.yMin >= screen.y * BoosterHud.LowestShare - .5f &&
                        block.yMax <= hud.yMin + .5f && block.xMax <= hud.xMax + .5f && !block.Overlaps(PauseQuickActions.ScreenRectFor(band, screen));
            Check(id + ": six drones + RAPID fit under the 171-unit score panel (" + lines + " lines, block " + block + ", " + (block.height / screen.y).ToString("0%") +
                  " of the height) and stay readable (line " + g.line + " px, coin " + coin.width + " px, type " + font + " px, unit " + g.unit.ToString("F2") + " vs " + s.ToString("F2") + ")",
                  fits && readable);
        }
    }
}
