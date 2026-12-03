using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Health))]
public class PlayerController : MonoBehaviour
{
    [Header("Di chuyển")]
    public float moveSpeed = 6f;

    [Header("Nhảy")]
    public float jumpHeight = 3f;                       // đơn vị
    [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.5f;
    public float coyoteTime = 0.1f;                     // nhảy muộn sau khi rời mép
    public float jumpBufferTime = 0.1f;                 // nhớ phím nhảy bấm sớm

    [Header("Lướt")]
    public float dashDistance = 3f;
    public float dashDuration = 0.18f;
    public float dashCooldown = 1f;
    public float dashInvincibleTime = 0.15f;
    public float dashStrikeWindow = 0.25f;

    [Header("Kiểm tra chạm đất")]
    public Transform groundCheck;
    public Vector2 groundCheckSize = new Vector2(0.6f, 0.2f);
    public LayerMask groundLayer;

    [Header("Hình ảnh")]
    public Transform visual;                            // con chứa sprite, lật trái/phải
    public Animator animator;                           // điều khiển trạng thái Idle, Run, Jump, Fall, Dash

    public int FacingDir { get; private set; } = 1;    // 1 = phải, -1 = trái
    public bool IsGrounded { get; private set; }
    public bool IsDashing { get; private set; }
    public bool CanTurn { get; set; } = true;           // PlayerCombat khóa khi đang đánh
    public bool ActionLocked { get; set; }
    public float MoveMultiplier { get; set; } = 1f;     // PlayerCombat giảm khi đang đánh
    public float ExternalSpeedX { get; set; }           // RiverCurrentZone đẩy ngang nhẹ khi chạm đất
    public bool CanDashStrike => !IsDashing && Time.time <= dashStrikeUntil;
    public event Action OnJump;
    public event Action OnDash;

    static readonly int HashSpeed = Animator.StringToHash("Speed");
    static readonly int HashVelocityY = Animator.StringToHash("VelocityY");
    static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
    static readonly int HashIsDashing = Animator.StringToHash("IsDashing");
    static readonly int HashJump = Animator.StringToHash("Jump");
    static readonly int HashDash = Animator.StringToHash("Dash");
    static readonly int HashLand = Animator.StringToHash("Land");
    static readonly int HashHurt = Animator.StringToHash("Hurt");
    static readonly int HashDeath = Animator.StringToHash("Death");

    Rigidbody2D rb;
    Health health;
    PlayerModifiers modifiers;
    PlayerStatusTracker statusTracker;
    GameControls controls;
    float moveInput, coyoteCounter, jumpBufferCounter, dashCooldownTimer, controlLockTimer;
    float baseVisualScaleX = 1f;
    float dashStrikeUntil = -10f;
    float jumpSuppressUntilUnscaled = -10f;
    bool wasGrounded = true;
    float baseGravityScale = 3f;

    float EffectiveMoveSpeed => moveSpeed
        * (modifiers != null ? modifiers.EffectiveMoveSpeedMultiplier : 1f)
        * (statusTracker != null ? statusTracker.CombinedMoveSpeedMultiplier : 1f);
    float EffectiveDashCooldown => dashCooldown * (modifiers != null ? modifiers.EffectiveDashCooldownMultiplier : 1f);

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb != null) baseGravityScale = rb.gravityScale;
        health = GetComponent<Health>();
        modifiers = GetComponent<PlayerModifiers>();
        statusTracker = GetComponent<PlayerStatusTracker>();
        controls = new GameControls();
        if (visual != null)
            baseVisualScaleX = Mathf.Max(0.01f, Mathf.Abs(visual.localScale.x));
        if (animator == null && visual != null)
            animator = visual.GetComponentInChildren<Animator>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    void OnEnable()
    {
        controls.Player.Enable();
        health.OnDamaged += HandleDamaged;
        health.OnDeath += HandleDeath;
    }

    void OnDisable()
    {
        controls.Player.Disable();
        health.OnDamaged -= HandleDamaged;
        health.OnDeath -= HandleDeath;
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        controlLockTimer -= Time.deltaTime;
        bool canAct = !IsDashing && !health.IsDead && controlLockTimer <= 0f && !ActionLocked;

        // --- Di chuyển ngang và hướng nhìn ---
        moveInput = canAct ? controls.Player.Move.ReadValue<float>() : 0f;
        if (canAct && CanTurn && Mathf.Abs(moveInput) > 0.01f)
            FacingDir = moveInput > 0f ? 1 : -1;
        if (visual != null)
            visual.localScale = new Vector3(FacingDir * baseVisualScaleX, visual.localScale.y, 1f);

        // --- Kiểm tra chạm đất ---
        bool touching = groundCheck != null && Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, groundLayer);
        IsGrounded = touching && rb.linearVelocity.y <= 0.01f;
        if (!wasGrounded && IsGrounded && animator != null)
            animator.SetTrigger(HashLand);
        wasGrounded = IsGrounded;
        coyoteCounter = IsGrounded ? coyoteTime : coyoteCounter - Time.deltaTime;

