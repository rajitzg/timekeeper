using UnityEngine;

[CreateAssetMenu(fileName = "BossBehavior", menuName = "Enemies/EnemyBehaviors/Boss")]
public class BossBehavior : EnemyBehavior
{
    public float closeRange = 2f;
    public float midRange = 5f;
    public float recoveryDuration = 0.75f;
    public float chaseCommitDelay = 0.35f;

    public float smashRadius = 2.25f;
    public float smashDamage = 12f;

    public float dashWindup = 0.6f;
    public float dashSpeed = 12f;
    public float dashDuration = 0.45f;
    public float dashContactDamage = 10f;

    public float shootWindup = 0.35f;

    public override Vector2 Move(
        Transform curPos,
        Transform playerPos,
        float attackRange,
        Vector2 currentVel,
        float maxSpeed,
        float acceleration,
        float stopDistance)
    {
        if (!TryGetController(curPos, out BossController controller))
            return Vector2.zero;
        return controller.Tick(this, playerPos, maxSpeed);
    }

    public override bool ShouldShoot(Transform curPos, Transform playerPos, float attackRange)
    {
        // Boss shoots only via animation events / BossController.
        return false;
    }

    public override float GetFaceDirectionX(Transform curPos, Transform playerPos)
    {
        if (TryGetController(curPos, out BossController controller))
            return controller.GetFaceDirectionX(playerPos);
        return base.GetFaceDirectionX(curPos, playerPos);
    }

    static bool TryGetController(Transform owner, out BossController controller)
    {
        controller = owner.GetComponent<BossController>();
        if (controller != null) return true;
        Debug.LogError($"BossBehavior requires BossController on '{owner.name}'.", owner);
        return false;
    }
}
