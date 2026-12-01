using UnityEngine;

// THE BELT CLUMP (the user, 2026-12-01: "the 1 asteroid that's so large and floating around is doing too much and feels empty
// just by itself"). That asteroid was Space's cover boulder: one of the drift field's own cracked rocks blown up to 3-4.2 u,
// alone, with nothing on it and no reason to be there. It is retired (CoverBoulderTable: Space off). Its story slot goes to
// this, written up in Art/Worlds/Space/src~/sky/story.md ("The belt clump"):
//
//   a clump of the old belt that never broke up. A mid-size rock (ClumpSize, about half the old boulder) still holding a
//   handful of its own pebbles and a haze of dust in a slow ring round it -- they ride with it, the far half of the ring
//   passing behind the rock. Someone staked a claim on it long ago: one amber claim beacon on its shoulder still blinks.
//   Nobody came back for it. It is the one sign of life out here that is not a station.
//
// It moves like nothing else in the field: slow and steady (ClumpSpeed, straight across, no sway, no dodge, a slow roll of
// ClumpSpin deg/s), so it reads as heavy and far. The drift rocks of its depth band treat it as the big body it is: they
// dodge it, and now and then the event clock sends a small one into it (it shatters on the clump's face; the clump only
// flashes). Pure scenery: no collider, drawn in the far rocks' backdrop layer, under every gameplay sprite.
//
// Cost: 1 + ClumpPebbles + ClumpMotes + 1 renderers, built once with the drift field. No allocation per frame; it steps on
// the scaled dt the backdrop is handed, so a paused game holds it mid-roll.
public partial class SpaceDirector
{
    public const float ClumpFirstMin = 18f, ClumpFirstMax = 35f;   // s into the world before the first crosses
    public const float ClumpGapMin = 90f, ClumpGapMax = 150f;      // s after one leaves before the next
    public const float ClumpSize = 1.9f;            // the clump rock's drawn width, u (the old boulder: 3-4.2 u)
    public const float ClumpSpeed = 0.12f;          // u/s straight across: slower than any drift rock (AsteroidSpeedMin)
    public const float ClumpSpin = 1.2f;            // deg/s: a slow roll, the only turn it has
    public const int ClumpTier = 1;                 // far: among the far rocks, behind the near ones
    public const int ClumpPebbles = 5, ClumpMotes = 8;
    public const float PebbleSizeMin = 0.16f, PebbleSizeMax = 0.32f;    // u
    public const float PebbleOrbitMin = 1.15f, PebbleOrbitMax = 1.6f;   // x the clump's reach
    public const float PebbleRateMin = 0.035f, PebbleRateMax = 0.07f;   // rad/s: they ride round it slowly
    public const float PebbleSpinMax = 4f;                              // deg/s
    public const float OrbitTilt = 0.42f;           // the ring is seen at a slant (y squashed); its far half passes behind
    public const float MoteOrbitMin = 1.3f, MoteOrbitMax = 2.1f, MoteSize = 0.045f, MoteAlpha = 0.45f;
    public const float BeaconPeriod = 3.4f, BeaconOn = 0.16f, BeaconSize = 0.075f;
    public static readonly Vector2 BeaconAt = new Vector2(0.17f, 0.31f);    // on the rock's shoulder: fraction of its width
    public static readonly Color BeaconTint = new Color(1f, 0.72f, 0.34f);  // amber: a lamp, never red (the player's), never pink
    public const float ClumpStruckFlash = 0.12f;    // s a rock striking it lights it
    public static bool ClumpDisabled;               // test switch: no clump spawns on its own
}

