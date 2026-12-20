using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// Feature: the rich boss animation (BossRichAnim + BossActor.RichAnim.cs; user, 2026-12-20: "all the old bosses don't have enough
// animation frames ... add a lot more behaviour frames for bosses, their custom attacks etc.").
//
// Every boss has all 21 animations (idle, drift x2, lunge, hurt, enrage, and a windup / fire / recover for each of its attacks,
// found by the attack's name); in a fight each attack's windup is spread over its real tellSeconds, its fire is up as the shots leave and
// its recover plays in the cooldown; the idle loop runs the rest of the time; the sway leans it into a drift; a hit flinches it
// (never over an attack); it enrages once in the last third; with the flag off the old atlas is drawn exactly as before.
// BOSSANIM_PREVIEW_DIR=<dir> also writes a contact sheet per boss of a scripted fight (every attack in turn, a hit, the enrage).
public static class BossAnimatorTest
{
    static int fails;
    static void Check(string what, bool ok, string detail = null)
    {
        Debug.Log((ok ? "[BOSSANIMATOR] PASS  " : "[BOSSANIMATOR] FAIL  ") + what + (detail != null ? " -- " + detail : ""));
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    const float Dt = 1f / 60f;

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        BossRichAnim.ForceOffForTests = false;
        try
        {
            FlagIsRegistered();
            for (int w = 0; w < BossCatalog.LiveBosses.Length; w++) EveryBossHasEveryAnim(BossCatalog.LiveBosses[w]);
            NoAllocations();
            for (int w = 0; w < BossCatalog.LiveBosses.Length; w++) if (TestHarness.SweepWorld(w)) FightPlaysTheSequences(w);
            for (int w = 0; w < BossCatalog.LiveBosses.Length; w++) if (TestHarness.SweepWorld(w)) HurtDriftAndEnrage(w);
            for (int w = 0; w < BossCatalog.LiveBosses.Length; w++) MuzzlesLandOnTheFireFrames(BossCatalog.LiveBosses[w]);
            for (int w = 0; w < BossCatalog.LiveBosses.Length; w++) if (TestHarness.SweepWorld(w)) ShotsLeaveFromTheRichMuzzle(w);
            for (int w = 0; w < BossCatalog.LiveBosses.Length; w++) if (TestHarness.SweepWorld(w)) EnrageWithTiersAndLoops(w);
            FlagOffDrawsTheOldAtlas();
            ReleaseLetsGo();
        }
        finally
        {
            BossRichAnim.ForceOffForTests = false;
            BossRichAnim.Release();
            foreach (var t in texCache.Values) if (t != null) Object.DestroyImmediate(t);
            texCache.Clear();
            BossEncounter.ResetRun();
            BossRails.Reset();
            PlayField.Reset();
            Time.timeScale = 1f;
        }
        Debug.Log("[BOSSANIMATOR] failures: " + fails);
        return fails;
    }

    // ---- fixtures ------------------------------------------------------

