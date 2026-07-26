using UnityEngine;

/// <summary>
/// Per-enemy boss attack state machine. Required on enemies that use a <see cref="BossBehavior"/>.
/// </summary>
public class BossController : MonoBehaviour
{
    private enum BossState
    {
        Chase,
        SmashWindup,
        DashWindup,
        Dashing,
        ShootWindup,
        Recovery
    }

    private const float FallbackSmashWindup = 0.45f;

    [SerializeField] Animator animator;
    [SerializeField] EnemyHandler enemyHandler;

    private BossState state = BossState.Chase;
    private BossBehavior activeConfig;
    private float windupTimer;
    private float dashTimer;
    private float recoveryTimer;
    private Vector2 dashDirection = Vector2.right;
    private bool dashContactApplied;
    private bool smashDamageApplied;
    private bool shootFired;

    private Collider2D bossCollider;
    private Collider2D playerCollider;
    private PlayerHandler playerHandler;

    void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        if (enemyHandler == null)
            enemyHandler = GetComponent<EnemyHandler>();
        bossCollider = GetComponent<Collider2D>();
    }

    public Vector2 Tick(BossBehavior config, Transform playerPos, float maxSpeed)
    {
        activeConfig = config;
        EnsurePlayerRefs();

        Vector2 toPlayer = (Vector2)playerPos.position - (Vector2)transform.position;
        float distance = toPlayer.magnitude;

        switch (state)
        {
            case BossState.Chase:
                return TickChase(config, toPlayer, distance, maxSpeed);

            case BossState.SmashWindup:
                return TickSmashWindup(config);

            case BossState.DashWindup:
                return TickDashWindup(config, toPlayer, distance);

            case BossState.Dashing:
                return TickDashing(config);

            case BossState.ShootWindup:
                return TickShootWindup(config);

            case BossState.Recovery:
                return TickRecovery(config);

            default:
                return Vector2.zero;
        }
    }

    public float GetFaceDirectionX(Transform playerPos)
    {
        if (state == BossState.Dashing)
            return dashDirection.x;

        return playerPos.position.x - transform.position.x;
    }

    /// <summary>Animation event: apply smash AoE damage near impact frame.</summary>
    public void AnimEvent_SmashHit()
    {
        if (state != BossState.SmashWindup)
            return;

        ApplySmashDamage();
        EnterRecovery(activeConfig);
    }

    /// <summary>Animation event: fire projectile toward the player.</summary>
    public void AnimEvent_Shoot()
    {
        if (state != BossState.ShootWindup)
            return;

        FireBossProjectile();
    }

    /// <summary>Optional animation event: lock dash aim early during windup.</summary>
    public void AnimEvent_DashStart()
    {
        if (state != BossState.DashWindup && state != BossState.Dashing)
            return;

        if (playerCollider == null)
            return;

        Vector2 toPlayer = (Vector2)playerCollider.transform.position - (Vector2)transform.position;
        if (toPlayer.sqrMagnitude > 0.0001f)
            dashDirection = toPlayer.normalized;
    }

    Vector2 TickChase(BossBehavior config, Vector2 toPlayer, float distance, float maxSpeed)
    {
        BossAttackKind attack = BossCombatHelpers.SelectAttack(
            distance,
            config.closeRange,
            config.midRange);

        switch (attack)
        {
            case BossAttackKind.Smash:
                EnterSmashWindup(config);
                return Vector2.zero;

            case BossAttackKind.Dash:
                EnterDashWindup(config);
                return Vector2.zero;

            case BossAttackKind.Shoot:
                EnterShootWindup(config);
                return Vector2.zero;

            default:
                if (distance < 0.01f)
                    return Vector2.zero;
                return toPlayer.normalized * maxSpeed;
        }
    }

    Vector2 TickSmashWindup(BossBehavior config)
    {
        // With an Animator, smash completes via AnimEvent_SmashHit.
        // Without one (prefab/animator wired in a later task), fall back to a timer.
        if (animator == null)
        {
            windupTimer -= Time.fixedDeltaTime;
            if (windupTimer <= 0f)
            {
                ApplySmashDamage();
                EnterRecovery(config);
            }
        }

        return Vector2.zero;
    }

    Vector2 TickDashWindup(BossBehavior config, Vector2 toPlayer, float distance)
    {
        windupTimer -= Time.fixedDeltaTime;
        if (windupTimer <= 0f)
        {
            state = BossState.Dashing;
            dashDirection = distance > 0.01f ? toPlayer.normalized : Vector2.right;
            dashTimer = config.dashDuration;
            dashContactApplied = false;
            return dashDirection * config.dashSpeed;
        }

        return Vector2.zero;
    }

    Vector2 TickDashing(BossBehavior config)
    {
        TryApplyDashContact(config);

        dashTimer -= Time.fixedDeltaTime;
        if (dashTimer <= 0f)
        {
            EnterRecovery(config);
            return Vector2.zero;
        }

        return dashDirection * config.dashSpeed;
    }

    Vector2 TickShootWindup(BossBehavior config)
    {
        windupTimer -= Time.fixedDeltaTime;
        if (windupTimer <= 0f)
        {
            // Null-animator fallback: fire when the windup elapses if the anim event never ran.
            if (animator == null && !shootFired)
                FireBossProjectile();

            EnterRecovery(config);
        }

        return Vector2.zero;
    }

    Vector2 TickRecovery(BossBehavior config)
    {
        recoveryTimer -= Time.fixedDeltaTime;
        if (recoveryTimer <= 0f)
            state = BossState.Chase;

        return Vector2.zero;
    }

    void EnterSmashWindup(BossBehavior config)
    {
        state = BossState.SmashWindup;
        smashDamageApplied = false;
        windupTimer = FallbackSmashWindup;
        SetTriggerSafe("Smash");
    }

    void EnterDashWindup(BossBehavior config)
    {
        state = BossState.DashWindup;
        windupTimer = config.dashWindup;
        dashContactApplied = false;
        SetTriggerSafe("Dash");
    }

    void EnterShootWindup(BossBehavior config)
    {
        state = BossState.ShootWindup;
        windupTimer = config.shootWindup;
        shootFired = false;
        SetTriggerSafe("Shoot");
    }

    void EnterRecovery(BossBehavior config)
    {
        state = BossState.Recovery;
        recoveryTimer = config != null ? config.recoveryDuration : 0.75f;
    }

    void ApplySmashDamage()
    {
        if (smashDamageApplied || activeConfig == null)
            return;

        smashDamageApplied = true;
        EnsurePlayerRefs();

        if (playerHandler == null || playerCollider == null)
            return;

        if (playerHandler.IsDashing)
            return;

        Collider2D[] hits = Physics2D.OverlapCircleAll(
            transform.position,
            activeConfig.smashRadius);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == playerCollider)
            {
                playerHandler.TakeDamage(activeConfig.smashDamage);
                return;
            }
        }
    }

    void TryApplyDashContact(BossBehavior config)
    {
        if (dashContactApplied || config == null)
            return;

        EnsurePlayerRefs();
        if (bossCollider == null || playerCollider == null || playerHandler == null)
            return;

        if (playerHandler.IsDashing)
            return;

        ColliderDistance2D separation = Physics2D.Distance(bossCollider, playerCollider);
        bool touching = separation.isOverlapped || separation.distance <= 0.01f;
        if (!touching)
            return;

        dashContactApplied = true;
        playerHandler.TakeDamage(config.dashContactDamage);
    }

    void FireBossProjectile()
    {
        if (shootFired)
            return;

        shootFired = true;
        if (enemyHandler != null)
            enemyHandler.FireProjectileAtPlayer();
    }

    void SetTriggerSafe(string triggerName)
    {
        if (animator != null)
            animator.SetTrigger(triggerName);
    }

    void EnsurePlayerRefs()
    {
        if (playerHandler != null && playerCollider != null)
            return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
            return;

        playerHandler = player.GetComponent<PlayerHandler>();
        playerCollider = player.GetComponent<Collider2D>();
    }
}