public class SpaceBeltClump
{
    readonly SpaceAsteroidDrift drift;
    readonly SpaceDirector director;
    readonly System.Random rng;
    readonly GameObject go;
    public readonly SpriteRenderer Body, Beacon;
    public readonly SpriteRenderer[] Pebbles = new SpriteRenderer[SpaceDirector.ClumpPebbles];
    public readonly SpriteRenderer[] Motes = new SpriteRenderer[SpaceDirector.ClumpMotes];
    readonly float[] pebOrbit = new float[SpaceDirector.ClumpPebbles], pebAngle = new float[SpaceDirector.ClumpPebbles];
    readonly float[] pebRate = new float[SpaceDirector.ClumpPebbles], pebSize = new float[SpaceDirector.ClumpPebbles];
    readonly float[] pebRot = new float[SpaceDirector.ClumpPebbles], pebSpin = new float[SpaceDirector.ClumpPebbles];
    readonly float[] moteOrbit = new float[SpaceDirector.ClumpMotes], moteAngle = new float[SpaceDirector.ClumpMotes];
    readonly float[] moteRate = new float[SpaceDirector.ClumpMotes];
    bool active;
    float x, y, vx, size, reach, rot, spin, age, nextIn, flash;
    int baseOrder;
    public int Spawned;

    public bool Active { get { return active; } }
    public float X { get { return x; } }
    public float Y { get { return y; } }
    public float Vx { get { return vx; } }
    public float Size { get { return size; } }
    public float Reach { get { return reach; } }                     // the rock's own art (contacts)
    public float Outer { get { return reach * SpaceDirector.PebbleOrbitMax + SpaceDirector.PebbleSizeMax; } }   // with its ring
    public float Rot { get { return rot; } }
    public float Age { get { return age; } }
    public float Spin { get { return spin; } }
    public float NextIn { get { return nextIn; } }
    public float Flash { get { return flash; } }
    public int Tier { get { return SpaceDirector.ClumpTier; } }
    public Transform Root { get { return go.transform; } }

    public SpaceBeltClump(SpaceAsteroidDrift drift, SpaceDirector director, Transform holder, int layerId, int seed)
    {
        this.drift = drift;
        this.director = director;
        rng = new System.Random(seed * 13 + 5);
        go = new GameObject("belt clump");
        go.transform.SetParent(holder, false);
        Body = Renderer("rock", drift.RockMaterial, layerId);
        for (int i = 0; i < Pebbles.Length; i++) Pebbles[i] = Renderer("pebble", drift.RockMaterial, layerId);
        for (int i = 0; i < Motes.Length; i++) Motes[i] = Renderer("dust", drift.RockMaterial, layerId);
        Beacon = Renderer("claim beacon", drift.CrackMaterial, layerId);
        Beacon.sprite = drift.SparkSprite(1);
        nextIn = Rand(SpaceDirector.ClumpFirstMin, SpaceDirector.ClumpFirstMax);
    }

    SpriteRenderer Renderer(string name, Material mat, int layerId)
    {
        var g = new GameObject(name);
        g.transform.SetParent(go.transform, false);
        var sr = g.AddComponent<SpriteRenderer>();
        if (mat != null) sr.sharedMaterial = mat;
        sr.sortingLayerID = layerId;
        sr.enabled = false;
        return sr;
    }

    float Rand(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    // ---- life ----

    // In from the side with fewer drift rocks heading out of it, on a row clear of the story sites as it enters (StoryResolve shoulders it past one further on).
    bool TrySpawn()
    {
        int dir = rng.Next(2) == 0 ? 1 : -1;
        float outer = SpaceDirector.ClumpSize * SpaceDirector.AsteroidArtFill * 0.5f * SpaceDirector.PebbleOrbitMax +
                      SpaceDirector.PebbleSizeMax;
        float hw = director.DriftHalfW, hh = director.DriftHalfH;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            float py = Rand(-0.15f * hh, 0.6f * hh);
            float px = -dir * (hw + outer + 0.1f);
            // (a whole-crossing path check never passes at ClumpSpeed: the sky scrolls about a tile under it on the way across.
            // Enter on a row clear of the sites; StoryResolve in Tick shoulders it past one further on.)
            if (!director.StoryClearAt(px, py, outer)) continue;
            Place(px, py, dir);
            return true;
        }
        return false;
    }

