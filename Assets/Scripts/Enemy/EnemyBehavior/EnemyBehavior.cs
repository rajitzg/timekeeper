using System;
using UnityEngine;

public abstract class EnemyBehavior : ScriptableObject
{
    public abstract (Vector2, Quaternion) Move(Transform curPos, Transform playerPos, float attackRange, Vector2 currentVel, float maxSpeed, float acceleration);
    public abstract bool ShouldShoot(Transform curPos, Transform playerPos, float attackRange);

    protected virtual Vector2 FindMoveVel(Vector2 moveInput, Vector2 currentVel, float maxSpeed, float acceleration)
    {
        Vector2 targetVel = moveInput.normalized * maxSpeed;
        return Vector2.Lerp(currentVel, targetVel, acceleration * Time.deltaTime);
    }
}