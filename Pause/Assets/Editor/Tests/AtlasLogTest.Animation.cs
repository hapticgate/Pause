using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// AtlasLogTest: the animated art (resolvers, loaders, idle parity) and the animation in the real panel.
public static partial class AtlasLogTest
{
    // ---- Animated art: resolvers, loaders, single frames ----

    // Distinct idle drawings the entry's own game loader has, read directly
    // from that loader (not through the atlas log), so a loader that gains
    // frames must show up animating below.
    static int LoaderIdleFrames(AtlasLogEntry e)
    {
        var drawings = new HashSet<Sprite>();
        switch (AtlasLogAnimations.KindOf(e))
        {
            case AtlasLogAnimKind.Enemy:
            case AtlasLogAnimKind.Mine:
            {
                var elite = EliteCatalog.FindByAtlasLogId(e.id);
                if (elite != null)
                {
                    var ef = EliteArt.Frames(elite);
                    if (ef != null) foreach (int c in elite.cells.AtlasLogLoop) drawings.Add(ef[c]);
                    break;
                }
                var frames = EnemyArt.Frames(EnemyRoster.FindByAtlasLogId(e.id));
                if (frames != null) for (int i = 0; i < Mathf.Min(EnemyRoster.FlipbookIdleTicks(EnemyRoster.FindByAtlasLogId(e.id)).Length, Mathf.Min(EnemyRoster.TellFrame, frames.Length)); i++) drawings.Add(frames[i]);
                break;
            }
            case AtlasLogAnimKind.Boss:
                for (int i = 0; i < BossArt.IdleCount(BossCatalog.Find(e.id)); i++) drawings.Add(BossArt.Body(BossCatalog.Find(e.id), BossArt.IdleStart(BossCatalog.Find(e.id)) + i));
                break;
            case AtlasLogAnimKind.Atom:
            {
                PickupKind kind;
                if (HeartAtlasLog.IsHeartId(e.id))
                    foreach (var s in HeartArt.Idle(HeartAtlasLog.LayerOf(e.id))) drawings.Add(s);
                else if (AtlasLogAnimations.TryPickupKind(e.id, out kind))
                    foreach (var s in PickupArt.Frames(PickupArt.IdleName(kind), PickupArt.IdleTicks(kind).Length)) drawings.Add(s);
                break;
            }
            case AtlasLogAnimKind.Ship:
                for (int d = 0; d < ShipHullArt.IdleDrawings; d++)
                    drawings.Add(ShipHullArt.Get(AtlasLogCatalogue.ShipIndex(e.id), ShipSkins.Stock, 0, d));
                break;
            case AtlasLogAnimKind.Portal:
                for (int i = 0; i < TeleportPortalSprites.FrameCount; i++) drawings.Add(TeleportPortalSprites.FrameAt(i));
                break;
            default:
                if (e.Sprite != null) drawings.Add(e.Sprite);
                break;
        }
        drawings.Remove(null);
        return drawings.Count;
    }

    static AtlasLogAnimKind ExpectedKind(AtlasLogEntry e)
    {
        switch (e.category)
        {
            case AtlasLogCategory.Log: return AtlasLogAnimKind.Log;
            case AtlasLogCategory.Atoms: return AtlasLogAnimKind.Atom;
            case AtlasLogCategory.Ships: return AtlasLogAnimKind.Ship;
            case AtlasLogCategory.Worlds: return e.id == AtlasLogCatalogue.PortalId ? AtlasLogAnimKind.Portal : AtlasLogAnimKind.World;
        }
        if (BossCatalog.Find(e.id) != null) return AtlasLogAnimKind.Boss;
        if (EliteCatalog.FindByAtlasLogId(e.id) != null) return AtlasLogAnimKind.Enemy;
        var def = EnemyRoster.FindByAtlasLogId(e.id);
        if (def == null) return AtlasLogAnimKind.Static;   // the drift asteroid: a still of its rock
        return def.role == EnemyRole.Mine ? AtlasLogAnimKind.Mine : AtlasLogAnimKind.Enemy;
    }

    // A loose animator on a 200x200 box, outside any panel.
    static AtlasLogAnimator TestAnimator(out GameObject root)
    {
        root = new GameObject("AtlasLogAnimTest", typeof(RectTransform), typeof(Canvas));
        var box = AtlasLogUi.NewRect("Box", root.transform);
        box.sizeDelta = new Vector2(200f, 200f);
        var img = AtlasLogUi.NewImage("Art", box, null, Color.white);
        return AtlasLogAnimator.On(img);
    }