        // --- Nhảy ---
        if (Time.unscaledTime < jumpSuppressUntilUnscaled)
            jumpBufferCounter = 0f;
        else if (controls.Player.Jump.WasPressedThisFrame())
            jumpBufferCounter = jumpBufferTime;
        else
            jumpBufferCounter -= Time.deltaTime;

        if (canAct && jumpBufferCounter > 0f && coyoteCounter > 0f) Jump();

        // nhả phím sớm thì nhảy thấp hơn
        if (controls.Player.Jump.WasReleasedThisFrame() && rb.linearVelocity.y > 0f)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);

        // --- Lướt ---
        dashCooldownTimer -= Time.deltaTime;
        if (canAct && controls.Player.Dash.WasPressedThisFrame() && dashCooldownTimer <= 0f)
            StartCoroutine(Dash());

        UpdateAnimator(canAct);
    }

    void UpdateAnimator(bool canAct)
    {
        if (animator == null) return;
        float animSpeed = canAct ? Mathf.Abs(moveInput * EffectiveMoveSpeed * MoveMultiplier) : 0f;
        animator.SetFloat(HashSpeed, animSpeed);
        animator.SetFloat(HashVelocityY, rb.linearVelocity.y);
        animator.SetBool(HashIsGrounded, IsGrounded);
        animator.SetBool(HashIsDashing, IsDashing);
    }

    void FixedUpdate()
    {
        if (IsDashing || controlLockTimer > 0f) return;
        float extX = IsGrounded ? ExternalSpeedX : 0f;
        rb.linearVelocity = new Vector2(moveInput * EffectiveMoveSpeed * MoveMultiplier + extX, rb.linearVelocity.y);
    }

    void Jump()
    {
        // v = sqrt(2 * g * h) để nhảy đúng độ cao jumpHeight
        float g = Mathf.Abs(Physics2D.gravity.y) * rb.gravityScale;
        float v = Mathf.Sqrt(2f * g * jumpHeight);
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, v);
        coyoteCounter = 0f;
        jumpBufferCounter = 0f;
        if (animator != null)
        {
            animator.ResetTrigger(HashLand);
            animator.SetTrigger(HashJump);
        }
        OnJump?.Invoke();
    }

    IEnumerator Dash()
    {
        IsDashing = true;
        dashCooldownTimer = EffectiveDashCooldown;
        OnDash?.Invoke();
        health.SetInvincible(dashInvincibleTime);
        if (animator != null)
        {
            animator.SetBool(HashIsDashing, true);
            animator.SetTrigger(HashDash);
        }

        float savedGravity = rb.gravityScale;
        rb.gravityScale = 0f;
        rb.linearVelocity = new Vector2(FacingDir * dashDistance / dashDuration, 0f);

        yield return new WaitForSeconds(dashDuration);

        rb.gravityScale = savedGravity;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        IsDashing = false;
        dashStrikeUntil = Time.time + dashStrikeWindow;
        if (animator != null)
            animator.SetBool(HashIsDashing, false);
    }

    public void ConsumeDashStrike() => dashStrikeUntil = -10f;

    /// <summary>Cho phép kích hoạt Lướt bằng script/test khi không bị khóa điều khiển.</summary>
    public bool TryDash()
    {
        if (IsDashing || health == null || health.IsDead || controlLockTimer > 0f || ActionLocked || dashCooldownTimer > 0f)
            return false;
        StartCoroutine(Dash());
        return true;
    }

    public void ResetAfterRespawn()
    {
        StopAllCoroutines();
        IsDashing = false;
        ActionLocked = false;
        CanTurn = true;
        MoveMultiplier = 1f;
        ExternalSpeedX = 0f;
        controlLockTimer = 0f;
        dashCooldownTimer = 0f;
        jumpBufferCounter = 0f;
        coyoteCounter = 0f;
        dashStrikeUntil = -10f;
        if (rb != null)
        {
            rb.gravityScale = baseGravityScale;
            rb.linearVelocity = Vector2.zero;
        }
        if (animator != null)
        {
            animator.Rebind();
            animator.Update(0f);
        }
    }

    public void SuppressJump(float unscaledSeconds = 0.15f)
    {
        jumpBufferCounter = 0f;
        jumpSuppressUntilUnscaled = Mathf.Max(jumpSuppressUntilUnscaled, Time.unscaledTime + unscaledSeconds);
    }

    public void ApplyForwardImpulse(float speedX)
    {
        if (rb != null)
            rb.linearVelocity = new Vector2(FacingDir * speedX, rb.linearVelocity.y);
    }

    void HandleDamaged(int damage, Vector2 knockback)
    {
        controlLockTimer = 0.2f;              // mất điều khiển một chút khi bị đẩy
        rb.linearVelocity = knockback;
        if (animator != null && !health.IsDead)
            animator.SetTrigger(HashHurt);
    }

    void HandleDeath()
    {
        rb.linearVelocity = Vector2.zero;
        if (animator != null)
            animator.SetTrigger(HashDeath);
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
    }
}
