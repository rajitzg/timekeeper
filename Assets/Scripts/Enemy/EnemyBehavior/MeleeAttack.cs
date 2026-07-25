using UnityEngine;

[CreateAssetMenu(fileName = "MeleeEnemyBehavior", menuName = "Enemies/EnemyBehaviors/Melee")]
public class MeleeAttack : EnemyBehavior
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
        Vector2 moveInput = playerPos.position - curPos.position;
        return FindMoveVel(moveInput, currentVel, maxSpeed, acceleration, stopDistance);
    }

    public override bool ShouldShoot(Transform curPos, Transform playerPos, float attackRange)
    {
        return false;
    }
}
