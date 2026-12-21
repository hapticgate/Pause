using UnityEngine;

// THE DRONES' OWN SPRITES IN FLIGHT (docs/roster-v3.md, user: "idle uses the clean idle; on fire play windup -> fire -> recoil").
// A flying DRONE / EVOLUTION / FUSION of a dust run wears its roster sprite (Resources/PickDrones: <art>_L1..L7, an evolution or a fusion
// <art>) in place of the ship's own companion art, at the companion's size. Per shot:
//   WINDUP  the last moments before a shot (RosterSprites.SetCharge): the sprite swells a few percent
//   FIRE    the *_fire frame where the art has its own baked fire frame, else a flash at the weapon mouth (RosterAnchors)
//   RECOIL  the idle slides 1-3 px backward along its facing and settles
// Sprites are cached by type and level: nothing loads or allocates per frame.
public static class RosterSprites
{
    const int Cap = DroneSquad.Capacity;
    public const float FitScale = 1.3f, FireSeconds = .08f, RecoilSeconds = .18f, WindupFrom = .85f, WindupSwell = .06f;

    struct S
    {
        public bool captured, worn; public Sprite orig, shown; public Vector3 origScale, lastOffset; public float origFit, fireAt, charge; public bool flashed;
        // the weapon mouth of the art it wears, looked up when the type or its art level changes (the lookup is by the sprite's NAME:
        // building that string every frame for every flying drone was this file's only per-frame allocation)
        public DroneType anchorType; public int anchorArt, ax, ay; public bool down;
    }
    static readonly S[] st = new S[Cap];
    static Sprite[,] idle, fire;
    static bool[,] tried;
    public static int Flashes;

    public static bool Wears(int slot) { return slot >= 0 && slot < Cap && st[slot].worn; }
    public static void NoteFire(int slot) { if (slot >= 0 && slot < Cap) { st[slot].fireAt = Time.time; st[slot].flashed = false; } }
    public static void SetCharge(int slot, float c) { if (slot >= 0 && slot < Cap) st[slot].charge = c; }

    public static string SpriteName(DroneType t, int level)
    {
        var row = DroneTypes.Row(t);
        return row.cls == DroneClass.Form ? row.artKey + "_L" + DroneTypes.ArtLevel(level) : row.artKey;
    }

    static void Cache()
    {
        if (idle != null) return;
        idle = new Sprite[DroneTypes.Count, 8]; fire = new Sprite[DroneTypes.Count, 8]; tried = new bool[DroneTypes.Count, 8];
    }

    // the idle (and the baked fire frame, when there is one) of a type at a level; null for a module or a type with no art
    public static Sprite Idle(DroneType t, int level, out Sprite fireFrame)
    {
        fireFrame = null;
        var cls = DroneTypes.ClassOf(t);
        if (cls != DroneClass.Form && cls != DroneClass.Evolution && cls != DroneClass.Fusion) return null;
        Cache();
        int a = cls == DroneClass.Form ? DroneTypes.ArtLevel(level) : 0, i = (int)t;
        if (!tried[i, a])
        {
            tried[i, a] = true;
            string name = SpriteName(t, level);
            idle[i, a] = Resources.Load<Sprite>(DroneTypes.OwnArtRoot + name);
            int x, y; bool down, baked;
            if (RosterAnchors.Find(name, out x, out y, out down, out baked) && baked) fire[i, a] = Resources.Load<Sprite>(DroneTypes.OwnArtRoot + name + "_fire");
        }
        fireFrame = fire[i, a];
        return idle[i, a];
    }

    // Draw drone `slot` on `sr`: called by the owner of the renderer after it has written its own sprite for the frame.
    public static void Wear(int slot, SpriteRenderer sr)
    {
        if (sr == null || slot < 0 || slot >= Cap) return;
        var type = RunLevel.Active && slot < DroneSquad.Slots && DroneSquad.IsActive(slot) ? DroneBuild.ActiveType(slot) : DroneType.None;
        Sprite fireFrame = null;
        int level = type != DroneType.None ? DroneBuild.LevelOf(slot) : 0;
        var art = type != DroneType.None ? Idle(type, level, out fireFrame) : null;
        if (art == null) { Unwear(slot, sr); return; }
        ref S s = ref st[slot];
        if (!s.captured)
        {
            s.captured = true; s.orig = sr.sprite; s.origScale = sr.transform.localScale;
            s.origFit = sr.sprite != null ? Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y) * Mathf.Abs(s.origScale.x) : .6f;
        }
        s.worn = true;
        float since = Time.time - s.fireAt;
        bool firing = s.fireAt > 0f && since >= 0f && since < FireSeconds;
        int artLevel = DroneTypes.ClassOf(type) == DroneClass.Form ? DroneTypes.ArtLevel(level) : 0;
        if (s.anchorType != type || s.anchorArt != artLevel)
        {
            bool baked;
            RosterAnchors.Find(SpriteName(type, level), out s.ax, out s.ay, out s.down, out baked);
            s.anchorType = type; s.anchorArt = artLevel;
        }
        int ax = s.ax, ay = s.ay; bool down = s.down;
        sr.sprite = firing && fireFrame != null ? fireFrame : art;
        float wind = s.charge > WindupFrom ? (s.charge - WindupFrom) / (1f - WindupFrom) : 0f;
        float fit = s.origFit * FitScale / Mathf.Max(.0001f, Mathf.Max(art.bounds.size.x, art.bounds.size.y));
        sr.transform.localScale = Vector3.one * (fit * (1f + WindupSwell * wind));
        // the flash at the weapon mouth when the art has no baked fire frame
        if (firing && !s.flashed && fireFrame == null)
        {
            s.flashed = true; Flashes++;
            Vector3 local = new Vector3((ax / 128f - .5f) * art.bounds.size.x, (.5f - ay / 128f) * art.bounds.size.y, 0f);
            Vector3 at = sr.transform.TransformPoint(local);
            Vector3 heading = down ? -sr.transform.up : sr.transform.up;
            FloatieFx.Spark(FloatieFx.Kind.Muzzle, at, heading, DroneLooks.FamilyColour(type));
        }
        // the recoil: 3 px back, easing to 1, then settled; the owner's own position is kept (only our offset is added / removed)
        Vector3 offset = Vector3.zero;
        if (s.fireAt > 0f && since >= FireSeconds && since < FireSeconds + RecoilSeconds)
        {
            float u = (since - FireSeconds) / RecoilSeconds;
            float px = Mathf.Lerp(3f, 0f, u);
            float pixel = fit * art.bounds.size.x / 128f;
            Vector3 back = down ? sr.transform.up : -sr.transform.up;
            Vector3 world = back * (px * pixel);
            offset = sr.transform.parent != null ? sr.transform.parent.InverseTransformVector(world) : world;
        }
        sr.transform.localPosition += offset - s.lastOffset;
        s.lastOffset = offset;
    }

    static void Unwear(int slot, SpriteRenderer sr)
    {
        ref S s = ref st[slot];
        if (!s.worn) return;
        s.worn = false;
        if (s.captured) { sr.transform.localScale = s.origScale; if (s.orig != null) sr.sprite = s.orig; sr.transform.localPosition -= s.lastOffset; }
        s.lastOffset = Vector3.zero; s.captured = false;
    }

    public static void Reset()
    {
        for (int i = 0; i < Cap; i++) st[i] = default(S);
    }
}
