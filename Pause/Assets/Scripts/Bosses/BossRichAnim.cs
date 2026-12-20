using System.Collections.Generic;
using UnityEngine;

// The rich boss animation (user, 2026-12-20: "all the old bosses don't have enough animation frames, they all just move
// their hands -- add a lot more behaviour frames for bosses, their custom attacks etc.").
//
// Per boss, about 100 PixelLab frames in 21 animations (Art/BossRichAnim/src~/pack_rich_anim.py packs them):
//   idle (12) | drift_left (4) | drift_right (4) | lunge (4) | hurt (3) | enrage (8)
//   and for each of the boss's five attacks, by its name: <attack>_windup (6) / _fire (2-3) / _recover (4)
// into Resources/Bosses/Anim/<Key>/rich<N>.png (pages of cols x cols cells, cols = 4096 / cell) and index.json (cell size,
// columns, page count, every animation's first frame and frame count). Every cell is the body's own cell (384 px; Ember
// and Desert 576) at the body atlas's registration, so a sprite is 1 world unit across like the legacy body cell and
// the damage decals (BossAnim.Decal) still lie on it.
//
// BossActor plays it (BossActor.RichAnim.cs): the idle loop always; per attack windup (spread over the attack's real
// tellSeconds) -> fire (from the moment the shots leave) -> recover (in the cooldown); drift from the sway velocity; hurt;
// one enrage at the last third of the fight; a lunge as the fight opens. The attack -> animation map is by name
// (Set.AttackIndex): a boss's attack named "chin cannon" plays chin_cannon_*; a song wave (which only knows its tell) plays
// the animation of the attack that has that tell.
//
// Memory: a boss's pages are loaded when its encounter is warmed (two small steps: the pages, then the sprites) and let go with
// the rest of its art when the world is left (BossArt.Release; the boss ends the world, so that is right after the fight). The FEATURE FLAG boss_rich_anim (default on) switches it
// off: Get() then answers null and BossActor draws the old 20-cell atlas / BossAnim rig exactly as before.
public static class BossRichAnim
{
    public const string Folder = "Bosses/Anim/";
    public static readonly string[] BaseAnims = { "idle", "drift_left", "drift_right", "lunge", "hurt", "enrage" };

    // Hold ticks (BossArt.Tick = 1/24 s).
    public const int IdleTicks = 3, DriftTicks = 3, LungeTicks = 2, HurtTicks = 2, EnrageTicks = 3, FireTicks = 2, RecoverTicks = 3;
    // Past this share of the sway's peak velocity the boss leans into a drift; the lean's frames spread over the rest.
    public const float DriftFrom = .35f;
    // After its enrage the idle loop runs this much faster (the art has no separate enraged idle).
    public const float EnragedIdleRate = 1.3f;

    public static bool ForceOffForTests;
    public static bool On => !ForceOffForTests && FeatureFlags.On(FeatureFlags.BossRichAnim);

    public static float Seconds(int frames, int ticks) => frames * ticks * BossArt.Tick;

