using UnityEngine;

public enum PickupKind
{
    Sand = 0,
    Relic = 1,
    Item = 2
}

public class Pickup : MonoBehaviour
{
    [SerializeField] PickupKind kind;
    [SerializeField] IntRange sandAmountRange = new(1, 1);
    [SerializeField] RelicId relicId;
    [SerializeField] ItemId itemId;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        bool collected = kind switch
        {
            PickupKind.Sand => TryCollectSand(),
            PickupKind.Relic => RelicManager.Instance != null && RelicManager.Instance.Collect(relicId),
            PickupKind.Item => ItemInventory.Instance != null && ItemInventory.Instance.TryAdd(itemId),
            _ => false
        };

        if (collected)
            Destroy(gameObject);
    }

    bool TryCollectSand()
    {
        if (GameManager.Instance == null) return false;
        GameManager.Instance.AddSand(sandAmountRange.Sample(GameManager.Instance.random));
        return true;
    }
}
