using System;
using UnityEngine;

[CreateAssetMenu(fileName = "MeleeEnemyBehavior", menuName = "Enemies/EnemyBehaviors/Melee")]
public class MeleeAttack : EnemyBehavior
{
    public override (Vector2, Quaternion) Move(Transform curPos, Transform playerPos, float attackRange, Vector2 currentVel, float maxSpeed, float acceleration)
    {
        Vector2 moveInput = playerPos.position - curPos.position;
        Vector2 vel = FindMoveVel(moveInput, currentVel, maxSpeed, acceleration);
        Quaternion rotation = Quaternion.Euler(0, 0, (float)Math.Atan2(moveInput.y, moveInput.x) * Mathf.Rad2Deg - 90);
        return (vel, rotation);
    }

    public override bool ShouldShoot(Transform curPos, Transform playerPos, float attackRange)
    {
        return false;
    }
}