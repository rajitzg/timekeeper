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

    protected bool IsActive => isActive;
    protected float Damage => damage;
    protected IReadOnlyCollection<Collider2D> Occupants => occupants;

    protected float ScaledDamage
    {
        get
        {
            float finalDamage = damage;
            if (RelicManager.Instance != null)
                finalDamage *= RelicManager.Instance.TrapDamageMultiplier;
            return finalDamage;
        }
    }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        timekeeper = FindFirstObjectByType<Timekeeper>();
    }

    private void Update()
    {
        if (timekeeper == null || !timekeeper.IsRunning)
            return;

        bool shouldActivate = (timekeeper.Elapsed + offset) % timeToActivate < uptime;
        if (shouldActivate)
        {
            if (!isTriggered)
            {
                isTriggered = true;
                hitThisCycle.Clear();
                animator.SetTrigger("Activate");
            }
        }
        else if (isTriggered)
        {
            isTriggered = false;
            animator.SetTrigger("Deactivate");
        }
    }

    // Called by the animator when the trap is activated.
    protected void Activate()
    {
        isActive = true;
        OnTrapActivated();
    }

    // Called by the animator when the trap is deactivated.
    protected void Deactivate()
    {
        isActive = false;
        OnTrapDeactivated();
    }

    protected virtual void OnTrapActivated()
    {
        foreach (var occupant in occupants.ToArray())
            TryHit(occupant);
    }

    protected virtual void OnTrapDeactivated()
    {
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        occupants.Add(other);
        OnOccupantEntered(other);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        occupants.Remove(other);
        OnOccupantExited(other);
    }

    protected virtual void OnOccupantEntered(Collider2D other)
    {
        if (isActive) TryHit(other);
    }

    protected virtual void OnOccupantExited(Collider2D other)
    {
        hitThisCycle.Remove(other);
    }

    protected virtual void TryHit(Collider2D other)
    {
        if (!hitThisCycle.Add(other)) return; // already hit this cycle

        if (other.CompareTag("Player"))
            other.GetComponent<PlayerHandler>()?.TakeDamage(ScaledDamage);
        else if (other.CompareTag("Enemy"))
            other.GetComponent<EnemyHandler>()?.TakeDamage(ScaledDamage);
    }
}
