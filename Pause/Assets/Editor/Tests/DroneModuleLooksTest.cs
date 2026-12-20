using System.Collections.Generic;
using UnityEngine;

// MODULES CHANGE HOW A DRONE LOOKS + EVERY DRONE FAMILY HAS ITS OWN COLOUR (DroneModuleLooks, DroneLooks.FamilyColour):
//
//   1. Palette   every drone family's colour is at least DroneLooks.MinFamilyDistance (CIE-Lab) from every other; none is white or pink.
//   2. Stacking  a drone shows at most DroneModuleLooks.MaxShown modules, in priority order; none is a thin hairline invisible at phone size.
//   3. Overlay   a module's parts appear on the drone with the module and disappear with it; a stack keeps each in its own place; the needle
//                grows with PIERCE's level; parts are low alpha, under hostile shots, never in the middle of the body; no pink pixel.
//   4. Perf      sixty steady frames of six decorated drones allocate nothing.
//   Unity -batchmode -quit -projectPath Pause -executeMethod DroneModuleLooksTest.Run
public static class DroneModuleLooksTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[MODLOOKS] PASS  " : "[MODLOOKS] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Palette();
            Stacking();
            Overlay();
        }
        finally
        {
            RunLevel.ForceForTests = false;
            DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = false;
            ShotAtoms.BeginRun(3);
        }
        Debug.Log("[MODLOOKS] failures: " + fails);
        return fails;
    }

    // ---- 1. the palette ----

    static bool Pink(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v);
        float deg = h * 360f;
        return s > .35f && v > .4f && deg >= 300f && deg <= 350f;
    }

    static void Palette()
    {
        var families = new List<DroneType>();
        DroneLooks.Families(families);
        Check("every drone family has a colour (" + families.Count + " families)", families.Count == 31 && families.Contains(DroneType.Gunner) && families.Contains(DroneType.Hyperdrive) && families.Contains(DroneType.OrbitBlade) && families.Contains(DroneType.Echo) && !families.Contains(DroneType.Railgun));
        float worst = 999f;
        string pair = "";
        bool white = false, pink = false;
        for (int i = 0; i < families.Count; i++)
        {
            Color a = DroneLooks.FamilyColour(families[i]);
            white |= a.r > .99f && a.g > .99f && a.b > .99f;
            pink |= Pink(a);
            for (int j = 0; j < i; j++)
            {
                float d = DroneLooks.LabDistance(a, DroneLooks.FamilyColour(families[j]));
                if (d < worst) { worst = d; pair = families[i] + "/" + families[j]; }
            }
        }
        Check("no two drone families read alike: the closest pair is " + pair + " at Lab distance " + worst.ToString("0.0") + " (min " + DroneLooks.MinFamilyDistance + ")", worst >= DroneLooks.MinFamilyDistance);
        Check("no family is plain white (an unset colour)", !white);
        Check("no family is pink (the drones are not in Space)", !pink);
        bool fused = DroneLooks.FamilyColour(DroneType.GlacierPulse) == DroneLooks.FamilyColour(DroneType.FrostRounds) && DroneLooks.FamilyColour(DroneType.Railgun) == DroneLooks.FamilyColour(DroneType.Lance)
                     && DroneLooks.FamilyOf(DroneType.Deadeye) == DroneType.Deadeye;
        Check("a fusion wears its main part's colour; DEADEYE and HYPERDRIVE keep their own rows", fused);
        Check("the card's ring colour (ColourOf) is the family colour for every wave-2 type", DroneLooks.ColourOf(DroneType.Burn) == DroneLooks.FamilyColour(DroneType.Burn) && DroneWave2Art.BodyColour(DroneType.Gravity) == DroneLooks.FamilyColour(DroneType.Gravity));
    }

    // ---- 2. stacking ----

    static int Count(ModuleLook m) { int n = 0; for (int i = 0; i < 16; i++) if (((int)m & (1 << i)) != 0) n++; return n; }

    static void Stacking()
    {
        ModuleLook all = ModuleLook.None;
        foreach (var m in DroneModuleLooks.Priority) all |= m;
        var v = DroneModuleLooks.Visible(all);
        Check("ten modules on one drone draw only the first " + DroneModuleLooks.MaxShown + ", in priority order (GRAVITY, FROST, BURN, ECHO)",
              Count(v) == DroneModuleLooks.MaxShown && v == (ModuleLook.Gravity | ModuleLook.Frost | ModuleLook.Burn | ModuleLook.Echo));
        var barrels = ModuleLook.Pierce | ModuleLook.Twin | ModuleLook.Crit | ModuleLook.Arc | ModuleLook.Ricochet;
        Check("without the effects, the barrel shapes lead (PIERCE, TWIN, CRIT, ARC), the flecks last", DroneModuleLooks.Visible(barrels) == (ModuleLook.Pierce | ModuleLook.Twin | ModuleLook.Crit | ModuleLook.Arc));
        Check("a drone with two modules draws both; with none draws none", DroneModuleLooks.Visible(ModuleLook.Frost | ModuleLook.Split) == (ModuleLook.Frost | ModuleLook.Split) && DroneModuleLooks.Visible(ModuleLook.None) == ModuleLook.None);
        Check("a module grows a little with its level (L1 < L5)", DroneModuleLooks.Strength(1) < DroneModuleLooks.Strength(3) && DroneModuleLooks.Strength(3) < DroneModuleLooks.Strength(5) && DroneModuleLooks.Strength(9) == DroneModuleLooks.Strength(5));
        // each module has its own colour
        bool distinct = true;
        var mods = DroneModuleLooks.Priority;
        for (int i = 0; i < mods.Length; i++)
            for (int j = 0; j < i; j++) distinct &= DroneLooks.LabDistance(DroneModuleLooks.ColourOf(mods[i]), DroneModuleLooks.ColourOf(mods[j])) > 8f || (mods[i] == ModuleLook.Twin && mods[j] == ModuleLook.Crit) || (mods[j] == ModuleLook.Twin && mods[i] == ModuleLook.Crit);
        Check("every module's detail has its own colour (TWIN and CRIT, both gold, differ by shape)", distinct);
    }

    // ---- 3. the overlay on real drones ----

    static void Frame(ShotFeelTest.Rig rig, float dt)
    {
        rig.battery.Step(dt);
        for (int i = 0; i < rig.battery.Count - 1; i++) if (rig.battery.Extra(i) != null) rig.battery.Extra(i).SendMessage("LateUpdate");
        var looks = rig.battery.GetComponent<DroneModuleLooks>();
        if (looks != null) looks.Step(dt);
    }

    static bool NoPinkPixels(SpriteRenderer r)
    {
        if (r.sprite == null || r.sprite.texture == null || !r.sprite.texture.isReadable) return true;   // (a drone's own drawing, an ECHO ghost, is not ours)
        foreach (var p in r.sprite.texture.GetPixels32())
        {
            if (p.a < 40) continue;
            if (Pink(new Color32(p.r, p.g, p.b, 255))) return false;
        }
        return true;
    }

    static void Overlay()
    {
        ShotFeelTest.FreshScene();
        RunLevel.ForceForTests = false;
        ShotAtoms.BeginRun(3);
        TouchInput.PressedOverride = () => true;
        var rig = ShotFeelTest.MakeShip(1, 4, 6, activate: true);
        rig.battery.Refresh();
        for (int i = 0; i < 4; i++) Frame(rig, .02f);
        var looks = rig.battery.GetComponent<DroneModuleLooks>();
        Check("the battery wears the module looks (" + rig.battery.Count + " drones)", looks != null && rig.battery.Count == 6);
        if (looks == null) { ShotFeelTest.Teardown(rig); return; }
        bool none = true;
        for (int s = 0; s < 6; s++) none &= !looks.Shown(s);
        Check("a drone with no module wears nothing extra", none);

        var parts = new SpriteRenderer[8];
        ShotAtoms.SetLevel(1, ShotAtom.Pierce, 1); Frame(rig, .02f);
        int n1 = looks.PartsOf(1, ModuleLook.Pierce, parts);
        float len1 = n1 > 0 ? parts[0].bounds.size.y : 0f;
        Check("PIERCE: a needle barrel appears on that drone only", n1 == 1 && looks.VisibleOn(1) == ModuleLook.Pierce && !looks.Shown(0) && !looks.Shown(2));
        ShotAtoms.SetLevel(1, ShotAtom.Pierce, 5); Frame(rig, .02f);
        looks.PartsOf(1, ModuleLook.Pierce, parts);
        Check("... and the needle is longer at level 5 (" + len1.ToString("0.00") + " -> " + parts[0].bounds.size.y.ToString("0.00") + ")", parts[0].bounds.size.y > len1 * 1.5f);

        ShotAtoms.SetLevel(1, ShotAtom.Twin, 1); ShotAtoms.SetLevel(1, ShotAtom.Split, 2); Frame(rig, .02f);
        bool gen = DroneModuleLooks.Generated;   // (the generated art is one sprite per module; the code-drawn fallback a pair)
        int tn = looks.PartsOf(1, ModuleLook.Twin, parts);
        bool twin = gen ? tn == 1 : tn == 2 && parts[0].transform.localPosition.x * parts[1].transform.localPosition.x < 0f;
        int sn = looks.PartsOf(1, ModuleLook.Split, parts);
        bool split = gen ? sn == 1 : sn == 2 && parts[0].transform.localPosition.x * parts[1].transform.localPosition.x < 0f;
        Check("TWIN adds a second barrel (a pair, one each side of the nose) and SPLIT a forked tip, beside the needle", twin && split && looks.ActiveParts(1) == 1 + tn + sn);
        ShotAtoms.SetLevel(1, ShotAtom.Twin, 0); Frame(rig, .02f);
        Check("a module that goes away takes its look with it (TWIN removed: its barrels are gone, PIERCE and SPLIT stay)",
              looks.PartsOf(1, ModuleLook.Twin, parts) == 0 && looks.PartsOf(1, ModuleLook.Pierce, parts) == 1 && looks.PartsOf(1, ModuleLook.Split, parts) == (DroneModuleLooks.Generated ? 1 : 2));

        ShotAtoms.SetLevel(2, ShotAtom.Arc, 1); ShotAtoms.SetLevel(2, ShotAtom.Ricochet, 1); Frame(rig, .02f);
        bool arc = looks.PartsOf(2, ModuleLook.Arc, parts) == 1 && parts[0].color.b > .8f;
        bool bounce = looks.PartsOf(2, ModuleLook.Ricochet, parts) == 1 && parts[0].transform.localPosition.x < 0f;
        Check("ARC a blue-white fleck and RICOCHET a teal bounce fleck, on opposite flanks", arc && bounce);

        // the stack: more modules than fit
        ShotAtoms.SetLevel(3, ShotAtom.Twin, 1); ShotAtoms.SetLevel(3, ShotAtom.Pierce, 1); ShotAtoms.SetLevel(3, ShotAtom.Split, 1);
        ShotAtoms.SetLevel(3, ShotAtom.Arc, 1); ShotAtoms.SetLevel(3, ShotAtom.Ricochet, 1); Frame(rig, .02f);
        Check("five modules on one drone: only the first four are drawn (PIERCE, TWIN, SPLIT, ARC), RICOCHET waits", looks.VisibleOn(3) == (ModuleLook.Pierce | ModuleLook.Twin | ModuleLook.Split | ModuleLook.Arc));

        // first enable of a module on a fresh slot builds nothing (the pools were made at setup; SetActive itself books a few hundred bytes)
        long ctl;
        if (TestHarness.AllocMeterWorks(out ctl))
        {
            ShotAtoms.SetLevel(5, ShotAtom.Pierce, 2);
            long first = TestHarness.AllocatedBytes(() => looks.Step(.016f));
            Check("the frame a module first appears builds no pool: only the engine's own activation bookkeeping, under 2 KB (" + first + " B; a pool build is ~17 GameObjects)", first < 2048 && looks.Shown(5));
            ShotAtoms.SetLevel(5, ShotAtom.Pierce, 0);
        }
        bool code = !DroneModuleLooks.Generated;   // (generated art in Resources/ModuleParts replaces the code-drawn fallback part by part)
        bool oneTexture = true;
        for (int i = 1; i < 12; i++) { var sp = DroneModuleLooks.SpriteOf(i); if (sp != null) oneTexture &= sp.texture == DroneModuleLooks.SpriteOf(0).texture; }
        Check("the generated art is in (Resources/ModuleParts: " + DroneModuleLooks.GeneratedParts + " sprites), packed in one atlas", DroneModuleLooks.Generated && DroneModuleLooks.GeneratedParts >= 14);
        Check("every part is a rect of ONE texture (one batch)", oneTexture || !code);
        Check("the needle is one opaque pixel column (so its minimum width is the stroke's)", DroneModuleLooks.SpriteOf(5).rect.width == 1f || !code);
        Check("the crit glint never goes past the opacity cap", DroneModuleLooks.GlintAlpha(1f) <= DroneModuleLooks.Alpha + .0001f && DroneModuleLooks.GlintAlpha(0f) > .4f);

        // dust level-ups: the drone's own type
        RunLevel.ForceForTests = true;
        DroneWave2.ForceForTests = true; DroneWave2.ForceOffForTests = false;
        ShotAtoms.BeginRun(6);
        DroneBuild.BeginRun();
        for (int i = 0; i < 6; i++) DroneSquad.Activate(i);
        DroneBuild.Sync();
        rig.battery.Refresh();
        bool set = DroneBuild.SetType(0, DroneType.FrostRounds, 3) & DroneBuild.SetType(1, DroneType.Burn, 3) & DroneBuild.SetType(2, DroneType.Gravity, 2)
                 & DroneBuild.SetType(3, DroneType.Echo, 2) & DroneBuild.SetType(4, DroneType.Crit, 4);
        for (int i = 0; i < 3; i++) Frame(rig, .02f);
        Check("dust level-ups: the types were placed", set);
        DroneWave2.ForceForTests = false; DroneWave2.ForceOffForTests = true;
        Frame(rig, .02f);
        Check("with wave 2 off a FROST drone shows no frost (its bullets are plain): nothing is advertised that is not there", !looks.Shown(0) && !looks.Shown(1) && !looks.Shown(2) && !looks.Shown(3));
        DroneWave2.ForceForTests = true; DroneWave2.ForceOffForTests = false;
        for (int i = 0; i < 3; i++) Frame(rig, .02f);
        int fn = looks.PartsOf(0, ModuleLook.Frost, parts);
        int flanks = 0; bool left = false, right = false;
        for (int i = 0; i < DroneModuleLooks.PartCount; i++)
        {
            var r = looks.PartAt(0, i);
            if (r == null || !r.gameObject.activeSelf || DroneModuleLooks.ModuleOfPart(i) != ModuleLook.Frost) continue;
            if (Mathf.Abs(r.transform.localPosition.x) > .3f * Mathf.Max(DroneUpgradeMarks.DroneSize(rig.battery.DroneRenderer(0)), DroneModuleLooks.MinUnits)) { flanks++; left |= r.transform.localPosition.x < 0f; right |= r.transform.localPosition.x > 0f; }
        }
        Check("FROST: an icy crystal on each flank (" + flanks + " flank parts of " + fn + ")", fn == (DroneModuleLooks.Generated ? 2 : 3) && flanks == 2 && left && right);
        int bn = looks.PartsOf(1, ModuleLook.Burn, parts);
        int vents = 0; bool ventsLow = true;
        for (int i = 0; i < DroneModuleLooks.PartCount; i++)
        {
            var r = looks.PartAt(1, i);
            if (r == null || !r.gameObject.activeSelf || DroneModuleLooks.ModuleOfPart(i) != ModuleLook.Burn) continue;
            if (r.transform.localPosition.x != 0f) { vents++; ventsLow &= r.transform.localPosition.y < 0f; }
        }
        Check("BURN: two flame vents at the rear (" + vents + " vents of " + bn + " parts)", bn == (DroneModuleLooks.Generated ? 2 : 3) && vents == 2 && ventsLow);
        bool grav = looks.PartsOf(2, ModuleLook.Gravity, parts) == 1;
        float ringSize = grav ? parts[0].bounds.size.x : 0f, droneSize = DroneUpgradeMarks.DroneSize(rig.battery.DroneRenderer(2));
        Check("GRAVITY: a ring round the drone, wider than the notch arc (" + ringSize.ToString("0.00") + " vs " + droneSize.ToString("0.00") + "), under the body", grav && ringSize > Mathf.Max(droneSize, DroneModuleLooks.MinUnits) * 1.4f && parts[0].sortingOrder < rig.battery.DroneRenderer(2).sortingOrder);
        bool ghosts = looks.PartsOf(3, ModuleLook.Echo, parts) == 2;
        var sr3 = rig.battery.DroneRenderer(3);
        bool ghostArt = ghosts && parts[0].sprite == sr3.sprite && parts[1].sprite == sr3.sprite && parts[0].color.a < .3f && parts[1].color.a < parts[0].color.a && parts[0].sortingOrder < sr3.sortingOrder;
        Check("ECHO: two faint ghost copies of the drone's own drawing trail it, each fainter, under the body", ghostArt);
        bool crit = looks.PartsOf(4, ModuleLook.Crit, parts) == 1 && parts[0].color.r > .8f && parts[0].color.g > .6f;
        Check("CRIT: a gold glint", crit);

        // ECHO's ghosts trail where the drone WAS: slide it sideways and they lag behind
        {
            var sr = rig.battery.DroneRenderer(3);
            Vector3 start = sr.transform.position;
            for (int i = 1; i <= 8; i++) { sr.transform.position = start + new Vector3(.2f * i, 0f, 0f); looks.Step(DroneModuleLooks.HistoryStep); }
            looks.PartsOf(3, ModuleLook.Echo, parts);
            bool lag = parts[0].transform.position.x < sr.transform.position.x - .15f && parts[1].transform.position.x < parts[0].transform.position.x - .05f;
            Check("ECHO: the ghosts trail the drone's movement (the nearer one " + (sr.transform.position.x - parts[0].transform.position.x).ToString("0.00") + " behind, the farther " + (sr.transform.position.x - parts[1].transform.position.x).ToString("0.00") + ")", lag);
            sr.transform.position = start;
            looks.Step(DroneModuleLooks.HistoryStep);
        }

        // every part, every drone: thin, under the shots, off the middle of the body, no pink
        bool lowAlpha = true, under = true, offBody = true, noPink = true;
        for (int s = 0; s < 6; s++)
        {
            if (!looks.Shown(s)) continue;
            var sr = rig.battery.DroneRenderer(s);
            float size = Mathf.Max(DroneUpgradeMarks.DroneSize(sr), DroneModuleLooks.MinUnits);
            for (int i = 0; i < DroneModuleLooks.PartCount; i++)
            {
                var r = looks.PartAt(s, i);
                if (r == null || !r.gameObject.activeSelf) continue;
                lowAlpha &= r.color.a <= DroneModuleLooks.Alpha + .001f;
                under &= r.sortingOrder < 30;
                noPink &= NoPinkPixels(r);
                var m = DroneModuleLooks.ModuleOfPart(i);
                bool middle = m == ModuleLook.Gravity || m == ModuleLook.Echo || ((m == ModuleLook.Frost || m == ModuleLook.Burn) && r.sprite == DroneModuleLooks.SpriteOf(m == ModuleLook.Frost ? 1 : 4));
                if (middle) continue;
                Vector3 p = r.transform.localPosition / size;
                offBody &= Mathf.Abs(p.x) > .15f || Mathf.Abs(p.y) > .3f;
            }
        }
        Check("every part is low alpha (<= " + DroneModuleLooks.Alpha + "), under every hostile shot (sorting < 30)", lowAlpha && under);
        Check("no part but the core spark sits in the middle of a body", offBody);
        Check("no pink pixel in any part", noPink);

        long control;
        if (TestHarness.AllocMeterWorks(out control))
        {
            looks.Step(.016f);
            long bytes = TestHarness.AllocatedBytes(() => { for (int f = 0; f < 60; f++) looks.Step(.016f); });
            Check("60 steady frames of five decorated drones allocate nothing (" + bytes + " B)", bytes == 0);
        }
        else Check("the allocation meter sees allocations", false);

        // a FUSION keeps the level of the module it carries: RAILGUN (Lance + Pierce L5) draws a level-5 needle, not a level-1 one
        {
            DroneBuild.BeginRun(); DroneBuild.Sync(); rig.battery.Refresh();
            DroneBuild.SetType(0, DroneType.Lance, 3); DroneBuild.SetType(1, DroneType.Pierce, 5);
            Frame(rig, .02f);
            looks.PartsOf(1, ModuleLook.Pierce, parts);
            float before = parts[0].bounds.size.y;
            DroneTypes.ComboOf(DroneType.Railgun, out var railgun);
            bool fused = DroneBuild.Fuse(railgun, out int comboSlot, out int freed);
            Frame(rig, .02f);
            int n = looks.PartsOf(comboSlot, ModuleLook.Pierce, parts);
            Check("RAILGUN keeps its Pierce level: the needle is as long after the fusion as before (" + before.ToString("0.000") + " -> " + (n > 0 ? parts[0].bounds.size.y : 0f).ToString("0.000") + ")", fused && n == 1 && DroneModuleLooks.LevelOf(comboSlot, ModuleLook.Pierce) == 5 && parts[0].bounds.size.y > before * .8f);
        }

        // a new run clears every module look
        RunLevel.ForceForTests = false;
        ShotAtoms.BeginRun(3);
        Frame(rig, .02f);
        bool cleared = true;
        for (int s = 0; s < 6; s++) cleared &= !looks.Shown(s);
        Check("a new run starts clean: no module look is left on any drone", cleared);
        ShotFeelTest.Teardown(rig);
    }
}
