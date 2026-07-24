using UnityEngine;

public class SplitProjectile : ProjectileBase
{
    [SerializeField] public int numSplit;
    [SerializeField] public float splitArc;
    [SerializeField] public float splitSpeed;
    public ProjectileBase projectileSplit;

    private Vector3 originalVel;
    
    void OnDestroy()
    {
        // Scene unload / play-mode exit also calls OnDestroy; don't spawn then.
        if (!gameObject.scene.isLoaded)
        {
            return;
        }

        Split();
    }

    protected override void Update()
    {
        if (Time.time >= timeoutTime)
        {
            Destroy(gameObject);
        }
        originalVel = rb.linearVelocity;
    }

    private void Split()
    {
        for (int i = 0; i < numSplit; i++)
        {
            ProjectileBase newProjectile = Instantiate(
                projectileSplit,
                transform.position,
                transform.rotation
            );

            newProjectile.transform.Rotate(0, 0, splitArc * i / (numSplit - 1) - splitArc / 2, Space.Self);

            newProjectile.SetPlayerAsShooter();

            Rigidbody2D newRB = newProjectile.GetComponent<Rigidbody2D>();

            if (newRB != null)
            {
                newRB.linearVelocity = newProjectile.transform.up * splitSpeed + originalVel;
            }
        }
    }
}