    // Puts the clump at (px, py) crossing toward `dir` (tests and previews call it directly).
    public void Place(float px, float py, int dir)
    {
        active = true;
        Spawned++;
        x = px; y = py;
        vx = (dir >= 0 ? 1f : -1f) * SpaceDirector.ClumpSpeed;
        size = SpaceDirector.ClumpSize;
        reach = size * SpaceDirector.AsteroidArtFill * 0.5f;
        rot = Rand(0f, 360f);
        spin = SpaceDirector.ClumpSpin * (rng.Next(2) == 0 ? -1f : 1f);
        age = Rand(0f, SpaceDirector.BeaconPeriod);
        flash = 0f;
        float ppu = drift.PixelsPerUnitNow();
        int art = rng.Next(SpaceAsteroidDrift.CrackedArts);
        Fit(Body, drift.RockArt(art, size * ppu), size);
        for (int i = 0; i < Pebbles.Length; i++)
        {
            pebSize[i] = Rand(SpaceDirector.PebbleSizeMin, SpaceDirector.PebbleSizeMax);
            pebOrbit[i] = reach * Rand(SpaceDirector.PebbleOrbitMin, SpaceDirector.PebbleOrbitMax);
            pebAngle[i] = (i + Rand(0.15f, 0.85f)) * (6.2832f / Pebbles.Length);          // spread round the ring
            pebRate[i] = Rand(SpaceDirector.PebbleRateMin, SpaceDirector.PebbleRateMax) * Mathf.Sign(spin);   // one way round
            pebRot[i] = Rand(0f, 360f);
            pebSpin[i] = Rand(-SpaceDirector.PebbleSpinMax, SpaceDirector.PebbleSpinMax);
            Fit(Pebbles[i], drift.RockArt(rng.Next(SpaceAsteroidDrift.CrackedArts), pebSize[i] * ppu), pebSize[i]);
        }
        var shards = drift.FragSprites;
        for (int i = 0; i < Motes.Length; i++)
        {
            moteOrbit[i] = reach * Rand(SpaceDirector.MoteOrbitMin, SpaceDirector.MoteOrbitMax);
            moteAngle[i] = Rand(0f, 6.2832f);
            moteRate[i] = Rand(0.6f, 1.1f) * SpaceDirector.PebbleRateMin * Mathf.Sign(spin);
            Motes[i].sprite = shards[i % shards.Length];
            float k = SpaceDirector.MoteSize / Mathf.Max(1e-4f, Motes[i].sprite.bounds.size.x);
            Motes[i].transform.localScale = new Vector3(k, k, 1f);
            Motes[i].flipX = (i & 1) != 0;
        }
        float bk = SpaceDirector.BeaconSize / Mathf.Max(1e-4f, Beacon.sprite.bounds.size.x);
        Beacon.transform.localScale = new Vector3(bk, bk, 1f);
        baseOrder = director.DriftSpec.Order(SpaceDirector.LayerOf(SpaceDirector.ClumpTier, false));
        Body.sortingOrder = baseOrder + SpaceDirector.RockOrder;
        Beacon.sortingOrder = baseOrder + SpaceDirector.CrackOrder;
        Body.enabled = Beacon.enabled = true;
        for (int i = 0; i < Pebbles.Length; i++) Pebbles[i].enabled = true;
        for (int i = 0; i < Motes.Length; i++) Motes[i].enabled = true;
        Pose();
    }

    static void Fit(SpriteRenderer sr, Sprite s, float width)
    {
        sr.sprite = s;
        float k = s != null ? width / Mathf.Max(1e-4f, s.bounds.size.x) : 1f;
        sr.transform.localScale = new Vector3(k, k, 1f);
    }

    public void Hide()
    {
        active = false;
        Body.enabled = Beacon.enabled = false;
        for (int i = 0; i < Pebbles.Length; i++) Pebbles[i].enabled = false;
        for (int i = 0; i < Motes.Length; i++) Motes[i].enabled = false;
    }

    // A drift rock shattered on it: a short light, nothing more (it is the big one).
    public void Struck() { flash = SpaceDirector.ClumpStruckFlash; }

