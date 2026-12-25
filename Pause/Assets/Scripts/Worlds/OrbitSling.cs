using System.Collections.Generic;
using UnityEngine;

// When everything in an orbit slingshot happens, in seconds after it begins: pure functions of that clock, so the
// tests and the still sheet read the very moments the game plays.
//
//    0.00  CAPTURE  PORTAL DANGER 10 is survived: "SLINGSHOT", the board bursts, the pressure stops. The waiting
//                   gateway's gravity takes the ship: pixel rings contract round the planet (or portal) and the
//                   ship is drawn onto an orbit round it
//    0.00  SWING    it whips round, faster and faster (angle ~ t^2), an afterimage trail in the planet's cue colour,
//                   the stars streaking and the camera humming with the speed
//    1.55  FLING    released on the tangent straight up past the top of the view, stretched by the speed; speed
//                   lines rush down the screen
//    1.80  FLASH    the white-out builds ...
//    2.05  SWITCH   ... and at full cover the sling is booked (WorldManager.SlingAdvance: the skip) and the gateway is
//                   gone. The ship is out in SPACE: the sky stays (or becomes) Space's, never the planet's surface, the
//                   ship is back at its start and the world after the skipped one comes on station from the top of the
//                   view: a gateway like any other (WorldManager.OrbitWorld) -- its planetfall's approach ("LAND ON
//                   ...") and PORTAL DANGER from the start
//    2.50  CLEAR    the flash has faded; the sling is over. The pilot flies in the new world's orbit
//    6.55  ON STATION  the planet holds there. The pilot flies into it whenever they like (the usual planetfall, its
//                   clouds switching Space's sky to the planet's and arriving there), or survives PORTAL DANGER 10
//                   again and is slung past this planet too -- as many times as they keep surviving
//   A sling INTO Space (from Storm, or Desert's orbit) has no planet to wait for: at the switch the portal ARRIVAL
//   (PortalArrival) opens at the ship's start and the ship comes out of it into Space's level (the same if the planet
//   can't be drawn).
public static class OrbitSlingTimeline
{
    public static float CaptureTo = .45f;
    public static float FlingAt = 1.55f;
    public static float FlashFrom = 1.8f, SwitchAt = 2.05f, Seconds = 2.5f;
    // Whole turns round the gateway before the release (at least; the rest lines the release up with "straight up").
    public static float MinTurns = 1f;
    // The backdrop's scroll at the release (x normal).
    public static float BackdropBoost = 5f;
    public static float ShakeMax = .07f;

    public static float Ramp(float t, float a, float b)
    {
        if (b <= a) return t >= b ? 1f : 0f;
        float x = Mathf.Clamp01((t - a) / (b - a));
        return x * x * (3f - 2f * x);
    }

    // 0..1 of the orbit's sweep: accelerating (the swing's angular speed climbs linearly to the release).
    public static float Sweep01(float t)
    {
        float u = Mathf.Clamp01(t / Mathf.Max(.01f, FlingAt));
        return u * u;
    }

    // The ship's distance from the gateway: from where it was caught to the orbit.
    public static float Capture01(float t) { return Ramp(t, 0f, CaptureTo); }

    // Seconds since the release (0 before it).
    public static float SinceRelease(float t) { return Mathf.Max(0f, t - FlingAt); }

    // Full white over the switch, eased in and out.
    public static float Flash(float t)
    {
        if (t < SwitchAt) return Ramp(t, FlashFrom, SwitchAt);
        return 1f - Ramp(t, SwitchAt + .05f, Seconds);
    }

    // The rings' pull: on through the capture and swing, gone by the release.
    public static float RingAlpha(float t) { return Ramp(t, 0f, .2f) * (1f - Ramp(t, FlingAt - .3f, FlingAt)); }

    // Speed lines: the end of the swing and the fling.
    public static float LinesAlpha(float t) { return Ramp(t, FlingAt - .5f, FlingAt) * (1f - Ramp(t, SwitchAt, SwitchAt + .2f)); }

