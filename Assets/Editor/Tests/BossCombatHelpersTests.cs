using NUnit.Framework;

public class BossCombatHelpersTests
{
    [Test]
    public void SelectAttack_Close_IsSmash()
    {
        Assert.AreEqual(BossAttackKind.Smash, BossCombatHelpers.SelectAttack(1f, 2f, 5f));
        Assert.AreEqual(BossAttackKind.Smash, BossCombatHelpers.SelectAttack(2f, 2f, 5f));
    }

    [Test]
    public void SelectAttack_Mid_IsDash()
    {
        Assert.AreEqual(BossAttackKind.Dash, BossCombatHelpers.SelectAttack(2.01f, 2f, 5f));
        Assert.AreEqual(BossAttackKind.Dash, BossCombatHelpers.SelectAttack(5f, 2f, 5f));
    }

    [Test]
    public void SelectAttack_Long_IsShoot()
    {
        Assert.AreEqual(BossAttackKind.Shoot, BossCombatHelpers.SelectAttack(5.01f, 2f, 5f));
    }
}
