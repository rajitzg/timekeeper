using System.Linq;
using UnityEngine;

/// <summary>
/// Trap that applies discrete damage ticks while active and overlapping a target.
/// Uses <see cref="TrapBase"/>'s damage field as damage-per-tick.
/// </summary>
public class DotTrap : TrapBase
{
    [SerializeField] private float tickInterval = 0.5f;

    protected override void OnTrapActivated()
    {
        foreach (var occupant in Occupants.ToArray())
            ApplyDotTo(occupant);
    }

    protected override void OnTrapDeactivated()
    {
        foreach (var occupant in Occupants.ToArray())
            ClearDotFrom(occupant);
    }

    protected override void OnOccupantEntered(Collider2D other)
    {
        if (IsActive)
            ApplyDotTo(other);
    }

    protected override void OnOccupantExited(Collider2D other)
    {
        ClearDotFrom(other);
    }

    private void OnDestroy()
    {
        foreach (var occupant in Occupants.ToArray())
            ClearDotFrom(occupant);
    }

    private void ApplyDotTo(Collider2D other)
    {
        if (other == null) return;

        float tickDamage = ScaledDamage;
        if (other.CompareTag("Player"))
            other.GetComponent<PlayerHandler>()?.ApplyDot(this, tickDamage, tickInterval);
        else if (other.CompareTag("Enemy"))
            other.GetComponent<EnemyHandler>()?.ApplyDot(this, tickDamage, tickInterval);
    }

    private void ClearDotFrom(Collider2D other)
    {
        if (other == null) return;

        if (other.CompareTag("Player"))
            other.GetComponent<PlayerHandler>()?.ClearDot(this);
        else if (other.CompareTag("Enemy"))
            other.GetComponent<EnemyHandler>()?.ClearDot(this);
    }
}
