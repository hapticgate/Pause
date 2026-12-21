using UnityEngine;

// THE SHIP'S OWN DUST PULL. Star dust that drifts within a small radius of the hull is drawn in and caught, with no
// magnet atom needed. The flight is MagnetPull's (its dust speeds, its per-pickup dust cache; MagnetPull.AmbientStep
// runs it), this class only decides HOW FAR and HOW FAST.
//
//   RADIUS   Radius = clamp(BaseRadius + the sum of the bonuses below, BaseRadius, MaxRadius), in world units from the
//            hull centre, independent of the ship's scale and of the dust sprite's size. ADDITIVE, one cap.
//              BaseRadius   every ship: 1.2 u (about 1.5 hulls in play: the flown hull is 0.78 u, the catch reach 0.36 u)
//              SCAVENGER    (Magnet drone) its reach ladder (DroneWave2Tuning.MagnetReach) as a bonus: +1.4, +2.1, ... up to
//                           the cap at L5+
//              TRACTOR      (module) +0.35 u a level, up to +2.45 (RosterTexts.TractorReach)
//              SALVAGE FLEET (the Scavenger's evolution) +4.8 u: the whole cap, so evolving never loses reach
//              MaxRadius    6.0 u: a bit under half the screen's height, wider than the playfield's half width, so even a
//                           full build never hoovers the whole screen (the timed magnet atom and the climb's vacuum do that)
//   SPEED    stateless (no per-dust state): eased by how deep the piece is, EdgeSpeed (8 u/s) at the rim up to MagnetPull's
//            DustSpeedEnd at the hull. The piece accelerates as it falls in.
//   WHAT     star dust only (MagnetPull.IsDust: the three star sizes and the fractional bits). Hearts, atoms, chests and
//            shields are not drawn in by the ship's own pull; the Scavenger and Tractor still draw those in on their own
//            (their old loops), and the timed pulls (magnet atom, Gold Magnet, the climb's vacuum) are unchanged.
public static class DustReach
{
    public const float BaseRadius = 1.2f;
    public const float MaxRadius = 6f;
    public const float EdgeSpeed = MagnetPull.DustSpeedStart;   // u/s at the rim: above the dust's own drift, so no mover wins the tug
    public const float FleetBonus = MaxRadius - BaseRadius;     // SALVAGE FLEET (replaces the Scavenger it evolves from, so it is never weaker: the full cap)

    // Pure: the radius for the given bonuses (a negative one counts as none).
    public static float RadiusFor(float scavenger, float tractor, float fleet)
    {
        float r = BaseRadius + Mathf.Max(0f, scavenger) + Mathf.Max(0f, tractor) + Mathf.Max(0f, fleet);
        return Mathf.Clamp(r, BaseRadius, MaxRadius);
    }

    // The Scavenger's bonus at drone level `level` (0 = not flying).
    public static float ScavengerBonus(int level)
    {
        if (level <= 0) return 0f;
        return Mathf.Min(MaxRadius, DroneWave2Tuning.MagnetReach[Mathf.Clamp(level, 1, DroneTypes.MasteryLevel)]);
    }

    // The pull radius right now: the base, plus what the squad flies (only while a run is on).
    public static float Radius
    {
        get
        {
            if (!RunLevel.Active) return BaseRadius;
            return RadiusFor(ScavengerBonus(DroneBuild.ActiveLevel(DroneType.Magnet)),
                             RosterTexts.TractorReach(DroneBuild.ActiveLevel(DroneType.Tractor)),
                             DroneBuild.ActiveLevel(DroneType.SalvageFleet) > 0 ? FleetBonus : 0f);
        }
    }

    // How fast a piece `dist` from the hull moves in a pull of `radius` (u/s): smoothstep from the rim to the hull.
    public static float PullSpeed(float dist, float radius)
    {
        float depth = 1f - Mathf.Clamp01(dist / Mathf.Max(.01f, radius));
        float k = depth * depth * (3f - 2f * depth);
        return Mathf.Lerp(EdgeSpeed, MagnetPull.DustSpeedEnd, k);
    }
}
