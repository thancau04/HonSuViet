using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ngựa Chín Hồng Mao: Khi triệu hồi kích hoạt buff "Hồng Mao Phi Phong" (4.0s) & đóng băng tụt Combo (2.0s),
/// rồi phi nước đại 23 u/s xuyên qua hố nước tới 11.5 u, kéo nhẹ quái, phản đạn và dừng gọn trước rào chắn.
/// </summary>
public class SummonNguaChinHongMao : SummonBehaviorBase
{
    public Transform visual;
    public SpriteRenderer spriteRenderer;

    [Header("Bão Tốc & Buff")]
    public float moveSpeed = 23.0f;
    public float maxDistance = 11.5f;
    public float maxLifetime = 0.55f;
    public float fadeInTime = 0.06f;
    public float fadeOutTime = 0.12f;
    public float dustInterval = 0.08f;
    public Vector2 hitBoxSize = new Vector2(2.4f, 2.0f);
    public float hitBoxOffsetY = 1.0f;
    public float horseBuffDuration = 4.0f;
    public float comboFreezeDuration = 2.0f;

    int dir = 1;
    int damage = 14;
    int energyOnHit = 4;
    PlayerEnergy playerEnergy;
    Health playerHealth;
    LayerMask enemyLayer;
    LayerMask groundLayer;

    float baseScaleX = 1f;
    float elapsed;
    float traveled;
    float dustTimer;
    float fadeOutElapsed;
    bool fadingOut;
    bool initialized;

    readonly HashSet<Health> hitTargets = new HashSet<Health>();
    readonly HashSet<BreakableShrine> hitShrines = new HashSet<BreakableShrine>();
    readonly HashSet<IWorldInteractableHit> hitInteractables = new HashSet<IWorldInteractableHit>();

    public bool HasFinished { get; private set; }

