#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;

// MC_LEVELS12=1: the "first two levels" marketing reel. Only the run's first two worlds (Space, Frost) and the first
// ships of the Space Dock. Each world is one continuous recording from its entry: the autopilot flies, blinks onto
// enemies and escapes with a pause, plays the level-up pick screen with the finger (REROLL once a run), pulls back to
// fire banked ultimates; elites come on the normal curve (one group is called in if none has by MC_ELITE_AT).
// Every notable moment is logged with its time in the clip (levels_moments.jsonl) so the edit can find it.
//
//   MC_L_INTRO=0 / MC_L_DOCK=0      skip the HapticGate intro clip / the dock clip
//   MC_WORLDS (default 0,1)         MC_L_SHIPS (default 1,2: one ship per world, in order)
//   MC_RUN_SECONDS (150)            MC_L_BOSS_SECONDS (0: no boss clip)   MC_ELITE_AT (40)
public partial class MarketingRunner
{
    readonly System.Text.StringBuilder levelMoments = new System.Text.StringBuilder();
    string momentClip = "";
    int momentStartFrame;
    bool momentRolling = true;   // false between clips (the trailer): an event then is logged at t -1 instead of on the last clip's clock

    void Moment(string what, string extra = "")
    {
        float t = momentRolling ? (Time.frameCount - momentStartFrame) / 60f : -1f;
        levelMoments.Append("{\"clip\":\"" + momentClip + "\",\"event\":\"" + what + "\",\"t\":" +
                            t.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) +
                            (extra.Length > 0 ? "," + extra : "") + "}\n");
        Debug.Log("[MarketingCapture] moment " + momentClip + " " + what + " @" + t.ToString("F2") + " " + extra);
    }

    void StartClip(string name)
    {
        momentClip = name;
        momentStartFrame = Time.frameCount;
        momentRolling = true;
        StartVideo(name);
    }

    IEnumerator LevelsReel()
    {
        QuietHints();
        PlayerPrefs.SetInt(TriggerLesson.DoneKey, 1);
        PlayerPrefs.DeleteKey(FirstFlightRamp.PrefsKey);
        if (Environment.GetEnvironmentVariable("MC_L_INTRO") != "0") yield return HapticGateIntro();
        if (Environment.GetEnvironmentVariable("MC_L_DOCK") != "0") yield return FirstShipsDock();
        int[] worlds = MarketingEnv.ParseList("MC_WORLDS", new[] { 0, 1 });
        int[] ships = MarketingEnv.ParseList("MC_L_SHIPS", new[] { 1, 2 });
        bool fusion = Environment.GetEnvironmentVariable("MC_FUSION") == "1";
        for (int i = 0; i < worlds.Length; i++)
            yield return fusion ? FusionStills(worlds[i], ships[Mathf.Min(i, ships.Length - 1)])
                                : LevelRun(worlds[i], ships[Mathf.Min(i, ships.Length - 1)], i);
    }

    // The cold start: the HapticGate bars on black, the fold into the PAUSE bars, the neon title, TAP TO START, home.
    IEnumerator HapticGateIntro()
    {
        Debug.Log("[MarketingCapture] === hapticgate intro");
        pilot.Enabled = false;
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.SetInt(ShipId.SelectedKey, ShipId.Starter);
        IntroLaunch.Reset();
        StartClip("intro_hapticgate_title");
        yield return Load("bootS0");
        float t = 0f;
        HomeIntro intro = null;
        while ((intro = HomeIntro.Instance) == null && t < 15f) { t += Time.unscaledDeltaTime; yield return null; }
        if (intro == null) { Debug.LogWarning("[MarketingCapture] intro never started"); StopVideo(); yield break; }
        Moment("intro_start");
        t = 0f;
        while (intro != null && intro.Sim.stage < IntroSim.Stage.Ready && t < 25f) { t += Time.unscaledDeltaTime; yield return null; }
        Moment("intro_ready");
        yield return Frames(150);
        yield return Shot("intro_title");
        if (intro != null) intro.Tap();
        Moment("intro_tap");
        yield return Frames(210);
        StopVideo();
        yield return Frames(20);
    }

    // The Space Dock with only the first ships owned: the starter, the second (bought on camera), the third on show,
    // then the second launches.
    IEnumerator FirstShipsDock()
    {
        Debug.Log("[MarketingCapture] === dock");
        pilot.Enabled = false;
        DeveloperUnlocks.SetEnabled(false);
        foreach (int id in ShipId.All) if (id != ShipId.Starter) PlayerPrefs.DeleteKey(ShipId.OwnedKey(id));
        PlayerPrefs.SetInt(ShipId.SelectedKey, ShipId.Starter);
        PlayerPrefs.SetFloat(StarDustLedger.CurrencyKey, 1640f);
        PlayerPrefs.Save();
        yield return Load("shopS6");
        yield return Frames(30);
        StartClip("dock_first_ships");
        yield return Frames(120);
        var dock = SpaceDock.Instance;
        if (dock == null) { Debug.LogWarning("[MarketingCapture] no dock"); StopVideo(); yield break; }
        dock.Select(1); Moment("dock_select_1"); yield return Frames(130);
        yield return Shot("dock_neon_comet");
        dock.Select(2); Moment("dock_select_2"); yield return Frames(120);
        yield return Shot("dock_volt_viper");
        dock.Buy(2); Moment("dock_buy_2"); yield return Frames(150);
        dock.Select(8); Moment("dock_select_8"); yield return Frames(140);
        yield return Shot("dock_lightning");
        dock.Select(2); Moment("dock_select_2b"); yield return Frames(80);
        dock.Launch(2); Moment("dock_launch_2"); yield return Frames(200);
        StopVideo();
        yield return Frames(20);
    }

    IEnumerator LevelRun(int w, int ship, int n)
    {
        string key = WorldKey[w];
        Debug.Log("[MarketingCapture] === level run " + key + " ship " + ship);
        pilot.Enabled = false;
        BossEncounter.ResetRun();
        BossEncounter.ForgetDone();
        Time.timeScale = 1f;
        DeveloperUnlocks.SetEnabled(true);
        DeveloperUnlocks.SelectWorld(w);
        BossDev.SetRushMode(BossDev.RushOff);
        PlayerPrefs.DeleteKey(FirstFlightRamp.PrefsKey);
        PlayerPrefs.SetInt(ShipId.SelectedKey, ship);
        float runSeconds = EnvFloat("MC_RUN_SECONDS", 150f);
        float eliteAt = EnvFloat("MC_ELITE_AT", 33f);
        float bossSecs = EnvFloat("MC_L_BOSS_SECONDS", 0f);

        int combos0 = DeathCombo.Triggers, eliteKills0 = EliteShip.Kills;
        pilot.HandlePicks = true;
        pilot.RerollBudget = 1;
        pilot.AutoPull = true;
        pilot.OnEvent = e => Moment(e, "\"level\":" + RunLevel.Level + ",\"drones\":" + DroneSquad.ActiveCount);
        pilot.OnMoment = (what, mv) => { if (what == "freeze" || what == "teleport") Moment("pause_" + what, "\"move\":\"" + mv + "\""); };

        StartClip(key + "_level_run_" + ShipId.KeyOf(ship));
        yield return Load("gameS1");
        pilot.Enabled = true;
        float t = 0f;
        while ((WorldManager.Instance == null || WorldManager.CurrentIndex != w) && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
        yield return Frames(30);
        t = 0f;
        while (WorldEntry.Active && t < 45f) { t += Time.unscaledDeltaTime; yield return null; }
        Moment("entry_done");

        float clock = 0f, nextMove = 7f;
        bool eliteCalled = false, shot1 = false, shot2 = false, shot3 = false;
        int combos = DeathCombo.Triggers, levels = RunLevel.Level, eliteKills = EliteShip.Kills, elitesAlive = 0, fired = 0;
        int moveIx = 0;
        float[] nudgeAt = { 11f, 52f, 84f, 112f, 140f };
        int nudge = 0, levelAtNudge = RunLevel.Level;
        MarketingAutopilot.Move[] cycle = { MarketingAutopilot.Move.OntoEnemy, MarketingAutopilot.Move.Escape, MarketingAutopilot.Move.OntoEnemy };
        while (clock < runSeconds)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (!DronePicks.HoldsWorld) clock += dt;
            if (clock >= nextMove && !pilot.PauseMovePending && !DronePicks.HoldsWorld)
            {
                pilot.QueueMove(cycle[moveIx++ % cycle.Length]);
                nextMove = clock + UnityEngine.Random.Range(8f, 12f);
            }
            if (!eliteCalled && clock >= eliteAt)
            {
                eliteCalled = true;
                if (EliteShip.Live.Count == 0 && EliteDirector.Instance != null)
                    Moment("elite_called", "\"n\":" + EliteDirector.Instance.SpawnGroup(w, 1));
                else Moment("elite_natural");
            }
            // the level-up pick is the reel's point: if the board has not levelled since the last mark, the run's own
            // experience path is topped up to the next level (RunLevel.AddQuarters: the same bar, the same queued pick)
            if (nudge < nudgeAt.Length && clock >= nudgeAt[nudge] && !DronePicks.HoldsWorld)
            {
                if (RunLevel.Level == levelAtNudge && RunLevel.Active)
                {
                    int q = 4 * RunLevel.Need(RunLevel.Level) - RunLevel.XpQuarters;
                    RunLevel.AddQuarters(q);
                    Moment("xp_nudge", "\"quarters\":" + q);
                }
                else if (!RunLevel.Active) Moment("runlevel_inactive");
                levelAtNudge = RunLevel.Level;
                nudge++;
            }
            if (DeathCombo.Triggers != combos) { combos = DeathCombo.Triggers; Moment("combo", "\"deepest\":" + DeathCombo.Deepest); }
            if (RunLevel.Level != levels) { levels = RunLevel.Level; Moment("level_up", "\"level\":" + levels); }
            if (EliteShip.Live.Count != elitesAlive) { elitesAlive = EliteShip.Live.Count; Moment("elites_live", "\"n\":" + elitesAlive); }
            if (EliteShip.Kills != eliteKills) { eliteKills = EliteShip.Kills; Moment("elite_killed"); }
            var ctl = ShipPowerController.Instance;
            if (ctl != null && ctl.UltimatesFired != fired) { fired = ctl.UltimatesFired; Moment("ultimate_fired"); }
            if (!shot1 && clock > 20f && !DronePicks.HoldsWorld) { shot1 = true; yield return Shot(key + "_level_1"); }
            if (!shot2 && clock > runSeconds * .5f && !DronePicks.HoldsWorld) { shot2 = true; yield return Shot(key + "_level_2"); }
            if (!shot3 && clock > runSeconds * .85f && !DronePicks.HoldsWorld) { shot3 = true; yield return Shot(key + "_level_3"); }
            yield return null;
        }
        // let an open pick finish on camera
        t = 0f;
        while ((DronePicks.HoldsWorld || pilot.PauseMovePending) && t < 8f) { t += Time.unscaledDeltaTime; yield return null; }
        yield return Frames(60);
        Moment("run_end", "\"combos\":" + (DeathCombo.Triggers - combos0) + ",\"eliteKills\":" + (EliteShip.Kills - eliteKills0) +
                          ",\"level\":" + RunLevel.Level + ",\"drones\":" + DroneSquad.ActiveCount + ",\"rerolls\":" + DronePicks.Rerolls);
        StopVideo();

        if (bossSecs > 0f)
        {
            pilot.CancelPending();
            yield return Frames(20);
            StartClip(key + "_boss_" + ShipId.KeyOf(ship));
            yield return Frames(30);
            Moment("boss_trigger", "\"ok\":" + (BossDev.TriggerNow() ? "true" : "false"));
            int frames = Mathf.RoundToInt(bossSecs * 60f);
            for (int f = 0; f < frames; f++) yield return null;
            StopVideo();
        }
        pilot.OnEvent = null;
        pilot.OnMoment = null;
        pilot.HandlePicks = false;
        pilot.AutoPull = false;
        pilot.Enabled = false;
        yield return Frames(30);
    }
    // MC_FUSION=1 (with MC_LEVELS12=1): stills of a drone FUSION in a real level run, no video. The squad is built up to
    // the two fusion pairs at L3 (Hunter + Crit, Overclock + Rapid: the state the deck needs to offer a fusion), then a
    // level-up is topped up with the deck's rarity roll held at Epic so the promised FUSION cards are dealt; the autopilot
    // takes the fusion with the finger. Shots: <world>_fusion_squad, _fusion_card, _fusion_moment, _fused_drones_N.
    IEnumerator FusionStills(int w, int ship)
    {
        string key = WorldKey[w];
        Debug.Log("[MarketingCapture] === fusion stills " + key + " ship " + ship);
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
        pilot.PreferCombo = true;
        pilot.PickReadSeconds = 3.2f;
        pilot.AutoPull = true;
        momentClip = key + "_fusion";
        momentStartFrame = Time.frameCount;
        yield return Load("gameS1");
        pilot.Enabled = true;
        float t = 0f;
        while ((WorldManager.Instance == null || WorldManager.CurrentIndex != w) && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
        yield return Frames(30);
        t = 0f;
        while (WorldEntry.Active && t < 45f) { t += Time.unscaledDeltaTime; yield return null; }
        yield return Fly(10f);

        while (DroneSquad.Slots < 4 && DroneBuild.CanRecruit && DroneBuild.Recruit() >= 0) { }
        DroneBuild.Sync();
        // (two evolutions' parts: a drone at L7 and the module it evolves with at L7 on the same drone)
        DroneType[][] parts = { new[] { DroneType.Hunter, DroneType.Crit }, new[] { DroneType.NovaPulse, DroneType.Overclock } };
        foreach (var p in parts)
        {
            int s = DroneBuild.OpenSlot();
            bool ok = s >= 0 && DroneBuild.SetType(s, p[0], DroneTypes.ComboPartLevel) && DroneBuild.AddModule(s, p[1], DroneTypes.ComboPartLevel);
            Debug.Log("[MarketingCapture] fusion part " + p[0] + " + " + p[1] + " slot " + s + " ok " + ok);
        }
        yield return Fly(7f);
        yield return Shot(key + "_fusion_squad");

        for (int round = 1; round <= 2; round++)
        {
            yield return FusionPick(key, round);
            yield return Fly(4f);
            yield return Shot(key + "_fused_drones_" + (2 * round - 1));
            yield return Fly(4f);
            yield return Shot(key + "_fused_drones_" + (2 * round));
        }
        DronePicks.Roll = null;
        pilot.OnEvent = null;
        pilot.HandlePicks = false;
        pilot.PreferCombo = false;
        pilot.AutoPull = false;
        pilot.Enabled = false;
        yield return Frames(30);
    }

    IEnumerator Fly(float seconds)
    {
        float c = 0f, next = 1.5f;
        var cycle = new[] { MarketingAutopilot.Move.OntoEnemy, MarketingAutopilot.Move.Escape };
        int ix = 0;
        while (c < seconds)
        {
            if (!DronePicks.HoldsWorld) c += Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (c >= next && !pilot.PauseMovePending && !DronePicks.HoldsWorld) { pilot.QueueMove(cycle[ix++ % 2]); next = c + 6f; }
            yield return null;
        }
    }

    IEnumerator FusionPick(string key, int round)
    {
        DronePicks.Roll = () => .97f;   // LevelUp odds 72 / 23.5 / 4 / .5: .97 is an Epic, the rarity that carries a ready fusion
        int opened = DronePicks.Opened;
        if (RunLevel.Active) RunLevel.AddQuarters(4 * RunLevel.Need(RunLevel.Level) - RunLevel.XpQuarters);
        float t = 0f;
        while (DronePicks.Opened == opened && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
        DronePicks.Roll = null;
        if (DronePicks.Opened == opened) { Debug.LogWarning("[MarketingCapture] fusion pick never opened"); yield break; }
        var cards = DronePicks.Cards;
        string desc = "";
        if (cards != null) foreach (var c in cards) desc += c.kind + ":" + c.type + " ";
        Debug.Log("[MarketingCapture] fusion pick " + round + " cards " + desc);
        t = 0f;
        while (DronePicks.IsOpen && !DronePickView.Landed(Time.unscaledTime - DronePicks.OpenedAt) && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
        yield return Frames(40);
        if (DronePicks.IsOpen) yield return Shot(key + "_fusion_card_" + round);
        t = 0f;
        while (DronePicks.IsOpen && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
        yield return Frames(12);
        yield return Shot(key + "_fusion_moment_" + round);
        yield return Frames(30);
        yield return Shot(key + "_fusion_moment_" + round + "b");
    }
}
#endif
