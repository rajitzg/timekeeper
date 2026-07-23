using System;
using UnityEngine;

[CreateAssetMenu(fileName = "RangedEnemyBehavior", menuName = "Enemies/EnemyBehaviors/Ranged")]
public class RangedAttack : EnemyBehavior
{
    public override (Vector2, Quaternion) Move(Transform curPos, Transform playerPos, float attackRange, Vector2 currentVel, float maxSpeed, float acceleration)
    {
        Vector3 targetPos = Vector2.LerpUnclamped(playerPos.position, curPos.position, attackRange / (playerPos.position - curPos.position).magnitude * 0.8f);
        Vector2 moveInput = targetPos - curPos.position;
        Vector2 facing = playerPos.position - curPos.position;
        Vector2 vel = FindMoveVel(moveInput, currentVel, maxSpeed, acceleration);
        Quaternion rotation = Quaternion.Euler(0, 0, (float)Math.Atan2(facing.y, facing.x) * Mathf.Rad2Deg - 90);
        return (vel, rotation);
    }

    public override bool ShouldShoot(Transform curPos, Transform playerPos, float attackRange)
    {
        return (playerPos.position - curPos.position).magnitude <= attackRange;
    }
}