    public static float Boost(float t)
    {
        if (t >= SwitchAt) return 1f;
        return 1f + (BackdropBoost - 1f) * Ramp(t, .2f, FlingAt);
    }

    public static float Shake(float t)
    {
        if (t >= SwitchAt) return 0f;
        return ShakeMax * Ramp(t, .3f, FlingAt) * (1f - .5f * Ramp(t, FlingAt, SwitchAt));
    }

    // The ship's stretch along its flight (1 = none).
    public static float Stretch(float t) { return 1f + .25f * Ramp(t, .6f, FlingAt) + .45f * Ramp(t, FlingAt, FlingAt + .2f); }
}

// The ORBIT SLINGSHOT (PlanetSkip has the rules; WorldManager.SlingAdvance the world change): the waiting gateway's
// planet swings the ship round itself and flings it out into Space, into the orbit of the world after it, whose
// planetfall then takes it down.
//
// Built at runtime from procedural pixel sprites (point-filtered: rings, a pixel square, a streak, the white
// quad) plus the portal arrival's own vortex for the far side (PortalArrival) -- no new art. Like every transition
// it runs on the world's clock (WorldManager.Flying: a lifted finger freezes it) and, until the switch:
//   - the ship is held and shielded (movePlayer, collisionDetection), a press is free (score, PauseSlam),
//     nothing spawns (enmiesOnBoard, spawnGoodStuff, the boulders and the asteroid field)
//   - the weapon charge is frozen (WorldTransition.InProgress)
//   - the gateway can no longer be entered (its collider is off; Advance refuses while a sling is on)
// Every renderer is built when it begins and reused; a frame allocates nothing.
public class OrbitSling : MonoBehaviour
{
    public enum Stage { Swing, Arrive, Done }

    public static OrbitSling Live { get; private set; }

    // The swing is on: from the capture to the switch (the arrival after it is PortalArrival's).
    public static bool Active { get { return Live != null && Live.state == Stage.Swing; } }

    // ---- hooks for shared code (as Planetfall's) ----
    public static bool HoldsShip { get { return Active; } }
    public static bool ShieldsShip { get { return Active; } }
    public static bool SuspendsSpawning { get { return Active; } }
    public static bool FreePress { get { return Active; } }

    // WorldManager.Tick, with the gateway open: PORTAL DANGER 10 has just been survived.
    public static bool Due
    {
        get
        {
            if (!PlanetSkip.Enabled || Live != null || buttonClicks.playerDied) return false;
            if (!PortalPressure.Active || PortalPressure.DangersSurvived < PlanetSkip.SlingDanger) return false;
            var fall = Planetfall.Live;
            return fall == null || fall.State == Planetfall.Stage.Approach;   // a committed descent is already on its way
        }
    }

    // ---- sorting ----
    public const int RingOrder = 46, TrailOrder = 48, LinesOrder = 215, FlashOrder = 520;
    public const int Raise = 300;
    public const float MaxStep = .1f;
    public const int TrailCount = 14, LineCount = 18;
    // The orbit's radius: this far outside a planet's disc / round a portal, never wider than the view allows.
    public static float PlanetOrbitMargin = .45f, PortalOrbit = 1.1f, MinOrbit = .9f;

    Stage state;
    float t;
    WorldManager wm;
    int from, skipped, destination;
    Transform ship;
    Vector3 shipScale0, catchFrom;
    Quaternion shipRot0;
    float r0, orbit, a0, sweep, dir;
    Vector3 releaseAt, releaseVel, gateway;
    Color cue, arrival;
    bool staging = true;
    // Frames of the arrival since the switch; the asset sweep runs on the second, still under the white (Flash is 1 until
    // SwitchAt + .05 s). Never on the switch frame: what that destroyed is only freeable once it has ended.
    public const int SweepDelayFrames = 2;
    int sinceSwitch;
    bool swept;
    float backdropBoost = 1f, shake;
    Vector3 shakeApplied;
    Camera shakeCam, cam;
    Vector3 centre;
    float halfW, halfH;

