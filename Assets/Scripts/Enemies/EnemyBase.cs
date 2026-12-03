using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum EnemyState { Idle, Chase, Retreat, Attack, Cooldown, Hurt, Stun, Dead }

[RequireComponent(typeof(Rigidbody2D), typeof(Health))]
public abstract class EnemyBase : MonoBehaviour
{
    [Header("Cấu hình & Override")]
    public EnemyData data;
    [Tooltip("Bật nếu muốn giữ maxHealth và armor chỉnh riêng trên component Health của quái này thay vì dùng mặc định từ EnemyData.")]
    public bool overrideHealthStats = false;

    [Header("Môi trường & Tham chiếu")]
    public LayerMask groundLayer;
    public LayerMask playerLayer;
    public Transform visual;        // con chứa sprite, lật trái/phải
    public Transform ledgeCheck;    // con của Visual, đặt phía trước và thấp hơn chân
    public float ledgeProbeX = 0.6f;
    public float ledgeProbeDepth = 1.2f;
    public Animator animator;

    [HideInInspector] public float healthMultiplier = 1f;

    public EnemyState State { get; private set; }
    public event Action<EnemyBase> Died;

    static readonly int HashSpeed = Animator.StringToHash("Speed");
    static readonly int HashIsAttacking = Animator.StringToHash("IsAttacking");
    static readonly int HashIsHurt = Animator.StringToHash("IsHurt");
    static readonly int HashIsDead = Animator.StringToHash("IsDead");
    static readonly int HashAttack = Animator.StringToHash("Attack");
    static readonly int HashHurt = Animator.StringToHash("Hurt");
    static readonly int HashDead = Animator.StringToHash("Dead");

    protected Rigidbody2D rb;
    protected Health health;
    protected SpriteRenderer sprite;
    protected Color baseColor;
    protected int facing = 1;

    Transform player;
    Health playerHealth;
    float stateTimer;
    protected bool inAggro;
    protected Coroutine attackCo;
    int consecutiveHurtHits;
    float lastHurtTime = -10f;
    float stunImmuneUntil = -10f;
    float stunDuration;
    StunHaloVfx stunHalo;
    bool spawnGraceActive;
    Collider2D[] solidBodyColliders;

    static readonly List<Collider2D> ActiveSolidEnemyColliders = new List<Collider2D>();

    protected float StateTime => stateTimer;
    protected bool PlayerAlive => player != null && (playerHealth == null || !playerHealth.IsDead);
    protected float DX => player != null ? player.position.x - transform.position.x : 0f;
    protected float DY => player != null ? player.position.y - transform.position.y : 0f;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<Health>();
        sprite = visual != null ? visual.GetComponentInChildren<SpriteRenderer>() : GetComponentInChildren<SpriteRenderer>();
        if (sprite != null) baseColor = sprite.color;
        if (animator == null && visual != null)
            animator = visual.GetComponentInChildren<Animator>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        stunHalo = GetComponentInChildren<StunHaloVfx>(true);
    }

    protected virtual void Start()
    {
        ApplyHealthConfig(resetCurrentHealth: true);
        health.OnDamaged += HandleDamaged;
        health.OnDeath += HandleDeath;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            playerHealth = p.GetComponent<Health>();
        }
        SetupBodyCollisionIgnores(p);
        ChangeState(EnemyState.Idle);
    }

    void SetupBodyCollisionIgnores(GameObject playerObj)
    {
        Collider2D[] allCols = GetComponents<Collider2D>();
        var solidList = new List<Collider2D>(allCols.Length);
        for (int i = 0; i < allCols.Length; i++)
        {
            if (allCols[i] != null && !allCols[i].isTrigger)
                solidList.Add(allCols[i]);
        }
        solidBodyColliders = solidList.ToArray();
        if (solidBodyColliders.Length == 0) return;

        if (playerObj != null)
        {
            Collider2D[] playerCols = playerObj.GetComponents<Collider2D>();
            for (int i = 0; i < solidBodyColliders.Length; i++)
            {
                for (int j = 0; j < playerCols.Length; j++)
                {
                    if (playerCols[j] != null && !playerCols[j].isTrigger)
                        Physics2D.IgnoreCollision(solidBodyColliders[i], playerCols[j], true);
                }
            }
        }

        for (int k = ActiveSolidEnemyColliders.Count - 1; k >= 0; k--)
        {
            Collider2D other = ActiveSolidEnemyColliders[k];
            if (other == null)
            {
                ActiveSolidEnemyColliders.RemoveAt(k);
                continue;
            }
            for (int i = 0; i < solidBodyColliders.Length; i++)
            {
                if (solidBodyColliders[i] != other)
                    Physics2D.IgnoreCollision(solidBodyColliders[i], other, true);
            }
        }

        for (int i = 0; i < solidBodyColliders.Length; i++)
        {
            if (!ActiveSolidEnemyColliders.Contains(solidBodyColliders[i]))
                ActiveSolidEnemyColliders.Add(solidBodyColliders[i]);
        }
    }

    /// <summary>
    /// Áp dụng chỉ số sinh tồn chuẩn từ EnemyData sang Health (trừ khi bật overrideHealthStats).
    /// </summary>
    protected void ApplyHealthConfig(bool resetCurrentHealth)
    {
        if (health == null) health = GetComponent<Health>();
        if (health == null) return;

        health.hurtInvincibleTime = 0f;   // kẻ thù không bất tử sau mỗi đòn, để combo trúng liên tục
        health.flickerWhenHurt = false;

        if (!overrideHealthStats)
        {
            if (data != null)
            {
                health.maxHealth = Mathf.Max(1, Mathf.RoundToInt(data.maxHealth * healthMultiplier));
                health.armor = Mathf.Max(0, data.armor);
            }
            else if (Application.isPlaying)
            {
                Debug.LogWarning($"[{name}] Chưa gán EnemyData, đang dùng Health cấu hình trực tiếp trên GameObject.", this);
            }
        }

        if (resetCurrentHealth)
            health.ResetHealth();
    }

