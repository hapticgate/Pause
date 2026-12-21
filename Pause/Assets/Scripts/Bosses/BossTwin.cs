using System;
using UnityEngine;

// THE HOLLOW WARDEN: the Crown Warden's twin (Spire's boss). A few seconds into the fight it rises out of the bottom of
// the screen BEHIND the player, faces up and parks at the bottom edge. It is NOT a second boss:
//   * one health pool: its body carries a BossTarget flagged IsTwin that sends every hit into the same
//     BossEncounter.TakePlayerHit as the front body (one bar, one set of hearts, the pause-attack / ultimate scale applied
//     per hit, once). An area hit touching both bodies counts once (BossEncounter.TwinAreaHit).
//   * when the pool is empty both die: the front death plays, the twin's follows DeathDelaySeconds later.
//   * it attacks less and slower than the front boss, on the OFF-beats of the song (the half beat after beat 3 of every
//     second bar); every rear attack has a long tell (>= 1 s), a dotted footprint, a warning glow along the bottom edge
//     and a wide safe corridor that stays where it was drawn.
// The planning (BossTwinPlan) has no Unity objects so edit-mode tests step it.
public static class BossTwinTuning
{
    public static bool Enabled = true;
    public const string ArtKey = "Spire";

    public const float EnterAfterFightSeconds = 3.5f;
    public const float RiseSeconds = 1.8f;
    public const float DeathDelaySeconds = .3f;
    public const float DeathSeconds = 1.3f;
    public const float RetreatSeconds = 1.0f;
    public const float HitFrameSeconds = .12f;

    public const double AttackEveryBeats = 8.0;
    public const double FireBeatInCycle = 6.5;
    public const double SecondRowAfterBeats = 2.0;
    public const double TellBeats = 3.5;
    public const float TellMinSeconds = 1.0f;
    public const float TimerBeatSeconds = .4f;

    public const float ShotSpeed = 2.7f;
    public const int PoolReserve = 40;
    public const float CorridorHalfShipWidths = 2.4f, CorridorHalfLanes = 1.3f;
    public const float MuzzleRise = .9f;

    public static bool AppliesTo(BossDef def) { return Enabled && def != null && def.artKey == ArtKey; }
}

public static class BossTwinPlan
{
    // The first off-beat firing at least minAhead beats from beatNow (every AttackEveryBeats from the bar line).
    public static double NextFireBeat(double beatNow, int downbeat, double minAhead)
    {
        double phase = downbeat + BossTwinTuning.FireBeatInCycle;
        double k = Math.Ceiling((beatNow + minAhead - phase) / BossTwinTuning.AttackEveryBeats - 1e-9);
        return phase + k * BossTwinTuning.AttackEveryBeats;
    }

    public static double TellBeatsFor(double secondsPerBeat)
    {
        return Math.Max(BossTwinTuning.TellBeats, BossTwinTuning.TellMinSeconds / Math.Max(1e-3, secondsPerBeat) + 1e-6);
    }

    public static float CorridorHalf(float shipHalfWidth, float laneWidth)
    {
        // wide enough for the ship with room to spare, never so wide that a row has nothing left (at most three of five slots)
        return Mathf.Min(Mathf.Max(shipHalfWidth * BossTwinTuning.CorridorHalfShipWidths, laneWidth * BossTwinTuning.CorridorHalfLanes), laneWidth * 1.55f);
    }

    public static float CorridorCentre(float playerX, float corridorHalf, float laneHalfWidth)
    {
        float room = Mathf.Max(0f, laneHalfWidth - corridorHalf);
        return Mathf.Clamp(playerX, -room, room);
    }

    public static bool InCorridor(float x, float centre, float half) { return Mathf.Abs(x - centre) < half; }

    // At the bottom edge with at least 78 % of the body on screen, unless that puts its hitbox into the ship's lane
    // (short screens): then as far down as the lane allows, never under the edge.
    public static float ParkY(float viewBottom, float zoneBottom, float size, float hitboxHalfHeight)
    {
        float y = viewBottom + size * .28f;
        float ceiling = zoneBottom - .1f - hitboxHalfHeight;
        if (y > ceiling) y = Mathf.Max(viewBottom, ceiling);
        return y;
    }