    SpriteRenderer flash;
    readonly SpriteRenderer[] rings = new SpriteRenderer[3];
    readonly SpriteRenderer[] trail = new SpriteRenderer[TrailCount];
    readonly Vector3[] trailAt = new Vector3[TrailCount];
    readonly SpriteRenderer[] lines = new SpriteRenderer[LineCount];
    readonly float[] lineX = new float[LineCount], lineY = new float[LineCount], lineLen = new float[LineCount];
    int trailHead;
    float trailClock;
    readonly List<Renderer> lifted = new List<Renderer>(32);

    public Stage State { get { return state; } }
    public float Seconds { get { return t; } }
    public int From { get { return from; } }
    public int Skipped { get { return skipped; } }
    public int Destination { get { return destination; } }
    public float BackdropBoost { get { return state == Stage.Swing ? backdropBoost : PortalArrival.Live != null ? PortalArrival.Live.BackdropBoost : 1f; } }
    public float ShakeNow { get { return shake; } }
    public float Orbit { get { return orbit; } }
    public Vector3 GatewayAt { get { return gateway; } }
    public SpriteRenderer FlashRenderer { get { return flash; } }
    public SpriteRenderer RingRenderer(int i) { return rings[i]; }
    public SpriteRenderer LineRenderer(int i) { return lines[i]; }
    public SpriteRenderer TrailRenderer(int i) { return trail[i]; }

    // PORTAL DANGER 10 survived (WorldManager.Tick, Due): the sling begins. Null when there is no manager or no
    // gateway is open.
    public static OrbitSling Begin(WorldManager manager)
    {
        if (manager == null || !manager.PortalIsOpen || Live != null) return null;
        var go = new GameObject("~OrbitSling");
        var s = go.AddComponent<OrbitSling>();
        s.wm = manager;
        s.from = WorldManager.CurrentIndex;
        s.skipped = WorldManager.PortalDestination;
        s.destination = PlanetSkip.NextOnRoster(s.skipped);
        Live = s;
        s.Capture();
        return s;
    }

