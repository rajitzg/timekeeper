using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public abstract class ProjectileBase : MonoBehaviour
{
    public float damage;
    public float lifetime;
    protected string shooterTag;
    protected Rigidbody2D rb;
    protected float timeoutTime;


    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }
    protected virtual void Start()
    {
        timeoutTime = Time.time + lifetime;
    }
    protected virtual void Update()
    {
        if (Time.time >= timeoutTime)
        {
            Destroy(gameObject);
        }
    }
    public void SetPlayerAsShooter()
    {
        shooterTag = "Player";
    }

    public void SetEnemyAsShooter()
    {
        shooterTag = "Enemy";
    }

    protected virtual void OnTriggerEnter2D(Collider2D other)
    {

        // ignore self and projectiles, and if the other object is a trigger
        if (other.CompareTag(shooterTag) || other.CompareTag("Projectile") || other.isTrigger)
        {
            return;
        }
        else if (other.CompareTag("Player"))
        {
            if (other.TryGetComponent(out PlayerHandler player))
            {
                player.TakeDamage(damage);
            }
        }

        Destroy(gameObject);
    }
}