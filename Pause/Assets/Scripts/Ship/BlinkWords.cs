using UnityEngine;

// A PAUSE THAT TOOK SEVERAL AT ONCE says so: one short word over the landing, in the world's cue colour (Space's own
// magenta, no pink elsewhere), for two or more kills of one paid blink (the landing's blast plus the pause line's cut).
//
//   2 DOUBLE   3 TRIPLE   4 QUAD   5 and up  "PAUSE x5"
//
// The strings are built once. It is the elites' PAUSE BLOCKED word, a little smaller and shorter, and it rises from above
// the hull, never over it.
public static class BlinkWords
{
    public const int Size = 30;
    public const float Seconds = .9f, Rise = 48f;
    public const float Above = 1.15f;   // world units over the landing point: clear of the hull
    public const int MaxNamed = 24;

    static readonly string[] words = Build();
    static string[] Build()
    {
        var w = new string[MaxNamed + 1];
        w[0] = w[1] = "";
        w[2] = "DOUBLE"; w[3] = "TRIPLE"; w[4] = "QUAD";
        for (int i = 5; i <= MaxNamed; i++) w[i] = "PAUSE x" + i;
        return w;
    }

    // The word for `kills` at once ("" under two).
    public static string For(int kills) { return kills < 2 ? "" : words[Mathf.Min(kills, MaxNamed)]; }

    public static Color Colour(int world) { return WorldCue.Accent(world); }

    // Tests / captures: every word shown (word, where, colour).
    public static System.Action<string, Vector3, Color> Hook;
    public static int Shown { get; private set; }
    public static string Last { get; private set; } = "";

    public static void Show(int kills, Vector3 landing)
    {
        string word = For(kills);
        if (word.Length == 0) return;
        Shown++;
        Last = word;
        Vector3 at = landing + Vector3.up * Above;
        Color c = Colour(HudSkin.CurrentWorld);
        if (Hook != null) Hook(word, at, c);
        if (!Application.isPlaying) return;
        var hud = ScoreHud.Current;
        if (hud != null) hud.ShowWord(word, at, c, Size, Seconds, Rise);
    }

    public static void ResetCounts() { Shown = 0; Last = ""; }
}
