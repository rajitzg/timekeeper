using System;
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

    [Header("Moving Stats")]
    public float maxSpeed;
    public float acceleration;

    [Header("Other Stats")]
    public float maxHealth;

    [Header("Loot")]
    [SerializeField] private int sandAmount = 1;
    [SerializeField] private GameObject sandPickupPrefab;

    [NonSerialized] public float health;

    public event Action OnEnemyDestroyed;

    private Rigidbody2D rb;
    private Transform playerPos;
    private float nextFireTime;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        health = maxHealth;
        playerPos = GameObject.FindGameObjectWithTag("Player").transform;
        nextFireTime = 0;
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


                ProjectileBase newProjectile = Instantiate(
                    projectile,
                    transform.position,
                    transform.rotation
                );

                newProjectile.SetEnemyAsShooter();

                Rigidbody2D rb = newProjectile.GetComponent<Rigidbody2D>();

                if (rb != null)
                {
                    rb.linearVelocity = transform.up * projectileSpeed;
                }
            }
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            other.GetComponent<PlayerHandler>().TakeDamage(meleeDamage);
        }
    }

    void FixedUpdate()
    {
        (Vector2 moveVel, Quaternion quaternion) = enemyBehavior.Move(transform, playerPos, attackRange, rb.linearVelocity, maxSpeed, acceleration);
        rb.linearVelocity = moveVel;
        transform.rotation = quaternion;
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