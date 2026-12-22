#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;

// MC_TRAILER=1: the marketing-trailer shots, flown by the autopilot in the real game and recorded headless by TrailerRecorder
// (scripts/trailer-capture.sh, TrailerPreviewCapture.Run). One independent shot per entry of TRAILER_SHOTS, each a fresh run:
//
//   Any shot takes a trailing ":hud" (e.g. levelup:12:hud) to draw the UI into that clip (TRAILER_HUD=1 does it for all).
//   planetfall[:secs]        from the scene load: the world's entry (Spire: the planetfall into the tower city)      (default 16 s)
//   fly[:secs]               warmed-up gameplay with the pilot dodging, blinking, collecting (dust, chests, picks)     (default 15 s)
//   levelup[:secs]           the run's XP is topped up so the level-up card pick opens and the pilot taps a card       (default 14 s)
//   elite:<name>[:secs]      a named elite of the world (carillon, steam_kettle, gale_vane, arc_rigger, rivet_press)
//                            called in with the clip already rolling, so the launch out of its dock is on film        (default 20 s)
//   enemy:<key>[:secs]       two of one roster enemy (spire_big Barrage Balloon, spire_fighter_5 Lamp Moth, spire_fighter_6
//                            Girder Crab, spire_fighter_7 Pneumatic Courier) enter from the top with their own movers          (default 10 s)
//   boss[:secs]              the world's boss triggered with the clip already rolling                                   (default 30 s)
//
// Env: TRAILER_WORLD (default 7, Spire)  TRAILER_SHIP (default 5)  TRAILER_WARMUP (default 15 s, unrecorded flying before a
// shot)  TRAILER_HYPE=1 (full drone squad, levelled shot atoms)  TRAILER_HUD=1 (UI drawn into the footage)  MC_OUT (output root;
// clips land in <root>/video/raw/<world>_<shot>.mp4, plus trailer_moments.jsonl: every notable event with its time in the clip).
public partial class MarketingRunner
{
    static string TrailerWorldKey(int w) { return w == 7 ? "spire" : w >= 0 && w < WorldKey.Length ? WorldKey[w] : "w" + w; }

    IEnumerator TrailerReel()
    {
        QuietHints();
        PlayerPrefs.SetInt(TriggerLesson.DoneKey, 1);
        PlayerPrefs.DeleteKey(FirstFlightRamp.PrefsKey);
        WorldManager.SpireEnabled = true;   // the editor leaves Spire off by default
        int w = Mathf.RoundToInt(EnvFloat("TRAILER_WORLD", 7f));
        int ship = Mathf.RoundToInt(EnvFloat("TRAILER_SHIP", 5f));
        string shots = Environment.GetEnvironmentVariable("TRAILER_SHOTS");
        if (string.IsNullOrEmpty(shots)) shots = "planetfall";
        foreach (string spec in shots.Split(','))
            if (spec.Trim().Length > 0) yield return TrailerShot(spec.Trim(), w, ship);
        File.WriteAllText(Path.Combine(root, "video/raw/trailer_moments.jsonl"), levelMoments.ToString());
        pilot.Enabled = false;
        DeveloperUnlocks.SetEnabled(false);
    }

    static int SpireGround(string elite)
    {
        switch (elite)
        {
            case "carillon": return 2;      // hub cradle
            case "steam_kettle": return 4;  // tank lid
            case "gale_vane": return 3;     // deck hangar
            case "arc_rigger": return 5;    // drum bay
            case "rivet_press": return 1;   // yard lift
            default: return 0;
        }
    }

    static string SpireDock(string elite)
    {
        switch (elite)
        {
            case "carillon": return "hubcradle";
            case "steam_kettle": return "tanklid";
            case "gale_vane": return "deckhangar";
            case "arc_rigger": return "drumbay";
            case "rivet_press": return "yardlift";
            default: return null;
        }
    }

    EliteShip trElite;
    EliteDef trDef;
    LandingSite trSite;
    bool trReady, trForced;