    public struct Clip
    {
        public int first, count;
        public bool Has => count > 0;
        public int At(int i) => first + Mathf.Clamp(i, 0, count - 1);
        // the frame `progress` (0..1) through the clip, never past its last
        public int Progress(float progress) => first + Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(progress) * count), 0, count - 1);
        // a frame held `ticks` ticks each, `seconds` in (held on the last)
        public int Held(float seconds, int ticks) => At(Mathf.FloorToInt(Mathf.Max(0f, seconds) / (ticks * BossArt.Tick)));
        public int Loop(float seconds, int ticks) => first + Mathf.FloorToInt(Mathf.Max(0f, seconds) / (ticks * BossArt.Tick)) % Mathf.Max(1, count);
        public float Seconds(int ticks) => count * ticks * BossArt.Tick;
    }

    public sealed class Set
    {
        public string key;
        public int cell, frames;
        public Sprite[] sprites;
        public Clip idle, driftLeft, driftRight, lunge, hurt, enrage;
        public string[] ids;              // each attack's animation id (stinger_thorns ...)
        public Clip[] windup, fire, recover;
        readonly Dictionary<BossAttack, int> map = new Dictionary<BossAttack, int>();
        public Texture2D[] pages;

        public int Attacks => ids.Length;
        public Sprite Sprite(int frame) => sprites[Mathf.Clamp(frame, 0, sprites.Length - 1)];

        public int IndexOf(string id) => System.Array.IndexOf(ids, id);

        // The animation of this attack: by its name, else (a signature or song wave the table has no name for) the boss's
        // default attack with the same tell, else the first.
        public int AttackIndex(BossDef boss, BossAttack attack)
        {
            if (attack == null) return 0;
            int i;
            if (map.TryGetValue(attack, out i)) return i;
            i = IndexOf(IdOf(attack.name));
            if (i < 0) i = ForTell(boss, attack.tell);
            map[attack] = i;
            return i;
        }

        // The attack a bare tell (the song's waves) plays.
        public int ForTell(BossDef boss, int tell)
        {
            var d = boss != null ? boss.DefaultAttacks : null;
            if (d != null)
                for (int a = 0; a < d.Length; a++)
                {
                    int i = IndexOf(IdOf(d[a].name));
                    if (d[a].tell == tell && i >= 0) return i;
                }
            return 0;
        }
    }

    // "chin cannon" -> "chin_cannon"; the two attacks whose strips carry another name.
    public static string IdOf(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        switch (name)
        {
            case "crown strike": return "crown_lane_strike";
            case "chain lightning": return "chain_sweep";
        }
        return name.Replace(' ', '_');
    }

    [System.Serializable] class Entry { public string n; public int f, c; }
    [System.Serializable] class Index { public int cell, cols, pages, frames; public Entry[] anims; }

    static readonly Dictionary<string, Set> sets = new Dictionary<string, Set>();
    static readonly HashSet<string> missing = new HashSet<string>();
    static BossDef lastBoss;
    static Set lastSet;

    // The boss's animation set, loaded on first ask; null when the flag is off or the boss has none.
    public static Set Get(BossDef boss)
    {
        if (boss == null || string.IsNullOrEmpty(boss.artKey) || !On) return null;
        if (ReferenceEquals(boss, lastBoss) && lastSet != null && lastSet.sprites[0] != null) return lastSet;
        Set set;
        if (!sets.TryGetValue(boss.artKey, out set) || set == null || set.sprites[0] == null)
        {
            if (missing.Contains(boss.artKey)) return null;
            set = Load(boss.artKey);
            if (set == null) { missing.Add(boss.artKey); return null; }
            sets[boss.artKey] = set;
        }
        lastBoss = boss; lastSet = set;
        return set;
    }

    public static bool Has(BossDef boss) => Get(boss) != null;

    static Clip ClipOf(Dictionary<string, Entry> by, string name)
    {
        Entry e;
        return by.TryGetValue(name, out e) ? new Clip { first = e.f, count = e.c } : default(Clip);
    }

    static Set Load(string key)
    {
        var ta = Resources.Load<TextAsset>(Folder + key + "/index");
        if (ta == null) return null;
        var ix = JsonUtility.FromJson<Index>(ta.text);
        if (ix == null || ix.anims == null || ix.pages <= 0 || ix.cols <= 0 || ix.frames <= 0) return null;
        var pages = new Texture2D[ix.pages];
        for (int p = 0; p < pages.Length; p++)
        {
            pages[p] = Resources.Load<Texture2D>(Folder + key + "/rich" + p);
            if (pages[p] == null) return null;
        }
        var by = new Dictionary<string, Entry>(ix.anims.Length);
        foreach (var e in ix.anims) by[e.n] = e;
        var set = new Set { key = key, cell = ix.cell, frames = ix.frames, pages = pages };
        set.idle = ClipOf(by, "idle"); set.driftLeft = ClipOf(by, "drift_left"); set.driftRight = ClipOf(by, "drift_right");
        set.lunge = ClipOf(by, "lunge"); set.hurt = ClipOf(by, "hurt"); set.enrage = ClipOf(by, "enrage");
        var ids = new List<string>();
        foreach (var e in ix.anims)
            if (e.n.EndsWith("_windup")) ids.Add(e.n.Substring(0, e.n.Length - "_windup".Length));
        set.ids = ids.ToArray();
        set.windup = new Clip[ids.Count]; set.fire = new Clip[ids.Count]; set.recover = new Clip[ids.Count];
        for (int a = 0; a < ids.Count; a++)
        {
            set.windup[a] = ClipOf(by, ids[a] + "_windup");
            set.fire[a] = ClipOf(by, ids[a] + "_fire");
            set.recover[a] = ClipOf(by, ids[a] + "_recover");
        }
        // a sprite per frame: a page is cols x cols cells, row 0 on top; a platform's max-size override scales the page, never the layout
        var sprites = new Sprite[ix.frames];
        int per = ix.cols * ix.cols;
        for (int f = 0; f < sprites.Length; f++)
        {
            var tex = pages[Mathf.Min(f / per, pages.Length - 1)];
            float cell = tex.width / (float)ix.cols;
            int i = f % per, col = i % ix.cols, row = i / ix.cols;
            sprites[f] = UnityEngine.Sprite.Create(tex, new Rect(col * cell, tex.height - (row + 1) * cell, cell, cell),
                                                   new Vector2(.5f, .5f), cell, 0, SpriteMeshType.FullRect);
            sprites[f].name = key + "Rich" + f;
        }
        set.sprites = sprites;
        return set;
    }

    // Every Resources path the fight reads (BossArt.WarmPaths).
    public static void WarmPaths(BossDef boss, List<string> into)
    {
        if (boss == null || string.IsNullOrEmpty(boss.artKey) || !On) return;
        into.Add(Folder + boss.artKey + "/index");
        int pages = PagesFor(boss.artKey);
        for (int p = 0; p < pages; p++) into.Add(Folder + boss.artKey + "/rich" + p);
    }

    // The packer's page count, read from the index.
    static int PagesFor(string key)
    {
        var ta = Resources.Load<TextAsset>(Folder + key + "/index");
        var ix = ta != null ? JsonUtility.FromJson<Index>(ta.text) : null;
        return ix != null ? ix.pages : 0;
    }

    public static void QueueWarm(BossDef boss, string k)
    {
        if (boss == null || string.IsNullOrEmpty(boss.artKey) || !On) return;
        // one step a frame: the first page and the rest of the pages, then the ~100 sprites
        FirstUseWarm.Add(k + "richpages", Folder + boss.artKey + "/rich0", typeof(Texture2D), () => LoadPages(boss.artKey));
        FirstUseWarm.Add(k + "rich", () => Get(boss));
    }

    static void LoadPages(string key)
    {
        int pages = PagesFor(key);
        for (int p = 1; p < pages; p++) Resources.Load<Texture2D>(Folder + key + "/rich" + p);
    }

    // A boss's sprites and pages let go (tests; the world's release is the real one).
    public static void Release(BossDef boss)
    {
        if (boss == null) return;
        Set set;
        if (sets.TryGetValue(boss.artKey, out set)) { Free(set); sets.Remove(boss.artKey); }
        if (ReferenceEquals(boss, lastBoss)) { lastBoss = null; lastSet = null; }
    }

    public static void Release()
    {
        foreach (var s in sets.Values) Free(s);
        sets.Clear(); missing.Clear();
        lastBoss = null; lastSet = null;
    }

    static void Free(Set s)
    {
        if (s == null) return;
        if (s.sprites != null) foreach (var sp in s.sprites) BossUtil.Kill(sp);
        if (s.pages != null && Application.isPlaying) foreach (var t in s.pages) if (t != null) Resources.UnloadAsset(t);
    }

    public static int Cached => sets.Count;
}