    // ---- frame ----

    public void Tick(float dt)
    {
        if (dt <= 0f) return;                       // paused: held exactly where it is
        if (!active)
        {
            if (SpaceDirector.Quiet || SpaceDirector.ClumpDisabled) return;
            nextIn -= dt;
            if (nextIn <= 0f && !TrySpawn()) nextIn = 2f;
            return;
        }
        age += dt;
        x += vx * dt;
        rot += spin * dt;
        if (flash > 0f) flash = Mathf.Max(0f, flash - dt);
        for (int i = 0; i < Pebbles.Length; i++) { pebAngle[i] += pebRate[i] * dt; pebRot[i] += pebSpin[i] * dt; }
        for (int i = 0; i < Motes.Length; i++) moteAngle[i] += moteRate[i] * dt;
        director.StoryResolve(x, ref y, Outer);     // the backstop: its spawn row already keeps clear of every site
        if (Mathf.Abs(x) > director.DriftHalfW + Outer + 0.4f)
        {
            Hide();
            nextIn = Rand(SpaceDirector.ClumpGapMin, SpaceDirector.ClumpGapMax);
            return;
        }
        Pose();
    }

    void Pose()
    {
        go.transform.localPosition = new Vector3(x, y, 0f);
        float alpha = director.DriftAlpha;
        Color c = director.DriftLit(SpaceDirector.ClumpTier);
        c.a *= alpha * SpaceDirector.DriftHaze;
        if (flash > 0f) c = Color.Lerp(c, new Color(1f, 1f, 1f, c.a), 0.45f * flash / SpaceDirector.ClumpStruckFlash);
        Body.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
        Body.color = c;
        int front = baseOrder + SpaceDirector.RockOrder + 1, behind = baseOrder + SpaceDirector.RockOrder - 1;
        Color dim = new Color(c.r * 0.82f, c.g * 0.82f, c.b * 0.86f, c.a);
        for (int i = 0; i < Pebbles.Length; i++)
        {
            float s = Mathf.Sin(pebAngle[i]);
            var sr = Pebbles[i];
            sr.transform.localPosition = new Vector3(Mathf.Cos(pebAngle[i]) * pebOrbit[i], s * pebOrbit[i] * SpaceDirector.OrbitTilt, 0f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, pebRot[i]);
            bool far = s > 0f;                      // the upper half of the slanted ring is its far side
            sr.sortingOrder = far ? behind : front;
            sr.color = far ? dim : c;
        }
        for (int i = 0; i < Motes.Length; i++)
        {
            float s = Mathf.Sin(moteAngle[i]);
            var sr = Motes[i];
            sr.transform.localPosition = new Vector3(Mathf.Cos(moteAngle[i]) * moteOrbit[i], s * moteOrbit[i] * SpaceDirector.OrbitTilt, 0f);
            sr.sortingOrder = s > 0f ? behind : front;
            Color m = s > 0f ? dim : c;
            m.a *= SpaceDirector.MoteAlpha * (s > 0f ? 0.6f : 1f);
            sr.color = m;
        }
        // the claim beacon rides the rock's shoulder as it rolls: a short amber blink, a dim tail, then dark
        float a = rot * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
        Vector2 b = SpaceDirector.BeaconAt * size;
        Beacon.transform.localPosition = new Vector3(b.x * ca - b.y * sa, b.x * sa + b.y * ca, 0f);
        Color bc = SpaceDirector.BeaconTint;
        bc.a = BeaconLevel(age) * alpha;
        Beacon.color = bc;
    }

    public static float BeaconLevel(float t)
    {
        float f = Mathf.Repeat(t / SpaceDirector.BeaconPeriod, 1f);
        return f < SpaceDirector.BeaconOn ? 1f : f < SpaceDirector.BeaconOn * 1.7f ? 0.35f : 0f;
    }

    public void Destroy()
    {
        active = false;
        BackdropAtlas.Kill(go);
    }
}
