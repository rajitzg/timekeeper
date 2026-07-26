using UnityEngine;

[RequireComponent(typeof(EnemyHandler))]
public class BossOutcome : MonoBehaviour
{
    EnemyHandler enemy;

    void Awake() => enemy = GetComponent<EnemyHandler>();

    void OnEnable() => enemy.OnEnemyDestroyed += HandleBossDefeated;
    void OnDisable() => enemy.OnEnemyDestroyed -= HandleBossDefeated;

    void HandleBossDefeated()
    {
        var timekeeper = FindFirstObjectByType<Timekeeper>();
        timekeeper?.Stop();
        SoundManager.Instance?.StopLevelAudio();

        var player = FindFirstObjectByType<PlayerHandler>();
        player?.SetInputLocked(true);

        if (GUIManager.Instance != null)
            GUIManager.Instance.SetPage("Win");
        else
            Debug.LogError("BossOutcome: GUIManager missing.");
    }
}
