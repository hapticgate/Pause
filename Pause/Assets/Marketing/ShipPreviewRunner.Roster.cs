#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

// The roster half of the preview capture (docs/preview-videos.md): the v3 DRONES (L1 and max, firing and idle), MODULES (on a drone's
// shot), EVOLUTIONS (E1 and E3) and FUSIONS (the legendary attack), each flown by the drone's OWN ship on the real Space level with a
// few parked enemies as targets. Same isolated profile, same camera, same ffmpeg piping as the ship clips; selected with
//   SHIPPREVIEW_ROSTER=drones,modules,evolutions,fusions,baseline (SHIPPREVIEW_SKIP_EXISTING=1 resumes)   (categories)   SHIPPREVIEW_ONLY=<clip names, comma separated>
// A drone with no signature ship (Prism Ring, Arc Welder: found only) flies on Neon Comet. Output names: <category>/<clip>.master.mp4
// plus <category>/<clip>.json (what flew), the encode step makes the GIFs / MP4s and checks every clip against its ship's baseline.
public partial class ShipPreviewRunner
{
    public const float RosterSeconds = 3.5f, IdleSeconds = 2.0f, RosterPreRoll = 3.0f, RosterZoom = 2.0f, WeaveUnits = .9f;
    const int GroupReload = 8;   // clips of one ship that share one scene load

    class RClip
    {
        public string name, category, display;
        public int ship;
        public float seconds = RosterSeconds;
        public bool targets = true, weave = true, pauses, rear;
        public float weaveAmp = WeaveUnits;
        public int slots = 1;
        public Action setup;
        public string what;
    }

    float fingerX;
    bool fingerUp;   // the finger lifted: the game's PAUSE (the pause attacks fire)
    static readonly HashSet<string> PauseTypes = new HashSet<string> { "Fortress", "BulwarkHive", "SiegeBastion", "RampartBall", "GrimBulwark", "CrystalCitadel" };
    static readonly HashSet<string> RearTypes = new HashSet<string> { "FlakCurtain", "ShredderScreen", "ShrapnelWall", "Stormwall", "Sweeper" };
    int dummyKills;
    int loadedShip = -1, loadedClips;
    static readonly PropertyInfo starterLit = typeof(DroneSquad).GetProperty("StarterLit");

    static int ShipOfKey(string key)
    {
        if (!string.IsNullOrEmpty(key)) foreach (int id in ShipId.All) if (ShipId.KeyOf(id) == key) return id;
        return ShipId.Starter;
    }

    static string TypeKey(DroneType t) { return t.ToString().ToLowerInvariant(); }

    // the ship whose signature drone this is (an evolution: its drone's; a fusion: its first evolution's; a module: the first evolution it feeds)
    static int ShipFor(DroneType t)
    {
        var row = DroneTypes.Row(t);
        if (!string.IsNullOrEmpty(row.ship)) return ShipOfKey(row.ship);
        if (row.cls == DroneClass.Evolution || row.cls == DroneClass.Fusion) return ShipFor(row.a);
        if (DroneTypes.IsModule(t)) foreach (var e in DroneTypes.Evolutions) if (e.b == t) return ShipFor(e.a);
        return ShipId.Starter;
    }

    static DroneType HostDroneFor(DroneType module)
    {
        foreach (var e in DroneTypes.Evolutions) if (e.b == module) return e.a;
        return DroneType.Gunner;
    }

    static void Slot(int slot, DroneType t, int level)
    {
        bool ok = DroneBuild.SetType(slot, t, level);
        Debug.Log("[SHIPPREVIEW] set " + t + " L" + level + " slot " + slot + " ok " + ok + " -> " + DroneBuild.Label(slot));
        if (!ok) throw new InvalidOperationException("could not put " + t + " on slot " + slot);
    }