#if UNITY_EDITOR
    protected virtual void OnValidate()
    {
        if (!overrideHealthStats && data != null)
            SyncHealthFromConfig();
    }

    /// <summary>
    /// Đồng bộ hiển thị maxHealth và armor trên component Health theo EnemyData ngay trong Editor.
    /// </summary>
    [ContextMenu("Đồng bộ chỉ số từ EnemyData")]
    public void SyncHealthFromConfig()
    {
        if (data == null || overrideHealthStats) return;
        Health h = GetComponent<Health>();
        if (h == null) return;

        int targetHp = Mathf.Max(1, data.maxHealth);
        int targetArmor = Mathf.Max(0, data.armor);
        if (h.maxHealth == targetHp && h.armor == targetArmor) return;

        Undo.RecordObject(h, "Sync Health From EnemyData");
        h.maxHealth = targetHp;
        h.armor = targetArmor;
        EditorUtility.SetDirty(h);
    }
#endif

    void OnDestroy()
    {
        if (solidBodyColliders != null)
        {
            for (int i = 0; i < solidBodyColliders.Length; i++)
                ActiveSolidEnemyColliders.Remove(solidBodyColliders[i]);
        }
        if (health == null) return;
        health.OnDamaged -= HandleDamaged;
        health.OnDeath -= HandleDeath;
    }

    // ---------- Máy trạng thái ----------
    void Update()
    {
        if (State == EnemyState.Dead || player == null || data == null) return;
        stateTimer += Time.deltaTime;

        switch (State)
        {
            case EnemyState.Idle:
                if (!spawnGraceActive && stateTimer >= data.idleTime) ChangeState(EnemyState.Chase);
                break;
            case EnemyState.Chase:
                UpdateChase();
                break;
            case EnemyState.Retreat:
                UpdateRetreat();
                break;
            case EnemyState.Cooldown:
                if (stateTimer >= data.cooldown) ChangeState(EnemyState.Chase);
                break;
            case EnemyState.Hurt:
                if (stateTimer >= data.hurtStun) ChangeState(EnemyState.Chase);
                break;
            case EnemyState.Stun:
                if (stateTimer >= stunDuration)
                {
                    EndStun();
                    ChangeState(EnemyState.Chase);
                }
                break;
            // Attack: coroutine AttackRoutine tự điều khiển và chuyển sang Cooldown khi xong
        }

        if (animator != null)
        {
            bool movingState = State != EnemyState.Dead && State != EnemyState.Stun && State != EnemyState.Hurt
                            && (State == EnemyState.Chase || State == EnemyState.Retreat);
            animator.SetFloat(HashSpeed, movingState ? Mathf.Abs(rb.linearVelocity.x) : 0f);
        }
    }

    protected virtual void UpdateChase()
    {
        if (!PlayerAlive) { inAggro = false; return; }

        float dx = DX;
        float dy = DY;
        inAggro = Mathf.Abs(dx) <= data.aggroRange;
        FaceTarget();

        if (Mathf.Abs(dx) <= data.attackRange && Mathf.Abs(dy) <= 1.5f)
            ChangeState(EnemyState.Attack);
    }

    protected virtual void UpdateRetreat() { }

    void FixedUpdate()
    {
        if (data == null) return;
        switch (State)
        {
            case EnemyState.Chase:
                FixedChase();
                break;
            case EnemyState.Retreat:
                FixedRetreat();
                break;
            case EnemyState.Idle:
            case EnemyState.Cooldown:
                Stop();
                break;
            case EnemyState.Stun:
                if (rb != null && Mathf.Abs(rb.linearVelocity.y) < 0.15f)
                    MoveX(Mathf.MoveTowards(rb.linearVelocity.x, 0f, 22f * Time.fixedDeltaTime));
                break;
        }
    }

    protected virtual void FixedChase()
    {
        float vx = (inAggro && GroundAhead(facing)) ? facing * data.moveSpeed : 0f;
        MoveX(vx);
    }

    protected virtual void FixedRetreat() { }

    protected bool GroundAhead(int dir)
    {
        if (ledgeCheck != null && dir == facing)
            return Physics2D.OverlapCircle(ledgeCheck.position, 0.15f, groundLayer);
        if (groundLayer == 0) return true;
        Vector2 origin = (Vector2)transform.position + new Vector2(dir * ledgeProbeX, 0f);
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, ledgeProbeDepth, groundLayer);
        return hit.collider != null;
    }

    protected bool WallAhead(int dir, float dist = 0.85f)
    {
        if (groundLayer == 0) return false;
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.right * dir, dist, groundLayer);
        return hit.collider != null;
    }

    protected void FaceTarget()
    {
        if (player == null) return;
        facing = DX >= 0f ? 1 : -1;
        if (visual != null)
            visual.localScale = new Vector3(facing * Mathf.Abs(visual.localScale.x), visual.localScale.y, 1f);
    }

    protected void MoveX(float vx) => rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
    protected void Stop() => rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

    protected void ChangeState(EnemyState next)
    {
        State = next;
        stateTimer = 0f;
        if (animator != null)
        {
            animator.SetBool(HashIsAttacking, next == EnemyState.Attack);
            animator.SetBool(HashIsHurt, next == EnemyState.Hurt || next == EnemyState.Stun);
            animator.SetBool(HashIsDead, next == EnemyState.Dead);
            if (next == EnemyState.Attack) animator.SetTrigger(HashAttack);
            else if (next == EnemyState.Hurt) animator.SetTrigger(HashHurt);
        }
        if (next == EnemyState.Attack) attackCo = StartCoroutine(RunAttack());
    }

    public bool ApplyStun(float duration = 1.4f)
    {
        if (State == EnemyState.Dead || (data != null && data.hyperArmor)) return false;
        spawnGraceActive = false;
        if (hitFlashCo != null) { StopCoroutine(hitFlashCo); hitFlashCo = null; }
        if (attackCo != null) { StopCoroutine(attackCo); attackCo = null; }
        if (sprite != null) sprite.color = baseColor;
        OnInterrupted();
        consecutiveHurtHits = 0;
        stunImmuneUntil = 0f;

        if (State == EnemyState.Stun)
        {
            float remaining = Mathf.Max(0f, stunDuration - stateTimer);
            stunDuration = Mathf.Max(remaining, duration);
            stateTimer = 0f;
        }
        else
        {
            stunDuration = duration;
            ChangeState(EnemyState.Stun);
        }

        if (animator != null)
        {
            animator.SetBool(HashIsAttacking, false);
            animator.SetBool(HashIsHurt, true);
            animator.SetFloat(HashSpeed, 0f);
            animator.speed = 0.15f;
        }
        if (stunHalo != null)
            stunHalo.SetActive(true);
        return true;
    }

    void EndStun()
    {
        if (animator != null && State != EnemyState.Dead)
        {
            animator.speed = 1f;
            animator.SetBool(HashIsHurt, false);
        }
        if (stunHalo != null)
            stunHalo.SetActive(false);
    }

    public void BeginSpawnEntry(float popDuration = 0.15f, float graceIdle = 0.20f)
    {
        StartCoroutine(SpawnEntryRoutine(popDuration, graceIdle));
    }

    IEnumerator SpawnEntryRoutine(float popDuration, float graceIdle)
    {
        spawnGraceActive = true;
        State = EnemyState.Idle;
        stateTimer = 0f;
        if (rb != null) rb.linearVelocity = Vector2.zero;

        float baseScaleX = visual != null ? Mathf.Abs(visual.localScale.x) : 1f;
        float baseScaleY = visual != null ? visual.localScale.y : 1f;
        float dur = Mathf.Max(0.01f, popDuration);
        float t = 0f;
        while (t < dur && State != EnemyState.Dead)
        {
            t += Time.deltaTime;
            float s = Mathf.Lerp(0.6f, 1.0f, Mathf.Clamp01(t / dur));
            if (visual != null)
                visual.localScale = new Vector3(facing * baseScaleX * s, baseScaleY * s, 1f);
            yield return null;
        }
        if (visual != null)
            visual.localScale = new Vector3(facing * baseScaleX, baseScaleY, 1f);

        float remain = Mathf.Max(0f, graceIdle - dur);
        if (remain > 0f)
            yield return new WaitForSeconds(remain);

        spawnGraceActive = false;
    }

    IEnumerator RunAttack()
    {
        IEnumerator routine = AttackRoutine();
        while (routine.MoveNext()) yield return routine.Current;
        attackCo = null;
        consecutiveHurtHits = 0;
        if (State == EnemyState.Attack) ChangeState(EnemyState.Cooldown);
    }

    /// <summary>Ngắt đòn bắt buộc (dùng khi đạn Thủy Cầu phản đòn đập trúng quái giáp cứng).</summary>
    public void ForceInterrupt()
    {
        if (State == EnemyState.Dead) return;
        if (data != null && data.hyperArmor)
        {
            TriggerHitFlash(new Color(0.65f, 1f, 1f, 1f), 0.12f);
            if (FeedbackManager.Instance != null)
            {
                FeedbackManager.Instance.HitStop(0.05f);
                FeedbackManager.Instance.Shake(0.12f, 0.15f);
            }
            return;
        }
        if (hitFlashCo != null) { StopCoroutine(hitFlashCo); hitFlashCo = null; }
        if (attackCo != null) { StopCoroutine(attackCo); attackCo = null; }
        if (sprite != null) sprite.color = baseColor;
        OnInterrupted();
        consecutiveHurtHits = 0;
        stunImmuneUntil = 0f;
        ChangeState(EnemyState.Hurt);
    }

    // Mỗi loại kẻ thù tự viết đòn đánh của mình (báo hiệu, rồi tấn công).
    protected abstract IEnumerator AttackRoutine();

    protected virtual void OnInterrupted() { }
    protected virtual void OnDeathCleanup() { }
    protected virtual float DeathHoldTime => 0.55f;
    protected virtual Color HyperArmorFlashColor => new Color(1f, 0.72f, 0.72f, 1f);

    Coroutine hitFlashCo;

    protected void TriggerHitFlash(Color flashColor, float duration = 0.08f)
    {
        if (sprite == null) return;
        if (hitFlashCo != null) StopCoroutine(hitFlashCo);
        hitFlashCo = StartCoroutine(FlashColorRoutine(flashColor, duration));
    }

    IEnumerator FlashColorRoutine(Color flashColor, float duration)
    {
        if (sprite == null) yield break;
        sprite.color = flashColor;
        yield return new WaitForSeconds(duration);
        if (State != EnemyState.Dead && sprite != null)
            sprite.color = baseColor;
        hitFlashCo = null;
    }

    // ---------- Nhận sát thương và chết ----------
    void HandleDamaged(int damage, Vector2 knockback)
    {
        if (State == EnemyState.Dead) return;

        if (State == EnemyState.Stun)
        {
            if (rb != null) rb.linearVelocity = new Vector2(knockback.x * 0.25f, rb.linearVelocity.y);
            TriggerHitFlash(new Color(1f, 0.72f, 0.52f, 1f), 0.08f);
            return;
        }

        if (data != null && data.hyperArmor)
        {
            TriggerHitFlash(HyperArmorFlashColor, 0.08f);
            return;
        }

        if (State == EnemyState.Attack && data != null && !data.interruptibleDuringAttack)
        {
            if (rb != null) rb.linearVelocity = knockback * 0.35f;
            TriggerHitFlash(new Color(1f, 0.55f, 0.55f, 1f), 0.08f);
            return;
        }

        if (Time.time - lastHurtTime > 1.5f)
            consecutiveHurtHits = 0;

        if (Time.time < stunImmuneUntil)
        {
            if (rb != null) rb.linearVelocity = knockback * 0.35f;
            TriggerHitFlash(new Color(1f, 0.55f, 0.55f, 1f), 0.08f);
            return;
        }

        lastHurtTime = Time.time;
        consecutiveHurtHits++;
        if (consecutiveHurtHits >= 3)
        {
            stunImmuneUntil = Time.time + 0.85f;
            consecutiveHurtHits = 0;
        }

        if (hitFlashCo != null) { StopCoroutine(hitFlashCo); hitFlashCo = null; }
        if (attackCo != null) { StopCoroutine(attackCo); attackCo = null; }
        if (sprite != null) sprite.color = baseColor;
        OnInterrupted();
        rb.linearVelocity = knockback;
        ChangeState(EnemyState.Hurt);
    }

    void HandleDeath()
    {
        spawnGraceActive = false;
        EndStun();
        if (hitFlashCo != null) { StopCoroutine(hitFlashCo); hitFlashCo = null; }
        if (attackCo != null) { StopCoroutine(attackCo); attackCo = null; }
        OnDeathCleanup();
        State = EnemyState.Dead;
        if (animator != null)
        {
            animator.speed = 1f;
            animator.SetBool(HashIsAttacking, false);
            animator.SetBool(HashIsHurt, false);
            animator.SetBool(HashIsDead, true);
            animator.SetTrigger(HashDead);
        }
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;
        GetComponent<Collider2D>().enabled = false;
        Died?.Invoke(this);
        StartCoroutine(DieRoutine());
    }

    IEnumerator DieRoutine()
    {
        if (animator != null)
        {
            // Chờ clip tan biến thành bọt nước phát trọn vẹn trước khi mờ hẳn và hủy object
            sprite.color = baseColor;
            yield return new WaitForSeconds(DeathHoldTime);
            const float fadeDuration = 0.15f;
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                Color c = baseColor;
                c.a = Mathf.Clamp01(1f - elapsed / fadeDuration);
                sprite.color = c;
                yield return null;
            }
            Destroy(gameObject);
            yield break;
        }

        const float duration = 0.4f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            Color c = baseColor;
            c.a = 1f - t / duration;
            sprite.color = c;
            yield return null;
        }
        Destroy(gameObject);
    }

    // Đánh thử người chơi trong hitbox. Trả về true nếu hitbox chạm người chơi
    // (kể cả khi người chơi đang bất tử do lướt), để một đòn chỉ thử trúng một lần.
    protected bool TryHitPlayer()
    {
        if (data == null || spawnGraceActive) return false;
        Vector2 center = (Vector2)transform.position
                       + new Vector2(data.hitboxOffset.x * facing, data.hitboxOffset.y);
        Collider2D col = Physics2D.OverlapBox(center, data.hitboxSize, 0f, playerLayer);
        if (col == null) return false;

        Health h = col.GetComponentInParent<Health>();
        if (h == null) return false;

        int dmg = DamageUtil.CalcDamage(data.damage, 1f, false, 1f, h.armor);
        h.TakeDamage(dmg, new Vector2(facing * data.knockbackForce, 3f));
        return true;
    }

    void OnDrawGizmosSelected()
    {
        if (data == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, data.attackRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube((Vector2)transform.position + new Vector2(data.hitboxOffset.x * facing, data.hitboxOffset.y),
                            data.hitboxSize);
    }
}