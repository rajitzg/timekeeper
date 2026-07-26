public enum BossAttackKind
{
    Smash,
    Dash,
    Shoot
}

public static class BossCombatHelpers
{
    public static BossAttackKind SelectAttack(float distance, float closeRange, float midRange)
    {
        if (distance <= closeRange) return BossAttackKind.Smash;
        if (distance <= midRange) return BossAttackKind.Dash;
        return BossAttackKind.Shoot;
    }
}
