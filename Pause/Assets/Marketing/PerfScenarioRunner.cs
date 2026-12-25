#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

// PERF SCENARIOS (the measured half of a performance check; PerfSoak.Run starts it when PS_SCENARIO is set). Where PerfSoakRunner
// flies a run and watches what GROWS, this flies named situations and reports each one's FRAME DISTRIBUTION: median, p95, p99 and
// worst PlayerLoop CPU ms, managed bytes allocated per frame, collections, SetPass calls and batches, hazards on the board, an
// overdraw estimate, texture memory, and the worst frames with what was on screen. One "[PERFSCN]" line per phase.
//
//   PS_SCENARIO  comma list of: dust | crowds | worlds | chests | pauses
//   PS_WORLDS    worlds the "worlds" scenario flies (default "0,5,6,7": Space, Storm, Desert, Spire)
//   PS_SHIP      ship id (default 2)        PS_LOOP   loops already flown (default 2: the late run a fused squad belongs to)
//   PS_BOSS_HP   boss health multiplier (default 3: the fight lasts long enough to show every attack)
//   PS_CROWD     seconds of the crowd phase (default 25)
//   PS_RENDER=1  draw every camera into a phone-shaped texture each frame (a batch editor draws nothing otherwise)
//
// THE SQUAD is the heaviest a run can fly: six Legendary fusions, each with three of Twin / Echo / Arc / Split at L7.
// Editor numbers are NOT phone numbers: read them as ratios between phases and between commits.
// Editor only; nothing here reaches a player build.
public class PerfScenarioRunner : MonoBehaviour
{
    sealed class Bucket
    {
        public string name;
        public readonly List<float> ms = new List<float>(4096), wall = new List<float>(4096), gc = new List<float>(4096), setPass = new List<float>(4096), batches = new List<float>(4096);
        public int collections, hazMax, overdrawN;
        public long hazSum;
        public float texMax, overdrawSum, overdrawMax, seconds;
        public readonly float[] worstMs = new float[4];
        public readonly string[] worstNote = new string[4];
    }

    readonly List<Bucket> buckets = new List<Bucket>();
    readonly Dictionary<string, Bucket> byName = new Dictionary<string, Bucket>();
    readonly Dictionary<BossAttack, string> attackTags = new Dictionary<BossAttack, string>();
    MarketingAutopilot pilot;
    ProfilerRecorder gcRec, loopRec, setPassRec, batchRec;
    readonly Stopwatch wall = new Stopwatch();
    string tag, prevTag;      // the phase the current / the last frame belongs to (null: not measured)
    int skip;                 // frames left unmeasured (the runner's own sampling work)
    int lastGen0, frameNo;
    double pilotSeen;
    float pilotMs, prevPilotMs;
    readonly Camera[] cams = new Camera[8];
    RenderTexture target;
    int screenW, screenH;
    Func<bool> pilotPressed;
    bool rapid;
    string worldName = "?";

    readonly bool render = Environment.GetEnvironmentVariable("PS_RENDER") == "1";

    public void Begin() { StartCoroutine(Run()); }

    // A counter of a class another commit may not have (the runner also flies older commits for a comparison).
    static int Stat(string type, string member)
    {
        var t = typeof(DroneSquad).Assembly.GetType(type);
        var p = t != null ? t.GetProperty(member, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) : null;
        return p != null ? Convert.ToInt32(p.GetValue(null)) : -1;
    }

