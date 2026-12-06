using UnityEngine;

// THE RUSH GUNS (docs/altitude-change.md, "The gravity run"; 1.3.0): gun pickups that only exist in the gravity run. A rush
// gun pickup drifts down the lane (one GunFirstSeconds after the pull, then one every GunEverySeconds, and one where each
// elite is shot down); flying into it ARMS THE WHOLE SQUAD with that gun for GunHoldSeconds (a new one replaces it). Every
// drone's volley is then the rush gun's instead of its own -- its shot atoms (RAPID aside) wait until the rush gun is gone.
//
//   SCATTER  a fan of five pellets, half a heart each: the wide one, for sweeping a crowded lane.
//   LANCE    one fast heavy slug, two hearts, that goes through three bodies: the elite-breaker.
//   FLAK     one shell that bursts on what it hits into shards and an arc to the next body: the crowd-clearer.
//
// TEMPORARY, ALWAYS: a rush gun ends with the gravity run (the boss approach), with the pass let go and with the run -- it
// is never saved, never carried to the boss, the next world or the next run. Uncollected pickups are taken off the board at
// the boss approach too. Nothing here allocates per shot.
public enum RushGun : byte { None = 0, Scatter = 1, Lance = 2, Flak = 3 }

public static class RushGuns
{
    public const int Kinds = 3;

    // One rush gun's volley: `shots` bolts spread over `spread` degrees, each with these bullet mods.
    public struct Volley
    {
        public int shots;
        public float spread;      // degrees, the whole fan
        public float damage;      // hearts a bolt
        public float speed;       // world units a second (0: the plain bolt's)
        public int pierce, shards, arc;
    }

    static readonly Volley[] volleys =
    {
        default(Volley),
        new Volley { shots = 5, spread = 44f, damage = .5f, speed = 10f },                 // SCATTER
        new Volley { shots = 1, spread = 0f, damage = 2f, speed = 14f, pierce = 3 },        // LANCE
        new Volley { shots = 1, spread = 0f, damage = 1f, speed = 8f, shards = 2, arc = 1 },// FLAK
    };

    public static Volley Of(RushGun g) { return volleys[Mathf.Clamp((int)g, 0, Kinds)]; }
    // Bolt k of n's angle off the drone's heading (degrees).
    public static float Angle(int k, int n, float spread) { return n <= 1 ? 0f : -spread * .5f + spread * k / (n - 1); }

    public static string Name(RushGun g)
    {
        switch (g) { case RushGun.Scatter: return "SCATTER"; case RushGun.Lance: return "LANCE"; case RushGun.Flak: return "FLAK"; }
        return "";
    }
    public static string Hint(RushGun g)
    {
        switch (g) { case RushGun.Scatter: return "5-WAY SPREAD"; case RushGun.Lance: return "PIERCING x2 DAMAGE"; case RushGun.Flak: return "BURSTS + ARCS"; }
        return "";
    }
    public static Color Colour(RushGun g)
    {
        switch (g) { case RushGun.Scatter: return new Color(1f, .62f, .2f); case RushGun.Lance: return new Color(.45f, .95f, 1f); case RushGun.Flak: return new Color(1f, .4f, .85f); }
        return Color.white;
    }

    // ---- the armed gun ----
    public static RushGun Armed { get; private set; }
    public static float Left { get; private set; }
    public static bool Shape(out Volley v)
    {
        v = Of(Armed);
        return Armed != RushGun.None;
    }

    // Counters (tests).
    public static int Arms { get; private set; }
    public static int Spawned { get; private set; }
    public static int Ended { get; private set; }
    public static int Cleared { get; private set; }    // uncollected pickups taken off at the boss approach

    // Tests: a pickup's position instead of the top of the view.
    public static System.Func<Vector3> SpawnAtOverride;

