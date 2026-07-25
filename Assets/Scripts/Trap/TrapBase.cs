using System.Collections.Generic;
using System.Linq;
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

    private readonly HashSet<Collider2D> occupants = new();
    private readonly HashSet<Collider2D> hitThisCycle = new();

    private void Awake()
    {
        animator = GetComponent<Animator>();
        timekeeper = FindFirstObjectByType<Timekeeper>();
    }

    private void Update()
    {
        bool shouldActivate = (timekeeper.Elapsed + offset) % timeToActivate < uptime;
        if (shouldActivate)
        {
            if (!isTriggered)
            {
            isTriggered = true;
            hitThisCycle.Clear();
                animator.SetTrigger("Activate");
            }
            foreach (var occupant in occupants.ToArray())
            {
                TryHit(occupant);
            }
        }
        else if (!shouldActivate && isTriggered)
        {
            isTriggered = false;
            animator.SetTrigger("Deactivate");
            hitThisCycle.Clear();
        }
    }

    private void Activate()
    {
        isActive = true;
    }

    private void Deactivate()
    {
        isActive = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        occupants.Add(other);
        if (isActive) TryHit(other);
    }
    private void OnTriggerExit2D(Collider2D other)
    {
        occupants.Remove(other);
        hitThisCycle.Remove(other);
    }
    private void TryHit(Collider2D other)
    {
        if (!hitThisCycle.Add(other)) return; // already hit this cycle
        float finalDamage = damage;
        if (RelicManager.Instance != null)
            finalDamage *= RelicManager.Instance.TrapDamageMultiplier;

        if (other.CompareTag("Player"))
            other.GetComponent<PlayerHandler>().TakeDamage(finalDamage);
        else if (other.CompareTag("Enemy"))
            other.GetComponent<EnemyHandler>().TakeDamage(finalDamage);
    }
}
