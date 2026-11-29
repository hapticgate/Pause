using System.Collections.Generic;
using UnityEngine;

// The many-frame animation of the bigs and the rail mines (user, 2026-11-28: "i want some of the elites and larger
// enemies to have more frames like move their arms their engines have flames that move and such like the rail mines
// and such too").
//
// The approved still is never redrawn: Art/Enemies/src~/anim/ cuts it into parts (arms, jaws, wings, fans, cores),
// poses them per frame on the boss part-rig and draws live pixel flames / charge FX in the world's own cue colour
// (pink only in Space). One sheet per enemy, cells left to right, top to bottom:
//
//   big   Resources/Enemies/Anim/<world>_big_anim.png: BigCell (320) px cells (the 256 px body at the 1.25 margin,
//         centred, its own pixel scale), BigColumns (12) across:
//           idle 0..11 | tell 0..7 | fire 0..3 | recoil 0..3 | hit
//   mine  Resources/Enemies/Anim/<world>_mine_anim.png: MineCell (384) px cells, MineColumns (5) across, the mine's
//         body centre (RailMineArt's pivot, where the clamp is carried from) at the cell's centre:
//           idle 0..11 | arm 0..7
//
// EnemyFlipbook plays it in place of the 7-cell strip's drawings when the enemy has one (Has): its timing, tell and
// hit logic and CurrentFrame stay the strip's (the cells 0-6 the brain, the tests and the codex speak); only the
// drawing shown is picked from here (Pick). The 7-cell strip / mine atlas stay for the codex, the burst and fallbacks.
// Verdant's Bloom Maw flaps PixelLab-drawn wings (8 generated flap drawings) under its rigged body and chewing jaw.
public static class EnemyAnim
{
    public const int IdleFrames = 12, TellFrames = 8, FireFrames = 4, RecoilFrames = 4, ArmFrames = 8;
    public const int Idle0 = 0, Tell0 = Idle0 + IdleFrames, Fire0 = Tell0 + TellFrames, Recoil0 = Fire0 + FireFrames, Hit0 = Recoil0 + RecoilFrames;
    public const int BigFrames = Hit0 + 1;                  // 29
    public const int Arm0 = Idle0 + IdleFrames, MineFrames = Arm0 + ArmFrames;   // 20
    public const int BigCell = 320, BigBody = 256, BigColumns = 12;
    public const int MineCell = 384, MineColumns = 5;
    public const string Folder = "Enemies/Anim/";

    // Hold ticks at 24 fps (the review GIFs use the same numbers).
    public const int IdleTicks = 3, TellTicks = 3, ArmTicks = 2;
    public static readonly int[] FireTicks = { 1, 1, 2, 2 };
    public static readonly int[] RecoilTicks = { 2, 2, 3, 3 };

    // The enemies that have a sheet (the user approved each, 2026-11-28).
    public static readonly string[] Keys =
    {
        "space_big", "frost_big", "verdant_big", "ember_big", "tide_big", "storm_big", "desert_big",
        "space_mine", "frost_mine", "verdant_mine", "ember_mine", "tide_mine", "storm_mine", "desert_mine",
    };

    static readonly HashSet<string> keys = new HashSet<string>(Keys);
    static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();

    public static bool Has(EnemyDef def) => def != null && keys.Contains(def.key);
    public static string PathFor(EnemyDef def) => Folder + def.key + "_anim";
    public static bool IsMine(EnemyDef def) => def != null && def.role == EnemyRole.Mine;
    public static int FrameCount(EnemyDef def) => IsMine(def) ? MineFrames : BigFrames;

    // WorldArtCaches: the sheets sliced so far are let go.
    public static void Release() { cache.Clear(); }

    // All of an enemy's anim drawings in sheet order, or null (no sheet).
    public static Sprite[] Frames(EnemyDef def)
    {
        if (!Has(def)) return null;
        Sprite[] f;
        if (cache.TryGetValue(def.key, out f) && f != null && f[0] != null) return f;
        var tex = Resources.Load<Texture2D>(PathFor(def));
        if (tex == null) return null;
        bool mine = IsMine(def);
        int cell = mine ? MineCell : BigCell, cols = mine ? MineColumns : BigColumns, n = FrameCount(def);
        // a big's 256 px body covers FrameWorldSize like its strip's cell; a mine is at RailMineArt's 384 PPU
        float ppu = mine ? RailMineArt.PixelsPerUnit : BigBody / Mathf.Max(.01f, def.FrameWorldSize);
        f = new Sprite[n];
        for (int i = 0; i < n; i++)
        {
            int r = i / cols, c = i % cols;
            var rect = new Rect(c * cell, tex.height - (r + 1) * cell, cell, cell);
            f[i] = Sprite.Create(tex, rect, new Vector2(.5f, .5f), ppu, 0, SpriteMeshType.FullRect);
            f[i].name = def.key + "_anim_" + i;
        }
        cache[def.key] = f;
        return f;
    }

    // ArtWarm: world `world`'s sheets, read ahead.
    public static void WarmPaths(int world, List<string> into)
    {
        foreach (var def in EnemyRoster.All)
            if (def.world == world && Has(def)) into.Add(PathFor(def));
    }

    // ---- playback -----------------------------------------------------------------------------------------------

    public enum Clip { Idle, Tell, Fire, Arm, Hit }

    static float Tick => EnemyFlipbook.TickSeconds;

    // The sheet index to show: `clip` has run for `t` s, the idle loop for `idleT` s.
    public static int Pick(EnemyDef def, Clip clip, float t, float idleT)
    {
        bool mine = IsMine(def);
        switch (clip)
        {
            case Clip.Tell:
                if (mine) goto case Clip.Arm;
                {
                    // wound up over the tell, the last two trembling while the windup holds
                    int i = Mathf.FloorToInt(t / (TellTicks * Tick));
                    return Tell0 + (i < TellFrames ? i : TellFrames - 2 + (i - TellFrames) % 2);
                }
            case Clip.Fire:
                if (mine) goto case Clip.Arm;
                {
                    int i = Step(t, FireTicks);
                    if (i < FireFrames) return Fire0 + i;
                    i = Step(t - Sum(FireTicks) * Tick, RecoilTicks);
                    return i < RecoilFrames ? Recoil0 + i : Recoil0 + RecoilFrames - 1;
                }
            case Clip.Arm:
                return Arm0 + Mathf.FloorToInt(t / (ArmTicks * Tick)) % ArmFrames;
            case Clip.Hit:
                return mine ? -1 : Hit0;    // a mine's hit is the atlas's burst (-1: the strip's own drawing)
            default:
                return Idle0 + Mathf.FloorToInt(idleT / (IdleTicks * Tick)) % IdleFrames;
        }
    }

    // How long a big's fire + recoil run (it finishes even when the brain hands the drawing back sooner).
    public static float FireSeconds => (Sum(FireTicks) + Sum(RecoilTicks)) * Tick;

    static int Sum(int[] a) { int s = 0; foreach (int v in a) s += v; return s; }

    static int Step(float t, int[] ticks)
    {
        float acc = 0f;
        for (int i = 0; i < ticks.Length; i++)
        {
            acc += ticks[i] * Tick;
            if (t < acc - 1e-5f) return i;
        }
        return ticks.Length;
    }
}
