using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The codex view, part 5: tapping the detail art (triple tap plays the entry's death).
public partial class CodexPanel
{
    // ---- Triple tap on the enemy: its death plays once ----
    // Three quick taps on the enemy in the detail view play the death (the
    // tap that opens the detail does not count). Each of the first
    // two taps squashes the art a hair so the player sees the count running.
    public const float TripleTapWindow = .7f;
    public const float PulseSeconds = .16f, PulseSquash = .07f;
    // Test seam for the clock the taps are stamped with (unscaled seconds).
    public static System.Func<float> TapClock;
    int artTaps;
    float lastArtTap = -100f;
    string tapKey;          // the entry the counter belongs to
    float pulseAt = -10f;
    bool pulsing;

    static float TapNow() { return TapClock != null ? TapClock() : Time.unscaledTime; }
    public int ArtTaps { get { return artTaps; } }
    public bool Pulsing { get { return pulsing; } }

    // One tap on the detail art at `now` (unscaled seconds). Three within
    // TripleTapWindow of each other play the entry's death strip + sound.
    // Returns true when that tap started the death. Taps are accepted while
    // the detail is sliding in (the art is already bound and visible).
    public bool TapDetailArt(float now)
    {
        if (!inDetail || (phase != Phase.Open && phase != Phase.Opening) || detailEntry == null ||
            !Codex.IsDiscovered(detailEntry) || detailAnim.Dying)
        {
            artTaps = 0;
            return false;
        }
        return CountTap(now, detailEntry.id);
    }

    public void TapDetailArt() { TapDetailArt(TapNow()); }

    bool CountTap(float now, string key)
    {
        bool same = key == tapKey && now - lastArtTap <= TripleTapWindow;
        artTaps = same ? artTaps + 1 : 1;
        tapKey = key;
        lastArtTap = now;
        if (artTaps < 3)
        {
            pulseAt = Time.unscaledTime;   // feedback: squash on tap 1 and 2
            pulsing = true;
            return false;
        }
        artTaps = 0;
        return PlayDetailDeath();
    }

    // A squash of the art box that settles back; arithmetic only.
    void UpdatePulse()
    {
        if (!pulsing) return;
        float k = (Time.unscaledTime - pulseAt) / PulseSeconds;
        if (k >= 1f) { pulsing = false; detailArtBox.localScale = Vector3.one; return; }
        float q = Mathf.Sin(k * Mathf.PI) * PulseSquash;
        detailArtBox.localScale = new Vector3(1f + q * .5f, 1f - q, 1f);
    }

    // Enemies play EnemyDeathFlipbook's three drawings; elites their own
    // `_death` strip when they ship one (none do yet), else the composed
    // break-up (hit drawing, then shards / sparks / ring: CodexBurst); bosses
    // their 6-cell death strip where one exists (all five bosses), else nothing. Mines
    // and anything else without a strip do nothing rather than risk a
    // mismatched pose.
    static readonly float[] BossDeathHolds = MakeHolds(BossArt.DeathStripCells, BossArt.DeathStripCellSeconds);
    public const float EliteStripFps = 12f;   // EliteDeath: Flipbook(death, 12f, ...)
    CodexBurst burst;

    static float[] MakeHolds(int n, float each)
    {
        var h = new float[n];
        for (int i = 0; i < n; i++) h[i] = each;
        return h;
    }

    // What the last triple tap played: "enemy", "elite-strip", "elite-burst", "boss-strip" or "" (tests, previews).
    public string LastDeathKind { get; private set; }

    bool PlayDetailDeath()
    {
        LastDeathKind = "";
        string id = detailEntry.id;
        var boss = BossCatalog.Find(id);
        if (boss != null)
        {
            if (!BossArt.HasDeathArt(boss)) return false;
            var frames = new Sprite[BossArt.DeathStripCells];
            for (int i = 0; i < frames.Length; i++) frames[i] = BossArt.DeathStrip(boss, i);
            if (!detailAnim.PlayDeath(frames, BossDeathHolds)) return false;
            LastDeathKind = "boss-strip";
            EnemyDeathAudio.PlayBossDeath(boss.artKey);
            return true;
        }
        var elite = EliteCatalog.FindByCodexId(id);
        if (elite != null) return PlayEliteDeath(elite);
        var def = EnemyRoster.FindByCodexId(id);
        if (def == null) return false;
        var enemy = EnemyDeathFlipbook.Frames(def);
        if (enemy == null || !detailAnim.PlayDeath(enemy)) return false;
        EnemyDeathAudio.PlayKey(def.key, def.role);
        LastDeathKind = "enemy";
        return true;
    }

    bool PlayEliteDeath(EliteDef def)
    {
        var strip = EliteArt.ExtraFrames(def, EliteArt.Extra.Death);
        if (strip != null)
        {
            if (!detailAnim.PlayDeath(strip, MakeHolds(strip.Length, 1f / EliteStripFps))) return false;
            LastDeathKind = "elite-strip";
        }
        else
        {
            var frames = EliteArt.Frames(def);
            if (frames == null || detailAnim.Box == null) return false;
            if (burst == null || !burst.Alive) burst = new CodexBurst(detailAnim.Box);
            burst.Fit(detailAnim.Box);
            if (!burst.Prepare(def, detailAnim.UnitScale())) return false;
            var flash = frames[Mathf.Clamp(def.cells.hit >= 0 ? def.cells.hit : def.cells.Flight0, 0, frames.Length - 1)];
            if (!detailAnim.PlayBurst(burst, flash)) return false;
            LastDeathKind = "elite-burst";
        }
        EnemyDeathAudio.PlayElite(def.key);
        return true;
    }
}