    static float Env(string key, float fallback)
    {
        float v;
        return float.TryParse(Environment.GetEnvironmentVariable(key), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
    }
    static string EnvS(string key, string fallback) { string s = Environment.GetEnvironmentVariable(key); return string.IsNullOrEmpty(s) ? fallback : s; }

    IEnumerator Run()
    {
        yield return null;
        DustField.OldPhysics = Environment.GetEnvironmentVariable("PS_OLDDUST") == "1";   // (dust on colliders again, for a comparison)
        DustField.MaxAlive = (int)Env("PS_MAXALIVE", DustField.DefaultMaxAlive);
        pilot = gameObject.AddComponent<MarketingAutopilot>();
        pilot.HandlePicks = true;
        pilot.PickReadSeconds = .6f;
        gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        loopRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop");
        setPassRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        batchRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
        StartCoroutine(Measure());
        int ship = (int)Env("PS_SHIP", 2f);
        foreach (string s in EnvS("PS_SCENARIO", "worlds").Split(','))
        {
            IEnumerator scenario = null;
            if (s == "worlds")
            {
                foreach (string w in EnvS("PS_WORLDS", "0,5,6,7").Split(','))
                {
                    yield return Guarded(World(ship, int.Parse(w)), "worlds:" + w);
                    Report();
                }
                continue;
            }
            if (s == "crowds")
            {
                foreach (string w in EnvS("PS_WORLDS", "0,5,6,7").Split(','))
                {
                    yield return Guarded(Crowd(ship, int.Parse(w)), "crowds:" + w);
                    Report();
                }
                continue;
            }
            if (s == "dust") scenario = Dust(ship);
            else if (s == "chests") scenario = Chests(ship);
            else if (s == "pauses") scenario = Pauses(ship);
            if (scenario == null) { Debug.LogError("[PERFSCN] unknown scenario '" + s + "'"); continue; }
            yield return Guarded(scenario, s);
            Report();
        }
        tag = null;
        pilot.Enabled = false;
        BossConfig.HealthScaleOverride = null;
        DeveloperUnlocks.SetEnabled(false);
        PlayerPrefs.Save();
        Debug.Log("[PERFSCN] finished");
        gcRec.Dispose(); loopRec.Dispose(); setPassRec.Dispose(); batchRec.Dispose();
        EditorApplication.isPlaying = false;
    }

    // A scenario that throws must not hang the batch editor: log it and go on to the next.
    IEnumerator Guarded(IEnumerator inner, string what)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(inner);
        while (stack.Count > 0)
        {
            var top = stack.Peek();
            bool more; object cur = null;
            try { more = top.MoveNext(); if (more) cur = top.Current; }
            catch (Exception e) { Debug.LogError("[PERFSCN] scenario " + what + " threw: " + e); tag = null; yield break; }
            if (!more) { stack.Pop(); continue; }
            if (cur is IEnumerator) { stack.Push((IEnumerator)cur); continue; }
            yield return cur;
        }
        tag = null;
    }

    // ---- the meter: every frame, into the phase the frame belonged to ----
    IEnumerator Measure()
    {
        wall.Restart();
        while (true)
        {
            yield return null;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            float wallMs = (float)wall.Elapsed.TotalMilliseconds;
            wall.Restart();
            frameNo++;
            // (the recorders hold the LAST finished frame: it goes to the phase that frame was in)
            float ms = loopRec.Valid ? loopRec.LastValue / 1e6f : wallMs;
            // (the pilot's own lane scan is not the game's cost: out of the frame it ran in)
            ms = Mathf.Max(0f, ms - prevPilotMs);
            prevPilotMs = pilotMs;
            pilotMs = (float)(MarketingAutopilot.SpentMs - pilotSeen);
            pilotSeen = MarketingAutopilot.SpentMs;
            long gc = gcRec.Valid ? gcRec.LastValue : 0;
            int gen0 = GC.CollectionCount(0);
            if (prevTag != null && skip <= 0)
            {
                var b = BucketFor(prevTag);
                b.ms.Add(ms); b.wall.Add(wallMs); b.gc.Add(gc); b.seconds += 1f / 60f;
                if (setPassRec.Valid) b.setPass.Add(setPassRec.LastValue);
                if (batchRec.Valid) b.batches.Add(batchRec.LastValue);
                b.collections += gen0 - lastGen0;
                int haz = ClearTarget.Hazards.Count;
                b.hazSum += haz; if (haz > b.hazMax) b.hazMax = haz;
                float tex = Texture.currentTextureMemory / 1048576f;
                if (tex > b.texMax) b.texMax = tex;
                int slot = 0;
                for (int i = 1; i < b.worstMs.Length; i++) if (b.worstMs[i] < b.worstMs[slot]) slot = i;
                if (ms > b.worstMs[slot]) { b.worstMs[slot] = ms; b.worstNote[slot] = Note(gc, haz); }
            }
            else if (skip > 0) skip--;
            lastGen0 = gen0;
            prevTag = tag;
            RenderCameras();
            if (tag != null && frameNo % 45 == 0) { Overdraw(BucketFor(tag)); skip = 2; }
        }
    }

