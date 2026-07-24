using UnityEngine;
using System;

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

    public event Action<float> OnPlayerHit;

    private void Awake()
    {
        playerControls = new PlayerControls();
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
        if (isDashing)
        {
            return;
        }
        Vector2 moveDirection = playerControls.Player.Move.ReadValue<Vector2>();
        rigidbody.linearVelocity = moveDirection * moveSpeed;

        if (playerControls.Player.Dash.WasPressedThisFrame() && dashCooldownTimer <= 0f)
        {
            Dash(moveDirection);
        }

        if (dashCooldownTimer > 0f)
        {
            dashCooldownTimer -= Time.deltaTime;
        }
    }

    private void Dash(Vector2 moveDirection)
    {
        isDashing = true;
        animator.SetTrigger("Dash");
        rigidbody.linearVelocity = moveDirection * dashSpeed;
    }

    private void EndDash()
    {
        isDashing = false;
        dashCooldownTimer = dashCooldown;
    }

    public void TakeDamage(float damage)
    {
        OnPlayerHit?.Invoke(damage);
        animator.SetTrigger("Hit");
        rigidbody.linearVelocity = Vector2.zero;
        rigidbody.linearVelocity = Vector2.zero;
    }
}