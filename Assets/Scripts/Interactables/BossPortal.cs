using UnityEngine;

public class BossPortal : MonoBehaviour, IUnlockable
{
    [SerializeField] float useRadius = 1.5f;
    [SerializeField] GameObject visualRoot;
    [SerializeField] string unlockSfxName = "Door Unlock";

    public bool IsLocked { get; private set; } = true;

    void OnEnable() => ItemEvents.BossKeyUsed += OnBossKeyUsed;
    void OnDisable() => ItemEvents.BossKeyUsed -= OnBossKeyUsed;

    void OnBossKeyUsed(ItemUseAttempt attempt)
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
        if (!string.IsNullOrEmpty(unlockSfxName))
            SoundManager.Instance?.Play(unlockSfxName, 0.7f, true);
        if (visualRoot != null)
            visualRoot.SetActive(false);

        if (GameManager.Instance == null)
        {
            Debug.LogError("BossPortal: GameManager missing.", this);
            return;
        }
        GameManager.Instance.EnterBossScene();
    }
}
