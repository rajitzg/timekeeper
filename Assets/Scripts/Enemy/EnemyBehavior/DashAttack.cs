using UnityEngine;

[CreateAssetMenu(fileName = "DashEnemyBehavior", menuName = "Enemies/EnemyBehaviors/Dash")]
public class DashAttack : EnemyBehavior
{
    [Tooltip("Seconds to stand still after entering range before charging.")]
    public float windupDuration = 1.5f;

    [Tooltip("Speed while charging at the player.")]
    public float dashSpeed = 14f;

    [Tooltip("Seconds to dash after windup.")]
    public float dashDuration = 1.5f;

    public override Vector2 Move(
        Transform curPos,
        Transform playerPos,
        float attackRange,
        Vector2 currentVel,
        float maxSpeed,
        float acceleration,
        float stopDistance,
        bool canAttack)
    {
        if (!TryGetController(curPos, out DashEnemyController controller))
            return Vector2.zero;

        return controller.Tick(this, playerPos, attackRange, maxSpeed, canAttack);
    }

    public override bool ShouldShoot(Transform curPos, Transform playerPos, float attackRange)
    {
        return false;
    }

    public override float GetFaceDirectionX(Transform curPos, Transform playerPos)
    {
        if (TryGetController(curPos, out DashEnemyController controller))
            return controller.GetFaceDirectionX(playerPos);

        return base.GetFaceDirectionX(curPos, playerPos);
    }

    public override void OnMeleeContact(Transform owner)
    {
        if (TryGetController(owner, out DashEnemyController controller))
            controller.OnMeleeContact();
    }

    private static bool TryGetController(Transform owner, out DashEnemyController controller)
    {
        controller = owner.GetComponent<DashEnemyController>();
        if (controller != null)
            return true;

        Debug.LogError(
            $"DashAttack requires a DashEnemyController on '{owner.name}'.",
            owner);
        return false;
    }
}