    // Steps the animator for `seconds`; returns the distinct drawings it showed.
    static int Run(AtlasLogAnimator a, float seconds, float dt = 1f / 30f)
    {
        var seen = new HashSet<Sprite>();
        if (a.Shown != null) seen.Add(a.Shown);
        for (float t = 0f; t < seconds; t += dt)
        {
            a.Advance(dt);
            if (a.Shown != null) seen.Add(a.Shown);
        }
        return seen.Count;
    }

    static void CheckAnimationCatalogue()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject root;
        var animator = TestAnimator(out root);
        try
        {
            foreach (var e in AtlasLog.Entries)
            {
                var a = AtlasLogAnimations.For(e);
                Check(e.id + " resolves an animation (" + (a != null ? a.kind.ToString() : "none") + ")", a != null && a.HasArt);
                if (a == null) continue;
                Check(e.id + " uses its kind's resolver (" + ExpectedKind(e) + ")", a.kind == ExpectedKind(e));
                Check(e.id + " animation is cached, frames and all", AtlasLogAnimations.For(e) == a);

                // Future-proof: whatever the loader holds plays here.
                int loader = LoaderIdleFrames(e);
                animator.Bind(a, false, false);
                int shown = Run(animator, a.IdleLoopSeconds * 1.5f + .5f);
                if (loader > 1)
                    Check(e.id + ": all " + loader + " idle drawings of its loader play in the atlas log (" + shown + ")",
                          a.Animates && shown == loader && animator.FrameChanges > 0);
                else
                    Check(e.id + ": single-drawing art stays on its one drawing (" + shown + ")", shown == 1);
            }

            // Who animates, and how.
            Check("log entries are static", !AtlasLogAnimations.For(AtlasLog.Find("log_pilot")).Animates);
            var frost = AtlasLogAnimations.For(AtlasLog.Find("world_frost"));
            Check("worlds pan slowly in their round window", frost.Animates && frost.fit == AtlasLogAnimation.FitMode.Cover &&
                                                              frost.driftPeriod >= 10f);
            var portal = AtlasLogAnimations.For(AtlasLog.Find(AtlasLogCatalogue.PortalId));
            Check("the portal plays its frames and turns", portal.distinctIdle > 1 && portal.spinDegreesPerSecond != 0f);
            int spinners = 0;
            foreach (int id in ShipId.All)
            {
                var sa = AtlasLogAnimations.For(AtlasLog.Find(AtlasLogCatalogue.ShipPrefix + ShipId.KeyOf(id)));
                bool spins = sa.spinDegreesPerSecond != 0f;
                if (spins) spinners++;
                Check("ship " + ShipId.KeyOf(id) + (ShipExhaust.UsesWind(id) ? " spins" : " doesn't spin"), spins == ShipExhaust.UsesWind(id));
            }
            Check("the spinners (Ninja, UFO) turn in the atlas log", spinners == 2);
            var green = AtlasLogAnimations.For(AtlasLog.Find("atom_green"));
            Check("the green atom keeps its original drawing under its overlay loop",
                  green.under != null && green.under.texture.name == "heal_atom_green" && green.distinctIdle > 1);
            var mine = AtlasLogAnimations.For(AtlasLog.Find("hazard_mine"));
            Check("the rail mine idles dormant with its waking blink (RailMineArt)",
                  mine.kind == AtlasLogAnimKind.Mine && mine.idle[0] == RailMineArt.Frame(0, RailMineArt.Dormant) &&
                  Array.IndexOf(mine.idle, RailMineArt.Frame(0, RailMineArt.Waking)) >= 0 && mine.HasTell);
            var needle = AtlasLogAnimations.For(AtlasLog.Find("enemy_space_fighter_1"));
            var def = EnemyRoster.FindByAtlasLogId("enemy_space_fighter_1");
            Check("an enemy's loop is EnemyArt's frames on EnemyRoster's idle ticks",
                  needle.idle[0] == EnemyArt.Frame(def, 0) && needle.idle[3] == EnemyArt.Frame(def, 3) &&
                  Mathf.Abs(needle.idleHold[0] - EnemyRoster.IdleTicks(def.role)[0] * EnemyFlipbook.TickSeconds) < 1e-5f &&
                  needle.HasTell && needle.tells[0][0] == EnemyArt.Frame(def, EnemyRoster.TellFrame));
            var boss = AtlasLogAnimations.For(AtlasLog.Find(BossCatalog.LiveBosses[0].id));
            Check("a boss's loop is BossArt's idle on BossArt.IdleTicks, with its three tell poses",
                  boss.idle.Length == BossArt.IdleCount(BossCatalog.LiveBosses[0]) &&
                  boss.idle[1] == BossArt.Body(BossCatalog.LiveBosses[0], BossArt.IdleStart(BossCatalog.LiveBosses[0]) + 1) &&
                  Mathf.Abs(boss.IdleLoopSeconds - BossArt.Seconds(BossArt.IdleTicksFor(BossCatalog.LiveBosses[0]))) < 1e-4f && boss.tells.Length == 3);
            var hull = AtlasLogAnimations.For(AtlasLog.Find(AtlasLogCatalogue.ShipPrefix + ShipId.KeyOf(ShipId.Starter)));
            Check("a ship loops ShipHullArt's idle table (stock skin)",
                  Mathf.Abs(hull.IdleLoopSeconds - ShipHullArt.IdleLoopTicks / ShipHullArt.TicksPerSecond) < 1e-4f &&
                  hull.idle[0] == ShipHullArt.StockRest(ShipId.Starter));

            // Single-frame and missing art: static, no errors.
            var one = AtlasLog.Find("enemy_space_fighter_1").Sprite;
            var single = AtlasLogAnimation.Loop(AtlasLogAnimKind.Enemy, new[] { one, one, one }, new[] { .1f, .1f, .1f }).Finish();
            Check("art with one drawing doesn't count as animating", !single.Animates && single.distinctIdle == 1);
            animator.Bind(single, false, true);
            Check("a single drawing stays put (no changes, no error)",
                  Run(animator, 5f) == 1 && animator.FrameChanges == 0 && animator.Shown == one);
            Check("a loader with no frames resolves nothing to play",
                  AtlasLogAnimation.Loop(AtlasLogAnimKind.Enemy, new Sprite[] { null, null }, new[] { .1f, .1f }) == null);
            var missing = new AtlasLogEntry("test_missing_art", "Missing", AtlasLogCategory.Log, () => null, "Nothing to draw here at all.");
            var none = AtlasLogAnimations.For(missing);
            animator.Bind(none, false, true);
            Run(animator, 1f);
            Check("an entry with no art at all binds and ticks without error", none != null && !none.Animates);
            animator.Bind(null, true, true);
            animator.Advance(.5f);
            Check("binding nothing is harmless", animator.FrameChanges == 0);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    // ---- The atlas log plays the game's idle, frame for frame ----

    const float Frame60 = 1f / 60f;

    // (cell, frames held) runs of a per-frame cell series, first partial run dropped.
    static List<int[]> Runs(List<int> cells)
    {
        var runs = new List<int[]>();
        int start = 0;
        for (int i = 1; i <= cells.Count; i++)
        {
            if (i < cells.Count && cells[i] == cells[start]) continue;
            if (start > 0 && i < cells.Count) runs.Add(new[] { cells[start], i - start });
            start = i;
        }
        return runs;
    }

    static void CheckIdleParity()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject root;
        var animator = TestAnimator(out root);
        var fbGo = new GameObject("FlipbookProbe", typeof(SpriteRenderer), typeof(EnemyFlipbook));
        var fb = fbGo.GetComponent<EnemyFlipbook>();
        try
        {
            // Enemies and mines: frames, order and holds are EnemyFlipbook's, and a
            // real flipbook stepped at 60 fps dwells exactly as long on each drawing.
            int enemies = 0, worlds = 0;
            var worldSeen = new HashSet<int>();
            foreach (var def in EnemyRoster.All)
            {
                var frames = EnemyArt.Frames(def);
                if (frames == null || frames.Length < EnemyRoster.FrameCount) continue;
                enemies++;
                if (worldSeen.Add(def.world)) worlds++;
                var a = AtlasLogAnimations.Enemy(def);
                var ticks = EnemyRoster.FlipbookIdleTicks(def);
                bool same = a != null && a.idle.Length == ticks.Length;
                for (int i = 0; same && i < ticks.Length; i++)
                    same = a.idle[i] == frames[i] && Mathf.Abs(a.idleHold[i] - ticks[i] * EnemyFlipbook.TickSeconds) < 1e-5f;
                Check(def.key + ": atlas log idle frames and holds equal EnemyFlipbook's", same);
                if (!same) continue;

                fb.Init(def);
                animator.Bind(a, false, false);
                var game = new List<int>();
                var atlasLog = new List<int>();
                for (int f = 0; f < 150; f++)   // 2.5 s: before any tell
                {
                    fb.Advance(Frame60);
                    animator.Advance(Frame60);
                    game.Add(fb.CurrentFrame);
                    atlasLog.Add(animator.Step);
                }
                var g = Runs(game);
                var c = Runs(atlasLog);
                int k = 0;
                while (k < c.Count && g.Count > 0 && c[k][0] != g[0][0]) k++;
                bool match = g.Count >= 2 && k < c.Count;
                for (int i = 0; match && i < g.Count && k + i < c.Count; i++)
                    match = c[k + i][0] == g[i][0] && Mathf.Abs(c[k + i][1] - g[i][1]) <= 1;
                Check(def.key + ": atlas log steps drawings in the game's order with the game's dwell at 60 fps", match);
            }
            Check("idle parity covered enemies in every world (" + enemies + " enemies, " + worlds + " worlds)", enemies > 20 && worlds >= 4);

            // Elites: the flight loop on EliteArt's idle ticks.
            int elites = 0;
            foreach (var elite in EliteCatalog.All)
            {
                var frames = EliteArt.Frames(elite);
                if (frames == null || frames.Length < elite.cells.Count || elite.cells.flight.Length < 2) continue;
                elites++;
                var a = AtlasLogAnimations.Elite(elite);
                bool same = a != null && a.idle.Length == elite.cells.flight.Length;
                for (int i = 0; same && i < a.idle.Length; i++)
                    same = a.idle[i] == frames[elite.cells.flight[i]] &&
                           Mathf.Abs(a.idleHold[i] - EliteArt.IdleTicks[i % EliteArt.IdleTicks.Length] * EliteArt.Tick) < 1e-5f;
                Check(elite.key + ": atlas log idle equals EliteShip's flight loop", same);
            }
            Check("idle parity covered elites (" + elites + ")", elites > 0);

            // Bosses: BossArt.IdleFrame, sampled every 60 fps frame (one frame of slack at a change).
            foreach (var boss in BossCatalog.LiveBosses)
            {
                var a = AtlasLogAnimations.Boss(boss);
                if (a == null) { Check(boss.id + " has an idle animation", false); continue; }
                animator.Bind(a, false, false);
                int bad = 0;
                for (int f = 1; f < 240; f++)
                {
                    animator.Advance(Frame60);
                    float t = f * Frame60;
                    int mine = BossArt.IdleStart(boss) + animator.Step;
                    if (mine != BossArt.IdleFrame(boss, t) && mine != BossArt.IdleFrame(boss, t - Frame60) &&
                        mine != BossArt.IdleFrame(boss, t + Frame60)) bad++;
                    if (a.idle[animator.Step] != BossArt.Body(boss, mine)) bad++;
                }
                Check(boss.id + ": atlas log idle follows BossArt.IdleFrame frame for frame (" + a.idle.Length + " drawings)", bad == 0);
            }

            // Nothing steps coarser than its own table: at 60 fps every drawing is
            // held for its authored time give or take one frame, whatever the kind.
            int checkedAnims = 0;
            foreach (var e in AtlasLog.Entries)
            {
                var a = AtlasLogAnimations.For(e);
                if (a == null || a.idle == null || a.idle.Length < 2 || a.distinctIdle < 2) continue;
                checkedAnims++;
                animator.Bind(a, false, false);
                float worst = 0f, last = 0f;
                int prev = animator.Step;
                for (int f = 1; f <= 600; f++)
                {
                    animator.Advance(Frame60);
                    if (animator.Step == prev) continue;
                    float t = f * Frame60;
                    if (last > 0f) worst = Mathf.Max(worst, Mathf.Abs((t - last) - a.idleHold[prev]));
                    last = t;
                    prev = animator.Step;
                }
                Check(e.id + ": stepping at 60 fps is within one frame of the table (off by " + worst.ToString("0.000") + ")", worst <= Frame60 + 1e-3f);
            }
            Check("stepping precision covered the animated entries (" + checkedAnims + ")", checkedAnims > 30);

            // The Steel Hound loops all four idle cells like the rest of the roster, but has no telegraph, as in game.
            var hound = EnemyRoster.All[0];
            foreach (var d in EnemyRoster.All) if (d.key == "space_chaser") hound = d;
            var ha = AtlasLogAnimations.Enemy(hound);
            Check("the Steel Hound loops its four idle cells and never tells", ha != null && ha.idle.Length == 4 && !ha.HasTell);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(fbGo);
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static void CheckPanelAnimation(AtlasLogPanel panel)
    {
        // Each animated art holder has its own sub-canvas, so a frame swap
        // rebuilds a few quads rather than the whole panel's canvas.
        {
            bool isolated = panel.VisibleCards > 0;
            for (int i = 0; i < panel.VisibleCards; i++)
            {
                var box = panel.CardAnimator(i).transform.parent;
                var cv = box.GetComponent<Canvas>();
                isolated &= cv != null && !cv.overrideSorting;
                var lockT = box.parent.Find("Lock");
                isolated &= lockT != null && lockT.GetComponent<Canvas>() != null && lockT.GetSiblingIndex() > box.GetSiblingIndex();
            }
            var dbox = panel.DetailArt.transform.parent.GetComponent<Canvas>();
            Check("card and detail art sit in their own sub-canvases (lock icon stays above the art)",
                  isolated && dbox != null && !dbox.overrideSorting);
        }
        panel.ApplyLayout(Screens[1].safe);
        DeveloperUnlocks.SetEnabled(true);   // bosses listed, everything revealed
        panel.SkipAnimations();

        // Every kind advances in both the card and the detail view.
        var probes = new List<(AtlasLogCategory tab, string id)>
        {
            (AtlasLogCategory.Enemies, "enemy_space_fighter_1"), (AtlasLogCategory.Enemies, "enemy_frost_alien"),
            (AtlasLogCategory.Hazards, "hazard_mine"), (AtlasLogCategory.Hazards, "hazard_ember_mine"),
            (AtlasLogCategory.Hazards, "hazard_rock_dark"),
        };
        foreach (var b in BossCatalog.LiveBosses) probes.Add((AtlasLogCategory.Enemies, b.id));
        foreach (var e in AtlasLog.Entries)
            if ((e.category == AtlasLogCategory.Atoms || e.category == AtlasLogCategory.Ships || e.category == AtlasLogCategory.Worlds))
                probes.Add((e.category, e.id));
        foreach (var (tab, id) in probes)
        {
            panel.ShowCategory(tab);
            panel.SkipAnimations();
            int i = IndexOf(panel, id);
            Check(id + " has a card on " + tab, i >= 0);
            if (i < 0) continue;
            ScrollTo(panel, i);
            var a = panel.CardAnimator(i);
            int before = a.FrameChanges;
            float clockBefore = a.Clock;
            Tick(panel, 3f);
            // A world pans rather than flipping drawings: its clock runs.
            bool moved = a.FrameChanges > before || (a.Animation != null && a.Animation.distinctIdle <= 1 && a.Clock > clockBefore + 2.9f);
            Check(id + " card animates on screen (" + (a.FrameChanges - before) + " changes)", panel.CardOnScreen(i) && a.Ticking && moved);

            panel.ShowDetail(panel.CardEntry(i));
            panel.SkipAnimations();
            var d = panel.DetailAnimator;
            Check(id + " detail is bound to the same animation", d.Animation == a.Animation);
            Tick(panel, 3f);
            bool dmoved = d.FrameChanges > 0 || (d.Animation != null && d.Animation.distinctIdle <= 1 && d.Clock > 2.9f);
            Check(id + " detail animates (" + d.FrameChanges + " changes)", d.Ticking && dmoved);
            bool gridStill = true;
            for (int k = 0; k < panel.VisibleCards; k++) gridStill &= !panel.CardAnimator(k).Ticking;
            Check(id + ": the grid behind the detail view doesn't tick", gridStill);
            panel.ShowGrid();
            panel.SkipAnimations();
        }

        // The detail view plays the attack tell now and then; cards never do.
        panel.ShowCategory(AtlasLogCategory.Enemies);
        panel.SkipAnimations();
        panel.SetScrollY(0f);
        int needle = IndexOf(panel, "enemy_space_fighter_1");
        bool cardTold = false;
        for (int k = 0; k < 360; k++) { panel.TickAnimations(1f / 30f); cardTold |= panel.CardAnimator(needle).Telling; }
        Check("cards play the idle only, never the tell", !cardTold);
        panel.ShowDetail(AtlasLog.Find("enemy_space_fighter_1"));
        panel.SkipAnimations();
        bool told = false, back = false;
        for (int k = 0; k < 450; k++)
        {
            panel.TickAnimations(1f / 30f);
            if (panel.DetailAnimator.Telling) told = true;
            else if (told) back = true;
        }
        Check("the detail view plays the attack tell every few seconds and returns to idle", told && back);
        panel.ShowDetail(AtlasLog.Find(BossCatalog.LiveBosses[1].id));
        panel.SkipAnimations();
        bool bossTold = false;
        for (int k = 0; k < 300; k++) { panel.TickAnimations(1f / 30f); bossTold |= panel.DetailAnimator.Telling; }
        Check("a boss's detail plays its tell too (dev mode)", bossTold);
        panel.ShowGrid();
        panel.SkipAnimations();

        // timeScale 0 (the game's pause) doesn't stop the atlas log.
        float oldScale = Time.timeScale;
        Time.timeScale = 0f;
        int beforeFrozen = panel.CardAnimator(needle).FrameChanges;
        Tick(panel, 2f);
        Check("animation runs at timeScale 0 (" + (panel.CardAnimator(needle).FrameChanges - beforeFrozen) + " changes)",
              panel.CardAnimator(needle).FrameChanges > beforeFrozen);
        Time.timeScale = oldScale;
        string panelSrc = File.ReadAllText("Assets/Scripts/AtlasLog/AtlasLogPanel.cs");
        Check("the panel ticks its art on unscaled delta time", panelSrc.Contains("TickAnimations(Time.unscaledDeltaTime)"));
        foreach (var file in new[] { "AtlasLogAnimator.cs", "AtlasLogAnimations.cs" })
            Check(file + " never reads timeScale", !File.ReadAllText("Assets/Scripts/AtlasLog/" + file).Contains("timeScale"));

        // Off-screen cards hold still.
        panel.SetScrollY(0f);
        int off = -1, on = -1;
        for (int i = 0; i < panel.VisibleCards; i++)
        {
            if (!panel.CardOnScreen(i) && panel.CardAnimator(i).Animates && off < 0) off = i;
            if (panel.CardOnScreen(i) && panel.CardAnimator(i).Animates && on < 0) on = i;
        }
        Check("the list has cards both on and off screen", off >= 0 && on >= 0);
        if (off >= 0 && on >= 0)
        {
            int was = panel.CardAnimator(off).FrameChanges;
            float clock = panel.CardAnimator(off).Clock;
            Tick(panel, 3f);
            Check("off-screen cards don't tick", !panel.CardAnimator(off).Ticking &&
                  panel.CardAnimator(off).FrameChanges == was && panel.CardAnimator(off).Clock == clock);
            Check("on-screen cards do", panel.CardAnimator(on).Ticking);
            ScrollTo(panel, off);
            panel.TickAnimations(1f / 30f);
            Check("a card scrolled into view starts ticking", panel.CardAnimator(off).Ticking);
        }

        // Zero allocations: scrolling and animating together.
        for (int k = 0; k < 120; k++) { panel.SetScrollY((k % 40) * (panel.MaxScroll / 40f)); panel.TickAnimations(1f / 60f); }
        long before0 = GC.GetAllocatedBytesForCurrentThread();
        for (int k = 0; k < 600; k++) { panel.SetScrollY((k % 100) * (panel.MaxScroll / 100f)); panel.TickAnimations(1f / 60f); }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before0;
        Check("animating while scrolling allocates nothing (" + allocated + " bytes)", allocated == 0);
        panel.ShowDetail(AtlasLog.Find(BossCatalog.LiveBosses[0].id));
        panel.SkipAnimations();
        for (int k = 0; k < 120; k++) panel.TickAnimations(1f / 60f);
        before0 = GC.GetAllocatedBytesForCurrentThread();
        for (int k = 0; k < 600; k++) panel.TickAnimations(1f / 60f);
        allocated = GC.GetAllocatedBytesForCurrentThread() - before0;
        Check("animating the detail view (tells included) allocates nothing (" + allocated + " bytes)", allocated == 0);
        panel.ShowGrid();
        panel.SkipAnimations();

        // Locked silhouettes animate and never show colour.
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.SetString(AtlasLog.PrefsKey, "enemy_space_fighter_1");
        AtlasLog.Reload();
        panel.Refresh();
        foreach (var tab in new[] { AtlasLogCategory.Enemies, AtlasLogCategory.Hazards, AtlasLogCategory.Atoms, AtlasLogCategory.Ships })
        {
            panel.ShowCategory(tab);
            panel.SkipAnimations();
            int lockedCards = 0, moving = 0;
            bool inkOnly = true;
            for (int i = 0; i < panel.VisibleCards; i++)
            {
                if (AtlasLog.IsDiscovered(panel.CardEntry(i))) continue;
                lockedCards++;
                ScrollTo(panel, i);
                var a = panel.CardAnimator(i);
                int was = a.FrameChanges;
                for (int k = 0; k < 60; k++)
                {
                    panel.TickAnimations(1f / 30f);
                    inkOnly &= Ink(a.Image) && Ink(a.Overlay) && panel.CardName(i).text == AtlasLog.LockedName;
                }
                if (a.FrameChanges > was || !a.Animates) moving++;
            }
            Check(tab + ": locked silhouettes animate (" + moving + "/" + lockedCards + ")", lockedCards > 0 && moving == lockedCards);
            Check(tab + ": locked silhouettes stay flat ink on every frame (art never revealed)", inkOnly);
        }
        panel.ShowCategory(AtlasLogCategory.Atoms);
        panel.SkipAnimations();
        panel.ShowDetail(AtlasLog.Find("atom_green"));
        panel.SkipAnimations();
        bool detailInk = true;
        int dWas = panel.DetailAnimator.FrameChanges;
        for (int k = 0; k < 120; k++)
        {
            panel.TickAnimations(1f / 30f);
            detailInk &= Ink(panel.DetailArt) && Ink(panel.DetailAnimator.Overlay) && panel.DetailName.text == AtlasLog.LockedName;
        }
        Check("a locked detail animates as a silhouette (green atom, overlay too)",
              detailInk && panel.DetailAnimator.FrameChanges > dWas);
        panel.ShowGrid();
        panel.SkipAnimations();
        CheckRenderedSilhouettes(panel);
        panel.ShowCategory(AtlasLogCategory.Enemies);
        panel.SkipAnimations();
        int lockedBossCards = 0;
        for (int i = 0; i < panel.VisibleCards; i++)
            if (BossCatalog.Find(panel.CardEntry(i).id) != null && panel.CardName(i).text == AtlasLog.LockedName) lockedBossCards++;
        Check("unmet bosses are listed as locked silhouettes", lockedBossCards == BossCatalog.LiveBosses.Length);

        // The animated art stays inside its box on every screen.
        DeveloperUnlocks.SetEnabled(true);
        foreach (var (name, safe) in Screens)
        {
            panel.ApplyLayout(safe);
            foreach (var c in AtlasLogPanel.Tabs)
            {
                panel.ShowCategory(c);
                panel.SkipAnimations();
                bool fits = true;
                for (int i = 0; i < panel.VisibleCards; i++)
                {
                    var a = panel.CardAnimator(i);
                    a.Advance(.4f);
                    fits &= ArtFits(a, panel.CardArtBox(i));
                }
                Check(name + " / " + c + ": animated card art fits its box", fits);
            }
            bool detailFits = true;
            foreach (var id in new[] { AtlasLogCatalogue.ShipPrefix + "Ninja", "hazard_ember_mine", "atom_green", BossCatalog.LiveBosses[2].id, "world_ember" })
            {
                panel.ShowDetail(AtlasLog.Find(id));
                panel.SkipAnimations();
                panel.DetailAnimator.Advance(.3f);
                detailFits &= ArtFits(panel.DetailAnimator, (RectTransform)panel.DetailArt.transform.parent);
            }
            Check(name + ": animated detail art fits its frame", detailFits);
            panel.ShowGrid();
            panel.SkipAnimations();
        }
        DeveloperUnlocks.SetEnabled(false);
        panel.ApplyLayout(Screens[1].safe);
    }
}