    // Brings the named Spire elite's DOCK on screen, unrecorded, through the real mechanisms (all editor-only, behind developer mode): the run's
    // seed was chosen for the band's ground set (TrailerShot), the climb is carried to that band with the developer level clock
    // (WorldManager.DevSetLevelClock, the same one the descent rush uses) so the real band swap plays, then the dock is placed at the top of the view
    // with the Spire director's own site spawner (as SpireEliteCapture does) and waited for until it has scrolled into the upper middle.
    IEnumerator TrailerBringElite(string eliteName, int w)
    {
        trReady = false;
        trDef = EliteCatalog.Find("spire_elite_" + eliteName);
        string dock = SpireDock(eliteName);
        int kind = dock == null ? -1 : Array.IndexOf(SpireDockTuning.Names, dock);
        if (trDef == null || kind < 0) { Debug.LogError("[TRAILER] unknown Spire elite '" + eliteName + "'"); yield break; }
        int want = SpireGround(eliteName), band = want == 1 || want == 4 ? 0 : want == 2 ? 1 : 2;
        for (int b = 1; b <= band; b++)
        {
            var wm = WorldManager.Instance;
            if (wm != null) wm.DevSetLevelClock(ClimbTuning.GateAt[b - 1] - 8f);
            float tc = 0f;
            while (ClimbBands.Band < b && tc < 60f) { tc += Time.unscaledDeltaTime; yield return null; }
            Moment("climb_band", "\"band\":" + ClimbBands.Band + ",\"waited\":" + tc.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
            yield return Frames(300);   // the swap under the cloud, the new ground settling
        }
        var cam = Camera.main;
        var wb = WorldBackdrop.Instance;
        var d = wb != null && wb.Current != null ? wb.Current.Director as SpireDirector : null;
        if (d == null || cam == null) { Debug.LogError("[TRAILER] no Spire director"); yield break; }
        BackdropPiece piece = null;
        var list = new System.Collections.Generic.List<LandingSite>();
        float t0 = 0f, ask = 0f;
        int tries = 0, placed = 0;
        // Spire's sites stand where the ground's story puts them (StorySite), so the dock comes when the ground has travelled to it: the
        // search runs fast (unrecorded, time scale 6) and drops back to real time the moment the dock is in hand
        while (piece == null && t0 < 45f)
        {
            ask -= Time.unscaledDeltaTime; t0 += Time.unscaledDeltaTime;
            for (int k = 0; k < 8; k++) wb.Step(1f / 30f);   // the backdrop alone runs ahead (as SpireEliteCapture steps it): the ground travels to the dock
            if (ask <= 0f) { tries++; if (d.SpawnSite(float.NaN, kind)) placed++; ask = .5f; }
            list.Clear();
            d.LandingSites(list);
            foreach (var l in list)
                if (l.kind == SpireDockTuning.Kinds[kind])
                    foreach (var p in d.Sites.items) if (p.active && p.root == l.anchor) { trSite = l; piece = p; }
            yield return null;
        }
        // keep the dock a little below the top of the view while it opens
        while (piece != null && piece.root != null && cam.WorldToViewportPoint(piece.root.position).y > .72f && t0 < 70f) { t0 += Time.unscaledDeltaTime; for (int k = 0; k < 4; k++) wb.Step(1f / 30f); yield return null; }
        trReady = piece != null && piece.root != null;
        Moment("elite_dock_search", "\"tries\":" + tries + ",\"placed\":" + placed + ",\"sites\":" + list.Count + ",\"items\":" + d.Sites.items.Count + ",\"scale\":" + Time.timeScale.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + ",\"pieces\":\"" + DockDiag(d) + "\"");
        Moment("elite_dock", "\"ready\":" + (trReady ? "true" : "false") + ",\"variant\":" + want + ",\"waited\":" + t0.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
    }

    static string DockDiag(SpireDirector d)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var p in d.Sites.items) sb.Append("[a" + (p.active ? 1 : 0) + " k" + p.kind + " x" + p.x.ToString("F1") + " y" + p.y.ToString("F1") + " s" + p.size.ToString("F1") + "]");
        return sb.ToString();
    }

    // Arc Rigger: the pilot flies under a planted pylon of the live arc and shoots it (cutting the arc); null when there is none to shoot
    float pylonScan;
    Vector2? pylonAim;
    Vector2? ArcPylonAim()
    {
        pylonScan -= Time.unscaledDeltaTime;
        if (pylonScan <= 0f)
        {
            pylonScan = .15f;
            pylonAim = null;
            foreach (var s in UnityEngine.Object.FindObjectsByType<AttackArcSpan>(FindObjectsSortMode.None))
            {
                if (s == null || !s.isActiveAndEnabled || s.Cut) continue;
                for (int i = 0; i < 2; i++)
                    if (s.PostPlanted(i)) { var p = i == 0 ? s.PostA : s.PostB; pylonAim = new Vector2(p.x, Mathf.Max(CameraFit.ViewBottom + 2.2f, p.y - 3.2f)); break; }
                if (pylonAim.HasValue) break;
            }
        }
        return pylonAim;
    }