    void Capture()
    {
        cam = Camera.main;
        View();
        // The waiting is over: the pressure (and its chip) stops; the board bursts, as at a planetfall's commit.
        PortalPressure.Close(true);
        Planetfall.ClearBoard(cam);
        WorldBanner.Show("SLINGSHOT");

        // the gateway the ship swings round: closed to the ship from now on
        var fall = Planetfall.Live;
        var portal = Portal.Live;
        float gatewayRadius = 0f;
        if (fall != null)
        {
            gateway = fall.transform.position;
            gatewayRadius = fall.Radius;
            cue = fall.Def != null ? fall.Def.cue : WorldManager.Current.portalColor;
            var zone = fall.GetComponent<Collider2D>();
            if (zone != null) zone.enabled = false;
        }
        else if (portal != null)
        {
            gateway = portal.transform.position;
            cue = WorldManager.Current.portalColor;
            var col = portal.GetComponent<Collider2D>();
            if (col != null) col.enabled = false;
        }
        else
        {
            gateway = new Vector3(centre.x, centre.y + .2f * halfH, 0f);
            cue = WorldManager.Current.portalColor;
        }
        cue.a = 1f;
        gateway.z = 0f;
        arrival = WorldManager.Worlds[Mathf.Clamp(destination, 0, WorldManager.Worlds.Length - 1)].portalColor;
        arrival.a = 1f;

        float want = fall != null ? gatewayRadius + PlanetOrbitMargin : PortalOrbit;
        float room = halfW - Mathf.Abs(gateway.x - centre.x) - .2f;
        orbit = Mathf.Max(MinOrbit, Mathf.Min(want, room));

        var mover = Object.FindFirstObjectByType<movePlayer>();
        if (mover != null && !buttonClicks.playerDied)
        {
            ship = mover.transform;
            shipScale0 = ship.localScale;
            shipRot0 = ship.rotation;
            catchFrom = ship.position;
        }
        else catchFrom = gateway + new Vector3(0f, -orbit * 2f, 0f);
        Vector3 d = catchFrom - gateway;
        r0 = Mathf.Max(.01f, d.magnitude);
        a0 = Mathf.Atan2(d.y, d.x);
        // Swing so the release (heading straight up) falls on the side facing the middle of the view.
        dir = gateway.x - centre.x > 0f ? -1f : 1f;
        float release = dir > 0f ? 0f : Mathf.PI;   // counter-clockwise: up at angle 0; clockwise: up at angle pi
        float gap = Mathf.Repeat(dir * (release - a0), 2f * Mathf.PI);
        sweep = gap + 2f * Mathf.PI * Mathf.Max(0f, OrbitSlingTimeline.MinTurns);
        releaseAt = gateway + new Vector3(Mathf.Cos(release), Mathf.Sin(release), 0f) * orbit;
        releaseAt.z = catchFrom.z;
        // the speed at the release: d(angle)/dt of the t^2 sweep at the fling, times the orbit
        float omega = 2f * sweep / Mathf.Max(.01f, OrbitSlingTimeline.FlingAt);
        releaseVel = new Vector3(0f, omega * orbit, 0f);

        Build();
        Lift(true);
        for (int i = 0; i < TrailCount; i++) trailAt[i] = catchFrom;

        // the destination: its song and its art, loading under the swing (the switch is then a cache hit)
        try
        {
            var theme = WorldManager.Worlds[destination];
            WorldMusic.PreloadNext(theme);
            if (Application.isPlaying) WorldArtPreload.Next(from, destination, PlanetSkip.WrapsPast(skipped), theme.displayName);
        }
        catch (System.Exception e) { Debug.LogException(e); }

        Apply(0f);
    }

