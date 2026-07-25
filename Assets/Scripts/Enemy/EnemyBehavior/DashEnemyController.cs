using UnityEngine;

/// <summary>
/// Per-enemy dash state machine. Required on enemies that use a <see cref="DashAttack"/> behavior.
/// </summary>
public class DashEnemyController : MonoBehaviour
{
    private enum ChargeState
    {
        Chase,
        Windup,
        Dashing
    }

    private ChargeState state = ChargeState.Chase;
    private float windupTimer;
    private float dashTimer;
    private Vector2 dashDirection = Vector2.right;

    public Vector2 Tick(
        DashAttack config,
        Transform playerPos,
        float attackRange,
        float maxSpeed,
        bool canAttack)
    {
        Vector2 toPlayer = (Vector2)playerPos.position - (Vector2)transform.position;
        float distance = toPlayer.magnitude;

        switch (state)
        {
            case ChargeState.Chase:
                if (canAttack && distance <= attackRange)
                {
                    state = ChargeState.Windup;
                    windupTimer = config.windupDuration;
                    return Vector2.zero;
                }

                if (distance < 0.01f)
                    return Vector2.zero;

                return toPlayer.normalized * maxSpeed;

            case ChargeState.Windup:
                windupTimer -= Time.fixedDeltaTime;
                if (windupTimer <= 0f)
                {
                    state = ChargeState.Dashing;
                    dashDirection = distance > 0.01f ? toPlayer.normalized : Vector2.right;
                    dashTimer = config.dashDuration;
                    return dashDirection * config.dashSpeed;
                }

                return Vector2.zero;

            case ChargeState.Dashing:
                dashTimer -= Time.fixedDeltaTime;
                if (dashTimer <= 0f)
                {
                    state = ChargeState.Chase;
                    return Vector2.zero;
                }

                return dashDirection * config.dashSpeed;

            default:
                return Vector2.zero;
        }
    }

    public float GetFaceDirectionX(Transform playerPos)
    {
        if (state == ChargeState.Dashing)
            return dashDirection.x;

        return playerPos.position.x - transform.position.x;
    }

    public void OnMeleeContact()
    {
        if (state == ChargeState.Dashing)
            state = ChargeState.Chase;
    }
}