    // Flying into a pickup: the squad is armed with `g`. Refused outside the gravity run (a stray pickup is worth nothing then).
    public static bool Arm(RushGun g)
    {
        if (g == RushGun.None || !GravityRun.Active) return false;
        Armed = g;
        Left = GravityRunTuning.GunHoldSeconds;
        Arms++;
        return true;
    }

    static float nextAt;
    static int turn;
    static readonly System.Collections.Generic.List<RushGunPickup> live = new System.Collections.Generic.List<RushGunPickup>(8);
    public static int LivePickups { get { Purge(); return live.Count; } }

    // One frame (GravityRun.Step, dt scaled): the held gun runs down, the pickups come in while the elites are held down low.
    public static void Step(float dt, bool active, bool low, float runClock)
    {
        if (!active || !FeatureFlags.On(FeatureFlags.RushGuns)) { if (Armed != RushGun.None || LivePickups > 0) EndRun(); return; }   // (FEATURE FLAGS)
        if (Armed != RushGun.None && dt > 0f)
        {
            Left -= dt;
            if (Left <= 0f) { Armed = RushGun.None; Left = 0f; }
        }
        if (!low || dt <= 0f) return;
        if (nextAt <= 0f) nextAt = runClock + GravityRunTuning.GunFirstSeconds;   // (the first: GunFirstSeconds after the bottom of the pull)
        if (runClock >= nextAt)
        {
            nextAt = runClock + GravityRunTuning.GunEverySeconds;
            Spawn(Next(), SpawnAtOverride != null ? SpawnAtOverride() : TopOfLane());
        }
    }

    static RushGun Next() { turn++; return (RushGun)(1 + (turn - 1) % Kinds); }

    static Vector3 TopOfLane()
    {
        float half = RailInset.PickupLaneHalf;
        return new Vector3(Random.Range(-half, half), CameraFit.ViewTop + .5f, 0f);
    }

    // An elite shot down in the rush drops one where it fell.
    public static void EliteDown(Vector3 at)
    {
        if (!GravityRun.ElitesHeld || Random.value > GravityRunTuning.GunDropChance) return;
        Spawn(Next(), at);
    }

    static void Spawn(RushGun g, Vector3 at)
    {
        var p = RushGunPickup.Build(g, at);
        live.Add(p);
        Spawned++;
    }

    static void Purge()
    {
        for (int i = live.Count - 1; i >= 0; i--) if (live[i] == null || live[i].Claimed) live.RemoveAt(i);
    }

    // THE BOSS APPROACH (or the pass let go, or the run left): the gun goes, and so do the pickups still on the board.
    public static void EndRun()
    {
        if (Armed != RushGun.None) Ended++;
        Armed = RushGun.None;
        Left = 0f;
        nextAt = 0f;
        Purge();
        for (int i = 0; i < live.Count; i++) { if (live[i] != null) { Cleared++; live[i].Consume(); } }
        live.Clear();
    }

    public static void ResetCounters() { Arms = Spawned = Ended = Cleared = 0; }
}

// A rush gun pickup on the board: the ship flies into it (collisionDetection) and the squad is armed.
public sealed class RushGunPickup : MonoBehaviour
{
    public RushGun kind;
    public bool Claimed { get; private set; }
    public const float Size = .62f;

    public bool TryClaim()
    {
        if (Claimed) return false;
        Claimed = true;
        return true;
    }