    static void FreshScene(int world)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        BossRails.Reset();
        PlayField.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .37f;
        Time.timeScale = 1f;
        PlayerPrefs.SetInt(DeveloperUnlocks.EnabledKey, 0);
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
    }

    static BossEncounter StartFight(int world)
    {
        FreshScene(world);
        BossEncounter.Begin(world, null);
        var e = BossEncounter.Instance;
        e.Step(.1f, 1f);
        for (int i = 0; i < 400 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
        return e;
    }

    static SpriteRenderer Body(BossActor a) => a.transform.Find("Body").GetComponent<SpriteRenderer>();

    static bool In(BossRichAnim.Clip c, int f) => c.Has && f >= c.first && f < c.first + c.count;

    // ---- the art ---------------------------------------------------------

    static void FlagIsRegistered()
    {
        var f = FeatureFlags.Find("boss_rich_anim");
        Check("the feature flag boss_rich_anim is registered, ON by default", f != null && f == FeatureFlags.BossRichAnim && f.Default && !f.Pushed);
    }

    static void EveryBossHasEveryAnim(BossDef boss)
    {
        string name = boss.artKey;
        var set = BossRichAnim.Get(boss);
        if (set == null) { Check(name + ": has its rich animation set", false); return; }
        bool basics = set.idle.count == 12 && set.driftLeft.count == 4 && set.driftRight.count == 4 && set.lunge.count == 4 &&
                      set.hurt.count == 3 && set.enrage.count == 8;
        Check(name + ": idle 12, drift 4 + 4, lunge 4, hurt 3, enrage 8 frames", basics);
        // every attack of every table the boss can fight with (its default and themed attacks) plays an animation of its own name
        var all = new List<BossAttack>();
        if (boss.DefaultAttacks != null) all.AddRange(boss.DefaultAttacks);
        if (boss.themed != null) all.AddRange(boss.themed);
        var named = new HashSet<string>();
        bool mapped = true, counts = true;
        foreach (var a in all)
        {
            int i = set.IndexOf(BossRichAnim.IdOf(a.name));
            mapped &= i >= 0;
            named.Add(a.name);
            if (i < 0) continue;
            counts &= set.windup[i].count == 6 && set.fire[i].count >= 2 && set.fire[i].count <= 3 && set.recover[i].count == 4;
        }
        Check(name + ": all " + named.Count + " attacks (" + string.Join(", ", named) + ") play an animation of their own name", mapped && all.Count >= 5);
        Check(name + ": every attack has a 6-frame windup, a 2-3 frame fire and a 4-frame recover", counts);
        Check(name + ": the boss has exactly 5 attack animations (" + set.Attacks + "), about 100 frames (" + set.frames + ")",
              set.Attacks == 5 && set.frames >= 99 && set.frames <= 100);
        bool sprites = set.sprites.Length == set.frames;
        for (int i = 0; sprites && i < set.sprites.Length; i++)
            sprites &= set.sprites[i] != null && Mathf.Abs(set.sprites[i].bounds.size.x - 1f) < .01f && set.sprites[i].texture.filterMode == FilterMode.Point;
        Check(name + ": every frame is a point-filtered sprite one body cell (1 unit) across", sprites);
        bool tells = true;
        for (int t = 0; t < 3; t++) tells &= set.ForTell(boss, t) >= 0 && set.ForTell(boss, t) < set.Attacks;
        Check(name + ": every tell maps to an animation", tells);
        bool pages = true;
        foreach (var p in set.pages) pages &= p.width <= 4096 && p.height <= 4096;
        Check(name + ": the pages fit 4096 px (" + set.pages.Length + " page(s))", pages);
    }

    static void NoAllocations()
    {
        var boss = BossCatalog.LiveBosses[0];
        var set = BossRichAnim.Get(boss);
        if (set == null) { Check("allocation: no set", false); return; }
        long control;
        if (!TestHarness.AllocMeterWorks(out control)) { Check("the allocation meter sees allocations", false, "control " + control); return; }
        var atk = boss.DefaultAttacks[0];
        set.AttackIndex(boss, atk);   // (the first ask caches the name)
        long bytes = TestHarness.AllocatedBytes(() =>
        {
            int sum = 0;
            for (int i = 0; i < 600; i++)
            {
                float t = i * Dt;
                int a = set.AttackIndex(boss, atk);
                sum += set.idle.Loop(t, BossRichAnim.IdleTicks) + set.windup[a].Progress(t % 1f) + set.fire[a].Held(t, BossRichAnim.FireTicks) +
                       set.recover[a].Held(t, BossRichAnim.RecoverTicks) + set.driftLeft.Progress(t % 1f) + set.hurt.Held(t, 2);
                if (set.Sprite(sum % set.frames) == null) sum++;
            }
        });
        Check("600 frames of picking the rich animation's frames and sprites allocate nothing", bytes == 0, bytes + " B");
    }

    // ---- in a fight --------------------------------------------------------

    // Each attack forced in turn: its windup climbs over the real telegraph, the fire is up as it shoots, the recover plays in the
    // cooldown and the hover resumes; the body always draws the frame.
    static void FightPlaysTheSequences(int world)
    {
        var e = StartFight(world);
        var a = e.Actor;
        if (a == null || a.Rich == null) { Check("world " + world + ": a fight with a rich-animated boss", false); return; }
        var set = a.Rich;
        var body = Body(a);
        string name = a.Boss.artKey;
        var sheet = new List<int>();
        int tick = 0;
        for (int k = 0; k < a.Boss.attacks.Length; k++)
        {
            var atk = a.Boss.attacks[k];
            int ai = set.AttackIndex(a.Boss, atk);
            a.ForcedAttack = k;
            int guard = 0;
            while (guard++ < 4800 && !(a.CurrentAttack == atk && a.Telegraphing) && e.State == BossEncounter.Phase.Fight)
            {
                e.Step(Dt, 1f);
                if (++tick % 5 == 0) sheet.Add(a.RichFrame);
            }
            if (!(a.CurrentAttack == atk && a.Telegraphing)) { Check(name + " " + atk.name + ": its tell came up", false); continue; }

            int last = -1;
            bool windupOk = true, sprites = true;
            float tellTime = 0f;
            int firstStep = -1;
            while (a.Telegraphing && a.CurrentAttack == atk && tellTime < 5f)
            {
                int f = a.RichFrame, step = f - set.windup[ai].first;
                windupOk &= In(set.windup[ai], f) && step >= last;
                if (firstStep < 0) firstStep = step;
                last = step;
                sprites &= body.sprite == set.Sprite(f);
                e.Step(Dt, 1f);
                tellTime += Dt;
                if (++tick % 5 == 0) sheet.Add(a.RichFrame);
            }
            Check(name + " " + atk.name + ": the windup (" + set.ids[ai] + ") climbs " + firstStep + " -> " + last + " over its " + atk.tellSeconds +
                  " s telegraph (" + tellTime.ToString("0.00") + " s)",
                  windupOk && firstStep <= 1 && last == set.windup[ai].count - 1 && Mathf.Abs(tellTime - atk.tellSeconds) < .25f);
            Check(name + " " + atk.name + ": the fire frames are up as it shoots (" + a.RichFrame + ")", In(set.fire[ai], a.RichFrame));
            bool sawRecover = false, settled = false;
            for (int i = 0; i < 1800 && e.State == BossEncounter.Phase.Fight; i++)
            {
                e.Step(Dt, 1f);
                if (++tick % 5 == 0) sheet.Add(a.RichFrame);
                sprites &= body.sprite == set.Sprite(a.RichFrame);
                if (a.CurrentAttack != null) continue;
                if (In(set.recover[ai], a.RichFrame)) sawRecover = true;
                if (sawRecover && !In(set.recover[ai], a.RichFrame)) { settled = true; break; }
            }
            Check(name + " " + atk.name + ": it recovers in the cooldown, then settles", sawRecover && settled);
            Check(name + " " + atk.name + ": the body always draws the frame", sprites);
        }
        a.ForcedAttack = -1;
        if (e.State == BossEncounter.Phase.Fight) for (int i = 0; i < 360; i++) { e.Step(Dt, 1f); if (++tick % 5 == 0) sheet.Add(a.RichFrame); }
        WritePreview(a.Boss, set, sheet);
    }

    static void HurtDriftAndEnrage(int world)
    {
        var e = StartFight(world);
        var a = e.Actor;
        if (a == null || a.Rich == null) { Check("world " + world + ": a rich-animated boss", false); return; }
        var set = a.Rich;
        string name = a.Boss.artKey;
        e.Step(Dt, 1f);
        Check(name + ": it lunges in as the fight opens", In(set.lunge, a.RichFrame));
        bool hurt = false;
        for (int tries = 0; tries < 12 && !hurt && e.State == BossEncounter.Phase.Fight; tries++)
        {
            for (int i = 0; i < 1800 && a.CurrentAttack == null; i++) e.Step(Dt, 1f);   // (let the next attack come)
            for (int i = 0; i < 2400 && a.CurrentAttack != null; i++) e.Step(Dt, 1f);   // (... and go: now it is in its cooldown)
            for (int i = 0; i < 40; i++) e.Step(Dt, 1f);   // (past the recover)
            if (a.CurrentAttack != null) continue;
            bool recovering = false;
            for (int r = 0; r < set.Attacks; r++) recovering |= In(set.recover[r], a.RichFrame);
            if (recovering) continue;
            a.Flash(1f);
            e.Step(Dt, 1f);
            hurt = In(set.hurt, a.RichFrame);
        }
        Check(name + ": a hit while idle flinches (hurt frames)", hurt);
        a.ForcedAttack = 0;
        int guard = 0;
        while (guard++ < 4800 && !a.Telegraphing && e.State == BossEncounter.Phase.Fight) e.Step(Dt, 1f);
        if (a.Telegraphing)
        {
            a.Flash(1f);
            e.Step(Dt, 1f);
            Check(name + ": a hit during a windup keeps the windup readable", !In(set.hurt, a.RichFrame) && a.CurrentAttack != null && In(set.windup[set.AttackIndex(a.Boss, a.CurrentAttack)], a.RichFrame));
        }
        a.ForcedAttack = -1;
        bool drifted = false, idled = false;
        for (int i = 0; i < 2400 && e.State == BossEncounter.Phase.Fight; i++)
        {
            e.Step(Dt, 1f);
            if (a.CurrentAttack != null) continue;
            drifted |= In(set.driftLeft, a.RichFrame) || In(set.driftRight, a.RichFrame);
            idled |= In(set.idle, a.RichFrame);
        }
        Check(name + ": it drifts left / right with its sway and idles at the turns (drift " + drifted + ", idle " + idled + ")", drifted && idled);

        int max = BossConfig.HeartsForWorld(world);
        Check(name + ": not enraged with all its hearts", !a.Enraged);
        a.SetHearts(max, Vector3.zero);
        Check(name + ": ... still not at full hearts", !a.Enraged);
        a.SetHearts(Mathf.Max(1, max / 3), Vector3.zero);
        int entered = 0;
        bool was = false;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < 1800 && e.State == BossEncounter.Phase.Fight; i++)
            {
                e.Step(Dt, 1f);
                bool now = In(set.enrage, a.RichFrame);
                if (now && !was) entered++;
                was = now;
            }
            if (pass == 0) a.SetHearts(1, Vector3.zero);
        }
        Check(name + ": the enrage played exactly once in the last third (" + entered + ")", a.Enraged && entered == 1);
    }

    // The enrage is the last third of the RED hearts (hearts left * 3 <= the encounter's hearts): blue / crystal heart tiers in front of
    // them only delay it, and on loop 2 and later (more hearts per boss) it is still the last third of that loop's hearts and still plays
    // exactly once, with a fresh fight starting un-enraged.
    static void EnrageWithTiersAndLoops(int world)
    {
        int tierWas = HeartTierRun.ForceTier;
        try
        {
            foreach (int loop in new[] { 0, 2 })
                foreach (int tier in new[] { 0, 1, 2 })
                    EnrageOnce(world, loop, tier);
        }
        finally { HeartTierRun.ForceTier = tierWas; RunLoop.Reset(); }
    }

    static readonly int[] baseHearts = new int[32];

    static void EnrageOnce(int world, int loop, int tier)
    {
        HeartTierRun.ForceTier = tier;
        RunLoop.Reset();
        for (int i = 0; i < loop; i++) RunLoop.Advance();
        FreshScene(world);
        BossEncounter.Begin(world, null);
        var e = BossEncounter.Instance;
        e.Step(.1f, 1f);
        for (int i = 0; i < 400 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
        var a = e.Actor;
        string tag = (a != null ? a.Boss.artKey : "world " + world) + " loop " + (loop + 1) + " tier " + tier + ": ";
        if (a == null || a.Rich == null || e.State != BossEncounter.Phase.Fight) { Check(tag + "a rich-animated fight", false); return; }
        var set = a.Rich;
        int max = e.MaxHearts;
        if (loop == 0) baseHearts[world] = max;
        Check(tag + "the boss has the loop's hearts (" + max + "; loop 1 had " + baseHearts[world] + ")",
              max == BossConfig.HeartsForWorld(world) && baseHearts[world] > 0 && (loop == 0 || max > baseHearts[world]));
        Check(tag + "a fresh fight starts un-enraged", !a.Enraged && !In(set.enrage, a.RichFrame));
        a.ForcedAttack = -1;
        bool earlyEnrage = false, crossed = false;
        int entered = 0, leftAtCross = -1, hits = 0;
        bool was = false;
        for (; hits < 400 && e.State == BossEncounter.Phase.Fight; hits++)
        {
            int left = Mathf.RoundToInt(max * (1f - e.HeartProgress01));
            if (left <= 1) break;   // (never the killing blow)
            if (left * 3 > max && a.Enraged) earlyEnrage = true;
            e.TakePlayerHit(1f, a.transform.position);
            int after = Mathf.RoundToInt(max * (1f - e.HeartProgress01));
            if (!crossed && after * 3 <= max) { crossed = true; leftAtCross = after; }
            for (int s = 0; s < 3; s++) e.Step(Dt, 1f);
            bool now = In(set.enrage, a.RichFrame);
            if (now && !was) entered++;
            was = now;
        }
        for (int i = 0; i < 1800 && e.State == BossEncounter.Phase.Fight; i++)
        {
            e.Step(Dt, 1f);
            bool now = In(set.enrage, a.RichFrame);
            if (now && !was) entered++;
            was = now;
        }
        Check(tag + "the fight was still on after the hits (" + hits + ")", e.State == BossEncounter.Phase.Fight && hits < 400);
        Check(tag + "no enrage before the last third of the red hearts (" + max + " hearts; shells in front: " + tier + ")", !earlyEnrage);
        Check(tag + "it enraged once the red hearts fell to " + leftAtCross + " (<= " + max + " / 3) and played exactly once (" + entered + "; crossed " + crossed + ", enraged " + a.Enraged + ", frame " + a.RichFrame + ", attack " + (a.CurrentAttack != null ? a.CurrentAttack.name : "-") + ")",
              crossed && a.Enraged && entered == 1);
    }

    static void FlagOffDrawsTheOldAtlas()
    {
        BossRichAnim.ForceOffForTests = true;
        try
        {
            var e = StartFight(1);
            var a = e.Actor;
            for (int i = 0; i < 120; i++) e.Step(Dt, 1f);
            bool old = a != null && a.Rich == null && a.RichFrame < 0;
            Check("flag off: the boss draws its old atlas / rig, not the rich frames", old);
            Check("flag off: no rich set is loaded", BossRichAnim.Get(BossCatalog.LiveBosses[1]) == null);
        }
        finally { BossRichAnim.ForceOffForTests = false; }
        Check("flag back on: the set loads again", BossRichAnim.Get(BossCatalog.LiveBosses[1]) != null);
    }

    static void ReleaseLetsGo()
    {
        var boss = BossCatalog.LiveBosses[1];
        BossRichAnim.Get(boss);
        int before = BossRichAnim.Cached;
        BossRichAnim.Release(boss);
        Check("Release(boss) lets its set go (" + before + " -> " + BossRichAnim.Cached + ")", BossRichAnim.Cached == before - 1);
        Check("... and it loads again on demand", BossRichAnim.Get(boss) != null);
    }

    // ---- muzzles ----------------------------------------------------------------

    // The fight's muzzles with the rich animation on are BossEmitterTable.RichPoints (measured by measure_emitters.py on each attack's
    // first rich fire drawing, never hand-edited): on the first fire drawing every muzzle is on an opaque pixel (within OnArt reference
    // px, the 576 px bosses' rounding), and on the fire drawings that follow it stays within NextReach of the art.
    const int OnArt = 2, NextReach = 30, SearchMax = 44;

    static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();

    static Texture2D Page(string key, int p)
    {
        string path = "Assets/Art/Resources/Bosses/Anim/" + key + "/rich" + p + ".png";
        Texture2D t;
        if (texCache.TryGetValue(path, out t) && t != null) return t;
        t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(path));
        texCache[path] = t;
        return t;
    }

    // Alpha (0..255) of rich frame f at reference pixel (px, py) (384-cell, y down); -1 outside the cell.
    static int AlphaAt(BossRichAnim.Set set, int f, int px, int py)
    {
        int cols = Page(set.key, 0).width / set.cell;
        int per = cols * cols, page = f / per, i = f % per;
        var t = Page(set.key, page);
        float k = set.cell / (float)BossEmitterTable.CellPixels;
        int x = Mathf.RoundToInt(px * k), y = Mathf.RoundToInt(py * k);
        if (x < 0 || y < 0 || x >= set.cell || y >= set.cell) return -1;
        int tx = (i % cols) * set.cell + x, ty = t.height - 1 - ((i / cols) * set.cell + y);
        return Mathf.RoundToInt(t.GetPixel(tx, ty).a * 255f);
    }

    static void MuzzlesLandOnTheFireFrames(BossDef boss)
    {
        var set = BossRichAnim.Get(boss);
        if (set == null) return;
        int world = BossEmitters.World(boss);
        bool order = world >= 0 && BossEmitterTable.RichAttacks[world].Length == set.ids.Length;
        for (int i = 0; order && i < set.ids.Length; i++) order &= BossEmitterTable.RichAttacks[world][i] == set.ids[i];
        Check(boss.artKey + ": the emitter table's rich attack order is the packer's", order);
        foreach (var a in boss.DefaultAttacks)
        {
            int ai = set.AttackIndex(boss, a);
            int worst = 0, worstFirst = 0;
            foreach (int p in a.parts)
            {
                var m = BossEmitters.RichPixel(boss, p, ai, 0);
                for (int fi = 0; fi < set.fire[ai].count; fi++)
                {
                    int f = set.fire[ai].first + fi, best = int.MaxValue;
                    for (int dy = -SearchMax; dy <= SearchMax; dy += 2)
                        for (int dx = -SearchMax; dx <= SearchMax; dx += 2)
                        {
                            int d2 = dx * dx + dy * dy;
                            if (d2 >= best || d2 > SearchMax * SearchMax) continue;
                            if (AlphaAt(set, f, m.x + dx, m.y + dy) >= 128) best = d2;
                        }
                    int d = best == int.MaxValue ? 999 : Mathf.RoundToInt(Mathf.Sqrt(best));
                    if (fi == 0) worstFirst = Mathf.Max(worstFirst, d); else worst = Mathf.Max(worst, d);
                }
            }
            Check(boss.artKey + " " + a.name + ": its muzzles sit on the art in the first rich fire frame (" + worstFirst + " px) and within " + NextReach +
                  " px of it in the next ones (" + worst + ")", worstFirst <= OnArt && worst <= NextReach);
        }
    }

    // In a fight the shots (not the beams) start at the part's rich muzzle -- BossActor.Emitter -- and that point is on the rich drawing
    // on screen at the moment of firing (the first fire frame), within NextReach px.
    static void ShotsLeaveFromTheRichMuzzle(int world)
    {
        var boss = BossCatalog.ForWorld(world);
        // the default tables' projectile attacks (the themed / bullet-hell tables spread their shots from their own patterns)
        bool themedWas = boss.themedAttacks, overhaulWas = BossCatalog.UseOverhaul;
        boss.themedAttacks = false; BossCatalog.UseOverhaul = false;
        try { ShotsLeaveFromTheRichMuzzleDefault(world, boss); }
        finally { boss.themedAttacks = themedWas; BossCatalog.UseOverhaul = overhaulWas; }
    }

    static void ShotsLeaveFromTheRichMuzzleDefault(int world, BossDef boss)
    {
        for (int k = 0; k < boss.attacks.Length; k++)
        {
            var atk = boss.attacks[k];
            if (atk.kind == BossAttackKind.Beam || atk.parts == null) continue;
            var e = StartFight(world);
            var a = e.Actor;
            if (a == null || a.Rich == null) { Check(boss.artKey + ": rich fight for the shot check", false); return; }
            a.ForcedAttack = k;
            var seen = new HashSet<BossProjectile>();
            int launched = 0, offPart = 0, offArt = 0;
            for (int i = 0; i < 1800 && a.VolleysFired < Mathf.Max(1, atk.volleys) && e.State == BossEncounter.Phase.Fight; i++)
            {
                e.Step(Dt, 1f);
                foreach (var s in e.Pool.Shots)
                {
                    if (s == null || !s.Active || seen.Contains(s)) continue;
                    seen.Add(s);
                    launched++;
                    float best = float.MaxValue;
                    foreach (int p in atk.parts) best = Mathf.Min(best, Vector3.Distance(s.LaunchedAt, a.Emitter(p)));
                    if (best > .01f) offPart++;
                    // the pixel (384 reference cell px) the shot leaves from, against the rich drawing on screen
                    float kpx = BossEmitterTable.CellPixels / BossConfig.BossWorldSize;
                    Vector3 d = s.LaunchedAt - a.transform.position;
                    int px = Mathf.RoundToInt(BossEmitterTable.CellPixels * .5f + d.x * kpx), py = Mathf.RoundToInt(BossEmitterTable.CellPixels * .5f - d.y * kpx);
                    bool near = false;
                    for (int dy = -NextReach; dy <= NextReach && !near; dy += 2)
                        for (int dx = -NextReach; dx <= NextReach && !near; dx += 2)
                            near = AlphaAt(a.Rich, a.RichFrame, px + dx, py + dy) >= 128;
                    if (!near) offArt++;
                }
            }
            Check(boss.artKey + " " + atk.name + ": " + launched + " shots leave from the part's rich muzzle (" + (launched - offPart) + ") on the rich drawing (" + (launched - offArt) + ")",
                  launched > 0 && offPart == 0 && offArt == 0);
        }
    }

    // ---- the preview -------------------------------------------------------------

    static void WritePreview(BossDef boss, BossRichAnim.Set set, List<int> frames)
    {
        string dir = System.Environment.GetEnvironmentVariable("BOSSANIM_PREVIEW_DIR");
        if (string.IsNullOrEmpty(dir) || frames.Count == 0) return;
        Directory.CreateDirectory(dir);
        const int Th = 96, Cols = 24;
        int rows = (frames.Count + Cols - 1) / Cols;
        var px = new Color32[Cols * Th * rows * Th];
        int cols = Page(set.key, 0).width / set.cell, per = cols * cols;
        for (int n = 0; n < frames.Count; n++)
        {
            int f = frames[n];
            if (f < 0) continue;
            var t = Page(set.key, f / per);
            int i = f % per, fx = (i % cols) * set.cell, fy = t.height - (i / cols + 1) * set.cell;
            var src = t.GetPixels32();
            int ox = (n % Cols) * Th, oy = (rows - 1 - n / Cols) * Th;
            for (int y = 0; y < Th; y++)
                for (int x = 0; x < Th; x++)
                {
                    var c = src[(fy + y * set.cell / Th) * t.width + fx + x * set.cell / Th];
                    float al = c.a / 255f;
                    float g = 40 + 20 * ((n / Cols) & 1);
                    px[(oy + y) * Cols * Th + ox + x] = new Color32((byte)(c.r * al + g * (1 - al)), (byte)(c.g * al + g * (1 - al)), (byte)(c.b * al + g * (1 - al)), 255);
                }
        }
        var sheet = new Texture2D(Cols * Th, rows * Th, TextureFormat.RGBA32, false);
        sheet.SetPixels32(px);
        string file = Path.Combine(dir, boss.artKey + "_fight_contact.png");
        File.WriteAllBytes(file, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        Debug.Log("[BOSSANIMATOR] wrote " + file + " (" + frames.Count + " frames at 12 fps)");
    }
}

// The suites that test the old rig (BossAnim) and its damage decals run with the rich animation off: they ARE the flag-off fallback.
public sealed class BossRichAnimOff : System.IDisposable
{
    readonly bool was;
    public BossRichAnimOff() { was = BossRichAnim.ForceOffForTests; BossRichAnim.ForceOffForTests = true; }
    public void Dispose() { BossRichAnim.ForceOffForTests = was; }
}
