using UnityEngine;

[CreateAssetMenu(fileName = "RangedEnemyBehavior", menuName = "Enemies/EnemyBehaviors/Ranged")]
public class RangedAttack : EnemyBehavior
{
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
        Vector3 targetPos = Vector2.LerpUnclamped(playerPos.position, curPos.position, attackRange / (playerPos.position - curPos.position).magnitude * 0.8f);
        Vector2 moveInput = targetPos - curPos.position;
        return FindMoveVel(moveInput, currentVel, maxSpeed, acceleration, stopDistance);
    }

    public override bool ShouldShoot(Transform curPos, Transform playerPos, float attackRange)
    {
        return (playerPos.position - curPos.position).magnitude <= attackRange;
    }
}
