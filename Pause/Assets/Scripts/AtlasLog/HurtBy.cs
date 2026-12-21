using UnityEngine;

// Which atlas log entry a hostile collider belongs to, for the damage log (DamageLog). The hull is only hurt through
// collisionDetection, whose `hit` is one of:
//   * a body (roster enemy, rock, mine, elite, boss part): the object says which (AtlasLog.IdFor, EliteShip, BossActor);
//   * a projectile / beam / hazard hitbox, a child that knows its owner (EliteShot.Owner / Shooter, AttackHazard.Shooter,
//     RailMineLaser.Owner, BossProjectile / BossBeam); the shot is credited to whatever fired it.
// Runs only on a hit, never per frame, so the component lookups are fine.
public static class HurtBy
{
    // The atlas log id of what `hit` is or came from; null when unknown.
    public static string Resolve(GameObject hit)
    {
        if (hit == null) return null;

        EliteShotHitbox shotBox;
        if (hit.TryGetComponent(out shotBox) && shotBox.shot != null)
            return shotBox.shot.SourceId ?? OwnerOf(shotBox.shot.Owner != null ? shotBox.shot.Owner.gameObject : shotBox.shot.Shooter);

        AttackHazardHitbox hazardBox;
        if (hit.TryGetComponent(out hazardBox) && hazardBox.hazard != null)
            return hazardBox.hazard.SourceId ?? OwnerOf(hazardBox.hazard.Shooter);

        RailMineLaserHitbox laserBox;
        if (hit.TryGetComponent(out laserBox) && laserBox.laser != null)
            return laserBox.laser.SourceId ?? (laserBox.laser.Owner != null ? AtlasLog.IdFor(laserBox.laser.Owner.gameObject) : null);

        var bossShot = hit.GetComponentInParent<BossProjectile>();
        if (bossShot != null) return bossShot.Def != null ? bossShot.Def.id : null;
        var bossBeam = hit.GetComponentInParent<BossBeam>();
        if (bossBeam != null) return bossBeam.Owner != null && bossBeam.Owner.Boss != null ? bossBeam.Owner.Boss.id : null;

        return OwnerOf(hit);
    }

    // A shooter or body to its entry: an elite, a boss, else the roster / name lookup.
    public static string OwnerOf(GameObject go)
    {
        if (go == null) return null;
        var elite = go.GetComponentInParent<EliteShip>();
        if (elite != null && elite.Def != null) return elite.Def.codexId;
        var boss = go.GetComponentInParent<BossActor>();
        if (boss != null && boss.Boss != null) return boss.Boss.id;
        // the Hollow Warden (its body is its own object): the fight's boss
        BossTarget twin;
        if (go.TryGetComponent(out twin) && twin.IsTwin && BossEncounter.Instance != null && BossEncounter.Instance.Boss != null) return BossEncounter.Instance.Boss.id;
        return AtlasLog.IdFor(go);
    }
}
