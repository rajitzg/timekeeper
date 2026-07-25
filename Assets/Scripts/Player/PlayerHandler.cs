using System;
using UnityEngine;

public class PlayerHandler : MonoBehaviour
{

    private PlayerControls playerControls;
    [SerializeField] private Animator animator;
    [SerializeField] private Rigidbody2D rigidbody;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float dashSpeed = 10f;
    [SerializeField] private float dashCooldown = 1f;
    [SerializeField] private float dashCooldownTimer = 0f;
    private bool isDashing = false;
    private int dashCharges;

    public event Action<float> OnPlayerHit;

    int MaxDashCharges =>
        RelicManager.Instance != null && RelicManager.Instance.Has(RelicId.ExtraDash) ? 2 : 1;

    private void Awake()
    {
        playerControls = new PlayerControls();
    }

    private void Start()
    {
        RefillDashCharges();
    }

    private void OnEnable()
    {
        playerControls.Enable();
    }

    private void OnDisable()
    {
        playerControls.Disable();
    }

    private void Update()
    {
        if (playerControls.Player.CycleItem.WasPressedThisFrame())
            ItemInventory.Instance?.CycleSelected();

        if (playerControls.Player.UseItem.WasPressedThisFrame())
            ItemInventory.Instance?.TryUseSelected(transform);

        if (isDashing)
        {
            return;
        }
        Vector2 moveDirection = playerControls.Player.Move.ReadValue<Vector2>();
        rigidbody.linearVelocity = moveDirection * moveSpeed;

        if (playerControls.Player.Dash.WasPressedThisFrame() && dashCharges > 0)
        {
            Dash(moveDirection);
        }

        if (dashCooldownTimer > 0f)
        {
            dashCooldownTimer -= Time.deltaTime;
            if (dashCooldownTimer <= 0f)
                RefillDashCharges();
        }
    }

    private void Dash(Vector2 moveDirection)
    {
        dashCharges--;
        isDashing = true;
        animator.SetTrigger("Dash");
        rigidbody.linearVelocity = moveDirection * dashSpeed;
    }

    private void EndDash()
    {
        isDashing = false;
        if (dashCharges <= 0)
            dashCooldownTimer = dashCooldown;
    }

    void RefillDashCharges() => dashCharges = MaxDashCharges;

    public void TakeDamage(float damage)
    {
        OnPlayerHit?.Invoke(damage);
        animator.SetTrigger("Hit");
        rigidbody.linearVelocity = Vector2.zero;
        rigidbody.linearVelocity = Vector2.zero;
    }
}
