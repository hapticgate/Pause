using UnityEngine;

// EliteShip, continued: its health bar (flag enemy_hp_bars, EnemyHp). HP is the elite's quarter pools at 25 HP each (100 per heart), damage is
// exact with its fraction carried in hpBank, and the bar replaces the orbiting hearts.
public partial class EliteShip
{
    bool barMode;
    int maxQuarters;
    float hpBank;
    float lastHitHp;   // the HP of the last blow (the number shown on the kill)

    public bool BarMode => barMode;
    public EnemyHpBar Bar { get; private set; }
    // What it began with, in HP (100 per heart, plus its armour).
    public float MaxHp => maxQuarters * EnemyHp.PerQuarter;
    public float HpLeft => Mathf.Max(0f, TotalQuarters * EnemyHp.PerQuarter - hpBank);
    public bool BarAlive => this != null && State != EliteState.Dead && InPlay;

    public void ReadHp(out float red, out float blue, out float crystal, out float max)
    {
        EnemyHp.Read(heartQuarters, Shell, hpBank, maxQuarters, out red, out blue, out crystal, out max);
    }

    // Called once its hearts and shell are set.
    void InitHpBar()
    {
        barMode = EnemyHp.Bars;
        hpBank = 0f;
        maxQuarters = heartQuarters + Shell.QuartersLeft;
    }

    void AttachHpBar()
    {
        if (Bar != null) return;
        Bar = EnemyHpBar.Attach(gameObject, this, HpBarKind.Elite, Def != null ? Def.WorldIndex : WorldManager.CurrentIndex, Def != null ? Def.hullRadius : .5f);
    }

    // Quarter units a blow of `amount` hearts removes (exact HP with the fraction carried: a bar's tick is a tick), or the old round-up.
    int UnitsFor(float amount)
    {
        if (!barMode) return HeartDamage.Units(amount);
        lastHitHp = amount * EnemyHp.PerHeart;
        return EnemyHp.Spend(lastHitHp, ref hpBank);
    }
}
