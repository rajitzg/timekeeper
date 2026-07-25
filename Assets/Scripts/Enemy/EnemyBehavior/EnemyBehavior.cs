using UnityEngine;

public abstract class EnemyBehavior : ScriptableObject
{
    public abstract Vector2 Move(
        Transform curPos,
        Transform playerPos,
        float attackRange,
        Vector2 currentVel,
        float maxSpeed,
        float acceleration,
        float stopDistance,
        bool canAttack);

    public abstract bool ShouldShoot(Transform curPos, Transform playerPos, float attackRange);

    public virtual float GetFaceDirectionX(Transform curPos, Transform playerPos)
    {
        return playerPos.position.x - curPos.position.x;
    }

    public virtual void OnMeleeContact(Transform owner) { }

    public virtual void Release(Transform owner) { }

    protected virtual Vector2 FindMoveVel(Vector2 moveInput, Vector2 currentVel, float maxSpeed, float acceleration, float stopDistance)
    {
        Vector2 targetVel = moveInput.normalized * maxSpeed;
        if (moveInput.magnitude > stopDistance)
            return Vector2.zero;
        return Vector2.Lerp(currentVel, targetVel, acceleration * Time.deltaTime);
    }
}