    // A module on drone `slot` (its socket).
    static void Mod(int slot, DroneType m, int level)
    {
        bool ok = DroneBuild.AddModule(slot, m, level);
        Debug.Log("[SHIPPREVIEW] module " + m + " L" + level + " on slot " + slot + " ok " + ok);
        if (!ok) throw new InvalidOperationException("could not put module " + m + " on slot " + slot);
    }

    static List<RClip> RosterClips(HashSet<string> cats, HashSet<string> only)
    {
        var list = new List<RClip>();
        Action<RClip> add = c => { if (only == null || only.Contains(c.name)) list.Add(c); };
        if (cats.Contains("drones"))
            foreach (var t in DroneTypes.Pool)
            {
                if (DroneTypes.ClassOf(t) != DroneClass.Form) continue;
                foreach (int lv in new[] { 1, DroneTypes.MaxLevel })
                    foreach (bool idle in new[] { false, true })
                    {
                        var type = t; int level = lv;
                        string stem = "form-" + TypeKey(type) + "-l" + level;
                        add(new RClip
                        {
                            name = idle ? stem + "-idle" : stem, category = idle ? "drones-idle" : "drones", ship = ShipFor(type), display = DroneTypes.Name(type) + " L" + level + (idle ? " (idle)" : ""),
                            seconds = idle ? IdleSeconds : RosterSeconds, targets = !idle, weave = true, what = "drone " + type + " L" + level,
                            setup = () => Slot(0, type, level),
                        });
                    }
            }
        if (cats.Contains("modules"))
            foreach (var t in DroneTypes.Pool)
            {
                if (!DroneTypes.IsModule(t)) continue;
                var module = t; var host = HostDroneFor(module);
                add(new RClip
                {
                    name = "module-" + TypeKey(module), category = "modules", ship = ShipFor(module), display = DroneTypes.Name(module) + " (on " + DroneTypes.Name(host) + ")",
                    slots = 1, what = "module " + module + " L4 on " + host + " L4",
                    setup = () => { Slot(0, host, 4); Mod(0, module, 4); },
                });
            }
        if (cats.Contains("evolutions"))
            foreach (var c in DroneTypes.Evolutions)
                foreach (int e in new[] { 1, DroneTypes.EvoMaxLevel })
                {
                    var combo = c; int evo = e;
                    add(new RClip
                    {
                        name = "fusion-" + TypeKey(combo.type) + (evo > 1 ? "-e3" : ""), category = "evolutions", ship = ShipFor(combo.type),
                        display = DroneTypes.Name(combo.type) + " E" + evo, slots = 1, what = "evolution " + combo.type + " E" + evo + " (" + combo.a + " L7 + " + combo.b + " L7)",
                        setup = () =>
                        {
                            Slot(0, combo.a, DroneTypes.MaxLevel); Mod(0, combo.b, DroneTypes.MaxLevel);
                            int cs, ms;
                            if (!DroneBuild.Fuse(combo, out cs, out ms)) throw new InvalidOperationException("evolution " + combo.type + " did not fuse");
                            if (evo > 1 && !DroneBuild.SetLevel(cs, evo)) throw new InvalidOperationException("evolution level " + evo + " refused");
                            Debug.Log("[SHIPPREVIEW] evolved slot " + cs + " -> " + DroneBuild.Label(cs));
                        },
                    });
                }
        if (cats.Contains("fusions"))
            foreach (var c in DroneTypes.Fusions)
            {
                var combo = c;
                add(new RClip
                {
                    name = "fusion-" + TypeKey(combo.type), category = "fusions", ship = ShipFor(combo.type), display = DroneTypes.Name(combo.type),
                    what = "fusion " + combo.type + " (" + combo.a + " + " + combo.b + ")",
                    setup = () => Slot(0, combo.type, 1),
                });
            }
        foreach (var c in list)
        {
            string t = c.what.Split(' ')[1];
            c.pauses = PauseTypes.Contains(t) || c.name == "module-pausecell";
            c.rear = RearTypes.Contains(t);
            if (t == "MineLayer") c.weaveAmp = 1.6f;
        }
        // the no-drone reference of every hull the clips above fly on (the encode step diffs each clip against it)
        if (cats.Contains("baseline"))
        {
            var ships = new SortedDictionary<int, bool>();
            foreach (var c in list) ships[c.ship] = true;
            foreach (int id in ships.Keys)
                list.Add(new RClip { name = "base-" + ShipId.KeyOf(id).ToLowerInvariant(), category = "_baseline", ship = id, display = "baseline", what = "no drone", setup = () => { } });
        }
        list.Sort((a, b) =>
        {
            if (a.ship != b.ship) return a.ship.CompareTo(b.ship);
            int ra = a.category == "_baseline" ? 0 : 1, rb = b.category == "_baseline" ? 0 : 1;   // the baseline first
            return ra != rb ? ra.CompareTo(rb) : string.CompareOrdinal(a.name, b.name);
        });
        return list;
    }

