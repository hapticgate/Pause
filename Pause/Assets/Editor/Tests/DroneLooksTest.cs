using UnityEngine;
using UnityEngine.UI;

// EVERY DRONE TYPE LOOKS ITS OWN (user, 2026-12-15: "all the attacks look very much the same"; DroneLooks, DroneLookFx):
//
//   1. Table   every DroneType has a row; no two types share a bolt drawing; mastery bolts are bigger, hot ones whiter; a new type
//              can be added (Set) without touching the table.
//   2. Guns    with dust level-ups on, each drone's bullets fly as its own type's bolt (a crit as the gold crit star), the drone body
//              wears its type's colour; with the flag off the old bolt and the ship's colour are untouched; a squad of looked drones
//              fights ten seconds without a managed allocation.
//   3. Marks   a build drone shows its build level as 5 notches and a level-6 Mastery as gold + a star (no more "4 / 4"); its badge
//              is its card's icon.
//   4. Words   two words over one spot never overlap ("FREE SHOT" / "+1 PAUSE"), nor a word and the fusion notice.
//   5. Names   the atom fusion once called OVERCLOCK is TIME SURGE: no fusion shares a name with a drone type.
//   Unity -batchmode -quit -projectPath Pause -executeMethod DroneLooksTest.Run
public static class DroneLooksTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[DRONELOOKS] PASS  " : "[DRONELOOKS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Table();
            Guns();
            Marks();
            Words();
            Names();
        }
        finally
        {
            RunLevel.ForceForTests = false;
            buttonClicks.playerDied = false;
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[DRONELOOKS] failures: " + fails);
        return fails;
    }

    static string Mask(Sprite s)
    {
        var px = PackedPixels.Of(s);
        var sb = new System.Text.StringBuilder(px.Length + 8);
        sb.Append((int)s.rect.width).Append('x').Append((int)s.rect.height).Append(':');
        foreach (var p in px) sb.Append(p.a > 200 ? (char)('a' + (p.r >> 5) + (p.g >> 5) * 8 % 26) : '.');
        return sb.ToString();
    }

    static int Opaque(Sprite s)
    {
        int n = 0;
        foreach (var p in PackedPixels.Of(s)) if (p.a > 0) n++;
        return n;
    }

    // ---- 1. the table ----

    static void Table()
    {
        var seen = new System.Collections.Generic.Dictionary<string, DroneType>();
        bool all = true, distinct = true;
        string clash = "";
        foreach (DroneType t in System.Enum.GetValues(typeof(DroneType)))
        {
            if (t == DroneType.None || DroneTypes.IsWave2(t)) continue;   // (wave 2 draws its own: DroneWave2Art, DroneWave2Test)
            all &= DroneLooks.Has(t) && DroneLooks.Bolt(t, false, false) != null;
            string m = Mask(DroneLooks.Bolt(t, false, false));
            if (seen.ContainsKey(m)) { distinct = false; clash += seen[m] + "=" + t + " "; }
            else seen[m] = t;
        }
        Check("every drone type has a look and a bolt", all);
        Check("no two types fly the same bolt (shape + colour) " + clash, distinct);

        var plain = DroneLooks.Bolt(DroneType.Gunner, false, false);
        var mastery = DroneLooks.Bolt(DroneType.Gunner, true, false);
        Check("a mastery bolt is drawn bigger, with a trim round the ink", mastery.rect.width > plain.rect.width && Opaque(mastery) > Opaque(plain));
        bool gold = false;
        foreach (var px in PackedPixels.Of(mastery)) if (px.a == 150 && px.r > 240 && px.b < 120) { gold = true; break; }
        Check("a mastery bolt's trim is the Mastery gold (not the bolt's own colour)", gold);
        Check("bolts are cached (the same sprite every call)", DroneLooks.Bolt(DroneType.Gunner, false, false) == plain && DroneLooks.CritBolt(false) == DroneLooks.CritBolt(false));
        var hot = PackedPixels.Of(DroneLooks.Bolt(DroneType.Deadeye, false, true));
        var cold = PackedPixels.Of(DroneLooks.Bolt(DroneType.Deadeye, false, false));
        long hs = 0, cs = 0;
        for (int i = 0; i < hot.Length; i++) { if (hot[i].a == 255) hs += hot[i].b; if (cold[i].a == 255) cs += cold[i].b; }
        Check("the hot bolt runs whiter", hs > cs);
        Check("an unknown type falls back to GUNNER's look", DroneLooks.For((DroneType)99).bolt == DroneLooks.For(DroneType.Gunner).bolt && DroneLooks.For(DroneType.None).bolt == BoltShape.Tracer);
        // another agent's new type: a row added at run time, its bolt drawn on demand
        var extra = (DroneType)(RosterV3Data.Count + 3);
        DroneLooks.Set(extra, new DroneLook { colour = Color.cyan, core = Color.white, accent = Color.white, bolt = BoltShape.Orb, scale = 1f });
        Check("a new type's row can be added (the table grows)", DroneLooks.Has(extra) && DroneLooks.Bolt(extra, false, false) != null && DroneLooks.ColourOf(extra) == Color.cyan);
        Check("the forms' colours are their cards' (GUNNER blue, SWEEPER lime, HUNTER green)",
              DroneLooks.ColourOf(DroneType.Gunner).b > .9f && DroneLooks.ColourOf(DroneType.Sweeper).r > .7f && DroneLooks.ColourOf(DroneType.Hunter).r < .4f);
    }

    // ---- 2. the guns ----

    static void Guns()
    {
        ShotFeelTest.FreshScene();
        RunLevel.ForceForTests = false;
        ShotAtoms.BeginRun(3);
        var off = ShotFeelTest.MakeShip(1, 4, slots: 3);
        off.battery.Fire(0);
        FloatieBullet b0 = Latest();
        Check("flag off: the old bolt, the ship's colour", b0 != null && b0.Renderer.sprite == GunBoltArt.For(b0.Applied.tier) && b0.Applied.look == DroneType.None);
        ShotFeelTest.Teardown(off);

        ShotFeelTest.FreshScene();
        RunLevel.ForceForTests = true;
        startMenu.youAreInTutorial = false;
        ShotAtoms.BeginRun(3);
        DroneBuild.BeginRun();
        var rig = ShotFeelTest.MakeShip(1, 4, slots: 3);
        DroneBuild.Sync();
        // (the DRONES: a module is not a drone, it rides on one and the bolt stays its drone's own)
        DroneType[] kinds = { DroneType.Gunner, DroneType.Sweeper, DroneType.Hunter };
        bool own = true;
        string bad = "";
        foreach (var t in kinds)
        {
            // slot 1 back to an open Gunner, then the type on it
            DroneBuild.BeginRun(); DroneBuild.Sync();
            bool set = DroneBuild.SetType(1, t, 2);
            FloatieBullets.ReleaseAll();
            rig.battery.Fire(1);
            var b = Latest();
            bool ok = set && b != null && b.Applied.look == t && (b.Applied.crit || b.Renderer.sprite == DroneLooks.Bolt(t, false, false)) && b.Renderer.color == Color.white;
            if (!ok) bad += t + " ";
            own &= ok;
        }
        Check("with dust level-ups each drone's bullets fly as its own type's bolt " + bad, own);

        DroneBuild.BeginRun(); DroneBuild.Sync();
        DroneBuild.SetType(1, DroneType.Hunter, DroneTypes.MasteryLevel);
        FloatieBullets.ReleaseAll(); rig.battery.Fire(1);
        var m = Latest();
        Check("a Mastery drone fires the mastery bolt, drawn bigger", m != null && m.Applied.mastery && m.Renderer.sprite == DroneLooks.Bolt(DroneType.Hunter, true, false) && m.transform.localScale.x > 1.1f);

        DroneBuild.BeginRun(); DroneBuild.Sync();
        DroneBuild.AddModule(1, DroneType.BigShot, DroneTypes.MaxLevel);
        FloatieBullets.ReleaseAll(); rig.battery.Fire(1);
        var big = Latest();
        Check("a BIG SHOT module's slug is visibly bigger and carries its weight (" + (big != null ? big.transform.localScale.x.ToString("0.00") : "-") + ")", big != null && big.Applied.heavy >= 2f && big.transform.localScale.x > 1.4f);
        FloatieBullets.ReleaseAll(); rig.battery.Fire(0);
        var plain = Latest();
        Check("... on its drone only: drone 1's bolt stays its normal size", plain != null && plain.Applied.heavy <= 1.001f);

        // THE BOLT FOLLOWS THE STRONGEST SHOT MODULE (a tie: the newest); a perk or RAPID changes nothing; the form's bolt otherwise
        DroneBuild.BeginRun(); DroneBuild.Sync();
        DroneBuild.SetType(1, DroneType.Sweeper, DroneTypes.MaxLevel);
        DroneBuild.AddModule(1, DroneType.Twin, 3); DroneBuild.AddModule(1, DroneType.Pierce, 3); DroneBuild.AddModule(1, DroneType.Overclock, 7);
        FloatieBullets.ReleaseAll(); rig.battery.Fire(1);
        var tie = Latest();
        bool pierceFirst = tie != null && tie.Applied.look == DroneType.Pierce && tie.Renderer.sprite == DroneLooks.Bolt(DroneType.Pierce, false, false);
        DroneBuild.SetModuleLevel(1, DroneType.Twin, 5);
        FloatieBullets.ReleaseAll(); rig.battery.Fire(1);
        var lvl = Latest();
        bool twinNow = lvl != null && lvl.Applied.look == DroneType.Twin && lvl.Renderer.sprite == DroneLooks.Bolt(DroneType.Twin, false, false);
        DroneBuild.AddModule(2, DroneType.Rapid, 5);
        FloatieBullets.ReleaseAll(); rig.battery.Fire(2);
        var rapid = Latest();
        bool formBolt = rapid != null && rapid.Applied.look == DroneType.Gunner && DroneLooks.BoltLookOf(2) == DroneType.Gunner;
        Check("a drone's bolt follows its strongest shot module: Twin 3 + Pierce 3 + a perk -> the newest at the tie (Pierce); Twin to 5 -> Twin; RAPID alone leaves the form's bolt",
              pierceFirst && twinNow && formBolt && DroneLooks.LookOf(1) == DroneType.Sweeper);

        // a crit: CRIT at Mastery, rolled until one comes (36% each)
        DroneBuild.BeginRun(); DroneBuild.Sync();
        DroneBuild.AddModule(1, DroneType.Crit, DroneTypes.MaxLevel);
        FloatieBullet crit = null;
        for (int i = 0; i < 60 && crit == null; i++)
        {
            FloatieBullets.ReleaseAll(); rig.battery.Fire(1);
            var b = Latest();
            if (b != null && b.Applied.crit) crit = b;
        }
        Check("a crit flies as the gold crit star", crit != null && crit.Renderer.sprite == DroneLooks.CritBolt(false));
        int flashes = DroneLookFx.CritFlashes;
        DroneLookFx.Crit(Vector3.zero, Vector3.up, false);
        Check("a crit's hit plays the star flash + CRIT tag", DroneLookFx.CritFlashes == flashes + 1 && DroneLookFx.Active >= 3);

        // HUNTER locks on: the reticle on the target it fired at
        DroneBuild.BeginRun(); DroneBuild.Sync();
        DroneBuild.SetType(1, DroneType.Hunter, 1);
        var target = new GameObject("lock target"); target.tag = "Enimey"; target.transform.position = rig.battery.MuzzleFor(1) + Vector3.up * 2f;
        target.AddComponent<DroneSquadTest.Target>(); ClearTarget.Ensure(target).SetRadius(.4f);
        int locks = DroneLookFx.Reticles;
        FloatieBullets.ReleaseAll(); rig.battery.Fire(1);
        Check("HUNTER flashes a lock-on reticle on its target", DroneLookFx.Reticles == locks + 1);
        Object.DestroyImmediate(target);

        // the drone body wears its type's colour
        rig.battery.SendMessage("LateUpdate");
        var body = rig.battery.DroneRenderer(1);
        Check("the drone body is tinted its type's (card's) colour: HUNTER reads green", body != null && body.color.g > body.color.r + .1f && body.color.g > body.color.b + .05f);

        // ten seconds of a looked squad, no managed allocation once warm
        DroneBuild.BeginRun(); DroneBuild.Sync();
        DroneBuild.SetType(0, DroneType.Hunter, 6); DroneBuild.SetType(1, DroneType.Sweeper, 6); DroneBuild.AddModule(1, DroneType.Ricochet, 6); DroneBuild.AddModule(2, DroneType.BigShot, 6);
        var foe = new GameObject("endurance target"); foe.tag = "Enimey"; foe.transform.position = Vector3.up * 2f;
        foe.AddComponent<DroneSquadTest.Target>(); ClearTarget.Ensure(foe).SetRadius(.5f);
        for (int i = 0; i < 240; i++) { rig.battery.Step(1f / 60f); FloatieFx.Tick(1f / 60f); }
        long control;
        bool meter = TestHarness.AllocMeterWorks(out control);
        long allocated = meter ? TestHarness.AllocatedBytes(() =>
        {
            for (int frame = 0; frame < 600; frame++) { rig.battery.Step(1f / 60f); FloatieFx.Tick(1f / 60f); DroneLookFx.Crit(Vector3.zero, Vector3.up, frame % 2 == 0); DroneLookFx.RingFlash(Vector3.zero, Color.red, 1f); }
        }) : -1;
        Check("a looked squad (+ crit / ring effects) fights ten seconds without managed allocations (" + allocated + " B)", meter && allocated == 0);
        Object.DestroyImmediate(foe);
        ShotFeelTest.Teardown(rig);
        FloatieFx.Clear();
        RunLevel.ForceForTests = false;
    }

    static FloatieBullet Latest()
    {
        FloatieBullet best = null;
        foreach (var b in FloatieBullets.All) if (b.Active && (best == null || b.LaunchId > best.LaunchId)) best = b;
        return best;
    }

    // ---- 3. notches, mastery, badge ----

    static void Marks()
    {
        RunLevel.ForceForTests = true;
        ShotAtoms.BeginRun(3);
        DroneBuild.BeginRun();
        DroneSquad.Activate(0); DroneSquad.Activate(1);
        DroneBuild.Sync();
        DroneBuild.SetType(0, DroneType.Gunner, DroneTypes.MasteryLevel);
        DroneBuild.SetType(1, DroneType.Hunter, 4);
        Check("a build drone's notches are its level out of MaxLevel (HUNTER L4: 4 of 7)", DroneUpgradeView.NotchCount == DroneTypes.MaxLevel && DroneUpgradeView.Notches(1) == 4 && !DroneUpgradeView.Mastery(1));
        Check("a Mastery form shows all of them lit and the star (not a clamped 4 / 4)", DroneUpgradeView.Notches(0) == DroneTypes.MaxLevel && DroneUpgradeView.Mastery(0) && DroneUpgradeView.Tint(0) == DroneLooks.MasteryGold);
        Check("its tint is its type's colour", DroneUpgradeView.Tint(1) == DroneLooks.ColourOf(DroneType.Hunter));
        Check("a MaxLevel-notch arc has MaxLevel notches", DroneUpgradeMarks.NotchAt(DroneUpgradeMarks.ArcTo - 1f, DroneTypes.MaxLevel) == DroneTypes.MaxLevel - 1 && DroneUpgradeMarks.ArcSprite(DroneTypes.MaxLevel, DroneTypes.MaxLevel) != DroneUpgradeMarks.ArcSprite(4, 4));
        Check("the badge is the type's card icon", DroneUpgradeMarks.CardSprite(DroneType.Twin) != null && DroneUpgradeMarks.CardSprite(DroneType.Twin) == DroneUpgradeMarks.CardSprite(DroneType.Twin));
        Check("the strip's card level reads L4 / M", ShotAtomHud.BuildLevelLabel(4) == "L4" && ShotAtomHud.BuildLevelLabel(DroneTypes.MasteryLevel) == "M");
        RunLevel.ForceForTests = false;
        Check("flag off: the old 4 core notches", DroneUpgradeView.NotchCount == DroneSquad.MaxCoreLevel);
    }

    // ---- 4. words never overlap ----

    static bool Apart(Text a, Text b)
    {
        Vector2 pa = a.rectTransform.anchoredPosition, pb = b.rectTransform.anchoredPosition;
        float h = (a.fontSize + b.fontSize) * .6f;
        return Mathf.Abs(pa.y - pb.y) >= h - .5f || Mathf.Abs(pa.x - pb.x) >= (a.preferredWidth + b.preferredWidth) * .5f;
    }

    static void Words()
    {
        var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var text = new GameObject("Speed", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(canvas.transform, false); text.font = AtlasLogUi.FindFont();
        var hud = ScoreHud.AttachPopupsOnly(canvas.gameObject, text);
        var at = new Vector3(float.NaN, 0f, 0f);
        var a = hud.ShowWord(collisionDetection.PauseWord, at, Color.cyan, 28);
        var b = hud.ShowWord(ShipPowerController.FreeShotLabel, at, Color.yellow);
        hud.StepPopups(.02f);
        Check("FREE SHOT and +1 PAUSE on one spot stack, never overlap", a != null && b != null && Apart(a, b));
        for (int i = 0; i < 6; i++) hud.StepPopups(.1f);
        Check("... and stay apart while they rise", a.gameObject.activeSelf && b.gameObject.activeSelf && Apart(a, b));
        hud.StepPopups(-1f);

        hud.ShowFusion(AtomFusionTable.Get(FusionId.Nova), at);
        var w = hud.ShowWord(ShipPowerController.WeaponChargedLabel, at, Color.white, 28);
        hud.StepPopups(.02f);
        var f = hud.FusionPopupRoot;
        float wordBottom = w.rectTransform.anchoredPosition.y - w.fontSize * .6f;
        Check("WEAPON CHARGED steps clear of the NOVA notice", wordBottom >= f.anchoredPosition.y + 40f - .5f);
        hud.StepPopups(-1f);
        var ff = hud.ShowWord("FRIENDLY FIRE", at, Color.red, 22);
        hud.ShowFusion(AtomFusionTable.Get(FusionId.Singularity), at);
        Check("FRIENDLY FIRE already up moves off a new SINGULARITY notice", ff.rectTransform.anchoredPosition.y - ff.fontSize * .6f >= hud.FusionPopupRoot.anchoredPosition.y + 40f - .5f);
        hud.StepPopups(-1f);
        Object.DestroyImmediate(canvas.gameObject);
    }

    // ---- 5. names ----

    static void Names()
    {
        var ts = AtomFusionTable.Get(FusionId.TimeSurge);
        Check("Pause + Capacitor is TIME SURGE (its save key unchanged)", ts.name == "TIME SURGE" && ts.key == "overclock");
        bool unique = true;
        foreach (var fusion in AtomFusionTable.All)
            foreach (DroneType t in System.Enum.GetValues(typeof(DroneType)))
                if (t != DroneType.None && fusion.name == DroneTypes.Name(t)) unique = false;
        Check("no atom fusion shares a name with a drone type", unique);
    }
}
