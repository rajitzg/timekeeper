using UnityEngine;

public class LockedDoor : MonoBehaviour, IUnlockable
{
    [SerializeField] float useRadius = 1.5f;
    [SerializeField] Collider2D doorCollider;
    [SerializeField] GameObject visualRoot;

    public bool IsLocked { get; private set; } = true;

    void OnEnable() => ItemEvents.KeyUsed += OnKeyUsed;
    void OnDisable() => ItemEvents.KeyUsed -= OnKeyUsed;

    void OnKeyUsed(ItemUseAttempt attempt)
    {
        if (attempt.Success || !IsLocked || attempt.User == null) return;
        if (Vector2.Distance(attempt.User.position, transform.position) > useRadius) return;
        Unlock();
        attempt.Success = true;
    }

    public void Unlock()
    {
        if (!IsLocked) return;
        IsLocked = false;
        if (doorCollider != null) doorCollider.enabled = false;
        if (visualRoot != null) visualRoot.SetActive(false);
        else gameObject.SetActive(false);
    }
}
