using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerHandler : MonoBehaviour
{

    private PlayerControls playerControls;
    public PlayerControls Controls
    {
        get
        {
            if (playerControls == null)
                playerControls = new PlayerControls();
            return playerControls;
        }
    }

    [SerializeField] private Animator animator;
    [SerializeField] private Rigidbody2D rigidbody;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Collider2D playerCollider;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float dashSpeed = 10f;
    [SerializeField] private float dashDistance = 1f;
    [SerializeField] private float dashPassthroughOverrun = 0.5f;
    [SerializeField] private float dashCooldown = 1f;
    [SerializeField] private float dashCooldownTimer = 0f;
    [SerializeField] private LayerMask dashPassThrough;

    private float dashDuration => dashDistance / dashSpeed;
    private bool isDashing = false;
    private float dashTimer = 0f;
    private int dashCharges;
    private bool queuedDash = false;
    private bool pendingPassthroughOverrun = false;
    private Vector2 facingDirection = Vector2.right;
    private readonly List<Collider2D> dashOverlapResults = new();
    private readonly Dictionary<object, DotSource> activeDots = new();
    private int enemyLayer = -1;
    bool inputLocked;

    private sealed class DotSource
    {
        public float damage;
        public float interval;
        public float nextTickTime;
    }

    public bool IsDashing => isDashing;

    public event Action<float> OnPlayerHit;

    public void SetInputLocked(bool locked)
    {
        inputLocked = locked;
        if (locked)
        {
            Controls.Player.Disable();
            if (rigidbody != null) rigidbody.linearVelocity = Vector2.zero;
        }
        else
        {
            Controls.Player.Enable();
        }
    }

    int MaxDashCharges =>
        RelicManager.Instance != null && RelicManager.Instance.Has(RelicId.ExtraDash) ? 2 : 1;

    private LayerMask ActiveDashExcludeLayers
    {
        get
        {
            LayerMask mask = dashPassThrough;
            if (enemyLayer >= 0)
                mask |= 1 << enemyLayer;
            return mask;
        }
    }

    private void Awake()
    {
        _ = Controls;
        if (playerCollider == null)
            playerCollider = GetComponent<Collider2D>();
        enemyLayer = LayerMask.NameToLayer("Enemy");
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
        if (inputLocked)
            return;

        if (playerControls.Player.CycleItem.WasPressedThisFrame())
            ItemInventory.Instance?.CycleSelected();

        if (playerControls.Player.UseItem.WasPressedThisFrame())
            ItemInventory.Instance?.TryUseSelected(transform);


        Vector2 moveDirection = playerControls.Player.Move.ReadValue<Vector2>();
        if (moveDirection.magnitude > 0.1f)
        {
            facingDirection = moveDirection.normalized;
            UpdateSpriteFacing();
        }
        if (playerControls.Player.Dash.WasPressedThisFrame() && dashCharges > 0)
        {
            if (isDashing)
            {
                queuedDash = true;
            }
            else
            {
                Dash();
            }
        }

        if (isDashing)
        {
            dashTimer -= Time.deltaTime;
            ApplyDashMotion();
            if (dashTimer <= 0f)
                FinishDash();
            return;
        }

        rigidbody.linearVelocity = moveDirection.normalized * moveSpeed;

        if (dashCooldownTimer > 0f)
        {
            dashCooldownTimer -= Time.deltaTime;
            if (dashCooldownTimer <= 0f)
                RefillDashCharges();
        }

        ApplyActiveDots();
    }

    public void ApplyDot(object source, float damagePerTick, float interval)
    {
        if (source == null || interval <= 0f) return;

        bool isNew = !activeDots.ContainsKey(source);
        activeDots[source] = new DotSource
        {
            damage = damagePerTick,
            interval = interval,
            nextTickTime = Time.time + interval
        };

        // Immediate first tick, same pattern as melee latch.
        if (isNew)
            TakeDamage(damagePerTick);
    }

    public void ClearDot(object source)
    {
        if (source == null) return;
        activeDots.Remove(source);
    }

    private void ApplyActiveDots()
    {
        if (activeDots.Count == 0) return;

        float now = Time.time;
        foreach (DotSource dot in activeDots.Values)
        {
            if (now < dot.nextTickTime) continue;
            TakeDamage(dot.damage);
            dot.nextTickTime = now + dot.interval;
        }
    }

    private void Dash()
    {
        if (dashCharges <= 0) return;
        dashCharges--;
        isDashing = true;
        dashTimer = dashDuration;
        pendingPassthroughOverrun = false;
        animator.SetTrigger("Dash");
        ApplyDashMotion();
    }

    private void FinishDash()
    {
        if (queuedDash)
        {
            queuedDash = false;
            Dash();
            return;
        }

        // Keep dashing through enemies (or other passthrough layers) until clear.
        if (IsOverlappingDashPassthrough())
        {
            pendingPassthroughOverrun = true;
            ApplyDashMotion();
            return;
        }

        // Short continue after exiting the enemy so the dash doesn't die on the far edge.
        if (pendingPassthroughOverrun)
        {
            pendingPassthroughOverrun = false;
            dashTimer = dashPassthroughOverrun / dashSpeed;
            ApplyDashMotion();
            return;
        }

        isDashing = false;
        dashTimer = 0f;
        rigidbody.excludeLayers = 0;
        if (dashCharges <= 0)
            dashCooldownTimer = dashCooldown;
    }

    private void ApplyDashMotion()
    {
        rigidbody.linearVelocity = facingDirection.normalized * dashSpeed;
        rigidbody.excludeLayers = ActiveDashExcludeLayers;
    }

    private bool IsOverlappingDashPassthrough()
    {
        if (playerCollider == null)
            return false;

        LayerMask mask = ActiveDashExcludeLayers;
        if (mask == 0)
            return false;

        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(mask);
        filter.useTriggers = true;
        filter.useLayerMask = true;

        dashOverlapResults.Clear();
        playerCollider.Overlap(filter, dashOverlapResults);
        return dashOverlapResults.Count > 0;
    }

    void RefillDashCharges() => dashCharges = MaxDashCharges;

    private void UpdateSpriteFacing()
    {
        if (spriteRenderer == null || Mathf.Abs(facingDirection.x) < 0.01f)
            return;
        spriteRenderer.flipX = facingDirection.x < 0f;
    }

    public void TakeDamage(float damage, bool playHitReaction = true)
    {
        if (isDashing)
            return;

        OnPlayerHit?.Invoke(damage);
        if (!playHitReaction)
            return;

        animator.SetTrigger("Hit");
        SoundManager.Instance.Play("PlayerHit", 1f, false);
        rigidbody.linearVelocity = Vector2.zero;
    }
}