    void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visual == null && spriteRenderer != null)
            visual = spriteRenderer.transform;
        if (visual != null)
            baseScaleX = Mathf.Max(0.01f, Mathf.Abs(visual.localScale.x));
    }

    public override void InitSummon(SummonContext ctx)
    {
        dir = ctx.facingDir >= 0 ? 1 : -1;
        damage = Mathf.Max(1, ctx.damage);
        energyOnHit = Mathf.Max(0, ctx.energyPerHit);
        playerEnergy = ctx.playerEnergy;
        playerHealth = ctx.playerHealth != null
            ? ctx.playerHealth
            : (playerEnergy != null ? playerEnergy.GetComponent<Health>() : null);
        enemyLayer = ctx.enemyLayer;
        groundLayer = ctx.groundLayer;

        // Kích hoạt buff Hồng Mao Phi Phong & đóng băng tụt Combo
        if (playerHealth != null)
        {
            PlayerModifiers mods = playerHealth.GetComponent<PlayerModifiers>();
            if (mods != null)
                mods.ApplyHorseBuff(horseBuffDuration);

            PlayerStatusTracker tracker = playerHealth.GetComponent<PlayerStatusTracker>();
            if (tracker == null)
            {
                DamagePopupManager.SpawnStatus(
                    playerHealth.transform.position + Vector3.up * 2.05f,
                    "HỒNG MAO PHI PHONG!",
                    new Color(1f, 0.353f, 0.373f, 1f),
                    1.20f);
            }
        }

        if (ComboTracker.Instance != null)
            ComboTracker.Instance.FreezeDecay(comboFreezeDuration);

        initialized = true;
        HasFinished = false;
        elapsed = 0f;
        traveled = 0f;
        dustTimer = 0f;
        fadeOutElapsed = 0f;
        fadingOut = false;
        hitTargets.Clear();
        hitShrines.Clear();
        hitInteractables.Clear();

        if (visual != null)
            visual.localScale = new Vector3(dir * baseScaleX, visual.localScale.y, 1f);
        SetAlpha(0f);
    }

    void Update()
    {
        if (!initialized || Time.timeScale <= 0f) return;

        float dt = Time.deltaTime;
        if (fadingOut)
        {
            fadeOutElapsed += dt;
            float a = 1f - Mathf.Clamp01(fadeOutElapsed / Mathf.Max(0.01f, fadeOutTime));
            SetAlpha(a);
            if (fadeOutElapsed >= fadeOutTime)
            {
                HasFinished = true;
                Destroy(gameObject);
            }
            return;
        }

        elapsed += dt;
        SetAlpha(Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeInTime)));

        dustTimer += dt;
        if (dustTimer >= dustInterval)
        {
            dustTimer -= dustInterval;
            FxLibrary.Play("dust", transform.position, 0.85f);
        }

        float step = moveSpeed * dt;
        if (CheckWallAhead(step, out Vector2 hitPoint, out float stopDist))
        {
            if (stopDist > 0.01f)
            {
                transform.position += Vector3.right * (dir * stopDist);
                traveled += stopDist;
            }
            CheckHits();
            FxLibrary.Play("dust", hitPoint, 1.1f);
            if (FeedbackManager.Instance != null)
                FeedbackManager.Instance.Shake(0.12f, 0.12f);
            BeginFadeOut(false);
            return;
        }

        transform.position += Vector3.right * (dir * step);
        traveled += step;
        CheckHits();

        if (traveled >= maxDistance || elapsed >= maxLifetime)
            BeginFadeOut(true);
    }

    bool CheckWallAhead(float step, out Vector2 hitPoint, out float stopDist)
    {
        hitPoint = Vector2.zero;
        stopDist = step;
        if (groundLayer == 0) return false;

        Vector2 origin = new Vector2(transform.position.x, transform.position.y + 0.9f);
        float lookAhead = step + 1.0f;
        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, Vector2.right * dir, lookAhead, groundLayer);

        float closest = float.MaxValue;
        bool blocked = false;
        foreach (RaycastHit2D h in hits)
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.GetComponent<PlatformEffector2D>() != null) continue;
            if (h.distance < closest)
            {
                closest = h.distance;
                hitPoint = h.point;
                blocked = true;
            }
        }

        if (blocked)
            stopDist = Mathf.Max(0f, Mathf.Min(step, closest - 1.0f));
        return blocked;
    }

    void CheckHits()
    {
        if (enemyLayer == 0) return;

        Vector2 center = new Vector2(transform.position.x, transform.position.y + hitBoxOffsetY);
        Collider2D[] cols = Physics2D.OverlapBoxAll(center, hitBoxSize, 0f, enemyLayer);
        foreach (Collider2D col in cols)
        {
            if (col == null) continue;

            WaterShot shot = col.GetComponentInParent<WaterShot>();
            if (shot != null)
            {
                shot.Deflect(dir, playerEnergy);
                continue;
            }

            BreakableShrine shrine = col.GetComponentInParent<BreakableShrine>();
            if (shrine != null)
            {
                if (hitShrines.Add(shrine))
                    shrine.TakeHit(transform, playerEnergy, playerHealth);
                continue;
            }

            IWorldInteractableHit interactable = col.GetComponentInParent<IWorldInteractableHit>();
            if (interactable != null)
            {
                if (hitInteractables.Add(interactable))
                    interactable.OnWorldHit(WorldHitSource.SummonNgua, col.bounds.center, playerEnergy, playerHealth);
                continue;
            }

            Health target = col.GetComponentInParent<Health>();
            if (target == null || target == playerHealth || target.IsDead) continue;
            if (!hitTargets.Add(target)) continue;

            int finalDmg = DamageUtil.CalcDamage(damage, 1f, false, 1f, target.armor);
            if (target.TakeDamage(finalDmg, new Vector2(dir * 6.5f, 3.0f), DamageKind.Special))
            {
                if (ComboTracker.Instance != null)
                    ComboTracker.Instance.RegisterHit();
                if (playerEnergy != null && energyOnHit > 0)
                    playerEnergy.AddWithCombo(energyOnHit);
            }
        }
    }

    void BeginFadeOut(bool spawnDissolveFx)
    {
        if (fadingOut) return;
        fadingOut = true;
        fadeOutElapsed = 0f;
        if (spawnDissolveFx)
        {
            FxLibrary.Play("dust", transform.position, 1.0f);
            FxLibrary.Play("upgrade", transform.position + Vector3.up * 0.8f, 0.7f);
        }
    }

    void SetAlpha(float a)
    {
        if (spriteRenderer == null) return;
        Color c = spriteRenderer.color;
        c.a = a;
        spriteRenderer.color = c;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0.37f, 0.9f);
        Gizmos.DrawWireCube(new Vector3(transform.position.x, transform.position.y + hitBoxOffsetY, 0f), hitBoxSize);
    }
}

