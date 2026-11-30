using UnityEngine;

// BossActor, continued from BossActor.cs (hit flash and outro presentation).

public partial class BossActor
{
    // ---- hit flash (real time) -----------------------------------------

    public void Flash() { Flash(1f); }

    // `strength` 0..1 scales the white flash (a light hit is a dimmer pop).
    // Back-to-back flashes (within RapidFlashGap) coalesce into one soft pop: the hit frame is not
    // swapped again (no strobing) and the white stays dim, so a stream of light hits reads as calm.
    public const float RapidFlashGap = .3f, RapidWhite = .22f, PopGap = .34f;   // PopGap: a coalesced stream pops at most ~3 a second
    float lastFlashAt = -99f, lastPopAt = -99f;
    public int Pops { get; private set; }
    public int HitFrameSwaps { get; private set; }

    public void Flash(float strength)
    {
        float now = BossImpact.ClockNow;
        bool rapid = now - lastFlashAt < RapidFlashGap && strength < .8f;
        lastFlashAt = now;
        if (rapid)
        {
            if (now - lastPopAt < PopGap) return;
            lastPopAt = now; Pops++;
            whitePeak = Mathf.Min(Mathf.Clamp01(strength), RapidWhite);
            whiteLeft = Mathf.Max(whiteLeft, BossImpact.WhiteSeconds * .5f);
            return;
        }
        HitFrameSwaps++; Pops++; lastPopAt = now;
        flashLeft = BossArt.HitTicks * BossArt.Tick;
        hitAge = 0f;
        whiteLeft = BossImpact.WhiteSeconds;
        whitePeak = Mathf.Clamp01(strength);
        if (mode == Mode.Fighting) RefreshFrame();
    }

    public bool Flashing => flashLeft > 0f;

    void TickFlash(float realDt)
    {
        if (flashLeft > 0f) flashLeft -= realDt;
        if (whiteLeft > 0f) whiteLeft -= realDt;
    }

    // ---- outro (world time) --------------------------------------------

    public void BeginOutro(bool explode)
    {
        if (markers != null) markers.Clear();
        pauseCue.Stop(); if (pauseCueView != null) pauseCueView.Render(pauseCue);
        runner.Stop();
        musicDirector?.Suspend();
        specials?.Suspend();
        specialRunning = false;
        mode = explode ? Mode.Dying : Mode.Retreating;
        outroClock = 0f;
        explosionsFired = 0;
        legacyBlasts = explode ? new LegacyBossBlasts(BossConfig.BossWorldSize) : null;
        retreatVy = 0f;
        hasDeathArt = explode && BossArt.HasDeathArt(boss);
        if (explode && boss != null) EnemyDeathAudio.PlayBossDeath(boss.artKey);
        if (hasDeathArt && body != null) body.sprite = BossArt.DeathStrip(boss, 0);
        for (int i = 0; i < MaxParts; i++) { charges[i].enabled = false; rings[i].enabled = false; }
        ClearArmed();   // a hazard of the attack in progress goes with the boss
        HideDamage();
        AnimFrame = -1;   // the death strip / retreat play the legacy drawings
        flashLeft = 0f;
        whiteLeft = 0f;
        if (white != null) white.enabled = false;
        if (bodyHit != null) { BossUtil.Kill(bodyHit); bodyHit = null; }
        // Retreating: its hearts go with it at once. Dying: the last one's
        // crumble plays out over the blasts (StepOutro), then all of it goes.
        if (hearts != null && !explode) hearts.Hide();
    }

    public void StepOutro(float dt, int ship)
    {
        if (mode != Mode.Dying && mode != Mode.Retreating) return;
        if (dt <= 0f) return;
        outroClock += dt;
        if (hearts != null && mode == Mode.Dying) hearts.Step(dt, dt);

        if (mode == Mode.Dying)
        {
            int f = BossArt.FrameAt(BossArt.DeathTicks, outroClock, false);
            // A death strip outlasts the atlas frames if it must, never cuts them short.
            if (hasDeathArt && outroClock < BossArt.DeathStripSeconds) f = Mathf.Min(f, BossArt.DeathFrames - 1);
            if (f >= BossArt.DeathFrames) { body.enabled = false; mode = Mode.Gone; if (hearts != null) hearts.Hide(); return; }
            SetFrame(BossArt.Death(f));
            if (hasDeathArt) body.sprite = BossArt.DeathStrip(boss, BossArt.DeathStripCell(outroClock));
            if (legacyBlasts != null) legacyBlasts.Step(dt, transform.position);   // legacy fireballs over the hull, left behind
            // Cartoon blasts on the hull as it breaks up.
            var at = BlastTimes;
            while (explosionsFired < at.Length && outroClock >= at[explosionsFired])
            {
                Vector3 off = explosionsFired == 0 ? Vector3.zero
                    : new Vector3((explosionsFired % 2 == 0 ? .75f : -.8f), .25f - explosionsFired * .12f, 0f);
                TargetExplosion.Spawn(transform.position + off, ExplosionKind, TargetExplosion.Size.Large, ship);
                if (explosionsFired == 0) collisionDetection.PlayExplosion();
                explosionsFired++;
            }
            return;
        }

        // Retreat: a held dip (anticipation), then it warps up and away.
        if (outroClock < 4 * BossArt.Tick)
        {
            SetFrame(BossArt.Tell(0, 0));
            transform.position += Vector3.down * .5f * dt;
            return;
        }
        retreatVy = Mathf.Min(16f, retreatVy + 40f * dt);
        transform.position += Vector3.up * retreatVy * dt;
        SetFrame(BossArt.Retreat0 + BossArt.FrameAt(BossArt.RetreatTicks, outroClock, true));
        if (transform.position.y > Mathf.Max(8f, CameraFit.ViewTop + BossConfig.BossWorldSize * .5f + .3f))
        { body.enabled = false; mode = Mode.Gone; }
    }

    static readonly float[] BlastTimes = { 0f, .12f, .26f, .4f };

    // the boss bursts in its world's material (Space metal, Frost ice, Verdant spore, Ember magma)
    public TargetExplosion.Kind ExplosionKind => TargetExplosion.KindForWorld(boss.artKey);
}