    public static float StartY(float viewBottom, float size) { return viewBottom - size * .6f; }

    public static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
}

public sealed class BossTwin : MonoBehaviour
{
    public enum Mode { Waiting, Rising, Parked, Dying, Gone, Retreating }

    // the sheet (4 x 4 cells of 384 px, row-major): idle 4, tell 3, hit 1, entrance 4, death 4
    public const int Idle0 = 0, IdleFrames = 4, Tell0 = 4, TellFrames = 3, HitFrame = 7, Enter0 = 8, EnterFrames = 4, Death0 = 12, DeathFrames = 4;
    const string SheetPath = "Bosses/SpireTwin";
    const int Cell = 384;

    BossDef def;
    BossProjectilePool pool;
    SpriteRenderer body, glow;
    BossPatternMarkers markers;
    GameObject hit;
    Sprite[] frames;
    bool fallbackArt, deathBurst;
    Mode mode = Mode.Waiting;
    float clock, modeClock, animClock, hitClock = 99f;
    float viewBottom, parkY, startY, x, size;
    double plannedFire = double.NaN, tellStartBeat = double.NaN, secondRowBeat = double.NaN;
    float corridorCentre, corridorHalf;
    bool telling, rowOneDone, tellBegan;
    float retreatFromY;
    float tellSeconds, tellClock;
    readonly TimerBeat timer = new TimerBeat();

    public Mode State => mode;
    public bool Hittable => mode == Mode.Parked && hit != null;
    public int Attacks { get; private set; }
    public int RowsFired { get; private set; }
    public int ShotsFired { get; private set; }
    public int Skipped { get; private set; }
    public float LastTellSeconds { get; private set; }
    public float LastCorridorCentre => corridorCentre;
    public float LastCorridorHalf => corridorHalf;
    public double LastFireBeat { get; private set; } = double.NaN;
    public float ParkedY => parkY;
    public float TellProgress => telling && tellSeconds > 0f ? Mathf.Clamp01(tellClock / tellSeconds) : 0f;
    public bool Telling => telling;
    public GameObject Hitbox => hit;
    public SpriteRenderer Body => body;
    public SpriteRenderer WarningGlow => glow;
    public BossPatternMarkers Markers => markers;
    public int Frame { get; private set; }
    public bool UsesFallbackArt => fallbackArt;
    public Action<Vector2, Vector2> OnShot;   // (tests) every shot: position, velocity

    public static BossTwin Create(BossDef def, BossProjectilePool pool)
    {
        var go = new GameObject("~BossTwin_" + def.artKey);
        var t = go.AddComponent<BossTwin>();
        t.Build(def, pool);
        return t;
    }

    void Build(BossDef boss, BossProjectilePool projectiles)
    {
        def = boss;
        pool = projectiles;
        size = BossConfig.BossWorldSize;
        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(transform, false);
        bodyGo.transform.localScale = Vector3.one * size;
        body = bodyGo.AddComponent<SpriteRenderer>();
        body.sortingOrder = BossActor.PlayOrder;
        body.enabled = false;
        LoadFrames();
        glow = new GameObject("BottomGlow").AddComponent<SpriteRenderer>();
        glow.transform.SetParent(transform, false);
        glow.sprite = GlowSprite();
        glow.sortingOrder = BossActor.PlayOrder - 1;
        glow.enabled = false;
        markers = new BossPatternMarkers();
        markers.Build(transform, boss);
        Place();
        transform.position = new Vector3(0f, startY, 0f);
    }

    void LoadFrames()
    {
        var tex = Resources.Load<Texture2D>(SheetPath);
        frames = new Sprite[16];
        if (tex != null && tex.width >= Cell * 4 && tex.height >= Cell * 4)
        {
            for (int i = 0; i < 16; i++)
            {
                int col = i % 4, row = i / 4;
                frames[i] = Sprite.Create(tex, new Rect(col * Cell, tex.height - (row + 1) * Cell, Cell, Cell), new Vector2(.5f, .5f), Cell, 0, SpriteMeshType.FullRect);
            }
            return;
        }
        // no sheet (a stripped build, a test sandbox): the front body, turned over and darkened
        fallbackArt = true;
        var fallback = BossArt.Body(def, BossArt.Idle0);
        for (int i = 0; i < 16; i++) frames[i] = fallback;
    }