    public void Consume()
    {
        Claimed = true;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    public static RushGunPickup Build(RushGun g, Vector3 at)
    {
        var go = new GameObject("rushGun_" + RushGuns.Name(g));
        go.tag = "pickUp";
        go.transform.position = new Vector3(at.x, at.y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = RushGunArt.Pickup(g);
        sr.sortingOrder = 8;
        if (sr.sprite != null) go.transform.localScale = Vector3.one * (Size / Mathf.Max(.01f, sr.sprite.bounds.size.x));
        var col = go.AddComponent<CircleCollider2D>(); col.isTrigger = true; col.radius = Size * .45f / Mathf.Max(.01f, go.transform.localScale.x);
        var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.gravityScale = 0f;
        go.AddComponent<moveItemEnmInStrightLine>();
        var p = go.AddComponent<RushGunPickup>();
        p.kind = g;
        return p;
    }
}

// The rush guns' art: the pickups (PixelLab emblems on the shot atoms' disc, Resources/Pickups/RushGuns/rush_<kind>) and
// their bolts (drawn here in GunBoltArt's crisp pixel style: white / grey so the gun's colour multiplies them).
public static class RushGunArt
{
    public const string Root = "Pickups/RushGuns/rush_";
    static readonly Sprite[] pickups = new Sprite[RushGuns.Kinds + 1];
    static readonly Sprite[] bolts = new Sprite[RushGuns.Kinds + 1];

    public static string Key(RushGun g) { return g == RushGun.Scatter ? "scatter" : g == RushGun.Lance ? "lance" : g == RushGun.Flak ? "flak" : null; }

    public static Sprite Pickup(RushGun g)
    {
        int i = Mathf.Clamp((int)g, 0, RushGuns.Kinds);
        if (pickups[i] != null) return pickups[i];
        string key = Key(g);
        var s = key != null ? Resources.Load<Sprite>(Root + key) : null;
        return pickups[i] = s != null ? s : GunBoltArt.For(0);
    }

    // SCATTER a short round pellet; LANCE a long thin slug with a bright core; FLAK a fat shell with a fuse band.
    public static Sprite Bolt(RushGun g)
    {
        int i = Mathf.Clamp((int)g, 0, RushGuns.Kinds);
        if (i == 0) return GunBoltArt.For(0);
        if (bolts[i] != null) return bolts[i];
        int w, h;
        switch (g) { case RushGun.Scatter: w = 5; h = 12; break; case RushGun.Lance: w = 5; h = 40; break; default: w = 7; h = 16; break; }
        var px = new Color32[w * h];
        Color32 ink = new Color32(8, 11, 14, 230), body = new Color32(160, 170, 180, 255), core = new Color32(255, 255, 255, 255), band = new Color32(90, 96, 104, 255);
        int mid = w / 2;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Abs(x - mid);
                Color32 c = new Color32(0, 0, 0, 0);
                if (g == RushGun.Scatter)
                {
                    // a round pellet up top, a two-row fading tail
                    int cy = h - 4, dy = Mathf.Abs(y - cy);
                    if (dx + dy <= 1) c = core; else if (dx + dy == 2) c = body; else if (dx + dy == 3 && y > 2) c = ink;
                    else if (y < cy - 2 && dx == 0) c = new Color32(220, 220, 220, (byte)(160 * y / cy));
                }
                else if (g == RushGun.Lance)
                {
                    // a long slug: core column, body either side, ink edge, a tip, a long faint tail
                    if (y >= h / 3)
                    {
                        if (y == h - 1) c = dx == 0 ? core : c;
                        else if (dx == 0) c = core; else if (dx == 1) c = body; else if (dx == 2 && y < h - 2) c = ink;
                    }
                    else if (dx == 0) c = new Color32(230, 240, 255, (byte)(200 * y / (h / 3)));
                }
                else
                {
                    // a fat shell with a dark fuse band and a hot nose
                    if (y >= 5)
                    {
                        if (y >= h - 2) c = dx <= 1 ? core : (dx == 2 ? ink : c);
                        else if (dx <= 1) c = (y == h - 5 || y == h - 6) ? band : core;
                        else if (dx == 2) c = body; else if (dx == 3) c = ink;
                    }
                    else if (dx <= 1) c = new Color32(230, 230, 230, (byte)(140 * y / 5));
                }
                px[y * w + x] = c;
            }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        tex.name = "RushBolt" + Key(g);
        tex.SetPixels32(px);
        tex.Apply();
        bolts[i] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .75f), 80f, 0, SpriteMeshType.FullRect);
        bolts[i].hideFlags = HideFlags.HideAndDontSave;
        return bolts[i];
    }
}