    // ---- the job ----
    IEnumerator RosterJobs(string cats, bool skip, List<string> requested, Action<int> addFailure)
    {
        var set = new HashSet<string>(cats.Split(',', StringSplitOptions.RemoveEmptyEntries));
        HashSet<string> only = null;
        string onlyEnv = Environment.GetEnvironmentVariable("SHIPPREVIEW_ONLY");
        if (!string.IsNullOrWhiteSpace(onlyEnv)) { only = new HashSet<string>(); foreach (var n in onlyEnv.Split(',')) only.Add(n.Trim()); }
        var clips = RosterClips(set, only);
        Debug.Log("[SHIPPREVIEW] roster jobs: " + clips.Count);
        var manifest = new System.Text.StringBuilder();
        foreach (var clip in clips)
        {
            string dir = Path.Combine(outDir, clip.category);
            Directory.CreateDirectory(dir);
            string master = Path.Combine(dir, clip.name + ".master.mp4");
            if (skip && ValidMaster(master, clip.seconds)) { Debug.Log("[SHIPPREVIEW] skip (valid master) " + clip.name); requested.Add(clip.category + "/" + clip.name); continue; }
            if (File.Exists(master)) File.Delete(master);
            clipOk = false;
            var it = OneRosterClip(clip, master, manifest);
            while (true)
            {
                object cur;
                try { if (!it.MoveNext()) break; cur = it.Current; }
                catch (Exception e) { Debug.LogError("[SHIPPREVIEW] " + clip.name + " failed: " + e); clipOk = false; AbortFfmpeg(); loadedShip = -1; break; }
                yield return cur;
            }
            Debug.Log("[SHIPPREVIEW] clip " + clip.name + " ok=" + clipOk);
            if (clipOk) requested.Add(clip.category + "/" + clip.name); else addFailure(1);
        }
        File.WriteAllText(Path.Combine(outDir, "roster-" + DateTime.Now.ToString("HHmmss") + ".jsonl"), manifest.ToString());
    }

