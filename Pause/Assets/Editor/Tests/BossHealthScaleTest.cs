using UnityEditor.SceneManagement;
using UnityEngine;

// BOSSES: HEALTH SCALE PER WORLD (BossConfig.WorldHealthScale: 2x user Dec 22 2026; Dec 24 2026 tuned per world between 2 and 4). Every
// other suite runs at 1 (TestHarness.Sandbox); this one runs the shipped table (the quarter-hit arithmetic is checked at a fixed 4).
//   * every world's shipped scale is the tuned table's
//   * the hearts, the armour bars, the damage stages and the phases are unchanged (same count, same fractions): a boss takes scale times the hits
//   * a real hit (TakePlayerHit) counts a quarter; the raw bookkeeping calls (OnShipAttackHit) stay in heart units
//   * the bar reads the scaled max, and the pause attack's 8 % is of the scaled max
//   * ultimates keep their -25 % on bosses (applied before the scale) and i-frames stay 0
public static class BossHealthScaleTest
{
    static int fails;
    static void Check(string what, bool ok)
    {
        Debug.Log((ok ? "[BOSSHP2X] PASS  " : "[BOSSHP2X] FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Run() { TestHarness.Exit(Execute()); }

    static readonly float[] Shipped = { 2f, 2f, 2.5f, 2f, 3f, 3.5f, 2.5f, 3f };

    public static int Execute()
    {
        fails = 0;
        using var sandbox = new TestHarness.Sandbox();
        try
        {
            Check("every world ships at its tuned scale (2 to 4) and the i-frames stay 0", BossConfig.HealthScaleOverride == 1f && System.Linq.Enumerable.SequenceEqual(BossConfig.WorldHealthScale, Shipped) && System.Array.TrueForAll(Shipped, s => s >= 2f && s <= 4f) && BossConfig.WorldHealthScale.Length == WorldManager.Worlds.Length && BossConfig.HitInvulnerableSeconds == 0f);
            BossConfig.HealthScaleOverride = null;
            EveryWorld();
            HitsCountAQuarter();
            BarAndPauseAttack();
            UltimateKeepsItsQuarterCut();
        }
        finally
        {
            BossEncounter.ResetRun();
            Time.timeScale = 1f;
        }
        Debug.Log("[BOSSHP2X] " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
        return fails;
    }

    static BossEncounter Start(int world)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BossEncounter.ResetRun();
        BossRails.Reset();
        PlayField.Reset();
        var camGo = new GameObject("Main Camera", typeof(Camera));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        buttonClicks.playerDied = false;
        score.pauseCounter = 0;
        moveBackGround.speed = .37f;
        Time.timeScale = 1f;
        PlayerPrefs.SetInt(WorldManager.PrefsCurrentWorld, world);
        BossEncounter.Begin(world, null);
        var e = BossEncounter.Instance;
        e.Step(.1f, 1f);
        for (int i = 0; i < 400 && e.State == BossEncounter.Phase.Intro; i++) e.Step(.1f, 1f);
        return e;
    }

    static float Max(int world, float scale)
    {
        BossConfig.HealthScaleOverride = scale;
        var e = Start(world);
        float m = e.MaxHp;
        BossConfig.HealthScaleOverride = null;
        return m;
    }

    static void EveryWorld()
    {
        int n = WorldManager.LiveWorldCount;
        var sb = new System.Text.StringBuilder("[BOSSHP2X] max HP by world (power 0), x1 -> x4:");
        bool all = true;
        for (int w = 0; w < n; w++)
        {
            float one = Max(w, 1f), four = Max(w, 4f);
            sb.Append(' ').Append(w).Append(':').Append(one.ToString("0")).Append("->").Append(four.ToString("0"));
            all &= one > 0f && Mathf.Abs(four - 4f * one) < .01f;
            BossConfig.HealthScaleOverride = null;
            var shipped = Start(w);
            all &= Mathf.Abs(shipped.MaxHp - Shipped[w] * one) < .01f;
            var e = BossEncounter.Instance;
            all &= e != null && e.MaxHearts == BossConfig.HeartsForWorld(w);   // the heart count is unchanged
        }
        Debug.Log(sb.ToString());
        Check("every world's boss has its scale times the max HP (four at 4, the tuned one as shipped), with the same hearts", all);
    }

    static void HitsCountAQuarter()
    {
        BossConfig.HealthScaleOverride = 4f;   // (the arithmetic at a fixed scale: the shipped ones are checked above)
        var e = Start(0);
        int hearts = e.HeartsLeft, hp = e.HitPointsLeft, stages = e.MaxHearts;
        for (int i = 0; i < 3; i++) e.TakePlayerHit(1f, Vector3.zero);
        Check("three full real hits take three quarters of a heart (hearts still " + e.HeartsLeft + " of " + stages + ")", e.HeartsLeft == hearts && hp - e.HitPointsLeft == 0 && Mathf.Abs(e.Damage - .75f) < 1e-3f);
        e.TakePlayerHit(1f, Vector3.zero);
        Check("the fourth takes the first heart", e.HeartsLeft == hearts - 1 && hp - e.HitPointsLeft == 1);
        e.OnShipAttackHit(1f);
        Check("raw bookkeeping hits stay in heart units", e.HeartsLeft == hearts - 2);
        int hits = 0;
        e = Start(0);
        while (!e.Destroyed && hits < 2000) { e.TakePlayerHit(.25f, Vector3.zero); hits++; }
        Check("a weight-.25 stream needs 4 x 4 x hearts hits to kill (" + hits + " of " + 16 * e.MaxHearts + ")", hits == 16 * e.MaxHearts && e.Destroyed);
        Check("the damage stage still follows the hearts' share", BossArt.DamageStage(e.MaxHearts, e.MaxHearts) == 0);
        BossConfig.HealthScaleOverride = null;
    }

    static void BarAndPauseAttack()
    {
        var e = Start(0);
        e.ReadHp(out float red, out float blue, out float crystal, out float max);
        Check("the bar's max is the scaled max (" + max + " vs " + e.MaxHp + ")", Mathf.Abs(max - e.MaxHp) < .01f && red + blue + crystal <= max + .01f && Mathf.Abs(e.HpLeft - e.MaxHp) < .01f);
        bool landed = e.PauseHit(Vector3.zero);
        float expect = e.MaxHp * (1f - PauseAttackTuning.BossShare * (1f + RosterModules.PauseCellBonus));
        Check("the pause attack takes 8 % of the SCALED max (" + e.HpLeft + " vs " + expect + ")", landed && Mathf.Abs(e.HpLeft - expect) <= 26f * BossConfig.HealthScale(0));
    }

    static void UltimateKeepsItsQuarterCut()
    {
        var e = Start(0);
        float was = e.HpLeft;
        e.TakePlayerHit(4f * ShipAttackHits.UltimateBossDamageScale, Vector3.zero);
        Check("an ultimate's weight-4 hit (x0.75 = 3) still shows 300 HP off the bar (a quarter of it in hearts)", Mathf.Abs((was - e.HpLeft) - 3f * EnemyHp.PerHeart) <= 26f * BossConfig.HealthScale(0));
    }
}
