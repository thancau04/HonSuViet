using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Voi Chín Ngà lao húc càn phía trước, gây sát thương xuyên đám đông (mỗi mục tiêu 1 lần),
/// phá bia đá, phản đạn nước và dừng gọn trước rào chắn đấu trường.
/// </summary>
public class SummonAlly : SummonBehaviorBase
{
    public Transform visual;
    public SpriteRenderer spriteRenderer;
    public float moveSpeed = 14.5f;
    public float maxDistance = 9.5f;
    public float maxLifetime = 0.70f;
    public float fadeInTime = 0.07f;
    public float fadeOutTime = 0.12f;
    public float dustInterval = 0.12f;
    public Vector2 hitBoxSize = new Vector2(2.4f, 2.2f);
    public float hitBoxOffsetY = 1.1f;

    int dir = 1;
    int damage = 18;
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
        Init(ctx.facingDir, ctx.damage, ctx.energyPerHit, ctx.playerEnergy, ctx.enemyLayer, ctx.groundLayer);
    }

    public void Init(int facingDir, int baseDamage, int energyPerHit, PlayerEnergy energy, LayerMask enemyMask, LayerMask groundMask)
    {
        dir = facingDir >= 0 ? 1 : -1;
        damage = Mathf.Max(1, baseDamage);
        energyOnHit = Mathf.Max(0, energyPerHit);
        playerEnergy = energy;
        playerHealth = energy != null ? energy.GetComponent<Health>() : null;
        enemyLayer = enemyMask;
        groundLayer = groundMask;
        initialized = true;
        elapsed = 0f;
        traveled = 0f;
        dustTimer = 0f;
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
                Destroy(gameObject);
            return;
        }

        elapsed += dt;
        SetAlpha(Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeInTime)));

        dustTimer += dt;
        if (dustTimer >= dustInterval)
        {
            dustTimer -= dustInterval;
            FxLibrary.Play("dust", transform.position, 0.9f);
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
            FxLibrary.Play("slam", hitPoint, 0.9f);
            if (FeedbackManager.Instance != null)
                FeedbackManager.Instance.Shake(0.14f, 0.14f);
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
        Collider2D hitCol = null;
        foreach (RaycastHit2D h in hits)
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.GetComponent<PlatformEffector2D>() != null) continue;
            if (h.distance < closest)
            {
                closest = h.distance;
                hitPoint = h.point;
                hitCol = h.collider;
                blocked = true;
            }
        }

        if (blocked && hitCol != null)
        {
            CrackedWall cw = hitCol.GetComponentInParent<CrackedWall>();
            if (cw != null && hitInteractables.Add(cw))
            {
                cw.OnWorldHit(WorldHitSource.SummonVoi, hitPoint, playerEnergy, playerHealth);
                if (cw.IsBroken)
                    blocked = false;
            }
        }

        if (blocked)
            stopDist = Mathf.Max(0f, Mathf.Min(step, closest - 1.0f));
        return blocked;
    }

    void CheckHits()
    {
        Vector2 center = new Vector2(transform.position.x, transform.position.y + hitBoxOffsetY);
        Collider2D[] cols = Physics2D.OverlapBoxAll(center, hitBoxSize, 0f, enemyLayer);
        foreach (Collider2D col in cols)
        {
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
                    interactable.OnWorldHit(WorldHitSource.SummonVoi, col.bounds.center, playerEnergy, playerHealth);
                continue;
            }

            Health target = col.GetComponentInParent<Health>();
            if (target == null || target == playerHealth || target.IsDead) continue;
            if (!hitTargets.Add(target)) continue;

            int finalDmg = DamageUtil.CalcDamage(damage, 1f, false, 1f, target.armor);
            if (target.TakeDamage(finalDmg, new Vector2(dir * 9.5f, 4.8f), DamageKind.Special))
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
            FxLibrary.Play("dust", transform.position, 1.1f);
            FxLibrary.Play("upgrade", transform.position + Vector3.up * 0.9f, 0.8f);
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
        Gizmos.color = new Color(0.28f, 0.95f, 0.65f, 0.9f);
        Gizmos.DrawWireCube(new Vector3(transform.position.x, transform.position.y + hitBoxOffsetY, 0f), hitBoxSize);
    }
}
