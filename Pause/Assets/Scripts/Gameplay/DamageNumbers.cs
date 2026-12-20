using UnityEngine;

// DAMAGE NUMBERS (flag enemy_hp_bars). NO floating numbers for ordinary chip hits (they would cover the screen). Small pixel-weight numbers
// show only for: CRITICAL hits (gold), EVOLUTION hits, and the kill on an ELITE or a BOSS. The settings switch "DAMAGE NUMBERS" (default ON;
// DamageNumbers.Enabled; its Options row follows in its own change with the Options layout work) hides them all. They ride the score board's pooled popups (ScoreHud.ShowWord: a fixed pool, no allocation per frame;
// the text is built once per number, only on these rare events).
// Crits and evolutions are the drone-v3 weapon systems: they call Crit / Evolution when they land (nothing fires them before they exist).
public static class DamageNumbers
{
    public const string EnabledKey = "damageNumbers";
    public const int Size = 22;
    public const float Seconds = .7f, Rise = 36f;
    public static readonly Color CritColour = new Color(1f, .82f, .2f, 1f);
    public static readonly Color EvolutionColour = new Color(.55f, .95f, 1f, 1f);
    public static readonly Color KillColour = new Color(1f, 1f, 1f, 1f);

    public static bool Enabled
    {
        get { return PlayerPrefs.GetInt(EnabledKey, 1) != 0; }
        set
        {
            if (value) PlayerPrefs.DeleteKey(EnabledKey);
            else PlayerPrefs.SetInt(EnabledKey, 0);
            PrefsSaver.MarkDirty();
        }
    }

    // Numbers shown (tests, tuning).
    public static int Shown;
    public static string LastText;

    // The text for an HP amount: whole HP, never under 1.
    public static string TextFor(float hp) { return Mathf.Max(1, Mathf.RoundToInt(hp)).ToString(); }

    public static bool Crit(float hp, Vector3 at) { return Show(hp, at, CritColour); }
    public static bool Evolution(float hp, Vector3 at) { return Show(hp, at, EvolutionColour); }
    public static bool EliteOrBossKill(float hp, Vector3 at) { return Show(hp, at, KillColour); }

    static bool Show(float hp, Vector3 at, Color colour)
    {
        if (!EnemyHp.Bars || !Enabled || hp <= 0f) return false;
        string text = TextFor(hp);
        Shown++;
        LastText = text;
        var hud = ScoreHud.Current;
        if (hud == null) return true;   // (counted: there is just no board to draw on, as in a menu)
        hud.ShowWord(text, at, colour, Size, Seconds, Rise);
        return true;
    }
}