    IEnumerator TrailerShot(string spec, int w, int ship)
    {
        var tok = spec.Split(':');
        string kind = tok[0], eliteName = (kind == "elite" || kind == "enemy") && tok.Length > 1 ? tok[1] : null;
        int secIx = eliteName != null ? 2 : 1;
        float defSecs = kind == "planetfall" ? 16f : kind == "fly" ? 15f : kind == "levelup" ? 14f : kind == "elite" ? 20f : kind == "enemy" ? 10f : 30f;
        float secs = defSecs;
        float parsed;
        if (tok.Length > secIx && float.TryParse(tok[secIx], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsed)) secs = parsed;
        bool hud = Array.IndexOf(tok, "hud") >= 0 || Environment.GetEnvironmentVariable("TRAILER_HUD") == "1";
        if (TrailerRecorder.Instance != null) TrailerRecorder.Instance.Hud = hud;
        string name = TrailerWorldKey(w) + "_" + kind + (eliteName != null ? "_" + eliteName : "");
        Debug.Log("[TRAILER] === " + name + " " + secs + " s");

        momentClip = name; momentRolling = false;   // events before the clip rolls are logged at t -1
        trForced = false;
        pilot.Enabled = false;
        BossEncounter.ResetRun();
        BossEncounter.ForgetDone();
        Time.timeScale = 1f;
        DeveloperUnlocks.SetEnabled(true);
        DeveloperUnlocks.SelectWorld(w);
        BossDev.SetRushMode(BossDev.RushOff);
        PlayerPrefs.DeleteKey(FirstFlightRamp.PrefsKey);
        PlayerPrefs.SetInt(ShipId.SelectedKey, ship);
        pilot.HandlePicks = true;
        pilot.RerollBudget = 0;
        pilot.AutoPull = true;
        pilot.OnEvent = e => Moment(e, "\"level\":" + RunLevel.Level + ",\"drones\":" + DroneSquad.ActiveCount);
        pilot.OnMoment = (what, mv) => { if (what == "freeze" || what == "teleport") Moment("pause_" + what, "\"move\":\"" + mv + "\""); };

        // Spire's five ground sets each carry some docks (the director deals the elite whose dock the ground carries): an elite shot forces the ground
        // that carries its dock (SpireEliteCapture's table); TRAILER_VARIANT (1..5) forces a ground set for any other shot
        if (w == 7)
            BackdropVariants.For("Spire").Force = kind == "elite" ? SpireGround(eliteName) : Mathf.RoundToInt(EnvFloat("TRAILER_VARIANT", 0f));
        ClimbBands.SeedOverride = -1;
        if (w == 7 && kind == "elite")
        {
            // the run's seed picks the ground of its band: choose one whose band shows this elite's dock (ClimbBands.VariantFor)
            int want = SpireGround(eliteName), bandOf = want == 1 || want == 4 ? 0 : want == 2 ? 1 : 2, seed = 0;
            while (seed < 256 && ClimbBands.VariantFor(bandOf, seed) != want) seed++;
            ClimbBands.SeedOverride = seed;
            Moment("ground_seed", "\"variant\":" + want + ",\"band\":" + bandOf + ",\"seed\":" + seed);
        }
        if (kind == "planetfall")
        {
            StartClip(name);
            yield return Load("gameS1");
            pilot.Enabled = true;
            yield return Frames(Mathf.RoundToInt(secs * 60f));
            StopVideo();
            yield break;
        }

        yield return Load("gameS1");
        pilot.Enabled = true;
        float t = 0f;
        while ((WorldManager.Instance == null || WorldManager.CurrentIndex != w) && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
        yield return Frames(30);
        t = 0f;
        while (WorldEntry.Active && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
        Moment("entry_done");
        if (Hype) ApplyHype();
        if (kind == "boss") ApplyBossLoadout();
        // unrecorded flying so the board and speed have built up (and the first pick, dust, chests have a chance to come)
        float warm = EnvFloat("TRAILER_WARMUP", 15f);
        yield return Frames(Mathf.RoundToInt(warm * 60f));

        if (kind == "levelup" && RunLevel.Active)
        {
            int q = 4 * RunLevel.Need(RunLevel.Level) - RunLevel.XpQuarters;
            RunLevel.AddQuarters(q);
            Moment("xp_nudge", "\"quarters\":" + q);
        }

        // a natural elite may already be parked or flying (the director's own clock): it goes first, so the clip shows only the called one
        // (EliteDirector.MaxAlive is 1: a second would never be spawned) and the enemy shots show only their own cast
        // and the director's own clock stays off for these shots (SpawnGroup does not ask it), so no natural elite takes the one slot
        EliteDirector.Disabled = kind == "elite" || kind == "enemy";
        if (EliteDirector.Disabled)
        {
            int gone = EliteDirector.DismissAll();
            Moment("dismissed_elites", "\"n\":" + gone);
            t = 0f;   // a dismissed elite boosts away over a few seconds: wait until none is left alive (at most 12 s, unrecorded)
            while (EliteDirector.AliveCount > 0 && t < 12f) { t += Time.unscaledDeltaTime; yield return null; }
            yield return Frames(30);
        }
        trElite = null;
        pilot.AimWorld = null;
        if (kind == "elite")
        {
            yield return TrailerBringElite(eliteName, w);   // unrecorded: the ground set, the band, the dock on screen
            if (eliteName == "arc_rigger") pilot.AimWorld = ArcPylonAim;
        }
        StartClip(name);
        int frames = Mathf.RoundToInt(secs * 60f);
        if (kind == "elite")
        {
            // the dock is on screen: the real launch (park, doors, lift-off) and the scripted attack play from here
            if (trReady && EliteDirector.Instance != null)
            {
                trElite = EliteDirector.Instance.Spawn(trDef, trSite, 2.0f);
                trElite.EngageLeft = 999f;   // it stays for the whole clip
                Moment("elite_called", "\"key\":\"" + trDef.key + "\"");
            }
            else Moment("elite_called", "\"ok\":false");
        }
        else if (kind == "enemy")
        {
            var def = EnemyRoster.Find(eliteName);
            if (def == null) Debug.LogError("[TRAILER] no roster enemy '" + eliteName + "'");
            else
                for (int i = 0; i < 2; i++)
                {
                    var go = EnemyFactory.Create(def, new Vector3(i == 0 ? -.9f : .9f, EliteSystem.ViewTop + .6f + i * 2.2f, 0f), Quaternion.identity, 1f, true, false);
                    Moment("enemy_spawned", "\"key\":\"" + eliteName + "\",\"ok\":" + (go != null ? "true" : "false"));
                }
        }
        else if (kind == "boss")
        {
            yield return Frames(30); frames -= 30;
            Moment("boss_trigger", "\"ok\":" + (BossDev.TriggerNow() ? "true" : "false"));
        }

        int combos = DeathCombo.Triggers, level = RunLevel.Level, kills = EliteShip.Kills, alive = 0;
        int nextMove = 240;
        MarketingAutopilot.Move[] cycle = { MarketingAutopilot.Move.OntoEnemy, MarketingAutopilot.Move.Escape };
        int moveIx = 0;
        for (int f = 0; f < frames; f++)
        {
            if (kind == "fly" && f == nextMove && !pilot.PauseMovePending && !DronePicks.HoldsWorld)
            {
                pilot.QueueMove(cycle[moveIx++ % cycle.Length]);
                nextMove += UnityEngine.Random.Range(420, 600);
            }
            if (trElite != null && !trForced && trElite.State == EliteState.Follow && trElite.StateTime > .8f)
            {
                // the first scripted attack now (the rest follow the elite's own clock): the clip never waits on the cooldown
                var pl = UnityEngine.Object.FindFirstObjectByType<movePlayer>();
                trElite.SetSeen(pl != null ? pl.transform.position : Vector3.zero);
                trElite.ForceAttack();
                trForced = true;
                Moment("elite_attack", "\"state\":\"" + trElite.State + "\"");
            }
            if (DeathCombo.Triggers != combos) { combos = DeathCombo.Triggers; Moment("combo"); }
            if (RunLevel.Level != level) { level = RunLevel.Level; Moment("level_up", "\"level\":" + level); }
            if (EliteShip.Live.Count != alive) { alive = EliteShip.Live.Count; Moment("elites_live", "\"n\":" + alive); }
            if (EliteShip.Kills != kills) { kills = EliteShip.Kills; Moment("elite_killed"); }
            yield return null;
        }
        // a pick that is open at the end finishes on camera
        t = 0f;
        while (DronePicks.HoldsWorld && t < 8f) { t += Time.unscaledDeltaTime; yield return null; }
        Moment("shot_end", "\"level\":" + RunLevel.Level + ",\"elites\":" + EliteShip.Live.Count);
        EliteDirector.Disabled = false;
        pilot.AimWorld = null;
        ClimbBands.SeedOverride = -1;
        momentRolling = false;
        StopVideo();
        pilot.CancelPending();
    }
}
#endif
