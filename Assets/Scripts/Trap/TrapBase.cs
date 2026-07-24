using UnityEngine;

public class TrapBase : MonoBehaviour
{
    [SerializeField] private Timekeeper timekeeper;
    [SerializeField] private float damage = 10f;
    [SerializeField] private bool isActive = false;
    [SerializeField] private float timeToActivate = 1f;

    private void Update()
    {

    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            other.GetComponent<PlayerHandler>().TakeDamage(damage);
        }

        if (other.CompareTag("Enemy"))
        {
            other.GetComponent<EnemyHandler>().TakeDamage(damage);
        }
    }
}