    // loads the level for a ship (or reuses the scene of the clip before it)
    IEnumerator PrepareShip(int id)
    {
        Time.captureFramerate = 0;
        if (loadedShip == id && loadedClips < GroupReload) { loadedClips++; yield break; }
        upkeep = false; sweep = false; lockHearts = true;
        BossEncounter.ResetRun();
        BossEncounter.ForgetDone();
        Time.timeScale = 1f;
        DeveloperUnlocks.SetEnabled(false);
        foreach (int sid in ShipId.All)
        {
            for (int s = 1; s < ShipSkins.PerShip; s++) PlayerPrefs.DeleteKey(ShipSkins.OwnedKey(sid, s));
            PlayerPrefs.DeleteKey(ShipSkins.EquippedKey(sid));
            PlayerPrefs.DeleteKey(ShipSkins.DeveloperEquippedKey(sid));
        }
        PlayerPrefs.SetString(ShipId.OwnedKey(id), "True");
        PlayerPrefs.SetInt(ShipId.SelectedKey, id);
        PlayerPrefs.Save();
        TouchInput.PressedOverride = () => !fingerUp;
        TouchInput.PositionOverride = Finger;
        homeY = -4f; fingerX = 0f;
        dummies.Clear(); mine.Clear();
        zoomBase = 0f; camFollow = false; hideRoots = null;
        zoom = RosterZoom;
        UnityEngine.Random.InitState(20261221);
        SceneManager.LoadScene("gameS1");
        yield return null; yield return null;
        float t = 0f;
        while ((WorldManager.Instance == null || WorldManager.CurrentIndex != 0) && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
        for (int i = 0; i < 30; i++) yield return null;
        t = 0f;
        while (WorldEntry.Active && t < 45f) { t += Time.unscaledDeltaTime; yield return null; }
        { var mc = Camera.main; if (mc != null) zoomBase = mc.orthographicSize; }
        homeY = CameraFit.ViewBottom + 3.0f;
        for (int i = 0; i < 20; i++) yield return null;
        if (spawnGoodStuff.Current != null) spawnGoodStuff.Current.enabled = false;
        DeathCombo.Enabled = false;
        var flow = GameObject.Find("~AdaptiveFlowOverlay"); if (flow != null) flow.SetActive(false);
        foreach (var p in FindObjectsByType<DroneCorePickup>(FindObjectsSortMode.None)) Destroy(p.gameObject);
        collisionDetection.lifeCounter = 0;
        upkeep = true;
        for (int i = 0; i < 60; i++) yield return null;
        ship = FindFirstObjectByType<movePlayer>();
        ctl = ShipPowerController.Instance;
        if (ship == null) throw new InvalidOperationException("no ship");
        int hull = ShipId.Of(ship.gameObject, -1);
        if (hull != id) throw new InvalidOperationException("flying hull is ship " + hull + ", wanted " + id);
        shipX = ship.transform.position.x;
        homeY = ship.transform.position.y;
        sweep = true; camFollow = true;
        hideRoots = new GameObject[HideNames.Length];
        loadedShip = id; loadedClips = 1;
        Debug.Log("[SHIPPREVIEW] ship " + id + " flying " + ship.name + " pos " + ship.transform.position);
    }

    IEnumerator OneRosterClip(RClip clip, string master, System.Text.StringBuilder manifest)
    {
        Debug.Log("[SHIPPREVIEW] === " + clip.category + "/" + clip.name + " (" + clip.what + ") on " + ShipId.KeyOf(clip.ship));
        // (driven by hand: an exception in a nested coroutine would end the whole job instead of failing this one clip)
        var prep = PrepareShip(clip.ship);
        while (true)
        {
            object cur;
            try { if (!prep.MoveNext()) break; cur = prep.Current; }
            catch (Exception) { loadedShip = -1; throw; }
            yield return cur;
        }
        Time.captureFramerate = CaptureRate;
        foreach (var d in dummies) if (d.go != null) Destroy(d.go);
        dummies.Clear();
        // the squad: exactly this clip's drones, and the run's own starter must not light a second one
        ShotAtoms.BeginRun(clip.slots);
        starterLit.GetSetMethod(true).Invoke(null, new object[] { true });
        RunLevel.ForceForTests = true;
        // the hull's own ultimate and secret power must not go off in a drone clip (its 30-60 s cooldown runs on in a reused scene)
        if (ctl != null) { ctl.Arm(9999f); if (ctl.Secret != null) ctl.Secret.SetMeter(0f); }
        defIx = 0;   // the same enemy mix in every clip of a hull (and in its baseline)
        for (int i = 0; i < 40; i++) yield return null;   // a clean frame or two after the last clip's drones
        if (clip.category != "_baseline")
        {
            for (int s = 0; s < clip.slots; s++) DroneSquad.Activate(s);
            DroneBuild.Sync();
            clip.setup();
        }
        Debug.Log("[SHIPPREVIEW] squad: slots " + DroneSquad.Slots + " active " + DroneSquad.ActiveCount + " " + DroneBuild.Label(0) + (clip.slots > 1 ? " | " + DroneBuild.Label(1) : ""));
        fingerX = 0f; fingerUp = false; dummyKills = 0;
        UnityEngine.Random.InitState(20261221 + clip.ship);
        if (clip.targets) Block(2, 3, homeY + 1.6f, 1.0f, 1.0f, .12f);
        // a REAR drone shoots behind the ship: a second block below it (not drifting off)
        if (clip.targets && clip.rear) for (int c = 0; c < 3; c++) { var d = Spawn(NextDef(), new Vector2(shipX + (c - 1) * 1.0f, homeY - 1.5f - (c % 2) * .6f), Vector2.zero, false); }
        float pre = clip.targets ? RosterPreRoll : 1.0f, clock = 0f, nextRow = 2.2f;
        string tmp = master.Replace(".master.mp4", ".master.tmp.mp4");
        // pre-roll (not recorded): the drones settle, the first hits land
        for (float c = 0f; c < pre; c += 1f / CaptureRate) { fingerUp = clip.pauses && c > 1.2f && c < 1.6f; DriveDummies(1f / CaptureRate); yield return null; }
        StartFfmpeg(tmp);
        int total = Mathf.RoundToInt(clip.seconds * CaptureRate);
        int kills0 = dummyKills;
        for (int f = 0; f < total; f++)
        {
            fingerX = clip.weave ? Mathf.Sin(clock / clip.seconds * Mathf.PI * 2f) * clip.weaveAmp : 0f;
            // the PAUSE: the finger lifts for a beat, twice in the loop
            if (ctl != null && ctl.Secret != null) ctl.Secret.SetMeter(0f);
            fingerUp = clip.pauses && ((clock > .5f && clock < .9f) || (clock > 2.1f && clock < 2.5f));
            if (clip.targets && clock >= nextRow && clock < clip.seconds - 1.2f)
            {
                nextRow = clock + 1.6f;
                for (int c = 0; c < 3; c++) { var d = Spawn(NextDef(), new Vector2(shipX + (c - 1) * 1.0f, homeY + 3.0f), new Vector2(0f, -.2f)); if (d != null) d.early = true; }
            }
            DriveDummies(1f / CaptureRate);
            yield return null;
            if (f % Every == 0) WriteFrame();
            clock += 1f / CaptureRate;
        }
        Time.captureFramerate = 0;
        bool encoded = CloseFfmpeg(ExpectedFrames(clip.seconds));
        int kills = dummyKills - kills0;
        string label = DroneBuild.Label(0) + (clip.slots > 1 ? " | " + DroneBuild.Label(1) : "");
        string line = "{\"clip\":\"" + clip.name + "\",\"category\":\"" + clip.category + "\",\"display\":\"" + clip.display.Replace("\"", "'") + "\",\"ship\":" + clip.ship +
                      ",\"shipKey\":\"" + ShipId.KeyOf(clip.ship) + "\",\"hull\":\"" + ship.name + "\",\"what\":\"" + clip.what.Replace("\"", "'") + "\",\"label\":\"" + label + "\",\"kills\":" + kills +
                      ",\"active\":" + DroneSquad.ActiveCount + ",\"seconds\":" + clip.seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "}";
        manifest.AppendLine(line);
        File.WriteAllText(master.Replace(".master.mp4", ".json"), line + "\n");
        Debug.Log("[SHIPPREVIEW] done " + line);
        foreach (var d in dummies) if (d.go != null) Destroy(d.go);
        dummies.Clear();
        if (!encoded) { File.Delete(tmp); throw new InvalidOperationException("ffmpeg output invalid"); }
        if (clip.category != "_baseline" && DroneSquad.ActiveCount < clip.slots) { File.Delete(tmp); throw new InvalidOperationException("drones not flying: " + DroneSquad.ActiveCount + "/" + clip.slots); }
        if (File.Exists(master)) File.Delete(master);
        File.Move(tmp, master);
        clipOk = true;
        RunLevel.ForceForTests = false;
        yield return null;
    }
}
#endif