    static Sprite glowSprite;
    static Sprite GlowSprite()
    {
        if (glowSprite != null) return glowSprite;
        var tex = new Texture2D(4, 64, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "TwinGlow" };
        for (int y = 0; y < 64; y++)
        {
            float a = Mathf.Pow(1f - y / 63f, 2.2f);
            for (int xx = 0; xx < 4; xx++) tex.SetPixel(xx, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply(false, true);
        glowSprite = Sprite.Create(tex, new Rect(0, 0, 4, 64), new Vector2(.5f, 0f), 64f, 0, SpriteMeshType.FullRect);
        return glowSprite;
    }

    void Place()
    {
        viewBottom = CameraFit.ViewBottom;
        float zoneBottom = ShipReach.BottomFor(PlayField.Live);
        parkY = BossTwinPlan.ParkY(viewBottom, zoneBottom, size, BossConfig.BodyHitbox.y * .5f);
        startY = BossTwinPlan.StartY(viewBottom, size);
    }

    // ---- stepping (BossEncounter.TickFight) -----------------------------------------------------------------------

    public void Step(float dt, float realDt, float fightClock, Vector3 player, BossProjectilePool shots)
    {
        if (mode == Mode.Gone || mode == Mode.Dying || mode == Mode.Retreating) return;
        if (shots != null) pool = shots;
        if (hitClock < 99f) hitClock += realDt;
        if (dt <= 0f)
        {
            if (markers != null) markers.Step(realDt);
            return;
        }
        clock = fightClock;
        animClock += dt;
        modeClock += dt;
        if (mode == Mode.Waiting) { if (fightClock >= BossTwinTuning.EnterAfterFightSeconds) BeginRise(player); }
        else if (mode == Mode.Rising) StepRise();
        else if (mode == Mode.Parked) StepParked(dt, player);
        if (markers != null) markers.Step(realDt);
        Render();
    }

    float LaneHalf() { return BossConfig.LiveLaneHalfWidth; }

    void BeginRise(Vector3 player)
    {
        Place();
        mode = Mode.Rising;
        modeClock = 0f;
        x = Mathf.Clamp(player.x * .5f, -LaneHalf() * .6f, LaneHalf() * .6f);
        transform.position = new Vector3(x, startY, 0f);
        body.enabled = true;
        // the scare: a warning card on the existing boss-warning lettering, a rumble, a shake and a burst at the bottom edge
        DangerCard.Show(DangerCard.Kicker("WARNING", "BOSS"), "BEHIND YOU", 2.2f, TagPalette.Role.Danger, DangerCard.Effect.TypeOn);
        collisionDetection.PlayExplosion();
        BossImpact.Hit(def.artKey, new Vector3(x, viewBottom + .5f, 0f), .8f, true, false);
    }

    void StepRise()
    {
        float t = modeClock / BossTwinTuning.RiseSeconds;
        transform.position = new Vector3(x, Mathf.Lerp(startY, parkY, BossTwinPlan.Smooth(t)), 0f);
        if (t >= 1f)
        {
            mode = Mode.Parked;
            modeClock = 0f;
            EnsureHitbox();
        }
    }

    void EnsureHitbox()
    {
        if (hit != null) return;
        hit = BossHitbox.Box(transform, "TwinBody", BossConfig.BodyHitbox);
        var target = hit.AddComponent<BossTarget>();
        target.IsTwin = true;
        ClearTarget.Ensure(hit).SetRadius(Mathf.Max(BossConfig.BodyHitbox.x, BossConfig.BodyHitbox.y) * .5f);
    }

    bool onTimer;
    IBeatSource Beat(float fightClock)
    {
        var src = BossBeat.Source;
        bool music = src != null && src.Active;
        // the plan is in the beats of whichever clock it was made on: when the song starts or drops out, plan again
        if (music == onTimer && !double.IsNaN(plannedFire)) { Cancel(); }
        onTimer = !music;
        if (music) return src;
        timer.now = fightClock / BossTwinTuning.TimerBeatSeconds;
        return timer;
    }

    void StepParked(float dt, Vector3 player)
    {
        if (!telling)
        {
            float target = Mathf.Clamp(player.x * .5f, -LaneHalf() * .6f, LaneHalf() * .6f);
            x = Mathf.MoveTowards(x, target, 1.1f * dt);
        }
        transform.position = new Vector3(x, parkY + Mathf.Sin(animClock * 1.7f) * .05f, 0f);
        StepAttack(dt, player);
    }

    void StepAttack(float dt, Vector3 player)
    {
        var src = Beat(clock);
        double beat = src.BeatNow, spb = src.SecondsPerBeat;
        double tellBeats = BossTwinPlan.TellBeatsFor(spb);
        // a pause the song ran through: never catch up with a late volley, plan again
        if (!double.IsNaN(plannedFire) && beat > plannedFire + 1.0 + (rowOneDone ? BossTwinTuning.SecondRowAfterBeats : 0.0))
        {
            Cancel();
            Skipped++;
        }
        if (double.IsNaN(plannedFire))
        {
            plannedFire = BossTwinPlan.NextFireBeat(beat, src.DownbeatBeat, tellBeats);
            tellStartBeat = plannedFire - tellBeats;
            rowOneDone = false;
            tellBegan = false;
            telling = false;
            LastFireBeat = plannedFire;
        }
        if (!telling && !rowOneDone && beat >= tellStartBeat)
        {
            // the pair's budget: no new attack while the shared pool is crowded
            if (pool != null && pool.ActiveShots + 2 * BossConfig.LiveLaneSlots > BossConfig.ProjectilePoolMax - BossTwinTuning.PoolReserve)
            {
                Skipped++;
                plannedFire = double.NaN;
                return;
            }
            BeginTell(player, (float)((plannedFire - beat) * spb));
        }
        if (telling) tellClock += dt;
        if (!rowOneDone && beat >= plannedFire && !tellBegan)
        {
            // a long hitch jumped past the whole tell: no warning was shown, so no row (never an unannounced one)
            Cancel();
            Skipped++;
        }
        else if (!rowOneDone && beat >= plannedFire)
        {
            FireRow();
            rowOneDone = true;
            Attacks++;
            secondRowBeat = plannedFire + BossTwinTuning.SecondRowAfterBeats;
            telling = false;
            ClearGlow();
        }
        else if (rowOneDone && !double.IsNaN(secondRowBeat) && beat >= secondRowBeat)
        {
            FireRow();
            secondRowBeat = double.NaN;
            plannedFire = double.NaN;   // plan the next one from here
        }
    }

    void Cancel()
    {
        telling = false;
        plannedFire = double.NaN;
        secondRowBeat = double.NaN;
        rowOneDone = false;
        tellBegan = false;
        if (markers != null) markers.Clear();
        ClearGlow();
    }

    void ClearGlow() { if (glow != null) glow.enabled = false; }

    void BeginTell(Vector3 player, float seconds)
    {
        telling = true;
        tellBegan = true;
        tellClock = 0f;
        tellSeconds = Mathf.Max(seconds, BossTwinTuning.TellMinSeconds);
        LastTellSeconds = tellSeconds;
        corridorHalf = BossTwinPlan.CorridorHalf(ShipReach.HalfWidth, BossActor.LaneWidth);
        corridorCentre = BossTwinPlan.CorridorCentre(player.x, corridorHalf, LaneHalf());
        // the footprint: the corridor's two dotted edges from the muzzle up to the top of the ship's reach
        float top = Mathf.Min(ShipReach.TopFor(PlayField.Live), CameraFit.ViewTop);
        markers.Intensity = BossTelegraphStyle.NonMusicIntensity;
        markers.Add(new Vector2(corridorCentre, parkY + BossTwinTuning.MuzzleRise), new Vector2(corridorCentre, top), corridorHalf, tellSeconds);
        if (glow != null) glow.enabled = true;
    }

    void FireRow()
    {
        RowsFired++;
        if (pool == null) return;
        int slots = BossConfig.LiveLaneSlots;
        var ps = new PShot { style = BossShotStyle.Bolt, rail = BossRailMode.Pass };
        var v = new Vector2(0f, BossTwinTuning.ShotSpeed * BossConfig.ShotScale);
        float y = transform.position.y + BossTwinTuning.MuzzleRise;
        for (int i = 0; i < slots; i++)
        {
            float sx = BossActor.LaneX(i);
            if (BossTwinPlan.InCorridor(sx, corridorCentre, corridorHalf)) continue;
            var at = new Vector3(sx, y, 0f);
            pool.FireShot(def, at, v, ref ps, i == 0);
            ShotsFired++;
            if (OnShot != null) OnShot(at, v);
        }
    }

    // ---- hit / outro ------------------------------------------------------------------------------------------------

    public void Flash() { hitClock = 0f; }

    // The front body is dying (explode) or the clock ran out (it retreats).
    public void BeginOutro(bool explode)
    {
        Cancel();
        if (hit != null) { BossUtil.Kill(hit); hit = null; }
        if (mode == Mode.Waiting) { mode = Mode.Gone; if (body != null) body.enabled = false; return; }
        retreatFromY = transform.position.y;
        mode = explode ? Mode.Dying : Mode.Retreating;
        modeClock = explode ? -BossTwinTuning.DeathDelaySeconds : 0f;
        deathBurst = false;
    }

    public void StepOutro(float dt)
    {
        modeClock += dt;
        animClock += dt;
        if (mode == Mode.Dying)
        {
            if (modeClock >= 0f && !deathBurst)
            {
                deathBurst = true;
                TargetExplosion.Spawn(transform.position, TargetExplosion.Kind.Metal, TargetExplosion.Size.Medium, 0);
                collisionDetection.PlayExplosion();
                BossImpact.Hit(def.artKey, transform.position, 1f, true, true);
            }
            if (modeClock >= BossTwinTuning.DeathSeconds) { mode = Mode.Gone; body.enabled = false; }
        }
        else if (mode == Mode.Retreating)
        {
            float t = modeClock / BossTwinTuning.RetreatSeconds;
            transform.position = new Vector3(x, Mathf.Lerp(retreatFromY, startY, BossTwinPlan.Smooth(t)), 0f);
            if (t >= 1f) { mode = Mode.Gone; body.enabled = false; }
        }
        Render();
    }

    void Render()
    {
        if (body == null || frames == null) return;
        int f;
        if (mode == Mode.Rising)
        {
            float t = Mathf.Clamp01(modeClock / BossTwinTuning.RiseSeconds);
            f = Enter0 + (t < .3f ? 0 : t < .6f ? 1 : t < .88f ? 2 : 3);
        }
        else if (mode == Mode.Dying)
            f = modeClock < 0f ? Idle0 : Death0 + Mathf.Min(DeathFrames - 1, (int)(modeClock / BossTwinTuning.DeathSeconds * DeathFrames));
        else if (hitClock < BossTwinTuning.HitFrameSeconds) f = HitFrame;
        else if (telling) { float p = TellProgress; f = Tell0 + (p < .4f ? 0 : p < .75f ? 1 : 2); }
        else f = Idle0 + ((int)(animClock * 5f) % IdleFrames);
        Frame = f;
        body.sprite = frames[Mathf.Clamp(f, 0, frames.Length - 1)];
        body.flipY = fallbackArt;
        body.color = fallbackArt ? new Color(.45f, .6f, .6f, 1f) : Color.white;
        if (glow != null && glow.enabled)
        {
            float pulse = .45f + .35f * Mathf.Abs(Mathf.Sin(tellClock * 9f));
            glow.color = new Color(.25f, 1f, .9f, pulse * Mathf.Clamp01(TellProgress * 3f));
            glow.transform.position = new Vector3(0f, CameraFit.ViewBottom, 0f);
            glow.transform.localScale = new Vector3(Mathf.Max(CameraFit.ViewTop - CameraFit.ViewBottom, 10f) * 4f, 1.6f, 1f);
        }
    }

    void OnDestroy() { if (hit != null) BossUtil.Kill(hit); }

    sealed class TimerBeat : IBeatSource
    {
        public double now;
        public bool Active => true;
        public double BeatNow => now;
        public double SecondsPerBeat => BossTwinTuning.TimerBeatSeconds;
        public int BeatsPerBar => 4;
        public int DownbeatBeat => 0;
    }
}