    void View()
    {
        if (cam == null) cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            centre = cam.transform.position - shakeApplied;
            halfH = cam.orthographicSize;
            halfW = halfH * cam.aspect;
        }
        else
        {
            centre = Vector3.zero;
            halfW = CameraFit.GameplayHalfWidth;
            halfH = halfW * 19.5f / 9f;
        }
        centre.z = 0f;
    }

    void Build()
    {
        for (int i = 0; i < rings.Length; i++) rings[i] = Part("SlingRing" + i, SlingArt.Ring(), RingOrder);
        for (int i = 0; i < TrailCount; i++) trail[i] = Part("SlingTrail" + i, SlingArt.Pixel(), TrailOrder);
        for (int i = 0; i < LineCount; i++)
        {
            lines[i] = Part("SlingLine" + i, SlingArt.Pixel(), LinesOrder);
            // spread across the view (deterministic: no Random, so a test and a still sheet see the same lines)
            float k = (i + .5f) / LineCount;
            lineX[i] = Mathf.Lerp(-1f, 1f, k) + .37f * Mathf.Sin(i * 12.9898f) / LineCount;
            lineY[i] = Mathf.Repeat(i * .618034f, 1f);
            lineLen[i] = .6f + .9f * Mathf.Repeat(i * .3819f, 1f);
        }
        flash = Part("SlingFlash", SlingArt.Pixel(), FlashOrder);
    }

    SpriteRenderer Part(string name, Sprite sprite, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    void Lift(bool up)
    {
        if (up)
        {
            lifted.Clear();
            if (ship == null) return;
            ship.GetComponentsInChildren(true, lifted);
            foreach (var r in lifted) r.sortingOrder += Raise;
        }
        else
        {
            foreach (var r in lifted) if (r != null) r.sortingOrder -= Raise;
            lifted.Clear();
        }
    }

    void Update()
    {
        if (WorldManager.Flying) Step(Time.deltaTime);
    }

    void LateUpdate()
    {
        UndoShake();
        if (state != Stage.Swing || !WorldManager.Flying || shake < .002f) return;
        var c = CameraFit.Main;
        if (c == null) return;
        shakeApplied = new Vector3(Mathf.Sin(t * 67f), Mathf.Cos(t * 49f) * .7f, 0f) * shake;
        c.transform.position += shakeApplied;
        shakeCam = c;
    }

    void UndoShake()
    {
        if (shakeCam != null) shakeCam.transform.position -= shakeApplied;
        shakeCam = null;
        shakeApplied = Vector3.zero;
    }

    // One running frame. Public so edit-mode tests and the still sheet can step it (Time.deltaTime is 0 there).
    public void Step(float dt)
    {
        if (state == Stage.Done || dt <= 0f) return;
        dt = Mathf.Min(dt, MaxStep);
        t += dt;
        View();
        // THE SLING'S SWEEP: a chain of slings never passes under planetfall or lift-off clouds, the only other sweeps, and
        // each sling preloads its destination's whole planet (Capture): unswept, every skipped world's backdrop stayed loaded.
        if (state == Stage.Arrive && !swept && ++sinceSwitch >= SweepDelayFrames) { swept = true; AssetSweep.Now(); }
        if (state == Stage.Swing)
        {
            // the backdrop the switch shows is built a phase a frame under the swing; the switch then only publishes it
            // (Space's, for a sling that ends in orbit: usually already showing, so nothing to build)
            if (staging && t >= .3f) StageNext();
            if (t >= OrbitSlingTimeline.SwitchAt) Switch();
        }
        Apply(dt);
        if (t >= OrbitSlingTimeline.Seconds) Finish();
    }

    // Runs the sling to its end at once (a test, a developer skip).
    public void Complete()
    {
        for (int i = 0; i < 400 && state != Stage.Done; i++) Step(1f / 30f);
    }

    // The ship's place on the sling at `tl`, and its heading (radians, 0 = +x).
    public Vector3 ShipAt(float tl, out float heading)
    {
        if (tl < OrbitSlingTimeline.FlingAt)
        {
            float a = a0 + dir * sweep * OrbitSlingTimeline.Sweep01(tl);
            float r = Mathf.Lerp(r0, orbit, OrbitSlingTimeline.Capture01(tl));
            heading = a + dir * Mathf.PI * .5f;
            var p = gateway + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
            p.z = catchFrom.z;
            // the capture eases off the ship's own spot (no snap onto the circle)
            return tl < OrbitSlingTimeline.CaptureTo ? Vector3.Lerp(catchFrom, p, OrbitSlingTimeline.Ramp(tl, 0f, .12f)) : p;
        }
        float s = OrbitSlingTimeline.SinceRelease(tl);
        heading = Mathf.PI * .5f;
        return releaseAt + releaseVel * s + new Vector3(0f, 9f * s * s, 0f);
    }

    void Apply(float dt)
    {
        float tl = t;
        bool swinging = state == Stage.Swing;

        // ---- the ship ----
        if (swinging && ship != null)
        {
            float heading;
            Vector3 p = ShipAt(tl, out heading);
            ship.position = p;
            ship.rotation = Quaternion.Euler(0f, 0f, heading * Mathf.Rad2Deg - 90f);
            float st = OrbitSlingTimeline.Stretch(tl);
            ship.localScale = new Vector3(shipScale0.x / Mathf.Sqrt(st), shipScale0.y * st, shipScale0.z);
        }

        // ---- the trail: afterimages dropped every 1/40 s, fading ----
        {
            float heading;
            Vector3 head = swinging ? ShipAt(tl, out heading) : trailAt[(trailHead + TrailCount - 1) % TrailCount];
            trailClock += dt;
            while (swinging && trailClock >= 1f / 40f)
            {
                trailClock -= 1f / 40f;
                trailAt[trailHead] = head;
                trailHead = (trailHead + 1) % TrailCount;
            }
            float fade = swinging ? OrbitSlingTimeline.Ramp(tl, .1f, .4f) * (1f - OrbitSlingTimeline.Ramp(tl, OrbitSlingTimeline.FlingAt + .1f, OrbitSlingTimeline.SwitchAt)) : 0f;
            for (int i = 0; i < TrailCount; i++)
            {
                var sr = trail[i];
                int age = (trailHead - 1 - i + 2 * TrailCount) % TrailCount;   // 0 = newest
                float k = 1f - age / (float)TrailCount;
                float a = fade * k * k;
                sr.enabled = a > .01f;
                if (!sr.enabled) continue;
                Vector3 at = trailAt[(trailHead - 1 - age + 2 * TrailCount) % TrailCount];
                sr.transform.position = Snap(at);
                sr.transform.localScale = Vector3.one * (Mathf.Round(Mathf.Lerp(2f, 4f, k)) / 32f);   // 2-4 art pixels
                Color c = Color.Lerp(cue, Color.white, .35f * k); c.a = a;
                sr.color = c;
            }
        }

        // ---- the gravity rings: contracting onto the orbit, one after another ----
        float ra = swinging ? OrbitSlingTimeline.RingAlpha(tl) : 0f;
        for (int i = 0; i < rings.Length; i++)
        {
            var sr = rings[i];
            float phase = Mathf.Repeat(tl * 1.6f + i / (float)rings.Length, 1f);
            float a = ra * (1f - phase) * Mathf.Clamp01(phase * 6f);
            sr.enabled = a > .01f;
            if (!sr.enabled) continue;
            sr.transform.position = Snap(gateway);
            sr.transform.localScale = Vector3.one * (2f * orbit * Mathf.Lerp(2.4f, 1f, phase));
            Color c = cue; c.a = .55f * a;
            sr.color = c;
        }

        // ---- speed lines rushing down past the ship ----
        float la = OrbitSlingTimeline.LinesAlpha(tl);
        for (int i = 0; i < LineCount; i++)
        {
            var sr = lines[i];
            sr.enabled = la > .01f;
            if (!sr.enabled) continue;
            float speed = 2.2f + lineLen[i];
            lineY[i] = Mathf.Repeat(lineY[i] - dt * speed, 1f);
            float len = lineLen[i] * halfH * .5f;
            float x = centre.x + lineX[i] * halfW * .96f;
            float y = centre.y - halfH - len + lineY[i] * (2f * halfH + 2f * len);
            sr.transform.position = Snap(new Vector3(x, y, 0f));
            sr.transform.localScale = new Vector3(.05f, len, 1f);
            Color c = Color.Lerp(cue, Color.white, .6f); c.a = la * (.35f + .4f * lineLen[i] / 1.5f);
            sr.color = c;
        }

        // ---- the flash ----
        float fa = OrbitSlingTimeline.Flash(tl);
        flash.enabled = fa > .002f;
        if (flash.enabled)
        {
            flash.transform.position = new Vector3(centre.x, centre.y, 0f);
            flash.transform.localScale = new Vector3(2f * halfW * 1.12f, 2f * halfH * 1.12f, 1f);
            Color c = tl < OrbitSlingTimeline.SwitchAt ? Color.Lerp(Color.white, cue, .15f) : Color.Lerp(Color.white, arrival, .3f);
            c.a = fa;
            flash.color = c;
        }

        backdropBoost = OrbitSlingTimeline.Boost(tl);
        shake = OrbitSlingTimeline.Shake(tl);
    }

    // Pixel-crisp: positions snap to the art's pixel grid (1/32 u), so the rings, trail and lines never shimmer.
    static Vector3 Snap(Vector3 p)
    {
        const float g = 32f;
        return new Vector3(Mathf.Round(p.x * g) / g, Mathf.Round(p.y * g) / g, p.z);
    }

    void StageNext()
    {
        try
        {
            if (WorldBackdrop.Stage(WorldManager.Worlds[ShownAfter(destination)])) staging = false;
        }
        catch (System.Exception e)
        {
            staging = false;
            Debug.LogException(e);
            WorldBackdrop.DropStaged();
        }
    }

    // The world whose sky shows after the switch: Space's while the ship waits in the destination's orbit
    // (PlanetSkip.OrbitPlanetfall), else the destination's own (a sling into Space).
    public static int ShownAfter(int destination)
    {
        return PlanetSkip.OrbitPlanetfall(destination) != null ? WorldManager.LoopWorld : destination;
    }

    // Full white: the world changes unseen and the gateway goes. The ship is out in Space, in the orbit of the world
    // slung into (its planetfall waits on station), or -- slung into Space itself -- the portal arrival opens.
    void Switch()
    {
        state = Stage.Arrive;
        Lift(false);
        if (ship != null)
        {
            ship.rotation = shipRot0;
            ship.localScale = shipScale0;
            ship.position = Planetfall.HandBack(cam, centre, Vector3.zero, ship.position.z);
        }
        if (Planetfall.Live != null) BossUtil.Kill(Planetfall.Live.gameObject);
        if (Portal.Live != null) BossUtil.Kill(Portal.Live.gameObject);
        foreach (var p in Object.FindObjectsByType<Portal>(FindObjectsSortMode.None)) BossUtil.Kill(p.gameObject);
        if (Liftoff.Live != null) BossUtil.Kill(Liftoff.Live.gameObject);
        LegPlanet.End();
        var manager = wm != null ? wm : WorldManager.Instance;
        if (manager != null)
        {
            // under total cover: the backdrop is swapped outright, no cross-fade nobody can see
            try { manager.SlingAdvance(true, false); }
            catch (System.Exception e) { Debug.LogException(e); }   // never strand the ship in the white
        }
        if (ship != null && !WorldManager.InSlingOrbit)
        {
            try { PortalArrival.Spawn(ship, arrival); }
            catch (System.Exception e) { Debug.LogException(e); }
        }
    }

    void Finish()
    {
        if (state == Stage.Swing) Switch();
        if (!swept) AssetSweep.Defer();
        state = Stage.Done;
        Teardown();
        BossUtil.Kill(gameObject);
    }

    void OnDestroy() { Teardown(); }

    // Stopped mid-way (a developer jump): the ship back to itself, nothing left behind, no world change.
    public void Abort()
    {
        Teardown();
        state = Stage.Done;
        BossUtil.Kill(gameObject);
    }

    void Teardown()
    {
        UndoShake();
        if (Live == this) Live = null;
        if (state == Stage.Swing)
        {
            // killed mid-swing (a developer jump, the scene going): the ship back to itself
            Lift(false);
            if (ship != null) { ship.rotation = shipRot0; ship.localScale = shipScale0; }
            WorldBackdrop.DropStaged();
        }
        backdropBoost = 1f;
        shake = 0f;
    }
}

// The slingshot's pixel sprites, drawn once into point-filtered textures (no art assets).
public static class SlingArt
{
    static Sprite pixel, ring;

    // A 1 x 1 white pixel, one world unit: scaled into squares, streaks and the flash quad.
    public static Sprite Pixel()
    {
        if (pixel != null) return pixel;
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "~SlingPixel" };
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1f, 0, SpriteMeshType.FullRect);
        return pixel;
    }

    // Big enough that one texel stays about one art pixel (1/32 u) on the largest ring drawn (~5 u across).
    public const int RingSize = 160;

    // A hard-edged pixel ring (2 px stroke, a dotted 1 px inner echo), one world unit across.
    public static Sprite Ring()
    {
        if (ring != null) return ring;
        int n = RingSize;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "~SlingRing" };
        var px = new Color32[n * n];
        float c = (n - 1) / 2f, outer = n / 2f - .5f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
            byte a = 0;
            if (d <= outer && d > outer - 2f) a = 255;
            else if (d <= outer - 5f && d > outer - 6f && ((x + y) % 6) == 0) a = 140;
            px[y * n + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(px);
        tex.Apply();
        ring = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);
        return ring;
    }
}
