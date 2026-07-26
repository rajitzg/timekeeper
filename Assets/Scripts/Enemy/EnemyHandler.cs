using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyHandler : MonoBehaviour
{
    [Header("Enemy Info")]
    public string enemyName;
    public ProjectileBase projectile;
    public EnemyBehavior enemyBehavior;

    [Header("Attacking Stats")]
    public float fireRate;
    public float projectileSpeed;
    public float attackRange;
    public float meleeDamage;
    [SerializeField] private float meleeDamageInterval = 1f;
    [SerializeField] private float initialAttackDelay = 0.5f;

    [Header("Moving Stats")]
    public float maxSpeed;
    public float acceleration;
    public float stopDistance;

    [Header("Other Stats")]
    public float maxHealth;

    [Header("Loot")]
    [SerializeField] private int sandAmount = 1;
    [SerializeField] private GameObject sandPickupPrefab;

    [SerializeField] private SpriteRenderer spriteRenderer;

    [NonSerialized] public float health;

    public event Action OnEnemyDestroyed;

    private Rigidbody2D rb;
    private Collider2D enemyCollider;
    private Collider2D playerCollider;
    private Transform playerPos;
    private PlayerHandler playerHandler;
    private float nextFireTime;
    private bool isMeleeLatching;
    private float nextMeleeDamageTime;
    private readonly Dictionary<object, DotSource> activeDots = new();

    private sealed class DotSource
    {
        public float damage;
        public float interval;
        public float nextTickTime;
    }

    private static bool playerEnemyCollisionIgnored;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        enemyCollider = GetComponent<Collider2D>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        health = maxHealth;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        playerPos = player.transform;
        playerHandler = player.GetComponent<PlayerHandler>();
        playerCollider = player.GetComponent<Collider2D>();
        nextFireTime = Time.time + initialAttackDelay;

        IgnorePlayerEnemyLayerCollision();
    }

    private void OnDestroy()
    {
        enemyBehavior?.Release(transform);
    }

    private static void IgnorePlayerEnemyLayerCollision()
    {
        if (playerEnemyCollisionIgnored)
            return;

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        int playerLayer = LayerMask.NameToLayer("Player");
        if (enemyLayer >= 0 && playerLayer >= 0)
            Physics2D.IgnoreLayerCollision(enemyLayer, playerLayer, true);

        playerEnemyCollisionIgnored = true;
    }

    void Update()
    {
        if (enemyBehavior.ShouldShoot(transform, playerPos, attackRange))
        {
            if (projectile == null)
            {
                Debug.Log($"No projectile set on {enemyName}");
            }
            else if (Time.time >= nextFireTime)
            {
                nextFireTime = Time.time + 1f / fireRate;

                Vector2 toPlayer = ((Vector2)playerPos.position - (Vector2)transform.position).normalized;
                float angle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg - 90f;
                Quaternion aimRotation = Quaternion.Euler(0f, 0f, angle);

                ProjectileBase newProjectile = Instantiate(
                    projectile,
                    transform.position,
                    aimRotation
                );

                newProjectile.SetEnemyAsShooter();

                Rigidbody2D projectileRb = newProjectile.GetComponent<Rigidbody2D>();

                if (projectileRb != null)
                {
                    projectileRb.linearVelocity = toPlayer * projectileSpeed;
                }
            }
        }

        if (meleeDamage > 0f)
            UpdateMeleeLatch();

        ApplyActiveDots();
    }

    public void ApplyDot(object source, float damagePerTick, float interval)
    {
        if (source == null || interval <= 0f) return;

        bool isNew = !activeDots.ContainsKey(source);
        activeDots[source] = new DotSource
        {
            damage = damagePerTick,
            interval = interval,
            nextTickTime = Time.time + interval
        };

        if (isNew)
            TakeDamage(damagePerTick);
    }

    public void ClearDot(object source)
    {
        if (source == null) return;
        activeDots.Remove(source);
    }

    private void ApplyActiveDots()
    {
        if (activeDots.Count == 0) return;

        float now = Time.time;
        foreach (DotSource dot in activeDots.Values)
        {
            if (now < dot.nextTickTime) continue;
            TakeDamage(dot.damage);
            dot.nextTickTime = now + dot.interval;
        }
    }

    void FixedUpdate()
    {
        if (isMeleeLatching)
        {
            rb.linearVelocity = Vector2.zero;
            UpdateSpriteFacing();
            return;
        }

        rb.linearVelocity = enemyBehavior.Move(
            transform,
            playerPos,
            attackRange,
            rb.linearVelocity,
            maxSpeed,
            acceleration,
            stopDistance);
        UpdateSpriteFacing();
    }

    private void UpdateMeleeLatch()
    {
        if (enemyCollider == null || playerCollider == null || playerHandler == null)
            return;

        // Don't latch/stop the player mid-dash; dash continues through the hitbox.
        if (playerHandler.IsDashing)
        {
            isMeleeLatching = false;
            return;
        }


        // Works even when Enemy/Player layers ignore each other physically.
        ColliderDistance2D separation = Physics2D.Distance(enemyCollider, playerCollider);
        bool touching = separation.isOverlapped || separation.distance <= 0.01f;

        if (!touching)
        {
            isMeleeLatching = false;
            return;
        }

        if (!isMeleeLatching)
        {
            isMeleeLatching = true;
            enemyBehavior.OnMeleeContact(transform);
            nextMeleeDamageTime = Time.time + initialAttackDelay;
            return;
        }

        if (Time.time >= nextMeleeDamageTime)
        {
            playerHandler.TakeDamage(meleeDamage);
            nextMeleeDamageTime = Time.time + meleeDamageInterval;
        }
    }

    private void UpdateSpriteFacing()
    {
        if (spriteRenderer == null || playerPos == null || enemyBehavior == null)
            return;

        float dirX = enemyBehavior.GetFaceDirectionX(transform, playerPos);
        if (Mathf.Abs(dirX) < 0.01f)
            return;

        spriteRenderer.flipX = dirX > 0f;
    }

    private void Die()
    {
        Debug.Log($"{name} died!");
        DropSand();
        OnEnemyDestroyed?.Invoke();
        Destroy(gameObject);
    }

    private void DropSand()
    {
        if (sandPickupPrefab == null)
        {
            return;
        }

        for (int i = 0; i < sandAmount; i++)
        {
            Instantiate(
                sandPickupPrefab,
                transform.position + new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f), 0),
                Quaternion.identity
            );
        }
    }

    public void TakeDamage(float damage)
    {
        health -= damage;
        if (health <= 0)
        {
            Die();
        }
    }
}
