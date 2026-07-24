using UnityEngine;

public class TrapBase : MonoBehaviour
{
    [SerializeField] private Timekeeper timekeeper;
    [SerializeField] private float damage = 10f;
    [SerializeField] private float timeToActivate = 3f;
    [SerializeField] private float uptime = 0.5f;
    [SerializeField] private float offset = 0f;
    [SerializeField] private Animator animator;

    private bool isActive = false;
    private bool isTriggered = false;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        timekeeper = FindFirstObjectByType<Timekeeper>();
    }

    private void Update()
    {
        isActive = (timekeeper.Elapsed + offset) % timeToActivate < uptime;
        if (isActive)
        {
            if (!isTriggered)
            {
                isTriggered = true;
                animator.SetTrigger("Activate");
            }
        }
        else
        {
            if (isTriggered)
            {
                isTriggered = false;
                animator.SetTrigger("Deactivate");
            }
        }
    }

    private void Activate()
    {
        isTriggered = true;
    }

    private void Deactivate()
    {
        isTriggered = false;
    }

    private void OnTriggerStay2D(Collider2D other)
    {

        if (!isActive)
        {
            return;
        }

        if (other.CompareTag("Player"))
        {
            other.GetComponent<PlayerHandler>().TakeDamage(damage * Time.deltaTime);
        }

        if (other.CompareTag("Enemy"))
        {
            other.GetComponent<EnemyHandler>().TakeDamage(damage * Time.deltaTime);
        }
    }
}
