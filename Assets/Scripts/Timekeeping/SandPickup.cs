using UnityEngine;

public class SandPickup : MonoBehaviour
{
    [SerializeField] private int amount = 1;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        Debug.Log($"Picked up {amount} sand");
        GameManager.Instance.AddSand(amount);
        Destroy(gameObject);
    }
}