    Bucket BucketFor(string name)
    {
        Bucket b;
        if (!byName.TryGetValue(name, out b)) { b = new Bucket { name = name }; byName[name] = b; buckets.Add(b); }
        return b;
    }

    string Note(long gc, int haz)
    {
        var enc = BossEncounter.Instance;
        var atk = enc != null && enc.Actor != null ? enc.Actor.CurrentAttack : null;
        return "T=" + Time.time.ToString("F2", CultureInfo.InvariantCulture) + " gc=" + gc + " haz=" + haz + " ts=" + Time.timeScale.ToString("F2", CultureInfo.InvariantCulture) +
               (atk != null ? " atk=" + atk.name : "") + (DronePicks.IsOpen ? " pick" + (DronePicks.IsVault ? "(vault)" : "") : "") + (DroneChestOpening.Busy ? " chestOpening" : "") +
               (Planetfall.EntryActive ? " planetfall" : "") + (WorldTransition.InProgress ? " transition" : "") + (TouchInput.IsPressed ? "" : " fingerUp");
    }

    // An upper bound on overdraw: the on-screen area of every enabled sprite, in screens. (Sprites are tight meshes or full rects of
    // mostly transparent art, so real fill is lower; the RATIO between phases is the point.)
    static readonly List<SpriteRenderer> none = new List<SpriteRenderer>();
    void Overdraw(Bucket b)
    {
        var cam = Camera.main;
        if (cam == null || !cam.orthographic) return;
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;
        var view = new Rect(cam.transform.position.x - w * .5f, cam.transform.position.y - h * .5f, w, h);
        double area = 0;
        foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.sprite == null || r.color.a <= .01f) continue;
            var bb = r.bounds;
            float x0 = Mathf.Max(view.xMin, bb.min.x), x1 = Mathf.Min(view.xMax, bb.max.x), y0 = Mathf.Max(view.yMin, bb.min.y), y1 = Mathf.Min(view.yMax, bb.max.y);
            if (x1 > x0 && y1 > y0) area += (x1 - x0) * (y1 - y0);
        }
        float screens = (float)(area / (w * h));
        b.overdrawSum += screens; b.overdrawN++; if (screens > b.overdrawMax) b.overdrawMax = screens;
    }

    void RenderCameras()
    {
        int n = Camera.GetAllCameras(cams);
        if (screenW > 0) for (int i = 0; i < n; i++) if (cams[i] != null) cams[i].aspect = screenW / (float)screenH;
        if (!render) return;
        if (target == null) target = new RenderTexture(540, 1260, 24) { name = "~PerfScenarioTarget", hideFlags = HideFlags.HideAndDontSave };
        for (int i = 0; i < n; i++)
        {
            var cam = cams[i];
            if (cam == null || !cam.isActiveAndEnabled) continue;
            var was = cam.targetTexture;
            cam.targetTexture = target;
            cam.Render();
            cam.targetTexture = was;
        }
    }

    static float Pct(List<float> v, float p)
    {
        if (v.Count == 0) return 0f;
        int i = Mathf.Clamp(Mathf.CeilToInt(p * v.Count) - 1, 0, v.Count - 1);
        return v[i];
    }

    void Report()
    {
        foreach (var b in buckets)
        {
            if (b.ms.Count < 5) continue;
            b.ms.Sort(); b.wall.Sort(); b.gc.Sort(); b.setPass.Sort(); b.batches.Sort();
            double gcTotal = 0; foreach (float g in b.gc) gcTotal += g;
            var sb = new StringBuilder();
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "[PERFSCN] phase={0} | frames={1} | cpuMs med={2:F2} p95={3:F2} p99={4:F2} max={5:F2} | wallMs med={6:F2} p99={7:F2} | gcB/f med={8:F0} p95={9:F0} max={10:F0} mean={11:F0} collections={12} | setPass med={13:F0} max={14:F0} | batches med={15:F0} max={16:F0} | hazards avg={17:F0} max={18} | overdrawScreens avg={19:F2} max={20:F2} | texMB={21:F0}",
                b.name, b.ms.Count, Pct(b.ms, .5f), Pct(b.ms, .95f), Pct(b.ms, .99f), b.ms[b.ms.Count - 1], Pct(b.wall, .5f), Pct(b.wall, .99f),
                Pct(b.gc, .5f), Pct(b.gc, .95f), b.gc[b.gc.Count - 1], gcTotal / b.gc.Count, b.collections,
                Pct(b.setPass, .5f), b.setPass.Count > 0 ? b.setPass[b.setPass.Count - 1] : 0f, Pct(b.batches, .5f), b.batches.Count > 0 ? b.batches[b.batches.Count - 1] : 0f,
                b.hazSum / (float)b.ms.Count, b.hazMax, b.overdrawN > 0 ? b.overdrawSum / b.overdrawN : 0f, b.overdrawMax, b.texMax);
            Debug.Log(sb.ToString());
            for (int i = 0; i < b.worstMs.Length; i++)
                if (b.worstNote[i] != null) Debug.Log("[PERFSCN] worst phase=" + b.name + " ms=" + b.worstMs[i].ToString("F2", CultureInfo.InvariantCulture) + " " + b.worstNote[i]);
        }
        buckets.Clear(); byName.Clear();
    }

    // ---- the pieces scenarios are made of ----

    IEnumerator Load(int ship, int world)
    {
        tag = null;
        worldName = WorldManager.Worlds[world].displayName;
        Debug.Log("[PERFSCN] === load " + shopingShips.NameFor(ship) + " / " + worldName);
        pilot.Enabled = false;
        rapid = false;
        BossConfig.HealthScaleOverride = null;
        BossEncounter.ResetRun();
        BossEncounter.ForgetDone();
        RunLoop.Reset();
        Time.timeScale = 1f;
        DeveloperUnlocks.SetEnabled(true);
        DeveloperUnlocks.SelectWorld(world);
        BossDev.SetRushMode(BossDev.RushOff);
        PlayerPrefs.SetInt(ShipId.SelectedKey, ship);
        string scr = EnvS("PS_SCREEN", "1080x2400");
        var wh = scr.Split('x');
        screenW = int.Parse(wh[0]); screenH = int.Parse(wh[1]);
        ScreenInfo.Override(screenW, screenH, new Rect(0, 0, screenW, screenH - 90), null, 420f, false);
        SceneManager.LoadScene("gameS1");
        yield return null;
        yield return null;
        pilot.Enabled = true;
        pilotPressed = TouchInput.PressedOverride;
        TouchInput.PressedOverride = () => rapid ? (Time.frameCount / 5) % 2 == 0 : pilotPressed();
        Time.captureFramerate = 60;
    }

    static bool Held { get { return DronePicks.HoldsWorld || DronePicks.WaitingForPress; } }

    // 'seconds' of flight in phase 'name' (dyn: the tag frame by frame). A held world does not count; 'realCap' real seconds end it anyway.
    IEnumerator Phase(string name, float seconds, Func<string> dyn = null, Func<bool> done = null, float realCap = 240f)
    {
        float t = 0f, real0 = Time.realtimeSinceStartup;
        while (t < seconds && (done == null || !done()))
        {
            tag = dyn != null ? dyn() : name;
            yield return null;
            if (!Held) t += 1f / 60f;
            if (Time.realtimeSinceStartup - real0 > realCap) { Debug.LogWarning("[PERFSCN] phase " + name + " hit its real-time cap at t=" + t.ToString("F1")); break; }
        }
        tag = null;
    }

    static readonly DroneType[] Fusions = { DroneType.ScrapyardSwarm, DroneType.BullseyeBarrage, DroneType.MoltenChakram, DroneType.TempestCutter, DroneType.HailstormSwarm, DroneType.Sunpiercer };
    static readonly DroneType[] Lashing = { DroneType.Corona, DroneType.OrbitBlade, DroneType.TeslaCoil, DroneType.MineLayer, DroneType.ArcWelder, DroneType.PrismRing };
    static readonly DroneType[] Modules = { DroneType.Twin, DroneType.Echo, DroneType.Arc, DroneType.Split };

    // Six Legendary fusions, three of the four shot modules on each at L7 (every module is on four or five drones).
    public static string SetupSquad()
    {
        DroneSquad.BeginRun(DroneSquad.LimitStartingSlots);
        DroneBuild.BeginRun();
        DroneSquad.SetSlots(DroneSquad.Capacity);
        var sb = new StringBuilder("squad:");
        bool lash = Environment.GetEnvironmentVariable("PS_DRONES") == "lash";
        for (int i = 0; i < DroneSquad.Slots; i++)
        {
            // (PS_DRONES=lash: six close-range drones instead, every one of which lashes at a boss)
            bool typed = DroneBuild.SetType(i, lash ? Lashing[i % Lashing.Length] : Fusions[i % Fusions.Length], lash ? DroneTypes.MaxLevel : 1);
            int mods = 0;
            for (int k = 0; k < DroneBuild.Sockets; k++) if (DroneBuild.AddModule(i, Modules[(i + k) % Modules.Length], DroneTypes.MaxLevel)) mods++;
            sb.Append(' ').Append(i).Append('=').Append(typed ? DroneTypes.Name(DroneBuild.TypeOf(i)) : "REFUSED").Append('+').Append(mods).Append(DroneSquad.IsActive(i) ? "" : "(dormant)");
        }
        var battery = FloatieBattery.Current;
        if (battery != null) { battery.Refresh(); for (int i = 0; i < DroneSquad.Slots; i++) battery.NotifyUpgrade(i); }
        return sb.ToString();
    }

    string PostBossTag()
    {
        if (DroneChestOpening.Busy || DronePicks.IsOpen) return "vault:" + worldName;
        if (Planetfall.EntryActive) return "planetfall:" + worldName;
        if (PortalArrival.Active) return "portalArrival:" + worldName;
        if (Liftoff.HoldsShip) return "liftoffRise:" + worldName;
        if (Liftoff.InFlight) return "liftoffInterlude:" + worldName;
        if (OrbitSling.Active) return "orbitSling:" + worldName;
        if (BossEncounter.Instance != null && BossEncounter.SpeedLocked) return "bossDeath:" + worldName;
        if (WorldManager.Instance != null && WorldManager.Instance.PortalIsOpen) return "gatewayOpen:" + worldName;
        if (WorldTransition.InProgress) return "transition:" + worldName;
        return "afterBoss:" + worldName;
    }

    string BossTag()
    {
        if (BossEncounter.ScriptedEntrance) return "bossIntro:" + worldName;
        if (DroneChestOpening.Busy || DronePicks.IsOpen) return "vault:" + worldName;
        var enc = BossEncounter.Instance;
        if (enc != null && enc.HpLeft <= 0f) return "bossDeath:" + worldName;
        var atk = enc != null && enc.Actor != null ? enc.Actor.CurrentAttack : null;
        if (atk == null) return "boss:" + worldName;
        string s;
        if (!attackTags.TryGetValue(atk, out s)) attackTags[atk] = s = "bossAtk:" + worldName + ":" + atk.name;
        return s;
    }

    // (1) the crowd: the board kept at PS_HAZARDS bodies for PS_CROWD seconds, in a world of its own run (the dust a crowd pours
    // stays on the board, so the boss is measured in a run that did not have one forced on it)
    IEnumerator Crowd(int ship, int world)
    {
        yield return Load(ship, world);
        yield return Phase("calm", 10f);
        Debug.Log("[PERFSCN] " + SetupSquad());
        int loops = (int)Env("PS_LOOP", 2f);
        for (int i = 0; i < loops; i++) RunLoop.Advance();
        yield return Phase("settle", 3f);
        Census("before crowd " + worldName);
        crowdWorld = world; crowdTarget = (int)Env("PS_HAZARDS", 40f);
        yield return Phase("crowd:" + worldName, Env("PS_CROWD", 15f));
        crowdTarget = 0;
        Census("after crowd " + worldName);
    }

    // The killing hit's slow motion as the player gets it: real seconds, frames and the biggest jump of the time scale.
    IEnumerator SlowMoWatch()
    {
        while (!BossSlowMo.Running) yield return null;
        float from = Time.unscaledTime - Time.unscaledDeltaTime, before = 1f, jump = 0f;
        int frames = 0;
        while (BossSlowMo.Running) { frames++; jump = Mathf.Max(jump, Mathf.Abs(Time.timeScale - before)); before = Time.timeScale; yield return null; }
        float seconds = Time.unscaledTime - from;
        jump = Mathf.Max(jump, Mathf.Abs(Time.timeScale - before));
        Debug.Log("[PERFSCN] slow motion: " + seconds.ToString("F2") + " s over " + frames + " frames, " + FindObjectsByType<moveBackGround>(FindObjectsSortMode.None).Length +
                  " walls, biggest step " + jump.ToString("F2") + ", ends at " + Time.timeScale.ToString("F2") + ", draining " + UpgradeQueue.Draining);
    }

    // (2) the boss, (4) its death, the vault, the gateway and the next world's entry
    IEnumerator World(int ship, int world)
    {
        yield return Load(ship, world);
        yield return Phase("calm", 10f);
        Debug.Log("[PERFSCN] " + SetupSquad());
        int loops = (int)Env("PS_LOOP", 2f);
        for (int i = 0; i < loops; i++) RunLoop.Advance();
        yield return Phase("settle", 3f);
        yield return Phase("flight:" + worldName, 15f);
        Census("before boss " + worldName);
        BossConfig.HealthScaleOverride = BossConfig.HealthScale(world) * Env("PS_BOSS_HP", 3f);
        bool started = BossDev.TriggerNow();
        Debug.Log("[PERFSCN] boss trigger " + worldName + ": " + started);
        if (!started) yield break;
        float fight0 = Time.time;
        int lashes0 = RosterAttacks.Reaches;
        StartCoroutine(SlowMoWatch());
        yield return Phase("boss", 180f, BossTag, () => !BossEncounter.Running, 420f);
        Debug.Log("[PERFSCN] boss " + worldName + " ended after " + (Time.time - fight0).ToString("F1") + " s (running " + BossEncounter.Running + "), " + (RosterAttacks.Reaches - lashes0) + " lashes at it");
        BossConfig.HealthScaleOverride = null;
        // on to the next world: until it has been flown for 6 s
        float settled = 0f;
        int from = WorldManager.CurrentIndex;
        // the pilot flies into the gateway (the planet's landing zone, or the portal), as a player does
        pilot.AimWorld = () =>
        {
            if (Planetfall.Live != null && !Planetfall.EntryActive && !Planetfall.HoldsShip) return (Vector2)Planetfall.Live.transform.position;
            if (Portal.Live != null) return (Vector2)Portal.Live.transform.position;
            return null;
        };
        yield return Phase("afterBoss", 150f, PostBossTag, () =>
        {
            bool there = WorldManager.CurrentIndex != from && !WorldEntry.Active && !WorldTransition.InProgress && !Liftoff.HoldsShip && !Liftoff.InFlight && !Held;
            settled = there ? settled + 1f / 60f : 0f;
            return settled > 6f;
        }, 420f);
        pilot.AimWorld = null;
        Census("next world after " + worldName);
        Debug.Log("[PERFSCN] after " + worldName + ": now in " + WorldManager.Worlds[WorldManager.CurrentIndex].displayName + " (space leg " + WorldManager.InSpaceLeg + ")");
        yield return Phase("nextWorldFirst10s:" + worldName, 10f);
    }

    // THE CROWD: the board is kept at 'crowdTarget' hazards (the squad clears a natural board as fast as it spawns, so the natural
    // flight phase before it shows the squad idle and this one shows it working): the world's own enemies, dropped in above the view.
    int crowdWorld, crowdTarget, crowdN;

    // KILLS (what the dust is poured for): every payment of a kill, the bodies paid, and a body paid twice or already dead.
    int crowdSpawned, awards, awardsTwice, awardsDead;
    readonly HashSet<int> awarded = new HashSet<int>();
    void CountAward(GameObject go)
    {
        awards++;
        // (bodies are pooled: the mark is one LIFE's -- the pool strips it off with the other extras on release)
        awarded.Add(go.GetInstanceID());
        if (go.TryGetComponent(out AwardMark _)) awardsTwice++; else go.AddComponent<AwardMark>();
        if (ShipAttackHits.AlreadyHit(go)) awardsDead++;
    }
    void Kills(string what)
    {
        Debug.Log("[PERFSCN] kills " + what + ": spawned=" + crowdSpawned + " awards=" + awards + " distinct=" + awarded.Count + " twice=" + awardsTwice + " alreadyDead=" + awardsDead +
                  " clusters=" + Stat("DustDrops", "Clusters") + " hazardClusters=" + Stat("DustDrops", "HazardClusters") + " piecesDropped=" + Stat("DustDrops", "PiecesDropped") +
                  " pointsDropped=" + Stat("DustDrops", "PointsDropped") + " alive=" + (Object.FindObjectsByType<DustPourPiece>(FindObjectsSortMode.None).Length) + " held=" + DustDrops.HeldPieces);
    }
    static readonly EnemyRole[] CrowdRoles = { EnemyRole.Rock, EnemyRole.Fighter, EnemyRole.Chaser, EnemyRole.Fighter, EnemyRole.Big, EnemyRole.Rock, EnemyRole.Alien };
    void Update()
    {
        if (crowdTarget <= 0 || Held || Time.timeScale <= 0f || !TouchInput.IsPressed) return;
        for (int k = 0; k < 2 && ClearTarget.Hazards.Count < crowdTarget; k++)
        {
            var def = EnemyRoster.One(crowdWorld, CrowdRoles[crowdN++ % CrowdRoles.Length]);
            if (def == null) continue;
            float half = Mathf.Max(1f, AtomWander.LaneHalfWidth - .4f);
            float x = Mathf.Sin(crowdN * 2.399f) * half;
            var go = EnemyFactory.Create(def, new Vector3(x, CameraFit.ViewTop + .6f + (crowdN % 5) * .5f, 0f), Quaternion.identity);
            if (go != null) { ClearTarget.Ensure(go); crowdSpawned++; }
        }
    }

    // What is alive, at a phase boundary: a phase that leaves more behind than it found is a leak of work per frame.
    void Census(string what)
    {
        int sr = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Length;
        int srAll = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        int lr = Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Length;
        int ps = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length;
        int mb = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Length;
        int col = Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None).Length;
        int tr = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length;
        Debug.Log("[PERFSCN] census " + what + " T=" + Time.time.ToString("F1", CultureInfo.InvariantCulture) + ": activeTransforms=" + tr + " behaviours=" + mb + " spritesOn=" + sr + " spritesAll=" + srAll +
                  " lines=" + lr + " particles=" + ps + " colliders=" + col + " hazards=" + ClearTarget.Hazards.Count + " live=" + ClearTarget.Live.Count + " dustLingering=" + DustPourPiece.LingeringCount + " dustPieces=" + Object.FindObjectsByType<DustPourPiece>(FindObjectsSortMode.None).Length + " dustField=" + DustField.Count + " dustJoins=" + DustField.Joins +
                  " heapMB=" + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576f).ToString("F1", CultureInfo.InvariantCulture) + " texMB=" + (Texture.currentTextureMemory / 1048576f).ToString("F0", CultureInfo.InvariantCulture));
        skip = 3;
    }

    static Vector3 ShipAt()
    {
        var mp = Object.FindFirstObjectByType<movePlayer>();
        return mp != null ? mp.transform.position : new Vector3(0f, -2.5f, 0f);
    }

    static bool BoxBusy { get { return DroneChestPickup.Alive > 0 || DroneChestOpening.Busy || DronePicks.IsOpen || DronePicks.AwaitingResume || DronePicks.PendingCount > 0; } }

    // The short one a fix is proved on: Space, the squad, the board kept at 40 hazards for PS_CROWD seconds (the dust it pours stays).
    IEnumerator Dust(int ship)
    {
        yield return Load(ship, 0);
        yield return Phase("calm", 10f);
        Debug.Log("[PERFSCN] " + SetupSquad());
        RunLoop.Advance(); RunLoop.Advance();
        yield return Phase("settle", 3f);
        crowdWorld = 0; crowdTarget = (int)Env("PS_HAZARDS", 40f);
        float secs = Env("PS_CROWD", 20f);
        crowdSpawned = awards = awardsTwice = awardsDead = 0; awarded.Clear();
        collisionDetection.AwardProbe = CountAward;
        yield return Phase("dustCrowd", secs);
        Census("after dust crowd");
        Kills("after dust crowd");
        yield return Phase("dustCrowd2", secs);
        crowdTarget = 0;
        Census("after dust crowd 2");
        Kills("after dust crowd 2");
        collisionDetection.AwardProbe = null;
    }

    // (3) an elite chest caught and opened (x3), and a boss vault of the biggest tier (x2)
    IEnumerator Chests(int ship)
    {
        yield return Load(ship, 0);
        yield return Phase("calm", 10f);
        for (int i = 0; i < DroneSquad.Slots; i++) if (DroneBuild.IsTyped(i)) DroneBuild.SetLevel(i, 4);
        yield return Phase("flightBeforeChest", 6f);
        for (int k = 0; k < 3; k++)
        {
            DroneChestPickup.Spawn(PickSource.EliteChest, ShipAt() + Vector3.up * 2.5f);
            float seen = 0f;
            yield return EventPhase("eliteChest", () => { seen += 1f / 60f; return seen > 1f && !BoxBusy; }, 60f);
            yield return Phase("flightAfterChest", 2f);
        }
        for (int k = 0; k < 2; k++)
        {
            var tier = BoxTier.Legendary;
            int n = BoxGifts.Queue(PickSource.BossVault, tier);
            DroneChestOpening.Play(PickSource.BossVault, ShipAt() + Vector3.up * 3f, DroneChestPickup.VaultUnits, null, tier, false);
            Debug.Log("[PERFSCN] vault " + k + ": " + n + " items queued (tier " + tier + ")");
            float seen = 0f;
            yield return EventPhase("vault" + n + "items", () => { seen += 1f / 60f; return seen > 1f && !BoxBusy; }, 90f);
            yield return Phase("flightAfterVault", 2f);
        }
    }

    // Every frame counts (a held world is the thing being measured), until 'done' or 'cap' simulated seconds.
    IEnumerator EventPhase(string name, Func<bool> done, float cap)
    {
        float t = 0f, real0 = Time.realtimeSinceStartup;
        while (t < cap && !done())
        {
            tag = name;
            yield return null;
            t += 1f / 60f;
            if (Time.realtimeSinceStartup - real0 > 240f) { Debug.LogWarning("[PERFSCN] event " + name + " hit its real-time cap"); break; }
        }
        Debug.Log("[PERFSCN] event " + name + " took " + t.ToString("F2") + " s");
        tag = null;
    }

    // (6) paid blinks onto enemies (the Pause Line cuts what is between), then the finger tapping up and down every 5 frames
    IEnumerator Pauses(int ship)
    {
        yield return Load(ship, 0);
        yield return Phase("calm", 10f);
        Debug.Log("[PERFSCN] " + SetupSquad());
        RunLoop.Advance(); RunLoop.Advance();
        yield return Phase("settle", 3f);
        yield return Phase("flightBaseline", 10f);
        Census("before pauses");
        pilot.HoldSeconds = .5f;
        int lines0 = Stat("PauseLine", "Lines"), cuts0 = Stat("PauseLine", "Cuts"), perfect0 = Stat("PerfectPause", "Count");
        for (int i = 0; i < 12; i++) pilot.QueueMove(MarketingAutopilot.Move.OntoEnemy);
        yield return EventPhase("pauseBlinkLine", () => { score.pauseCounter = Mathf.Max(score.pauseCounter, 5); return !pilot.PauseMovePending; }, 80f);
        Debug.Log("[PERFSCN] pause lines " + (Stat("PauseLine", "Lines") - lines0) + ", cuts " + (Stat("PauseLine", "Cuts") - cuts0) + ", perfect pauses " + (Stat("PerfectPause", "Count") - perfect0));
        pilot.CancelPending();
        Census("after pause blinks");
        yield return Phase("flightBetween", 10f);
        perfect0 = Stat("PerfectPause", "Count"); lines0 = Stat("PauseLine", "Lines");
        rapid = true;
        yield return EventPhase("rapidPauseResume", () => { score.pauseCounter = Mathf.Max(score.pauseCounter, 5); return false; }, 20f);
        rapid = false;
        Debug.Log("[PERFSCN] rapid: perfect pauses " + (Stat("PerfectPause", "Count") - perfect0) + ", lines " + (Stat("PauseLine", "Lines") - lines0));
        Census("after rapid");
        yield return Phase("flightAfterRapid", 20f);
        Census("20 s later");
    }
}
// Editor only: this life of a body has been paid for (PerfScenarioRunner's kill count).
public sealed class AwardMark : MonoBehaviour { }
#endif
